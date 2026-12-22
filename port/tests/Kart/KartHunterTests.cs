// Wave 2 of the kart items (port-only, 2026-12-21: port/core/Kart/KartHunters.cs): what hunts you or falls on you. For each: a hit, a
// dodge, the warning before it, what stops it; the roofs; the last lap's double hooks; the CPUs using and dodging all of it.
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
    public class KartHunterTests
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
            _o = new KartRace(_h, GoldenTracks.Make(track), track) { RaceT = 30.0 };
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

        // ------------------------------------------------------------------ CLINGY

        /// <summary>It follows the road round the bends to the kart one place ahead, over the heads of others, never sooner than
        /// 1.5 s, and gets one that just drives on.</summary>
        [Test]
        public void TheMissileFindsItsWay()
        {
            foreach (var (gap, from) in new[] { (6.0, 10.0), (25.0, 10.0), (55.0, 40.0), (50.0, 200.0), (50.0, 430.0) })
            {
                var rs = Karts(from + gap, from);
                Drive(rs[0], 18.0, 1.5);
                Drive(rs[1], 18.0);
                Assert.IsTrue(Fire(rs[1], "clingy"));
                Assert.AreEqual(1, The("missile")!.Target);
                double t = 0.0, hit = -1.0, off = 0.0;
                Run(8.5, () =>
                {
                    t += Dt;
                    if (The("missile") is { } m)
                        off = Math.Max(off, _o.T.RoadDist(m.Xz).D);
                    if (hit < 0.0 && rs[0].Spun > 0)
                        hit = t;
                });
                Assert.Greater(hit, KartRace.MissileArm - 0.02, gap + " m ahead: time to do something");
                Assert.Less(off, _o.T.W * 0.5, "it keeps to the road");
                Assert.AreEqual(1, rs[1].Hits);
                Assert.AreEqual(1, N("hit_clingy"));
                Assert.AreEqual(0, _o.Things.Count);
            }
            // someone in between is flown over
            var all = Karts(80, 50, 30);
            foreach (var r in all)
                Drive(r, 18.0);
            _o.Rank();
            Fire(all[2], "clingy");
            Assert.AreEqual(2, The("missile")!.Target, "the next place, not the leader");
            The("missile")!.Target = 1;
            Run(8.5);
            Assert.AreEqual((1, 0), (all[0].Spun, all[1].Spun));
        }

        [Test]
        public void TheMissileCanBeBeaten()
        {
            // hard over at the last beep
            int away = 0;
            foreach (double late in new[] { 0.35, 0.42, 0.5, 0.58 })
            {
                var rs = Karts(40, 10);
                Drive(rs[0], 18.0, -3.5);
                Drive(rs[1], 18.0);
                Fire(rs[1], "clingy");
                bool gone = false;
                Run(8.0, () =>
                {
                    if (!gone && _o.MissileOn(rs[0]) is { M: { } m } on && on.T < late && m.Age > 1.0)
                        gone = true;
                    if (gone)
                        Drive(rs[0], 18.0, Math.Min(4.4, _way[1].Lat + 11.0 * Dt));
                });
                away += rs[0].Spun == 0 ? 1 : 0;
            }
            Assert.Greater(away, 0, "a swerve at the right moment");
            // smoke; a mine or a safe in its way; the speaker; a riot shield
            foreach (var by in new[] { "smoke", "mine", "safe", "speaker", "shield" })
            {
                var rs = Karts(60, 10);
                Drive(rs[0], 18.0);
                Fire(rs[1], "clingy");
                Run(1.0);
                var behind = _o.RoadAt(_way[1].S - 8.0, 0.0);
                if (by == "smoke")
                    Assert.IsTrue(Fire(rs[0], "smoke"));
                else if (by == "shield")
                    Fire(rs[0], "shield");
                else if (by != "speaker")
                    _o.Put(by, rs[0], behind);
                bool done = false;
                Run(8.0, () =>
                {
                    if (by == "speaker" && !done && _o.MissileOn(rs[0]).T < 0.6)
                        done = Fire(rs[0], "speaker");
                });
                Assert.AreEqual(0, rs[0].Spun, by);
                Assert.IsNull(The("missile"), by);
                if (by == "shield")
                    Assert.AreEqual(1, N("shield_pops"));
            }
        }

        [Test]
        public void FirstPlacesMissileJustFlies()
        {
            var rs = Karts(40, 10);
            Fire(rs[0], "clingy");
            Assert.IsTrue(The("missile")!.Lost);
            Run(8.5);
            Assert.AreEqual(0, rs[0].Spun + rs[1].Spun);
            Assert.AreEqual(0, _o.Things.Count);
        }

        // ------------------------------------------------------------------ TOP DOG TAX

        [Test]
        public void TheGunshipHuntsFirstPlace()
        {
            var rs = Karts(120, 60, 20);
            foreach (var r in rs)
                Drive(r, 18.0);
            Assert.IsTrue(Fire(rs[2], "gunship"));
            double t = 0.0;
            var bombs = new List<(double T, double From)>();
            var seen = new HashSet<int>();
            Run(12.0, () =>
            {
                t += Dt;
                foreach (var s in _o.Things.Where(x => x.Kind == "strike"))
                    if (seen.Add(s.Id))
                        bombs.Add((t, _o.Racers.Min(r => Vector2.Distance(s.Xz, new Vector2(B(r).Position.X, B(r).Position.Z)))));
            });
            Assert.AreEqual(3, bombs.Count);
            Assert.GreaterOrEqual(bombs[0].T, KartRace.ShipFlyIn - 0.02, "you hear it first");
            for (int i = 1; i < 3; i++)
                Assert.AreEqual(KartRace.ShipGap, bombs[i].T - bombs[i - 1].T, 0.05);
            Assert.IsTrue(bombs.All(b => b.From > KartRace.ShipR + 1.0), "a circle never lies on anyone");
            Assert.GreaterOrEqual(rs[0].Spun, 1, "who drives straight on is hit");
            Assert.AreEqual(0, rs[1].Spun + rs[2].Spun);
            Assert.IsNull(The("gunship"), "and it's off home");
        }

        [Test]
        public void TheGunshipIsFair()
        {
            // steering round the circles
            var rs = Karts(120, 20);
            Drive(rs[0], 18.0);
            Fire(rs[1], "gunship");
            Run(12.0, () => Drive(rs[0], 18.0, GdMath.MoveToward(_way[1].Lat, The("strike") is { } s && _o.T.LapOf(s.Xz) > _way[1].S - 2.0 ? 4.4 : 0.0, 6.0 * Dt)));
            Assert.AreEqual((3L, 0), (N("strikes"), rs[0].Spun), "round them");
            // letting someone past
            rs = Karts(120, 110, 20);
            foreach (var r in rs)
                Drive(r, 18.0);
            Fire(rs[2], "gunship");
            Run(2.0);
            Assert.AreEqual(1, The("gunship")!.Target);
            Drive(rs[0], 3.0);
            Run(2.0);
            Assert.AreEqual(2, The("gunship")!.Target, "the light goes to the new leader");
            // its caller is spared, even in first place
            rs = Karts(60, 20);
            _o.Rank();
            Fire(rs[1], "gunship");
            Way(rs[1], 90, 0);
            Run(0.1);
            Assert.AreEqual(1, The("gunship")!.Target);
            // under a roof: it waits, and gives up in the end
            rs = Karts(120, 20);
            _h.Roof = true;
            Fire(rs[1], "gunship");
            Run(KartRace.ShipFlyIn + KartRace.ShipWaits - 0.5);
            Assert.AreEqual(0L, N("strikes"));
            Assert.IsNotNull(The("gunship"));
            Run(4.0);
            Assert.AreEqual(0L, N("strikes"));
            Assert.IsNull(The("gunship"));
        }

        [Test]
        public void WhenAGunshipMayCome()
        {
            var rs = Karts(120, 60, 20);
            _o.RaceT = 10.0;
            Assert.IsFalse(Fire(rs[2], "gunship"), "not at the start");
            Assert.AreEqual("gunship", rs[2].Item, "it keeps it");
            for (int k = 0; k < 600; k++)
            {
                rs[2].LastItem = "";
                Assert.AreNotEqual("gunship", _o.RollItem(rs[2], KartClass.Boom, _g), "and nobody rolls one");
            }
            // the press brings the other weapon up
            _o.Give(rs[2], "rpg");
            rs[2].GapT = 0.0;
            Assert.IsFalse(_o.UseFront(rs[2], false));
            Assert.AreEqual(("rpg", "gunship"), (rs[2].Slots[0].Id, rs[2].Slots[1].Id));
            _o.RaceT = 21.0;
            Assert.IsTrue(Fire(rs[2], "gunship"));
            Assert.IsFalse(Fire(rs[1], "gunship"), "one at a time");
            Run(14.0);
            Assert.IsNull(The("gunship"));
            Assert.IsFalse(Fire(rs[1], "gunship"), "and a while between them");
            Run(KartRace.ShipCooldown);
            Assert.IsTrue(_o.ShipOk());
            rs[0].Laps = 2;
            Way(rs[0], _o.T.LapLen - 30.0, 0.0);
            Assert.IsFalse(_o.ShipOk(), "not on the winner's last metres");
        }

        // ------------------------------------------------------------------ HEAVY SAVINGS

        [Test]
        public void TheSafeFallsAndStays()
        {
            foreach (bool brakes in new[] { false, true })
            {
                var rs = Karts(40, 10);
                Drive(rs[0], 18.0);
                Assert.IsTrue(Fire(rs[1], "safe"));
                var d = The("safedrop")!;
                Assert.Greater(Vector2.Distance(d.Xz, new Vector2(B(rs[0]).Position.X, B(rs[0]).Position.Z)), 5f - 0.2f, "in front of it, never on it");
                if (brakes)
                    Drive(rs[0], 3.0);
                Run(KartRace.SafeWarn + 0.05);
                Assert.AreEqual(brakes ? 0 : 1, rs[0].Spun);
                Assert.IsNotNull(The("safe"));
                if (brakes)
                {
                    Drive(rs[1], 20.0);   // and now it's in everyone's way
                    Run(3.0);
                    Assert.AreEqual(1, rs[1].Spun, "whoever drives into it, its owner too");
                }
                Run(KartRace.SafeLife);
                Assert.AreEqual(0, _o.Things.Count, "then it's gone");
            }
        }

        [Test]
        public void ABlastOpensTheSafe()
        {
            var rs = Karts(60, 24, 10);
            var t = _o.Put("safe", rs[0], _o.RoadAt(30, 0.0));
            Run(0.3);
            Way(rs[1], 28.0, 0.0, 3.0);
            Assert.IsTrue(Fire(rs[2], "rpg"));
            rs[1].HazT = 5.0;   // (the bang itself doesn't get it)
            Run(1.5);
            Assert.IsTrue(t.Gone);
            Assert.AreEqual(1L, N("safe_open"));
            Assert.Greater(rs[1].C.BoostT, 0.0, "free speed for whoever's near");
            Assert.AreEqual(0.0, rs[0].C.BoostT);
        }

        [Test]
        public void NoSafeThroughARoof()
        {
            var rs = Karts(40, 10);
            _h.Roof = true;
            Assert.IsFalse(Fire(rs[1], "safe"));
            Assert.AreEqual("safe", rs[1].Item);
            _h.Roof = false;
            Assert.IsTrue(Fire(rs[1], "safe"));
            // nobody ahead in reach: right behind you
            rs = Karts(40, 10);
            Assert.IsTrue(Fire(rs[0], "safe"));
            Assert.AreEqual(33.0, _o.T.LapOf(The("safedrop")!.Xz), 1.0);
            // the tracks' own roofs
            foreach (var (id, x, z, want) in new[] { ("volcano", -76f, -20f, true), ("volcano", 0f, -48f, false), ("haunted", -60f, -87f, true), ("haunted", 0f, -20f, false), ("haunted", 60f, -106f, true) })
                Assert.AreEqual(want, KartTracks.Make(id)!.RoofOver(new Vector2(x, z)), id + " " + x + ", " + z);
            var city = KartTracks.Make("alley")!;
            foreach (var dip in city.Dips)
                Assert.IsTrue(city.RoofOver(city.AtLap((dip.S0 + dip.S1) * 0.5)), dip.Id);
            Assert.IsFalse(city.RoofOver(city.AtLap(20.0)));
        }

        // ------------------------------------------------------------------ PASS IT ON

        [Test]
        public void TheBombGoesRound()
        {
            // nobody bumps: it goes off on the one it stuck to
            var rs = Karts(30, 10);
            Assert.IsTrue(Fire(rs[1], "sticky"));
            Assert.AreEqual(1, The("sticky")!.Target);
            Run(KartRace.StickyFuse - 0.1);
            Assert.AreEqual(0, rs[0].Spun);
            Run(0.3);
            Assert.AreEqual((1, 1), (rs[0].Spun, rs[1].Hits));
            // a bump hands it on, and not straight back
            rs = Karts(30, 10, 29);
            var turned = new List<int>();
            _o.ThingTurned = t => turned.Add(t.Target);
            Fire(rs[1], "sticky");
            Run(1.0);
            Assert.AreEqual(1, The("sticky")!.Target == 1 ? 1 : 0 + turned.Count, "on one of the two that are touching");
            Assert.GreaterOrEqual(turned.Count, 1);
            Assert.LessOrEqual(turned.Count, 2, "0.7 s before it can go again");
            int has = The("sticky")!.Target;
            Way(_o.ByPid[has], 80, 0);
            Run(5.5);
            Assert.AreEqual(1, _o.ByPid[has].Spun, "whoever has it at the end");
            Assert.AreEqual(1, rs[0].Spun + rs[2].Spun, "and nobody else out there");
            // the speaker blows it off, a shield eats it
            foreach (var by in new[] { "speaker", "shield" })
            {
                rs = Karts(30, 10);
                Fire(rs[1], "sticky");
                Run(4.0);
                Fire(rs[0], by);
                Run(3.0);
                Assert.AreEqual(0, rs[0].Spun, by);
                Assert.IsNull(The("sticky"));
            }
            // nobody in reach: a mine
            rs = Karts(100, 10);
            Fire(rs[1], "sticky");
            Assert.AreEqual(("mine", "sticky"), (_o.Things.Single().Kind, _o.Things.Single().Item));
        }

        // ------------------------------------------------------------------ STICK-UP

        [Test]
        public void TheRevolverTakesYourWeapon()
        {
            var rs = Karts(24, 10);
            var (o, me) = (rs[0], rs[1]);
            _o.Give(o, "mines", 2);
            _o.Give(o, "rpg");
            var stole = new List<string>();
            _o.Stole = (a, b, id) => stole.Add(a.Pid + "<" + b.Pid + " " + id);
            Assert.IsTrue(Fire(me, "revolver"));
            CollectionAssert.AreEqual(new[] { "2<1 mines" }, stole);
            Assert.AreEqual(("rpg", ""), (o.Item, o.Slots[1].Id), "the back one slides up");
            Assert.AreEqual(("revolver", 2, "mines", 2), (me.Item, me.Slots[0].Ammo, me.Slots[1].Id, me.Slots[1].Ammo), "with what's left in it");
            Run(0.55);
            Assert.IsTrue(_o.UseFront(me, false));
            Assert.AreEqual("rpg", The("loose")!.Item, "hands full: it lies on the road");
            Run(0.55);
            Assert.IsTrue(_o.UseFront(me, false));
            Assert.AreEqual(0.8, o.SlowK, 1e-9, "nothing left to take: slowed");
            Assert.AreEqual(0, o.Spun);
            Assert.AreEqual("mines", me.Item);
            // no theft from a kart that was just wrecked, or from behind a riot shield, or past a wall
            foreach (var why in new[] { "mercy", "shield", "wall", "miss" })
            {
                rs = Karts(24, 10);
                _o.Give(rs[0], "rpg");
                if (why == "mercy") rs[0].HazT = 1.0;
                if (why == "shield") rs[0].ShieldT = 5.0;
                if (why == "wall") _h.WallZ = -17f;
                if (why == "miss") Drive(rs[0], 0.0, 3.0);
                Assert.IsTrue(Fire(rs[1], "revolver"));
                Assert.AreEqual("rpg", rs[0].Item, why);
                Assert.AreEqual(0.0, rs[0].ShieldT, why);
            }
        }

        // ------------------------------------------------------------------ HEARTBURN, SMOKE SHOW

        [Test]
        public void TheFlamethrowerBurnsYourTail()
        {
            foreach (var (gap, lat, want) in new[] { (5.0, 0.0, 1), (12.0, 0.0, 0), (5.0, 4.0, 0) })
            {
                var rs = Karts(30, 30 - gap);
                Drive(rs[0], 18.0);
                Drive(rs[1], 18.0, lat);
                Assert.IsTrue(Fire(rs[0], "flamer"));
                Run(KartRace.FlameWarm - 0.05);
                Assert.AreEqual(0, rs[1].Spun, "the pilot light first");
                Run(0.3);
                Assert.AreEqual(want, rs[1].Spun, gap + " m, " + lat);
                Run(1.6);
                Assert.IsTrue(rs[0].Slots[0].Empty);
                Assert.That(_o.Things.Count(t => t.Kind == "fire"), Is.InRange(3, 5), "and the road burns");
                Run(2.2);
                Assert.AreEqual(0, _o.Things.Count);
                Assert.AreEqual(0, rs[0].Spun);
            }
            // it lights oil
            var a = Karts(30, 200);
            _o.Put("oil", a[1], _o.RoadAt(25, 0), t => t.Uses = 3);
            Fire(a[0], "flamer");
            Run(0.8);
            Assert.AreEqual(1L, N("oil_lit"));
        }

        [Test]
        public void NobodyAimsThroughSmoke()
        {
            var rs = Karts(28, 10);
            Assert.AreEqual(rs[0], _o.InSights(rs[1], 1, 28.0, 8.0));
            Assert.IsTrue(Fire(rs[0], "smoke", true));
            Run(0.5);
            Assert.IsNull(_o.InSights(rs[1], 1, 28.0, 8.0));
            Assert.IsTrue(rs[1].SlowT <= 0.0 && rs[1].Spun == 0);
            Way(rs[1], 24, 0);   // in it: nothing happens to you
            Run(1.0);
            Assert.IsTrue(rs[1].SlowT <= 0.0 && rs[1].SlickT <= 0.0 && rs[1].Spun == 0);
            for (int k = 0; k < 9; k++)
                Fire(rs[0], "smoke");
            Assert.AreEqual(KartRace.SmokeMax, _o.Things.Count(t => t.Kind == "smoke"));
            Run(KartRace.SmokeLife + 0.1);
            Assert.AreEqual(0, _o.Things.Count);
        }

        // ------------------------------------------------------------------ the last lap

        [Test]
        public void TwoOnEveryHookOnTheLastLap()
        {
            var rs = Karts(40, 10);
            _o.SetHooks(false);
            int alarm = 0;
            _o.LastLapOn = () => alarm++;
            Run(0.1);
            Assert.IsFalse(_o.DoubleHooks);
            rs[0].Laps = 2;
            Run(0.1);
            Assert.IsTrue(_o.DoubleHooks);
            Run(0.1);
            Assert.AreEqual(1, alarm);
            rs[1].Laps = 1;
            var h = _o.Hooks[2];
            Way(rs[1], _o.T.LapOf(new Vector2(h.Pos.X, h.Pos.Z)), 0.0, 0.0);
            B(rs[1]).Position = h.Pos;
            var c = h.Class;
            _o.ItemsTick(Dt, _g);
            Assert.AreEqual((c, c), (rs[1].Slots[0].Class, rs[1].Slots[1].Class));
            Assert.IsTrue(rs[1].Slots[0].RollT > 0.0 && rs[1].Slots[1].RollT > 0.0, "both turning");
            // one lap in all: no last lap to speak of
            Karts(40);
            _o.Laps = 1;
            _o.SetHooks(false);
            Run(0.1);
            Assert.IsFalse(_o.DoubleHooks);
        }

        // ------------------------------------------------------------------ the limits, with everything at once

        [Test]
        public void StillNeverLongAndNeverTwice()
        {
            var rs = Karts(100, 90, 80, 70, 60, 50, 40, 30);
            foreach (var r in rs)
                Drive(r, 18.0, r.Pid % 3 - 1);
            var ended = new Dictionary<int, double>();
            double t = 0.0, soonest = 99.0;
            var ids = KartRace.ItemTable.Select(d => d.Id).ToArray();
            Run(60.0, () =>
            {
                t += Dt;
                var who = rs[(int)(t * 7) % rs.Count];
                if (who.Slots[0].Empty)
                    _o.Give(who, ids[_g.Randi() % (uint)ids.Length]);
                who.GapT = 0.0;
                _o.UseFront(who, _g.Randf() < 0.3);
                foreach (var r in rs)
                {
                    bool lost = r.SpinT > 0.0 || r.SlickT > 0.0;
                    if (lost && ended.TryGetValue(r.Pid, out double e) && e > 0.0)
                        soonest = Math.Min(soonest, t - e);
                    ended[r.Pid] = lost ? -1.0 : ended.TryGetValue(r.Pid, out e) && e < 0.0 ? t : ended.TryGetValue(r.Pid, out e) ? e : 0.0;
                    Assert.LessOrEqual(r.OutMax, KartRace.SpinCap + 0.03);
                }
            });
            Assert.Greater(N("spinouts"), 20L);
            Assert.GreaterOrEqual(soonest, KartRace.Mercy - 0.05);
        }

        // ------------------------------------------------------------------ the CPUs

        [Test]
        public void CpusKnowWhen()
        {
            int Want(string item, KartRacer r) => KartRace.ItemOf(item)!.Bot!(_o, r);
            var rs = Karts(45, 10);
            Assert.AreEqual(1, Want("clingy", rs[1]));
            Assert.AreEqual(0, Want("clingy", rs[0]), "nobody ahead");
            Assert.AreEqual(1, Want("gunship", rs[1]));
            Assert.AreEqual(0, Want("gunship", rs[0]));
            Assert.AreEqual(1, Want("safe", rs[1]));
            Assert.AreEqual(0, Want("sticky", rs[1]), "out of reach");
            Assert.AreEqual(0, Want("smoke", rs[0]));
            rs = Karts(26, 20);
            Assert.AreEqual(1, Want("sticky", rs[1]));
            Assert.AreEqual(0, Want("revolver", rs[1]), "nothing to take");
            _o.Give(rs[0], "rpg");
            Assert.AreEqual(1, Want("revolver", rs[1]));
            Assert.AreEqual(-1, Want("flamer", rs[0]));
            Assert.AreEqual(-1, Want("smoke", rs[0]));
            // a missile on its tail: shield, smoke, mines and the speaker all answer it
            rs = Karts(82, 10);
            Fire(rs[1], "clingy");
            Run(1.6);
            Assert.AreEqual(1, Want("shield", rs[0]));
            Run(0.4);
            Way(rs[1], 200, 0);
            foreach (var (id, want) in new[] { ("smoke", -1), ("mines", -1) })
                Assert.AreEqual(want, Want(id, rs[0]), id + " " + _o.MissileOn(rs[0]).T);
        }

        [Test]
        public void CpusDodgeAndShare()
        {
            double Steer(int pid, Action<KartRacer> scene, params double[] others)
            {
                var r = Karts(new[] { 20.0 }.Concat(others).ToArray())[0];
                _o.ByPid.Remove(r.Pid);
                _way[pid] = _way[r.Pid];
                r.Pid = pid;
                _o.ByPid[pid] = r;
                r.Lane = 0.0;
                _o.Reroll(r, _g, true);
                Drive(r, 18.0);
                scene(r);
                _o.BotDrive(r, Dt, _g);
                return r.Inp.Steer;
            }
            int strike = 0, safe = 0, missile = 0, flames = 0, bearer = 0, shy = 0;
            for (int pid = 101; pid <= 120; pid++)
            {
                strike += Math.Abs(Steer(pid, r => _o.Put("strike", null, _o.RoadAt(33, 0.0)))) > 0.3 ? 1 : 0;
                safe += Math.Abs(Steer(pid, r => _o.Put("safe", null, _o.RoadAt(33, 0.0)))) > 0.3 ? 1 : 0;
                missile += Math.Abs(Steer(pid, r => _o.Put("missile", null, _o.RoadAt(17, 0.0), t => { t.Target = r.Pid; t.Age = 2.0; }))) > 0.3 ? 1 : 0;
                flames += Math.Abs(Steer(pid, r => { _o.Give(_o.Racers[1], "flamer"); _o.UseFront(_o.Racers[1], true); }, 29.0)) > 0.3 ? 1 : 0;
                bearer += Steer(pid, r => { _o.Put("sticky", null, KP(r), t => t.Target = r.Pid); Drive(_o.Racers[1], 10.0, 3.5); }, 26.0) > 0.3 ? 1 : 0;
                shy += Steer(pid, r => { _o.Put("sticky", null, KP(r), t => t.Target = _o.Racers[1].Pid); Drive(_o.Racers[1], 18.0, 1.6); }, 23.0) < -0.2 ? 1 : 0;
            }
            Assert.GreaterOrEqual(strike, 14, "circles");
            Assert.GreaterOrEqual(safe, 14, "the safe");
            Assert.That(missile, Is.InRange(6, 18), "a swerve at the last beep, if they're sharp");
            Assert.GreaterOrEqual(flames, 12, "flames ahead");
            Assert.AreEqual(20, bearer, "with a bomb on the roof: at the nearest kart");
            Assert.GreaterOrEqual(shy, 10, "and away from one who has it");
        }

        static Vector3 KP(KartRacer r) => r.Kart!.Position;
    }
}
