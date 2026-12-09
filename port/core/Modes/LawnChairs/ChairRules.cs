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
        public static int OutPerStop(int n) => throw new NotImplementedException();

        /// <summary>game.gd:220-223 _wanted_for: chairs for n players (points mode: n - 1).</summary>
        public static int WantedFor(int n, bool small) => throw new NotImplementedException();

        /// <summary>game.gd:239-240 ring_radius</summary>
        public static double RingRadius(int c) => throw new NotImplementedException();

        /// <summary>game.gd:278-279 _flat</summary>
        public static double Flat(Vector3 a, Vector3 b) => throw new NotImplementedException();

        /// <summary>game.gd:286-287 _outside: off the yard.</summary>
        public static bool Outside(Vector3 p) => throw new NotImplementedException();

        /// <summary>game.gd:231-236 _roster: everyone(), then humans in Net.players not spawned yet.</summary>
        public static List<int> Roster(LcRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:247-251 round_spawn: a ring outside the chairs.</summary>
        public static Vector3 RoundSpawn(LcState s, LcRoster r, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>A chair's basis after Basis(Vector3.UP, yaw) (Godot float math): X (c, 0, -s), Y up, Z (s, 0, c).</summary>
        public static void SetYaw(LcChair ch, double yaw)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:282-283 _upright</summary>
        public static bool Upright(LcChair c) => throw new NotImplementedException();

        // ------------------------------------------------------------------ card 101 (B)

        /// <summary>game.gd:543-549 pname_of: roster name, else the body's name if not empty, else "someone".</summary>
        public static string PNameOf(LcRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:226-227 _wanted</summary>
        public static int Wanted(LcState s, LcRoster r) => throw new NotImplementedException();

        /// <summary>game.gd:265-271 _spawn_chair: a "spawn" call, the chair (basis from the yaw).</summary>
        public static LcChair SpawnChair(LcState s, Vector3 pos, double yaw, Vector3 vel, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:254-262 _spawn_ring: c chairs on a ring facing out.</summary>
        public static void SpawnRing(LcState s, int c, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:297-331 setup_round without the labs: everyone up, the radio, the stop bookkeeping, the ring
        /// for the roster, and from round 2 the dog's plan (randi_range(1, 2)).</summary>
        public static void SetupRound(LcState s, LcRoster r, int n, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:340-356 _begin_round: who plays, the ring for them, the music.</summary>
        public static void BeginRound(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:384-430 _stage_tick: music (the dog's delay, Mrs. Okafor's lobs) -&gt; fake or hush -&gt;
        /// SIT! -&gt; the check -&gt; the reveal.</summary>
        public static void StageTick(LcState s, LcRoster r, double dt, Action<int, double> addPoints, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:433-452 _start_music: the music's length (randf_range of the right range), the radio,
        /// chairs upright; a new stop: maybe a fake next (randf, from the second stop), maybe the dog (randf_range).</summary>
        public static void StartMusic(LcState s, LcRoster r, bool afterFake, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:455-457 _count_sits</summary>
        public static void CountSits(LcState s, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:460-533 _check: who is seated at the bell; replays, points mode, the rescue of chairs lost
        /// during the stop, knock-outs, the reveal text and the round's winner.</summary>
        public static void Check(LcState s, LcRoster r, Action<int, double> addPoints)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:536-539 _live_chairs: chairs still in the yard (prunes).</summary>
        public static int LiveChairs(LcState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:552-559 _longest_sitter</summary>
        public static int LongestSitter(LcState s, LcRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:562-565 _score: a point (the machine's add_points) and a seat to the record.</summary>
        public static void Score(LcState s, List<int> seated, Action<int, double> addPoints)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:568-575 _knock_out</summary>
        public static void KnockOut(LcState s, LcRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:578-585 _reveal_end: everyone hops up; a decided round finishes, else the chairs are managed
        /// and the music starts.</summary>
        public static void RevealEnd(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:588-597 _finish: the radio off, everyone up, done, end_round ("end").</summary>
        public static void Finish(LcState s, LcRoster r, List<int> ids)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:601-627 overtime_begin: LAST CALL with the tied: the rest out, one chair (the one nearest the
        /// middle; a new one if none), short music.</summary>
        public static bool OvertimeBegin(LcState s, LcRoster r, List<int> tied, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:631-635 overtime_center: the last chair, else the middle.</summary>
        public static Vector3 OvertimeCenter(LcState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:656-666 timeout_winners: of those still in (with a body), the most points; nobody scored:
        /// all of them.</summary>
        public static List<int> TimeoutWinners(LcState s, LcRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:677-678 _prune_chairs: drop the chairs that are gone.</summary>
        public static void PruneChairs(LcState s) => throw new NotImplementedException();

        /// <summary>game.gd:681-699 _manage_chairs: too many: the free ones furthest out go; too few: Mrs. Okafor lobs
        /// up to REFILL_MAX (all of them after a stop where nobody sat).</summary>
        public static void ManageChairs(LcState s, LcRoster r, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:702-710 _lob_chair: over the fence toward the patio (draws: t, the side (randi), the landing
        /// x, z, the yaw randf() * TAU).</summary>
        public static void LobChair(LcState s, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:713-730 _upright_all: knocked-over free chairs stand up where they are (yaw from their
        /// facing), stopped.</summary>
        public static void UprightAll(LcState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:733-742 _prune: gone chairs and players; seats of gone players or chairs are emptied; one (or
        /// nobody) left finishes the round.</summary>
        public static void Prune(LcState s, LcRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:797-815 _seat: the player sits (moved onto the seat, the chair's velocity); bookkeeping.</summary>
        public static void Seat(LcState s, LcBody p, LcChair c)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:818-838 _unseat: up and out of the chair (a hop forward when asked); a steal is credited
        /// (also as a heckle steal when the thief is out).</summary>
        public static void Unseat(LcState s, LcRoster r, int pid, int credit = 0, bool hop = false)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1018-1026 _dog_start: the dog comes out (a "spawn") if there is none and any chair.</summary>
        public static void DogStart(LcState s, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1029-1034 _dog_gone</summary>
        public static void DogGone(LcState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1213-1221 hud's centre: "SIT!  2.4" while sitting, the reveal text after the check.</summary>
        public static string HudCenter(LcState s, string phase)
        {
            throw new NotImplementedException();
        }
    }
}
