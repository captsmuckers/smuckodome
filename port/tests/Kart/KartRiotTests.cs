// Wave 3 of the kart items (port-only, 2026-12-21: port/core/Kart/KartRiot.cs): the tank, the zombies, the police car, the ball and
// chain, the arms truck. For each: a hit, a way out of it, what stops it, and the CPUs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartRiotTests
    {
        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        sealed class Host : IKartRaceHost
        {
            public string Lab => "items";
            public bool Roof;
            public float WallZ = float.NaN;
            public List<string> Heard = new List<string>();
            public void Announce(string text, bool big) { }
            public void Snd(string ev, Vector3 pos, double size, double pitch) { }
            public void SndTo(int pid, string ev, double vol) => Heard.Add(ev);
            public void SndX(string ev, Vector3 pos, double size, double pitch, int skip) { }
            public void Fx(string kind, Vector3 pos, double size) { }
            public void LogLine(string line) { }
            public bool IsBot(int pid) => false;
            public bool InRoster(int pid) => false;
            public bool HasBody(int pid) => false;
            public void RecordStats() { }
            public double BotSkill(int pid) => 0.9;
            public double Ray(Vector3 a, Vector3 b)
            {
                if (b.Y - a.Y > 10f)
                    return Roof ? 0.2 : 1.0;
                if (float.IsNaN(WallZ) || (a.Z - WallZ) * (b.Z - WallZ) > 0f)
                    return 1.0;
                return Math.Abs(a.Z - WallZ) / Math.Max(Math.Abs(a.Z - b.Z), 1e-6);
            }
        }

        const double Dt = 1.0 / 60.0;
        readonly GodotGlobalRandom _g = new GodotGlobalRandom(11);
        KartRace _o = null!;
        Host _h = null!;
        /// <summary>How each kart drives: m/s round the lap, metres right of the middle.</summary>
        readonly Dictionary<int, (double S, double V, double Lat)> _way = new Dictionary<int, (double, double, double)>();

        /// <summary>Karts on the road, by lap distance, in that order from first place; 30 s into the race.</summary>
        List<KartRacer> Karts(params double[] s) => On("court", s);

        List<KartRacer> On(string track, params double[] s)
        {
            _h = new Host();
            _o = new KartRace(_h, GoldenTracks.Make(track), track) { Riot = true, RaceT = 30.0 };
            _way.Clear();
            for (int i = 0; i < s.Length; i++)
            {
                _o.Add(new KartRacer { Pid = i + 1, Cpu = true, Rank = i, Kart = new Body() });
                Way(_o.Racers[i], s[i], 0.0);
            }
            return _o.Racers;
        }

        static Body B(KartRacer r) => (Body)r.Kart!;

        void Way(KartRacer r, double s, double v, double lat = 0.0)
        {
            _way[r.Pid] = (s, v, lat);
            Place(r);
        }

        void Drive(KartRacer r, double v, double lat = 0.0) => Way(r, _way[r.Pid].S, v, lat);

        void Place(KartRacer r)
        {
            var (s, v, lat) = _way[r.Pid];
            Vector3 p = _o.RoadAt(s, lat), q = _o.RoadAt(s + 0.5, lat);
            var d = Vector3.Normalize(new Vector3(q.X - p.X, 0, q.Z - p.Z));
            B(r).Position = p + new Vector3(0, 0.4f, 0);
            B(r).BasisZ = -d;
            B(r).Velocity = d * (float)v;
            r.Prog = r.Laps * _o.T.LapLen + s;
        }

        void Run(double secs, Action? each = null)
        {
            for (int i = 0; i < (int)Math.Round(secs / Dt); i++)
            {
                _o.Clock += Dt;
                _o.RaceT += Dt;
                foreach (var r in _o.Racers)
                {
                    var (s, v, lat) = _way[r.Pid];
                    _way[r.Pid] = (s + v * Dt * (r.SpinT > 0.0 ? 0.5 : 1.0), v, lat);
                    Place(r);
                    _o.HazardTick(r, Vector2.Zero, Dt, 9.0);
                    _o.EffectTick(r, Dt);
                    r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                    r.SlickT = Math.Max(0.0, r.SlickT - Dt);
                    r.JetT = Math.Max(0.0, r.JetT - Dt);
                    r.ShieldT = Math.Max(0.0, r.ShieldT - Dt);
                }
                _o.Bumps();
                _o.Rank();
                _o.ItemsTick(Dt, _g);
                each?.Invoke();
            }
        }

        bool Fire(KartRacer r, string id, bool back = false)
        {
            KartRace.Disarm(r);
            r.GapT = 0.0;
            Assert.IsTrue(_o.Give(r, id));
            return _o.UseFront(r, back);
        }

        long N(string k) => _o.LabM.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L;
        KartThing? The(string kind) => _o.Things.Find(t => t.Kind == kind);

        // ------------------------------------------------------------------ BIGGER PROBLEM

        [Test]
        public void ATankForSixSeconds()
        {
            var rs = Karts(60, 40, 10);
            var me = rs[2];
            Assert.IsTrue(Fire(me, "tank"));
            Assert.AreEqual((KartRace.TankTime, "tank", 3), (me.TankT, me.Item, me.Slots[0].Ammo), "the first press makes it; three shells");
            Run(0.1);
            var (v, _, steer) = _o.EffectTick(me, 0.0);
            Assert.AreEqual((1.2, 0.8), (v, steer));
            // nothing stops it
            _o.Slow(me, 1.0, 0.5);
            Assert.IsFalse(_o.Spin(me, 1.0, null, "geyser") || _o.Hit(me, 1.0, rs[0], "test"));
            Assert.AreEqual(0.0, me.SlowT);
            // a shell: the nearest in front is hit
            Run(0.7);
            Assert.IsTrue(_o.UseFront(me, false));
            Run(1.5);
            Assert.AreEqual((1, 1), (rs[1].Spun, N("hit_shell")));
            // whoever it drives over; a zombie, a safe
            Way(rs[0], 30, 0);
            Way(rs[1], 200, 0);
            var z = _o.Put("zombie", rs[1], _o.RoadAt(22, 0.0));
            Drive(me, 14.0);
            Run(1.6);
            Assert.IsTrue(z.Gone);
            Assert.AreEqual(1, rs[0].Spun);
            Assert.Greater(N("hit_tank"), 0L);
            Run(3.0);
            Assert.AreEqual(0.0, me.TankT);
            Assert.AreEqual("", me.Item, "what's left of the shells goes with it");
            Assert.IsTrue(_o.Spin(me, 1.0, null, "geyser"), "a kart again");
        }

        [Test]
        public void TwoTanksAtMost()
        {
            var rs = Karts(80, 60, 40, 20);
            _o.RaceT = 5.0;
            Assert.IsFalse(Fire(rs[3], "tank"), "not at the start");
            _o.RaceT = 30.0;
            Assert.IsTrue(Fire(rs[3], "tank") && Fire(rs[2], "tank"));
            Assert.IsFalse(Fire(rs[1], "tank"));
            for (int k = 0; k < 500; k++)
            {
                rs[3].LastItem = "";
                Assert.AreNotEqual("tank", _o.RollItem(rs[3], KartClass.Guns, _g), "nobody rolls a third");
            }
            // oil still slides it; a thief gets nothing from it
            Assert.IsTrue(_o.Slip(rs[2], 1.0));
            Way(rs[1], 24, 0);
            Way(rs[3], 40, 0);
            Fire(rs[1], "revolver");
            Assert.AreEqual("tank", rs[3].Item);
        }

        // ------------------------------------------------------------------ DEAD WEIGHT

        [Test]
        public void ZombiesHangOn()
        {
            var rs = Karts(60, 20);
            Assert.IsTrue(Fire(rs[0], "zombies"));
            Assert.AreEqual(4, _o.Things.Count);
            Assert.IsTrue(_o.Things.All(z => _o.T.LapOf(z.Xz) < 59.0 && _o.T.RoadDist(z.Xz).D < _o.T.W * 0.5), "behind, on the road");
            Drive(rs[1], 13.0);
            Drive(rs[0], 13.0);
            Run(3.5);
            Assert.AreEqual(1L, N("grabbed"), "one to a kart");
            Assert.AreEqual(1, _o.Things.Count(z => z.Target == rs[1].Pid));
            Assert.AreEqual(KartRace.ClingK, _o.EffectTick(rs[1], 0.0).Speed, 1e-9);
            Assert.AreEqual(0, rs[1].Spun);
            Run(KartRace.ClingT);
            Assert.AreEqual(1.0, _o.EffectTick(rs[1], 0.0).Speed, 1e-9, "it lets go");
            Run(KartRace.ZombieLife);
            Assert.AreEqual(0, _o.Things.Count);
            // a hop into a drift, or a bump, throws it off; a shield never lets it on; mercy keeps it away
            foreach (var by in new[] { "drift", "bump", "shield", "mercy" })
            {
                rs = Karts(100, 20, 130);
                var z = _o.Put("zombie", rs[2], _o.RoadAt(20, 0.0));
                if (by == "shield") rs[1].ShieldT = 9.0;
                if (by == "mercy") rs[1].HazT = 1.0;
                Run(0.9);
                Assert.AreEqual(by == "drift" || by == "bump" ? rs[1].Pid : 0, z.Target, by);
                if (by == "drift") rs[1].C.Drift = true;
                if (by == "bump") Way(rs[2], 21, 0);
                Run(0.1);
                Assert.AreEqual(by != "mercy", z.Gone, by);
                Assert.AreEqual(by == "drift" || by == "bump" ? 1L : 0L, N("shaken"), by);
            }
        }

        [Test]
        public void ZombiesShuffleAndDie()
        {
            var rs = Karts(100, 14);
            var z = _o.Put("zombie", rs[0], _o.RoadAt(22, 1.0));
            Run(4.0);
            Assert.AreEqual(22.0 - 4.0 * KartRace.ZombieWalk, _o.T.LapOf(z.Xz), 0.6, "a metre a second, at the nearest kart");
            foreach (var by in new[] { "minigun", "rpg", "fire", "speaker" })
            {
                rs = Karts(100, 14);
                z = _o.Put("zombie", rs[0], _o.RoadAt(by == "speaker" ? 19 : 24, 0.0));
                Run(0.4);
                if (by == "fire") _o.Put("fire", rs[1], z.Pos);
                else Fire(rs[1], by);
                Run(1.0);
                Assert.IsTrue(z.Gone, by);
                Assert.AreEqual(0L, N("grabbed"));
            }
            // never more than eight
            rs = Karts(100, 14);
            for (int k = 0; k < 4; k++)
                Fire(rs[0], "zombies");
            Assert.AreEqual(KartRace.ZombieMax, _o.Things.Count);
        }

        // ------------------------------------------------------------------ SNITCH

        [Test]
        public void ThePoliceCarClearsItsLane()
        {
            var rs = Karts(100, 80, 60, 40);
            foreach (var r in rs)
                Drive(r, 13.0, r.Pid == 2 ? -3.5 : 2.0);
            var me = rs[3];
            Assert.IsTrue(Fire(me, "police"));
            var car = The("police")!;
            Assert.AreEqual(2.0, car.Wait, 0.2, "the lane of the next kart ahead");
            double t = 0.0, off = 0.0, first = 99.0;
            Run(KartRace.PoliceLife + 0.1, () =>
            {
                t += Dt;
                if (!car.Gone)
                    off = Math.Max(off, _o.T.RoadDist(car.Xz).D);
                if (rs[2].Spun > 0)
                    first = Math.Min(first, t);
            });
            Assert.GreaterOrEqual(first, 1.5, "you hear it first");
            Assert.AreEqual((1, 1, 0, 0), (rs[2].Spun, rs[0].Spun, rs[1].Spun, me.Spun), "everyone in its lane, not the one beside it, nor who called it");
            Assert.Less(off, _o.T.W * 0.5, "it keeps to the road");
            Assert.IsTrue(car.Gone);
            // someone right behind the caller has a moment too
            rs = Karts(60, 40, 20);
            Fire(rs[1], "police");
            Run(KartRace.PoliceArm - 0.05);
            Assert.AreEqual(0, rs[2].Spun);
            // a mine ends the pursuit
            rs = Karts(100, 40);
            Fire(rs[1], "police");
            _o.Put("mine", rs[0], _o.RoadAt(15, The("police")!.Wait));
            Run(3.0);
            Assert.AreEqual(1L, N("police_wrecked"));
            Assert.IsNull(The("police"));
        }

        // ------------------------------------------------------------------ BALL AND CHAIN

        [Test]
        public void TheBallGoesRound()
        {
            var rs = Karts(40, 40.5, 47);
            Way(rs[1], 40, 0, 3.2);
            Way(rs[0], 40, 0);
            Assert.IsTrue(Fire(rs[0], "ball"));
            Run(KartRace.BallTurn + 0.05);
            Assert.AreEqual((0, 1, 0), (rs[0].Spun, rs[1].Spun, rs[2].Spun), "one turn: whoever's beside it, not who's out of reach");
            var z = _o.Put("zombie", rs[2], _o.RoadAt(37.2, 0.0));
            Run(1.0);
            Assert.IsTrue(z.Gone, "and what lies about");
            Run(KartRace.BallT);
            Assert.AreEqual(0, _o.Things.Count);
            // its kart wrecked: the chain breaks; the speaker breaks it too
            Fire(rs[0], "ball");
            rs[0].HazT = 0.0;
            _o.Spin(rs[0], 1.0, null, "geyser");
            Run(0.05);
            Assert.IsNull(The("ball"));
            Run(4.0);
            Fire(rs[0], "ball");
            Way(rs[1], 47, 0);
            rs[1].HazT = 9.0;
            Fire(rs[1], "speaker");
            Assert.IsNull(The("ball"));
        }

        // ------------------------------------------------------------------ the arms truck

        [Test]
        public void TheArmsTruckComesOnce()
        {
            var rs = Karts(100, 60);
            _o.SetHooks(false);
            rs[0].Laps = 1;
            Place(rs[0]);
            Run(0.1);
            Assert.IsNull(The("truck"), "not yet half way round lap 2");
            Way(rs[0], _o.T.LapLen * 0.5 + 1.0, 13.0);
            Run(0.1);
            var t = The("truck")!;
            Assert.AreEqual(KartRace.TruckLead, _o.T.LapOf(t.Xz) - _way[1].S, 1.5, "just ahead of the leader");
            // ramming it: one weapon every half second, eight in all, and it slows you a little
            for (int k = 0; k < 60 * 10 && !t.Gone; k++)
            {
                Way(rs[0], _o.T.LapOf(t.Xz) - 1.0, 11.0);
                KartRace.Disarm(rs[0]);
                Run(Dt);
            }
            Assert.AreEqual(KartRace.TruckLoad, N("spilled"));
            Assert.IsTrue(t.Gone, "empty: it leaves");
            Assert.AreEqual(0, rs[0].Spun);
            Run(30.0);
            Assert.AreEqual(1L, N("truck"), "once a race");
            Assert.AreEqual(0, _o.Things.Count);
            // guns and rockets open it too, and what falls out can be picked up
            rs = Karts(60, 40);
            t = _o.Put("truck", null, _o.RoadAt(60, 0.0), x => { x.S = 60; x.Uses = 8; x.Since = -9.0; });
            Way(rs[1], 50, 11.0);
            Fire(rs[1], "minigun");
            Run(1.6);
            Assert.GreaterOrEqual(N("spilled"), 2L);
            var l = The("loose")!;
            Way(rs[1], _o.T.LapOf(l.Xz), 0, 0);
            B(rs[1]).Position = l.Pos + new Vector3(0, 0.4f, 0);
            KartRace.Disarm(rs[1]);
            _o.ItemsTick(Dt, _g);
            Assert.AreEqual(l.Item, rs[1].Item);
        }

        /// <summary>It goes round whoever called it (it doesn't hit them, so it mustn't be in them), and still gets the one ahead in its lane.</summary>
        [Test]
        public void ThePoliceGoRoundTheirCaller()
        {
            foreach (double lat in new[] { 0.0, 2.0, -2.0 })
            {
                var rs = Karts(100, 150);
                Way(rs[0], 100, 12.0, lat);
                Way(rs[1], 150, 12.0, lat);
                Assert.IsTrue(Fire(rs[0], "police"));
                double nearest = 99.0;
                for (int k = 0; k < 60 * 8 && The("police") is { } t; k++)
                {
                    Run(Dt);
                    nearest = Math.Min(nearest, new Vector2(t.Pos.X - B(rs[0]).Position.X, t.Pos.Z - B(rs[0]).Position.Z).Length());
                }
                Assert.Greater(nearest, 1.9, "beside its caller, " + lat);
                Assert.AreEqual((0, 1), (rs[0].Spun, rs[1].Spun), "and the other one's hit, " + lat);
            }
        }

        /// <summary>It's solid: a kart flat out into its back bumps off and stays behind it, one into its side is turned away; both open it.</summary>
        [Test]
        public void TheTruckIsSolid()
        {
            foreach (var (back, lat, v) in new[] { (12.0, 0.0, 30.0), (12.0, 0.9, 19.0) })
            {
                var rs = Karts(20);
                var t = _o.Put("truck", null, _o.RoadAt(60, 0.0), x => { x.S = 60; x.Uses = 8; x.Since = -9.0; });
                double nearest = 99.0;
                Way(rs[0], 60 - back, v, lat);
                var b = B(rs[0]);
                for (int k = 0; k < 60 * 3; k++)
                {
                    KartRace.Disarm(rs[0]);
                    _o.ItemsTick(Dt, _g);
                    b.Velocity += b.BasisZ * -(float)(12.0 * Dt);   // (its foot stays down)
                    b.Position += b.Velocity * (float)Dt;
                    // (its middle, seen from the truck: 3.7 long and 1.8 wide with the kart's own size; a knock takes a few ticks to turn it)
                    var f = Vector3.Normalize(new Vector3(t.Vel.X, 0, t.Vel.Z));
                    var d = b.Position - t.Pos;
                    nearest = Math.Min(nearest, Math.Max(Math.Abs(d.Dot(f)) / KartRace.TruckHalfL, Math.Abs(d.X * f.Z - d.Z * f.X) / KartRace.TruckHalfW));
                }
                Assert.Greater(nearest, 0.65, "never in it");
                Assert.Greater(N("spilled"), 0L);
                Assert.AreEqual(0, rs[0].Spun);
            }
        }

        /// <summary>On every track: the leader, just driving on, catches it and gets something out of it.</summary>
        [Test]
        public void TheTruckCanBeCaughtEverywhere()
        {
            foreach (var id in KartRace.TrackIds)
            {
                _h = new Host();
                _o = new KartRace(_h, KartTracks.Make(id)!, id) { Riot = true, RaceT = 80.0 };
                _way.Clear();
                var r = _o.Add(new KartRacer { Pid = 1, Cpu = true, Laps = 1, Kart = new Body() });
                _o.SetHooks(false);
                Way(r, _o.T.LapLen * 0.5 + 1.0, KartRace.BaseSpeed);
                Run(25.0);
                Assert.AreEqual(1L, N("truck"), id);
                Assert.Greater(N("spilled"), 0L, id);
            }
        }

        /// <summary>What lies or drives on Mount Kaboom's ramp is on it, not in it.</summary>
        [Test]
        public void OnTheRampNotInIt()
        {
            _h = new Host();
            _o = new KartRace(_h, KartTracks.Make("volcano")!, "volcano") { Riot = true, RaceT = 30.0 };
            _way.Clear();
            var r = _o.Add(new KartRacer { Pid = 1, Cpu = true, Laps = 1, Kart = new Body() });
            double s = _o.T.LapOf(new Vector2((float)VolcanoTrack.RampX, (float)VolcanoTrack.RampZ1 - 2f));
            Assert.AreEqual(0.06 + 1.3 * 0.8, _o.RoadAt(s, 1.0).Y, 0.1);
            Way(r, s + 3.0, 0.0);
            Assert.IsTrue(Fire(r, "crude"));
            Assert.Greater(The("oil")!.Pos.Y, 0.8f);
            Assert.AreEqual(0.0, _o.T.SurfaceH(new Vector2(0, -50)));
        }

        /// <summary>As the game is played (no --kart-wave3): no hook gives any of it, no truck comes; the Bat Phone and the rest are there.</summary>
        [Test]
        public void NoneOfItUnlessItsAskedFor()
        {
            var four = new[] { "tank", "zombies", "police", "ball" };
            CollectionAssert.AreEquivalent(four, KartRace.ItemTable.Where(d => d.Riot).Select(d => d.Id));
            foreach (bool on in new[] { false, true })
            {
                _h = new Host();
                _o = new KartRace(_h, KartTracks.Make("court")!, "court") { RaceT = 80.0 };
                Assert.IsFalse(_o.Riot, "off");
                _o.Riot = on;
                _way.Clear();
                for (int i = 0; i < 6; i++)
                    Way(_o.Add(new KartRacer { Pid = i + 1, Cpu = true, Laps = 1, Rank = i, Kart = new Body() }), _o.T.LapLen * 0.5 + 60.0 - 10.0 * i, KartRace.BaseSpeed);
                var got = new HashSet<string>();
                foreach (var r in _o.Racers)
                    foreach (KartClass c in Enum.GetValues(typeof(KartClass)))
                        for (int k = 0; k < 400; k++)
                            got.Add(_o.RollItem(r, c, _g));
                Assert.AreEqual(on ? 4 : 0, got.Count(id => four.Contains(id)));
                Assert.AreEqual(20, got.Count(id => !four.Contains(id)), "everything else, the phone too");
                _o.SetHooks(false);
                Run(12.0);
                Assert.AreEqual(on ? 1L : 0L, N("truck"));
            }
        }

        // ------------------------------------------------------------------ the CPUs

        [Test]
        public void CpusJoinIn()
        {
            int Want(string item, KartRacer r) => KartRace.ItemOf(item)!.Bot!(_o, r);
            var rs = Karts(40, 30, 10);
            foreach (var r in rs)
                _o.Reroll(r, _g, true);
            Assert.AreEqual(1, Want("police", rs[2]));
            Assert.AreEqual(0, Want("police", rs[0]), "nobody ahead");
            Assert.AreEqual(-1, Want("zombies", rs[0]));
            Assert.AreEqual(0, Want("zombies", rs[2]));
            Assert.AreEqual(0, Want("ball", rs[2]));
            Way(rs[1], 38, 0, 2.0);
            Assert.AreEqual(1, Want("ball", rs[0]));
            rs[2].RouteI = 0;
            Way(rs[1], 30, 0);
            Assert.AreEqual(1, Want("tank", rs[2]));
            int lane = 0, dead = 0, truck = 0;
            for (int pid = 101; pid <= 120; pid++)
            {
                double Steer(double lat, Action<KartRacer> scene)
                {
                    var r = Karts(20.0)[0];
                    _o.ByPid.Remove(r.Pid);
                    _way[pid] = _way[r.Pid];
                    r.Pid = pid;
                    _o.ByPid[pid] = r;
                    r.Lane = 0.0;
                    _o.Reroll(r, _g, true);
                    Way(r, 20, 13.0, lat);
                    scene(r);
                    _o.BotDrive(r, Dt, _g);
                    return r.Inp.Steer;
                }
                lane += Steer(1.5, r => _o.Put("police", null, _o.RoadAt(6, 1.5), t => { t.Wait = 1.5; t.Vel = new Vector3(0, 0, -24); })) < -0.3 ? 1 : 0;
                dead += Math.Abs(Steer(0.0, r => _o.Put("zombie", null, _o.RoadAt(31, 0.0)))) > 0.3 ? 1 : 0;
                truck += Steer(-3.0, r => { _o.SetHooks(false); foreach (var h in _o.Hooks) h.Shut = true; _o.Put("truck", null, _o.RoadAt(34, 0.0), t => t.Uses = 8); }) > 0.15 ? 1 : 0;
            }
            Assert.GreaterOrEqual(lane, 12, "out of the police car's lane");
            Assert.GreaterOrEqual(dead, 14, "round the zombies");
            Assert.AreEqual(20, truck, "and after the truck");
        }
    }
}
