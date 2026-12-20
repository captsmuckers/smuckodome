using System;
using System.IO;
using System.Text;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>Minimal 16-bit PCM WAV read/write and a linear resampler (push-to-talk audio to 16 kHz for whisper).</summary>
    public static class Wav
    {
        public static byte[] Write(byte[] pcm16, int rate, int channels = 1)
        {
            var ms = new MemoryStream(44 + pcm16.Length);
            var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + pcm16.Length);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(pcm16.Length);
            w.Write(pcm16);
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>(PCM bytes, sample rate, channels) of a 16-bit PCM WAV. Other chunks are skipped.</summary>
        public static (byte[] pcm, int rate, int channels) Read(byte[] wav)
        {
            if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
                throw new FormatException("not a WAV file");
            int pos = 12, rate = 0, ch = 0, bits = 0;
            while (pos + 8 <= wav.Length)
            {
                string id = Encoding.ASCII.GetString(wav, pos, 4);
                int size = BitConverter.ToInt32(wav, pos + 4);
                int body = pos + 8;
                if (id == "fmt ")
                {
                    ch = BitConverter.ToInt16(wav, body + 2);
                    rate = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToInt16(wav, body + 14);
                }
                else if (id == "data")
                {
                    if (bits != 16)
                        throw new FormatException("only 16-bit PCM WAV is supported");
                    int n = Math.Min(size < 0 ? wav.Length - body : size, wav.Length - body);
                    var pcm = new byte[n - n % 2];
                    Buffer.BlockCopy(wav, body, pcm, 0, pcm.Length);
                    return (pcm, rate, ch);
                }
                pos = body + size + (size & 1);
            }
            throw new FormatException("WAV has no data chunk");
        }

        /// <summary>Downmix interleaved 16-bit PCM to mono at the same rate (her line audio: no resampling).</summary>
        public static byte[] ToMono(byte[] pcm, int channels)
        {
            int frames = pcm.Length / 2 / Math.Max(1, channels);
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float s = 0;
                for (int c = 0; c < channels; c++)
                    s += BitConverter.ToInt16(pcm, (f * channels + c) * 2);
                mono[f] = s / channels;
            }
            return Pack(mono);
        }

        /// <summary>Downmix to mono and resample to 16 kHz (linear interpolation; fine for speech recognition).</summary>
        public static byte[] ToMono16k(byte[] pcm, int rate, int channels)
        {
            int frames = pcm.Length / 2 / Math.Max(1, channels);
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float s = 0;
                for (int c = 0; c < channels; c++)
                    s += BitConverter.ToInt16(pcm, (f * channels + c) * 2);
                mono[f] = s / channels;
            }
            if (rate == 16000)
                return Pack(mono);
            int outN = (int)((long)frames * 16000 / rate);
            var o = new float[outN];
            for (int i = 0; i < outN; i++)
            {
                double src = (double)i * rate / 16000;
                int a = (int)src;
                int b = Math.Min(a + 1, frames - 1);
                double t = src - a;
                o[i] = (float)(mono[a] * (1 - t) + mono[b] * t);
            }
            return Pack(o);
        }

        static byte[] Pack(float[] s)
        {
            var b = new byte[s.Length * 2];
            for (int i = 0; i < s.Length; i++)
            {
                short v = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(s[i], MidpointRounding.AwayFromZero)));
                b[i * 2] = (byte)(v & 0xff);
                b[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            return b;
        }
    }
}
