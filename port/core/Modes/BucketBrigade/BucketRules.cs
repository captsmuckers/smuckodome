using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.BucketBrigade
{
    /// <summary>
    /// games/bucket_brigade/game.gd, the pure parts (cards 86 and 87): the yard geometry, teams and spawns, the pool
    /// rules (pour, spill, splash, slosh, the full pool), buckets in hands (steals, throws, taps, idle resets), the HUD
    /// bars and the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static / _pool, server_start, _balance / _add_bot /
    /// _remove_bot (filler bots: entity spawns), on_player_spawned, setup_round's bucket entities (positions from
    /// BucketHome; cap = POOL_CAP_BASE + POOL_CAP_PER * max(biggest team, 1); Lvl 0), applying the Calls, holding
    /// buckets by HANDLE (grab_local), fx, _broadcast_state / _c_state / _process (client pool and bucket visuals),
    /// prompt_for, extra_results (award lines over Rounded(...)), labs.
    /// </summary>
    public static class BucketRules
    {
        /// <summary>game.gd:52</summary>
        public const double RoundT = 60.0;
        /// <summary>game.gd:53 litres in a full bucket.</summary>
        public const double BucketL = 10.0;
        /// <summary>game.gd:54 L/s under a tap.</summary>
        public const double FillRate = 5.0;
        /// <summary>game.gd:55 L/s out of a bucket over a pool.</summary>
        public const double PourRate = 16.0;
        /// <summary>game.gd:56 L/s per m/s of carrying speed above WALK_FREE.</summary>
        public const double WalkSpill = 0.45;
        /// <summary>game.gd:57</summary>
        public const double WalkFree = 2.6;
        /// <summary>game.gd:58 m/s carrying speed while sprinting.</summary>
        public const double SprintV = 5.6;
        /// <summary>game.gd:59 extra L/s while sprinting with a bucket.</summary>
        public const double SprintSpill = 0.8;
        /// <summary>game.gd:60 a bucket's speed changing more than this in one tick spills...</summary>
        public const double JoltDv = 3.0;
        /// <summary>game.gd:61 ...this many L per m/s over it.</summary>
        public const double JoltK = 0.6;
        /// <summary>game.gd:62 a bucket tipped further than this (up.y) pours out...</summary>
        public const double TipUp = 0.5;
        /// <summary>game.gd:63 ...at this many L/s.</summary>
        public const double TipRate = 14.0;
        /// <summary>game.gd:64 share lost when the carrier gets slapped.</summary>
        public const double HitSpill = 0.35;
        /// <summary>game.gd:65 share lost when it's yanked out of someone's hands.</summary>
        public const double StealSpill = 0.2;
        /// <summary>game.gd:66 released at this speed: it was thrown.</summary>
        public const double ThrownV = 4.5;
        /// <summary>game.gd:67 a thrown bucket's splash knocks enemies within this.</summary>
        public const double SplashR = 1.9;
        /// <summary>game.gd:68 litres needed for a splash to knock anyone.</summary>
        public const double SplashMin = 2.0;
        /// <summary>game.gd:69 share of a splash that lands in the pool it's over.</summary>
        public const double SplashKeep = 0.6;
        /// <summary>game.gd:70 litres out of the enemy pool per {slap}.</summary>
        public const double SloshL = 1.0;
        /// <summary>game.gd:71</summary>
        public const double SloshCd = 2.0;
        /// <summary>game.gd:72 s a stolen bucket can't be stolen straight back.</summary>
        public const double StealLock = 1.0;
        /// <summary>game.gd:73</summary>
        public const int MaxPlayers = 16;
        /// <summary>game.gd:74 pool holds BASE + PER * (biggest team) litres.</summary>
        public const double PoolCapBase = 30.0;
        /// <summary>game.gd:75</summary>
        public const double PoolCapPer = 30.0;
        /// <summary>game.gd:76 an empty bucket lying far from everything goes back to the spigot.</summary>
        public const double IdleReset = 12.0;
        /// <summary>game.gd:79</summary>
        public const double HX = 13.0;
        /// <summary>game.gd:80</summary>
        public const double HZ = 8.0;
        /// <summary>game.gd:81</summary>
        public const double PoolX = 9.0;
        /// <summary>game.gd:82</summary>
        public const double PoolR = 1.7;
        /// <summary>game.gd:83</summary>
        public const double RimH = 0.55;
        /// <summary>game.gd:84</summary>
        public const double PostH = 1.7;
        /// <summary>game.gd:85</summary>
        public const double GaugeH = 2.2;
        /// <summary>game.gd:86 tap height.</summary>
        public const double NozY = 1.55;
        /// <summary>game.gd:87 taps stick out this far from the post.</summary>
        public const double NozR = 0.62;
        /// <summary>game.gd:88 a bucket this close (flat) under a tap fills.</summary>
        public const double NozFillR = 0.5;
        /// <summary>game.gd:89 bucket radius / height.</summary>
        public const double BR = 0.24;
        /// <summary>game.gd:90</summary>
        public const double BH = 0.36;
        /// <summary>game.gd:91</summary>
        public const string BName = "BUCKET";
        /// <summary>game.gd:92 where hands hold a bucket (local).</summary>
        public static readonly Vector3 Handle = new Vector3(0f, 0.08f, 0f);
        /// <summary>game.gd:93</summary>
        public static readonly string[] BotNames = { "Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal" };
        /// <summary>game.gd:137 _init round_time.</summary>
        public const double RoundTime = RoundT;

        // ------------------------------------------------------------------ card 86 (A)

        /// <summary>game.gd:143-144 side: RED's pool is west (-x).</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>game.gd:147-148 pool_c: the centre of team t's pool.</summary>
        public static Vector3 PoolC(int t) => new Vector3((float)(Side(t) * PoolX), 0f, 0f);

        /// <summary>game.gd:152-154 noz: the spot under tap k (flat, on the ground).</summary>
        public static Vector3 Noz(int k)
        {
            double a = GdMath.DegToRad(45.0 + 90.0 * k);
            return new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)NozR;
        }

        /// <summary>game.gd:164-165 _flat: the flat (x, z) distance.</summary>
        public static double Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        /// <summary>game.gd:157-161 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(BbRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            if (r.Bodies.TryGetValue(pid, out var p))
                return p.PName;
            return "someone";
        }

        /// <summary>game.gd:296-302 spawn_data's team pick: a human with no team joins the first present filler bot's
        /// team; then team_spawn_data's team_of. Returns the team.</summary>
        public static int SpawnTeam(BbRoster r, int pid, bool isPeer)
        {
            if (!r.Teams.Has(pid) && !r.MyBots.Contains(pid) && isPeer)
            {
                foreach (int b in r.MyBots)
                {
                    if (r.Bodies.Has(b))
                    {
                        r.Teams[pid] = r.Teams[b];
                        break;
                    }
                }
            }
            return r.TeamOf(pid);
        }

        /// <summary>game.gd:314-315 bench_spot: behind the back fence.</summary>
        public static Vector3 BenchSpot() => new Vector3(0.0f, 1.0f, (float)(-HZ - 1.5));

        /// <summary>game.gd:319-320 home_dir: toward your own pool.</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => PoolC(team) - from;

        /// <summary>game.gd:328-335 round_spawn (and spawn_point): rows of 4 between your pool and the spigot.</summary>
        public static Vector3 RoundSpawn(BbRoster r, int pid)
        {
            int t = r.TeamOf(pid);
            var mates = r.TeamIds(t);
            GdSort.Custom(mates, (a, b) => a < b);
            int k = Math.Max(mates.IndexOf(pid), 0);
            int row = k / 4;
            int col = k % 4;
            return new Vector3((float)(Side(t) * (4.6 + (row % 2) * 1.6)), 1.0f, (float)((col - 1.5) * 2.0 + (row >= 2 ? 1.0 : 0.0)));
        }

        /// <summary>game.gd:375-377 _bucket_home: a ring round the spigot.</summary>
        public static Vector3 BucketHome(int i, int n)
        {
            double a = Math.PI * 2.0 * (i + 0.5) / n;
            return new Vector3((float)(Math.Cos(a) * 2.5), (float)(BH * 0.5 + 0.05), (float)(Math.Sin(a) * 2.5));
        }

        /// <summary>game.gd:616-620 _pool_at: which pool a point is over, or -1.</summary>
        public static int PoolAt(Vector3 pos)
        {
            for (int t = 0; t < 2; t++)
                if (Flat(pos, PoolC(t)) < PoolR - 0.12 && pos.Y < 2.4)
                    return t;
            return -1;
        }

        /// <summary>game.gd:727-730 timeout_winners: the fuller pool's team (within 0.5 L: nobody).</summary>
        public static List<int> TimeoutWinners(BbState s, BbRoster r)
        {
            if (Math.Abs(s.Pool[0] - s.Pool[1]) < 0.5)
                return new List<int>();
            return r.TeamIds(s.Pool[0] > s.Pool[1] ? 0 : 1);
        }

        /// <summary>game.gd:808-814 hud's two pool bars: ("RED 12 L", fill 0..1) for RED then BLUE (colours engine side).</summary>
        public static List<(string Text, double V)> HudBars(BbState s)
        {
            return new List<(string Text, double V)>
            {
                (GdFormat.F("RED %d L", GdMath.RoundI(s.Pool[0])), GdMath.Clamp(s.Pool[0] / s.Cap, 0.0, 1.0)),
                (GdFormat.F("BLUE %d L", GdMath.RoundI(s.Pool[1])), GdMath.Clamp(s.Pool[1] / s.Cap, 0.0, 1.0)),
            };
        }

        /// <summary>game.gd:852-857 _rounded: each value rounded, only those above 0.</summary>
        public static GdDict<int, long> Rounded(GdDict<int, double> d)
        {
            var o = new GdDict<int, long>();
            foreach (var kv in d)
                if (GdMath.RoundI(kv.Value) > 0)
                    o[kv.Key] = GdMath.RoundI(kv.Value);
            return o;
        }

        /// <summary>game.gd:986-1000 _best_tap: the tap with the fewest people near it, nearest first.</summary>
        public static int BestTap(Vector3 pos, IReadOnlyList<BbBody> players)
        {
            int best = 0;
            double bs = 1e9;
            for (int k = 0; k < 4; k++)
            {
                Vector3 s = Noz(k);
                int busy = 0;
                foreach (var q in players)
                    if (Flat(q.Pos, s) < 1.1 && q.Pos.DistanceTo(pos) > 0.3)
                        busy += 1;
                double sc = Flat(pos, s) + busy * 3.0;
                if (sc < bs)
                {
                    bs = sc;
                    best = k;
                }
            }
            return best;
        }

        /// <summary>game.gd:879-983 bot_input: fetch a bucket, fill it at the best tap, carry it home and pour; raids
        /// now and then (slap carriers, slosh their pool); rarely throws a full bucket at a carrier. The raid timers draw
        /// g.RandfRange (8..22 on first use; 5..8 then 16..30 when a raid starts); a throw draws g.Randf(). Not playing
        /// or no body: {"b": 1} (Held = Jump).</summary>
        public static InputFrame BotInput(BbState s, BbRoster r, int pid, double t, string phase, GodotGlobalRandom g)
        {
            if (!r.Bodies.TryGetValue(pid, out var p) || phase != "play")
                return new InputFrame { Held = Buttons.Jump, Aim = GdVec.Forward };
            int tm = r.TeamOf(pid);
            Vector3 pos = p.Pos;
            Vector3 own = PoolC(tm);
            Vector3 foe = PoolC(1 - tm);
            if (!s.BState.Has(pid))
                s.BState[pid] = new BbBot { RaidAt = t + g.RandfRange(8.0, 22.0), RaidEnd = 0.0 };
            var st = s.BState[pid];
            if (t > st.RaidAt)
            {
                st.RaidEnd = t + g.RandfRange(5.0, 8.0);
                st.RaidAt = t + g.RandfRange(16.0, 30.0);
            }
            BbBucket? held = p.Held >= 0 && s.Lvl.Has(s.Buckets[p.Held].Eid) ? s.Buckets[p.Held] : null;
            int b = 0;
            Vector3 tgt = pos;
            var aim = new Vector3((float)-Side(tm), 0f, 0f);
            var flat1 = new Vector3(1f, 0f, 1f);
            if (held != null)
            {
                b |= 2;
                double L = s.Lvl[held.Eid];
                bool atPool = Flat(held.Pos, own) < PoolR - 0.12;
                if (L >= BucketL - 0.4 || (L >= 3.0 && Flat(pos, Vector3.Zero) > 3.5))
                    st.Go = true;
                else if (L < 0.3)
                    st.Go = false;
                if (atPool && L > 0.3)
                {
                    tgt = pos;
                    aim = new Vector3(own.X - pos.X, 0f, own.Z - pos.Z).Normalized();
                }
                else if (st.Go ?? false)
                {
                    Vector3 d = new Vector3(-own.X, 0f, -own.Z).Normalized();
                    tgt = own + d * (float)(PoolR + 0.45);
                    aim = (own - pos) * flat1;
                    aim = aim.LengthGd() > 0.1 ? aim.Normalized() : -d;
                    foreach (var q in r.TeamPlayers(1 - tm))
                    {
                        if (q.Held >= 0 && s.Lvl.Has(s.Buckets[q.Held].Eid))
                        {
                            Vector3 to = q.Pos - pos;
                            if (to.LengthGd() > 3.5 && to.LengthGd() < 6.5 && g.Randf() < 0.004)
                            {
                                aim = new Vector3(to.X, 0f, to.Z).Normalized();
                                b |= 4;
                                break;
                            }
                        }
                    }
                }
                else
                {
                    int k = BestTap(pos, r.Players());
                    Vector3 sn = Noz(k);
                    Vector3 d = sn.Normalized();
                    tgt = sn + d * 0.9f;
                    aim = -d;
                }
            }
            else if (t < st.RaidEnd)
            {
                BbBody? victim = null;
                double vd = 3.5;
                foreach (var q in r.TeamPlayers(1 - tm))
                {
                    if (q.Held >= 0 && s.Lvl.Has(s.Buckets[q.Held].Eid) && q.Pos.DistanceTo(pos) < vd)
                    {
                        victim = q;
                        vd = q.Pos.DistanceTo(pos);
                    }
                }
                if (victim != null)
                {
                    tgt = victim.Pos;
                    aim = (tgt - pos) * flat1;
                    aim = aim.LengthGd() > 0.1 ? aim.Normalized() : aim;
                    if (vd < 1.3 && GdMath.FMod(t + pid * 0.31, 0.5) < 0.04)
                        b |= 4;
                }
                else
                {
                    Vector3 d = (pos - foe) * flat1;
                    d = d.LengthGd() > 0.1 ? d.Normalized() : new Vector3((float)-Side(1 - tm), 0f, 0f);
                    tgt = foe + d * (float)(PoolR + 0.55);
                    aim = -d;
                    if (Flat(pos, tgt) < 0.7 && GdMath.FMod(t + pid * 0.23, 1.1) < 0.04)
                        b |= 4;
                }
                if (Flat(pos, tgt) > 4.0)
                    b |= 16;
            }
            else
            {
                BbBucket? best = null;
                double bd = 1e9;
                foreach (var bk in s.Buckets)
                {
                    int hp = s.Holder.Get(bk.Eid, 0);
                    if (hp != 0 && r.TeamOf(hp) == tm)
                        continue;
                    if (PoolAt(bk.Pos) == tm && s.Lvl[bk.Eid] > 0.3)
                        continue;
                    double d = Flat(bk.Pos, pos) + (hp != 0 ? 2.5 : 0.0);
                    if (d < bd)
                    {
                        bd = d;
                        best = bk;
                    }
                }
                if (best != null)
                {
                    tgt = best.Pos;
                    Vector3 to = (tgt - pos) * flat1;
                    aim = to.LengthGd() > 0.1 ? to.Normalized() : aim;
                    if (to.LengthGd() < 1.0)
                        b |= 2;
                    else if (to.LengthGd() > 4.0)
                        b |= 16;
                }
            }
            var mv = new Vector3(tgt.X - pos.X, 0f, tgt.Z - pos.Z);
            Vector2 m = mv.LengthGd() > 0.2 ? new Vector2(mv.X, mv.Z).LimitLength(1.0) : Vector2.Zero;
            if (held != null && mv.LengthGd() < 1.2)
                m *= 0.5f;
            return new InputFrame { Move = m, Aim = aim, Held = (Buttons)b };
        }

        // ------------------------------------------------------------------ card 87 (B)

        /// <summary>game.gd:409-432 round_tick: the pool wobble, who holds which bucket (HeldLast), every player's tick,
        /// every bucket's tick, then a brim-full pool ends the round ("POOL IS FULL!", an "end" call).
        /// <paramref name="inputOf"/> = game.inputs[pid] ("b" buttons, "m" move; zero when none).</summary>
        public static void RoundTick(BbState s, BbRoster r, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            s.Wob[0] = Math.Max(s.Wob[0] - dt, 0.0);
            s.Wob[1] = Math.Max(s.Wob[1] - dt, 0.0);
            var hands = new GdDict<int, List<BbBody>>();
            s.HeldLast.Clear();
            foreach (var p in r.Players())
            {
                if (p.Held >= 0 && s.Lvl.Has(s.Buckets[p.Held].Eid))
                {
                    int e = s.Buckets[p.Held].Eid;
                    if (!hands.Has(e))
                        hands[e] = new List<BbBody>();
                    hands[e].Add(p);
                    s.HeldLast[p.Pid] = p.Held;
                }
            }
            foreach (var p in r.Players())
                PlayerTick(s, r, p, dt, inputOf);
            foreach (var b in s.Buckets)
                BucketTick(s, r, b, hands.Get(b.Eid, new List<BbBody>()), dt, inputOf);
            for (int t = 0; t < 2; t++)
            {
                if (s.Pool[t] >= s.Cap)
                {
                    s.Pool[t] = s.Cap;
                    s.Log.Add(new BbCall("say", Text: GdFormat.F("%s'S POOL IS FULL!", TeamRules.TeamNames[t]), Big: true));
                    s.Log.Add(new BbCall("end", W: r.TeamIds(t)));
                    return;
                }
            }
        }

        static void Release(BbState s, BbBody p)
        {
            s.Log.Add(new BbCall("release", p.Pid));
            p.Held = -1;
        }

        /// <summary>game.gd:435-466 _player_tick: button edges, the slosh cooldown, a benched carrier drops the bucket,
        /// the sprint push for carriers ("force"), and {slap} by the enemy pool with empty hands sloshes water out.</summary>
        public static void PlayerTick(BbState s, BbRoster r, BbBody p, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            int pid = p.Pid;
            var inp = inputOf(pid);
            int b = inp.B;
            int pressed = b & ~s.PrevB.Get(pid, 0);
            s.PrevB[pid] = b;
            s.SloshCd[pid] = Math.Max(s.SloshCd.Get(pid, 0.0) - dt, 0.0);
            bool carrying = p.Held >= 0 && s.Lvl.Has(s.Buckets[p.Held].Eid);
            if (carrying && p.Benched)
            {
                Release(s, p);
                return;
            }
            if (carrying && (b & 16) != 0 && p.Knocked <= 0.0)
            {
                Vector2 m = inp.M;
                if (m.LengthGd() > 0.2)
                {
                    Vector3 mv = new Vector3(m.X, 0f, m.Y).LimitLength(1.0);
                    s.Log.Add(new BbCall("force", pid, mv * (float)(SprintV - 5.5 * 0.7) * 14.0f * (float)p.Mass));
                }
            }
            if (!carrying && (pressed & 4) != 0 && p.Knocked <= 0.0 && s.SloshCd[pid] <= 0.0)
            {
                int et = 1 - r.TeamOf(pid);
                Vector3 c = PoolC(et);
                var to = new Vector3(c.X - p.Pos.X, 0f, c.Z - p.Pos.Z);
                if (to.LengthGd() < PoolR + 1.1 && (to.LengthGd() < PoolR || p.AimFlat.Dot(to.Normalized()) > 0.2))
                {
                    s.SloshCd[pid] = SloshCd;
                    double outL = Math.Min(SloshL, s.Pool[et]);
                    s.Pool[et] -= outL;
                    s.Wob[et] = 0.8;
                    s.Sloshed[pid] = s.Sloshed.Get(pid, 0.0) + outL;
                }
            }
        }

        /// <summary>game.gd:469-590 _bucket_tick: holder and steals (the newest grabber from the other team, not within
        /// STEAL_LOCK of the last steal), throws (let go on purpose and moving fast; splash on impact), the mass
        /// following the water ("mass"), pouring over a pool, tipping, walking / sprinting / jolt spills, filling under
        /// a tap (with the spigot / glug sounds), idle and lost buckets back to the spigot.</summary>
        public static void BucketTick(BbState s, BbRoster r, BbBucket b, List<BbBody> hands, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            int e = b.Eid;
            Vector3 pos = b.Pos;
            Vector3 v = b.Vel;
            double dv = (v - s.Pv.Get(e, v)).LengthGd();
            s.Pv[e] = v;
            int was = s.Holder.Get(e, 0);
            int now = 0;
            if (hands.Count > 0)
            {
                now = hands[0].Pid;
                if (hands.Count > 1)
                {
                    int oldT = was != 0 ? r.TeamOf(was) : -1;
                    BbBody? thief = null;
                    foreach (var q in hands)
                        if (r.TeamOf(q.Pid) != oldT)
                            thief = q;
                    if (thief != null && oldT >= 0 && s.Bt - s.StealT.Get(e, -99.0) < StealLock)
                    {
                        foreach (var q in hands)
                        {
                            if (r.TeamOf(q.Pid) != oldT)
                            {
                                Release(s, q);
                                q.GrabLock = true;
                            }
                        }
                        now = was;
                        thief = null;
                    }
                    else if (thief != null && oldT >= 0)
                    {
                        s.StealT[e] = s.Bt;
                        foreach (var q in hands)
                        {
                            if (q != thief && r.TeamOf(q.Pid) == oldT)
                            {
                                Release(s, q);
                                q.GrabLock = true;
                            }
                        }
                        now = thief.Pid;
                        s.Stolen[now] = s.Stolen.Get(now, 0) + 1;
                        Spill(s, r, b, s.Lvl[e] * StealSpill, was);
                    }
                    else if (thief != null)
                        now = thief.Pid;
                }
            }
            s.Holder[e] = now;
            if (now == 0 && was != 0)
            {
                s.RelT.Remove(e);
                if (r.Bodies.TryGetValue(was, out var wp) && wp.Knocked <= 0.0)
                {
                    s.RelT[e] = 0.0;
                    s.RelBy[e] = was;
                }
            }
            if (now != 0)
            {
                s.Thrower.Remove(e);
                s.FlyT.Remove(e);
                s.RelT.Remove(e);
            }
            else if (s.RelT.Has(e))
            {
                s.RelT[e] = s.RelT[e] + dt;
                if (s.RelT[e] > 0.25)
                    s.RelT.Remove(e);
                else if (!s.Thrower.Has(e) && v.LengthGd() > ThrownV && PoolAt(pos) != r.Teams.Get(s.RelBy.Get(e, was), -1))
                {
                    s.Thrower[e] = s.RelBy.Get(e, was);
                    s.FlyT[e] = 0.0;
                    s.RelT.Remove(e);
                }
            }
            if (s.Thrower.Has(e))
            {
                s.FlyT[e] = s.FlyT[e] + dt;
                if ((s.FlyT[e] > 0.12 && (dv > 3.5 || v.LengthGd() < 1.5)) || s.FlyT[e] > 3.0)
                {
                    Splash(s, r, b, s.Thrower[e]);
                    s.Thrower.Remove(e);
                    s.FlyT.Remove(e);
                }
                return;
            }
            double L = s.Lvl[e];
            double wantM = 1.5 + 0.35 * L;
            if (Math.Abs(b.Mass - wantM) > 0.4)
            {
                b.Mass = wantM;
                s.Log.Add(new BbCall("mass", e, X: wantM));
            }
            int pt = PoolAt(pos);
            double upY = b.UpY;
            if (L > 0.0)
            {
                int who = now != 0 ? now : b.LastToucher;
                if (pt >= 0)
                    Pour(s, r, b, Math.Min(L, PourRate * dt), pt, who);
                else if (upY < TipUp)
                    Spill(s, r, b, TipRate * dt, who);
                else
                {
                    double loss = 0.0;
                    if (now != 0 && r.Bodies.TryGetValue(now, out var p))
                    {
                        double hv = new Vector2(p.Vel.X, p.Vel.Z).LengthGd();
                        loss += Math.Max(hv - WalkFree, 0.0) * WalkSpill * dt;
                        if ((inputOf(now).B & 16) != 0 && hv > 1.0)
                            loss += SprintSpill * dt;
                    }
                    if (dv > JoltDv && now == was)
                        loss += (dv - JoltDv) * JoltK;
                    if (loss > 0.0)
                        Spill(s, r, b, loss, who);
                }
            }
            if (s.Lvl[e] < BucketL && upY > 0.75 && pos.Y < NozY - 0.1)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 sn = Noz(k);
                    double d = Flat(pos, sn);
                    if (d < NozFillR && NearestUnder(s, k) == b)
                    {
                        s.Lvl[e] = Math.Min(BucketL, s.Lvl[e] + FillRate * dt);
                        double ft = s.FillSnd.Get(e, -1.0);
                        if (ft < 0.0 || s.Bt - ft > 0.5)
                        {
                            s.Log.Add(new BbCall("sfx", Text: "spigot", X: 1.0));
                            s.FillGlug[e] = s.Bt;
                        }
                        else if (s.Bt - s.FillGlug.Get(e, 0.0) > 0.8)
                        {
                            s.FillGlug[e] = s.Bt;
                            s.Log.Add(new BbCall("sfx", Text: "glug", X: 0.8 + s.Lvl[e] / BucketL * 0.5));
                        }
                        s.FillSnd[e] = s.Bt;
                        break;
                    }
                }
            }
            bool gone = Math.Abs(pos.X) > HX + 1.5 || Math.Abs(pos.Z) > HZ + 1.5 || pos.Y < -2.0;
            if (now == 0 && s.Lvl[e] < 0.5 && Flat(pos, Vector3.Zero) > 4.0)
                s.Idle[e] = s.Idle.Get(e, 0.0) + dt;
            else
                s.Idle[e] = 0.0;
            if (gone || s.Idle[e] > IdleReset)
                Home(s, b);
        }

        /// <summary>game.gd:593-603 _nearest_under: the nearest upright bucket under tap k (null = none).</summary>
        public static BbBucket? NearestUnder(BbState s, int k)
        {
            Vector3 sn = Noz(k);
            BbBucket? best = null;
            double bd = NozFillR;
            foreach (var b in s.Buckets)
            {
                if (b.UpY > 0.75 && b.Pos.Y < NozY - 0.1)
                {
                    double d = Flat(b.Pos, sn);
                    if (d < bd)
                    {
                        bd = d;
                        best = b;
                    }
                }
            }
            return best;
        }

        /// <summary>game.gd:606-612 _home: back to its spot round the spigot ("reset"), empty.</summary>
        public static void Home(BbState s, BbBucket b)
        {
            int i = s.Buckets.IndexOf(b);
            Vector3 at = BucketHome(Math.Max(i, 0), s.Buckets.Count) + GdVec.Up * 0.3f;
            s.Log.Add(new BbCall("reset", b.Eid, at));
            b.Pos = at;
            b.Vel = Vector3.Zero;
            s.Lvl[b.Eid] = 0.0;
            s.Idle[b.Eid] = 0.0;
            s.Thrower.Remove(b.Eid);
        }

        /// <summary>game.gd:628-647 _pour: water into pool t, a rising "ding" at every new quarter, credit to a
        /// teammate pouring.</summary>
        public static void Pour(BbState s, BbRoster r, BbBucket b, double n, int t, int who)
        {
            int e = b.Eid;
            n = Math.Min(n, s.Lvl[e]);
            if (n <= 0.0)
                return;
            s.Lvl[e] -= n;
            s.Pool[t] += n;
            s.Total[t] += n;
            int q = (int)(s.Pool[t] / Math.Max(s.Cap, 1.0) * 4.0);
            if (q > s.PoolQ[t] && q >= 1)
                s.Log.Add(new BbCall("sfx", Text: "ding", X: 0.8 + q * 0.12));
            s.PoolQ[t] = Math.Max(s.PoolQ[t], q);
            if (who != 0 && r.Teams.Get(who, -1) == t)
                s.Poured[who] = s.Poured.Get(who, 0.0) + n;
            s.FxAcc[e] = s.FxAcc.Get(e, 0.0) + n;
            if (s.FxAcc[e] > 2.5)
                s.FxAcc[e] = 0.0;
        }

        /// <summary>game.gd:650-668 _spill: water out of a bucket, into the pool it's over, else on the lawn.</summary>
        public static void Spill(BbState s, BbRoster r, BbBucket b, double n, int who)
        {
            int e = b.Eid;
            n = Math.Min(n, s.Lvl[e]);
            if (n <= 0.0)
                return;
            int t = PoolAt(b.Pos);
            if (t >= 0)
            {
                Pour(s, r, b, n, t, who);
                return;
            }
            s.Lvl[e] -= n;
            if (who != 0)
                s.Spilled[who] = s.Spilled.Get(who, 0.0) + n;
            s.FxAcc[e] = s.FxAcc.Get(e, 0.0) + n;
            double now = s.Bt;
            if (s.FxAcc[e] > 1.0 && now - s.FxT.Get(e, -9.0) > 0.3)
            {
                s.FxAcc[e] = 0.0;
                s.FxT[e] = now;
            }
        }

        /// <summary>game.gd:671-706 _splash: a thrown bucket lands: all of it goes (SPLASH_KEEP into a pool under it);
        /// with SPLASH_MIN litres, enemies within SPLASH_R are flung ("imp") and knocked 1.2 s.</summary>
        public static void Splash(BbState s, BbRoster r, BbBucket b, int by)
        {
            int e = b.Eid;
            double L = s.Lvl[e];
            Vector3 pos = b.Pos;
            if (L <= 0.05)
                return;
            int t = PoolAt(pos);
            s.Lvl[e] = 0.0;
            if (t >= 0)
            {
                s.Pool[t] += L * SplashKeep;
                s.Total[t] += L * SplashKeep;
                if (r.Teams.Get(by, -1) == t)
                    s.Poured[by] = s.Poured.Get(by, 0.0) + L * SplashKeep;
                s.Wob[t] = 0.6;
            }
            else
                s.Spilled[by] = s.Spilled.Get(by, 0.0) + L;
            if (L >= SplashMin)
            {
                foreach (var p in r.Players())
                {
                    if (r.TeamOf(p.Pid) == r.TeamOf(by))
                        continue;
                    Vector3 d = p.Pos - pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < SplashR && Math.Abs(d.Y) < 2.0)
                    {
                        Vector3 away = new Vector2(d.X, d.Z).LengthGd() > 0.05 ? new Vector3(d.X, 0f, d.Z).Normalized() : new Vector3(1f, 0f, 0f);
                        s.Log.Add(new BbCall("imp", p.Pid, (away * 4.0f + GdVec.Up * 2.0f) * (float)p.Mass));
                        s.Log.Add(new BbCall("knock", p.Pid, X: 1.2));
                    }
                }
            }
            s.Splashed[by] = s.Splashed.Get(by, 0) + 1;
        }

        /// <summary>game.gd:711-719 on_slap: slapping a carrier (in "play") spills HIT_SPILL of their bucket (the one in
        /// their hands, else the one they held at the start of the tick).</summary>
        public static void OnSlap(BbState s, BbRoster r, BbBody target, string phase)
        {
            if (phase != "play")
                return;
            int gi = target.Held;
            if (gi < 0)
                gi = s.HeldLast.Get(target.Pid, -1);
            if (gi >= 0 && s.Lvl.Has(s.Buckets[gi].Eid))
                Spill(s, r, s.Buckets[gi], s.Lvl[s.Buckets[gi].Eid] * HitSpill, target.Pid);
        }

        /// <summary>game.gd:722-724 on_prop_fell: a bucket off the map goes home.</summary>
        public static void OnPropFell(BbState s, BbBucket b)
        {
            if (s.Lvl.Has(b.Eid))
                Home(s, b);
        }
    }
}
