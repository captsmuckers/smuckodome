// scripts/voice_codec.gd -> port/core/Net/VoiceCodec.cs, against golden/voice (tools/port_export/voice.gd). Card L1-37 (a).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Net
{
    public class VoiceCodecTests
    {
        static List<float> Floats(System.Text.Json.JsonElement e) => e.EnumerateArray().Select(x => (float)x.GetDouble()).ToList();

        [Test]
        public void Encode() => Golden.Run("voice", "encode", item =>
        {
            var enc = new VoiceCodec();
            var outs = new List<List<int>>();
            foreach (var f in item.In.List("frames"))
                outs.Add(enc.Encode(Floats(f)).Select(b => (int)b).ToList());
            return outs;
        }, Tol.Exact);

        [Test]
        public void Decode() => Golden.Run("voice", "decode", item =>
        {
            var data = item.In.IntList("data").Select(b => (byte)b).ToList();
            return new
            {
                pcm = VoiceCodec.Decode(data),
                level = VoiceCodec.Level(data, item.In.Int("n")),
                level_default = VoiceCodec.Level(data),
            };
        });

        [Test]
        public void Tone() => Golden.Run("voice", "tone", item =>
        {
            var t = VoiceCodec.Tone(item.In.Int("start"), item.In.Int("n"), item.In.Double("amp"));
            return new { tone = t, rms = VoiceCodec.Rms(t) };
        }, Tol.Float32);

        [Test]
        public void Resample() => Golden.Run("voice", "resample", item =>
        {
            var r = new VoiceCodec.Resampler(item.In.Double("rate"));
            var outs = new List<List<float>>();
            foreach (var p in item.In.List("pushes"))
            {
                var frames = p.Get("frames").EnumerateArray()
                    .Select(v => new Vector2((float)v[0].GetDouble(), (float)v[1].GetDouble())).ToList();
                var output = new List<float> { 0.125f };
                r.Push(frames, p.Double("gain"), output);
                outs.Add(output);
            }
            return new { ratio = r.Ratio, outs };
        });
    }
}
