using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SmuckoDome.Game.World.Signs
{
    /// <summary>
    /// The sign kit's glass: neon drawings (Resources/Signs/neon_shapes.txt) and our own lettering (Resources/Signs/lettering.txt,
    /// written by tools/signs/make_signs.py) as bent tubes. A drawing is a set of SVG paths in a 100 x 100 box; every tube is
    /// swept into a round mesh, the tubes of one colour and one behaviour share a mesh. Meshes and materials are made once
    /// and shared. In a mesh x runs to the viewer's right (Unity -X: a sign faces +Z), y up, one unit = the drawing's height.
    /// </summary>
    public static class NeonTubes
    {
        /// <summary>One mesh of a drawing: its colour letter and its behaviour (0 steady, 1 / 2 in turn, f flickers, d dead).</summary>
        public sealed class Part
        {
            public char Colour, Act;
            public Mesh Mesh = null!;
        }

        /// <summary>The tube's radius in drawing units (of 100).</summary>
        public const float Radius = 1.5f;
        const int Sides = 6;

        static Dictionary<string, List<(char C, char A, string Path)>>? _shapes;
        static Dictionary<char, (float W, string[] Strokes)>? _letters;
        static readonly Dictionary<string, List<Part>> _made = new Dictionary<string, List<Part>>();
        static readonly Dictionary<char, Material> _lit = new Dictionary<char, Material>();
        static Material? _off;

        public static Color Hue(char c) => c switch
        {
            'p' => new Color(1f, 0.12f, 0.45f), 'c' => new Color(0.1f, 0.8f, 1f), 'y' => new Color(1f, 0.55f, 0.08f), 'r' => new Color(1f, 0.07f, 0.06f),
            'g' => new Color(0.12f, 1f, 0.3f), 'v' => new Color(0.5f, 0.16f, 1f), 'b' => new Color(0.12f, 0.32f, 1f), 'o' => new Color(1f, 0.28f, 0.04f), _ => new Color(1f, 0.82f, 0.62f),
        };

        /// <summary>A lit tube's material (unshaded, over the bloom threshold: the halo is the bloom's).</summary>
        public static Material Lit(char c)
        {
            if (_lit.TryGetValue(c, out var m) && m != null)
                return m;
            var h = Hue(c) * 2.6f + new Color(0.22f, 0.22f, 0.22f);
            h.a = 1f;
            return _lit[c] = Mats.Unlit(h, "neon_tube_" + c);
        }

        /// <summary>An unlit tube: dull grey glass.</summary>
        public static Material Off => _off != null ? _off : (_off = Mats.Lit(new Color(0.16f, 0.15f, 0.18f), "neon_tube_off"));

        public static IReadOnlyCollection<string> Names
        {
            get { Load(); return _shapes!.Keys; }
        }

        static void Load()
        {
            if (_shapes != null)
                return;
            _shapes = new Dictionary<string, List<(char, char, string)>>();
            _letters = new Dictionary<char, (float, string[])>();
            List<(char, char, string)>? cur = null;
            foreach (var raw in Lines("Signs/neon_shapes"))
            {
                if (raw[0] == '=')
                {
                    _shapes[raw.Substring(1).Trim()] = cur = new List<(char, char, string)>();
                    continue;
                }
                int sp = raw.IndexOf(' ');
                cur?.Add((raw[0], sp > 1 ? raw[1] : '0', raw.Substring(sp + 1)));
            }
            foreach (var raw in Lines("Signs/lettering"))
            {
                var f = raw.Split('\t');
                if (f.Length == 3)
                    _letters[f[0][0]] = (float.Parse(f[1], CultureInfo.InvariantCulture), f[2].Split('|'));
            }
        }

        static IEnumerable<string> Lines(string res)
        {
            var t = Resources.Load<TextAsset>(res);
            if (t == null)
                yield break;
            foreach (var l in t.text.Split('\n'))
            {
                var s = l.TrimEnd('\r');
                if (s.Trim() != "" && s[0] != '#')
                    yield return s;
            }
        }

        /// <summary>A drawing's meshes (empty: no such drawing).</summary>
        public static List<Part> Shape(string name)
        {
            if (_made.TryGetValue(name, out var parts))
                return parts;
            Load();
            var by = new SortedDictionary<string, Sweep>(StringComparer.Ordinal);
            if (_shapes!.TryGetValue(name, out var tubes))
                foreach (var (c, a, path) in tubes)
                    foreach (var line in Flatten(path))
                        Get(by, c, a).Add(line, 50f, 100f, Radius);
            return _made[name] = Finish(by, "neon_" + name);
        }

        /// <summary>A word in our lettering, 1 unit high, centred. bad: a letter that flickers (-1 none); dead: one that is out.</summary>
        public static (List<Part> Parts, float Width) Word(string word, char colour, int bad = -1, int dead = -1, float radius = 4.2f)
        {
            Load();
            string key = "w:" + word + colour + bad + "," + dead + "," + radius.ToString(CultureInfo.InvariantCulture);
            const float Gap = 24f, Space = 40f;
            float w = -Gap;
            foreach (char ch in word)
                w += ch == ' ' ? Space : _letters!.TryGetValue(ch, out var g) ? g.W + Gap : 0f;
            if (_made.TryGetValue(key, out var parts))
                return (parts, w / 100f);
            var by = new SortedDictionary<string, Sweep>(StringComparer.Ordinal);
            float x = 0f;
            for (int i = 0; i < word.Length; i++)
            {
                if (word[i] == ' ') { x += Space; continue; }
                if (!_letters!.TryGetValue(word[i], out var g))
                    continue;
                foreach (var st in g.Strokes)
                    foreach (var line in Flatten(st))
                    {
                        for (int k = 0; k < line.Count; k++)
                            line[k] += new Vector2(x, 0f);
                        Get(by, colour, i == dead ? 'd' : i == bad ? 'f' : '0').Add(line, w * 0.5f, 50f, radius);
                    }
                x += g.W + Gap;
            }
            return (_made[key] = Finish(by, "neon_word_" + word), w / 100f);
        }

        static Sweep Get(SortedDictionary<string, Sweep> by, char c, char a)
        {
            string k = "" + c + a;
            return by.TryGetValue(k, out var s) ? s : by[k] = new Sweep();
        }

        static List<Part> Finish(SortedDictionary<string, Sweep> by, string name)
        {
            var o = new List<Part>();
            foreach (var kv in by)
                o.Add(new Part { Colour = kv.Key[0], Act = kv.Key[1], Mesh = kv.Value.ToMesh(name + "_" + kv.Key) });
            return o;
        }

        /// <summary>An SVG path (absolute M L H V C Q Z) as polylines.</summary>
        public static List<List<Vector2>> Flatten(string d)
        {
            var o = new List<List<Vector2>>();
            var cur = new List<Vector2>();
            int i = 0;
            char cmd = 'M';
            float Num()
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ','))
                    i++;
                int s = i;
                if (i < d.Length && d[i] == '-')
                    i++;
                while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.'))
                    i++;
                return float.Parse(d.Substring(s, i - s), CultureInfo.InvariantCulture);
            }
            Vector2 Pt() { float x = Num(); return new Vector2(x, Num()); }
            while (true)
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ','))
                    i++;
                if (i >= d.Length)
                    break;
                if (char.IsLetter(d[i]))
                {
                    cmd = d[i++];
                    if (cmd == 'Z')
                    {
                        if (cur.Count > 0)
                            cur.Add(cur[0]);
                        continue;
                    }
                }
                var a = cur.Count > 0 ? cur[cur.Count - 1] : Vector2.zero;
                switch (cmd)
                {
                    case 'M':
                        if (cur.Count > 1)
                            o.Add(cur);
                        cur = new List<Vector2> { Pt() };
                        cmd = 'L';
                        break;
                    case 'H': cur.Add(new Vector2(Num(), a.y)); break;
                    case 'V': cur.Add(new Vector2(a.x, Num())); break;
                    case 'C':
                    {
                        Vector2 b = Pt(), c = Pt(), e = Pt();
                        for (int k = 1; k <= 8; k++)
                        {
                            float t = k / 8f, q = 1f - t;
                            cur.Add(q * q * q * a + 3f * q * q * t * b + 3f * q * t * t * c + t * t * t * e);
                        }
                        break;
                    }
                    case 'Q':
                    {
                        Vector2 b = Pt(), e = Pt();
                        for (int k = 1; k <= 6; k++)
                        {
                            float t = k / 6f, q = 1f - t;
                            cur.Add(q * q * a + 2f * q * t * b + t * t * e);
                        }
                        break;
                    }
                    default: cur.Add(Pt()); break;
                }
            }
            if (cur.Count > 1)
                o.Add(cur);
            return o;
        }

        /// <summary>Polylines swept into round tubes, one mesh.</summary>
        sealed class Sweep
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<int> _t = new List<int>();

            /// <summary>line in drawing units, centred on x = cx, its foot (y 0) at y = base (y down).</summary>
            public void Add(List<Vector2> line, float cx, float foot, float r)
            {
                var p = new List<Vector2>();
                foreach (var q in line)
                {
                    var u = new Vector2(-(q.x - cx), foot - q.y) / 100f;
                    if (p.Count == 0 || (u - p[p.Count - 1]).sqrMagnitude > 1e-6f)
                        p.Add(u);
                }
                if (p.Count < 2)
                    return;
                bool ring = (p[0] - p[p.Count - 1]).sqrMagnitude < 1e-5f && p.Count > 3;
                r /= 100f;
                int b0 = _v.Count;
                for (int i = 0; i < p.Count; i++)
                {
                    var d0 = i > 0 ? (p[i] - p[i - 1]).normalized : ring ? (p[0] - p[p.Count - 2]).normalized : (p[1] - p[0]).normalized;
                    var d1 = i < p.Count - 1 ? (p[i + 1] - p[i]).normalized : ring ? (p[1] - p[0]).normalized : d0;
                    var dir = (d0 + d1).sqrMagnitude > 1e-3f ? (d0 + d1).normalized : d1;
                    // (a bend is mitred; a very sharp one is capped, so the tube never spikes)
                    float miter = 1f / Mathf.Max(0.55f, Vector2.Dot(dir, d1));
                    var side = new Vector2(-dir.y, dir.x);
                    for (int k = 0; k < Sides; k++)
                    {
                        float a = 2f * Mathf.PI * k / Sides;
                        var n = new Vector3(side.x * Mathf.Cos(a), side.y * Mathf.Cos(a), Mathf.Sin(a));
                        _v.Add(new Vector3(p[i].x + side.x * Mathf.Cos(a) * r * miter, p[i].y + side.y * Mathf.Cos(a) * r * miter, Mathf.Sin(a) * r));
                        _n.Add(n);
                    }
                    if (i == 0)
                        continue;
                    int c = _v.Count - Sides, l = c - Sides;
                    for (int k = 0; k < Sides; k++)
                    {
                        int m = (k + 1) % Sides;
                        _t.Add(l + k); _t.Add(l + m); _t.Add(c + k);
                        _t.Add(l + m); _t.Add(c + m); _t.Add(c + k);
                    }
                }
                if (ring)
                    return;
                foreach (int s in new[] { b0, _v.Count - Sides })
                    for (int k = 1; k < Sides - 1; k++)
                    {
                        _t.Add(s); _t.Add(s + (s == b0 ? k + 1 : k)); _t.Add(s + (s == b0 ? k : k + 1));
                    }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
