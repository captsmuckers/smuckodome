using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The kraken: a head as big as a house beside the causeway, one eye that follows you, eight arms: four that come down on the road
    /// (Core's "tentacle" hazards, <see cref="CoveMotion.Arm"/>), one round the warship's bowsprit, one up the lighthouse, one that has somebody's
    /// rowing boat in the air, one that just waves. A stand-in on the slots "kraken" and "kraken_arm" (all of it is in this file).</summary>
    public sealed partial class HarbourView
    {
        /// <summary>An arm: a tube through points, its belly pale and lined with two rows of suckers. Made again each frame it's seen.</summary>
        sealed class Tube
        {
            const int Sides = 14, Cup = 6;
            readonly int _n;
            readonly Mesh _m;
            readonly Vector3[] _v, _nm;
            public readonly Vector3[] P, Belly;
            public readonly float[] R;
            public readonly Renderer? Draw;

            public Tube(Transform parent, string name, int rings, Material mat)
            {
                _n = rings;
                P = new Vector3[rings];
                Belly = new Vector3[rings];
                R = new float[rings];
                int per = Sides + 1, cups = (rings - 3) * 2, cv = Cup * 2 + 1;
                _v = new Vector3[rings * per + cups * cv];
                _nm = new Vector3[_v.Length];
                var uv = new Vector2[_v.Length];
                var t = new List<int>();
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i <= Sides; i++)
                    {
                        // (i = 0 is the middle of the belly)
                        int q = Math.Min(i, Sides - i);
                        bool pale = q <= 2;
                        float spot = Hs(j / 2, i % Sides / 2, 9801);
                        uv[j * per + i] = WildMesh.Paint(pale ? S.Sucker : S.Kraken, i * 0.5f, pale ? 0.35f + 0.1f * q : Mathf.Lerp(0.42f, 0.8f, (q - 2) / 5f) - (spot < 0.2f ? 0.08f : 0f));
                        if (j == rings - 1 || i == Sides)
                            continue;
                        int a = j * per + i, b = a + 1, c = a + per, d = c + 1;
                        t.AddRange(new[] { a, c, b, b, c, d });
                    }
                for (int k = 0; k < cups; k++)
                {
                    int o = rings * per + k * cv;
                    for (int i = 0; i < Cup; i++)
                    {
                        int j = (i + 1) % Cup;
                        uv[o + i] = WildMesh.Paint(S.Sucker, 0.5f, 0.5f);
                        uv[o + Cup + i] = WildMesh.Paint(S.Sucker, 0.5f, 0.98f);
                        t.AddRange(new[] { o + i, o + Cup + i, o + j, o + j, o + Cup + i, o + Cup + j, o + Cup + i, o + Cup * 2, o + Cup + j });
                    }
                    uv[o + Cup * 2] = WildMesh.Paint(S.Kraken, 0.5f, 0.3f);
                }
                _m = new Mesh { name = name };
                _m.MarkDynamic();
                _m.vertices = _v;
                _m.uv = uv;
                _m.SetTriangles(t, 0);
                Draw = RockMesh.Put(parent, name, _m, mat, true)?.GetComponent<Renderer>();
            }

            public void Make()
            {
                int per = Sides + 1;
                for (int j = 0; j < _n; j++)
                {
                    var w = (P[Math.Min(_n - 1, j + 1)] - P[Math.Max(0, j - 1)]).normalized;
                    var b = (Belly[j] - w * Vector3.Dot(Belly[j], w)).normalized;
                    var s = Vector3.Cross(w, b);
                    float r = R[j];
                    int jp = Math.Max(0, j - 1), jn = Math.Min(_n - 1, j + 1);
                    var lean = w * Mathf.Min(6f, (R[jp] - R[jn]) / Mathf.Max(0.01f, Vector3.Distance(P[jp], P[jn])));   // (it narrows: its skin looks forward a little, at its tip a lot)
                    for (int i = 0; i <= Sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / Sides;
                        var o = b * Mathf.Cos(a) + s * Mathf.Sin(a);
                        _v[j * per + i] = P[j] + o * (r * (Mathf.Cos(a) > 0.5f ? 0.93f : 1f));
                        _nm[j * per + i] = (o + lean).normalized;
                    }
                    if (j < 1 || j > _n - 3)
                        continue;
                    for (int side = 0; side < 2; side++)
                    {
                        int o0 = _n * per + ((j - 1) * 2 + side) * (Cup * 2 + 1);
                        float a = (side == 0 ? 0.36f : -0.36f);
                        var o = b * Mathf.Cos(a) + s * Mathf.Sin(a);
                        var mid = P[j] + o * (r * 0.92f);
                        var x = Vector3.Cross(o, w).normalized;
                        float cr = r * 0.27f;
                        for (int i = 0; i < Cup; i++)
                        {
                            float q = i * Mathf.PI * 2f / Cup;
                            var e = w * Mathf.Cos(q) + x * Mathf.Sin(q);
                            _v[o0 + i] = mid + e * cr;
                            _nm[o0 + i] = e;
                            _v[o0 + Cup + i] = mid + e * (cr * 0.78f) + o * (cr * 0.5f);
                            _nm[o0 + Cup + i] = (o + e * 0.3f).normalized;
                        }
                        _v[o0 + Cup * 2] = mid + o * (cr * 0.12f);
                        _nm[o0 + Cup * 2] = o;
                    }
                }
                _m.vertices = _v;
                _m.normals = _nm;
                _m.RecalculateBounds();
            }
        }

        const int ArmRings = 30;
        const float ArmR = 1.2f, ArmReach = 7.1f;

        /// <summary>Which way is off the road from hazard h's spot.</summary>
        Vec2 OffRoad(KartHazard h)
        {
            var (_, i, _) = Near(h.A);
            Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count], q = a + (b - a) * (float)Seg(h.A, a, b).T;
            return Vec2.Distance(q, h.A) > 0.05f ? Vec2.Normalize(h.A - q) : V(1, 0);
        }

        /// <summary>Where one of its arms comes out of the sea.</summary>
        Vec2 ArmRoot(KartHazard h) => h.A + OffRoad(h) * 9.0f;

        Material? _hide;
        Material Hide_
        {
            get
            {
                if (_hide != null)
                    return _hide;
                _hide = new Material(WildMesh.Mat) { name = "cove_kraken" };
                _hide.SetFloat("_Smoothness", 0.62f);
                return _hide;
            }
        }

        Transform _kraken = null!, _eye = null!, _lidUp = null!, _lidLow = null!, _heldBoat = null!;
        readonly List<Tube> _loiter = new List<Tube>();

        void Kraken()
        {
            _kraken = Node("kraken");
            var m = new WildMesh();
            // the mantle: a great bag leaning back, ridged and warted; brows; the skirt its arms come out of
            m.Blob(new Vector3(0, 4.6f, -1.6f), new Vector3(5.9f, 6.6f, 6.6f), S.Kraken, 1, 0.05f, 0.15f, 0.85f, null, 22, 14);
            m.Blob(new Vector3(0, 8.6f, -5.2f), new Vector3(4.2f, 4.4f, 5.4f), S.Kraken, 2, 0.06f, 0.35f, 0.95f, null, 18, 11).Blob(new Vector3(0, 10.6f, -9.4f), new Vector3(2.2f, 2.4f, 3.6f), S.Kraken, 3, 0.08f, 0.4f, 1f, null, 14, 9);
            foreach (float x in new[] { -1f, 1f })
            {
                for (int k = 0; k < 5; k++)   // (fins down the back)
                    m.Quad(new Vector3(x * 3.6f, 9.6f, -4f - 1.5f * k), new Vector3(x * 3.4f, 9.4f, -5.4f - 1.5f * k), new Vector3(x * (6.6f - 0.7f * k), 9.8f + 0.5f * Mathf.Sin(k), -6.4f - 1.5f * k), new Vector3(x * (6.4f - 0.6f * k), 9.9f + 0.5f * Mathf.Cos(k), -4.8f - 1.5f * k), Vector3.up, S.Kraken, 0.35f, 0.75f);
                m.Limb(new Vector3(x * 0.2f, 7.4f, 4.0f), new Vector3(x * 4.4f, 6.3f, 2.9f), 0.8f, 0.45f, S.Kraken, 8, 4, 0.12f, true, 0.4f, 0.75f);
                m.Blob(new Vector3(x * 4.6f, 1.6f, 2.0f), new Vector3(2.6f, 2.2f, 2.6f), S.Kraken, 5, 0.1f, 0.1f, 0.6f, null, 12, 8);
            }
            for (int k = 0; k < 60; k++)
            {
                float a = Hs(k, 1, 9811) * 6.283f, b = 0.15f + 1.1f * Hs(k, 2, 9811);
                var n = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
                var p = new Vector3(0, 4.6f, -1.6f) + Vector3.Scale(n, new Vector3(5.8f, 6.5f, 6.5f));
                if ((p - new Vector3(0, 4.9f, 4.4f)).magnitude < 3.3f)
                    continue;
                m.Blob(p, Vector3.one * (0.16f + 0.34f * Hs(k, 3, 9811)), k % 3 == 0 ? S.Sucker : S.Kraken, k, 0.1f, 0.4f, 0.9f, null, 7, 5);
            }
            // round its foot: its own arms, spread over the water, their ends curling up out of it
            for (int k = 0; k < 8; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / 8f;
                var u = new Tube(_kraken, "kraken's own arm", 34, Hide_);
                var last = Vector3.zero;
                float turn = k % 2 == 0 ? 1f : -1f, len = 11f + 3f * Hs(k, 6, 9811);
                for (int j = 0; j < u.P.Length; j++)
                {
                    float f = (float)j / (u.P.Length - 1), b = a + turn * 0.95f * f * f, curl = Mathf.Max(0f, f - 0.7f) / 0.3f;
                    float w = 2.6f + len * (f < 0.7f ? f : 0.7f + 0.12f * Mathf.Sin(curl * 3.4f)), y = 2.4f + 1.5f * Mathf.Sin(Mathf.Min(1f, f * 2.6f) * Mathf.PI * 0.8f) - 4.2f * Mathf.Clamp01(f * 1.7f) + (0.9f + 1.6f * Hs(k, 7, 9811)) * Mathf.Sin(curl * 2.7f) * 1.6f + 0.35f * Mathf.Sin(f * 11f + k);
                    u.P[j] = new Vector3(Mathf.Sin(b) * w, y, Mathf.Cos(b) * w);
                    u.R[j] = Mathf.Lerp(1.75f, 0.28f, Mathf.Pow(f, 0.8f)) * Taper(f);
                    u.Belly[j] = Vector3.Lerp(Vector3.down, new Vector3(-Mathf.Sin(b), 0.3f, -Mathf.Cos(b)), curl);
                }
                u.Make();
            }
            RockMesh.Put(_kraken, "kraken", m.ToMesh("kraken"), Hide_, true);
            // the eye: gold, a slit in it, two lids
            _eye = Node("eye", _kraken);
            _eye.localPosition = new Vector3(0, 4.9f, 3.2f);
            const float ER = 2.35f;
            var ball = Mats.Glowing(new Color(1f, 0.72f, 0.12f), new Color(0.75f, 0.42f, 0.04f), "cove_eye");
            ball.SetFloat("_Smoothness", 0.85f);
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {   // (looked at along +z: uv across the front)
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                        var c = Color.Lerp(new Color(1f, 0.9f, 0.35f), new Color(0.95f, 0.42f, 0.05f), Mathf.Clamp01(r / 0.72f)) * (0.82f + 0.3f * Hs((int)(a * 20f + 200), 1, 9812));
                        if (r > 0.72f)
                            c = Color.Lerp(new Color(0.35f, 0.06f, 0.05f), new Color(0.95f, 0.85f, 0.62f), Mathf.Clamp01((r - 0.74f) / 0.08f));
                        if (Mathf.Abs(u) < 0.17f * (1f - (v * v) / 0.4f) && Mathf.Abs(v) < 0.63f)
                            c = new Color(0.02f, 0.01f, 0.02f);
                        if ((new Vector2(u + 0.24f, v - 0.3f)).magnitude < 0.11f)
                            c = Color.white;
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            var tex = Picture_("cove_eye", N, N, sheet, true);
            ball.SetTexture("_BaseMap", tex);
            ball.SetTexture("_EmissionMap", tex);
            ball.SetColor("_EmissionColor", new Color(0.55f, 0.5f, 0.42f));
            RockMesh.Put(_eye, "eyeball", Dome(ER, 0f, Mathf.PI, false), ball, false);
            _lidUp = Node("lid", _kraken);
            _lidLow = Node("lid", _kraken);
            foreach (var l in new[] { _lidUp, _lidLow })
            {
                l.localPosition = _eye.localPosition;
                RockMesh.Put(l, "lid", Dome(ER * 1.07f, 0f, Mathf.PI, true), Hide_, true);
            }
            // the arms with nothing to do with the road
            for (int k = 0; k < 4; k++)
                _loiter.Add(new Tube(Root, "kraken arm", 44, Hide_));
            _heldBoat = Node("held boat");
            var bm = new WildMesh();
            RowBoat(bm, new Vector3(0, -0.6f, 0), Quaternion.identity, 5.4f, S.Canvas2);
            bm.Commit(_heldBoat, "boat");
            var man = Rig("overboard", 4, _heldBoat);   // (somebody's still in it)
            man.Body.localPosition = new Vector3(0, -0.35f, 0.3f);
            Swing(man.ArmL, -165f, 0, -16f);
            Swing(man.ArmR, -165f, 0, 16f);
        }

        /// <summary>Half a ball looking along +z (uv: its picture from the front); lid: only the upper half of that, painted as hide.</summary>
        static Mesh Dome(float r, float a0, float a1, bool lid)
        {
            const int Nu = 24, Nv = 14;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    Vector3 d;
                    if (lid)
                    {   // (a quarter ball: from its hinge line (x) over the top)
                        float a = Mathf.PI * i / Nu, b = Mathf.PI * 0.5f * j / Nv;
                        d = new Vector3(-Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                        uv.Add(WildMesh.Paint(S.Kraken, i * 0.3f, 0.35f + 0.4f * j / Nv + (j == 0 ? 0.3f : 0f)));
                    }
                    else
                    {
                        float th = Mathf.PI * 0.62f * j / Nv, ph = Mathf.PI * 2f * i / Nu;
                        d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th));
                        float k = th / (Mathf.PI * 0.5f) * 0.5f;
                        uv.Add(new Vector2(0.5f + Mathf.Cos(ph) * Mathf.Min(0.499f, k), 0.5f + Mathf.Sin(ph) * Mathf.Min(0.499f, k)));
                    }
                    v.Add(d * r);
                    n.Add(d);
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(lid ? new[] { q, q + Nu + 1, q + 1, q + 1, q + Nu + 1, q + Nu + 2 } : new[] { q, q + 1, q + Nu + 1, q + 1, q + Nu + 2, q + Nu + 1 });
                }
            var m = new Mesh { name = "dome" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            // (wound to face out, whichever way that came)
            Vector3 a_ = v[t[0]], b_ = v[t[1]], c_ = v[t[2]];
            for (int k = 0; k < t.Count && Vector3.Cross(b_ - a_, c_ - a_).sqrMagnitude < 1e-9f; k += 3)
                (a_, b_, c_) = (v[t[k]], v[t[k + 1]], v[t[k + 2]]);
            if (Vector3.Dot(Vector3.Cross(b_ - a_, c_ - a_), a_) < 0f)
                t.Reverse();
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static float Taper(float s) => s > 0.94f ? Mathf.Sqrt(Mathf.Max(0.0004f, 1f - (s - 0.94f) * (s - 0.94f) / 0.0036f)) : 1f;

        /// <summary>A hazard's arm: out of the sea, over the chains, standing or flat along its box.</summary>
        void ArmFrame(Tube u, KartHazard h, double t, float now)
        {
            var (up, sunk) = CoveMotion.Arm(h, t);
            bool seen = sunk < 0.99;
            if (u.Draw != null && u.Draw.enabled != seen)
                u.Draw.enabled = seen;
            if (!seen)
                return;
            var o = OffRoad(h);
            Vector3 w = Way(-o), y = Vector3.up;
            float ground = (float)GroundH(h.A), k = (float)up, sink = 11f * (float)sunk;
            Vector3 pivot = U(h.A + o * (float)(ArmReach - h.HalfW), ground + ArmR), root = U(ArmRoot(h), -5.0);
            float lift = 97f * k, sway = k * (6f * Mathf.Sin(now * 3.1f) + 3f * Mathf.Sin(now * 7.3f));
            const int Low = 9;
            var spine = pivot;
            Vector3 dir0 = w * Mathf.Cos(lift * Mathf.Deg2Rad) + y * Mathf.Sin(lift * Mathf.Deg2Rad);
            for (int j = 0; j < ArmRings; j++)
            {
                float s = (float)j / (ArmRings - 1);
                if (j < Low)
                {   // (up out of the water and over: a curve that meets the rest of it straight on)
                    float f = (float)j / Low, g = 1f - f;
                    Vector3 c1 = root + y * 5.5f, c2 = pivot - dir0 * 2.0f;
                    u.P[j] = g * g * g * root + 3f * g * g * f * c1 + 3f * g * f * f * c2 + f * f * f * pivot;
                    u.Belly[j] = Vector3.Lerp(w, Vector3.Lerp(-y, w, k), f);
                }
                else
                {
                    float f = (j - Low) / (float)(ArmRings - 1 - Low), step = ArmReach / (ArmRings - 1 - Low);
                    // (its upper half leans in over the road as it stands: a hook about to fall)
                    float a = (lift - k * 88f * f * f + sway * f + (1f - k) * 0f) * Mathf.Deg2Rad;
                    var d = w * Mathf.Cos(a) + y * Mathf.Sin(a);
                    spine = j == Low ? pivot : spine + d * (step * (1f + 0.45f * k));
                    u.P[j] = spine;
                    u.Belly[j] = w * Mathf.Sin(a) - y * Mathf.Cos(a);
                }
                u.R[j] = ArmR * Mathf.Lerp(1.12f, 0.9f, s) * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - Mathf.Pow(Mathf.Max(0f, s - 0.76f) / 0.24f, 2f)));
                if (j > Low)
                {   // (never still: it kneads the road, its very tip curls up off it)
                    float f = (j - Low) / (float)(ArmRings - 1 - Low);
                    u.P[j] += Way(h.Dir) * (0.16f * Mathf.Sin(f * 7f - now * 5f) * f) + y * ((1f - k) * (0.10f * Mathf.Sin(f * 9f - now * 6f) + 0.4f * Mathf.Pow(Mathf.Max(0f, f - 0.6f) / 0.4f, 2f)));
                }
                if (sink > 0f)
                    u.P[j] += Vector3.down * sink;
            }
            u.Make();
        }

        void KrakenFrame(double t, float now)
        {
            // it heaves up a little with each blow
            float heave = 0f, hit = 0f;
            foreach (var h in T.Hazards)
                if (h.Id == "tentacle")
                {
                    heave = Mathf.Max(heave, (float)ManorMotion.Out(h, t, h.Warn, 2.0));
                    hit = Mathf.Max(hit, (float)ManorMotion.Out(h, t, 0.1, 0.6));
                }
            _kraken.localPosition = U(HarbourTrack.Kraken, SeaY - 1.1 + 1.0 * heave + 0.35 * Math.Sin(now * 0.8));
            var home = Along(V(0, 1));
            // the eye is on you (its own turn is small; the head follows a bit)
            var cam = Camera.main;
            Vector3 to = Vector3.forward;
            if (cam != null)
            {
                var c = Root.InverseTransformPoint(cam.transform.position) - (_kraken.localPosition + home * _eye.localPosition);
                to = Quaternion.Inverse(home) * c;
            }
            float yaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -75f, 75f), pitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -30f, 30f);
            _yaw = Mathf.MoveTowards(_yaw, yaw, Time.deltaTime * 90f);
            _kraken.localRotation = home * Quaternion.Euler(3f * Mathf.Sin(now * 0.6f) - 6f * hit, _yaw * 0.55f, 4f * Mathf.Sin(now * 0.47f));
            _eye.localRotation = Quaternion.Euler(pitch, _yaw * 0.4f, 0);
            float blink = Mathf.Max(Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Mathf.Repeat(now, (Calm.On ? 9f : 5.3f)) - (Calm.On ? 0.7f : 0.14f)) / (Calm.On ? 0.7f : 0.14f)), 0f), open = Mathf.Lerp(Mathf.Lerp(30f, 52f, heave), 0f, blink);
            _lidUp.localRotation = Quaternion.Euler(-open, 0, 0);
            _lidLow.localRotation = Quaternion.Euler(open * 0.72f, 0, 180f);
            Loiter(now);
        }

        float _yaw;

        void Loiter(float now)
        {
            void Shape(Tube u, Func<float, Vector3> at, Func<float, Vector3> belly, float r0, float r1)
            {
                int n = u.P.Length;
                for (int j = 0; j < n; j++)
                {
                    float s = (float)j / (n - 1);
                    u.P[j] = at(s);
                    u.Belly[j] = belly(s);
                    u.R[j] = Mathf.Lerp(r0, r1, s) * Taper(s);
                }
                u.Make();
            }
            // round the warship's bowsprit, tightening
            var (sa, sd, sl) = Hull(false);
            var ship = Frame(sa, 0.2, sd);
            float squeeze = 1f + 0.09f * Mathf.Sin(now * 1.4f);
            Vector3 Spar(float f) => new Vector3(0, Mathf.Lerp(11.7f, 15.6f, f), Mathf.Lerp(sl + 1f, sl + 14f, f));
            Vector3 Wrap(float s)
            {
                const float Rise = 0.42f;
                float a0 = 0.6f;
                Vector3 On(float f) { float a = a0 + f * Mathf.PI * 2f * 2.6f, r = 1.25f * squeeze; return Spar(f) + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0); }
                if (s > Rise)
                    return On((s - Rise) / (1f - Rise));
                float g = s / Rise, q = 1f - g;
                Vector3 p0 = new Vector3(13f, -5f, sl + 1f), p1 = new Vector3(13.5f + Mathf.Sin(now) * 0.8f, 8f, sl + 2f), p3 = On(0f), p2 = p3 + new Vector3(4.5f, -2.5f, -1.5f);
                return q * q * q * p0 + 3f * q * q * g * p1 + 3f * q * g * g * p2 + g * g * g * p3;
            }
            Shape(_loiter[0], s => ship.MultiplyPoint3x4(Wrap(s)), s => ship.MultiplyVector(s > 0.42f ? Spar((s - 0.42f) / 0.58f) - Wrap(s) : new Vector3(-1, 0.3f, 0)), 1.35f, 0.42f);
            // up the lighthouse
            var c = HarbourTrack.Lighthouse;
            Vector3 Climb(float s)
            {
                const float Rise = 0.16f;
                float f = Mathf.Max(0f, (s - Rise) / (1f - Rise)), a = 0.9f + f * Mathf.PI * 2f * 2.3f, y = Mathf.Lerp(1.6f, 21.5f, f), r = 3.6f - 0.057f * y + Mathf.Lerp(1.15f, 0.45f, f) * (1f + 0.12f * Mathf.Sin(now * 1.2f + f * 6f));
                if (s < Rise)
                {
                    float g = s / Rise;
                    a = 0.9f - (1f - g) * 0.5f;
                    r += (1f - g) * 6f;
                    y = Mathf.Lerp(-5f, 1.6f, Mathf.Sin(g * Mathf.PI * 0.5f));
                }
                if (f > 0.9f)
                    r += (f - 0.9f) * 14f * (1f + 0.5f * Mathf.Sin(now * 2f));   // (the tip waves loose)
                return U(c + V(Math.Cos(a), Math.Sin(a)) * r, y);
            }
            Shape(_loiter[1], Climb, s => U(c, Climb(s).y) - Climb(s), 1.25f, 0.34f);
            // somebody's boat, shaken
            Vector3 b0 = U(HarbourTrack.Kraken + V(-17, 3), -5);
            float shake = Mathf.Sin(now * 5.2f) * Mathf.Max(0f, Mathf.Sin(now * 0.7f));
            Vector3 Lift(float s)
            {
                float a = s * 2.4f + 0.25f * Mathf.Sin(now * 0.8f);
                return b0 + new Vector3(-3.2f * Mathf.Sin(a) + 0.8f * s * Mathf.Sin(now * 1.1f), 21f * s - 4.2f * s * s * s + 0.5f * shake * s, 2.2f * Mathf.Sin(s * 3f + now * 0.6f) * s);
            }
            Vector3 tip = Lift(0.86f);
            Vector3 Hold(float s)
            {
                if (s < 0.72f)
                    return Lift(s / 0.72f * 0.86f);
                float f = (s - 0.72f) / 0.28f, a = f * Mathf.PI * 2f * 1.35f;   // (one turn and a bit round the boat)
                return tip + new Vector3(1.55f * Mathf.Sin(a), 0.2f + 1.35f * (1f - Mathf.Cos(a)) * 0.9f, 1.4f * (f - 0.2f));
            }
            Shape(_loiter[2], Hold, s => s < 0.72f ? new Vector3(1, 0.2f, 0) : tip + Vector3.up * 1.4f - Hold(s), 1.4f, 0.36f);
            _heldBoat.localPosition = tip + new Vector3(0, 1.5f, 0.35f);
            _heldBoat.localRotation = Quaternion.Euler(10f + 12f * shake, 90f * 0f + 14f * Mathf.Sin(now * 0.9f), 24f + 16f * shake);
            // and one that waves
            Vector3 w0 = U(HarbourTrack.Kraken + V(15, 5), -5);
            Shape(_loiter[3], s =>
            {
                float a = 0.5f * Mathf.Sin(now * 1.0f) + s * (1.5f + 0.9f * Mathf.Sin(now * 1.3f));
                return w0 + new Vector3(5.5f * s * Mathf.Sin(a), 17f * s - 3f * s * s * Mathf.Abs(Mathf.Sin(a)), 2.4f * s * Mathf.Sin(now * 0.8f + s * 3f));
            }, s => new Vector3(1, 0, 0.3f), 1.3f, 0.32f);
        }
    }
}
