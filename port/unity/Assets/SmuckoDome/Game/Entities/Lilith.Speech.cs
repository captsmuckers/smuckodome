using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bartender;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Lilith talking (the casino's BarTalk sends each line to every client in the casino): her voice as positional audio
    /// from her mouth, her mouth on the line's Rhubarb cues through Core <see cref="MouthMap"/> (rhubarb_to_arkit.json:
    /// cross-faded ARKit shapes), the line's mood held on her face (overlay in, held, out) and as her idle set, and the
    /// line's action played (unless she's in the middle of a serve: the drink comes first).
    /// </summary>
    public sealed partial class Lilith
    {
        AudioSource? _voice;
        List<MouthCue> _cues = new List<MouthCue>();
        string _lineMood = "";
        float _lineStart = -100f, _lineDur;
        readonly Dictionary<string, int> _shapeIdx = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly HashSet<int> _spoke = new HashSet<int>();
        /// <summary>Lines said (labs).</summary>
        public int Lines;
        /// <summary>The last line's action as played ("" none) and whether its audio played.</summary>
        public string LastAction = "";
        public bool LastAudio;

        /// <summary>Her mouth: the voice source (made on first use), at her head bone.</summary>
        AudioSource Voice()
        {
            if (_voice != null)
                return _voice;
            var g = new GameObject("lilith_voice");
            g.transform.SetParent(_head != null ? _head : transform, false);
            g.transform.localPosition = _head != null ? Vector3.zero : new Vector3(0f, 1.6f, 0f);
            var s = g.AddComponent<AudioSource>();
            s.playOnAwake = false;
            // fully positional for direction (the AudioListener at the camera); her loudness by the player's own distance
            // (HearGain, set every frame in VoiceMix), so Unity's own rolloff is flat
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            s.minDistance = 1f;
            s.maxDistance = 60f;
            s.dopplerLevel = 0f;
            s.spread = 30f;
            s.priority = 16;
            _voice = s;
            return s;
        }

        /// <summary>How loud she is to a player d metres from her mouth (0..1): full at the counter and its stools (up to
        /// <see cref="HearFull"/>), fading out smoothly to nothing at <see cref="HearZero"/>: well inside the 14 m the
        /// server sends her audio to, and silent at the gaming tables.</summary>
        public const float HearFull = 3.0f, HearZero = 9.0f;
        public static float HearGain(float d) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HearFull, HearZero, d));
        /// <summary>The music and the world's sounds duck to this (about -10 dB) while she talks right by the player.</summary>
        public const float DuckLevel = 0.32f;

        float _lineVol;
        /// <summary>Labs: her voice's last gain by distance (0..1) and where the player heard from.</summary>
        public float VoiceGain;

        /// <summary>Every frame while she talks: her loudness by the local player's distance, and the duck on the casino's
        /// bed when they're close (this client only).</summary>
        void VoiceMix()
        {
            if (_voice == null || !_voice.isPlaying)
                return;
            var ears = SmuckoDome.Game.Camera.CameraRig.Ears ?? (UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.position : MouthPos);
            float g = HearGain(Vector3.Distance(ears, MouthPos));
            VoiceGain = g;
            _voice.volume = _lineVol * g;
            if (g > 0.05f)
                SmuckoDome.Game.Audio.AudioSystem.DuckFor(Mathf.Lerp(1f, DuckLevel, g), 0.35f);
        }

        /// <summary>Her mouth's world position (where the voice comes from).</summary>
        public Vector3 MouthPos => _head != null ? _head.position : transform.position + Vector3.up * 1.6f;

        /// <summary>The idle set for a line's mood.</summary>
        public static string IdleFor(string mood) => mood switch
        {
            "sultry" or "amused" or "smirk" or "happy" => "happy",
            "bored" or "eyeroll" => "bored",
            "annoyed" or "angry" => "annoyed",
            _ => "neutral",
        };

        /// <summary>The voice pipeline's action names (Core Brain / persona) as her actions or clips.</summary>
        public static string ActionFor(string action) => action switch
        {
            // (what she says isn't what she does with her hands unless she's really doing it: a drink is made by the serving
            // routine, so a line's pour / slide is a nod; no mimed wiping or leaning on nothing)
            "lean_in" => "kiss",
            "wipe_glass" => "look_away",
            "pour" => "nod",
            "slide_drink" => "sarcastic_nod",
            "refuse" => "shake",
            "ask_menu" => "shake",
            "cant_hear" => "shake",
            "none" or "" => "talk",
            _ => Actions.ContainsKey(action) ? action : "talk",
        };

        /// <summary>Says a line: clip (16 kHz mono, or null: no audio here), its mouth cues, mood and action, dur seconds
        /// long; volume 0..1 (0: silent, the mouth still moves).</summary>
        public void Speak(AudioClip? clip, List<MouthCue> cues, string mood, string action, float dur, float volume)
        {
            _cues = cues ?? new List<MouthCue>();
            _lineMood = mood ?? "";
            _lineStart = _t;
            _lineDur = Mathf.Max(0.5f, dur);
            Speaking = true;
            Lines++;
            LastAudio = false;
            var v = Voice();
            v.Stop();
            if (clip != null && volume > 0f)
            {
                v.clip = clip;
                _lineVol = volume;
                v.volume = 0f;
                v.Play();
                VoiceMix();
                LastAudio = true;
            }
            SetMood(IdleFor(_lineMood));
            LastAction = "";
            if (!Serving && _steps.Count == 0)
            {
                // (at work she keeps working and talks over it: face and mouth only)
                string a = ActionFor(action ?? "");
                if (Poised(a))
                    LastAction = a;   // (with herself: Lilith.Poise.cs)
                else if (Play(a) || (a != "talk" && Play("talk")))
                    LastAction = a;
            }
            _nextChore = Mathf.Max(_nextChore, _t + _lineDur + R(4f, 8f) + Stay);
        }

        /// <summary>Seconds into the line now (the audio's own clock while it plays).</summary>
        float LineT => _voice != null && _voice.isPlaying ? _voice.time : _t - _lineStart;

        int Shape(string name)
        {
            if (_face == null)
                return -1;
            if (!_shapeIdx.TryGetValue(name, out int i))
                _shapeIdx[name] = i = _face.sharedMesh.GetBlendShapeIndex(name);
            return i;
        }

        /// <summary>Her face for the line (every frame, before the blinks): the mouth and the mood; afterwards the shapes it
        /// touched go back to rest. Blink shapes from a mood (sultry's heavy lids) come back as a floor for the blinks.</summary>
        void SpeechFace(ref float blinkL, ref float blinkR)
        {
            if (_face == null)
                return;
            float lt = LineT;
            bool on = Speaking && (_t - _lineStart) < _lineDur + 0.5f;
            if (!on)
            {
                if (Speaking)
                {
                    Speaking = false;
                    foreach (int i in _spoke)
                        if (!IsSet(i))
                            _face.SetBlendShapeWeight(i, 0f);
                    _spoke.Clear();
                }
                return;
            }
            var w = MouthMap.Default.Face(_cues, lt, _lineMood, MouthMap.MoodK(_t - _lineStart, _lineDur));
            foreach (int i in _spoke)
                if (!IsSet(i))
                    _face.SetBlendShapeWeight(i, 0f);
            foreach (var kv in w)
            {
                int i = Shape(kv.Key);
                if (i < 0 || IsSet(i))
                    continue;
                if (kv.Key == "eyeBlinkLeft") { blinkL = (float)kv.Value; continue; }
                if (kv.Key == "eyeBlinkRight") { blinkR = (float)kv.Value; continue; }
                _face.SetBlendShapeWeight(i, (float)kv.Value * _blinkMax);
                _spoke.Add(i);
            }
        }

        /// <summary>A shape --lilith-face pins (test shots): speech leaves it alone.</summary>
        bool IsSet(int i)
        {
            foreach (var (j, _) in _faceSet)
                if (j == i)
                    return true;
            return false;
        }
    }
}
