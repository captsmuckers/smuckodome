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
            return t == 0 ? -1.0 : 1.0;
        }

        /// <summary>game.gd:145-150 pname_of: the roster name, else the body's pname (even ""), else "someone".</summary>
        public static string PNameOf(HkRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out string name))
                return name;
            if (r.Bodies.Has(pid))
                return r.Bodies[pid].PName;   // (even "": this mode does not skip it)
            return "someone";
        }

        /// <summary>game.gd:301-318 spawn_data's team pick, then team_spawn_data's team_of. A human
        /// (<paramref name="isPeer"/> = Net.is_peer(pid)) with no team: the planned team, else the side with fewer
        /// humans (tie: the side with more filler bots). Returns the team.</summary>
        public static int SpawnTeam(HkRoster r, int pid, bool isPeer)
        {
            if (!r.Teams.Has(pid) && !r.MyBots.Contains(pid) && isPeer && r.TeamPlan.Has(pid))
            {
                r.Teams[pid] = r.TeamPlan[pid];   // the server's human-only plan: humans first
            }
            else if (!r.Teams.Has(pid) && !r.MyBots.Contains(pid) && isPeer)
            {
                // A joining human goes to the side with fewer HUMANS (tie: the side with more filler bots).
                var humans = new long[] { 0, 0 };
                var bots = new long[] { 0, 0 };
                foreach (var kv in r.Teams)
                {
                    if (!r.Bodies.Has(kv.Key))
                        continue;
                    if (r.MyBots.Contains(kv.Key))
                        bots[kv.Value] += 1;
                    else
                        humans[kv.Value] += 1;
                }
                int t = humans[0] < humans[1] ? 0 : (humans[1] < humans[0] ? 1 : (bots[0] >= bots[1] ? 0 : 1));
                r.Teams[pid] = t;
            }
            return r.TeamOf(pid);   // team_spawn_data's team_of can still assign one
        }

        /// <summary>game.gd:330-331 bench_spot: the grass behind the side fence.</summary>
        public static Vector3 BenchSpot()
        {
            return new Vector3(-6.0f, 1.0f, (float)(HZ + 2.5));
        }

        /// <summary>game.gd:336-337 home_dir: toward the garage you attack.</summary>
        public static Vector3 HomeDir(int team, Vector3 from)
        {
            return new Vector3((float)(-Side(team) * HX), 0, 0) - from;
        }

        /// <summary>game.gd:344-351 round_spawn: rows of 3 on your own half, by your place among your sorted teammates.</summary>
        public static Vector3 RoundSpawn(HkRoster r, int pid)
        {
            int t = r.TeamOf(pid);
            var mates = r.TeamIds(t);
            GdSort.Custom(mates, (a, b) => a < b);
            int k = Math.Max(mates.IndexOf(pid), 0);   // find -1 -> 0
            int row = k / 3;
            int col = k % 3;
            return new Vector3((float)(Side(t) * (3.2 + row * 2.6)), 1.0f,
                (float)((col - 1) * 3.0 + (row % 2 == 1 ? 0.8 : 0.0)));
        }

        /// <summary>game.gd:407-408 _bin_home</summary>
        public static Vector3 BinHome(int t)
        {
            return new Vector3((float)(Side(t) * (HX - BinX)), 0.0f, 0.0f);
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
            HkBody? best = null;
            double bestA = GdMath.DegToRad(AssistPassDeg);
            foreach (var q in r.TeamPlayers(r.TeamOf(p.Pid)))
            {
                if (q == p)
                    continue;
                Vector3 to = q.Pos - p.Pos;
                to.Y = 0.0f;
                if (to.LengthGd() < 3.0 || to.LengthGd() > 16.0)
                    continue;
                float a = dir.AngleTo(to.Normalized());
                if (a < bestA)
                {
                    bestA = a;
                    best = q;
                }
            }
            return best;
        }

        /// <summary>game.gd:563-576 _goal_assist: a shot that would just miss the enemy garage wide is pulled inside the post.</summary>
        public static Vector3 GoalAssist(int t, Vector3 from, Vector3 dir)
        {
            double gx = -Side(t) * HX;
            if (dir.X * (gx - from.X) <= 0.01)
                return dir;   // not shooting toward their end
            if (Math.Abs(gx - from.X) > AssistRange)
                return dir;   // a long shot gets no help
            double k = (gx - from.X) / dir.X;
            double z = from.Z + dir.Z * k;
            double post = GW * 0.5 - CanR - 0.15;
            if (Math.Abs(z) <= post || Math.Abs(z) > GW * 0.5 + AssistGoal)
                return dir;
            Vector3 tgt = new Vector3((float)gx, from.Y, (float)GdMath.Clamp(z, -post, post));
            Vector3 nd = tgt - from;
            return new Vector3(nd.X, 0, nd.Z).Normalized();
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
            if (!s.HasCar)
                return;
            s.CarT -= dt;
            switch (s.CarState)
            {
                case "park_n":
                case "park_s":
                    if (s.CarT <= CarWarn)
                    {
                        s.CarState = "warn";
                        s.CarDir = s.CarZ > 0.0 ? -1.0 : 1.0;
                        s.Calls.Add(new HkCall("say", Text: s.CarDir < 0.0 ? "BEEP BEEP!" : "HONK!", Big: true));
                    }
                    break;
                case "warn":
                    if (s.CarT <= 0.0)
                    {
                        s.CarState = "go";
                        s.Crossings += 1;
                    }
                    break;
                case "go":
                    {
                        double z = s.CarZ + s.CarDir * CarV * dt;   // double, like GDScript's `var z: float`
                        s.CarZ = (float)z;
                        CarHits(s, r);
                        if (Math.Abs(z) >= CarPark && GdMath.Sign(z) == s.CarDir)
                        {
                            s.CarZ = (float)(s.CarDir * CarPark);
                            s.CarState = s.CarDir < 0.0 ? "park_s" : "park_n";
                            s.CarT = g.RandfRange(CarEvery.X, CarEvery.Y);
                        }
                        break;
                    }
            }
        }

        /// <summary>game.gd:715-733 _car_hits: anyone in the car's box gets flung (Vel), knocked 1.4 s, once per 1.5 s.</summary>
        public static void CarHits(HkState s, HkRoster r)
        {
            Vector3 cp = new Vector3(0, 0, s.CarZ);   // the car sits at (0, 0, CarZ)
            foreach (var p in r.Players())
            {
                Vector3 d = p.Pos - cp;
                if (Math.Abs(d.X) > CarBody.X * 0.5 + 0.45 || Math.Abs(d.Z) > CarBody.Z * 0.5 + 0.45 || d.Y > 2.0)
                    continue;
                int pid = p.Pid;
                if (s.Clock < s.CarHitCd.Get(pid, -1.0))
                    continue;
                s.CarHitCd[pid] = s.Clock + 1.5;
                double sx = Math.Abs(d.X) > 0.05 ? GdMath.Sign(d.X) : (pid % 2 == 0 ? 1.0 : -1.0);
                p.Vel = new Vector3((float)(sx * 7.0), 5.0f, (float)(s.CarDir * 6.0));
                s.Calls.Add(new HkCall("knock", pid, X: 1.4));
                s.CarHits[pid] = s.CarHits.Get(pid, 0) + 1;
                s.Calls.Add(new HkCall("say", Text: s.CarDir < 0.0
                    ? GdFormat.F("Gary backed into %s", PNameOf(r, pid))
                    : GdFormat.F("Gary ran over %s", PNameOf(r, pid))));
            }
        }

        /// <summary>game.gd:736-742 hud(): the goal line moves under ROUND, the base line says it counts rounds.
        /// <paramref name="lines"/> = super.hud().lines (changed in place).</summary>
        public static void HudLines(List<string> lines, long[] teamWins)
        {
            if (lines.Count >= 3)
            {
                lines[1] = lines[2];   // GOALS (from round_lines) right under ROUND
                lines[2] = GdFormat.F("Rounds: RED %d  BLUE %d", teamWins[0], teamWins[1]);
            }
        }

        /// <summary>game.gd:745-750 round_lines: "RED 1  -  2 BLUE" (+ "NEXT GOAL WINS" in overtime).</summary>
        public static List<string> RoundLines(HkState s)
        {
            var o = new List<string> { GdFormat.F("RED %d  -  %d BLUE", s.Goals[0], s.Goals[1]) };
            if (s.Ot)
                o.Add("NEXT GOAL WINS");
            return o;
        }

        /// <summary>game.gd:820-868 bot_input: chasers get behind the can and shoot, a keeper with 3+ a side, the rest
        /// wait up the field in lanes; everyone dodges Gary. No body or no can: {"b": 1} (Held = Jump).</summary>
        public static InputFrame BotInput(HkState s, HkRoster r, int pid, double t, bool hasPuck)
        {
            if (!r.Bodies.Has(pid) || !hasPuck)
                return new InputFrame { Held = Buttons.Jump, Aim = GdVec.Forward };
            HkBody p = r.Bodies[pid];
            int tm = r.TeamOf(pid);
            Vector3 pos = p.Pos;
            Vector3 pp = s.Puck.Pos;
            Vector3 goal = new Vector3((float)(-Side(tm) * HX), 0, (float)(Math.Sin(t * 0.7 + pid) * 1.4));
            Vector3 own = new Vector3((float)(Side(tm) * HX), 0, 0);
            // Roles by distance to the can: the closest 1 (2 on big teams) chase it; the team member nearest
            // their own garage keeps goal (3+ a side); everyone else waits up the field for a pass.
            var mates = r.TeamPlayers(tm);
            int closer = 0;
            float myD = pos.DistanceTo(pp);
            int deeper = 0;
            foreach (var q in mates)
            {
                if (q == p)
                    continue;
                if (q.Pos.DistanceTo(pp) < myD)
                    closer += 1;
                if (q.Pos.DistanceTo(own) < pos.DistanceTo(own))
                    deeper += 1;
            }
            int chasers = mates.Count <= 3 ? 1 : 2;
            Vector3 tgt;
            Vector3 aimDir = new Vector3(goal.X - pp.X, 0, goal.Z - pp.Z).Normalized();
            int b = 0;
            if (closer < chasers)
            {
                // Get round behind the can (goal side away), then shoot.
                tgt = pp - aimDir * 0.8f;
                Vector3 toCan = new Vector3(pp.X - pos.X, 0, pp.Z - pos.Z);
                if (toCan.LengthGd() < ShotR - 0.2)
                {
                    tgt = pp;
                    if (GdMath.FMod(t + pid * 0.37, 0.5) < 0.04)
                        b |= 4;
                }
                else if (toCan.LengthGd() > 4.0)
                {
                    b |= 16;
                }
            }
            else if (deeper == 0 && mates.Count >= 3)
            {
                tgt = own + new Vector3((float)(-Side(tm) * 2.2), 0, (float)GdMath.Clamp(pp.Z * 0.4, -1.8, 1.8));
            }
            else
            {
                double lane = (double)(pid % 3 - 1) * 4.0;
                tgt = new Vector3((float)GdMath.Clamp(pp.X - Side(tm) * 4.0, -HX + 3.0, HX - 3.0), 0, (float)lane);
            }
            // Dodge Gary.
            if (s.CarState == "go" && s.HasCar && Math.Abs(pos.X) < LaneW && Math.Abs(pos.Z - s.CarZ) < 6.0)
            {
                tgt = new Vector3((float)(GdMath.Sign(pos.X + 0.01) * (LaneW + 1.5)), 0, pos.Z);
            }
            Vector3 to = new Vector3(tgt.X - pos.X, 0, tgt.Z - pos.Z);
            Vector2 m = to.LengthGd() > 0.25 ? new Vector2(to.X, to.Z).LimitLength(1.0) : Vector2.Zero;
            return new InputFrame { Move = m, Aim = aimDir, Held = (Buttons)b };
        }
    }
}
