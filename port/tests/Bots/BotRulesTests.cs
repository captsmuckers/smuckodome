// scripts/bot_brain.gd + scripts/bots.gd -> port/core/Bots/Bots.cs (BotRules), against golden/bots
// (tools/port_export/bots.gd). Card L1-32. Steer has no golden data (it reads the physics frame counter): the
// scenario tests below were written line by line from bot_brain.gd:68-111.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Bots
{
    public class BotRulesTests
    {
        static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };
        static float[] V2(Vector2 v) => new[] { v.X, v.Y };
        static Vector3 ReadV3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        [Test]
        public void Skill() => Golden.Run("bots", "skill", item =>
        {
            var g = new GodotGlobalRandom(1);
            g.Seed(item.In.Long("seed"));
            BotRules.ResetSalt();
            var r = item.In.Get("roster");
            double? roster = r.ValueKind == JsonValueKind.Null ? (double?)null : r.GetDouble();
            double sk = BotRules.Skill(item.In.Int("pid"), item.In.Str("name"), roster, g);
            return new { skill = sk, salt = BotRules.Salt, next = (long)g.Randi() };
        });

        [Test]
        public void SkillSaltOnce() => Golden.Run("bots", "skill_twice", item =>
        {
            var g = new GodotGlobalRandom(1);
            g.Seed(item.In.Long("seed"));
            BotRules.ResetSalt();
            int a = item.In.Int("a"), b = item.In.Int("b");
            double s1 = BotRules.Skill(a, "", null, g);
            double s2 = BotRules.Skill(b, "", null, g);
            double s3 = BotRules.Skill(a, "", null, g);
            return new { s1, s2, s3, salt = BotRules.Salt, next = (long)g.Randi() };
        });

        [Test]
        public void Reaction() => Golden.Run("bots", "reaction", item => BotRules.Reaction(item.In.Double("skill")));

        [Test]
        public void AimError() => Golden.Run("bots", "aim_error", item =>
        {
            var g = new GodotGlobalRandom(1);
            g.Seed(item.In.Long("seed"));
            double sk = item.In.Double("skill");
            Vector3 e = item.In.Bool("default_worst") ? BotRules.AimError(sk, g) : BotRules.AimError(sk, g, item.In.Double("worst"));
            return new { e = V3(e), next = (long)g.Randi() };
        }, Tol.Exact);

        [Test]
        public void Press() => Golden.Run("bots", "press", item =>
        {
            var m = new BotMemory();
            var got = new List<int>();
            foreach (var op in item.In.List("ops"))
                got.Add((int)BotRules.Press(m, (Buttons)op.Int(0), op[1].GetBoolean()));
            return got;
        });

        [Test]
        public void FlatDir() => Golden.Run("bots", "flat_dir", item =>
            V3(BotRules.FlatDir(ReadV3(item.In.Get("a")), ReadV3(item.In.Get("b")))), Tol.Float32);

        [Test]
        public void ClockGolden() => Golden.Run("bots", "clock", item =>
            BotRules.Clock(item.In.Long("frames"), item.In.Int("tps")));

        [Test]
        public void ClockValues()
        {
            Assert.That(BotRules.Clock(0, 60), Is.EqualTo(0.0));
            Assert.That(BotRules.Clock(90, 60), Is.EqualTo(1.5));
            Assert.That(BotRules.Clock(1, 60), Is.EqualTo(1.0 / 60.0));
            Assert.That(BotRules.Clock(12345678901, 120), Is.EqualTo(12345678901.0 / 120.0));
        }

        [Test]
        public void Wander() => Golden.Run("bots", "wander", item =>
        {
            int pid = item.In.Int("pid");
            double t = item.In.Double("t");
            var a = BotRules.Wander(pid, t);
            var b = BotRules.RoundDefault(pid, t);
            return new
            {
                wander = new { m = V2(a.Move), b = (int)a.Held },
                round = new { m = V2(b.Move), b = (int)b.Held },
            };
        }, Tol.Float32);

        [Test]
        public void VoteOk() => Golden.Run("bots", "vote_ok", item =>
            BotRules.VoteOk(item.In.Int("n"), item.In.Int("lo"), item.In.Int("hi"), item.In.Bool("on")));

        [Test]
        public void Filler() => Golden.Run("bots", "filler", item =>
        {
            var (name, c) = BotRules.Filler(item.In.Int("k"));
            return new { name, color = new[] { c.R, c.G, c.B, c.A } };
        }, Tol.Float32);

        // bots.gd:107 + the while loop at :113: want = clampi(maxi(FILL_TO, min), 1, max); bots = max(0, want - people).
        [TestCase(0, 2, 8, 4)]
        [TestCase(1, 2, 8, 3)]
        [TestCase(1, 6, 8, 5)]
        [TestCase(1, 2, 2, 1)]
        [TestCase(3, 2, 2, 0)]
        [TestCase(4, 2, 8, 0)]
        [TestCase(6, 2, 8, 0)]
        [TestCase(0, 0, 0, 0)]   // clampi(4, 1, 0) is 0 in Godot (max wins)
        [TestCase(0, 10, 16, 10)]
        [TestCase(2, 1, 3, 1)]
        public void FillCount(int people, int min, int max, int want) =>
            Assert.That(BotRules.FillCount(people, min, max), Is.EqualTo(want));

        [Test]
        public void ConstantsMatchGdscript()
        {
            Assert.That(BotRules.Names.Length, Is.EqualTo(15));
            Assert.That(BotRules.FillTo, Is.EqualTo(4));
            Assert.That(BotRules.FirstId, Is.EqualTo(800));
        }

        // ---------------------------------------------------------------- steer (bot_brain.gd:68-111) scenarios

        sealed class Body : IBotBody
        {
            public int PeerId { get; set; } = 801;
            public Vector3 Position { get; set; }
            public bool Frozen { get; set; }
            public double Knocked { get; set; }
        }

        static void Near(Vector2 got, float x, float y, string what)
        {
            Assert.That(got.X, Is.EqualTo(x).Within(1e-5), what + " move.x");
            Assert.That(got.Y, Is.EqualTo(y).Within(1e-5), what + " move.y");
        }

        [Test]
        public void SteerArriveResetsAndStops()
        {
            var m = new BotMemory { StN = 3 };
            var p = new Body { Position = new Vector3(1, 2, 1) };
            var (inp, un) = BotRules.Steer(m, p, new Vector3(1.3f, 9, 1.3f), 5.0, new GodotGlobalRandom(1));
            Assert.That(un, Is.False);
            Near(inp.Move, 0, 0, "arrive");
            Assert.That((int)inp.Held, Is.EqualTo(0));
            Assert.That(m.HasStuckCheck, Is.True);
            Assert.That(m.StT, Is.EqualTo(5.0));
            Assert.That(m.StP, Is.EqualTo(new Vector3(1, 2, 1)));
            Assert.That(m.StN, Is.EqualTo(0));
            Assert.That(m.StSince, Is.EqualTo(5.0));
            Assert.That(m.Seen, Is.EqualTo(5.0), "mem() sets _seen = clock()");
        }

        [Test]
        public void SteerWalksTowardTarget()
        {
            var m = new BotMemory();
            var p = new Body { Position = new Vector3(0, 0, 0) };
            var g = new GodotGlobalRandom(1);
            var (inp, un) = BotRules.Steer(m, p, new Vector3(0, 0, -10), 0.0, g);
            Assert.That(un, Is.False);
            Near(inp.Move, 0, -1, "far");
            Assert.That((int)inp.Held, Is.EqualTo(0));
            Assert.That(m.HasStuckCheck, Is.True, "first call starts the progress check");
            Assert.That(m.StT, Is.EqualTo(0.0));
            // ease off inside 2 * arrive: s = clamp(dist / 1.2, 0.4, 1.0)
            (inp, _) = BotRules.Steer(m, p, new Vector3(0.9f, 0, 0), 0.1, g);
            Near(inp.Move, 0.75f, 0, "near");
            (inp, _) = BotRules.Steer(m, p, new Vector3(0.3f, 0, 0.4f), 0.2, g);   // dist 0.5 < arrive 0.6
            Near(inp.Move, 0, 0, "arrived");
            (inp, _) = BotRules.Steer(m, p, new Vector3(3, 0, 4), 0.4, g, 1.0, 0.5);   // speed 0.5, arrive 1
            Near(inp.Move, 0.3f, 0.4f, "speed");
            (inp, _) = BotRules.Steer(m, p, new Vector3(0, 0, 0.5f), 0.5, g, 0.0);   // arrive 0: max(0, 0.01)
            Near(inp.Move, 0, 1, "arrive 0");
        }

        [Test]
        public void SteerStuckSidestepsThenHops()
        {
            var m = new BotMemory();
            var p = new Body { Position = new Vector3(0, 0, 0) };
            var to = new Vector3(10, 0, 0);
            var g = new GodotGlobalRandom(77);
            var mirror = new GodotGlobalRandom(77);
            BotRules.Steer(m, p, to, 0.0, g);
            Assert.That(m.StN, Is.EqualTo(0));
            // 1.0 s later: not yet a check (needs > 1.2 s)
            var (inp, _) = BotRules.Steer(m, p, to, 1.0, g);
            Near(inp.Move, 1, 0, "before check");
            Assert.That(m.StT, Is.EqualTo(0.0));
            // 1.3 s: no progress -> stuck count 1, side drawn (one randf), dodge until 2.0
            (inp, _) = BotRules.Steer(m, p, to, 1.3, g);
            double side = mirror.Randf() < 0.5 ? 1.0 : -1.0;
            Assert.That(m.StN, Is.EqualTo(1));
            Assert.That(m.StSide, Is.EqualTo(side));
            Assert.That(m.StDodge, Is.EqualTo(1.3 + 0.7).Within(1e-12));
            Assert.That(m.StT, Is.EqualTo(1.3));
            Assert.That(m.StSince, Is.EqualTo(0.0), "since is not moved while stuck");
            // dir (1,0,0): side = (0,0,1) * side; (side * 0.9 + dir * 0.3).normalized()
            float len = (float)Math.Sqrt(0.9 * 0.9 + 0.3 * 0.3);
            Near(inp.Move, 0.3f / len, (float)(0.9 * side) / len, "dodge 1");
            Assert.That((int)inp.Held, Is.EqualTo(0), "no hop on the first stuck check");
            // 3.05 s: second failed check -> count 2; fmod(3.05, 0.6) = 0.05 < 0.1 -> jump bit
            (inp, _) = BotRules.Steer(m, p, to, 3.05, g);
            side = mirror.Randf() < 0.5 ? 1.0 : -1.0;
            Assert.That(m.StN, Is.EqualTo(2));
            Assert.That(m.StSide, Is.EqualTo(side));
            Near(inp.Move, 0.3f / len, (float)(0.9 * side) / len, "dodge 2");
            Assert.That((int)inp.Held, Is.EqualTo(1));
            // 3.3 s: still dodging (until 3.75), fmod(3.3, 0.6) = 0.3 -> no jump
            (inp, _) = BotRules.Steer(m, p, to, 3.3, g);
            Assert.That((int)inp.Held, Is.EqualTo(0));
            // 3.8 s: dodge over, walks straight again (no check yet: 3.8 - 3.05 < 1.2)
            (inp, _) = BotRules.Steer(m, p, to, 3.8, g);
            Near(inp.Move, 1, 0, "after dodge");
            Assert.That(g.Randi(), Is.EqualTo(mirror.Randi()), "exactly one randf per failed check");
        }

        [Test]
        public void SteerProgressOrFrozenClearsCount()
        {
            var g = new GodotGlobalRandom(5);
            var mirror = new GodotGlobalRandom(5);
            var to = new Vector3(0, 0, 20);
            var m = new BotMemory { HasStuckCheck = true, StT = 0, StP = Vector3.Zero, StN = 2, StSince = 0 };
            var p = new Body { Position = new Vector3(0.3f, 0, 0.3f) };   // moved 0.42 >= 0.35
            BotRules.Steer(m, p, to, 1.5, g);
            Assert.That(m.StN, Is.EqualTo(0));
            Assert.That(m.StSince, Is.EqualTo(1.5));
            Assert.That(m.StP, Is.EqualTo(p.Position));
            m = new BotMemory { HasStuckCheck = true, StT = 0, StP = Vector3.Zero, StN = 2, StSince = 0 };
            p = new Body { Position = Vector3.Zero, Frozen = true };
            BotRules.Steer(m, p, to, 1.5, g);
            Assert.That(m.StN, Is.EqualTo(0), "frozen does not count as stuck");
            m = new BotMemory { HasStuckCheck = true, StT = 0, StP = Vector3.Zero, StN = 2, StSince = 0 };
            p = new Body { Position = Vector3.Zero, Knocked = 0.5 };
            BotRules.Steer(m, p, to, 1.5, g);
            Assert.That(m.StN, Is.EqualTo(0), "knocked does not count as stuck");
            Assert.That(g.Randi(), Is.EqualTo(mirror.Randi()), "no draws when not stuck");
        }

        [Test]
        public void SteerUnstuckAfterStuckTp()
        {
            var g = new GodotGlobalRandom(9);
            var to = new Vector3(5, 0, 5);
            var m = new BotMemory { HasStuckCheck = true, StT = 19.9, StP = Vector3.Zero, StN = 1, StSince = 10.9, StDodge = 30 };
            var p = new Body { Position = Vector3.Zero };
            var (inp, un) = BotRules.Steer(m, p, to, 20.0, g);   // 20 - 10.9 = 9.1 > 9
            Assert.That(un, Is.True);
            Near(inp.Move, 0, 0, "unstuck");
            Assert.That((int)inp.Held, Is.EqualTo(0));
            Assert.That(m.StN, Is.EqualTo(0));
            Assert.That(m.StSince, Is.EqualTo(20.0));
            m = new BotMemory { HasStuckCheck = true, StT = 19.9, StP = Vector3.Zero, StN = 1, StSince = 11.0, StDodge = 0 };
            (inp, un) = BotRules.Steer(m, p, to, 20.0, g);       // exactly 9.0: not yet
            Assert.That(un, Is.False);
            Assert.That(m.StN, Is.EqualTo(1));
            float k = (float)(1 / Math.Sqrt(2));
            Near(inp.Move, k, k, "not yet");
        }
    }
}
