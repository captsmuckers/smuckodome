using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>
    /// scripts/fx.gd:210-306 Fire, the looks of a fire a prop carries (client only): kind "window" (flames out of a window,
    /// a halo, smoke, embers, a flickering light, the pane's glow), "ground" (a burning puddle) or "wick" (the molotov's
    /// little flame). Unity ParticleSystems on the URP particle material with a soft round sprite; Drive(intensity) as
    /// fx.gd drive (0 = out). Godot space offsets are flipped on z.
    /// </summary>
    public sealed class FireFx : MonoBehaviour
    {
        public string Kind = "window";
        ParticleSystem _flames = null!;
        ParticleSystem? _smoke, _embers, _halo;
        Light? _light;
        Renderer? _glow;
        float _i, _t;
        static Material? _alpha, _add;
        static Texture2D? _soft;

        static readonly (float T, Color C)[] FlameCols =
        {
            (0f, new Color(1, 0.9f, 0.45f, 0)), (0.05f, new Color(1, 0.82f, 0.25f, 1)), (0.22f, new Color(1, 0.5f, 0.06f, 1)),
            (0.55f, new Color(0.95f, 0.25f, 0.03f, 0.95f)), (0.85f, new Color(0.55f, 0.08f, 0.02f, 0.6f)), (1f, new Color(0.2f, 0.04f, 0.02f, 0)),
        };

        public static FireFx Make(Transform parent, string kind, Vector3 at)
        {
            var go = new GameObject("fire_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var f = go.AddComponent<FireFx>();
            f.Kind = kind;
            f.Build();
            return f;
        }

        /// <summary>fx.gd soft_tex: a round sprite that fades to its edge.</summary>
        static Texture2D Soft()
        {
            if (_soft != null)
                return _soft;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "fire_soft" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return _soft = t;
        }

        static Material Mat(bool add)
        {
            var m = add ? _add : _alpha;
            if (m != null)
                return m;
            m = SmuckoDome.Game.World.Mats.VertexUnlit(Color.white, add ? "fire_add" : "fire");
            m.mainTexture = Soft();
            if (add && m.HasProperty("_DstBlend"))
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);   // (additive: the halo and the embers)
            return add ? (_add = m) : (_alpha = m);
        }

        static Gradient Grad((float T, Color C)[] keys)
        {
            var g = new Gradient();
            var cs = new GradientColorKey[keys.Length];
            var al = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                cs[i] = new GradientColorKey(keys[i].C, keys[i].T);
                al[i] = new GradientAlphaKey(keys[i].C.a, keys[i].T);
            }
            g.SetKeys(cs, al);
            return g;
        }

        /// <summary>fx.gd emitter: a looping system that rises (Godot's gravity up), boxed or from a sphere.</summary>
        ParticleSystem Emitter(string name, int amount, float life, float v0, float v1, float spread, float rise, float s0, float s1,
            (float T, Color C)[] cols, Vector3 box, bool add, Vector3 at, AnimationCurve? size = null, float damp = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // (the shape's +Z points up)
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(v0, v1);
            main.startSize = new ParticleSystem.MinMaxCurve(s0, s1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -rise / 9.81f;
            main.maxParticles = amount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = amount / life;
            var sh = ps.shape;
            sh.shapeType = box == Vector3.zero ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Box;
            sh.angle = spread;
            sh.radius = 0.15f;
            sh.scale = box == Vector3.zero ? Vector3.one : new Vector3(box.x, box.z, box.y);
            sh.randomDirectionAmount = Mathf.Clamp01(spread / 90f);
            if (box != Vector3.zero)
                sh.alignToDirection = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(cols);
            if (size != null)
            {
                var so = ps.sizeOverLifetime;
                so.enabled = true;
                so.size = new ParticleSystem.MinMaxCurve(1f, size);
            }
            if (damp > 0f)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.drag = damp;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(add);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void Build()
        {
            if (Kind == "wick")
            {
                _flames = Emitter("flames", 10, 0.4f, 0.4f, 0.9f, 10f, 1.5f, 0.1f, 0.16f, FlameCols, Vector3.zero, false, Vector3.zero,
                    AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
                _flames.Play();
                return;
            }
            bool big = Kind == "window";
            _flames = Emitter("flames", big ? 34 : 24, 0.9f, 1.0f, 2.2f, 12f, 2.0f, 0.4f, 0.7f, FlameCols,
                big ? new Vector3(0.7f, 0.35f, 0.1f) : new Vector3(0.9f, 0.05f, 0.9f), false, big ? new Vector3(0, -0.1f, -0.1f) : Vector3.zero,
                new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 0.15f)), 0.5f);
            _halo = Emitter("halo", 4, 0.7f, 0.2f, 0.5f, 20f, 0f, 2.2f, 2.8f,
                new[] { (0f, new Color(1, 0.5f, 0.1f, 0)), (0.3f, new Color(1, 0.5f, 0.15f, 0.22f)), (1f, new Color(1, 0.4f, 0.1f, 0)) },
                Vector3.zero, true, new Vector3(0, 0.4f, -0.2f));
            _smoke = Emitter("smoke", big ? 26 : 12, 4.0f, 1.4f, 2.2f, 14f, 0.4f, 1.0f, 1.5f,
                new[] { (0f, new Color(0.08f, 0.07f, 0.07f, 0)), (0.08f, new Color(0.1f, 0.09f, 0.09f, 0.85f)), (0.5f, new Color(0.2f, 0.19f, 0.19f, 0.6f)), (1f, new Color(0.38f, 0.38f, 0.38f, 0)) },
                new Vector3(0.6f, 0.2f, 0.2f), false, new Vector3(0, big ? 1.1f : 0.6f, -0.1f), AnimationCurve.Linear(0f, 0.6f, 1f, 3.8f), 0.3f);
            _embers = Emitter("embers", 10, 1.6f, 1.5f, 3.5f, 35f, 0.8f, 0.05f, 0.09f,
                new[] { (0f, new Color(1, 0.85f, 0.4f, 1)), (0.7f, new Color(1, 0.4f, 0.05f, 1)), (1f, new Color(1, 0.2f, 0, 0)) },
                new Vector3(0.7f, 0.3f, 0.2f), true, Vector3.zero, null, 0.5f);
            var lg = new GameObject("light");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0, 0.3f, -0.6f);
            _light = lg.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1.0f, 0.55f, 0.2f);
            _light.range = 6f;
            _light.shadows = LightShadows.None;
            if (big)
            {
                // the pane's glow (fx.gd:262-271), a see-through unshaded quad just inside the window
                var q = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "glow";
                q.transform.SetParent(transform, false);
                q.transform.localPosition = new Vector3(0, 0, 0.25f);
                q.transform.localScale = new Vector3(1.7f, 1.3f, 1f);
                _glow = q.GetComponent<Renderer>();
                _glow.sharedMaterial = SmuckoDome.Game.World.Mats.Unlit(new Color(1.0f, 0.55f, 0.15f, 0.5f), "fire_glow", true);
                _glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Drive(0f);
        }

        static void Emit(ParticleSystem? ps, bool on)
        {
            if (ps == null)
                return;
            if (on && !ps.isEmitting)
                ps.Play();
            else if (!on && ps.isEmitting)
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>fx.gd drive: intensity 0..1 (0 = out).</summary>
        public void Drive(float intensity)
        {
            _i = intensity;
            bool on = intensity > 0.02f;
            Emit(_flames, on);
            if (Kind == "wick")
                return;
            _flames.transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.35f, intensity);
            var em = _flames.emission;
            em.rateMultiplier = Mathf.Clamp01(0.35f + intensity * 0.65f);
            Emit(_smoke, on);
            Emit(_embers, on && intensity > 0.4f);
            Emit(_halo, on);
            if (_light != null)
                _light.enabled = on;
            if (_glow != null)
            {
                _glow.enabled = on;
                var c = _glow.sharedMaterial.color;
                if (Mathf.Abs(c.a - intensity * 0.9f) > 0.02f)
                    _glow.material.color = new Color(c.r, c.g, c.b, intensity * 0.9f);
            }
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_light != null && _light.enabled)
                _light.intensity = _i * (1.2f + Mathf.Sin(_t * 17f) * 0.2f + Mathf.Sin(_t * 7.3f) * 0.3f) * 2f;
        }
    }
}
