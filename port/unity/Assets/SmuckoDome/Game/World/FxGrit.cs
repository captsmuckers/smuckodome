using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// "poof" without smoke (2026-12-23): a handful of small chips that hop up, fall and shrink away within half a second. It says "here something
    /// changed" where the packs' grey cloud used to stand in front of it for a second. Nothing glows, nothing is see-through.
    /// </summary>
    public static class FxGrit
    {
        /// <summary>The row's name in <see cref="FxTable.Rows"/> (made here, no pack).</summary>
        public const string Name = "grit";
        public const float Life = 0.7f;
        static Mesh? _chip;
        static Material? _mat;

        public static GameObject Throw(Vector3 at, float size, Color? tint)
        {
            if (_chip == null)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _chip = c.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(c);
            }
            if (_mat == null)
                _mat = new Material(Mats.Lit(new Color(0.34f, 0.29f, 0.24f))) { name = "grit" };
            size = Mathf.Min(size, 2.5f);
            var g = new GameObject("fx grit");
            g.SetActive(false);
            g.transform.position = at;
            var ps = g.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = false;
            m.duration = 0.1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * Mathf.Sqrt(size), 2.8f * Mathf.Sqrt(size));
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f * Mathf.Sqrt(size), 0.06f * Mathf.Sqrt(size));
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.gravityModifier = 1f;
            m.maxParticles = 24;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(12f * size), 6, 22)) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Hemisphere;
            sh.radius = 0.18f * size;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 0f)));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = _chip;
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (tint is Color c2)
            {
                var b = new MaterialPropertyBlock();
                b.SetColor("_BaseColor", c2);
                r.SetPropertyBlock(b);
            }
            g.SetActive(true);
            ps.Play();
            Object.Destroy(g, Life);
            return g;
        }
    }
}
