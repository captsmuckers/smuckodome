using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// A lamp that can't blink, whatever asks for it (the owner's medical safety rule, 2026-12-23): it fades up, stays at least
    /// a while after the last call, and fades away. Calls that come and go quickly (a chase, a row of hits) make one steady
    /// light. Every light, glow, tint or mark that something in the game switches goes through one of these, or stays as it is.
    /// </summary>
    public struct CalmLamp
    {
        public const float Up = 0.6f, Stay = 1.4f, Down = 0.9f;
        /// <summary>How lit it is now, 0..1.</summary>
        public float V;
        float _stay;

        /// <summary>One frame: on = something asks for it now. Returns <see cref="V"/>, eased.</summary>
        public float Step(bool on, float dt)
        {
            _stay = on ? Stay : Mathf.Max(0f, _stay - dt);
            V = Mathf.MoveTowards(V, _stay > 0f ? 1f : 0f, dt / (_stay > 0f ? Up : Down));
            return Mathf.SmoothStep(0f, 1f, V);
        }
    }

    /// <summary>
    /// The same for a thing that has to go when it's told to (a name over somebody who hides, a bottle that has been thrown): it
    /// fades out at once, and doesn't come back sooner than a second and a half after that.
    /// </summary>
    public struct CalmShow
    {
        public const float Fade = 0.5f, Rest = 1.5f;
        /// <summary>How visible it is now, 0..1.</summary>
        public float V;
        float _rest;
        bool _up;

        public float Step(bool on, float dt)
        {
            _rest = Mathf.Max(0f, _rest - dt);
            if (_up && !on)
                _rest = Rest;
            _up = on && _rest <= 0f;
            V = Mathf.MoveTowards(V, _up ? 1f : 0f, dt / Fade);
            return V;
        }
    }

    /// <summary>
    /// How many effects of a kind may start within some seconds, however much happens at once (many zombies, a fight of ten, a
    /// row of explosions): single soft ones close together add up to a flicker. What's over the limit isn't drawn; its sound,
    /// number and damage are there as always.
    /// </summary>
    public sealed class CalmBudget
    {
        readonly int _most;
        readonly float _secs;
        readonly System.Collections.Generic.Queue<float> _at = new System.Collections.Generic.Queue<float>();

        public CalmBudget(int most, float secs = 2f)
        {
            _most = most;
            _secs = secs;
        }

        /// <summary>May one start now (seconds)? Counts it if so.</summary>
        public bool Take(float now)
        {
            while (_at.Count > 0 && (now - _at.Peek() >= _secs || now < _at.Peek()))
                _at.Dequeue();
            if (_at.Count >= _most)
                return false;
            _at.Enqueue(now);
            return true;
        }
    }
}
