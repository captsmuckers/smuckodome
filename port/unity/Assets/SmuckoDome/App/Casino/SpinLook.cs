using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using W = SmuckoDome.Core.Casino.WheelRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What THE BIG SPIN looks like (2026-12-23): enamel wedges in a walnut and brass wheel, a peg between every two slots, a ring of
    /// running bulbs behind it, a leather flapper that each peg bends and lets go. The wheel's angle is the table's
    /// (<see cref="SpinTable.SpinT"/>, <see cref="SpinTable.ShownAngle"/>), worked out again for every picture. The slot under the
    /// flapper gets a lit frame while the result shows. Looks only. In its own (Godot) frame the wheel's face looks to -x.
    /// </summary>
    public sealed class SpinLook : MonoBehaviour
    {
        const float PegR = CasinoRoom.SpinR - 0.035f, FlapY = CasinoRoom.SpinR + 0.17f, FlapLen = 0.225f;
        SpinTable _t = null!;
        public readonly LookClock Clock = new LookClock();
        Transform? _flapper, _frame;
        Material? _frameMat;
        float _bend, _bendV, _lit;
        double _was;

        /// <summary>Root: the wheel's holder; disc: what turns.</summary>
        public static SpinLook? Make(SpinTable t, Transform root, Transform disc)
        {
            if (!Bld.Draws)
                return null;
            var k = root.gameObject.AddComponent<SpinLook>();
            k._t = t;
            k.Stand(root);
            k.Wheel(disc);
            k.Flapper(root);
            return k;
        }

        static Material Enamel(Rgba c)
        {
            // (a little light of its own: the wheel is read from across the room)
            // (cream and blue lie side by side and go by eight times a second in a spin: the cream is darker and the blue lighter than the
            // buttons' colours, nearly the same brightness, so it turns without flickering. The numbers still stand out: dark on cream, white on blue)
            bool cream = c.R + c.G + c.B > 2.4f, blue = c.B > 0.9f && c.R < 0.2f;
            if (blue)
                c = c.Lerp(new Rgba(1, 1, 1), 0.25f);
            float k = cream ? 0.46f : 0.70f;
            var m = Mats.Glowing(new Color(c.R * k, c.G * k, c.B * k, 1f), new Color(c.R * c.R, c.G * c.G, c.B * c.B) * 0.05f, "wheel enamel");
            m.SetFloat("_Smoothness", 0.42f);
            return m;
        }

        void Stand(Transform root)
        {
            const float r = CasinoRoom.SpinR;
            float y0 = -CasinoRoom.Spin.Y;
            var b = new KitBuilder(root, default, default, "wheel stand");
            // the ring behind the wheel, with the bulbs
            b.Turn(CasinoKit.Walnut, new[] { new Vector2(0, 0), new Vector2(r + 0.17f, 0), new Vector2(r + 0.19f, 0.02f), new Vector2(r + 0.19f, 0.09f), new Vector2(r + 0.17f, 0.11f), new Vector2(r + 0.03f, 0.11f), new Vector2(r + 0.02f, 0.10f), new Vector2(0, 0.10f) },
                new Vec3(0.10f, 0, 0), new Vec3(0, 0, 90), 72);
            foreach (float q in new[] { r + 0.185f, r + 0.035f })
                b.Bar(CasinoKit.Brass, Ring(q, -0.012f), 0.022f, 0.022f, true, 8);
            var bulbs = new List<Vec3>();
            for (int i = 0; i < 48; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 48f;
                bulbs.Add(new Vec3(-0.012f, Mathf.Cos(a) * (r + 0.11f), Mathf.Sin(a) * (r + 0.11f)));
            }
            b.Bulbs(bulbs, new Vec3(-1, 0, 0), 0.021f, CasinoKit.Amber);
            // the foot: two legs to a heavy base
            foreach (float s in new[] { -1f, 1f })
            {
                b.Bar(CasinoKit.Walnut, new[] { new Vec3(0.13f, -0.55f, s * 0.95f), new Vec3(0.13f, y0 + 0.16f, s * 1.30f) }, 0.12f, 0.16f, false, 4);
                b.Box(CasinoKit.OldBrass, new Vec3(0.30f, 0.05f, 0.30f), new Vec3(0.13f, y0 + 0.19f, s * 1.30f), 0.012f);
            }
            b.Box(CasinoKit.Walnut, new Vec3(0.46f, 0.15f, 3.1f), new Vec3(0.10f, y0 + 0.085f, 0), 0.025f);
            b.Box(CasinoKit.OldBrass, new Vec3(0.48f, 0.035f, 3.12f), new Vec3(0.10f, y0 + 0.018f, 0), 0.008f);
            b.Done();
        }

        static List<Vec3> Ring(float r, float x, int n = 72)
        {
            var o = new List<Vec3>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                o.Add(new Vec3(x, Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return o;
        }

        void Wheel(Transform disc)
        {
            const float r = CasinoRoom.SpinR, r0 = 0.40f, r1 = r - 0.085f;
            int n = _t.Layout.Count;
            var b = new KitBuilder(disc, default, default, "wheel");
            var enamel = new Material[SpinTable.SegCol.Length];
            for (int i = 0; i < enamel.Length; i++)
                enamel[i] = Enamel(SpinTable.SegCol[i]);
            var turn = new Vec3(0, 0, 90);   // (the lathe's up = towards the player)
            b.Turn(CasinoKit.Mahogany, new[] { new Vector2(0, 0.045f), new Vector2(r - 0.01f, 0.045f), new Vector2(r + 0.004f, 0.06f), new Vector2(r + 0.004f, 0.165f), new Vector2(r - 0.012f, 0.187f),
                new Vector2(r1 + 0.012f, 0.192f), new Vector2(r1 - 0.004f, 0.172f), new Vector2(0, 0.160f) }, default, turn, 100);
            b.Bar(CasinoKit.Brass, Ring(r1 + 0.004f, -0.186f, 100), 0.016f, 0.016f, true, 8);
            b.Bar(CasinoKit.Brass, Ring(r - 0.004f, -0.182f, 100), 0.014f, 0.014f, true, 8);
            for (int k = 0; k < n; k++)
            {
                double step = Math.PI * 2 / n;
                b.Board(enamel[_t.Layout[k]], Wedge(k * step, (k + 1) * step, r0, r1, 6), 0.014f, new Vec3(-0.172f, 0, 0), new Vec3(0, -90, 0));
                float c = (float)Math.Cos(k * step), s = (float)Math.Sin(k * step), xf = -0.182f;
                b.Bar(CasinoKit.Brass, new[] { new Vec3(xf, c * r0, s * r0), new Vec3(xf, c * r1, s * r1) }, 0.015f, 0.012f, false, 6);
                // the peg: turned brass with a ball on it
                b.Turn(CasinoKit.Brass, new[] { new Vector2(0.026f, 0.18f), new Vector2(0.026f, 0.196f), new Vector2(0.013f, 0.206f), new Vector2(0.013f, 0.262f), new Vector2(0.021f, 0.272f), new Vector2(0.024f, 0.287f), new Vector2(0.018f, 0.302f), new Vector2(0, 0.309f) },
                    new Vec3(0, c * PegR, s * PegR), turn, 14);
            }
            // the hub
            b.Turn(CasinoKit.Walnut, new[] { new Vector2(r0 + 0.035f, 0.17f), new Vector2(r0 + 0.035f, 0.195f), new Vector2(r0 + 0.01f, 0.215f), new Vector2(0.27f, 0.232f), new Vector2(0, 0.232f) }, default, turn, 64);
            b.Bar(CasinoKit.Brass, Ring(r0 + 0.030f, -0.198f), 0.022f, 0.022f, true, 10);
            b.Turn(CasinoKit.Brass, new[] { new Vector2(0.245f, 0.225f), new Vector2(0.245f, 0.245f), new Vector2(0.225f, 0.262f), new Vector2(0.17f, 0.266f), new Vector2(0.155f, 0.280f), new Vector2(0.14f, 0.310f), new Vector2(0.10f, 0.338f), new Vector2(0.05f, 0.352f), new Vector2(0, 0.355f) }, default, turn, 48);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                b.Ball(CasinoKit.OldBrass, 0.017f, new Vec3(-0.226f, Mathf.Cos(a) * 0.335f, Mathf.Sin(a) * 0.335f), 1f, 12);
            }
            b.Done();
            // the winning slot's frame
            _frameMat = Mats.Glowing(new Color(1f, 0.85f, 0.5f), Color.black, "wheel win");
            var f = new KitBuilder(disc, default, default, "win frame");
            var line = new List<Vec3>();
            foreach (var p in Wedge(0, Math.PI * 2 / n, r0 + 0.05f, r1 - 0.012f, 6, 0.012f))
                line.Add(new Vec3(-0.190f, p.y, p.x));
            f.Bar(_frameMat, line, 0.024f, 0.016f, true, 8);
            f.Done();
            _frame = f.Go!.transform;
            _frame.gameObject.SetActive(false);
        }

        /// <summary>A slot's outline as a board's (x = the wheel's z, y = its y). inset: metres in from its two sides.</summary>
        static List<Vector2> Wedge(double a0, double a1, float r0, float r1, int seg, float inset = 0f)
        {
            var o = new List<Vector2>();
            foreach (bool outer in new[] { false, true })
                for (int i = 0; i <= seg; i++)
                {
                    float r = outer ? r1 : r0, e = inset / r;
                    double a = outer ? Mathf.Lerp((float)a1 - e, (float)a0 + e, i / (float)seg) : Mathf.Lerp((float)a0 + e, (float)a1 - e, i / (float)seg);
                    o.Add(new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * r);
                }
            return o;
        }

        void Flapper(Transform root)
        {
            var b = new KitBuilder(root, default, default, "flapper post");
            b.Box(CasinoKit.Brass, new Vec3(0.30f, 0.05f, 0.09f), new Vec3(-0.13f, FlapY + 0.045f, 0), 0.012f);
            b.Rod(CasinoKit.Brass, 0.030f, 0.09f, new Vec3(-0.27f, FlapY, 0), new Vec3(0, 0, 90), 0.008f, 20);
            b.Done();
            var f = new KitBuilder(root, new Vec3(-0.27f, FlapY, 0), default, "flapper");
            f.Board(CasinoKit.Leather(new Rgba(0.55f, 0.12f, 0.06f)), new[] { new Vector2(-0.034f, 0.01f), new Vector2(-0.030f, -FlapLen * 0.7f), new Vector2(-0.007f, -FlapLen), new Vector2(0.007f, -FlapLen), new Vector2(0.030f, -FlapLen * 0.7f), new Vector2(0.034f, 0.01f) },
                0.036f, default, new Vec3(0, -90, 0));
            f.Box(CasinoKit.Brass, new Vec3(0.046f, 0.055f, 0.080f), new Vec3(0, -0.018f, 0), 0.010f);
            f.Done();
            _flapper = f.Go!.transform;
        }

        /// <summary>The stand's body, under the kit's desk: its front to the player (+X).</summary>
        public static void Console(Transform root, Vec3 c, Vec3 n, Vec3 d)
        {
            var b = new KitBuilder(root, default, default, "spin console");
            b.Desk(c, n, d, SpinTable.DeskW, SpinTable.DeskDepth);
            b.Pedestal(new Vec3(0.36f, 0.82f, SpinTable.DeskW - 0.10f), new Vec3(c.X - SpinTable.Out * 0.04f, L.C.Y, c.Z), CasinoKit.Lacquer(CasinoKit.Oxblood));
            b.Done();
        }

        /// <summary>The board behind the name over the wheel.</summary>
        public static void Marquee(Transform root)
        {
            var b = new KitBuilder(root, L.At(CasinoRoom.Spin + new Vec3(SpinTable.Out * 0.20f, 2.62f, 0)), default, "spin marquee");
            b.Box(CasinoKit.Walnut, new Vec3(0.09f, 0.84f, 2.95f), default, 0.03f);
            b.Bar(CasinoKit.Brass, new[] { new Vec3(0.045f, -0.40f, -1.45f), new Vec3(0.045f, -0.40f, 1.45f), new Vec3(0.045f, 0.40f, 1.45f), new Vec3(0.045f, 0.40f, -1.45f) }, 0.022f, 0.022f, true, 8);
            foreach (float s in new[] { -1f, 1f })   // (two brass stays down to the ring)
                b.Rod(CasinoKit.Brass, 0.022f, 0.62f, new Vec3(-0.28f, -0.68f, s * 0.75f), default, 0.004f, 14);
            b.Done();
        }

        // ------------------------------------------------------------------ every picture

        /// <summary>How far a peg holds the flapper aside (radians) when the wheel stands at `slots` (whole = a peg right under the flapper): it
        /// takes the flapper along after the top and lets go.</summary>
        public static float Push(double slots, int n)
        {
            double f = slots - Math.Floor(slots), way = f * Math.PI * 2 / n * PegR;
            return way < 0.062 ? Mathf.Atan((float)way / (FlapLen - 0.03f)) : 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            double since = Clock.Since(), a = _t.ShownAngle;
            if (_t.SpinT >= 0.0)
            {
                double tt = Math.Min(_t.SpinT + since, _t.SpinW0 / W.Friction);
                a = _t.SpinA0 + _t.SpinW0 * tt - 0.5 * W.Friction * tt * tt;
            }
            _t.Disc!.localRotation = Bld.EulerDeg(new Vec3((float)(-a * 180.0 / Math.PI), 0, 0));
            int n = _t.Layout.Count;
            double slots = a / (Math.PI * 2) * n, went = slots - _was;
            _was = slots;
            float push = Push(slots, n);
            if (went > 0.5)   // (pegs pass faster than pictures: it lies on them)
                push = Mathf.Max(push, 0.22f);
            // let go, it swings back with one small overshoot
            _bendV += (-900f * _bend - 32f * _bendV) * Mathf.Min(dt, 0.02f);
            _bend += _bendV * Mathf.Min(dt, 0.02f);
            if (_bend < push)
            {
                _bend = push;
                _bendV = 0f;
            }
            _flapper!.localRotation = Bld.EulerDeg(new Vec3(_bend * Mathf.Rad2Deg, 0, 0));
            bool still = _t.SpinT < 0.0 || _t.SpinT + since >= _t.SpinW0 / W.Friction;   // (never lit before it stands)
            bool show = still && (_t.Cs.Get("ph", "bets") as string) == "show";
            _lit = Mathf.MoveTowards(_lit, show ? 1f : 0f, dt / (SmuckoDome.Game.Feel.Flashing.Reduced ? 0.7f : 0.35f));
            if (_frame!.gameObject.activeSelf != _lit > 0f)
                _frame.gameObject.SetActive(_lit > 0f);
            if (_lit > 0f)
            {
                int k = (int)(((long)Math.Floor(slots) % n + n) % n);
                if (show)
                    _frame.localRotation = Bld.EulerDeg(new Vec3(k * 360f / n, 0, 0));
                _frameMat!.SetColor("_EmissionColor", new Color(1f, 0.74f, 0.32f) * (_lit * (SmuckoDome.Game.Feel.Flashing.Reduced ? 3f : 3.2f + 0.8f * Mathf.Sin(Time.time * 4f))));
            }
        }
    }
}
