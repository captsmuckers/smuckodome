using System;
using System.Collections.Generic;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// P4-S-AIM-04, scripts/entities/hand_fx.gd: what your hands are about to do, on your own screen only. A see-through
    /// GHOST where a tap of grab sets the carried thing down (green = it fits; red = it won't, striped so it reads without
    /// colour; a tap then only bonks: <see cref="Flash"/>), its footprint flat on the ground; and while you wind up a
    /// throw a dotted ARC (18 dots on the flight curve, gravity 9.8) and a pulsing RING where it lands, yellow to orange
    /// with the charge. The ghost glides to each new spot (updates come ~20 times a second). Lives at the world root.
    /// The dots' and the ghost's places are kept (<see cref="Dots"/>, <see cref="GhostAt"/>) for labs, drawn or not.
    /// </summary>
    public sealed class HandFx : MonoBehaviour
    {
        public const int DotN = 18;
        public HandMsg? H;
        public PlayerBody? Owner;
        /// <summary>Godot space: each dot's spot, the landing ring, the ghost box's centre and size now.</summary>
        public readonly Vec3[] Dots = new Vec3[DotN];
        public Vec3 Ring, GhostAt, GhostSize;
        public bool GhostShown, ArcShown, GhostRed;
        double _t, _flash;
        Pose _ghostWant;
        Transform? _ghost, _foot, _ring;
        readonly Transform?[] _dots = new Transform?[DotN];
        Material? _green, _red, _ringMat, _dotMat;

        public static HandFx Make(PlayerBody owner)
        {
            var go = new GameObject("HandFx_" + owner.PeerId);
            if (owner.transform.parent != null)
                go.transform.SetParent(owner.transform.parent, false);   // (top level: the world, not the body)
            else
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);   // (the session's scene: goes with it)
            var fx = go.AddComponent<HandFx>();
            fx.Owner = owner;
            if (Build.Draws)
                fx.BuildLooks();
            return fx;
        }

        /// <summary>hand_fx.gd:24-70 _ready: the ghost, its footprint, the ring, the dots.</summary>
        void BuildLooks()
        {
            _green = Mat(new Color(0.35f, 1.0f, 0.45f, 0.35f));
            _red = Mat(new Color(1.0f, 0.3f, 0.25f, 0.5f));
            _red.mainTexture = Stripes();
            _ringMat = Mat(new Color(1.0f, 0.85f, 0.2f, 0.75f));
            _dotMat = Mat(new Color(1.0f, 0.95f, 0.6f, 0.85f));
            _ghost = Part(PrimitiveType.Cube, _green, "ghost");
            _foot = Part(PrimitiveType.Cube, _green, "foot");
            _ring = Part(PrimitiveType.Cylinder, _ringMat, "ring");
            for (int i = 0; i < DotN; i++)
            {
                _dots[i] = Part(PrimitiveType.Sphere, _dotMat, "dot" + i);
                _dots[i]!.localScale = Vector3.one * 0.12f;
            }
            Show(new HandMsg());
        }

        Transform Part(PrimitiveType t, Material m, string name)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>hand_fx.gd:89-95 _mat: see-through, unshaded, both sides.</summary>
        static Material Mat(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (m.HasProperty("_Cull"))
                m.SetInt("_Cull", (int)CullMode.Off);
            return m;
        }

        /// <summary>hand_fx.gd:73-82 _stripes: diagonal stripes, solid bands and see-through gaps (colour-blind friendly).</summary>
        static Texture2D Stripes()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, new Color(1, 1, 1, ((x + y) % 16) < 7 ? 1f : 0.25f));
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        /// <summary>hand_fx.gd:86-87 flash: a tap on red: the ghost pulses for a moment.</summary>
        public void Flash() => _flash = 0.25;

        /// <summary>hand_fx.gd:99-120 show_hand.</summary>
        public void Show(HandMsg h)
        {
            H = h;
            GhostShown = h.HasGhost;
            if (h.HasGhost)
            {
                GhostRed = !h.GhostOk;
                GhostSize = h.BoxSize;
                var centre = h.BoxPos + h.BoxSize * 0.5f;
                GhostAt = h.GhostPos + Vec3.Transform(centre, h.GhostRot);
                _ghostWant = new Pose(GhostAt.ToUnity(), h.GhostRot.ToUnity());
                if (_ghost != null && _foot != null)
                {
                    var mt = h.GhostOk ? _green! : _red!;
                    _ghost.GetComponent<Renderer>().sharedMaterial = mt;
                    _foot.GetComponent<Renderer>().sharedMaterial = mt;
                    _ghost.localScale = Sz(h.BoxSize);
                    var foot = h.GhostPos + Vec3.Transform(new Vec3(centre.X, h.BoxPos.Y + 0.015f, centre.Z), h.GhostRot);
                    _foot.SetPositionAndRotation(foot.ToUnity(), h.GhostRot.ToUnity());
                    _foot.localScale = new Vector3(h.BoxSize.X + 0.12f, 0.005f, h.BoxSize.Z + 0.12f);
                }
            }
            ArcShown = h.HasArc;
            if (_ghost != null)
            {
                _ghost.gameObject.SetActive(GhostShown);
                _foot!.gameObject.SetActive(GhostShown);
                _ring!.gameObject.SetActive(ArcShown);
                foreach (var d in _dots)
                    d!.gameObject.SetActive(false);
            }
            Step(0.0);
        }

        void Update()
        {
            if (Owner == null)
            {
                Destroy(gameObject);   // (the body went: its hand fx with it)
                return;
            }
            Step(Time.deltaTime);
        }

        /// <summary>hand_fx.gd:123-156 _process (labs step it by hand).</summary>
        public void Step(double dt)
        {
            _t += dt;
            var h = H;
            if (h == null)
                return;
            if (GhostShown && _ghost != null)
            {
                // slides to the new spot instead of jumping
                float a = (float)(1.0 - Math.Exp(-20.0 * dt));
                if ((_ghost.position - _ghostWant.position).magnitude > 2f || dt <= 0.0)
                    _ghost.SetPositionAndRotation(_ghostWant.position, _ghostWant.rotation);
                else
                    _ghost.SetPositionAndRotation(Vector3.Lerp(_ghost.position, _ghostWant.position, a), Quaternion.Slerp(_ghost.rotation, _ghostWant.rotation, a));
                SetAlpha(_green!, 0.28f + Mathf.Sin((float)_t * 6f) * 0.07f);
                SetAlpha(_red!, 0.5f + Mathf.Sin((float)_t * 6f) * 0.08f);
                if (_flash > 0.0)
                {
                    _flash = Math.Max(0.0, _flash - dt);
                    SetAlpha(_red!, 0.85f);
                    _ghost.localScale = Sz(h.BoxSize) * (float)(1.0 + _flash * 0.4);
                }
            }
            if (!h.HasArc)
                return;
            // flight time to the landing point (horizontal distance / horizontal speed; straight up: 1 s)
            var p0 = h.ArcP0;
            var v0 = h.ArcV0;
            double hv = new System.Numerics.Vector2(v0.X, v0.Z).Length();
            double tt = hv > 0.5 ? new System.Numerics.Vector2(h.ArcLand.X - p0.X, h.ArcLand.Z - p0.Z).Length() / hv : 1.0;
            tt = Math.Max(tt, 0.05);
            for (int i = 0; i < DotN; i++)
            {
                double s = (i + 1.0) / (DotN + 1.0) * tt;
                Dots[i] = p0 + v0 * (float)s + new Vec3(0, (float)(-4.9 * s * s), 0);
                if (_dots[i] != null)
                {
                    _dots[i]!.gameObject.SetActive(true);
                    _dots[i]!.position = Dots[i].ToUnity();
                }
            }
            Ring = h.ArcLand + new Vec3(0, 0.05f, 0);
            if (_ring != null)
            {
                _ring.position = Ring.ToUnity();
                float k = 0.8f + 0.2f * Mathf.Sin((float)_t * 8f);
                _ring.localScale = new Vector3(0.84f * k, 0.01f, 0.84f * k);   // (Godot's torus: outer radius 0.42)
                var c = new Color(1.0f, 0.85f - h.ArcC * 0.5f, 0.2f, 0.8f);
                _ringMat!.color = c;
                if (_ringMat.HasProperty("_BaseColor"))
                    _ringMat.SetColor("_BaseColor", c);
            }
        }

        static Vector3 Sz(Vec3 s) => new Vector3(s.X, s.Y, s.Z);   // (a size: no axis flip)

        static void SetAlpha(Material m, float a)
        {
            var c = m.color;
            c.a = a;
            m.color = c;
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", c);
        }
    }
}
