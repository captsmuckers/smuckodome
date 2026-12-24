using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Who lives on Star Station, on Core's named slots: STAND-INS made in code; to put a model in, change what <see cref="Someone"/> makes for
    /// that slot's id. The specimen is ours: a soft pale body on far too many legs, three eyes that don't agree, nothing to do with anyone's
    /// film. It means no harm; it wants to know what a kart is.
    /// </summary>
    public sealed partial class SpaceView
    {
        sealed class Soul
        {
            public string Slot = "";
            public int K;
            public Transform Body = null!;
            public Transform? Extra;
            /// <summary>Its place (local, Unity) and way it faces, or a beat from A to B.</summary>
            public Vec2 A, B;
            public float Y, Yaw, Fright, Spin;
            public LineRenderer? Line;
        }

        readonly List<Soul> _souls = new List<Soul>();
        readonly List<Vec2> _karts = new List<Vec2>();

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        static void Shown(Component? c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
        }

        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(U(d) - U(Vec2.Zero), Vector3.up);

        // ------------------------------------------------------------------ the specimen

        /// <summary>One of it: a body that bobs, eight legs of two joints, eyes on stalks.</summary>
        public sealed class Critter
        {
            public Transform Body = null!, Trunk = null!;
            public readonly List<(Transform Hip, Transform Knee, float Way)> Legs = new List<(Transform, Transform, float)>();
            public readonly List<Transform> Eyes = new List<Transform>();
        }

        /// <summary>The specimen, 2.6 m long, feet at its origin, nose along +z; shade: only its outline (seen behind glass).</summary>
        Critter Specimen(Transform? parent, Material? shade)
        {
            var c = new Critter { Body = Node("specimen", parent) };
            c.Trunk = Node("trunk", c.Body);
            c.Trunk.localPosition = new Vector3(0, 1.15f, 0);
            void Put(ToyMesh m, Transform at, string n)
            {
                var t = m.Put(at, n, shade == null);
                if (t != null && shade != null)
                    t.GetComponent<Renderer>().sharedMaterial = shade;
            }
            var lie = Quaternion.Euler(90, 0, 0);
            var b = new ToyMesh().Lathe(new Vector3(0, 0, -1.25f), C.Pink, new[] { (0f, 0f), (0.32f, 0.1f), (0.62f, 0.5f), (0.72f, 1.0f), (0.55f, 1.45f), (0.62f, 1.9f), (0.5f, 2.3f), (0f, 2.55f) }, 14, lie, 0.82f)
                .Lathe(new Vector3(0, -0.12f, -1.0f), C.Cream, new[] { (0f, 0f), (0.4f, 0.2f), (0.55f, 0.9f), (0.45f, 1.7f), (0f, 2.15f) }, 12, lie, 0.9f);
            for (int k = 0; k < 7; k++)   // (spots down its back)
                b.Ball(new Vector3(k % 2 == 0 ? 0.16f : -0.2f, 0.52f - Mathf.Abs(k - 3) * 0.03f, -0.85f + k * 0.27f), 0.13f - 0.01f * k, C.Purple, 0.5f);
            // a mouth it's never sure what to do with
            b.Lathe(new Vector3(0, -0.12f, 1.18f), C.Wine, new[] { (0f, 0f), (0.2f, 0.01f), (0.15f, 0.08f), (0f, 0.09f) }, 10, lie, 0.55f);
            foreach (float x in new[] { -0.09f, 0.02f, 0.12f })
                b.Box(new Vector3(x, -0.05f, 1.26f), new Vector3(0.06f, 0.08f, 0.04f), C.White);
            Put(b, c.Trunk, "body");
            for (int k = 0; k < 3; k++)
            {
                var e = Node("eye", c.Trunk);
                e.localPosition = new Vector3((k - 1) * 0.34f, 0.42f, 0.75f - Mathf.Abs(k - 1) * 0.1f);
                float r = k == 1 ? 0.24f : 0.17f, h = k == 1 ? 0.62f : 0.42f;
                Put(new ToyMesh().Rod(Vector3.zero, new Vector3(0, h, 0), 0.055f, C.Pink).Ball(new Vector3(0, h, 0), r, C.White).Ball(new Vector3(0, h, r * 0.62f), r * 0.55f, C.Teal).Ball(new Vector3(0, h, r * 0.95f), r * 0.28f, C.Black), e, "eye");
                c.Eyes.Add(e);
            }
            for (int k = 0; k < 10; k++)
            {
                float side = k % 2 == 0 ? -1f : 1f, z = -0.85f + (k / 2) * 0.42f;
                var hip = Node("hip", c.Trunk);
                hip.localPosition = new Vector3(side * 0.45f, 0.05f, z);
                var knee = Node("knee", hip);
                knee.localPosition = new Vector3(side * 0.62f, 0.62f, 0);
                Put(new ToyMesh().Rod(Vector3.zero, knee.localPosition, 0.09f, C.Pink, 7).Ball(knee.localPosition, 0.13f, C.Purple), hip, "thigh");
                Put(new ToyMesh().Rod(Vector3.zero, new Vector3(side * 0.34f, -1.72f, 0), 0.065f, C.Pink, 6).Ball(new Vector3(side * 0.34f, -1.74f, 0), 0.1f, C.Wine, 0.6f), knee, "shin");
                c.Legs.Add((hip, knee, side));
            }
            return c;
        }

        /// <summary>Its legs going: run 0 (standing, fidgeting) .. 1.</summary>
        void Scuttle(Critter c, float now, float run, Vector3? look = null)
        {
            c.Trunk.localPosition = new Vector3(0, 1.15f + 0.07f * Mathf.Sin(Beat(c.Trunk, now, 3f + 11f * run)), 0);
            c.Trunk.localRotation = Quaternion.Euler(4f * Mathf.Sin(now * 5f) * run, 0, 5f * Mathf.Sin(Beat(c.Trunk, now, 2f + 8f * run, 1)));
            float legs = Beat(c.Trunk, now, 2.4f + 15f * run, 2);
            for (int k = 0; k < c.Legs.Count; k++)
            {
                var (hip, knee, way) = c.Legs[k];
                float ph = legs + k * 2.2f, amp = 6f + 24f * run;
                hip.localRotation = Quaternion.Euler(0, way * amp * Mathf.Sin(ph), way * 0.6f * amp * Mathf.Max(0, Mathf.Cos(ph)));
                knee.localRotation = Quaternion.Euler(0, 0, -way * 0.5f * amp * Mathf.Max(0, Mathf.Cos(ph)));
            }
            for (int k = 0; k < c.Eyes.Count; k++)
            {
                var e = c.Eyes[k];
                var aim = Quaternion.Euler(12f * Mathf.Sin(now * 1.7f + k * 2f), 30f * Mathf.Sin(now * 1.1f + k * 1.3f), 14f * Mathf.Sin(now * 2.1f + k));
                if (look is Vector3 v)
                {
                    var to = v - e.position;
                    if (to.sqrMagnitude > 0.1f)
                        aim = Quaternion.Inverse(c.Trunk.rotation) * Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0, 0, 10f * Mathf.Sin(now * 2f + k));
                }
                e.localRotation = Quaternion.Slerp(Quaternion.identity, aim, 0.75f);
            }
        }

        readonly List<Critter> _shadows = new List<Critter>();

        // ------------------------------------------------------------------ people

        Soul Someone(string slot, int k)
        {
            var s = new Soul { Slot = slot, K = k, Body = Node(slot) };
            _souls.Add(s);
            switch (slot)
            {
                case "deckhand":
                    GridlockView.Person(s.Body, 700 + k, k % 2 == 0 ? C.Orange : C.Yellow, true, C.White);
                    new ToyMesh().Rod(new Vector3(-0.42f, 1.72f, 0.08f), new Vector3(-0.5f, 2.25f, 0.1f), 0.05f, C.TailLamp).Rod(new Vector3(0.42f, 1.72f, 0.08f), new Vector3(0.5f, 2.25f, 0.1f), 0.05f, C.Sign).Put(s.Body, "sticks", false);
                    break;
                case "spacewalker":
                {
                    var m = new ToyMesh();
                    m.Lathe(new Vector3(0, 0.55f, 0), C.White, new[] { (0.2f, 0f), (0.34f, 0.2f), (0.38f, 0.75f), (0.2f, 0.95f), (0f, 0.97f) }, 10, null, 0.8f).Box(new Vector3(0, 1.1f, -0.4f), new Vector3(0.6f, 0.8f, 0.35f), C.Grey)
                        .Ball(new Vector3(0, 1.68f, 0), 0.32f, C.White).Ball(new Vector3(0, 1.68f, 0.13f), 0.26f, C.Gold);
                    foreach (float x in new[] { -1f, 1f })
                        m.Rod(new Vector3(x * 0.16f, 0.65f, 0), new Vector3(x * 0.24f, 0.05f, 0.08f), 0.15f, C.White).Rod(new Vector3(x * 0.34f, 1.35f, 0), new Vector3(x * 0.5f, 0.95f, 0.42f), 0.12f, C.White).Ball(new Vector3(x * 0.5f, 0.95f, 0.42f), 0.14f, C.Orange);
                    m.Rod(new Vector3(0.5f, 0.95f, 0.42f), new Vector3(0.3f, 0.8f, 0.85f), 0.06f, C.Dark).Put(s.Body, "suit", false);
                    s.Extra = new ToyMesh().Ball(Vector3.zero, 0.16f, C.Cold).Put(s.Body, "arc", false);
                    if (s.Extra != null)
                        s.Extra.localPosition = new Vector3(0.28f, 0.78f, 0.92f);
                    break;
                }
                case "scientist":
                    GridlockView.Person(s.Body, 760 + k, C.White, k % 2 == 0);
                    if (k == 2)
                        new ToyMesh().Box(new Vector3(0, 0.95f, 0.6f), new Vector3(0.9f, 0.06f, 0.7f), C.Silver).Box(new Vector3(0, 1.6f, 0.6f), new Vector3(0.9f, 0.06f, 0.7f), C.Silver).Rod(new Vector3(-0.42f, 0.95f, 0.9f), new Vector3(-0.42f, 1.6f, 0.9f), 0.02f, C.Silver, 4).Rod(new Vector3(0.42f, 0.95f, 0.9f), new Vector3(0.42f, 1.6f, 0.9f), 0.02f, C.Silver, 4)
                            .Rod(new Vector3(0, 0.95f, 0.95f), new Vector3(0, 1.6f, 0.95f), 0.02f, C.Silver, 4).Put(s.Body, "cage", false);
                    else
                        new ToyMesh().Rod(new Vector3(0.42f, 1.5f, 0.1f), new Vector3(0.6f, 3.1f, 0.5f), 0.035f, C.Tan, 5).Lathe(new Vector3(0.6f, 3.1f, 0.5f), C.Cream, new[] { (0.36f, 0f), (0.3f, 0.35f), (0f, 0.8f) }, 10, Quaternion.Euler(110, 0, 0)).Put(s.Body, "net", false);
                    break;
                case "barfly":
                {   // every shape of customer
                    var m = new ToyMesh();
                    var skin = new[] { C.Gator, C.Purple, C.Teal, C.Skin2, C.Pink, C.GatorPale, C.Orange }[k % 7];
                    float fat = 0.24f + 0.14f * Hs(k, 1, 9701), tall = 0.85f + 0.5f * Hs(k, 2, 9701);
                    m.Lathe(new Vector3(0, 0.5f, 0), new[] { C.Navy, C.Wine, C.Brown, C.Dark }[k % 4], new[] { (0f, 0f), (fat, 0.02f), (fat * 1.1f, tall * 0.5f), (0.14f, tall * 0.85f), (0f, tall * 0.9f) }, 10);
                    var head = new Vector3(0, 0.5f + tall, 0.05f);
                    if (k % 3 == 0)
                        m.Lathe(head - Vector3.up * 0.15f, skin, new[] { (0f, 0f), (0.17f, 0.05f), (0.3f, 0.3f), (0.22f, 0.55f), (0f, 0.62f) }, 10);
                    else
                        m.Ball(head, 0.27f, skin, k % 3 == 1 ? 1.3f : 0.8f);
                    int eyes = 1 + k % 4;
                    for (int q = 0; q < eyes; q++)
                    {
                        var e = head + new Vector3((q - (eyes - 1) * 0.5f) * 0.17f, 0.12f + (k % 2) * 0.12f, 0.24f);
                        m.Ball(e, 0.075f, C.White).Ball(e + Vector3.forward * 0.055f, 0.035f, C.Black);
                    }
                    if (k % 4 == 2)
                        foreach (float x in new[] { -0.12f, 0.12f })
                            m.Rod(head + Vector3.up * 0.2f, head + new Vector3(x, 0.6f, 0), 0.025f, skin, 5).Ball(head + new Vector3(x, 0.62f, 0), 0.06f, C.Sign);
                    foreach (float x in new[] { -1f, 1f })
                        m.Rod(new Vector3(x * fat, 0.5f + tall * 0.6f, 0), new Vector3(x * 0.3f, 0.5f + tall * 0.4f, 0.42f), 0.065f, skin);
                    m.Lathe(new Vector3(0.3f, 0.5f + tall * 0.4f, 0.45f), C.Glass, new[] { (0f, 0f), (0.06f, 0f), (0.08f, 0.2f), (0f, 0.18f) }, 7).Put(s.Body, "customer", false);
                    break;
                }
                case "gardener":
                    GridlockView.Person(s.Body, 790, C.Green, false, C.Tan);
                    new ToyMesh().Box(new Vector3(-0.18f, 1.05f, 0.24f), new Vector3(0.42f, 0.16f, 0.2f), C.White).Rod(new Vector3(-0.3f, 1.3f, 0.1f), new Vector3(0.1f, 1.02f, 0.24f), 0.03f, C.White, 4).Rod(new Vector3(0.32f, 0.9f, 0.1f), new Vector3(0.36f, 1.0f, 1.1f), 0.06f, C.Silver).Lathe(new Vector3(0, 0.7f, -0.38f), C.Red, new[] { (0f, 0f), (0.2f, 0.03f), (0.2f, 0.6f), (0f, 0.68f) }, 10).Put(s.Body, "flame-thrower", false);
                    s.Extra = Node("nozzle", s.Body);
                    s.Extra.localPosition = new Vector3(0.36f, 1.02f, 1.2f);
                    break;
                case "cleaning_robot":
                    new ToyMesh().Lathe(new Vector3(0, 0.08f, 0), new[] { C.White, C.Yellow, C.Teal }[k % 3], new[] { (0f, 0f), (0.42f, 0f), (0.44f, 0.14f), (0.3f, 0.3f), (0f, 0.34f) }, 14).Ball(new Vector3(0, 0.38f, 0.1f), 0.09f, C.Eye).Box(new Vector3(0, 0.05f, 0.42f), new Vector3(0.8f, 0.08f, 0.14f), C.Dark).Rod(new Vector3(0.2f, 0.3f, -0.1f), new Vector3(0.26f, 0.62f, -0.16f), 0.015f, C.Silver, 4).Ball(new Vector3(0.26f, 0.64f, -0.16f), 0.045f, C.TailLamp).Put(s.Body, "robot", false);
                    break;
                default:   // (more of the crew, up on the galleries)
                    GridlockView.Person(s.Body, 830 + k * 3, new[] { C.Orange, C.Teal, C.Beige }[k % 3], false, k % 2 == 0 ? C.Yellow : (C?)null);
                    break;
            }
            return s;
        }

        void Life()
        {
            foreach (var slot in T.Slots)
                for (int k = 0; k < slot.Count; k++)
                    switch (slot.Id)
                    {
                        case "deckhand":
                        {
                            var s = Someone(slot.Id, k);
                            s.A = s.B = V(k % 2 == 0 ? 9.6 : -9.8 - (k % 3) * 1.4, -18 + k * 5.6);
                            s.Yaw = k % 2 == 0 ? -90 : 90;
                            break;
                        }
                        case "spacewalker":
                        {
                            var s = Someone(slot.Id, k);
                            double u = 24.95 + k * 0.62;
                            s.A = s.B = By(u, k % 2 == 0 ? -11.6 : 11.8);
                            s.Y = (float)RoadY(u) + 1.1f + 0.7f * (k % 3);
                            s.Yaw = k * 80;
                            var line = Node("line");
                            s.Line = line.gameObject.AddComponent<LineRenderer>();
                            s.Line.useWorldSpace = false;
                            s.Line.positionCount = 9;
                            s.Line.widthMultiplier = 0.07f;
                            s.Line.sharedMaterial = SmuckoDome.Game.World.Mats.Shared(new Color(0.95f, 0.5f, 0.15f));
                            s.Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            var root = By(u - 0.12, k % 2 == 0 ? -9.25 : 9.25);
                            s.B = root;
                            break;
                        }
                        case "scientist":
                        {
                            var s = Someone(slot.Id, k);
                            s.Y = k * 1.7f;
                            break;
                        }
                        case "barfly":
                        {
                            if (_barStools.Count == 0)
                                break;
                            var (a, x) = _barStools[(k * 3 + k / 5) % _barStools.Count];
                            var s = Someone(slot.Id, k);
                            var f = Matrix4x4.TRS(U(OnRing(a, SpaceView.RingIn + 0.06)), Quaternion.LookRotation(U(OnRing(a, 50)) - U(OnRing(a, 40)), Vector3.up), Vector3.one);
                            s.A = s.B = Flat(f.MultiplyPoint3x4(new Vector3(x, 0, 1.35f)));
                            s.Y = 0.32f;
                            s.Yaw = f.rotation.eulerAngles.y;
                            break;
                        }
                        case "gardener":
                        {
                            var s = Someone(slot.Id, k);
                            s.A = s.B = By(30.55, -8.6);
                            break;
                        }
                        case "cleaning_robot":
                        {
                            var s = Someone(slot.Id, k);
                            double u = new[] { 1.35, 5.3, 8.6, 13.6, 22.5, 34.4 }[k % 6];
                            s.A = By(u, 7.5);
                            s.B = By(u + 0.35, 7.5);
                            break;
                        }
                    }
            // (the galleries' people: nobody's slot)
            for (int k = 0; k < 9; k++)
            {
                var s = Someone("crew", k);
                double a = k * 0.72 + 0.4;
                s.A = s.B = CoreC + V(Math.Cos(a), Math.Sin(a)) * (HallR - 1.4f);
                s.Y = (float)(Lie(CoreC + V(0, 20)) + new[] { 12.5, 21.5, 12.5 }[k % 3]);
                var to = CoreC - s.A;
                s.Yaw = Along(to).eulerAngles.y;
            }
            for (int k = 0; k < 8; k++)
            {
                var s = Someone("crew", 20 + k);
                double a = -20 + k * 26;
                s.A = OnRing(a, SpaceView.RingIn + 1.1);
                s.B = OnRing(a + 7, SpaceView.RingIn + 1.1);
                s.Y = 5.6f;
            }
            var shade = SmuckoDome.Game.World.Mats.Unlit(new Color(0.03f, 0.05f, 0.05f), "star_shade");
            for (int k = 0; k < 3; k++)
                _shadows.Add(Specimen(null, shade));
        }

        void LifeFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            var lander = T.Hazards.Find(h => h.Id == "lander")!;
            double breach = StarMotion.Breach(T.Erupt, t);
            StarMotion.Lander(lander, t, out double away, out double ly);
            bool duck = away < 0.5 && ly < 8.0;
            float dt = Time.deltaTime;
            foreach (var s in _souls)
            {
                float ph = s.K * 1.7f;
                switch (s.Slot)
                {
                    case "deckhand":
                    {
                        s.Fright = Mathf.MoveTowards(s.Fright, duck ? 1f : 0f, dt * (duck ? 5f : 1.6f));
                        s.Body.localPosition = U(s.A, 0.05 + 0.18 * s.Fright);
                        s.Body.localRotation = Quaternion.Euler(0, s.Yaw + 18f * Mathf.Sin(now * 1.6f + ph), 0) * Quaternion.Euler(86f * s.Fright, 0, (1f - s.Fright) * 7f * Mathf.Sin(now * 4f + ph));
                        break;
                    }
                    case "spacewalker":
                    {
                        bool near = _karts.Exists(k => Vec2.DistanceSquared(k, s.A) < 144f);
                        s.Spin = Mathf.MoveTowards(s.Spin, near ? 1f : 0f, dt * (near ? 3f : 0.35f));
                        s.Yaw += dt * 520f * s.Spin;
                        var at = U(s.A, s.Y + 0.3f * Mathf.Sin(now * 0.7f + ph) + 0.8f * s.Spin);
                        s.Body.localPosition = at;
                        s.Body.localRotation = Quaternion.Euler(20f * Mathf.Sin(now * 0.4f + ph) + s.Yaw * 0.6f * s.Spin, s.Yaw, 12f * Mathf.Sin(now * 0.55f + ph));
                        Shown(s.Extra, s.Spin < 0.1f && (Calm.On || Mathf.Sin(now * 31f + ph * 9f) > 0.1f && Mathf.Sin(now * 1.3f + ph) > -0.3f));
                        var root = U(s.B, Lie(s.B) + 2.0);
                        for (int q = 0; q < 9; q++)
                        {
                            float f = q / 8f;
                            s.Line!.SetPosition(q, Vector3.Lerp(root, at + Vector3.up * 0.9f, f) + new Vector3(Mathf.Sin(f * 9f + now), Mathf.Cos(f * 7f + now * 1.3f), 0) * (0.35f * Mathf.Sin(f * Mathf.PI)));
                        }
                        break;
                    }
                    case "scientist":
                    {   // down the spoke against the karts, close by the wall, over and over; whatever it is, they've just missed it
                        double run = 6.0, len = SegLen(13) + SegLen(14) + SegLen(15), at = (now * run + s.Y) % (len + 24.0);
                        Shown(s.Body, at < len);
                        double d = len - at, u = 13;
                        while (u < 15 && d > SegLen((int)u))
                            d -= SegLen((int)u++);
                        u += Math.Clamp(d / SegLen((int)u), 0.0, 1.0);
                        var p = By(u, -7.4);
                        s.Body.localPosition = L(p, 0.05 + 0.13 * Math.Abs(Math.Sin(now * 9f + ph)));
                        s.Body.localRotation = Along(-Way(Math.Min(u, 15.98))) * Quaternion.Euler(10f, 0, 7f * Mathf.Sin(now * 9f + ph));
                        break;
                    }
                    case "barfly":
                    {
                        float f = (float)breach;
                        s.Body.localPosition = U(s.A, s.Y + 0.05f * f * Mathf.Sin(now * (Calm.On ? 3f : 38f) + ph));
                        bool near = _karts.Exists(k => Vec2.DistanceSquared(k, s.A) < 500f);
                        s.Fright = Mathf.MoveTowards(s.Fright, near ? 1f : 0f, dt * 2.5f);
                        s.Body.localRotation = Quaternion.Euler(0, s.Yaw + 180f * (1f - s.Fright) + 25f * s.Fright * Mathf.Sin(now * 1.3f + ph), 0) * Quaternion.Euler(10f * s.Fright, 0, 5f * Mathf.Sin(now * 1.7f + ph) + 9f * f * Mathf.Sin(now * (Calm.On ? 2.6f : 21f) + ph));
                        break;
                    }
                    case "gardener":
                    {
                        var fly = T.Hazards.Find(h => h.Id == "flytrap")!;
                        s.Body.localPosition = L(s.A, 0.03);
                        s.Body.localRotation = Along(fly.A - s.A) * Quaternion.Euler(0, 16f * Mathf.Sin(now * 1.1f), 4f * Mathf.Sin(now * 2f));
                        break;
                    }
                    case "cleaning_robot":
                    {
                        float len = Vec2.Distance(s.A, s.B), go = Mathf.PingPong(now * 1.1f + ph * 2f, len);
                        bool back = Mathf.Repeat(now * 1.1f + ph * 2f, len * 2f) > len, near = _karts.Exists(k => Vec2.DistanceSquared(k, s.A) < 64f);
                        s.Fright = Mathf.MoveTowards(s.Fright, near ? 1f : 0f, dt * 5f);
                        s.Body.localPosition = L(Vec2.Lerp(s.A, s.B, go / len), 0.05 + 0.12 * s.Fright * Math.Abs(Math.Sin(now * (Calm.On ? 6f : 22f))));
                        s.Body.localRotation = Along(back ? s.A - s.B : s.B - s.A) * Quaternion.Euler(0, (Calm.On ? 60f : 200f) * s.Fright * Mathf.Sin(now * (Calm.On ? 3f : 12f)), 0);
                        break;
                    }
                    default:
                    {
                        float len = Vec2.Distance(s.A, s.B);
                        bool still = len < 0.1f;
                        float way = Beat(s.Body, now, 1.1f + 2.6f * (float)breach) + ph * 3f, go = still ? 0f : Mathf.PingPong(way, len);
                        bool back = !still && Mathf.Repeat(way, len * 2f) > len;
                        s.Body.localPosition = U(still ? s.A : Vec2.Lerp(s.A, s.B, go / len), s.Y + 0.05 * Math.Abs(Math.Sin(now * (still ? 1.5 : 7) + ph)));
                        s.Body.localRotation = (still ? Quaternion.Euler(0, s.Yaw + 30f * Mathf.Sin(now * 0.6f + ph), 0) : Along(back ? s.A - s.B : s.B - s.A)) * Quaternion.Euler(0, 0, 4f * Mathf.Sin(now * (still ? 1.1f : 7f) + ph));
                        break;
                    }
                }
            }
            Shadows(t, now);
        }

        /// <summary>The same thing, seen where nobody can reach it: over the ring's skylights, along outside the avenue's windows, up in the
        /// service deck's pipes; always going the way the karts go, always a bit ahead.</summary>
        void Shadows(double t, float now)
        {
            for (int k = 0; k < _shadows.Count; k++)
            {
                var c = _shadows[k];
                double w = (t + k * 5.0) % 13.0, f = w / 4.5;
                bool on = f < 1.0;
                Shown(c.Body, on);
                if (!on)
                    continue;
                int turn = (int)Math.Floor((t + k * 5.0) / 13.0);
                if (k == 0)
                {   // (over the skylights, belly to the glass)
                    double a = 10 + 45 * (turn % 4) + 42 * f;
                    var d = OnRing(a + 1, 49) - OnRing(a, 49);
                    c.Body.localPosition = U(OnRing(a, 49 + 1.5 * Math.Sin(w * 2)), RingHigh + 0.55);
                    c.Body.localRotation = Along(d);
                }
                else if (k == 1)
                {   // (outside the avenue's windows, on the wall)
                    double u = 1.0 + 1.3 * f;
                    c.Body.localPosition = U(By(u, -WallOff - 0.75), RoadY(u) + 3.6 + 0.6 * Math.Sin(w * 3));
                    c.Body.localRotation = Along(Way(u)) * Quaternion.Euler(0, 0, -90);
                }
                else
                {   // (round the bend ahead, high up)
                    double u = 33.2 + 2.2 * f;
                    c.Body.localPosition = U(By(u, -5.6), RoadY(u) + 8.75);
                    c.Body.localRotation = Along(Way(u)) * Quaternion.Euler(0, 0, 180);
                }
                Scuttle(c, now + k, 0.9f);
            }
        }
    }
}
