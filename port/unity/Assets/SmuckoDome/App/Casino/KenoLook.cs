using System.Collections.Generic;
using UnityEngine;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// KENO's looks (2026-12-23): a brass wire cage of forty ivory balls that turns while the draw is on, a mouth under it, and a brass rail
    /// the drawn balls roll along to their places. The balls in the cage carry no numbers one could read: the draw is the server's, made
    /// when PLAY was pressed. Machine-local Unity space (+X to the player, +Z their right).
    /// </summary>
    internal sealed class KenoLook
    {
        const int N = 40, Seg = 10, Rings = 6, Per = (Seg + 1) * (Rings + 1);
        const float R = 0.235f, Br = 0.033f;
        /// <summary>The cage's middle, and its mouth.</summary>
        public static readonly Vector3 Cage = new Vector3(0.0f, 2.42f, 0.47f), Mouth = new Vector3(0.09f, 2.165f, 0.47f);
        /// <summary>A drawn ball's run: down out of the mouth, then along the rail.</summary>
        public const float Drop = 0.12f, Run = 0.36f;

        readonly Transform _turn;
        readonly Mesh _balls;
        readonly Vector3[] _p = new Vector3[N], _was = new Vector3[N], _v = new Vector3[N * Per], _unit = new Vector3[Per];
        readonly bool[] _in = new bool[N];
        float _spin, _angle, _acc, _quiet = 9f;
        int _out;
        bool _on;

        public KenoLook(Transform m, Vector3 first, Vector3 last)
        {
            var p = new WingPile();
            var brass = WingMats.Brass;
            // the rail the balls come to rest on: a trough with a lip, brackets, a stop at each end
            float y = first.y - 0.066f, x = first.x, z0 = first.z - 0.085f, z1 = last.z + 0.085f;
            foreach (float s in new[] { -1f, 1f })
                p.Rod(brass, new Vector3(x + s * 0.030f, y + 0.008f, z0), new Vector3(x + s * 0.030f, y + 0.008f, z1), 0.0065f, 0.0065f, Color.white, 10, true);
            for (int i = 0; i <= 5; i++)
            {
                float z = Mathf.Lerp(z0 + 0.02f, z1 - 0.02f, i / 5f);
                p.Tube(brass, new[] { new Vector3(x + 0.030f, y + 0.004f, z), new Vector3(x + 0.012f, y - 0.018f, z), new Vector3(x - 0.012f, y - 0.018f, z), new Vector3(x - 0.030f, y + 0.004f, z) }, 0.005f, Color.white, 6);
                p.Rod(brass, new Vector3(x, y - 0.018f, z), new Vector3(0.03f, y - 0.035f, z), 0.006f, 0.008f, Color.white, 8);
            }
            foreach (float z in new[] { z0, z1 })
                p.Ball(brass, 0.017f, new Vector3(x, y + 0.012f, z), Color.white, new Vector3(2.1f, 1f, 0.6f), 12);
            // the cage's stand: two arms with bearings, the mouth's funnel and its spout
            foreach (float s in new[] { -1f, 1f })
            {
                var hub = Cage + new Vector3(0, 0, s * (R + 0.022f));
                p.Rod(brass, hub - new Vector3(0, 0, 0.012f), hub + new Vector3(0, 0, 0.012f), 0.024f, 0.024f, Color.white, 16);
                p.Tube(brass, new[] { hub, hub + new Vector3(-0.06f, -0.05f, s * 0.004f), hub + new Vector3(-0.16f, -0.10f, s * 0.004f), hub + new Vector3(-0.27f, -0.12f, s * 0.004f) }, 0.011f, Color.white, 10);
            }
            p.Lathe(brass, new[] { new V2(0.075f, 0.085f), new V2(0.080f, 0.088f), new V2(0.052f, 0.040f), new V2(0.047f, 0.0f), new V2(0.047f, -0.030f), new V2(0.043f, -0.030f), new V2(0.043f, 0.0f), new V2(0.070f, 0.080f) }, Mouth - new Vector3(0.03f, 0, 0), Color.white, Quaternion.Euler(0, 0, 14f), 20);
            p.Pool(WingMats.Glow, new Vector3(-0.285f, Cage.y, Cage.z), new Vector3(0, 0, 0.27f), new Vector3(0, 0.27f, 0), new Color(1f, 0.62f, 0.25f, 0.16f), 24);
            p.Put(m, "keno rail");
            // the cage itself: ribs from hub to hub, three hoops
            var c = new WingPile();
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var path = new List<Vector3>();
                for (int k = 0; k <= 18; k++)
                {
                    float b = Mathf.Lerp(4f, 176f, k / 18f) * Mathf.Deg2Rad;
                    path.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a) * Mathf.Sin(b), -Mathf.Cos(b)) * (R + 0.006f));
                }
                c.Tube(brass, path, 0.0034f, Color.white, 6);
            }
            foreach (float z in new[] { -0.55f, 0f, 0.55f })
            {
                var path = new List<Vector3>();
                float q = Mathf.Sqrt(1f - z * z);
                for (int k = 0; k <= 32; k++)
                    path.Add(new Vector3(Mathf.Cos(k * Mathf.PI / 16f) * q, Mathf.Sin(k * Mathf.PI / 16f) * q, z) * (R + 0.006f));
                c.Tube(brass, path, z == 0f ? 0.0055f : 0.0036f, Color.white, 6);
            }
            foreach (float s in new[] { -1f, 1f })
                c.Lathe(brass, new[] { new V2(0.034f, -0.006f), new V2(0.030f, 0.006f), new V2(0, 0.010f) }, new Vector3(0, 0, s * R), Color.white, Quaternion.Euler(s * 90f, 0, 0), 16);
            _turn = c.Put(m, "keno cage").transform;
            _turn.localPosition = Cage;
            // the balls
            int u = 0;
            for (int i = 0; i <= Rings; i++)
                for (int k = 0; k <= Seg; k++)
                {
                    float b = -Mathf.PI * 0.5f + i * Mathf.PI / Rings, a = k * Mathf.PI * 2f / Seg;
                    _unit[u++] = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
                }
            var n = new Vector3[N * Per];
            var t = new List<int>();
            for (int j = 0; j < N; j++)
            {
                System.Array.Copy(_unit, 0, n, j * Per, Per);
                for (int i = 0; i < Rings; i++)
                    for (int k = 0; k < Seg; k++)
                    {
                        int q = j * Per + i * (Seg + 1) + k, w = q + Seg + 1;
                        t.AddRange(new[] { q, w, w + 1, q, w + 1, q + 1 });
                    }
            }
            _balls = new Mesh { name = "keno balls" };
            _balls.MarkDynamic();
            _balls.vertices = _v;
            _balls.normals = n;
            _balls.SetTriangles(t, 0);
            var g = new GameObject("keno balls");
            g.transform.SetParent(m, false);
            g.transform.localPosition = Cage;
            g.AddComponent<MeshFilter>().sharedMesh = _balls;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Ivory;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _balls.bounds = new Bounds(Vector3.zero, Vector3.one * R * 2.2f);
            for (int i = 0; i < N; i++)
            {
                _in[i] = true;
                float a = i * 2.4f, h = 1f - 2f * (i + 0.5f) / N;
                _p[i] = _was[i] = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1f - h * h), h, Mathf.Sin(a) * Mathf.Sqrt(1f - h * h)) * (R * 0.72f);
            }
            for (int i = 0; i < 160; i++)
                Sub(1f / 120f);
            Fill();
            WingMats.Lamp(m, new Vector3(0.10f, 2.655f, 0.47f), new Color(1f, 0.80f, 0.55f), 0.16f, 0.50f);
        }

        static Material? _ivory;
        public static Material Ivory
        {
            get
            {
                if (_ivory != null)
                    return _ivory;
                _ivory = SmuckoDome.Game.World.Mats.Glowing(new Color(0.86f, 0.79f, 0.64f), new Color(0.050f, 0.043f, 0.030f), "keno ivory");
                _ivory.SetFloat("_Smoothness", 0.88f);
                return _ivory;
            }
        }

        /// <summary>Where a drawn ball is t seconds after it left the mouth, and how far it has rolled round (degrees, 0 = its number upright).</summary>
        public static Vector3 Path(Vector3 rest, float t, float r, out float roll)
        {
            var land = new Vector3(rest.x, rest.y, Mouth.z);
            if (t < Drop)
            {
                float u = t / Drop;
                roll = (land.z - rest.z) / r * Mathf.Rad2Deg;
                return new Vector3(Mathf.Lerp(Mouth.x, land.x, u), Mathf.Lerp(Mouth.y, land.y, u * u), land.z);
            }
            float k = Mathf.Clamp01((t - Drop) / (Run - Drop)), e = 1f - (1f - k) * (1f - k);
            float z = Mathf.Lerp(land.z, rest.z, e);
            roll = (z - rest.z) / r * Mathf.Rad2Deg;
            return new Vector3(rest.x, rest.y, z);
        }

        /// <summary>One drawn frame. on: a draw is playing; shown: balls out so far.</summary>
        public void Tick(double dt, bool on, int shown)
        {
            float d = Mathf.Min((float)dt, 0.1f);
            if (on && !_on)
            {
                // the last draw's balls go back in at the top
                for (int i = 0, k = 0; i < N; i++)
                    if (!_in[i])
                    {
                        _in[i] = true;
                        _p[i] = _was[i] = new Vector3((k % 3 - 1) * 0.07f, 0.14f - 0.03f * (k / 3), (k % 2 - 0.5f) * 0.08f);
                        k++;
                    }
                _out = 0;
            }
            _on = on;
            while (on && _out < shown)
            {
                // the lowest one is out
                int low = -1;
                for (int i = 0; i < N; i++)
                    if (_in[i] && (low < 0 || _p[i].y < _p[low].y))
                        low = i;
                if (low >= 0)
                    _in[low] = false;
                _out++;
            }
            bool turning = on && shown < 10;
            _spin = Mathf.MoveTowards(_spin, turning ? 2.9f : 0f, (turning ? 7f : 3.2f) * d);
            _quiet = _spin > 0.01f ? 0f : _quiet + d;
            if (_quiet > 1.4f)
                return;   // (they lie still)
            _angle = Mathf.Repeat(_angle + _spin * d, Mathf.PI * 2f);
            _turn.localRotation = Quaternion.Euler(0, 0, _angle * Mathf.Rad2Deg);
            _acc += d;
            const float H = 1f / 120f;
            while (_acc >= H)
            {
                _acc -= H;
                Sub(H);
            }
            Fill();
        }

        void Sub(float h)
        {
            const float inner = R - Br;
            float damp = _quiet > 0.6f ? 0.90f : 0.996f;
            for (int i = 0; i < N; i++)
            {
                if (!_in[i])
                    continue;
                var v = (_p[i] - _was[i]) * damp;
                _was[i] = _p[i];
                // the ribs take along what leans on them
                if (_p[i].sqrMagnitude > (inner - 0.012f) * (inner - 0.012f))
                    v = Vector3.Lerp(v, new Vector3(-_p[i].y, _p[i].x, 0) * (_spin * h), 0.16f);
                _p[i] += v + Vector3.down * (9.0f * h * h);
            }
            for (int it = 0; it < 3; it++)
            {
                for (int i = 0; i < N; i++)
                {
                    if (!_in[i])
                        continue;
                    for (int k = i + 1; k < N; k++)
                    {
                        if (!_in[k])
                            continue;
                        var d = _p[k] - _p[i];
                        float q = d.sqrMagnitude;
                        if (q >= Br * Br * 4f || q < 1e-9f)
                            continue;
                        float l = Mathf.Sqrt(q);
                        d *= (Br * 2f - l) * 0.5f / l;
                        _p[i] -= d;
                        _p[k] += d;
                    }
                }
                for (int i = 0; i < N; i++)
                    if (_in[i] && _p[i].sqrMagnitude > inner * inner)
                        _p[i] = _p[i].normalized * inner;
            }
        }

        void Fill()
        {
            float back = _acc * 120f - 1f;   // (between two steps: even at any picture rate)
            for (int j = 0; j < N; j++)
            {
                var c = _p[j] + (_p[j] - _was[j]) * back;
                float r = _in[j] ? Br : 0f;
                for (int k = 0; k < Per; k++)
                    _v[j * Per + k] = c + _unit[k] * r;
            }
            _balls.vertices = _v;
        }
    }
}
