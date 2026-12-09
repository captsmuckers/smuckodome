using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.LawnChairs
{
    /// <summary>
    /// games/lawn_chairs/game.gd (musical chairs), the pure parts (cards 100 and 101): the chair ring, spawns, the
    /// stop machine (music, fakes, hush, SIT!, the check, the reveal), seating bookkeeping, knock-outs and points,
    /// lobbed chairs, upright chairs, overtime and the timeout.
    /// Engine side (phase 4, on RoundModeBase): build_static, chair / radio / dog entities from the calls (a chair's
    /// yaw is in its basis), collision exceptions (_seat / Sep / _sep_tick / _drop_all_exceptions), _inputs_tick and
    /// _try_sits (who sits where: Seat), _seat_tick (seat springs, tugs and drag-offs: Unseat with credit),
    /// _hecklers_tick, _bounds_tick, the dog's run (_dog_tick / _dog_flee / _dog_steer), on_slap / _jump_gun,
    /// prompt_for, round_lines, extra_results, bots, labs. The machine's add_points is passed in to Check.
    /// </summary>
    public static class ChairRules
    {
        /// <summary>game.gd:60 half size of the fenced yard.</summary>
        public const double Yard = 9.0;
        /// <summary>game.gd:61 music before the first stop of a round.</summary>
        public static readonly Vector2 MusicFirst = new Vector2(6.0f, 9.0f);
        /// <summary>game.gd:62</summary>
        public static readonly Vector2 MusicNext = new Vector2(4.0f, 7.0f);
        /// <summary>game.gd:63 round 3 "Last Call".</summary>
        public static readonly Vector2 MusicR3 = new Vector2(3.0f, 6.0f);
        /// <summary>game.gd:64</summary>
        public static readonly Vector2 MusicAfterFake = new Vector2(2.0f, 4.0f);
        /// <summary>game.gd:65 silence before SIT!</summary>
        public const double Hush = 0.7;
        /// <summary>game.gd:66</summary>
        public static readonly Vector2 FakeLen = new Vector2(0.9f, 1.4f);
        /// <summary>game.gd:67</summary>
        public const double SitWindow = 3.15;
        /// <summary>game.gd:68</summary>
        public const double Reveal = 1.5;
        /// <summary>game.gd:69 LAST CALL: quicker stops.</summary>
        public const double OtReveal = 0.8;
        /// <summary>game.gd:70</summary>
        public static readonly Vector2 OtMusic = new Vector2(0.8f, 1.5f);
        /// <summary>game.gd:71 how close to a seat {use} works.</summary>
        public const double SitR = 1.4;
        /// <summary>game.gd:75</summary>
        public const double UnseatDist = 0.75;
        /// <summary>game.gd:80 fake-stop chance per round.</summary>
        public static readonly double[] FakeP = { 0.15, 0.30, 0.40 };
        /// <summary>game.gd:81</summary>
        public const int FakeMax = 2;
        /// <summary>game.gd:84</summary>
        public static readonly Vector2 DogDelay = new Vector2(1.0f, 2.0f);
        /// <summary>game.gd:85 chairs thrown back at the end of a stop.</summary>
        public const int RefillMax = 2;
        /// <summary>game.gd:86</summary>
        public const double LobLate = 1.5;
        /// <summary>game.gd:87 2-player points mode.</summary>
        public const int PointsToWin = 2;
        /// <summary>game.gd:88 fewer players than this = points mode.</summary>
        public const int SmallBelow = 3;
        /// <summary>game.gd:91</summary>
        public static readonly Vector3 Doghouse = new Vector3(-7f, 0f, -7f);
        /// <summary>game.gd:92</summary>
        public static readonly Vector3 DogHome = new Vector3(-7f, 0f, -6.1f);
        /// <summary>game.gd:93 sitter's body centre, chair-local.</summary>
        public static readonly Vector3 SeatLocal = new Vector3(0f, 0.9f, -0.24f);
        /// <summary>game.gd:163 _init round_time (a safety cap).</summary>
        public const double RoundTime = 95.0;

        const double Tau = Math.PI * 2.0;

        // ------------------------------------------------------------------ card 100 (A)

        /// <summary>game.gd:216-217 out_per_stop</summary>
        public static int OutPerStop(int n) => n <= 5 ? 1 : (int)Math.Ceiling(n / 3.0);

        /// <summary>game.gd:220-223 _wanted_for: chairs for n players (points mode: n - 1).</summary>
        public static int WantedFor(int n, bool small) => small ? Math.Max(1, n - 1) : Math.Max(0, n - OutPerStop(n));

        /// <summary>game.gd:239-240 ring_radius</summary>
        public static double RingRadius(int c) => 2.2 + Math.Max(0.0, c - 4) * 0.2;

        /// <summary>game.gd:278-279 _flat</summary>
        public static double Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        /// <summary>game.gd:286-287 _outside: off the yard.</summary>
        public static bool Outside(Vector3 p) => Math.Abs(p.X) > Yard + 0.3 || Math.Abs(p.Z) > Yard + 0.3 || p.Y < -3.0;

        /// <summary>game.gd:231-236 _roster: everyone(), then humans in Net.players not spawned yet.</summary>
        public static List<int> Roster(LcRoster r)
        {
            var ids = new List<int>(r.Everyone);
            foreach (int pid in r.NetPlayers)
                if (!ids.Contains(pid))
                    ids.Add(pid);
            return ids;
        }

        /// <summary>game.gd:247-251 round_spawn: a ring outside the chairs.</summary>
        public static Vector3 RoundSpawn(LcState s, LcRoster r, int i)
        {
            int n = Roster(r).Count;
            int c = Math.Max(1, WantedFor(n, n < SmallBelow));
            double a = Tau * i / Math.Max(n, 1.0) + s.RoundN * 0.9 + Math.PI / c;
            return new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)(RingRadius(c) + 2.2) + GdVec.Up;
        }

        /// <summary>A chair's basis after Basis(Vector3.UP, yaw) (Godot float math): X (c, 0, -s), Y up, Z (s, 0, c).</summary>
        public static void SetYaw(LcChair ch, double yaw)
        {
            float a = (float)yaw;
            float c = MathF.Cos(a);
            float sn = MathF.Sin(a);
            ch.BX = new Vector3(c, 0f, -sn);
            ch.BY = new Vector3(0f, 1f, 0f);
            ch.BZ = new Vector3(sn, 0f, c);
        }

        /// <summary>game.gd:282-283 _upright</summary>
        public static bool Upright(LcChair c) => c.BY.Y > 0.75;

        // ------------------------------------------------------------------ card 101 (B)

        static void Radio(LcState s, int st) => s.Log.Add(new LcCall("radio", st));

        static void Say(LcState s, string t, bool big) => s.Log.Add(new LcCall("say", Text: t, Big: big));

        /// <summary>game.gd:543-549 pname_of: roster name, else the body's name if not empty, else "someone".</summary>
        public static string PNameOf(LcRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            if (r.Bodies.TryGetValue(pid, out var p) && p.PName != "")
                return p.PName;
            return "someone";
        }

        static string Names(LcRoster r, List<int> ids)
        {
            var n = new List<string>();
            foreach (int pid in ids)
                n.Add(PNameOf(r, pid));
            return string.Join(", ", n);
        }

        /// <summary>game.gd:226-227 _wanted</summary>
        public static int Wanted(LcState s, LcRoster r) => WantedFor(s.SmallMode ? r.Everyone.Count : s.Alive.Count, s.SmallMode);

        /// <summary>game.gd:265-271 _spawn_chair: a "spawn" call, the chair (basis from the yaw).</summary>
        public static LcChair SpawnChair(LcState s, Vector3 pos, double yaw, Vector3 vel, Func<int> spawnEid)
        {
            var c = new LcChair { Eid = spawnEid(), Pos = pos, Vel = vel };
            SetYaw(c, yaw);
            s.Log.Add(new LcCall("spawn", c.Eid, pos, vel, Text: "Chair"));
            s.Chairs.Add(c);
            return c;
        }

        /// <summary>game.gd:254-262 _spawn_ring: c chairs on a ring facing out.</summary>
        public static void SpawnRing(LcState s, int c, Func<int> spawnEid)
        {
            foreach (var ch in s.Chairs)
                if (ch.Alive)
                    s.Log.Add(new LcCall("despawn", ch.Eid));
            s.Chairs.Clear();
            double rr = RingRadius(c);
            for (int i = 0; i < c; i++)
            {
                double a = Tau * i / c + s.RoundN * 0.9;
                SpawnChair(s, new Vector3((float)(Math.Cos(a) * rr), 0.1f, (float)(Math.Sin(a) * rr)), Math.Atan2(-Math.Cos(a), -Math.Sin(a)), Vector3.Zero, spawnEid);
            }
        }

        /// <summary>game.gd:297-331 setup_round without the labs: everyone up, the radio, the stop bookkeeping, the ring
        /// for the roster, and from round 2 the dog's plan (randi_range(1, 2)).</summary>
        public static void SetupRound(LcState s, LcRoster r, int n, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.CfgRound = n;
            foreach (int pid in s.SeatOf.Keys())
                Unseat(s, r, pid);
            DogGone(s);
            if (s.Radio == 0)
            {
                s.Radio = spawnEid();
                s.Log.Add(new LcCall("spawn", s.Radio, new Vector3(0f, 0.875f, 0f), Text: "Radio"));
            }
            Radio(s, 0);
            foreach (int pid in r.Everyone)
                if (r.Bodies.TryGetValue(pid, out var pl))
                    pl.Eliminated = false;
            s.Stage = "pre";
            s.StopI = 0;
            s.Fakes = 0;
            s.NextFake = false;
            s.PendingWin = null;
            s.RevealText = "";
            s.OutsLog = new List<int>();
            s.FirstOutDone = false;
            s.Nobody = 0;
            s.DragReplays = 0;
            s.HeldSince.Clear();
            s.HolderOf.Clear();
            s.SlapLog.Clear();
            var ids = Roster(r);
            s.SmallMode = ids.Count < SmallBelow;
            SpawnRing(s, WantedFor(ids.Count, s.SmallMode), spawnEid);
            s.DogPlan = new List<int>();
            s.DogRuns = 0;
            s.DogT = -1.0;
            if (s.CfgRound >= 2)
                s.DogPlan = new List<int> { g.RandiRange(1, 2) };
        }

        /// <summary>game.gd:340-356 _begin_round: who plays, the ring for them, the music.</summary>
        public static void BeginRound(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.Alive = new List<int>(r.Everyone);
            s.SmallMode = s.Alive.Count < SmallBelow;
            foreach (int pid in s.Alive)
                if (r.Bodies.TryGetValue(pid, out var pl))
                    pl.Eliminated = false;
            int w = Wanted(s, r);
            PruneChairs(s);
            if (s.Chairs.Count != w)
                SpawnRing(s, w, spawnEid);
            StartMusic(s, r, false, g);
        }

        /// <summary>game.gd:384-430 _stage_tick: music (the dog's delay, Mrs. Okafor's lobs) -&gt; fake or hush -&gt;
        /// SIT! -&gt; the check -&gt; the reveal.</summary>
        public static void StageTick(LcState s, LcRoster r, double dt, Action<int, double> addPoints, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.StageT -= dt;
            switch (s.Stage)
            {
                case "music":
                    if (s.DogT > 0.0)
                    {
                        s.DogT -= dt;
                        if (s.DogT <= 0.0)
                        {
                            s.DogT = -1.0;
                            DogStart(s, spawnEid);
                        }
                    }
                    s.LobCd -= dt;
                    if (s.StageT > LobLate && s.LobCd <= 0.0 && s.Chairs.Count < Wanted(s, r))
                    {
                        s.LobCd = 1.2;
                        LobChair(s, g, spawnEid);
                    }
                    if (s.StageT <= 0.0)
                    {
                        s.HandsOffSaid = false;
                        Radio(s, 2);
                        UprightAll(s);
                        s.ChairsAtStop = LiveChairs(s);
                        if (s.NextFake)
                        {
                            s.Stage = "fake";
                            s.StageT = g.RandfRange(FakeLen.X, FakeLen.Y);
                        }
                        else
                        {
                            s.Stage = "hush";
                            s.StageT = Hush;
                        }
                    }
                    break;
                case "hush":
                    CountSits(s, dt);
                    if (s.StageT <= 0.0)
                    {
                        s.Stage = "sit";
                        s.StageT = SitWindow;
                        Radio(s, 3);
                        Say(s, "SIT!", true);
                    }
                    break;
                case "fake":
                    if (s.StageT <= 0.0)
                    {
                        s.Fakes += 1;
                        Say(s, "PSYCH!", true);
                        foreach (int pid in s.SeatOf.Keys())
                            Unseat(s, r, pid);
                        StartMusic(s, r, true, g);
                    }
                    break;
                case "sit":
                    CountSits(s, dt);
                    if (s.StageT <= 0.0)
                        Check(s, r, addPoints);
                    break;
                case "reveal":
                    if (s.StageT <= 0.0)
                        RevealEnd(s, r, g, spawnEid);
                    break;
            }
        }

        /// <summary>game.gd:433-452 _start_music: the music's length (randf_range of the right range), the radio,
        /// chairs upright; a new stop: maybe a fake next (randf, from the second stop), maybe the dog (randf_range).</summary>
        public static void StartMusic(LcState s, LcRoster r, bool afterFake, GodotGlobalRandom g)
        {
            s.Stage = "music";
            s.MusicId += 1;
            Vector2 rg = afterFake ? MusicAfterFake : (s.CfgRound >= 3 ? MusicR3 : (s.StopI == 0 ? MusicFirst : MusicNext));
            s.StageT = g.RandfRange(rg.X, rg.Y);
            Radio(s, 1);
            UprightAll(s);
            if (afterFake)
            {
                s.NextFake = false;
                return;
            }
            s.SitTime.Clear();
            if (s.Overtime)
            {
                s.StageT = g.RandfRange(OtMusic.X, OtMusic.Y);
                s.NextFake = false;
                return;
            }
            s.NextFake = s.StopI >= 1 && s.Fakes < FakeMax && g.Randf() < FakeP[(int)GdMath.ClampI(s.CfgRound - 1, 0, 2)];
            if (s.Dog == 0 && s.Chairs.Count >= 2 && s.DogT < 0.0)
            {
                bool second = s.CfgRound >= 3 && s.DogRuns == 1 && s.DogPlan.Count > 0 && s.StopI == s.DogPlan[0] + 1 && s.Alive.Count >= 6;
                if ((s.DogRuns == 0 && s.DogPlan.Contains(s.StopI)) || second)
                    s.DogT = g.RandfRange(DogDelay.X, DogDelay.Y);
            }
        }

        /// <summary>game.gd:455-457 _count_sits</summary>
        public static void CountSits(LcState s, double dt)
        {
            foreach (var kv in s.SeatOf)
                s.SitTime[kv.Key] = s.SitTime.Get(kv.Key, 0.0) + dt;
        }

        /// <summary>game.gd:460-533 _check: who is seated at the bell; replays, points mode, the rescue of chairs lost
        /// during the stop, knock-outs, the reveal text and the round's winner.</summary>
        public static void Check(LcState s, LcRoster r, Action<int, double> addPoints)
        {
            var seated = new List<int>();
            var standing = new List<int>();
            foreach (int pid in s.Alive)
            {
                if (s.SeatOf.Has(pid))
                    seated.Add(pid);
                else
                    standing.Add(pid);
            }
            bool allDragged = !s.SmallMode && seated.Count == 0 && s.SitTime.Count > 0 && s.SitTime.Count >= s.Alive.Count;
            if (allDragged && s.DragReplays >= 1)
            {
                var by = new List<int>(s.Alive);
                GdSort.Custom(by, (x, y) => s.SitTime.Get(x, 0.0) > s.SitTime.Get(y, 0.0));
                seated = by.GetRange(0, Math.Min(by.Count, (int)GdMath.ClampI(s.ChairsAtStop, 1, Math.Max(1, by.Count - 1))));
                standing = s.Alive.FindAll(pid => !seated.Contains(pid));
                allDragged = false;
            }
            s.DragReplays = allDragged ? s.DragReplays + 1 : 0;
            if (s.SmallMode)
            {
                if (seated.Count == 0 && s.SitTime.Count > 0)
                    seated = new List<int> { LongestSitter(s, r) };
                Score(s, seated, addPoints);
                s.RevealText = seated.Count > 0 ? "+1: " + Names(r, seated) : "NOBODY SAT!";
                if (seated.Count == 0)
                    s.Nobody += 1;
                var w = new List<int>();
                foreach (var kv in s.RoundPoints)
                    if (kv.Value >= PointsToWin && r.Bodies.Has(kv.Key))
                        w.Add(kv.Key);
                if (w.Count > 0)
                    s.PendingWin = w;
            }
            else if (seated.Count == 0 && (s.SitTime.Count == 0 || s.SitTime.Count >= s.Alive.Count))
            {
                s.RevealText = "NOBODY SAT!";
                s.Nobody += 1;
            }
            else if (seated.Count == 0)
            {
                var never = s.Alive.FindAll(pid => !s.SitTime.Has(pid));
                foreach (int pid in never)
                    KnockOut(s, r, pid);
                s.OutsLog.Add(never.Count);
                s.RevealText = "OUT: " + Names(r, never);
                Say(s, s.RevealText, true);
                if (s.Alive.Count <= 1)
                    s.PendingWin = new List<int>(s.Alive);
            }
            else
            {
                int planOut = Math.Max(0, s.Alive.Count - s.ChairsAtStop);
                int lost = Math.Max(0, s.ChairsAtStop - LiveChairs(s));
                int spare = Math.Min(lost, standing.Count - planOut);
                if (spare > 0)
                {
                    var by = new List<int>(standing);
                    GdSort.Custom(by, (x, y) => s.SitTime.Get(x, 0.0) > s.SitTime.Get(y, 0.0));
                    var saved = by.GetRange(0, Math.Min(spare, by.Count));
                    seated.AddRange(saved);
                    standing = s.Alive.FindAll(pid => !seated.Contains(pid));
                    s.Spared += saved.Count;
                }
                Score(s, seated, addPoints);
                foreach (int pid in standing)
                    KnockOut(s, r, pid);
                s.OutsLog.Add(standing.Count);
                s.RevealText = standing.Count > 0 ? "OUT: " + Names(r, standing) : "SAFE!";
                if (standing.Count > 0)
                    Say(s, s.RevealText, true);
                if (s.Alive.Count <= 1)
                    s.PendingWin = new List<int>(s.Alive);
            }
            s.StopI += 1;
            s.Lobs = 0;
            s.Stage = "reveal";
            s.StageT = s.Overtime ? OtReveal : Reveal;
            Radio(s, 0);
        }

        /// <summary>game.gd:536-539 _live_chairs: chairs still in the yard (prunes).</summary>
        public static int LiveChairs(LcState s)
        {
            PruneChairs(s);
            return s.Chairs.Count;
        }

        /// <summary>game.gd:552-559 _longest_sitter</summary>
        public static int LongestSitter(LcState s, LcRoster r)
        {
            int best = 0;
            double bt = -1.0;
            foreach (var kv in s.SitTime)
            {
                if (kv.Value > bt && r.Bodies.Has(kv.Key))
                {
                    bt = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>game.gd:562-565 _score: a point (the machine's add_points) and a seat to the record.</summary>
        public static void Score(LcState s, List<int> seated, Action<int, double> addPoints)
        {
            foreach (int pid in seated)
            {
                addPoints(pid, 1);
                s.SeatedTotal[pid] = s.SeatedTotal.Get(pid, 0) + 1;
            }
        }

        /// <summary>game.gd:568-575 _knock_out</summary>
        public static void KnockOut(LcState s, LcRoster r, int pid)
        {
            s.Alive.Remove(pid);
            if (r.Bodies.TryGetValue(pid, out var p))
                p.Eliminated = true;
            if (!s.FirstOutDone)
            {
                s.FirstOutDone = true;
                s.FirstOut[pid] = s.FirstOut.Get(pid, 0) + 1;
            }
        }

        /// <summary>game.gd:578-585 _reveal_end: everyone hops up; a decided round finishes, else the chairs are managed
        /// and the music starts.</summary>
        public static void RevealEnd(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            foreach (int pid in s.SeatOf.Keys())
                Unseat(s, r, pid, 0, true);
            if (s.PendingWin != null)
            {
                Finish(s, r, s.PendingWin);
                return;
            }
            ManageChairs(s, r, g, spawnEid);
            StartMusic(s, r, false, g);
        }

        /// <summary>game.gd:588-597 _finish: the radio off, everyone up, done, end_round ("end").</summary>
        public static void Finish(LcState s, LcRoster r, List<int> ids)
        {
            Radio(s, 0);
            foreach (int pid in s.SeatOf.Keys())
                Unseat(s, r, pid);
            s.Stage = "done";
            s.Log.Add(new LcCall("end", W: new List<int>(ids)));
        }

        /// <summary>game.gd:601-627 overtime_begin: LAST CALL with the tied: the rest out, one chair (the one nearest the
        /// middle; a new one if none), short music.</summary>
        public static bool OvertimeBegin(LcState s, LcRoster r, List<int> tied, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.OtRounds += 1;
            foreach (int pid in s.SeatOf.Keys())
                Unseat(s, r, pid);
            foreach (int pid in new List<int>(s.Alive))
                if (!tied.Contains(pid))
                    KnockOut(s, r, pid);
            s.Alive = new List<int>(tied);
            s.SmallMode = false;
            s.PendingWin = null;
            DogGone(s);
            PruneChairs(s);
            LcChair? keep = null;
            foreach (var c in s.Chairs)
                if (keep == null || Flat(c.Pos, Vector3.Zero) < Flat(keep.Pos, Vector3.Zero))
                    keep = c;
            foreach (var c in new List<LcChair>(s.Chairs))
            {
                if (c != keep)
                {
                    s.Chairs.Remove(c);
                    s.Log.Add(new LcCall("despawn", c.Eid));
                    c.Alive = false;
                }
            }
            if (keep == null)
                SpawnChair(s, new Vector3((float)RingRadius(1), 0.1f, 0f), Math.PI * 0.5, Vector3.Zero, spawnEid);
            UprightAll(s);
            s.Stage = "music";
            s.StageT = g.RandfRange(OtMusic.X, OtMusic.Y);
            s.NextFake = false;
            Radio(s, 1);
            return true;
        }

        /// <summary>game.gd:631-635 overtime_center: the last chair, else the middle.</summary>
        public static Vector3 OvertimeCenter(LcState s)
        {
            PruneChairs(s);
            return s.Chairs.Count > 0 ? s.Chairs[0].Pos : Vector3.Zero;
        }

        /// <summary>game.gd:656-666 timeout_winners: of those still in (with a body), the most points; nobody scored:
        /// all of them.</summary>
        public static List<int> TimeoutWinners(LcState s, LcRoster r)
        {
            var pool = s.Alive.FindAll(pid => r.Bodies.Has(pid));
            double best = 0.0;
            foreach (int pid in pool)
                best = Math.Max(best, s.RoundPoints.Get(pid, 0.0));
            if (best <= 0.0)
                return pool;
            return pool.FindAll(pid => s.RoundPoints.Get(pid, 0.0) == best);
        }

        /// <summary>game.gd:677-678 _prune_chairs: drop the chairs that are gone.</summary>
        public static void PruneChairs(LcState s) => s.Chairs = s.Chairs.FindAll(c => c.Alive);

        /// <summary>game.gd:681-699 _manage_chairs: too many: the free ones furthest out go; too few: Mrs. Okafor lobs
        /// up to REFILL_MAX (all of them after a stop where nobody sat).</summary>
        public static void ManageChairs(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            PruneChairs(s);
            int w = Wanted(s, r);
            if (s.Chairs.Count > w)
            {
                var free = s.Chairs.FindAll(c => !s.SitterOf.Has(c.Eid));
                GdSort.Custom(free, (a, b) => Flat(a.Pos, Vector3.Zero) > Flat(b.Pos, Vector3.Zero));
                int n = Math.Min(s.Chairs.Count - w, free.Count);
                for (int i = 0; i < n; i++)
                {
                    s.Chairs.Remove(free[i]);
                    s.Log.Add(new LcCall("despawn", free[i].Eid));
                    free[i].Alive = false;
                }
            }
            else if (s.Chairs.Count < w)
            {
                int n = Math.Min(s.Nobody == 0 ? RefillMax : w, w - s.Chairs.Count);
                s.Nobody = 0;
                for (int i = 0; i < n; i++)
                    LobChair(s, g, spawnEid);
                s.Lobs += n;
            }
        }

        /// <summary>game.gd:702-710 _lob_chair: over the fence toward the patio (draws: t, the side (randi), the landing
        /// x, z, the yaw randf() * TAU).</summary>
        public static void LobChair(LcState s, GodotGlobalRandom g, Func<int> spawnEid)
        {
            double t = g.RandfRange(-6.0, 6.0);
            double e = Yard - 0.7;
            var starts = new[] { new Vector3((float)t, 2.6f, (float)-e), new Vector3((float)-e, 2.6f, (float)t), new Vector3((float)e, 2.6f, (float)t), new Vector3((float)t, 2.6f, (float)e) };
            Vector3 p = starts[g.Randi() % (uint)starts.Length];
            float lx = (float)g.RandfRange(-2.8, 2.8);
            float lz = (float)g.RandfRange(-2.8, 2.8);
            var fl = new Vector3(lx - p.X, 0f, lz - p.Z);
            double yaw = g.Randf() * Tau;
            float k = 1.1f;
            SpawnChair(s, p, yaw, new Vector3(fl.X / k, fl.Y / k, fl.Z / k) + GdVec.Up * 3.0f, spawnEid);
        }

        /// <summary>game.gd:713-730 _upright_all: knocked-over free chairs stand up where they are (yaw from their
        /// facing), stopped.</summary>
        public static void UprightAll(LcState s)
        {
            foreach (var c in s.Chairs)
            {
                if (!c.Alive || Upright(c) || s.SitterOf.Has(c.Eid) || c.Grabbers > 0)
                    continue;
                Vector3 f = -c.BZ;
                f.Y = 0f;
                if (f.LengthGd() < 0.2)
                {
                    f = c.BY;
                    f.Y = 0f;
                }
                double yaw = f.LengthGd() > 0.01 ? Math.Atan2(-f.X, -f.Z) : 0.0;
                Vector3 pos = c.Pos;
                SetYaw(c, yaw);
                c.Pos = new Vector3(pos.X, 0.1f, pos.Z);
                c.Vel = Vector3.Zero;
                c.AngVel = Vector3.Zero;
            }
        }

        /// <summary>game.gd:733-742 _prune: gone chairs and players; seats of gone players or chairs are emptied; one (or
        /// nobody) left finishes the round.</summary>
        public static void Prune(LcState s, LcRoster r)
        {
            PruneChairs(s);
            foreach (int pid in new List<int>(s.Alive))
                if (!r.Bodies.Has(pid))
                    s.Alive.Remove(pid);
            foreach (int pid in s.SeatOf.Keys())
                if (!r.Bodies.Has(pid) || !s.SeatOf[pid].Alive)
                    Unseat(s, r, pid);
            if (!s.SmallMode && s.Stage != "pre" && s.PendingWin == null && s.Alive.Count <= 1)
                Finish(s, r, new List<int>(s.Alive));
        }

        /// <summary>game.gd:797-815 _seat: the player sits (moved onto the seat, the chair's velocity); bookkeeping.</summary>
        public static void Seat(LcState s, LcBody p, LcChair c)
        {
            foreach (var sp in new List<(int Pid, LcChair Chair)>(s.Sep))
                if (sp.Pid == p.Pid && sp.Chair == c)
                    s.Sep.Remove(sp);
            p.Pos = c.ToGlobal(SeatLocal);
            p.Vel = c.Vel;
            p.AngVel = Vector3.Zero;
            c.State = 1;
            s.SeatOf[p.Pid] = c;
            s.SitterOf[c.Eid] = p.Pid;
            s.SlapLog.Remove(p.Pid);
            s.HeldSince.Remove(p.Pid);
            s.HolderOf.Remove(p.Pid);
        }

        /// <summary>game.gd:818-838 _unseat: up and out of the chair (a hop forward when asked); a steal is credited
        /// (also as a heckle steal when the thief is out).</summary>
        public static void Unseat(LcState s, LcRoster r, int pid, int credit = 0, bool hop = false)
        {
            LcChair? c = s.SeatOf.Get(pid, null!);
            s.SeatOf.Remove(pid);
            s.HeldSince.Remove(pid);
            s.HolderOf.Remove(pid);
            s.SlapLog.Remove(pid);
            r.Bodies.TryGetValue(pid, out var p);
            if (c != null && c.Alive)
            {
                s.SitterOf.Remove(c.Eid);
                c.State = 0;
                if (p != null)
                {
                    s.Sep.Add((pid, c));
                    if (hop)
                    {
                        Vector3 f = -c.BZ;
                        f.Y = 0f;
                        s.Log.Add(new LcCall("imp", pid, (GdVec.Up * 3.0f + f.Normalized() * 2.0f) * (float)p.Mass));
                    }
                }
            }
            if (credit != 0 && credit != pid)
            {
                s.Steals[credit] = s.Steals.Get(credit, 0) + 1;
                if (r.Bodies.TryGetValue(credit, out var q) && q.Eliminated)
                    s.HeckleSteals[credit] = s.HeckleSteals.Get(credit, 0) + 1;
            }
        }

        /// <summary>game.gd:1018-1026 _dog_start: the dog comes out (a "spawn") if there is none and any chair.</summary>
        public static void DogStart(LcState s, Func<int> spawnEid)
        {
            if (s.Dog != 0 || s.Chairs.Count < 1)
                return;
            s.Dog = spawnEid();
            s.Log.Add(new LcCall("spawn", s.Dog, DogHome + new Vector3(0f, 0.05f, 0.3f), Text: "Biscuit"));
            s.DogState = "run";
            s.DogChair = 0;
            s.DogLife = 0.0;
            s.DogRuns += 1;
        }

        /// <summary>game.gd:1029-1034 _dog_gone</summary>
        public static void DogGone(LcState s)
        {
            if (s.Dog != 0)
                s.Log.Add(new LcCall("despawn", s.Dog));
            s.Dog = 0;
            s.DogState = "";
            s.DogChair = 0;
        }

        /// <summary>game.gd:1213-1221 hud's centre: "SIT!  2.4" while sitting, the reveal text after the check.</summary>
        public static string HudCenter(LcState s, string phase)
        {
            if (phase == "play")
            {
                if (s.Stage == "sit")
                    return GdFormat.F("SIT!  %.1f", Math.Max(s.StageT, 0.0));
                if (s.Stage == "reveal")
                    return s.RevealText;
            }
            return "";
        }
    }
}
