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
        public static double Side(int t) => throw new NotImplementedException();

        /// <summary>game.gd:147-148 pool_c: the centre of team t's pool.</summary>
        public static Vector3 PoolC(int t) => throw new NotImplementedException();

        /// <summary>game.gd:152-154 noz: the spot under tap k (flat, on the ground).</summary>
        public static Vector3 Noz(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:164-165 _flat: the flat (x, z) distance.</summary>
        public static double Flat(Vector3 a, Vector3 b) => throw new NotImplementedException();

        /// <summary>game.gd:157-161 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(BbRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:296-302 spawn_data's team pick: a human with no team joins the first present filler bot's
        /// team; then team_spawn_data's team_of. Returns the team.</summary>
        public static int SpawnTeam(BbRoster r, int pid, bool isPeer)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:314-315 bench_spot: behind the back fence.</summary>
        public static Vector3 BenchSpot() => throw new NotImplementedException();

        /// <summary>game.gd:319-320 home_dir: toward your own pool.</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => throw new NotImplementedException();

        /// <summary>game.gd:328-335 round_spawn (and spawn_point): rows of 4 between your pool and the spigot.</summary>
        public static Vector3 RoundSpawn(BbRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:375-377 _bucket_home: a ring round the spigot.</summary>
        public static Vector3 BucketHome(int i, int n)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:616-620 _pool_at: which pool a point is over, or -1.</summary>
        public static int PoolAt(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:727-730 timeout_winners: the fuller pool's team (within 0.5 L: nobody).</summary>
        public static List<int> TimeoutWinners(BbState s, BbRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:808-814 hud's two pool bars: ("RED 12 L", fill 0..1) for RED then BLUE (colours engine side).</summary>
        public static List<(string Text, double V)> HudBars(BbState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:852-857 _rounded: each value rounded, only those above 0.</summary>
        public static GdDict<int, long> Rounded(GdDict<int, double> d)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:986-1000 _best_tap: the tap with the fewest people near it, nearest first.</summary>
        public static int BestTap(Vector3 pos, IReadOnlyList<BbBody> players)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:879-983 bot_input: fetch a bucket, fill it at the best tap, carry it home and pour; raids
        /// now and then (slap carriers, slosh their pool); rarely throws a full bucket at a carrier. The raid timers draw
        /// g.RandfRange (8..22 on first use; 5..8 then 16..30 when a raid starts); a throw draws g.Randf(). Not playing
        /// or no body: {"b": 1} (Held = Jump).</summary>
        public static InputFrame BotInput(BbState s, BbRoster r, int pid, double t, string phase, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 87 (B)

        /// <summary>game.gd:409-432 round_tick: the pool wobble, who holds which bucket (HeldLast), every player's tick,
        /// every bucket's tick, then a brim-full pool ends the round ("POOL IS FULL!", an "end" call).
        /// <paramref name="inputOf"/> = game.inputs[pid] ("b" buttons, "m" move; zero when none).</summary>
        public static void RoundTick(BbState s, BbRoster r, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:435-466 _player_tick: button edges, the slosh cooldown, a benched carrier drops the bucket,
        /// the sprint push for carriers ("force"), and {slap} by the enemy pool with empty hands sloshes water out.</summary>
        public static void PlayerTick(BbState s, BbRoster r, BbBody p, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:469-590 _bucket_tick: holder and steals (the newest grabber from the other team, not within
        /// STEAL_LOCK of the last steal), throws (let go on purpose and moving fast; splash on impact), the mass
        /// following the water ("mass"), pouring over a pool, tipping, walking / sprinting / jolt spills, filling under
        /// a tap (with the spigot / glug sounds), idle and lost buckets back to the spigot.</summary>
        public static void BucketTick(BbState s, BbRoster r, BbBucket b, List<BbBody> hands, double dt, Func<int, (int B, Vector2 M)> inputOf)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:593-603 _nearest_under: the nearest upright bucket under tap k (null = none).</summary>
        public static BbBucket? NearestUnder(BbState s, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:606-612 _home: back to its spot round the spigot ("reset"), empty.</summary>
        public static void Home(BbState s, BbBucket b)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:628-647 _pour: water into pool t, a rising "ding" at every new quarter, credit to a
        /// teammate pouring.</summary>
        public static void Pour(BbState s, BbRoster r, BbBucket b, double n, int t, int who)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:650-668 _spill: water out of a bucket, into the pool it's over, else on the lawn.</summary>
        public static void Spill(BbState s, BbRoster r, BbBucket b, double n, int who)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:671-706 _splash: a thrown bucket lands: all of it goes (SPLASH_KEEP into a pool under it);
        /// with SPLASH_MIN litres, enemies within SPLASH_R are flung ("imp") and knocked 1.2 s.</summary>
        public static void Splash(BbState s, BbRoster r, BbBucket b, int by)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:711-719 on_slap: slapping a carrier (in "play") spills HIT_SPILL of their bucket (the one in
        /// their hands, else the one they held at the start of the tick).</summary>
        public static void OnSlap(BbState s, BbRoster r, BbBody target, string phase)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:722-724 on_prop_fell: a bucket off the map goes home.</summary>
        public static void OnPropFell(BbState s, BbBucket b)
        {
            throw new NotImplementedException();
        }
    }
}
