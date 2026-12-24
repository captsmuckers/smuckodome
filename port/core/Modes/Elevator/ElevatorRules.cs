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
        /// (they draw from the same global generator). Arguments: the event and its `dur`.</summary>
        public Action<string, double>? EventBody;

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

    /// <summary>
    /// Part B (P4-ELV-02): the round state. The winner checks, sudden death, the weight tilt and the platform pose
    /// (_move_platform), the tile timers (_tick_tiles) and the free fall.
    /// </summary>
    public sealed partial class ElevatorRules
    {
        /// <summary>Net.lab (the scripted labs skip the winner check and report themselves).</summary>
        public string Lab = "";
        /// <summary>The poses _move_platform gives the frame (= PlatformXf), the weight dot, the gauge ball, the floor
        /// needle, the 4 rails and the counterweight (whose spin carries the descent speed to clients: elevator.gd:743,
        /// 327-332).</summary>
        public ElvXf DotXf = ElvXf.Identity();
        public Vector3 GaugeBallPos;
        public ElvXf NeedleXf = ElvXf.Identity();
        public ElvXf[] RailXf = { ElvXf.Identity(), ElvXf.Identity(), ElvXf.Identity(), ElvXf.Identity() };
        public ElvXf CwXf = ElvXf.Identity();

        static readonly string[] ScriptedLabs = { "elev_tilt", "elev_tiles", "elev_demo", "elev_heckle", "elev_events" };

        // ------------------------------------------------------------------ the engine calls
        void Call(string kind, string text = "", string text2 = "", int i = 0, Vector3 v = default, double x = 0, bool b = false) =>
            Log.Add(new ElvCall { Kind = kind, Text = text, Text2 = text2, I = i, V = v, X = x, B = b });

        /// <summary>game.announce(text, big)</summary>
        void Announce(string text, bool big = false) => Call("say", text, b: big);

        /// <summary>game.fx(kind, pos, scale)</summary>
        void Fx(string kind, Vector3 pos, double scale = 1.0) => Call("fx", kind, v: pos, x: scale);

        static string Tag(int i) => "tile" + GdFormat.Str(i);

        /// <summary>mode.gd:283-287 pname_of: the roster name, else the body's name, else "someone".</summary>
        public string PNameOf(int pid)
        {
            if (NetNames.TryGetValue(pid, out var n))
                return n;
            if (Players.TryGetValue(pid, out var b) && b.PName != "")
                return b.PName;
            return "someone";
        }

        // ------------------------------------------------------------------ free-for-all: the last one on wins

        /// <summary>elevator.gd:569-587 The round ends the moment one rider is left (2+ started), or when everyone is
        /// gone (the last to fall wins).</summary>
        public void CheckWinner()
        {
            if (Winner != 0 || !Begun || Array.IndexOf(ScriptedLabs, Lab) >= 0)
                return;
            var rs = Alive.Keys();
            if (StartedWith >= 2 && rs.Count == 1)
                Win(rs[0], "last");
            else if (rs.Count == 0 && StartedWith >= 2)
            {
                // a same-moment wipe: the one who fell last, then the one who was nearest the middle
                int best = 0;
                foreach (var kv in FellT)
                {
                    int pid = kv.Key;
                    if (!Players.Has(pid))
                        continue;
                    if (best == 0 || FellT[pid] > FellT[best] + 0.01 || (Math.Abs(FellT[pid] - FellT[best]) <= 0.01 && MidD(pid) < MidD(best)))
                        best = pid;
                }
                if (best != 0)
                    Win(best, "wipe");
            }
            else if (StartedWith == 1 && Landed && SettleT <= 0.0 && rs.Count == 1)
                Win(rs[0], "solo");
        }

        /// <summary>elevator.gd:594-602</summary>
        public void Win(int pid, string why)
        {
            Winner = pid;
            EndWhy = why;
            Overtime = false;
            Announce(GdFormat.F("%s WINS", PNameOf(pid)), true);
        }

        /// <summary>elevator.gd:604-609 Still 2+ on board at G: the floor keeps falling apart until one is left.</summary>
        public void StartOvertime()
        {
            Overtime = true;
            OtT = OtMax;
            OtCrackLeft = 0.6;
            NorailT = OtMax + 1.0;
            Announce("SUDDEN DEATH", true);
        }

        /// <summary>elevator.gd:612-630</summary>
        public void TickOvertime(double dt)
        {
            OtT -= dt;
            NorailT = Math.Max(NorailT, 1.0);
            OtCrackLeft -= dt;
            if (OtCrackLeft <= 0.0)
            {
                OtCrackLeft = OtCrack * 4.0 / Grid; // (faster on the bigger floors)
                Crack(PickTile());
            }
            if (OtT <= 0.0)
            {
                // time: the rider nearest the middle of the platform
                int best = 0;
                var inv = PlatformXf.AffineInverse();
                foreach (var p in Riders())
                {
                    Vector3 lp = inv * p.Pos;
                    double d = new Vector2(lp.X, lp.Z).LengthGd();
                    if (best == 0 || d < OtD)
                    {
                        best = p.Pid;
                        OtD = d;
                    }
                }
                if (best != 0)
                    Win(best, "closest");
            }
        }

        // ------------------------------------------------------------------ the platform

        /// <summary>The rigid bodies that weigh on the floor, in entity order (players, the dummy, the uncles).</summary>
        List<ElvBody> Weights()
        {
            var output = new List<ElvBody>();
            foreach (var kv in Players)
                output.Add(kv.Value);
            if (Dummy != null)
                output.Add(Dummy);
            output.AddRange(Uncles);
            return output;
        }

        /// <summary>True in the game (the owner's safety rule, 2026-12-23: nothing trembles): the platform doesn't rattle, a
        /// cracked tile sags and leans once, a hot one rises and a trap door drops a hand's breadth and stay so. False: the
        /// GDScript's rattle, which the golden tests compare.</summary>
        public bool Still;

        /// <summary>elevator.gd:692-758 Platform motion: rattle that grows as it speeds up, event tilts, and the tilt
        /// toward the weight. Sets PlatformXf and the dot/gauge/needle/rails/counterweight poses, logs the riders'
        /// downhill forces and counts the balance award.</summary>
        public void MovePlatform(double dt)
        {
            TiltT -= dt;
            if (SeesawT > 0.0)
            {
                SeesawT -= dt;
                TiltTarget = SeesawAxis * (float)GdMath.DegToRad(13.0) * (float)(Math.Sin(T * 2.4) > 0.0 ? 1.0 : -1.0);
                TiltT = 0.1;
            }
            if (TiltT <= 0.0 || SettleT > 0.0)
                TiltTarget = Vector3.Zero;
            OverweightT = Math.Max(0.0, OverweightT - dt);
            Vector3 moment = Vector3.Zero;
            foreach (var n in Weights())
            {
                if (n.Freeze)
                    continue;
                Vector3 pos = n.Pos;
                if (Math.Abs(pos.X) > Half + 0.1 || Math.Abs(pos.Z) > Half + 0.1 || pos.Y < -0.5 || pos.Y > 3.0)
                    continue;
                if (n.IsPlayer && n.Eliminated)
                    continue;
                moment += new Vector3(pos.X, 0f, pos.Z) * (float)(n.Mass / 60.0);
            }
            // A bigger floor has longer levers: scale so one rider at the edge leans it the same on every size.
            // grease already makes you slide on any slope, so the platform leans less while it lasts
            double gain = TiltPerM * (2.6 / Half) * (OverweightT > 0.0 || Overtime ? 2.0 : 1.0) * (GreaseT > 0.0 ? 0.5 : 1.0) / 3.0;
            if (SettleT > 0.0)
                gain = 0.0; // (review 3.2 S5: no lean and no slide during the 2.5 s settle after the SLAM)
            var wt = new Vector3((float)GdMath.DegToRad(GdMath.Clamp(moment.Z * gain, -TiltMax, TiltMax)), 0f,
                (float)GdMath.DegToRad(GdMath.Clamp(-moment.X * gain, -TiltMax, TiltMax)));
            WeightTilt = WeightTilt.Lerp(wt, 1.0 - Math.Exp(-3.0 * dt));
            Tilt = Tilt.Lerp(TiltTarget, 1.0 - Math.Exp(-3.0 * dt));
            Vector3 tAll = Tilt + WeightTilt;
            tAll.X = (float)GdMath.Clamp(tAll.X, -GdMath.DegToRad(TiltAll), GdMath.DegToRad(TiltAll));
            tAll.Z = (float)GdMath.Clamp(tAll.Z, -GdMath.DegToRad(TiltAll), GdMath.DegToRad(TiltAll));
            double amp = 1.0 + Math.Min(Speed, 20.0) * 0.06;
            Vector3 shake = Still ? Vector3.Zero : new Vector3((float)(Math.Sin(T * 37.0) * 0.02), (float)(Math.Sin(T * 23.0) * 0.03), (float)(Math.Cos(T * 31.0) * 0.02)) * (float)amp;
            PlatformXf = ElvXf.FromEuler(tAll, shake);
            // the weight dot: where the crew's weight is pulling, out to the edge at full lean
            Vector2 lean = new Vector2((float)-GdMath.RadToDeg(WeightTilt.Z), (float)GdMath.RadToDeg(WeightTilt.X)) / (float)TiltMax;
            DotXf = PlatformXf * ElvXf.Identity(new Vector3((float)(lean.X * (Half - 0.35)), 0.18f, (float)(lean.Y * (Half - 0.35))));
            GaugeBallPos = GaugePos + new Vector3((float)(lean.X * GaugeR * 0.85), (float)(-lean.Y * GaugeR * 0.85), 0.15f);
            // the floor dial: the needle creeps from this floor toward the next one, G at the end
            double fdur = FloorN < Floors ? FloorTime(Floors - FloorN) : (Demo && Begun ? DemoTime : StartDelay);
            double dialF = (double)(FloorN - 1) + GdMath.Clamp(FloorT / Math.Max(fdur, 0.1), 0.0, 1.0);
            if (FreefallT > 0.0 || Landed)
                dialF = 0.0;
            double ang = Math.PI * GdMath.Clamp(dialF, 0.0, Floors) / Floors;
            NeedleXf = ElvXf.AxisAngle(GdVec.Back, (float)(ang - Math.PI / 2), DialPos);
            NorailT = Math.Max(0.0, NorailT - dt);
            for (int i = 0; i < 4; i++)
            {
                double want = NorailT > 0.0 || i == RailGone ? 3.0 : 0.0;
                if (!(Demo && FloorN == Floors && i == 3 && DemoStep == 3))
                    RailDrop[i] = GdMath.MoveToward(RailDrop[i], want, dt * 6.0);
                RailXf[i] = PlatformXf * ElvXf.Identity(RailDef[i].Pos + GdVec.Down * (float)RailDrop[i]);
            }
            CwXf = ElvXf.AxisAngle(GdVec.Up, (float)(Math.Min(Speed, 60.0) / 20.0), CwPos + new Vector3(0f, (float)(8.0 + Math.Sin(T * 0.3) * 3.0), 0f));
            // Riders slide downhill: the player controller would otherwise hold any slope.
            Vector3 up = PlatformXf.Y;
            Vector3 downhill = GdVec.Down - up * up.Dot(GdVec.Down);
            // the safety demo only teaches: riders slide a little while it tips, not at all while the railing is down
            double slide = GreaseT > 0.0 || SettleT > 0.0 ? 0.0 : Slide;
            if (Demo && FloorN == Floors)
                slide *= DemoStep < 3 ? 0.4 : 0.0;
            foreach (var p in Riders())
                if (OnPlatform(p.Pos) && !p.InVehicle)
                    Call("force", p.Tag, v: downhill * 9.8f * (float)slide * (float)p.Mass);
            // Counter-balancing award: standing on the opposite side of where the weight is.
            if (moment.LengthGd() > 0.8)
            {
                foreach (var p in Riders())
                    if (new Vector3(p.Pos.X, 0f, p.Pos.Z).Dot(moment) < -0.5)
                        BalanceS[p.Pid] = BalanceS.Get(p.Pid, 0.0) + dt;
            }
        }

        // ------------------------------------------------------------------ tiles

        /// <summary>elevator.gd:761-814 the crack schedule, trap doors and lava timers, the cracked-tile countdown,
        /// and every tile's pose (TileXf).</summary>
        public void TickTiles(double dt)
        {
            if (CracksDue > 0 && CrackAt >= 0.0 && T >= CrackAt)
            {
                CracksDue -= 1;
                CrackAt = T + 0.9;
                Crack(PickTile());
            }
            double trapAng = 0.0;
            if (TrapT >= 0.0)
            {
                TrapT += dt;
                double o = TrapT - TrapWarn;
                trapAng = GdMath.Clamp(Math.Min(o / 0.35, (TrapOpen + 0.5 - o) / 0.5), 0.0, 1.0) * GdMath.DegToRad(100.0);
                if (TrapT >= TrapWarn + TrapOpen + 0.5)
                {
                    TrapT = -1.0;
                    foreach (int i in TrapTiles)
                    {
                        if (TileState[i] == 3)
                        {
                            TileState[i] = 0;
                            Call("flag", i: i, b: false);
                        }
                    }
                    TrapTiles.Clear();
                }
            }
            if (LavaT >= 0.0)
            {
                LavaT += dt;
                if (LavaT - dt < LavaWarn && LavaT >= LavaWarn)
                {
                    foreach (int i in LavaTiles)
                        if (TileState[i] == 4)
                            Call("reskin", "lava", i: i);
                    Announce("HOT HOT HOT", true);
                }
                if (LavaT >= LavaWarn + LavaOn)
                {
                    LavaT = -1.0;
                    foreach (int i in LavaTiles)
                    {
                        if (TileState[i] == 4)
                        {
                            TileState[i] = 0;
                            Call("reskin", "tile", i: i);
                        }
                    }
                    LavaTiles.Clear();
                }
            }
            for (int i = 0; i < TileState.Count; i++)
            {
                switch (TileState[i])
                {
                    case 0:
                    case 4:
                    {
                        Vector3 jit = Vector3.Zero;
                        if (TileState[i] == 4 && LavaT < LavaWarn)
                            jit = new Vector3(0f, (float)(Still ? 0.05 * GdMath.Clamp(LavaT / 0.6, 0.0, 1.0) : Math.Abs(Math.Sin(T * 30.0 + i)) * 0.04), 0f);
                        TileXf[i] = PlatformXf * ElvXf.Identity(TileLocal(i) + jit);
                        break;
                    }
                    case 1:
                    {
                        TileCrackT[i] -= dt;
                        double k = 1.0 - TileCrackT[i] / CrackTime;
                        Vector3 jit = new Vector3((float)Math.Sin(T * 61.0 + i), 0f, (float)Math.Cos(T * 53.0 + i)) * 0.03f * (float)k;
                        var sag = ElvXf.FromEuler(new Vector3((float)(Math.Sin(T * 40.0) * 0.04 * k), 0f, (float)(Math.Cos(T * 47.0) * 0.04 * k)));
                        if (Still)
                        {
                            jit = Vector3.Zero;
                            sag = ElvXf.FromEuler(new Vector3((float)(0.05 * k), 0f, (float)((i % 2 == 0 ? 0.05 : -0.05) * k)));
                        }
                        TileXf[i] = PlatformXf * sag.WithOrigin(TileLocal(i) + jit + GdVec.Down * 0.12f * (float)k);
                        if (TileCrackT[i] <= 0.0)
                            DropTile(i);
                        break;
                    }
                    case 3:
                    {
                        // a trap door: shakes while it warns, then swings down on its hinge (the tile's -z edge)
                        Vector3 c = TileLocal(i);
                        Vector3 hinge = c + new Vector3(0f, 0f, (float)(-Tile * 0.5));
                        Vector3 sh = TrapT >= TrapWarn ? Vector3.Zero : Still ? GdVec.Down * (float)(0.06 * GdMath.Clamp(TrapT / 0.6, 0.0, 1.0)) : new Vector3((float)Math.Sin(T * 50.0 + i), 0f, 0f) * 0.03f;
                        ElvXf xf = ElvXf.Identity(hinge) * ElvXf.AxisAngle(GdVec.Right, (float)trapAng, c - hinge + sh);
                        TileXf[i] = PlatformXf * xf;
                        break;
                    }
                }
            }
        }

        /// <summary>elevator.gd:866-872 a tile cracks: CRACK_TIME warning, the cracked skin, a poof.</summary>
        public void Crack(int i)
        {
            if (i < 0 || TileState[i] != 0)
                return;
            TileState[i] = 1;
            TileCrackT[i] = CrackTime;
            Call("reskin", "crack", i: i);
            Fx("poof", TileXf[i]!.Value.Origin + GdVec.Up * 0.2f, 0.5);
        }

        /// <summary>elevator.gd:875-886 a cracked tile drops: whoever stood on it is counted, the tile entity goes and
        /// a falling debris prop (40 kg, 3 s) takes its place.</summary>
        public void DropTile(int i)
        {
            TileState[i] = 2;
            ElvXf xf = TileXf[i]!.Value;
            foreach (var p in Riders())
                if (TileAt(p.Pos) == i)
                    TileDrops[p.Pid] = TileDrops.Get(p.Pid, 0) + 1;
            Call("despawn", Tag(i));
            TileXf[i] = null;
            Call("spawn", "prop", "", v: xf.Origin, x: 40.0);
            Fx("impact_heavy", xf.Origin, 1.0);
        }

        // ------------------------------------------------------------------ the free fall

        /// <summary>elevator.gd:947-954 The cable snaps: near-zero g for the riders (gravity_scale 0.45).</summary>
        public void StartFreefall()
        {
            FreefallT = FreefallTime;
            LabRecent = "FREEFALL";
            Speed = 45.0;
            Announce("THE CABLE SNAPPED! FREE FALL!", true);
            foreach (var p in Riders())
                p.GravityScale = 0.45; // TUNE: Jolt value (Unity: a per-body counter-force)
            Fx("boom", new Vector3(0f, 9f, -12f), 1.0);
        }

        /// <summary>elevator.gd:957-977 drifting in near-zero g, then the SLAM.</summary>
        public void TickFreefall(double dt)
        {
            FreefallT -= dt;
            // drifting around in near-zero g, the platform yawing on its broken cable
            if (Rand.Randf() < dt * 1.5)
            {
                TiltTarget = new Vector3((float)Rand.RandfRange(-1, 1), 0f, (float)Rand.RandfRange(-1, 1)).Normalized() * (float)GdMath.DegToRad(8.0);
                TiltT = 1.0;
            }
            if (FreefallT <= 0.0)
            {
                FreefallT = -1.0;
                Landed = true;
                SettleT = SettleTime;
                Speed = 0.0;
                Announce("SLAM!", true);
                Fx("boom", new Vector3(0f, -0.5f, 0f), 2.0);
                TiltTarget = new Vector3((float)Rand.RandfRange(-1, 1), 0f, (float)Rand.RandfRange(-1, 1)).Normalized() * (float)GdMath.DegToRad(8.0);
                TiltT = 0.5;
                LabRecent = "SLAM";
                foreach (var p in Riders())
                {
                    p.GravityScale = 1.0;
                    Vector3 side = new Vector3((float)Rand.RandfRange(-1, 1), 0f, (float)Rand.RandfRange(-1, 1)).Normalized();
                    Call("imp", p.Tag, v: (side * 1.0f + GdVec.Down * 3.0f) * (float)p.Mass);
                }
            }
        }
    }

    /// <summary>The HUD dict of elevator.gd:1289-1301 (lines is always empty).</summary>
    public sealed class ElvHud
    {
        public string Title = "";
        public double Timer;
        public string Center = "";
        public string Chips = "";
        /// <summary>elev_back: heckler -> pie hits while their comeback is open</summary>
        public GdDict<int, long> Back = new GdDict<int, long>();
        /// <summary>elev_fl: the ride's floors (clients read it here: the ElvInfoMsg quirk, card ELV-09)</summary>
        public int Fl;
    }

    /// <summary>
    /// Part C (P4-ELV-03): the schedule (_tick), falls and slaps, the safety demo, hazards, hecklers and DOOM buttons,
    /// the comeback, the HUD, the finish order and the results text with its awards.
    /// </summary>
    public sealed partial class ElevatorRules
    {
        /// <summary>The DOOM caps' positions (down while recharging), set by TickHecklers.</summary>
        public Vector3[] CapNow = { CapPos(0, false), CapPos(1, false), CapPos(2, false) };
        /// <summary>mode.gd pie_hits: peer -> pies landed (count_pie_hit, engine side).</summary>
        public GdDict<int, double> PieHits = new GdDict<int, double>();
        /// <summary>mode.gd awarded: [peer, title, kind].</summary>
        public List<Award> Awarded = new List<Award>();
        /// <summary>mode.gd award_detail: "peer|Title" -> value text.</summary>
        public GdDict<string, string> AwardDetail = new GdDict<string, string>();
        /// <summary>Net.is_bot(pid) for roster bots.</summary>
        public GdDict<int, bool> NetBots = new GdDict<int, bool>();

        /// <summary>mode.gd:207-215 respawn(p, where): the body is there at once, at rest.</summary>
        void Respawn(ElvBody p, Vector3 where)
        {
            Call("respawn", p.Tag, v: where);
            p.Pos = where;
            p.Vel = Vector3.Zero;
        }

        /// <summary>mode.gd:290-295 players()</summary>
        public List<ElvBody> PlayerList() => Players.Values();

        /// <summary>elevator.gd:430-431</summary>
        public Vector3 BalconySpot() =>
            Balcony + new Vector3((float)Rand.RandfRange(-BalconyW / 2 + 1, BalconyW / 2 - 1), 1.2f, 0.3f);

        /// <summary>elevator.gd:434-455 A rider fell off: out, a heckler on the balcony (credit to the last slapper).</summary>
        public void OnPlayerFell(ElvBody p)
        {
            p.GravityScale = 1.0;
            if (p.Eliminated)
            {
                Respawn(p, BalconySpot());
                return;
            }
            Alive.Remove(p.Pid);
            p.Eliminated = true;
            ComebackHitsOf[p.Pid] = 0;
            FellT[p.Pid] = T;
            FellFloor[p.Pid] = FloorN;
            if (LastHit.TryGetValue(p.Pid, out var lh) && T - lh.At <= KoCredit && lh.By != p.Pid)
                Bump(KnockedOff, lh.By);
            if (FirstOff == 0 && Begun)
                FirstOff = p.Pid;
            Announce(GdFormat.F("%s OUT", p.PName));
            Respawn(p, BalconySpot());
        }

        /// <summary>mode.gd:329-332 bump: d[pid] += n, moved to the end.</summary>
        static void Bump(GdDict<int, double> d, int pid, double n = 1.0)
        {
            double v = d.Get(pid, 0.0) + n;
            d.Remove(pid);
            d[pid] = v;
        }

        /// <summary>elevator.gd:635-641 a slap (or shove) on a rider: remember who, keep SLAP_KEEP of the push. The
        /// engine sets b's velocity from b.Vel afterwards.</summary>
        public void OnSlap(ElvBody? a, ElvBody? b)
        {
            if (b != null && b.IsPlayer && a != null && a.IsPlayer && Alive.Has(b.Pid))
            {
                LastHit[b.Pid] = (a.Pid, T);
                // a slap on this small floor is a shove, not a launch: keep SLAP_KEEP of the push (the lean and the
                // slide do the rest)
                b.Vel = new Vector3((float)(b.Vel.X * SlapKeep), (float)Math.Min(b.Vel.Y, 1.2), (float)(b.Vel.Z * SlapKeep));
            }
        }

        /// <summary>elevator.gd:479-564 the server tick: the start, the riders, the winner, the platform, tiles,
        /// hazards, hecklers, the demo, pies, then the free fall / settle / sudden death / floor schedule.</summary>
        public void Tick(double dt)
        {
            T += dt;
            if (!Begun)
            {
                if (Alive.IsEmpty)
                    return; // wait for someone to ride
                Begun = true;
                StartedWith = Alive.Count;
                foreach (var kv in Alive)
                    Starters[kv.Key] = true;
                if (GridFor(StartedWith) > Grid)
                {
                    // more riders joined than the floor was built for: build a bigger one under them
                    SetGrid(GridFor(StartedWith));
                    BuildPlatform();
                    Call("rebuild");
                    var spots = SpawnSpots();
                    int k0 = 0;
                    foreach (var p in Riders())
                    {
                        Respawn(p, new Vector3(spots[k0 % spots.Count].X, 1.3f, spots[k0 % spots.Count].Z));
                        k0++;
                    }
                }
                if (Demo)
                {
                    FloorT = DemoTime;
                    Announce("SAFETY DEMO", true);
                }
                else
                    Announce("GOING DOWN", true);
            }
            foreach (int pid in Alive.Keys())
            {
                if (!Players.Has(pid))
                    Alive.Remove(pid); // disconnected
                else if (Players[pid].Pos.Y > -0.3)
                    LastPos[pid] = Players[pid].Pos;
            }
            CheckWinner();
            if (Winner != 0)
                return;
            // no slapping on the first floor (the start / the safety demo): the fight starts when it goes down
            foreach (var p in PlayerList())
                p.ButtonMask = FloorN == Floors && Alive.Has(p.Pid) ? (-1 & ~4) : -1;

            MovePlatform(dt);
            TickTiles(dt);
            TickHazards(dt);
            TickHecklers(dt);
            if (Demo && FloorN == Floors)
                TickDemo();

            // Hecklers get pies.
            PieT -= dt;
            if (PieT <= 0.0)
            {
                PieT = 2.0;
                if (Alive.Count < StartedWith)
                    Call("pies", i: (int)GdMath.ClampI(StartedWith - Alive.Count + 3, 4, 10));
            }

            if (FreefallT > 0.0)
            {
                TickFreefall(dt);
                return;
            }
            if (SettleT > 0.0)
            {
                SettleT -= dt;
                if (SettleT <= 0.0 && Alive.Count >= 2)
                    StartOvertime();
                return;
            }
            if (Overtime)
            {
                TickOvertime(dt);
                return;
            }
            if (Landed)
                return;

            FloorT -= dt;
            if (FloorT <= 0.0)
            {
                FloorN -= 1;
                int k = Floors - FloorN; // floors passed: 1..floors
                Speed = 4.0 + k * 1.6;
                if (FloorN <= 0)
                {
                    StartFreefall();
                    return;
                }
                FloorT = FloorTime(k);
                Announce(GdFormat.F("FLOOR %d", FloorN));
                Call("sfx", "ding", x: 1.0 + k * 0.03); // the floor bell
                if (Dummy != null)
                    SendDummyToBalcony();
                if (!LabNoevents)
                {
                    int n = EventsFor(k, Alive.Count);
                    for (int j = 0; j < n; j++)
                        Event();
                    if (k == 5)
                    {
                        RailGone = (int)(Rand.Randi() % 4);
                        Announce("THE DOORS ARE STUCK OPEN", true);
                    }
                    if (k >= 2)
                    {
                        CracksDue += 1 + (Grid - 4) / 2;
                        CrackAt = T + 1.5 + Rand.Randf() * 1.5;
                    }
                }
            }
        }

        /// <summary>elevator.gd:652-690 the safety demo (first floor): the dummy lands on the right edge, the floor
        /// tips, the railing drops and he is shoved off.</summary>
        public void TickDemo()
        {
            double e = DemoTime - FloorT;
            var side = new Vector3((float)(Half - 0.55), 0f, 0f); // the right edge (as the camera sees it)
            if (DemoStep == 0 && e >= 0.8)
            {
                DemoStep = 1;
                Vector3 at = PlatformXf * (side + GdVec.Up * 3.0f);
                Dummy = new ElvBody { Tag = "prop", Mass = 110.0, Pos = at };
                Call("spawn", "prop", "characters/character-male-c", v: at, x: 110.0);
            }
            else if (DemoStep == 1 && e >= 2.2)
            {
                DemoStep = 2;
                Announce("IT TIPS TOWARD THE WEIGHT", true);
            }
            else if (DemoStep == 2 && e >= 4.8)
            {
                DemoStep = 3;
                Announce("FALL OFF = YOU'RE OUT", true);
            }
            else if (DemoStep == 3 && e >= 7.2)
            {
                DemoStep = 4;
                Announce("LAST ONE ON WINS", true);
            }
            // the railing on the dummy's side drops and he gets shoved off
            if (DemoStep >= 3 && DemoStep < 4 && Dummy != null)
            {
                RailDrop[3] = GdMath.MoveToward(RailDrop[3], 3.0, 0.2);
                Vector3 output = PlatformXf.X;
                Call("force", Dummy.Tag, v: (output * 5.0f - new Vector3(Dummy.Vel.X, 0f, Dummy.Vel.Z)) * 4.0f * (float)Dummy.Mass);
            }
            if (Dummy != null && Dummy.Pos.Y < -1.5)
                SendDummyToBalcony();
        }

        /// <summary>elevator.gd:673-683</summary>
        public void SendDummyToBalcony()
        {
            Fx("poof", Dummy!.Pos, 1.0);
            Call("despawn", Dummy.Tag);
            Dummy = null;
            Call("spawn", "prop", "characters/character-male-c", v: Balcony + new Vector3((float)(-BalconyW / 2 + 0.8), 0.9f, -1.0f), x: 110.0);
        }

        /// <summary>elevator.gd:992-994 Riders standing on the floor (not already sliding off or falling).</summary>
        public List<ElvBody> Standing()
        {
            var output = new List<ElvBody>();
            foreach (var p in Riders())
                if (OnPlatform(p.Pos, 1.6) && p.Pos.Y > 0.4 && p.Vel.Y > -2.0)
                    output.Add(p);
            return output;
        }

        /// <summary>elevator.gd:1000-1014 _event's head: pick (or take the forced one), swap the ones that can't run,
        /// book it, then run the body (<see cref="EventBody"/>, engine). Returns the event.</summary>
        public string Event(string forced = "", double durCap = 99.0)
        {
            string e = forced != "" ? forced : NextEvent();
            // hijinks that need something to work on
            if (e == "TELEPORTER MALFUNCTION" && Standing().Count < 2)
                e = "BEES";
            if ((e == "TRAP DOOR" && TrapT >= 0.0) || (e == "THE FLOOR IS LAVA" && LavaT >= 0.0) || (e == "LOW BEAM" && Beam))
                e = "BOWLING BALL RAIN";
            LabEvents += 1;
            LabRecent = LabRecent == "" || LabFloor != FloorN ? e : LabRecent + "+" + e;
            LabFloor = FloorN;
            EventName = e;
            if (forced == "")
                Announce(e, true);
            double dur = Math.Min(FloorT + 1.0, durCap);
            EvUntil.Add(T + Math.Min(dur, 6.0));
            Call("event", e);
            EventBody?.Invoke(e, dur);
            return e;
        }

        /// <summary>elevator.gd:894-945 the running hazards: grease, wind, bouncy floor, the low beam, lava and the
        /// large uncles.</summary>
        public void TickHazards(double dt)
        {
            if (GreaseT > 0.0)
            {
                GreaseT -= dt;
                if (GreaseT <= 0.0)
                {
                    for (int i = 0; i < TileXf.Count; i++)
                        if (TileXf[i] != null)
                            Call("slip", Tag(i), b: false);
                }
            }
            if (WindT > 0.0)
            {
                WindT -= dt;
                double gust = 0.6 + 0.4 * Math.Sin(T * 3.0);
                foreach (var p in Riders())
                    Call("force", p.Tag, v: WindDir * (float)(GreaseT > 0.0 ? 2.0 : 5.0) * (float)gust * (float)p.Mass);
            }
            if (BounceT > 0.0)
            {
                BounceT -= dt;
                BounceNext -= dt;
                if (BounceNext <= 0.0)
                {
                    BounceNext = 1.1;
                    Fx("poof", PlatformXf.Origin, 1.5);
                    foreach (var p in Riders())
                    {
                        if (OnPlatform(p.Pos, 1.4) && p.Vel.Y < 1.0)
                        {
                            Vector3 sideV = new Vector3((float)Rand.RandfRange(-1, 1), 0f, (float)Rand.RandfRange(-1, 1)) * 1.2f;
                            Call("imp", p.Tag, v: (GdVec.Up * 6.5f + sideV) * (float)p.Mass);
                        }
                    }
                }
            }
            if (BeamT >= 0.0)
            {
                BeamT += dt;
                double k = GdMath.Clamp((BeamT - 0.9) / BeamTime, 0.0, 1.0); // sits at the edge for a moment first
                double s = GdMath.Lerp(-Half - 0.6, Half + 0.6, k) * BeamDir;
                Vector3 lp = BeamAxis == 0 ? new Vector3((float)s, 0.45f, 0f) : new Vector3(0f, 0.45f, (float)s);
                BeamXf = PlatformXf * ElvXf.AxisAngle(GdVec.Up, (float)(BeamAxis == 0 ? 0.0 : Math.PI / 2), lp);
                if (BeamT >= BeamTime + 1.2)
                {
                    Call("despawn", "beam");
                    Beam = false;
                    BeamT = -1.0;
                }
            }
            if (LavaT >= LavaWarn)
            {
                foreach (var p in Riders())
                {
                    int t = TileAt(p.Pos);
                    if (t >= 0 && LavaTiles.Contains(t) && TileState[t] == 4 && OnPlatform(p.Pos, 1.3) && T >= LavaCd.Get(p.Pid, 0.0))
                    {
                        LavaCd[p.Pid] = T + 0.8;
                        Vector3 loc = TileLocal(t);
                        Vector3 away = -new Vector3(loc.X, 0f, loc.Z).Normalized();
                        Call("imp", p.Tag, v: (GdVec.Up * 6.0f + away * 2.5f) * (float)p.Mass);
                        Call("knock", p.Tag, x: 0.4);
                        Fx("poof", p.Pos, 0.6);
                    }
                }
            }
            // Large Uncle shuffles toward the low side of the floor (he does not care about your balance)
            foreach (var u in Uncles.ToArray())
            {
                Vector3 up = PlatformXf.Y;
                Vector3 downhill = GdVec.Down - up * up.Dot(GdVec.Down);
                downhill.Y = 0f;
                Vector3 want = downhill.LengthGd() > 0.02 ? downhill.Normalized() * 1.1f : -new Vector3(u.Pos.X, 0f, u.Pos.Z).Normalized() * 0.6f;
                Vector3 hv = new Vector3(u.Vel.X, 0f, u.Vel.Z);
                if (OnPlatform(u.Pos, 2.5))
                    Call("force", u.Tag, v: (want - hv) * 3.0f * (float)u.Mass);
            }
        }

        // ------------------------------------------------------------------ hecklers: DOOM buttons and the comeback

        /// <summary>elevator.gd:1148-1163 cooldowns, the caps and the LEDs.</summary>
        public void TickHecklers(double dt)
        {
            DoomShared = Math.Max(0.0, DoomShared - dt);
            for (int i = 0; i < 3; i++)
            {
                DoomCdLeft[i] = Math.Max(0.0, DoomCdLeft[i] - dt);
                CapNow[i] = CapPos(i, DoomCdLeft[i] > 0.0);
                // the LED: its name when it works, the seconds until it does, a dash while it can't
                double wait = Math.Max(DoomCdLeft[i], DoomShared);
                string bid = "doom" + GdFormat.Str(i);
                if (!DoomReady() || Winner != 0)
                    Call("led", bid, "-");
                else if (wait > 0.0)
                    Call("led", bid, GdFormat.F("%d", GdMath.CeilI(wait)));
                else if (ActiveEvents() >= MaxActive)
                    Call("led", bid, "WAIT");
                else
                    Call("led", bid, DoomNames[i]);
            }
        }

        /// <summary>elevator.gd:1183-1185 World buttons: only hecklers (out players) may press.</summary>
        public bool ButtonEnabled(int pid, string bid) =>
            Players.TryGetValue(pid, out var p) && p.Eliminated && !p.Benched && DoomFree((int)GdVar.Int(bid.Substring(4)));

        /// <summary>elevator.gd:1193-1196</summary>
        public void ButtonRefused(int pid, string bid)
        {
            if (Players.TryGetValue(pid, out var p) && !p.Eliminated)
                Call("flash", bid, "OUT ONLY", i: pid);
        }

        /// <summary>elevator.gd:1199-1201</summary>
        public void OnButton(int pid, string bid)
        {
            if (bid.StartsWith("doom", StringComparison.Ordinal))
                PressDoom(pid, (int)GdVar.Int(bid.Substring(4)));
        }

        /// <summary>elevator.gd:1204-1213</summary>
        public void PressDoom(int pid, int i)
        {
            if (!DoomFree(i))
                return;
            DoomCdLeft[i] = DoomCd;
            DoomShared = DoomSharedCd;
            var pool = DoomPools[i];
            string e = Event(pool[(int)(Rand.Randi() % (uint)pool.Length)], 6.0);
            DoomPresses[pid] = DoomPresses.Get(pid, 0) + 1;
            Announce(e, true);
            Fx("poof", CapPos(i, false), 0.6);
        }

        /// <summary>elevator.gd:1236-1258 A heckler landed a pie on a rider: two of those and they jump back on (once,
        /// only players who started the round as riders (review 3.2 S4), and not on the last floors).</summary>
        public void HecklerHit(int pid)
        {
            if (!ComebackOpen(pid))
                return;
            ComebackHitsOf[pid] = ComebackHitsOf.Get(pid, 0) + 1;
            Players.TryGetValue(pid, out var p);
            if (ComebackHitsOf[pid] < ComebackHits || p == null)
                return;
            int best = -1;
            double bd = 1e9;
            for (int i = 0; i < TileState.Count; i++)
            {
                if (TileState[i] == 0)
                {
                    double d = TileLocal(i).LengthGd();
                    if (d < bd)
                    {
                        bd = d;
                        best = i;
                    }
                }
            }
            if (best < 0)
                return;
            CameBack[pid] = true;
            p.Eliminated = false;
            p.GravityScale = 1.0;
            Alive[pid] = true;
            FellT.Remove(pid);
            Respawn(p, PlatformXf * TileLocal(best) + GdVec.Up * 2.5f);
            Fx("poof", p.Pos, 1.0);
            Announce(GdFormat.F("%s IS BACK", p.PName), true);
        }

        /// <summary>elevator.gd:1289-1301</summary>
        public ElvHud Hud()
        {
            string center = "";
            if (FreefallT > 0.0)
                center = "FREE FALL!";
            else if (Overtime)
                center = "SUDDEN DEATH";
            string fl = FloorN <= 0 ? "G" : GdFormat.Str(FloorN);
            var back = new GdDict<int, long>();
            foreach (var kv in ComebackHitsOf)
                if (ComebackOpen(kv.Key))
                    back[kv.Key] = kv.Value;
            return new ElvHud
            {
                Title = Title, Timer = Overtime ? OtT : -1.0, Center = center,
                Chips = GdFormat.F("FLOOR %s  ·  %d ON", fl, Alive.Count), Back = back, Fl = Floors,
            };
        }

        /// <summary>elevator.gd:1332-1341 Everyone who rode, best first: the winner, then whoever fell last.</summary>
        public List<int> FinishOrder()
        {
            var ids = new List<int>();
            var all = Starters.Keys();
            all.AddRange(CameBack.Keys());
            foreach (int pid in all)
                if (!ids.Contains(pid) && Players.Has(pid))
                    ids.Add(pid);
            GdSort.Custom(ids, (a, b) =>
            {
                if (a == Winner || b == Winner)
                    return a == Winner;
                return FellT.Get(a, 1e9) > FellT.Get(b, 1e9);
            });
            return ids;
        }

        /// <summary>mode.gd is_bot_id: roster bots, and bodies not in the roster (outside labs).</summary>
        bool IsBotId(int pid)
        {
            if (NetBots.Get(pid, false))
                return true;
            if (NetNames.Has(pid))
                return false;
            return !(Lab != "" && Players.Has(pid));
        }

        /// <summary>mode.gd:316-325 top_of</summary>
        int TopOf(GdDict<int, double> d)
        {
            int best = 0;
            double bv = -1.0; // (as before: a value of -1 or less never takes a title)
            foreach (var kv in d)
            {
                if (IsBotId(kv.Key))
                    continue;
                if (kv.Value > bv)
                {
                    bv = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>mode.gd:359-380 award: "Title: name (value)" for the top entry, recorded with its detail.</summary>
        int AwardLine(List<string> lines, GdDict<int, double> d, string fmt, string kind = AwardKind.Fame)
        {
            if (d.IsEmpty)
                return 0;
            int b = TopOf(d);
            if (b == 0 || !Players.Has(b) && !NetNames.Has(b))
                return 0;
            long v = (long)d[b];
            int pct = 0;
            foreach (char c in fmt)
                if (c == '%')
                    pct++;
            if (pct <= 1)
                lines.Add(GdFormat.F(fmt, PNameOf(b)));
            else
                lines.Add(GdFormat.F(fmt, PNameOf(b), v));
            string t = fmt.Split(':')[0].Trim();
            Awarded.Add(new Award(b, t, kind));
            // The results card's hover detail: what's after the name, without the brackets ("12 outs").
            string rest = fmt.Contains(":") ? fmt.Split(':')[1] : "";
            rest = rest.Contains("%s") ? rest.Substring(rest.IndexOf("%s", StringComparison.Ordinal) + 2) : "";
            if (rest.Contains("%"))
                rest = GdFormat.F(rest, v);
            rest = rest.Trim();
            if (rest.StartsWith("(", StringComparison.Ordinal))
                rest = rest.Substring(1);
            if (rest.EndsWith(")", StringComparison.Ordinal))
                rest = rest.Substring(0, rest.Length - 1);
            AwardDetail[GdFormat.F("%d|%s", b, t)] = rest.Trim();
            return b;
        }

        static GdDict<int, double> D(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>elevator.gd:1344-1381</summary>
        public string ResultsText()
        {
            foreach (var p in PlayerList())
            {
                p.GravityScale = 1.0;
                p.ButtonMask = -1;
            }
            var lines = new List<string>();
            if (Winner != 0)
            {
                string how = EndWhy switch
                {
                    "last" => "the last one on",
                    "closest" => "nearest the middle when time ran out",
                    "wipe" => "the last to fall",
                    "solo" => "rode it all the way down",
                    _ => "",
                };
                lines.Add(GdFormat.F("%s WINS THE ELEVATOR (%s)", PNameOf(Winner), how));
                Awarded.Add(new Award(Winner, "Last one on the elevator", AwardKind.Win));
            }
            else
                lines.Add(GdFormat.F("NOBODY SURVIVED THE ELEVATOR (made it to floor %d).", Math.Max(FloorN, 0)));
            var order = FinishOrder();
            for (int i = 0; i < order.Count; i++)
            {
                int pid = order[i];
                string f = pid == Winner ? "" : GdFormat.F("  (out at %s)", FloorOf(pid));
                lines.Add(GdFormat.F("%d. %s%s", i + 1, PNameOf(pid), f));
            }
            lines.Add("");
            AwardLine(lines, KnockedOff, "Bouncer: %s (%d riders knocked off)");
            AwardLine(lines, PieHits, "Heckler of the day: %s (%d pies landed)");
            AwardLine(lines, D(DoomPresses), "Agent of doom: %s (%d buttons pressed)");
            var back = new GdDict<int, double>();
            foreach (var kv in CameBack)
                back[kv.Key] = 1;
            AwardLine(lines, back, "Comeback kid: %s (pied their way back on)");
            if (FirstOff != 0 && StartedWith > 1)
            {
                lines.Add(GdFormat.F("First off the elevator: %s", PNameOf(FirstOff)));
                Awarded.Add(new Award(FirstOff, "First off the elevator", AwardKind.Shame));
            }
            return string.Join("\n", lines);
        }

        /// <summary>elevator.gd:1387-1389</summary>
        public string FloorOf(int pid)
        {
            int f = FellFloor.Get(pid, -1);
            return f < 0 ? "?" : (f <= 0 ? "G" : GdFormat.F("floor %d", f));
        }
    }
}
