using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.Elevator
{
    /// <summary>
    /// scripts/modes/elevator.gd, the pure layer (PHASE4 cards P4-ELV-01..03). One instance per round, holding the mode's
    /// vars under their GDScript names. The engine side (ElevatorMode, PC cards ELV-04..10) owns the entities: it copies
    /// the rider and dummy bodies into <see cref="Players"/> / <see cref="Dummy"/> before a tick, runs the tick, then
    /// applies <see cref="Log"/> in order and poses the platform entities from <see cref="PlatformXf"/>,
    /// <see cref="TileXf"/>, <see cref="DotXf"/>... Global randf/randi draws come from <see cref="Rand"/> (same order).
    /// Part A (ELV-01): geometry, spawn spots, gates and the draws (_pick_tile, _next_event).
    /// </summary>
    public sealed partial class ElevatorRules
    {
        // ------------------------------------------------------------------ consts (elevator.gd:15-58)
        /// <summary>elevator.gd:15-18</summary>
        public static readonly string[] Events =
        {
            "BEES", "PIANO", "TILT", "EARTHQUAKE", "MARIACHI BAND", "GREASED FLOOR", "NO RAILINGS",
            "BOWLING BALL RAIN", "OVERWEIGHT", "FRIDGE DELIVERY", "WIND",
            "LOW BEAM", "TRAP DOOR", "BOUNCY FLOOR", "BEACH BALLS", "LARGE UNCLE", "THE FLOOR IS LAVA",
            "TELEPORTER MALFUNCTION", "SEESAW",
        };
        /// <summary>elevator.gd:19 degrees of tilt per metre of off-centre weight (one 60 kg player) on the 4x4 floor</summary>
        public const double TiltPerM = 12.0;
        /// <summary>elevator.gd:20</summary>
        public const double TiltMax = 26.0;
        /// <summary>elevator.gd:21 weight + event tilt together</summary>
        public const double TiltAll = 28.0;
        /// <summary>elevator.gd:22 the green ring: lean below this is safe</summary>
        public const double SafeDeg = 8.0;
        /// <summary>elevator.gd:23 downhill push on riders, x gravity along the slope</summary>
        public const double Slide = 2.5; // TUNE: Jolt value
        /// <summary>elevator.gd:24</summary>
        public static readonly Vector3 Balcony = new Vector3(0f, 3.2f, -8.8f);
        /// <summary>elevator.gd:25</summary>
        public const double BalconyW = 12.0;
        /// <summary>elevator.gd:26</summary>
        public const int FloorsDefault = 10;
        /// <summary>elevator.gd:27</summary>
        public const double Tile = 1.3;
        /// <summary>elevator.gd:28 warning before a cracked tile drops</summary>
        public const double CrackTime = 1.8;
        /// <summary>elevator.gd:29</summary>
        public const double StartDelay = 3.0;
        /// <summary>elevator.gd:30 the first floor: the safety demo</summary>
        public const double DemoTime = 9.0;
        /// <summary>elevator.gd:31</summary>
        public const double FreefallTime = 3.2;
        /// <summary>elevator.gd:32</summary>
        public const double SettleTime = 2.5;
        /// <summary>elevator.gd:33 counterweight: its spin carries the descent speed to clients</summary>
        public static readonly Vector3 CwPos = new Vector3(-8.6f, 0f, -13.2f);
        /// <summary>elevator.gd:34</summary>
        public static readonly Rgba TileCol = new Rgba(0.45f, 0.45f, 0.5f);
        /// <summary>elevator.gd:35</summary>
        public static readonly Rgba CrackCol = new Rgba(0.72f, 0.36f, 0.22f);
        /// <summary>elevator.gd:36</summary>
        public static readonly Rgba LavaCol = new Rgba(1.0f, 0.3f, 0.05f);
        /// <summary>elevator.gd:37 hung under the balcony, facing the riders:</summary>
        public static readonly Vector3 GaugePos = new Vector3(-3.3f, 1.75f, -7.0f);
        /// <summary>elevator.gd:38 the lean gauge (left) and the floor dial (right)</summary>
        public static readonly Vector3 DialPos = new Vector3(3.3f, 1.75f, -7.0f);
        /// <summary>elevator.gd:39</summary>
        public const double GaugeR = 1.05;
        /// <summary>elevator.gd:40</summary>
        public static readonly double[] DoomX = { -3.0, 0.0, 3.0 };
        /// <summary>elevator.gd:41</summary>
        public static readonly string[] DoomNames = { "DROP STUFF", "SHAKE IT", "CHAOS" };
        /// <summary>elevator.gd:42-45</summary>
        public static readonly string[][] DoomPools =
        {
            new[] { "PIANO", "FRIDGE DELIVERY", "BOWLING BALL RAIN", "BEACH BALLS", "LARGE UNCLE" },
            new[] { "EARTHQUAKE", "TILT", "SEESAW", "BOUNCY FLOOR", "WIND" },
            new[] { "BEES", "MARIACHI BAND", "GREASED FLOOR", "TELEPORTER MALFUNCTION", "LOW BEAM", "THE FLOOR IS LAVA", "TRAP DOOR", "OVERWEIGHT" },
        };
        /// <summary>elevator.gd:46 each DOOM button recharges this long</summary>
        public const double DoomCd = 12.0;
        /// <summary>elevator.gd:47 and no DOOM button works for this long after any press (review 3.2 S2)</summary>
        public const double DoomSharedCd = 8.0;
        /// <summary>elevator.gd:48 a DOOM press waits while this many hijinks are still running</summary>
        public const int MaxActive = 3;
        /// <summary>elevator.gd:49 sudden death at G: this long, then the rider nearest the middle wins</summary>
        public const double OtMax = 20.0;
        /// <summary>elevator.gd:50 sudden death: a tile cracks this often</summary>
        public const double OtCrack = 0.7;
        /// <summary>elevator.gd:51 riders keep this share of a slap's push (a full slap launched people off a 5 m floor)</summary>
        public const double SlapKeep = 0.6; // TUNE: Jolt value
        /// <summary>elevator.gd:52 a fall within this long of a slap or shove counts for the slapper (Bouncer)</summary>
        public const double KoCredit = 4.0;
        /// <summary>elevator.gd:53</summary>
        public const int ComebackHits = 2;
        /// <summary>elevator.gd:54</summary>
        public const double LavaWarn = 1.5;
        /// <summary>elevator.gd:55</summary>
        public const double LavaOn = 3.0;
        /// <summary>elevator.gd:56</summary>
        public const double TrapWarn = 1.2;
        /// <summary>elevator.gd:57</summary>
        public const double TrapOpen = 2.5;
        /// <summary>elevator.gd:58</summary>
        public const double BeamTime = 3.4;

        // ------------------------------------------------------------------ vars (elevator.gd:60-160)
        public int Grid = 4;
        public double Half = 2.6;
        /// <summary>the ride (pre-match FLOORS row: 6 / 10 / 14; clients learn it from the HUD)</summary>
        public int Floors = FloorsDefault;
        public int FloorN = FloorsDefault;
        public double FloorT = StartDelay;
        public ElvXf PlatformXf = ElvXf.Identity();
        /// <summary>0 intact, 1 cracked, 2 gone, 3 trap door, 4 lava</summary>
        public List<int> TileState = new List<int>();
        public List<double> TileCrackT = new List<double>();
        /// <summary>The pose each tile entity was last given (tiles[i].global_transform; null = gone).</summary>
        public List<ElvXf?> TileXf = new List<ElvXf?>();
        /// <summary>[size, local pos] of the 4 rails.</summary>
        public List<(Vector3 Size, Vector3 Pos)> RailDef = new List<(Vector3, Vector3)>();
        public double[] RailDrop = { 0.0, 0.0, 0.0, 0.0 };
        public int RailGone = -1;
        public Vector3 Tilt;
        public Vector3 TiltTarget;
        public double TiltT;
        public double GreaseT;
        public double NorailT;
        public double WindT;
        public Vector3 WindDir;
        public GdDict<int, bool> Alive = new GdDict<int, bool>();
        public int StartedWith;
        public bool Begun;
        public double T;
        public string EventName = "";
        public Vector3 WeightTilt;
        public double OverweightT;
        public double PieT;
        public int CracksDue;
        public double CrackAt = -1.0;
        public List<string> Bag = new List<string>();
        /// <summary>&gt;0 while falling, then settle</summary>
        public double FreefallT = -1.0;
        public bool Landed;
        public double SettleT = -1.0;
        /// <summary>descent speed (visual)</summary>
        public double Speed = 4.0;
        public int FirstOff;
        /// <summary>peer -> seconds spent counter-balancing the crowd</summary>
        public GdDict<int, double> BalanceS = new GdDict<int, double>();
        /// <summary>peer -> tiles that fell out from under them</summary>
        public GdDict<int, long> TileDrops = new GdDict<int, long>();
        public double CamDist = 7.5;
        /// <summary>mode.gd title (elevator.gd _init:195)</summary>
        public string Title = "ELEVATOR OF DOOM";
        // safety demo
        public bool Demo = true;
        public int DemoStep;
        /// <summary>the safety-demo dummy (a prop; null when there is none)</summary>
        public ElvBody? Dummy;
        // new hijinks
        public double SeesawT;
        public Vector3 SeesawAxis = GdVec.Right;
        public double BounceT;
        public double BounceNext;
        /// <summary>the low beam entity exists</summary>
        public bool Beam;
        public double BeamT = -1.0;
        public int BeamAxis;
        public double BeamDir = 1.0;
        public ElvXf BeamXf = ElvXf.Identity();
        public double TrapT = -1.0;
        public List<int> TrapTiles = new List<int>();
        public double LavaT = -1.0;
        public List<int> LavaTiles = new List<int>();
        public GdDict<int, double> LavaCd = new GdDict<int, double>();
        public List<ElvBody> Uncles = new List<ElvBody>();
        // hecklers
        public double[] DoomCdLeft = { 0.0, 0.0, 0.0 };
        /// <summary>peer -> buttons pressed</summary>
        public GdDict<int, long> DoomPresses = new GdDict<int, long>();
        /// <summary>peer -> pie hits on riders since falling off</summary>
        public GdDict<int, long> ComebackHitsOf = new GdDict<int, long>();
        /// <summary>peer -> true (once per round)</summary>
        public GdDict<int, bool> CameBack = new GdDict<int, bool>();
        /// <summary>the shared DOOM cooldown</summary>
        public double DoomShared;
        /// <summary>end times of the hijinks still running (MAX_ACTIVE)</summary>
        public List<double> EvUntil = new List<double>();
        // free-for-all
        /// <summary>the last rider on (0 = none yet)</summary>
        public int Winner;
        /// <summary>sudden death at G</summary>
        public bool Overtime;
        public double OtT;
        public double OtCrackLeft;
        /// <summary>peer -> true: rode from the start (only they can pie their way back on)</summary>
        public GdDict<int, bool> Starters = new GdDict<int, bool>();
        /// <summary>peer -> when they fell (the results order; a same-moment wipe)</summary>
        public GdDict<int, double> FellT = new GdDict<int, double>();
        /// <summary>victim -> [attacker, time] (slaps and shoves)</summary>
        public GdDict<int, (int By, double At)> LastHit = new GdDict<int, (int, double)>();
        /// <summary>peer -> riders they knocked off (Bouncer)</summary>
        public GdDict<int, double> KnockedOff = new GdDict<int, double>();
        public string EndWhy = "";
        public bool LabNoevents;
        public int LabEvents;
        public string LabRecent = "";
        public int LabFloor;
        public GdDict<int, Vector3> LastPos = new GdDict<int, Vector3>();
        public double OtD;
        /// <summary>peer -> the floor they fell at</summary>
        public GdDict<int, int> FellFloor = new GdDict<int, int>();

        // ------------------------------------------------------------------ engine facing
        /// <summary>players_by_peer: every player body, in join order.</summary>
        public GdDict<int, ElvBody> Players = new GdDict<int, ElvBody>();
        /// <summary>Net.players names (pname_of looks there first).</summary>
        public GdDict<int, string> NetNames = new GdDict<int, string>();
        /// <summary>The global generator (randf/randi/shuffle).</summary>
        public GodotGlobalRandom Rand;
        /// <summary>The engine calls of the last ticks, in order. The engine drains it.</summary>
        public List<ElvCall> Log = new List<ElvCall>();
        /// <summary>_event's 19 hijink bodies (elevator.gd:1015-1144), run by the engine right where Godot runs them
        /// (they draw from the same global generator).</summary>
        public Action<string>? EventBody;

        public ElevatorRules(GodotGlobalRandom rand)
        {
            Rand = rand;
        }

        // ------------------------------------------------------------------ part A: geometry

        /// <summary>elevator.gd:161-168 Floor size for a crew: 4x4 tiles up to 4 riders, 5x5 for 5-6, 6x6 for 7-9,
        /// 7x7 for 10-16.</summary>
        public static int GridFor(int n)
        {
            if (n <= 4)
                return 4;
            if (n <= 6)
                return 5;
            if (n <= 9)
                return 6;
            return 7;
        }

        /// <summary>elevator.gd:183-188 Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id)
        /// on the server. Loose rows (the settings boundary).</summary>
        public static List<GdDict<string, object?>> SettingsRows() => new List<GdDict<string, object?>>
        {
            new GdDict<string, object?>
            {
                ["id"] = "floors", ["label"] = "FLOORS", ["default"] = (long)FloorsDefault, ["applies"] = "level",
                ["choices"] = new List<object?> { new List<object?> { 6L, "6 FLOORS" }, new List<object?> { 10L, "10 FLOORS" }, new List<object?> { 14L, "14 FLOORS" } },
                ["help"] = "How far the elevator falls. Each floor is a little faster than the last.",
            },
            new GdDict<string, object?> { ["use"] = "bots" },
        };

        /// <summary>elevator.gd:203-214</summary>
        public void SetGrid(int g)
        {
            Grid = g;
            Half = g * Tile * 0.5;
            CamDist = 10.0 + (g - 4) * 1.4;
            double r = Half - 0.05;
            RailDef = new List<(Vector3, Vector3)>
            {
                (new Vector3((float)(2 * r), 1.0f, 0.15f), new Vector3(0f, 0.65f, (float)-r)),
                (new Vector3((float)(2 * r), 1.0f, 0.15f), new Vector3(0f, 0.65f, (float)r)),
                (new Vector3(0.15f, 1.0f, (float)(2 * r)), new Vector3((float)-r, 0.65f, 0f)),
                (new Vector3(0.15f, 1.0f, (float)(2 * r)), new Vector3((float)r, 0.65f, 0f)),
            };
        }

        /// <summary>elevator.gd:355-388 _build_platform, the state half: every tile intact at its spot (the engine
        /// spawns the frame, tiles, rails and dot).</summary>
        public void BuildPlatform()
        {
            TileState = new List<int>();
            TileCrackT = new List<double>();
            TileXf = new List<ElvXf?>();
            for (int i = 0; i < Grid * Grid; i++)
            {
                TileState.Add(0);
                TileCrackT.Add(0.0);
                TileXf.Add(PlatformXf * ElvXf.Identity(TileLocal(i)));
            }
        }

        /// <summary>elevator.gd:216-219</summary>
        public int MinTiles() => Math.Max(5, (int)(Grid * Grid * 0.35));

        /// <summary>elevator.gd:221-243 Tile centres for spawning, nearest the middle first, opposite pairs next to
        /// each other (balanced).</summary>
        public List<Vector3> SpawnSpots()
        {
            var rings = new GdDict<double, List<Vector3>>();
            for (int i = 0; i < Grid * Grid; i++)
            {
                Vector3 c = TileLocal(i);
                double d = GdMath.Snapped(new Vector2(c.X, c.Z).LengthGd(), 0.01);
                if (!rings.Has(d))
                    rings[d] = new List<Vector3>();
                rings[d].Add(c);
            }
            var keys = rings.Keys();
            GdSort.Natural(keys);
            var output = new List<Vector3>();
            foreach (double d in keys)
            {
                var ring = rings[d];
                GdSort.Custom(ring, (a, b) => Math.Atan2(a.Z, a.X) < Math.Atan2(b.Z, b.X));
                int n = ring.Count;
                int h = n / 2;
                for (int j = 0; j < h; j++)
                {
                    output.Add(ring[j]);
                    output.Add(ring[j + h]);
                }
                if (n % 2 == 1)
                    output.Add(ring[n - 1]);
            }
            return output;
        }

        /// <summary>elevator.gd:245-248</summary>
        public Vector3 SpawnPoint(int pid, int idx)
        {
            var spots = SpawnSpots();
            Vector3 v = spots[idx % spots.Count];
            return new Vector3(v.X, 1.3f, v.Z);
        }

        /// <summary>elevator.gd:350-353</summary>
        public static Vector3 CapPos(int i, bool down) => Balcony + new Vector3((float)DoomX[i], (float)(0.6 - (down ? 0.14 : 0.0)), -1.1f);

        /// <summary>elevator.gd:402-405</summary>
        public Vector3 TileLocal(int i)
        {
            double o = (Grid - 1) * 0.5;
            return new Vector3((float)((i % Grid - o) * Tile), 0f, (float)((i / Grid - o) * Tile));
        }

        /// <summary>elevator.gd:407-414</summary>
        public int TileAt(Vector3 pos)
        {
            Vector3 lp = PlatformXf.AffineInverse() * pos;
            int gx = (int)Math.Floor(lp.X / Tile + Grid * 0.5);
            int gz = (int)Math.Floor(lp.Z / Tile + Grid * 0.5);
            if (gx < 0 || gx >= Grid || gz < 0 || gz >= Grid)
                return -1;
            return gz * Grid + gx;
        }

        /// <summary>elevator.gd:416-418</summary>
        public bool OnPlatform(Vector3 pos, double top = 1.8) =>
            Math.Abs(pos.X) < Half + 0.2 && Math.Abs(pos.Z) < Half + 0.2 && pos.Y > -0.5 && pos.Y < top;

        /// <summary>elevator.gd:589-592</summary>
        public float MidD(int pid)
        {
            Vector3 v = LastPos.Get(pid, Vector3.One * 99.0f);
            return new Vector2(v.X, v.Z).LengthGd();
        }

        /// <summary>elevator.gd:648-650 How many things go wrong on floor k (1..9): one, two from floor 5, three on
        /// the last floors for big crews.</summary>
        public static int EventsFor(int k, int riders) => 1 + (k >= 5 ? 1 : 0) + (k >= 7 && riders >= 7 ? 1 : 0);

        /// <summary>elevator.gd:1615-1620 Seconds from the first floor to the end of the round, by the floor
        /// schedule.</summary>
        public double ScheduleS()
        {
            double s = (Demo ? DemoTime : StartDelay) + FreefallTime + SettleTime;
            for (int k = 1; k < Floors; k++)
                s += FloorTime(k);
            return s;
        }

        /// <summary>elevator.gd:1622-1623</summary>
        public static double FloorTime(int k) => 9.0 - 0.4 * k;

        // ------------------------------------------------------------------ part A: gates

        /// <summary>elevator.gd:1166-1171</summary>
        public int ActiveEvents()
        {
            int n = 0;
            foreach (double u in EvUntil)
                if (u > T)
                    n++;
            return n;
        }

        /// <summary>elevator.gd:1174-1175</summary>
        public bool DoomReady() => Begun && FloorN < Floors && FloorN > 0 && FreefallT < 0.0 && !Landed;

        /// <summary>elevator.gd:1178-1179</summary>
        public bool DoomFree(int i) =>
            DoomCdLeft[i] <= 0.0 && DoomShared <= 0.0 && DoomReady() && !Alive.IsEmpty && ActiveEvents() < MaxActive && Winner == 0;

        /// <summary>elevator.gd:1228-1231 Can this heckler still pie their way back on? (started as a rider, not back
        /// yet, floor 3 or higher)</summary>
        public bool ComebackOpen(int pid) =>
            Starters.Has(pid) && !CameBack.Has(pid) && FloorN >= 3 && FreefallT <= 0.0 && !Landed && Winner == 0;

        // ------------------------------------------------------------------ part A: draws

        /// <summary>elevator.gd:460-466 the riders still on (alive, body present), in alive order.</summary>
        public List<ElvBody> Riders()
        {
            var output = new List<ElvBody>();
            foreach (var kv in Alive)
                if (Players.TryGetValue(kv.Key, out var p))
                    output.Add(p);
            return output;
        }

        /// <summary>elevator.gd:832-837</summary>
        public int IntactTiles()
        {
            int n = 0;
            foreach (int s in TileState)
                if (s == 0 || s >= 3)
                    n++;
            return n;
        }

        /// <summary>elevator.gd:841-864 Which tile cracks next: usually one somebody is standing on (move!),
        /// otherwise the outer ring first.</summary>
        public int PickTile()
        {
            if (IntactTiles() <= (Overtime ? 1 : MinTiles()))
                return -1;
            var under = new List<int>();
            foreach (var p in Riders())
            {
                int t = TileAt(p.Pos);
                if (t >= 0 && TileState[t] == 0)
                    under.Add(t);
            }
            if (under.Count > 0 && Rand.Randf() < 0.6)
                return under[(int)(Rand.Randi() % (uint)under.Count)];
            var outer = new List<int>();
            var inner = new List<int>();
            for (int i = 0; i < TileState.Count; i++)
            {
                if (TileState[i] != 0)
                    continue;
                int gx = i % Grid;
                int gz = i / Grid;
                if (gx == 0 || gz == 0 || gx == Grid - 1 || gz == Grid - 1)
                    outer.Add(i);
                else
                    inner.Add(i);
            }
            var pool = outer.Count > 0 ? outer : inner;
            return pool.Count > 0 ? pool[(int)(Rand.Randi() % (uint)pool.Count)] : -1;
        }

        /// <summary>elevator.gd:979-989 the hijink bag: every event once, shuffled, no repeat of the last one.</summary>
        public string NextEvent()
        {
            if (Bag.Count == 0)
            {
                Bag = new List<string>(Events);
                Rand.Shuffle(Bag);
            }
            string e = Bag[Bag.Count - 1];
            Bag.RemoveAt(Bag.Count - 1);
            if (e == EventName && Bag.Count > 0)
            {
                Bag.Insert(0, e);
                e = Bag[Bag.Count - 1];
                Bag.RemoveAt(Bag.Count - 1);
            }
            return e;
        }
    }
}
