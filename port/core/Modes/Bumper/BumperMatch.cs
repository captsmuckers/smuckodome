using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>
    /// Yoga Ball Sumo match rules (games/bumper/game.gd, card P4-BUM-02): the stage order and banners (827-894), the
    /// round spawn (904-910), setup_round's bookkeeping (911-967), round_tick (980-989), who is out (_outs_tick
    /// 990-1036, with _edge/_inside 432-451 and _local 197), knock-out credit (_knocked_out 1037-1056, _to_lawn
    /// 1059-1063), overtime (1072-1091), timeout_winners (1098-1110), pie restocking (_pies_tick 1114-1134), on_splat
    /// (1135-1156) and the results' arena line (1176). Engine calls come back as <see cref="BmCall"/>s in order.
    /// Engine side: the floor build and crumble (P4-BUM-01/05), the sprinkler and junk motion, ball physics
    /// (BumperBall), count_pie_hit (mode.gd), the award lines and LevelSeed label of extra_results, bots, labs.
    /// </summary>
    public static class BumperMatch
    {
        /// <summary>game.gd:68.</summary>
        public static readonly string[] MapIds = { "pool", "tramp", "deck" };
        /// <summary>game.gd:72.</summary>
        public const double RMax = 10.5;
        /// <summary>game.gd:75.</summary>
        public const double Warn = 1.8;
        /// <summary>overtime: every ring still up starts dropping within this many seconds (game.gd:96).</summary>
        public const double OtFloor = 2.0;
        /// <summary>...and the centre disc this long after the buzzer (review 3.14 S1) (game.gd:97).</summary>
        public const double OtDisc = 5.0;
        const double Tau = Math.PI * 2.0;

        /// <summary>MAPS[id].name (game.gd:60-67).</summary>
        public static string MapName(string id) => id == "tramp" ? "TRAMPOLINE" : id == "deck" ? "PATIO DECK" : "POOL COVER";

        /// <summary>MAPS[id].c.</summary>
        public static Vector3 MapC(string id) => id == "tramp" ? new Vector3(160, 0, 0) : id == "deck" ? new Vector3(-160, 0, 0) : Vector3.Zero;

        /// <summary>MAPS[id].y.</summary>
        public static double MapY(string id) => id == "tramp" ? 1.2 : id == "deck" ? 3.0 : 1.6;

        /// <summary>game.gd:189-190 _center.</summary>
        public static Vector3 Center(BmState s) => MapC(s.MapId) + new Vector3(0, (float)MapY(s.MapId), 0);

        /// <summary>game.gd:193-194 _arena_xf() * p.</summary>
        public static Vector3 ArenaXf(BmState s, Vector3 p)
            => new Vector3(
                s.ArenaBX.X * p.X + s.ArenaBY.X * p.Y + s.ArenaBZ.X * p.Z,
                s.ArenaBX.Y * p.X + s.ArenaBY.Y * p.Y + s.ArenaBZ.Y * p.Z,
                s.ArenaBX.Z * p.X + s.ArenaBY.Z * p.Y + s.ArenaBZ.Z * p.Z) + Center(s);

        /// <summary>game.gd:197-198 _local: <c>_arena_xf().affine_inverse() * pos</c> (Godot's Basis.inverse).</summary>
        public static Vector3 Local(BmState s, Vector3 pos)
        {
            // rows[i][j] = column j, component i
            float r00 = s.ArenaBX.X, r01 = s.ArenaBY.X, r02 = s.ArenaBZ.X;
            float r10 = s.ArenaBX.Y, r11 = s.ArenaBY.Y, r12 = s.ArenaBZ.Y;
            float r20 = s.ArenaBX.Z, r21 = s.ArenaBY.Z, r22 = s.ArenaBZ.Z;
            float co0 = r11 * r22 - r12 * r21, co1 = r12 * r20 - r10 * r22, co2 = r10 * r21 - r11 * r20;
            float det = r00 * co0 + r01 * co1 + r02 * co2;
            float k = 1.0f / det;
            float i00 = co0 * k, i01 = (r02 * r21 - r01 * r22) * k, i02 = (r01 * r12 - r02 * r11) * k;
            float i10 = co1 * k, i11 = (r00 * r22 - r02 * r20) * k, i12 = (r02 * r10 - r00 * r12) * k;
            float i20 = co2 * k, i21 = (r01 * r20 - r00 * r21) * k, i22 = (r00 * r11 - r01 * r10) * k;
            Vector3 c = Center(s);
            Vector3 o = new Vector3(-(i00 * c.X + i01 * c.Y + i02 * c.Z), -(i10 * c.X + i11 * c.Y + i12 * c.Z), -(i20 * c.X + i21 * c.Y + i22 * c.Z));
            return new Vector3(i00 * pos.X + i01 * pos.Y + i02 * pos.Z, i10 * pos.X + i11 * pos.Y + i12 * pos.Z,
                i20 * pos.X + i21 * pos.Y + i22 * pos.Z) + o;
        }

        /// <summary>game.gd:201-207 pname_of.</summary>
        public static string PNameOf(BmRoster r, int pid)
        {
            if (r.NetNames.TryGetValue(pid, out string? n))
                return n;
            if (r.Bodies.TryGetValue(pid, out BmPlayer? p) && p != null)
                return p.PName;
            return "someone";
        }

        // ------------------------------------------------------------------ stages

        /// <summary>game.gd:835-838 (server_start): the shuffled arena order; <paramref name="fixedMap"/> (from
        /// --bumper-map or the bumper_pool/_tramp/_deck labs, 829-834) plays every round there (the shuffle still draws).</summary>
        public static List<string> StageOrderFor(string fixedMap, GodotGlobalRandom g)
        {
            var order = new List<string>(MapIds);
            g.Shuffle(order);
            if (fixedMap != "")
                order = new List<string> { fixedMap, fixedMap, fixedMap };
            return order;
        }

        /// <summary>game.gd:870-879 _begin_match's round time (before _next_round).</summary>
        public static double BeginMatchRoundTime(double roundTime, bool shortRounds, string lab)
        {
            if (shortRounds)
                roundTime = Math.Min(roundTime, 12.0);
            if (lab == "bumper_knock" || lab == "bumper_pies")
                roundTime = 999.0;
            if (lab == "bumper_stages")
                roundTime = 20.0;
            if (lab == "bumper_overtime")
                roundTime = 8.0;   // three balls sit still: the buzzer goes with all three on, nobody ahead
            return roundTime;
        }

        /// <summary>game.gd:883-886 _next_round: each round on the next arena of the order (then the machine's
        /// _next_round).</summary>
        public static void NextRound(BmState s, int roundN)
        {
            s.MapId = s.StageOrder[Math.Min(roundN, s.StageOrder.Count - 1)];
            s.StagesPlayed.Add(s.MapId);
        }

        /// <summary>game.gd:889-892 round_banner.</summary>
        public static string RoundBanner(BmState s, int roundN)
        {
            string b = GdFormat.F("ROUND %d  ·  %s", roundN, MapName(s.MapId));
            s.Banners.Add(b);
            return b;
        }

        /// <summary>game.gd:1176 extra_results' first line (the award lines and the LevelSeed label are the engine's).</summary>
        public static string ArenasLine(List<string> stagesPlayed)
        {
            var names = new List<string>();
            foreach (string id in stagesPlayed)
                names.Add(MapName(id));
            return GdFormat.F(names.Count > 1 ? "Arenas: %s" : "Arena: %s", string.Join(", ", names));
        }

        // ------------------------------------------------------------------ the round

        /// <summary>game.gd:904-908 round_spawn (world position).</summary>
        public static Vector3 RoundSpawn(BmState s, BmRoster r, int i)
        {
            double n = Math.Max(r.Everyone.Count, 2.0);
            double rad = GdMath.Clamp(2.5 + n * 0.55, 4.0, BumperFloor.Rings[s.Outer] - 1.6);
            double a = Tau * i / n + Math.PI * 0.5;
            return ArenaXf(s, new Vector3((float)(Math.Cos(a) * rad), (float)(BumperBall.BallR + 0.25), (float)(Math.Sin(a) * rad)));
        }

        /// <summary>game.gd:911-967 setup_round, the bookkeeping: <paramref name="buildFloor"/> is _build_floor (called
        /// where Godot calls it, so its random draws keep their place), <paramref name="alive"/> says whether an entity
        /// (junk, pie, the old sprinkler) still exists. The sprinkler's parts, the _pies_left_over count and _lab_setup
        /// are the engine's. (_pair_cd is cleared by the engine with _prev_v.)</summary>
        public static void SetupRound(BmState s, BmRoster r, GodotGlobalRandom g, Func<int> spawnEid, Func<int, bool> alive,
            Action buildFloor, List<BmCall> calls)
        {
            s.Clock = 0.0;
            s.OutOrder.Clear();
            s.LastHit.Clear();
            s.Outer = r.Everyone.Count >= 5 ? 3 : 2;
            buildFloor();
            if (s.Sprinkler != 0 && alive(s.Sprinkler))
                calls.Add(new BmCall("despawn", s.Sprinkler));   // a new arena every round: a fresh sprinkler in its middle
            s.Sprinkler = spawnEid();
            calls.Add(new BmCall("spawn", s.Sprinkler, ArenaXf(s, new Vector3(0f, -0.7f, 0f)), "kinematic"));
            s.SprOn = false;
            s.SprH = -0.7;
            s.SprAng = g.Randf() * Tau;
            foreach (int j in s.Junk)
                if (alive(j))
                    calls.Add(new BmCall("despawn", j));
            s.Junk.Clear();
            s.JunkT = 3.0;
            foreach (int id in s.AllPies)
                if (alive(id))
                    calls.Add(new BmCall("despawn", id));
            s.AllPies.Clear();
            s.Tables.Clear();
            s.Piles.Clear();
            Vector3 c = MapC(s.MapId);
            for (int t = 0; t < 4; t++)
            {
                double a = (t + 0.5) * Tau / 4.0;
                s.Tables.Add(c + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)(RMax + 4.0) + new Vector3(0f, 1.0f, 0f));
                s.Piles.Add(new List<int>());
            }
            foreach (int pid in s.BallOf.Keys())
                DropBall(s, pid, calls);   // (benched players don't keep last round's ball)
            int i = 0;
            foreach (int pid in r.Everyone)
            {
                if (r.Bodies.TryGetValue(pid, out BmPlayer? p) && p != null)
                {
                    GiveBall(s, p, RoundSpawn(s, r, i), spawnEid, calls);
                    i++;
                }
            }
        }

        /// <summary>game.gd:980-985 round_tick.</summary>
        public static void RoundTick(BmState s, BmRoster r, List<BmCall> calls)
        {
            List<int> alive = Alive(s, r);
            int n = r.Everyone.Count;
            if (n >= 2 && alive.Count <= 1 && !(s.Lab == "bumper_knock" || s.Lab == "bumper_pies"))
                calls.Add(new BmCall("end", W: alive));
            else if (n == 1 && alive.Count == 0)
                calls.Add(new BmCall("end", W: new List<int>()));
        }

        // ------------------------------------------------------------------ balls

        /// <summary>game.gd:628-638 _give_ball (the vehicle's mass, angular damp and enter() are the engine's; the
        /// handling state's Mass is filled from the vehicle by the engine).</summary>
        public static void GiveBall(BmState s, BmPlayer p, Vector3 pos, Func<int> spawnEid, List<BmCall> calls)
        {
            DropBall(s, p.Pid, calls);
            int eid = spawnEid();
            calls.Add(new BmCall("spawn", eid, pos, "vehicle"));
            Vector3 c = Center(s);
            s.Balls[eid] = new BallState
            {
                Pid = p.Pid,
                PrevB = s.Buttons.TryGetValue(p.Pid, out int b) ? b : 0,
                Yaw = Math.Atan2(pos.X - c.X, pos.Z - c.Z),
            };
            s.BallOf[p.Pid] = new BmBall { Eid = eid, Pos = pos };
            p.Eliminated = false;
        }

        /// <summary>game.gd:641-647 _drop_ball (the engine also forgets _prev_v[eid]).</summary>
        public static void DropBall(BmState s, int pid, List<BmCall> calls)
        {
            if (!s.BallOf.TryGetValue(pid, out BmBall? v))
                return;
            s.BallOf.Remove(pid);
            if (v != null && v.Valid)
            {
                s.Balls.Remove(v.Eid);
                calls.Add(new BmCall("despawn", v.Eid));
                v.Valid = false;
            }
        }

        /// <summary>game.gd:658-663 _alive: riders whose ball is valid and whose body is in the game.</summary>
        public static List<int> Alive(BmState s, BmRoster r)
        {
            var output = new List<int>();
            foreach (var kv in s.BallOf)
                if (kv.Value.Valid && r.Bodies.ContainsKey(kv.Key))
                    output.Add(kv.Key);
            return output;
        }

        // ------------------------------------------------------------------ floor edge

        /// <summary>game.gd:432-441 _edge: the outer edge of the outermost ring with a solid or warning tile.</summary>
        public static double Edge(BmState s)
        {
            for (int k = s.Outer; k > 0; k--)
            {
                bool any = false;
                foreach (BmTile tl in s.Tiles)
                {
                    if (tl.Ring == k && (tl.State == "solid" || tl.State == "warn"))
                    {
                        any = true;
                        break;
                    }
                }
                if (any)
                    return BumperFloor.Rings[k];
            }
            return BumperFloor.Rings[0];
        }

        /// <summary>game.gd:445-449 _inside: how far a local position is inside the current edge (negative = outside).</summary>
        public static double Inside(BmState s, Vector3 lp)
        {
            double e = Edge(s);
            if (BumperFloor.Shape(s.MapId) == "square")
                return e - Math.Max(Math.Abs(lp.X), Math.Abs(lp.Z));
            return e - new Vector2(lp.X, lp.Z).LengthGd();
        }

        // ------------------------------------------------------------------ outs

        /// <summary>game.gd:990-1036 _outs_tick: fell off (below the floor plane) -&gt; out, onto the lawn with the pie
        /// throwers. Ball positions are <see cref="BmBall.Pos"/>.</summary>
        public static void OutsTick(BmState s, BmRoster r, GodotGlobalRandom g, Func<int> spawnEid, List<BmCall> calls)
        {
            var outs = new List<(int Pid, double Score, Vector3 Pos)>();
            foreach (int pid in s.BallOf.Keys())
            {
                BmBall v = s.BallOf[pid];
                if (!v.Valid)
                {
                    s.BallOf.Remove(pid);
                    continue;
                }
                Vector3 lp = Local(s, v.Pos);
                // out = sunk below the floor plane, or past the edge and not up in the air
                bool past = Inside(s, lp) < -0.3 && lp.Y < BumperBall.BallR * 0.6;
                if (lp.Y > -0.35 && !past && v.Pos.Y > s.KillY + 2.0)
                    continue;
                outs.Add((pid, lp.Y + Inside(s, lp), v.Pos));
            }
            if (outs.Count == 0)
                return;
            if (s.Phase == "countdown")
            {
                // (rolled off before GO, e.g. a seat on a tile that shifted: back on, nobody's out yet; review 3.14 S4)
                int i = 0;
                foreach (var o in outs)
                {
                    if (r.Bodies.TryGetValue(o.Pid, out BmPlayer? p) && p != null)
                    {
                        int at = r.Everyone.Contains(o.Pid) ? r.Everyone.IndexOf(o.Pid) : i;
                        Vector3 pos = RoundSpawn(s, r, at);
                        calls.Add(new BmCall("respawn", o.Pid, pos));
                        GiveBall(s, p, pos, spawnEid, calls);
                        s.RespawnedInCountdown++;
                    }
                    i++;
                }
                return;
            }
            // The last ones on all went off in the same moment: whoever hung on best still wins it (and isn't
            // counted as rolling off by themself: review 3.14 S2).
            int survivor = -1;
            if (s.Phase == "play" && r.Everyone.Count >= 2 && outs.Count >= Alive(s, r).Count && !(s.Lab == "bumper_knock" || s.Lab == "bumper_pies"))
            {
                double best = -1e9;
                foreach (var o in outs)
                {
                    if (o.Score > best)
                    {
                        best = o.Score;
                        survivor = o.Pid;
                    }
                }
            }
            foreach (var o in outs)
            {
                r.Bodies.TryGetValue(o.Pid, out BmPlayer? p);
                KnockedOut(s, r, o.Pid, o.Pos, o.Pid != survivor, calls);
                if (p != null)
                    ToLawn(s, p, g, calls);
            }
            if (survivor >= 0)
            {
                calls.Add(new BmCall("say", Text: GdFormat.F("%s HUNG ON!", PNameOf(r, survivor).ToUpperInvariant()), Big: true));
                calls.Add(new BmCall("end", W: new List<int> { survivor }));
            }
        }

        /// <summary>game.gd:1037-1056 _knocked_out: the splash, then (in play, counted) the credit: a hit in the last 4 s
        /// by someone else is a knock-off (1 point) or a pie assist, otherwise a self-fall.</summary>
        public static void KnockedOut(BmState s, BmRoster r, int pid, Vector3 where, bool counted, List<BmCall> calls)
        {
            DropBall(s, pid, calls);
            calls.Add(new BmCall("fx", V: where, Text: s.MapId == "pool" ? "splash" : "poof", S: 1.6));
            if (s.Phase != "play" || !counted)
                return;
            s.OutOrder.Add(pid);
            BumperHit hit = s.LastHit.TryGetValue(pid, out BumperHit? h) && h != null ? h : new BumperHit { By = 0, At = -100.0, Kind = "" };
            if (s.Clock - hit.At < 4.0 && hit.By != pid && hit.By != 0)
            {
                int who = hit.By;
                if (hit.Kind == "pie")
                    ModeScoring.Bump(s.Assists, who);
                else
                {
                    ModeScoring.Bump(s.Knockoffs, who);
                    AddPoints(s, who, 1.0, calls);
                }
            }
            else
                ModeScoring.Bump(s.SelfFalls, pid);
            int left = Alive(s, r).Count;
            calls.Add(new BmCall("say", Text: GdFormat.F("%s: OFF%s", PNameOf(r, pid).ToUpperInvariant(),
                left > 1 ? GdFormat.F("  ·  %d LEFT", left) : ""), Big: left <= 2));
        }

        /// <summary>round_mode.gd:226-228 add_points (round_points; the machine also bumps match_points: the call).</summary>
        static void AddPoints(BmState s, int pid, double n, List<BmCall> calls)
        {
            s.RoundPoints[pid] = (s.RoundPoints.TryGetValue(pid, out double v) ? v : 0.0) + n;
            calls.Add(new BmCall("points", pid, S: n));
        }

        /// <summary>game.gd:1059-1062 _to_lawn: a random spot on the lawn around the arena.</summary>
        public static void ToLawn(BmState s, BmPlayer p, GodotGlobalRandom g, List<BmCall> calls)
        {
            double a = g.Randf() * Tau;
            Vector3 pos = MapC(s.MapId) + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)(RMax + 5.0) + new Vector3(0f, 1.2f, 0f);
            calls.Add(new BmCall("respawn", p.Pid, pos));
            p.Eliminated = true;
        }

        /// <summary>game.gd:1072-1084 overtime_begin: every solid tile starts warning (the centre disc OT_DISC s out, the
        /// rings within WARN + OT_FLOOR s), the nets fall.</summary>
        public static bool OvertimeBegin(BmState s, GodotGlobalRandom g, List<BmCall> calls)
        {
            s.OtRounds++;
            for (int k = 0; k < s.RingsLeft.Count; k++)
                s.RingsLeft[k] = new List<int>();
            foreach (BmTile tl in s.Tiles)
            {
                if (tl.State == "solid")
                {
                    tl.State = "warn";
                    tl.T = tl.Ring == 0 ? OtDisc : Warn + g.Randf() * OtFloor;
                    calls.Add(new BmCall("tint", tl.Eid, Big: true));
                }
            }
            foreach (BmNet nt in s.Nets)
                if (nt.State == "up")
                    nt.State = "fall";
            calls.Add(new BmCall("say", Text: "THE FLOOR IS GOING!", Big: true));
            return true;
        }

        /// <summary>game.gd:1098-1110 timeout_winners: the riders still on with the most round points.</summary>
        public static List<int> TimeoutWinners(BmState s, BmRoster r)
        {
            List<int> alive = Alive(s, r);
            if (alive.Count <= 1)
                return alive;
            double best = -1.0;
            foreach (int pid in alive)
                best = Math.Max(best, s.RoundPoints.TryGetValue(pid, out double v) ? v : 0.0);
            var output = new List<int>();
            foreach (int pid in alive)
                if ((s.RoundPoints.TryGetValue(pid, out double v) ? v : 0.0) == best)
                    output.Add(pid);
            return output;
        }

        // ------------------------------------------------------------------ pies

        /// <summary>game.gd:1114-1132 _pies_tick: every 2 s (once somebody is out) each table is topped up to 3 pies.
        /// <paramref name="piePos"/> gives a pie's position, or null when it is gone.</summary>
        public static void PiesTick(BmState s, double dt, GodotGlobalRandom g, Func<int> spawnEid, Func<int, Vector3?> piePos, List<BmCall> calls)
        {
            s.PieT -= dt;
            if (s.PieT > 0.0 || s.Tables.Count == 0)
                return;
            s.PieT = 2.0;
            if (s.OutOrder.Count == 0 && s.Lab != "bumper_pies")
                return;
            for (int i = 0; i < s.Tables.Count; i++)
            {
                var live = new List<int>();
                foreach (int id in s.Piles[i])
                {
                    Vector3? e = piePos(id);
                    if (e != null && e.Value.DistanceTo(s.Tables[i]) < 2.5)
                        live.Add(id);
                }
                s.Piles[i] = live;
                while (s.Piles[i].Count < 3)
                {
                    float x = (float)g.RandfRange(-0.5, 0.5);
                    float y = (float)(0.1 + s.Piles[i].Count * 0.12);
                    float z = (float)g.RandfRange(-0.2, 0.2);
                    int eid = spawnEid();
                    calls.Add(new BmCall("spawn", eid, s.Tables[i] + new Vector3(x, y, z), "prop"));
                    s.Piles[i].Add(eid);
                    s.AllPies.Add(eid);
                }
            }
        }

        /// <summary>game.gd:1135-1151 on_splat on a ball (count_pie_hit, mode.gd, is the caller's): a pie shoves the ball
        /// (on top of the prop's own shove) and credits the thrower. Returns the ball's new velocity.</summary>
        public static Vector3 OnSplat(BmState s, bool isVehicle, int bodyEid, Vector3 bodyPos, Vector3 bodyVel, Vector3 propLastV,
            Vector3 propPos, int who)
        {
            if (!isVehicle)
                return bodyVel;
            if (!s.Balls.TryGetValue(bodyEid, out BallState? st) || st == null)
                return bodyVel;
            Vector3 flat = new Vector3(propLastV.X, 0, propLastV.Z);
            if (flat.LengthGd() < 0.5)
            {
                flat = bodyPos - propPos;
                flat.Y = 0;
            }
            bodyVel += flat.Normalized() * 4.5f + GdVec.Up * 1.0f;   // on top of the prop's own shove
            if (who != 0 && who != st.Pid)
            {
                s.LastHit[st.Pid] = new BumperHit { By = who, At = s.Clock, Kind = "pie" };
                ModeScoring.Bump(s.PieBallHits, who);
            }
            return bodyVel;
        }
    }
}
