using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Map pass 1 (2026-12-20): kit pieces and real surfaces over the code-made level boxes, visual only. The box (or
    /// collider) a level makes stays exactly as it is (same GameObject, same collider, same place and size); these only
    /// change what draws:
    /// <list type="bullet">
    /// <item><see cref="Skin"/>: the box keeps its shape and takes a tiling pack surface (<c>Resources/Models/surface/&lt;name&gt;.mat</c>:
    /// concrete, asphalt, grass...), its texture laid in metres (not stretched per face).</item>
    /// <item><see cref="Fit"/>: the box stops drawing and a kit model is stretched into it (the model's bounds = the box), so
    /// sightlines and cover heights stay the collider's.</item>
    /// <item><see cref="Tile"/>: the same with a row of pieces along the box's long side (fence panels, containers).</item>
    /// </list>
    /// Every call is a no-op returning false / null when the pack isn't installed (Assets/ThirdParty, git-ignored) or nothing
    /// draws (servers, tests): the old box stays as it was.
    /// </summary>
    public static class Dress
    {
        public const string SurfaceDir = "surface/";
        static readonly Dictionary<string, Material?> _mats = new Dictionary<string, Material?>();
        static readonly Dictionary<(Vector3Int, int), Mesh> _boxes = new Dictionary<(Vector3Int, int), Mesh>();
        static MaterialPropertyBlock? _mpb;

        /// <summary>The pack surface called name (null: not installed, or nothing draws); "set/x": the minigames' own (Resources/Sets, in git).</summary>
        public static Material? Surface(string name)
        {
            if (!Build.Draws || string.IsNullOrEmpty(name))
                return null;
            if (!_mats.TryGetValue(name, out var m))
                _mats[name] = m = Resources.Load<Material>(name.StartsWith("set/", System.StringComparison.Ordinal) ? "Sets/" + name.Substring(4) : Models.ResourceDir + SurfaceDir + name);
            return m;
        }

        /// <summary>Is the model installed (and does something draw)?</summary>
        public static bool Has(string model) => Models.Load(model) != null;

        /// <summary>The box's size in its own axes: a primitive's scale, a collider box's size.</summary>
        public static Vector3 SizeOf(GameObject g)
        {
            var t = g.transform;
            if (g.GetComponent<MeshRenderer>() != null)
                return Abs(t.localScale);
            var bc = g.GetComponent<BoxCollider>();
            return bc != null ? Abs(Vector3.Scale(bc.size, t.localScale)) : Abs(t.localScale);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The box draws the surface, laid every <paramref name="tile"/> metres (a cube: its own mesh with UVs in metres;
        /// a cylinder: its texture scaled to its size). tint multiplies the surface's own colour. False (nothing changed) without it.</summary>
        public static bool Skin(GameObject? g, string surface, float tile = 2f, Color? tint = null)
        {
            if (g == null)
                return false;
            var mat = Surface(surface);
            var r = g.GetComponent<MeshRenderer>();
            var mf = g.GetComponent<MeshFilter>();
            if (mat == null || r == null || mf == null)
                return false;
            var s = Abs(g.transform.localScale);
            bool cyl = mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Cylinder", System.StringComparison.Ordinal);
            r.sharedMaterial = mat;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.Clear();
            if (cyl)
                _mpb.SetVector("_BaseMap_ST", new Vector4(Mathf.Max(1f, Mathf.Round(Mathf.PI * s.x / tile)), Mathf.Max(0.25f, s.y * 2f / tile), 0, 0));
            else
                mf.sharedMesh = MetreBox(s, tile);
            if (tint is Color c)
                _mpb.SetColor("_BaseColor", c * mat.GetColor("_BaseColor"));
            if (cyl || tint != null)
                r.SetPropertyBlock(_mpb);
            return true;
        }

        /// <summary>A unit cube (as the Cube primitive) whose UVs run in metres / tile at localScale = size: each face's texture
        /// is laid at the same scale however big the box is.</summary>
        static Mesh MetreBox(Vector3 size, float tile)
        {
            var key = (new Vector3Int(Mathf.RoundToInt(size.x * 100), Mathf.RoundToInt(size.y * 100), Mathf.RoundToInt(size.z * 100)), Mathf.RoundToInt(tile * 100));
            if (_boxes.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int ax = 0; ax < 3; ax++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    // face axes: u along the first horizontal axis of the face, v up (side faces) or along z (top / bottom)
                    int a1 = ax == 1 ? 0 : (ax == 0 ? 2 : 0);
                    int a2 = ax == 1 ? 2 : 1;
                    var nn = Vector3.zero; nn[ax] = sg;
                    int b = v.Count;
                    foreach (var (pu, pv) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    {
                        var p = Vector3.zero;
                        p[ax] = sg * 0.5f; p[a1] = pu * 0.5f; p[a2] = pv * 0.5f;
                        v.Add(p);
                        n.Add(nn);
                        uv.Add(new Vector2((p[a1] + 0.5f) * size[a1] / tile, (p[a2] + 0.5f) * size[a2] / tile));
                    }
                    var c = Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]);
                    if (Vector3.Dot(c, nn) >= 0)
                        tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                    else
                        tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                }
            var m = new Mesh { name = "metre box" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            _boxes[key] = m;
            return m;
        }

        /// <summary>The box stops drawing and the model is stretched into it (bottom on the box's floor, turned yawDeg more in the
        /// box's own axes: a multiple of 90). inset shrinks the space it is given (metres per axis, total). The model goes under
        /// the box, so hiding, moving or destroying the box takes it too. Null (the box draws as before) without the model.</summary>
        public static GameObject? Fit(GameObject? box, string model, float yawDeg = 0f, bool stretch = true, Vector3 inset = default)
        {
            if (box == null || !Build.Draws || Models.Load(model) == null)
                return null;
            var t = box.transform;
            var size = SizeOf(box) - inset;
            var bottom = t.localPosition - t.localRotation * new Vector3(0, SizeOf(box).y * 0.5f, 0);
            return Put(box, model, bottom, t.localRotation, size, yawDeg, stretch);
        }

        /// <summary>Fit, turned 90 degrees when that lines the model's long side up with the box's (a container in a van's
        /// box, a bench along a path).</summary>
        public static GameObject? FitAligned(GameObject? box, string model, Vector3 inset = default)
        {
            if (box == null)
                return null;
            var ms = Models.SizeOf(model);
            var bs = SizeOf(box);
            bool turn = ms != Vector3.zero && (ms.x >= ms.z) != (bs.x >= bs.z);
            return Fit(box, model, turn ? 90f : 0f, true, inset);
        }

        /// <summary>A row of pieces of the model along the box's longer horizontal side, each about seg metres, together exactly
        /// the box. The model's own long side is its X (the kit pieces are made that way). Null without the model.</summary>
        public static GameObject? Tile(GameObject? box, string model, float seg, float yawDeg = 0f)
        {
            if (box == null || !Build.Draws || Models.Load(model) == null)
                return null;
            var t = box.transform;
            var size = SizeOf(box);
            bool alongX = size.x >= size.z;
            float len = alongX ? size.x : size.z;
            int k = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(0.1f, seg)));
            float piece = len / k;
            GameObject? first = null;
            for (int i = 0; i < k; i++)
            {
                float off = -len * 0.5f + piece * (i + 0.5f);
                var local = alongX ? new Vector3(off, -size.y * 0.5f, 0) : new Vector3(0, -size.y * 0.5f, off);
                var cell = alongX ? new Vector3(piece, size.y, size.z) : new Vector3(size.x, size.y, piece);
                var h = Put(box, model, t.localPosition + t.localRotation * local, t.localRotation, cell, (alongX ? 0f : 90f) + yawDeg, true);
                first ??= h;
            }
            return first;
        }

        static GameObject? Put(GameObject box, string model, Vector3 bottom, Quaternion rot, Vector3 cell, float yawDeg, bool stretch)
        {
            var t = box.transform;
            bool swap = Mathf.Abs(Mathf.Round(yawDeg / 90f)) % 2 == 1;
            var fit = swap ? new Vector3(cell.z, cell.y, cell.x) : cell;
            var h = Models.Place(t.parent, model, bottom, rot * Quaternion.Euler(0, yawDeg, 0), fit, stretch);
            if (h == null)
                return null;
            var r = box.GetComponent<Renderer>();
            if (r != null)
                r.forceRenderingOff = true;   // (not enabled = false: a door's SetClosed turns every renderer under it back on)
            h.transform.SetParent(t, true);   // (90-degree turns only: no skew under the box's scale)
            return h;
        }
    }
}
