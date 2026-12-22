using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// A big building's steelwork in few meshes (port-only, Boom &amp; Sons): boxes, beams, tubes and turned shapes go into one mesh per
    /// material per 12 m square of floor, so there are few draw calls and yet every piece takes the lamps nearest it (URP lights an
    /// object with eight at most). Textures are laid in metres. Unity space, looks only.
    /// </summary>
    public sealed class Fab
    {
        /// <summary>How big a square of floor one mesh covers: 12 m where there are lamps; out in the sun it can be much more.</summary>
        readonly float Cell;

        public Fab(float cell = 12f) => Cell = cell;

        readonly Dictionary<(Material M, int X, int Y, int Z), RockMesh> _m = new Dictionary<(Material, int, int, int), RockMesh>();

        public RockMesh In(Material m, Vector3 p)
        {
            var k = (m, Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / 16f), Mathf.FloorToInt(p.z / Cell));
            if (!_m.TryGetValue(k, out var r))
                _m[k] = r = new RockMesh();
            return r;
        }

        /// <summary>A box, its long sides cut where they'd leave a square.</summary>
        public Fab Box(Material m, Vector3 mid, Vector3 size, Quaternion? rot = null, float tile = 4f)
        {
            var q = rot ?? Quaternion.identity;
            int ax = size.x >= size.z ? size.x >= size.y ? 0 : 1 : size.z >= size.y ? 2 : 1;
            int n = Mathf.Max(1, Mathf.CeilToInt(size[ax] / Cell - 0.01f));
            var step = Vector3.zero;
            step[ax] = size[ax] / n;
            var part = size;
            part[ax] = size[ax] / n;
            for (int i = 0; i < n; i++)
            {
                var c = mid + q * (step * (i - (n - 1) * 0.5f));
                var r = In(m, c);
                for (int a = 0; a < 3; a++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        if (a == ax && (s < 0f && i > 0 || s > 0f && i < n - 1))
                            continue;
                        Vector3 o = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                        o[a] = s * part[a] * 0.5f;
                        u[(a + 1) % 3] = part[(a + 1) % 3] * 0.5f;
                        v[(a + 2) % 3] = part[(a + 2) % 3] * 0.5f;
                        r.Quad(c + q * (o - u - v), c + q * (o + u - v), c + q * (o + u + v), c + q * (o - u + v), q * o, tile);
                    }
            }
            return this;
        }

        /// <summary>A beam from a to b, w wide (across, level) and h deep.</summary>
        public Fab Beam(Material m, Vector3 a, Vector3 b, float w, float h = -1f, float tile = 4f)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f)
                return this;
            var up = Mathf.Abs(d.normalized.y) > 0.98f ? Vector3.forward : Vector3.up;
            return Box(m, (a + b) * 0.5f, new Vector3(w, h < 0f ? w : h, d.magnitude), Quaternion.LookRotation(d, up), tile);
        }

        /// <summary>A round pipe from a to b.</summary>
        public Fab Tube(Material m, Vector3 a, Vector3 b, float r, int sides = 10, bool caps = true, float tile = 4f)
        {
            float len = Vector3.Distance(a, b);
            var p = new List<(float, float)>();
            if (caps) p.Add((0f, 0f));
            int n = Mathf.Max(1, Mathf.CeilToInt(len / Cell - 0.01f));
            for (int i = 0; i <= n; i++)
                p.Add((r, len * i / n));
            if (caps) p.Add((0f, len));
            return Lathe(m, a, p.ToArray(), sides, Quaternion.FromToRotation(Vector3.up, b - a), tile);
        }

        /// <summary>A shape turned round the y at foot: (radius, height) from the bottom up. Inside: seen from within. a0..a1: only that part of
        /// the round (degrees).</summary>
        public Fab Lathe(Material m, Vector3 foot, (float R, float Y)[] prof, int sides = 16, Quaternion? rot = null, float tile = 4f, bool inside = false, float a0 = 0f, float a1 = 360f)
        {
            var q = rot ?? Quaternion.identity;
            for (int j = 0; j < prof.Length - 1; j++)
            {
                var (r0, y0) = prof[j];
                var (r1, y1) = prof[j + 1];
                var side = new Vector2(y1 - y0, r0 - r1);
                if (side.sqrMagnitude < 1e-10f)
                    continue;
                side.Normalize();
                for (int i = 0; i < sides; i++)
                {
                    float b0 = (a0 + (a1 - a0) * i / sides) * Mathf.Deg2Rad, b1 = (a0 + (a1 - a0) * (i + 1) / sides) * Mathf.Deg2Rad;
                    Vector3 D(float b) => new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    Vector3 d0 = D(b0), d1 = D(b1);
                    Vector3 p00 = foot + q * (d0 * r0 + Vector3.up * y0), p10 = foot + q * (d1 * r0 + Vector3.up * y0),
                        p01 = foot + q * (d0 * r1 + Vector3.up * y1), p11 = foot + q * (d1 * r1 + Vector3.up * y1);
                    var r = In(m, (p00 + p11) * 0.5f);
                    float k = inside ? -1f : 1f, big = Mathf.Max(r0, r1);
                    Vector3 n0 = q * (d0 * side.x + Vector3.up * side.y) * k, n1 = q * (d1 * side.x + Vector3.up * side.y) * k;
                    float v0 = side.x == 0f ? r0 / tile : y0 / tile, v1 = side.x == 0f ? r1 / tile : y1 / tile;
                    int a = r.Vertex(p00, n0, new Vector2(b0 * big / tile, v0), 1f), b = r.Vertex(p10, n1, new Vector2(b1 * big / tile, v0), 1f),
                        c = r.Vertex(p11, n1, new Vector2(b1 * big / tile, v1), 1f), e = r.Vertex(p01, n0, new Vector2(b0 * big / tile, v1), 1f);
                    // (the way round that faces its normal)
                    var face = Vector3.Cross(p10 - p00, p11 - p00) + Vector3.Cross(p11 - p00, p01 - p00);
                    if (Vector3.Dot(face, n0 + n1) >= 0f) { r.Index(a, b, c); r.Index(a, c, e); }
                    else { r.Index(a, c, b); r.Index(a, e, c); }
                }
            }
            return this;
        }

        /// <summary>A lattice girder from a to b, h deep and w wide: four chords and zigzags.</summary>
        public Fab Truss(Material m, Vector3 a, Vector3 b, float h, float w, float bar = 0.22f, float bay = 0f)
        {
            var d = (b - a).normalized;
            var up = Mathf.Abs(d.y) > 0.98f ? Vector3.forward : Vector3.up;
            var s = Vector3.Cross(up, d).normalized;
            up = Vector3.Cross(d, s);
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / (bay > 0f ? bay : h * 1.1f)));
            foreach (float x in w > 0.01f ? new[] { -0.5f, 0.5f } : new[] { 0f })
            {
                var o = s * (x * w);
                Beam(m, a + o, b + o, bar * 1.4f);
                Beam(m, a + o + up * h, b + o + up * h, bar * 1.4f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = a + o + d * (len * i / n), q = a + o + d * (len * (i + 1) / n);
                    Beam(m, i % 2 == 0 ? p : p + up * h, i % 2 == 0 ? q + up * h : q, bar);
                }
            }
            if (w > 0.01f)
                for (int i = 0; i <= n; i++)
                    foreach (float y in new[] { 0f, h })
                        Beam(m, a + d * (len * i / n) + up * y - s * (w * 0.5f), a + d * (len * i / n) + up * y + s * (w * 0.5f), bar);
            return this;
        }

        public void Commit(Transform parent, string name, bool shadow = true)
        {
            foreach (var kv in _m)
                kv.Value.Commit(parent, name + " " + kv.Key.M.name, kv.Key.M, shadow);
            _m.Clear();
        }
    }
}
