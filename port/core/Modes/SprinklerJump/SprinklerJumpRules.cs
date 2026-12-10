using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.SprinklerJump
{
    /// <summary>
    /// games/sprinkler_jump/game.gd, the pure parts: the arm's speed schedule and spin, the hit test, knock-outs,
    /// escapes, the porch, the round end, overtime, the bots and the unstuck rule.
    /// Engine side (phase 4, on RoundModeBase): META, build_static, the arm entity (_spawn_arm, _arm_parts: a
    /// kinematic with parts at Ang), spray / steam / whoosh fx (SpinTick returns when to spray), applying the knock
    /// impulse, server_tick wiring (bot inputs, then the round machine, then SpinTick and PendingTick), the labs
    /// (_sj_tick, is_over, _spawn_my_bots), extra_results (three award() lines over Cleared / ShovesIn / FirstOut),
    /// prompt_for, unstuck_point. Global randomness (randf / randf_range) comes in as a GodotGlobalRandom.
    /// </summary>
    public static class SprinklerJumpRules
    {
        /// <summary>game.gd:50 arm reach from the hub.</summary>
        public const double ArmR = 7.0;
        /// <summary>game.gd:51 fence ring.</summary>
        public const double YardR = 7.7;
        /// <summary>game.gd:52</summary>
        public const double HubR = 0.6;
        /// <summary>game.gd:53 tall enough that nobody can stand on it to dodge the low arm.</summary>
        public const double HubH = 1.6;
        /// <summary>game.gd:54 low arm centre height.</summary>
        public const double LowY = 0.33;
        /// <summary>game.gd:55</summary>
        public const double PipeR = 0.17;
        /// <summary>game.gd:56 feet below this when the low arm passes = hit.</summary>
        public const double LowTop = 0.45;
        /// <summary>game.gd:57 high arm centre height.</summary>
        public const double HighY = 2.05;
        /// <summary>game.gd:58 head above this when the high arm passes = hit (standing head ~1.7).</summary>
        public const double HighBot = 1.9;
        /// <summary>game.gd:59</summary>
        public const double BodyR = 0.35;
        /// <summary>game.gd:60 player capsule: centre to feet.</summary>
        public const double HalfH = 0.85;
        /// <summary>game.gd:61 seconds between speed changes.</summary>
        public const double Step = 6.0;
        /// <summary>game.gd:62 from here on a speed-up every OT_STEP s (round_time is 55).</summary>
        public const double Overtime = 40.0;
        /// <summary>game.gd:63</summary>
        public const double OtStep = 2.5;
        /// <summary>game.gd:64 rad/s added at each of those.</summary>
        public const double OtAdd = 0.5;
        /// <summary>game.gd:65</summary>
        public const double OtCap = 1.7;
        /// <summary>game.gd:66 no hits until the arm has turned this far after GO.</summary>
        public const double Grace = Math.PI * 0.5;
        /// <summary>game.gd:67 overtime (the clock ran out with 2+ dry): two low arms, +BUZZER_ADD every this many s.</summary>
        public const double BuzzerStep = 1.5;
        /// <summary>game.gd:68</summary>
        public const double BuzzerAdd = 0.5;
        /// <summary>game.gd:69 at this speed two arms come round faster than anyone can stay in the air.</summary>
        public const double BuzzerCap = 7.0;
        /// <summary>game.gd:70 hiss + spray this long before each change.</summary>
        public const double Warn = 1.6;
        /// <summary>game.gd:71 rad/s^2: how fast the arm reaches a new speed (and turns round on a reversal).</summary>
        public const double SpinAccel = 2.6;
        /// <summary>game.gd:72 lie on the lawn this long, then you're sent to the porch.</summary>
        public const double OutDelay = 1.4;
        /// <summary>game.gd:73</summary>
        public static readonly Vector3 Porch = new Vector3(0, 0, 11.0f);
        /// <summary>game.gd:124 _init round_time.</summary>
        public const double RoundTime = 55.0;
        /// <summary>game.gd:128 _init kill_y.</summary>
        public const double KillY = -6.0;

        /// <summary>game.gd:75-79 per round: arms, start speed, step, cap (rad/s), reversals, name.</summary>
        public static readonly SjCfg[] RoundsCfg =
        {
            new SjCfg { Arms = "low", W0 = 1.6, Step = 0.42, Cap = 4.4, Rev = false, Name = "ONE ARM" },
            new SjCfg { Arms = "low2", W0 = 1.2, Step = 0.28, Cap = 2.8, Rev = true, Name = "TWO ARMS" },
            new SjCfg { Arms = "lowhigh", W0 = 1.3, Step = 0.3, Cap = 2.6, Rev = true, Name = "HIGH ARM TOO" },
        };

        /// <summary>game.gd:80 puddles: [radius from the hub, angle, puddle radius].</summary>
        public static readonly double[][] Puddles =
        {
            new[] { 3.2, 0.4, 1.0 }, new[] { 5.4, 1.9, 1.2 }, new[] { 2.4, 2.9, 0.8 },
            new[] { 4.8, 3.9, 1.1 }, new[] { 5.6, 5.2, 0.9 }, new[] { 3.8, 5.9, 1.0 },
        };

        /// <summary>game.gd:81-82</summary>
        public static readonly string[] BotNames = { "Gnome", "Hosepipe", "Mulch", "Daisy", "Turf", "Rake", "Clover", "Divot",
            "Hedge", "Weed", "Pansy", "Nozzle", "Sod", "Thatch", "Puddle" };

        const double Tau = Math.PI * 2.0;

        /// <summary>game.gd:190 the round's row: ROUNDS_CFG[clampi(n - 1, 0, size - 1)].</summary>
        public static SjCfg CfgFor(int n) => RoundsCfg[(int)GdMath.ClampI(n - 1, 0, RoundsCfg.Length - 1)];

        /// <summary>game.gd:174-180 round_spawn: a ring (two rings over 6 players). <paramref name="n"/> = everyone().size().</summary>
        public static Vector3 RoundSpawn(int i, int n)
        {
            n = Math.Max(n, 1);
            double r = 4.2;
            if (n > 6)
                r = i % 2 == 0 ? 3.0 : 5.4;
            double a = Tau * i / n + 0.3;
            return new Vector3((float)(Math.Cos(a) * r), 1.0f, (float)(Math.Sin(a) * r));
        }

        /// <summary>game.gd:375-381 pname_of: the roster name, else the body's name, else "someone".</summary>
        public static string PNameOf(SjRoster roster, int pid)
        {
            if (roster.Names.TryGetValue(pid, out var n))
                return n;
            if (roster.Bodies.TryGetValue(pid, out var b) && b.PName != "")
                return b.PName;
            return "someone";
        }

        /// <summary>game.gd:183-224 setup_round(n) without the labs (184-189, 191-194, 210-219) and without the arm
        /// entity (224: the engine spawns it after this, at Ang). Draws: GapAngle (one randf() only with nobody
        /// there), then one randf() for the spin direction.</summary>
        public static void SetupRound(SjState s, int n, SjRoster roster, GodotGlobalRandom g)
        {
            s.Cfg = CfgFor(n);
            s.Clock = 0.0;
            s.Events = 0;
            s.NextT = Step;
            s.OtFirst = -1;
            s.Warned = false;
            s.NextKind = "faster";
            s.Out.Clear();
            s.Pending.Clear();
            s.LastShove.Clear();
            s.Travel = 0.0;
            foreach (int pid in roster.Everyone)
                if (roster.Bodies.TryGetValue(pid, out var p))
                    p.Eliminated = false;
            s.Ang = GapAngle(s, roster, g);
            s.PrevAng = s.Ang;
            s.Omega = 0.0;
            s.TargetW = s.Cfg.W0;
            s.SpinDir = g.Randf() < 0.5 ? 1.0 : -1.0;
        }

        /// <summary>game.gd:228-229 round_banner: "ROUND 2  ·  TWO ARMS".</summary>
        public static string RoundBanner(int roundN, string cfgName) => GdFormat.F("ROUND %d  ·  %s", roundN, cfgName);

        /// <summary>game.gd:233-256 _gap_angle: the middle of the biggest gap between the players' angles (so nobody
        /// starts under the arm); appends the lab's clearance figure to StartClear. Nobody there: randf() * TAU.</summary>
        public static double GapAngle(SjState s, SjRoster roster, GodotGlobalRandom g)
        {
            var phis = new List<double>();
            foreach (int pid in roster.Everyone)
                if (roster.Bodies.TryGetValue(pid, out var p))
                    phis.Add(Math.Atan2(-p.Pos.Z, p.Pos.X));
            if (phis.Count == 0)
                return g.Randf() * Tau;
            GdSort.Custom(phis, (a, b) => a < b);
            double best = Tau;
            double at = phis[0] + Math.PI;
            if (phis.Count > 1)
            {
                best = 0.0;
                for (int j = 0; j < phis.Count; j++)
                {
                    double a0 = phis[j];
                    double a1 = phis[(j + 1) % phis.Count] + (j == phis.Count - 1 ? Tau : 0.0);
                    if (a1 - a0 > best)
                    {
                        best = a1 - a0;
                        at = a0 + (a1 - a0) * 0.5;
                    }
                }
            }
            double clear = Tau;
            foreach (double f in phis)
                clear = Math.Min(clear, Math.Abs(GdMath.Wrapf(f - at, -Math.PI, Math.PI)));
            s.StartClear.Add(GdMath.Snapped(clear / Math.Max(best * 0.5, 0.001), 0.01));
            return GdMath.Wrapf(at, -Math.PI, Math.PI);
        }

        /// <summary>game.gd:292-300 _arms: (angle offset, high?) for each arm of the layout (anything else: one low arm).</summary>
        public static List<(double Offset, bool High)> Arms(string arms)
        {
            switch (arms)
            {
                case "low2": return new List<(double, bool)> { (0.0, false), (Math.PI, false) };
                case "lowhigh": return new List<(double, bool)> { (0.0, false), (Math.PI, true) };
                case "high": return new List<(double, bool)> { (0.0, true) };
            }
            return new List<(double, bool)> { (0.0, false) };
        }

        /// <summary>game.gd:320-337 _spin_tick: the arm eases toward its speed (0.4 rad/s after the round, still
        /// otherwise) and turns. Returns true when the spray / whoosh fx are due (every 0.55 s while playing and
        /// turning at 0.3 rad/s or more): the engine puffs them at each of Arms(Cfg.Arms).</summary>
        public static bool SpinTick(SjState s, string phase, double dt)
        {
            double want = phase == "play" ? s.TargetW * s.SpinDir : (phase == "post" ? 0.4 * s.SpinDir : 0.0);
            s.Omega = GdMath.MoveToward(s.Omega, want, SpinAccel * dt);
            s.PrevAng = s.Ang;
            s.Ang = GdMath.Wrapf(s.Ang + s.Omega * dt, -Math.PI, Math.PI);
            if (phase != "play" || Math.Abs(s.Omega) < 0.3)
                return false;
            s.SprayT -= dt;
            if (s.SprayT <= 0.0)
            {
                s.SprayT = 0.55;
                return true;
            }
            return false;
        }

        /// <summary>game.gd:340-347 _pending_tick: the soaked lie on the lawn OUT_DELAY s, then go to the porch.</summary>
        public static void PendingTick(SjState s, double dt, SjRoster roster, GodotGlobalRandom g, SjEvents ev)
        {
            foreach (int pid in s.Pending.Keys())
            {
                s.Pending[pid] = s.Pending[pid] - dt;
                if (s.Pending[pid] <= 0.0)
                {
                    s.Pending.Remove(pid);
                    if (roster.Bodies.TryGetValue(pid, out var p))
                        ToPorch(p, g, ev);
                }
            }
        }

        /// <summary>game.gd:426-427 bench_spot (and _to_porch's spot): somewhere on the porch. Two draws, x then z.</summary>
        public static Vector3 PorchSpot(GodotGlobalRandom g)
        {
            float x = (float)g.RandfRange(-3.5, 3.5);
            float z = (float)g.RandfRange(-0.6, 1.2);
            return Porch + new Vector3(x, 1.4f, z);
        }

        /// <summary>game.gd:350-352 _to_porch: respawn on the porch, eliminated.</summary>
        public static void ToPorch(SjBody p, GodotGlobalRandom g, SjEvents ev)
        {
            ev.Calls.Add(new SjCall(SjCallKind.Respawn, p.Pid, PorchSpot(g), null));
            p.Eliminated = true;
        }

        /// <summary>game.gd:355-370 round_tick (server, "play" only) without the labs: the clock, the speed schedule,
        /// hits, escapes, then the round ends when one (or nobody) is left dry (an End call).</summary>
        public static void RoundTick(SjState s, double dt, bool overtime, SjRoster roster, GodotGlobalRandom g, SjEvents ev)
        {
            s.Clock += dt;
            s.TickDt = dt;
            s.HitThisTick.Clear();
            ScheduleTick(s, overtime, ev);
            HitsTick(s, roster, ev);
            EscapeTick(s, roster, g, ev);
            var alive = AliveIds(s, roster);
            int n = roster.Everyone.Count;
            if (n >= 2 && alive.Count <= 1)
                ev.Calls.Add(new SjCall(SjCallKind.End, 0, Vector3.Zero, alive.Count > 0 ? alive : new List<int>(s.HitThisTick)));
            else if (n == 1 && alive.Count == 0)
                ev.Calls.Add(new SjCall(SjCallKind.End, 0, Vector3.Zero, new List<int>()));
        }

        /// <summary>game.gd:384-389 alive_ids: everyone not out who still has a body. (timeout_winners, :392-394, is
        /// the same list.)</summary>
        public static List<int> AliveIds(SjState s, SjRoster roster)
        {
            var ids = new List<int>();
            foreach (int pid in roster.Everyone)
                if (!s.Out.Has(pid) && roster.Bodies.Has(pid))
                    ids.Add(pid);
            return ids;
        }

        /// <summary>game.gd:399-410 overtime_begin: two low arms, no reversals, at least the cap, the buzzer timer.
        /// Returns true when the arm entity must be rebuilt (it was not two low arms already). Always starts overtime.</summary>
        public static bool OvertimeBegin(SjState s)
        {
            s.OtRounds += 1;
            bool two = s.Cfg.Arms == "low2";
            s.Cfg = s.Cfg with { Arms = "low2", Rev = false };
            s.TargetW = Math.Max(s.TargetW, s.Cfg.Cap);
            s.BuzzT = BuzzerStep;
            return !two;
        }

        /// <summary>game.gd:433-474 _schedule_tick: speed-ups (and reversals from round 2) every STEP s, each warned
        /// WARN s ahead ("HSSSSS..."); from OVERTIME a speed-up every OT_STEP s past the cap; in the buzzer's overtime
        /// +BUZZER_ADD every BUZZER_STEP s up to BUZZER_CAP. Steam fx are the engine's.</summary>
        public static void ScheduleTick(SjState s, bool overtime, SjEvents ev)
        {
            if (overtime)
            {
                s.BuzzT -= s.TickDt;
                if (s.BuzzT <= 0.0)
                {
                    s.BuzzT = BuzzerStep;
                    s.TargetW = Math.Min(s.TargetW + BuzzerAdd, BuzzerCap);
                }
                return;
            }
            if (s.Cfg.Step <= 0.0 && !s.Cfg.Rev)
                return;
            bool ot = s.NextT >= Overtime;
            double warn = !ot ? Warn : 0.9;
            if (!s.Warned && s.Clock >= s.NextT - warn)
            {
                s.Warned = true;
                s.NextKind = "faster";
                if (!ot && s.Cfg.Rev && s.Events % 3 == 1)
                    s.NextKind = "reverse";
                else if (!ot && s.TargetW >= s.Cfg.Cap - 0.01)
                    s.NextKind = s.Cfg.Rev ? "reverse" : "none";
                if (s.NextKind != "none" && !ot)
                    ev.Said.Add(("HSSSSS...", false));
            }
            if (s.Clock >= s.NextT)
            {
                s.Events += 1;
                s.Warned = false;
                if (s.NextKind == "reverse")
                {
                    s.SpinDir = -s.SpinDir;
                    ev.Said.Add(("REVERSE!", true));
                }
                else if (s.NextKind == "faster")
                {
                    double cap = s.Cfg.Cap * (ot ? OtCap : 1.0);
                    s.TargetW = Math.Min(s.TargetW + (ot ? OtAdd : s.Cfg.Step), cap);
                    if (ot && s.Events == s.OtFirst)
                        ev.Said.Add(("FULL BLAST!", true));
                    else if (!ot)
                        ev.Said.Add(("FASTER!", false));
                }
                s.NextT = s.NextT + (s.NextT + Step < Overtime ? Step : OtStep);
                if (s.NextT >= Overtime && s.OtFirst < 0)
                    s.OtFirst = s.Events + 1;
            }
        }

        /// <summary>game.gd:477-511 _hits_tick: each arm's sweep since the last tick against every dry player's angle
        /// (after GRACE of travel). Low arm: feet below LOW_TOP = hit; high arm: head above HIGH_BOT = hit. A clean
        /// crossing counts as a jump (Cleared) or a duck (Ducked).</summary>
        public static void HitsTick(SjState s, SjRoster roster, SjEvents ev)
        {
            double dang = GdMath.Wrapf(s.Ang - s.PrevAng, -Math.PI, Math.PI);
            s.Travel += Math.Abs(dang);
            if (s.Travel < Grace)
                return;
            foreach (int pid0 in roster.Everyone)
            {
                if (!roster.Bodies.TryGetValue(pid0, out var p))
                    continue;
                int pid = p.Pid;
                if (s.Out.Has(pid))
                    continue;
                SjHit h = HitTest(p.Pos, s.PrevAng, dang, s.Cfg.Arms);
                s.Ducked += h.Ducked;
                for (int k = 0; k < h.Cleared; k++)
                    ModeScoring.Bump(s.Cleared, pid);
                if (h.Hit)
                    KnockOut(s, p, h.High, dang != 0.0 ? GdMath.Sign(dang) : 1.0, new Vector2(p.Pos.X, p.Pos.Z).LengthGd(), roster, ev);
            }
        }

        /// <summary>game.gd:489-511, the hit test of _hits_tick for one body at <paramref name="pos"/> as a function of
        /// the arm angle before the tick and its wrapped turn <paramref name="dang"/> (wrapf(ang - prev_ang, -PI, PI)).
        /// Out of the arm's reach (past ARM_R + BODY_R or inside the hub): nothing. The grace and "already out" checks
        /// stay with the caller.</summary>
        public static SjHit HitTest(Vector3 pos, double prevAng, double dang, string arms)
        {
            double r = new Vector2(pos.X, pos.Z).LengthGd();
            if (r > ArmR + BodyR || r < HubR - 0.2)
                return default;
            double phi = Math.Atan2(-pos.Z, pos.X);
            double w = (PipeR + BodyR) / Math.Max(r, 0.5);
            int cleared = 0;
            int ducked = 0;
            foreach (var a in Arms(arms))
            {
                double a0 = prevAng + a.Offset;
                double d0 = GdMath.Wrapf(phi - a0, -Math.PI, Math.PI);
                double d1 = d0 - dang;
                bool crossing = Math.Abs(d0) < 1.0 && GdMath.Sign(d0) != GdMath.Sign(d1);
                if (!crossing && Math.Min(Math.Abs(d0), Math.Abs(d1)) >= w)
                    continue;
                bool high = a.High;
                bool hit = high ? (pos.Y + HalfH > HighBot) : (pos.Y - HalfH < LowTop);
                if (hit)
                    return new SjHit(true, high, cleared, ducked);
                if (crossing)
                {
                    if (high)
                        ducked += 1;
                    else
                        cleared += 1;
                }
            }
            return new SjHit(false, false, cleared, ducked);
        }

        /// <summary>game.gd:514-536 _knock_out: out, pending for the porch, the fling (a Knock call with the impulse per
        /// unit mass: along the arm's motion, outward and up), first-out and shoved-in credits, the "SOAKED" call.
        /// <paramref name="roster"/>.Bodies.Count = players().size().</summary>
        public static void KnockOut(SjState s, SjBody p, bool high, double dirn, double r, SjRoster roster, SjEvents ev)
        {
            int pid = p.Pid;
            s.Out[pid] = true;
            s.HitThisTick.Add(pid);
            s.HitsTotal += 1;
            s.Pending[pid] = OutDelay;
            Vector3 pos = p.Pos;
            Vector3 radial = new Vector3(pos.X, 0f, pos.Z).Normalized();
            // The arm moves along +ang: tangent of (cos a, 0, -sin a) is (-sin a, 0, -cos a).
            double phi = Math.Atan2(-pos.Z, pos.X);
            Vector3 tangent = new Vector3((float)-Math.Sin(phi), 0f, (float)-Math.Cos(phi)) * (float)dirn;
            double spd = GdMath.Clamp(Math.Abs(s.Omega) * r * 0.5, 4.0, 9.0);
            double up = high ? 3.0 : 5.0;
            Vector3 imp = tangent * (float)spd + radial * 1.5f + GdVec.Up * (float)up;
            ev.Calls.Add(new SjCall(SjCallKind.Knock, pid, imp, null));
            int left = AliveIds(s, roster).Count;
            if (s.Out.Count == 1 && roster.Bodies.Count >= 3)
                s.FirstOut[pid] = s.FirstOut.Get(pid, 0) + 1;
            var sh = s.LastShove.Get(pid, (0, -100.0));
            if (s.Clock - sh.Clock < 2.0 && sh.Shover != pid && sh.Shover != 0)
                ModeScoring.Bump(s.ShovesIn, sh.Shover);
            ev.Said.Add((GdFormat.F("%s: SOAKED%s", PNameOf(roster, pid).ToUpperInvariant(), left > 1 ? GdFormat.F("  ·  %d LEFT", left) : ""), left <= 2));
        }

        /// <summary>game.gd:540-550 _escape_tick: out of the yard (past the fence ring or through the floor) = out,
        /// straight to the porch.</summary>
        public static void EscapeTick(SjState s, SjRoster roster, GodotGlobalRandom g, SjEvents ev)
        {
            foreach (int pid0 in roster.Everyone)
            {
                if (!roster.Bodies.TryGetValue(pid0, out var p) || s.Out.Has(pid0))
                    continue;
                Vector3 pos = p.Pos;
                if (new Vector2(pos.X, pos.Z).LengthGd() > YardR + 0.6 || pos.Y < -2.0)
                {
                    s.Out[p.Pid] = true;
                    s.HitThisTick.Add(p.Pid);
                    ToPorch(p, g, ev);
                    ev.Said.Add((GdFormat.F("%s: SOAKED", PNameOf(roster, p.Pid).ToUpperInvariant()), false));
                }
            }
        }

        /// <summary>game.gd:553-556 on_player_fell: out (while playing) and to the porch.</summary>
        public static void OnPlayerFell(SjState s, SjBody p, string phase, GodotGlobalRandom g, SjEvents ev)
        {
            if (phase == "play" && !s.Out.Has(p.Pid))
                s.Out[p.Pid] = true;
            ToPorch(p, g, ev);
        }

        /// <summary>game.gd:559-562 on_player_spawned: joined mid-round = out, watches from the porch.</summary>
        public static void OnPlayerSpawned(SjState s, SjBody p, int roundN, string phase, GodotGlobalRandom g, SjEvents ev)
        {
            if (roundN > 0 && phase == "play")
            {
                s.Out[p.Pid] = true;
                ToPorch(p, g, ev);
            }
        }

        /// <summary>game.gd:565-567 on_slap(a, b): remember who shoved b, and when (for the shoved-in credit).</summary>
        public static void OnSlap(SjState s, int a, int b) => s.LastShove[b] = (a, s.Clock);

        /// <summary>game.gd:594-599 _eta: seconds until the arm at <paramref name="offset"/> reaches angle phi
        /// (+inf when it is barely turning).</summary>
        public static double Eta(SjState s, double phi, double offset)
        {
            if (Math.Abs(s.Omega) < 0.25)
                return double.PositiveInfinity;
            double aa = s.Ang + offset;
            double d = s.Omega > 0.0 ? GdMath.FPosMod(phi - aa, Tau) : GdMath.FPosMod(aa - phi, Tau);
            return d / Math.Abs(s.Omega);
        }

        /// <summary>game.gd:653 bot_input's perfect jumpers: Net.lab == "sj_jump" or (Net.lab == "sj_overtime" and not
        /// overtime). Pass the result as BotInput's perfect.</summary>
        public static bool BotPerfect(string lab, bool overtime) => lab == "sj_jump" || (lab == "sj_overtime" && !overtime);

        /// <summary>game.gd:605-658 bot_input: hold a favourite distance, shove a neighbour the arm reaches in about
        /// half a second, jump the low arm (timed, with a skill-scaled error), stay down for the high one.
        /// <paramref name="skill"/> = BotBrain.skill(pid); <paramref name="perfect"/> = the labs' perfect jumpers
        /// (Net.lab == "sj_jump", or "sj_overtime" before the buzzer; false in a real match). Null = no body.</summary>
        public static InputFrame? BotInput(SjState s, int pid, double t, string phase, SjRoster roster, double skill, bool perfect)
        {
            if (!roster.Bodies.TryGetValue(pid, out var p))
                return null;
            if (s.Out.Has(pid) || phase != "play")
            {
                Vector2 idle = phase != "play" ? new Vector2((float)Math.Sin(t * 0.5 + pid), (float)Math.Cos(t * 0.4 + pid)) * 0.2f : Vector2.Zero;
                return new InputFrame { Move = idle, Aim = GdVec.Forward };
            }
            Vector3 pos = p.Pos;
            double r = new Vector2(pos.X, pos.Z).LengthGd();
            double phi = Math.Atan2(-pos.Z, pos.X);
            double wantR = 2.4 + GdMath.FMod(pid * 1.37, 3.4);
            Vector3 radial = r > 0.1 ? new Vector3(pos.X, 0f, pos.Z).Normalized() : GdVec.Right;
            Vector3 mv = radial * (float)GdMath.Clamp((wantR - r) * 0.8, -1.0, 1.0);
            mv += new Vector3((float)Math.Sin(t * 0.6 + pid), 0f, (float)Math.Cos(t * 0.7 + pid * 1.7)) * 0.25f;
            int b = 0;
            SjBody? near = null;
            double nd = 1.4;
            foreach (var kv in roster.Bodies)
            {
                var o = kv.Value;
                if (o == p || s.Out.Has(o.Pid))
                    continue;
                double d = o.Pos.DistanceTo(pos);
                if (d < nd)
                {
                    nd = d;
                    near = o;
                }
            }
            if (near != null)
            {
                Vector3 op = near.Pos;
                double ophi = Math.Atan2(-op.Z, op.X);
                double soon = double.PositiveInfinity;
                foreach (var a in Arms(s.Cfg.Arms))
                    if (!a.High)
                        soon = Math.Min(soon, Eta(s, ophi, a.Offset));
                if (soon > 0.3 && soon < 0.7 && GdMath.FMod(t * 1.7 + pid * 0.37, 1.0) < 0.5)
                {
                    Vector3 to = op - pos;
                    mv = new Vector3(to.X, 0f, to.Z).Normalized();
                    if (p.SlapCd <= 0.0 && nd < 1.2)
                        b |= 4;
                }
            }
            double lowEta = double.PositiveInfinity;
            double highEta = double.PositiveInfinity;
            foreach (var a in Arms(s.Cfg.Arms))
            {
                double e = Eta(s, phi, a.Offset);
                if (a.High)
                    highEta = Math.Min(highEta, e);
                else
                    lowEta = Math.Min(lowEta, e);
            }
            double err = ((0.1 + 0.06 * Math.Abs(s.Omega)) * Math.Sin(t * 1.9 + pid * 2.3) + 0.06 * Math.Sin(t * 5.3 + pid)) * GdMath.Lerp(1.6, 0.5, skill);
            double lead = 0.5 + (!perfect ? err : 0.0);
            if (Math.Abs(lowEta - lead) < 0.035 && !(highEta < 1.15 && lowEta > 0.3))
                b |= 1;
            Vector2 m = new Vector2(mv.X, mv.Z).LimitLength(1.0);
            return new InputFrame { Move = m, Aim = (b & 4) == 0 ? new Vector3(m.X, 0f, m.Y) : mv, Held = (Buttons)b };
        }

        /// <summary>game.gd:795-802 unstuck_allowed: "" = allowed, else why not.</summary>
        public static string UnstuckAllowed(SjState s, int pid, bool eliminated, string phase)
        {
            if (s.Out.Has(pid) || eliminated)
                return "";
            if (s.Pending.Has(pid))
                return "You're soaked: off to the porch!";
            if (phase == "play")
                return "Keep jumping! Unstuck works between rounds or once you're out.";
            return "";
        }
    }
}
