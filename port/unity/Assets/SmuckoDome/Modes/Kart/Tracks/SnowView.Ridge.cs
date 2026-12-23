using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The ridge and what owns it: the yeti (slot yeti), a hunched hill of shaggy fur 13 m high in the mouth of its cave, leaning
    /// over the road on one fist; the other comes down on it.</summary>
    public sealed partial class SnowView
    {
        Transform? _yeti, _yetiHead, _yetiJaw, _yetiUp, _yetiFore, _yetiChest;
        readonly List<Renderer> _spindrift = new List<Renderer>(), _breath = new List<Renderer>();
        MaterialPropertyBlock? _mpb;
        Vec2 _yetiAt, _yetiOut;
        double _yetiY;

        /// <summary>Its striking shoulder over the origin, its arm's two halves; from the origin to its hazard's far end.</summary>
        static readonly Vector3 Shoulder = new Vector3(3.6f, 8.9f, 3.4f);
        const float UpperL = 6.4f, ForeL = 8.6f, Reach = 17.5f;

        KartHazard YetiHaz => T.Hazards.Find(x => x.Id == "yeti")!;

        /// <summary>Its origin: Reach back from the far end of its hazard, a shoulder's width further on, at the road's height.</summary>
        void YetiPlace()
        {
            var h = YetiHaz;
            _yetiOut = -h.Dir;
            var side = Along(h.Dir) * Vector3.right;   // (the way its striking shoulder is)
            _yetiAt = h.B + h.Dir * (float)h.HalfL + _yetiOut * Reach - V(side.x, -side.z) * Shoulder.x;
            _yetiY = N.Land.ProfAt(Lap(12, 0.55));
        }

        void RidgeSolid()
        {
            YetiPlace();
            Collider(V3(9, 16, 8), W3(_yetiAt + _yetiOut * 0.5f, _yetiY + 2.0), YawDeg(_yetiOut));
        }

        void RidgeLooks()
        {
            var m = new WildMesh();
            var rock = new RockMesh();
            // its cave: a horseshoe of black crags, taller than it is
            Vec2 c = _yetiAt + _yetiOut * 5.5f;
            for (int k = 0; k < 15; k++)
            {
                double a = Math.Atan2(_yetiOut.Y, _yetiOut.X) + (k - 7) * 0.31, far = 10.5 + 2.0 * Hs(k, 1, 8301);
                var p = c + V(Math.Cos(a), Math.Sin(a)) * (float)far;
                if (RoadDist(p) < 15.0)
                    continue;
                double foot = Math.Min(Lie(p), _yetiY) - 4.0;
                float hi = (float)(_yetiY - foot) + 9f + 6f * Hs(k, 2, 8301) + 5f * Mathf.Cos((k - 7) * 0.3f);
                rock.Butte(U(p, foot), 4.4f, 3.8f, hi, k * 40f, k, 8, 0.36f);
                m.Blob(U(p, foot + hi - 0.7), new Vector3(2.1f, 1.6f, 1.9f), S.Snow, k, 0.2f, 0.7f, 1f);
            }
            m.Limb(U(c, _yetiY - 12), U(c, _yetiY + 11), 9f, 6.5f, S.Dark, 14, 0, 0f, true, 0f, 0.06f);
            // the ledge it sits on
            for (int k = 0; k < 7; k++)
            {
                var p = _yetiAt + V(Math.Cos(k * 0.9), Math.Sin(k * 0.9)) * 4.2f;
                if (RoadDist(p) > 10.5)
                    rock.Butte(U(p, Lie(p) - 3.0), 4.4f, 4.0f, (float)(_yetiY - 1.2 - Lie(p) + 3.0), k * 50f, k + 40, 8, 0.7f);
            }
            m.Blob(U(_yetiAt, _yetiY - 1.8), new Vector3(6.4f, 2.0f, 5.6f), S.Snow, 3, 0.12f, 0.6f, 1f, null, 14, 6);
            for (int k = 0; k < 9; k++)   // (what's left of its dinners: skis, poles, a bent sledge)
            {
                var p = _yetiAt + V(Math.Cos(k * 2.1), Math.Sin(k * 2.1)) * (6.4f + Hs(k, 3, 8301));
                if (RoadDist(p) < 8.0)
                    continue;
                var at = U(p, Math.Max(Lie(p), _yetiY - 1.6));
                var lean = Quaternion.Euler(20f * (Hs(k, 4, 8301) - 0.5f), k * 70f, 16f + 20f * (Hs(k, 5, 8301) - 0.5f));
                m.Box(at + lean * Vector3.up * 0.8f, new Vector3(0.14f, 2.0f, 0.04f), k % 2 == 0 ? S.Paint : S.Canvas1, lean, 0.8f);
            }
            // crags along the edges, their tops white
            for (int k = 0; k < 34; k++)
            {
                double s = Lap(12, 0.05) + (Lap(14, 0.5) - Lap(12, 0.05)) * Hs(k, 1, 8302), lat = (k % 2 == 0 ? -1 : 1) * (12.0 + 8.0 * Hs(k, 2, 8302));
                var p = By(s, lat);
                if (Vec2.Distance(p, _yetiAt) < 17f || RoadDist(p) < 11.0 || ShortcutDist(p) < 7.0)
                    continue;
                float high = 2.5f + 4f * Hs(k, 3, 8302), r = 1.3f + 1.4f * Hs(k, 4, 8302);
                rock.Butte(L(p, -1.5), r, r * 0.8f, high + 1.5f, k * 50f, k, 7, 0.45f);
                m.Blob(L(p, high - 0.35), new Vector3(r * 0.62f, 0.55f, r * 0.55f), S.Snow, k, 0.2f, 0.7f, 1f);
            }
            m.Commit(Root, "ridge", true);
            rock.Commit(Root, "crags", _stone);
            Later(Yeti);
            // spindrift: snow the wind takes off the edge
            for (int k = 0; k < 46; k++)
                _spindrift.Add(Cloud(_puff));
            for (int k = 0; k < 14; k++)
                _breath.Add(Cloud(_puff));
        }

        Renderer Cloud(Material m) => RockMesh.Put(Root, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>();

        /// <summary>Shaggy fur over a ball: heavy locks that lie down it, dark at the root, white at the end.</summary>
        static void Fur(WildMesh m, Vector3 c, Vector3 r, int n, float size, int seed, Func<Vector3, bool>? bald = null, Vector3? hang = null)
        {
            for (int k = 0; k < n; k++)
            {
                float y = 1f - 2f * (k + 0.5f) / n, q = Mathf.Sqrt(1f - y * y), a = k * 2.39996f + 0.5f * Hs(k, 1, seed);
                var d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q);
                if (bald != null && bald(d))
                    continue;
                Vector3 down = hang ?? Vector3.down, flow = (down - d * Vector3.Dot(down, d) + d * 0.32f).normalized;
                float l = size * (0.8f + 0.5f * Hs(k, 2, seed)), w = l * 0.36f;
                Vector3 p = c + Vector3.Scale(d, r) * 0.95f, e = p + flow * l * 0.55f, f = e + (flow + down * 0.7f).normalized * l * 0.55f;
                m.Limb(p, e, w, w * 0.85f, S.Snow, 5, k, 0.12f, false, 0.3f, 0.7f).Limb(e, f, w * 0.85f, 0.02f, S.Snow, 5, k, 0f, false, 0.7f, 1f);
            }
        }

        void Yeti()
        {
            _yeti = Node("yeti");
            _yeti.localPosition = U(_yetiAt, _yetiY);
            _yeti.localRotation = Along(-_yetiOut);
            var b = new WildMesh();
            // haunches, and the feet under them
            foreach (float s in new[] { -1f, 1f })
            {
                b.Blob(new Vector3(3.0f * s, 1.0f, 0.2f), new Vector3(2.4f, 2.8f, 3.0f), S.Snow, 1, 0.08f, 0.2f, 0.7f, null, 12, 8);
                Fur(b, new Vector3(3.0f * s, 1.0f, 0.2f), new Vector3(2.4f, 2.8f, 3.0f), 60, 1.7f, 8311, d => d.y < -0.6f);
                b.Blob(new Vector3(3.2f * s, -0.7f, 3.2f), new Vector3(1.2f, 0.7f, 1.7f), S.Dark, 2, 0.1f, 0.2f, 0.7f);
            }
            b.Commit(_yeti, "haunches");
            // everything above them breathes and leans as one
            _yetiChest = Node("chest", _yeti);
            b = new WildMesh();
            Vector3 belly = new Vector3(0, 4.6f, 0.6f), bellyR = new Vector3(4.4f, 4.4f, 3.6f), hump = new Vector3(0, 9.0f, 0.4f), humpR = new Vector3(4.9f, 3.4f, 3.7f);
            b.Blob(belly, bellyR, S.Snow, 3, 0.05f, 0.2f, 0.75f, null, 16, 10).Blob(hump, humpR, S.Snow, 4, 0.06f, 0.35f, 0.9f, null, 16, 10);
            b.Blob(new Vector3(0, 5.6f, 3.0f), new Vector3(2.6f, 2.6f, 1.5f), S.Canvas2, 5, 0.05f, 0.12f, 0.45f, null, 12, 8);   // (its bare chest)
            Fur(b, belly, bellyR, 150, 2.1f, 8312, d => d.z > 0.62f && Mathf.Abs(d.x) < 0.5f && d.y > -0.35f);
            Fur(b, hump, humpR, 170, 2.5f, 8313, d => d.y < -0.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Blob(new Vector3(4.2f * s, 8.9f, 2.4f), new Vector3(2.5f, 2.4f, 2.5f), S.Snow, 6, 0.06f, 0.35f, 0.9f, null, 12, 8);
                Fur(b, new Vector3(4.2f * s, 8.9f, 2.4f), new Vector3(2.5f, 2.4f, 2.5f), 74, 2.2f, 8314);
            }
            // the arm it leans on: straight down to its knuckles by the road's edge
            Vector3 sh = new Vector3(-4.7f, 8.4f, 3.2f), el = new Vector3(-6.0f, 4.7f, 5.4f), kn = new Vector3(-5.2f, 0.9f, 7.0f);
            b.Limb(sh, el, 1.9f, 1.55f, S.Snow, 11, 7, 0.06f, true, 0.3f, 0.7f).Limb(el, kn, 1.6f, 1.75f, S.Snow, 11, 8, 0.06f, true, 0.3f, 0.7f);
            Fur(b, (sh + el) * 0.5f, new Vector3(1.8f, 2.4f, 2.0f), 60, 1.9f, 8315);
            Fur(b, (el + kn) * 0.5f, new Vector3(1.75f, 2.2f, 1.85f), 64, 1.9f, 8316);
            Fist(b, kn + new Vector3(0, -0.2f, 0.5f), 1.45f);
            b.Commit(_yetiChest, "body");
            Head();
            _yetiUp = Node("upper arm", _yetiChest);
            var u = new WildMesh().Limb(Vector3.zero, new Vector3(0, 0, UpperL), 2.0f, 1.6f, S.Snow, 11, 9, 0.06f, true, 0.35f, 0.75f);
            Fur(u, new Vector3(0, 0, UpperL * 0.5f), new Vector3(1.8f, 1.8f, 3.4f), 80, 1.9f, 8317);
            u.Commit(_yetiUp, "upper arm");
            _yetiFore = Node("forearm", _yetiChest);
            u = new WildMesh().Limb(Vector3.zero, new Vector3(0, 0, ForeL - 2.0f), 1.55f, 1.35f, S.Snow, 11, 10, 0.06f, true, 0.35f, 0.75f);
            Fur(u, new Vector3(0, 0, ForeL * 0.38f), new Vector3(1.5f, 1.5f, 3.6f), 92, 1.8f, 8318, null, new Vector3(0, -0.55f, 0.8f));
            Fist(u, new Vector3(0, 0, ForeL - 1.35f), 1.5f);
            u.Commit(_yetiFore, "forearm");
        }

        /// <summary>A fist r in radius, knuckles forward (+z): four slabs of fingers, a thumb, short claws.</summary>
        static void Fist(WildMesh m, Vector3 c, float r)
        {
            m.Blob(c, new Vector3(r, r * 0.85f, r), S.Dark, 21, 0.06f, 0.25f, 0.75f, null, 12, 8);
            for (int k = 0; k < 4; k++)
            {
                float x = (k - 1.5f) * r * 0.5f;
                m.Blob(c + new Vector3(x, r * 0.2f, r * 0.72f), new Vector3(r * 0.29f, r * 0.42f, r * 0.42f), S.Dark, 22 + k, 0.05f, 0.4f, 0.95f, null, 8, 6);
                m.Limb(c + new Vector3(x, -r * 0.1f, r * 1.05f), c + new Vector3(x, -r * 0.72f, r * 0.75f), r * 0.17f, 0.03f, S.Ruin, 6, k, 0f, false, 0.6f, 1f);
            }
            m.Limb(c + new Vector3(-r * 0.85f, 0, 0), c + new Vector3(-r * 0.6f, -r * 0.35f, r * 0.8f), r * 0.32f, r * 0.24f, S.Dark, 8, 27, 0f, true, 0.3f, 0.8f);
        }

        /// <summary>Slung low between the shoulders: a wide dark face under a heavy brow, an underjaw with two tusks, ram's horns, a mane.</summary>
        void Head()
        {
            _yetiHead = Node("head", _yetiChest);
            _yetiHead.localPosition = new Vector3(0, 8.7f, 5.0f);
            var f = new WildMesh();
            f.Blob(new Vector3(0, 0.4f, -0.2f), new Vector3(2.3f, 2.2f, 2.0f), S.Snow, 31, 0.06f, 0.35f, 0.9f, null, 14, 9);
            Fur(f, new Vector3(0, 0.4f, -0.3f), new Vector3(2.4f, 2.3f, 2.0f), 96, 1.9f, 8319, d => d.z > 0.45f && d.y < 0.7f);
            f.Blob(new Vector3(0, -0.05f, 1.05f), new Vector3(1.75f, 1.45f, 1.05f), S.Canvas2, 32, 0.04f, 0.3f, 0.75f, null, 14, 9);
            f.Blob(new Vector3(0, -0.35f, 1.9f), new Vector3(0.95f, 0.62f, 0.55f), S.Canvas2, 33, 0.04f, 0.45f, 0.9f, null, 12, 8);   // (muzzle)
            f.Blob(new Vector3(0, -0.02f, 2.36f), new Vector3(0.5f, 0.3f, 0.24f), S.Dark, 34, 0f, 0.1f, 0.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                f.Blob(new Vector3(0.78f * s, 0.42f, 1.78f), new Vector3(0.44f, 0.36f, 0.3f), S.Dark, 35, 0f, 0f, 0.05f);
                f.Limb(new Vector3(0.1f * s, 0.62f, 2.12f), new Vector3(1.6f * s, 1.12f, 1.35f), 0.42f, 0.34f, S.Canvas2, 8, 36, 0.05f, true, 0.35f, 0.6f);
                for (int k = 0; k < 4; k++)   // (brows of hair)
                    f.Limb(new Vector3((0.35f + 0.38f * k) * s, 0.95f + 0.1f * k, 1.95f - 0.16f * k), new Vector3((0.45f + 0.5f * k) * s, 0.55f + 0.16f * k, 2.4f - 0.18f * k), 0.28f, 0.02f, S.Snow, 5, k, 0f, false, 0.6f, 1f);
                Vector3 o = new Vector3(1.7f * s, 1.5f, 0f);   // (horns: out, back, down and forward again)
                for (int k = 0; k < 9; k++)
                {
                    float a = 0.4f + k * 0.52f, r = 1.55f - 0.07f * k;
                    var e = new Vector3(s * (2.0f + 0.16f * k), 1.1f + r * Mathf.Sin(a + 0.6f), -0.5f - r * Mathf.Cos(a + 0.6f) * -1f - 0.6f);
                    m_Horn(f, o, e, k);
                    o = e;
                }
                f.Limb(new Vector3(0.5f * s, -0.72f, 2.05f), new Vector3(0.46f * s, -1.12f, 2.1f), 0.13f, 0.01f, S.Snow, 5, 0, 0f, false, 0.8f, 1f);   // (upper fangs)
            }
            f.Commit(_yetiHead, "head");
            var glow = new RockMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(0.76f * s, 0.4f, 2.04f);
                for (int k = 0; k < 10; k++)
                {
                    float a = k * 0.6283f, a1 = a + 0.6283f;
                    glow.Tri(c + new Vector3(0, 0, 0.09f), c + new Vector3(0.27f * Mathf.Cos(a), 0.2f * Mathf.Sin(a) - 0.05f * s * Mathf.Cos(a) * -1f, 0), c + new Vector3(0.27f * Mathf.Cos(a1), 0.2f * Mathf.Sin(a1) - 0.05f * s * Mathf.Cos(a1) * -1f, 0), Vector3.forward);
                }
            }
            glow.Commit(_yetiHead, "eyes", Mats.Glowing(new Color(1f, 0.8f, 0.2f), new Color(4.5f, 2.6f, 0.3f), "snow_yeti_eyes"), false);
            new WildMesh().Blob(new Vector3(0.72f, 0.4f, 2.13f), Vector3.one * 0.075f, S.Dark, 0, 0f, 0f, 0f).Blob(new Vector3(-0.72f, 0.4f, 2.13f), Vector3.one * 0.075f, S.Dark, 0, 0f, 0f, 0f).Commit(_yetiHead, "pupils", false);
            _yetiJaw = Node("jaw", _yetiHead);
            _yetiJaw.localPosition = new Vector3(0, -0.6f, 0.7f);
            var j = new WildMesh().Blob(new Vector3(0, -0.42f, 0.95f), new Vector3(1.2f, 0.42f, 1.05f), S.Canvas2, 41, 0.04f, 0.3f, 0.7f, null, 12, 7).Blob(new Vector3(0, -0.16f, 0.95f), new Vector3(0.95f, 0.2f, 0.85f), S.Heart, 42, 0f, 0.15f, 0.4f);
            for (int k = 0; k < 7; k++)
            {
                float a = (k - 3) * 0.42f;
                bool tusk = k == 1 || k == 5;
                var p = new Vector3(Mathf.Sin(a) * 1.0f, -0.12f, 0.95f + Mathf.Cos(a) * 0.86f);
                j.Limb(p, p + new Vector3(tusk ? Mathf.Sin(a) * 0.3f : 0f, tusk ? 1.05f : 0.32f, 0.08f), tusk ? 0.2f : 0.13f, 0.01f, S.Snow, 6, k, 0f, false, 0.7f, 1f);
            }
            Fur(j, new Vector3(0, -0.55f, 0.6f), new Vector3(1.15f, 0.4f, 0.9f), 40, 1.6f, 8320, d => d.y > 0.1f);   // (its beard)
            j.Commit(_yetiJaw, "jaw");
        }

        static void m_Horn(WildMesh m, Vector3 a, Vector3 b, int k) => m.Limb(a, b, 0.52f - 0.05f * k, 0.48f - 0.05f * k, S.Ruin, 8, k, 0.05f, k == 8, 0.25f + 0.07f * k, 0.3f + 0.07f * k);

        void RidgeFrame(double t, float now)
        {
            if (_yeti == null)
                return;
            var h = YetiHaz;
            var (rear, low, gape) = JungleMotion.Strike(h, t);
            var (st, a) = h.At(t);
            float r = (float)rear * (1f - (float)low), l = (float)low, breath = Mathf.Sin(now * 1.3f);
            // rears up on its haunches, comes down with its whole weight
            _yetiChest!.localRotation = Quaternion.Euler(-13f * r + 7f * l + 1.2f * breath, 3f * Mathf.Sin(now * 0.4f), 0);
            _yetiChest.localScale = Vector3.one * (1f + 0.012f * breath);
            var inv = Quaternion.Inverse(_yetiChest.localRotation);
            // where its fist is: on the ground before it; high behind its head; down on the road, then dragged back
            double back = st == KartHazardState.Active ? ManorMotion.Smooth(KartHazard.StrikeHold, 1.0, a) : st == KartHazardState.Warn ? 0.0 : 1.0;
            Vector3 rest = new Vector3(4.2f, 1.2f, 8.4f), high = new Vector3(4.6f, 17.5f, 3.5f), down = new Vector3(Shoulder.x, 1.35f, Reach - 1.5f);
            var fist = Vector3.Lerp(Vector3.Lerp(rest, high, (float)rear), Vector3.Lerp(down, rest + Vector3.back * 0f, (float)back), st == KartHazardState.Active ? 1f : st == KartHazardState.Warn ? l : 0f);
            Arm(inv * fist);
            float look = 0f;
            var cam = Camera.main;
            if (cam != null)
            {
                var c = _yeti.InverseTransformPoint(cam.transform.position);
                if (c.magnitude < 90f)
                    look = Mathf.Clamp(Mathf.Atan2(c.x, Mathf.Max(1f, c.z)) * Mathf.Rad2Deg, -58f, 58f);
            }
            _yetiHead!.localRotation = Quaternion.Slerp(_yetiHead.localRotation, Quaternion.Euler(14f - 30f * r + 12f * l + 2f * breath, look, 4f * Mathf.Sin(now * 0.7f)), 1f - Mathf.Exp(-5f * Time.deltaTime));
            _yetiJaw!.localRotation = Quaternion.Euler(4f + 34f * (float)gape + 3f * Mathf.Max(0f, breath), 0, 0);
            // its breath: a cloud each time it breathes out, a gale when it roars
            for (int k = 0; k < _breath.Count; k++)
            {
                float f = Mathf.Repeat(now * 0.4f + k * 0.022f, 1f), roar = (float)gape;
                var p = _yetiHead.TransformPoint(new Vector3((Hs(k, 1, 8331) - 0.5f) * (0.6f + 2.4f * f), -1.0f - 1.1f * f + 0.7f * f * f, 2.6f + (3.2f + 3.5f * roar) * f + 0.8f * Hs(k, 2, 8331)));
                _breath[k].transform.position = p;
                _breath[k].transform.localScale = Vector3.one * (0.35f + (1.5f + roar) * f);
                SoftPuff.Face(_breath[k].transform, k * 70f);
                SoftPuff.Fade(_breath[k], _mpb!, (0.5f + 0.4f * roar) * Mathf.Min(f * 8f, 1f - f));
            }
            var wind = V(0.82, -0.57);
            float gust = 1f + (float)_white01;
            for (int k = 0; k < _spindrift.Count; k++)
            {
                float f = Mathf.Repeat(Hs(k, 1, 8321) + now * (0.16f + 0.1f * Hs(k, 2, 8321)), 1f);
                double s = Lap(12, 0.0) + (Lap(15, 0.0) - Lap(12, 0.0)) * Hs(k, 3, 8321);
                var p = By(s, (Hs(k, 4, 8321) - 0.5) * 22.0) + wind * (13f * f - 5f);
                _spindrift[k].transform.localPosition = U(p, N.Land.ProfAt(s) + 0.2 + 2.4 * f * Hs(k, 5, 8321));
                SoftPuff.Face(_spindrift[k].transform, k * 50f);
                _spindrift[k].transform.localScale = new Vector3(3.4f + 4f * f, 0.9f + 1.4f * f, 1f);
                SoftPuff.Fade(_spindrift[k], _mpb!, 0.4f * gust * Mathf.Min(f * 4f, 1.4f * (1f - f)));
            }
        }

        /// <summary>The striking arm bent so its fist's end is at p (the chest's own space), its elbow up and out.</summary>
        void Arm(Vector3 p)
        {
            var d = p - Shoulder;
            float len = Mathf.Clamp(d.magnitude, 3.5f, UpperL + ForeL - 0.05f);
            var way = d.normalized;
            float x = (UpperL * UpperL - ForeL * ForeL + len * len) / (2f * len), y = Mathf.Sqrt(Mathf.Max(0f, UpperL * UpperL - x * x));
            var pole = new Vector3(0.75f, 0.6f, -0.35f);
            pole = (pole - way * Vector3.Dot(pole, way)).normalized;
            var elbow = Shoulder + way * x + pole * y;
            _yetiUp!.localPosition = Shoulder;
            _yetiUp.localRotation = Quaternion.LookRotation(elbow - Shoulder, Vector3.up);
            _yetiFore!.localPosition = elbow;
            _yetiFore.localRotation = Quaternion.LookRotation(Shoulder + way * len - elbow, Vector3.up);
        }
    }
}
