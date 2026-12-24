using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using UnityEngine;
using static SmuckoDome.Modes.TowerWars.RatMesh;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>One rig standing in an alley: what stands, what turns to its target and kicks or slams when the rules say it fired.</summary>
    public sealed class RatRig
    {
        public GameObject Go = null!;
        public RigLook L = null!;
        public int Lane, Target = -1;
        public float Reach;
        public bool Air, Ground = true;
        Transform? _head;
        float _yaw, _want, _v, _act = 1f, _look, _keep;

        /// <summary>The rig of a kind on the ground at p (parent's space). busy 1: only a building site; 2: work on it.</summary>
        public static RatRig Put(Transform parent, Vector3 p, (int Crew, int Slot, int Lv) k, int busy, float size, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p;
            g.transform.localScale = Vector3.one * size;
            var r = new RatRig { Go = g };
            if (busy == 1)
            {
                RatMesh.Set(RatMesh.Put(g.transform, RatRigs.Site, Vector3.zero, "site"), Vector4.zero);
                return r;
            }
            r.L = RatRigs.Get(k.Crew, k.Slot, k.Lv);
            float beat = Mathf.Abs(p.x * 1.7f + p.z * 2.3f) % 6f;
            RatMesh.Set(RatMesh.Put(g.transform, r.L.Base, Vector3.zero, "base"), new Vector4(beat, 1f, 0f, 3.2f));
            if (r.L.Head != null)
            {
                var h = RatMesh.Put(g.transform, r.L.Head, r.L.Pivot, "head");
                RatMesh.Set(h, new Vector4(beat, 1f, 0f, 3.2f));
                r._head = h.transform;
                r._yaw = r._want = k.Slot == 4 && k.Crew == 0 ? 0f : 180f;
                r._head.localRotation = Quaternion.Euler(0, r._yaw, 0);
            }
            if (busy == 2)
                RatMesh.Set(RatMesh.Put(g.transform, RatRigs.Cones, Vector3.zero, "cones"), Vector4.zero);
            return r;
        }

        /// <summary>Reach and what it can hit, from its row of the rules.</summary>
        public void Read(GdDict<string, object?> s)
        {
            Reach = (float)TwSfx.Num(s.Get("rng", 0.0));
            Air = s.Get("air", false) is bool a && a;
        }

        public Vector3 Muzzle => _head != null ? _head.TransformPoint(L.Muzzle) : L != null ? Go.transform.TransformPoint(L.Pivot + L.Muzzle) : Go.transform.position + Vector3.up;

        /// <summary>It fired at that one.</summary>
        public void Fired(int id, Vector3 at)
        {
            Target = id;
            _keep = 1.3f;
            _act = 0f;
            Aim(at);
        }

        void Aim(Vector3 at)
        {
            var d = at - Go.transform.position;
            if (d.x * d.x + d.z * d.z > 0.01f)
                _want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        public void Frame(float dt, RatPests pests)
        {
            if (_head == null)
                return;
            _keep -= dt;
            _look -= dt;
            if (_look <= 0f)
            {
                _look = 0.15f;
                if (_keep <= 0f && Reach > 0f)
                    Target = pests.Nearest(Lane, Go.transform.position, Reach, Air, Ground);
            }
            if (Target >= 0 && pests.At(Target) is Vector3 at)
                Aim(at);
            if (_act >= 1f && Mathf.Abs(Mathf.DeltaAngle(_yaw, _want)) < 0.1f)
                return;
            _yaw = Mathf.SmoothDampAngle(_yaw, _want, ref _v, _keep > 1.1f ? 0.04f : 0.09f, 1400f, dt);
            _act = Mathf.Min(1f, _act + dt / (L.Slam != 0f ? 0.7f : 0.28f));
            // (out at once, back slowly)
            float k = _act < 0.18f ? _act / 0.18f : 1f - Mathf.SmoothStep(0f, 1f, (_act - 0.18f) / 0.82f);
            var turn = Quaternion.Euler(0, _yaw, 0);
            _head.localRotation = turn * Quaternion.Euler(L.Slam * k, 0, 0);
            _head.localPosition = L.Pivot - turn * Vector3.forward * (L.Kick * k);
        }
    }

    public static partial class RatRigs
    {
        /// <summary>Line Tower Wars' kind and level byte as a model.</summary>
        public static (int, int, int) OfLtw(int k, int lv) => (LtwRules.RaceOfKind(k), LtwRules.SlotOf(k), lv);

        /// <summary>The team game's: its SUPER brings four of the five, and its hydrant's two branches are the other way round.</summary>
        public static (int, int, int) OfTltw(int k, int lv)
        {
            int r = TltwRules.RaceOfKind(k), s = TltwRules.SlotOf(k);
            if (r == 0)
            {
                s = new[] { 0, 3, 2, 4 }[Mathf.Clamp(s, 0, 3)];
                if (s == 3 && lv >= 4)
                    lv = 9 - lv;
            }
            return (r, s, lv);
        }

        static Mesh? _site, _cones, _neon, _dark;

        /// <summary>A rig on its way: a pallet, crates, a tarpaulin.</summary>
        public static Mesh Site
        {
            get
            {
                if (_site != null)
                    return _site;
                var b = new RatMesh();
                Foot(b, 0, 1);
                b.Box(V(-0.15f, 0.26f, -0.1f), V(0.5f, 0.32f, 0.5f), Pale, 0.02f, Q(0, 12f, 0)); b.Box(V(0.24f, 0.2f, 0.22f), V(0.32f, 0.2f, 0.32f), Wood, 0.02f, Q(0, -20f, 0));
                b.Box(V(-0.15f, 0.44f, -0.1f), V(0.56f, 0.05f, 0.54f), C(0.12f, 0.35f, 0.6f), 0.02f, Q(0, 12f, 4f));
                Cone(b, 0.34f, -0.3f);
                return _site = b.Done("rig site");
            }
        }

        /// <summary>Being worked on: two cones and a board across.</summary>
        public static Mesh Cones
        {
            get
            {
                if (_cones != null)
                    return _cones;
                var b = new RatMesh();
                Cone(b, 0.52f, 0.52f); Cone(b, -0.52f, 0.52f);
                for (int i = 0; i < 6; i++) b.Box(V(-0.43f + i * 0.17f, 0.3f, 0.55f), V(0.17f, 0.12f, 0.03f), i % 2 == 0 ? Orange : White, 0f);
                return _cones = b.Done("rig cones");
            }
        }

        static void Cone(RatMesh b, float x, float z)
        {
            b.Box(V(x, 0.03f, z), V(0.22f, 0.04f, 0.22f), Black, 0f); b.Up(x, 0.05f, z, 0.17f, 0.09f, 0.068f, Orange, 8); b.Up(x, 0.17f, z, 0.25f, 0.068f, 0.05f, White, 8); b.Up(x, 0.25f, z, 0.4f, 0.05f, 0.02f, Orange, 8);
        }

        /// <summary>One of a team's lights: a little bar sign, lit or out.</summary>
        public static Mesh Neon(bool lit)
        {
            ref Mesh? m = ref (lit ? ref _neon : ref _dark);
            if (m != null)
                return m;
            var b = new RatMesh();
            NeonSign(b, lit);
            return m = b.Done(lit ? "neon" : "neon out");
        }

        static void NeonSign(RatMesh b, bool lit)
        {
            Color L(Color c) => lit ? Glow(c) : C(0.1f, 0.1f, 0.115f);
            b.Up(0, 0, 0, 0.3f, 0.035f, 0.03f, Iron, 6); b.Up(0, 0, 0, 0.03f, 0.13f, 0.11f, Iron, 8);
            b.M = Matrix4x4.TRS(V(0, 0.26f, 0), Q(-48f, 180f, 0), Vector3.one * 1.15f);   // (it looks up at the players' camera)
            foreach (int s in new[] { -1, 1 }) { b.Box(V(s * 0.29f, 0.28f, -0.03f), V(0.04f, 0.6f, 0.05f), Iron, 0f); b.Box(V(0, 0.28f + s * 0.28f, -0.03f), V(0.62f, 0.04f, 0.05f), Iron, 0f); }
            b.Tube(new[] { V(-0.2f, 0.48f, 0.02f), V(0.2f, 0.48f, 0.02f), V(0f, 0.25f, 0.02f), V(-0.2f, 0.48f, 0.02f) }, 0.045f, 0.045f, L(C(1f, 1f, 1f)), 5);   // (a cocktail glass; the tint says whose)
            b.Tube(new[] { V(0, 0.25f, 0.02f), V(0, 0.09f, 0.02f) }, 0.045f, 0.045f, L(C(1f, 1f, 1f)), 5); b.Tube(new[] { V(-0.13f, 0.07f, 0.02f), V(0.13f, 0.07f, 0.02f) }, 0.045f, 0.045f, L(C(1f, 1f, 1f)), 5);
            b.M = Matrix4x4.identity;
        }
    }
}
