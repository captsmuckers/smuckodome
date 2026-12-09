using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.DrivewayHockey
{
    /// <summary>
    /// games/driveway_hockey/game.gd, the pure parts (cards 80 and 81): spawns and teams, the round tick (shots,
    /// passes, goal assist, stick-handling force, goals, face-offs, the can's resets, Gary's car), the HUD lines,
    /// timeout winners and the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static / _garage, the entities (spawning the can, bins,
    /// oil and car in setup_round: SetupRound returns the oil spot), applying the Calls (respawn, reset_prop,
    /// apply_central_force, knock, announce, end_round), copying HkState.Puck / HkBody.Vel / Facing back to the
    /// bodies, _bins_tick (bin goalie forces; runs between RoundTick's goal checks and the car in Godot, touches only
    /// the bins), _balance / _add_bot / _remove_bot (filler bots: entity spawns), on_player_spawned, on_grab
    /// (_release), server_tick wiring and the countdown can reset, prompt_for, _process (car model), extra_results
    /// (award lines), the labs.
    /// </summary>
    public static class HockeyRules
    {
        /// <summary>game.gd:51</summary>
        public const int WinGoals = 3;
        /// <summary>game.gd:52</summary>
        public const double RoundT = 70.0;
        /// <summary>game.gd:53 tied when the clock runs out: this much "next goal wins".</summary>
        public const double OtT = 20.0;
        /// <summary>game.gd:54 s of celebration before the face-off (the clock stops).</summary>
        public const double GoalPause = 2.0;
        /// <summary>game.gd:55 can within this (flat m) of you: {slap} shoots it...</summary>
        public const double ShotR = 1.9;
        /// <summary>game.gd:56 ...or within this even if it's behind you.</summary>
        public const double ShotBackR = 1.0;
        /// <summary>game.gd:57 m/s of a shot.</summary>
        public const double ShotV = 17.0;
        /// <summary>game.gd:58 m/s up.</summary>
        public const double ShotLift = 0.6;
        /// <summary>game.gd:59</summary>
        public const double ShotCd = 0.35;
        /// <summary>game.gd:60 a shot that would cross the goal line this far outside the post gets pulled in.</summary>
        public const double AssistGoal = 1.4;
        /// <summary>game.gd:61 ...but only from this close to that goal line.</summary>
        public const double AssistRange = 9.0;
        /// <summary>game.gd:62 a shot within this of a teammate goes right to them.</summary>
        public const double AssistPassDeg = 12.0;
        /// <summary>game.gd:63 s everyone stands still after the face-off respawn.</summary>
        public const double FaceoffFreeze = 1.0;
        /// <summary>game.gd:64 filler bots never take the driveway past this.</summary>
        public const int MaxPlayers = 16;
        /// <summary>game.gd:65</summary>
        public const double PassV = 13.0;
        /// <summary>game.gd:66 hold {grab} with the can this close: it sticks in front of you.</summary>
        public const double DribR = 1.6;
        /// <summary>game.gd:67</summary>
        public const double DribK = 45.0;
        /// <summary>game.gd:68</summary>
        public const double DribD = 7.0;
        /// <summary>game.gd:69 bin goalie patrols +-this across the garage mouth.</summary>
        public const double BinZ = 1.7;
        /// <summary>game.gd:70 rad/s of its patrol.</summary>
        public const double BinW = 1.25;
        /// <summary>game.gd:71 in front of the goal line.</summary>
        public const double BinX = 1.3;
        /// <summary>game.gd:72 m/s</summary>
        public const double CarV = 7.0;
        /// <summary>game.gd:73 CAR_EVERY = Vector2(13.0, 18.0): seconds between Gary's trips.</summary>
        public static readonly Vector2 CarEvery = new Vector2(13.0f, 18.0f);
        /// <summary>game.gd:74</summary>
        public const double CarFirst = 14.0;
        /// <summary>game.gd:75</summary>
        public const double CarWarn = 2.5;
        /// <summary>game.gd:76</summary>
        public const double OilR = 1.4;
        /// <summary>game.gd:77 a can nobody is near for this long goes back to the middle.</summary>
        public const double CanIdleT = 7.0;
        /// <summary>game.gd:80 goal lines at x = +-HX.</summary>
        public const double HX = 13.0;
        /// <summary>game.gd:81 side fences at z = +-HZ.</summary>
        public const double HZ = 7.5;
        /// <summary>game.gd:82 garage mouth width.</summary>
        public const double GW = 5.0;
        /// <summary>game.gd:83 garage mouth height.</summary>
        public const double GH = 2.4;
        /// <summary>game.gd:84 garage depth.</summary>
        public const double GD = 2.4;
        /// <summary>game.gd:85 Gary's lane: gap in both side fences at x = 0.</summary>
        public const double LaneW = 3.8;
        /// <summary>game.gd:86 Gary parks at z = +CAR_PARK (his drive) or -CAR_PARK (the street).</summary>
        public const double CarPark = HZ + 6.0;
        /// <summary>game.gd:87</summary>
        public static readonly Vector3 CarBody = new Vector3(1.9f, 0.75f, 4.2f);
        /// <summary>game.gd:88</summary>
        public const double CanR = 0.36;
        /// <summary>game.gd:89</summary>
        public const double CanH = 0.5;
        /// <summary>game.gd:90</summary>
        public const string CanName = "SOUP CAN";
        /// <summary>game.gd:91</summary>
        public static readonly string[] BotNames = { "Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal" };
        /// <summary>game.gd:134 _init round_time.</summary>
        public const double RoundTime = RoundT;

        /// <summary>game.gd:141-142 side: RED (0) defends the west garage (-x), BLUE the east (+x).</summary>
        public static double Side(int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:145-150 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(HkRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:301-318 spawn_data's team pick, then team_spawn_data's team_of. A human
        /// (<paramref name="isPeer"/> = Net.is_peer(pid)) with no team: the planned team, else the side with fewer
        /// humans (tie: the side with more filler bots). Returns the team.</summary>
        public static int SpawnTeam(HkRoster r, int pid, bool isPeer)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:330-331 bench_spot: the grass behind the side fence.</summary>
        public static Vector3 BenchSpot()
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:336-337 home_dir: toward the garage you attack.</summary>
        public static Vector3 HomeDir(int team, Vector3 from)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:344-351 round_spawn: rows of 3 on your own half, by your place among your sorted teammates.</summary>
        public static Vector3 RoundSpawn(HkRoster r, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:407-408 _bin_home</summary>
        public static Vector3 BinHome(int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:354-405 setup_round, the state part: scores, clocks, cooldowns and the can reset; a new can
        /// at (0, CAN_H/2 + 0.1, 0); Gary parked on the side he last went to (spawned at +CAR_PARK if there was no
        /// car). Returns the oil spill centre c (two draws: x then z; the engine puts spills at c and -c).</summary>
        public static Vector3 SetupRound(HkState s, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:442-467 round_tick without _bins_tick: the clock, a pending shot's velocity, the goal pause
        /// (stops the clock: <paramref name="roundLeft"/> += dt) and face-off, the freeze, else every player's tick and
        /// the goal / can checks; then Gary; then "TIED! NEXT GOAL WINS" overtime when the clock is about to run out
        /// level. <paramref name="buttonsOf"/> = game.inputs[pid].b (0 when none).</summary>
        public static void RoundTick(HkState s, HkRoster r, double dt, string phase, ref double roundLeft, Func<int, int> buttonsOf, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:470-473 timeout_winners: the team ahead on goals, else nobody.</summary>
        public static List<int> TimeoutWinners(HkState s, HkRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:476-509 _player_tick: button edges, shot cooldown, out-of-bounds timer (3 s: back to your
        /// half), then a {slap} shot (in reach, roughly facing the can) or {grab} stick-handling (a "force" call on the can).</summary>
        public static void PlayerTick(HkState s, HkRoster r, HkBody p, double dt, int b)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:512-515 _touch: last toucher, idle timer reset (the can's meta is engine side).</summary>
        public static void Touch(HkState s, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:518-541 _shoot: pass to a teammate in the aim, else a (goal-assisted) shot; the velocity is
        /// set now and again at the next tick (ShotV); the shooter faces the shot.</summary>
        public static void Shoot(HkState s, HkRoster r, HkBody p)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:544-560 _pass_target: the teammate 3-16 m away closest in angle to the aim, within
        /// ASSIST_PASS_DEG. Null = none.</summary>
        public static HkBody? PassTarget(HkRoster r, HkBody p, Vector3 dir)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:563-576 _goal_assist: a shot that would just miss the enemy garage wide is pulled inside the post.</summary>
        public static Vector3 GoalAssist(int t, Vector3 from, Vector3 dir)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:579-587 _check_goal: the can inside a garage mouth past the goal line scores for the other team.</summary>
        public static void CheckGoal(HkState s, HkRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:590-612 _goal: the score, the call (scorer / own goal), the round ends at WIN_GOALS or in
        /// overtime, else the celebration pause.</summary>
        public static void Goal(HkState s, HkRoster r, int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:615-627 _faceoff: the can to the middle, everyone (not in a vehicle) back to their half, the freeze.</summary>
        public static void Faceoff(HkState s, HkRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:639-656 _check_can: out of the driveway, or alone and still for CAN_IDLE_T: back to the middle.</summary>
        public static void CheckCan(HkState s, HkRoster r, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:690-712 _car_tick: Gary parks, beeps / honks CAR_WARN s ahead, crosses the lane at CAR_V
        /// (hitting people), parks on the other side and waits randf_range(CAR_EVERY.x, CAR_EVERY.y).</summary>
        public static void CarTick(HkState s, HkRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:715-733 _car_hits: anyone in the car's box gets flung (Vel), knocked 1.4 s, once per 1.5 s.</summary>
        public static void CarHits(HkState s, HkRoster r)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:736-742 hud(): the goal line moves under ROUND, the base line says it counts rounds.
        /// <paramref name="lines"/> = super.hud().lines (changed in place).</summary>
        public static void HudLines(List<string> lines, long[] teamWins)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:745-750 round_lines: "RED 1  -  2 BLUE" (+ "NEXT GOAL WINS" in overtime).</summary>
        public static List<string> RoundLines(HkState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:820-868 bot_input: chasers get behind the can and shoot, a keeper with 3+ a side, the rest
        /// wait up the field in lanes; everyone dodges Gary. No body or no can: {"b": 1} (Held = Jump).</summary>
        public static InputFrame BotInput(HkState s, HkRoster r, int pid, double t, bool hasPuck)
        {
            throw new NotImplementedException();
        }
    }
}
