using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Liquid running from a spout or a bottle's mouth into a glass (2026-12-21, the owner: "have beer/alcohol flowing when she's pouring"): one
    /// thin body of it, falling as liquid does, thinner as it falls, its front and its end falling too; and the sound of it filling. A pure
    /// function of the pour's own clock: every screen shows the same, whenever it joined. Nothing else: no drops, no mist.
    /// </summary>
    public sealed class PourStream
    {
        const int Rings = 14, Sides = 8;
        const float G = 9.8f;
        readonly GameObject _go;
        readonly Mesh _mesh;
        readonly Vector3[] _v = new Vector3[Rings * Sides], _n = new Vector3[Rings * Sides];
        AudioSource? _sound;
        static AudioClip? _clip;

        public PourStream(Transform parent, Color c)
        {
            _go = new GameObject("pour");
            _go.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "pour" };
            _mesh.MarkDynamic();
            var t = new int[(Rings - 1) * Sides * 6];
            int k = 0;
            for (int r = 0; r < Rings - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides, d = a + Sides, e = b + Sides;
                    t[k++] = a; t[k++] = b; t[k++] = d;
                    t[k++] = b; t[k++] = e; t[k++] = d;
                }
            _mesh.vertices = _v;
            _mesh.normals = _n;
            _mesh.triangles = t;
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = _go.AddComponent<MeshRenderer>();
            var m = Mats.Lit(c, "pour_" + ColorUtility.ToHtmlStringRGBA(c));
            m.SetFloat("_Smoothness", 0.85f);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _go.SetActive(false);
        }

        /// <summary>From the mouth to the liquid's top (world); way: how it leaves the mouth (m/s, along the ground); since: seconds since it began,
        /// ended: seconds since it stopped (below 0: still running); full: how full the glass is (its sound).</summary>
        public void Show(Vector3 mouth, float top, Vector3 way, float radius, float since, float ended, float full)
        {
            float drop = Mathf.Max(0.004f, mouth.y - top), v0 = 0.35f;
            float fall = (-v0 + Mathf.Sqrt(v0 * v0 + 2f * G * drop)) / G;   // (s, mouth to glass)
            float a = Mathf.Max(0f, ended), b = Mathf.Min(fall, since);
            bool on = since > 0f && a < b;
            _go.SetActive(on);
            Sound(on && since >= fall ? 1f : 0f, full, new Vector3(mouth.x, top, mouth.z));
            if (!on)
                return;
            _go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var up = Vector3.up;
            for (int r = 0; r < Rings; r++)
            {
                float t = Mathf.Lerp(a, b, r / (Rings - 1f)), vy = v0 + G * t;
                var p = mouth + way * t - up * (v0 * t + 0.5f * G * t * t);
                var d = (way - up * vy).normalized;
                var x = Vector3.Cross(d, Vector3.forward).normalized;
                var y = Vector3.Cross(d, x);
                // (the same amount goes by everywhere: faster is thinner)
                float rad = radius * Mathf.Sqrt(v0 / vy) * (1f + 0.05f * Mathf.Sin(t * 90f - since * (SmuckoDome.Game.Feel.Flashing.Reduced ? 3f : 40f)));
                if (r == 0 && ended > 0f || r == Rings - 1 && since < fall)
                    rad *= 0.35f;
                for (int s = 0; s < Sides; s++)
                {
                    float q = s * Mathf.PI * 2f / Sides;
                    var o = x * Mathf.Cos(q) + y * Mathf.Sin(q);
                    _v[r * Sides + s] = p + o * rad;
                    _n[r * Sides + s] = o;
                }
            }
            _mesh.vertices = _v;
            _mesh.normals = _n;
            _mesh.RecalculateBounds();
        }

        void Sound(float want, float full, Vector3 at)
        {
            if (_sound == null)
            {
                if (want <= 0f || Application.isBatchMode)
                    return;
                var g = new GameObject("pour_sound");
                g.transform.SetParent(_go.transform.parent, false);
                _sound = SmuckoDome.Game.Audio.AudioSystem.LoopClip(g, _clip ??= Make(), 5f);
                if (_sound == null)
                    return;
                _sound.volume = 0f;
            }
            _sound.transform.position = at;
            _sound.volume = Mathf.MoveTowards(_sound.volume, want * 0.32f, Time.deltaTime * 4f);
            _sound.pitch = Mathf.Lerp(0.85f, 1.35f, full);   // (the higher it stands, the higher it sings)
        }

        /// <summary>Two seconds of a thin stream into a glass: soft noise with small bubbles ringing in it; its end runs into its start.</summary>
        static AudioClip Make()
        {
            const int Rate = 44100, N = Rate * 2;
            var x = new float[N];
            var rng = new System.Random(5);
            float lo = 0f, hi = 0f;
            for (int i = 0; i < N; i++)
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                lo += (w - lo) * 0.16f;
                hi += (lo - hi) * 0.03f;
                x[i] = (lo - hi) * 0.22f;
            }
            for (int k = 0; k < 150; k++)
            {
                int at = rng.Next(N);
                float f = 480f + 900f * (float)rng.NextDouble(), amp = 0.03f + 0.07f * (float)rng.NextDouble(), len = 0.012f + 0.03f * (float)rng.NextDouble();
                for (int i = 0; i < len * 5f * Rate; i++)
                {
                    float t = i / (float)Rate;
                    x[(at + i) % N] += amp * Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t / len) * Mathf.Sin(2f * Mathf.PI * (f + f * 2.2f * t) * t);
                }
            }
            for (int i = 0; i < 2000; i++)
                x[N - 2000 + i] = Mathf.Lerp(x[N - 2000 + i], x[0], i / 2000f);
            var c = AudioClip.Create("pour", N, 1, Rate, false);
            c.SetData(x, 0);
            return c;
        }

        public void Gone()
        {
            if (_sound != null)
                Object.Destroy(_sound.gameObject);
            if (_go != null)
                Object.Destroy(_go);
        }
    }
}
