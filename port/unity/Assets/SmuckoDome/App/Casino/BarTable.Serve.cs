using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using B = SmuckoDome.Core.Casino.BarRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// Lilith's realistic serving (the owner, 2026-12-19; Core <see cref="B.ServePlan"/>): every order gets the whole
    /// routine, one at a time in queue order (a shout still jumps the queue): she goes to the drink's station (the taps,
    /// the back shelf, the glass rack, the register), makes it, carries it to the buyer's spot behind the counter and
    /// slides it the last bit along the counter to them. 4-6 s an order. The server times it: one <c>_c_make</c> message
    /// per order (buyer, drink, her start and the buyer's spot; a joiner gets the one in the works with how far it's got)
    /// and every client walks her through the same legs (Lilith.ServeRoutine). The drink is spawned at the release, as
    /// before (the slide, wild slides and all). The buyer sees their order on the rail: the drink's button breathes and
    /// the LEDs say who's making it (diegetic, no screen text).
    /// </summary>
    public sealed partial class BarTable
    {
        /// <summary>Where she starts and rests (room space, her feet), facing the customers.</summary>
        public const float HomeZ = 2.0f, SpotX = 12.4f, SlideRun = 0.6f;
        /// <summary>Back home after this long with nothing to make (the clients walk her there).</summary>
        public const double HomeAfter = 2.5;

        /// <summary>Her work points (room space, her feet, the way she faces; Godot axes): CasinoRoom.LilithPoints makes
        /// them for her; the server plans her walks between the same ones.</summary>
        public static readonly (string Name, float X, float Z, Vec3 Face)[] Stations =
        {
            ("home", CasinoRoom.LilithX, HomeZ, new Vec3(-1, 0, 0)),
            ("taps", 12.4f, 2.95f, new Vec3(-1, 0, 0)),
            ("shelf", 14.0f, 1.2f, new Vec3(1, 0, 0)),
            ("glasses", 14.0f, 4.9f, new Vec3(1, 0, 0)),
            ("register", 13.8f, -0.2f, new Vec3(0, 0, -1)),
        };

        public static (float X, float Z) StationAt(string name)
        {
            foreach (var s in Stations)
                if (s.Name == name)
                    return (s.X, s.Z);
            return (CasinoRoom.LilithX, HomeZ);
        }

        static double Dist(float ax, float az, float bx, float bz) => Math.Sqrt((double)(ax - bx) * (ax - bx) + (double)(az - bz) * (az - bz));

        /// <summary>One order in the works.</summary>
        public sealed class Making
        {
            public int Pid, Drink;
            public bool Calm, Ret, Released;
            public double T0;
            public B.ServeLegs Legs;
            /// <summary>Room space: where she started, her spot behind the counter, the drink's stop along the counter and
            /// which way it slides (+1 / -1 along Z).</summary>
            public float FromX, FromZ, SpotX, SpotZ, Tz, Dir;
        }

        Making? _making;
        float _herX = CasinoRoom.LilithX, _herZ = HomeZ;
        double _freeAt = -100.0;
        /// <summary>The order she's making now (null: none). Labs read it.</summary>
        public Making? MakingNow => _making;
        /// <summary>Orders she has started (labs).</summary>
        public int Started;

        /// <summary>The server's serving, every tick: release the drink, finish, start the next order.</summary>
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
                _freeAt = _now;
                _making = null;
            }
            while (_making == null && (_calm.Count > 0 || O.Queue.Count > 0))
                StartServe();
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
            if (pd.Z < CasinoRoom.BarZ0 && pd.X > CasinoRoom.BarX - 0.2f)
            {
                // (at the counter's north return: she stands behind it, sets it on its far edge and slides it across)
                mk.Ret = true;
                mk.Tz = CasinoRoom.BarZ0 + 0.2f;
                mk.Dir = -1f;
                mk.SpotX = Math.Clamp(pd.X, CasinoRoom.BarX + CasinoRoom.BarD * 0.5f + 0.25f, CasinoRoom.RetX1 - 0.25f);
                mk.SpotZ = CasinoRoom.BarZ0 + 1.2f;
            }
            else
            {
                float lo = CasinoRoom.BarZ0 + 0.3f, hi = CasinoRoom.BarZ1 - 0.3f;
                mk.Tz = Math.Clamp(pd.Z, lo, hi);
                // she comes from her station's side and slides it the last 0.6 m on toward the buyer
                mk.Dir = mk.Tz >= sz ? 1f : -1f;
                mk.SpotZ = mk.Tz - mk.Dir * SlideRun;
                if (mk.SpotZ < lo || mk.SpotZ > hi)
                {
                    mk.Dir = -mk.Dir;
                    mk.SpotZ = mk.Tz - mk.Dir * SlideRun;
                }
                mk.SpotX = SpotX;
            }
            bool home = _now - _freeAt >= HomeAfter;
            mk.FromX = home ? CasinoRoom.LilithX : _herX;
            mk.FromZ = home ? HomeZ : _herZ;
            mk.Legs = Plan(mk);
            _making = mk;
            Started++;
            Bcast("_c_make", MakeArgs(mk, 0.0));
        }

        /// <summary>The legs for an order (server and every client: the same floats in, the same legs out).</summary>
        static B.ServeLegs Plan(Making mk)
        {
            var (sx, sz) = StationAt(B.ServeStation(mk.Drink));
            return B.ServePlan(mk.Drink, Dist(mk.FromX, mk.FromZ, sx, sz), Dist(sx, sz, mk.SpotX, mk.SpotZ));
        }

        /// <summary>_c_make's args: buyer, drink, seconds already done (a joiner), her start, her spot, return?, slide way.</summary>
        static object?[] MakeArgs(Making mk, double elapsed) => new object?[]
        {
            (long)mk.Pid, (long)mk.Drink, elapsed, (double)mk.FromX, (double)mk.FromZ, (double)mk.SpotX, (double)mk.SpotZ, mk.Ret ? 1L : 0L, (double)mk.Dir,
        };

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

        /// <summary>The glass she carries for a drink (the kit's, where it's installed).</summary>
        public static string HoldModel(int di) => KitGlass.TryGetValue(B.Drinks[di].Id, out var g) ? g : (B.Drinks[di].Card ? "" : "bar/glass");

        void OnMake(List<object?> a)
        {
            if (a.Count < 9)
                return;
            var mk = new Making
            {
                Pid = (int)I(a[0]), Drink = (int)I(a[1]), FromX = (float)GdVar.Float(a[3]), FromZ = (float)GdVar.Float(a[4]),
                SpotX = (float)GdVar.Float(a[5]), SpotZ = (float)GdVar.Float(a[6]), Ret = I(a[7]) != 0, Dir = (float)GdVar.Float(a[8]),
            };
            if (mk.Drink < 0 || mk.Drink >= B.Drinks.Length)
                return;
            mk.Legs = Plan(mk);
            double elapsed = GdVar.Float(a[2]);
            ClientMaking = mk;
            MakesSeen++;
            var her = Lilith.Current;
            if (her == null)
                return;   // (Earl's stand-in, the server and tests: nothing to animate)
            string station = B.ServeStation(mk.Drink);
            Vec3 face = mk.Ret ? new Vec3(0, 0, -1) : new Vec3(-1, 0, 0);
            her.ServeRoutine(new Lilith.ServeSpec
            {
                Station = station,
                Spot = (L.C + new Vec3(mk.SpotX, 0, mk.SpotZ)).ToUnity(),
                SpotFace = face.ToUnity(),
                Go = (float)mk.Legs.Go, Work = (float)mk.Legs.Work, Carry = (float)mk.Legs.Carry, Slide = (float)mk.Legs.Slide,
                Release = (float)mk.Legs.Release, Elapsed = (float)elapsed, Hold = HoldModel(mk.Drink),
            });
        }

        int _lightOn = -1;

        /// <summary>The order light: while my order is waiting or being made, its drink's buttons breathe softly (both
        /// rails); back to normal when it's out.</summary>
        void OrderLight()
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return;
            int od = MyBar.ContainsKey("ord") ? (int)I(MyBar.Get("ord", -1L)) : -1;
            if (od != _lightOn && _lightOn >= 0)
                Breathe(_lightOn, -1f);
            _lightOn = od;
            if (od < 0)
                return;
            bool making = I(MyBar.Get("ahead", 0L)) == 0;
            float k = 0.5f + 0.5f * MathF.Sin(UnityEngine.Time.time * (making ? 4.5f : 2.2f));
            Breathe(od, k);
        }

        /// <summary>A drink's rail buttons at brightness 0.55..1.25 (k 0..1), or back to normal (k &lt; 0).</summary>
        void Breathe(int di, float k)
        {
            foreach (var bid in new[] { "d" + di, "k0.r" + di })
            {
                if (!Btn.All.TryGetValue(Id + "|" + bid, out var b) || b.Cap == null || !(b.Cap.GetComponent<UnityEngine.Renderer>() is UnityEngine.Renderer r))
                    continue;
                var c = b.Color;
                float f = k < 0f ? (ButtonLit(bid) ? 1f : 0.35f) : 0.55f + 0.7f * k;
                r.material.color = new UnityEngine.Color(Math.Min(1f, c.R * f), Math.Min(1f, c.G * f), Math.Min(1f, c.B * f));
            }
        }
    }
}
