using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>
    /// firefighters.gd:1108-1449 the headless labs, ported as written (gated on Lab = Net.lab): hose / hose_up (take a
    /// hose, spray a burning window out), molotov (lob one over the fence, a BLUE dummy hoses it out; the sound tally),
    /// fire_wall (never cross the fence; the crate's click / hold / team / full), fire_cat (the basket), fire_1v1 /
    /// fire_3v3 / fire_8v8 / fire_bots (bots play a round). The report is LabM (Godot lab_m); LabDone ends the test's
    /// loop (lab_report). The mode-side timeline (mode.gd lab_run / lab_tick) is a private copy, like Tape Bridge's.
    /// </summary>
    public sealed partial class FirefightersMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly List<PlayerBody> _labDummies = new List<PlayerBody>();
        readonly Dictionary<int, FireBot> _labBots = new Dictionary<int, FireBot>();
        readonly double[] _hoseS = { 0.0, 0.0 };
        string _labPhase = "";
        List<(double Secs, Vec2 M, int B, string Name)> _tl = new List<(double, Vec2, int, string)>();
        int _tlI;
        double _tlT;

        double M(string k, double dflt) => LabM.TryGetValue(k, out var v) && v != null ? GdVar.Float(v) : dflt;
        PlayerBody? Me => Game.PlayersByPeer.TryGetValue(1, out var p) ? p as PlayerBody : null;
        static double Snap(double v) => Math.Round(v * 100.0) / 100.0;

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
            Game.Inputs[1] = In(st.M, st.B);
            _tlT += dt;
            if (_tlT >= st.Secs)
            {
                _tlI++;
                _tlT = 0.0;
            }
            return st.Name;
        }

        /// <summary>mode.gd:721-729 lab_report (floats to 0.01; "_" keys dropped).</summary>
        void LabReport()
        {
            if (LabDone)
                return;
            foreach (var k in new List<string>(LabM.Keys()))
            {
                if (k.StartsWith("_", StringComparison.Ordinal))
                    LabM.Remove(k);
                else if (LabM[k] is double d)
                    LabM[k] = Snap(d);
            }
            LabDone = true;
        }

        /// <summary>:1121-1137 on_player_spawned: the hose labs' set-up (host only).</summary>
        public override void OnPlayerSpawned(IPlayer ip)
        {
            string lab = Lab;
            if (ip.PeerId != 1 || !(lab == "hose" || lab == "hose_up") || !(ip is PlayerBody p))
                return;
            bool upstairs = lab == "hose_up";
            Teams[1] = 0;
            p.Team = 0;
            int room = upstairs ? 4 : 1;
            Ignite(0, room, 0.8, 0);
            var stand = new Vec3(0, 1.3f, (float)R.FrontZ(0) + (upstairs ? 7.0f : 2.2f));
            Respawn(p, stand);
            p.Facing = new Vec3(0, 0, -1);
            ResetProp(HosesOf(0)[0], stand + new Vec3(0, -0.3f, -0.8f));
            LabM["fire_before"] = S.Fire[0][room];
            LabM["_start"] = stand;
            var z = Vec2.Zero;
            var fw = new Vec2(0, -1);
            LabRun((0.4, z, 0, "idle"), (0.3, fw * 0.05f, 8, "take"), (0.2, z, 0, "took"), (5.0, fw * 0.05f, 4, "spray"), (0.3, z, 8, "drop"), (0.3, z, 0, "dropped"));
        }

        /// <summary>:1140-1163 _lab_tick.</summary>
        void LabTick(double dt)
        {
            string lab = Lab;
            if (LabDone || lab == "")
                return;
            if (lab == "hose" || lab == "hose_up")
            {
                string ph = LabTimeline(dt);
                if (ph != "")
                {
                    var me = Me;
                    int room = lab == "hose_up" ? 4 : 1;
                    LabM["fire_now"] = S.Fire[0][room];
                    var h0 = HosesOf(0)[0];
                    if (ph == "spray")
                        LabM["held"] = HeldHose.TryGetValue(1, out var hh) && ReferenceEquals(hh, h0);
                    if (ph == "dropped")
                        LabM["held_after_drop"] = HeldHose.Has(1);
                    if (me != null && ph == "spray")
                    {
                        LabM["holder_pushed_m"] = (double)Vec3.Distance(me.Position, (Vec3)LabM["_start"]!);
                        LabM["spraying"] = h0.State >= 1;
                    }
                    if (S.Fire[0][room] <= 0.0 && !LabM.Has("out_after_s"))
                        LabM["out_after_s"] = S.T;
                }
            }
            else if (lab == "molotov")
                LabMolotov();
            else if (lab == "fire_wall")
                LabWall();
            else if (lab == "fire_cat")
                LabCat();
            else if (lab == "fire_1v1" || lab == "fire_3v3" || lab == "fire_8v8" || lab == "fire_bots")
                LabWar(dt);
        }

        /// <summary>:1166-1170 _dummy.</summary>
        PlayerBody Dummy(int pid, int t, Vec3 pos)
        {
            Teams[pid] = t;
            var hat = TeamCol[t];
            var d = (PlayerBody)Gs.SpawnAt("player", pos, Quat.Identity, new GdDict<string, object?>
            {
                ["peer"] = (long)pid, ["name"] = GdFormat.F("D%d", (long)(pid - 900)), ["color"] = PlayerBody.ColorData(hat), ["team"] = (long)t,
                ["hat"] = new List<object?> { (double)hat.R, (double)hat.G, (double)hat.B, (double)hat.A },
            });
            _labDummies.Add(d);
            return d;
        }

        /// <summary>:1176-1232 _lab_wall.</summary>
        void LabWall()
        {
            var me = Me;
            if (me == null || S.T < 0.3)
                return;
            if (_labPhase == "")
            {
                _labPhase = "run";
                Teams[1] = 0;
                me.Team = 0;
                Respawn(me, new Vec3(4, 1.3f, -3.0f));
                LabM["max_z"] = -99.0;
                LabM["crossed"] = false;
            }
            switch (_labPhase)
            {
                case "run":
                    // Sprint + jump at the fence for 4 s.
                    Game.Inputs[1] = In(new Vec2(0, 1), 16 | ((int)(S.T * 2.0) % 2 == 0 ? 1 : 0), new Vec3(0, 0, 1));
                    LabM["max_z"] = Math.Max(M("max_z", -99), me.Position.Z);
                    LabM["crossed"] = (bool)LabM["crossed"]! || me.Position.Z > 0.3f;
                    if (S.T > 4.3)
                    {
                        _labPhase = "stock";
                        Dummy(950, 0, R.CratePos(0) + new Vec3(0, 1.3f, 1.6f));
                        Ammo[950] = 0;
                        Dummy(951, 0, R.CratePos(0) + new Vec3(1.0f, 1.3f, 1.6f));
                        Respawn(me, new Vec3(4, 1.3f, -3.0f));
                        LabM["_stock_t"] = S.T;
                        LabM["_idle_until"] = S.T + 1.0;   // standing by the crate does nothing (no pads)
                    }
                    break;
                case "stock":
                    Game.Inputs[1] = In(Vec2.Zero, 0);
                    if (S.T < M("_idle_until", 0))
                    {
                        Game.Inputs[950] = In(Vec2.Zero, 0);
                        LabM["idle_ammo"] = Ammo.Get(950, 0);
                        LabM["_stock_t"] = S.T;
                        if (!LabM.Has("enemy_crate"))
                        {
                            // a BLUE player at RED's crate: refused (team)
                            WorldBtns.AimAt(951, "m|crate0");
                            Teams[951] = 1;
                            LabM["enemy_crate"] = WorldBtns.Press(951, "m", "crate0");
                            Teams[951] = 0;
                        }
                        return;
                    }
                    WorldBtns.AimAt(950, "m|crate0");
                    if (!LabM.Has("press"))
                    {
                        LabM["press"] = WorldBtns.Press(950, "m", "crate0");
                        LabM["after_click"] = Ammo.Get(950, 0);
                    }
                    Game.Inputs[950] = In(Vec2.Zero, 2);
                    if (Ammo.Get(950, 0) >= AmmoMax)
                    {
                        LabM["stock_full_s"] = Snap(S.T - M("_stock_t", 0));
                        LabM["ammo"] = Ammo[950];
                        LabM["full_press"] = WorldBtns.Press(950, "m", "crate0");
                        LabM["ok"] = !(bool)LabM["crossed"]! && (long)LabM["idle_ammo"]! == 0 && (string)LabM["press"]! == "" && (long)LabM["after_click"]! == 1
                            && (string)LabM["enemy_crate"]! == "team" && (string)LabM["full_press"]! == "disabled";
                        LabReport();
                    }
                    else if (S.T > 12.0)
                    {
                        LabM["ammo"] = Ammo.Get(950, 0);
                        LabM["ok"] = false;
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>:1237-1269 _lab_cat: a cat on the ground does nothing; one thrown into the basket is rescued.</summary>
        void LabCat()
        {
            var me = Me;
            if (me == null || S.T < 0.3)
                return;
            if (_labPhase == "")
            {
                _labPhase = "ground";
                Teams[1] = 0;
                me.Team = 0;
                S.Hp[0] = 80.0;
                S.Hp[1] = 80.0;
                _catT = 1e9;
                Respawn(me, new Vec3(Basket.X + 1.5f, 1.3f, -2.0f));
                LabM["_c"] = LabSpawnCat(new Vec3(Basket.X, 0.3f, -2.2f));
                LabM["_t0"] = S.T;
            }
            var c = LabM.TryGetValue("_c", out var cv) ? cv as PropBody : null;
            switch (_labPhase)
            {
                case "ground":
                    if (S.T - M("_t0", 0) > 1.5)
                    {
                        LabM["hp_after_ground"] = Snap(S.Hp[0]);
                        if (c != null)
                        {
                            Game.Despawn(c.Eid);
                            Cats.Remove(c.Eid);
                        }
                        var k = LabSpawnCat(new Vec3(Basket.X + 0.8f, Basket.Y + 1.2f, -0.9f));   // thrown in from RED's side
                        k.Velocity = new Vec3(-1.6f, 0.5f, 1.8f);
                        LabM["_c"] = k;
                        LabM["_t0"] = S.T;
                        _labPhase = "throw";
                    }
                    break;
                case "throw":
                    if (c == null || !c.Valid || !Cats.ContainsKey(c.Eid) || S.T - M("_t0", 0) > 3.0)
                    {
                        _labPhase = "done";
                        LabM["hp_after_basket"] = Snap(S.Hp[0]);
                        LabM["rescued"] = RescuedBy.Get(1, 0);
                        LabM["ok"] = Math.Abs(M("hp_after_ground", 0) - 80.0) < 0.01 && Math.Abs(S.Hp[0] - (80.0 + CatRepair)) < 0.01 && (long)LabM["rescued"]! == 1;
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>:1272-1277 _lab_spawn_cat.</summary>
        PropBody LabSpawnCat(Vec3 at)
        {
            var cat = (PropBody)Gs.SpawnAt("prop", at, Quat.Identity, new GdDict<string, object?>
            {
                ["parts"] = new List<object?> { new GdDict<string, object?> { ["size"] = L(0.45, 0.28, 0.25), ["color"] = C(new Rgba(1.0f, 0.6f, 0.2f)) } },
                ["mass"] = 4.0, ["fragility"] = 0.0, ["name"] = "Cat",
            });
            cat.Meta["last_toucher"] = 1L;
            Cats[cat.Eid] = new CatInfo { T = 5.0, Team = 0, Jumped = true, Landed = true };
            return cat;
        }

        /// <summary>:1280-1338 _lab_molotov.</summary>
        void LabMolotov()
        {
            var me = Me;
            if (me == null || S.T < 0.3)
                return;
            if (_labPhase == "")
            {
                _labPhase = "throw";
                Teams[1] = 0;
                me.Team = 0;
                Respawn(me, new Vec3(0, 1.3f, -1.5f));
                Ammo[1] = 1;
                Dummy(900, 1, new Vec3(0, 1.3f, (float)R.FrontZ(1) - 2.2f));
                LabM["target_room"] = 1L;
            }
            var dummy = _labDummies[0];
            var a = ThrowAim(me.Position, R.Slot(1, 1));
            switch (_labPhase)
            {
                case "throw":
                {
                    int b = S.T > 1.0 ? 4 : 0;
                    if (Ammo.Get(1, 0) == 0)
                    {
                        _labPhase = "fly";
                        LabM["thrown_at_s"] = Snap(S.T);
                    }
                    Game.Inputs[1] = In(Vec2.Zero, b, a);
                    Game.Inputs[900] = In(Vec2.Zero, 0, new Vec3(0, 0, 1));
                    break;
                }
                case "fly":
                    Game.Inputs[1] = In(Vec2.Zero, 0, a);
                    if (S.Fire[1][1] > 0.0)
                    {
                        LabM["lit_room"] = 1L;
                        LabM["lit_after_s"] = Snap(S.T - M("thrown_at_s", 0));
                        LabM["over_fence"] = true;
                        _labPhase = "hose";
                        ResetProp(HosesOf(1)[0], dummy.Position + new Vec3(0, -0.3f, 0.8f));   // the BLUE dummy takes a hose (Use)
                    }
                    else if (S.T > 6.0)
                    {
                        LabM["lit_room"] = -1L;
                        for (int t = 0; t < 2; t++)
                            for (int i = 0; i < 6; i++)
                                if (S.Fire[t][i] > 0.0)
                                    LabM["lit_room"] = (long)(t * 10 + i);
                        LabReport();
                    }
                    break;
                case "hose":
                {
                    double since = S.T - M("thrown_at_s", 0) - M("lit_after_s", 0);
                    int b = since < 0.3 ? 8 : (since > 0.6 ? 4 : 0);
                    var h = HeldHose.TryGetValue(900, out var hh) ? hh : null;
                    var aim = h != null ? HoseAim(dummy, R.Slot(1, 1)) : new Vec3(0, 0, 1);
                    Game.Inputs[900] = In(Vec2.Zero, b, aim);
                    LabM["peak_fire"] = Math.Max(M("peak_fire", 0.0), S.Fire[1][1]);
                    if (S.Fire[1][1] <= 0.0)
                    {
                        LabM["out_after_s"] = Snap(since);
                        LabM["blue_hp"] = HpPct(1);
                        LabM["put_out_by_dummy"] = S.PutOut.Get(900, 0);
                        LabSfx();
                        LabReport();
                    }
                    else if (S.T > 20.0)
                    {
                        LabM["blue_hp"] = HpPct(1);
                        LabSfx();
                        LabReport();
                    }
                    break;
                }
            }
        }

        /// <summary>:1342-1344 _lab_sfx: the throw whoosh and the bottle breaking (the mode's own tally: the sound system
        /// is a stub).</summary>
        void LabSfx()
        {
            LabM["sfx"] = new GdDict<string, object?> { ["whoosh"] = SfxTally.Get("whoosh", 0), ["molotov"] = SfxTally.Get("molotov", 0) };
            LabM["ok"] = SfxTally.Get("whoosh", 0) >= 1 && SfxTally.Get("molotov", 0) >= 1;
        }

        /// <summary>:1362-1406 _lab_war: the host and per * 2 - 1 dummies, all driven by the lab brain (fire_bots: bot_input).</summary>
        void LabWar(double dt)
        {
            var me = Me;
            if (me == null || S.T < 0.3)
                return;
            string lab = Lab;
            if (_labBots.Count == 0)
            {
                Teams[1] = 0;
                me.Team = 0;
                int per = lab == "fire_1v1" ? 1 : (lab == "fire_8v8" ? 8 : 3);
                var all = new List<PlayerBody> { me };
                for (int k = 0; k < per * 2 - 1; k++)
                {
                    int pid = 901 + k;
                    int t = k % 2 == 0 ? 1 : 0;
                    all.Add(Dummy(pid, t, SpawnPoint(pid, k) + Vec3.UnitY * 0.3f));
                }
                var n = new[] { 0, 0 };
                foreach (var p in all)
                {
                    var bot = new FireBot { P = p, K = n[p.Team], AimErr = Game.Rng.RandfRange(-0.04, 0.04), Lab = true };
                    _labBots[p.PeerId] = bot;
                    n[p.Team] += 1;
                }
                LabM["players"] = (long)all.Count;
            }
            foreach (var kv in _labBots)
            {
                var bot = kv.Value;
                if (bot.P == null || !bot.P.Valid)
                    continue;
                if (lab == "fire_bots")   // the networked-bot brain (bot_input, docs/designs/bots.md)
                {
                    if (BotInput(kv.Key, S.T) is InputFrame f)
                        Game.Inputs[kv.Key] = f;
                    continue;
                }
                var inp = BrainInput(bot, dt);
                bot.Lb = (int)inp.Held;
                Game.Inputs[kv.Key] = inp;
            }
            LabM["red_hp"] = HpPct(0);
            LabM["blue_hp"] = HpPct(1);
        }

        static long Sum(GdDict<int, long> d)
        {
            long n = 0;
            foreach (var kv in d)
                n += kv.Value;
            return n;
        }

        long PerTeam(GdDict<int, long> d, int t)
        {
            long n = 0;
            foreach (var kv in d)
                if (Teams.Get(kv.Key, -1) == t)
                    n += kv.Value;
            return n;
        }

        /// <summary>:1410-1449 _lab_war_end: after the whole tick, so a house burning down this tick counts.</summary>
        void LabWarEnd()
        {
            if (_labBots.Count == 0 || LabDone)
                return;
            string lab = Lab;
            if (!(IsOver() || S.T > R.RoundTime + 2.0))
                return;
            LabM["red_hp"] = HpPct(0);
            LabM["blue_hp"] = HpPct(1);
            LabM["t"] = Math.Round(S.T * 10.0) / 10.0;
            int w = Winner();
            LabM["winner"] = w >= 0 ? TeamNameOf(w) : "DRAW";
            LabM["burned"] = S.Burned == 2 ? "BOTH" : (S.Burned >= 0 ? TeamNameOf(S.Burned) : "none");
            LabM["hoses"] = new List<object?> { (long)HosesOf(0).Count, (long)HosesOf(1).Count };
            LabM["stocked"] = Sum(Stocked);
            LabM["thrown_red"] = PerTeam(Thrown, 0);
            LabM["thrown_blue"] = PerTeam(Thrown, 1);
            LabM["out_red"] = PerTeam(S.PutOut, 0);
            LabM["out_blue"] = PerTeam(S.PutOut, 1);
            LabM["hose_s_red"] = Math.Round(_hoseS[0] * 10.0) / 10.0;
            LabM["hose_s_blue"] = Math.Round(_hoseS[1] * 10.0) / 10.0;
            LabM["hits_red"] = (long)S.Hits[0];
            LabM["hits_blue"] = (long)S.Hits[1];
            LabM["hosed_flat"] = Sum(Hosed);
            LabM["smashed"] = Sum(Smashed);
            LabM["torched"] = Sum(S.Torched);
            LabM["cats_saved"] = Sum(RescuedBy);
            bool crossed = false;
            foreach (var ip in Players())
                crossed = crossed || (ip.Team >= 0 && ip.Position.Z * F(ip.Team) > 0.4f);
            LabM["crossed"] = crossed;
            int per = lab == "fire_1v1" ? 1 : (lab == "fire_8v8" ? 8 : 3);
            int hc = R.HoseCount(per);
            LabM["ok"] = !crossed && (long)LabM["stocked"]! > 0 && HosesOf(0).Count == hc && HosesOf(1).Count == hc;
            if (lab == "fire_bots")
            {
                // both teams throw, both put fires out, both hose; the cat run is tried when cats land
                LabM["cat_throws"] = (long)LabCatTries;
                LabM["ok"] = !crossed && (long)LabM["thrown_red"]! >= 4 && (long)LabM["thrown_blue"]! >= 4
                    && (long)LabM["out_red"]! + (long)LabM["out_blue"]! >= 2 && M("hose_s_red", 0) > 3.0 && M("hose_s_blue", 0) > 3.0;
            }
            LabReport();
        }
    }
}
