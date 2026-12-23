using System;
using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// How everybody sees that somebody has had a few (2026-12-22, the owner: "I like the concept", but not as typed marks over the head): on the
    /// body (cheeks, eyelids, a sway, a stagger) and as small lit pictures by the head. Drawn only: the avatar's own bones after its
    /// pose is on them. The player's body, hull, aim, view and controls know nothing of it.
    /// </summary>
    [DefaultExecutionOrder(970)]   // (after AvatarSkin 900 and PlayPose 960)
    public sealed class DrunkLook : MonoBehaviour
    {
        AvatarSkin _skin = null!;
        /// <summary>0 sober, 1 tipsy, 2 buzzed, 3 wasted, 4 asleep.</summary>
        public int Level;
        /// <summary>This screen's own player.</summary>
        public bool Mine;
        readonly float[] _w = new float[5];
        float _t, _still = 1f;
        Vector3 _last;

        public static DrunkLook? On(Component player)
        {
            var x = player.GetComponentInChildren<DrunkLook>();
            if (x != null)
                return x;
            var s = player.GetComponentInChildren<AvatarSkin>();
            if (s == null)
                return null;
            x = s.gameObject.AddComponent<DrunkLook>();
            x._skin = s;
            x._t = (s.GetInstanceID() & 1023) * 0.37f;
            x._last = s.transform.position;
            return x;
        }

        static float Smooth(float x) => x <= 0f ? 0f : x >= 1f ? 1f : x * x * (3f - 2f * x);
        Transform? B(HumanBodyBones b) => _skin.Bone(b);
        float Of(params float[] v) { float s = 0f; for (int i = 1; i < 5; i++) s += Smooth(_w[i]) * v[i - 1]; return s; }
        /// <summary>How much of the sway is let through: none over a cue or with a dart in hand, little with something held or on a seat (the hands
        /// must stay where they are).</summary>
        float _calm = 1f;
        PlayerBody? _body;
        PlayPose? _play;

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Face;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Face;

        void LateUpdate()
        {
            if (_skin == null)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            _t += dt;
            for (int i = 0; i < 5; i++)
                _w[i] = Mathf.MoveTowards(_w[i], i == Level ? 1f : 0f, dt / (Level == 4 && i < 4 ? 0.3f : Level == 4 || i == 4 ? 0.8f : 1.2f));
            var p = _skin.transform.position;
            var v = p - _last;
            v.y = 0f;
            _last = p;
            _still = Mathf.MoveTowards(_still, dt > 0f && v.magnitude / dt > 0.35f || _skin.SitDrop > 0.01f || Level == 4 ? 0f : 1f, dt * 4f);
            if (_body == null)
                _body = _skin.GetComponentInParent<PlayerBody>();
            if (_play == null && _body != null)
                _play = _body.GetComponent<PlayPose>();
            bool playing = _play != null && _play.Weight > 0f;
            _calm = Mathf.MoveTowards(_calm, playing ? 0f : _body != null && _body.AnimFlags.Grab ? 0.2f : _skin.SitDrop > 0.01f ? 0.4f : 1f, dt * 4f);
            Jolt(dt);
            Sway();
            Breathe(dt);
            Face();
            Pictures();
        }

        // ------------------------------------------------------------------ the body

        void Sway()
        {
            Transform? hips = B(HumanBodyBones.Hips), neck = B(HumanBodyBones.Neck), head = B(HumanBodyBones.Head);
            if (hips == null || head == null)
                return;
            float a = 0.75f * Mathf.Sin(_t * 1.15f) + 0.35f * Mathf.Sin(_t * 1.93f + 1.2f), b = 0.7f * Mathf.Sin(_t * 0.87f + 2.1f) + 0.4f * Mathf.Sin(_t * 1.61f), c = Mathf.Sin(_t * 0.71f + 0.6f);
            Flat(out var fwd, out var right);
            // a step to catch it, now and then, when it's bad: out, the weight after it, and back
            float cyc = _t / 2.7f, u = cyc - Mathf.Floor(cyc), side = ((int)Mathf.Floor(cyc) & 1) == 0 ? 1f : -1f, bad = Of(0f, 0.25f, 1f, 0f) * Smooth(_still) * _calm;
            float outN = Smooth(u / 0.16f) * (1f - Smooth((u - 0.52f) / 0.16f)), lift = u < 0.16f ? Mathf.Sin(Mathf.PI * u / 0.16f) : u > 0.52f && u < 0.68f ? Mathf.Sin(Mathf.PI * (u - 0.52f) / 0.16f) : 0f;
            float fall = side * Smooth((u + 0.06f) / 0.2f) * (1f - Smooth((u - 0.45f) / 0.3f)) * bad;
            Transform? lu = B(HumanBodyBones.LeftUpperLeg), ll = B(HumanBodyBones.LeftLowerLeg), lf = B(HumanBodyBones.LeftFoot), ru = B(HumanBodyBones.RightUpperLeg), rl = B(HumanBodyBones.RightLowerLeg), rf = B(HumanBodyBones.RightFoot);
            Vector3 lp = lf != null ? lf.position : default, rp = rf != null ? rf.position : default;
            Quaternion lq = lf != null ? lf.rotation : default, rq = rf != null ? rf.rotation : default;
            float all = _calm;
            float lean = Of(1.6f, 3.6f, 6.0f, 0f) * a * all + 5f * fall, tip = (Of(0.6f, 3.0f, 7.5f, 0f) + Of(0.8f, 1.8f, 3.2f, 0f) * b) * all * Mathf.Lerp(0.15f, 1f, _still);   // (a run leans forward enough by itself)
            float hip = Of(0.012f, 0.03f, 0.045f, 0f) * a * all + 0.09f * fall;
            hips.position += (right * hip + fwd * (Of(0.006f, 0.015f, 0.025f, 0f) * b * all)) * Mathf.Lerp(0.5f, 1f, _still) - Vector3.up * (Of(0.003f, 0.012f, 0.03f, 0f) * _still * all);
            // (positive: to its right / forward)
            Quaternion Roll(float deg) => Quaternion.AngleAxis(-deg, fwd);
            Quaternion Pitch(float deg) => Quaternion.AngleAxis(deg, right);
            hips.rotation = Roll(lean * 0.35f) * hips.rotation;
            foreach (var (bn, k) in new[] { (HumanBodyBones.Spine, 0.4f), (HumanBodyBones.Chest, 0.35f), (HumanBodyBones.UpperChest, 0.25f) })
                if (B(bn) is Transform s)
                    s.rotation = Roll(lean * k * 0.8f) * Pitch(tip * k) * s.rotation;
            // the head comes after the body, too heavy for the neck
            float hr = -lean * 0.5f + Of(3f, 7f, 13f, 0f) * c, hp = Of(1f, 4f, 11f, 0f) + Of(0f, 2f, 6f, 0f) * a, hy = Of(2f, 5f, 8f, 0f) * b;
            if (_play != null && _play.Weight > 0f)   // (the eye stays on the cue, or the board)
                (hr, hp, hy) = (hr * _calm, hp * _calm, hy * _calm);
            if (neck != null)
                neck.rotation = Roll(hr * 0.4f) * Pitch(hp * 0.4f) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(hy, Vector3.up) * Roll(hr * 0.6f) * Pitch(hp * 0.6f) * head.rotation;
            // the arms keep the balance
            float arm = Of(0f, 2f, 4f, 0f) * all + 13f * Mathf.Abs(fall), hang = tip * 1.1f + Of(0f, 2f, 6f, 0f) * all;   // (they hang straight down, not back with the chest)
            if (B(HumanBodyBones.LeftUpperArm) is Transform la)
                la.rotation = Roll(arm - lean) * Pitch(-hang) * la.rotation;
            if (B(HumanBodyBones.RightUpperArm) is Transform ra)
                ra.rotation = Roll(-arm - lean) * Pitch(-hang) * ra.rotation;
            // its feet stay where they stand
            if (_still > 0f && lu != null && ll != null && lf != null && ru != null && rl != null && rf != null)
            {
                float w = Smooth(_still);
                Vector3 step = right * (side * 0.17f * outN * bad), up = Vector3.up * (0.055f * lift * bad);
                Leg(lu, ll, lf, Vector3.Lerp(lf.position, lp + (side < 0f ? step + up : Vector3.zero), w), Quaternion.Slerp(lf.rotation, lq, w), fwd);
                Leg(ru, rl, rf, Vector3.Lerp(rf.position, rp + (side > 0f ? step + up : Vector3.zero), w), Quaternion.Slerp(rf.rotation, rq, w), fwd);
            }
        }

        void Flat(out Vector3 fwd, out Vector3 right)
        {
            var body = _skin.Rig != null && _skin.Rig.transform.parent != null ? _skin.Rig.transform.parent : _skin.transform;
            fwd = Vector3.ProjectOnPlane(_skin.transform.forward, Vector3.up);
            fwd = fwd.sqrMagnitude < 0.05f ? Vector3.ProjectOnPlane(body.forward, Vector3.up) : fwd;
            fwd = fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
            right = Vector3.Cross(Vector3.up, fwd);
        }

        // a hiccup: a small jolt through chest and head, no hop (the owner, 2026-12-22)
        float _hic = 9f;
        public void Hiccup() => _hic = 0f;
        /// <summary>The last hiccup flag seen (it changes with each).</summary>
        public int? Hics;
        void Jolt(float dt)
        {
            _hic += dt;
            if (_hic > 0.6f || _w[4] > 0f)
                return;
            float up = _hic < 0.09f ? Smooth(_hic / 0.09f) : Mathf.Exp(-(_hic - 0.09f) * 7f) * Mathf.Cos((_hic - 0.09f) * 13f);
            up *= Smooth((0.6f - _hic) / 0.15f);
            Flat(out _, out var right);
            foreach (var (bn, deg) in new[] { (HumanBodyBones.Chest, -3.5f), (HumanBodyBones.UpperChest, -2.5f), (HumanBodyBones.Head, 7f) })
                if (B(bn) is Transform t)
                    t.rotation = Quaternion.AngleAxis(deg * up, right) * t.rotation;
        }

        /// <summary>Passed out: it falls and gets up as anybody knocked down does (the owner, 2026-12-22: "bring back the knockdown/fall animation"), and
        /// lies still. Only the chest breathes, once it has lain a moment: neck and arms are turned back by as much.</summary>
        float _lain;
        void Breathe(float dt)
        {
            _lain = Level == 4 ? _lain + dt : Mathf.Min(_lain, 2.5f) - dt * 8f;
            float k = Smooth(_lain - 1.6f);
            if (k <= 0f || B(HumanBodyBones.Chest) is not Transform ch)
            {
                _lain = Mathf.Max(_lain, 0f);
                return;
            }
            var br = Quaternion.AngleAxis(-1.8f * k * (0.5f - 0.5f * Mathf.Cos((_lain - 1.6f) * 1.5f)), _skin.transform.right);
            ch.rotation = br * ch.rotation;
            var back = Quaternion.Inverse(br);
            foreach (var bn in new[] { HumanBodyBones.Neck, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
                if (B(bn) is Transform t)
                    t.rotation = back * t.rotation;
        }

        static void Leg(Transform up, Transform low, Transform foot, Vector3 at, Quaternion rot, Vector3 fwd)
        {
            float a = Vector3.Distance(up.position, low.position), b = Vector3.Distance(low.position, foot.position);
            var d = at - up.position;
            float len = Mathf.Clamp(d.magnitude, 0.05f, (a + b) * 0.9995f);
            var dir = d.normalized;
            var knee = low.position - up.position;
            var bend = Vector3.ProjectOnPlane(knee, dir);
            var to = Vector3.ProjectOnPlane(fwd, dir).normalized;
            bend = bend.magnitude < 0.004f ? to : bend.normalized;
            float x = Mathf.Clamp((a * a - b * b + len * len) / (2f * len), -a, a), h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            var k = up.position + dir * x + bend * h;
            up.rotation = Quaternion.FromToRotation(low.position - up.position, k - up.position) * up.rotation;
            low.rotation = Quaternion.FromToRotation(foot.position - low.position, up.position + dir * len - low.position) * low.rotation;
            foot.rotation = rot;
        }

        // ------------------------------------------------------------------ the face

        SkinnedMeshRenderer? _face, _blush;
        readonly List<(int I, int Kind)> _shapes = new List<(int, int)>();
        Material? _blushMat;
        int _tries;

        void Face()
        {
            if (_face == null)
            {
                if (_tries > 600 || _tries++ % 20 != 19)
                    return;
                FindFace();
                if (_face == null)
                    return;
            }
            float slow = Mathf.Repeat(_t, 4.3f), blink = slow < 0.5f ? Mathf.Sin(Mathf.PI * slow / 0.5f) : 0f;
            float lid = Mathf.Clamp01(Mathf.Max(Of(0.14f, 0.42f, 0.66f, 1f), blink * Of(0.6f, 0.9f, 1f, 1f)));
            foreach (var (i, kind) in _shapes)
                _face.SetBlendShapeWeight(i, 100f * (kind == 0 ? lid : kind == 1 ? Of(0.7f, 0.95f, 0.35f, 0f) : kind == 2 ? Of(0f, 0f, 0.3f, 0.28f) : kind == 3 ? Of(0.1f, 0.35f, 0.85f, 0.3f) : Of(0.3f, 0.4f, 0.35f, 0f)));
            if (_blush != null && _blushMat != null)
            {
                for (int i = 0; i < _face.sharedMesh.blendShapeCount; i++)
                    _blush.SetBlendShapeWeight(i, _face.GetBlendShapeWeight(i));
                float k = Of(0.42f, 0.62f, 0.8f, 0.62f);
                _blush.enabled = k > 0.01f && _face.enabled;
                _blushMat.SetColor("_BaseColor", new Color(0.86f, 0.1f, 0.13f, k));
            }
        }

        void FindFace()
        {
            foreach (var r in _skin.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = r.sharedMesh;
                if (m == null)
                    continue;
                int l = -1, rr = -1;
                for (int i = 0; i < m.blendShapeCount; i++)
                {
                    string n = m.GetBlendShapeName(i);
                    if (n.EndsWith("Expression_Eyes_UpperClosed_L", StringComparison.Ordinal)) l = i;
                    if (n.EndsWith("Expression_Eyes_UpperClosed_R", StringComparison.Ordinal)) rr = i;
                }
                if (l < 0 || rr < 0 || _face != null)
                    continue;
                _face = r;
                for (int i = 0; i < m.blendShapeCount; i++)
                {
                    string n = m.GetBlendShapeName(i);
                    int kind = n.Contains("Eyes_UpperClosed") ? 0 : n.Contains("Mouth_Happy") ? 1 : n.Contains("Mouth_Oh") ? 2 : n.Contains("Brows_Sad") ? 3 : n.Contains("Brows_Raised") ? 4 : -1;
                    if (kind >= 0)
                        _shapes.Add((i, kind));
                }
                if (m.isReadable)
                    Cheeks(r, m, l, rr);
            }
        }

        /// <summary>Rosy cheeks: the face's own triangles under the eyes once more, a hair in front, with a soft round picture on each side.</summary>
        void Cheeks(SkinnedMeshRenderer r, Mesh m, int l, int rr)
        {
            var vs = m.vertices;
            var ns = m.normals;
            var dv = new Vector3[vs.Length];
            var dn = new Vector3[vs.Length];
            var dt = new Vector3[vs.Length];
            Vector3 Eye(int shape)
            {
                m.GetBlendShapeFrameVertices(shape, m.GetBlendShapeFrameCount(shape) - 1, dv, dn, dt);
                Vector3 s = default;
                float n = 0f;
                for (int i = 0; i < vs.Length; i++)
                {
                    float k = dv[i].magnitude;
                    s += vs[i] * k;
                    n += k;
                }
                return n > 0f ? s / n : default;
            }
            Vector3 el = Eye(l), er = Eye(rr), mid = (el + er) * 0.5f, side = (er - el).normalized;
            float half = Vector3.Distance(el, er) * 0.5f;
            // which way is up and out in the mesh's own space: from the head's bone in its bind pose
            int hb = Array.IndexOf(r.bones, B(HumanBodyBones.Head));
            Vector3 neckAt = hb >= 0 ? m.bindposes[hb].inverse.MultiplyPoint3x4(Vector3.zero) : mid - Vector3.up * half * 3f;
            Vector3 toEyes = Vector3.ProjectOnPlane(mid - neckAt, side), outN = default;
            for (int i = 0; i < vs.Length; i++)
                if (Vector3.Distance(vs[i], el) < half * 0.9f || Vector3.Distance(vs[i], er) < half * 0.9f)
                    outN += ns[i];
            outN = Vector3.ProjectOnPlane(outN, side).normalized;
            var up = Vector3.Cross(side, outN).normalized;
            if (Vector3.Dot(up, toEyes) < 0f)
                up = -up;
            float R = half * 0.95f, latC = half * 1.22f, hC = -half * 0.86f;
            var uv = new Vector2[vs.Length];
            for (int i = 0; i < vs.Length; i++)
            {
                var q = vs[i] - mid;
                uv[i] = new Vector2((Mathf.Abs(Vector3.Dot(q, side)) - latC) / R * 0.5f + 0.5f, (Vector3.Dot(q, up) - hC) / (R * 0.8f) * 0.5f + 0.5f);
            }
            var tris = new List<int>();
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var t = m.GetTriangles(sm);
                for (int i = 0; i < t.Length; i += 3)
                {
                    bool near = false, front = true;
                    for (int j = 0; j < 3; j++)
                    {
                        var x = uv[t[i + j]];
                        near |= x.x > -0.1f && x.x < 1.1f && x.y > -0.1f && x.y < 1.1f;
                        front &= Vector3.Dot(ns[t[i + j]], outN) > 0.05f && Vector3.Dot(vs[t[i + j]] - mid, outN) > -half * 2.2f;
                    }
                    if (near && front)
                    {
                        tris.Add(t[i]);
                        tris.Add(t[i + 1]);
                        tris.Add(t[i + 2]);
                    }
                }
            }
            var o = Instantiate(m);
            o.name = m.name + "_cheeks";
            for (int i = 0; i < vs.Length; i++)
                vs[i] += ns[i] * (half * 0.012f);
            o.vertices = vs;
            o.uv = uv;
            o.subMeshCount = 1;
            o.SetTriangles(tris, 0, true);
            var g = new GameObject("cheeks");
            g.transform.SetParent(r.transform, false);
            g.layer = r.gameObject.layer;
            _blush = g.AddComponent<SkinnedMeshRenderer>();
            _blush.sharedMesh = o;
            _blush.bones = r.bones;
            _blush.rootBone = r.rootBone;
            _blush.localBounds = r.localBounds;
            _blush.shadowCastingMode = ShadowCastingMode.Off;
            _blushMat = Mats.Lit(new Color(0.86f, 0.1f, 0.13f, 0.5f), "cheeks");
            _blushMat.SetTexture("_BaseMap", Soft());
            _blush.sharedMaterial = _blushMat;
        }

        // ------------------------------------------------------------------ the pictures

        static Texture2D? _soft, _bubble, _star, _moon;
        static Texture2D Draw(string name, Func<float, float, float> alpha)
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 8f);
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v)) * edge);
                }
            t.SetPixels(px);
            t.Apply(true, true);
            return t;
        }
        static float Step(float d, float soft) => Mathf.Clamp01(0.5f - d / soft);
        static Texture2D Soft() => _soft != null ? _soft : _soft = Draw("soft", (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Smooth(1f - r); });
        static Texture2D Bubble() => _bubble != null ? _bubble : _bubble = Draw("bubble", (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), q = (r - 0.66f) / 0.075f, h = Mathf.Sqrt((u + 0.27f) * (u + 0.27f) + (v - 0.29f) * (v - 0.29f));
            return 0.9f * Mathf.Exp(-q * q) + (r < 0.66f ? 0.03f + 0.1f * r * r : 0f) + Mathf.Exp(-h * h * 110f) + 0.1f * Mathf.Exp(-Mathf.Abs(r - 0.66f) * 9f);
        });
        static float StarD(float u, float v)
        {
            float a = Mathf.Atan2(u, v), r = Mathf.Sqrt(u * u + v * v), s = Mathf.PI * 2f / 5f;
            a = Mathf.Abs(Mathf.Repeat(a + s * 0.5f, s) - s * 0.5f);
            Vector2 p = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r, tip = new Vector2(0f, 0.6f), inn = new Vector2(Mathf.Sin(s * 0.5f), Mathf.Cos(s * 0.5f)) * 0.3f, e = inn - tip;
            var d = p - tip - e * Mathf.Clamp01(Vector2.Dot(p - tip, e) / e.sqrMagnitude);
            return d.magnitude * ((p.x - tip.x) * e.y - (p.y - tip.y) * e.x < 0f ? 1f : -1f);
        }
        static Texture2D Star() => _star != null ? _star : _star = Draw("star", (u, v) => { float d = StarD(u, v) - 0.07f; return Step(d, 0.05f) + 0.3f * Mathf.Exp(-Mathf.Max(0f, d) * 9f); });
        static Texture2D Moon() => _moon != null ? _moon : _moon = Draw("moon", (u, v) =>
        {
            float a = Mathf.Sqrt(u * u + v * v) - 0.64f, b = 0.56f - Mathf.Sqrt((u - 0.34f) * (u - 0.34f) + (v - 0.16f) * (v - 0.16f)), d = Mathf.Max(a, b);
            return Step(d, 0.05f) + 0.16f * Mathf.Exp(-Mathf.Max(0f, d) * 11f);
        });

        sealed class Pic { public Transform T = null!; public Material M = null!; public MeshRenderer R = null!; public float Size, A, Spin; }
        readonly List<Pic> _pics = new List<Pic>();
        Transform? _by;

        Pic Make(Texture2D tex, Color c)
        {
            var g = Mats.Prim(PrimitiveType.Quad);
            g.name = tex.name;
            foreach (var col in g.GetComponents<Collider>())
                Destroy(col);
            g.transform.SetParent(_by, false);
            var m = Mats.Unlit(new Color(c.r, c.g, c.b, 0.99f), "drunk_" + tex.name, true);
            m.SetTexture("_BaseMap", tex);
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var p = new Pic { T = g.transform, M = m, R = r };
            _pics.Add(p);
            return p;
        }

        static readonly Color Gold = new Color(0.92f, 0.56f, 0.18f), Rose = new Color(0.92f, 0.36f, 0.24f), Pale = new Color(0.9f, 0.7f, 0.4f);
        // 0-2 tipsy's bubbles, 3-9 buzzed's, 10-12 the stars, 13 the moon, 14-15 its two little stars
        void Pictures()
        {
            var head = B(HumanBodyBones.Head);
            if (head == null)
                return;
            if (_by == null)
            {
                _by = new GameObject("drunk_pictures").transform;
                _by.SetParent(transform.parent, false);
                for (int i = 0; i < 3; i++) Make(Bubble(), Gold);
                for (int i = 0; i < 7; i++) Make(Bubble(), i % 3 == 1 ? Rose : Gold);
                for (int i = 0; i < 3; i++) Make(Star(), i == 1 ? Pale : Gold);
                Make(Moon(), Pale);
                Make(Star(), Gold);
                Make(Star(), Gold);
            }
            float scale = _skin.transform.lossyScale.y > 0f ? 1f : 1f;
            Vector3 top = head.position + Vector3.up * (0.34f * scale), r0 = _skin.transform.right, f0 = _skin.transform.forward;
            for (int i = 0; i < 10; i++)   // bubbles, up from the head one after another, swaying, gone before they're far
            {
                bool few = i < 3;
                int n = few ? 3 : 7, k = few ? i : i - 3;
                float life = few ? 3.0f : 2.3f, u = Mathf.Repeat(_t / life + k / (float)n, 1f), seed = k * 2.4f + (few ? 0f : 1f);
                float rad = (few ? 0.05f : 0.13f) + 0.05f * u;
                _pics[i].T.position = top + Vector3.up * (-0.05f + (few ? 0.24f : 0.3f) * u) + r0 * (Mathf.Sin(seed) * rad + 0.02f * Mathf.Sin(_t * 2.3f + seed)) + f0 * (Mathf.Cos(seed) * rad);
                _pics[i].Size = (few ? 0.085f : 0.09f) * (0.45f + 0.55f * Smooth(u * 2.2f)) * (1f + 0.35f * Mathf.Sin(seed * 5f));
                _pics[i].A = Smooth(_w[few ? 1 : 2]) * Smooth(u * 5f) * Smooth((1f - u) * 3f);
            }
            for (int i = 10; i < 13; i++)   // stars, round and round
            {
                float a = _t * 2.1f + (i - 10) * Mathf.PI * 2f / 3f;
                _pics[i].T.position = top + Vector3.up * (0.03f * Mathf.Sin(a + 0.7f)) + r0 * (Mathf.Cos(a) * 0.17f) + f0 * (Mathf.Sin(a) * 0.17f);
                _pics[i].Size = 0.1f;
                _pics[i].Spin = 14f * Mathf.Sin(_t * 1.7f + i);
                _pics[i].A = Smooth(_w[3]);
            }
            var over = head.position + Vector3.up * (0.4f + 0.02f * Mathf.Sin(_t * 1.3f));   // (over the head where it lies)
            _pics[13].T.position = over;
            _pics[13].Size = 0.26f;
            _pics[13].Spin = 6f * Mathf.Sin(_t * 0.9f);
            _pics[13].A = Smooth(_w[4]);
            for (int i = 14; i < 16; i++)
            {
                _pics[i].T.position = over + Vector3.up * (i == 14 ? 0.1f : -0.02f);
                _pics[i].Size = i == 14 ? 0.08f : 0.06f;
                _pics[i].A = Smooth(_w[4]) * (0.65f + 0.35f * Mathf.Sin(_t * 1.8f + i * 2f));
            }
        }

        /// <summary>For each camera: turned to it, and gone at a distance.</summary>
        void Face(ScriptableRenderContext ctx, Camera cam)
        {
            if (_pics.Count == 0)
                return;
            var c = cam.transform;
            float far = Vector3.Distance(c.position, _pics[13].T.position), near = 1f - Smooth((far - 7f) / 3f);
            if (B(HumanBodyBones.Head) is Transform eyes)   // (not from inside the head; and my own never hang in my view at the cue or the board)
                near *= Smooth((Vector3.Distance(c.position, eyes.position) - (Mine ? 2.6f : 0.7f)) / 0.4f);
            for (int i = 0; i < _pics.Count; i++)
            {
                var p = _pics[i];
                float a = p.A * near;
                p.R.enabled = a > 0.01f;
                if (a <= 0.01f)
                    continue;
                p.T.rotation = c.rotation * Quaternion.Euler(0f, 0f, p.Spin);
                p.T.localScale = Vector3.one * p.Size;
                var col = p.M.GetColor("_BaseColor");
                col.a = a;
                p.M.SetColor("_BaseColor", col);
            }
            if (_pics.Count > 15)   // (the moon's little stars stand beside it whichever side it's seen from)
            {
                _pics[14].T.position = _pics[13].T.position + c.right * 0.15f + c.up * 0.11f;
                _pics[15].T.position = _pics[13].T.position + c.right * 0.2f - c.up * 0.01f;
            }
        }

        void OnDestroy()
        {
            if (_by != null)
                Destroy(_by.gameObject);
        }
    }
}
