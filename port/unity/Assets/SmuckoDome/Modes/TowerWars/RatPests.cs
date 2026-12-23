using System;
using System.Collections.Generic;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// The vermin as this peer sees them, for both games: the server says 8 or 10 times a second where each one is; here they walk between
    /// those places on a clock of their own, a step and a bit behind, so that they move evenly at any frame rate, on the host and on a joined
    /// player's screen alike (<see cref="Packet"/>, <see cref="Say"/>, <see cref="Frame"/>). Turning, legs, wheels and the bar over the
    /// wounded come from the way walked. Positions out of here are what is seen: rigs aim and shots land there.
    /// </summary>
    public sealed class RatPests
    {
        sealed class Pest
        {
            public Transform Root = null!, Body = null!;
            public MeshRenderer R = null!, Bar = null!, Shade = null!;
            public VerminLook L = null!;
            public int Lane, N;
            public readonly double[] T = new double[4];
            public readonly Vector3[] P = new Vector3[4];
            public Vector3 At;
            public float Hp = 1f, BarHp = 1f, Beat, Walk, Yaw, YawV, Cold, Hit, HitWait, HopT, HopLen;
            public Vector3 HopFrom;
            public bool Slow, Boss, Seen, Fresh = true;
            public float Gone = -1f;
            public bool Died;
        }

        readonly Transform _parent;
        readonly double _step;
        readonly float _jump, _size;
        readonly Dictionary<int, Pest> _all = new Dictionary<int, Pest>();
        readonly List<Pest> _going = new List<Pest>();
        double _clk, _pkt = -1.0, _arrived = -1.0;

        /// <param name="step">Seconds between the server's packets.</param>
        /// <param name="jump">Further than this in one step: thrown (an arc), not walked.</param>
        public RatPests(Transform parent, double step, float jump, float size) { _parent = parent; _step = step; _jump = jump; _size = size * 1.22f; }   // (they are small from up there)

        /// <summary>A packet came: its place on the walkers' clock (steady, whatever the network does).</summary>
        public void Packet()
        {
            if (_arrived >= 0.0 && _clk - _arrived < _step * 0.35)
                return;   // (the same step, cut in two)
            _arrived = _clk;
            double due = _pkt + _step, off = _clk - due;
            _pkt = _pkt < 0.0 || Math.Abs(off) > _step * 3.0 ? _clk : due + off * 0.1;
        }

        public bool Has(int id) => _all.ContainsKey(id);

        /// <summary>One of them, as the packet has it: where (Godot metres; y the server's own height), health 0..1.</summary>
        public void Say(int id, string kind, int lane, Vec3 pos, float hp, bool slow, bool boss)
        {
            var u = pos.ToUnity();
            if (!_all.TryGetValue(id, out var p))
            {
                p = new Pest { L = RatVermin.Get(kind), Boss = boss };
                p.Root = new GameObject("Pest" + id).transform;
                p.Root.SetParent(_parent, false);
                p.Root.localScale = Vector3.one * _size;
                p.R = RatMesh.Put(p.Root, p.L.Mesh, new Vector3(0, p.L.Air, 0), "body");
                p.Body = p.R.transform;
                p.Bar = RatMesh.Put(p.Root, RatMesh.BarQuad, new Vector3(0, p.L.Air + p.L.Top + 0.22f, 0), "bar", false, RatMesh.BarMat);
                p.Bar.transform.localScale = new Vector3(boss ? 1.9f : Mathf.Clamp(p.L.Length * 0.75f, 0.7f, 1.4f), boss ? 0.24f : 0.17f, 1f);
                p.Bar.enabled = false;
                p.Shade = RatMesh.Put(p.Root, RatMesh.Shade, new Vector3(0, 0.075f, 0), "shade", false, RatMesh.ShadeMat);
                float w = p.L.Length * (p.L.Air > 0f ? 0.75f : 1f);
                p.Shade.transform.localScale = new Vector3(p.L.Air > 0f ? w : w * 0.7f, 1f, w * 1.1f);
                p.At = u;
                p.Yaw = 180f;   // (they come in at the top and go down the alley)
                p.Root.localPosition = u;
                _all[id] = p;
            }
            if (p.N > 0 && Math.Abs(p.T[p.N - 1] - _pkt) < 1e-6)
                p.N--;
            else if (p.N == 4)
            {
                for (int i = 0; i < 3; i++) { p.T[i] = p.T[i + 1]; p.P[i] = p.P[i + 1]; }
                p.N = 3;
            }
            if (p.N > 0 && (Flat(u) - Flat(p.P[p.N - 1])).magnitude > _jump)
            {
                p.HopFrom = p.At;   // (a mattress, a plough: it flies there)
                p.HopT = 0f;
                p.HopLen = 0.45f;
                p.N = 0;
            }
            p.T[p.N] = _pkt;
            p.P[p.N] = u;
            p.N++;
            if (hp < p.Hp - 0.06f && p.HitWait <= 0f) { p.Hit = 1f; p.HitWait = 0.6f; }
            p.Hp = hp;
            p.Slow = slow;
            p.Lane = lane;
        }

        /// <summary>It's gone: dead (it tips over) or through the door.</summary>
        public void Gone(int id, bool died)
        {
            if (!_all.TryGetValue(id, out var p))
                return;
            _all.Remove(id);
            p.Gone = 0f;
            p.Died = died;
            p.Bar.enabled = false;
            _going.Add(p);
        }

        /// <summary>Where one is seen (Unity metres; the middle of its body), or null.</summary>
        public Vector3? At(int id) => _all.TryGetValue(id, out var p) ? Mid(p) : (Vector3?)null;
        static Vector3 Mid(Pest p) => p.Root.position + new Vector3(0, p.L.Air + p.L.Top * 0.45f + p.Body.localPosition.y - p.L.Air, 0);

        /// <summary>The nearest one in reach (-1: none).</summary>
        public int Nearest(int lane, Vector3 from, float reach, bool air, bool ground)
        {
            int best = -1;
            float bd = reach * reach;
            foreach (var kv in _all)
            {
                var p = kv.Value;
                if (p.Lane != lane || (p.L.Air > 0f ? !air : !ground))
                    continue;
                float d = Flat(p.At - from).sqrMagnitude;
                if (d < bd) { bd = d; best = kv.Key; }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        public void Frame(float dt)
        {
            _clk += dt;
            double now = _clk - _step * 1.35;
            foreach (var p in _all.Values)
                Walk(p, now, dt);
            for (int i = _going.Count - 1; i >= 0; i--)
            {
                var p = _going[i];
                p.Gone += dt / (p.Died ? 0.55f : 0.2f);
                if (p.Gone >= 1f || p.Root == null)
                {
                    if (p.Root != null)
                        UnityEngine.Object.Destroy(p.Root.gameObject);
                    _going.RemoveAt(i);
                    continue;
                }
                if (p.Died)
                {
                    float over = Mathf.SmoothStep(0f, 1f, p.Gone * 2.2f), sink = Mathf.Clamp01(p.Gone * 1.8f - 0.8f);
                    p.Body.localRotation = Quaternion.Euler(0, 0, over * 100f);
                    p.Body.localPosition = new Vector3(0, p.L.Air * (1f - over) + 0.22f * over - sink * 0.5f, 0);
                    p.Shade.enabled = p.Gone < 0.6f;
                }
                else
                    p.Root.localScale = Vector3.one * (_size * (1f - p.Gone));
            }
        }

        void Walk(Pest p, double now, float dt)
        {
            Vector3 to;
            if (p.N == 1 || now <= p.T[0])
                to = p.P[0];
            else
            {
                int i = p.N - 2;
                while (i > 0 && now < p.T[i])
                    i--;
                double span = Math.Max(1e-4, p.T[i + 1] - p.T[i]);
                to = Vector3.LerpUnclamped(p.P[i], p.P[i + 1], (float)Math.Min(1.4, (now - p.T[i]) / span));   // (a packet late: a little further the same way)
            }
            var was = p.At;
            if (p.Fresh) { p.At = to; p.Fresh = false; was = to; }
            float up = 0f;
            if (p.HopLen > 0f)
            {
                p.HopT += dt;
                float u = p.HopT / p.HopLen;
                if (u >= 1f) p.HopLen = 0f;
                else up = Mathf.Sin(u * Mathf.PI) * 1.1f;
                p.At = Vector3.Lerp(p.HopFrom, to, Mathf.Clamp01(u));
                was = p.At;
            }
            else
                p.At = Vector3.Lerp(p.At, to, 1f - Mathf.Exp(-dt * 16f));   // (the packets round to centimetres: this takes the edges off)
            var way = Flat(p.At - was);
            float len = way.magnitude, v = dt > 1e-5f ? len / dt : 0f;
            if (v > 0.12f && p.HopLen <= 0f)
                p.Yaw = Mathf.SmoothDampAngle(p.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, ref p.YawV, 0.1f, 720f, dt);
            p.Walk = Mathf.MoveTowards(p.Walk, Mathf.Clamp01(v / 0.35f), dt * 6f);
            p.Beat += len / _size * Mathf.PI * 2f / p.L.Stride;
            p.Root.localPosition = new Vector3(p.At.x, 0f, p.At.z);
            p.Root.localRotation = Quaternion.Euler(0, p.Yaw, 0);
            float hop = p.L.Hop > 0f ? Mathf.Abs(Mathf.Sin(p.Beat * 0.5f)) * p.L.Hop * p.Walk : 0f;
            float fly = p.L.Air > 0f ? Mathf.Sin((float)_clk * 1.7f + p.Lane + p.Root.GetHashCode() % 7) * 0.08f : p.At.y;
            p.Body.localPosition = new Vector3(0, p.L.Air + hop + up + fly, 0);
            p.Body.localRotation = Quaternion.Euler(p.L.Air > 0f ? 4f * p.Walk : 0f, 0, Mathf.Sin(p.Beat) * p.L.Waddle * p.Walk);
            p.HitWait -= dt;
            p.Hit = Mathf.MoveTowards(p.Hit, 0f, dt * 4f);
            p.Cold = Mathf.MoveTowards(p.Cold, p.Slow ? 0.4f : 0f, dt * 4f);
            RatMesh.Set(p.R, new Vector4(p.Beat, p.Walk, p.Hit, p.L.Idle), new Color(0.55f, 0.85f, 1.5f, p.Cold));
            bool bar = p.Boss || p.Hp < 0.985f;
            p.BarHp = Mathf.MoveTowards(p.BarHp, p.Hp, dt * 1.5f);
            if (p.Bar.enabled != bar)
                p.Bar.enabled = bar;
            if (bar)
                RatMesh.Set(p.Bar, new Vector4(p.BarHp, 0, 0, 0));
        }

        public void Clear()
        {
            foreach (var p in _all.Values)
                if (p.Root != null)
                    UnityEngine.Object.Destroy(p.Root.gameObject);
            foreach (var p in _going)
                if (p.Root != null)
                    UnityEngine.Object.Destroy(p.Root.gameObject);
            _all.Clear();
            _going.Clear();
        }
    }
}
