using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.BigRick;
using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using CoreRig = SmuckoDome.Core.Modes.BigRick.RickRig;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>games/big_rick/game.gd's labs (cards P4-BR-19..23); boss_mouth / reach / tells / snack are in
    /// BigRickMode.Labs2.cs. Here: boss_run / boss_scale / boss_scale_16
    /// (game.gd:3681-3711 _lab_run_report: a whole match with bots, then the report) and boss_leave (:3727-3746: one of
    /// four leaves 3 s into APPETIZERS; Rick's HP shrinks to a 3-crew Rick at the same AWAKE %). boss_mouth / reach /
    /// tells / snack: Labs2. boss_keg (:2420-2556): the MAIN COURSE hose, only camera aims: per
    /// distance whether any pitch reaches his mouth, then how long he takes to tip: small crew (self-pump), pumped (a bot
    /// on the PUMP button), crowd (4 players, nobody pumping).</summary>
    public sealed partial class BigRickMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;

        /// <summary>_lt_in: the labs' scripted inputs (boss_tells / boss_snack / boss_keg: bot_input returns these, else {}).</summary>
        public readonly GdDict<int, RickBotInput> LabIn = new GdDict<int, RickBotInput>();

        /// <summary>(round_tick's lab dispatch, game.gd:633-642: inside the rules call, after Core's round tick)</summary>
        void LabRoundTick(double dt)
        {
            switch (Lab)
            {
                case "boss_mouth": LabMouth(dt); break;
                case "boss_mouth_reach": LabReach(dt); break;
                case "boss_keg": LabKeg(dt); break;
                case "boss_tells": LabTells(dt); break;
                case "boss_snack": LabSnack(dt); break;
            }
        }

        /// <summary>Core's lab hooks, set only in their labs (game.gd gates each call on Net.lab).</summary>
        void LabHooks()
        {
            if (Lab == "boss_mouth" || Lab == "boss_mouth_reach" || Lab == "boss_keg" || Lab == "boss_tells" || Lab == "boss_snack")
                S.LabTick = LabRoundTick;
            if (Lab.StartsWith("boss_mouth", StringComparison.Ordinal))
                S.LabMouthHit = LabMHit;
            if (Lab == "boss_tells")
                S.LabTellHit = (pid, how) => _ltHits.Add(pid);
            if (Lab == "boss_snack")
                S.LabSnackEvent = LsEvent;
        }

        // ------------------------------------------------------------------ boss_keg (game.gd:2420-2556)

        static readonly double[] KegDists = { 5.0, 8.0, 11.0, 14.0, 17.0 };
        const double KegTimeD = 9.0;
        string _lkSt = "setup";
        double _lkT, _lkDist, _lkPsiMax;
        int _lkI;
        Vec3 _lkSpot, _lkDir, _lkRick;
        string? _lkPress;
        bool _lkPadPumped;
        readonly GdDict<string, object?> _lkOut = new GdDict<string, object?>();

        static Vec3 Flat3(Vec3 v) => new Vec3(v.X, 0, v.Z);
        static Vec2 Flat(Vec3 v) => new Vec2(v.X, v.Z);

        void LabKeg(double dt)
        {
            var p = W.Player(1);
            if (p == null || S.Hoses.Count == 0 || EntOf(S.Hoses[0].Eid) == null)
                return;
            var h = S.Hoses[0];
            _lkT += dt;
            if (_lkSt != "setup")
            {
                S.RickPos = _lkRick;
                var to = p.Pos - S.RickPos;
                S.Yaw = Math.Atan2(to.X, to.Z);
                S.RigYaw = (float)S.Yaw;   // (rick.rotation.y = _yaw: his mouth turns now)
            }
            switch (_lkSt)
            {
                case "setup":
                {
                    var anchor = h.Anchor;
                    var dir = Vec3.Normalize(Flat3(R.RickHome - anchor));
                    _lkDir = dir;
                    _lkSpot = new Vec3(anchor.X, 1.0f, anchor.Z) + dir * (float)(R.HoseTether - 0.5);
                    R.Respawn(W, p, _lkSpot);
                    _lkSt = "place";
                    break;
                }
                case "place":
                {
                    double dist = _lkI >= KegDists.Length ? KegTimeD : KegDists[_lkI];
                    double fo = Flat(CoreRig.Mouth(S) - S.RickPos).Length();
                    _lkRick = new Vec3(_lkSpot.X, 0, _lkSpot.Z) + _lkDir * (float)(dist + fo);
                    _lkDist = dist;
                    _lkSt = "settle";
                    _lkT = 0.0;
                    break;
                }
                case "settle":
                {
                    var tf = CoreRig.Mouth(S) - p.Pos;
                    LabIn[1] = new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(Flat3(tf)), B = 0 };
                    if (S.HoseBy[0] != 1)
                        R.TakeHose(W, 0, p);
                    if (_lkT > 1.0 && S.HoseBy[0] == 1)
                    {
                        if (_lkI < KegDists.Length)
                        {
                            _lkOut[GdFormat.F("%dm", (long)_lkDist)] = KegSweep(p, h);
                            _lkI++;
                            _lkSt = "place";
                        }
                        else
                        {
                            _lkSt = "small";
                            _lkT = 0.0;
                            S.Wobble = 0.0;
                        }
                    }
                    break;
                }
                case "small": case "pumped": case "crowd":
                {
                    string phase = _lkSt;
                    var sw = KegSweep(p, h);
                    double deg = sw.TryGetValue("mid", out var mv) ? Convert.ToDouble(mv) : 0.0;
                    var tf = Vec3.Normalize(Flat3(CoreRig.Mouth(S) - p.Pos));
                    double r = GdMath.DegToRad(deg);
                    LabIn[1] = new RickBotInput { M = Vec2.Zero, A = Vec3.Normalize(tf * (float)Math.Cos(r) + Vec3.UnitY * (float)Math.Sin(r)), B = 4 };
                    var bot = W.Player(900);
                    if (bot != null)
                    {
                        if (phase == "pumped")
                        {
                            // The PUMP button: stand in front of the keg, aim at the button, hold {grab}.
                            if (Flat(bot.Pos - R.PumpPos(S, 0)).Length() > 1.0f)
                                R.Respawn(W, bot, R.PumpPos(S, 0) + Vec3.UnitY * 0.3f);
                            LabIn[900] = R.BotPump(W, 900, 0, bot.Pos);
                            _lkPsiMax = Math.Max(_lkPsiMax, S.Psi[0]);
                            if (_lkPress == null)
                                _lkPress = WorldBtns.Press(900, "m", "pump0");   // a click: "" = it works from there
                        }
                        else
                        {
                            // The old pad: standing where the pump spot was and holding {use}, not aimed at it: nothing.
                            var oldPad = R.Kegs[0] + new Vec3(0, 0, 1.4f);
                            if (Flat(bot.Pos - oldPad).Length() > 0.6f)
                                R.Respawn(W, bot, oldPad + Vec3.UnitY * 0.95f);
                            WorldBtns.AimAt(900, "");
                            LabIn[900] = new RickBotInput { M = Vec2.Zero, A = new Vec3(0, 0, 1), B = _lkT % 1.0 < 0.5 ? 8 : 0 };
                            if (S.Pumping[0])
                                _lkPadPumped = true;
                        }
                    }
                    if (S.St == "tipped" || _lkT > 40.0)
                    {
                        _lkOut[phase + "_s"] = S.St == "tipped" ? GdMath.Snapped(_lkT, 0.1) : -1.0;
                        _lkOut[phase + "_dist"] = sw["dist"];
                        R.ToIdle(W);
                        R.SetPose(S, "idle");
                        S.Wobble = 0.0;
                        _lkT = 0.0;
                        if (phase == "small")
                            _lkSt = "pumped";
                        else if (phase == "pumped")
                        {
                            S.PumpT = new[] { -9.0, -9.0 };
                            S.Psi = new[] { 0.0, 0.0 };
                            WorldBtns.AimAt(900, "");
                            LabIn[900] = new RickBotInput();
                            Gs.SpawnAt("player", RoundSpawn(902, 3), Quat.Identity, new GdDict<string, object?>
                            {
                                ["peer"] = 902L, ["name"] = "BotC", ["color"] = new List<object?> { 0.5, 0.9, 0.6 },
                            });
                            Bots.Add(902);   // a 4th player: no more self-pumping, nobody on the pump
                            _lkSt = "crowd";
                        }
                        else
                            KegReport();
                    }
                    break;
                }
            }
        }

        void KegReport()
        {
            foreach (var kv in _lkOut) LabM[kv.Key] = kv.Value;
            bool ok = true;
            foreach (var k in new[] { "5m", "8m", "11m", "14m" })
                ok = ok && _lkOut.TryGetValue(k, out var o) && o is GdDict<string, object?> od && od["hit"] is bool hb && hb;
            foreach (var (k, lim) in new[] { ("pumped_s", 6.0), ("small_s", 12.0), ("crowd_s", 20.0) })
            {
                double v = Convert.ToDouble(_lkOut.Get(k, -1.0));
                ok = ok && v > 0.0 && v <= lim;
            }
            LabM["button_press"] = _lkPress ?? "never";
            LabM["psi_max"] = GdMath.Snapped(_lkPsiMax, 0.01);
            LabM["held_ticks"] = WorldBtns is WorldButtonsNode wbn ? wbn.Held : -1;
            LabM["old_pad_pumps"] = _lkPadPumped;
            ok = ok && (_lkPress ?? "never") == "" && _lkPsiMax >= 0.99 && !_lkPadPumped;
            LabM["result"] = ok ? "ok" : "FAIL";
            LabDone = true;
        }

        /// <summary>game.gd:2526-2552 _keg_sweep: every camera pitch (0 = level, down to -60) the hose can be aimed with:
        /// which ones reach his mouth.</summary>
        GdDict<string, object?> KegSweep(RickBody p, RickEnt h)
        {
            var m = CoreRig.Mouth(S);
            var tf = Vec3.Normalize(Flat3(m - p.Pos));
            p.AimFlat = tf;
            R.PlaceHose(p, h, 0.0);
            var hits = new List<double>();
            double levelY = -99.0;
            double want = Flat(m - h.Pos).Length();
            for (int k = 0; k < 61; k++)
            {
                double deg = -k;
                double up = GdMath.Clamp(0.75 + Math.Sin(GdMath.DegToRad(deg)) * 1.6, 0.1, 1.8);
                var pts = R.SprayPoints(h.Pos, h.Fwd, 16, 0.07, up);
                foreach (var q in pts)
                    if (Vec3.Distance(q, m) < R.MouthRadius(S) + 1.0)
                    {
                        hits.Add(deg);
                        break;
                    }
                if (k == 0)
                    foreach (var q in pts)
                        if (Flat(q - h.Pos).Length() >= want)
                        {
                            levelY = q.Y;
                            break;
                        }
            }
            var o = new GdDict<string, object?>
            {
                ["hit"] = hits.Count > 0, ["mouth_y"] = GdMath.Snapped(m.Y, 0.01), ["level_y"] = GdMath.Snapped(levelY, 0.01), ["dist"] = GdMath.Snapped(want, 0.1),
            };
            if (hits.Count > 0)
            {
                o["pitch"] = hits[0];
                o["mid"] = (hits[0] + hits[hits.Count - 1]) * 0.5;
            }
            return o;
        }

        bool _runDone;
        double _llT;
        bool _llDone;
        (double Total, double Pct, int Crew)? _llBefore;

        /// <summary>game.gd:3681-3700 _lab_run_report (server_tick, after the round machine).</summary>
        void LabServerAfter(double dt)
        {
            if (Lab == "boss_leave")
                LabLeave();
            if (!(Lab == "boss_run" || Lab.StartsWith("boss_scale", StringComparison.Ordinal)) || _runDone)
                return;
            bool decided = S.RoundN >= 3 || S.Won;
            if (!(Phase == RoundPhase.Done || (Phase == RoundPhase.Post && decided && Rounds.PhaseT <= 0.1)))
                return;
            _runDone = true;
            int crew = W.CrewN;
            int Sum(GdDict<int, int> d) { int n = 0; foreach (var kv in d) n += kv.Value; return n; }
            double SumF(GdDict<int, double> d) { double n = 0; foreach (var kv in d) n += kv.Value; return n; }
            LabM["crew"] = crew;
            LabM["hp"] = GdMath.Snapped(S.Total, 0.1);
            LabM["result"] = S.Won ? "win" : "loss";
            LabM["finish"] = S.Won ? S.Finish : "after-party";
            LabM["notch_66"] = S.NotchHit.Get(0, -1.0);
            LabM["notch_33"] = S.NotchHit.Get(1, -1.0);
            LabM["t"] = GdMath.Snapped(S.MatchT, 0.1);
            LabM["dessert_left"] = S.Won ? GdMath.Snapped(S.RoundLeft, 0.1) : 0.0;
            LabM["awake_left"] = GdMath.Snapped(S.Awake / Math.Max(S.Total, 1.0), 0.01);
            LabM["wipes"] = S.Wipes;
            LabM["tips"] = S.Tips;
            LabM["eaten"] = Sum(S.Eaten);
            LabM["fed_friend"] = Sum(S.FedFriend);
            LabM["downs"] = Sum(S.Downs);
            LabM["mouth_hits"] = Sum(S.MouthHits);
            LabM["food_max"] = S.FoodMax;
            LabM["food_cap"] = R.FoodCap(crew);
            LabM["cake_out"] = S.Finale;
            LabM["poured"] = GdMath.Snapped(SumF(S.Poured), 0.01);
            LabM["pumped_s"] = (int)SumF(S.Pumped);
            LabM["cake_best"] = GdMath.Snapped(S.CakeBest, 0.1);
            LabM["chugged"] = (int)S.Chugged;
            LabM["spawns_in"] = R.SpawnsOk(crew);
            LabM["verdict"] = S.FoodMax <= R.FoodCap(crew) && ResultsText().Length > 0 && R.SpawnsOk(crew) ? "ok" : "FAIL";
            LabDone = true;
        }

        /// <summary>game.gd:3727-3746 _lab_leave.</summary>
        void LabLeave()
        {
            if (Phase != RoundPhase.Play || _llDone)
                return;
            _llT += 1.0 / 60.0;
            if (_llT < 3.0)
                return;
            if (_llBefore == null)
            {
                S.Awake = S.Total * 0.8;
                _llBefore = (S.Total, S.Awake / S.Total, W.CrewN);
                int leaver = PlayerOf(903) != null ? 903 : 902;
                // game.gd _on_player_left: the body goes, the inputs, then the mode hears it
                if (PlayerOf(leaver) is PlayerBody lp)
                    Gs.Despawn(lp.Eid);
                Game.Inputs.Remove(leaver);
                Bots.Remove(leaver);
                OnPlayerLeft(leaver);
                return;
            }
            _llDone = true;
            var b = _llBefore.Value;
            double want = R.HpFor(S.Difficulty, Math.Max(W.CrewN, 2.0));
            LabM["crew_before"] = b.Crew;
            LabM["crew_after"] = W.CrewN;
            LabM["hp_before"] = GdMath.Snapped(b.Total, 0.1);
            LabM["hp_after"] = GdMath.Snapped(S.Total, 0.1);
            LabM["want"] = GdMath.Snapped(want, 0.1);
            LabM["awake_pct_before"] = GdMath.Snapped(b.Pct, 0.001);
            LabM["awake_pct_after"] = GdMath.Snapped(S.Awake / S.Total, 0.001);
            bool ok = W.CrewN == b.Crew - 1 && Math.Abs(S.Total - want) < 0.5 && S.Total < b.Total && Math.Abs(S.Awake / S.Total - b.Pct) < 0.002;
            LabM["result"] = ok ? "ok" : "FAIL";
            LabDone = true;
        }

        /// <summary>(labs / tests) the beer hoses out now, as a MAIN COURSE setup does (game.gd:3004-3020).</summary>
        public void LabSpawnHoses()
        {
            SyncIn();
            Core.Modes.BigRick.RickRules.SpawnHoses(W);
            ApplyOut();
        }

        /// <summary>game.gd:1899-1900 bot_input's lab branch: boss_tells / boss_snack / boss_keg play _lt_in (else {}).</summary>
        RickBotInput? LabBotInput(int pid, double t) =>
            Lab == "boss_tells" || Lab == "boss_snack" || Lab == "boss_keg" ? (LabIn.TryGetValue(pid, out var i) ? i : new RickBotInput()) : null;
    }
}
