using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SmuckoDome.Core.Audio;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Audio;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The crowd's voice, made in code (Core <see cref="CrowdSound"/>): each stand has a murmur and a roar at its nearest point to
    /// the listener, so a long stand is as loud all along it and falls away as you leave. The roar comes up as karts go by, at the
    /// green and as each kart comes home (<see cref="CrowdMood"/>), under the engines. The loops are made once a run, off the main
    /// thread. Only where there's sound: never on a server.
    /// </summary>
    public sealed partial class SpeedwayView
    {
        sealed class StandVoice
        {
            public Rect2 At;
            public Transform T = null!;
            public AudioSource? Murmur, Roar;
            public readonly CrowdMood Mood = new CrowdMood();
        }

        static Task<(float[] Murmur, float[] Roar)>? _making;
        static AudioClip? _murmur, _roar;
        readonly List<StandVoice> _voices = new List<StandVoice>();
        readonly List<double> _near = new List<double>();
        int _home;
        /// <summary>How far off a stand can be heard at all (m).</summary>
        const float Reach = 60f;
        /// <summary>A stand is a wide thing, not a point: full loudness this near (m).</summary>
        const float Wide = 16f;

        void Voices()
        {
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            if (_murmur == null)
                _making ??= Task.Run(() => (CrowdSound.Murmur(), CrowdSound.Roar()));
            foreach (var (what, at) in SmuckoDome.Core.Kart.CourtTrack.ScenerySpots)
            {
                if (!what.EndsWith("stand", StringComparison.Ordinal))
                    continue;
                var g = new GameObject("crowd voice");
                g.transform.SetParent(Root, false);
                _voices.Add(new StandVoice { At = at, T = g.transform });
            }
        }

        static AudioClip Clip(string name, float[] pcm)
        {
            var c = AudioClip.Create(name, pcm.Length, 1, CrowdSound.Rate, false);
            c.SetData(pcm, 0);
            return c;
        }

        static double Off(Rect2 r, Vec2 p)
        {
            double dx = Math.Max(Math.Max(r.Position.X - p.X, p.X - r.End.X), 0f), dy = Math.Max(Math.Max(r.Position.Y - p.Y, p.Y - r.End.Y), 0f);
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Every drawn frame: each stand's mood, and its two loops where and as loud as they should be.</summary>
        void Cheer(double t, double dt)
        {
            if (_voices.Count == 0)
                return;
            if (_murmur == null || _roar == null)
            {
                if (_making == null || !_making.IsCompleted)
                    return;
                if (_making.IsFaulted)
                {
                    Debug.LogWarning("speedway crowd: " + _making.Exception?.GetBaseException().Message);
                    _voices.Clear();
                    return;
                }
                _murmur = Clip("crowd murmur", _making.Result.Murmur);
                _roar = Clip("crowd roar", _making.Result.Roar);
                _making = null;
            }
            int home = Math.Max(0, M.Home - _home);
            _home = M.Home;
            var ear = Root.InverseTransformPoint(AudioSystem.I != null ? AudioSystem.I.Ear.position : Vector3.zero);
            var at = V(ear.x, -ear.z);
            float gain = (float)Volumes.Gain("SFX");
            foreach (var v in _voices)
            {
                if (v.Murmur == null)
                {
                    v.Murmur = AudioSystem.LoopClip(v.T.gameObject, _murmur, Reach);
                    v.Roar = AudioSystem.LoopClip(v.T.gameObject, _roar, Reach);
                    if (v.Murmur == null || v.Roar == null)
                        return;
                    v.Murmur.minDistance = v.Roar.minDistance = Wide;
                }
                _near.Clear();
                foreach (var k in _karts)
                {
                    var p = Root.InverseTransformPoint(k);
                    _near.Add(Off(v.At, V(p.x, -p.z)));
                }
                // (the finish line is the grandstand's: the others only see karts go by)
                bool main = v.At.Size.Y > 100f;
                v.Mood.Step(dt, main || t > CrowdMood.StartT || t <= 0.0 ? t : CrowdMood.StartT, _near, main ? home : 0);
                v.T.localPosition = U(V(Math.Clamp(at.X, v.At.Position.X, v.At.End.X), Math.Clamp(at.Y, v.At.Position.Y, v.At.End.Y)), 4.0);
                // (faded to nothing at its reach: Unity's own rolloff never quite gets there)
                float far = Mathf.Clamp01((Reach - (float)Off(v.At, at)) / 25f);
                var (murmur, roar) = CrowdMood.Gains(v.Mood.Level);
                v.Murmur.volume = (float)murmur * gain * far;
                v.Roar!.volume = (float)roar * gain * far;
            }
        }
    }
}
