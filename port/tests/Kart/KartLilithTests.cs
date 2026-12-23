// THE BAT PHONE (port-only, 2026-12-21: port/core/Kart/KartLilith.cs): who gets it, one Lilith at a time, her drive to first place on every
// track, whom she shoots and what she says.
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
    public class KartLilithTests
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
            public double Ray(Vector3 a, Vector3 b) => 1.0;
        }

        const double Dt = 1.0 / 60.0;
        readonly GodotGlobalRandom _g = new GodotGlobalRandom(11);
        KartRace _o = null!;
        readonly Dictionary<int, (double S, double V, double Lat)> _way = new Dictionary<int, (double, double, double)>();
        readonly List<(string Group, int Line, int Pid, double T, bool Open)> _said = new List<(string, int, int, double, bool)>();
        readonly List<(int Pid, bool Hit, double T)> _shot = new List<(int, bool, double)>();

        /// <summary>Karts from first place back, on lap 1 (0 = the first), s metres round it.</summary>
        List<KartRacer> On(string track, params double[] s)
        {
            _o = new KartRace(new Host(), KartTracks.Make(track)!, track) { RaceT = 40.0 };
            _way.Clear();
            _said.Clear();
            _shot.Clear();
            _o.LilithSays = (g, n, r, open) => _said.Add((g, n, r.Pid, _o.RaceT, open));
            _o.LilithFires = (r, hit) => _shot.Add((r.Pid, hit, _o.RaceT));
            for (int i = 0; i < s.Length; i++)
            {
                _o.Add(new KartRacer { Pid = i + 1, Cpu = true, Rank = i, Kart = new Body() });
                Way(_o.Racers[i], s[i], 0.0);
            }
            _o.SetHooks(false);
            foreach (var h in _o.Hooks)
                h.Shut = true;
            return _o.Racers;
        }

        static Body B(KartRacer r) => (Body)r.Kart!;

        void Way(KartRacer r, double s, double v, double lat = 0.0)
        {
            _way[r.Pid] = (s, v, lat);
            Vector3 p = _o.RoadAt(s, lat), q = _o.RoadAt(s + 0.5, lat);
            var d = Vector3.Normalize(new Vector3(q.X - p.X, 0, q.Z - p.Z));
            B(r).Position = p + new Vector3(0, 0.4f, 0);
            B(r).BasisZ = -d;
            B(r).Velocity = d * (float)v;
            r.Prog = s;
        }

        void Run(double secs, Action? each = null, Func<bool>? until = null)
        {
            for (int i = 0; i < (int)Math.Round(secs / Dt) && (until == null || !until()); i++)
            {
                _o.Clock += Dt;
                _o.RaceT += Dt;
                foreach (var r in _o.Racers)
                {
                    var (s, v, lat) = _way[r.Pid];
                    Way(r, s + v * Dt * (r.SpinT > 0.0 ? 0.5 : 1.0), v, lat);
                    _o.HazardTick(r, Vector2.Zero, Dt, 9.0);
                    _o.EffectTick(r, Dt);
                    r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                    r.ShieldT = Math.Max(0.0, r.ShieldT - Dt);
                }
                _o.Rank();
                _o.ItemsTick(Dt, _g);
                each?.Invoke();
            }
        }

        void Call(KartRacer r)
        {
            KartRace.Disarm(r);
            r.GapT = 0.0;
            Assert.IsTrue(_o.Give(r, KartRace.Phone));
            Assert.IsTrue(_o.UseFront(r, false));
        }

        long N(string k) => _o.LabM.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L;

        // ------------------------------------------------------------------ who gets it

        [Test]
        public void OnlyLastPlaceAndOnlyOnce()
        {
            int calls = 0, others = 0;
            for (int k = 0; k < 400; k++)
            {
                var rs = On("court", 300, 260, 200, 120);
                foreach (var r in rs)
                    foreach (var c in new[] { KartClass.Guns, KartClass.Boom, KartClass.Dirty, KartClass.Go })
                    {
                        bool got = _o.RollItem(r, c, _g) == KartRace.Phone;
                        calls += got && r == rs[3] ? 1 : 0;
                        others += got && r != rs[3] ? 1 : 0;
                    }
            }
            Assert.AreEqual(0, others, "never anyone else");
            Assert.That(calls, Is.InRange(200, 420));   // (four rolls a race: rarely two)

            var x = On("court", 300, 260, 200, 120);
            Assert.IsTrue(_o.PhoneOk(x[3]));
            Assert.IsFalse(_o.PhoneOk(x[0]) || _o.PhoneOk(x[1]) || _o.PhoneOk(x[2]));
            _o.RaceT = 10.0;
            Assert.IsFalse(_o.PhoneOk(x[3]), "not at the start");
            _o.RaceT = 40.0;
            Way(x[0], _o.T.LapLen * (_o.Laps - 1.0), 0);
            Assert.IsFalse(_o.PhoneOk(x[3]), "too late: the leader is nearly home");
            Way(x[0], 300, 0);
            _o.Give(x[3], KartRace.Phone);
            Assert.IsFalse(_o.PhoneOk(x[3]), "one phone at a time");
            // out of last place with it: it's still theirs; wrecked: nobody picks it up
            Way(x[3], 280, 0);
            Run(0.1);
            Assert.AreEqual(KartRace.Phone, x[3].Item);
            _o.Hit(x[3], 1.0, x[0], "test");
            Assert.AreEqual(KartRace.Phone, x[3].Item);
            Assert.IsFalse(_o.Things.Any(t => t.Kind == "loose"));
            // she's out: nobody else gets it, and a second one wouldn't ring
            x[3].SpinT = 0.0;
            Way(x[3], 100, 0);
            Call(x[3]);
            Assert.IsFalse(_o.PhoneOk(x[3]));
            _o.Give(x[2], KartRace.Phone);
            Assert.IsFalse(_o.UseFront(x[2], false));
            Run(KartRace.PhoneRings + 0.5);
            Assert.AreEqual(1, _o.Things.Count(t => t.Kind == "lilith"));
        }

        [Test]
        public void EveryLineTheSameChance()
        {
            foreach (var set in new[] { KartLilithLines.Answer, KartLilithLines.Hit, KartLilithLines.First })
                Assert.AreEqual(set.Length, set.Distinct().Count());
            Assert.AreEqual((6, 24, 7), (KartLilithLines.Answer.Length, KartLilithLines.Hit.Length, KartLilithLines.First.Length));
            var n = new int[KartLilithLines.First.Length];
            for (int k = 0; k < 1400; k++)
            {
                var rs = On("court", 60, 20);
                _o.RollItem(rs[1], KartClass.Go, _g);   // (a new race: whatever seed the phone brought)
                typeof(KartRace).GetField("_batSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(_o, (long)_g.Randi());
                n[_o.LabLine("first", n.Length)]++;
            }
            Assert.That(n.Min(), Is.GreaterThan(150), string.Join(" ", n));
            Assert.That(n.Max(), Is.LessThan(250), string.Join(" ", n));
            var seen = Enumerable.Range(0, 24).Select(_ => _o.LabLine("hit", 24)).ToList();
            Assert.AreEqual(24, seen.Distinct().Count(), "none twice until they've all been said");
        }

        // ------------------------------------------------------------------ her drive

        [Test]
        public void SheReachesTheLeaderOnEveryTrack()
        {
            foreach (var id in KartRace.TrackIds)
                foreach (double from in new[] { 40.0, 190.0, 330.0 })
                {
                    double len = KartTracks.Make(id)!.LapLen;
                    // the leader far round the lap, two in between, the caller last
                    var rs = On(id, from + len * 0.75, from + len * 0.5, from + len * 0.25, from);
                    foreach (var r in rs)
                        Way(r, _way[r.Pid].S, KartRace.BaseSpeed, r.Pid % 2 == 0 ? 2.5 : -2.5);
                    Call(rs[3]);
                    string at = id + " from " + from;
                    Vector3? last = null;
double far = 0.0, off = 0.0, top = 0.0, jump = 0.0, under = 0.0, t0 = _o.RaceT, seen = -1.0;
                    bool on = false;
                    string where = "";
                    Run(45.0, () =>
                    {
                        var c = _o.LilithCar;
                        if (c == null)
                            return;
                        if (seen < 0.0)
                            seen = _o.T.LapOf(c.Xz);
                        if (last is Vector3 l)
                        {
                            double v = new Vector2(c.Pos.X - l.X, c.Pos.Z - l.Z).Length() / Dt;
                            top = Math.Max(top, v);
                            jump = Math.Max(jump, Math.Abs(c.Pos.Y - l.Y) / Dt);
                        }
                        last = c.Pos;
                        if (N("lilith_first") > 0)
                            far = Math.Max(far, Vector3.Distance(c.Pos, B(rs[0]).Position));
                        if (on |= _o.T.RoadDist(c.Xz).D < _o.T.W * 0.5 - 1.0)
                        {
                            double d = _o.T.RoadDist(c.Xz).D - _o.T.W * 0.5;
                            if (d > off)
                                (off, where) = (d, $" ({c.Xz}, {c.Age:0.0} s, {new Vector2(c.Vel.X, c.Vel.Z).Length():0} m/s)");
                        }
                        under = Math.Max(under, _o.T.GroundH(c.Xz) - c.Pos.Y);
                    }, () => N("lilith_first") > 0 && !_o.LilithOnTrack);
                    Assert.AreEqual(1L, N("lilith_first"), at);
                    Console.WriteLine($"{at}: {_o.RaceT - t0:0.0} s, {top:0} m/s at most, {_shot.Count} shots");
                    Assert.Less(_o.RaceT - t0, 45.0, at + ": in a sensible time (three quarters of a lap to make up; real races: 11-23 s)");
                    Assert.Less(top, KartRace.BaseSpeed * KartRace.LilithMax + 1.0, at);
                    Assert.Less(off, 1.6, at + ": on the road" + where);
                    Assert.Less(under, 0.05, at + ": over the ground");
                    Assert.Less(jump, 24.0, at + ": no faster up or down than the steepest stair");
                    Assert.IsFalse(_shot.Any(s => s.Pid == rs[3].Pid), at + ": never the caller");
                    Assert.AreEqual((1, rs[0].Pid, true), (_shot.Count(s => s.Pid == rs[0].Pid), _shot.Last().Pid, _shot.Last().Hit), at + ": the leader last of all, once");
                    Assert.AreEqual(("answer", rs[3].Pid), (_said[0].Group, _said[0].Pid), at);
                    Assert.AreEqual(("first", rs[0].Pid), (_said.Last().Group, _said.Last().Pid), at);
                    Assert.GreaterOrEqual(_said.Count(s => s.Group == "hit"), Math.Min(1, _shot.Count(s => s.Hit) - 1), at + ": something to hear");
                    Heard(at);
                    Assert.Less(far, 22.0, at + ": beside first place till she's done");
                    Assert.IsFalse(_o.Things.Any(t => t.Kind == "lilith"), at + ": gone");
                }
        }

        static double Secs((string Group, int Line, int Pid, double T, bool Open) s)
            => (s.Group == "answer" ? KartLilithLines.AnswerS : s.Group == "hit" ? KartLilithLines.HitS : KartLilithLines.FirstS)[s.Line];

        /// <summary>What everyone hears never runs into itself; whoever of the hit is a person got a line of their own; and she's there until her last word is out.</summary>
        void Heard(string at)
        {
            var open = _said.Where(s => s.Open).ToList();
            for (int i = 1; i < open.Count; i++)
                Assert.GreaterOrEqual(open[i].T, open[i - 1].T + Secs(open[i - 1]), at + ": " + open[i].Group + " starts when the one before is over");
            foreach (var shot in _shot.Where(s => s.Hit && !_o.ByPid[s.Pid].Cpu))
                Assert.IsTrue(_said.Any(s => s.Pid == shot.Pid && Math.Abs(s.T - shot.T) < 0.02), at + ": at once");
            Assert.IsTrue(_said.Last().Open, at + ": the last word is for all");
            Assert.GreaterOrEqual(_o.RaceT, _said.Last().T + Secs(_said.Last()), at + ": the last word all the way");
        }

        /// <summary>A bunch of eight, two of them people: she shoots them all as she goes by. Each of the two gets their own line the moment they're hit; the others hear one line
        /// after another.</summary>
        [Test]
        public void EveryoneInReachAndAWordForEachPerson()
        {
            var rs = On("court", 520, 230, 226, 222, 218, 214, 210, 206, 90);
            foreach (var r in rs)
                Way(r, _way[r.Pid].S, 15.0, r.Pid % 2 == 0 ? 2.0 : -2.0);
            rs[3].Cpu = rs[4].Cpu = false;
            Call(rs[8]);
            Run(60.0, null, () => N("lilith_first") > 0 && !_o.LilithOnTrack);
            Assert.GreaterOrEqual(_shot.Count(s => s.Hit), 7, "nearly all of them");
            foreach (var who in new[] { rs[3], rs[4] })
                Assert.AreEqual(1, _said.Count(s => s.Pid == who.Pid && s.Group == "hit"));
            Assert.IsTrue(_said.Any(s => !s.Open), "one of them only in their own ear");
            Assert.AreEqual(_said.Count, _said.Select(s => (s.Group, s.Line)).Distinct().Count(), "no line twice");
            Heard("the bunch");
        }

        /// <summary>First place crosses the line while she's beside them, still talking to someone else: they get her last word all the same.</summary>
        [Test]
        public void OverTheLineBeforeSheSaidIt()
        {
            var rs = On("court", 330, 296, 60);
            foreach (var r in rs)
                Way(r, _way[r.Pid].S, 15.0);
            Call(rs[2]);
            bool level = false;
            Run(40.0, () =>
            {
                if (!level && _o.LilithCar is { } c && Vector3.Distance(c.Pos, B(rs[0]).Position) < 6.0f && N("lilith_first") == 0)
                    level = rs[0].Fin = true;
            }, () => _o.LilithCar == null && _o.RaceT > 46.0 && !_o.LilithOnTrack);
            Assert.IsTrue(level);
            Assert.AreEqual(("first", rs[0].Pid), (_said.Last().Group, _said.Last().Pid));
            Heard("over the line");
        }

        [Test]
        public void EveryTrackHasAWayInForHer()
        {
            foreach (var id in KartRace.TrackIds)
            {
                var t = KartTracks.Make(id)!;
                if (Array.IndexOf(new[] { "court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow" }, id) >= 0)   // (the others: out of her bats)
                    Assert.IsNotEmpty(t.LilithDoors(), id);
                foreach (var d in t.LilithDoors())
                {
                    Assert.GreaterOrEqual(d.Pts.Count, 2, id + " " + d.Name);
                    Assert.Greater(t.RoadDist(d.Pts[0]).D, t.W * 0.5 + 1.0, id + " " + d.Name + ": from beside the road");
                    Assert.Less(t.RoadDist(d.Pts[d.Pts.Count - 1]).D, t.W * 0.5, id + " " + d.Name + ": onto it");
                    foreach (var (a, b, _) in t.Walls())
                        for (int i = 0; i + 1 < d.Pts.Count; i++)
                            Assert.IsFalse(Cross(d.Pts[i], d.Pts[i + 1], a, b), id + " " + d.Name + " through a wall");
                }
            }
        }

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float S(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
            return S(a, b, c) * S(a, b, d) < 0f && S(c, d, a) * S(c, d, b) < 0f;
        }

        /// <summary>Her moment: nobody calls a gunship or turns into a tank while she's out, nobody rolls one.</summary>
        [Test]
        public void NothingElseBigWhileSheIsOut()
        {
            var rs = On("court", 500, 300, 60);
            Assert.IsTrue(_o.ShipOk() && _o.TankCan(rs[1]) && _o.MayRoll(KartRace.ItemOf("tank")!));
            Call(rs[2]);
            Assert.IsFalse(_o.ShipOk() || _o.TankCan(rs[1]) || _o.MayRoll(KartRace.ItemOf("tank")!), "from the moment it rings");
            _o.Give(rs[1], "gunship");
            Assert.IsFalse(_o.UseFront(rs[1], false));
            Assert.AreEqual("gunship", rs[1].Item, "it's kept for later");
            Assert.IsTrue(_o.Waits("gunship") && !_o.Waits("rpg"), "and shown to be waiting");
            // with something else in the other hand a press brings that forward; the gunship stays too
            _o.Give(rs[1], "rpg", 1);
            rs[1].GapT = 0.0;
            Assert.IsFalse(_o.UseFront(rs[1], false));
            Assert.AreEqual(("rpg", "gunship"), (rs[1].Item, rs[1].Slots[1].Id));
            for (int k = 0; k < 2000; k++)
                foreach (KartClass c in Enum.GetValues(typeof(KartClass)))
                    Assert.IsFalse(_o.RollItem(rs[1], c, _g) is "gunship" or "tank");
            Run(45.0, null, () => !_o.LilithOnTrack);
            Assert.IsTrue(_o.ShipOk() && _o.TankCan(rs[1]) && _o.MayRoll(KartRace.ItemOf("tank")!), "and then again");
            Assert.IsTrue(!_o.Waits("gunship") && rs[1].Slots.Any(x => x.Id == "gunship"), "it was there all the time");
        }

        // ------------------------------------------------------------------ her gun

        [Test]
        public void TheSameLimitsAsAnyWeapon()
        {
            // 1 leads, 2 has a shield, 3 has only just been wrecked, 4 is on the far side, 5 calls
            var rs = On("court", 520, 330, 230, 150, 60);
            foreach (var r in rs)
                r.Cpu = false;
            foreach (var r in rs)
                Way(r, _way[r.Pid].S, 13.0, r.Pid == 4 ? 5.0 : 0.0);
            rs[1].ShieldT = 60.0;
            rs[2].HazT = 60.0;
            Call(rs[4]);
            double most = 0.0;
            Run(40.0, () => most = Math.Max(most, rs.Max(r => r.SpinT)), () => N("lilith_first") > 0 && !_o.LilithOnTrack);
            Assert.AreEqual((0, 0.0), (rs[1].Spun, rs[1].ShieldT), "the shield took it");
            Assert.AreEqual(0, rs[2].Spun, "still in peace after a wreck");
            Assert.AreEqual((1, 0), (rs[0].Spun, rs[4].Spun));
            Assert.LessOrEqual(most, KartRace.SpinCap);
            Assert.AreEqual(rs[0].Spun + rs[3].Spun, rs[4].Hits, "they're the caller's hits");
        }

        [Test]
        public void ANewLeaderOrNobody()
        {
            var rs = On("court", 500, 440, 100, 60);
            foreach (var r in rs)
                Way(r, _way[r.Pid].S, 13.0);
            Call(rs[3]);
            Run(4.0);
            rs[0].Fin = true;   // (home before she got there)
            Run(40.0, null, () => !_o.LilithOnTrack);
            Assert.AreEqual(("first", rs[1].Pid), (_said.Last().Group, _said.Last().Pid));

            rs = On("court", 500, 60);
            Call(rs[1]);
            Run(4.0);
            rs[0].Fin = true;
            Run(5.5);
            Assert.IsFalse(_o.LilithOnTrack, "nobody left: she goes, once she's off the phone");
            Assert.AreEqual(0L, N("lilith_first"));
        }

        [Test]
        public void ACpuCallsHer()
        {
            var rs = On("court", 200, 60);
            Assert.AreEqual(1, KartRace.ItemOf(KartRace.Phone)!.Bot!(_o, rs[1]));
            Assert.AreEqual(0, KartRace.ItemOf(KartRace.Phone)!.Bot!(_o, rs[0]), "nobody ahead");
        }
    }
}
