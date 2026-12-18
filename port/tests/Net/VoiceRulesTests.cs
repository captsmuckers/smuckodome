using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Net
{
    /// <summary>scripts/voice.gd's rules: relay_targets and the codec's level / rms against Godot's own output
    /// (port/golden/voice_relay), the rest (smoothing, fade, effects table, open mic, frame cap, wobble, bob, the
    /// playout queue) from voice.gd's code.</summary>
    public class VoiceRulesTests
    {
        static Vector3 V(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        [Test]
        public void RelayTargets() => Golden.Run("voice_relay", "relay_targets", item =>
        {
            var inp = item.In;
            var pos = new Dictionary<int, Vector3>();
            foreach (var p in inp.Get("pos").EnumerateObject())
                pos[int.Parse(p.Name)] = V(p.Value);
            var teams = new Dictionary<int, int>();
            foreach (var t in inp.Get("teams").EnumerateObject())
                teams[int.Parse(t.Name)] = t.Value.GetInt32();
            var audience = inp.IntList("players").Concat(inp.IntList("spectators")).ToList();
            var r = VoiceRules.RelayTargets(inp.Int("from"), inp.Int("mode"), audience,
                pid => pos.TryGetValue(pid, out var v) ? v : (Vector3?)null, pid => teams.TryGetValue(pid, out var t) ? t : -1,
                inp.Str("state") == "results", inp.Double("boost"));
            return r.Select(x => new List<long> { x.To, x.Flag }).ToList();
        });

        [Test]
        public void Level() => Golden.Run("voice_relay", "level", item =>
            VoiceCodec.Level(item.In.List("data").Select(x => (byte)x.GetInt32()).ToArray(), item.In.Int("n")));

        [Test]
        public void Rms() => Golden.Run("voice_relay", "rms", item =>
            VoiceCodec.Rms(item.In.List("pcm").Select(x => (float)x.GetDouble()).ToArray()));

        [Test]
        public void SmoothAndLevelNow()
        {
            Assert.AreEqual(0.6 * 0.5, VoiceRules.Smooth(0.9, 0, 300, 0.5), 1e-12, "an old level counts as 0");
            Assert.AreEqual(0.9 + (0.5 - 0.9) * 0.6, VoiceRules.Smooth(0.9, 0, 249, 0.5), 1e-12);
            Assert.AreEqual(0.4, VoiceRules.LevelNow(0.4, 1000, 1250));
            Assert.AreEqual(0.0, VoiceRules.LevelNow(0.4, 1000, 1251), "silent after 250 ms");
        }

        [Test]
        public void Gain()
        {
            Assert.AreEqual(1.0, VoiceRules.Gain(2, VoiceRules.Range), "full inside Near");
            Assert.AreEqual(1.0, VoiceRules.Gain(4, VoiceRules.Range));
            Assert.AreEqual(0.0, VoiceRules.Gain(28, VoiceRules.Range), "nothing at the range");
            Assert.AreEqual(System.Math.Pow(0.5, 1.6), VoiceRules.Gain(16, VoiceRules.Range), 1e-12, "half way: 0.5^1.6");
            Assert.AreEqual(System.Math.Pow(0.75, 1.6), VoiceRules.Gain(16, 52), 1e-12, "a megaphone's longer range");
            Assert.AreEqual(-6.0206, VoiceRules.LinearToDb(0.5), 1e-4);
        }

        [Test]
        public void FxTable()
        {
            var players = new[] { 1, 2, 5, 9 };
            var ex = new Dictionary<int, string> { [2] = "helium" };
            var boosts = new Dictionary<int, double> { [9] = 12.0 };
            var t = VoiceRules.FxTable(players, ex, boosts, pid => pid == 1 ? "ghost" : pid == 2 ? "muffled" : pid == 5 ? "kazoo" : "");
            Assert.AreEqual(new[] { 1, 2, 9 }, t.Keys().ToArray(), "in player order; nobody with nothing");
            Assert.AreEqual(("ghost", 0.0), t[1]);
            Assert.AreEqual(("helium", 0.0), t[2], "an explicit effect wins");
            Assert.IsFalse(t.ContainsKey(5), "an unknown name is none");
            Assert.AreEqual(("", 12.0), t[9], "a boost alone");
            Assert.IsTrue(VoiceRules.SameTable(t, VoiceRules.FxTable(players, ex, boosts, pid => pid == 1 ? "ghost" : pid == 2 ? "x" : "")));
            Assert.IsFalse(VoiceRules.SameTable(t, VoiceRules.FxTable(players, ex, new Dictionary<int, double>(), pid => pid == 1 ? "ghost" : "")));
            Assert.AreEqual(0, VoiceRules.FxTable(players, new Dictionary<int, string>(), new Dictionary<int, double>(), null).Count);
        }

        [Test]
        public void OpenMic()
        {
            double hold = 0;
            Assert.IsFalse(VoiceRules.OpenMic(ref hold, 0.001, -42), "-60 dB: closed");
            Assert.IsTrue(VoiceRules.OpenMic(ref hold, 0.1, -42), "-20 dB: open");
            int open = 1;
            while (VoiceRules.OpenMic(ref hold, 0.0, -42))
                open++;
            Assert.AreEqual(10, open, "held 0.4 s = ten 40 ms frames after the last loud one");
            Assert.AreEqual(0, VoiceRules.ModeIndex("proximity"));
            Assert.AreEqual(2, VoiceRules.ModeIndex("both"));
            Assert.AreEqual(0, VoiceRules.ModeIndex("nope"));
        }

        [Test]
        public void InRate()
        {
            var r = new VoiceInRate();
            int ok = 0;
            for (int i = 0; i < 50; i++)
                if (r.Allow(7, 5000 + i)) ok++;
            Assert.AreEqual(40, ok, "40 a second");
            Assert.IsTrue(r.Allow(7, 6000), "a new second");
            Assert.IsTrue(r.Allow(8, 5999), "per peer");
        }

        [Test]
        public void WobbleAndBob()
        {
            for (double t = 0; t < 30; t += 0.37)
            {
                double p = VoiceRules.WobblePitch("drunk", t);
                Assert.That(p, Is.InRange(0.90, 0.98));
                Assert.That(VoiceRules.WobblePitch("wasted", t), Is.InRange(0.86, 0.97));
            }
            Assert.AreEqual(0.90 + 0.08 * 0.5, VoiceRules.WobblePitch("drunk", 0) - 0.08 * (0.2 * System.Math.Sin(1.3)), 1e-9);
            double e = VoiceRules.BobEnvelope(0, 1.0, 1.0 / 60);
            Assert.AreEqual(1.0 - System.Math.Exp(-14.0 / 60), e, 1e-12);
            Assert.AreEqual(0.0, VoiceRules.BobOffset(0.001, 1000, 3), "under 0.002: still");
            Assert.AreEqual(0.5 * 0.07 * (0.55 + 0.45 * System.Math.Sin(1000 * 0.022 + 3)), VoiceRules.BobOffset(0.5, 1000, 3), 1e-12);
        }

        [Test]
        public void Playout()
        {
            var o = new VoicePlayout();
            var f = new float[VoiceCodec.Frame];
            for (int i = 0; i < f.Length; i++) f[i] = 0.25f;
            o.Push(f, 0.0);
            Assert.IsTrue(o.Holding, "a talk spurt waits for a cushion");
            Assert.AreEqual(0, o.Buffered);
            o.Push(f, 0.04);
            Assert.IsFalse(o.Holding, "two frames: it plays");
            Assert.AreEqual(1280, o.Buffered);
            var dst = new float[1000];
            Assert.AreEqual(1000, o.Read(dst, 1000));
            Assert.AreEqual(0.25f, dst[999]);
            Assert.AreEqual(280, o.Read(dst, 1000), "then silence");
            Assert.AreEqual(0f, dst[500]);
            // one frame alone plays after 0.12 s
            var o2 = new VoicePlayout();
            o2.Push(f, 1.0);
            o2.Tick(1.1);
            Assert.IsTrue(o2.Holding);
            o2.Tick(1.13);
            Assert.IsFalse(o2.Holding);
            Assert.AreEqual(640, o2.Buffered);
            // too far behind: frames are dropped past 0.3 s queued
            var o3 = new VoicePlayout();
            for (int i = 0; i < 20; i++)
                o3.Push(f, i * 0.04);
            Assert.LessOrEqual(o3.Buffered, (int)(0.3 * VoiceCodec.Rate) + VoiceCodec.Frame);
            Assert.Greater(o3.Dropped, 0);
        }
    }
}
