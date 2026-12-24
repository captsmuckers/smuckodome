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
        Renderer? _glow, _soot;
        float _i, _t, _lit, _burnt = -1f;
        static Material? _alpha, _add, _flameMat;
        static Texture2D? _soft, _flame;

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

        /// <summary>A white radial gradient sprite (Godot GradientTexture2D FILL_RADIAL, centre to the edge's middle):
        /// alpha by the distance from the centre, 0..1 at the edge, linear between the stops.</summary>
        static Texture2D Radial(string name, (float At, float A)[] stops)
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = stops[stops.Length - 1].A;
                    for (int i = 1; i < stops.Length; i++)
                        if (r <= stops[i].At)
                        {
                            a = Mathf.Lerp(stops[i - 1].A, stops[i].A, (r - stops[i - 1].At) / (stops[i].At - stops[i - 1].At));
                            break;
                        }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>fx.gd soft_tex: a round sprite that fades to its edge (1, 0.55 at 0.45, 0).</summary>
        static Texture2D Soft() => _soft != null ? _soft : _soft = Radial("fire_soft", new[] { (0f, 1f), (0.45f, 0.55f), (1f, 0f) });

        /// <summary>fx.gd flame_tex: a cartoon flame tongue, solid in the middle with a quick soft edge.</summary>
        static Texture2D Flame() => _flame != null ? _flame : _flame = Radial("fire_flame", new[] { (0f, 1f), (0.55f, 0.95f), (0.8f, 0.45f), (1f, 0f) });

        /// <summary>fx.gd sprite_mat: "mix" flames and smoke on the flame sprite, "add" glows on the soft one.</summary>
        static Material Mat(bool add, bool flame = false)
        {
            var m = add ? _add : flame ? _flameMat : _alpha;
            if (m != null)
                return m;
            m = SmuckoDome.Game.World.Mats.VertexUnlit(Color.white, add ? "fire_add" : flame ? "fire_flame" : "fire");
            m.mainTexture = flame ? Flame() : Soft();
            if (add && m.HasProperty("_DstBlend"))
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);   // (additive: the halo and the embers)
            return add ? (_add = m) : flame ? (_flameMat = m) : (_alpha = m);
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
            (float T, Color C)[] cols, Vector3 box, bool add, Vector3 at, AnimationCurve? size = null, float damp = 0f,
            bool flame = false, Vector2? quad = null)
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
            if (quad is Vector2 qd)
            {
                // fx.gd emitter "quad": the sprite's own shape (a flame tongue is taller than wide)
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(s0 * qd.x, s1 * qd.x);
                main.startSizeY = new ParticleSystem.MinMaxCurve(s0 * qd.y, s1 * qd.y);
                main.startSizeZ = new ParticleSystem.MinMaxCurve(s0, s1);
            }
            else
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
            r.sharedMaterial = Mat(add, flame);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void Build()
        {
            if (Kind == "wick")
            {
                _flames = Emitter("flames", 10, 0.4f, 0.4f, 0.9f, 10f, 1.5f, 0.1f, 0.16f, FlameCols, Vector3.zero, false, Vector3.zero,
                    AnimationCurve.Linear(0f, 1f, 1f, 0.1f), 0f, true, new Vector2(0.7f, 1.1f));
                _flames.Play();
                return;
            }
            bool big = Kind == "window";
            _flames = Emitter("flames", big ? 34 : 24, 0.9f, 1.0f, 2.2f, 12f, 2.0f, 0.4f, 0.7f, FlameCols,
                big ? new Vector3(0.7f, 0.35f, 0.1f) : new Vector3(0.9f, 0.05f, 0.9f), false, big ? new Vector3(0, -0.1f, -0.1f) : Vector3.zero,
                new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 0.15f)), 0.5f, true, new Vector2(0.7f, 1.2f));
            if (SmuckoDome.Game.Feel.Flashing.Reduced)   // (as it was when this fire began)
                _halo = Emitter("halo", 9, 3.0f, 0.05f, 0.12f, 20f, 0f, 2.2f, 2.8f,   // (long and overlapping: a steady haze)
                    new[] { (0f, new Color(1, 0.5f, 0.1f, 0)), (0.4f, new Color(1, 0.5f, 0.15f, 0.09f)), (0.6f, new Color(1, 0.5f, 0.15f, 0.09f)), (1f, new Color(1, 0.4f, 0.1f, 0)) },
                    Vector3.zero, true, new Vector3(0, 0.4f, -0.2f));
            else
                _halo = Emitter("halo", 4, 0.7f, 0.2f, 0.5f, 20f, 0f, 2.2f, 2.8f,
                    new[] { (0f, new Color(1, 0.5f, 0.1f, 0)), (0.3f, new Color(1, 0.5f, 0.15f, 0.22f)), (1f, new Color(1, 0.4f, 0.1f, 0)) },
                    Vector3.zero, true, new Vector3(0, 0.4f, -0.2f));
            _smoke = Emitter("smoke", big ? 26 : 12, 4.0f, 1.4f, 2.2f, 14f, 0.4f, 1.0f, 1.5f,
                new[] { (0f, new Color(0.08f, 0.07f, 0.07f, 0)), (0.08f, new Color(0.1f, 0.09f, 0.09f, 0.85f)), (0.5f, new Color(0.2f, 0.19f, 0.19f, 0.6f)), (1f, new Color(0.38f, 0.38f, 0.38f, 0)) },
                new Vector3(0.6f, 0.2f, 0.2f), false, new Vector3(0, big ? 1.1f : 0.6f, -0.1f), AnimationCurve.Linear(0f, 0.6f, 1f, 3.8f), 0.3f, true);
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
                // the soot the fire leaves on the wall above the window (fx.gd:274-286): a soft dark smudge
                var sq = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
                Object.DestroyImmediate(sq.GetComponent<Collider>());
                sq.name = "soot";
                sq.transform.SetParent(transform, false);
                sq.transform.localPosition = new Vector3(0, 0.7f, 0.24f);
                sq.transform.localScale = new Vector3(3.0f, 2.4f, 1f);
                _soot = sq.GetComponent<Renderer>();
                var sm = SmuckoDome.Game.World.Mats.Unlit(new Color(0.05f, 0.04f, 0.04f, 0.5f), "fire_soot");
                sm.mainTexture = Soft();
                _soot.sharedMaterial = sm;
                _soot.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        /// <summary>fx.gd drive: intensity 0..1 (0 = out), burnt 0..1 (the soot left on the wall).</summary>
        public void Drive(float intensity, float burnt = 0f)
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
            if (_glow != null)
            {
                _glow.enabled = on;
                var c = _glow.sharedMaterial.color;
                if (Mathf.Abs(c.a - intensity * 0.9f) > 0.02f)
                    _glow.material.color = new Color(c.r, c.g, c.b, intensity * 0.9f);
            }
            if (_soot != null && Mathf.Abs(burnt - _burnt) > 0.01f)
            {
                _burnt = burnt;
                float a = Mathf.Clamp01(burnt) * 0.85f;
                _soot.enabled = a > 0.01f;
                var sc = _soot.sharedMaterial.color;
                _soot.sharedMaterial.color = new Color(sc.r, sc.g, sc.b, a);
            }
        }

        void Update()
        {
            if (_light == null)
                return;
            _t += Time.deltaTime;
            if (!SmuckoDome.Game.Feel.Flashing.Reduced)
            {
                _lit = _i;
                _light.enabled = _i > 0.02f;
                _light.intensity = _i * (1.2f + Mathf.Sin(_t * 17f) * 0.2f + Mathf.Sin(_t * 7.3f) * 0.3f) * 2f;
                return;
            }
            // (a steady glow that follows the fire slowly: no flicker)
            _lit = Mathf.MoveTowards(_lit, _i > 0.02f ? _i : 0f, Time.deltaTime / 0.8f);
            _light.enabled = _lit > 0f;
            _light.intensity = _lit * 2.2f;
        }
    }
}
