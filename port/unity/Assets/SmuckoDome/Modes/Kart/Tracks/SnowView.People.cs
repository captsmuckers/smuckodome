using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Who's here: simple stand-ins on Core's named slots (<see cref="Guy(string, int, Transform)"/> is THE place to swap one for
    /// a model). None of them is ever on the road but its hazard's own.</summary>
    public sealed partial class SnowView
    {
        sealed class Being
        {
            public string Slot = "";
            public int K;
            /// <summary>Feet at its origin, facing +z.</summary>
            public Transform Body = null!;
            public Transform? Part;
            public Vec2 Home, Face = V(0, 1);
            public double Y;
            public float Busy;
        }

        readonly List<Being> _beings = new List<Being>();
        readonly List<Renderer> _steam = new List<Renderer>();
        static readonly C[] Suits = { C.Red, C.Teal, C.Yellow, C.Purple, C.Orange, C.Pink, C.Green, C.Blue };

        /// <summary>One person or animal for a slot.</summary>
        Being Guy(string slot, int k, Transform? parent = null)
        {
            var b = new Being { Slot = slot, K = k, Body = Node(slot, parent) };
            var g = b.Body;
            void Skis(ToyMesh m, bool poles)
            {
                foreach (float x in new[] { -0.13f, 0.13f })
                    m.Box(new Vector3(x, 0.02f, 0.1f), new Vector3(0.1f, 0.03f, 1.7f), Suits[(k + 3) % 8]).Box(new Vector3(x, 0.07f, 1.0f), new Vector3(0.1f, 0.03f, 0.2f), Suits[(k + 3) % 8], Quaternion.Euler(-28, 0, 0));
                if (poles)
                    m.Rod(new Vector3(-0.42f, 0.8f, 0.2f), new Vector3(-0.5f, 0.05f, -0.5f), 0.025f, C.Silver, 5).Rod(new Vector3(0.42f, 0.8f, 0.2f), new Vector3(0.5f, 0.05f, -0.5f), 0.025f, C.Silver, 5);
            }
            switch (slot)
            {
                case "skier":
                {
                    GridlockView.Person(g, 800 + k, Suits[k % 8], k >= 8, Suits[(k + 5) % 8]);
                    var m = new ToyMesh().Box(new Vector3(0, 1.57f, 0.2f), new Vector3(0.36f, 0.13f, 0.08f), C.Glass);
                    if (k < 5 || k >= 8)
                        Skis(m, k < 8);
                    else
                        m.Rod(new Vector3(0.34f, 0.72f, 0.2f), new Vector3(0.34f, 0.98f, 0.2f), 0.07f, C.Gold);
                    m.Put(g, "skis", false);
                    break;
                }
                case "ski_racer":
                {
                    // tucked right down: a back, a helmet, arms out in front
                    var m = new ToyMesh().Lathe(new Vector3(0, 0.78f, -0.45f), C.Red, new[] { (0f, 0f), (0.26f, 0.08f), (0.27f, 0.45f), (0.16f, 0.8f), (0f, 0.84f) }, 10, Quaternion.Euler(78, 0, 0)).Ball(new Vector3(0, 0.98f, 0.52f), 0.23f, C.White).Box(new Vector3(0, 0.98f, 0.7f), new Vector3(0.34f, 0.13f, 0.1f), C.Glass);
                    foreach (float x in new[] { -0.17f, 0.17f })
                        m.Rod(new Vector3(x, 0.72f, -0.4f), new Vector3(x * 1.1f, 0.5f, 0.2f), 0.12f, C.Navy).Rod(new Vector3(x * 1.1f, 0.5f, 0.2f), new Vector3(x, 0.06f, -0.12f), 0.09f, C.Navy).Rod(new Vector3(x * 1.3f, 0.86f, 0.25f), new Vector3(x * 0.6f, 0.75f, 0.9f), 0.065f, C.Red).Rod(new Vector3(x * 0.6f, 0.75f, 0.9f), new Vector3(x * 2.4f, 0.8f, -0.75f), 0.025f, C.Silver, 5);
                    m.Box(new Vector3(0, 1.02f, -0.12f), new Vector3(0.36f, 0.04f, 0.4f), C.White, Quaternion.Euler(-12, 0, 0));
                    Skis(m, false);
                    m.Put(g, "racer");
                    break;
                }
                case "rescuer":
                    GridlockView.Person(g, 830 + k, C.Red, k == 2, C.White);
                    b.Part = Node("pole", g);
                    b.Part.localPosition = new Vector3(0.34f, 1.0f, 0.3f);
                    new ToyMesh().Rod(new Vector3(0, -1.0f, 0), new Vector3(0, 2.2f, 0), 0.03f, C.Yellow, 6).Put(b.Part, "pole", false);
                    break;
                case "rescue_dog":
                {
                    var m = new ToyMesh().Lathe(new Vector3(0, 0.5f, -0.42f), C.Cream, new[] { (0f, 0f), (0.21f, 0.08f), (0.23f, 0.4f), (0.25f, 0.75f), (0f, 0.9f) }, 10, Quaternion.Euler(90, 0, 0)).Lathe(new Vector3(0, 0.6f, -0.3f), C.Brown, new[] { (0f, 0f), (0.17f, 0.1f), (0.17f, 0.4f), (0f, 0.5f) }, 9, Quaternion.Euler(90, 0, 0))
                        .Ball(new Vector3(0, 0.78f, 0.56f), 0.2f, C.Cream).Rod(new Vector3(0, 0.72f, 0.62f), new Vector3(0, 0.7f, 0.86f), 0.1f, C.White).Ball(new Vector3(0, 0.74f, 0.88f), 0.05f, C.Black).Ball(new Vector3(-0.09f, 0.85f, 0.71f), 0.03f, C.Black).Ball(new Vector3(0.09f, 0.85f, 0.71f), 0.03f, C.Black)
                        .Rod(new Vector3(-0.17f, 0.88f, 0.5f), new Vector3(-0.23f, 0.62f, 0.52f), 0.06f, C.Brown).Rod(new Vector3(0.17f, 0.88f, 0.5f), new Vector3(0.23f, 0.62f, 0.52f), 0.06f, C.Brown).Rod(new Vector3(-0.13f, 0.5f, 0.56f), new Vector3(0.13f, 0.5f, 0.56f), 0.1f, C.Rust).Rod(new Vector3(0, 0.62f, -0.4f), new Vector3(0, 0.9f, -0.72f), 0.05f, C.Cream);
                    foreach (float x in new[] { -0.13f, 0.13f })
                        foreach (float z in new[] { -0.28f, 0.3f })
                            m.Rod(new Vector3(x, 0.42f, z), new Vector3(x, 0.02f, z + 0.04f), 0.065f, C.Cream);
                    m.Put(g, "dog");
                    break;
                }
                case "raven":
                {
                    new ToyMesh().Lathe(new Vector3(0, 0.16f, -0.2f), C.Black, new[] { (0f, 0f), (0.1f, 0.12f), (0.11f, 0.3f), (0f, 0.44f) }, 8, Quaternion.Euler(75, 0, 0)).Ball(new Vector3(0, 0.3f, 0.2f), 0.09f, C.Black).Rod(new Vector3(0, 0.3f, 0.26f), new Vector3(0, 0.27f, 0.42f), 0.03f, C.Dark, 5).Put(g, "raven", false);
                    b.Part = Node("wings", g);
                    b.Part.localPosition = new Vector3(0, 0.24f, 0);
                    new ToyMesh().Box(new Vector3(-0.3f, 0, 0), new Vector3(0.55f, 0.03f, 0.26f), C.Black).Box(new Vector3(0.3f, 0, 0), new Vector3(0.55f, 0.03f, 0.26f), C.Black).Put(b.Part, "wings", false);
                    break;
                }
                case "ice_fisher":
                    GridlockView.Person(g, 850 + k, Suits[(k * 3 + 1) % 8], false, C.Brown);
                    b.Part = Node("rod", g);
                    new ToyMesh().Rod(new Vector3(0.32f, 0.78f, 0.2f), new Vector3(0.1f, 1.25f, 1.5f), 0.02f, C.Brown, 5).Rod(new Vector3(0.1f, 1.25f, 1.5f), new Vector3(0.1f, 0.05f, 1.6f), 0.008f, C.White, 3).Put(b.Part, "rod", false);
                    break;
                case "bar_crowd": GridlockView.Person(g, 870 + k, Suits[(k * 5 + 2) % 8], k % 3 != 1, k % 4 == 0 ? (C?)null : Suits[(k + 1) % 8]); break;
                case "cable_passenger": GridlockView.Person(g, 890 + k, Suits[(k + 4) % 8], k == 2, Suits[k % 8]); break;
                case "bobsleigh_crew": GridlockView.Person(g, 900 + k, C.Blue, k != 0, C.Yellow); break;
                default: GridlockView.Person(g, 910 + k, C.Navy, false, C.Orange); break;
            }
            return b;
        }

        Transform? _bob;

        void People()
        {
            var deck = L(Bar) + Vector3.up * 0.55f;
            foreach (var slot in T.Slots)
                for (int k = 0; k < slot.Count; k++)
                {
                    if (slot.Id is "yeti" or "lake_beast" or "ski_racer" or "piste_driver" || slot.Id.StartsWith("frozen_", StringComparison.Ordinal))
                        continue;   // (drawn where their hazards, or the ice, are)
                    var b = Guy(slot.Id, k, slot.Id == "cable_passenger" ? _cabin : null);
                    _beings.Add(b);
                    switch (slot.Id)
                    {
                        case "skier":
                            if (k < 5)
                                (b.Home, b.Face) = (CableHut + V(5.8 + 0.4 * (k % 2), 5.5 - 1.7 * k), V(-0.3, -1));
                            else if (k < 8)
                                (b.Home, b.Face, b.Y) = (Bar + V(7.4, -4.5 + 2.4 * (k - 5)), V(1, 0.3 * (k - 6)), 0.55);
                            break;
                        case "bar_crowd":
                            if (k < 12)
                            {
                                var t = Tables[k / 3 % Tables.Length];
                                b.Home = Bar + V(t.x, -t.z - 0.95 + 0.95 * (k % 3));
                                b.Y = 1.56;
                            }
                            else if (k < 15)
                                (b.Home, b.Y) = (Tub + V(Math.Cos(k * 2.1) * 1.2, Math.Sin(k * 2.1) * 1.2), -0.62);
                            else
                                (b.Home, b.Y) = (Bar + V(6.4, -2.6), 2.36);
                            b.Face = Vec2.Normalize(V(1, 0.6 * (Hs(k, 1, 8601) - 0.5)));
                            break;
                        case "rescuer":
                            b.Home = new[] { V(-12.6, -36), V(-13.4, -24.5), V(-10.6, -31) }[k];
                            b.Face = k == 2 ? V(1, 0) : Vec2.Normalize(ChaletMid - b.Home);
                            break;
                        case "rescue_dog": b.Home = V(-12.2, -28.2); b.Face = V(-1, -0.2); break;
                        case "ice_fisher":
                            b.Home = new[] { By(Lap(22, 0.2), -12), By(Lap(22, 0.75), -15), By(Lap(23, 0.3), 14), By(Lap(24, 0.45), -13), By(Lap(24, 0.8), 12.5) }[k];
                            b.Face = Vec2.Normalize(T.AtLap(LapNear(b.Home)) - b.Home + V(0.4, 0.7) * 4f);
                            break;
                        case "cable_passenger":
                            b.Body.localPosition = new Vector3(new[] { -0.85f, 0f, 0.85f }[k % 3], 0.35f, k < 3 ? -0.95f : 0.95f);
                            b.Body.localRotation = Quaternion.Euler(0, k < 3 ? 180f : 0f, 0);
                            break;
                        case "raven":
                            b.Home = V(_pylons[k / 3].x, -_pylons[k / 3].z) + V(-1.6 + 1.6 * (k % 3), 0);
                            b.Y = _pylons[k / 3].y + 0.3 - Lie(b.Home);
                            b.Face = Vec2.Normalize(V(Hs(k, 2, 8601) - 0.5, 1));
                            break;
                    }
                    if (slot.Id == "cable_passenger")
                        continue;
                    b.Body.localPosition = L(b.Home, b.Y);
                    b.Body.localRotation = Along(b.Face);
                }
            // the fishers' holes, stools and lamps; the bob
            var m = new ToyMesh();
            foreach (var b in _beings)
                if (b.Slot == "ice_fisher")
                {
                    var hole = b.Home + b.Face * 1.6f;
                    m.Lathe(U(hole, 0.05), C.Black, new[] { (0.42f, 0f), (0f, 0.005f) }, 14).Lathe(U(hole, 0.03), C.White, new[] { (0.62f, 0f), (0.52f, 0.1f), (0.42f, 0.03f) }, 14).Lathe(U(b.Home + new Vec2(-b.Face.Y, b.Face.X) * 1.1f, 0.03), C.Grey, new[] { (0.2f, 0f), (0.26f, 0.4f), (0.22f, 0.4f), (0f, 0.3f) }, 10).Ball(U(b.Home - new Vec2(-b.Face.Y, b.Face.X) * 0.9f, 0.3), 0.16f, C.Lamp);
                }
            m.Put(Root, "holes in the ice", false);
            _bob = Node("bob");
            new ToyMesh().Lathe(new Vector3(0, 0.45f, -1.9f), C.Yellow, new[] { (0f, 0f), (0.42f, 0.1f), (0.5f, 1.2f), (0.46f, 3f), (0f, 4.1f) }, 12, Quaternion.Euler(90, 0, 0)).Box(new Vector3(-0.42f, 0.06f, 0), new Vector3(0.07f, 0.1f, 3f), C.Silver).Box(new Vector3(0.42f, 0.06f, 0), new Vector3(0.07f, 0.1f, 3f), C.Silver).Box(new Vector3(0, 0.75f, -0.5f), new Vector3(0.62f, 0.3f, 2.4f), C.Dark).Put(_bob, "bob");
            for (int k = 0; k < 16; k++)
                _steam.Add(Cloud(_puff));
        }

        /// <summary>How far round the lap the road is nearest to p.</summary>
        double LapNear(Vec2 p)
        {
            double best = 1e9, s = 0.0;
            for (int i = 0; i < Wp.Count; i++)
            {
                var r = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]);
                if (r.D < best)
                    (best, s) = (r.D, Lap(i, r.T));
            }
            return s;
        }

        void PeopleFrame(double t, float now)
        {
            double slide = SnowMotion.Slide(T.Erupt!, t);
            bool alarm = slide > -T.Erupt!.Warn && slide < T.Erupt.On;
            var run = _run ??= Run(1.0);
            foreach (var b in _beings)
            {
                float mine = Hs(b.K, 3, 8602) * 6.3f;
                switch (b.Slot)
                {
                    case "skier":
                        if (b.K >= 8)
                        {
                            // down beside the piste, turn after turn; straight, arms up, when the snow's behind them
                            double s0 = Lap(14, 0.8), s1 = Lap(20, 0.2), len = s1 - s0, s = s0 + (now * 8.5 + b.K * len / 6.0) % len;
                            double lat = -(12.5 + 2.2 * Math.Sin(now * 1.3 + mine) * (alarm ? 0.1 : 1.0));
                            var p = By(s, lat);
                            float seen = Calm.Level(b.Body, ShortcutDist(p) > 4.5 && RoadDist(p) > 7.5 ? 1f : 0f);
                            Shown(b.Body, seen > 0.02f);
                            b.Body.localScale = Vector3.one * Mathf.Max(0.02f, seen);
                            b.Body.localPosition = L(p);
                            b.Body.localRotation = Along(Going(s)) * Quaternion.Euler(12, -26f * Mathf.Cos(now * 1.3f + mine) * (alarm ? 0f : 1f), -14f * Mathf.Cos(now * 1.3f + mine) * (alarm ? 0f : 1f));
                        }
                        else
                            b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, 16f * Mathf.Sin(now * 0.7f + mine), 2f * Mathf.Sin(now * 1.9f + mine));
                        break;
                    case "bar_crowd":
                    {
                        float beat = now * 2.13f * (alarm ? 1.25f : 1f), hop = Mathf.Abs(Mathf.Sin(beat * Mathf.PI + (b.K % 2) * 1.57f));
                        bool wet = b.K is >= 12 and < 15;
                        b.Body.localPosition = L(b.Home).WithY(L(Bar).y + 0.55f + (float)(wet ? b.Y : b.Y - 0.55) + (wet ? 0.03f : 0.2f) * hop);
                        b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, 34f * Mathf.Sin(beat * 1.57f + mine), (wet ? 3f : 9f) * Mathf.Sin(beat * Mathf.PI + mine));
                        break;
                    }
                    case "rescuer":
                        if (b.K == 2)
                            b.Body.localRotation = Along(b.Face) * Quaternion.Euler(0, 26f * Mathf.Sin(now * 2.4f), 0);
                        else
                            b.Part!.localPosition = new Vector3(0.34f, 0.8f + 0.4f * Mathf.Abs(Mathf.Sin(now * 1.7f + mine)), 0.42f);
                        break;
                    case "rescue_dog":
                        if (b.K == 1)
                        {
                            // alongside whoever's on the lake, off the swept ice
                            var cam = Camera.main;
                            double s0 = Lap(22, 0.05), s1 = Lap(24, 0.9), s = s0 + (s1 - s0) * (0.5 + 0.5 * Math.Sin(now * 0.12));
                            if (cam != null)
                            {
                                var c = Root.InverseTransformPoint(cam.transform.position);
                                double q = LapNear(V(c.x, -c.z));
                                if (q > s0 - 20.0 && q < s1 + 10.0)
                                    s = Math.Clamp(q + 9.0, s0, s1);
                            }
                            b.Y += Math.Clamp(s - b.Y, -13.0 * Time.deltaTime, 13.0 * Time.deltaTime);
                            if (Math.Abs(s - b.Y) > 60.0)
                                b.Y = s;
                            var p = By(b.Y, -9.0);
                            b.Body.localPosition = U(p, 0.05 + 0.22 * Math.Abs(Math.Sin(now * 9.0)));
                            b.Body.localRotation = Along(Going(b.Y)) * Quaternion.Euler(12f * Mathf.Sin(now * 9f), 0, 0);
                        }
                        else
                            b.Body.localRotation = Along(b.Face) * Quaternion.Euler(16f + 7f * Mathf.Sin(now * (Calm.On ? 8.5f : 17f)), 8f * Mathf.Sin(now * 1.1f), 0);
                        break;
                    case "ice_fisher":
                    {
                        bool scared = Vec2.Distance(_beastAt, b.Home) < 9f;
                        b.Busy = Mathf.MoveTowards(b.Busy, scared ? 1f : 0f, Time.deltaTime * (scared ? 0.9f : 0.3f));
                        var away = Vec2.Normalize(b.Home - T.AtLap(LapNear(b.Home)));
                        var p = b.Home + away * (6f * b.Busy);
                        bool runs = b.Busy > 0.02f && b.Busy < 0.99f;
                        b.Body.localPosition = U(p, 0.04 + (runs ? 0.14 * Math.Abs(Math.Sin(now * (Calm.On ? 6.5 : 13.0))) : 0.0));
                        b.Body.localRotation = Along(runs ? (scared ? away : -away) : b.Busy > 0.5f ? -away : b.Face) * Quaternion.Euler(runs ? 12f : 0f, runs ? 0f : 5f * Mathf.Sin(now * 0.5f + mine), 0);
                        Shown(b.Part, b.Busy < (b.Part!.gameObject.activeSelf ? 0.4f : 0.02f));   // (not in and out at the edge)
                        break;
                    }
                    case "raven":
                    {
                        double up = ManorMotion.Smooth(-T.Erupt.Warn - 1.2, -T.Erupt.Warn + 1.0, slide) * (1.0 - ManorMotion.Smooth(4.0, 8.0, slide));
                        float a = now * (0.55f + 0.1f * (b.K % 3)) + b.K * 0.8f, r = (9f + b.K) * (float)up;
                        var o = L(b.Home, b.Y);
                        b.Body.localPosition = o + new Vector3(Mathf.Cos(a) * r, (float)up * (7f + b.K % 4) + 0.3f * Mathf.Sin(now * 2f + mine) * (float)up, Mathf.Sin(a) * r);
                        b.Body.localRotation = up > 0.02 ? Quaternion.Euler(0, -a * 57.3f, -16f) : Along(b.Face) * Quaternion.Euler(0, 25f * Mathf.Sin(now * 0.6f + mine), 0);
                        b.Part!.localScale = up > 0.02 ? new Vector3(1f, 1f, 1f) : new Vector3(0.28f, 1f, 1.5f);
                        b.Part.localRotation = Quaternion.Euler(0, 0, up > 0.02 ? 24f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f) + mine) : 0f);
                        break;
                    }
                }
            }
            // the bob: they argue beside the start; when it comes they ride down on top of it, and turn up at the top again
            var hut = V(-73.5, -140.5);
            Vec2 at = hut, way = Vec2.Normalize(V(-0.6, 0.8));
            double y = Lie(hut);
            bool ride = slide > -0.6 && slide < 4.6;
            if (ride)
            {
                double u = Math.Clamp((slide + 0.6) / 5.2, 0.0, 1.0) * (run.Count - 3);
                int i = (int)u;
                (at, way) = (Vec2.Lerp(run[i].P, run[i + 1].P, (float)(u - i)), Vec2.Normalize(run[i + 1].P - run[i].P));
                y = Lie(at) + 3.4 + 0.5 * Math.Sin(now * 9.0);
            }
            Shown(_bob, slide < 4.6 || slide > 9.0);
            _bob!.localPosition = U(at, y);
            _bob.localRotation = Along(way) * Quaternion.Euler(ride ? 12f + 9f * Mathf.Sin(now * 7f) : 0f, 0, ride ? 14f * Mathf.Sin(now * 5f) : 0f);
            foreach (var b in _beings)
                if (b.Slot == "bobsleigh_crew")
                {
                    Shown(b.Body, _bob.gameObject.activeSelf);
                    b.Body.localPosition = ride ? _bob.localPosition + _bob.localRotation * new Vector3(0, 0.1f, 1.0f - 0.72f * b.K) : L(hut + V(1.2 + 0.9 * (b.K % 2), -1.4 + 0.9 * b.K));
                    b.Body.localRotation = ride ? _bob.localRotation : Along(V(b.K % 2 == 0 ? 1 : -1, 0)) * Quaternion.Euler(0, 24f * Mathf.Sin(now * 1.7f + b.K * 2f), 0);
                }
            // steam off the tub, smoke from the chimneys
            for (int k = 0; k < _steam.Count; k++)
            {
                float f = Mathf.Repeat(now * 0.16f + Hs(k, 1, 8603), 1f);
                bool tub = k < 8;
                var o = tub ? L(Tub).WithY(L(Bar).y + 1.5f) + new Vector3(1.6f * (Hs(k, 2, 8603) - 0.5f), 0, 1.6f * (Hs(k, 3, 8603) - 0.5f)) : k < 12 ? L(HotelMid, 24.5) + new Vector3(3.4f, 0, 6f) : L(ChaletMid, 6.5);
                _steam[k].transform.localPosition = o + new Vector3(2.2f * f, (tub ? 2.6f : 6f) * f, -0.8f * f);
                _steam[k].transform.localScale = Vector3.one * ((tub ? 0.4f : 0.6f) + (tub ? 0.9f : 2.0f) * f);
                SoftPuff.Face(_steam[k].transform, k * 60f + now * 6f);
                SoftPuff.Fade(_steam[k], _mpb!, 0.55f * Mathf.Min(f * 5f, 1f - f));
            }
        }

        List<(Vec2 P, Vec2 N, double S)>? _run;
    }
}
