using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.Elevator.ElevatorRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Elevator
{
    /// <summary>
    /// elevator.gd:1392-1611 the labs, ported as written: the scripted ones (elev_tilt, elev_tiles, elev_demo,
    /// elev_events, elev_heckle) run a timeline (mode.gd:700-718 lab_run / lab_tick) and report when it ends; the round
    /// labs (elev_run, elev_mid, elev_crowd, elev_ffa, elev_ot, elev_bots) report from is_over. LabM is Godot's lab_m,
    /// LabDone ends the test's loop (lab_report).
    /// </summary>
    public sealed partial class ElevatorMode
    {
        static readonly string[] ScriptedLabs = { "elev_tilt", "elev_tiles", "elev_demo", "elev_heckle", "elev_events" };
        static readonly string[] RoundLabs = { "elev_run", "elev_crowd", "elev_mid", "elev_ot", "elev_ffa", "elev_bots" };
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly List<PlayerBody> _labDummies = new List<PlayerBody>();
        readonly List<(double Dur, Vec2 M, int B, string Phase)> _tl = new List<(double, Vec2, int, string)>();
        int _labI;
        double _labT, _labEvT;
        int _labEvI;
        public int LabPies, LabDooms;

        double M(string k, double dflt) => LabM.TryGetValue(k, out var v) && v != null ? GdVar.Float(v) : dflt;
        bool B(string k, bool dflt) => LabM.TryGetValue(k, out var v) && v is bool b ? b : dflt;

        static InputFrame F(Vec2 m, int b, Vec3? a = null) => new InputFrame
        {
            Move = m,
            Raw = m,
            Held = (Buttons)b,
            Aim = a ?? Vec3.Zero,
            CamOrigin = GdVec.Inf,
        };

        void LabReport() => LabDone = true;

        /// <summary>mode.gd:706-718 lab_tick: the host's input for this step, the phase name ("" once it's over).</summary>
        string LabTick(double dt)
        {
            if (_tl.Count == 0)
                return "";
            if (_labI >= _tl.Count)
            {
                LabReport();
                return "";
            }
            var st = _tl[_labI];
            Game.Inputs[1] = F(st.M, st.B);
            _labT += dt;
            if (_labT >= st.Dur)
            {
                _labI += 1;
                _labT = 0.0;
            }
            return st.Phase;
        }

        void LabRun(params (double, Vec2, int, string)[] steps)
        {
            _tl.Clear();
            _tl.AddRange(steps);
            _labI = 0;
            _labT = 0.0;
        }

        /// <summary>elevator.gd:1392-1436 _lab_setup</summary>
        void LabSetup()
        {
            string lab = Lab;
            Rl.LabNoevents = Array.IndexOf(new[] { "elev_tilt", "elev_tiles", "elev_demo", "elev_events", "elev_heckle", "elev_ot" }, lab) >= 0;
            Rl.Demo = Array.IndexOf(new[] { "elev_run", "elev_crowd", "elev_mid", "elev_demo", "elev_bots" }, lab) >= 0;
            var spots = Rl.SpawnSpots();
            var me = PlayerOf(1)!;
            Respawn(me, new Vec3(spots[0].X, 1.3f, spots[0].Z));
            int n = LabCrew() - 1;
            if (lab == "elev_tiles")
                n = 1;   // a balancing rider so the round doesn't end when the host drops
            for (int i = 0; i < n; i++)
            {
                var s = spots[(i + 1) % spots.Count];
                var d = (PlayerBody)Gs.SpawnAt("player", new Vec3(s.X, 1.3f, s.Z), Quat.Identity,
                    new GdDict<string, object?> { ["peer"] = (long)(901 + i), ["name"] = "Rider" + i, ["color"] = L(0.5, 0.5, 0.5) });
                Rl.Alive[901 + i] = true;
                _labDummies.Add(d);
            }
            var z = Vec2.Zero;
            switch (lab)
            {
                case "elev_tilt":
                    // the host starts on an inner tile; balanced, then steps to the edge, then everyone crowds one side with no rails
                    Respawn(me, new Vec3(-0.65f, 1.3f, -0.65f));
                    _labDummies[0].Position = new Vec3(0.65f, 1.3f, 0.65f);
                    _labDummies[1].Position = new Vec3(0.65f, 1.3f, -0.65f);
                    _labDummies[2].Position = new Vec3(-0.65f, 1.3f, 0.65f);
                    LabRun((2.0, z, 0, "balanced"), (0.35, new Vec2(1, 0), 0, "step_out"), (1.5, z, 0, "one_off"),
                        (0.1, z, 0, "norails"), (1.0, new Vec2(1, 0), 0, "crowd"), (2.5, z, 0, "crowded"));
                    break;
                case "elev_tiles":
                    Respawn(me, new Vec3(-0.65f, 1.3f, -0.65f));
                    _labDummies[0].Position = new Vec3(0.65f, 1.3f, 0.65f);
                    LabRun((1.0, z, 0, "settle"), (0.1, z, 0, "crack"), (R.CrackTime + 1.5, z, 0, "falling"));
                    break;
                case "elev_run":
                case "elev_crowd":
                case "elev_mid":
                case "elev_ffa":
                case "elev_bots":
                    LabRun((150.0, z, 0, "ride"));
                    break;
                case "elev_ot":
                    // straight to the last floor: three balancing riders land together, sudden death has to pick one
                    Rl.FloorN = 1;
                    Rl.FloorT = 1.0;
                    LabRun((60.0, z, 0, "ride"));
                    break;
                case "elev_demo":
                    LabRun((R.DemoTime + 0.5, z, 0, "demo"));
                    break;
                case "elev_events":
                    Rl.FloorT = 1000.0;   // stay on one floor; events are fired by the lab
                    LabRun(((R.Events.Length - 11) * 7.0 + 1.0, z, 0, "events"));
                    break;
                case "elev_heckle":
                    Rl.FloorN = 7;
                    Rl.FloorT = 1000.0;
                    LabRun((0.5, z, 0, "settle"), (0.1, z, 0, "fall"), (1.5, z, 0, "walk"), (0.1, z, 8, "press"),
                        (0.5, z, 0, "pressed"), (0.1, z, 8, "press_again"), (0.3, z, 0, "pies"), (2.0, z, 0, "back"));
                    break;
            }
        }

        /// <summary>elevator.gd:1438-1557 _lab_tick_elev</summary>
        void LabTickElev(double dt)
        {
            string lab = Lab;
            if (!lab.StartsWith("elev", StringComparison.Ordinal) || _tl.Count == 0 || LabDone)
                return;
            var me = PlayerOf(1);
            if (me == null)
                return;
            string phase = LabTick(dt);
            if (phase == "")
                return;
            double lean = GdMath.RadToDeg(Rl.WeightTilt.Length());
            switch (lab)
            {
                case "elev_tilt":
                {
                    var mv = phase == "crowd" ? new Vec2(1, 0) : Vec2.Zero;
                    foreach (var d in _labDummies)
                        Game.Inputs[d.PeerId] = F(mv, 0);
                    if (phase == "balanced")
                        LabM["balanced_lean"] = Math.Round(Math.Max(M("balanced_lean", 0.0), lean), 2);
                    else if (phase == "one_off")
                    {
                        LabM["one_off_lean"] = Math.Round(lean, 2);
                        LabM["host_x"] = Math.Round((double)me.Position.X, 2);
                    }
                    else if (phase == "norails")
                        Rl.NorailT = 6.0;
                    else if (phase == "crowd" || phase == "crowded")
                    {
                        LabM["crowded_lean"] = Math.Round(Math.Max(M("crowded_lean", 0.0), lean), 2);
                        LabM["fell_crowded_no_rails"] = (long)(4 - Rl.Alive.Count);
                    }
                    break;
                }
                case "elev_tiles":
                    if (phase == "crack")
                    {
                        int t = Rl.TileAt(me.Position);
                        LabM["host_tile"] = (long)t;
                        if (t >= 0 && Rl.TileState[t] == 0)
                        {
                            Rl.Crack(t);
                            Apply();
                        }
                        LabM["_crack_t"] = Rl.T;
                    }
                    else if (phase == "falling")
                    {
                        int t = (int)(long)LabM["host_tile"]!;
                        if (t >= 0 && Rl.TileState[t] == 2 && !LabM.Has("dropped_after_s"))
                        {
                            LabM["dropped_after_s"] = Math.Round(Rl.T - M("_crack_t", 0.0), 2);
                            LabM["host_tile_at_drop"] = (long)Rl.TileAt(me.Position);
                        }
                        if (t >= 0 && Rl.TileState[t] == 1)
                            LabM["host_still_on_cracked"] = Rl.TileAt(me.Position) == t;
                        LabM["host_out"] = me.Eliminated;
                        LabM["tiles_left"] = (long)Rl.IntactTiles();
                    }
                    break;
                case "elev_run":
                case "elev_crowd":
                case "elev_mid":
                case "elev_ot":
                case "elev_ffa":
                case "elev_bots":
                    if (lab == "elev_bots")
                    {
                        // the networked-bot brain (bot_input, docs/designs/bots.md)
                        var qs = new List<PlayerBody> { me };
                        qs.AddRange(_labDummies);
                        foreach (var q in qs)
                            if (q.Valid)
                                Game.Inputs[q.PeerId] = BotInput(q.PeerId, Rl.T) ?? F(Vec2.Zero, 0);
                        if (Rl.FloorN <= 5 && !LabM.Has("riders_at_5"))
                            LabM["riders_at_5"] = (long)Rl.Alive.Count;
                    }
                    else
                        LabBots(null, lab == "elev_ffa");
                    if (Rl.Overtime)
                    {
                        LabM["_ot_seen"] = true;
                        LabM["ot_tiles_min"] = (long)Math.Min((long)M("ot_tiles_min", 99), Rl.IntactTiles());
                    }
                    LabM["grid"] = (long)Rl.Grid;
                    LabM["floor"] = (long)Rl.FloorN;
                    LabM["tiles_left"] = (long)Rl.IntactTiles();
                    LabM["survivors"] = (long)Rl.Alive.Count;
                    LabM["max_lean"] = Math.Round(Math.Max(M("max_lean", 0.0), lean), 2);
                    LabM["events"] = (long)Rl.LabEvents;
                    LabM["t"] = Math.Round(Rl.T, 2);
                    if (Rl.FloorN == Rl.Floors)
                        LabM["demo_falls"] = (long)(Rl.StartedWith - Rl.Alive.Count);
                    break;
                case "elev_demo":
                {
                    // first-timers: everyone stands still and watches
                    LabM["max_lean"] = Math.Round(Math.Max(M("max_lean", 0.0), lean), 2);
                    var dl = Rl.PlatformXf.AffineInverse() * Rl.DotXf.Origin;
                    LabM["max_dot_m"] = Math.Round(Math.Max(M("max_dot_m", 0.0), new Vec2(dl.X, dl.Z).Length()), 2);
                    LabM["riders_fell"] = (long)(Rl.StartedWith - Rl.Alive.Count);
                    LabM["dummy_gone"] = Rl.Dummy == null;
                    LabM["demo_step"] = (long)Rl.DemoStep;
                    break;
                }
                case "elev_events":
                {
                    LabBots();
                    _labEvT -= dt;
                    if (_labEvT <= 0.0 && _labEvI < R.Events.Length - 11)
                    {
                        _labEvT = 7.0;
                        string e = R.Events[11 + _labEvI];
                        _labEvI += 1;
                        LabM["_cur"] = e;
                        LabM["_alive0"] = (long)Rl.Alive.Count;
                        Sync();
                        Rl.Event(e, 5.0);
                        Apply();
                    }
                    string cur = LabM.TryGetValue("_cur", out var cv) && cv is string cs ? cs : "";
                    if (cur != "")
                    {
                        var parts = cur.Split(' ');
                        LabM["fell_" + parts[parts.Length - 1].ToLowerInvariant()] = (long)LabM["_alive0"]! - Rl.Alive.Count;
                    }
                    LabM["max_lean"] = Math.Round(Math.Max(M("max_lean", 0.0), lean), 2);
                    LabM["riders_left"] = (long)Rl.Alive.Count;
                    LabM["tiles_now"] = (long)Rl.IntactTiles();
                    break;
                }
                case "elev_heckle":
                    LabBots(me);
                    if (phase == "fall")
                    {
                        if (!me.Eliminated)
                            OnPlayerFell(me);
                        LabM["host_out"] = me.Eliminated;
                    }
                    else if (phase == "walk")
                        Respawn(me, R.CapPos(1, false) + new Vec3(0, 0.3f, 1.1f));
                    else if (phase == "press" || phase == "press_again")
                    {
                        // a real world-button press (reach, sight, the heckler check, the shared cooldown)
                        if (!LabM.Has("_pressed_" + phase))
                        {
                            LabM["_pressed_" + phase] = true;
                            LabM["_ev_before"] = (long)Rl.LabEvents;
                            WorldBtns.AimAt(1, "m|doom1");
                            LabM["press_" + phase] = WorldBtns.Press(1, "m", "doom1");
                            WorldBtns.AimAt(1, "");
                            if (phase == "press_again")
                            {
                                Sync();
                                LabM["doom0_shared_blocked"] = !Rl.DoomFree(0);
                                LabM["rider_refused"] = !Rl.ButtonEnabled(_labDummies[0].PeerId, "doom2");
                            }
                        }
                    }
                    else if (phase == "pressed")
                    {
                        LabM["event_from_button"] = Rl.EventName;
                        LabM["cap_down"] = _caps[1] != null && _caps[1]!.Position.Y < R.CapPos(1, false).Y - 0.07f;
                    }
                    else if (phase == "pies")   // (Godot's own "press_again" elif after this one never runs: the branch above takes it)
                    {
                        LabM["second_press_blocked"] = Rl.LabEvents == (long)M("_ev_before", -1);
                        if (!LabM.Has("_hit"))
                        {
                            LabM["_hit"] = true;
                            Sync();
                            Rl.HecklerHit(1);
                            Apply();
                            LabM["back_after_1_hit"] = !me.Eliminated;
                            Sync();
                            Rl.HecklerHit(1);
                            Apply();
                        }
                    }
                    else if (phase == "back")
                    {
                        LabM["back_on"] = Rl.Alive.Has(1) && !me.Eliminated;
                        LabM["host_on_platform"] = Rl.OnPlatform(me.Position, 3.0);
                        LabM["riders"] = (long)Rl.Alive.Count;
                        LabM["ok"] = (LabM.Get("press_press", "x") as string) == "" && (LabM.Get("press_press_again", "") as string) != ""
                            && B("doom0_shared_blocked", false) && B("rider_refused", false) && B("second_press_blocked", false)
                            && B("back_on", false) && !B("back_after_1_hit", true);
                    }
                    break;
            }
        }

        /// <summary>elevator.gd:1261-1285 the round labs' report (is_over).</summary>
        void LabRoundOver()
        {
            string lab = Lab;
            if (LabDone || Array.IndexOf(RoundLabs, lab) < 0 || _tl.Count == 0)
                return;
            LabM["survivors"] = (long)Rl.Alive.Count;
            LabM["landed"] = Rl.Landed;
            LabM["round_s"] = Math.Round(Rl.T, 2);
            LabM["schedule_s"] = Math.Round(Rl.ScheduleS(), 2);
            LabM["winner"] = (long)Rl.Winner;
            LabM["why"] = Rl.EndWhy;
            var bouncer = new GdDict<string, object?>();
            foreach (var kv in Rl.KnockedOff)
                bouncer[kv.Key.ToString()] = kv.Value;
            LabM["bouncer"] = bouncer;
            bool ok = Rl.Winner != 0 && Rl.Alive.Count <= 1 || Rl.EndWhy == "closest";
            if (lab == "elev_ot")
            {
                ok = ok && Rl.Landed && (Rl.EndWhy == "last" || Rl.EndWhy == "closest" || Rl.EndWhy == "wipe") && B("_ot_seen", false);
                LabM["overtime_ran"] = B("_ot_seen", false);
            }
            if (lab == "elev_ffa")
                ok = ok && !Rl.KnockedOff.IsEmpty;
            if (lab == "elev_bots")
            {
                // a real fight: riders last into the lower floors, knock each other off, hecklers pie and press DOOM
                LabM["pies"] = (long)LabPies;
                LabM["dooms"] = (long)LabDooms;
                ok = ok && (long)M("riders_at_5", 0) >= 2 && LabPies >= 2 && Rl.T > 40.0;
            }
            LabM["ok"] = ok;
            LabReport();
        }

        /// <summary>elevator.gd:1562-1611 _lab_bots: walk uphill (toward the light side), step off cracked or hot tiles
        /// toward the middle, jump the low beam; shove = free-for-all bots that go for the nearest rival.</summary>
        void LabBots(PlayerBody? skip = null, bool shove = false)
        {
            var up = Rl.PlatformXf.Y;
            var downhill = -Vec3.UnitY - up * Vec3.Dot(up, -Vec3.UnitY);
            var rs = Bodies(Rl.Riders());
            foreach (var p in rs)
            {
                if (p == skip)
                    continue;
                var pos = p.Position;
                var want = -downhill * 3.0f;
                var aim = Vec3.Zero;
                bool slap = false;
                if (shove && p.PeerId != 1)
                {
                    PlayerBody? tgt = null;
                    foreach (var o in rs)
                        if (o != p && (tgt == null || Vec3.Distance(o.Position, pos) < Vec3.Distance(tgt.Position, pos)))
                            tgt = o;
                    if (tgt != null)
                    {
                        var to = tgt.Position - pos;
                        to.Y = 0;
                        want = Norm(to) * 2.0f;
                        aim = Norm(to);
                        slap = to.Length() < 1.2f && (int)(Rl.T * 3.0 + p.PeerId) % 2 == 0;
                    }
                }
                int t = Rl.TileAt(pos);
                if (t < 0 || (Rl.TileState[t] != 0 && Rl.TileState[t] != 4) || (Rl.TileState[t] == 4 && Rl.LavaT >= 0.0) || Rl.TileState[t] == 3)
                    want = NearestGoodTile(pos) * 2.0f;
                want += -new Vec3(pos.X, 0, pos.Z) * 0.3f;
                var mv = new Vec2(want.X, want.Z);
                int b = 0;
                if (BeamNear(pos, 0.9))
                    b = 1;
                if (slap)
                    b |= 4;
                Game.Inputs[p.PeerId] = F(mv.Length() > 0.15f ? Limit(mv) : Vec2.Zero, b, aim != Vec3.Zero ? aim : (Vec3?)null);
            }
        }

        static Vec2 Limit(Vec2 v) => v.Length() > 1f ? Vec2.Normalize(v) : v;

        /// <summary>The direction (flat, unit) to the nearest intact tile's centre.</summary>
        Vec3 NearestGoodTile(Vec3 pos)
        {
            var best = Vec3.Zero;
            double bd = 1e9;
            for (int i = 0; i < Rl.TileState.Count; i++)
                if (Rl.TileState[i] == 0)
                {
                    var c = Rl.PlatformXf * Rl.TileLocal(i);
                    double dd = new Vec2(c.X - pos.X, c.Z - pos.Z).Length();
                    if (dd < bd)
                    {
                        bd = dd;
                        best = new Vec3(c.X - pos.X, 0, c.Z - pos.Z);
                    }
                }
            return Norm(best);
        }

        bool BeamNear(Vec3 pos, double within)
        {
            if (_beam == null || !_beam.Valid)
                return false;
            var inv = Rl.PlatformXf.AffineInverse();
            var lp = inv * pos;
            var bl = inv * _beam.Position;
            double dd = Rl.BeamAxis == 0 ? Math.Abs(lp.X - bl.X) : Math.Abs(lp.Z - bl.Z);
            return dd < within;
        }
    }
}
