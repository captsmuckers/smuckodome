using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using Floor = SmuckoDome.Core.Modes.Bumper.BumperFloor;
using M = SmuckoDome.Core.Modes.Bumper.BumperMatch;

namespace SmuckoDome.Modes.Bumper
{
    /// <summary>
    /// The arenas of WRECKING BALL SUMO: bolted steel plates over a scrap heap. The rules' tiles are boxes laid round a ring, so they overlap inside and
    /// gape outside; what's drawn of each is the piece of the ring it stands for, plate against plate, every ring lapped a few millimetres over the next (the boxes
    /// themselves are untouched). Wherever a plate has no neighbour it grows a striped rim with a lit lip: the edge, wherever it is just now. A plate about
    /// to go heats up evenly and sags; the shaking the rules give its body isn't drawn. No words, no blinking.
    /// </summary>
    public sealed partial class SumoLooks
    {
        /// <summary>A side of a plate: from a to b, its outward normal (the plate's own space).</summary>
        sealed class Side
        {
            public Vector3 A, B, N;
            public Transform? Rim;
            public bool Open;
            public float Up;
        }

        sealed class Plate
        {
            public KinematicBody Body = null!;
            public Transform Look = null!;
            public MeshRenderer? Top, Heat;
            public Color Tint;
            public List<Vector3> Corners = new List<Vector3>();
            public List<Side> Sides = new List<Side>();
            public Vector3 RestP, Out;
            public Quaternion RestQ;
            public Vector3 Map;
            public bool Live = true, Falls;
            public float Warm;
            public Vector3 Off;
            public readonly Queue<(float T, Vector3 P)> Was = new Queue<(float, Vector3)>();
            public Vector3 Even;
        }

        readonly List<Plate> _plates = new List<Plate>();
        readonly Dictionary<string, Material> _tops = new Dictionary<string, Material>();
        Material? _lip, _heat;
        MaterialPropertyBlock? _mpb;
        float _look = -1f;   // (when to see again which sides are edges)
        float _t;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");

        static Vector3 MapAt(Vector3 p) => new Vector3(p.x > 80f ? 160f : p.x < -80f ? -160f : 0f, 0, 0);

        // ------------------------------------------------------------------ what the bodies are

        void DressFloor(KinematicBody k)
        {
            var col = k.GetComponentInChildren<Collider>();
            if (col == null)
                return;
            var size = col.transform.localScale;
            var old = k.GetComponentsInChildren<MeshRenderer>();
            bool done;
            if (col is MeshCollider)
                done = Disc(k, size.x * 0.5f);
            else if (size.y > 1.5f)
                done = Show(k.transform, "look", Kind("fence " + size.x.ToString("0.00"), m => Fence(m, size.x)), Mats.VertexLit()) != null;
            else if (size.x > 8f)
                done = Show(k.transform, "look", Kind("sweeper", Sweeper), Mats.VertexLit()) != null;
            else
                done = Tile(k, size);
            if (done)
                foreach (var r in old)
                    r.enabled = false;
        }

        bool Disc(KinematicBody k, float r)
        {
            var p = Begin(k);
            for (int i = 0; i < 20; i++)
                p.Corners.Add(Quaternion.Euler(0, -i * 18f, 0) * new Vector3(r, 0, 0));
            return Finish(p, "disc", -1f, 0, 0f, true);
        }

        bool Tile(KinematicBody k, Vector3 size)
        {
            var p = Begin(k);
            var flat = p.RestP - p.Map;
            flat.y = 0;
            float d = flat.magnitude;
            if (p.Map.x < -80f)   // (the square arena: the boxes meet as they are)
            {
                float hx = size.x * 0.5f, hz = size.z * 0.5f;
                p.Corners.AddRange(new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) });
                int odd = Mathf.FloorToInt((flat.x + 40f) / 3f) + Mathf.FloorToInt((flat.z + 40f) / 3f);
                return Finish(p, "sq " + size.x.ToString("0.00") + " " + size.z.ToString("0.00"), -1f, odd, 0f, false);
            }
            int ring = 1;
            while (ring < 3 && d > Floor.Rings[ring])
                ring++;
            float r0 = (float)Floor.Rings[ring - 1], r1 = (float)Floor.Rings[ring], mid = (r0 + r1) * 0.5f, step = Mathf.PI * 2f / Floor.Segs[ring - 1], tan = Mathf.Tan(step * 0.5f);
            float o = (Quaternion.Inverse(p.RestQ) * flat).z > 0f ? 1f : -1f;   // (outward along the plate's own z)
            p.Out = new Vector3(0, 0, o);
            var c = new[] { new Vector3(-r0 * tan, 0, o * (r0 - mid)), new Vector3(r0 * tan, 0, o * (r0 - mid)), new Vector3(r1 * tan, 0, o * (r1 - mid)), new Vector3(-r1 * tan, 0, o * (r1 - mid)) };
            if (o < 0f)
                System.Array.Reverse(c);   // (the same way round whichever way it points)
            p.Corners.AddRange(c);
            int at = Mathf.RoundToInt(Mathf.Atan2(flat.z, flat.x) / step - 0.5f);
            return Finish(p, "ring " + ring + (o > 0f ? "+" : "-"), o, at, ring * 0.007f, false);
        }

        static Plate Begin(KinematicBody k)
        {
            var at = k.transform;
            return new Plate { Body = k, RestP = at.position, RestQ = at.rotation, Map = MapAt(at.position), Even = at.position };
        }

        // ------------------------------------------------------------------ a plate

        const float TopY = 0.25f;

        /// <param name="low">How far under the box's top it's drawn: the ring inside it laps over.</param>
        bool Finish(Plate p, string kind, float o, int odd, float low, bool middle)
        {
            string map = p.Map.x > 80f ? "spring" : p.Map.x < -80f ? "dock" : "crane";
            var g = new GameObject("plate").transform;
            g.SetParent(p.Body.transform, false);
            p.Look = g;
            float top = TopY - low;
            var pts = p.Corners;
            if (Show(g, "plate body", Kind(map + " " + kind, m => PlateBody(m, pts, top, o, low > 0f, map, middle)), Mats.VertexLit()) == null)
                return false;
            // the tread plate on top
            p.Tint = map == "crane" ? new Color(0.62f, 0.68f, 0.76f) : map == "spring" ? new Color(0.5f, 0.52f, 0.54f) : new Color(0.86f, 0.66f, 0.5f);
            p.Tint *= middle ? 0.72f : (odd & 1) == 0 ? 1f : 0.84f;
            p.Tint.a = 1f;
            string key = map + (middle ? "m" : (odd & 1).ToString());
            if (!_tops.TryGetValue(key, out var mat) || mat == null)
            {
                var src = Dress.Surface(map == "dock" ? "set/rust" : "set/plate");
                mat = _tops[key] = src != null ? new Material(src) { name = "sumo plate " + key } : Mats.Lit(p.Tint * 0.5f, "sumo plate " + key);
                if (src != null)
                {
                    p.Tint *= src.GetColor(BaseColor);
                    p.Tint.a = 1f;
                    mat.SetColor(BaseColor, p.Tint);
                }
            }
            p.Tint = mat.GetColor(BaseColor);
            p.Top = Show(g, "plate top", TopMesh(map + " " + kind, pts, top), mat, false);
            // its sides
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 a = pts[i], b = pts[(i + 1) % pts.Count], n = new Vector3(b.z - a.z, 0, a.x - b.x).normalized;
                if (Vector3.Dot(n, (a + b) * 0.5f) < 0f)
                    n = -n;
                p.Sides.Add(new Side { A = a, B = b, N = n });
            }
            _plates.Add(p);
            _look = _t + 0.25f;   // (a joined player gets the plates one after the other)
            return true;
        }

        static readonly Dictionary<string, Mesh> _topMesh = new Dictionary<string, Mesh>();

        /// <summary>The plate's face with its texture laid in metres, a finger's width inside its outline.</summary>
        static Mesh TopMesh(string kind, List<Vector3> pts, float top)
        {
            if (_topMesh.TryGetValue(kind, out var have) && have != null)
                return have;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var n = new List<Vector3>();
            var t = new List<int>();
            var c = Vector3.zero;
            foreach (var p in pts)
                c += p / pts.Count;
            foreach (var p in pts)
            {
                var q = Inset(pts, v.Count, 0.022f) + Vector3.up * top;
                v.Add(q);
                uv.Add(new Vector2(q.x, q.z) / 1.3f);
                n.Add(Vector3.up);
            }
            for (int i = 1; i + 1 < pts.Count; i++)
            {
                bool up = Vector3.Cross(v[i] - v[0], v[i + 1] - v[0]).y > 0f;
                t.AddRange(up ? new[] { 0, i, i + 1 } : new[] { 0, i + 1, i });
            }
            var m = new Mesh { name = "sumo top " + kind };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return _topMesh[kind] = m;
        }

        /// <summary>Corner i of the outline, drawn in by w from both its sides.</summary>
        static Vector3 Inset(List<Vector3> p, int i, float w)
        {
            Vector3 a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
            Vector3 u = (a - b).normalized, v = (c - b).normalized;
            float s = Mathf.Abs(Vector3.Cross(u, v).y);
            return b + (u + v) * (w / Mathf.Max(s, 0.05f));
        }

        static void PlateBody(SetMesh m, List<Vector3> p, float top, float o, bool lapped, string map, bool middle)
        {
            int n = p.Count;
            var side = map == "dock" ? Rust * 0.8f : new Color(0.2f, 0.21f, 0.23f);
            var edge = Bright * 0.75f;
            const float w = 0.022f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = p[i], b = p[(i + 1) % n], ia = Inset(p, i, w), ib = Inset(p, (i + 1) % n, w);
                var no = new Vector3(b.z - a.z, 0, a.x - b.x).normalized;
                if (Vector3.Dot(no, (a + b) * 0.5f - Mid(p)) < 0f)
                    no = -no;
                var u = Vector3.up;
                m.Quad(ia + u * top, ib + u * top, b + u * (top - 0.018f), a + u * (top - 0.018f), no + Vector3.up, edge);
                m.Quad(a + u * (top - 0.018f), b + u * (top - 0.018f), b + u * (-TopY + 0.02f), a + u * (-TopY + 0.02f), no, side);
            }
            for (int i = 1; i + 2 < n + 1; i += 2)   // (its underside)
                m.Quad(p[0] - Vector3.up * TopY, p[i] - Vector3.up * TopY, p[i + 1] - Vector3.up * TopY, p[Mathf.Min(i + 2, n - 1)] - Vector3.up * TopY, Vector3.down, side * 0.7f);
            if (lapped)   // the tongue that lies under the ring inside
            {
                int k = 0;
                for (int i = 0; i < n; i++)
                    if ((p[i].z + p[(i + 1) % n].z) * o < (p[k].z + p[(k + 1) % n].z) * o)
                        k = i;
                Vector3 a = p[k], b = p[(k + 1) % n], back = new Vector3(0, 0, -o * 0.42f), dn = Vector3.up * (top - 0.02f);
                m.Quad(a + dn, b + dn, b * 0.93f + back + dn - new Vector3(0, 0, b.z * 0.93f - b.z), a * 0.93f + back + dn - new Vector3(0, 0, a.z * 0.93f - a.z), Vector3.up, side * 0.9f);
            }
            // bolts along every side, a weld or two
            for (int i = 0; i < n; i++)
            {
                Vector3 a = Inset(p, i, 0.16f), b = Inset(p, (i + 1) % n, 0.16f);
                float len = Vector3.Distance(a, b);
                int c = n > 8 ? 1 : Mathf.Max(2, Mathf.RoundToInt(len / 0.75f));
                for (int j = 0; j < c; j++)
                    Bolt(m, Vector3.Lerp(a, b, n > 8 ? 0.5f : c == 1 ? 0.5f : j / (float)(c - 1 + (n > 8 ? 1 : 0))) + Vector3.up * top);
            }
            if (middle)
            {
                // what it all turns on: a painted ring round a capped pin
                m.Turn(new Vector3(0, top, 0), new[] { (1.02f, 0.001f, Yellow * 0.85f), (1.0f, 0.007f, Yellow * 0.85f), (0.86f, 0.007f, Yellow * 0.85f), (0.84f, 0.001f, Yellow * 0.85f) }, 36);
                m.Turn(new Vector3(0, top, 0), new[] { (0.5f, 0f, Steel), (0.48f, 0.012f, Steel), (0.36f, 0.014f, Steel), (0.34f, 0.006f, Black), (0.3f, 0.006f, Black), (0.28f, 0.016f, Bright), (0f, 0.018f, Bright) }, 24);
                for (int i = 0; i < 8; i++)
                    Bolt(m, Quaternion.Euler(0, i * 45f, 0) * new Vector3(0.43f, 0, 0) + Vector3.up * (top + 0.008f));
            }
            // under it: ribs; on the spring bed, the coils it stands on
            m.Box(new Vector3(0, -TopY - 0.08f, 0), new Vector3(middle ? 4f : Mathf.Abs(p[0].x) * 1.6f, 0.16f, 0.14f), side, 0.01f);
            if (map == "spring")
                foreach (float x in middle ? new[] { -1.7f, 1.7f } : new[] { 0f })
                    Coil(m, new Vector3(x, -TopY, 0), 0.34f, 0.72f);
        }

        static Vector3 Mid(List<Vector3> p)
        {
            var c = Vector3.zero;
            foreach (var q in p)
                c += q / p.Count;
            return c;
        }

        static void Bolt(SetMesh m, Vector3 at)
            => m.Turn(at, new[] { (0.055f, 0f, Steel), (0.055f, 0.006f, Steel), (0.036f, 0.006f, Black), (0.036f, 0.022f, Bright), (0.028f, 0.026f, Bright), (0f, 0.026f, Bright) }, 6);

        /// <summary>A lorry's spring hanging from `at`, r wide, h long.</summary>
        static void Coil(SetMesh m, Vector3 at, float r, float h)
        {
            const int turns = 4, seg = 12;
            for (int i = 0; i < turns * seg; i++)
            {
                Vector3 P(int j) => at + new Vector3(Mathf.Cos(j * Mathf.PI * 2f / seg) * r, -h * j / (turns * seg), Mathf.Sin(j * Mathf.PI * 2f / seg) * r);
                m.Bar(P(i), P(i + 1), 0.085f, new Color(0.75f, 0.2f, 0.05f), 0.02f);
            }
        }

        // ------------------------------------------------------------------ its rim, where it has no neighbour

        void MakeRim(Plate p, Side s)
        {
            _lip ??= Mats.Glowing(new Color(1f, 0.62f, 0.12f), new Color(2.5f, 1.05f, 0.09f), "sumo lip");
            float low = 0f;
            if (p.Top != null)
                low = p.Top.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
            var g = new GameObject("rim").transform;
            g.SetParent(p.Look, false);
            Vector3 d = s.B - s.A, u = d.normalized;
            float len = d.magnitude;
            var m = new SetMesh { M = Matrix4x4.TRS(s.A + Vector3.up * low, Quaternion.LookRotation(u, Vector3.up), Vector3.one) };
            float inn = Vector3.Dot(Quaternion.LookRotation(u, Vector3.up) * Vector3.right, s.N) > 0f ? -1f : 1f;   // (x toward the plate's middle)
            // slanted stripes, mitred at the corners by staying inside the outline
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.3f));
            const float w = 0.38f, y = 0.007f, slant = 0.16f;
            for (int i = 0; i < n; i++)
            {
                float a = len * i / n, b = len * (i + 1) / n;
                float C(float z, float x) => Mathf.Clamp(z, x * 0.36f, len - x * 0.36f);
                var c = i % 2 == 0 ? Yellow : Black;
                m.Quad(new Vector3(inn * 0.03f, y, a), new Vector3(inn * 0.03f, y, b), new Vector3(inn * w, y, C(b + (i + 1 < n ? slant : 0f), w)), new Vector3(inn * w, y, C(a + (i > 0 ? slant : 0f), w)), Vector3.up, c);
                m.Quad(new Vector3(-inn * 0.008f, y, a), new Vector3(-inn * 0.008f, y, b), new Vector3(-inn * 0.008f, y - 0.34f, b), new Vector3(-inn * 0.008f, y - 0.34f, a), new Vector3(-inn, 0, 0), c);
            }
            m.Done(g, "rim stripes", null, false);
            var l = new SetMesh { M = m.M };
            l.Box(new Vector3(inn * 0.02f, 0.012f, len * 0.5f), new Vector3(0.1f, 0.05f, len), Color.white, 0.014f);
            l.Done(g, "rim lip", _lip, false);
            s.Rim = g;
        }

        void MakeHeat(Plate p)
        {
            _heat ??= Mats.Glowing(new Color(0.5f, 0.12f, 0.03f), Color.black, "sumo heat");
            float top = p.Top != null ? p.Top.GetComponent<MeshFilter>().sharedMesh.bounds.max.y : TopY;
            var m = new SetMesh();
            var c = p.Corners;
            for (int i = 0; i < c.Count; i++)
            {
                Vector3 u = Vector3.up * (top + 0.011f), a = Inset(c, i, 0.03f) + u, b = Inset(c, (i + 1) % c.Count, 0.03f) + u, d = Inset(c, (i + 1) % c.Count, 0.17f) + u, e = Inset(c, i, 0.17f) + u;
                m.Quad(a, b, d, e, Vector3.up, Color.white);
            }
            // cracks from the corners to the middle
            var mid = Mid(c) + Vector3.up * (top + 0.011f);
            for (int i = 0; i < c.Count; i += c.Count > 8 ? 4 : 1)
            {
                Vector3 a = Inset(c, i, 0.1f) + Vector3.up * (top + 0.011f), q = Vector3.Lerp(a, mid, 0.45f) + Quaternion.Euler(0, 90f, 0) * (mid - a) * (i % 2 == 0 ? 0.09f : -0.09f);
                Crack(m, a, q, 0.05f, 0.035f);
                Crack(m, q, Vector3.Lerp(a, mid, 0.85f), 0.035f, 0.012f);
            }
            p.Heat = m.Done(p.Look, "heat", _heat, false)?.GetComponent<MeshRenderer>();
        }

        static void Crack(SetMesh m, Vector3 a, Vector3 b, float wa, float wb)
        {
            var s = Vector3.Cross((b - a).normalized, Vector3.up);
            m.Quad(a - s * wa, a + s * wa, b + s * wb, b - s * wb, Vector3.up, Color.white);
        }

        // ------------------------------------------------------------------ every frame

        bool Covered(Vector3 map, Vector3 at, Plate not)
        {
            foreach (var p in _plates)
            {
                if (!p.Live || p == not || p.Map != map)
                    continue;
                var l = Quaternion.Inverse(p.RestQ) * (at - p.RestP);
                bool inside = true;
                foreach (var s in p.Sides)
                    if (Vector3.Dot(new Vector3(l.x, 0, l.z) - s.A, s.N) > 0.015f)
                    {
                        inside = false;
                        break;
                    }
                if (inside)
                    return true;
            }
            return false;
        }

        void FloorFrame(float dt)
        {
            _t += dt;
            for (int i = _plates.Count - 1; i >= 0; i--)
            {
                var p = _plates[i];
                if (p.Body == null || !p.Body.Valid)
                {
                    _plates.RemoveAt(i);
                    if (_look < 0f)
                        _look = _t;
                    continue;
                }
                if ((p.Body.NetFlags & 1) != 0)
                    Going(p, dt);
            }
            if (_look >= 0f && _t >= _look)
            {
                _look = -1f;
                foreach (var p in _plates)
                    foreach (var s in p.Sides)
                    {
                        int free = 0;
                        for (int k = 1; k <= 3; k++)
                            if (!Covered(p.Map, p.RestP + p.RestQ * (Vector3.Lerp(s.A, s.B, k * 0.25f) + s.N * 0.12f), p))
                                free++;
                        s.Open = free >= 2;
                        if (!s.Open && s.Rim != null)
                        {
                            Object.Destroy(s.Rim.gameObject);
                            s.Rim = null;
                            s.Up = 0f;
                        }
                    }
            }
            foreach (var p in _plates)
                foreach (var s in p.Sides)
                    if (s.Open && s.Up < 1f)
                    {
                        if (s.Rim == null)
                        {
                            MakeRim(p, s);
                            if (!AnyGone(p.Map))
                                s.Up = 1f;   // (the arena starts with its rim on)
                        }
                        s.Up = Mathf.Min(1f, s.Up + dt / 0.6f);
                        if (s.Rim != null)
                            s.Rim.localPosition = new Vector3(0, -0.07f * (1f - Mathf.SmoothStep(0f, 1f, s.Up)), 0);
                    }
        }

        bool AnyGone(Vector3 map)
        {
            foreach (var p in _plates)
                if (p.Map == map && !p.Live)
                    return true;
            return false;
        }

        /// <summary>Told to go: its neighbours grow their rims at once; it heats from amber to a full red in the time the rules give it, and hangs a little.</summary>
        void Going(Plate p, float dt)
        {
            const float warn = (float)M.Warn;
            if (p.Live)
            {
                p.Live = false;
                if (_look < 0f)
                    _look = _t;
                MakeHeat(p);
            }
            p.Warm = Mathf.Min(1f, p.Warm + dt / warn);
            float k = Mathf.SmoothStep(0f, 1f, p.Warm);
            _mpb ??= new MaterialPropertyBlock();
            if (p.Heat != null)
            {
                _mpb.Clear();
                _mpb.SetColor(Emission, Color.Lerp(new Color(2.2f, 0.9f, 0.08f), new Color(7f, 0.7f, 0.08f), k) * Mathf.Clamp01(p.Warm * 4f));
                p.Heat.SetPropertyBlock(_mpb);
            }
            if (p.Top != null)
            {
                _mpb.Clear();
                _mpb.SetColor(BaseColor, Color.Lerp(p.Tint, new Color(1.5f, 0.32f, 0.12f), 0.75f * k));
                p.Top.SetPropertyBlock(_mpb);
            }
            // where it's drawn: the middle of the last two shakes (the rules throw it 5 cm to and fro, ten times a second), until it drops
            var at = p.Body.DrawnPose;
            p.Was.Enqueue((_t, at.position));
            while (p.Was.Count > 2 && _t - p.Was.Peek().T > 0.2f)
                p.Was.Dequeue();
            if (!p.Falls)
            {
                var sum = Vector3.zero;
                foreach (var w in p.Was)
                    sum += w.P;
                var even = sum / p.Was.Count;
                if (at.position.y < even.y - 0.06f)
                {
                    p.Falls = true;
                    p.Off = p.Even - at.position;
                }
                else
                    p.Even = even;
            }
            if (p.Falls)
            {
                p.Off *= Mathf.Exp(-9f * dt);
                p.Even = at.position + p.Off;
            }
            var q = at.rotation;
            var axis = Vector3.Cross(Vector3.up, p.Out.sqrMagnitude > 0f ? p.Out : Vector3.forward);
            p.Look.SetPositionAndRotation(p.Even - Vector3.up * (0.035f * k), q * Quaternion.AngleAxis(p.Out.sqrMagnitude > 0f ? 1.3f * k : 0f, axis));
        }

        // ------------------------------------------------------------------ the fence, the sweeper, what it all stands on

        /// <summary>Chain-link in a frame, w wide and 2.2 high.</summary>
        static void Fence(SetMesh m, float w)
        {
            const float h = 2.2f, gap = 0.24f;
            float hw = w * 0.5f - 0.02f, hh = h * 0.5f;
            var wire = new Color(0.46f, 0.48f, 0.5f);
            for (float c = -(hw + hh) + gap * 0.5f; c < hw + hh; c += gap)
                foreach (float s in Two)
                {
                    // the line s*x + y = c inside the frame
                    float ya = c - s * -hw, yb = c - s * hw;
                    var a = new Vector3(-hw, ya, s * 0.006f);
                    var b = new Vector3(hw, yb, s * 0.006f);
                    Vector3 Cut(Vector3 p, Vector3 q)
                    {
                        float y = Mathf.Clamp(p.y, -hh, hh);
                        return Mathf.Abs(q.y - p.y) < 1e-4f ? p : Vector3.Lerp(p, q, (y - p.y) / (q.y - p.y));
                    }
                    Vector3 a1 = Cut(a, b), b1 = Cut(b, a);
                    if ((b1 - a1).x > 0.05f)
                        m.Bar(a1, b1, 0.014f, wire);
                }
            foreach (float s in Two)
                m.Box(new Vector3(s * hw, 0, 0), new Vector3(0.07f, h, 0.07f), Steel, 0.015f);
            m.Box(new Vector3(0, hh - 0.04f, 0), new Vector3(w, 0.08f, 0.08f), Yellow, 0.02f);
            m.Box(new Vector3(0, -hh + 0.05f, 0), new Vector3(w, 0.1f, 0.06f), Steel, 0.015f);
        }

        /// <summary>A girder on a pin, 10 long, 0.3 by 0.3, an iron ball on either end.</summary>
        static void Sweeper(SetMesh m)
        {
            const float half = 5f;
            foreach (float s in Two)
                m.Box(new Vector3(0, s * 0.125f, 0), new Vector3(half * 2f, 0.05f, 0.3f), Yellow, 0.01f);
            m.Box(Vector3.zero, new Vector3(half * 2f, 0.22f, 0.05f), Yellow * 0.8f, 0f);
            for (int i = 0; i < 16; i++)
            {
                float x = -half + (i + 0.5f) * half / 8f;
                if (i % 2 == 0)
                {
                    m.Box(new Vector3(x, 0, 0), new Vector3(half / 8f, 0.306f, 0.306f), Black, 0.01f);
                }
                else
                    foreach (float s in Two)
                        m.Box(new Vector3(x, 0, s * 0.08f), new Vector3(0.05f, 0.2f, 0.13f), Yellow * 0.7f, 0f);
            }
            foreach (float s in Two)
            {
                var p = new List<(float, float, Color)>();
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * i / 10f - Mathf.PI * 0.5f;
                    p.Add((Mathf.Max(0f, 0.22f * Mathf.Cos(a)), 0.22f * Mathf.Sin(a), i >= 4 && i < 6 ? Red : Steel));
                }
                m.Turn(new Vector3(s * half, 0, 0), p, 16);
            }
            m.Turn(new Vector3(0, -0.17f, 0), new[] { (0.36f, 0f, Steel), (0.36f, 0.3f, Steel), (0.3f, 0.36f, Bright), (0.12f, 0.36f, Bright), (0.1f, 0.4f, Bright), (0f, 0.4f, Bright) }, 18);
        }

        static readonly Color[] Paints = { new Color(0.42f, 0.1f, 0.06f), new Color(0.5f, 0.46f, 0.36f), new Color(0.12f, 0.22f, 0.3f), new Color(0.46f, 0.3f, 0.07f), new Color(0.2f, 0.23f, 0.18f), new Color(0.3f, 0.3f, 0.31f) };

        /// <summary>Under each arena what it stands on (clear of the plates at their steepest); round it, a ring of tyres where the fallen may come no nearer.</summary>
        void Heaps()
        {
            foreach (string id in M.MapIds)
            {
                var c = M.MapC(id).ToUnity();
                float under = (float)M.MapY(id) - 0.5f, tilt = Mathf.Tan((id == "pool" ? 9.5f : id == "deck" ? 6.5f : 5.5f) * Mathf.Deg2Rad);
                var rng = new System.Random(id.Length * 31 + 5);
                float Rand(float a, float b) => a + (b - a) * (float)rng.NextDouble();
                var m = new SetMesh();
                // crushed cars, layer on layer, each layer narrower
                float each = 0.52f;
                for (int layer = 0; layer < 5; layer++)
                {
                    float top = (layer + 1) * each, reach = Mathf.Min((under - top - 0.12f) / tilt, 7.5f - layer * 0.6f);
                    if (reach < 2.6f)
                        break;
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * 2.4f + layer, d = (reach - 2.3f) * Mathf.Sqrt((i + 0.5f) / 14f);
                        if (reach < 4f && i > 3)
                            break;
                        m.Wreck(c + new Vector3(Mathf.Cos(a) * d, layer * each - 0.06f, Mathf.Sin(a) * d), new Vector3(1.8f, each + 0.05f, 4.1f), Rand(0, 360f), Paints[rng.Next(Paints.Length)], rng, 0.16f);
                    }
                }
                m.Turn(c, new[] { (1.1f, 0f, Black), (1.1f, 0.1f, Yellow * 0.7f), (0.55f, 0.14f, Steel), (0.5f, under - 0.12f, Bright), (0f, under - 0.12f, Bright) }, 20);
                for (int i = 0; i < 24; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / 24f, d = 12.72f;
                    m.Tyres(c + new Vector3(Mathf.Cos(a) * d, -0.05f, Mathf.Sin(a) * d), 0.4f, 0.24f, i % 3 == 0 ? 2 : 1, rng, i % 3 == 0 ? Yellow : (Color?)null);
                }
                m.Done(_mode, "heap " + id);
            }
        }
    }
}
