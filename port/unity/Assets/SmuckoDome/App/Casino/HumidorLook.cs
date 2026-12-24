using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using R = SmuckoDome.App.Lobby.CasinoRoom;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// THE HUMIDOR's look (2026-12-21, in place of three placeholder boxes and a "CIGARS" sign): a dark mahogany cabinet with gilt
    /// mouldings and a black marble top against the lounge's east wall; on it an open chest lined in cedar with two rows of banded
    /// cigars tipped towards the room, a gilt cigar on the lid's inside for a sign, a brass table lighter and a black glass
    /// ashtray. Its front is -X (Godot space). A cigar leaves the box and the lighter flares when somebody takes one; a stub lies in
    /// the ashtray when they put it out.
    /// </summary>
    public sealed class HumidorLook : MonoBehaviour
    {
        static readonly Rgba Mahogany = new Rgba(0.17f, 0.06f, 0.035f), Panel = new Rgba(0.24f, 0.085f, 0.045f), Cedar = new Rgba(0.42f, 0.2f, 0.1f),
            Gold = new Rgba(0.68f, 0.48f, 0.2f), Leaf = new Rgba(0.25f, 0.12f, 0.06f), LeafB = new Rgba(0.2f, 0.09f, 0.045f), Marble = new Rgba(0.035f, 0.03f, 0.035f);
        readonly List<GameObject> _front = new List<GameObject>();
        /// <summary>The big pieces: what the aim's glow draws a rim round.</summary>
        public readonly List<GameObject?> Outline = new List<GameObject?>();
        GameObject _stub = null!;
        Transform _flame = null!;
        Light _lamp = null!;
        float _flare, _back, _stubT;

        public static HumidorLook Make(Transform root, Vec3 foot, Vec3 size)
        {
            var g = new GameObject("humidor");
            g.transform.SetParent(root, false);
            g.transform.localPosition = foot.ToUnity();
            var h = g.AddComponent<HumidorLook>();
            h.Build(g.transform, size);
            return h;
        }

        static GameObject? Wood(Transform t, Vec3 size, Vec3 at, Rgba col, Vec3 rot = default)
        {
            var g = R.VBox(t, size, at, col, rot);
            R.Shade(g, 0.32f);
            return g;
        }
        static void Gilt(Transform t, Vec3 size, Vec3 at, Vec3 rot = default) => R.Shade(R.VBox(t, size, at, Gold, rot), 0.3f, 0.85f);

        void Build(Transform t, Vec3 s)
        {
            float d = s.X, h = s.Y, w = s.Z, fx = -d * 0.5f + 0.03f;   // (fx: the body's front face)
            // the cabinet: bun feet, a plinth, the body, corner columns with gilt rings, a cornice, the marble
            foreach (float sx in new[] { fx + 0.05f, d * 0.5f - 0.06f })
                foreach (float sz in new[] { -1f, 1f })
                    R.Shade(R.Ball(t, 0.045f, new Vec3(sx, 0.035f, sz * (w * 0.5f - 0.08f)), Mahogany, 0.8f), 0.35f);
            Outline.Add(Wood(t, new Vec3(d - 0.03f, 0.07f, w - 0.02f), new Vec3(0.005f, 0.095f, 0), Mahogany));
            Gilt(t, new Vec3(0.012f, 0.012f, w - 0.02f), new Vec3(fx - 0.012f, 0.13f, 0));
            Outline.Add(Wood(t, new Vec3(d - 0.06f, h - 0.19f, w - 0.06f), new Vec3(0, 0.13f + (h - 0.19f) * 0.5f, 0), Mahogany));
            foreach (float sz in new[] { -1f, 1f })
            {
                float cz = sz * (w * 0.5f - 0.05f);
                R.Shade(R.VCyl(t, 0.026f, h - 0.21f, new Vec3(fx - 0.004f, 0.13f + (h - 0.19f) * 0.5f, cz), Panel), 0.3f);
                foreach (float cy in new[] { 0.17f, h - 0.1f })
                    R.Shade(R.VCyl(t, 0.032f, 0.018f, new Vec3(fx - 0.004f, cy, cz), Gold), 0.3f, 0.85f);
            }
            // two doors: a raised panel framed in gilt with a pointed (gothic) head, a small gilt knob each
            foreach (float sz in new[] { -1f, 1f })
            {
                float dz = sz * 0.235f, dw = 0.4f, y0 = 0.2f, y1 = h - 0.17f, ym = (y0 + y1) * 0.5f, dh = y1 - y0;
                Wood(t, new Vec3(0.014f, dh, dw), new Vec3(fx - 0.006f, ym, dz), Panel);
                float px = fx - 0.016f, iw = dw - 0.1f, spring = y1 - 0.17f;
                foreach (float e in new[] { -1f, 1f })
                {
                    Gilt(t, new Vec3(0.008f, spring - y0 - 0.05f, 0.009f), new Vec3(px, (y0 + 0.05f + spring) * 0.5f, dz + e * iw * 0.5f));
                    float rise = 0.11f, half = iw * 0.5f, ang = MathF.Atan2(rise, half) * 180f / MathF.PI;
                    Gilt(t, new Vec3(0.008f, 0.009f, MathF.Sqrt(rise * rise + half * half) + 0.006f), new Vec3(px, spring + rise * 0.5f, dz + e * half * 0.5f), new Vec3(e * ang, 0, 0));
                }
                Gilt(t, new Vec3(0.008f, 0.009f, iw + 0.009f), new Vec3(px, y0 + 0.05f, dz));
                R.Shade(R.Ball(t, 0.016f, new Vec3(fx - 0.03f, ym, sz * 0.055f), Gold), 0.25f, 0.9f);
            }
            Wood(t, new Vec3(d - 0.03f, 0.03f, w - 0.02f), new Vec3(0, h - 0.055f, 0), Mahogany);
            Gilt(t, new Vec3(d - 0.02f, 0.01f, w - 0.01f), new Vec3(0, h - 0.036f, 0));
            var top = R.VBox(t, new Vec3(d, 0.032f, w), new Vec3(0, h - 0.016f, 0), Marble);
            R.Shade(top, 0.12f);
            Outline.Add(top);

            // the chest: open towards the room, its tray tipped so the cigars show
            var c = new GameObject("chest").transform;
            c.SetParent(t, false);
            c.localPosition = new Vec3(0.07f, h, 0).ToUnity();
            float cw = 0.66f, cd = 0.3f, low = 0.075f, high = 0.17f, th = 0.018f;
            Wood(c, new Vec3(cd, 0.02f, cw), new Vec3(0, 0.01f, 0), Mahogany);
            Outline.Add(Wood(c, new Vec3(th, low, cw), new Vec3(-cd * 0.5f + th * 0.5f, low * 0.5f, 0), Panel));
            Wood(c, new Vec3(th, high, cw), new Vec3(cd * 0.5f - th * 0.5f, high * 0.5f, 0), Panel);
            foreach (float e in new[] { -1f, 1f })
            {
                Wood(c, new Vec3(cd, low, th), new Vec3(0, low * 0.5f, e * (cw - th) * 0.5f), Panel);
                Wood(c, new Vec3(cd * 0.62f, high - low, th), new Vec3(cd * 0.19f, low + (high - low) * 0.5f, e * (cw - th) * 0.5f), Panel);
                Gilt(c, new Vec3(0.012f, low + 0.004f, 0.012f), new Vec3(-cd * 0.5f, low * 0.5f, e * (cw * 0.5f)));
            }
            Gilt(c, new Vec3(0.006f, 0.008f, cw), new Vec3(-cd * 0.5f - 0.001f, low - 0.002f, 0));
            R.Shade(R.VBox(c, new Vec3(0.004f, 0.035f, 0.05f), new Vec3(-cd * 0.5f - 0.003f, 0.05f, 0), Gold), 0.25f, 0.9f);   // (the lock plate)
            float tilt = 19f;
            R.Shade(R.VBox(c, new Vec3(cd - 0.03f, 0.012f, cw - 0.04f), new Vec3(0, 0.072f, 0), Cedar, new Vec3(0, 0, tilt)), 0.7f);
            // the cigars: two layers side by side, their banded heads to the room (the upper row's are the ones that go)
            var up = new Vec3(-MathF.Sin(tilt * MathF.PI / 180f), MathF.Cos(tilt * MathF.PI / 180f), 0);
            var along = new Vec3(up.Y, -up.X, 0);
            const int N = 16;
            float pitch = (cw - 0.07f) / N, r = pitch * 0.47f, len = cd - 0.065f;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < N - row; i++)
                {
                    float z = (i - (N - row - 1) * 0.5f) * pitch;
                    var at = new Vec3(0, 0.08f, 0) + up * (r + row * r * 1.75f) + new Vec3(0, 0, z);
                    var g = new GameObject("cigar");
                    g.transform.SetParent(c, false);
                    var rot = new Vec3(0, 0, tilt - 90f);
                    var leaf = (i * 7 + row * 3) % 5 < 2 ? LeafB : Leaf;
                    R.Shade(R.VCyl(g.transform, r, len, at, leaf, rot), 0.62f);
                    R.Shade(R.Ball(g.transform, r * 0.98f, at - along * (len * 0.5f), leaf), 0.62f);
                    R.Shade(R.VCyl(g.transform, r * 1.05f, 0.017f, at - along * (len * 0.5f - 0.04f), Gold, rot), 0.3f, 0.7f);
                    R.Shade(R.VCyl(g.transform, r * 1.07f, 0.008f, at - along * (len * 0.5f - 0.04f), R.BloodRed, rot), 0.4f);
                    if (row == 1 && i % 3 == 1)
                        _front.Add(g);
                }
            // the lid, thrown back: cedar inside a mahogany frame, a gilt cigar with its curl of smoke in an oval on it
            var lid = new GameObject("lid").transform;
            lid.SetParent(c, false);
            lid.localPosition = new Vec3(cd * 0.5f - 0.005f, high, 0).ToUnity();
            lid.localRotation = SmuckoDome.Game.World.Build.EulerDeg(new Vec3(0, 0, -14f));   // (leaning back against the wall)
            Outline.Add(Wood(lid, new Vec3(0.022f, cd, cw), new Vec3(0, cd * 0.5f, 0), Mahogany));
            R.Shade(R.VBox(lid, new Vec3(0.006f, cd - 0.05f, cw - 0.05f), new Vec3(-0.012f, cd * 0.5f, 0), Cedar), 0.65f);
            foreach (float e in new[] { -1f, 1f })
            {
                Gilt(lid, new Vec3(0.007f, 0.006f, cw - 0.05f), new Vec3(-0.014f, cd * 0.5f + e * (cd - 0.05f) * 0.5f, 0));
                Gilt(lid, new Vec3(0.007f, cd - 0.05f, 0.006f), new Vec3(-0.014f, cd * 0.5f, e * (cw - 0.05f) * 0.5f));
            }
            const int Seg = 28;
            for (int k = 0; k < Seg; k++)
            {
                float a = (k + 0.5f) / Seg * MathF.PI * 2f, oz = MathF.Cos(a) * 0.17f, oy = MathF.Sin(a) * 0.092f;
                float tx = -MathF.Sin(a) * 0.17f, ty = MathF.Cos(a) * 0.092f, l = MathF.Sqrt(tx * tx + ty * ty) * MathF.PI * 2f / Seg;
                Gilt(lid, new Vec3(0.007f, 0.007f, l + 0.003f), new Vec3(-0.016f, cd * 0.5f + oy, oz), new Vec3(-MathF.Atan2(ty, tx) * 180f / MathF.PI, 0, 0));
            }
            // (the cigar: tip up to the south; its smoke in four beads that shrink as they rise)
            R.Shade(R.VCyl(lid, 0.0135f, 0.17f, new Vec3(-0.017f, cd * 0.5f - 0.012f, -0.012f), Gold, new Vec3(76f, 0, 0)), 0.3f, 0.85f);
            R.Shade(R.VCyl(lid, 0.0155f, 0.02f, new Vec3(-0.017f, cd * 0.5f - 0.019f, -0.041f), R.BloodRed, new Vec3(76f, 0, 0)), 0.4f);
            for (int k = 0; k < 5; k++)
                R.Shade(R.Ball(lid, 0.0075f - k * 0.0009f, new Vec3(-0.018f, cd * 0.5f + 0.024f + k * 0.011f, 0.082f + MathF.Sin(k * 1.5f) * 0.009f), Gold), 0.3f, 0.85f);

            // the lighter: a brass urn with a flame that always burns low
            var u = new Vec3(-0.08f, h, -0.45f);
            R.Shade(R.VCyl(t, 0.038f, 0.012f, u + new Vec3(0, 0.006f, 0), Gold), 0.28f, 0.9f);
            R.Shade(R.VCyl(t, 0.012f, 0.04f, u + new Vec3(0, 0.03f, 0), Gold), 0.28f, 0.9f);
            R.Shade(R.Ball(t, 0.034f, u + new Vec3(0, 0.07f, 0), Gold, 1.1f), 0.28f, 0.9f);
            R.Shade(R.VCyl(t, 0.014f, 0.03f, u + new Vec3(0, 0.112f, 0), Gold), 0.28f, 0.9f);
            var fl = R.Ball(t, 0.009f, u + new Vec3(0, 0.145f, 0), new Rgba(1f, 0.55f, 0.18f), 2.6f)!;
            fl.name = "flame";
            R.Shade(fl, 0.9f, 0f, 1.6f);
            _flame = fl.transform;
            // the ashtray, black glass with a gilt rim, and the stub that lies in it for a while
            var a0 = new Vec3(-0.1f, h, 0.45f);
            R.Shade(R.VCyl(t, 0.075f, 0.024f, a0 + new Vec3(0, 0.012f, 0), new Rgba(0.05f, 0.045f, 0.05f)), 0.08f);
            R.Shade(R.VCyl(t, 0.077f, 0.004f, a0 + new Vec3(0, 0.024f, 0), Gold), 0.3f, 0.85f);
            R.Shade(R.VCyl(t, 0.066f, 0.004f, a0 + new Vec3(0, 0.0255f, 0), new Rgba(0.09f, 0.08f, 0.08f)), 0.9f);
            _stub = new GameObject("stub");
            _stub.transform.SetParent(t, false);
            R.Shade(R.VCyl(_stub.transform, 0.0095f, 0.05f, a0 + new Vec3(-0.012f, 0.038f, 0.01f), Leaf, new Vec3(80f, 30f, 0)), 0.7f);
            R.Shade(R.Ball(_stub.transform, 0.012f, a0 + new Vec3(0.004f, 0.031f, 0.034f), new Rgba(0.45f, 0.44f, 0.42f), 0.6f), 0.95f);
            _stub.SetActive(false);

            // (its own small warm light, so the cigars read across the room; not on Lilith: CasinoRoom.PointLight)
            var lg = new GameObject("light");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vec3(-0.3f, h + 0.55f, 0).ToUnity();
            _lamp = lg.AddComponent<Light>();
            _lamp.type = LightType.Point;
            _lamp.color = new Color(1f, 0.68f, 0.4f);
            _lamp.intensity = LampLow;
            _lamp.range = 1.5f;
            _lamp.shadows = LightShadows.None;
            _lamp.cullingMask = ~(1 << SmuckoDome.Game.World.PlanarMirror.HiddenLayer);
        }

        const float LampLow = 0.9f;
        float _up;   // (how far the lighter is up: one slow rise and fall)

        /// <summary>Somebody took one: a gap in the row for a few seconds, the lighter flares.</summary>
        public void Taken()
        {
            _flare = 1f;
            var f = _front.Find(g => g.activeSelf);
            if (f != null)
                f.SetActive(false);
            _back = 14f;
        }

        /// <summary>Somebody put theirs out here.</summary>
        public void Stubbed()
        {
            _stub.SetActive(true);
            _stubT = 25f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _flare = Mathf.Max(0f, _flare - dt / 1.4f);
            _up = Mathf.MoveTowards(_up, _flare > 0f ? 1f : 0f, dt / 0.8f);
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            float k = calm ? 1f + 0.05f * Mathf.Sin(Time.time * 1.7f) + _up : 1f + 0.12f * Mathf.Sin(Time.time * 11f) + 0.08f * Mathf.Sin(Time.time * 23f) + _flare * 1.6f;
            float wide = 0.018f * (1f + (calm ? _up * 0.5f : _flare * 0.7f));
            _flame.localScale = new Vector3(wide, 0.047f * k, wide);
            _lamp.intensity = LampLow * (1f + (calm ? 0.4f * _up : 1.4f * _flare));
            if (_back > 0f && (_back -= dt) <= 0f)
                foreach (var g in _front)
                    g.SetActive(true);
            if (_stubT > 0f && (_stubT -= dt) <= 0f)
                _stub.SetActive(false);
        }
    }
}
