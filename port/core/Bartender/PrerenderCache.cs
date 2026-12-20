using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// Voice lines rendered once (at first run, on the CPU) and kept in the per-user cache:
    /// &lt;cache&gt;/prerender/&lt;voice key&gt;/&lt;line key&gt;.wav + .cues.json. The voice key covers the talker model and the
    /// speaker embedding, so a new voice or model renders a fresh set. A host-side cache of binary files, so it uses
    /// System.IO directly (like Platform.ReleaseZip); game rules never touch it.
    /// </summary>
    public sealed class PrerenderCache
    {
        public readonly string Dir;

        public PrerenderCache(string cacheRoot, string voiceKey)
        {
            Dir = Path.Combine(cacheRoot, "prerender", voiceKey);
        }

        public static string Hex(byte[] data, int chars = 64)
        {
            using var sha = SHA256.Create();
            var h = sha.ComputeHash(data);
            var sb = new StringBuilder();
            foreach (var b in h) sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString().Substring(0, chars);
        }

        /// <summary>"tts-0.6b-q8-1a2b3c4d5e6f" (or "-default" when no clone is installed).</summary>
        public static string VoiceKey(string talkerId, byte[]? spk) => talkerId + "-" + (spk == null ? "default" : Hex(spk, 12));

        public static string LineKey(string text) => Hex(Encoding.UTF8.GetBytes(text), 16);

        public string WavPath(string text) => Path.Combine(Dir, LineKey(text) + ".wav");
        public string CuesPath(string text) => Path.Combine(Dir, LineKey(text) + ".cues.json");

        public bool Has(string text) => File.Exists(WavPath(text)) && File.Exists(CuesPath(text));

        public List<string> Missing(IEnumerable<string> lines)
        {
            var m = new List<string>();
            foreach (var l in lines)
                if (!Has(l)) m.Add(l);
            return m;
        }

        public (string wav, List<MouthCue> cues)? Load(string text)
        {
            if (!Has(text))
                return null;
            return (WavPath(text), Rhubarb.ParseCues(File.ReadAllText(CuesPath(text))));
        }

        /// <summary>Stores the wav first, cues last (Has() means both are complete).</summary>
        public string StoreWav(string text, byte[] wav)
        {
            Directory.CreateDirectory(Dir);
            string p = WavPath(text);
            File.WriteAllBytes(p + ".tmp", wav);
            if (File.Exists(p)) File.Delete(p);
            File.Move(p + ".tmp", p);
            return p;
        }

        public void StoreCues(string text, List<MouthCue> cues)
        {
            string p = CuesPath(text);
            File.WriteAllText(p + ".tmp", Rhubarb.CuesJson(cues));
            if (File.Exists(p)) File.Delete(p);
            File.Move(p + ".tmp", p);
        }
    }
}
