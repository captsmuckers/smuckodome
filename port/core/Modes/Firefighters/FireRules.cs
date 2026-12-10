using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.Firefighters
{
    /// <summary>
    /// scripts/modes/firefighters.gd (FIRE WARS), the pure parts (cards 98 and 99): the street's geometry, the fire
    /// (growth, damage, soot, spreading), molotov splats, ground fires, torching people, the neighbour's molotovs,
    /// callouts, the winner and the HUD bars.
    /// Engine side (phase 4, on ModeBase): build_static / houses / fence, server_start (rooms, hoses; the fire arrays
    /// start at 0 with SpreadT = SPREAD_T), molotov and puddle entities from the calls, the windows' visuals (fire /
    /// soot on the room entities), tools (_tools_tick: ammo, the crate's button, throws with ThrowVel / HandPos),
    /// hoses (_hoses_tick, _spray: raycasts and shape queries, though its fire damage is SPRAY_RATE per second within
    /// SPRAY_R of a slot), cats, _smash_bottle, settings(), prompts, sounds, results_text, bots, labs.
    /// </summary>
    public static class FireRules
    {
        /// <summary>firefighters.gd:21</summary>
        public const double RoundTime = 90.0;
        /// <summary>firefighters.gd:22</summary>
        public const double HpMax = 100.0;
        /// <summary>firefighters.gd:23 % per second for a just-lit room...</summary>
        public const double DrainMin = 0.25;
        /// <summary>firefighters.gd:24 ...up to this when it's fully ablaze.</summary>
        public const double DrainMax = 0.6;
        /// <summary>firefighters.gd:25 house fronts at z = -10 (RED) and +10 (BLUE).</summary>
        public const double FrontZ0 = 10.0;
        /// <summary>firefighters.gd:26</summary>
        public const double Depth = 8.0;
        /// <summary>firefighters.gd:27</summary>
        public const double Width = 14.0;
        /// <summary>firefighters.gd:28</summary>
        public const double WallH = 6.6;
        /// <summary>firefighters.gd:30</summary>
        public static readonly double[] RoomX = { -4.5, 0.0, 4.5 };
        /// <summary>firefighters.gd:31</summary>
        public static readonly double[] RoomY = { 1.7, 4.7 };
        /// <summary>firefighters.gd:32 rooms next to each room (0-2 downstairs, 3-5 upstairs).</summary>
        public static readonly int[][] Neighbors = { new[] { 1, 3 }, new[] { 0, 2, 4 }, new[] { 1, 5 }, new[] { 0, 4 }, new[] { 1, 3, 5 }, new[] { 2, 4 } };
        /// <summary>firefighters.gd:33</summary>
        public static readonly double[] HydrantX = { -8.5, 8.5, 0.0 };
        /// <summary>firefighters.gd:34</summary>
        public const double HydrantZ = 5.6;
        /// <summary>firefighters.gd:35</summary>
        public const double CrateX = 3.0;
        /// <summary>firefighters.gd:36</summary>
        public const double CrateZ = 6.0;
        /// <summary>firefighters.gd:38</summary>
        public const double SprayR = 2.0;
        /// <summary>firefighters.gd:44</summary>
        public const double SprayRate = 0.4;
        /// <summary>firefighters.gd:50</summary>
        public const double ThrowFlat = 9.5;
        /// <summary>firefighters.gd:51</summary>
        public const double ThrowUp = 4.0;
        /// <summary>firefighters.gd:52</summary>
        public const double ThrowAim = 9.0;
        /// <summary>firefighters.gd:53 fire intensity per second.</summary>
        public const double Grow = 0.08;
        /// <summary>firefighters.gd:54</summary>
        public const double SpreadT0 = 8.0;
        /// <summary>mode.gd:71</summary>
        static readonly string[] TeamNames = { "RED", "BLUE" };

        // ------------------------------------------------------------------ card 98 (A)

        /// <summary>firefighters.gd:105-106 _f: RED +1, BLUE -1.</summary>
        public static double F(int t) => t == 0 ? 1.0 : -1.0;

        /// <summary>firefighters.gd:109-110 front_z</summary>
        public static double FrontZ(int t) => -F(t) * FrontZ0;

        /// <summary>firefighters.gd:113-114 slot: room i's window on team t's house.</summary>
        public static Vector3 Slot(int t, int i) => new Vector3((float)RoomX[i % 3], (float)RoomY[i / 3], (float)(FrontZ(t) + F(t) * 0.3));

        /// <summary>firefighters.gd:117-118 crate_pos</summary>
        public static Vector3 CratePos(int t) => new Vector3((float)CrateX, 0.0f, (float)(-F(t) * CrateZ));

        /// <summary>firefighters.gd:127-128 hose_count: hoses for a team of n.</summary>
        public static int HoseCount(int n) => (int)GdMath.ClampI((long)Math.Ceiling(n / 2.0), 1, HydrantX.Length);

        /// <summary>firefighters.gd:131-132 hp_pct</summary>
        public static long HpPct(FfState s, int t) => s.Hp[t] > 0.0 ? (long)Math.Ceiling(s.Hp[t]) : 0;

        /// <summary>firefighters.gd:143-144 home_dir: toward your own house.</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => new Vector3(0f, 0f, (float)(FrontZ(team) - F(team) * Depth * 0.5)) - from;

        /// <summary>firefighters.gd:147-149 spawn_point</summary>
        public static Vector3 SpawnPoint(int team, int idx) => new Vector3((float)(-5.5 + (idx % 3) * 2.0), 1.3f, (float)(-F(team) * (4.0 + (idx / 3) * 1.2)));

        /// <summary>firefighters.gd:335-336 _hose_home</summary>
        public static Vector3 HoseHome(Vector3 h, int t) => h + new Vector3(0f, 1.0f, (float)(F(t) * 1.0));

        /// <summary>firefighters.gd:354-357 throw_vel: flat along the aim, higher (and further) when looking up.</summary>
        public static Vector3 ThrowVel(Vector3 aim)
        {
            var flat = new Vector3(aim.X, 0f, aim.Z);
            flat = flat.LengthGd() > 0.01 ? flat.Normalized() : new Vector3(0f, 0f, -1f);
            return flat * (float)ThrowFlat + GdVec.Up * (float)(ThrowUp + GdMath.Clamp(aim.Y, -1.0, 1.0) * ThrowAim);
        }

        /// <summary>firefighters.gd:360-363 hand_pos</summary>
        public static Vector3 HandPos(Vector3 pos, Vector3 aim)
        {
            var flat = new Vector3(aim.X, 0f, aim.Z);
            flat = flat.LengthGd() > 0.01 ? flat.Normalized() : new Vector3(0f, 0f, -1f);
            return pos + flat * 0.7f + GdVec.Up * 0.5f;
        }

        // ------------------------------------------------------------------ card 99 (B)

        static void Say(FfState s, string text, bool big = false) => s.Log.Add(new FfCall("say", Text: text, Big: big));

        /// <summary>firefighters.gd:425-430 burning: rooms on fire.</summary>
        public static int Burning(FfState s, int t)
        {
            int n = 0;
            foreach (double f in s.Fire[t])
                if (f > 0.0)
                    n += 1;
            return n;
        }

        /// <summary>firefighters.gd:368-376 _ignite</summary>
        public static void Ignite(FfState s, int t, int i, double amount, int by)
        {
            if (s.Fire[t][i] > 0.0)
                s.Fire[t][i] = Math.Min(1.0, s.Fire[t][i] + amount * 0.8);
            else
            {
                s.Fire[t][i] = amount;
                s.SpreadT[t][i] = SpreadT0;
            }
            if (by != 0)
                s.Igniter[t][i] = by;
        }

        /// <summary>firefighters.gd:379-383 _extinguish</summary>
        public static void Extinguish(FfState s, int t, int i, int by)
        {
            s.Fire[t][i] = 0.0;
            if (by != 0)
                s.PutOut[by] = s.PutOut.Get(by, 0) + 1;
        }

        /// <summary>firefighters.gd:386-422 _fires_tick: fires grow and burn the house down, leave soot, credit the
        /// arsonist, spread (upstairs half the time from the ground floor: randf, else randi); half-gone and burned-down
        /// calls.</summary>
        public static void FiresTick(FfState s, FfRoster r, double dt, GodotGlobalRandom g)
        {
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < 6; i++)
                {
                    double f = s.Fire[t][i];
                    if (f > 0.0)
                    {
                        f = Math.Min(1.0, f + Grow * dt);
                        s.Fire[t][i] = f;
                        double dmg = (DrainMin + (DrainMax - DrainMin) * f) * dt;
                        s.Hp[t] = Math.Max(0.0, s.Hp[t] - dmg);
                        int by = s.Igniter[t][i];
                        if (by != 0 && r.Teams.Get(by, -1) != t)
                            s.Arson[by] = s.Arson.Get(by, 0.0) + dmg;
                        s.Soot[t][i] = Math.Min(1.0, s.Soot[t][i] + f * dt * 0.04);
                        if (f >= 0.6)
                        {
                            s.SpreadT[t][i] -= dt * (0.5 + f);
                            if (s.SpreadT[t][i] <= 0.0)
                            {
                                s.SpreadT[t][i] = SpreadT0;
                                int[] ns = Neighbors[i];
                                int n = i < 3 && g.Randf() < 0.5 ? ns[ns.Length - 1] : ns[g.Randi() % (uint)ns.Length];
                                if (s.Fire[t][n] <= 0.0)
                                {
                                    s.Fire[t][n] = 0.2;
                                    s.Igniter[t][n] = s.Igniter[t][i];
                                }
                            }
                        }
                    }
                }
                if (s.Hp[t] < 50.0 && s.Hp[t] > 0.0 && !s.Told.Has(GdFormat.F("half%d", t)))
                {
                    s.Told[GdFormat.F("half%d", t)] = true;
                    Say(s, GdFormat.F("%s HOUSE IS HALF GONE", TeamNames[t]), true);
                }
            }
            if (s.Burned < 0 && (s.Hp[0] <= 0.0 || s.Hp[1] <= 0.0))
            {
                s.Burned = s.Hp[0] <= 0.0 && s.Hp[1] <= 0.0 ? 2 : (s.Hp[0] <= 0.0 ? 0 : 1);
                Say(s, s.Burned == 2 ? "BOTH HOUSES BURNED DOWN" : GdFormat.F("THE %s HOUSE BURNED DOWN", TeamNames[s.Burned]), true);
            }
        }

        /// <summary>firefighters.gd:434-479 on_splat for a molotov at pos thrown by `by` (0 = nobody) that hit
        /// <paramref name="bodyPid"/> (0 = not a player): the nearest window within 2.4 m, else the nearest room of a
        /// house wall it hit, else (low) a puddle of fire; own goals and hits; everyone within 1.6 m is torched.</summary>
        public static void OnSplat(FfState s, FfRoster r, Vector3 pos, int by, int bodyPid, Func<int> spawnEid)
        {
            int myT = r.Teams.Get(by, -1);
            int bt = -1, bi = -1;
            double bd = 2.4;
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < 6; i++)
                {
                    double d = pos.DistanceTo(Slot(t, i));
                    if (d < bd)
                    {
                        bd = d;
                        bt = t;
                        bi = i;
                    }
                }
            }
            if (bt < 0)
            {
                for (int t = 0; t < 2; t++)
                {
                    double zc = FrontZ(t) - F(t) * Depth * 0.5;
                    if (Math.Abs(pos.X) < Width * 0.5 + 0.8 && pos.Y < WallH + 3.0 && Math.Abs(pos.Z - zc) < Depth * 0.5 + 0.8)
                    {
                        bd = 4.5;
                        for (int i = 0; i < 6; i++)
                        {
                            double d = pos.DistanceTo(Slot(t, i));
                            if (d < bd)
                            {
                                bd = d;
                                bt = t;
                                bi = i;
                            }
                        }
                    }
                }
            }
            if (bt >= 0)
            {
                Ignite(s, bt, bi, bd < 2.4 ? 0.35 : 0.2, by);
                if (myT >= 0)
                {
                    if (myT == bt)
                    {
                        s.OwnGoals[by] = s.OwnGoals.Get(by, 0) + 1;
                        Say(s, "OWN GOAL", true);
                    }
                    else
                        s.Hits[myT] += 1;
                }
            }
            else if (pos.Y < 2.0)
            {
                int eid = spawnEid();
                var at = new Vector3(pos.X, 0.08f, pos.Z);
                s.Log.Add(new FfCall("spawn", eid, V: at, Text: ""));
                s.GroundFires[eid] = new FfGroundFire { T = 6.0, By = by, Pos = at };
            }
            foreach (var p in r.Bodies.Values())
                if (p.Pos.DistanceTo(pos) < 1.6 && p.Pid != bodyPid)
                    Torch(s, r, p, pos, by);
            if (bodyPid != 0 && r.Bodies.TryGetValue(bodyPid, out var body))
                Torch(s, r, body, pos, by);
        }

        /// <summary>firefighters.gd:482-492 _torch: knocked flat and flung (once per 1.2 s), credited to the thrower if an
        /// enemy.</summary>
        public static void Torch(FfState s, FfRoster r, FfBody p, Vector3 from, int by)
        {
            if (s.BurnCd.Get(p.Pid, 0.0) > s.T)
                return;
            s.BurnCd[p.Pid] = s.T + 1.2;
            Vector3 away = p.Pos - from;
            away.Y = 0f;
            s.Log.Add(new FfCall("imp", p.Pid, V: (away.Normalized() * 2.5f + GdVec.Up * 3.0f) * (float)p.Mass));
            s.Log.Add(new FfCall("knock", p.Pid, X: 1.3));
            if (by != 0 && by != p.Pid && r.Teams.Get(by, -1) != p.Team)
                s.Torched[by] = s.Torched.Get(by, 0) + 1;
        }

        /// <summary>firefighters.gd:495-511 _ground_fires_tick: puddles burn out (or their entity is gone: despawn) and
        /// torch anyone standing in them.</summary>
        public static void GroundFiresTick(FfState s, FfRoster r, double dt)
        {
            foreach (int id in s.GroundFires.Keys())
            {
                var info = s.GroundFires[id];
                info.T -= dt;
                if (!info.Alive || info.T <= 0.0)
                {
                    s.GroundFires.Remove(id);
                    if (info.Alive)
                        s.Log.Add(new FfCall("despawn", id));
                    continue;
                }
                foreach (var p in r.Bodies.Values())
                {
                    Vector3 d = p.Pos - info.Pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < 1.3 && d.Y < 1.6)
                        Torch(s, r, p, info.Pos, info.By);
                }
            }
        }

        /// <summary>firefighters.gd:538-548 _callouts: the start, one minute, 15 seconds (once each).</summary>
        public static void Callouts(FfState s)
        {
            if (s.T > 0.8 && !s.Told.Has("start"))
            {
                s.Told["start"] = true;
                Say(s, "BURN THEIRS, SAVE YOURS", true);
            }
            if (s.TimeLeft > 0.0 && s.TimeLeft <= 60.0 && !s.Told.Has("60"))
            {
                s.Told["60"] = true;
                Say(s, "ONE MINUTE", true);
            }
            if (s.TimeLeft > 0.0 && s.TimeLeft <= 15.0 && !s.Told.Has("15"))
            {
                s.Told["15"] = true;
                Say(s, "15 SECONDS!", true);
            }
        }

        /// <summary>firefighters.gd:870-895 _neighbor_tick: with one side empty, the neighbour lobs a molotov at the
        /// other house every 7-10 s (after 6 s); draws: the wait, the throw's x, the room (randi), its jitter x, y.</summary>
        public static void NeighborTick(FfState s, FfRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            if (s.T < 6.0)
                return;
            var counts = new[] { 0, 0 };
            foreach (var kv in r.Bodies)
            {
                int t = r.Teams.Get(kv.Key, -1);
                if (t == 0 || t == 1)
                    counts[t] += 1;
            }
            if (counts[0] + counts[1] == 0 || (counts[0] > 0 && counts[1] > 0))
                return;
            int empty = counts[0] == 0 ? 0 : 1;
            int target = 1 - empty;
            s.NeighborTold = true;
            s.NeighborT -= dt;
            if (s.NeighborT > 0.0)
                return;
            s.NeighborT = g.RandfRange(7.0, 10.0);
            var from = new Vector3((float)g.RandfRange(-5, 5), 3.0f, (float)(-F(empty) * 3.0));
            Vector3 slot = Slot(target, (int)(g.Randi() % 6));
            float jx = (float)g.RandfRange(-0.6, 0.6);
            float jy = (float)g.RandfRange(-0.3, 0.3);
            Vector3 to = slot + new Vector3(jx, jy, 0f);
            float tt = 1.3f;
            Vector3 dv = to - from;
            Vector3 v = new Vector3(dv.X / tt, dv.Y / tt, dv.Z / tt) + GdVec.Up * 4.9f * tt;
            s.Log.Add(new FfCall("spawn", spawnEid(), empty, from, v, Text: "Molotov"));
        }

        /// <summary>firefighters.gd:1059-1067 winner: the house still standing (both burned = a draw), else the
        /// healthier one (unrounded; level within 0.001 = a draw, -1).</summary>
        public static int Winner(FfState s)
        {
            if (s.Burned == 2)
                return -1;
            if (s.Burned >= 0)
                return 1 - s.Burned;
            if (Math.Abs(s.Hp[0] - s.Hp[1]) < 0.001)
                return -1;
            return s.Hp[0] > s.Hp[1] ? 0 : 1;
        }

        /// <summary>firefighters.gd:1070-1078 hud's bars: ("RED HOUSE 87%", hp / HP_MAX) per team.</summary>
        public static List<(string Text, double V)> HudBars(FfState s)
        {
            var o = new List<(string Text, double V)>();
            for (int t = 0; t < 2; t++)
                o.Add((GdFormat.F("%s HOUSE %d%%", TeamNames[t], HpPct(s, t)), s.Hp[t] / HpMax));
            return o;
        }
    }
}
