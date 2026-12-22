using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What reaches me of LILITH'S voice (2026-12-22), after she has set it by how near I am (Lilith.VoiceMix): the lounge's walls, as for
    /// every other sound (<see cref="AudioSystem.Through"/>: quiet and dull from the casino floor, untouched inside), and the fade when she
    /// breaks off a line. The duck she asks for goes by what's left of her.
    /// </summary>
    [DefaultExecutionOrder(960)]   // (Lilith is 950)
    public sealed class LilithVoiceMix : MonoBehaviour
    {
        Lilith _her = null!;
        AudioSource? _src;
        AudioLowPassFilter? _low;
        /// <summary>1 as she speaks, 0 silent.</summary>
        public float Fade = 1f;
        /// <summary>(tests) how much of her came through the walls last.</summary>
        public float Walls = 1f;
        public AudioSource? Source => _src;
        /// <summary>The volume of the remark she's making on somebody's game, which is meant for them wherever they stand at the table
        /// (0: bar talk, for those at the bar: Lilith.HearGain).</summary>
        public float Remark;
        /// <summary>(tests) her loudness by distance, last.</summary>
        public float Gain;

        /// <summary>How loud a remark is d metres from her: full at the bar, a little less across the room (the far corner of the pool
        /// table is about 9 m away).</summary>
        public static float Carry(float d) => Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(Lilith.HearFull, 10f, d));

        public static LilithVoiceMix On(Lilith her)
        {
            var m = her.GetComponent<LilithVoiceMix>();
            if (m == null)
            {
                m = her.gameObject.AddComponent<LilithVoiceMix>();
                m._her = her;
            }
            return m;
        }

        void LateUpdate() => Apply();

        /// <summary>Now (once a frame, and right as a line starts).</summary>
        public void Apply()
        {
            if (_src == null)
                foreach (var s in _her.GetComponentsInChildren<AudioSource>(true))
                    if (s.name == "lilith_voice")
                        _src = s;
            Walls = AudioSystem.Through(_her.MouthPos.ToGd());
            if (_src == null || !_src.isPlaying)
                return;
            float k = Walls * Fade, near = _her.VoiceGain;
            Gain = near;
            if (Remark > 0f)
            {
                var ears = SmuckoDome.Game.Camera.CameraRig.Ears ?? (UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.position : _her.MouthPos);
                // (from outside the lounge she's no louder than ever)
                Gain = Mathf.Lerp(near, Mathf.Max(near, Carry(Vector3.Distance(ears, _her.MouthPos))), Mathf.InverseLerp(CasinoRoom.FloorThrough, 1f, Walls));
                _src.volume = Remark * Gain;
            }
            if (k < 0.999f || Remark > 0f)
            {
                _src.volume *= k;
                if (Gain > 0.05f)
                    AudioSystem.DuckFor(Mathf.Lerp(1f, Lilith.DuckLevel, Gain * k), 0.35f);
            }
            bool dull = Walls < 0.98f;
            if (dull && _low == null)
                _low = _src.gameObject.AddComponent<AudioLowPassFilter>();
            if (_low != null)
            {
                _low.enabled = dull;
                _low.cutoffFrequency = AudioSystem.Dull(Walls);
            }
        }

        /// <summary>Broken off: not a sound more of this line.</summary>
        public void Stop()
        {
            if (_src != null)
                _src.Stop();
            Fade = 1f;
        }
    }
}
