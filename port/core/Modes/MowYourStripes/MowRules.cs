using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.MowYourStripes
{
    /// <summary>
    /// games/mow_your_stripes/game.gd, the pure parts (cards 96 and 97): the lawn grid, spawns and parking spots,
    /// the gnome layout (Seeded, mirrored), mowing, the team counts and credit, rams, gnome hits, the sprinkler and
    /// the dog, the HUD bars and the timeout.
    /// Engine side (phase 4, on RoundModeBase): build_static / _build_lawn / _set_cell (the lawn multimesh), mowers
    /// as vehicles (_seat, _drop_mower, _mower_deco, _cleanup's re-seat and reset), setup_round's entities (gnome
    /// props at GnomeSpots, the dog, the sprinkler prop's state), _balance / filler bots, the dog's pose
    /// (Basis.looking_at; DogPos is its position), fx, _send_lawn / _c_lawn, drive_prompt_for, extra_results, bots,
    /// labs, level_key.
    /// </summary>
    public static class MowRules
    {
        /// <summary>game.gd:50</summary>
        public const double RoundT = 60.0;
        /// <summary>game.gd:51 lawn cells along x.</summary>
        public const int NX = 32;
        /// <summary>game.gd:52 lawn cells along z.</summary>
        public const int NZ = 20;
        /// <summary>game.gd:53 m per cell.</summary>
        public const double Cell = 1.0;
        /// <summary>game.gd:54</summary>
        public const double HX = NX * Cell * 0.5;
        /// <summary>game.gd:55</summary>
        public const double HZ = NZ * Cell * 0.5;
        /// <summary>game.gd:56</summary>
        public const int N = NX * NZ;
        /// <summary>game.gd:57 cells whose centre is this close to the deck get mown.</summary>
        public const double CutR = 0.85;
        /// <summary>game.gd:58 deck centre, m ahead of the mower's centre.</summary>
        public const double DeckFwd = 0.15;
        /// <summary>game.gd:59</summary>
        public const double MowerSpeed = 5.5;
        /// <summary>game.gd:60 mowers closer than this (flat, centres) are touching.</summary>
        public const double RamR = 2.0;
        /// <summary>game.gd:61 closing speed that counts as a ram.</summary>
        public const double RamV = 3.2;
        /// <summary>game.gd:62 both ramming within this of each other: both stall.</summary>
        public const double HeadonDv = 0.9;
        /// <summary>game.gd:63 s a rammed mower is stalled.</summary>
        public const double StallT = 2.2;
        /// <summary>game.gd:64 s after a stall ends when it can't be stalled again.</summary>
        public const double StallImmune = 1.4;
        /// <summary>game.gd:65 m/s shove on the victim.</summary>
        public const double RamKnock = 3.5;
        /// <summary>game.gd:66</summary>
        public const double GnomeHitR = 1.45;
        /// <summary>game.gd:67 m/s toward the gnome to count as hitting it.</summary>
        public const double GnomeV = 1.4;
        /// <summary>game.gd:68</summary>
        public const double GnomeStall = 2.0;
        /// <summary>game.gd:69</summary>
        public const double SprinkFirst = 12.0;
        /// <summary>game.gd:70 SPRINK_EVERY = Vector2(13, 17).</summary>
        public static readonly Vector2 SprinkEvery = new Vector2(13.0f, 17.0f);
        /// <summary>game.gd:71</summary>
        public const double SprinkWarn = 2.0;
        /// <summary>game.gd:72</summary>
        public const double SprinkT0 = 4.0;
        /// <summary>game.gd:73</summary>
        public const double SprinkR = 3.2;
        /// <summary>game.gd:74</summary>
        public const double DogFirst = 22.0;
        /// <summary>game.gd:75 DOG_EVERY = Vector2(17, 23).</summary>
        public static readonly Vector2 DogEvery = new Vector2(17.0f, 23.0f);
        /// <summary>game.gd:76</summary>
        public const double DogWarn = 1.5;
        /// <summary>game.gd:77</summary>
        public const double DogV = 7.5;
        /// <summary>game.gd:78</summary>
        public const double DogHitR = 1.3;
        /// <summary>game.gd:79</summary>
        public const double DogStall = 1.8;
        /// <summary>game.gd:80</summary>
        public const double SyncDt = 0.15;
        /// <summary>game.gd:81 a cell credits whoever takes it at most once per this many s.</summary>
        public const double CreditCd = 5.0;
        /// <summary>game.gd:82</summary>
        public const int MaxPlayers = 16;
        /// <summary>game.gd:83</summary>
        public static readonly string[] BotNames = { "Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal" };
        /// <summary>game.gd:89 m between gnomes.</summary>
        public const double GnomeGap = 5.0;
        /// <summary>game.gd:375 m between parked mowers.</summary>
        public const double SpotGap = 2.0;
        /// <summary>game.gd:148 _init round_time.</summary>
        public const double RoundTime = RoundT;

        // ------------------------------------------------------------------ card 96 (A)

        /// <summary>game.gd:156-157 side: RED (0) on -x.</summary>
        public static double Side(int t) => throw new NotImplementedException();

        /// <summary>game.gd:167-168 cell_center</summary>
        public static Vector3 CellCenter(int i) => throw new NotImplementedException();

        /// <summary>game.gd:171-176 cell_at: the cell under pos, -1 off the lawn.</summary>
        public static int CellAt(Vector3 pos)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:241-242 _hash: a cell's grass shade.</summary>
        public static double Hash(int i) => throw new NotImplementedException();

        /// <summary>game.gd:362-363 bench_spot</summary>
        public static Vector3 BenchSpot() => throw new NotImplementedException();

        /// <summary>game.gd:407-408 home_dir: toward the middle of the lawn.</summary>
        public static Vector3 HomeDir(Vector3 from) => throw new NotImplementedException();

        /// <summary>game.gd:421-422 _spawn_yaw: facing the middle.</summary>
        public static double SpawnYaw(int t) => throw new NotImplementedException();

        /// <summary>game.gd:495-496 _dog_park</summary>
        public static Vector3 DogPark() => throw new NotImplementedException();

        /// <summary>game.gd:411-418 round_spawn: a line on your team's edge, by your place among the sorted team ids.</summary>
        public static Vector3 RoundSpawn(MwRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:395-404 _spot_free: no other mower within SPOT_GAP and nobody on foot within 1.2 (flat).</summary>
        public static bool SpotFree(MwState s, MwRoster r, Vector3 at, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:378-392 _free_spot: your slot if clear, else the nearest clear slot on your start lines.</summary>
        public static Vector3 FreeSpot(MwState s, MwRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:515-538 _gnome_spots: [position, yaw] pairs, mirrored across x = 0 (an odd one on the
        /// axis), GNOME_GAP apart; up to 6 Seeded attempts, keeping the fullest.</summary>
        public static List<(Vector3 Pos, double Yaw)> GnomeSpots(long seed, int rnd, int want)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:736-737 share: team t's part of the lawn.</summary>
        public static double Share(MwState s, int t) => throw new NotImplementedException();

        /// <summary>game.gd:727-733 recount</summary>
        public static int[] Recount(MwState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:740-743 timeout_winners: the team with more lawn, level = nobody.</summary>
        public static List<int> TimeoutWinners(MwState s, MwRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1034-1040 hud's two bars: ("RED 40%", share) then BLUE.</summary>
        public static List<(string Text, double V)> HudBars(MwState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:160-164 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(MwRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 97 (B)

        /// <summary>game.gd:642-662 _mowers_tick: stall and immunity timers, locks (not playing or stalled), the gnome
        /// cooldowns.</summary>
        public static void MowersTick(MwState s, string phase, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:665-675 round_tick: driven mowers mow, then rams, gnomes, the sprinkler, the dog.</summary>
        public static void RoundTick(MwState s, MwRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:678-699 _mow: paint the cells within CUT_R of the deck in the team's colour (the cross-stripe
        /// shade when driving along x).</summary>
        public static void Mow(MwState s, MwRoster r, int pid, MwMower v)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:702-724 paint_cell: set a cell, keep the counts; credit pid for a cell taken from the other
        /// team, or for grass at most once per CREDIT_CD per cell.</summary>
        public static void PaintCell(MwState s, int i, int val, int pid = 0)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:759-791 _rams: two mowers of different teams touching and closing at RAM_V: the faster one
        /// rams (StallBy), both fast = head-on, both stall.</summary>
        public static void Rams(MwState s, MwRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:794-806 _stall_by: the victim stalls, is shoved along dir and spun; the rammer is credited.</summary>
        public static bool StallBy(MwState s, MwRoster r, int victim, int by, Vector3 dir)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:809-816 stall_mower: not already stalled or immune: stall for secs, locked.</summary>
        public static bool StallMower(MwState s, int pid, double secs)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:823-846 _gnomes_tick: driving into a gnome (within GNOME_HIT_R, toward it at GNOME_V)
        /// stalls you and bounces you off it (3 s cooldown).</summary>
        public static void GnomesTick(MwState s, MwRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:849-879 _sprink_tick: off -&gt; (a spot) warn -&gt; on (the wet circle grows to SPRINK_R in
        /// 1 s and turns cells back to grass) -&gt; off, the next one in randf_range(SPRINK_EVERY).</summary>
        public static void SprinkTick(MwState s, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:882-894 _sprink_spot: a random cell of the leading team's (when it leads by more than N /
        /// 40), else anywhere; kept off the edges.</summary>
        public static Vector3 SprinkSpot(MwState s, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:897-917 start_sprinkler: a sprinkler prop at `at` ("spawn"); now = spraying at once, else
        /// a warning first ("SPRINKLER!").</summary>
        public static void StartSprinkler(MwState s, Vector3 at, bool now, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:920-924 _sprink_stop</summary>
        public static void SprinkStop(MwState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:929-978 _dog_tick: off -&gt; (a random run across the lawn: x0, x1, side) warn -&gt; run
        /// (weaving at DOG_V; any mower it touches swerves: a stall) -&gt; off, back to its park, the next run in
        /// randf_range(DOG_EVERY).</summary>
        public static void DogTick(MwState s, MwRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }
    }
}
