using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Chunky little people and flags in one mesh, animated by Crowd.shader (port-only, the speedway): a stand of hundreds is a
    /// draw call or two, about 60 triangles a head. Unity space, local to the parent. Looks only.
    /// </summary>
    public sealed class CrowdMesh
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(), _own = new List<Vector3>(), _foot = new List<Vector3>(), _up = new List<Vector3>();
        readonly List<Color32> _c = new List<Color32>();
        readonly List<int> _t = new List<int>();
        Vector3 _at;
        float _me, _hop;
        Quaternion _turn = Quaternion.identity;

        public int People { get; private set; }

        static readonly Color[] Skins = { new Color(0.96f, 0.78f, 0.64f), new Color(0.87f, 0.64f, 0.47f), new Color(0.68f, 0.46f, 0.32f), new Color(0.44f, 0.29f, 0.2f), new Color(0.98f, 0.84f, 0.72f) };
        static readonly Color[] Hairs = { new Color(0.12f, 0.09f, 0.08f), new Color(0.35f, 0.2f, 0.1f), new Color(0.85f, 0.65f, 0.3f), new Color(0.6f, 0.25f, 0.12f), new Color(0.75f, 0.75f, 0.75f) };
        /// <summary>The fans' shirts and caps: the teams' colours, and plain ones.</summary>
        public static readonly Color[] Shirts = { new Color(0.85f, 0.1f, 0.12f), new Color(1f, 0.75f, 0.1f), new Color(0.1f, 0.35f, 0.8f), new Color(0.95f, 0.95f, 0.93f), new Color(0.1f, 0.6f, 0.4f),
            new Color(1f, 0.45f, 0.08f), new Color(0.15f, 0.15f, 0.2f), new Color(0.2f, 0.75f, 0.85f), new Color(0.6f, 0.2f, 0.65f), new Color(0.95f, 0.45f, 0.6f) };

        static float H(int i, int k) => RockMesh.Hash(i, k, 913);

        int Put(Vector3 p, Vector3 n, Color c, Vector3 up, float cloth = 0f)
        {
            _v.Add(_at + _turn * p);
            _n.Add(_turn * n);
            _c.Add(c);
            _own.Add(new Vector3(_me, _hop, cloth));
            _foot.Add(_at);
            _up.Add(_turn * up);
            return _v.Count - 1;
        }

        /// <summary>A bar of `sides` from a to b; ups: how far each end moves with the arms up.</summary>
        void Bar(Vector3 a, Vector3 b, float ra, float rb, Color c, int sides, Vector3 upA = default, Vector3 upB = default, bool lid = false)
        {
            var d = (b - a).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
            var y = Vector3.Cross(d, x);
            int i = _v.Count;
            for (int k = 0; k < sides; k++)
            {
                float t = (k + 0.5f) * Mathf.PI * 2f / sides;
                var o = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                Put(a + o * ra, o, c, upA);
                Put(b + o * rb, o, c, upB);
            }
            for (int k = 0; k < sides; k++)
            {
                int p = i + k * 2, q = i + (k + 1) % sides * 2;
                _t.Add(p); _t.Add(p + 1); _t.Add(q + 1);
                _t.Add(p); _t.Add(q + 1); _t.Add(q);
            }
            if (lid)
                for (int k = 1; k + 1 < sides; k++)
                {
                    _t.Add(i + 1); _t.Add(i + 1 + k * 2); _t.Add(i + 1 + (k + 1) * 2);
                }
        }

        /// <summary>One person with their feet at foot, facing face. seed picks everything about them; shirt and cap can be given
        /// (a crew's colours). prop: 0 nothing, 1 a flag held up. sit: on a seat (shorter).</summary>
        public void Person(Vector3 foot, Vector3 face, int seed, bool sit = true, Color? shirt = null, Color? cap = null, int prop = 0, bool still = false)
        {
            _at = foot;
            _turn = Quaternion.LookRotation(new Vector3(face.x, 0f, face.z)) * Quaternion.Euler(0f, (H(seed, 1) - 0.5f) * 30f, 0f);
            _me = H(seed, 2);
            _hop = still ? 0.25f : 1f;
            People++;
            float s = 0.92f + H(seed, 3) * 0.2f, legs = sit ? 0.35f : 0.8f;
            var skin = Skins[(int)(H(seed, 4) * Skins.Length)];
            var body = shirt ?? Shirts[(int)(H(seed, 5) * Shirts.Length)];
            var top = cap ?? (H(seed, 6) < 0.45f ? Shirts[(int)(H(seed, 7) * Shirts.Length)] : Hairs[(int)(H(seed, 7) * Hairs.Length)]);
            var trousers = new Color(0.2f, 0.24f, 0.36f) * (0.7f + 0.8f * H(seed, 8));
            if (!sit)
                Bar(new Vector3(0f, 0f, 0f), new Vector3(0f, legs * s, 0f), 0.15f * s, 0.2f * s, trousers, 5);
            float hip = legs * s, neck = hip + 0.62f * s;
            Bar(new Vector3(0f, hip, 0f), new Vector3(0f, neck, 0f), 0.25f * s, 0.2f * s, body, 6, default, default, true);
            // the head: a ball in two colours (hair or a cap over a face)
            float hr = 0.19f * s;
            var hc = new Vector3(0f, neck + hr * 0.9f, 0.02f);
            Bar(hc + Vector3.down * hr, hc, hr * 0.45f, hr, skin, 6);
            Bar(hc, hc + Vector3.up * hr * 0.45f, hr, hr * 0.9f, H(seed, 9) < 0.3f ? top : skin, 6);
            Bar(hc + Vector3.up * hr * 0.42f, hc + Vector3.up * hr, hr * 1.02f, hr * 0.45f, top, 6, default, default, true);
            // the arms: down in the lap, or up
            foreach (float side in new[] { -1f, 1f })
            {
                var sh = new Vector3(side * 0.24f * s, neck - 0.08f * s, 0f);
                var hand = sh + new Vector3(side * 0.05f, -0.34f * s, 0.24f * s);
                var high = sh + new Vector3(side * 0.16f, 0.5f * s, 0.08f);
                bool holds = prop == 1 && side > 0f;
                if (holds)
                    hand = high;
                Bar(sh, hand, 0.075f * s, 0.06f * s, H(seed, 10) < 0.6f ? body : skin, 4, default, high - hand);
                if (holds)
                {
                    var tip = high + Vector3.up * 0.75f;
                    Bar(high - Vector3.up * 0.15f, tip, 0.02f, 0.02f, Color.white, 3);
                    Cloth(tip, Vector3.right * 0.75f, 0.45f, Shirts[(int)(H(seed, 11) * Shirts.Length)], Shirts[(int)(H(seed, 12) * Shirts.Length)], 3);
                }
            }
        }

        /// <summary>A flag from the pole's tip (the frame of the last person or pole), `along` its fly, h deep, in two bands.</summary>
        void Cloth(Vector3 tip, Vector3 along, float h, Color a, Color b, int cols)
        {
            var n = Vector3.Cross(along.normalized, Vector3.up);
            for (int band = 0; band < 2; band++)
            {
                float y0 = -h * 0.5f * band, y1 = y0 - h * 0.5f;
                int i = _v.Count;
                for (int k = 0; k <= cols; k++)
                {
                    float u = (float)k / cols;
                    Put(tip + along * u + Vector3.up * y0, n, band == 0 ? a : b, default, u);
                    Put(tip + along * u + Vector3.up * y1, n, band == 0 ? a : b, default, u);
                }
                for (int k = 0; k < cols; k++)
                {
                    int p = i + k * 2;
                    _t.Add(p); _t.Add(p + 1); _t.Add(p + 3);
                    _t.Add(p); _t.Add(p + 3); _t.Add(p + 2);
                }
            }
        }

        /// <summary>A flag on a pole of its own, tall high, flying toward `along`.</summary>
        public void Flag(Vector3 foot, float tall, Vector3 along, float h, Color a, Color b, int seed, float pole = 0.05f)
        {
            _at = foot;
            _turn = Quaternion.identity;
            _me = H(seed, 2);
            _hop = 0f;
            Bar(Vector3.zero, Vector3.up * tall, pole, pole * 0.7f, new Color(0.85f, 0.85f, 0.88f), 5);
            Cloth(Vector3.up * (tall - 0.05f), along, h, a, b, 6);
        }

        static Material? _mat;

        public GameObject? Commit(Transform parent, string name)
        {
            if (_t.Count == 0 || !Build.Draws)
                return null;
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
            m.SetColors(_c);
            m.SetUVs(0, _own);
            m.SetUVs(1, _foot);
            m.SetUVs(2, _up);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(1.5f);   // (arms up, hops, flags)
            m.bounds = b;
            if (_mat == null)
                _mat = Resources.Load<Material>(Mats.Dir + "Crowd");
            return _mat == null ? null : RockMesh.Put(parent, name, m, _mat, false);
        }
    }
}
