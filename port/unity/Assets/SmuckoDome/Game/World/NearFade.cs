using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// A cloud never fills the driver's picture (2026-12-22, the PC in a film: a kart blew up just ahead of a fast one, and driver and camera went through the growing
    /// explosion: a picture all yellow). On a pack effect: each of its particles gets smaller as this screen's camera comes near, down to nothing
    /// a few metres off, and none looks bigger than so much of the picture. By size, not by color: that works whatever the pack's shaders do.
    /// Only the picture, and only this screen's: from elsewhere everybody sees all of it.
    /// </summary>
    [DefaultExecutionOrder(20001)]   // (after the camera)
    public sealed class NearFade : MonoBehaviour
    {
        /// <summary>(tests) off: as it was.</summary>
        public static bool On = true;
        /// <summary>Nothing nearer to the camera than From, all of it from To on (m); half as wide at most as Size times how far off it is.</summary>
        public const float From = 3f, To = 6.5f, Size = 0.4f;
        static ParticleSystem.Particle[] _p = new ParticleSystem.Particle[256];
        ParticleSystem[] _all = System.Array.Empty<ParticleSystem>();

        /// <summary>How far something d m from the camera may reach round its middle (m).</summary>
        public static float Most(float d) => d * Size * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(From, To, d));

        /// <summary>The same for what a track's own steam, smoke and spray may reach; only near by: a great cloud across the valley stays as great as it is.</summary>
        public static float MostNear(float d) => d >= 25f ? float.MaxValue : 0.5f * Most(d) / Mathf.Max(1e-4f, 1f - Mathf.InverseLerp(10f, 25f, d));

        /// <summary>How much smaller (1 = not) something that reaches r is drawn, d m from the camera.</summary>
        public static float Of(float r, float d)
        {
            if (!On || r < 1e-4f || d >= 25f)
                return 1f;
            return Mathf.Min(1f, MostNear(d) / r);
        }

        void Awake() => _all = GetComponentsInChildren<ParticleSystem>(true);

        void LateUpdate()
        {
            if (On && UnityEngine.Camera.main is { } cam)
                Step(cam.transform.position);
        }

        /// <summary>One picture, seen from eye.</summary>
        public void Step(Vector3 eye)
        {
            if ((transform.position - eye).sqrMagnitude > 40f * 40f)
                return;
            foreach (var ps in _all)
            {
                if (ps == null || ps.particleCount == 0)
                    continue;
                if (ps.particleCount > _p.Length)
                    _p = new ParticleSystem.Particle[ps.particleCount * 2];
                int n = ps.GetParticles(_p);
                var main = ps.main;
                var space = main.simulationSpace == ParticleSystemSimulationSpace.Local ? ps.transform : main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : null;
                var s = ps.transform.lossyScale;
                float scale = Mathf.Max(s.x, s.y, s.z);
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    var at = space != null ? space.TransformPoint(_p[i].position) : _p[i].position;
                    float r = _p[i].GetCurrentSize(ps) * scale * 0.5f, most = Most(Vector3.Distance(at, eye));
                    if (r <= most || r < 1e-4f)
                        continue;
                    _p[i].startSize3D *= most / r;
                    any = true;
                }
                if (any)
                    ps.SetParticles(_p, n);
            }
        }
    }
}
