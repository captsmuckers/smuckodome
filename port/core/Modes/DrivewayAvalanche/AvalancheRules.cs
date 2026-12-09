using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.DrivewayAvalanche
{
    /// <summary>
    /// games/driveway_avalanche/game.gd, the pure parts (cards 88 and 89): the hill's geometry, spawns, the junk rate,
    /// rolling junk (direction, speed, spin and their draws), the IT's buttons, shoves, junk hits, bowling over,
    /// slides, the slope brake, tags and the round's end.
    /// Engine side (phase 4, on RoundModeBase): META, build_static and the scenery, the start pen, _aim_point (a physics
    /// ray from the IT's head: passed in as aimPoint), spawning junk entities from the "spawn" calls (_junk_data's parts
    /// and colours: BIN_COLS[Colour] / BALL_COLS[Colour]), the rewritten IT input (b without grab / slap / use, "da"),
    /// _sound's broadcast (a "sound" call), fx, _pick_its / _ensure_its (the round machine), the demo avalanche,
    /// labs, bots (_bot_it, _bot_climber: not carded yet), extra_results (award lines), prompt_for, the client guide.
    /// </summary>
    public static class AvalancheRules
    {
        /// <summary>game.gd:69</summary>
        public const double RoundTime = 45.0;
        /// <summary>game.gd:72-78 the junk the IT can roll: cooldown, hit radius, knockdown, slide-back push, launch speed.</summary>
        public static readonly GdDict<string, DaJunkRow> Junk = new GdDict<string, DaJunkRow>
        {
            ["bin"] = new DaJunkRow("BIN", 0.85, 0.6, 1.2, 7.0, 10.0),
            ["tyre"] = new DaJunkRow("TYRE", 0.7, 0.55, 1.0, 6.0, 12.0),
            ["ball"] = new DaJunkRow("BEACH BALL", 0.4, 0.65, 0.6, 3.5, 8.0),
            ["grill"] = new DaJunkRow("GRILL", 1.6, 0.65, 1.5, 8.0, 8.0),
            ["fridge"] = new DaJunkRow("FRIDGE", 8.0, 0.75, 2.0, 8.0, 8.0),
        };
        /// <summary>game.gd:79 the IT's menu (use cycles it; fridge is its own button).</summary>
        public static readonly string[] Menu = { "bin", "tyre", "ball", "grill" };
        /// <summary>game.gd:80 junk slower than this is harmless.</summary>
        public const double HitSpeed = 2.2;
        /// <summary>game.gd:81 extra downhill accel (m/s^2) while you're bowled over.</summary>
        public const double SlideF = 2.0;
        /// <summary>game.gd:82 but never faster than this (m/s).</summary>
        public const double SlideMax = 6.0;
        /// <summary>game.gd:83 grace after you get back up.</summary>
        public const double Immune = 0.8;
        /// <summary>game.gd:84 how far off straight-down the IT can aim.</summary>
        public const double SpreadDeg = 38.0;
        /// <summary>game.gd:85</summary>
        public const double ShoveR = 2.6;
        /// <summary>game.gd:87</summary>
        public const double ShoveCd = 3.0;
        /// <summary>game.gd:88</summary>
        public const double ShoveKo = 1.4;
        /// <summary>game.gd:89 top uphill speed on the slope (m/s)...</summary>
        public const double UpWalk = 3.2;
        /// <summary>game.gd:90 ...and sprinting.</summary>
        public const double UpSprint = 4.0;
        /// <summary>game.gd:91 bump into the IT.</summary>
        public const double TagR = 1.2;
        /// <summary>game.gd:92 or slap them from here.</summary>
        public const double TagSlapR = 2.0;
        /// <summary>game.gd:93</summary>
        public const int MaxJunk = 26;
        /// <summary>game.gd:94</summary>
        public const double JunkLife = 10.0;
        /// <summary>game.gd:97</summary>
        public const double HalfX = 8.0;
        /// <summary>game.gd:98 horizontal length of the slope.</summary>
        public const double Len = 30.0;
        /// <summary>game.gd:99 height of the landing.</summary>
        public const double Rise = 9.0;
        /// <summary>game.gd:100 foot of the driveway.</summary>
        public const double ZBot = 15.0;
        /// <summary>game.gd:101 the lip.</summary>
        public const double ZTop = -15.0;
        /// <summary>game.gd:102</summary>
        public const double LandBack = -21.0;
        /// <summary>game.gd:103</summary>
        public const double StreetZ = 21.0;
        /// <summary>game.gd:104</summary>
        public const double PenZ = 15.6;
        /// <summary>game.gd:105</summary>
        public const double DriveHalf = 3.6;
        /// <summary>game.gd:106</summary>
        public const double FenceX = 3.75;
        /// <summary>game.gd:113 IT x slots for 1 and 2 ITs.</summary>
        public static readonly double[][] ItSlots = { new[] { 0.0 }, new[] { -3.5, 3.5 } };
        /// <summary>game.gd:114</summary>
        public const double ItZ = -16.6;
        /// <summary>game.gd:121 BIN_COLS.size() (the colours are engine side).</summary>
        public const int BinCols = 3;
        /// <summary>game.gd:120 BALL_COLS.size().</summary>
        public const int BallCols = 4;

        // ------------------------------------------------------------------ card 88 (A)

        /// <summary>game.gd:171-172 ang: the slope angle.</summary>
        public static double Ang() => throw new NotImplementedException();

        /// <summary>game.gd:175-180 surface_y: the ground height at world z.</summary>
        public static double SurfaceY(double z)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:183-184 slope_pos</summary>
        public static Vector3 SlopePos(double x, double z) => throw new NotImplementedException();

        /// <summary>game.gd:188-190 downhill: straight down the slope (unit).</summary>
        public static Vector3 Downhill()
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:194-195 lz: world z -&gt; slope-frame z.</summary>
        public static double Lz(double z) => throw new NotImplementedException();

        /// <summary>game.gd:355-356 bench_spot: across the street.</summary>
        public static Vector3 BenchSpot() => throw new NotImplementedException();

        /// <summary>game.gd:384-385 _street_spot: 21 spots across the street.</summary>
        public static Vector3 StreetSpot(int i) => throw new NotImplementedException();

        /// <summary>game.gd:396-397 rate_for: the cooldown multiplier for climbers per IT.</summary>
        public static double RateFor(double perIt) => throw new NotImplementedException();

        /// <summary>game.gd:401-408 roll_dir: flat, toward the street, at most SPREAD_DEG off straight down.</summary>
        public static Vector3 RollDir(Vector3 from, Vector3 target)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:467-472 round_spawn: ITs on the landing slots, everyone else across the street.</summary>
        public static Vector3 RoundSpawn(DaRoster r, int pid, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:325-333 pname_of / _nm: the body's name (even ""), else the roster name, else "someone".</summary>
        public static string NameOf(DaRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:342-343 _present_its: the ITs with a body.</summary>
        public static List<int> PresentIts(DaRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:346-351 _climbers: players (body order) not IT and in the round.</summary>
        public static List<DaBody> Climbers(DaRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:389-392 _rate: faster junk with more climbers per IT.</summary>
        public static double Rate(DaRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:653-666 _shove_target: the nearest climber in reach (not in their grace, not knocked,
        /// roughly in front unless very close); null = none.</summary>
        public static DaBody? ShoveTarget(DaState s, DaRoster r, DaBody p, Vector3 a)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:683-718 _roll (+ _junk_data's colour draw, :721-750): a new piece of junk in front of the
        /// IT (p, or <paramref name="from"/> without one) rolling toward target: a "spawn" call (eid from
        /// <paramref name="spawnEid"/>), its spin, the MAX_JUNK cap (oldest "despawn"), the IT's pose, the sound.
        /// Draws: speed randf_range(0.9, 1.1), the colour randi() (bin, ball), the grill's spin (3 randf_range).</summary>
        public static DaJunk Roll(DaState s, int pid, DaBody? p, string kind, Vector3 target, Vector3 from, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 89 (B)

        /// <summary>game.gd:502-506 _setup_its: fresh input state for every IT.</summary>
        public static void SetupIts(DaState s, DaRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:463-464 timeout_winners: the ITs still here win on the clock.</summary>
        public static List<int> TimeoutWinners(DaRoster r) => throw new NotImplementedException();

        /// <summary>game.gd:484-485 on_player_fell: back to a spot (randi() % 7).</summary>
        public static void OnPlayerFell(DaState s, DaRoster r, DaBody p, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>game.gd:569-586 _it_inputs: remember each IT's fresh input (null = none this tick: keep the last),
        /// collect its button presses, keep its slap from firing (slap_cd at least 0.2). The rewritten input (no grab,
        /// slap or use) is the engine's.</summary>
        public static void ItInputs(DaState s, DaRoster r, Func<int, (int B, Vector3? A)?> freshInput)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:589-599 end_round: count the side that won (the IT if winners[0] is an IT), then the round
        /// machine's end_round ("end"; Phase "post"). Nothing unless playing.</summary>
        public static void EndRound(DaState s, DaRoster r, List<int> winners)
        {
            throw new NotImplementedException();
        }

        /// <summary>round_mode.gd:282-287 crowd_ids: everyone in the round who isn't IT.</summary>
        public static List<int> CrowdIds(DaRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:603-611 round_tick: every IT, the junk, every climber (stop once the round ended).
        /// <paramref name="buttonsOf"/> = a climber's input "b"; <paramref name="aimPoint"/> = _aim_point(p, a).</summary>
        public static void RoundTick(DaState s, DaRoster r, double dt, Func<int, int> buttonsOf, Func<DaBody, Vector3, Vector3> aimPoint,
            GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:614-650 _tick_it: keep the IT on the landing (fallen: respawn), cooldowns, then its presses:
        /// use = next junk, slap = shove a climber in reach (else roll the picked junk), grab = the fridge.</summary>
        public static void TickIt(DaState s, DaRoster r, int pid, double dt, Func<DaBody, Vector3, Vector3> aimPoint, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:669-680 _shove: the climber is bowled back down (9 m/s, SHOVE_KO).</summary>
        public static void Shove(DaState s, DaRoster r, int pid, DaBody p, DaBody c, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:753-809 _tick_junk: junk off the map despawns; caught junk credits the catcher; fast junk
        /// bowls over each climber it touches once (a fridge measures across its long axis); 3+ in one throw is a
        /// STRIKE.</summary>
        public static void TickJunk(DaState s, DaRoster r, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:812-824 _bowl: knocked flat ("knock"), flung back down (Vel), a random tumble (AngVel: 3
        /// randf_range), the slide and the grace, an "oof" with a random pitch (randf_range) and an "impact".</summary>
        public static void Bowl(DaState s, DaBody c, Vector3 dir, double push, double ko, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:827-868 _tick_climber: button edges, the grace, the slide (a downhill push, a speed cap, a
        /// stop at its end), the steep-slope brake, and tagging the IT (bump, or slap from TAG_SLAP_R) which ends the
        /// round for the crowd.</summary>
        public static void TickClimber(DaState s, DaRoster r, DaBody c, double dt, int b)
        {
            throw new NotImplementedException();
        }
    }
}
