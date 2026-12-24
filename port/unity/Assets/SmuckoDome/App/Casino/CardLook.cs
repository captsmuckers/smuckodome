using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Mats = SmuckoDome.Game.World.Mats;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// A big playing card you can walk up to (2026-12-23): rounded corners, a thickness, the real face with its pips, indices and court
    /// figures, a lattice back. Printed from one sheet of our own (Resources/Casino/cards_big, tools/casino_art/cards.py), so every card is
    /// one mesh and all of them share one material. Card numbers as <see cref="Card"/>: 0..51, suit = c / 13 (spades, hearts, diamonds,
    /// clubs), rank = c % 13, -1 = nothing on its face yet. Local space: 1 m tall, upright, the face toward +Z, the middle at the origin.
    /// </summary>
    internal static class CardLook
    {
        public const float Aspect = 0.71f;
        const float Thick = 0.012f, Round = 0.055f;
        const float SheetW = 2048f, SheetH = 1344f;
        static readonly Color Paper = new Color(0.95f, 0.92f, 0.85f), Red = new Color(0.62f, 0.03f, 0.06f), Ink = new Color(0.035f, 0.03f, 0.045f);
        static readonly Dictionary<int, Mesh> _faces = new Dictionary<int, Mesh>();
        static Material? _mat;

        /// <summary>The one material: the sheet times the mesh's colours, unlit (a card under its own lamp), only seen from in front.</summary>
        static Material Mat
        {
            get
            {
                if (_mat != null)
                    return _mat;
                _mat = Mats.VertexUnlit(Color.white, "big card");
                var t = Resources.Load<Texture2D>("Casino/cards_big");
                if (t != null)
                    _mat.mainTexture = t;
                _mat.SetFloat("_Cull", (float)CullMode.Back);
                return _mat;
            }
        }

        // the sheet's cells (cards.py), pixels from the top left
        static Rect Rank(int r) => new Rect(r * 156f + 1f, 6f, 154f, 186f);
        static Rect Suit(int s) => new Rect(960f + (s % 2) * 280f - 130f, 912f + (s / 2) * 280f - 130f, 260f, 260f);
        static Rect Court(int rank, bool red) => !red ? new Rect(4f + (rank - 10) * 408f, 204f, 400f, 560f) : rank == 12 ? new Rect(4f, 772f, 400f, 560f) : new Rect(4f + (rank - 7) * 408f, 204f, 400f, 560f);
        static readonly Rect Back = new Rect(412f, 772f, 400f, 560f), White = new Rect(1440f, 820f, 120f, 120f);

        /// <summary>Where a number card's pips sit (across, up; the card's half width / half height = 1).</summary>
        static readonly V2[][] Pips =
        {
            new V2[0],
            P(0, .62f, 0, -.62f), P(0, .62f, 0, 0, 0, -.62f), P(-1, .62f, 1, .62f, -1, -.62f, 1, -.62f), P(-1, .62f, 1, .62f, 0, 0, -1, -.62f, 1, -.62f),
            P(-1, .62f, 1, .62f, -1, 0, 1, 0, -1, -.62f, 1, -.62f), P(-1, .62f, 1, .62f, 0, .31f, -1, 0, 1, 0, -1, -.62f, 1, -.62f),
            P(-1, .62f, 1, .62f, 0, .31f, -1, 0, 1, 0, 0, -.31f, -1, -.62f, 1, -.62f), P(-1, .62f, 1, .62f, -1, .21f, 1, .21f, 0, 0, -1, -.21f, 1, -.21f, -1, -.62f, 1, -.62f),
            P(-1, .62f, 1, .62f, 0, .415f, -1, .21f, 1, .21f, -1, -.21f, 1, -.21f, 0, -.415f, -1, -.62f, 1, -.62f),
        };

        static V2[] P(params float[] xy)
        {
            var o = new V2[xy.Length / 2];
            for (int i = 0; i < o.Length; i++)
                o[i] = new V2(xy[i * 2] * 0.44f, xy[i * 2 + 1]);
            return o;
        }

        sealed class Sheet
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<V2> U = new List<V2>();
            public readonly List<int> T = new List<int>();

            /// <summary>One print: a cell w x h round (x, y) on the face (z &gt; 0) or the back.</summary>
            public void Print(Rect cell, float x, float y, float w, float h, Color c, bool turned = false, bool back = false)
            {
                int b = V.Count;
                float z = (back ? -1f : 1f) * Thick * 0.5f, k = turned ? -1f : 1f, f = back ? -1f : 1f;
                for (int i = 0; i < 4; i++)
                {
                    float sx = i == 0 || i == 3 ? -1f : 1f, sy = i < 2 ? -1f : 1f;   // (as the reader sees it: from the left, bottom up)
                    V.Add(new Vector3(-f * (x + sx * k * w * 0.5f), y + sy * k * h * 0.5f, z));
                    C.Add(c);
                    U.Add(new V2((cell.x + (sx * 0.5f + 0.5f) * cell.width) / SheetW, 1f - (cell.y + (0.5f - sy * 0.5f) * cell.height) / SheetH));
                }
                T.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
        }

        /// <summary>The mesh of card c (made on first use).</summary>
        public static Mesh Face(int c)
        {
            if (_faces.TryGetValue(c, out var got) && got != null)
                return got;
            var s = new Sheet();
            // the card itself: front, back and edge
            var ring = new List<V2>();
            float hw = Aspect * 0.5f - Round, hh = 0.5f - Round;
            for (int q = 0; q < 4; q++)
                for (int i = 0; i <= 5; i++)
                {
                    float a = (q + i / 5f) * Mathf.PI * 0.5f;
                    ring.Add(new V2((q == 0 || q == 3 ? hw : -hw) + Mathf.Cos(a) * Round, (q < 2 ? hh : -hh) + Mathf.Sin(a) * Round));
                }
            var uv = new V2(White.center.x / SheetW, 1f - White.center.y / SheetH);
            foreach (float f in new[] { 1f, -1f })
            {
                int mid = s.V.Count;
                s.V.Add(new Vector3(0, 0, f * Thick * 0.5f));
                foreach (var p in ring)
                    s.V.Add(new Vector3(p.x, p.y, f * Thick * 0.5f));
                for (int i = 0; i < ring.Count; i++)
                {
                    int j = (i + 1) % ring.Count;
                    s.T.AddRange(f > 0 ? new[] { mid, mid + 1 + i, mid + 1 + j } : new[] { mid, mid + 1 + j, mid + 1 + i });
                }
            }
            int e = s.V.Count;
            foreach (var p in ring)
            {
                s.V.Add(new Vector3(p.x, p.y, Thick * 0.5f));
                s.V.Add(new Vector3(p.x, p.y, -Thick * 0.5f));
            }
            for (int i = 0; i < ring.Count; i++)
            {
                int a = e + i * 2, b = e + (i + 1) % ring.Count * 2;
                s.T.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }
            for (int i = 0; i < s.V.Count; i++)
            {
                s.C.Add(i >= e ? new Color(0.72f, 0.66f, 0.55f) : Paper);
                s.U.Add(uv);
            }
            s.Print(Back, 0, 0, Aspect * 0.955f, 0.965f, Color.white, false, true);
            if (c >= 0)
            {
                int su = c / 13, r = c % 13;
                bool red = su == 1 || su == 2;
                var ink = red ? Red : Ink;
                foreach (bool low in new[] { false, true })
                {
                    float k = low ? -1f : 1f;
                    s.Print(Rank(r), -k * 0.284f, k * 0.418f, 0.112f, 0.136f, ink, low);
                    s.Print(Suit(su), -k * 0.284f, k * 0.318f, 0.082f, 0.082f, ink, low);
                }
                if (r == 0)
                    s.Print(Suit(su), 0, 0, su == 0 ? 0.52f : 0.42f, su == 0 ? 0.52f : 0.42f, ink);
                else if (r < 10)
                    foreach (var p in Pips[r])
                        s.Print(Suit(su), p.x * Aspect * 0.5f, p.y * 0.5f, 0.150f, 0.150f, ink, p.y < -0.01f);
                else
                {
                    s.Print(Court(r, red), 0, 0, 0.435f, 0.435f * 1.4f * 1.18f, Color.white);
                    foreach (bool low in new[] { false, true })
                        s.Print(Suit(su), (low ? 1f : -1f) * 0.155f, (low ? -1f : 1f) * 0.285f, 0.092f, 0.092f, ink, low);
                }
            }
            var m = new Mesh { name = "big card " + c };
            m.SetVertices(s.V);
            m.SetColors(s.C);
            m.SetUVs(0, s.U);
            m.SetTriangles(s.T, 0);
            m.RecalculateBounds();
            return _faces[c] = m;
        }

        /// <summary>One card h metres tall, showing its back until <see cref="One.Set"/>.</summary>
        public sealed class One
        {
            public readonly Transform T;
            readonly MeshFilter _mf;
            readonly Renderer _r;
            readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
            float _lit = -1f;
            public int Card = -1;

            public One(Transform parent, string name, float h)
            {
                var g = new GameObject(name);
                T = g.transform;
                T.SetParent(parent, false);
                T.localScale = Vector3.one * h;
                _mf = g.AddComponent<MeshFilter>();
                _mf.sharedMesh = Face(-1);
                _r = g.AddComponent<MeshRenderer>();
                _r.sharedMaterial = Mat;
                _r.shadowCastingMode = ShadowCastingMode.Off;
                Lit(1f);
            }

            public void Set(int c)
            {
                if (c == Card)
                    return;
                Card = c;
                _mf.sharedMesh = Face(c);
            }

            public bool On
            {
                set
                {
                    if (T.gameObject.activeSelf != value)
                        T.gameObject.SetActive(value);
                }
            }

            /// <summary>How much light falls on it (1 = flat under its lamp; it dims as it turns edge-on).</summary>
            public void Lit(float k)
            {
                if (Mathf.Abs(k - _lit) < 0.004f)
                    return;
                _lit = k;
                k *= 0.80f;   // (the casino is drawn more than a stop up: full white would burn)
                _mpb.SetColor("_BaseColor", new Color(k, k * 0.98f, k * 0.93f, 1f));
                _r.SetPropertyBlock(_mpb);
            }
        }
    }
}
