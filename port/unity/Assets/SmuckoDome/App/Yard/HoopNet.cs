using UnityEngine;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// The net under the ring: knots on springs that give way to the basketballs as they're drawn on this machine, whoever threw them; nobody
    /// else needs to know and no ball ever does (the rules and the ball's body don't see it). Asleep while it hangs still.
    /// </summary>
    public sealed class HoopNet : MonoBehaviour
    {
        const int Cols = 14, Rows = 7;
        const float Deep = 0.56f, TopR = 0.485f, LowR = 0.185f, Cord = 0.0085f, BallR = 0.205f, Step = 1f / 240f;
        readonly Vector3[] _rest = new Vector3[Cols * Rows], _off = new Vector3[Cols * Rows], _vel = new Vector3[Cols * Rows], _next = new Vector3[Cols * Rows];
        readonly (int A, int B)[] _links = new (int, int)[Cols * (Rows - 1) * 2 + Cols];
        readonly Vector3[] _v, _n;
        readonly Vector3[] _was = new Vector3[8];
        Mesh _mesh = null!;
        float _left;
        bool _awake;
        float _flash = 9f;
        Light? _light;
        float _bright;
        Renderer? _lamps;
        MaterialPropertyBlock? _mpb;
        /// <summary>How far the furthest knot is from where it hangs (m).</summary>
        public float Swing { get; private set; }

        public HoopNet()
        {
            _v = new Vector3[_links.Length * 6];
            _n = new Vector3[_v.Length];
        }

        /// <summary>uv: the cord's colour in mat's picture.</summary>
        public void Weave(Material mat, Vector2 uv)
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    float k = r / (Rows - 1f), w = (c + (r % 2) * 0.5f) * Mathf.PI * 2f / Cols, rad = Mathf.Lerp(TopR, LowR, Mathf.Pow(k, 0.72f));
                    _rest[r * Cols + c] = new Vector3(Mathf.Cos(w) * rad, -0.012f - Deep * k, Mathf.Sin(w) * rad);
                }
            int n = 0;
            for (int r = 0; r + 1 < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int o = r % 2 == 0 ? Cols - 1 : 1;   // (an even row's knot hangs between the two half a step to either side of it)
                    _links[n++] = (r * Cols + c, (r + 1) * Cols + c);
                    _links[n++] = (r * Cols + c, (r + 1) * Cols + (c + o) % Cols);
                }
            for (int c = 0; c < Cols; c++)
                _links[n++] = ((Rows - 1) * Cols + c, (Rows - 1) * Cols + (c + 1) % Cols);
            var tr = new int[_links.Length * 18];
            var u = new Vector2[_v.Length];
            for (int i = 0; i < _links.Length; i++)
                for (int k = 0; k < 3; k++)
                {
                    int a = i * 6 + k, b = i * 6 + (k + 1) % 3, q = i * 18 + k * 6;
                    (tr[q], tr[q + 1], tr[q + 2], tr[q + 3], tr[q + 4], tr[q + 5]) = (a, b, a + 3, b, b + 3, a + 3);
                }
            for (int i = 0; i < u.Length; i++)
                u[i] = uv;
            _mesh = new Mesh { name = "yard net" };
            _mesh.MarkDynamic();
            Shape();
            _mesh.uv = u;
            _mesh.triangles = tr;
            _mesh.bounds = new Bounds(new Vector3(0, -Deep * 0.5f, 0), new Vector3(1.5f, 1.4f, 1.5f));
            var g = new GameObject("net");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The lamps over the board that greet a ball that goes in.</summary>
        public void Greet(Light? light, Renderer lamps)
        {
            _light = light;
            _bright = light != null ? light.intensity : 0f;
            _lamps = lamps;
            _mpb = new MaterialPropertyBlock();
        }

        /// <summary>One swell and out again (no flicker).</summary>
        void Glow(float dt)
        {
            if (_flash > 1f)
                return;
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            _flash += dt / (calm ? 2.4f : 0.9f);
            float k = _flash >= 1f ? 0f : Mathf.Sin(Mathf.PI * (calm ? _flash : Mathf.Sqrt(_flash)));
            if (_light != null)
                _light.intensity = _bright * (1f + (calm ? 0.25f : 0.7f) * k);
            if (_lamps != null)
            {
                _mpb!.SetColor("_BaseColor", new Color(3f, 1.9f, 0.85f) * (1f + (calm ? 0.6f : 2.5f) * k));
                _lamps.SetPropertyBlock(k > 0f ? _mpb : null);
            }
        }

        void OnDestroy()
        {
            if (_mesh != null)
                Destroy(_mesh);
        }

        void Shape()
        {
            for (int i = 0; i < _links.Length; i++)
            {
                var (a, b) = _links[i];
                Vector3 p = _rest[a] + _off[a], q = _rest[b] + _off[b], d = (q - p).normalized, s = Vector3.Cross(d, Vector3.Cross(d, new Vector3(p.x, 0.01f, p.z))).normalized, w = Vector3.Cross(d, s);
                for (int k = 0; k < 3; k++)
                {
                    float c = k * 2.0944f;
                    var o = s * Mathf.Cos(c) + w * Mathf.Sin(c);
                    _v[i * 6 + k] = p + o * Cord;
                    _v[i * 6 + 3 + k] = q + o * Cord;
                    _n[i * 6 + k] = _n[i * 6 + 3 + k] = o;
                }
            }
            _mesh.vertices = _v;
            _mesh.normals = _n;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f)
                return;
            Glow(dt);
            // where each ball is and was, about the ring (in its space)
            System.Span<Vector3> at = stackalloc Vector3[8], from = stackalloc Vector3[8];
            int n = 0, i = 0;
            foreach (var b in YardGamesLook.Balls)
            {
                if (i >= 8)
                    break;
                if (b == null)
                    continue;
                var p = transform.InverseTransformPoint(b.position);
                var w = _was[i];
                _was[i++] = p;
                if (p.y > 0.6f || p.y < -1.2f || p.x * p.x + p.z * p.z > 1.2f || (p - w).sqrMagnitude > 1f)   // (or it was put somewhere)
                    continue;
                if (w.y >= 0f && p.y < 0f && p.x * p.x + p.z * p.z < 0.16f)
                    _flash = _flash > 1f || !SmuckoDome.Game.Feel.Flashing.Reduced ? 0f : Mathf.Min(_flash, 1f - _flash);   // (calm: another one while it glows goes on from where it is)
                if (w.y >= -Deep - 0.1f && p.y < -Deep - 0.1f && p.x * p.x + p.z * p.z < 0.09f)   // (it's out at the bottom: the net snaps back up)
                    for (int k = Cols; k < _vel.Length; k++)
                        _vel[k] += Vector3.up * (2.6f * (k / Cols) / (Rows - 1f));
                (at[n], from[n]) = (p, w);
                n++;
            }
            if (n == 0 && !_awake)
                return;
            _left += dt;
            int steps = (int)(_left / Step);
            _left -= steps * Step;
            for (int s = 0; s < steps; s++)
            {
                float far = 0f;
                for (int k = Cols; k < _off.Length; k++)
                {
                    int r = k / Cols, c = k % Cols;
                    // its own weight takes it back; the cords pull it along with its neighbours
                    var mean = (_off[k - Cols] + (r + 1 < Rows ? _off[k + Cols] : _off[k]) + _off[r * Cols + (c + 1) % Cols] + _off[r * Cols + (c + Cols - 1) % Cols]) * 0.25f;
                    _vel[k] += (_off[k] * -70f + (mean - _off[k]) * 420f - _vel[k] * 5.5f) * Step;
                    var o = _off[k] + _vel[k] * Step;
                    for (int j = 0; j < n; j++)
                    {
                        var ball = Vector3.Lerp(from[j], at[j], (s + 1f) / steps);
                        var d = _rest[k] + o - ball;
                        float m = d.magnitude;
                        if (m >= BallR || m < 1e-4f)
                            continue;
                        o += d / m * (BallR - m);
                        var v = (at[j] - from[j]) / dt;
                        _vel[k] = Vector3.Lerp(_vel[k], Vector3.ClampMagnitude(v, 6f) * 0.55f + d / m * 0.8f, 0.25f);   // (dragged along)
                    }
                    _next[k] = Vector3.ClampMagnitude(o, 0.3f);
                    far = Mathf.Max(far, _next[k].sqrMagnitude + _vel[k].sqrMagnitude * 0.002f);
                }
                System.Array.Copy(_next, Cols, _off, Cols, _off.Length - Cols);
                Swing = Mathf.Sqrt(far);
            }
            _awake = n > 0 || Swing > 0.002f;
            if (steps > 0)
                Shape();
        }
    }
}
