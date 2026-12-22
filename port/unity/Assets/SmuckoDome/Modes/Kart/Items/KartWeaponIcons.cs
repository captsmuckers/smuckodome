using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// A clean picture of every weapon for the screen, by its item id: <see cref="Of"/> (256 x 256, see-through round it, a dark edge). They lie in
    /// Resources/KartIcons, drawn by <see cref="Draw(string)"/> in plain C# from the weapon's own chunky shape (KartWeaponArt.Rows' Kit; nothing of a pack in
    /// them). After a change to a shape: KART_ICONS=that folder, and run KartLilithTests.EveryWeaponHasAnIcon. One that isn't there yet is drawn on the spot. For the thing itself in 3D: <see cref="KartWeaponArt.Make"/>(parent, id, size).
    /// </summary>
    public static class KartWeaponIcons
    {
        public const int Side = 256;
        const int Over = 2, N = Side * Over;
        static readonly Dictionary<string, Texture2D?> _made = new Dictionary<string, Texture2D?>();

        /// <summary>The picture of an item (KartRace.ItemTable's ids), or null for an id nobody knows.</summary>
        public static Texture2D? Of(string id)
        {
            if (_made.TryGetValue(id, out var t) && (t != null || !KartWeaponArt.Rows.ContainsKey(id)))
                return t;
            return _made[id] = KartWeaponArt.Rows.ContainsKey(id) ? (Resources.Load<Texture2D>("KartIcons/" + id) is { } baked && baked != null ? baked : Draw(id)) : null;
        }

        /// <summary>Drawn anew (it takes a moment: not in a race).</summary>
        public static Texture2D Draw(string id) => Draw(id, KartWeaponArt.Rows[id]);

        /// <summary>The color of its kind (its lamp on the rail).</summary>
        public static Color ColorOf(string id) => KartRace.ItemOf(id) is { } d ? KartWeaponArt.Of(d.Class) : Color.white;

        static Texture2D Draw(string id, KartArtRow row)
        {
            var k = new KartKit();
            row.Kit(k);
            var mesh = k.ToMesh("icon " + id);
            Vector3[] v = mesh.vertices, nn = mesh.normals;
            var uv = mesh.uv;
            var tri = mesh.triangles;
            UnityEngine.Object.Destroy(mesh);
            // a gun points up to the right, seen from its side; anything else stands, seen from a little above
            var turn = row.Gun ? Quaternion.Euler(0f, 0f, 24f) * Quaternion.Euler(-14f, 0f, 0f) * Quaternion.Euler(0f, 72f, 0f) : Quaternion.Euler(-20f, 0f, 0f) * Quaternion.Euler(0f, 146f, 0f);
            Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = turn * v[i];
                nn[i] = turn * nn[i];
                lo = Vector3.Min(lo, v[i]);
                hi = Vector3.Max(hi, v[i]);
            }
            float s = N * 0.88f / Mathf.Max(hi.x - lo.x, hi.y - lo.y);
            var off = new Vector2(N * 0.5f - (lo.x + hi.x) * 0.5f * s, N * 0.5f - (lo.y + hi.y) * 0.5f * s);
            var px = new Color[N * N];
            var depth = new float[N * N];
            for (int i = 0; i < depth.Length; i++)
                depth[i] = 1e9f;
            Vector3 sun = new Vector3(-0.45f, 0.75f, -0.5f).normalized;
            for (int t = 0; t < tri.Length; t += 3)
            {
                int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                Vector2 pa = (Vector2)v[a] * s + off, pb = (Vector2)v[b] * s + off, pc = (Vector2)v[c] * s + off;
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
                if (Mathf.Abs(area) < 1e-4f)
                    continue;
                var col = KartKit.ColorAt(uv[a]);
                col = Color.Lerp(col, Color.white, 0.06f);   // (black iron still shows on a dark screen)
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, pb.x, pc.x))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.x, pb.x, pc.x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, pb.y, pc.y))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.y, pb.y, pc.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float w1 = ((p.x - pa.x) * (pc.y - pa.y) - (p.y - pa.y) * (pc.x - pa.x)) / area, w2 = ((pb.x - pa.x) * (p.y - pa.y) - (pb.y - pa.y) * (p.x - pa.x)) / area, w0 = 1f - w1 - w2;
                        if (w0 < 0f || w1 < 0f || w2 < 0f)
                            continue;
                        float z = v[a].z * w0 + v[b].z * w1 + v[c].z * w2;
                        int i = y * N + x;
                        if (z >= depth[i])
                            continue;
                        depth[i] = z;
                        var n = (nn[a] * w0 + nn[b] * w1 + nn[c] * w2).normalized;
                        if (n.z > 0f)
                            n = -n;   // (a flat plate seen from behind)
                        float lit = 0.5f + 0.62f * Mathf.Max(0f, Vector3.Dot(n, sun)), rim = Mathf.Pow(1f - Mathf.Clamp01(-n.z), 3f) * 0.25f, shine = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, (sun + Vector3.back).normalized)), 24f) * 0.4f;
                        var o = col * lit + Color.white * (rim + shine);
                        o.a = 1f;
                        px[i] = o;
                    }
            }
            return Finish(id, px);
        }

        /// <summary>Halved, with a dark edge all round.</summary>
        static Texture2D Finish(string id, Color[] px)
        {
            const int E = 7;
            // how near each empty pixel is to a drawn one: along the rows, then down the columns
            var d2 = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int best = E + 1;
                    for (int e = -E; e <= E; e++)
                        if (Math.Abs(e) < best && x + e >= 0 && x + e < N && px[y * N + x + e].a > 0f)
                            best = Math.Abs(e);
                    d2[y * N + x] = best;
                }
            var edge = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float best = 1e9f;
                    for (int e = -E; e <= E; e++)
                        if (y + e >= 0 && y + e < N && d2[(y + e) * N + x] <= E)
                            best = Mathf.Min(best, d2[(y + e) * N + x] * d2[(y + e) * N + x] + e * e);
                    edge[y * N + x] = Mathf.Clamp01(E - Mathf.Sqrt(best) + 0.5f);
                }
            var o = new Color[Side * Side];
            var ink = new Color(0.03f, 0.03f, 0.05f);
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    Vector3 sum = Vector3.zero;
                    float al = 0f;
                    for (int j = 0; j < Over; j++)
                        for (int i = 0; i < Over; i++)
                        {
                            int q = (y * Over + j) * N + x * Over + i;
                            var c = px[q].a > 0f ? px[q] : ink;
                            float a = px[q].a > 0f ? 1f : edge[q];
                            sum += new Vector3(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b)) * a;
                            al += a;
                        }
                    o[y * Side + x] = al > 0f ? new Color(sum.x / al, sum.y / al, sum.z / al, al / (Over * Over)) : new Color(ink.r, ink.g, ink.b, 0f);
                }
            var tex = new Texture2D(Side, Side, TextureFormat.RGBA32, true) { name = "icon " + id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels(o);
            tex.Apply(true);
            return tex;
        }
    }
}
