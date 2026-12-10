using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using SB = SmuckoDome.Core.Modes.NeighborSiege.SiegeBots;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd's other labs (cards P4-NS-14..18): siege_ride / siege_load / siege_toilet (_lab_shot 2127: a
    /// teammate gunner fires a rider, a hand-loaded melon, THE TOILET), siege_fort (_lab_fort 2270), siege_hut (2314),
    /// siege_catch (1980), siege_home (2328), siege_robot (2366), siege_tower (2385), siege_upgrade (2432),
    /// siege_buttons (2481), siege_1v1 / siege_3v3 (_lab_match 2652), siege_bots (2737); and bot_input over Core
    /// <see cref="SiegeBots"/> through an <see cref="ISiegeBrain"/> on BotRules (bot_brain.gd).
    /// </summary>
    public sealed partial class NeighborSiegeMode : ISiegeBrain
    {
        PlayerBody? _labDummy;
        EntityBase? _labPiece;
        double _labGo;
        readonly List<PlayerBody> _labBots = new List<PlayerBody>();
        readonly GdDict<string, object?> _lb = new GdDict<string, object?>();
        readonly Dictionary<int, bool> _botAimed = new Dictionary<int, bool>();
        double[] _labBuildT = { 0.0, 0.0 };

        static long LI(GdDict<string, object?> d, string k) => d.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0;
        static double LD(GdDict<string, object?> d, string k, double dflt = 0.0) => d.TryGetValue(k, out var v) && v != null && !(v is string) ? Convert.ToDouble(v) : dflt;
        static string LS(GdDict<string, object?> d, string k) => d.TryGetValue(k, out var v) ? v?.ToString() ?? "" : "";
        static bool LB(GdDict<string, object?> d, string k) => d.TryGetValue(k, out var v) && v is bool b && b;

        static InputFrame In(Vec2 m, int b, Vec3? a = null) => new InputFrame { Move = m, Held = (Buttons)b, Aim = a ?? new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };

        PlayerBody SpawnLabPlayer(int pid, Vec3 at, string name, int team)
        {
            Teams[pid] = team;
            var c = TeamCol[team];
            return (PlayerBody)Gs.SpawnAt("player", at, Quat.Identity, new GdDict<string, object?>
            {
                ["peer"] = (long)pid, ["name"] = name, ["color"] = L(0.5, 0.5, 0.5), ["team"] = (long)team, ["hat"] = L(c),
            });
        }

        int FreeSlotCount(int t)
        {
            int n = 0;
            for (int k = 0; k < R.Slots.Length; k++)
            {
                var s = S.Slots[t][k];
                if (s == null || !s.HasSlot || EntOf(s.Eid) == null) n++;
            }
            return n;
        }

        void LabFullHut(int t)
        {
            foreach (var kind in new[] { "door", "box", "mattress", "door", "box", "box", "box", "plank" })
                Snap(Piece(t, kind, R.TowerPos(t) + new Vec3(0, 5, 5)), t);
        }

        partial void LabMoreImpl(double dt, PlayerBody me)
        {
            switch (Lab)
            {
                case "siege_1v1": case "siege_3v3": LabMatch(dt, me); break;
                case "siege_bots": LabBotsMatch(me); break;
                case "siege_buttons": LabButtons(me); break;
                case "siege_robot": LabRobot(); break;
                case "siege_fort": LabFort(me); break;
                case "siege_hut": LabHut(); break;
                case "siege_home": LabHome(me); break;
                case "siege_tower": LabTower(); break;
                case "siege_upgrade": LabUpgrade(me); break;
                case "siege_catch": LabCatch(); break;
                case "siege_settings": break;
                default: LabShot(me); break;
            }
        }

        // ------------------------------------------------------------------ siege_ride / siege_load / siege_toilet (2127-2205)

        void LabShot(PlayerBody me)
        {
            var c = S.Cats[0];
            if (_labDummy == null)
            {
                S.BuildT = 0.0;
                Teams[1] = 0;
                me.Team = 0;
                _labDummy = SpawnLabPlayer(900, R.SeatPos(0) + new Vec3(0, 0.9f, 0), "Dummy", 0);
                c.Gunner = 900;
                c.Tgt = R.ClampTgt(0, R.TowerPos(1));
                AimAtTgt(0);
                _loadT[0] = 99.0;   // (no auto-loading: these labs load by hand)
                var bucket = R.RestBucket(0, R.Yaw(S, 0));
                switch (Lab)
                {
                    case "siege_ride":
                        _labPhase = 10;   // climb in once the arm has turned
                        _labGo = 99.0;
                        break;
                    case "siege_load":
                        _labProj = Ammo(0, "melon", false, me.Position);
                        Respawn(me, bucket + new Vec3((float)(-R.F(0) * 1.6), 1.0f, 0.8f));
                        ResetProp((PropBody)_labProj, me.Position + new Vec3(0, 0, -0.7f));
                        _labGo = 99.0;
                        break;
                    case "siege_toilet":
                        S.Money[0] = 60.0;
                        Respawn(me, WorldBtns.SpotFor(R.BKey("shop.0.3")));
                        LabFullHut(1);
                        LabM["hut_pieces"] = R.Slots.Length - FreeSlotCount(1);
                        _labGo = 99.0;
                        break;
                }
                return;
            }
            if (!R.AimSettled(S, 0))
                return;   // (let the turntable turn first: it carries the bucket round)
            int b = 0;
            if (_labPhase == 10)
            {
                Respawn(me, R.RestBucket(0, R.Yaw(S, 0)) + new Vec3(0, 0.9f, 0));
                _labProj = me;
                _labPhase = 11;
                _labGo = S.Clock + 1.2;
            }
            if (Lab == "siege_load" && _labPhase < 3)
            {
                // Hand over the melon, then Use by the bucket.
                if (_labPhase == 0)
                {
                    me.DoGrab(_labProj!);   // (handed over: no button)
                    _labPhase = 1;
                }
                else if (_labPhase == 1)
                {
                    b = 8;
                    _labPhase = 2;
                }
                else if (!LabM.ContainsKey("_waited"))
                    LabM["_waited"] = true;   // (one tick for the physics to see it in the bucket)
                else
                {
                    LabM["loaded"] = Bucket(0, R.Yaw(S, 0)).Contains(_labProj!);
                    LabM["holding"] = me.GrabTarget != null;
                    _labPhase = 3;
                    _labGo = S.Clock + 1.0;
                }
                Game.Inputs[1] = In(Vec2.Zero, b);
            }
            if (Lab == "siege_toilet" && _labPhase == 0)
            {
                LabM["buy"] = WorldBtns.Press(1, "m", "shop.0.3");   // THE TOILET's BUY button (server path)
                _labPhase = 1;
                return;
            }
            if (Lab == "siege_toilet" && _labPhase == 1)
            {
                LabM["money_left"] = (long)S.Money[0];
                foreach (var e in Bucket(0, R.Yaw(S, 0)))
                    if (e.Meta.TryGetValue("boom", out var bk) && (string?)bk == "toilet")
                        _labProj = e;
                LabM["toilet_in_bucket"] = _labProj != null;
                _labPhase = 2;
                _labGo = S.Clock + 1.0;
            }
            bool jump = S.Clock > _labGo && S.Clock < _labGo + 0.05;
            Game.Inputs[900] = In(Vec2.Zero, jump ? 1 : 0);
            if (Lab == "siege_load" && _labPhase >= 3 && _labFired > 0.0 && !LabM.ContainsKey("melon_burst"))
                if (_labProj == null || !_labProj.Valid || IsDead(_labProj.Eid))
                    LabM["melon_burst"] = true;
            if (Lab == "siege_toilet" && _labFired > 0.0)
                LabM["hut_left"] = R.Slots.Length - FreeSlotCount(1);
            if (Lab == "siege_ride" && _labFired > 0.0)
            {
                LabM["rider_flew"] = LB(LabM, "rider_flew") || me.Position.X > 0.0f || me.Position.Y > 3.0f;
                LabM["rider_home"] = me.Position.X < 0.0f;
                if (S.Clock - _labFired > 3.0)
                {
                    LabM["tower_dmg"] = GdMath.Snapped(R.TowerHp - S.Hp[1], 0.1);
                    LabReport();
                    _labFired = 1e9;
                }
                return;
            }
            if (_labProj != null && _labProj.Valid && !IsDead(_labProj.Eid))
                LabTrack(0);
            else if (_labFired < 0.0 && c.Swing > 0.0)
                _labFired = S.Clock;
            if (Lab == "siege_load" && _labFired > 0.0 && !LabM.ContainsKey("flight_s") && LB(LabM, "melon_burst"))
                LabM["flight_s"] = Snap2(S.Clock - _labFired);
            LabDoneCheck(0);
        }

        // ------------------------------------------------------------------ siege_fort / siege_hut (2229-2324)

        /// <summary>neighbor_siege.gd:2229-2240 _lab_red_gunner: a RED gunner (900) on the post, aimed at BLUE, no reload.</summary>
        void LabRedGunner()
        {
            var c = S.Cats[0];
            S.BuildT = 0.0;
            _labDummy = SpawnLabPlayer(900, R.SeatPos(0) + new Vec3(0, 0.9f, 0), "Gunner", 0);
            c.Gunner = 900;
            c.Tgt = R.ClampTgt(0, R.TowerPos(1));
            AimAtTgt(0);
            _loadT[0] = 99.0;
            foreach (var e in Bucket(0, R.Yaw(S, 0)))
                if (e is PropBody pe) ResetProp(pe, R.Yard(0, new Vec2(12.0f, 0.0f), 0.5));
        }

        /// <summary>neighbor_siege.gd:2244-2266 _lab_volley: RED fires `kind` at BLUE's tower n times; dmg per shot.</summary>
        bool LabVolley(string kind, int n)
        {
            var c = S.Cats[0];
            Game.Inputs[900] = In(Vec2.Zero, 0);
            if (!R.AimSettled(S, 0))
                return false;
            int shotsN = (int)LI(LabM, "shots");
            if (c.Cd <= 0.0 && c.Swing <= 0.0 && S.Hp[1] > 0.0 && shotsN < n)
            {
                if (Bucket(0, R.Yaw(S, 0)).Count == 0)
                {
                    Ammo(0, kind, false, R.RestBucket(0, R.Yaw(S, 0)) + new Vec3(0, 0.6f, 0));
                    return false;
                }
                if (LabM.ContainsKey("_hp_before"))
                    LabList("dmg").Add(GdMath.Snapped(LD(LabM, "_hp_before") - S.Hp[1], 0.1));
                LabM["_hp_before"] = S.Hp[1];
                Game.Inputs[900] = In(Vec2.Zero, 1);
                LabM["shots"] = (long)(shotsN + 1);
                LabM["_shot_t"] = S.Clock;
                return false;
            }
            bool done = (shotsN >= n || S.Hp[1] <= 0.0) && S.Clock - LD(LabM, "_shot_t") > 4.5;
            if (done && LabM.ContainsKey("_hp_before"))
            {
                LabList("dmg").Add(GdMath.Snapped(LD(LabM, "_hp_before") - S.Hp[1], 0.1));
                LabM.Remove("_hp_before");
            }
            return done;
        }

        List<object?> LabList(string k)
        {
            if (!(LabM.TryGetValue(k, out var v) && v is List<object?> l))
                LabM[k] = l = new List<object?>();
            return l;
        }

        /// <summary>neighbor_siege.gd:2270-2310 _lab_fort: BLUE builds by hand (Use, and a drop), then RED shells it.</summary>
        void LabFort(PlayerBody me)
        {
            var home = R.TowerPos(1);
            if (_labDummy == null)
            {
                Teams[1] = 1;
                me.Team = 1;
                LabRedGunner();
                Respawn(me, home + new Vec3(-1.0f, 0.3f, 2.6f));
                me.Facing = new Vec3(0, 0, 1);   // (beside the hut, toward the middle of the yard)
                _labPhase = 0;
                return;
            }
            int b = 0;
            if (_labPhase < 8)
            {
                // Even phases: a piece appears in my hands. Odd: Use (or, for the last one, let go).
                var kinds = new[] { "door", "box", "mattress", "box" };
                int n = _labPhase / 2;
                if (_labPhase % 2 == 0)
                {
                    me.Facing = new Vec3(0, 0, 1);
                    _labPiece = Piece(1, kinds[n], me.Position + me.Facing * 0.9f + new Vec3(0, 0.3f, 0));
                    me.DoGrab(_labPiece);
                }
                else if (n < 3)
                    b = 8;
                else
                {
                    me.Release();
                    ResetProp((PropBody)_labPiece!, home + new Vec3(-1.0f, 0.2f, 1.7f));   // (carried up and just dropped)
                }
                _labPhase++;
                Game.Inputs[1] = In(Vec2.Zero, b);
                return;
            }
            if (_labPhase == 8)
            {
                Respawn(me, SpawnPoint(1, 0));
                _labPhase = 9;
                return;
            }
            if (_labPhase == 9)
            {
                LabM["hut_pieces"] = (long)(R.Slots.Length - FreeSlotCount(1));
                LabM["dropped_snapped"] = _labPiece != null && Pieces.TryGetValue(_labPiece.Eid, out var lps) && lps.HasSlot;
                _labPhase = 10;
            }
            Game.Inputs[1] = In(Vec2.Zero, 0);
            if (LabVolley("block", 6) || S.Clock > 60.0)
            {
                LabM["hut_left"] = (long)(R.Slots.Length - FreeSlotCount(1));
                LabM["wrecks"] = S.Wrecks.Get(900, 0);
                LabM["hp"] = GdMath.Snapped(S.Hp[1], 0.1);
                LabReport();
            }
        }

        /// <summary>neighbor_siege.gd:2314-2324 _lab_hut: a full hut, then 8 recliners.</summary>
        void LabHut()
        {
            if (_labPhase == 0)
            {
                LabRedGunner();
                LabFullHut(1);
                LabM["hut_pieces"] = (long)(R.Slots.Length - FreeSlotCount(1));
                _labPhase = 1;
                return;
            }
            if (LabVolley("recliner", 8) || S.Clock > 70.0)
            {
                LabM["hut_left"] = (long)(R.Slots.Length - FreeSlotCount(1));
                LabM["hp"] = GdMath.Snapped(S.Hp[1], 0.1);
                LabReport();
            }
        }

        // ------------------------------------------------------------------ siege_catch (1980-2025)

        PlayerBody? _lcRipper, _lcCatcher;
        double _lcT0;
        readonly HashSet<string> _lcDone = new HashSet<string>();

        void LabCatch()
        {
            if (_lcRipper == null)
            {
                Snap(Piece(0, "box", R.TowerPos(0) + new Vec3(-3.0f, 0.6f, 2.0f)), 0, 0);   // the front roof (out of reach)
                var piece = Piece(0, "box", R.TowerPos(0) + new Vec3(-3.0f, 0.6f, 0.0f));
                Snap(piece, 0, 0);   // the front wall
                _labPiece = piece;
                var tp = R.TowerPos(0);
                var stand = new Vec3((float)(tp.X + R.F(0) * 1.9), 1.0f, tp.Z);   // (in front of the hut)
                _lcRipper = SpawnLabPlayer(960, stand, "Ripper", 0);
                _lcCatcher = SpawnLabPlayer(961, new Vec3(-6.0f, 1.0f, 4.0f), "Catcher", 0);
                _lcT0 = S.Clock;
                LabM["snapped"] = Pieces[piece.Eid].HasSlot;
                return;
            }
            double e = S.Clock - _lcT0;
            var pc = _labPiece;
            var rp = _lcRipper;
            var cp = _lcCatcher!;
            var to = pc != null && pc.Valid ? pc.Position - rp.Position : Vec3.UnitX;
            Game.Inputs[960] = In(Vec2.Zero, e > 0.3 && e < 1.4 ? 2 : 0, Vec3.Normalize(to));
            var face = new Vec3(1, 0, 0);
            bool away = e > 1.75 && e < 2.1;
            Game.Inputs[961] = In(Vec2.Zero, e > 1.45 ? 2 : 0, away ? -face : face);
            if (e > 1.2 && !_lcDone.Contains("rip"))
            {
                _lcDone.Add("rip");
                LabM["rip_unslotted"] = pc != null && pc.Valid && !Pieces[pc.Eid].HasSlot;
                LabM["rip_held"] = ReferenceEquals(rp.GrabTarget, pc);
                LabM["rip_dist"] = pc != null && pc.Valid ? Snap2(Vec3.Distance(rp.Position, pc.Position)) : -1.0;
            }
            foreach (var (at, key, kind) in new[] { (1.6, "caught_facing", "block"), (2.0, "caught_away", "block"), (2.4, "melon_burst", "melon") })
            {
                if (e > at && !_lcDone.Contains(key))
                {
                    _lcDone.Add(key);
                    if (cp.GrabTarget != null)
                        cp.Release();
                    var bb = (EntityBase)Gs.SpawnAt("prop", cp.Position + face * 0.8f + Vec3.UnitY * 0.3f, Quat.Identity, new GdDict<string, object?>
                    {
                        ["size"] = L(0.45, 0.3, 0.3), ["mass"] = 6.0, ["name"] = "", ["fragility"] = 0.0,
                        ["parts"] = new List<object?> { P(("size", L(0.45, 0.3, 0.3)), ("color", L(0.6, 0.6, 0.6))) },
                    });
                    Pieces[bb.Eid] = new SgPiece { Eid = bb.Eid, Data = new SgData { Size = new Vec3(0.45f, 0.3f, 0.3f) } };
                    if (kind == "melon")
                        bb.Meta["boom"] = "melon";
                    bb.Velocity = -face * 10.0f;
                    bool got = Defend(bb, 1);
                    LabM[key] = got && (kind != "melon" || !bb.Valid || IsDead(bb.Eid));
                    if (kind == "melon")
                        LabM["catcher_knocked"] = cp.Knocked > 0.0;
                }
            }
            if (e > 2.6)
            {
                LabM["ok"] = LB(LabM, "snapped") && LB(LabM, "rip_unslotted") && LB(LabM, "rip_held") && LB(LabM, "caught_facing")
                    && !LB(LabM, "caught_away") && LB(LabM, "melon_burst") && LB(LabM, "catcher_knocked");
                LabReport();
            }
        }

        // ------------------------------------------------------------------ siege_home / siege_robot / siege_tower (2328-2428)

        void LabHome(PlayerBody me)
        {
            if (_labPhase == 0)
            {
                S.BuildT = 0.0;
                Teams[1] = 0;
                me.Team = 0;
                Respawn(me, SpawnPoint(1, 0));
                LabM["back_s"] = new List<object?>();
                _labPhase = 1;
                _labGo = S.Clock + 0.5;
                return;
            }
            LabM["max_x"] = Math.Max(LD(LabM, "max_x", -99.0), Snap2(me.Position.X));
            if (LabM.ContainsKey("_placed") && me.Position.X < 0.0f)
            {
                LabList("back_s").Add(Snap2(S.Clock - LD(LabM, "_placed")));
                LabM.Remove("_placed");
            }
            if (S.Clock < _labGo)
                return;
            var tw = R.TowerPos(1) + Vec3.UnitY * 1.0f;
            switch (_labPhase)
            {
                case 1:   // standing in their yard, sprinting at the tower
                    Respawn(me, tw + new Vec3(-1.8f, 0.2f, 0));
                    me.Velocity = new Vec3(7.0f, 0, 0);
                    LabM["_placed"] = S.Clock;
                    break;
                case 2:   // flung hard at the fence from our own yard
                    Respawn(me, new Vec3(-2.5f, 1.5f, tw.Z));
                    me.Velocity = new Vec3(10.0f, 9.0f, 0);
                    break;
                case 3:   // already over it, mid-air, on a line onto the tower
                    Respawn(me, new Vec3(2.0f, 5.0f, tw.Z));
                    me.Velocity = R.VelTo(me.Position, tw) * 0.9f;
                    LabM["_placed"] = S.Clock;
                    break;
                case 4:
                    LabM["sent_home"] = S.SentHome.Get(1, 0);
                    LabM["tower_hp"] = S.Hp[1];
                    LabReport();
                    return;
            }
            _labPhase++;
            _labGo = S.Clock + 2.0;
        }

        void LabRobot()
        {
            if (_labProj == null)
            {
                S.BuildT = 0.0;
                var g = R.TowerPos(1);
                _labProj = Ammo(0, "robot", false, new Vec3(g.X - 4.0f, 0.5f, g.Z - 3.0f));
                LabM["start_dist"] = (double)new Vec2(4, 3).Length();
            }
            else
            {
                if (RobotDmgSum[0] > 0.0 && !LabM.ContainsKey("first_bonk"))
                    LabM["first_bonk"] = Snap2(S.Clock);
                if (S.Clock > RobotWind + 2.0)
                {
                    LabM["robot_dmg"] = RobotDmgSum[0];
                    LabM["tower_hp"] = GdMath.Snapped(S.Hp[1], 0.1);
                    LabReport();
                }
            }
        }

        static readonly string[] LabKinds = { "flamingo", "melon", "tire", "bowling", "block", "recliner", "toilet" };

        void LabTower()
        {
            if (_labPhase == 0)
            {
                S.BuildT = 0.0;
                _labDummy = SpawnLabPlayer(900, SpawnPoint(900, 1), "Thrower", 0);
                LabM["dmg"] = new GdDict<string, object?>();
                _labPhase = 1;
                _labGo = S.Clock + 0.5;
                return;
            }
            if (S.Clock < _labGo)
                return;
            var tc = R.TowerPos(1) + Vec3.UnitY * 1.1f;
            int i = _labPhase - 1;
            var dm = (GdDict<string, object?>)LabM["dmg"]!;
            if (i > 0 && i <= LabKinds.Length)
                dm[LabKinds[i - 1]] = GdMath.Snapped(LD(LabM, "_hp_before") - S.Hp[1], 0.1);
            if (i < LabKinds.Length)
            {
                S.Hp[1] = R.TowerHp;
                LabM["_hp_before"] = S.Hp[1];
                var from = tc + new Vec3((float)(-R.F(1) * 3.0), 0.3f, 0);
                var e = Ammo(0, LabKinds[i], false, from);
                e.Meta["last_toucher"] = 900L;
                X(e.Eid).WasHeld = true;   // (so specials go off as if thrown)
                e.Velocity = Vec3.Normalize(tc - from) * 14.0f;
                e.LastV = e.Velocity;
                _labPhase++;
                _labGo = S.Clock + 1.5;
                return;
            }
            switch (_labPhase)
            {
                case 8:   // what the clients read
                {
                    Rules(() => R.SyncFlags(S));
                    PushFlags();
                    LabM["synced_hp"] = (long)((Base[1]!.NetFlags >> 18) & 255);
                    LabM["hp"] = (long)GdMath.CeilI(S.Hp[1]);
                    S.Hp[1] = 5.0;
                    var from = tc + new Vec3((float)(-R.F(1) * 3.0), 0.3f, 0);
                    var e = Ammo(0, "block", false, from);
                    e.Meta["last_toucher"] = 900L;
                    e.Velocity = Vec3.Normalize(tc - from) * 14.0f;
                    _labPhase = 9;
                    _labGo = S.Clock + 1.5;
                    break;
                }
                case 9:
                    LabM["winner"] = S.Winner >= 0 ? TeamNames[S.Winner] : "-";
                    LabM["collider_off"] = TowerCol[1]?.GetComponent<UnityEngine.Collider>() is UnityEngine.Collider tcol && !tcol.enabled;
                    LabM["final_blow"] = S.Damage.Has(900);
                    LabReport();
                    break;
            }
        }

        // ------------------------------------------------------------------ siege_upgrade / siege_buttons (2432-2603)

        void LabUpgrade(PlayerBody me)
        {
            if (_labPhase == 0)
            {
                S.BuildT = 0.0;
                Teams[1] = 0;
                me.Team = 0;
                S.Money[0] = 120.0;
                S.Hp[0] = 60.0;
                Snap(Piece(0, "door", R.TowerPos(0) + new Vec3(0, 5, 5)), 0);
                Snap(Piece(0, "box", R.TowerPos(0) + new Vec3(0, 5, 6)), 0);
                for (int k = 0; k < 2; k++)
                    S.Slots[0][k]!.Hp = 1;
                _labPhase = 1;
                return;
            }
            var stops = new[] { "upg.0.1", "upg.0.2", "upg.0.0", "upg.0.1", "brace.0", "brace.0" };
            int step = (_labPhase - 1) / 2;
            if (step >= stops.Length)
            {
                var ow = new GdDict<string, object?>();
                foreach (var kv in S.Owned[0]) ow[kv.Key] = kv.Key == "patch" ? (object?)kv.Value : true;
                LabM["owned"] = ow;
                LabM["reload_cd"] = S.Owned[0].Has("reload") ? R.QuickReload : R.Reload;
                LabM["hp"] = GdMath.Snapped(S.Hp[0], 0.1);
                LabM["money_left"] = (long)S.Money[0];
                LabM["hut_hp"] = new List<object?> { (long)S.Slots[0][0]!.Hp, (long)S.Slots[0][1]!.Hp };
                LabM["brace_cd"] = GdMath.Snapped(S.BraceCd[0], 0.1);
                LabM["braces"] = S.Braces.Get(1, 0);
                LabM["spiked_mul"] = S.Owned[0].Has("spiked") ? R.SpikedMul : 1.0;
                var presses = LabList("presses");
                var want = new[] { "", "", "", "", "", "disabled" };
                bool pressOk = presses.Count == want.Length;
                for (int i = 0; pressOk && i < want.Length; i++)
                    pressOk = (string?)presses[i] == want[i];
                LabM["ok"] = pressOk && S.Owned[0].Has("reload") && S.Owned[0].Has("spiked") && S.Owned[0].Get("patch", 0) == 1
                    && (long)S.Money[0] == 40 && S.Braces.Get(1, 0) == 1;
                LabReport();
                return;
            }
            Game.Inputs[1] = In(Vec2.Zero, 0);
            if (_labPhase % 2 == 1)
                Respawn(me, WorldBtns.SpotFor(R.BKey(stops[step])));
            else
            {
                WorldBtns.AimAt(1, R.BKey(stops[step]));
                LabList("presses").Add(WorldBtns.Press(1, "m", stops[step]));
                WorldBtns.AimAt(1, "");
            }
            _labPhase++;
        }

        /// <summary>neighbor_siege.gd:2472-2474 _lab_press: step up to a world button and press it (server path).</summary>
        string LabPress(PlayerBody p, string bid)
        {
            Respawn(p, WorldBtns.SpotFor(R.BKey(bid)));
            return WorldBtns.Press(p.PeerId, "m", bid);
        }

        string PickFrom(Vec3 cam, string key, Vec3 body) =>
            WorldBtns is Game.WorldButtons.WorldButtonsNode wbn ? wbn.Pick(cam, WorldBtns.PosOf(key) - cam, body) : "";

        void LabButtons(PlayerBody me)
        {
            double t = S.Clock;
            if (_labPhase == 0)
            {
                Teams[1] = 0;
                me.Team = 0;
                _labBots.Add(SpawnLabPlayer(900, SpawnPoint(900, 1), "Mate", 0));
                _labBots.Add(SpawnLabPlayer(901, SpawnPoint(901, 0), "Foe", 1));
                _labPhase = 1;
                _labGo = t;
                return;
            }
            double dt = t - _labGo;
            Game.Inputs[1] = In(Vec2.Zero, 0);
            switch (_labPhase)
            {
                case 1:   // in the build: pick from the orbit camera, refusals, a buy
                {
                    string key = R.BKey("shop.0.0");
                    Respawn(me, WorldBtns.SpotFor(key));
                    var body = WorldBtns.SpotFor(key);
                    _lb["pick_shop"] = PickFrom(body + new Vec3(0.8f, 2.7f, 6.0f), key, body) == key;
                    string gk = R.BKey("gun.0");
                    var gb = R.SeatPos(0) + new Vec3(0, 0.95f, 0.9f);
                    _lb["pick_gun"] = PickFrom(gb + new Vec3(0.0f, 2.8f, 6.5f), gk, gb) == gk;
                    string bk = R.BKey("brace.0");
                    var bb = WorldBtns.SpotFor(bk);
                    _lb["pick_brace"] = PickFrom(bb + new Vec3((float)(R.F(0) * 6.0), 2.8f, 1.0f), bk, bb) == bk;
                    string uk = R.BKey("upg.0.1");
                    var ub = WorldBtns.SpotFor(uk);
                    _lb["pick_upg"] = PickFrom(ub + new Vec3(0.5f, 2.7f, -6.0f), uk, ub) == uk;
                    S.Money[0] = 5.0;
                    SyncIn();
                    int ammo0 = R.Count(S, 0, "ammo");
                    _lb["broke"] = WorldBtns.Press(1, "m", "shop.0.0");
                    _lb["broke_money"] = S.Money[0];
                    SyncIn();
                    _lb["broke_ammo"] = (long)(R.Count(S, 0, "ammo") - ammo0);
                    Respawn(_labBots[1], WorldBtns.SpotFor(key));
                    _lb["foe"] = WorldBtns.Press(901, "m", "shop.0.0");
                    Respawn(_labBots[1], SpawnPoint(901, 0));
                    S.Money[0] = 100.0;
                    _lb["buy"] = WorldBtns.Press(1, "m", "shop.0.0");
                    _lb["buy_money"] = (long)S.Money[0];
                    _lb["brace_build"] = LabPress(me, "brace.0");
                    _labPhase = 2;
                    _labGo = t;
                    break;
                }
                case 2:   // upgrades: QUICK RELOAD, then again (OWNED: nothing changes)
                {
                    if (dt < 0.1) return;
                    _lb["reload"] = LabPress(me, "upg.0.1");
                    double m0 = S.Money[0];
                    _lb["reload_again"] = WorldBtns.Press(1, "m", "upg.0.1");
                    _lb["reload_again_free"] = S.Money[0] == m0;
                    Respawn(me, R.SeatPos(0) + new Vec3(0, 0.95f, 2.4f));   // MAN IT from 2.5 m: pulled onto the post
                    _labPhase = 3;
                    _labGo = t;
                    break;
                }
                case 3:
                    if (dt < 0.1) return;
                    _lb["man_dist"] = Snap2(Vec3.Distance(me.Position, WorldBtns.PosOf(R.BKey("gun.0"))));
                    _lb["man_it"] = WorldBtns.Press(1, "m", "gun.0");
                    _lb["gunner"] = (long)S.Cats[0].Gunner;
                    Respawn(_labBots[0], R.SeatPos(0) + new Vec3(0.9f, 0.95f, 1.2f));
                    _labPhase = 4;
                    _labGo = t;
                    break;
                case 4:
                    if (dt < 1.5) return;
                    _lb["pulled"] = Snap2(new Vec2(me.Position.X - R.SeatPos(0).X, me.Position.Z - R.SeatPos(0).Z).Length());
                    _lb["still_gunner"] = S.Cats[0].Gunner == 1;
                    _lb["mate_taken"] = WorldBtns.Press(900, "m", "gun.0");
                    _lb["off"] = WorldBtns.Press(1, "m", "gun.0");
                    _lb["gunner_after_off"] = (long)S.Cats[0].Gunner;
                    S.BuildT = 0.0;   // the build ends: BRACE works once, then it's on its cooldown
                    _labPhase = 5;
                    _labGo = t;
                    break;
                case 5:
                {
                    if (dt < 0.1) return;
                    _lb["brace"] = LabPress(me, "brace.0");
                    _lb["brace_cd"] = GdMath.Snapped(S.BraceCd[0], 0.1);
                    _lb["brace_again"] = WorldBtns.Press(1, "m", "brace.0");
                    // the mask: a fort piece lying right in front of the SHOP counter
                    string key = R.BKey("shop.0.1");
                    Respawn(me, WorldBtns.SpotFor(key, 1.2));
                    _labPiece = Piece(0, "box", WorldBtns.SpotFor(key, 0.55) + new Vec3(0, -0.45f, 0));
                    _labPhase = 6;
                    _labGo = t;
                    break;
                }
                case 6:
                    WorldBtns.AimAt(1, R.BKey("shop.0.1"));
                    Game.Inputs[1] = In(Vec2.Zero, 2);
                    WorldBtns.Filter(Game.Inputs);   // (what game.gd does before the mode reads the input)
                    if (dt > 0.5)
                    {
                        _lb["grabbed_on_button"] = me.GrabTarget != null;
                        _lb["cand_hidden"] = (me.NetFlags >> 8) == 0;
                        WorldBtns.AimAt(1, "");
                        _labPhase = 7;
                        _labGo = t;
                    }
                    break;
                case 7:
                    Game.Inputs[1] = In(Vec2.Zero, 0);
                    if (dt > 0.2)
                    {
                        _labPhase = 8;
                        _labGo = t;
                    }
                    break;
                case 8:
                    Game.Inputs[1] = In(Vec2.Zero, 2);   // control: no button aimed at
                    if (dt > 0.5)
                    {
                        _lb["control_grabbed"] = me.GrabTarget != null;
                        if (WorldBtns is Game.WorldButtons.WorldButtonsNode wbn)
                            _lb["stats"] = GdFormat.F("held %d masked %d pressed %d", (long)wbn.Held, (long)wbn.Masked, (long)wbn.Pressed);
                        LabM["b"] = _lb;
                        LabM["ok"] = LB(_lb, "pick_shop") && LB(_lb, "pick_gun") && LB(_lb, "pick_brace") && LB(_lb, "pick_upg")
                            && LS(_lb, "broke") == "" && LD(_lb, "broke_money") == 5.0 && LI(_lb, "broke_ammo") == 0 && LS(_lb, "foe") == "team"
                            && LS(_lb, "buy") == "" && LI(_lb, "buy_money") == 90 && LS(_lb, "brace_build") == "disabled"
                            && LS(_lb, "reload") == "" && LS(_lb, "reload_again") == "" && LB(_lb, "reload_again_free")
                            && LS(_lb, "man_it") == "" && LI(_lb, "gunner") == 1 && LD(_lb, "man_dist") > 1.8 && LD(_lb, "pulled") < 0.8 && LB(_lb, "still_gunner")
                            && LS(_lb, "mate_taken") == "disabled" && LS(_lb, "off") == "" && LI(_lb, "gunner_after_off") == 0
                            && LS(_lb, "brace") == "" && LD(_lb, "brace_cd") > 39.0 && LS(_lb, "brace_again") == "disabled"
                            && !LB(_lb, "grabbed_on_button") && LB(_lb, "control_grabbed");
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ siege_1v1 / siege_3v3 / siege_bots (2652-2776)

        void LabMatch(double dt, PlayerBody me)
        {
            int per = Lab == "siege_1v1" ? 1 : 3;
            if (_labBots.Count == 0)
            {
                Teams[1] = 0;
                me.Team = 0;
                _labBots.Add(me);
                for (int i = 0; i < per * 2 - 1; i++)
                {
                    int pid = 900 + i;
                    int t = i < per ? 1 : 0;
                    _labBots.Add(SpawnLabPlayer(pid, SpawnPoint(pid, i), GdFormat.F("Bot%d", (long)i), t));
                }
                LabM["players"] = (long)_labBots.Count;
                LabM["built"] = new List<object?> { 0L, 0L };
                LabM["bought"] = new List<object?> { 0L, 0L };
                return;
            }
            foreach (var p in _labBots)
                if (p.Valid) Game.Inputs[p.PeerId] = In(Vec2.Zero, 0);
            if (S.Winner >= 0 || S.Clock > R.RoundTime)
            {
                LabEnd();
                return;
            }
            var g = Game.Rng;
            for (int t = 0; t < 2; t++)
            {
                var crew = new List<PlayerBody>();
                foreach (var p in _labBots)
                    if (p.Valid && TeamOf(p.PeerId) == t) crew.Add(p);
                // Builders: one loose piece snapped on every (1.6 s during the build, 6 s after) per builder.
                int builders = S.BuildT > 0.0 ? crew.Count : Math.Max(1, crew.Count - 1);
                _labBuildT[t] -= dt;
                if (_labBuildT[t] <= 0.0)
                {
                    _labBuildT[t] = (S.BuildT > 0.0 ? 1.6 : 6.0) / builders;
                    if (per == 1 && S.BuildT <= 0.0)
                        _labBuildT[t] = 9.0;   // (a lone player is mostly busy gunning)
                    if (FreeSlotCount(t) > 0)
                    {
                        foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
                        {
                            if (!(kv.Value is EntityBase e) || !e.Valid || !Pieces.TryGetValue(e.Eid, out var sp) || sp.FortTeam != t || sp.ShieldMeta
                                || sp.HasSlot || e.Freeze || Math.Abs(e.Position.X) >= 21.0f)
                                continue;
                            if (Snap(e, t, crew[0].PeerId))
                            {
                                var bl = (List<object?>)LabM["built"]!;
                                bl[t] = (long)bl[t]! + 1;
                            }
                            break;
                        }
                    }
                    else if (S.BuildT <= 0.0 && S.BraceCd[t] <= 0.0 && crew.Count > 1)
                        LabPress(crew[1], GdFormat.F("brace.%d", (long)t));
                }
                if (S.BuildT > 0.0)
                    continue;
                var c = S.Cats[t];
                var gunner = crew[0];
                if (c.Gunner != gunner.PeerId)
                {
                    Respawn(gunner, R.SeatPos(t) + new Vec3(0, 0.9f, 0));
                    WorldBtns.Press(gunner.PeerId, "m", GdFormat.F("gun.%d", (long)t));   // MAN IT (server path)
                }
                // Upgrades first (reload, then spiked, a patch when hurt), then shots: now and then, with $5 spare.
                if (g.Randf() < 0.02)
                {
                    int want = -1;
                    if (!S.Owned[t].Has("reload")) want = 1;
                    else if (!S.Owned[t].Has("spiked")) want = 2;
                    else if (S.Hp[t] < R.TowerHp - R.PatchHp && S.Owned[t].Get("patch", 0) < R.PatchMax) want = 0;
                    var shopper = crew.Count > 1 ? crew[1] : gunner;   // (walks over, presses the button, walks back)
                    if (want >= 0)
                    {
                        double spent = S.Money[t];
                        if (S.Money[t] >= R.UpgCost(S, t, want) + 5 && LabPress(shopper, GdFormat.F("upg.%d.%d", (long)t, (long)want)) == "" && S.Money[t] < spent)
                            LabList("items").Add(GdFormat.F("%s:%s@%d", TeamNames[t].Substring(0, 1), R.Upgrades[want].Id, (long)S.Clock));
                    }
                    else
                    {
                        for (int i = R.Shop.Length - 1; i >= 0; i--)
                            if (S.Money[t] >= R.Shop[i].Cost + 5)
                            {
                                double spent = S.Money[t];
                                if (LabPress(shopper, GdFormat.F("shop.%d.%d", (long)t, (long)i)) == "" && S.Money[t] < spent)
                                {
                                    var bo = (List<object?>)LabM["bought"]!;
                                    bo[t] = (long)bo[t]! + 1;
                                    LabList("items").Add(GdFormat.F("%s:%s", TeamNames[t].Substring(0, 1), R.Shop[i].Id));
                                }
                                break;
                            }
                    }
                }
                if (c.Cd <= 0.0 && c.Swing <= 0.0 && Bucket(t, R.Yaw(S, t)).Count > 0)
                {
                    if (!_botAimed.ContainsKey(t))
                    {
                        var gt = R.TowerPos(1 - t);
                        c.Tgt = R.ClampTgt(t, gt + new Vec3((float)g.RandfRange(-0.9, 0.9), 0, (float)g.RandfRange(-0.9, 0.9)));
                        AimAtTgt(t);
                        _botAimed[t] = true;
                    }
                    else if (R.AimSettled(S, t))
                    {
                        Game.Inputs[gunner.PeerId] = In(Vec2.Zero, 1);
                        _botAimed.Remove(t);
                    }
                }
            }
        }

        void LabBotsMatch(PlayerBody me)
        {
            if (_labBots.Count == 0)
            {
                Teams[1] = 0;
                me.Team = 0;
                _labBots.Add(me);
                for (int i = 0; i < 5; i++)
                {
                    int pid = 900 + i;
                    int t = i < 3 ? 1 : 0;
                    _labBots.Add(SpawnLabPlayer(pid, SpawnPoint(pid, i), GdFormat.F("Bot%d", (long)i), t));
                }
                return;
            }
            foreach (var p in _labBots)
                if (p.Valid) Game.Inputs[p.PeerId] = BotInputFor(p.PeerId);
            if (S.BuildT > 0.0)
                LabM["built_in_build"] = new List<object?> { (long)(R.Slots.Length - FreeSlotCount(0)), (long)(R.Slots.Length - FreeSlotCount(1)) };
            if (S.Winner >= 0 || S.Clock > R.BuildTime + R.RoundTime)
            {
                long spent = 0;
                foreach (var kv in S.Spenders) spent += kv.Value;
                LabM["spent"] = spent;
                var ups = new List<object?>();
                for (int t = 0; t < 2; t++)
                {
                    var l = new List<object?>();
                    foreach (var kv in S.Owned[t]) l.Add(kv.Key);
                    ups.Add(l);
                }
                LabM["upgrades"] = ups;
                long catches = 0;
                foreach (var kv in S.Catches) catches += kv.Value;
                LabM["catches"] = catches;
                LabM["dmg"] = new List<object?> { GdMath.Snapped(R.TowerHp - S.Hp[0], 0.1), GdMath.Snapped(R.TowerHp - S.Hp[1], 0.1) };
                var b = LabM.TryGetValue("built_in_build", out var bv) && bv is List<object?> bl ? bl : new List<object?> { 0L, 0L };
                LabM["ok"] = Convert.ToInt64(b[0]) >= 3 && Convert.ToInt64(b[1]) >= 3 && R.TowerHp - S.Hp[0] > 5.0 && R.TowerHp - S.Hp[1] > 5.0
                    && (!S.Owned[0].IsEmpty || !S.Owned[1].IsEmpty);
                LabEnd();
            }
        }

        void LabEnd()
        {
            LabM["hp"] = new List<object?> { GdMath.Snapped(S.Hp[0], 0.1), GdMath.Snapped(S.Hp[1], 0.1) };
            LabM["winner"] = S.Winner >= 0 ? TeamNames[S.Winner] : "bell: " + (S.Hp[0] > S.Hp[1] ? TeamNames[0] : S.Hp[1] > S.Hp[0] ? TeamNames[1] : "draw");
            LabM["t"] = GdMath.Snapped(S.Clock, 0.1);
            LabM["money"] = new List<object?> { (long)S.Money[0], (long)S.Money[1] };
            long shots = 0, wrecks = 0;
            foreach (var kv in S.Shots) shots += kv.Value;
            foreach (var kv in S.Wrecks) wrecks += kv.Value;
            LabM["shots"] = shots;
            LabM["wrecks"] = wrecks;
            SyncIn();
            LabM["ammo"] = new List<object?> { (long)R.Count(S, 0, "ammo"), (long)R.Count(S, 1, "ammo") };
            LabM.Remove("hits");
            LabReport();
        }

        // ------------------------------------------------------------------ bot_input (neighbor_siege.gd:3006) over Core SiegeBots

        readonly Dictionary<int, GdDict<string, object?>> _bm = new Dictionary<int, GdDict<string, object?>>();
        readonly Dictionary<int, BotMemory> _bmem = new Dictionary<int, BotMemory>();

        sealed class BotBody : IBotBody
        {
            readonly PlayerBody _p;
            public BotBody(PlayerBody p) { _p = p; }
            public int PeerId => _p.PeerId;
            public Vec3 Position => _p.Position;
            public bool Frozen => _p.Frozen;
            public double Knocked => _p.Knocked;
        }

        BotMemory MemOf(int pid)
        {
            if (!_bmem.TryGetValue(pid, out var m))
                _bmem[pid] = m = new BotMemory();
            return m;
        }

        /// <summary>bot_brain.gd mem(): the loose dictionary (its skill, marked as driven now).</summary>
        GdDict<string, object?> ISiegeBrain.Mem(int pid)
        {
            if (!_bm.TryGetValue(pid, out var d))
            {
                string name = Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : (PlayerOf(pid)?.PName ?? "");
                _bm[pid] = d = new GdDict<string, object?> { ["_sk"] = BotRules.Skill(pid, name, e?.Skill, Game.Rng), ["_pid"] = (long)pid };
                MemOf(pid).Skill = Convert.ToDouble(d["_sk"]);
            }
            d["_seen"] = S.Clock;
            MemOf(pid).Seen = S.Clock;
            return d;
        }

        List<SgPlayer> ISiegeBrain.Driven(List<SgPlayer> bodies)
        {
            var o = new List<SgPlayer>();
            foreach (var b in bodies)
                if (_bm.TryGetValue(b.Pid, out var d) && S.Clock - LD(d, "_seen", -9.0) < 1.0)
                    o.Add(b);
            return o;
        }

        (Vec2 M, int B) ISiegeBrain.Steer(SgPlayer p, Vec3 to, double arrive)
        {
            var pb = PlayerOf(p.Pid);
            if (pb == null)
                return (Vec2.Zero, 0);
            var (inp, _) = BotRules.Steer(MemOf(p.Pid), new BotBody(pb), to, S.Clock, Game.Rng, arrive);
            return (inp.Move, (int)inp.Held);
        }

        int ISiegeBrain.Press(GdDict<string, object?> m, int bit, bool want) =>
            (int)BotRules.Press(MemOf((int)LI(m, "_pid")), (Buttons)bit, want);

        double ISiegeBrain.Reaction(int pid) => BotRules.Reaction(MemOf(pid).Skill);
        Vec3 ISiegeBrain.AimError(int pid, double worst) => BotRules.AimError(MemOf(pid).Skill, Game.Rng, worst);

        InputFrame BotInputFor(int pid)
        {
            SyncIn();
            var i = SB.BotInput(S, this, this, pid, Game.Rng);
            RunLog();
            return i.Empty ? In(Vec2.Zero, 0) : In(i.M, i.B, i.A);
        }

        public override InputFrame? BotInput(int pid, double t) => BotInputFor(pid);
    }
}
