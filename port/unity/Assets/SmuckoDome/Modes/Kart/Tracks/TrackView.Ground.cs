using System;
using System.Collections.Generic;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Kart ground pass (2026-12-20): real floors over the tracks' flat colour boxes, all visual. The boxes and every
    /// collider stay exactly as they were; these only change what draws, only where something draws, and only where the
    /// pieces are installed (<c>Resources/Models/surface/kart_*</c>, <c>kart/scatter/*</c>: ThirdPartySetup.MapsKart.Ground.cs).
    /// Without them every track draws as before. No game random number is drawn here: the scatter has its own seeded
    /// System.Random, so the solid scenery and every peer's draws are unchanged.
    /// <list type="bullet">
    /// <item><see cref="SkinBox"/>: a ground box takes a tiling surface laid in metres.</item>
    /// <item><see cref="Verges"/>: a soft dirt ribbon along both road edges, fading into the grass.</item>
    /// <item><see cref="EdgeScatter"/>: grass tufts, flowers, pebbles along the track edges (off the road and its runoff, off
    /// water, paths and anything solid), merged into one mesh per material per 48 m block.</item>
    /// <item><see cref="Patches"/>: worn patches (decals) on the outside of the bends, where karts run wide.</item>
    /// </list>
    /// </summary>
    public abstract partial class TrackView
    {
        /// <summary>The green tracks' scatter: (piece, weight).</summary>
        protected static readonly (string Name, float W)[] GreenScatter =
        {
            ("grass_a", 9f), ("grass_b", 9f), ("grass_c", 7f), ("plant_a", 1.2f), ("plant_b", 1f), ("plant_c", 1f),
            ("flower_red", 1.2f), ("flower_yellow", 1.2f), ("flower_white", 1.2f), ("flower_purple", 1f), ("flower_blue", 0.8f), ("flower_pink", 0.8f),
            ("meadow_a", 0.7f), ("meadow_b", 0.7f), ("meadow_c", 0.7f), ("meadow_d", 0.5f),
            ("pebbles_a", 1.5f), ("pebbles_b", 1.5f), ("pebbles_c", 1.2f), ("stone", 0.6f),
        };

        /// <summary>Lay a tiling surface over a box (its texture in metres: tile m per repeat). False (box unchanged) when the
        /// surface isn't installed or nothing draws.</summary>
        protected static bool SkinBox(GameObject? g, string surface, float tile, Color? tint = null) => Dress.Skin(g, surface, tile, tint);

        /// <summary>A material made in code for the flat road (<see cref="BuildFlatRoad"/>), its tile in metres; null = colour.</summary>
        protected Material? RoadMaterial;
        protected float RoadTile = 6f;

        /// <summary>A box or disc draws m, its texture laid on its top every tile metres (the top face: scale / tile). Visual.</summary>
        protected static void Lay(GameObject? g, Material m, float tile)
        {
            if (g == null || g.GetComponent<MeshRenderer>() is not MeshRenderer r)
                return;
            r.sharedMaterial = m;
            var s = g.transform.localScale;
            var mpb = new MaterialPropertyBlock();
            mpb.SetVector("_BaseMap_ST", new Vector4(Mathf.Abs(s.x) / tile, Mathf.Abs(s.z) / tile, 0, 0));
            r.SetPropertyBlock(mpb);
        }

        /// <summary>Points offset from the centre line at every waypoint (mitred, as the space track's walls).</summary>
        List<Vec2> Offset(double off)
        {
            int n = Wp.Count;
            var pts = new List<Vec2>(n);
            for (int i = 0; i < n; i++)
            {
                var a = Wp[(i - 1 + n) % n];
                var b = Wp[i];
                var c = Wp[(i + 1) % n];
                var d0 = Vec2.Normalize(b - a);
                var d1 = Vec2.Normalize(c - b);
                var n0 = new Vec2(-d0.Y, d0.X);
                var n1 = new Vec2(-d1.Y, d1.X);
                var mi = Vec2.Normalize(n0 + n1);
                pts.Add(b + mi * (float)(off / Math.Max(Vec2.Dot(mi, n0), 0.5)));
            }
            return pts;
        }

        /// <summary>A soft dirt verge (surface with an alpha edge: u along, v across) from just under the road's edge out to
        /// width metres past it, both sides; skipped over water. Visual only.</summary>
        protected void Verges(string surface = "kart_verge", double width = 1.8, float tile = 6f, Color? tint = null, Func<Vec2, bool>? ok = null)
        {
            var mat = Dress.Surface(surface);
            if (mat == null)
                return;
            int n = Wp.Count;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var inner = Offset(side * (W * 0.5 - 0.25));
                var outer = Offset(side * (W * 0.5 + width));
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var tris = new List<int>();
                double along = 0.0;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    double len = Vec2.Distance(Wp[i], Wp[j]);
                    int steps = Math.Max(1, (int)Math.Ceiling(len / 3.0));   // (short pieces: they follow the ground's height)
                    for (int s = 0; s < steps; s++)
                    {
                        float t0 = (float)s / steps, t1 = (float)(s + 1) / steps;
                        var i0 = Vec2.Lerp(inner[i], inner[j], t0);
                        var o0 = Vec2.Lerp(outer[i], outer[j], t0);
                        var i1 = Vec2.Lerp(inner[i], inner[j], t1);
                        var o1 = Vec2.Lerp(outer[i], outer[j], t1);
                        var mid = (i0 + o0 + i1 + o1) * 0.25f;
                        if (T.IsWater(mid) || T.IsWater(i0) || T.IsWater(i1) || T.ShortcutDist(mid).D < 2.0 || (ok != null && !ok(mid)))
                            continue;
                        double u0 = (along + len * t0) / tile, u1 = (along + len * t1) / tile;
                        int k = v.Count;
                        v.Add(U(i0, GroundH(i0) + 0.014)); uv.Add(new Vector2((float)u0, 0f));
                        v.Add(U(o0, GroundH(o0) + 0.014)); uv.Add(new Vector2((float)u0, 1f));
                        v.Add(U(i1, GroundH(i1) + 0.014)); uv.Add(new Vector2((float)u1, 0f));
                        v.Add(U(o1, GroundH(o1) + 0.014)); uv.Add(new Vector2((float)u1, 1f));
                        tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    }
                    along += len;
                }
                Flat(v, uv, tris, mat, "verge", tint);
            }
        }

        /// <summary>Worn patches: blob decals on the outside of every bend sharper than 25 degrees, just past the road edge
        /// (where karts run wide), and a few along the straights. Visual only; seeded on its own.</summary>
        protected void Patches(int seed, string surface = "kart_worn", double minSize = 2.5, double maxSize = 5.5, Func<Vec2, bool>? ok = null)
        {
            var mat = Dress.Surface(surface);
            if (mat == null)
                return;
            var rnd = new System.Random(seed);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[(i - 1 + n) % n];
                var b = Wp[i];
                var c = Wp[(i + 1) % n];
                var d0 = Vec2.Normalize(b - a);
                var d1 = Vec2.Normalize(c - b);
                double turn = Math.Atan2(d0.X * d1.Y - d0.Y * d1.X, Vec2.Dot(d0, d1));
                int count = Math.Abs(turn) > 0.44 ? 3 : (rnd.NextDouble() < 0.35 ? 1 : 0);
                // the outside of the bend: away from the turn
                var mi = Vec2.Normalize(new Vec2(-d0.Y, d0.X) + new Vec2(-d1.Y, d1.X));
                float outSide = turn > 0 ? -1f : 1f;
                for (int k = 0; k < count; k++)
                {
                    double s = minSize + rnd.NextDouble() * (maxSize - minSize);
                    var along = (rnd.NextDouble() - 0.3) * 10.0;
                    var p = b + mi * outSide * (float)(W * 0.5 + s * 0.35 + rnd.NextDouble() * 1.5) + d1 * (float)along;
                    if (count == 1)
                        p = Vec2.Lerp(b, c, (float)rnd.NextDouble()) + new Vec2(-d1.Y, d1.X) * (rnd.NextDouble() < 0.5 ? -1f : 1f) * (float)(W * 0.5 + s * 0.4);
                    if (T.IsWater(p) || (ok != null && !ok(p)))
                        continue;
                    Quad(v, uv, tris, p, s, rnd.NextDouble() * Math.PI * 2.0, GroundH(p) + 0.018 + k * 0.001);
                }
            }
            Flat(v, uv, tris, mat, surface, null);
        }

        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tris, Vec2 c, double size, double ang, double y)
        {
            int k = v.Count;
            float h = (float)(size * 0.5), cs = (float)Math.Cos(ang), sn = (float)Math.Sin(ang);
            Vec2[] corners = { new Vec2(-h, -h), new Vec2(h, -h), new Vec2(-h, h), new Vec2(h, h) };
            Vector2[] uvs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var q = corners[i];
                v.Add(U(c + new Vec2(q.X * cs - q.Y * sn, q.X * sn + q.Y * cs), y));
                uv.Add(uvs[i]);
            }
            tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
        }

        /// <summary>Track (Godot) ground point to the mode's local Unity space.</summary>
        protected static Vector3 U(Vec2 p, double y = 0.0) => W3(p, y).ToUnity();

        /// <summary>One flat mesh facing up (its triangles turned up whichever way they were wound), no shadow cast.</summary>
        protected GameObject? Flat(List<Vector3> v, List<Vector2> uv, List<int> tris, Material mat, string name, Color? tint)
        {
            if (tris.Count == 0)
                return null;
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            // wind every triangle so it faces up
            for (int t = 0; t < tris.Count; t += 3)
            {
                var a = v[tris[t]];
                var b = v[tris[t + 1]];
                var c = v[tris[t + 2]];
                if (Vector3.Cross(b - a, c - a).y < 0f)
                    (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
            }
            m.SetTriangles(tris, 0);
            var nrm = new Vector3[v.Count];
            var tan = new Vector4[v.Count];
            for (int i = 0; i < nrm.Length; i++)
            {
                nrm[i] = Vector3.up;
                tan[i] = new Vector4(1, 0, 0, -1);
            }
            m.normals = nrm;
            m.tangents = tan;
            m.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (tint is Color c0)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", c0 * mat.GetColor("_BaseColor"));
                r.SetPropertyBlock(mpb);
            }
            return g;
        }

        // ------------------------------------------------------------------ edge scatter

        sealed class Piece
        {
            public readonly List<(Mesh Mesh, int Sub, Material Mat, Matrix4x4 M)> Parts = new List<(Mesh, int, Material, Matrix4x4)>();
            public float Height = 1f;
        }

        static readonly Dictionary<string, Piece?> _pieces = new Dictionary<string, Piece?>();

        /// <summary>The piece's meshes and materials relative to its root, resting on y = 0 (cached).</summary>
        static Piece? PieceOf(string name)
        {
            if (_pieces.TryGetValue(name, out var pc))
                return pc;
            var prefab = Models.Load(name);
            if (prefab == null)
                return _pieces[name] = null;
            pc = new Piece();
            var inv = prefab.transform.worldToLocalMatrix;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || mf.sharedMesh == null)
                    continue;
                var m = inv * mf.transform.localToWorldMatrix;
                var mats = r.sharedMaterials;
                for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                    if (mats[s] != null)
                        pc.Parts.Add((mf.sharedMesh, s, mats[s], m));
                var b = mf.sharedMesh.bounds;
                for (int cx = 0; cx < 2; cx++)
                    for (int cz = 0; cz < 2; cz++)
                    {
                        minY = Mathf.Min(minY, m.MultiplyPoint3x4(new Vector3(cx == 0 ? b.min.x : b.max.x, b.min.y, cz == 0 ? b.min.z : b.max.z)).y);
                        maxY = Mathf.Max(maxY, m.MultiplyPoint3x4(new Vector3(cx == 0 ? b.min.x : b.max.x, b.max.y, cz == 0 ? b.min.z : b.max.z)).y);
                    }
            }
            if (pc.Parts.Count == 0)
                return _pieces[name] = null;
            pc.Height = Mathf.Max(0.01f, maxY - minY);
            if (!float.IsInfinity(minY) && Math.Abs(minY) > 0.001f)
            {
                var lift = Matrix4x4.Translate(new Vector3(0, -minY, 0));
                for (int i = 0; i < pc.Parts.Count; i++)
                    pc.Parts[i] = (pc.Parts[i].Mesh, pc.Parts[i].Sub, pc.Parts[i].Mat, lift * pc.Parts[i].M);
            }
            return _pieces[name] = pc;
        }

        /// <summary>Scatter pieces (<c>kart/scatter/&lt;name&gt;</c>, or a full model name with a '/', weighted) along both sides of the road, from near to far metres past
        /// its edge, about one per spacing metres per side, densest near the edge; ok(p) can refuse a spot (solid scenery,
        /// paths...). Visual only, never on the road or water; merged by material into 48 m blocks. Nothing without the pieces.</summary>
        protected void EdgeScatter(int seed, (string Name, float W)[] kinds, double near, double far, double spacing, Func<Vec2, bool>? ok = null,
            float scaleMin = 0.8f, float scaleMax = 1.3f, float height = 0f)
        {
            if (!Draws)
                return;
            var pieces = new List<(Piece P, float W)>();
            float total = 0f;
            foreach (var (name, w) in kinds)
                if (PieceOf(name.Contains("/") ? name : "kart/scatter/" + name) is Piece p)
                {
                    pieces.Add((p, w));
                    total += w;
                }
            if (pieces.Count == 0)
                return;
            var rnd = new System.Random(seed);
            const float Block = 48f;
            var groups = new Dictionary<(int, int, Mesh, int, Material), List<Matrix4x4>>();
            int n = Wp.Count;
            int placed = 0;
            var toWorld = Root.localToWorldMatrix;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                double len = Vec2.Distance(a, b);
                var f = Vec2.Normalize(b - a);
                var rt = new Vec2(-f.Y, f.X);
                int count = (int)(len / spacing);
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < count; k++)
                    {
                        // densest near the edge: the offset skews toward near
                        double t = rnd.NextDouble();
                        double off = W * 0.5 + near + (far - near) * t * t;
                        var p = a + f * (float)(len * rnd.NextDouble()) + rt * side * (float)off;
                        double pick = rnd.NextDouble() * total;
                        float scale = scaleMin + (float)rnd.NextDouble() * (scaleMax - scaleMin);
                        float yaw = (float)(rnd.NextDouble() * 360.0);
                        if (T.RoadDist(p).D < W * 0.5 + near * 0.8 || T.IsWater(p) || T.ShortcutDist(p).D < 3.0 || (ok != null && !ok(p)))
                            continue;
                        Piece? chosen = null;
                        foreach (var (pc, w) in pieces)
                        {
                            pick -= w;
                            if (pick <= 0) { chosen = pc; break; }
                        }
                        chosen ??= pieces[pieces.Count - 1].P;
                        if (height > 0f)
                            scale *= height / chosen.Height;   // (pieces of any size brought to about height metres)
                        var at = U(p, GroundH(p) - 0.02);
                        var key = ((int)Mathf.Floor(at.x / Block), (int)Mathf.Floor(at.z / Block));
                        var place = toWorld * Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one * scale);
                        foreach (var part in chosen.Parts)
                        {
                            var gk = (key.Item1, key.Item2, part.Mesh, part.Sub, part.Mat);
                            if (!groups.TryGetValue(gk, out var list))
                                groups[gk] = list = new List<Matrix4x4>();
                            list.Add(place * part.M);
                        }
                        placed++;
                    }
            }
            // drawn instanced (the packs' meshes aren't readable in a build, so they can't be merged), a batch per 48 m block
            var drawer = Root.gameObject.AddComponent<ScatterDrawer>();
            foreach (var kv in groups)
            {
                var (bx, bz, mesh, sub, mat) = kv.Key;
                var bounds = new Bounds(toWorld.MultiplyPoint3x4(new Vector3((bx + 0.5f) * Block, 0, (bz + 0.5f) * Block)), new Vector3(Block + 8f, 12f, Block + 8f));
                drawer.Add(mesh, sub, mat, kv.Value.ToArray(), bounds, Root.gameObject.layer);
            }
            Debug.Log("kart ground: " + T.Id + " edge scatter " + placed + " pieces in " + groups.Count + " instanced batches");
        }

        /// <summary>An atmosphere effect (<c>kart/fx/&lt;name&gt;</c>: smoke, steam, mist, embers) at pos, scaled; null without it.</summary>
        protected GameObject? Fx(string name, System.Numerics.Vector3 pos, float scale = 1f)
        {
            if (!Draws)
                return null;
            var g = Models.Place(Root, "kart/fx/" + name, pos);
            if (g != null)
                g.transform.localScale = Vector3.one * scale;
            return g;
        }

        /// <summary>The green floor's dressing: the verges, worn patches on the bends, the edge scatter (seeded by seed).</summary>
        protected void GreenDress(int seed, double far = 7.0, double spacing = 0.55, Func<Vec2, bool>? ok = null)
        {
            if (!Draws)
                return;
            Verges();
            Patches(seed + 1, "kart_worn", 2.5, 5.5, ok);
            EdgeScatter(seed, GreenScatter, 1.9, far, spacing, ok);
        }
    }

    /// <summary>Kart ground pass: draws the edge scatter instanced every frame (per block, culled by its bounds; no shadow cast).</summary>
    public sealed class ScatterDrawer : MonoBehaviour
    {
        sealed class Batch
        {
            public Mesh Mesh = null!;
            public int Sub;
            public RenderParams Rp;
            public Matrix4x4[] M = System.Array.Empty<Matrix4x4>();
        }

        readonly List<Batch> _batches = new List<Batch>();
        static readonly Dictionary<Material, Material> _instanced = new Dictionary<Material, Material>();

        public void Add(Mesh mesh, int sub, Material mat, Matrix4x4[] m, Bounds bounds, int layer)
        {
            if (!_instanced.TryGetValue(mat, out var im) || im == null)
                _instanced[mat] = im = new Material(mat) { enableInstancing = true, name = mat.name + " (instanced)" };
            var rp = new RenderParams(im) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = layer };
            for (int i = 0; i < m.Length; i += 1000)
            {
                int k = System.Math.Min(1000, m.Length - i);
                var part = new Matrix4x4[k];
                System.Array.Copy(m, i, part, 0, k);
                _batches.Add(new Batch { Mesh = mesh, Sub = sub, Rp = rp, M = part });
            }
        }

        void Update()
        {
            foreach (var b in _batches)
                if (b.Mesh != null)
                    Graphics.RenderMeshInstanced(b.Rp, b.Mesh, b.Sub, b.M);
        }
    }
}
