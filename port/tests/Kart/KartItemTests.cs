// The redesigned kart items (port-only, 2026-12-21: port/core/Kart/KartItems.cs, KartItemRules.cs, KartThings.cs, KartHooks.cs,
// KartBot.Items.cs): the hooks and their refills, the odds by place, the two slots, every item's hit and miss, the limits on
// being hit, dropped weapons, and what the CPUs do about it all.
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
    public class KartItemTests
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
            /// <summary>A wall across the course at this z (NaN: none).</summary>
            public float WallZ = float.NaN;
            public void Announce(string text, bool big) { }
            public void Snd(string ev, Vector3 pos, double size, double pitch) { }
            public void SndTo(int pid, string ev, double vol) { }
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
                if (float.IsNaN(WallZ) || (a.Z - WallZ) * (b.Z - WallZ) > 0f)
                    return 1.0;
                return Math.Abs(a.Z - WallZ) / Math.Max(Math.Abs(a.Z - b.Z), 1e-6);
            }
        }

        const double Dt = 1.0 / 60.0;
        readonly GodotGlobalRandom _g = new GodotGlobalRandom(7);
        KartRace _o = null!;
        Host _h = null!;

        /// <summary>n karts standing on Maple Court's first straight (it runs toward -Z from the line), all facing up it. (The old
        /// layout, kept for tests: every row has a straight before it. On the speedway a CPU only looks for a hook past a bend once it's round.)</summary>
        List<KartRacer> Karts(params (double X, double Z)[] at)
        {
            _h = new Host();
            _o = new KartRace(_h, GoldenTracks.Make("court"), "court");
            for (int i = 0; i < at.Length; i++)
                _o.Add(new KartRacer { Pid = i + 1, Cpu = true, Rank = i, Prog = 200.0, Kart = new Body { Position = new Vector3((float)at[i].X, 0.42f, (float)at[i].Z) } });
            return _o.Racers;
        }

        static Body B(KartRacer r) => (Body)r.Kart!;

        /// <summary>Seconds of the race: the timers the engine runs, the hazards' mercy, the items.</summary>
        void Run(double secs, Action? each = null)
        {
            for (int i = 0; i < (int)Math.Round(secs / Dt); i++)
            {
                _o.Clock += Dt;
                _o.RaceT += Dt;
                foreach (var r in _o.Racers)
                {
                    B(r).Position += B(r).Velocity * (float)Dt;
                    _o.HazardTick(r, Vector2.Zero, Dt);
                    _o.EffectTick(r, Dt);
                    r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                    r.SlickT = Math.Max(0.0, r.SlickT - Dt);
                    r.JetT = Math.Max(0.0, r.JetT - Dt);
                    r.ShieldT = Math.Max(0.0, r.ShieldT - Dt);
                }
                _o.ItemsTick(Dt, _g);
                each?.Invoke();
            }
        }

        void Arm(KartRacer r, string id, int ammo = -1)
        {
            KartRace.Disarm(r);
            r.GapT = 0.0;
            Assert.IsTrue(_o.Give(r, id, ammo));
        }

        long N(string k) => _o.LabM.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L;

        // ------------------------------------------------------------------ the table and the odds

        [Test]
        public void TheTableIsSound()
        {
            Assert.AreEqual(23, KartRace.ItemTable.Count, "22 and the phone");
            foreach (KartClass c in Enum.GetValues(typeof(KartClass)))
                for (int third = 0; third < 3; third++)
                    Assert.Greater(KartRace.ItemTable.Where(d => d.Class == c && !d.Big).Sum(d => d.Weight[third]), 0, c + " has something for third " + third);
            foreach (var d in KartRace.ItemTable)
            {
                Assert.IsTrue(d.Bot != null && (d.Use != null || (d.Firing != null && d.Rate > 0.0)), d.Id + " does something and the CPUs know how");
                Assert.IsTrue(d.Ammo.All(a => a > 0) && (d.Weight.Sum() > 0 || d.Id == KartRace.Phone) && d.Sound != "" && d.Name != "", d.Id);
                Assert.AreEqual(KartRace.ItemTable.IndexOf(d), KartRace.ItemIndex(d.Id));
            }
        }

        [Test]
        public void ThePlaceDecidesTheOdds([Values(false, true)] bool big)
        {
            var rs = Karts(Enumerable.Range(0, 9).Select(i => (0.0, -10.0 - i * 6)).ToArray());
            _o.RaceT = 60.0;   // (a gunship may come)
            if (!big)
                _o.Give(rs[8], "police", 1);   // (one of the three is about: no hook gives another)
            foreach (KartClass c in Enum.GetValues(typeof(KartClass)))
                foreach (var (rank, third) in new[] { (1, 0), (4, 1), (8, 2) })
                {
                    var r = rs[rank];
                    var got = new Dictionary<string, int>();
                    for (int k = 0; k < 4000; k++)
                    {
                        r.LastItem = "";
                        string id = _o.RollItem(r, c, _g);
                        while (id == KartRace.Phone)   // (last place's own: KartLilithTests)
                            id = _o.RollItem(r, c, _g);
                        got[id] = got.TryGetValue(id, out int v) ? v + 1 : 1;
                    }
                    double sum = KartRace.ItemTable.Where(d => d.Class == c && (big || !d.Big)).Sum(d => d.Weight[third]);
                    foreach (var d in KartRace.ItemTable)
                        Assert.AreEqual(d.Class == c && (big || !d.Big) ? d.Weight[third] / sum : 0.0, (got.TryGetValue(d.Id, out int v) ? v : 0) / 4000.0, 0.035, d.Id + " for rank " + rank);
                }
            int leader = 0, again = 0;
            for (int k = 0; k < 4000; k++)
            {
                rs[0].LastItem = "";
                leader += _o.RollItem(rs[0], KartClass.Guns, _g) == "minigun" ? 1 : 0;
                rs[8].LastItem = "strapon";
                again += _o.RollItem(rs[8], KartClass.Go, _g) == "strapon" ? 1 : 0;
            }
            Assert.Less(leader, 4000 / 9 / 2, "first place hardly gets a gun for the kart ahead");
            Assert.AreEqual(0.25, again / 4000.0, 0.03, "the same twice is rolled again");
        }

        [Test]
        public void SmallFieldsHaveOneLeader()
        {
            var rs = Karts((0, -10), (0, -20), (0, -30), (0, -40));
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2 }, rs.Select(r => _o.Third(r)).ToArray());
            rs = Karts((0, -10));
            Assert.AreEqual(1, _o.Third(rs[0]), "alone: the middle's");
        }

        // ------------------------------------------------------------------ hooks and slots

        [Test]
        public void EveryPeerHangsTheSameHooks()
        {
            foreach (var id in KartRace.TrackIds)
                foreach (long seed in new long[] { 0, 5, 77 })
                {
                    var t = KartTracks.Make(id)!;
                    t.ApplyRows(seed);
                    var a = KartRace.MakeHooks(t, seed);
                    var b = KartRace.MakeHooks(t, seed);
                    CollectionAssert.AreEqual(a.Select(h => h.Class), b.Select(h => h.Class), id);
                    CollectionAssert.AreEqual(t.HookRows.SelectMany(t.RowSpots), a.Select(h => h.Pos), id + ": where the rows are");
                    foreach (var row in a.GroupBy(h => h.Row))
                        Assert.AreEqual(Math.Min(4, row.Count()), row.Select(h => h.Class).Distinct().Count(), id + ": a row shows different kinds");
                }
        }

        /// <summary>Every track, classic and seeded rows: at any racing pace nobody holds an item before 100 m; a row near the line is
        /// shut (nobody can take from it, and no CPU steers for it) until 15 s, then works like the others.</summary>
        [Test]
        public void NothingToGrabRightAfterTheStart()
        {
            int shut = 0;
            foreach (var id in KartRace.TrackIds)
                foreach (long seed in new long[] { 0, 3, 40 })
                    foreach (double v in new[] { 3.0, 8.0, 13.5, 20.0 })
                    {
                        _h = new Host();
                        var t = KartTracks.Make(id)!;
                        t.ApplyRows(seed);
                        _o = new KartRace(_h, t, id) { BoxSeed = seed };
                        _o.SetHooks();
                        foreach (var h in _o.Hooks)
                            Assert.AreEqual(t.RowS(t.HookRows[h.Row]) < 120.0, h.Shut && !h.Up, id);
                        shut += _o.Hooks.Count(h => h.Shut);
                        for (int lane = 0; lane < t.BoxN; lane++)
                            _o.Add(new KartRacer { Pid = lane + 1, Cpu = true, Kart = new Body() });
                        for (double s = -10.0; s < 130.0; s += v * Dt)
                        {
                            _o.RaceT += Dt;
                            for (int k = 0; k < _o.Racers.Count; k++)   // a kart down the middle of every lane of the row ahead
                            {
                                var r = _o.Racers[k];
                                var row = t.HookRows.OrderBy(b => Math.Abs(t.RowS(b) - s)).First();
                                var spot = t.RowSpots(row)[k];
                                double lat = Vector2.Dot(new Vector2(spot.X, spot.Z) - t.RowCenter(row), t.RowRight(row));
                                B(r).Position = _o.RoadAt(s, lat) + new Vector3(0, 0.4f, 0);
                                r.Prog = Math.Max(s, 0.0);
                            }
                            _o.ItemsTick(Dt, _g);
                            foreach (var r in _o.Racers)
                                Assert.IsTrue(s >= 100.0 || (r.Slots[0].Empty && r.Slots[1].Empty), id + " seed " + seed + ": armed at " + s + " m, " + _o.RaceT + " s");
                        }
                        _o.RaceT = 15.1;
                        foreach (var r in _o.Racers)
                            B(r).Position = new Vector3(0, 500, 0);
                        for (int i = 0; i < 200; i++)
                            _o.ItemsTick(Dt, _g);
                        Assert.IsTrue(_o.Hooks.All(h => h.Up && !h.Shut), id + ": all open after 15 s");
                    }
            Assert.Greater(shut, 0);
        }

        [Test]
        public void ASnatchedHookComesBackWithAnotherKind()
        {
            var rs = Karts((0, 0));
            _o.SetHooks(false);
            var h = _o.Hooks[0];
            for (int k = 0; k < 12; k++)
            {
                var was = h.Class;
                int rev = _o.HooksRev;
                KartRace.Disarm(rs[0]);
                B(rs[0]).Position = h.Pos;
                Run(Dt);
                Assert.IsFalse(h.Up);
                Assert.Greater(_o.HooksRev, rev);
                Assert.AreEqual(was, rs[0].Slots[0].Class, "the kind that hung there");
                B(rs[0]).Position = new Vector3(0, 0.42f, 5);
                Run(KartRace.HookRefill - 0.1);
                Assert.IsFalse(h.Up, "2.5 s");
                Run(0.2);
                Assert.IsTrue(h.Up);
                Assert.AreNotEqual(was, h.Class, "never the same again");
                Assert.LessOrEqual(_o.Hooks.Count(x => x.Row == h.Row && x.Class == KartClass.Go), 1, "one gas bottle a row");
            }
        }

        [Test]
        public void ABigFieldIsFedFaster()
        {
            foreach (var (n, want) in new[] { (2, 2.5), (6, 2.5), (11, 1.85), (16, 1.2) })
            {
                Karts(Enumerable.Range(0, n).Select(i => (0.0, -10.0 - i)).ToArray());
                Assert.AreEqual(want, _o.Refill, 1e-9, n + " karts");
            }
        }

        [Test]
        public void TwoSlotsInOrder()
        {
            var rs = Karts((0, 0));
            var r = rs[0];
            _o.SetHooks(false);
            Assert.IsTrue(_o.Load(r, KartClass.Go));
            Assert.IsFalse(_o.UseFront(r, false), "still turning");
            Run(0.3);
            Assert.IsTrue(_o.Load(r, KartClass.Dirty));
            Assert.IsFalse(_o.Load(r, KartClass.Guns), "full");
            Run(0.7);
            Assert.AreEqual(KartClass.Go, KartRace.ItemOf(r.Slots[0].Id)!.Class);
            Assert.IsFalse(r.Slots[1].Ready, "0.9 s each");
            Run(0.4);
            string second = r.Slots[1].Id;
            Assert.AreEqual(KartClass.Dirty, KartRace.ItemOf(second)!.Class);
            // full: the hook keeps its weapon
            B(r).Position = _o.Hooks[0].Pos;
            Run(0.1);
            Assert.IsTrue(_o.Hooks[0].Up);
            B(r).Position = new Vector3(0, 0.42f, 5);
            // the front one fires till it's spent, then the back one slides up
            int n = r.Slots[0].Ammo;
            for (int k = 0; k < n; k++)
            {
                Assert.AreEqual(KartClass.Go, KartRace.ItemOf(r.Item)!.Class);
                Assert.IsTrue(_o.UseFront(r, false));
                Run(1.0);
            }
            Assert.AreEqual(second, r.Item);
            Assert.IsTrue(r.Slots[1].Empty);
        }

        [Test]
        public void HeldGunsRunDry()
        {
            var r = Karts((0, 0))[0];
            Arm(r, "minigun");
            Assert.IsTrue(_o.UseFront(r, false));
            Run(1.0);
            Assert.IsTrue(r.Firing);
            Assert.AreEqual(15, r.Slots[0].Ammo, 1);
            Assert.IsFalse(_o.UseFront(r, false), "already firing");
            Assert.AreEqual(0.92, _o.EffectTick(r, 0.0).Speed, 1e-9, "a little slower while it fires");
            Run(1.6);
            Assert.IsFalse(r.Firing);
            Assert.IsTrue(r.Slots[0].Empty);
        }

        // ------------------------------------------------------------------ a hit and a miss for every item (up the straight is -Z)

        static readonly object[] Cases =
        {
            // item, behind?, where a victim is hit, where it isn't
            new object[] { "minigun", false, 0.0, -30.0, 4.5, -25.0 }, new object[] { "minigun", true, 0.0, 5.0, 4.5, 4.0 },
            new object[] { "shotgun", false, 2.0, -18.0, 0.0, -22.0 }, new object[] { "shotgun", true, -2.0, -2.0, 0.0, 2.0 },
            new object[] { "uzis", false, 4.0, -11.0, 4.0, -15.0 }, new object[] { "rpg", false, 0.0, -40.0, 4.5, -40.0 },
            new object[] { "rpg", true, 0.0, 4.0, 4.0, 4.0 }, new object[] { "molotov", false, 0.0, -24.0, 4.5, -24.0 },
            new object[] { "molotov", true, 0.0, -5.0, 4.0, -5.0 }, new object[] { "speaker", false, -4.0, -14.0, 4.0, -18.0 },
        };

        [TestCaseSource(nameof(Cases))]
        public void HitsAndMisses(string item, bool back, double hx, double hz, double mx, double mz)
        {
            foreach (bool hit in new[] { true, false })
            {
                var rs = Karts((0, -10), hit ? (hx, hz) : (mx, mz));
                var (me, o) = (rs[0], rs[1]);
                Arm(me, item);
                Assert.IsTrue(_o.UseFront(me, back));
                bool burned = false;
                Run(2.6, () => burned |= o.SlowT > 0.0);
                bool got = item == "uzis" ? N("hit_uzis") >= 1 : o.Spun == 1;
                Assert.AreEqual(hit, got, item + (hit ? " hits" : " misses"));
                if (!hit && item != "molotov")
                    Assert.IsFalse(burned, item + " does nothing at all to one it misses");
                if (item == "uzis")   // (tires, no spin; standing there it gets them shot out again)
                    Assert.IsTrue(o.Spun == 0 && me.Hits == N("hit_uzis"));
                else
                    Assert.AreEqual(hit ? 1 : 0, me.Hits, item);
                Assert.AreEqual(Vector3.Zero, B(o).Velocity, "and nobody is ever shoved");
                Assert.AreEqual(0, me.Spun, "nor the shooter hurt");
            }
        }

        [TestCase("crude")]
        [TestCase("mines")]
        [TestCase("decoy")]
        public void Traps(string item)
        {
            foreach (double lane in new[] { 0.5, 4.5 })
            {
                var rs = Karts((0, -10), (lane, 12));
                Arm(rs[0], item);
                Assert.IsTrue(_o.UseFront(rs[0], false), "always behind, whichever way");
                Assert.AreEqual(1, _o.Things.Count);
                Assert.Greater(_o.Things[0].Pos.Z, -10f, "behind it");
                Run(1.0);
                Assert.AreEqual(0, rs[0].Spun + (rs[0].SlickT > 0 ? 1 : 0), "its owner sits clear of it");
                B(rs[1]).Velocity = new Vector3(0, 0, -14);
                bool slid = false;
                Run(2.0, () => slid |= rs[1].SlickT > 0.0);
                Assert.AreEqual(lane < 1.0, slid || rs[1].Spun > 0, item + " in lane " + lane);
                Assert.AreEqual(item == "crude", slid || lane > 1.0 && item == "crude", "oil slides, the others spin");
            }
        }

        [Test]
        public void BoostsAndTheStrapOn()
        {
            var rs = Karts((0, -10), (1.5, -10), (0, 5));
            Arm(rs[2], "huffer");
            Assert.AreEqual(3, rs[2].Slots[0].Ammo, "the back gets three charges");
            _o.UseFront(rs[2], false);
            Assert.AreEqual(KartRace.HufferT, rs[2].C.BoostT, 1e-9);
            Assert.AreEqual(KartRace.HufferPow, rs[2].C.BoostPow, 1e-9);
            Arm(rs[0], "strapon");
            _o.UseFront(rs[0], false);
            Run(0.1);
            Assert.AreEqual(1, rs[1].Spun, "whoever it touches");
            _o.Blast(B(rs[0]).Position, 3.0, 1.1, 9, "test");
            Assert.AreEqual(0, rs[0].Spun, "nothing stops it");
            Run(3.5);
            _o.Blast(B(rs[0]).Position, 3.0, 1.1, 9, "test");
            Assert.AreEqual(1, rs[0].Spun, "until it's burned out");
        }

        [Test]
        public void TheShieldEatsOneOfAnything()
        {
            foreach (var by in new[] { "blast", "oil", "minigun", "hazard" })
            {
                var rs = Karts((0, -10), (0, -20));
                var o = rs[1];
                Arm(o, "shield");
                _o.UseFront(o, false);
                switch (by)
                {
                    case "blast": _o.Blast(B(o).Position, 3.0, 1.1, 1, "test"); break;
                    case "oil": _o.Put("oil", rs[0], B(o).Position, t => t.Uses = 3); Run(0.1); break;
                    case "minigun": Arm(rs[0], "minigun"); _o.UseFront(rs[0], false); Run(0.75); break;
                    case "hazard": _o.Spin(o, 1.0, null, "geyser"); break;
                }
                Assert.AreEqual(0.0, o.ShieldT, by);
                Assert.IsTrue(o.Spun == 0 && o.SlickT <= 0.0 && o.SlowT <= 0.0, by + " did nothing else");
                foreach (var t in _o.Things.ToArray())
                    _o.Remove(t, "fade");   // (it drives on out of the puddle)
                Run(0.6);
                Assert.IsTrue(_o.Spin(o, 1.0, null, "again"), "the second one counts");
            }
        }

        [Test]
        public void TheSpeakerClearsTheAir()
        {
            var rs = Karts((0, -10), (0, -40));
            foreach (var k in new[] { "oil", "mine", "fire", "decoy" })
                _o.Put(k, rs[1], new Vector3(0, 0, -14));
            _o.Put("rocket", rs[1], new Vector3(0, 0.6f, -16), t => t.Vel = new Vector3(0, 0, 34));
            _o.Put("mine", rs[1], new Vector3(0, 0, -30));
            _o.Put("loose", rs[1], new Vector3(0, 0, -15), t => { t.Item = "rpg"; t.Ammo = 1; });
            Arm(rs[0], "speaker");
            _o.UseFront(rs[0], false);
            CollectionAssert.AreEquivalent(new[] { "mine", "loose" }, _o.Things.Select(t => t.Kind), "all but the far mine and the loose weapon");
            Run(1.0);
            Assert.AreEqual(0, rs[0].Spun);
        }

        // ------------------------------------------------------------------ fire, walls, chains

        [Test]
        public void FireAndBlastsLightTheOil()
        {
            foreach (var by in new[] { "molotov", "blast", "strapon" })
            {
                var rs = Karts((0, -10), (0, 30));
                for (int k = 0; k < 3; k++)
                    _o.Put("oil", rs[1], new Vector3(0, 0, -20 - k * 4), t => t.Uses = 3);
                if (by == "molotov")
                    _o.Put("bottle", rs[1], new Vector3(0, 1, -28), t => t.To = new Vector3(0, 0, -24));
                else if (by == "blast")
                    _o.Blast(new Vector3(0, 0, -18), 3.0, 1.0, 2, "test");
                else
                {
                    B(rs[0]).Position = new Vector3(0, 0.42f, -20);
                    rs[0].JetT = 1.0;
                }
                Run(1.5);
                Assert.AreEqual(3, N("oil_lit"), by + ": it runs along the whole trail");
                Assert.IsFalse(_o.Things.Any(t => t.Kind == "oil"));
                Assert.GreaterOrEqual(_o.Things.Count(t => t.Kind == "fire"), 3);
                Run(4.0);
                Assert.AreEqual(0, _o.Things.Count, "and burns out");
            }
        }

        [Test]
        public void ARowOfMinesGoesUpOneAfterTheOther()
        {
            var rs = Karts((0, 30), (0, -40));
            for (int k = 0; k < 4; k++)
                _o.Put("mine", rs[0], new Vector3(0, 0, -20 - k * 3));
            Run(1.0);
            _o.Blast(new Vector3(0, 0, -18), 3.0, 1.0, 1, "test");
            var left = new List<int>();
            Run(1.0, () => { if (left.Count == 0 || left[left.Count - 1] != _o.Things.Count) left.Add(_o.Things.Count); });
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1, 0 }, left);
        }

        [Test]
        public void WallsStopIt()
        {
            var rs = Karts((0, -10), (0, -30));
            _h.WallZ = -20f;
            foreach (var item in new[] { "minigun", "rpg" })
            {
                Arm(rs[0], item);
                _o.UseFront(rs[0], false);
                Run(2.6);
                Assert.AreEqual(0, rs[1].Spun, item);
            }
            B(rs[1]).Position = new Vector3(0, 0.42f, -24);
            Arm(rs[0], "molotov");
            _o.UseFront(rs[0], false);
            Run(0.8);
            Assert.AreEqual(-20f, _o.Things.Single().Pos.Z, 1.2f, "the bottle breaks on the wall");
        }

        [Test]
        public void GunsClearMines()
        {
            var rs = Karts((0, -10), (0, 30));
            foreach (var (item, z) in new[] { ("minigun", -25.0), ("shotgun", -17.0), ("uzis", -11.0) })
            {
                var m = _o.Put("mine", rs[1], new Vector3(item == "uzis" ? 5 : 0, 0, (float)z));
                Run(1.0);
                Arm(rs[0], item);
                _o.UseFront(rs[0], false);
                Run(0.3);
                Assert.IsTrue(m.Gone, item);
            }
            Assert.AreEqual(0, rs[0].Spun);
        }

        // ------------------------------------------------------------------ the limits

        [Test]
        public void NeverLongAndNeverTwice()
        {
            var rs = Karts((0, -10), (0, -20));
            var o = rs[1];
            Assert.IsTrue(_o.Hit(o, 9.0, rs[0], "test"));
            Assert.AreEqual(KartRace.SpinCap, o.SpinT, 1e-9, "never over 1.2 s");
            double t = 0.0, again = -1.0;
            // everything at once, all the time
            Run(6.0, () =>
            {
                t += Dt;
                bool hit = _o.Spin(o, 1.0, null, "geyser") | _o.Hit(o, 1.0, rs[0], "test") | _o.Slip(o, 1.4) | _o.Slow(o, 1.0, 0.5);
                if (hit && again < 0.0)
                    again = t;
            });
            Assert.AreEqual(KartRace.SpinCap + KartRace.Mercy, again, 0.05, "then two seconds of peace, from hazards too");
            Assert.LessOrEqual(o.OutMax, KartRace.SpinCap + 0.02, "never out of control for longer");
            // oil is out of control too: no spin on top of the slide
            rs = Karts((0, -10), (0, -20));
            Assert.IsTrue(_o.Slip(rs[1], 1.4));
            Assert.AreEqual(KartRace.SpinCap, rs[1].SlickT, 1e-9);
            Assert.IsFalse(_o.Spin(rs[1], 1.0, null, "test"));
        }

        [Test]
        public void TheStrongestSlowWins()
        {
            var o = Karts((0, 0))[0];
            _o.Slow(o, 1.0, 0.7);
            _o.Slow(o, 0.5, 0.85);
            Assert.AreEqual(0.7, _o.EffectTick(o, 0.0).Speed, 1e-9);
            _o.Slow(o, 0.5, 0.6);
            Assert.AreEqual(0.6, _o.EffectTick(o, 0.0).Speed, 1e-9);
            _o.EffectTick(o, 1.1);
            _o.Slow(o, 0.5, 0.85);
            Assert.AreEqual(0.85, _o.EffectTick(o, 0.0).Speed, 1e-9, "a new one starts afresh");
        }

        [Test]
        public void AWreckDropsTheFrontWeapon()
        {
            var rs = Karts((0, -10), (0, -20), (0, 20));
            var (a, o, c) = (rs[0], rs[1], rs[2]);
            Arm(o, "mines", 2);
            _o.Give(o, "rpg");
            Assert.IsTrue(_o.Spin(o, 1.0, a, "test"));
            Assert.AreEqual("rpg", o.Item, "the back one slides up");
            var loose = _o.Things.Single();
            Assert.AreEqual(("loose", "mines", 2), (loose.Kind, loose.Item, loose.Ammo));
            Run(1.4);
            Assert.IsFalse(loose.Gone, "its owner can't have it straight back");
            B(o).Position = new Vector3(0, 0.42f, -60);
            Arm(a, "huffer");
            _o.Give(a, "huffer");
            B(a).Position = loose.Pos;
            Run(0.2);
            Assert.IsFalse(loose.Gone, "full hands leave it");
            B(a).Position = new Vector3(0, 0.42f, 40);
            KartRace.Disarm(c);
            B(c).Position = loose.Pos;
            Run(0.05);
            Assert.IsTrue(loose.Gone);
            Assert.AreEqual(("mines", 2), (c.Item, c.Slots[0].Ammo), "with what was left in it, no roll");
            // nobody: gone in six seconds; a hazard's wreck drops it as well
            _o.Spin(a, 1.0, null, "geyser");
            Assert.AreEqual(1, _o.Things.Count);
            B(a).Position = new Vector3(0, 0.42f, 60);
            Run(KartRace.LooseLife + 0.1);
            Assert.AreEqual(0, _o.Things.Count);
        }

        [Test]
        public void TheRoadNeverFillsUp()
        {
            var rs = Karts((0, 60), (0, 80));
            for (int k = 0; k < 60; k++)
                _o.Put("mine", rs[0], new Vector3(k % 7 - 3, 0, -10 - k * 5));
            for (int k = 0; k < 20; k++)
                _o.Put("loose", rs[0], new Vector3(k % 7 - 3, 0, -10 - k * 5), t => { t.Item = "rpg"; t.Ammo = 1; });
            Assert.AreEqual(KartRace.TrapMax, _o.Things.Count(t => t.Kind == "mine"));
            Assert.AreEqual(KartRace.LooseMax, _o.Things.Count(t => t.Kind == "loose"));
            Assert.AreEqual(21, _o.Things.First(t => t.Kind == "mine").Id, "the oldest go first");
        }

        [Test]
        public void FinishedKartsAreOutOfIt()
        {
            var rs = Karts((0, -10), (0, -20));
            _o.Laps = 1;
            Arm(rs[1], "rpg");
            _o.LapDone(rs[1]);
            Assert.IsTrue(rs[1].Fin && rs[1].Slots[0].Empty);
            Assert.IsFalse(_o.Hit(rs[1], 1.0, rs[0], "test"));
            Assert.IsFalse(_o.UseFront(rs[1], false));
        }

        [Test]
        public void ThePrompt()
        {
            var me = new KartMe { Pos = 2, N = 8, Lap = 1, State = "race" };
            Assert.AreEqual("2nd/8    LAP 1/3    {sprint} drift", KartRace.DrivePromptFor(me));
            me.Item = "rpg";
            Assert.AreEqual("2nd/8    LAP 1/3    {slap}    {sprint} drift", KartRace.DrivePromptFor(me), "the button, no words: you see the thing");
        }

        // ------------------------------------------------------------------ the CPUs

        [Test]
        public void CpusUseEverythingSensibly()
        {
            foreach (var (item, x, z, want) in new[]
            {
                ("minigun", 0.0, -25.0, 1), ("minigun", 0.0, 5.0, 0), ("shotgun", 0.0, -16.0, 1), ("shotgun", 0.0, -4.0, -1), ("shotgun", 0.0, -30.0, 0),
                ("uzis", 3.0, -10.0, 1), ("uzis", 0.0, -20.0, 0), ("rpg", 0.0, -30.0, 1), ("rpg", 0.0, 0.0, -1), ("rpg", 4.0, -20.0, 0),
                ("molotov", 0.0, -4.0, -1), ("crude", 0.0, -2.0, -1), ("crude", 0.0, -30.0, 0), ("mines", 0.0, -2.0, -1), ("decoy", 0.0, -2.0, -1),
                ("speaker", 3.0, -12.0, 1), ("speaker", 0.0, -30.0, 0), ("shield", 0.0, 40.0, 1), ("huffer", 0.0, 40.0, 1), ("strapon", 0.0, 40.0, 1),
            })
            {
                var rs = Karts((0, -10), (x, z));
                rs[0].Route = new List<Vector2>(_o.T.Wp);
                rs[0].RouteI = 0;
                Assert.AreEqual(want, KartRace.ItemOf(item)!.Bot!(_o, rs[0]), item + " with a kart at " + x + ", " + z);
            }
        }

        [Test]
        public void ACpuFiresAndDoesntHoardForever()
        {
            foreach (var d in KartRace.ItemTable)
            {
                var r = Karts((0, -10), (4.0, 60))[0];   // nobody to shoot at
                _o.RaceT = 30.0;   // (late enough for a gunship or a tank)
                _o.Reroll(r, _g);
                r.Rank = 1;
                _o.Racers[1].Prog = 400.0;   // (the phone: someone is ahead)
                Arm(r, d.Id);
                int start = r.Slots[0].Ammo;
                double t = 0.0;
                while (r.Slots[0].Ready && t < 60.0)
                {
                    _o.BotDrive(r, Dt, _g);
                    Run(Dt);
                    t += Dt;
                    Assert.IsTrue(t > 0.35 || r.Slots[0].Ammo == start, d.Id + ": it takes a moment");
                }
                Assert.Less(t, 25.0, d.Id + " is used up in the end");
            }
        }

        [Test]
        public void CpusSteerForHooksAndRoundTraps()
        {
            // up the straight, 12 m short of a row, with a free slot: the kart's nose turns toward one of the hooks
            var r = Karts((0, 0))[0];
            _o.SetHooks(false);
            foreach (var row in _o.Hooks.GroupBy(h => h.Row))
            {
                var mid = _o.T.HookRows[row.Key];
                Vector2 a = _o.T.Wp[mid.A], b = _o.T.Wp[mid.B], d = Vector2.Normalize(b - a), c = _o.T.RowCenter(mid);
                var right = new Vector2(-d.Y, d.X);
                double Steer(double lat, bool full, bool shut = false)
                {
                    var at = c - d * 12f + right * (float)lat;
                    B(r).Position = new Vector3(at.X, 0.42f, at.Y);
                    B(r).BasisZ = new Vector3(-d.X, 0, -d.Y);
                    B(r).Velocity = new Vector3(d.X, 0, d.Y) * 13f;
                    KartRace.Disarm(r);
                    if (full)
                    {
                        _o.Give(r, "rpg");
                        _o.Give(r, "rpg");
                    }
                    foreach (var h in _o.Hooks)
                        h.Shut = shut;
                    r.Lane = 0.0;
                    r.RouteI = -1;
                    _o.Reroll(r, _g, true);
                    _o.BotDrive(r, Dt, _g);
                    return r.Inp.Steer;
                }
                bool differs = false;
                foreach (double lat in new[] { -3.0, -1.0, 1.0, 3.0 })
                {
                    differs |= Math.Abs(Steer(lat, false) - Steer(lat, true)) > 0.02;
                    Assert.AreEqual(Steer(lat, true), Steer(lat, false, true), 1e-9, "a shut row is nothing to steer for");
                }
                Assert.IsTrue(differs, "row " + row.Key + ": an empty-handed CPU goes for a hook");
            }
            // a mine dead ahead: most drivers steer off its line
            int round = 0;
            for (int pid = 1; pid <= 20; pid++)
            {
                r = Karts((0, -10))[0];
                r.Pid = pid;
                r.Lane = 0.0;
                _o.Reroll(r, _g, true);
                B(r).Velocity = new Vector3(0, 0, -13);
                _o.Put("mine", null, new Vector3(0, 0, -20));
                _o.BotDrive(r, Dt, _g);
                round += Math.Abs(r.Inp.Steer) > 0.3 ? 1 : 0;
            }
            Assert.GreaterOrEqual(round, 14, "of 20 sharp drivers");
        }
    }
}
