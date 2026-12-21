using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// lunch_ui.gd 1197-1390 on this peer: the aim indicators while you hold an ability's key (a line for a skillshot, a
    /// landing disc inside its range ring for a spot ability, a ring for an area round you; drawn over everything) and each
    /// hero's look on its kid's body (primitives: Kev's cardboard box, Bri's nurse cap, Sadie's backwards cap and slingshot,
    /// ...; the design doc's "Hero looks"). Client only; parts never collide.
    /// </summary>
    public sealed class LunchLooks
    {
        readonly LunchWarsMode M;
        readonly Dictionary<int, (int Hero, GameObject? Go)> _looks = new Dictionary<int, (int, GameObject?)>();
        GameObject? _ind, _indRange;
        Material? _indMat, _rangeMat;
        static Mesh? _ring;
        /// <summary>(labs) the indicator shown now: "line" / "spot" / "area" / "" and where.</summary>
        public string IndKind = "";
        public Vec3 IndAt;
        public float IndLen, IndR, RangeR;

        public LunchLooks(LunchWarsMode m) => M = m;

        // ------------------------------------------------------------------ hero looks (1286-1390)

        /// <summary>(labs) the hero each body is dressed as, and how many parts it wears.</summary>
        public readonly Dictionary<int, int> PartsOn = new Dictionary<int, int>();

        static GameObject Part(Transform n, PrimitiveType t, Vector3 size, Vector3 atGd, Rgba c, Vector3 rotGd = default)
        {
            var g = Mats.Prim(t);
            var col = g.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.DestroyImmediate(col);   // (props on the body: never in the physics)
            g.transform.SetParent(n, false);
            g.transform.localPosition = new Vector3(atGd.x, atGd.y, -atGd.z);
            g.transform.localRotation = Quaternion.Euler(-rotGd.x, -rotGd.y, rotGd.z);   // (Godot's z flipped: x / y turn the other way)
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.enabled = true;
            r.sharedMaterial = Mats.Lit(new Color(c.R, c.G, c.B, c.A));
            return g;
        }

        // Godot's meshes as Unity primitives: a box of x, y, z; a cylinder r, h (Unity's is 1 wide, 2 tall); a sphere r.
        static GameObject Bx(Transform n, float x, float y, float z, Vector3 at, Rgba c, Vector3 rot = default) => Part(n, PrimitiveType.Cube, new Vector3(x, y, z), at, c, rot);
        static GameObject Cy(Transform n, float r, float h, Vector3 at, Rgba c, Vector3 rot = default) => Part(n, PrimitiveType.Cylinder, new Vector3(r * 2f, h * 0.5f, r * 2f), at, c, rot);
        static GameObject Sp(Transform n, float r, Vector3 at, Rgba c, Vector3 squash = default)
        {
            var g = Part(n, PrimitiveType.Sphere, Vector3.one * r * 2f, at, c);
            if (squash != default)
                g.transform.localScale = Vector3.Scale(g.transform.localScale, squash);
            return g;
        }

        /// <summary>lunch_ui.gd:1340-1384 _dress: hero id's props on node n (the body's centre; -z is the front in Godot).
        /// Returns how many parts.</summary>
        public static int Dress(Transform n, string id)
        {
            int before = n.childCount;
            switch (id)
            {
                case "kev":   // a cardboard box over the torso, tape strips
                    Bx(n, 0.66f, 0.6f, 0.52f, new Vector3(0, 0.02f, 0), new Rgba(0.74f, 0.56f, 0.36f));
                    Bx(n, 0.68f, 0.07f, 0.54f, new Vector3(0, 0.2f, 0), new Rgba(0.86f, 0.78f, 0.6f));
                    Bx(n, 0.08f, 0.62f, 0.54f, new Vector3(0.12f, 0.02f, 0), new Rgba(0.86f, 0.78f, 0.6f));
                    break;
                case "bri":   // a nurse cap with a red cross, a fanny pack
                    Cy(n, 0.21f, 0.12f, new Vector3(0, 0.86f, 0), new Rgba(1, 1, 1));
                    Bx(n, 0.1f, 0.03f, 0.03f, new Vector3(0, 0.88f, -0.21f), new Rgba(0.9f, 0.15f, 0.15f));
                    Bx(n, 0.03f, 0.1f, 0.03f, new Vector3(0, 0.88f, -0.21f), new Rgba(0.9f, 0.15f, 0.15f));
                    Bx(n, 0.34f, 0.15f, 0.14f, new Vector3(0, -0.16f, -0.24f), new Rgba(1.0f, 0.5f, 0.65f));
                    break;
                case "sadie":   // a backwards cap, a slingshot in the right hand
                    Sp(n, 0.2f, new Vector3(0, 0.82f, 0), new Rgba(0.35f, 0.75f, 0.35f), new Vector3(1, 0.5f, 1));
                    Bx(n, 0.26f, 0.03f, 0.18f, new Vector3(0, 0.8f, 0.24f), new Rgba(0.25f, 0.6f, 0.25f));
                    Bx(n, 0.04f, 0.22f, 0.04f, new Vector3(0.36f, -0.08f, -0.12f), new Rgba(0.5f, 0.32f, 0.18f));
                    Bx(n, 0.04f, 0.14f, 0.04f, new Vector3(0.31f, 0.08f, -0.12f), new Rgba(0.5f, 0.32f, 0.18f), new Vector3(0, 0, 25));
                    Bx(n, 0.04f, 0.14f, 0.04f, new Vector3(0.41f, 0.08f, -0.12f), new Rgba(0.5f, 0.32f, 0.18f), new Vector3(0, 0, -25));
                    break;
                case "pip":   // a pillow in hand, a sleep mask on the forehead
                    Bx(n, 0.46f, 0.26f, 0.13f, new Vector3(0.4f, -0.02f, -0.08f), new Rgba(0.95f, 0.95f, 1.0f), new Vector3(0, 0, 70));
                    Bx(n, 0.42f, 0.07f, 0.42f, new Vector3(0, 0.74f, 0), new Rgba(0.3f, 0.32f, 0.6f));
                    break;
                case "finn":   // goggles, a soda bottle
                    foreach (float sx in new[] { -0.09f, 0.09f })
                        Cy(n, 0.07f, 0.05f, new Vector3(sx, 0.64f, -0.24f), new Rgba(0.6f, 0.9f, 1.0f, 0.8f), new Vector3(90, 0, 0));
                    Bx(n, 0.44f, 0.04f, 0.44f, new Vector3(0, 0.64f, 0), new Rgba(0.2f, 0.2f, 0.25f));
                    Cy(n, 0.06f, 0.26f, new Vector3(0.36f, -0.06f, -0.12f), new Rgba(0.3f, 0.8f, 0.45f));
                    break;
                case "bea":   // a hard hat, a tool belt, a toy block
                    Sp(n, 0.23f, new Vector3(0, 0.82f, 0), new Rgba(1.0f, 0.82f, 0.15f), new Vector3(1, 0.6f, 1));
                    Cy(n, 0.29f, 0.03f, new Vector3(0, 0.78f, 0), new Rgba(1.0f, 0.82f, 0.15f));
                    Bx(n, 0.6f, 0.09f, 0.5f, new Vector3(0, -0.2f, 0), new Rgba(0.5f, 0.33f, 0.18f));
                    Bx(n, 0.2f, 0.2f, 0.2f, new Vector3(0.38f, -0.05f, -0.12f), new Rgba(0.95f, 0.35f, 0.3f));
                    break;
                case "bo":   // a bubble wand with a bubble on it
                    Cy(n, 0.02f, 0.42f, new Vector3(0.36f, 0.02f, -0.14f), new Rgba(0.9f, 0.5f, 0.8f));
                    Cy(n, 0.1f, 0.02f, new Vector3(0.36f, 0.25f, -0.14f), new Rgba(0.9f, 0.5f, 0.8f), new Vector3(90, 0, 0));
                    Sp(n, 0.16f, new Vector3(0.36f, 0.48f, -0.3f), new Rgba(0.75f, 0.92f, 1.0f, 0.45f));
                    Bx(n, 0.3f, 0.16f, 0.3f, new Vector3(0, -0.78f, -0.02f), new Rgba(1.0f, 0.85f, 0.2f));
                    break;
                case "wes":   // floppy dog ears, a whistle
                    foreach (float sx in new[] { -0.2f, 0.2f })
                        Bx(n, 0.08f, 0.26f, 0.14f, new Vector3(sx, 0.68f, 0), new Rgba(0.55f, 0.35f, 0.2f), new Vector3(0, 0, -20f * Math.Sign(sx)));
                    Cy(n, 0.04f, 0.1f, new Vector3(0, 0.3f, -0.26f), new Rgba(0.85f, 0.85f, 0.9f), new Vector3(90, 0, 0));
                    break;
            }
            return n.childCount - before;
        }

        /// <summary>lunch_ui.gd:1286-1305 _looks_tick: each kid's body wears its hero's look; a new pick swaps it.</summary>
        public void LooksTick()
        {
            var cs = M.R?.Cs;
            if (cs == null)
                return;
            foreach (var kv in M.Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                int hi = cs.Kids.TryGetValue(kv.Key, out var kd) ? kd.H : -1;
                if (_looks.TryGetValue(kv.Key, out var cur) && cur.Hero == hi && (cur.Go != null || hi < 0))
                    continue;
                if (cur.Go != null)
                    UnityEngine.Object.Destroy(cur.Go);
                GameObject? go = null;
                PartsOn.Remove(kv.Key);
                if (hi >= 0 && hi < LunchHeroes.HEROES.Length)
                {
                    go = new GameObject("HeroLook");
                    go.transform.SetParent(pb.transform, false);
                    PartsOn[kv.Key] = Dress(go.transform, LunchHeroes.HEROES[hi].Id);
                }
                _looks[kv.Key] = (hi, go);
            }
        }

        // ------------------------------------------------------------------ aim indicators (1197-1283)

        /// <summary>lunch_ui.gd:1222-1234: which ability's key is held: F (3), Q / rotate (0), E / use when no world button is
        /// under the crosshair (1), R / reload (2); none with Ctrl (learning). -1 none.</summary>
        public static int HeldSlot(bool fHeld, Buttons b, string buttonHover, bool ctrl)
        {
            int slot = -1;
            if (fHeld)
                slot = 3;
            else if ((b & Buttons.Rotate) != 0)
                slot = 0;
            else if ((b & Buttons.Use) != 0 && buttonHover == "")
                slot = 1;
            else if ((b & Buttons.Reload) != 0)
                slot = 2;
            return ctrl ? -1 : slot;
        }

        /// <summary>lunch_ui.gd:1239-1283: the indicator for ability ab from a body at pos with the camera at camPos looking
        /// camFwd (Godot space): "line" (a 1.0 / 0.6 m wide strip r long ahead), "spot" (a disc of ar where the camera ray
        /// meets the ground, at most r away, in a range ring of r), else "area" (a ring of ar, or r) when over 0.1 m.</summary>
        public static (string Kind, Vec3 At, float Len, float R, float Range, Vec3 Fwd) Indicator(LunchAbility ab, Vec3 pos, Vec3 camPos, Vec3 camFwd)
        {
            var fa = Vec3.Normalize(new Vec3(camFwd.X, 0, camFwd.Z));
            float r = (float)ab.R;
            switch (ab.Aim)
            {
                case "line":
                    return ("line", new Vec3(pos.X, 0.08f, pos.Z) + fa * r * 0.5f, r, r < 10f ? 1.0f : 0.6f, 0f, fa);
                case "spot":
                {
                    var spot = pos + fa * r;
                    if (camFwd.Y < -0.03f)
                        spot = camPos + camFwd * ((0f - camPos.Y) / camFwd.Y);
                    var off = new Vec3(spot.X - pos.X, 0, spot.Z - pos.Z);
                    if (off.Length() > r)
                        off = Vec3.Normalize(off) * r;
                    return ("spot", new Vec3(pos.X + off.X, 0.08f, pos.Z + off.Z), 0f, (float)(ab.Ar ?? 1.0), r, fa);
                }
                default:
                {
                    float rr = (float)(ab.Ar ?? r);
                    return rr <= 0.1f ? ("", default, 0f, 0f, 0f, fa) : ("area", new Vec3(pos.X, 0.08f, pos.Z), 0f, 0f, rr, fa);
                }
            }
        }

        static Material Overlay(Color c)
        {
            var m = Mats.Unlit(c, null, true);
            if (m.HasProperty("_ZTest"))
                m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);   // (no_depth_test: over everything)
            m.renderQueue = 3100;   // (render_priority 1)
            return m;
        }

        /// <summary>lunch_ui.gd:1207-1283 _indicator_tick on this peer: while an ability's key is held (and ranked), its aim
        /// on the ground under my drawn body.</summary>
        public void IndicatorTick(bool fHeld, bool hudOn)
        {
            IndKind = "";
            _ind?.SetActive(false);
            _indRange?.SetActive(false);
            var cs = M.R?.Cs;
            if (cs == null || !hudOn || M.CursorMode || !M.Game.PlayersByPeer.TryGetValue(M.Game.Net.MyId, out var p) || !(p is PlayerBody me) || !me.Valid)
                return;
            int hi = cs.Kids.TryGetValue(me.PeerId, out var kd) ? kd.H : -1;
            if (hi < 0 || (me.NetFlags & 3) != 0)
                return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool ctrl = kb != null && kb.ctrlKey.isPressed;
            string hover = M.Btns is SmuckoDome.Game.WorldButtons.WorldButtonsNode wb ? wb.LocalHover : "";
            int slot = HeldSlot(fHeld, M.LocalBits, hover, ctrl);
            if (slot < 0 || cs.Me == null || cs.Me.Rk[slot] <= 0)
                return;
            var cam = (M.Game.Rig as SmuckoDome.Game.Camera.CameraRig)?.Cam ?? UnityEngine.Camera.main;
            if (cam == null)
                return;
            var ab = LunchHeroes.AbOf(LunchHeroes.HEROES[hi], slot);
            var ind = Indicator(ab, me.DrawnPosition, cam.transform.position.ToGd(), cam.transform.forward.ToGd());
            IndKind = ind.Kind;
            IndAt = ind.At;
            IndLen = ind.Len;
            IndR = ind.R;
            RangeR = ind.Range;
            if (ind.Kind == "" || !Build.Draws)
                return;
            var col = slot < 3 ? new Color(0.55f, 0.85f, 1.0f, 0.4f) : new Color(1, 0.8f, 0.3f, 0.45f);
            if (_ind == null)
            {
                _ind = new GameObject("lunch_aim");
                _ind.AddComponent<MeshFilter>();
                _ind.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _indMat = Overlay(col);
                _ind.GetComponent<MeshRenderer>().sharedMaterial = _indMat;
                _indRange = new GameObject("lunch_aim_range");
                _ring ??= Shapes.Torus(0.96f, 1.0f, 48, 4);
                _indRange.AddComponent<MeshFilter>().sharedMesh = _ring;
                var rr = _indRange.AddComponent<MeshRenderer>();
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rangeMat = Overlay(new Color(1, 1, 1, 0.35f));
                rr.sharedMaterial = _rangeMat;
            }
            _indMat!.color = col;
            var mf = _ind.GetComponent<MeshFilter>();
            if (ind.Kind == "line")
            {
                mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                _ind.transform.SetPositionAndRotation(ind.At.ToUnity(), Quaternion.LookRotation(ind.Fwd.ToUnity(), Vector3.up));
                _ind.transform.localScale = new Vector3(ind.R, 0.02f, ind.Len);
                _ind.SetActive(true);
            }
            else if (ind.Kind == "spot")
            {
                mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
                _ind.transform.SetPositionAndRotation(ind.At.ToUnity(), Quaternion.identity);
                _ind.transform.localScale = new Vector3(ind.R * 2f, 0.01f, ind.R * 2f);
                _ind.SetActive(true);
            }
            if (ind.Range > 0f)
            {
                var c = me.DrawnPosition;
                _indRange!.transform.position = new Vec3(c.X, 0.08f, c.Z).ToUnity();
                _indRange.transform.localScale = new Vector3(ind.Range, 1f, ind.Range);
                _indRange.SetActive(true);
            }
        }
    }
}
