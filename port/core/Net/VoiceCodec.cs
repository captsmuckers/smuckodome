using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// scripts/voice_codec.gd: 16 kHz mono IMA ADPCM voice codec (4 bits a sample). One frame = Frame samples (40 ms).
    /// Each encoded frame carries its own start state: [pred lo, pred hi, index, 320 bytes of nibbles (low nibble first)].
    /// One encoder instance per sender. Card L1-37 (a), ported and checked against golden/voice.
    /// </summary>
    public sealed class VoiceCodec
    {
        public const int Rate = 16000;              // voice_codec.gd:11
        public const int Frame = 640;               // :12 (40 ms)
        public const int Bytes = 3 + Frame / 2;     // :13
        /// <summary>voice_codec.gd:15-19 STEPS.</summary>
        public static readonly int[] Steps = { 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707,
            1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845,
            8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };
        /// <summary>:20 INDEX.</summary>
        public static readonly int[] Index = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };
        int _pred;
        int _index;

        /// <summary>voice_codec.gd:26-67 encode (keeps the predictor state for the next frame).</summary>
        public byte[] Encode(IReadOnlyList<float> pcm)
        {
            var output = new byte[Bytes];
            int pred = _pred, index = _index;
            int p16 = pred & 0xFFFF;
            output[0] = (byte)(p16 & 0xFF);
            output[1] = (byte)((p16 >> 8) & 0xFF);
            output[2] = (byte)index;
            int n = Math.Min(pcm.Count, Frame);
            for (int i = 0; i < Frame; i++)
            {
                long s = 0;
                if (i < n)
                    s = Math.Clamp((long)(pcm[i] * 32767.0), -32768, 32767);
                int step = Steps[index];
                long diff = s - pred;
                int code = 0;
                if (diff < 0) { code = 8; diff = -diff; }
                int dq = step >> 3;
                if (diff >= step) { code |= 4; diff -= step; dq += step; }
                if (diff >= (step >> 1)) { code |= 2; diff -= step >> 1; dq += step >> 1; }
                if (diff >= (step >> 2)) { code |= 1; dq += step >> 2; }
                pred = Math.Clamp((code & 8) != 0 ? pred - dq : pred + dq, -32768, 32767);
                index = Math.Clamp(index + Index[code], 0, 88);
                int b = 3 + (i >> 1);
                if ((i & 1) != 0) output[b] = (byte)(output[b] | (code << 4));
                else output[b] = (byte)code;
            }
            _pred = pred; _index = index;
            return output;
        }

        /// <summary>voice_codec.gd:70-94 decode.</summary>
        public static float[] Decode(IReadOnlyList<byte> data)
        {
            if (data.Count < 3) return new float[0];
            int pred = data[0] | (data[1] << 8);
            if (pred >= 32768) pred -= 65536;
            int index = Math.Clamp((int)data[2], 0, 88);
            int n = Math.Min((data.Count - 3) * 2, Frame);
            var pcm = new float[n];
            for (int i = 0; i < n; i++)
            {
                int bt = data[3 + (i >> 1)];
                int code = (i & 1) != 0 ? (bt >> 4) : (bt & 15);
                int step = Steps[index];
                int dq = step >> 3;
                if ((code & 4) != 0) dq += step;
                if ((code & 2) != 0) dq += step >> 1;
                if ((code & 1) != 0) dq += step >> 2;
                pred = Math.Clamp((code & 8) != 0 ? pred - dq : pred + dq, -32768, 32767);
                index = Math.Clamp(index + Index[code], 0, 88);
                pcm[i] = (float)(pred / 32768.0);
            }
            return pcm;
        }

        /// <summary>voice_codec.gd:99-123 level.</summary>
        public static double Level(IReadOnlyList<byte> data, int n = 160)
        {
            if (data.Count < 3) return 0.0;
            int pred = data[0] | (data[1] << 8);
            if (pred >= 32768) pred -= 65536;
            int index = Math.Clamp((int)data[2], 0, 88);
            n = Math.Min(n, (data.Count - 3) * 2);
            double s = 0.0;
            for (int i = 0; i < n; i++)
            {
                int bt = data[3 + (i >> 1)];
                int code = (i & 1) != 0 ? (bt >> 4) : (bt & 15);
                int step = Steps[index];
                int dq = step >> 3;
                if ((code & 4) != 0) dq += step;
                if ((code & 2) != 0) dq += step >> 1;
                if ((code & 1) != 0) dq += step >> 2;
                pred = Math.Clamp((code & 8) != 0 ? pred - dq : pred + dq, -32768, 32767);
                index = Math.Clamp(index + Index[code], 0, 88);
                double v = pred / 32768.0;
                s += v * v;
            }
            return Math.Sqrt(s / Math.Max(n, 1));
        }

        /// <summary>voice_codec.gd:149-155 rms.</summary>
        public static double Rms(IReadOnlyList<float> pcm)
        {
            if (pcm.Count == 0) return 0.0;
            double s = 0.0;
            foreach (double v in pcm) s += v * v;
            return Math.Sqrt(s / pcm.Count);
        }

        /// <summary>voice_codec.gd:159-165 tone.</summary>
        public static float[] Tone(int start, int n, double amp = 0.5)
        {
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)(start + i) / Rate;
                o[i] = (float)(amp * Math.Sin(Math.PI * 2 * 440.0 * t) * (0.75 + 0.25 * Math.Sin(Math.PI * 2 * 3.0 * t)));
            }
            return o;
        }

        /// <summary>voice_codec.gd:128-146 Resampler (box filter, keeps state between pushes).</summary>
        public sealed class Resampler
        {
            public double Ratio = 3.0;
            double _acc;
            int _n;
            double _pos;

            public Resampler(double fromRate) { Ratio = Math.Max(1.0, fromRate / (double)Rate); }

            public void Push(IReadOnlyList<Vector2> frames, double gain, List<float> output)
            {
                foreach (var f in frames)
                {
                    _acc += ((double)f.X + f.Y) * 0.5;
                    _n += 1;
                    _pos += 1.0;
                    if (_pos >= Ratio)
                    {
                        _pos -= Ratio;
                        output.Add((float)Math.Clamp(_acc / _n * gain, -1.0, 1.0));
                        _acc = 0.0;
                        _n = 0;
                    }
                }
            }
        }
    }
}
