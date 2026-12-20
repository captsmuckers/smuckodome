using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class MouthMapTests
    {
        static MouthMap FromFile() => MouthMap.Parse(Repo.File("tools/bartender/rhubarb_to_arkit.json"));

        [Test]
        public void DefaultIsTheShippedMapping()
        {
            var f = FromFile();
            var d = MouthMap.Default;
            Assert.AreEqual(f.BlendMs, d.BlendMs);
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C", "D", "E", "F", "G", "H", "X" }, d.Shapes.Keys);
            CollectionAssert.AreEquivalent(f.Shapes.Keys, d.Shapes.Keys);
            CollectionAssert.AreEquivalent(f.Moods.Keys, d.Moods.Keys);
            foreach (var kv in f.Shapes)
                CollectionAssert.AreEquivalent(kv.Value, d.Shapes[kv.Key], kv.Key);
            foreach (var kv in f.Moods)
                CollectionAssert.AreEquivalent(kv.Value, d.Moods[kv.Key], kv.Key);
            Assert.IsTrue(d.AllShapes().Contains("jawOpen"));
            Assert.IsFalse(d.AllShapes().Exists(s => s.StartsWith("_", StringComparison.Ordinal)));
        }

        [Test]
        public void CuesCrossFade()
        {
            var m = MouthMap.Default;
            var cues = new List<MouthCue> { new MouthCue(0.0, 0.5, "X"), new MouthCue(0.5, 1.0, "D"), new MouthCue(1.0, 1.2, "A") };
            Assert.AreEqual(-1, MouthMap.CueAt(cues, -0.1));
            Assert.AreEqual(1, MouthMap.CueAt(cues, 0.7));
            Assert.AreEqual(-1, MouthMap.CueAt(cues, 1.2));
            double J(Dictionary<string, double> w) => w.TryGetValue("jawOpen", out var v) ? v : 0.0;
            Assert.AreEqual(0.0, J(m.Mouth(cues, 0.2)), 1e-9);
            Assert.AreEqual(0.65 * 0.5, J(m.Mouth(cues, 0.53)), 1e-6);   // halfway through the 60 ms blend into D
            Assert.AreEqual(0.65, J(m.Mouth(cues, 0.8)), 1e-9);
            var a = m.Mouth(cues, 1.1);                                   // A after the blend: lips pressed, jaw shut
            Assert.AreEqual(0.0, J(a), 1e-9);
            Assert.AreEqual(0.45, a["mouthPressLeft"], 1e-9);
            Assert.AreEqual(0.0, J(m.Mouth(cues, 5.0)), 1e-9);              // after the line: rest
        }

        [Test]
        public void MoodOverlayIsClampedAndFades()
        {
            var m = MouthMap.Default;
            var cues = new List<MouthCue> { new MouthCue(0.0, 2.0, "B") };
            var face = m.Face(cues, 1.0, "amused", 1.0);
            Assert.AreEqual(0.1 + 0.35, face["mouthSmileLeft"], 1e-9);
            Assert.AreEqual(0.2, face["cheekSquintLeft"], 1e-9);
            var big = new MouthMap();
            big.Shapes["X"] = new Dictionary<string, double> { ["jawOpen"] = 0.9 };
            big.Moods["m"] = new Dictionary<string, double> { ["jawOpen"] = 0.5 };
            Assert.AreEqual(1.0, big.Face(cues, 9.0, "m", 1.0)["jawOpen"], 1e-9);
            Assert.IsFalse(m.Face(cues, 1.0, "nosuchmood", 1.0).ContainsKey("cheekSquintLeft"));
            Assert.AreEqual(0.0, MouthMap.MoodK(-1, 3));
            Assert.AreEqual(0.5, MouthMap.MoodK(0.125, 3), 1e-9);
            Assert.AreEqual(1.0, MouthMap.MoodK(2.9, 3));
            Assert.AreEqual(0.5, MouthMap.MoodK(3.2, 3), 1e-9);
            Assert.AreEqual(0.0, MouthMap.MoodK(4.0, 3));
        }

        [Test]
        public void CuesPackForTheWire()
        {
            var c = new List<MouthCue> { new MouthCue(0.0, 0.83, "X"), new MouthCue(0.83, 0.9, "G"), new MouthCue(0.9, 1.32, "B") };
            string s = MouthMap.Pack(c);
            Assert.AreEqual("0,830,X;830,900,G;900,1320,B", s);
            CollectionAssert.AreEqual(c, MouthMap.Unpack(s));
            Assert.AreEqual(0, MouthMap.Unpack("").Count);
            Assert.AreEqual(1, MouthMap.Unpack("bad;1,2,A;x,y").Count);
        }

        [Test]
        public void LineAudioRoundTrips()
        {
            // a 24 kHz tone (the TTS rate) -> 16 kHz ADPCM frames -> samples: same length (to a frame), close to the source
            int rate = 24000, n = rate * 3 / 2;
            var pcm = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short v = (short)(Math.Sin(2 * Math.PI * 220 * i / rate) * 12000);
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            var frames = LineAudio.Encode(Wav.Write(pcm, rate));
            Assert.AreEqual((int)Math.Ceiling(1.5 / LineAudio.FrameS), frames.Count);
            foreach (var f in frames)
                Assert.AreEqual(SmuckoDome.Core.Net.VoiceCodec.Bytes, f.Length);
            var s = LineAudio.Decode(frames);
            double err = 0, sig = 0;
            for (int i = 200; i < 16000; i++)
            {
                double want = Math.Sin(2 * Math.PI * 220 * i / 16000.0) * 12000 / 32768.0;
                err += (s[i] - want) * (s[i] - want);
                sig += want * want;
            }
            Assert.Greater(10 * Math.Log10(sig / err), 20.0, "SNR dB");
            var (back, br, bc) = Wav.Read(LineAudio.ToWav(frames));
            Assert.AreEqual(16000, br);
            Assert.AreEqual(1, bc);
            Assert.AreEqual(frames.Count * SmuckoDome.Core.Net.VoiceCodec.Frame * 2, back.Length);
        }
    }
}
