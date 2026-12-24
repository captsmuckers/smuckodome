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
}
