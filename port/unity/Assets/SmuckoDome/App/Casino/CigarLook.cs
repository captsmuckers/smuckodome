using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// One smoker's cigar as this screen draws it (cigars.gd _make_vis / _smoke / _animate): the stick in the corner of the mouth on
    /// the head bone, so it moves with every animation, its gold band, ash and ember, a thin curl of smoke off the tip and a puff
    /// from the mouth. <see cref="CigarsTable.Views"/> has the numbers. (2026-12-21: until now nothing drew it: a cigar was bought,
    /// lit and burnt for three and a half minutes without anyone seeing one.)
    /// </summary>
    public sealed class CigarLook : MonoBehaviour
    {
        /// <summary>The mouth's corner from the head bone, upright (+x the smoker's right... the anchor's frame: +Z the front): the pack
        /// avatar's, the plain character's.</summary>
        static readonly Vector3 MouthAvatar = new Vector3(0.02f, 0.008f, 0.106f), MouthPlain = new Vector3(0.02f, 0.09f, 0.165f);
        Transform _stick = null!, _ash = null!, _tip = null!;
        Material _ember = null!;
        ParticleSystem _trail = null!, _puff = null!;
        Light _light = null!;
        int _puffN;
        static Material? _smoke, _leaf, _band, _ashMat;
        static Mesh? _cyl;

        /// <summary>A cigar in this body's mouth (null: it has no head to hold it, or nothing draws).</summary>
        public static CigarLook? Make(PlayerBody p)
        {
            if (!Build.Draws || p.Rig == null || !(Wear.Mount(p.Rig, "head", "cigar_att") is WearAnchor a))
                return null;
            var g = new GameObject("Cigar");
            g.transform.SetParent(a.transform, false);
            g.transform.localPosition = p.Rig.Skin != null ? MouthAvatar : MouthPlain;
            g.transform.localRotation = Quaternion.Euler(5f, 20f, 0f);   // (out, a little down and to the side)
            var c = g.AddComponent<CigarLook>();
            c.Make();
            return c;
        }

        void Make()
        {
            _leaf ??= Mats.Lit(new Color(0.23f, 0.11f, 0.05f), "cigar leaf");
            _band ??= Mats.Lit(new Color(0.75f, 0.5f, 0.12f), "cigar band");
            _ashMat ??= Mats.Lit(new Color(0.5f, 0.49f, 0.47f), "cigar ash");
            _ember = Mats.Glowing(new Color(1f, 0.35f, 0.08f), new Color(1f, 0.3f, 0.06f) * 2f, "cigar ember");
            _stick = Tube("stick", _leaf, 0.0085f, 0.13f);
            Tube("band", _band, 0.0089f, 0.011f).localPosition = new Vector3(0, 0, 0.026f);
            _ash = Tube("ash", _ashMat, 0.0082f, 0.008f);
            _tip = Tube("ember", _ember, 0.0086f, 0.006f);
            _trail = Smoke("trail", false);
            _puff = Smoke("puff", true);
            var l = new GameObject("glow");
            l.transform.SetParent(_tip, false);
            _light = l.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.45f, 0.15f);
            _light.range = 0.5f;
            _light.shadows = LightShadows.None;
        }

        /// <summary>A cylinder along z (radius r, length len), its middle at the origin.</summary>
        Transform Tube(string n, Material m, float r, float len)
        {
            if (_cyl == null)
                _cyl = Cylinder();
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            g.transform.localScale = new Vector3(r, r, len);
            g.AddComponent<MeshFilter>().sharedMesh = _cyl;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>A unit cylinder along z (radius 1, length 1).</summary>
        public static Mesh Cylinder(int n = 12)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var nn = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int k = 0; k <= n; k++)
            {
                float a = Mathf.PI * 2f * k / n;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(d + Vector3.back * 0.5f); nn.Add(d);
                v.Add(d + Vector3.forward * 0.5f); nn.Add(d);
                if (k < n)
                    t.AddRange(new[] { k * 2, k * 2 + 2, k * 2 + 1, k * 2 + 1, k * 2 + 2, k * 2 + 3 });
            }
            foreach (float s in new[] { -1f, 1f })
            {
                int c = v.Count;
                v.Add(new Vector3(0, 0, s * 0.5f)); nn.Add(new Vector3(0, 0, s));
                for (int k = 0; k <= n; k++)
                {
                    float a = Mathf.PI * 2f * k / n;
                    v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), s * 0.5f)); nn.Add(new Vector3(0, 0, s));
                    if (k < n)
                        t.AddRange(s > 0f ? new[] { c, c + 1 + k, c + 2 + k } : new[] { c, c + 2 + k, c + 1 + k });
                }
            }
            var m = new Mesh { name = "tube" };
            m.SetVertices(v);
            m.SetNormals(nn);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Material SmokeMat()
        {
            if (_smoke != null)
                return _smoke;
            const int N = 32;   // (cigars.gd _puff_tex: a soft round blob)
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "smoke blob", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f).magnitude;
                    float k = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, k * k * (3f - 2f * k)));
                }
            tex.Apply();
            _smoke = Mats.VertexUnlit(Color.white, "cigar smoke");
            _smoke.mainTexture = tex;
            return _smoke;
        }

        /// <summary>cigars.gd _smoke: the thin trail, or the mouth's puff (a one-shot burst); light, gone in a couple of seconds.</summary>
        ParticleSystem Smoke(string n, bool burst)
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = !burst;
            main.duration = burst ? 0.35f : 2f;
            main.startLifetime = burst ? new ParticleSystem.MinMaxCurve(1.7f, 2.6f) : new ParticleSystem.MinMaxCurve(2.0f, 2.8f);
            main.startSpeed = burst ? new ParticleSystem.MinMaxCurve(0.3f, 0.75f) : new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startSize = burst ? new ParticleSystem.MinMaxCurve(0.06f, 0.1f) : 0.018f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = burst ? -0.012f : -0.016f;
            main.maxParticles = 140;
            var em = ps.emission;
            em.rateOverTime = burst ? 75f : 42f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = burst ? 13f : 4f;
            sh.radius = 0.003f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = burst ? 1.4f : 0.1f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, burst ? 3.4f : 4.5f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(new Color(0.62f, 0.57f, 0.55f), 0f), new GradientColorKey(new Color(0.42f, 0.37f, 0.37f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(burst ? 0.15f : 0.2f, 0.12f), new GradientAlphaKey(burst ? 0.08f : 0.08f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            if (!burst)
            {
                var ns = ps.noise;   // (the curl)
                ns.enabled = true;
                ns.strength = 0.035f;
                ns.frequency = 1.4f;
            }
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SmokeMat();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!burst)
                ps.Play();
            return ps;
        }

        /// <summary>cigars.gd _animate: burnt down to the view's length, the ember's glow, a puff when one is due; noSmoke: a machine's
        /// camera is mine (the smoke stays out of it).</summary>
        public void Show(CigarsTable.CigarView v, bool noSmoke)
        {
            float ln = (float)v.Length;
            _stick.localScale = new Vector3(0.0085f, 0.0085f, ln);
            _stick.localPosition = new Vector3(0, 0, ln * 0.5f);
            _ash.localPosition = new Vector3(0, 0, ln + 0.004f);
            _tip.localPosition = new Vector3(0, 0, ln + 0.0095f);
            _ember.SetColor("_EmissionColor", new Color(1f, 0.28f, 0.05f) * (float)v.Glow);
            _light.intensity = 0.05f + 0.06f * (float)v.Glow;
            float t = (float)v.T;
            _trail.transform.position = _tip.position + new Vector3(Mathf.Cos(t * 3.1f) * 0.004f, 0.006f, Mathf.Sin(t * 2.3f) * 0.004f);
            _trail.transform.rotation = Quaternion.LookRotation(Vector3.up);
            _trail.GetComponent<ParticleSystemRenderer>().enabled = !noSmoke;
            _puff.GetComponent<ParticleSystemRenderer>().enabled = !noSmoke;
            if (v.PuffN != _puffN)
            {
                _puffN = v.PuffN;
                _puff.transform.localPosition = new Vector3(-0.012f, 0f, 0.012f);   // (from the lips beside it)
                _puff.transform.rotation = Quaternion.LookRotation(transform.parent.forward + Vector3.up * 0.15f);
                _puff.Play();
            }
        }

        /// <summary>Out: the cigar and its anchor go.</summary>
        public void Drop()
        {
            if (transform.parent != null)
                Destroy(transform.parent.gameObject);
        }
    }
}
