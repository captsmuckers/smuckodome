using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// How the three rooms' walls, floors and ceilings look (2026-12-23): panelled wood with a brass bead to the hip, patterned paper over it, pilasters
    /// and a cornice; a patterned carpet with a plain border; a coffered ceiling. Visual only, over the boxes the rooms always were (colliders:
    /// CasinoRoom.Room / Annex). In sections of at most <see cref="PieceM"/> m, one mesh each, so that every section gets its own eight lights;
    /// sections of one length share their mesh.
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>A room's colours: its wood's tint, its paper's, the dark paper's over the cornice, its carpet.</summary>
        sealed class Dressing
        {
            public string Name = "", Carpet = "", WoodName = "walnut";
            public Rgba Wood, Paper, Upper;
        }

        static readonly Dressing MainLook = new Dressing { Name = "main", Carpet = "room_carpet", Wood = new Rgba(2.3f, 2.0f, 1.8f), Paper = new Rgba(0.24f, 0.48f, 0.39f), Upper = new Rgba(0.38f, 0.26f, 0.23f) },
            RecLook = new Dressing { Name = "rec", Carpet = "room_carpet_rec", WoodName = "mahogany", Wood = new Rgba(2.3f, 1.9f, 1.6f), Paper = new Rgba(0.52f, 0.30f, 0.24f), Upper = new Rgba(0.36f, 0.28f, 0.23f) },
            BackLook = new Dressing { Name = "back", Carpet = "room_carpet_back", WoodName = "mahogany", Wood = new Rgba(1.9f, 1.35f, 1.15f), Paper = new Rgba(0.42f, 0.33f, 0.40f), Upper = new Rgba(0.33f, 0.24f, 0.28f) };

        /// <summary>Boxes with a chamfer round their front, and faces, gathered into one mesh (Unity space; z is out of the wall). A part's texture runs
        /// in metres.</summary>
        sealed class Joinery
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<List<int>> _t = new List<List<int>>();

            void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                while (_t.Count <= sub)
                    _t.Add(new List<int>());
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
                for (int k = 0; k < 4; k++)
                    _n.Add(n);
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
                _t[sub].AddRange(front ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            /// <summary>Any flat four-sided face; its texture in metres along its first side and across.</summary>
            public void Face(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward, float tile = 1f, bool along = false)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, toward) < 0f)
                    n = -n;
                var u = (b - a).normalized;
                var w = Vector3.Cross(n, u);
                Vector2 T(Vector3 p) { var q = new Vector2(Vector3.Dot(p - a, u), Mathf.Abs(Vector3.Dot(p - a, w))) / tile; return along ? new Vector2(q.y, q.x) : q; }
                Quad(sub, a, b, c, d, n, T(a), T(b), T(c), T(d));
            }

            /// <summary>A box from lo to hi whose z+ face is chamfered; no back. grainUp: the wood's grain runs up it, else along it.</summary>
            public void Bar(int sub, Vector3 lo, Vector3 hi, float cut, bool grainUp = false, float tile = 1f)
            {
                cut = Mathf.Min(cut, Mathf.Min(hi.x - lo.x, Mathf.Min(hi.y - lo.y, hi.z - lo.z)) * 0.45f);
                float zf = hi.z - cut;
                Vector3 A(float x, float y, float z) => new Vector3(x, y, z);
                Vector2 U(float a, float b) => grainUp ? new Vector2(b, a) / tile : new Vector2(a, b) / tile;   // (the kit's grain runs along its u)
                var f = new[] { A(lo.x + cut, lo.y + cut, hi.z), A(hi.x - cut, lo.y + cut, hi.z), A(hi.x - cut, hi.y - cut, hi.z), A(lo.x + cut, hi.y - cut, hi.z) };
                var e = new[] { A(lo.x, lo.y, zf), A(hi.x, lo.y, zf), A(hi.x, hi.y, zf), A(lo.x, hi.y, zf) };
                var k = new[] { A(lo.x, lo.y, lo.z), A(hi.x, lo.y, lo.z), A(hi.x, hi.y, lo.z), A(lo.x, hi.y, lo.z) };
                Quad(sub, f[0], f[1], f[2], f[3], Vector3.forward, U(f[0].x, f[0].y), U(f[1].x, f[1].y), U(f[2].x, f[2].y), U(f[3].x, f[3].y));
                var side = new[] { Vector3.down, Vector3.right, Vector3.up, Vector3.left };
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    Quad(sub, e[i], e[j], f[j], f[i], (side[i] + Vector3.forward).normalized, U(e[i].x, e[i].y), U(e[j].x, e[j].y), U(f[j].x, f[j].y), U(f[i].x, f[i].y));
                    float d = zf - lo.z;
                    var o = new Vector2(side[i].x, side[i].y) * d;
                    Quad(sub, k[i], k[j], e[j], e[i], side[i], U(k[i].x + o.x, k[i].y + o.y), U(k[j].x + o.x, k[j].y + o.y), U(e[j].x, e[j].y), U(e[i].x, e[i].y));
                }
            }

            public Mesh Make(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000)
                    m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetUVs(0, _uv);
                m.subMeshCount = _t.Count;
                for (int i = 0; i < _t.Count; i++)
                    m.SetTriangles(_t[i], i);
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        static readonly Dictionary<string, Mesh> _joinery = new Dictionary<string, Mesh>();

        static Mesh Made(string key, Func<Mesh> make) => _joinery.TryGetValue(key, out var m) && m != null ? m : _joinery[key] = make();

        /// <summary>One of our own drawings (tools/signs/make_casino_surfaces.py), tinted.</summary>
        static Material Drawn(string art, Rgba tint, float rough)
        {
            string key = art + tint.R + "," + tint.G + "," + tint.B;
            if (_roomMats.TryGetValue(key, out var m) && m != null)
                return m;
            m = RoomMat(key, tint, rough);
            var t = Resources.Load<Texture2D>("Casino/" + art);
            if (t != null)
            {
                t.wrapMode = TextureWrapMode.Repeat;
                t.anisoLevel = 8;
                m.SetTexture("_BaseMap", t);
            }
            return m;
        }

        const int SWood = 0, SBrass = 1, SPaper = 2, SUpper = 3;
        const float RailTop = 1.12f;

        /// <summary>A wall section len wide: x along the wall, z into the room. low / high: from the floor to the cornice, from there to the ceiling.
        /// Its pilasters are on its two ends (half of each: the next section has the other half), so the paper is whole between them.</summary>
        static Mesh WallMesh(float len, bool low, bool high, float from)
        {
            return Made("wall " + len.ToString("0.00") + low + high + from.ToString("0.00"), () =>
            {
                var j = new Joinery();
                float h = len * 0.5f, py = 0.15f;
                Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
                bool ends = len > 0.9f;
                if (low)
                {
                    // the panelling: a back, a plinth, raised and fielded panels, the rail
                    j.Bar(SWood, V(-h, 0, 0), V(h, RailTop - 0.04f, 0.022f), 0.001f, true);
                    j.Bar(SWood, V(-h, 0, 0), V(h, 0.17f, 0.06f), 0.018f);
                    j.Bar(SWood, V(-h, RailTop - 0.09f, 0), V(h, RailTop, 0.075f), 0.02f);
                    j.Bar(SBrass, V(-h, RailTop, 0), V(h, RailTop + 0.022f, 0.05f), 0.008f);
                    float room = len - (ends ? 2f * py : 0f);
                    int n = Mathf.Max(1, Mathf.RoundToInt(room / 0.72f));
                    for (int i = 0; i < n; i++)
                    {
                        float x0 = -room * 0.5f + room * i / n + 0.055f, x1 = -room * 0.5f + room * (i + 1) / n - 0.055f;
                        if (x1 - x0 < 0.12f)
                            continue;
                        // (a moulding round the field, then the field raised in it)
                        j.Bar(SWood, V(x0, 0.25f, 0), V(x1, 0.29f, 0.042f), 0.012f);
                        j.Bar(SWood, V(x0, 0.93f, 0), V(x1, 0.97f, 0.042f), 0.012f);
                        j.Bar(SWood, V(x0, 0.29f, 0), V(x0 + 0.04f, 0.93f, 0.042f), 0.012f, true);
                        j.Bar(SWood, V(x1 - 0.04f, 0.29f, 0), V(x1, 0.93f, 0.042f), 0.012f, true);
                        j.Bar(SWood, V(x0 + 0.075f, 0.325f, 0), V(x1 - 0.075f, 0.895f, 0.052f), 0.028f, true);
                    }
                    j.Face(SPaper, V(-h, RailTop, 0.012f), V(h, RailTop, 0.012f), V(h, WallH, 0.012f), V(-h, WallH, 0.012f), Vector3.forward);
                    // the cornice
                    j.Bar(SBrass, V(-h, WallH - 0.15f, 0), V(h, WallH - 0.13f, 0.04f), 0.008f);
                    j.Bar(SWood, V(-h, WallH - 0.13f, 0), V(h, WallH - 0.02f, 0.075f), 0.03f);
                    j.Bar(SWood, V(-h, WallH - 0.02f, 0), V(h, WallH + 0.06f, 0.13f), 0.025f);
                }
                if (high)
                {
                    float y0 = Mathf.Max(from, low ? WallH + 0.06f : from), top = CeilH;
                    j.Face(SUpper, V(-h, y0, 0.01f), V(h, y0, 0.01f), V(h, top, 0.01f), V(-h, top, 0.01f), Vector3.forward);
                    j.Bar(SWood, V(-h, top - 0.75f, 0), V(h, top - 0.62f, 0.05f), 0.02f);
                }
                if (ends)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float a = s < 0 ? -h : h - py, b = a + py;
                        if (low)
                        {
                            j.Bar(SWood, V(a, 0.17f, 0), V(b, WallH - 0.13f, 0.085f), 0.012f, true);
                            j.Bar(SWood, V(a, 0, 0), V(b, 0.22f, 0.105f), 0.018f);
                            j.Bar(SBrass, V(a, WallH - 0.36f, 0), V(b, WallH - 0.33f, 0.098f), 0.008f);
                            j.Bar(SWood, V(a, WallH - 0.27f, 0), V(b, WallH - 0.13f, 0.11f), 0.03f);
                        }
                        if (high)
                            j.Bar(SWood, V(a + (s < 0 ? 0 : 0.05f), Mathf.Max(from, low ? WallH + 0.06f : from), 0), V(b - (s < 0 ? 0.05f : 0), CeilH, 0.03f), 0.01f, true);
                    }
                return j.Make("room wall");
            });
        }

        /// <summary>A stretch of wall on a face: from a to b (room points on the floor, the wall's face), the room's side; low, high as
        /// <see cref="WallMesh"/>, from: where a piece over a doorway begins.</summary>
        static void WallRun(Transform m, WallGlow glow, Dressing look, Vec3 a, Vec3 b, Vec3 into, bool low = true, bool high = true, float from = WallH + 0.06f)
        {
            if (!Bld.Draws)
                return;
            float len = Vec3.Distance(a, b);
            int n = Cuts(len);
            var mats = new[] { WoodMat(look), BrassMat, Drawn("room_paper", look.Paper, 0.75f), Drawn("room_paper", look.Upper, 0.85f) };
            for (int i = 0; i < n; i++)
            {
                if (high && len / n > 1.6f)
                    glow.Up(a + (b - a) * ((i + 0.5f) / n), into, len / n);
                var g = Part(m, "wall", WallMesh(len / n, low, high, from), mats[0], a + (b - a) * ((i + 0.5f) / n));
                g.transform.localRotation = Quaternion.LookRotation(into.ToUnity(), Vector3.up);
                g.GetComponent<MeshRenderer>().sharedMaterials = high ? mats : new[] { mats[0], mats[1], mats[2] };
            }
        }

        /// <summary>The main room's four walls, round the doorways: the lounge's (east), the Back Room's and the Rec Room's (south).</summary>
        static void MainWalls(Transform m)
        {
            float hx = L.Half.X, hz = L.Half.Y;
            var look = MainLook;
            var glow = new WallGlow();
            WallRun(m, glow, look, new Vec3(-hx, 0, -hz), new Vec3(hx, 0, -hz), new Vec3(0, 0, 1));
            WallRun(m, glow, look, new Vec3(-hx, 0, -hz), new Vec3(-hx, 0, hz), new Vec3(1, 0, 0));
            var east = new Vec3(-1, 0, 0);
            WallRun(m, glow, look, new Vec3(hx, 0, -hz), new Vec3(hx, 0, LdoorZ0 - 0.27f), east);
            WallRun(m, glow, look, new Vec3(hx, 0, LdoorZ1 + 0.27f), new Vec3(hx, 0, hz), east);
            WallRun(m, glow, look, new Vec3(hx, 0, LdoorZ0 - 0.27f), new Vec3(hx, 0, LdoorZ1 + 0.27f), east, false, true, LdoorH);
            var south = new Vec3(0, 0, -1);
            WallRun(m, glow, look, new Vec3(-hx, 0, hz), new Vec3(BdoorX0, 0, hz), south);
            WallRun(m, glow, look, new Vec3(BdoorX1, 0, hz), new Vec3(ArchX0, 0, hz), south);
            WallRun(m, glow, look, new Vec3(ArchX1, 0, hz), new Vec3(hx, 0, hz), south);
            WallRun(m, glow, look, new Vec3(BdoorX0, 0, hz), new Vec3(BdoorX1, 0, hz), south, false, true, BdoorH);
            WallRun(m, glow, look, new Vec3(ArchX0, 0, hz), new Vec3(ArchX1, 0, hz), south, false, true, ArchH);
            if (Bld.Draws)
            {
                foreach (float z in new[] { 1.0f, 5.2f })
                    Sconce(m, glow, -hx, z, new Vec3(1, 0, 0));
                foreach (float z in new[] { -8.2f, -3.2f, 4.9f })
                    Sconce(m, glow, hx, z, east);
                foreach (float x in new[] { -13.4f, -8.0f, 11.25f })
                    Sconce(m, glow, x, hz, south);
                Sconce(m, glow, 8.3f, -hz, new Vec3(0, 0, 1));
                glow.Done(m);
            }
            // the doorways' own thickness: wood, and the carpet through them
            foreach (var (g0, g1, gh) in new[] { (BdoorX0, BdoorX1, BdoorH), (ArchX0, ArchX1, ArchH) })
            {
                var mesh = Made("jamb " + g0, () =>
                {
                    var j = new Joinery();
                    float z0 = hz, z1 = hz + 0.4f;
                    j.Face(0, U(g0, 0, z0), U(g0, 0, z1), U(g0, gh, z1), U(g0, gh, z0), Vector3.right);
                    j.Face(0, U(g1, 0, z0), U(g1, 0, z1), U(g1, gh, z1), U(g1, gh, z0), Vector3.left);
                    j.Face(0, U(g0, gh, z0), U(g1, gh, z0), U(g1, gh, z1), U(g0, gh, z1), Vector3.down);
                    j.Face(1, U(g0, 0.004f, z0 - 0.01f), U(g1, 0.004f, z0 - 0.01f), U(g1, 0.004f, z1 + 0.01f), U(g0, 0.004f, z1 + 0.01f), Vector3.up);
                    return j.Make("jamb");
                });
                Part(m, "jamb", mesh, WoodMat(look), default).GetComponent<MeshRenderer>().sharedMaterials = new[] { WoodMat(look), BrassMat };
            }
        }

        static Material WoodMat(Dressing look) => CasinoKit.Surface(look.WoodName, look.Wood, 0.7f, 0.9f);

        /// <summary>The carpet in pieces, laid in one from wall to wall (its pattern runs through the doorways), a plain border with two brass-yellow lines.</summary>
        static void CarpetFloor(Transform m, Dressing look, float x0, float x1, float z0, float z1, float border = 0.55f)
        {
            if (!Bld.Draws)
                return;
            var mat = Drawn(look.Carpet, new Rgba(1, 1, 1), 0.92f);
            int nx = Cuts(x1 - x0), nz = Cuts(z1 - z0);
            float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float ax = x0 + w * i, az = z0 + d * k;
                    // (laid out from the room's middle)
                    const float Pattern = 1.6f;
                    float ox = (ax - (x0 + x1) * 0.5f) / Pattern, oz = (az - (z0 + z1) * 0.5f) / Pattern;
                    var mesh = new Mesh { name = "carpet" };
                    mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(w, 0, 0), new Vector3(w, 0, -d), new Vector3(0, 0, -d) };
                    mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                    mesh.uv = new[] { new Vector2(ox, oz), new Vector2(ox + w / Pattern, oz), new Vector2(ox + w / Pattern, oz + d / Pattern), new Vector2(ox, oz + d / Pattern) };
                    mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    Part(m, "carpet", mesh, mat, new Vec3(ax, 0.002f, az));
                }
            var edge = RoomMat("carpet edge " + look.Name, look.Name == "rec" ? new Rgba(0.11f, 0.21f, 0.18f) : look.Name == "back" ? new Rgba(0.19f, 0.09f, 0.165f) : new Rgba(0.215f, 0.115f, 0.11f), 0.95f);
            var line = RoomMat("carpet line", new Rgba(0.60f, 0.43f, 0.19f), 0.9f);
            var parent = m;
            void Strip(float ax, float az, float bx, float bz, float y, Material mt)
            {
                bool alongX = bx - ax > bz - az;
                int n = Cuts(alongX ? bx - ax : bz - az);
                for (int i = 0; i < n; i++)
                {
                    float sx = alongX ? (bx - ax) / n : bx - ax, sz = alongX ? bz - az : (bz - az) / n;
                    var g = Part(parent, "carpet edge", FlatMesh, mt, new Vec3(ax + (alongX ? sx * i : 0) + sx * 0.5f, y, az + (alongX ? 0 : sz * i) + sz * 0.5f));
                    g.transform.localScale = new Vector3(sx, 1f, sz);
                }
            }
            if (border <= 0f)
                return;
            Fuse(m, 7f, into =>
            {
                parent = into;
                Strip(x0, z0, x1, z0 + border, 0.004f, edge); Strip(x0, z1 - border, x1, z1, 0.004f, edge);
                Strip(x0, z0 + border, x0 + border, z1 - border, 0.004f, edge); Strip(x1 - border, z0 + border, x1, z1 - border, 0.004f, edge);
                foreach (float o in new[] { border, border - 0.1f })
                {
                    float t = o == border ? 0.035f : 0.014f;
                    Strip(x0 + o - t, z0 + o - t, x1 - o + t, z0 + o, 0.006f, line); Strip(x0 + o - t, z1 - o, x1 - o + t, z1 - o + t, 0.006f, line);
                    Strip(x0 + o - t, z0 + o, x0 + o, z1 - o, 0.006f, line); Strip(x1 - o, z0 + o, x1 - o + t, z1 - o, 0.006f, line);
                }
            });
        }

        static Mesh? _flat;
        /// <summary>A 1 x 1 m face up.</summary>
        static Mesh FlatMesh
        {
            get
            {
                if (_flat != null)
                    return _flat;
                _flat = new Mesh
                {
                    name = "flat", vertices = new[] { new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, -0.5f) },
                    normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, uv = new[] { Vector2.up, Vector2.one, Vector2.right, Vector2.zero },
                };
                _flat.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _flat.RecalculateTangents();
                _flat.RecalculateBounds();
                return _flat;
            }
        }

        /// <summary>A coffered ceiling: dark beams on a grid, a moulded panel deep in each square, a brass boss where the beams cross.</summary>
        static void Coffers(Transform m, Dressing look, float x0, float x1, float z0, float z1)
        {
            if (!Bld.Draws)
                return;
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 3f)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 3f));
            float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
            // (drawn facing z+, then turned to face down)
            var mesh = Made("coffer " + w.ToString("0.00") + d.ToString("0.00"), () =>
            {
                var j = new Joinery();
                float hx = w * 0.5f, hy = d * 0.5f, deep = 0.55f, b = 0.17f;
                Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
                // the beams' halves, a step, then the panel
                foreach (var (o, wd, z) in new[] { (0f, b, deep), (b, 0.09f, deep * 0.62f), (b + 0.09f, 0.07f, deep * 0.3f) })
                {
                    j.Bar(SWood, V(-hx + o, -hy + o, 0), V(hx - o, -hy + o + wd, z), 0.02f); j.Bar(SWood, V(-hx + o, hy - o - wd, 0), V(hx - o, hy - o, z), 0.02f);
                    j.Bar(SWood, V(-hx + o, -hy + o + wd, 0), V(-hx + o + wd, hy - o - wd, z), 0.02f, true); j.Bar(SWood, V(hx - o - wd, -hy + o + wd, 0), V(hx - o, hy - o - wd, z), 0.02f, true);
                }
                j.Bar(SBrass, V(-0.16f, -0.16f, 0), V(0.16f, 0.16f, 0.09f), 0.07f);
                float q = 0.3f;
                j.Face(SPaper, V(-hx + q, -hy + q, 0.02f), V(hx - q, -hy + q, 0.02f), V(hx - q, hy - q, 0.02f), V(-hx + q, hy - q, 0.02f), Vector3.forward);
                return j.Make("coffer");
            });
            var mats = new[] { WoodMat(look), BrassMat, Drawn("room_paper", new Rgba(0.52f, 0.34f, 0.24f), 0.7f) };
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    var g = Part(m, "coffer", mesh, mats[0], new Vec3(x0 + w * (i + 0.5f), CeilH, z0 + d * (k + 0.5f)));
                    g.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    g.GetComponent<MeshRenderer>().sharedMaterials = mats;
                }
        }
    }
}
