using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using static SmuckoDome.Modes.Sentai.Look.SentaiLook;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Sentai.Look
{
    /// <summary>A tiny tween for the fx (Godot create_tween): position / scale / alpha over a life, then gone. Update steps it
    /// with the frame time; tests call <see cref="Step"/>.</summary>
    public sealed class FxTween : MonoBehaviour
    {
        public Vec3 From, To;
        public Vector3 Scale0, Scale1;
        public float Life = 0.3f, Delay, AlphaDelay, T;
        public bool Move, Grow, Fade;
        /// <summary>The part keeps its own materials (several parts in one).</summary>
        public bool Keep;
        public float Alpha0 = 1f;
        Renderer? _r;
        Material? _own;
        SmuckoDome.Game.World.WorldText? _w;

        void Awake()
        {
            _w = GetComponentInChildren<SmuckoDome.Game.World.WorldText>();
            _r = _w != null ? null : GetComponentInChildren<Renderer>();
        }
        void Update() => Step(Time.deltaTime);

        /// <summary>look.gd's fx are unshaded and see-through (StandardMaterial3D SHADING_MODE_UNSHADED, TRANSPARENCY_ALPHA,
        /// back faces culled): the part's own unlit clear material in its colour, so a fade really fades and a boom the
        /// camera sits inside is invisible from within (a lit opaque one filled the screen for its whole life).</summary>
        void Glass()
        {
            if (_r == null || _own != null || Keep)
                return;
            var c = _r.sharedMaterial != null ? _r.sharedMaterial.color : Color.white;
            _own = SmuckoDome.Game.World.Mats.Unlit(new Color(c.r, c.g, c.b, Mathf.Min(c.a, 0.99f)), "sentai_fx");
            _own.color = c;
            _r.sharedMaterial = _own;
            _r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (_own != null)
                Destroy(_own);
        }

        public void Step(float dt)
        {
            Glass();
            T += dt;
            float u = Mathf.Clamp01((T - Delay) / Mathf.Max(Life, 1e-4f));
            float e = 1f - Mathf.Pow(1f - u, 3f);   // (ease out, cubic)
            if (Move)
                transform.position = Vec3.Lerp(From, To, e).ToUnity();
            if (Grow)
                transform.localScale = Vector3.Lerp(Scale0, Scale1, e);
            if (Fade && _w != null)
            {
                var wc = _w.Color;
                wc.a = Mathf.Lerp(Alpha0, 0f, Mathf.Clamp01((T - AlphaDelay) / Mathf.Max(Life - AlphaDelay, 1e-4f)));
                _w.Color = wc;
            }
            else if (Fade && _r != null)
            {
                float a = Mathf.Lerp(Alpha0, 0f, Mathf.Clamp01((T - AlphaDelay) / Mathf.Max(Life - AlphaDelay, 1e-4f)));
                var c = _own!.color;
                c.a = a;
                _own.color = c;
            }
            if (T >= Delay + Life)
                Destroy(gameObject);
        }
    }

    /// <summary>
    /// games/sentai/look.gd:500-667 (card P4-SEN-20, on S-FX): coloured explosions, straight beams, spark bursts, dust rings,
    /// the LAUNCHER streaks and floating words. Pure decoration: each returns the parts it made (tests count them; they free
    /// themselves). TODO-L2: Fx.spawn("poof") smoke puffs (the shared S-FX emitters), unshaded / alpha materials. The words
    /// are world text (WorldText).
    /// </summary>
    public static class SentaiFx
    {
        static FxTween Tw(Transform t, float life)
        {
            var tw = t.gameObject.AddComponent<FxTween>();
            tw.Life = life;
            return tw;
        }

        /// <summary>A beam that ends: it thins out over most of a second instead of going out like a lamp.</summary>
        public static void FadeBeam(Transform b)
        {
            var tw = Tw(b, 0.8f);
            tw.Keep = true;
            tw.Grow = true;
            tw.Scale0 = b.localScale;
            tw.Scale1 = new Vector3(0.02f, 0.02f, b.localScale.z);
        }

        /// <summary>look.gd:505-528 boom: no flash (the owner's safety rule), a fireball in the colour, smoke (three spheres growing and fading).</summary>
        public static List<Transform> Boom(Transform parent, Vec3 pos, Rgba c, double size = 1.0)
        {
            var o = new List<Transform>();
            var cols = new[] { new Rgba(c.R * 0.9f, c.G * 0.9f, c.B * 0.9f, 0.4f), new Rgba(c.R, c.G, c.B, 0.5f), new Rgba(c.R * 0.7f, c.G * 0.7f, c.B * 0.7f, 0.5f) };
            for (int k = 0; k < 3; k++)
            {
                var off = new Vec3((float)Math.Sin(k * 2.1) * 0.5f, k * 0.35f, (float)Math.Cos(k * 2.1) * 0.5f) * (float)size;
                var mi = Sph(parent, 0.5, Vec3.Zero, cols[k], name: "boom");
                mi.position = (pos + off).ToUnity();
                mi.localScale = Vector3.one * 0.3f * (float)size;
                float life = 1.1f + 0.3f * k;
                var tw = Tw(mi, life);
                tw.Grow = true;
                tw.Scale0 = mi.localScale;
                tw.Scale1 = Vector3.one * (float)((2.2 + k * 0.9) * size);
                tw.Fade = true;
                tw.Alpha0 = cols[k].A;
                tw.AlphaDelay = life * 0.3f;
                o.Add(mi);
            }
            return o;
        }

        /// <summary>look.gd:531-547 beam: a straight box from a to b that fades (visor beam, cannon, sneeze).</summary>
        public static Transform? Beam(Transform parent, Vec3 a, Vec3 b, Rgba c, double width = 0.5, double life = 1.0)
        {
            float len = Vec3.Distance(a, b);
            if (len < 0.1f)
                return null;
            var mi = Box(parent, new Vec3((float)width, (float)width, len), Vec3.Zero, c, name: "beam");
            mi.position = ((a + b) * 0.5f).ToUnity();
            mi.rotation = Quaternion.LookRotation((b - a).ToUnity(), Mathf.Abs(Vec3.Normalize(b - a).Y) < 0.95f ? Vector3.up : Vector3.right);
            var tw = Tw(mi, (float)life);
            tw.Fade = true;
            tw.Alpha0 = c.A * 0.55f;
            return mi;
        }

        /// <summary>look.gd:551-584 sparks: ten small streaks flying along dir (and around it); no star at the hit.</summary>
        public static List<Transform> Sparks(Transform parent, Vec3 pos, Vec3 dir, Rgba c, double size = 1.0)
        {
            var o = new List<Transform>();
            for (int k = 0; k < 10; k++)
            {
                var col = new Rgba(c.R, c.G, c.B, 0.7f);
                var mi = Box(parent, new Vec3(0.06f, 0.06f, 0.5f) * (float)size, Vec3.Zero, col, name: "spark");
                var v = Vec3.Normalize(dir * 0.8f + new Vec3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.2f, 1.2f), UnityEngine.Random.Range(-1f, 1f)));
                mi.position = pos.ToUnity();
                mi.rotation = Quaternion.LookRotation(v.ToUnity(), Mathf.Abs(v.Y) < 0.95f ? Vector3.up : Vector3.right);
                var tw = Tw(mi, 0.9f);
                tw.Alpha0 = 0.7f;
                tw.Move = true;
                tw.From = pos;
                tw.To = pos + v * UnityEngine.Random.Range(1.2f, 2.4f) * (float)size;
                tw.Fade = true;
                tw.AlphaDelay = 0.1f;
                o.Add(mi);
            }
            return o;
        }

        /// <summary>look.gd:588-608 dust_ring: a ring rolling out along the ground (a flat cylinder here).</summary>
        public static Transform DustRing(Transform parent, Vec3 pos, Rgba c, double size = 1.0)
        {
            var mi = Cyl(parent, 1.0, 1.0, 0.3, Vec3.Zero, new Rgba(c.R, c.G, c.B, 0.8f), name: "dust_ring");
            mi.position = new Vec3(pos.X, 0.4f, pos.Z).ToUnity();
            mi.localScale = new Vector3(2, 1.5f, 2) * (float)size;
            var tw = Tw(mi, 0.9f);
            tw.Grow = true;
            tw.Scale0 = mi.localScale;
            tw.Scale1 = new Vector3(12, 3, 12) * (float)size;
            tw.Fade = true;
            tw.Alpha0 = 0.8f;
            tw.AlphaDelay = 0.2f;
            return mi;
        }

        /// <summary>look.gd:612-627 launch_streak: three streaks of the hero's colour shooting up from the kaiju.</summary>
        public static List<Transform> LaunchStreak(Transform parent, Vec3 pos, Rgba c)
        {
            var o = new List<Transform>();
            for (int k = 0; k < 3; k++)
            {
                var mi = Box(parent, new Vec3(0.18f, 5.0f, 0.18f), Vec3.Zero, new Rgba(c.R, c.G, c.B, 0.5f), name: "streak");
                var at = pos + new Vec3((float)Math.Sin(k * 2.1) * 0.6f, 2.5f, (float)Math.Cos(k * 2.1) * 0.6f);
                mi.position = at.ToUnity();
                var tw = Tw(mi, 1.0f);
                tw.Alpha0 = 0.5f;
                tw.Move = true;
                tw.From = at;
                tw.To = at + new Vec3(0, 4.0f, 0);
                tw.Fade = true;
                o.Add(mi);
            }
            return o;
        }

        /// <summary>look.gd:648-665 pop_word: a word that floats up and fades ("COMBO!", "TRIP!").</summary>
        public static Transform PopWord(Transform parent, Vec3 pos, string text, Rgba c, double size = 1.0)
        {
            var g = new GameObject("word " + text);
            g.transform.SetParent(parent, false);
            g.transform.position = pos.ToUnity();
            if (Looks.Draws)
            {
                // look.gd:647-655: 72 px at 0.012 x size, outline 18, billboard, no depth test
                var l = SmuckoDome.Game.World.WorldText.Make(g.transform, text, Vector3.zero, 72, new Color(c.R, c.G, c.B, c.A), true, 0.012 * size, 18,
                    new Color(0.05f, 0.05f, 0.1f), "text");
                l.Overlay = true;
            }
            var tw = Tw(g.transform, 0.9f);
            tw.Fade = true;
            tw.AlphaDelay = 0.4f;
            tw.Move = true;
            tw.From = pos;
            tw.To = pos + new Vec3(0, 1.5f * (float)size, 0);
            return g.transform;
        }
    }
}
