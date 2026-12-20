using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// Rhubarb mouth cues to ARKit blend-shape weights (tools/bartender/rhubarb_to_arkit.json): each cue's shape targets
    /// its weights; the change to the next one cross-fades over BlendMs (from the cue's start). A mood overlay (sultry,
    /// amused, bored...) adds its weights for the whole line, faded in and out by the caller's k; sums are clamped to 1.
    /// Unlisted shapes are 0. Every client runs it from the same cues, so her mouth matches the audio it plays.
    /// </summary>
    public sealed class MouthMap
    {
        public readonly Dictionary<string, Dictionary<string, double>> Shapes = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, double>> Moods = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        public double BlendMs = 60.0;

        /// <summary>The data of tools/bartender/rhubarb_to_arkit.json (MouthMapTests keeps them the same).</summary>
        public const string DefaultJson = @"{""_blend_ms"":60,""shapes"":{""X"":{""jawOpen"":0.0,""mouthClose"":0.0,""mouthSmileLeft"":0.05,""mouthSmileRight"":0.05},""A"":{""jawOpen"":0.0,""mouthClose"":0.15,""mouthPressLeft"":0.45,""mouthPressRight"":0.45,""mouthRollLower"":0.15,""mouthRollUpper"":0.1},""B"":{""jawOpen"":0.12,""mouthStretchLeft"":0.25,""mouthStretchRight"":0.25,""mouthUpperUpLeft"":0.15,""mouthUpperUpRight"":0.15,""mouthLowerDownLeft"":0.15,""mouthLowerDownRight"":0.15,""mouthSmileLeft"":0.1,""mouthSmileRight"":0.1},""C"":{""jawOpen"":0.35,""mouthStretchLeft"":0.2,""mouthStretchRight"":0.2,""mouthUpperUpLeft"":0.25,""mouthUpperUpRight"":0.25,""mouthLowerDownLeft"":0.35,""mouthLowerDownRight"":0.35},""D"":{""jawOpen"":0.65,""mouthUpperUpLeft"":0.3,""mouthUpperUpRight"":0.3,""mouthLowerDownLeft"":0.5,""mouthLowerDownRight"":0.5,""mouthStretchLeft"":0.1,""mouthStretchRight"":0.1},""E"":{""jawOpen"":0.3,""mouthFunnel"":0.4,""mouthPucker"":0.15,""mouthLowerDownLeft"":0.15,""mouthLowerDownRight"":0.15},""F"":{""jawOpen"":0.12,""mouthPucker"":0.75,""mouthFunnel"":0.35},""G"":{""jawOpen"":0.08,""mouthRollLower"":0.55,""mouthUpperUpLeft"":0.3,""mouthUpperUpRight"":0.3,""mouthPressLeft"":0.1,""mouthPressRight"":0.1},""H"":{""jawOpen"":0.25,""tongueOut"":0.1,""mouthLowerDownLeft"":0.2,""mouthLowerDownRight"":0.2,""mouthStretchLeft"":0.1,""mouthStretchRight"":0.1}},""moods"":{""smirk"":{""mouthSmileLeft"":0.35,""mouthDimpleLeft"":0.2,""browDownRight"":0.15},""bored"":{""eyeBlinkLeft"":0.25,""eyeBlinkRight"":0.25,""mouthFrownLeft"":0.1,""mouthFrownRight"":0.1},""sultry"":{""eyeSquintLeft"":0.3,""eyeSquintRight"":0.3,""eyeBlinkLeft"":0.15,""eyeBlinkRight"":0.15,""mouthSmileLeft"":0.15,""mouthSmileRight"":0.15},""annoyed"":{""browDownLeft"":0.45,""browDownRight"":0.45,""noseSneerLeft"":0.2,""noseSneerRight"":0.2},""amused"":{""mouthSmileLeft"":0.35,""mouthSmileRight"":0.35,""cheekSquintLeft"":0.2,""cheekSquintRight"":0.2},""eyeroll"":{""eyeLookUpLeft"":0.8,""eyeLookUpRight"":0.8,""browOuterUpLeft"":0.2,""browOuterUpRight"":0.2}}}";

        static MouthMap? _default;
        public static MouthMap Default => _default ??= Parse(DefaultJson);

        /// <summary>Either layout: rhubarb_to_arkit.json itself (shapes at the top, "_mood_overlay", "_blend_ms") or the
        /// compact one (DefaultJson: "shapes", "moods").</summary>
        public static MouthMap Parse(string json)
        {
            var m = new MouthMap();
            if (!(GdJson.Parse(json) is GdDict<string, object?> d))
                return m;
            m.BlendMs = GdVar.Float(d.Get("_blend_ms", 60.0));
            var shapes = d.Get("shapes", null) as GdDict<string, object?> ?? d;
            var moods = d.Get("moods", null) as GdDict<string, object?> ?? d.Get("_mood_overlay", null) as GdDict<string, object?>;
            foreach (var kv in shapes)
                if (!kv.Key.StartsWith("_", StringComparison.Ordinal) && kv.Value is GdDict<string, object?> w)
                    m.Shapes[kv.Key] = Weights(w);
            if (moods != null)
                foreach (var kv in moods)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal) && kv.Value is GdDict<string, object?> w)
                        m.Moods[kv.Key] = Weights(w);
            return m;
        }

        static Dictionary<string, double> Weights(GdDict<string, object?> w)
        {
            var o = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in w)
                if (!kv.Key.StartsWith("_", StringComparison.Ordinal) && (kv.Value is double || kv.Value is long))
                    o[kv.Key] = GdVar.Float(kv.Value);
            return o;
        }

        /// <summary>Every blend shape the map can touch (so a client can zero them between lines).</summary>
        public List<string> AllShapes()
        {
            var all = new List<string>();
            foreach (var set in new[] { Shapes, Moods })
                foreach (var kv in set)
                    foreach (var k in kv.Value.Keys)
                        if (!all.Contains(k))
                            all.Add(k);
            all.Sort(StringComparer.Ordinal);
            return all;
        }

        /// <summary>The cue playing at t (seconds; index into cues), or -1 before the first / after the last.</summary>
        public static int CueAt(IReadOnlyList<MouthCue> cues, double t)
        {
            for (int i = 0; i < cues.Count; i++)
                if (t >= cues[i].Start && t < cues[i].End)
                    return i;
            return -1;
        }

        Dictionary<string, double> ShapeOf(string v) => Shapes.TryGetValue(v, out var w) ? w : (Shapes.TryGetValue("X", out var x) ? x : new Dictionary<string, double>());

        /// <summary>The mouth at t: the cue's shape, cross-faded from the one before over BlendMs. Outside the cues: X (rest).</summary>
        public Dictionary<string, double> Mouth(IReadOnlyList<MouthCue> cues, double t)
        {
            int i = CueAt(cues, t);
            var o = new Dictionary<string, double>(StringComparer.Ordinal);
            if (i < 0)
            {
                foreach (var kv in ShapeOf("X"))
                    o[kv.Key] = kv.Value;
                return o;
            }
            var cur = ShapeOf(cues[i].Value);
            var prev = i > 0 ? ShapeOf(cues[i - 1].Value) : ShapeOf("X");
            double k = BlendMs <= 0.0 ? 1.0 : Math.Min(1.0, Math.Max(0.0, (t - cues[i].Start) * 1000.0 / BlendMs));
            foreach (var kv in prev)
                o[kv.Key] = kv.Value * (1.0 - k);
            foreach (var kv in cur)
                o[kv.Key] = (o.TryGetValue(kv.Key, out var a) ? a : 0.0) + kv.Value * k;
            return o;
        }

        /// <summary>The whole face at t: the mouth plus the mood overlay times moodK (0..1), each weight clamped to 0..1.</summary>
        public Dictionary<string, double> Face(IReadOnlyList<MouthCue> cues, double t, string mood, double moodK)
        {
            var o = Mouth(cues, t);
            if (moodK > 0.0 && Moods.TryGetValue(mood ?? "", out var mw))
                foreach (var kv in mw)
                    o[kv.Key] = (o.TryGetValue(kv.Key, out var a) ? a : 0.0) + kv.Value * moodK;
            foreach (var k in new List<string>(o.Keys))
                o[k] = Math.Min(1.0, Math.Max(0.0, o[k]));
            return o;
        }

        /// <summary>How much of the mood shows at t of a line dur long: in over 0.25 s, held, out over 0.4 s after.</summary>
        public static double MoodK(double t, double dur)
        {
            if (t < 0.0)
                return 0.0;
            if (t < 0.25)
                return t / 0.25;
            if (t <= dur)
                return 1.0;
            return Math.Max(0.0, 1.0 - (t - dur) / 0.4);
        }

        /// <summary>A line's cues as one string for the wire ("start,end,V;..." in ms) and back.</summary>
        public static string Pack(IReadOnlyList<MouthCue> cues)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in cues)
            {
                if (sb.Length > 0)
                    sb.Append(';');
                sb.Append((long)Math.Round(c.Start * 1000.0)).Append(',').Append((long)Math.Round(c.End * 1000.0)).Append(',').Append(c.Value);
            }
            return sb.ToString();
        }

        public static List<MouthCue> Unpack(string s)
        {
            var o = new List<MouthCue>();
            foreach (var part in (s ?? "").Split(';'))
            {
                var f = part.Split(',');
                if (f.Length == 3 && long.TryParse(f[0], out var a) && long.TryParse(f[1], out var b) && f[2].Length > 0)
                    o.Add(new MouthCue(a / 1000.0, b / 1000.0, f[2]));
            }
            return o;
        }
    }

    /// <summary>
    /// Voice on the wire. Her lines (<see cref="EncodePcm"/>): the reply's WAV as 16-bit mono PCM at its own rate (24 kHz from
    /// Qwen3-TTS, ~48 KB a second), in 40 ms frames, bit-exact (2026-12-20 owner: her voice sounded staticky, like an old
    /// radio: it went through the voice chat's 4-bit ADPCM at 16 kHz, which cut everything over 8 kHz and added hiss).
    /// Push-to-talk (<see cref="Encode"/> / <see cref="ToWav"/>) stays on the voice chat's 40 ms IMA ADPCM frames at 16 kHz
    /// (Core VoiceCodec: 323 bytes a frame, 8 KB a second, each frame decodes on its own) and back into a 16 kHz WAV for
    /// speech-to-text.
    /// </summary>
    public static class LineAudio
    {
        /// <summary>Her line's frames are this long (at any rate: 960 samples at 24 kHz).</summary>
        public const int PcmFrameMs = 40;
        /// <summary>Rates a line may be sent at (a header outside this is refused).</summary>
        public const int MinRate = 8000, MaxRate = 48000;

        /// <summary>Samples in one of her line's frames at <paramref name="rate"/>.</summary>
        public static int PcmFrameSamples(int rate) => Math.Max(1, rate * PcmFrameMs / 1000);

        /// <summary>Bytes in one of her line's frames at <paramref name="rate"/> (16-bit mono).</summary>
        public static int PcmFrameBytes(int rate) => PcmFrameSamples(rate) * 2;

        /// <summary>Seconds in one of her line's frames at <paramref name="rate"/> (0.04 at 24 kHz).</summary>
        public static double PcmFrameS(int rate) => (double)PcmFrameSamples(rate) / rate;

        /// <summary>
        /// Her line for the wire: the WAV's rate and its samples as 16-bit mono PCM at that rate (a stereo file is mixed down,
        /// nothing is resampled or re-encoded), cut into <see cref="PcmFrameMs"/> frames, the last one zero-padded. The mouth
        /// cues (Rhubarb, seconds from the start of the same WAV) line up unchanged.
        /// </summary>
        public static (int Rate, List<byte[]> Frames) EncodePcm(byte[] wav)
        {
            var (pcm, rate, ch) = Wav.Read(wav);
            if (rate < MinRate || rate > MaxRate)
                throw new FormatException("line audio rate " + rate + " outside " + MinRate + "-" + MaxRate);
            byte[] mono = ch <= 1 ? pcm : Wav.ToMono(pcm, ch);
            int fb = PcmFrameBytes(rate);
            var frames = new List<byte[]>();
            for (int i = 0; i < mono.Length; i += fb)
            {
                var f = new byte[fb];
                Buffer.BlockCopy(mono, i, f, 0, Math.Min(fb, mono.Length - i));
                frames.Add(f);
            }
            return (rate, frames);
        }

        /// <summary>Her line's frames back to samples (-1..1, at the rate they were sent); a missing frame (null) is silence.</summary>
        public static float[] DecodePcm(IReadOnlyList<byte[]?> frames, int rate)
        {
            int fs = PcmFrameSamples(rate);
            var o = new float[frames.Count * fs];
            for (int f = 0; f < frames.Count; f++)
            {
                var b = frames[f];
                if (b == null)
                    continue;
                for (int k = 0; k < fs && k * 2 + 1 < b.Length; k++)
                    o[f * fs + k] = (short)(b[k * 2] | (b[k * 2 + 1] << 8)) / 32768f;
            }
            return o;
        }

        public const double FrameS = (double)VoiceCodecFrame / 16000.0;
        const int VoiceCodecFrame = SmuckoDome.Core.Net.VoiceCodec.Frame;

        /// <summary>A WAV's voice-chat frames (16 kHz ADPCM, the last one zero-padded): push-to-talk, not her lines.</summary>
        public static List<byte[]> Encode(byte[] wav)
        {
            var (pcm, rate, ch) = Wav.Read(wav);
            var p16 = Wav.ToMono16k(pcm, rate, ch);
            int n = p16.Length / 2;
            var enc = new SmuckoDome.Core.Net.VoiceCodec();
            var frames = new List<byte[]>();
            var buf = new float[VoiceCodecFrame];
            for (int i = 0; i < n; i += VoiceCodecFrame)
            {
                int m = Math.Min(VoiceCodecFrame, n - i);
                for (int k = 0; k < VoiceCodecFrame; k++)
                    buf[k] = k < m ? BitConverter.ToInt16(p16, (i + k) * 2) / 32768f : 0f;
                frames.Add(enc.Encode(buf));
            }
            return frames;
        }

        /// <summary>Frames back to samples (-1..1, 16 kHz).</summary>
        public static float[] Decode(IReadOnlyList<byte[]> frames)
        {
            var o = new float[frames.Count * VoiceCodecFrame];
            for (int f = 0; f < frames.Count; f++)
            {
                var s = SmuckoDome.Core.Net.VoiceCodec.Decode(frames[f]);
                Array.Copy(s, 0, o, f * VoiceCodecFrame, Math.Min(s.Length, VoiceCodecFrame));
            }
            return o;
        }

        /// <summary>Frames as a 16 kHz 16-bit mono WAV (push-to-talk to speech-to-text).</summary>
        public static byte[] ToWav(IReadOnlyList<byte[]> frames)
        {
            var s = Decode(frames);
            var b = new byte[s.Length * 2];
            for (int i = 0; i < s.Length; i++)
            {
                short v = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(s[i] * 32767.0)));
                b[i * 2] = (byte)(v & 0xff);
                b[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            return Wav.Write(b, 16000);
        }
    }
}
