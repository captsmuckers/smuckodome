using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;
using CoreRig = SmuckoDome.Core.Modes.BigRick.RickRig;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd's labs over Core's lab hooks (LabTick / LabMouthHit / LabTellHit / LabSnackEvent):
    /// boss_mouth (:2181-2278, P4-BR-19: the host throws burgers from 5 / 8 / 12 m and the deck, assist on and off, and
    /// a hard flat throw at his belly; the mouth share per distance, the belly boops), boss_mouth_reach (:2284-2413: his
    /// mouth height in every pose; per spot the highest any camera aim reaches at the mouth's distance, the closest miss,
    /// and the share of real throws he eats), boss_tells (:2559-2700, P4-BR-21: every attack fires at bots standing in its
    /// mark (hit), bots that walk out when the tell starts (safe) and a bot outside (safe)), boss_snack (:3284-3415,
    /// P4-BR-22: A grabbed and rescued by two feeders, B grabbed and eaten then spat out DOWN inside the yard, C a friend
    /// thrown into the mouth: SNACK_DMG). All run inside Core's round tick (S.LabTick), as game.gd:633-642.
    /// </summary>
    public sealed partial class BigRickMode
    {
        static Vec3 RandUnit(GodotGlobalRandom g) => Vec3.Normalize(new Vec3((float)g.RandfRange(-1, 1), (float)g.RandfRange(-1, 1), (float)g.RandfRange(-1, 1)));
        Vec3 Mouth => CoreRig.Mouth(S);
        RickEnt? HeldEnt(RickBody p) => p.Grab > 0 ? S.Ents.Get(p.Grab, null!) : null;

        int SpawnFoodAt(string kind, Vec3 pos) => R.SpawnFood(S, W.CrewN, kind, pos, Vec3.Zero, false, W.NewEid, W.G, W.Ev);

        void FaceHost(RickBody p)
        {
            var to = p.Pos - S.RickPos;
            S.Yaw = Math.Atan2(to.X, to.Z);
        }

        Vec3 LabSpot(double d)
        {
            if (d < 0.0)
                return new Vec3((float)W.G.RandfRange(-4, 4), (float)(R.DeckY + 1.0), -14.5f);
            double a = W.G.RandfRange(-0.6, 0.6);
            double fo = Flat(Mouth - S.RickPos).Length();
            return R.RickHome + new Vec3((float)Math.Sin(a), 0, (float)Math.Cos(a)) * (float)(d + fo) + Vec3.UnitY;
        }

        // ------------------------------------------------------------------ boss_mouth (game.gd:2181-2278)

        static readonly (string Key, double D, int N, bool Assist)[] LabSets =
        {
            ("5m", 5.0, 15, true), ("8m", 8.0, 15, true), ("12m", 12.0, 15, true), ("deck", -1.0, 10, true),
            ("5m_raw", 5.0, 15, false), ("8m_raw", 8.0, 15, false), ("12m_raw", 12.0, 15, false), ("belly", 7.0, 10, true),
        };
        int _lmI, _lmFood;
        string _lmSt = "place", _lmCur = "", _lmGot = "";
        double _lmT;
        readonly Dictionary<string, Dictionary<string, int>> _lmRes = new Dictionary<string, Dictionary<string, int>>();

        /// <summary>game.gd:2186-2191 _lab_m_hit.</summary>
        void LabMHit(string kind)
        {
            if (_lmCur == "")
                return;
            var r = _lmRes[_lmCur];
            r[kind] = r.GetValueOrDefault(kind) + 1;
            _lmGot = kind;
        }

        void LabMouth(double dt)
        {
            var p = W.Player(1);
            if (p == null || LabDone)
                return;
            FaceHost(p);
            if (_lmI >= LabSets.Length)
            {
                foreach (var kv in _lmRes)
                {
                    LabM[kv.Key] = GdMath.Snapped(kv.Value.GetValueOrDefault("mouth") / Math.Max((double)kv.Value.GetValueOrDefault("n", 1), 1.0), 0.01);
                    if (kv.Key == "belly")
                    {
                        LabM["belly_boops"] = kv.Value.GetValueOrDefault("boop");
                        LabM["belly_mouth"] = kv.Value.GetValueOrDefault("mouth");
                    }
                }
                LabM["mouth_y"] = GdMath.Snapped(Mouth.Y, 0.01);
                LabM["damage"] = GdMath.Snapped(S.Total - S.Awake, 0.1);
                double Share(string k) => LabM.TryGetValue(k, out var v) ? Convert.ToDouble(v) : 0.0;
                bool ok = Share("5m") >= 0.7 && Share("8m") >= 0.7 && Share("12m") >= 0.35
                    && Convert.ToInt32(LabM.Get("belly_mouth", 1)) == 0 && Convert.ToInt32(LabM.Get("belly_boops", 0)) > 0;
                LabM["result"] = ok ? "ok" : "FAIL";
                LabDone = true;
                return;
            }
            var cfg = LabSets[_lmI];
            if (!_lmRes.ContainsKey(cfg.Key))
                _lmRes[cfg.Key] = new Dictionary<string, int> { ["n"] = 0 };
            S.AssistOn = cfg.Assist;
            _lmT += dt;
            switch (_lmSt)
            {
                case "place":
                    R.Respawn(W, p, LabSpot(cfg.D));
                    _lmSt = "settle";
                    _lmT = 0.0;
                    break;
                case "settle":
                {
                    var tf = Mouth - p.Pos;
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(tf)), B = 0 });
                    if (_lmT > 0.5)
                    {
                        _lmFood = SpawnFoodAt("burger", p.Pos + p.AimFlat * 0.7f + Vec3.UnitY * 0.1f);
                        _lmSt = "grab";
                        _lmT = 0.0;
                    }
                    break;
                }
                case "grab":
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = p.AimFlat, B = 2 });
                    if (p.Grab != 0 && _lmT > 0.3)
                    {
                        var target = Mouth;
                        if (cfg.Key == "belly")
                            target = S.RickPos + new Vec3(0, 0.9f, 0) + CoreRig.Forward(S) * 1.0f;
                        else
                            target += RandUnit(W.G) * (float)W.G.RandfRange(0.4, 1.5);
                        _lmCur = cfg.Key;
                        _lmGot = "";
                        _lmRes[cfg.Key]["n"]++;
                        var fe = HeldEnt(p);
                        R.BotThrow(W, p, target);
                        if (cfg.Key == "belly" && fe != null)
                        {
                            const double tt = 0.7;   // a flat, hard throw straight at the belly
                            AfterThrow[fe.Eid] = (target - fe.Pos - new Vec3(0, -4.9f, 0) * (float)(tt * tt)) / (float)tt;
                        }
                        _lmSt = "fly";
                        _lmT = 0.0;
                    }
                    else if (_lmT > 2.0)
                        _lmSt = "place";
                    break;
                case "fly":
                {
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = p.AimFlat, B = 0 });
                    var f = S.Food.Get(_lmFood, null!);
                    if (f == null || !f.Fly || _lmT > 3.0)
                    {
                        _lmCur = "";
                        if (S.Food.Has(_lmFood))
                            R.DropFood(S, _lmFood, W.Ev);
                        if (_lmRes[cfg.Key]["n"] >= cfg.N)
                            _lmI++;
                        _lmSt = "place";
                        _lmT = 0.0;
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ boss_mouth_reach (game.gd:2284-2413)

        static readonly (string Key, double D)[] ReachSets = { ("3m", 3.0), ("5m", 5.0), ("8m", 8.0), ("11m", 11.0), ("14m", 14.0), ("deck", -1.0) };
        const int ReachN = 12;
        static readonly string[] ReachPoses = { "idle", "walk", "swat_tell", "stomp_tell", "burp_tell", "grab_tell", "laugh", "lift",
            "chew", "spit", "chug", "tipped", "flop_lie", "pool_sit", "finale" };
        int _lrI;
        string _lrSt = "poses";
        double _lrT, _lrNear = 99.0;
        readonly GdDict<string, object?> _lrOut = new GdDict<string, object?>();
        GdDict<string, object?>? _lrPoses;

        void LabReach(double dt)
        {
            var p = W.Player(1);
            if (p == null || LabDone)
                return;
            FaceHost(p);
            if (_lrSt == "poses")
            {
                // (his body in each pose: the engine rig, stepped 150 frames, as game.gd does with rick.step)
                var ys = new GdDict<string, object?>();
                foreach (var n in ReachPoses)
                {
                    Rick.Pose = n;
                    for (int k = 0; k < 150; k++) Rick.Step(1.0 / 60.0);
                    ys[n] = GdMath.Snapped(Rick.MouthWorld().Y, 0.01);
                }
                Rick.Pose = "idle";
                for (int k = 0; k < 150; k++) Rick.Step(1.0 / 60.0);
                _lrPoses = ys;
                _lrSt = "place";
                return;
            }
            if (_lrI >= ReachSets.Length)
            {
                foreach (var kv in _lrOut) LabM[kv.Key] = kv.Value;
                LabM["mouth_y"] = GdMath.Snapped(Mouth.Y, 0.01);
                LabM["poses"] = _lrPoses;
                LabM["cam_pitch_max"] = global::SmuckoDome.Game.Camera.CameraMath.PitchMax;
                double Hit(string k) => _lrOut[k] is GdDict<string, object?> d ? Convert.ToDouble(d["hit"]) : 0.0;
                bool ok = Hit("5m") >= 0.6 && Hit("8m") >= 0.6 && Hit("11m") >= 0.4 && Hit("deck") >= 0.4;
                LabM["result"] = ok ? "ok" : "FAIL";
                LabDone = true;
                return;
            }
            var cfg = ReachSets[_lrI];
            if (!_lmRes.ContainsKey(cfg.Key))
                _lmRes[cfg.Key] = new Dictionary<string, int> { ["n"] = 0 };
            _lrT += dt;
            switch (_lrSt)
            {
                case "place":
                    R.Respawn(W, p, LabSpot(cfg.D));
                    _lrSt = "settle";
                    _lrT = 0.0;
                    break;
                case "settle":
                {
                    var tf = Mouth - p.Pos;
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(tf)), B = 0 });
                    if (_lrT > 0.5)
                    {
                        _lmFood = SpawnFoodAt("burger", p.Pos + p.AimFlat * 0.7f + Vec3.UnitY * 0.1f);
                        _lrSt = "grab";
                        _lrT = 0.0;
                    }
                    break;
                }
                case "grab":
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = p.AimFlat, B = 2 });
                    if (p.Grab != 0 && _lrT > 0.3 && HeldEnt(p) is RickEnt fe)
                    {
                        var m = Mouth;
                        if (!_lrOut.ContainsKey(cfg.Key))
                            _lrOut[cfg.Key] = ReachSweep(p, fe, m);
                        _lmCur = cfg.Key;
                        _lmRes[cfg.Key]["n"]++;
                        R.BotThrow(W, p, m + RandUnit(W.G) * (float)W.G.RandfRange(0.0, 0.4));
                        _lrSt = "fly";
                        _lrT = 0.0;
                    }
                    else if (_lrT > 2.0)
                        _lrSt = "place";
                    break;
                case "fly":
                {
                    Game.Inputs[1] = Frame(new RickBotInput { M = Vec2.Zero, A = p.AimFlat, B = 0 });
                    var f = S.Food.Get(_lmFood, null!);
                    if (S.Ents.TryGetValue(_lmFood, out var fe2))
                        _lrNear = Math.Min(_lrNear, Vec3.Distance(fe2.Pos, Mouth));
                    if (f == null || !f.Fly || _lrT > 3.0)
                    {
                        _lrNear = 99.0;
                        _lmGot = "";
                        _lmCur = "";
                        if (S.Food.Has(_lmFood))
                            R.DropFood(S, _lmFood, W.Ev);
                        var r = _lmRes[cfg.Key];
                        if (r["n"] >= ReachN)
                        {
                            ((GdDict<string, object?>)_lrOut[cfg.Key]!)["hit"] = GdMath.Snapped(r.GetValueOrDefault("mouth") / (double)r["n"], 0.01);
                            _lrI++;
                        }
                        _lrSt = "place";
                        _lrT = 0.0;
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:2384-2397 _reach_sweep: every throw a camera allows (pitch every degree, wind-up every 5 %), no
        /// assist: the highest it gets at the mouth's distance and the closest it comes to the mouth.</summary>
        GdDict<string, object?> ReachSweep(RickBody p, RickEnt t, Vec3 m)
        {
            var p0 = t.Pos;
            double bestY = -99.0, bestMiss = 1e9;
            foreach (var av in RickAim.HumanAims(p.AimFlat, 1.0))
                for (int ci = 0; ci < 21; ci++)
                {
                    var v = RickAim.ThrowVelocity(ci * 0.05, t.Mass, false, p.Vel, av, p.AimFlat);
                    bestMiss = Math.Min(bestMiss, R.Closest(p0, v, m));
                    bestY = Math.Max(bestY, R.HeightAt(p0, v, m));
                }
            return new GdDict<string, object?>
            {
                ["dist"] = GdMath.Snapped(Flat(m - p0).Length(), 0.1), ["from_y"] = GdMath.Snapped(p0.Y, 0.01),
                ["reach_y"] = GdMath.Snapped(bestY, 0.01), ["miss"] = GdMath.Snapped(bestMiss, 0.01),
            };
        }

        // ------------------------------------------------------------------ boss_tells (game.gd:2559-2700)

        static readonly string[] LtAttacks = { "swat", "burp", "stomp", "grab", "flop", "cannon" };
        static readonly int[] LtIds = { 900, 901, 902, 903, 904 };
        int _ltI;
        string _ltSt = "setup";
        double _ltT, _ltTell;
        Vec3 _ltC;
        readonly HashSet<int> _ltHits = new HashSet<int>();
        readonly Dictionary<int, string> _ltRole = new Dictionary<int, string>();
        readonly GdDict<string, object?> _ltRes = new GdDict<string, object?>();

        void LabResetRick()
        {
            S.RickPos = R.RickHome;
            S.Yaw = 0.0;
            S.RigYaw = 0f;
        }

        void LabTells(double dt)
        {
            if (LabDone)
                return;
            _ltT += dt;
            if (_ltI >= LtAttacks.Length)
            {
                bool ok = true;
                foreach (var kv in _ltRes)
                {
                    var r = (GdDict<string, object?>)kv.Value!;
                    ok = ok && Convert.ToInt32(r["still_hit"]) == Convert.ToInt32(r["still"]) && Convert.ToInt32(r["walk_hit"]) == 0 && Convert.ToInt32(r["out_hit"]) == 0;
                    LabM[kv.Key] = r;
                }
                LabM["result"] = ok ? "ok" : "FAIL";
                LabDone = true;
                return;
            }
            string id = LtAttacks[_ltI];
            switch (_ltSt)
            {
                case "setup":
                {
                    S.AttacksOn = false;
                    S.Cool = 99.0;
                    S.CannonDone = false;
                    S.Wave = null;
                    if (S.HeldPid != 0)
                        R.DropHeld(W, false);
                    S.St = "idle";
                    S.Down.Clear();
                    LabResetRick();
                    var spots = LtSpots(id);
                    for (int k = 0; k < LtIds.Length; k++)
                        if (W.Player(LtIds[k]) is RickBody p)
                        {
                            p.Knocked = 0.0;
                            R.Respawn(W, p, S.RickPos + spots[k].Off + Vec3.UnitY);
                            _ltRole[LtIds[k]] = spots[k].Role;
                        }
                    if (W.Player(1) is RickBody host)
                        R.Respawn(W, host, new Vec3(-18, 1, 15));
                    LabIn.Clear();
                    _ltHits.Clear();
                    _ltSt = "wait";
                    _ltT = 0.0;
                    break;
                }
                case "wait":
                    if (_ltT > 0.8)
                    {
                        LabFire(id);
                        _ltTell = S.Atk.T ?? 0.0;
                        _ltC = S.Atk.C ?? S.RickPos;
                        _ltSt = "tell";
                        _ltT = 0.0;
                    }
                    break;
                case "tell":
                {
                    if (id == "cannon")
                    {
                        foreach (int pid in LtIds)
                            if (_ltRole.GetValueOrDefault(pid) == "walk" && S.Wave != null && W.Player(pid) is RickBody wp)
                            {
                                double gap = Flat(wp.Pos - R.Pool).Length() - S.Wave.R;
                                LabIn[pid] = new RickBotInput { M = Vec2.Zero, B = gap > 0.0 && gap < 1.0 ? 1 : 0 };
                            }
                    }
                    else if (_ltT > 0.2)
                    {
                        foreach (int pid in LtIds)
                            if (_ltRole.GetValueOrDefault(pid) == "walk" && W.Player(pid) is RickBody wp)
                            {
                                var dir = LtWalkDir(id, wp.Pos);
                                LabIn[pid] = new RickBotInput { M = new Vec2(dir.X, dir.Z), A = dir, B = 16 };
                            }
                    }
                    if (_ltT > _ltTell + (id == "cannon" ? 9.0 : id == "flop" ? 4.0 : 1.5))
                    {
                        int still = 0, stillHit = 0, walkHit = 0, outHit = 0;
                        foreach (int pid in LtIds)
                        {
                            string role = _ltRole.GetValueOrDefault(pid, "");
                            bool hit = _ltHits.Contains(pid);
                            if (role == "still") { still++; stillHit += hit ? 1 : 0; }
                            else if (role == "walk") walkHit += hit ? 1 : 0;
                            else outHit += hit ? 1 : 0;
                        }
                        _ltRes[id] = new GdDict<string, object?>
                        {
                            ["tell"] = GdMath.Snapped(_ltTell, 0.01), ["still"] = still, ["still_hit"] = stillHit, ["walk_hit"] = walkHit, ["out_hit"] = outHit,
                        };
                        _ltI++;
                        _ltSt = "setup";
                        LabIn.Clear();
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:2641-2649 _lab_fire.</summary>
        void LabFire(string id)
        {
            var target = W.Player(900);
            if (id == "cannon")
            {
                R.Start(W, "cannon", target);
                S.Atk.T = 0.0;
                return;
            }
            if (id == "flop")
                S.Yaw = 0.0;
            R.Start(W, id, target);
        }

        /// <summary>game.gd:2657-2663 _lt_walk_dir: walkers leave sideways (wedges, rects) or straight out (circles).</summary>
        Vec3 LtWalkDir(string id, Vec3 pos)
        {
            if (id == "stomp" || id == "grab" || id == "double")
            {
                var r = Flat3(pos - _ltC);
                return r.Length() > 0.1f ? Vec3.Normalize(r) : new Vec3(1, 0, 0);
            }
            var off = pos - S.RickPos;
            return new Vec3(off.X >= 0.0f ? 1 : -1, 0, 0);
        }

        /// <summary>game.gd:2667-2686 _lt_spots: where the five lab bots stand (relative to Rick, facing +Z) and their role.</summary>
        static (Vec3 Off, string Role)[] LtSpots(string id)
        {
            switch (id)
            {
                case "swat": return new[] { (new Vec3(0, 0, 4.0f), "still"), (new Vec3(1.2f, 0, 5.5f), "still"), (new Vec3(-1.8f, 0, 3.8f), "walk"), (new Vec3(2.2f, 0, 4.5f), "walk"), (new Vec3(0, 0, -5.0f), "out") };
                case "burp": return new[] { (new Vec3(0, 0, 6.0f), "still"), (new Vec3(0.8f, 0, 10.0f), "still"), (new Vec3(-1.5f, 0, 5.0f), "walk"), (new Vec3(1.6f, 0, 7.0f), "walk"), (new Vec3(9.0f, 0, 6.0f), "out") };
                case "stomp": return new[] { (new Vec3(0, 0, 4.0f), "still"), (new Vec3(1.0f, 0, 4.6f), "still"), (new Vec3(-1.3f, 0, 4.0f), "walk"), (new Vec3(1.2f, 0, 3.0f), "walk"), (new Vec3(-4.8f, 0, 4.0f), "out") };
                case "grab": return new[] { (new Vec3(0, 0, 4.0f), "still"), (new Vec3(-1.0f, 0, 4.2f), "walk"), (new Vec3(1.0f, 0, 3.6f), "walk"), (new Vec3(3.5f, 0, 4.0f), "out"), (new Vec3(-3.5f, 0, 6.0f), "out") };
                case "flop": return new[] { (new Vec3(0, 0, 5.0f), "still"), (new Vec3(0.6f, 0, 9.0f), "still"), (new Vec3(-0.8f, 0, 6.0f), "walk"), (new Vec3(0.9f, 0, 7.5f), "walk"), (new Vec3(5.0f, 0, 6.0f), "out") };
                case "cannon":
                {
                    var o = R.Pool - R.RickHome;
                    return new[] { (o + new Vec3(-8.0f, 0, 0), "still"), (o + new Vec3(-4.0f, 0, 6.5f), "still"), (o + new Vec3(-6.0f, 0, 4.0f), "walk"), (o + new Vec3(0, 0, 7.0f), "walk"), (new Vec3(-16.0f, 0, -6.0f), "out") };
                }
            }
            return Array.Empty<(Vec3, string)>();
        }

        // ------------------------------------------------------------------ boss_snack (game.gd:3284-3415)

        string _lsCase = "A", _lsSt = "setup";
        double _lsT, _lsAw0;
        int _lsTries;
        bool _lsFired;
        readonly Dictionary<string, int> _lsEv = new Dictionary<string, int>();
        Vec3 _lsLandPos;
        readonly GdDict<string, object?> _lsRes = new GdDict<string, object?>();
        readonly Dictionary<int, double> _labCd = new Dictionary<int, double>();

        /// <summary>game.gd:3287-3292 _ls_event.</summary>
        void LsEvent(string kind, int pid)
        {
            _lsEv[kind] = pid;
            if (kind == "landed" && W.Player(pid) is RickBody p)
                _lsLandPos = p.Pos;
        }

        void LabSnack(double dt)
        {
            if (LabDone)
                return;
            _lsT += dt;
            var v = W.Player(900);
            var f1 = W.Player(901);
            var f2 = W.Player(902);
            if (_lsCase == "done")
            {
                bool B(string k) => _lsRes.TryGetValue(k, out var o) && o is bool b && b;
                bool ok = B("A_rescued") && B("B_eaten") && B("B_inside") && B("B_down") && B("C_fed")
                    && Math.Abs(Convert.ToDouble(_lsRes.Get("C_dmg", 0.0)) - R.SnackDmg) < 0.6;
                foreach (var kv in _lsRes) LabM[kv.Key] = kv.Value;
                LabM["result"] = ok ? "ok" : "FAIL";
                LabDone = true;
                return;
            }
            if (v == null || f1 == null || f2 == null)
                return;
            switch (_lsSt)
            {
                case "setup":
                    S.AttacksOn = false;
                    S.Cool = 99.0;
                    S.St = "idle";
                    S.Down.Clear();
                    S.Spat.Clear();
                    S.SnackT.Clear();
                    S.SnackCd = 0.0;
                    LabResetRick();
                    LabIn.Clear();
                    _lsEv.Clear();
                    for (int k = 0; k < 4; k++)
                        if (W.Player(900 + k) is RickBody q)
                        {
                            q.Knocked = 0.0;
                            q.Freeze = false;
                        }
                    R.Respawn(W, v, R.RickHome + new Vec3(0, 1, 4.0f));
                    R.Respawn(W, f1, R.RickHome + new Vec3(-2.5f, 1, 8.5f));
                    R.Respawn(W, f2, R.RickHome + new Vec3(2.5f, 1, 8.5f));
                    if (W.Player(903) is RickBody b3)
                        R.Respawn(W, b3, new Vec3(-15, 1, 14));
                    if (_lsCase == "C")
                    {
                        R.Respawn(W, f2, R.RickHome + new Vec3(0.0f, 1, 7.0f));
                        R.Respawn(W, f1, R.RickHome + new Vec3(0.0f, 1, 8.2f));
                        R.Respawn(W, v, new Vec3(15, 1, 14));
                    }
                    _lsSt = "go";
                    _lsT = 0.0;
                    _lsAw0 = S.Awake;
                    break;
                case "go":
                    if (_lsCase == "A" || _lsCase == "B")
                    {
                        if (_lsT > 0.6 && S.St == "idle" && !_lsFired)
                        {
                            _lsFired = true;
                            R.Start(W, "grab", v);
                        }
                        if (_lsCase == "A" && S.St == "lift")
                            foreach (var f in new[] { f1, f2 })
                                LabFeed(f);
                        if (_lsCase == "A" && _lsFired && S.St != "tell" && S.HeldPid == 0 && _lsT > 2.5)
                        {
                            _lsRes["A_rescued"] = !_lsEv.ContainsKey("eaten") && S.Grabbed.Get(900, 0) >= 1;
                            _lsRes["A_lift_t"] = GdMath.Snapped(S.Hold?.T ?? 0.0, 0.1);
                            LsNext("B");
                        }
                        else if (_lsCase == "B" && _lsEv.ContainsKey("landed"))
                        {
                            var lp = _lsLandPos;
                            _lsRes["B_eaten"] = true;
                            _lsRes["B_inside"] = Math.Abs(lp.X) < R.Half.X && Math.Abs(lp.Z) < R.Half.Y;
                            _lsRes["B_down"] = S.Down.Has(900);
                            _lsRes["B_land"] = new List<object?> { GdMath.Snapped(lp.X, 0.1), GdMath.Snapped(lp.Z, 0.1) };
                            LsNext("C");
                        }
                        else if (_lsT > 15.0)
                        {
                            _lsRes[_lsCase + "_timeout"] = true;
                            LsNext(_lsCase == "A" ? "B" : "C");
                        }
                    }
                    else
                    {
                        // f1 picks up f2 and throws them at the mouth.
                        _lsRes["C_closest"] = GdMath.Snapped(Math.Min(Convert.ToDouble(_lsRes.Get("C_closest", 99.0)), Vec3.Distance(f2.Pos, Mouth)), 0.1);
                        bool holds = PlayerOf(901)?.GrabTarget is PlayerBody hb && hb.PeerId == 902;
                        if (holds)
                        {
                            if (_lsT > 1.0)
                            {
                                LabIn[901] = new RickBotInput { M = Vec2.Zero, A = new Vec3(0, 0, -1), B = 0 };
                                BotThrowBody(f1, f2, Mouth);
                                _lsTries++;
                                _lsT = -1.5;
                            }
                        }
                        else if (_lsT >= 0.0)
                        {
                            var to = f2.Pos - f1.Pos;
                            LabIn[901] = new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(to)), B = 2 };
                        }
                        if (_lsEv.ContainsKey("eaten"))
                        {
                            _lsRes["C_fed"] = S.FedFriend.Get(901, 0) >= 1;
                            _lsRes["C_dmg"] = GdMath.Snapped(_lsAw0 - S.Awake, 0.1);
                            _lsRes["C_tries"] = _lsTries;
                            LsNext("done");
                        }
                        else if (_lsTries >= 6 || _lsT > 20.0)
                        {
                            _lsRes["C_tries"] = _lsTries;
                            LsNext("done");
                        }
                        else if (_lsT > 0.0 && !holds && Flat(f2.Pos - R.RickHome).Length() > 7.0f)
                        {
                            R.Respawn(W, f2, R.RickHome + new Vec3(0.0f, 1, 7.0f));
                            R.Respawn(W, f1, R.RickHome + new Vec3(0.0f, 1, 8.2f));
                        }
                    }
                    break;
            }
        }

        /// <summary>game.gd:3375-3384 _ls_next.</summary>
        void LsNext(string c)
        {
            _lsCase = c;
            _lsSt = "setup";
            _lsT = 0.0;
            _lsFired = false;
            if (S.HeldPid != 0)
                R.DropHeld(W, false);
            if (W.Player(S.EatenPid) is RickBody e)
                R.Spit(W, e);
        }

        /// <summary>game.gd:3388-3401 _lab_feed: a burger appears in a feeder's hands, then it throws it at his face.</summary>
        void LabFeed(RickBody f)
        {
            var to = Mouth - f.Pos;
            double cd = _labCd.TryGetValue(f.Pid, out var c0) ? c0 : double.NaN;
            if (f.Grab == 0)
            {
                if (double.IsNaN(cd) || S.Now - cd > 0.6)
                {
                    _labCd[f.Pid] = S.Now;
                    SpawnFoodAt("burger", f.Pos + Vec3.Normalize(Flat3(to)) * 0.7f + Vec3.UnitY * 0.1f);
                }
                LabIn[f.Pid] = new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(to)), B = 2 };
            }
            else if (S.Now - (double.IsNaN(cd) ? 0.0 : cd) > 0.35)
            {
                R.BotThrow(W, f, Mouth + new Vec3((float)W.G.RandfRange(-0.3, 0.3), (float)W.G.RandfRange(-0.3, 0.3), 0));
                LabIn[f.Pid] = new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(to)), B = 0 };
            }
        }

        /// <summary>game.gd:2110-2140 _bot_throw for a held PLAYER (Core's BotThrow resolves the props it tracks): the
        /// same search over camera aims and wind-ups, with the body's mass.</summary>
        void BotThrowBody(RickBody p, RickBody t, Vec3 target)
        {
            if (!(PlayerOf(t.Pid) is PlayerBody tb))
                return;
            var flat = new Vec3(target.X - p.Pos.X, 0, target.Z - p.Pos.Z);
            if (flat.Length() > 0.05f)
            {
                p.AimFlat = Vec3.Normalize(flat);
                p.Facing = p.AimFlat;
            }
            double bestE = 1e9, bestC = 1.0;
            var bestAim = p.Aim;
            foreach (var av in RickAim.HumanAims(p.AimFlat, 6.0))
                for (int ci = 0; ci < 11; ci++)
                {
                    double c = 0.3 + ci * 0.07;
                    double e = R.Closest(t.Pos, RickAim.ThrowVelocity(Math.Min(c, 1.0), tb.Mass, true, p.Vel, av, p.AimFlat), target);
                    if (e < bestE)
                    {
                        bestE = e;
                        bestAim = av;
                        bestC = Math.Min(c, 1.0);
                    }
                }
            p.Aim = bestAim;
            var v = RickAim.ThrowVelocity(bestC, tb.Mass, true, p.Vel, p.Aim, p.AimFlat);
            W.Ev.Calls.Add(new RickCall(RickCallKind.Throw, p.Pid, bestC, "", null, 0, v));
        }
    }
}
