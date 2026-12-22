using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using B = SmuckoDome.Core.Casino.BarRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// Lilith's realistic serving (the owner, 2026-12-19 / 20; Core <see cref="B.ServePlan"/>): every order gets the whole
    /// routine, one at a time in queue order (a shout still jumps the queue): she goes to the drink's station (the taps,
    /// the back shelf, the glass rack, the register), makes it, carries it to the buyer's spot behind the counter and
    /// slides it the last bit along the counter to them. No time target (2026-12-20: "interacting with Lilith is the
    /// experience, not the drink"): it takes as long as her slow catwalk and work need (Core WalkTime: start and stop clips,
    /// cruising at the clip's own stride, eased turns). Her walks follow paths inside the aisle between the counter and the
    /// back bar (<see cref="PathBetween"/>: clear of the counter, its return, the back cabinets and the fridge). The server
    /// times it: one <c>_c_make</c> message per order (buyer, drink, her start, its facing, the buyer's spot; a joiner gets
    /// the one in the works with how far it's got) and every client walks her through the same legs (Lilith.ServeRoutine),
    /// home again on the same clock. The drink is spawned at the release, as before (the slide, wild slides and all). The
    /// buyer sees their order on the rail's LEDs (diegetic, no screen text).
    /// </summary>
    public sealed partial class BarTable
    {
        /// <summary>Where she starts and rests (room space, her feet), facing the customers; she slides a drink this far.</summary>
        public const float HomeZ = 2.0f, SpotX = CasinoRoom.LilithX, SlideRun = 0.6f;
        /// <summary>After a serve she lingers this long at the buyer's spot, then walks home (every client, on this clock).</summary>
        public const double HomeWait = 1.0;

        /// <summary>The aisle behind the bar her feet keep inside (room space): clear of the counter's back (x 22.1, its top's
        /// edge), the back bar (its cabinets' fronts at x 24.33) and the alcove's end walls (z -0.5 and 4.5). A plain box: every
        /// walk in it is straight (LILITH'S in the lounge, 2026-12-20: no return, no fridge corner).</summary>
        public const float AisleX0 = CasinoRoom.LilithX - 0.05f, AisleX1 = CasinoRoom.ShelfX - 0.65f, AisleZ0 = CasinoRoom.AlcoveZ0 + 0.35f, AisleZ1 = CasinoRoom.AlcoveZ1 - 0.35f,
            EndX1 = AisleX1, EndZ1 = AisleZ1;
        /// <summary>Her spots at the front counter run between these (z); outside them the drink slides further.</summary>
        public const float SpotZ0 = AisleZ0 + 0.1f, SpotZ1 = AisleZ1 - 0.1f;

        static readonly Vec3 Cust = new Vec3(-1, 0, 0), Back = new Vec3(1, 0, 0), North = new Vec3(0, 0, -1);

        /// <summary>Her work points (room space, her feet, the way she faces; Godot axes): CasinoRoom.LilithPoints makes
        /// them for her; the server plans her walks between the same ones. The back bar's bays (CasinoRoom.BackBarBays): the
        /// shelf is the north bottle wall, the glasses the south one, the register on the console under the mirror.</summary>
        public static readonly (string Name, float X, float Z, Vec3 Face)[] Stations =
        {
            ("home", CasinoRoom.LilithX, HomeZ, Cust),
            ("taps", CasinoRoom.LilithX, 2.95f, Cust),
            ("shelf", AisleX1 - 0.05f, 0.45f, Back),
            ("glasses", AisleX1 - 0.05f, 3.55f, Back),
            ("register", AisleX1 - 0.05f, 1.45f, Back),
            ("wipe", CasinoRoom.LilithX, 0.55f, Cust),
            ("wipe2", CasinoRoom.LilithX, 3.45f, Cust),
        };

        public static (float X, float Z) StationAt(string name)
        {
            foreach (var s in Stations)
                if (s.Name == name)
                    return (s.X, s.Z);
            return (CasinoRoom.LilithX, HomeZ);
        }

        public static Vec3 StationFace(string name)
        {
            foreach (var s in Stations)
                if (s.Name == name)
                    return s.Face;
            return Cust;
        }

        /// <summary>Inside the aisle (room space x, z)?</summary>
        public static bool InAisle(float x, float z)
            => (x >= AisleX0 - 1e-3f && x <= AisleX1 + 1e-3f && z >= AisleZ0 - 1e-3f && z <= AisleZ1 + 1e-3f)
               || (x >= AisleX0 - 1e-3f && x <= EndX1 + 1e-3f && z >= AisleZ0 - 1e-3f && z <= EndZ1 + 1e-3f);

        static bool SegmentIn(Vec2 a, Vec2 b)
        {
            int n = Math.Max(2, (int)(Vec2.Distance(a, b) / 0.05f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vec2.Lerp(a, b, i / (float)n);
                if (!InAisle(p.X, p.Y))
                    return false;
            }
            return true;
        }

        /// <summary>Her path between two points in the aisle (room space x, z): straight when that stays inside, else round
        /// the fridge's corner. Every peer gets the same points.</summary>
        public static List<Vec2> PathBetween(Vec2 a, Vec2 b)
        {
            a = new Vec2(Math.Clamp(a.X, AisleX0, AisleX1), Math.Clamp(a.Y, AisleZ0, EndZ1));
            b = new Vec2(Math.Clamp(b.X, AisleX0, AisleX1), Math.Clamp(b.Y, AisleZ0, EndZ1));
            if (SegmentIn(a, b))
                return new List<Vec2> { a, b };
            var w = new Vec2(AisleX0 + 0.25f, (AisleZ0 + AisleZ1) * 0.5f);
            return new List<Vec2> { a, w, b };
        }

        public static float PathLength(List<Vec2> p)
        {
            float l = 0f;
            for (int i = 1; i < p.Count; i++)
                l += Vec2.Distance(p[i - 1], p[i]);
            return l;
        }

        static double Angle(Vec2 a, Vec2 b)
        {
            if (a.LengthSquared() < 1e-8f || b.LengthSquared() < 1e-8f)
                return 0.0;
            double d = Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y) * 180.0 / Math.PI;
            return d;
        }

        /// <summary>One walk, planned (server and clients: the same floats in, the same walk out): the path, its length, the
        /// turns on the spot at each end (degrees) and its time (Core WalkTime).</summary>
        public sealed class Walk
        {
            public List<Vec2> Path = new List<Vec2>();
            public Vec2 EndFace;
            public float Len;
            public double TurnIn, TurnOut, Time;
        }

        public static Walk PlanWalk(Vec2 from, Vec2 fromFace, Vec2 to, Vec2 toFace)
        {
            var w = new Walk { Path = PathBetween(from, to), EndFace = toFace };
            w.Len = PathLength(w.Path);
            if (w.Len < 0.02f)
            {
                w.TurnIn = Angle(fromFace, toFace);
                w.TurnOut = 0.0;
            }
            else
            {
                w.TurnIn = Angle(fromFace, w.Path[1] - w.Path[0]);
                w.TurnOut = Angle(w.Path[w.Path.Count - 1] - w.Path[w.Path.Count - 2], toFace);
            }
            w.Time = B.WalkTime(w.Len, w.TurnIn, w.TurnOut);
            return w;
        }

        static Vec2 XZ(Vec3 v) => new Vec2(v.X, v.Z);

        /// <summary>One order in the works.</summary>
        public sealed class Making
        {
            public int Pid, Drink;
            public bool Calm, Ret, Released;
            public double T0;
            public B.ServeLegs Legs;
            /// <summary>Room space: where she started (and the way she faced), her spot behind the counter, the drink's stop
            /// along the counter and which way it slides (+1 / -1 along Z).</summary>
            public float FromX, FromZ, FromFx, FromFz, SpotX, SpotZ, Tz, Dir;
            /// <summary>Her two walks (to the station, then to the spot) and the walk home after.</summary>
            public Walk? Go, Carry, Home;
            public Vec3 SpotFace => Ret ? North : Cust;
        }

        Making? _making;
        float _herX = CasinoRoom.LilithX, _herZ = HomeZ;
        Vec3 _herFace = Cust;
        double _freeAt = -100.0, _homeAt = -100.0;
        /// <summary>The order she's making now (null: none). Labs read it.</summary>
        public Making? MakingNow => _making;
        /// <summary>Orders she has started (labs).</summary>
        public int Started;

        /// <summary>The server's serving, every tick: release the drink, finish, start the next order. Between orders she
        /// lingers at the spot, then walks home (<see cref="HomeWait"/>, then the walk's time): a new order starts from the
        /// spot while she lingers, else only once she's home (every client walks her the same way).</summary>
        void TickServe()
        {
            if (_making != null)
            {
                var mk = _making;
                double t = _now - mk.T0;
                if (!mk.Released && t >= mk.Legs.Release)
                {
                    mk.Released = true;
                    Release(mk);
                }
                if (t < mk.Legs.Total)
                    return;
                _herX = mk.SpotX;
                _herZ = mk.SpotZ;
                _herFace = mk.SpotFace;
                _freeAt = _now;
                _homeAt = _now + HomeWait + (mk.Home?.Time ?? 0.0);
                _making = null;
            }
            bool lingering = _now - _freeAt < HomeWait;
            if (!lingering && _now < _homeAt)
                return;   // (walking home: the next order waits until she's there)
            if (_clearing != null)
                return;   // (clearing a stale glass: the next order waits for her, BarTable.Clear.cs)
            while (_making == null && (_calm.Count > 0 || O.Queue.Count > 0))
                StartServe();
            if (_making == null && _calm.Count == 0 && O.Queue.Count == 0 && _stale.Count > 0)
                StartClear();   // (free, nobody waiting: a stale glass)
        }

        /// <summary>Takes the next order (a free re-pour after a wild slide first, then the queue) and plans her routine.</summary>
        void StartServe()
        {
            bool calm = false;
            int pid, di;
            if (_calm.Count > 0)
            {
                (pid, di, calm) = _calm[0];
                _calm.RemoveAt(0);
            }
            else
            {
                (pid, di) = O.Queue[0];
                O.Queue.RemoveAt(0);
            }
            var p = Casino.PlayerOf(pid);
            if (p == null || di < 0 || di >= B.Drinks.Length)
                return;   // (gone: on to the next)
            var mk = new Making { Pid = pid, Drink = di, Calm = calm, T0 = _now };
            var (_, sz) = StationAt(B.ServeStation(di));
            var pd = p.Position - L.C;
            {
                float lo = CasinoRoom.BarZ0 + 0.3f, hi = CasinoRoom.BarZ1 - 0.3f;
                // she comes from her station's side and slides it the last 0.6 m on toward the buyer, to a free mark: not onto,
                // nor through, a glass already standing there (2026-12-20 PC take 3: the second drink hit the first and tipped).
                // (LILITH'S in the lounge has no return: whoever orders, from wherever in reach, gets it along the front)
                (mk.Tz, mk.Dir, mk.SpotZ) = FreeSlide(Math.Clamp(pd.Z, lo, hi), sz, LaneGlasses(false), lo, hi);
                mk.SpotX = SpotX;
            }
            bool home = _now >= _homeAt;
            mk.FromX = home ? CasinoRoom.LilithX : _herX;
            mk.FromZ = home ? HomeZ : _herZ;
            var ff = home ? Cust : _herFace;
            mk.FromFx = ff.X;
            mk.FromFz = ff.Z;
            Plan(mk);
            _making = mk;
            Started++;
            Bcast("_c_make", MakeArgs(mk, 0.0));
        }

        /// <summary>The front counter's slide lane (room x): where she puts a drink down and it slides along. LILITH'S counter
        /// in the lounge is narrower (its top 0.7 m deep, 2026-12-20): the lane runs 0.6 m in front of her feet, just behind the
        /// top's middle, in her natural reach (a slight lean over the counter) and 0.45 m from its front edge for the stools
        /// (the old 1 m top put it 0.55 m from her and 0.75 m from the customers; before that 0.95 m from her, out of reach).</summary>
        public const float LaneX = CasinoRoom.LilithX - 0.6f;

        /// <summary>Glasses stand at least this far apart along a slide lane (m): the widest glass's radius plus the next one's.</summary>
        public const float GlassGap = 0.26f;
        /// <summary>A slide keeps this far from every glass standing on its lane (m): the widest two glasses' radii (0.13 +
        /// 0.09), a little under <see cref="GlassGap"/>, so a glass that stopped a centimetre or two off its mark doesn't push
        /// the next one a metre away.</summary>
        public const float GlassClear = 0.22f;

        /// <summary>Where the served drinks on a lane stand or are headed (room space): the front counter's lane (z of each,
        /// within 0.3 m of the slide line) or, <paramref name="ret"/>, the return's (x of each, near its edge). Sliding ones
        /// count at their mark; ones in a hand don't count.</summary>
        List<float> LaneGlasses(bool ret)
        {
            var l = new List<float>();
            foreach (var kv in Mugs)
            {
                var e = Alive(kv.Key);
                if (e == null || Held(e) || kv.Value.Wild)
                    continue;
                var r = e.Position - L.C;
                if (r.Y < CasinoRoom.BarH - 0.2f || r.Y > CasinoRoom.BarH + 0.6f)
                    continue;   // (not on the counter's top)
                if (ret)
                {
                    if (Math.Abs(r.Z - (CasinoRoom.BarZ0 + 0.2f)) < 0.5f && r.X > CasinoRoom.BarX)
                        l.Add(r.X);
                }
                else if (Math.Abs(r.X - LaneX) < 0.3f)
                    l.Add(kv.Value.Slide is double m ? (float)m : r.Z);
            }
            return l;
        }

        /// <summary>The slide for a drink wanted at <paramref name="want"/> (z) along the front counter, from the side of her
        /// station (<paramref name="stationZ"/>): its mark, the way it slides and her release spot. The nearest mark (steps of
        /// <see cref="GlassGap"/>, within lo..hi) whose whole slide, release to mark, keeps <see cref="GlassGap"/> from every
        /// glass in <paramref name="taken"/>; with none free, the wanted mark.</summary>
        public static (float tz, float dir, float spotZ) FreeSlide(float want, float stationZ, IReadOnlyList<float> taken, float lo, float hi)
        {
            (float, float, float) Slide(float tz, bool flip)
            {
                float dir = tz >= stationZ ? 1f : -1f;
                if (flip)
                    dir = -dir;
                float spot = tz - dir * SlideRun;
                if (spot < SpotZ0 || spot > SpotZ1)
                {
                    dir = -dir;
                    spot = tz - dir * SlideRun;
                }
                return (tz, dir, Math.Clamp(spot, SpotZ0, SpotZ1));   // (the counter's far ends: it slides further)
            }
            bool Clear(float t, float spot)
            {
                float a = Math.Min(spot, t) - GlassClear, b = Math.Max(spot, t) + GlassClear;
                foreach (var g in taken)
                    if (g > a && g < b)
                        return false;
                return true;
            }
            for (int k = 0; k <= 24; k++)
            {
                float tz = want + (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * GlassGap;
                if (tz < lo - 1e-4f || tz > hi + 1e-4f)
                    continue;
                // from her station's side first; else from the other side (she walks round to it)
                foreach (bool flip in new[] { false, true })
                {
                    var (t, dir, spot) = Slide(tz, flip);
                    if (Clear(t, spot))
                        return (t, dir, spot);
                }
            }
            return Slide(want, false);
        }

        /// <summary>The nearest free mark to <paramref name="want"/> on a lane (steps of <see cref="GlassGap"/>, within lo..hi):
        /// at least <see cref="GlassGap"/> from every glass in <paramref name="taken"/>; with none free, the wanted one.</summary>
        public static float FreeMark(float want, IReadOnlyList<float> taken, float lo, float hi)
        {
            for (int k = 0; k <= 24; k++)
            {
                float x = want + (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * GlassGap;
                if (x < lo - 1e-4f || x > hi + 1e-4f)
                    continue;
                bool clear = true;
                foreach (var g in taken)
                    clear &= Math.Abs(g - x) >= GlassGap - 1e-4f;
                if (clear)
                    return x;
            }
            return want;
        }

        /// <summary>The walks and legs for an order (server and every client: the same floats in, the same legs out).</summary>
        static void Plan(Making mk)
        {
            string st = B.ServeStation(mk.Drink);
            var (sx, sz) = StationAt(st);
            var sf = XZ(StationFace(st));
            mk.Go = PlanWalk(new Vec2(mk.FromX, mk.FromZ), new Vec2(mk.FromFx, mk.FromFz), new Vec2(sx, sz), sf);
            mk.Carry = PlanWalk(new Vec2(sx, sz), sf, new Vec2(mk.SpotX, mk.SpotZ), XZ(mk.SpotFace));
            mk.Home = PlanWalk(new Vec2(mk.SpotX, mk.SpotZ), XZ(mk.SpotFace), new Vec2(CasinoRoom.LilithX, HomeZ), XZ(Cust));
            mk.Legs = B.ServePlan(mk.Drink, mk.Go.Time, mk.Carry.Time);
        }

        /// <summary>_c_make's args: buyer, drink, seconds already done (a joiner), her start, her spot, return?, slide way,
        /// the way she faced at the start.</summary>
        static object?[] MakeArgs(Making mk, double elapsed) => new object?[]
        {
            (long)mk.Pid, (long)mk.Drink, elapsed, (double)mk.FromX, (double)mk.FromZ, (double)mk.SpotX, (double)mk.SpotZ, mk.Ret ? 1L : 0L, (double)mk.Dir,
            (double)mk.FromFx, (double)mk.FromFz,
        };

        /// <summary>Labs: forget every order (made or waiting) and put her back home, idle.</summary>
        public void LabClearOrders()
        {
            O.Queue.Clear();
            _calm.Clear();
            _making = null;
            _freeAt = _homeAt = -100.0;
            _herX = CasinoRoom.LilithX;
            _herZ = HomeZ;
            _herFace = Cust;
        }

        /// <summary>--lilith-demo: an order on the house (the demo's customer orders without touching any wallet).</summary>
        public void DemoOrder(int pid, int di)
        {
            if (di < 0 || di >= B.Drinks.Length)
                return;
            O.Queue.Add((pid, di));
            Talk.LastOrder[pid] = B.Drinks[di].Name.ToLowerInvariant();
        }

        /// <summary>A player's order: (drink, how many orders before it) for the one in the works or waiting; (-1, 0) none.</summary>
        public (int Drink, int Ahead) OrderOf(int pid)
        {
            int ahead = 0;
            if (_making != null)
            {
                if (_making.Pid == pid)
                    return (_making.Drink, 0);
                ahead = 1;
            }
            foreach (var c in _calm)
            {
                if (c.Pid == pid)
                    return (c.D, ahead);
                ahead++;
            }
            foreach (var q in O.Queue)
            {
                if (q.Pid == pid)
                    return (q.Drink, ahead);
                ahead++;
            }
            return (-1, 0);
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: the last _c_make (labs and the demo read it), and when it came (Time.time).</summary>
        public Making? ClientMaking;
        public int MakesSeen;

        /// <summary>The glass she carries for a drink (the kit's, where it's installed); "card" a scratcher (the bar's own card).</summary>
        public static string HoldModel(int di) => KitGlass.TryGetValue(B.Drinks[di].Id, out var g) ? g : (B.Drinks[di].Card ? "card" : "bar/glass");

        /// <summary>The bottle she pours a shelf drink from ("" none: PACIFICO's bottle is the drink itself).</summary>
        public static string PourModel(int di) => B.Drinks[di].Id switch
        {
            "pacifico" => "",
            "bubbly" => "bar/bottle",
            _ => B.ServeStation(di) == "shelf" ? "bar/bottle" : "",
        };

        /// <summary>A planned walk in world space for Lilith (her path's points on the floor, the end facing, the times).</summary>
        public static Lilith.WalkSpec ToSpec(Walk w)
        {
            var pts = new List<UnityEngine.Vector3>();
            foreach (var p in w.Path)
                pts.Add((L.C + new Vec3(p.X, 0, p.Y)).ToUnity());
            return new Lilith.WalkSpec
            {
                Path = pts, EndFwd = new Vec3(w.EndFace.X, 0, w.EndFace.Y).ToUnity(), Len = w.Len,
                TurnIn = (float)B.TurnTime(w.TurnIn), Move = (float)B.MoveTime(w.Len), TurnOut = (float)B.TurnTime(w.TurnOut),
            };
        }

        /// <summary>Plans an untimed walk of hers (chores) in world space, the server's way (the aisle's paths, Core timing).</summary>
        public static Lilith.WalkSpec PlanWorld(UnityEngine.Vector3 from, UnityEngine.Vector3 fromFwd, UnityEngine.Vector3 to, UnityEngine.Vector3 toFwd)
        {
            var a = from.ToGd() - L.C;
            var b = to.ToGd() - L.C;
            var fa = fromFwd.ToGd();
            var fb = toFwd.ToGd();
            return ToSpec(PlanWalk(new Vec2(a.X, a.Z), new Vec2(fa.X, fa.Z), new Vec2(b.X, b.Z), new Vec2(fb.X, fb.Z)));
        }

        /// <summary>Where the drink stands at the release (world, its bottom on the counter top): the same spot
        /// <see cref="Release"/> spawns it at, for her hand to put it down there.</summary>
        static UnityEngine.Vector3 ReleaseBottom(Making mk) => (mk.Ret
            ? L.At(new Vec3(mk.SpotX, CasinoRoom.BarH, CasinoRoom.BarZ0 + 0.62f))
            : L.At(new Vec3(LaneX, CasinoRoom.BarH, mk.SpotZ))).ToUnity();

        void OnMake(List<object?> a)
        {
            if (a.Count < 11)
                return;
            var mk = new Making
            {
                Pid = (int)I(a[0]), Drink = (int)I(a[1]), FromX = (float)GdVar.Float(a[3]), FromZ = (float)GdVar.Float(a[4]),
                SpotX = (float)GdVar.Float(a[5]), SpotZ = (float)GdVar.Float(a[6]), Ret = I(a[7]) != 0, Dir = (float)GdVar.Float(a[8]),
                FromFx = (float)GdVar.Float(a[9]), FromFz = (float)GdVar.Float(a[10]),
            };
            if (mk.Drink < 0 || mk.Drink >= B.Drinks.Length)
                return;
            Plan(mk);
            double elapsed = GdVar.Float(a[2]);
            ClientMaking = mk;
            MakesSeen++;
            var her = Lilith.Current;
            if (her == null)
                return;   // (Earl's stand-in, the server and tests: nothing to animate)
            her.Planner ??= PlanWorld;
            her.ServeRoutine(new Lilith.ServeSpec
            {
                Station = B.ServeStation(mk.Drink), GoWalk = ToSpec(mk.Go!), CarryWalk = ToSpec(mk.Carry!), HomeWalk = ToSpec(mk.Home!),
                Go = (float)mk.Legs.Go, Work = (float)mk.Legs.Work, Carry = (float)mk.Legs.Carry, Slide = (float)mk.Legs.Slide,
                Release = (float)mk.Legs.Release, Elapsed = (float)elapsed, HomeWait = (float)HomeWait,
                Hold = HoldModel(mk.Drink), Fill = B.Drinks[mk.Drink].Id, Pour = PourModel(mk.Drink), ReleaseAt = ReleaseBottom(mk), ReleaseVel = new Vec3(0, 0, mk.Dir * (float)SlideSpeed).ToUnity(),
                Shake = B.Shaken(mk.Drink),
            });
        }

    }
}
