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
        public static double Ang() => Math.Atan2(Rise, Len);

        /// <summary>game.gd:175-180 surface_y: the ground height at world z.</summary>
        public static double SurfaceY(double z)
        {
            if (z <= ZTop)
                return Rise;
            if (z >= ZBot)
                return 0.0;
            return Rise * (ZBot - z) / Len;
        }

        /// <summary>game.gd:183-184 slope_pos</summary>
        public static Vector3 SlopePos(double x, double z) => new Vector3((float)x, (float)SurfaceY(z), (float)z);

        /// <summary>game.gd:188-190 downhill: straight down the slope (unit).</summary>
        public static Vector3 Downhill()
        {
            double a = Ang();
            return new Vector3(0f, (float)-Math.Sin(a), (float)Math.Cos(a));
        }

        /// <summary>game.gd:194-195 lz: world z -&gt; slope-frame z.</summary>
        public static double Lz(double z) => z / Math.Cos(Ang());

        /// <summary>game.gd:355-356 bench_spot: across the street.</summary>
        public static Vector3 BenchSpot() => new Vector3(-7.5f, 1.0f, 20.0f);

        /// <summary>game.gd:384-385 _street_spot: 21 spots across the street.</summary>
        public static Vector3 StreetSpot(int i) => new Vector3((float)(-6.0 + (i % 7) * 2.0), 1.0f, (float)(17.2 + (double)(i / 7 % 3) * 1.3));

        /// <summary>game.gd:396-397 rate_for: the cooldown multiplier for climbers per IT.</summary>
        public static double RateFor(double perIt) => GdMath.Clamp(2.6 / Math.Max(perIt, 0.5), 0.7, 1.3);

        /// <summary>game.gd:401-408 roll_dir: flat, toward the street, at most SPREAD_DEG off straight down.</summary>
        public static Vector3 RollDir(Vector3 from, Vector3 target)
        {
            var d = new Vector3(target.X - from.X, 0f, target.Z - from.Z);
            if (d.LengthGd() < 0.3 || d.Z <= 0.05)
                return GdVec.Back;
            d = d.Normalized();
            double lim = GdMath.DegToRad(SpreadDeg);
            double a = GdMath.Clamp(Math.Atan2(d.X, d.Z), -lim, lim);
            return new Vector3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
        }

        /// <summary>game.gd:467-472 round_spawn: ITs on the landing slots, everyone else across the street.</summary>
        public static Vector3 RoundSpawn(DaRoster r, int pid, int i)
        {
            int k = r.Its.IndexOf(pid);
            if (k >= 0)
            {
                var slots = ItSlots[Math.Min(r.Its.Count, 2) - 1];
                return new Vector3((float)slots[Math.Min(k, slots.Length - 1)], (float)(Rise + 1.0), (float)ItZ);
            }
            return StreetSpot(i);
        }

        /// <summary>game.gd:325-333 pname_of / _nm: the body's name (even ""), else the roster name, else "someone".</summary>
        public static string NameOf(DaRoster r, int pid)
        {
            if (r.Bodies.TryGetValue(pid, out var p))
                return p.PName;
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            return "someone";
        }

        /// <summary>game.gd:342-343 _present_its: the ITs with a body.</summary>
        public static List<int> PresentIts(DaRoster r)
        {
            var o = new List<int>();
            foreach (int pid in r.Its)
                if (r.Bodies.Has(pid))
                    o.Add(pid);
            return o;
        }

        /// <summary>game.gd:346-351 _climbers: players (body order) not IT and in the round.</summary>
        public static List<DaBody> Climbers(DaRoster r)
        {
            var o = new List<DaBody>();
            foreach (var kv in r.Bodies)
                if (!r.Its.Contains(kv.Key) && !r.Benched.Contains(kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:389-392 _rate: faster junk with more climbers per IT.</summary>
        public static double Rate(DaRoster r)
        {
            int its = Math.Max(PresentIts(r).Count, 1);
            double per = (double)Climbers(r).Count / its;
            return RateFor(per);
        }

        /// <summary>game.gd:653-666 _shove_target: the nearest climber in reach (not in their grace, not knocked,
        /// roughly in front unless very close); null = none.</summary>
        public static DaBody? ShoveTarget(DaState s, DaRoster r, DaBody p, Vector3 a)
        {
            var af = new Vector3(a.X, 0f, a.Z);
            af = af.LengthGd() > 0.1 ? af.Normalized() : GdVec.Back;
            DaBody? best = null;
            double bd = ShoveR;
            foreach (var c in Climbers(r))
            {
                Vector3 d = c.Pos - p.Pos;
                var fl = new Vector3(d.X, 0f, d.Z);
                if (s.Imm.Get(c.Pid, 0.0) > 0.0)
                    continue;
                if (fl.LengthGd() < bd && Math.Abs(d.Y) < 1.6 && c.Knocked <= 0.0 && (fl.LengthGd() < 1.2 || af.Dot(fl.Normalized()) > -0.2))
                {
                    bd = fl.LengthGd();
                    best = c;
                }
            }
            return best;
        }

        /// <summary>game.gd:683-718 _roll (+ _junk_data's colour draw, :721-750): a new piece of junk in front of the
        /// IT (p, or <paramref name="from"/> without one) rolling toward target: a "spawn" call (eid from
        /// <paramref name="spawnEid"/>), its spin, the MAX_JUNK cap (oldest "despawn"), the IT's pose, the sound.
        /// Draws: speed randf_range(0.9, 1.1), the colour randi() (bin, ball), the grill's spin (3 randf_range).</summary>
        public static DaJunk Roll(DaState s, int pid, DaBody? p, string kind, Vector3 target, Vector3 from, GodotGlobalRandom g, Func<int> spawnEid)
        {
            Vector3 bas = p != null ? p.Pos : from;
            Vector3 dir = RollDir(bas, target);
            var j = Junk[kind];
            double rr = j.R;
            Vector3 pos = new Vector3(bas.X, 0f, bas.Z) + dir * 1.3f;
            pos.Y = (float)(SurfaceY(pos.Z) + 0.6);
            if (kind == "fridge")
                pos += dir * 0.4f + GdVec.Up * 0.1f;
            Vector3 vel = dir * (float)j.Speed * (float)g.RandfRange(0.9, 1.1);
            int colour = -1;
            if (kind == "bin")
                colour = (int)(g.Randi() % BinCols);
            else if (kind == "ball")
                colour = (int)(g.Randi() % BallCols);
            int eid = spawnEid();
            s.Log.Add(new DaCall("spawn", eid, pos, vel));
            var o = new DaJunk { Eid = eid, Kind = kind, By = pid, Pos = pos, Vel = vel, Colour = colour };
            s.Things[eid] = o;
            Vector3 c = GdVec.Up.Cross(vel);
            float div = (float)Math.Max(rr, 0.3);
            Vector3 spin = new Vector3(c.X / div, c.Y / div, c.Z / div);
            switch (kind)
            {
                case "grill":
                {
                    float x = (float)g.RandfRange(-4, 4);
                    float y = (float)g.RandfRange(-3, 3);
                    float z = (float)g.RandfRange(-4, 4);
                    spin = new Vector3(x, y, z);
                    break;
                }
                case "ball": spin *= 0.5f; break;
                case "fridge": spin *= 0.8f; break;
            }
            o.Spin = spin;
            s.Junk.Add(eid);
            while (s.Junk.Count > MaxJunk)
            {
                int old = s.Junk[0];
                s.Junk.RemoveAt(0);
                s.Log.Add(new DaCall("despawn", old));
                s.Things.Remove(old);
            }
            s.TotRolls += 1;
            if (p != null)
            {
                p.SlapAnim = 0.25;
                p.Facing = dir;
            }
            s.Log.Add(new DaCall("sound", Text: kind == "fridge" ? "boom" : "grab", X: kind == "fridge" ? 0.6 : 1.0));
            return o;
        }

        // ------------------------------------------------------------------ card 89 (B)

        /// <summary>game.gd:502-506 _setup_its: fresh input state for every IT.</summary>
        public static void SetupIts(DaState s, DaRoster r)
        {
            s.St.Clear();
            foreach (int pid in r.Its)
                s.St[pid] = new DaIt();
        }

        /// <summary>game.gd:463-464 timeout_winners: the ITs still here win on the clock.</summary>
        public static List<int> TimeoutWinners(DaRoster r) => PresentIts(r);

        /// <summary>game.gd:484-485 on_player_fell: back to a spot (randi() % 7).</summary>
        public static void OnPlayerFell(DaState s, DaRoster r, DaBody p, GodotGlobalRandom g) => s.Log.Add(new DaCall("respawn", p.Pid, RoundSpawn(r, p.Pid, (int)(g.Randi() % 7))));

        /// <summary>game.gd:569-586 _it_inputs: remember each IT's fresh input (null = none this tick: keep the last),
        /// collect its button presses, keep its slap from firing (slap_cd at least 0.2). The rewritten input (no grab,
        /// slap or use) is the engine's.</summary>
        public static void ItInputs(DaState s, DaRoster r, Func<int, (int B, Vector3? A)?> freshInput)
        {
            foreach (var kv in s.St)
            {
                if (!r.Bodies.TryGetValue(kv.Key, out var p))
                    continue;
                var st = kv.Value;
                var inp = freshInput(kv.Key);
                if (inp != null)
                {
                    st.RawB = inp.Value.B;
                    st.RawA = inp.Value.A;
                }
                int b = st.RawB;
                st.Pressed = st.Pressed | (b & ~st.Prev);
                st.Prev = b;
                p.SlapCd = Math.Max(p.SlapCd, 0.2);
            }
        }

        /// <summary>game.gd:589-599 end_round: count the side that won (the IT if winners[0] is an IT), then the round
        /// machine's end_round ("end"; Phase "post"). Nothing unless playing.</summary>
        public static void EndRound(DaState s, DaRoster r, List<int> winners)
        {
            if (s.Phase != "play")
                return;
            bool itWon = winners.Count > 0 && r.Its.Contains(winners[0]);
            s.SideWins[itWon ? 1 : 0] += 1;
            s.Log.Add(new DaCall("end", W: winners));
            s.Phase = "post";
        }

        /// <summary>round_mode.gd:282-287 crowd_ids: everyone in the round who isn't IT.</summary>
        public static List<int> CrowdIds(DaRoster r)
        {
            var o = new List<int>();
            foreach (int pid in r.Everyone)
                if (!r.Benched.Contains(pid) && !r.Its.Contains(pid))
                    o.Add(pid);
            return o;
        }

        /// <summary>game.gd:603-611 round_tick: every IT, the junk, every climber (stop once the round ended).
        /// <paramref name="buttonsOf"/> = a climber's input "b"; <paramref name="aimPoint"/> = _aim_point(p, a).</summary>
        public static void RoundTick(DaState s, DaRoster r, double dt, Func<int, int> buttonsOf, Func<DaBody, Vector3, Vector3> aimPoint,
            GodotGlobalRandom g, Func<int> spawnEid)
        {
            foreach (int pid in s.St.Keys())
                TickIt(s, r, pid, dt, aimPoint, g, spawnEid);
            TickJunk(s, r, g);
            foreach (var c in Climbers(r))
            {
                TickClimber(s, r, c, dt, buttonsOf(c.Pid));
                if (s.Phase != "play")
                    return;
            }
        }

        /// <summary>game.gd:614-650 _tick_it: keep the IT on the landing (fallen: respawn), cooldowns, then its presses:
        /// use = next junk, slap = shove a climber in reach (else roll the picked junk), grab = the fridge.</summary>
        public static void TickIt(DaState s, DaRoster r, int pid, double dt, Func<DaBody, Vector3, Vector3> aimPoint, GodotGlobalRandom g, Func<int> spawnEid)
        {
            var st = s.St[pid];
            if (!r.Bodies.TryGetValue(pid, out var p))
                return;
            if (p.Pos.Z > ZTop - 0.4 || p.Pos.Y < Rise - 0.5)
            {
                if (p.Pos.Y < Rise - 1.5)
                    s.Log.Add(new DaCall("respawn", pid, RoundSpawn(r, pid, 0)));
                else
                {
                    p.Pos.Z = (float)Math.Min(p.Pos.Z, ZTop - 0.4);
                    p.Vel.Z = Math.Min(p.Vel.Z, 0f);
                }
            }
            int pressed = st.Pressed;
            st.Pressed = 0;
            foreach (string k in st.Cd.Keys())
                st.Cd[k] = Math.Max(0.0, st.Cd[k] - dt);
            st.Shove = Math.Max(0.0, st.Shove - dt);
            Vector3 a = st.RawA ?? p.Aim;
            if ((pressed & 8) != 0)
            {
                st.Sel = (st.Sel + 1) % Menu.Length;
                s.Log.Add(new DaCall("sound", Text: "grab", X: 1.5));
            }
            if ((pressed & 4) != 0)
            {
                var victim = ShoveTarget(s, r, p, a);
                if (victim != null && st.Shove <= 0.0)
                {
                    Shove(s, r, pid, p, victim, g);
                    st.Shove = ShoveCd * Rate(r);
                }
                else
                {
                    string kind = Menu[st.Sel];
                    if (st.Cd.Get(kind, 0.0) <= 0.0)
                    {
                        st.Cd[kind] = Junk[kind].Cd * Rate(r);
                        Roll(s, pid, p, kind, aimPoint(p, a), Vector3.Zero, g, spawnEid);
                    }
                }
            }
            if ((pressed & 2) != 0 && st.Cd.Get("fridge", 0.0) <= 0.0)
            {
                st.Cd["fridge"] = Junk["fridge"].Cd * Rate(r);
                Roll(s, pid, p, "fridge", aimPoint(p, a), Vector3.Zero, g, spawnEid);
                s.Log.Add(new DaCall("say", Text: GdFormat.F("%s drops the FRIDGE!", NameOf(r, pid)), Big: false));
            }
        }

        /// <summary>game.gd:669-680 _shove: the climber is bowled back down (9 m/s, SHOVE_KO).</summary>
        public static void Shove(DaState s, DaRoster r, int pid, DaBody p, DaBody c, GodotGlobalRandom g)
        {
            Vector3 fl = c.Pos - p.Pos;
            fl.Y = 0f;
            fl = fl.LengthGd() > 0.05 ? fl.Normalized() : GdVec.Back;
            Bowl(s, c, (fl * 0.5f + GdVec.Back).Normalized(), 9.0, ShoveKo, g);
            p.SlapAnim = 0.25;
            p.Facing = fl;
            s.Shoves[pid] = s.Shoves.Get(pid, 0) + 1;
            s.Log.Add(new DaCall("sound", Text: "slap", X: 0.9));
            s.Log.Add(new DaCall("say", Text: GdFormat.F("%s SHOVED %s back down!", NameOf(r, pid), NameOf(r, c.Pid)), Big: false));
        }

        /// <summary>game.gd:753-809 _tick_junk: junk off the map despawns; caught junk credits the catcher; fast junk
        /// bowls over each climber it touches once (a fridge measures across its long axis); 3+ in one throw is a
        /// STRIKE.</summary>
        public static void TickJunk(DaState s, DaRoster r, GodotGlobalRandom g)
        {
            var keep = new List<int>();
            var cl = Climbers(r);
            foreach (int id in s.Junk)
            {
                if (!s.Things.TryGetValue(id, out var o) || o.Dead)
                    continue;
                Vector3 pos = o.Pos;
                if (pos.Z > StreetZ + 2.0 || pos.Y < -4.0)
                {
                    s.Log.Add(new DaCall("despawn", id));
                    s.Things.Remove(id);
                    continue;
                }
                keep.Add(id);
                if (o.Grabbers > 0)
                {
                    if (!o.Caught)
                    {
                        o.Caught = true;
                        foreach (var c in cl)
                            if (c.GrabJunk == id)
                                s.Catches[c.Pid] = s.Catches.Get(c.Pid, 0) + 1;
                    }
                    continue;
                }
                if (o.Caught || o.Vel.LengthGd() < HitSpeed)
                    continue;
                var j = Junk[o.Kind];
                var hits = o.Hits;
                int nBefore = hits.Count;
                foreach (var c in cl)
                {
                    int pid = c.Pid;
                    if (hits.Has(pid) || c.InVehicle || c.Pos.Z > ZBot + 0.5)
                        continue;
                    if (s.Imm.Get(pid, 0.0) > 0.0)
                        continue;
                    Vector3 d = c.Pos - pos;
                    d.Y = (float)Math.Max(0.0, Math.Abs(d.Y) - 0.45);
                    if (o.Kind == "fridge")
                    {
                        Vector3 ax = o.AxisX.Normalized();
                        d -= ax * (float)GdMath.Clamp(d.Dot(ax), -0.95, 0.95);
                    }
                    if (d.LengthGd() > j.R + 0.4)
                        continue;
                    hits[pid] = true;
                    var fl = new Vector3(o.Vel.X, 0f, o.Vel.Z);
                    fl = fl.LengthGd() > 0.1 ? fl.Normalized() : GdVec.Back;
                    Bowl(s, c, (fl * 0.4f + GdVec.Back).Normalized(), j.Push, j.Ko, g);
                    if (o.By != 0)
                        s.Bowled[o.By] = s.Bowled.Get(o.By, 0) + 1;
                    s.GotBowled[pid] = s.GotBowled.Get(pid, 0) + 1;
                    if (o.Kind == "fridge")
                        s.Fridged[pid] = s.Fridged.Get(pid, 0) + 1;
                    s.TotHits += 1;
                }
                if (hits.Count >= 3 && nBefore < 3 && o.By != 0)
                {
                    s.Strikes[o.By] = s.Strikes.Get(o.By, 0) + 1;
                    s.Log.Add(new DaCall("say", Text: GdFormat.F("STRIKE! %s bowled over %d climbers with one %s", NameOf(r, o.By), hits.Count,
                        j.Label.ToLowerInvariant()), Big: true));
                }
            }
            s.Junk = keep;
        }

        /// <summary>game.gd:812-824 _bowl: knocked flat ("knock"), flung back down (Vel), a random tumble (AngVel: 3
        /// randf_range), the slide and the grace, an "oof" with a random pitch (randf_range) and an "impact".</summary>
        public static void Bowl(DaState s, DaBody c, Vector3 dir, double push, double ko, GodotGlobalRandom g)
        {
            int pid = c.Pid;
            s.Log.Add(new DaCall("knock", pid, X: ko));
            c.Vel = dir * (float)push + GdVec.Up * 3.0f;
            float x = (float)g.RandfRange(4, 8);
            float y = (float)g.RandfRange(-3, 3);
            float z = (float)g.RandfRange(-3, 3);
            c.AngVel = new Vector3(x, y, z);
            s.Slide[pid] = Math.Min(ko, 1.3);
            s.Imm[pid] = ko + Immune;
            s.Log.Add(new DaCall("sound", Text: "oof", X: g.RandfRange(0.9, 1.15)));
            s.Log.Add(new DaCall("sound", Text: "impact", X: 0.8));
        }

        /// <summary>game.gd:827-868 _tick_climber: button edges, the grace, the slide (a downhill push, a speed cap, a
        /// stop at its end), the steep-slope brake, and tagging the IT (bump, or slap from TAG_SLAP_R) which ends the
        /// round for the crowd.</summary>
        public static void TickClimber(DaState s, DaRoster r, DaBody c, double dt, int b)
        {
            int pid = c.Pid;
            int pressed = b & ~s.PrevB.Get(pid, 0);
            s.PrevB[pid] = b;
            s.Imm[pid] = Math.Max(0.0, s.Imm.Get(pid, 0.0) - dt);
            double sl = s.Slide.Get(pid, 0.0);
            if (sl > 0.0)
            {
                s.Slide[pid] = sl - dt;
                Vector3 v = c.Vel;
                if (c.Pos.Z < ZBot && c.Pos.Z > ZTop - 0.5 && v.LengthGd() < SlideMax)
                    s.Log.Add(new DaCall("force", pid, Downhill() * (float)SlideF * (float)c.Mass));
                if (v.LengthGd() > SlideMax)
                    c.Vel = v * 0.9f;
                if (s.Slide[pid] <= 0.0)
                    c.Vel = v * 0.25f;
            }
            if (c.Knocked > 0.0 || c.InVehicle)
                return;
            if (c.Pos.Z < ZBot && c.Pos.Z > ZTop)
            {
                double lim = (b & 16) != 0 ? UpSprint : UpWalk;
                double upV = -c.Vel.Z;
                if (upV > lim)
                    s.Log.Add(new DaCall("force", pid, new Vector3(0f, 0f, (float)((upV - lim) * 14.0 * c.Mass))));
            }
            foreach (int ip in r.Its)
            {
                if (!r.Bodies.TryGetValue(ip, out var it))
                    continue;
                Vector3 d = it.Pos - c.Pos;
                double fl = new Vector2(d.X, d.Z).LengthGd();
                if (Math.Abs(d.Y) > 1.6)
                    continue;
                if (fl < TagR || ((pressed & 4) != 0 && fl < TagSlapR))
                {
                    s.Tags[pid] = s.Tags.Get(pid, 0) + 1;
                    s.Log.Add(new DaCall("sound", Text: "slap", X: 1.0));
                    s.Log.Add(new DaCall("sound", Text: "jingle", X: 1.0));
                    s.Log.Add(new DaCall("knock", ip, X: 1.0));
                    s.Log.Add(new DaCall("imp", ip, (new Vector3(d.X, 0f, d.Z).Normalized() * 3.0f + GdVec.Up * 2.0f) * (float)it.Mass));
                    s.Log.Add(new DaCall("say", Text: GdFormat.F("TAG! %s got %s at the top!", NameOf(r, pid), NameOf(r, ip)), Big: true));
                    EndRound(s, r, CrowdIds(r));
                    return;
                }
            }
        }
    }
}
