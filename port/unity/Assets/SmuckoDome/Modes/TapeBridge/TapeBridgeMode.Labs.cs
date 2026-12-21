using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.TapeBridge.BridgeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TapeBridge
{
    /// <summary>
    /// tape_bridge.gd:893-1187 the headless labs, ported as written (gated on Lab = Net.lab): bridge / bridge_cantilever /
    /// bridge_idle (a pre-built span, walk on it), bridge_place (carry a plank, Use snaps it), bridge_wall /
    /// bridge_wall_open / bridge_wall_home (the wall), bridge_rules (review 3.4), bridge_1v1 / bridge_3v3 / bridge_bots
    /// (bots play a round; TapeBridgeMode.Bots.cs). The report is LabM (Godot lab_m); LabDone ends the test's loop
    /// (lab_report). The mode-side timeline (mode.gd lab_run / lab_tick) is a private copy, like HandsLabTests'.
    /// </summary>
    public sealed partial class TapeBridgeMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        public readonly List<PropBody> LabPlanks = new List<PropBody>();
        double _lt;
        int _labStep;
        PlayerBody? _rd;
        List<(double Secs, Vec2 M, int B, string Name)> _tl = new List<(double, Vec2, int, string)>();
        int _tlI;
        double _tlT;

        double M(string k, double dflt) => LabM.TryGetValue(k, out var v) && v != null ? GdVar.Float(v) : dflt;
        bool MB(string k) => LabM.TryGetValue(k, out var v) && v is bool b && b;
        PlayerBody? Me => Game.PlayersByPeer.TryGetValue(1, out var p) ? p as PlayerBody : null;

        /// <summary>A {"m", "b", "a"} input: no "a" = no aim (Aim zero), no camera.</summary>
        static InputFrame F(Vec2 m, int b, Vec3? a = null) => new InputFrame
        {
            Move = m,
            Held = (Buttons)b,
            Aim = a ?? Vec3.Zero,
            CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
        };

        static Vec3 Norm(Vec3 v) => v.Length() > 1e-6f ? Vec3.Normalize(v) : Vec3.Zero;

        PlayerBody SpawnDummy(int pid, string name, int t, Vec3 at)
        {
            Teams[pid] = t;
            var hat = TeamCol[t];
            return (PlayerBody)Gs.SpawnAt("player", at, Quat.Identity, new GdDict<string, object?>
            {
                ["peer"] = (long)pid, ["name"] = name, ["color"] = PlayerBody.ColorData(new Rgba(0.5f, 0.5f, 0.5f)), ["team"] = (long)t,
                ["hat"] = new List<object?> { (double)hat.R, (double)hat.G, (double)hat.B, (double)hat.A },
            });
        }

        /// <summary>:909-973 on_player_spawned: the lab set-ups (host only).</summary>
        public override void OnPlayerSpawned(IPlayer ip)
        {
            string lab = Lab;
            if (ip.PeerId != 1 || !lab.StartsWith("bridge", StringComparison.Ordinal) || lab == "bridge_settings" || !(ip is PlayerBody p))
                return;
            S.JunkT = 1e9;
            Teams[1] = 0;
            p.Team = 0;
            float Cn = (float)R.Canal;
            if (lab == "bridge" || lab == "bridge_cantilever" || lab == "bridge_idle")
            {
                float x = (float)R.Lanes[0];
                var near = StakeAt(new Vec3(x, 0, Cn + 0.25f));
                var far = StakeAt(new Vec3(x, 0, -Cn - 0.25f));
                var p1 = Junk("Plank", Plank, Wood, 14.0, new Vec3(x, 3, 8));
                LabPlanks.Add(p1);
                if (lab == "bridge_cantilever")
                {
                    // One plank taped only at the bank, sticking out over the water.
                    var pl = PlanFor(new Vec3(x, 0.95f, Cn + 1.2f), new Vec3(0, 0, -1), p1)!;
                    var dir = new Vec3(0, 0, -1);
                    var z = Vec3.Cross(dir, Vec3.UnitY);
                    var sock = V3(((System.Collections.IList)near!.Data["sock"]!)[0]);
                    pl = pl with { B = null, X = dir, Y = Vec3.Cross(z, dir), Z = z, Origin = near.Position + sock + dir * 1.45f + Vec3.UnitY * 0.075f, Solid = false };
                    Place(p1, pl, 0, 0);
                }
                else
                {
                    Place(p1, PlanFor(new Vec3(x, 0.95f, Cn + 1.2f), new Vec3(0, 0, -1), p1)!, 0, 0);
                    var p2 = Junk("Plank", Plank, Wood, 14.0, new Vec3(x, 3, 9));
                    LabPlanks.Add(p2);
                    Place(p2, PlanFor(new Vec3(x, 0.95f, 1.0f), new Vec3(0, 0, -1), p2)!, 0, 0);
                }
                LabM["tapes"] = (long)Gs.TapeSys.Count;
                LabM["far_ok"] = far != null;
                Respawn(p, new Vec3(x, 1.3f, Cn + 2.5f));
                if (lab == "bridge_idle")
                    LabRun((6.0, Vec2.Zero, 0, "idle"));
                else
                    LabRun((0.5, Vec2.Zero, 0, "idle"), (4.0, new Vec2(0, -0.6f), 0, "walk"), (1.5, Vec2.Zero, 0, "stand"));
            }
            else if (lab == "bridge_place")
                Respawn(p, new Vec3((float)R.Lanes[0], 1.3f, Cn + 1.6f));
            else if (lab == "bridge_wall")
                Respawn(p, new Vec3(-2.0f, 1.3f, Cn + 4.5f));
            else if (lab == "bridge_wall_open")
            {
                S.WallT = R.WallClosed - 2.0;
                Respawn(p, new Vec3(-2.0f, 1.3f, Cn + 4.5f));
            }
            else if (lab == "bridge_wall_home")
            {
                S.WallT = R.WallOpenT - 3.0;
                S.WallOpen = true;
                S.WallY = (float)R.WallDownY;
                WallBody!.Position = new Vec3(0, S.WallY, 0);
                Respawn(p, new Vec3(3.0f, 1.3f, Cn + 1.8f));
                LabPlanks.Add(Junk("Plank", Plank, Wood, 14.0, p.Position + new Vec3(0, -0.6f, -0.9f), 0.4));
                for (int i = 0; i < 2; i++)
                {
                    int bt = 1 - i;   // Bot0 BLUE on the line, Bot1 RED at home
                    var at = bt == 1 ? new Vec3(0.3f, 1.3f, Cn + 6.0f) : new Vec3(-3.0f, 1.3f, Cn + 6.0f);
                    SpawnDummy(900 + i, "Bot" + i, bt, at);
                }
            }
            else if (lab == "bridge_1v1" || lab == "bridge_3v3" || lab == "bridge_bots")
            {
                TimeLeft = R.Round;
                int n = lab == "bridge_1v1" ? 1 : 3;
                BotOf(1).I = 0;
                LabBots.Add(1);
                for (int i = 0; i < n * 2 - 1; i++)
                {
                    int pid = 900 + i;
                    int t = i % 2 == 0 ? 1 : 0;
                    Teams[pid] = t;
                    SpawnDummy(pid, "Bot" + i, t, SpawnPoint(pid, i + 1));
                    BotOf(pid).I = TeamIds(t).Count - 1;
                    LabBots.Add(pid);
                }
                for (int t = 0; t < 2; t++)
                    if (Game.Entities.TryGetValue(S.Grills[t], out var g) && g is EntityBase gb)
                        gb.Mass = n == 1 ? 30f : 55f;
            }
        }

        /// <summary>:976-980 _stake_at.</summary>
        PropBody? StakeAt(Vec3 pos)
        {
            foreach (var kv in Game.Entities)
                if (kv.Value is PropBody e && e.Valid && e.Data.ContainsKey("sock") && new Vec2(e.Position.X - pos.X, e.Position.Z - pos.Z).Length() < 0.3f)
                    return e;
            return null;
        }

        void LabRun(params (double, Vec2, int, string)[] tl)
        {
            _tl = new List<(double, Vec2, int, string)>(tl);
            _tlI = 0;
            _tlT = 0.0;
        }

        /// <summary>mode.gd:706-718 lab_tick: this phase's input to the host; "" when no timeline (or it ended: report).</summary>
        string LabTimeline(double dt)
        {
            if (_tl.Count == 0)
                return "";
            if (_tlI >= _tl.Count)
            {
                LabReport();
                _tl.Clear();
                return "";
            }
            var st = _tl[_tlI];
            Game.Inputs[1] = F(st.M, st.B);
            _tlT += dt;
            if (_tlT >= st.Secs)
            {
                _tlI++;
                _tlT = 0.0;
            }
            return st.Name;
        }

        /// <summary>mode.gd:721-729 lab_report (rounding floats to 0.01; "_" keys dropped by the test's print).</summary>
        void LabReport()
        {
            if (LabDone)
                return;
            foreach (var k in new List<string>(LabM.Keys()))
                if (LabM[k] is double d)
                    LabM[k] = Math.Round(d, 2);
            LabDone = true;
        }

        /// <summary>:983-997 _lab_tick.</summary>
        void LabTick(double dt)
        {
            string lab = Lab;
            if (!lab.StartsWith("bridge", StringComparison.Ordinal) || LabDone || lab == "bridge_settings")
                return;
            _lt += dt;
            switch (lab)
            {
                case "bridge_place": LabPlace(); break;
                case "bridge_1v1": case "bridge_3v3": case "bridge_bots": LabSim(dt); break;
                case "bridge_wall": case "bridge_wall_open": case "bridge_wall_home": LabWall(); break;
                case "bridge_rules": LabRules(); break;
                default: LabMeasure(dt); break;
            }
        }

        /// <summary>:1006-1044 bridge_rules (review 3.4).</summary>
        void LabRules()
        {
            var me = Me;
            if (me == null)
                return;
            float Cn = (float)R.Canal;
            if (_rd == null)
            {
                _rd = SpawnDummy(950, "Jumper", 0, new Vec3((float)R.Lanes[0] + 1.5f, 1.3f, Cn + 6.0f));
                Respawn(me, new Vec3((float)R.Lanes[0], 1.2f, 0.0f));   // standing on top of RED's post
                _rd.Position = new Vec3((float)R.Lanes[0] + 1.5f, 1.0f, Cn + 3.5f);
                return;
            }
            // the jumper sprints at the drain from 3.5 m back and jumps at the edge: lands in the drain
            float jz = _rd.Position.Z;
            Game.Inputs[950] = F(new Vec2(0, -1), 16 | (jz < Cn + 0.4f && jz > Cn - 0.2f ? 1 : 0), new Vec3(0, 0, -1));
            LabM["jump_min_z"] = Math.Min(M("jump_min_z", 99.0), _rd.Position.Y > -0.5f ? jz : 99.0);
            LabM["jumper_dunked"] = S.Dunks.Get(950, 0) > 0;
            if (_lt > 1.2 && !LabM.Has("post_fell"))
                LabM["post_fell"] = S.Dunks.Get(1, 0) > 0 || me.Position.Y < -0.5f || me.Position.Z > Cn;
            var c = (EntityBase)Game.Entities[S.Coolers[0]];
            if (_lt > 0.5 && _lt < 0.55)
                c.Meta["grabbers"] = 1L;   // (as if held for a moment...)
            else if (_lt >= 0.55 && !LabM.Has("_thrown"))
            {
                LabM["_thrown"] = true;
                c.Meta["grabbers"] = 0L;   // (...then thrown hard across the drain)
                c.Velocity = new Vec3(0, 3.0f, -9.0f);
            }
            else if (LabM.Has("_thrown") && !LabM.Has("cooler_v_after"))
                LabM["cooler_v_after"] = (double)new Vec2(c.Velocity.X, c.Velocity.Z).Length();
            if (_lt > 1.5 && !LabM.Has("grill_kg"))
            {
                var g = (EntityBase)Game.Entities[S.Grills[0]];
                LabM["grill_kg"] = (double)g.Mass;
                g.Position = new Vec3(5.0f, 0.6f, Cn + 5.0f);   // on BLUE's half
                SyncEnts();
                R.CloseWall(S, Bodies(), Game.Rng);
                ApplyLog();
                LabM["grill_home_x"] = (double)g.Position.X;
            }
            if (_lt > 2.6)
            {
                S.Across[0] = 1;
                LabM["points_half_across"] = PointsOf(0);
                LabM["ok"] = MB("post_fell") && MB("jumper_dunked") && M("jump_min_z", 99) > -R.Canal
                    && M("cooler_v_after", 9) < 0.5 && Math.Abs(M("grill_kg", 0) - R.GrillSmall) < 0.1
                    && M("grill_home_x", 9) < 0.0 && Math.Abs(M("points_half_across", 0) - 0.5) < 0.01;
                LabReport();
            }
        }

        /// <summary>:1047-1063 _lab_measure.</summary>
        void LabMeasure(double dt)
        {
            string ph = LabTimeline(dt);
            if (ph == "")
                return;
            var me = Me;
            LabM["snaps"] = (long)Snaps;
            foreach (var j in Gs.TapeSys.TapeJoints())
                LabM["max_load"] = Math.Max(M("max_load", 0.0), j.Load);
            if (!LabM.Has("max_load"))
                LabM["max_load"] = 0.0;
            if (me != null)
            {
                LabM["min_z"] = Math.Min(M("min_z", 99.0), me.Position.Z);
                LabM["fell"] = MB("fell") || S.Dunks.Count > 0;
            }
            for (int i = 0; i < LabPlanks.Count; i++)
            {
                var pl = LabPlanks[i];
                if (pl == null || !pl.Valid)
                    continue;
                string k = "plank" + i + "_max_tilt";
                var up = Vec3.Transform(Vec3.UnitY, pl.Rotation);
                double tilt = Math.Acos(Math.Clamp(Vec3.Dot(Vec3.Normalize(up), Vec3.UnitY), -1f, 1f)) * 180.0 / Math.PI;
                LabM[k] = Math.Max(M(k, 0.0), tilt);
                LabM["plank" + i + "_min_y"] = Math.Min(M("plank" + i + "_min_y", 9.0), pl.Position.Y);
            }
        }

        static double AngleDeg(Vec3 a, Vec3 b) => Math.Acos(Math.Clamp(Vec3.Dot(Vec3.Normalize(a), Vec3.Normalize(b)), -1f, 1f)) * 180.0 / Math.PI;

        /// <summary>:1067-1121 _lab_place: grab a plank lying at your feet, aim over the canal, Use; then from the pier.</summary>
        void LabPlace()
        {
            var me = Me;
            if (me == null)
                return;
            float x = (float)R.Lanes[0];
            float Cn = (float)R.Canal;
            // First piece: aimed a bit off-axis on purpose (it should still snap straight). Second: from the pier.
            var aim = _labStep < 4 ? Vec3.Normalize(new Vec3(0.25f, -0.3f, -1)) : Vec3.Normalize(new Vec3(0.05f, -0.3f, -1));
            var m = Vec2.Zero;
            int b = 0;
            switch (_labStep)
            {
                case 0:
                    if (_lt > 0.5)
                    {
                        LabPlanks.Add(Junk("Plank", Plank, Wood, 14.0, me.Position + new Vec3(0, -0.6f, -0.9f), 0.4));
                        _labStep = 1;
                        _lt = 0;
                    }
                    break;
                case 1:
                case 4:
                    b = 2;
                    if (_lt > 1.0)
                    {
                        int k = _labStep / 3;
                        LabM["held" + k] = ReferenceEquals(me.GrabTarget, LabPlanks[LabPlanks.Count - 1]);
                        var gp = PlanFor(me.Position, aim, me.GrabTarget as PropBody);
                        LabM["ghost" + k + "_solid"] = gp != null && gp.Solid;
                        _labStep++;
                        _lt = 0;
                    }
                    break;
                case 2:
                case 5:
                    b = 2 | 8;
                    _labStep++;
                    _lt = 0;
                    break;
                case 3:
                {
                    var pl = LabPlanks[0];
                    LabM["p0_tapes"] = pl.Meta.TryGetValue("taped", out var tp) ? GdVar.Int(tp) : 0L;
                    LabM["p0_z"] = (double)pl.Position.Z;
                    LabM["p0_x_off"] = (double)(pl.Position.X - x);
                    LabM["p0_yaw_err"] = AngleDeg(Vec3.Transform(Vec3.UnitX, pl.Rotation), new Vec3(0, 0, -1));
                    LabM["p0_released"] = me.GrabTarget == null;
                    // walk out onto it, to the pier
                    m = new Vec2(0, -0.6f);
                    if (me.Position.Z < 1.0f)
                    {
                        Respawn(me, new Vec3(x, me.Position.Y, me.Position.Z));
                        LabPlanks.Add(Junk("Plank", Plank, Wood, 14.0, me.Position + new Vec3(0, -0.6f, -0.9f), 0.0));
                        _labStep = 4;
                        _lt = 0;
                    }
                    else if (_lt > 6.0)
                        LabFinish();
                    break;
                }
                case 6:
                {
                    if (_lt > 0.2 && M("p1_tapes", -1) < 0)
                    {
                        var pl = LabPlanks[1];
                        LabM["p1_tapes"] = pl.Meta.TryGetValue("taped", out var tp) ? GdVar.Int(tp) : 0L;
                        LabM["p1_z"] = (double)pl.Position.Z;
                        LabM["p1_x_off"] = (double)(pl.Position.X - x);
                        LabM["p1_yaw_err"] = AngleDeg(Vec3.Transform(Vec3.UnitX, pl.Rotation), new Vec3(0, 0, -1));
                    }
                    if (S.Dunks.Count > 0 && !LabM.Has("fell_at"))
                        LabM["fell_at"] = me.Position.ToString();
                    m = new Vec2(0, -0.6f);
                    LabM["max_x_drift"] = Math.Max(M("max_x_drift", 0.0), Math.Abs(me.Position.X - x));
                    LabM["min_z"] = Math.Min(M("min_z", 99.0), me.Position.Z);
                    if (me.Position.Z < -Cn - 1.0f || _lt > 5.0)
                        LabFinish();
                    break;
                }
            }
            Game.Inputs[1] = F(m, b, aim);
        }

        /// <summary>:1125-1180 _lab_wall.</summary>
        void LabWall()
        {
            var me = Me;
            if (me == null)
                return;
            var m = Vec2.Zero;
            int b = 0;
            float mx = me.Position.X;
            double wy = WallBody != null ? WallBody.Position.Y : 0.0;
            switch (Lab)
            {
                case "bridge_wall":
                    // Run at it, jumping, for 5 s.
                    m = new Vec2(1, 0);
                    b = GdMath.FMod(_lt, 0.8) < 0.4 ? 1 : 0;
                    LabM["max_x"] = Math.Max(M("max_x", -99.0), mx);
                    LabM["open"] = S.WallOpen;
                    LabM["wall_y"] = wy;
                    if (_lt > 5.0)
                        LabFinish();
                    break;
                case "bridge_wall_open":
                    if (S.WallOpen && !LabM.Has("opened_at"))
                        LabM["opened_at"] = _lt;
                    if (LabM.Has("opened_at"))
                    {
                        m = new Vec2(1, 0);
                        LabM["max_x"] = Math.Max(M("max_x", -99.0), mx);
                        if (_lt > M("opened_at", 0) + 1.5 && !LabM.Has("wall_y_1_5s"))
                        {
                            LabM["wall_y_1_5s"] = wy;
                            LabM["flags_left_s"] = (long)(WallBody!.NetFlags >> 8);
                        }
                    }
                    if (_lt > 7.0)
                        LabFinish();
                    break;
                case "bridge_wall_home":
                {
                    var b0 = Game.PlayersByPeer.TryGetValue(900, out var x0) ? x0 : null;
                    var b1 = Game.PlayersByPeer.TryGetValue(901, out var x1) ? x1 : null;
                    if (!S.WallOpen && !LabM.Has("closed_at"))
                        LabM["closed_at"] = _lt;
                    if (!LabM.Has("closed_at"))
                    {
                        b = 2;   // holding the plank on BLUE's half
                        LabM["me_holding"] = me.GrabTarget != null;
                    }
                    else
                    {
                        double since = _lt - M("closed_at", 0);
                        if (!LabM.Has("me_x"))
                        {
                            LabM["me_x"] = (double)mx;
                            LabM["me_z"] = (double)me.Position.Z;
                            LabM["me_holding_after"] = me.GrabTarget != null;
                            LabM["blue_bot_x"] = (double)(b0?.Position.X ?? 99f);
                            LabM["red_bot_x"] = (double)(b1?.Position.X ?? 99f);
                            LabM["sent_home"] = (long)S.SentHome.Count;
                        }
                        else if (since > 1.0)
                        {
                            // Back to the wall: try to get through again.
                            m = new Vec2(1, 0);
                            b = GdMath.FMod(_lt, 0.8) < 0.4 ? 1 : 0;
                            LabM["max_x_after"] = Math.Max(M("max_x_after", -99.0), mx);
                            if (!LabM.Has("wall_y_after"))
                                LabM["wall_y_after"] = wy;
                        }
                        if (since > 6.0)
                            LabFinish();
                    }
                    if (_lt > 12.0)
                        LabFinish();
                    break;
                }
            }
            Game.Inputs[1] = F(m, b, Vec3.Normalize(new Vec3(1, -0.2f, 0)));
        }

        /// <summary>:1183-1187 _lab_done.</summary>
        void LabFinish()
        {
            LabM["snaps"] = (long)Snaps;
            LabM["fell"] = S.Dunks.Count > 0;
            LabM["joints"] = (long)Gs.TapeSys.Count;
            LabReport();
        }

        // ---- bot round (:1192-1253)

        /// <summary>:1204-1222 _lab_sim: every player is a simple bot; note when each team's bridge is built.</summary>
        void LabSim(double dt)
        {
            for (int t = 0; t < 2; t++)
            {
                int need = TeamPlayers(t).Count == 1 ? 2 : 4;
                int built = 0;
                for (int i = 0; i < need; i++)
                    if (SlotFilled(t, Slots[i]))
                        built++;
                string key = "t" + t + "_built_at";
                if (built >= need && !LabM.Has(key))
                    LabM[key] = S.T;
            }
            foreach (int pid in LabBots)
            {
                if (!Game.PlayersByPeer.TryGetValue(pid, out var ip) || !(ip is PlayerBody p) || !p.Valid)
                    continue;
                Game.Inputs[pid] = Lab == "bridge_bots" ? (BotInput(pid, S.T) ?? F(Vec2.Zero, 0)) : BotThink(p, BotOf(pid), dt);
            }
            LabSimEnd();
        }

        /// <summary>:1225-1253 _lab_sim_end.</summary>
        void LabSimEnd()
        {
            if (LabDone)
                return;
            if (!(S.Winner >= 0 || TimeLeft == 0.0 || S.T > R.Round - 0.1))
                return;
            LabM["winner"] = (long)S.Winner;
            LabM["time"] = S.T;
            for (int t = 0; t < 2; t++)
            {
                LabM["t" + t + "_points"] = PointsOf(t);
                LabM["t" + t + "_across"] = (long)S.Across[t];
                long n = 0;
                foreach (int id in S.Junk)
                    if (Game.Entities.TryGetValue(id, out var e) && St(e) == 1 + t)
                        n++;
                LabM["t" + t + "_placed"] = n;
            }
            LabM["snaps"] = (long)Snaps;
            LabM["lost"] = (long)S.Lost;
            long falls = 0;
            foreach (var kv in S.Dunks)
                falls += kv.Value;
            LabM["falls"] = falls;
            if (Lab == "bridge_bots")
            {
                LabM["rips"] = (long)LabRips;
                LabM["ok"] = S.Winner >= 0 && LabM.Has("t0_built_at") && LabM.Has("t1_built_at") && S.Across[0] + S.Across[1] >= 3;
            }
            LabReport();
        }
    }
}
