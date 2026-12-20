using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.Core.Audio;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Audio;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// S-AUD-01..04: the sound banks copied in by Editor/AssetSync resolve with Godot's names; the shared player's rules
    /// (gaps, voice caps, the wobble, impacts), the bus levels, music sets, and that a batch run counts but never plays.
    /// </summary>
    public class AudioTests
    {
        static string RepoAudio => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "audio"));

        /// <summary>Every Godot sound event (audio/&lt;event&gt;/*.ogg, the key Audio.at / Audio.ui take) resolves to the
        /// same clips by the same names; games' own .ogg files too.</summary>
        [Test]
        public void EveryGodotEventResolves()
        {
            Assert.IsTrue(Directory.Exists(RepoAudio), "the Godot tree's audio/");
            var bad = new List<string>();
            int events = 0, clips = 0;
            foreach (var dir in Directory.GetDirectories(RepoAudio))
            {
                string ev = Path.GetFileName(dir);
                if (ev == "music")
                    continue;
                int want = Directory.GetFiles(dir, "*.ogg").Length;
                if (want == 0)
                    continue;
                events++;
                var got = AudioSystem.Clips(ev);
                int ok = 0;
                foreach (var c in got)
                    if (c != null && c.length > 0f) ok++;
                clips += ok;
                if (ok != want)
                    bad.Add(GdFormat.F("%s %d/%d", ev, (long)ok, (long)want));
            }
            var games = Path.Combine(RepoAudio, "..", "games");
            foreach (var g in Directory.GetDirectories(games))
                foreach (var f in Directory.GetFiles(g, "*.ogg"))
                {
                    string bank = "games/" + Path.GetFileName(g), name = Path.GetFileNameWithoutExtension(f);
                    if (Resources.Load<AudioClip>("Audio/" + bank + "/" + name) == null)
                        bad.Add(bank + "/" + name);
                }
            Debug.Log(GdFormat.F("PCLAB audio_banks events %d clips %d missing [%s]", (long)events, (long)clips, string.Join(", ", bad)));
            Assert.Greater(events, 300);
            Assert.IsEmpty(bad);
        }

        /// <summary>Music: every track of audio/music.txt loads, and the yard / a game / the results get their sets.</summary>
        [Test]
        public void MusicSets()
        {
            var tracks = AudioSystem.MusicTracks();
            Assert.Greater(tracks.Count, 10);
            var bad = new List<string>();
            foreach (var t in tracks)
                if (Resources.Load<AudioClip>("Audio/music/" + Path.GetFileNameWithoutExtension(t.File)) == null)
                    bad.Add(t.File);
            Assert.IsEmpty(bad, "music.txt tracks that don't load");
            Assert.Greater(MusicPlan.Tracks("lobby", tracks).Count, 0);
            Assert.Greater(MusicPlan.Tracks("results", tracks).Count, 0);
            Assert.AreEqual("tug", MusicPlan.SetFor("tug", null, tracks, null, false, "Teams"));
        }

        /// <summary>audio.gd: GAPS (no event twice inside its gap), CAPS / GROUP_CAP, the voices' steady pitch, impacts.</summary>
        [Test]
        public void Rules()
        {
            var last = new Dictionary<string, double>();
            Assert.IsTrue(SfxRules.OkRate(last, "fire", 1.0, SfxRules.GapOf("fire", 0.03)));
            Assert.IsFalse(SfxRules.OkRate(last, "fire", 1.2, SfxRules.GapOf("fire", 0.03)), "fire's 0.35 s gap");
            Assert.IsTrue(SfxRules.OkRate(last, "fire", 1.4, SfxRules.GapOf("fire", 0.03)));
            Assert.IsTrue(SfxRules.VoiceOk("dl_groan", new[] { "dl_groan", "dl_groan" }));
            Assert.IsFalse(SfxRules.VoiceOk("dl_groan", new[] { "dl_groan", "dl_groan", "dl_groan" }), "cap 3");
            Assert.IsFalse(SfxRules.VoiceOk("pnt_hit", new[] { "pnt_marker", "pnt_marker", "pnt_slugger", "pnt_slugger", "pnt_splatter", "pnt_splatter", "pnt_reload", "pnt_reload_done" }), "pnt_ group cap 8");
            Assert.IsTrue(SfxRules.VoiceOk("boom", new[] { "boom", "boom", "boom", "boom" }));
            Assert.IsFalse(SfxRules.VoiceOk("boom", new[] { "boom", "boom", "boom", "boom", "boom" }), "VOICES 5");
            Assert.AreEqual(0.015, SfxRules.Wobble("st_vo_henshin"));
            Assert.AreEqual(0.08, SfxRules.Wobble("boom"));
            Assert.IsNull(SfxRules.Impact(2.9, 10));
            Assert.AreEqual("impact_heavy", SfxRules.Impact(6.0, 30)!.Value.Ev);
            Assert.AreEqual("impact_light", SfxRules.Impact(6.0, 3)!.Value.Ev);
        }

        /// <summary>The buses (Master / SFX / UI / Music, audio.gd volumes) round-trip and multiply; 0 mutes.</summary>
        [Test]
        public void Volumes_()
        {
            var keep = new Dictionary<string, double>();
            foreach (var b in Volumes.Buses) keep[b] = Volumes.Get(b);
            try
            {
                Volumes.Set("Master", 0.5);
                Volumes.Set("SFX", 0.4);
                Assert.AreEqual(0.4, Volumes.Get("SFX"), 1e-6);
                Assert.AreEqual(0.2, Volumes.Gain("SFX"), 1e-6);
                Volumes.Set("Music", 0.0);
                Assert.AreEqual(0.0, Volumes.Gain("Music"));
                Volumes.Set("UI", 3.0);
                Assert.AreEqual(1.0, Volumes.Get("UI"), 1e-6, "clamped");
            }
            finally
            {
                foreach (var kv in keep) Volumes.Set(kv.Key, kv.Value);
            }
        }

        /// <summary>A batch / lab run counts every sound asked for (the labs' tally) and plays none (audio.gd mutes tools' runs).</summary>
        [Test]
        public void BatchCountsButNeverPlays()
        {
            Assert.IsTrue(AudioSystem.Silent, "a batch run is silent");
            var go = new GameObject("audio_test");
            try
            {
                var a = AudioSystem.Ensure(go.transform);
                int n0 = AudioSystem.Tally.TryGetValue("boom", out var n) ? n : 0;
                AudioSystem.At("boom", Vec3.Zero, 1.5);
                AudioSystem.Ui("click");
                Assert.AreEqual(n0 + 1, AudioSystem.Tally["boom"]);
                foreach (var s in a.GetComponentsInChildren<AudioSource>())
                    Assert.IsFalse(s.isPlaying, GdFormat.F("nothing plays in a batch run: %s clip %s pom %s", s.name, s.clip != null ? s.clip.name : "none", s.playOnAwake ? "y" : "n"));
                Assert.IsNull(AudioSystem.LoopPlayer(go, "fil_lava_loop"), "no loops either");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>Something hears: Unity mixes silence without an AudioListener and CameraRig's camera has none, so the
        /// player carries exactly one and it sits where Camera.main is (moved, it follows next frame).</summary>
        [UnityTest]
        public IEnumerator OneEarAtTheCamera()
        {
            var go = new GameObject("audio_ear_test");
            var camGo = new GameObject("ear_test_cam") { tag = "MainCamera" };
            try
            {
                camGo.AddComponent<Camera>();
                camGo.transform.SetPositionAndRotation(new Vector3(3f, 2f, -7f), Quaternion.Euler(10f, 40f, 0f));
                var a = AudioSystem.Ensure(go.transform);
                yield return null;
                var ears = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
                Assert.AreEqual(1, ears.Length, "one listener in the scene");
                Assert.AreSame(a.Ear, ears[0].transform);
                Assert.Less(Vector3.Distance(a.Ear.position, camGo.transform.position), 1e-4f, "at the camera");
                Assert.Less(Quaternion.Angle(a.Ear.rotation, camGo.transform.rotation), 0.01f, "facing its way");
                camGo.transform.position = new Vector3(-5f, 1f, 4f);
                yield return null;
                Assert.Less(Vector3.Distance(a.Ear.position, camGo.transform.position), 1e-4f, "follows it");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static double Rms(float[] x, int from = 0, int n = -1)
        {
            if (n < 0) n = x.Length - from;
            double sum = 0;
            for (int i = from; i < from + n; i++)
                sum += x[i] * (double)x[i];
            return Math.Sqrt(sum / Math.Max(1, n));
        }

        /// <summary>Her line on the wire (2026-12-20 owner: "staticky, like an old radio"): 16-bit PCM at the TTS's 24 kHz in
        /// <see cref="SmuckoDome.App.Lobby.LilithAudioMsg"/> chunks, written and read back, bit-exact; the clip plays at that rate.</summary>
        [Test]
        public void HerLineCrossesTheWireBitExact()
        {
            int rate = 24000, n = 30000;
            var pcm = new byte[n * 2];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                short v = (short)(Math.Sin(2 * Math.PI * 9500 * i / rate) * 6000 + rng.Next(-2000, 2000));
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            var (r, frames) = LineAudio.EncodePcm(Wav.Write(pcm, rate));
            Assert.AreEqual(rate, r);
            int fb = LineAudio.PcmFrameBytes(r), per = Math.Max(1, SmuckoDome.App.Lobby.BarTalk.ChunkBytes / fb);
            var got = new byte[frames.Count][];
            for (int i = 0; i < frames.Count; i += per)
            {
                int k = Math.Min(per, frames.Count - i);
                var data = new byte[k * fb];
                for (int j = 0; j < k; j++)
                    Buffer.BlockCopy(frames[i + j], 0, data, j * fb, fb);
                var w = new SmuckoDome.Core.Net.NetWriter();
                new SmuckoDome.App.Lobby.LilithAudioMsg { Seq = 1, First = i, N = k, Rate = r, Data = data }.Write(w);
                var m = new SmuckoDome.App.Lobby.LilithAudioMsg();
                m.Read(new SmuckoDome.Core.Net.NetReader(w.ToSegment()));
                Assert.AreEqual(rate, m.Rate);
                Assert.AreEqual(k, m.N);
                for (int j = 0; j < m.N; j++)
                {
                    got[m.First + j] = new byte[fb];
                    Buffer.BlockCopy(m.Data, j * fb, got[m.First + j], 0, fb);
                }
            }
            var back = new byte[n * 2];
            for (int f = 0; f < got.Length; f++)
                Buffer.BlockCopy(got[f], 0, back, f * fb, Math.Min(fb, back.Length - f * fb));
            CollectionAssert.AreEqual(pcm, back, "bit-exact at 24 kHz");
            var s = LineAudio.DecodePcm(got, rate);
            var clip = AudioClip.Create("lilith_wire_test", s.Length, 1, rate, false);
            Assert.AreEqual(rate, clip.frequency);
            Assert.AreEqual((double)s.Length / rate, clip.length, 1e-3, "the clip lasts what the cues expect");
            UnityEngine.Object.Destroy(clip);
        }

        /// <summary>Her voice over the casino's bed, measured (2026-12-20: in the first video she sat 11-15 dB under it): a
        /// quiet line (her rendered voices come in near -30 dBFS) through the game's own path (LineAudio frames, BarTalk's
        /// level), played at a player 2 m from her (Lilith.HearGain, the default SFX bus), against the casino's song ("Arroz
        /// Con Pollo", the casino set, at the default Music bus) ducked as it is while she talks close by: at least 10 dB
        /// over it (and still over it without the duck); at a gaming table (12 m) she's silent.</summary>
        [Test]
        public void HerVoiceClearsTheBed()
        {
            var tracks = SmuckoDome.Core.Audio.MusicPlan.Tracks("casino", AudioSystem.MusicTracks());
            Assert.IsTrue(tracks.Exists(t => t.EndsWith("Arroz_Con_Pollo.ogg", StringComparison.Ordinal)), "the casino plays Arroz Con Pollo: " + string.Join(",", tracks));
            var song = Resources.Load<AudioClip>("Audio/music/" + System.IO.Path.GetFileNameWithoutExtension("Arroz_Con_Pollo.ogg"));
            Assert.IsNotNull(song);
            song.LoadAudioData();
            var mus = new float[song.samples * song.channels];
            Assert.IsTrue(song.GetData(mus, 0), "the song decodes");
            double bed = Rms(mus);
            // a speech-like line: 200 Hz voiced bursts with pauses, peak ~0.06 (about -30 dBFS RMS), 24 kHz (the TTS rate)
            int rate = 24000, n = rate * 2;
            var pcm16 = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)rate;
                double env = Math.Max(0, Math.Sin(2 * Math.PI * 2.2 * t));
                short v = (short)(Math.Sin(2 * Math.PI * 200 * t) * env * 0.06 * 32767);
                pcm16[i * 2] = (byte)(v & 0xff);
                pcm16[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            var (lineRate, frames) = LineAudio.EncodePcm(Wav.Write(pcm16, rate));
            var line = LineAudio.DecodePcm(frames, lineRate);
            double raw = Rms(line);
            SmuckoDome.App.Lobby.BarTalk.Normalize(line);
            double voice = Rms(line) * Volumes.Gain("SFX") * SmuckoDome.Game.Entities.Lilith.HearGain(2f);
            double music = bed * Volumes.Gain("Music");
            double ducked = music * SmuckoDome.Game.Entities.Lilith.DuckLevel;
            double over = SfxRules.Db(voice) - SfxRules.Db(ducked), overDry = SfxRules.Db(voice) - SfxRules.Db(music);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "voice vs bed at 2 m: line {0:0.0} dBFS raw, {1:0.0} dB played; song {2:0.0} dBFS, {3:0.0} dB played, {4:0.0} dB ducked: +{5:0.0} dB (+{6:0.0} dB without the duck)",
                SfxRules.Db(raw), SfxRules.Db(voice), SfxRules.Db(bed), SfxRules.Db(music), SfxRules.Db(ducked), over, overDry));
            Assert.GreaterOrEqual(over, 10.0, "her voice at 2 m over the ducked bed");
            Assert.Greater(overDry, 0.0, "over the bed even without the duck");
            Assert.AreEqual(1f, SmuckoDome.Game.Entities.Lilith.HearGain(2.6f), 1e-4f, "full at the counter and its stools");
            Assert.AreEqual(0f, SmuckoDome.Game.Entities.Lilith.HearGain(12f), 1e-4f, "silent at the gaming tables");
            Assert.Less(SmuckoDome.Game.Entities.Lilith.HearZero, (float)SmuckoDome.Core.Bartender.TalkRouter.HearRange, "gone well before the send radius");
        }
    }
}
