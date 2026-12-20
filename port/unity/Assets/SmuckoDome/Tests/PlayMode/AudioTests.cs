using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.Core.Audio;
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
    }
}
