using System;
using SmuckoDome.Core.Net;
using UnityEngine;

namespace SmuckoDome.Game.Voice
{
    /// <summary>
    /// voice.gd Out: one speaker's voice on this machine, flat (2D, -1.5 dB) or positional (3D at the speaker's head,
    /// faded by hand: VoiceRules.Gain, no Unity rolloff, no doppler). A streaming 16 kHz clip whose reader pulls from a
    /// VoicePlayout (the jitter queue). The effect buses of voice.gd (fx_bus) become filter components on this object:
    ///   helium  pitch 1.6;  panic  pitch 1.12 + chorus;  muffled  low-pass 600 Hz, -4 dB;  radio  high-pass 300 +
    ///   low-pass 3000 + distortion 0.35, -3 dB;  ghost  chorus + reverb, -4 dB;  zapped  pitch 0.92 + chorus (Godot's
    ///   phaser: Unity has none) + distortion 0.5, -2 dB;  tipsy  pitch 0.96 + chorus;  drunk  pitch 0.94 (wobbling) +
    ///   chorus + low-pass 3000;  wasted  pitch 0.92 (wobbling) + chorus + low-pass 2600 + a 90 ms echo, -1 dB.
    /// Pitch is AudioSource.pitch (it also speeds the voice up a little; the jitter queue absorbs it).
    /// An echo zone (ModeBase.EchoZone) adds a reverb while a positional speaker is inside one.
    /// </summary>
    public sealed class VoiceSpeaker : MonoBehaviour
    {
        public readonly VoicePlayout Playout = new VoicePlayout();
        public AudioSource Src = null!;
        public bool Positional;
        public string Fx = "";
        public double FxDb;
        public double BasePitch = 1.0;
        AudioReverbFilter? _echo;

        public static VoiceSpeaker Make(Transform parent, string name, bool positional)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sp = go.AddComponent<VoiceSpeaker>();
            sp.Positional = positional;
            var s = go.AddComponent<AudioSource>();
            sp.Src = s;
            s.playOnAwake = false;
            s.loop = true;
            s.dopplerLevel = 0f;
            s.spatialBlend = positional ? 1f : 0f;
            if (positional)
            {
                s.rolloffMode = AudioRolloffMode.Custom;   // (faded by hand: voice.gd _place)
                s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
                s.maxDistance = 10000f;
            }
            s.clip = AudioClip.Create(name, VoiceCodec.Rate, 1, VoiceCodec.Rate, true, sp.OnRead);
            s.Play();
            return sp;
        }

        /// <summary>The audio thread's pull (also callable by tests).</summary>
        public void OnRead(float[] data) => Playout.Read(data, data.Length);

        static void Off<T>(GameObject go) where T : Component
        {
            foreach (var c in go.GetComponents<T>())
                Destroy(c);
        }

        /// <summary>voice.gd _route: this speaker's effect ("" or effects off = dry).</summary>
        public void SetFx(string fx)
        {
            if (fx == Fx)
                return;
            Fx = fx;
            var go = gameObject;
            Off<AudioLowPassFilter>(go);
            Off<AudioHighPassFilter>(go);
            Off<AudioDistortionFilter>(go);
            Off<AudioChorusFilter>(go);
            Off<AudioEchoFilter>(go);
            foreach (var r in go.GetComponents<AudioReverbFilter>())
                if (r != _echo)
                    Destroy(r);
            FxDb = 0;
            BasePitch = 1.0;
            switch (fx)
            {
                case "helium":
                    BasePitch = 1.6;
                    break;
                case "panic":
                    BasePitch = 1.12;
                    Chorus(go, 0.85f, 0.4f, 4.0f, 2.5f);
                    break;
                case "muffled":
                    LowPass(go, 600f, 0.6f);
                    FxDb = -4;
                    break;
                case "radio":
                    go.AddComponent<AudioHighPassFilter>().cutoffFrequency = 300f;
                    LowPass(go, 3000f, 1f);
                    go.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;
                    FxDb = -3;
                    break;
                case "ghost":
                    Chorus(go, 0.8f, 0.5f, 1.2f, 4.0f);
                    var rv = go.AddComponent<AudioReverbFilter>();
                    rv.reverbPreset = AudioReverbPreset.Hallway;
                    rv.dryLevel = Db(0.65);
                    FxDb = -4;
                    break;
                case "zapped":
                    BasePitch = 0.92;
                    Chorus(go, 0.7f, 0.5f, 6.0f, 6.0f);
                    go.AddComponent<AudioDistortionFilter>().distortionLevel = 0.5f;
                    FxDb = -2;
                    break;
                case "tipsy":
                    BasePitch = 0.96;
                    Chorus(go, 0.9f, 0.25f, 0.8f, 2.0f);
                    break;
                case "drunk":
                    BasePitch = 0.94;
                    Chorus(go, 0.8f, 0.45f, 0.6f, 3.5f);
                    LowPass(go, 3000f, 1f);
                    break;
                case "wasted":
                    BasePitch = 0.92;
                    Chorus(go, 0.7f, 0.6f, 0.5f, 5.0f);
                    LowPass(go, 2600f, 1f);
                    var e = go.AddComponent<AudioEchoFilter>();
                    e.delay = 90f;
                    e.decayRatio = 0f;
                    e.dryMix = 1f;
                    e.wetMix = 0.316f;   // (-10 dB, one tap, no feedback)
                    FxDb = -1;
                    break;
            }
            Src.pitch = (float)BasePitch;
        }

        static float Db(double linear) => (float)(20.0 * Math.Log10(Math.Max(linear, 1e-4)) * 100.0);   // (reverb levels are mB)

        static void LowPass(GameObject go, float hz, float q)
        {
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = hz;
            lp.lowpassResonanceQ = Math.Max(1f, q);
        }

        static void Chorus(GameObject go, float dry, float wet, float rate, float depthMs)
        {
            var c = go.AddComponent<AudioChorusFilter>();
            c.dryMix = dry;
            c.wetMix1 = wet;
            c.wetMix2 = wet * 0.7f;
            c.wetMix3 = 0f;
            c.rate = rate;
            c.depth = Mathf.Clamp01(depthMs / 10f);
            c.delay = 20f;
        }

        /// <summary>A room echo (voice.gd echo_bus: room 0.55, predelay 40 ms, wet 0.6 x amount) while inside a zone.</summary>
        public void SetEcho(double amount)
        {
            if (amount <= 0)
            {
                if (_echo != null)
                    Destroy(_echo);
                _echo = null;
                return;
            }
            if (_echo == null)
            {
                _echo = gameObject.AddComponent<AudioReverbFilter>();
                _echo.reverbPreset = AudioReverbPreset.Room;
            }
            _echo.reverbLevel = Db(0.6 * amount);
        }

        /// <summary>The final volume: the distance gain (1 when flat) x the voice volume x the effect's level.</summary>
        public void SetVolume(double gain, double voiceVol)
        {
            double db = FxDb + (Positional ? 0.0 : -1.5);
            Src.volume = (float)Math.Clamp(gain * voiceVol * Math.Pow(10, db / 20.0), 0.0, 1.0);
        }
    }
}
