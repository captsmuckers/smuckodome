using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using static SmuckoDome.Modes.TowerWars.RatMesh;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// What flies from a rig to its target, for both games: a potato, a coin, a jet of water, a lick of fire, a bolt. It leaves the rig's
    /// mouth when the rules say it fired and lands on the one they say it hit (it follows it), with the hit's sound and puff. Pooled; at most
    /// <see cref="Max"/> in the air, past that the hit is at once.
    /// </summary>
    public sealed class TwShots
    {
        public const int Max = 80;
        sealed class Shot
        {
            public MeshRenderer R = null!;
            public RatShot K;
            public Vector3 From, To;
            public int Id;
            public float T, Dur;
            public GdDict<string, object?> S = null!;
            public bool Landed;
        }
        readonly Transform _parent;
        readonly RatPests? _pests;
        readonly List<Shot> _live = new List<Shot>();
        readonly Dictionary<RatShot, Stack<Shot>> _spare = new Dictionary<RatShot, Stack<Shot>>();
        static readonly Dictionary<RatShot, Mesh> Meshes = new Dictionary<RatShot, Mesh>();

        public TwShots(Transform parent, RatPests? pests) { _parent = parent; _pests = pests; }
        public int Count => _live.Count;

        static Mesh Model(RatShot k)
        {
            if (Meshes.TryGetValue(k, out var m) && m != null)
                return m;
            var b = new RatMesh();
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            switch (k)
            {
                case RatShot.Spud: b.Ball(V(0, 0, 0), V(0.12f, 0.1f, 0.17f), C(0.75f, 0.55f, 0.32f), 7); break;
                case RatShot.Coin: b.Gloss = 0.9f; b.Turn(Vector3.zero, 3f); b.Cyl(V(-0.02f, 0, 0), V(0.02f, 0, 0), 0.12f, 0.12f, C(1f, 0.8f, 0.25f, 0.45f), 10); break;
                case RatShot.Nail: b.Cyl(V(0, 0, -0.2f), V(0, 0, 0.2f), 0.025f, 0.012f, C(0.9f, 0.93f, 1f, 0.5f), 5); break;
                case RatShot.Shrapnel: for (int i = 0; i < 5; i++) b.Spike(V(0, 0, 0), Quaternion.Euler(i * 72f, i * 50f, 0) * V(0, 0.17f, 0), 0.045f, C(0.85f, 0.88f, 0.95f, 0.3f), 4); break;
                case RatShot.Bag: b.Ball(V(0, 0, 0), V(0.17f, 0.12f, 0.17f), C(0.85f, 0.68f, 0.4f), 8); break;
                case RatShot.Goo: b.Ball(V(0, 0, 0), V(0.15f, 0.15f, 0.2f), C(0.7f, 0.6f, 0.25f, 0.3f), 8); b.Ball(V(0.05f, 0, -0.2f), 0.09f, C(0.7f, 0.6f, 0.25f, 0.3f), 6); break;
                case RatShot.Paint: b.Ball(V(0, 0, 0), V(0.13f, 0.13f, 0.18f), C(1f, 0.25f, 0.6f, 0.4f), 8); b.Ball(V(0.03f, 0, -0.2f), 0.08f, C(0.15f, 0.85f, 0.8f, 0.4f), 6); break;
                case RatShot.Oil: b.Ball(V(0, 0, 0), V(0.12f, 0.12f, 0.17f), C(1f, 0.6f, 0.1f, 0.8f), 7); b.Ball(V(0.06f, 0.02f, -0.17f), 0.075f, C(1f, 0.6f, 0.1f, 0.8f), 6); break;
                case RatShot.Fire: b.Ball(V(0, 0, 0), V(0.15f, 0.15f, 0.2f), C(1f, 0.62f, 0.12f, 1f), 8); b.Cyl(V(0, 0, -0.1f), V(0, 0, -0.5f), 0.13f, 0.005f, C(1f, 0.38f, 0.06f, 1f), 7); break;
                case RatShot.Ice: b.Spike(V(0, 0, -0.06f), V(0, 0, 0.3f), 0.09f, C(0.7f, 0.93f, 1f, 0.7f)); b.Spike(V(0, 0, -0.06f), V(0, 0, -0.15f), 0.09f, C(0.7f, 0.93f, 1f, 0.7f)); break;
                case RatShot.Gas: b.Ball(V(0, 0, 0), 0.19f, C(0.55f, 0.95f, 0.25f, 0.6f), 8); b.Ball(V(0.1f, 0.05f, -0.2f), 0.13f, C(0.45f, 0.8f, 0.2f, 0.5f), 7); break;
                case RatShot.Steam: b.Ball(V(0, 0, 0), V(0.14f, 0.14f, 0.24f), C(0.9f, 0.95f, 1f, 0.6f), 8); b.Ball(V(0, 0, -0.3f), V(0.1f, 0.1f, 0.18f), C(0.85f, 0.92f, 1f, 0.45f), 7); break;
                case RatShot.Arc:
                {
                    // (one long, from the origin along +z: stretched from the rig to the one it hits)
                    var p = new Vector3[8];
                    for (int i = 0; i < 8; i++) p[i] = V(i == 0 || i == 7 ? 0 : (i % 2 * 2 - 1) * 0.12f, i == 0 || i == 7 ? 0 : (i % 3 - 1) * 0.1f, i / 7f);
                    b.Tube(p, 0.035f, 0.03f, C(0.6f, 0.85f, 1f, 1f), 5);
                    break;
                }
                default: b.Cyl(V(0, 0, -0.45f), V(0, 0, 0.2f), 0.03f, 0.085f, C(0.35f, 0.7f, 1f, 0.4f), 7); b.Ball(V(0, 0, 0.2f), 0.1f, C(0.65f, 0.88f, 1f, 0.5f), 7); break;
            }
            return Meshes[k] = b.Done("shot " + k);
        }

        static bool Flies(RatShot k) => k != RatShot.None && k != RatShot.Snap && k != RatShot.Shove && k != RatShot.Clang;

        /// <summary>A shot of kind k from a rig's mouth at the one with this id, now seen at to; S: the rig's row (sound and puff).</summary>
        public void Fire(RatShot k, Vector3 from, int id, Vector3 to, GdDict<string, object?> S, double dur)
        {
            if (!Flies(k) || !SmuckoDome.Game.World.Build.Draws)
            {
                _live.Add(new Shot { K = RatShot.None, From = from, To = to, Id = id, Dur = Mathf.Min(0.12f, (float)dur), S = S });
                return;
            }
            Shot s;
            if (_spare.TryGetValue(k, out var st) && st.Count > 0)
                s = st.Pop();
            else
                s = new Shot { K = k, R = Put(_parent, Model(k), Vector3.zero, "shot", false) };
            s.From = from; s.To = to; s.Id = id; s.T = 0f; s.S = S; s.Landed = false;
            s.Dur = k == RatShot.Arc ? 0.14f : (float)dur;
            RatMesh.Set(s.R, new Vector4(0, 1, 0, k == RatShot.Coin ? 6f : 0f));
            s.R.enabled = true;
            _live.Add(s);
            Place(s, 0f);
        }

        void Place(Shot s, float t)
        {
            if (s.R == null)
                return;
            var tr = s.R.transform;
            if (s.K == RatShot.Arc)
            {
                var d = s.To - s.From;
                float w = 1f - t * 0.7f;
                tr.SetPositionAndRotation(s.From, d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity);
                tr.localScale = new Vector3(w * 1.6f, w * 1.6f, d.magnitude);
                return;
            }
            float lob = s.K == RatShot.Bag || s.K == RatShot.Goo ? 1.1f : s.K == RatShot.Spud || s.K == RatShot.Shrapnel || s.K == RatShot.Oil || s.K == RatShot.Paint ? 0.55f : s.K == RatShot.Gas ? 0.25f : 0.06f;
            Vector3 P(float u) => Vector3.Lerp(s.From, s.To, u) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * lob);
            var a = P(t);
            var dir = P(t + 0.05f) - P(t - 0.05f);
            tr.SetPositionAndRotation(a, dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity);
            tr.localScale = Vector3.one * (s.K == RatShot.Gas || s.K == RatShot.Steam ? 0.7f + t * 0.9f : 1.1f);
        }

        public void Frame(float dt)
        {
            for (int j = _live.Count - 1; j >= 0; j--)
            {
                var s = _live[j];
                s.T += dt;
                float t = s.T / Mathf.Max(0.01f, s.Dur);
                if (_pests?.At(s.Id) is Vector3 at)
                    s.To = at;   // (it walks on: the shot goes after it)
                if (!s.Landed && (t >= 1f || s.K == RatShot.Arc))
                {
                    s.Landed = true;
                    if (s.S.Count > 0)
                        TwSfx.Hit(s.To.ToGd(), s.S);
                }
                if (t >= 1f)
                {
                    if (s.R != null)
                    {
                        s.R.enabled = false;
                        if (!_spare.TryGetValue(s.K, out var st))
                            _spare[s.K] = st = new Stack<Shot>();
                        st.Push(s);
                    }
                    _live.RemoveAt(j);
                    continue;
                }
                Place(s, t);
            }
        }
    }
}
