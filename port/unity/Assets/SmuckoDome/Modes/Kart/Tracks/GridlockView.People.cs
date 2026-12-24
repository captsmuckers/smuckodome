using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Gridlock's people and rats: stand-ins the size of Core's slots, one mesh each, until real models take the slots.</summary>
    public sealed partial class GridlockView
    {
        sealed class Walker
        {
            public Transform Body = null!;
            public KartSlot Slot = null!;
            /// <summary>Its beat: from A to B and back (a commuter: along the shortcut), its own number, how far it has jumped aside.</summary>
            public Vec2 A, B, Aside;
            public int K;
            public float Hop, Y;
        }

        readonly List<Walker> _people = new List<Walker>();
        readonly List<Vec2> _karts = new List<Vec2>();

        static readonly C[] Coats = { C.Navy, C.Grey, C.Brown, C.Wine, C.Teal, C.Beige, C.Dark, C.Purple, C.Red, C.Blue, C.Green, C.Orange };
        static readonly C[] Skins = { C.Skin1, C.Skin2, C.Skin3 };
        static readonly C[] Hairs = { C.Black, C.Brown, C.Rust, C.Grey, C.Gold };

        /// <summary>Someone 1.8 m tall, facing +z: a coat, legs, a big head, a hat or hair, a bag; up = both arms in the air.</summary>
        internal static Transform? Person(Transform parent, int seed, C? coat = null, bool up = false, C? hat = null)
        {
            float H(int k) => RockMesh.Hash(Math.Abs(seed), k, 8501);
            var m = new ToyMesh();
            C c = coat ?? Coats[(int)(H(1) * (Coats.Length - 0.01f))], skin = Skins[(int)(H(2) * 2.99f)], hair = Hairs[(int)(H(3) * 4.99f)];
            C legs = H(4) < 0.5f ? C.Dark : C.Navy;
            foreach (float x in new[] { -0.1f, 0.1f })
                m.Rod(new Vector3(x, 0.05f, x * 0.9f), new Vector3(x, 0.72f, 0), 0.085f, legs).Box(new Vector3(x, 0.05f, x * 0.9f + 0.06f), new Vector3(0.14f, 0.1f, 0.28f), C.Black);
            m.Lathe(new Vector3(0, 0.55f, 0), c, new[] { (0.22f, 0f), (0.21f, 0.25f), (0.25f, 0.62f), (0.12f, 0.76f), (0f, 0.78f) }, 10, null, 0.75f);
            foreach (float x in new[] { -1f, 1f })
            {
                var s = new Vector3(x * 0.24f, 1.18f, 0);
                var e = up ? new Vector3(x * 0.42f, 1.75f, 0.08f) : new Vector3(x * 0.32f, 0.74f, x * 0.14f);
                m.Rod(s, e, 0.07f, c).Ball(e, 0.085f, skin);
            }
            m.Ball(new Vector3(0, 1.52f, 0), 0.22f, skin, 1.1f);
            foreach (float x in new[] { -0.08f, 0.08f })
                m.Ball(new Vector3(x, 1.56f, 0.18f), 0.045f, C.White).Ball(new Vector3(x, 1.56f, 0.215f), 0.022f, C.Black);
            m.Ball(new Vector3(0, 1.49f, 0.22f), 0.04f, skin);
            if (hat is C hc)
                m.Lathe(new Vector3(0, 1.6f, 0), hc, new[] { (0.29f, 0f), (0.24f, 0.03f), (0.23f, 0.12f), (0.12f, 0.24f), (0f, 0.26f) }, 12);
            else if (H(5) < 0.3f)
                m.Lathe(new Vector3(0, 1.64f, 0), C.Dark, new[] { (0.33f, 0f), (0.2f, 0.02f), (0.19f, 0.17f), (0f, 0.19f) }, 12);
            else
                m.Lathe(new Vector3(0, 1.5f, -0.05f), hair, new[] { (0.2f, H(6) < 0.4f ? -0.18f : 0.02f), (0.24f, 0.08f), (0.19f, 0.22f), (0f, 0.29f) }, 10);
            if (!up && H(7) < 0.5f)
                m.Box(new Vector3(0.36f, 0.55f, 0.12f), new Vector3(0.1f, 0.3f, 0.42f), C.Brown);
            return m.Put(parent, "person", false);
        }

        Transform? Rat(Transform parent)
            => new ToyMesh().Lathe(new Vector3(0, 0.13f, -0.2f), C.Dark, new[] { (0f, 0f), (0.11f, 0.08f), (0.12f, 0.22f), (0.06f, 0.42f), (0f, 0.47f) }, 8, Quaternion.Euler(90, 0, 0))
                .Ball(new Vector3(-0.07f, 0.23f, 0.12f), 0.05f, C.Pink).Ball(new Vector3(0.07f, 0.23f, 0.12f), 0.05f, C.Pink).Ball(new Vector3(0.04f, 0.19f, 0.19f), 0.02f, C.Eye).Ball(new Vector3(-0.04f, 0.19f, 0.19f), 0.02f, C.Eye)
                .Rod(new Vector3(0, 0.12f, -0.2f), new Vector3(0, 0.06f, -0.55f), 0.018f, C.Pink, 5).Put(parent, "rat", false);

        void Crowds()
        {
            foreach (var slot in T.Slots)
                for (int k = 0; k < slot.Count; k++)
                {
                    var w = new Walker { Slot = slot, K = k };
                    switch (slot.Id)
                    {
                        case "pedestrian":
                        {
                            double s = T.LapLen * (k + 0.5) / slot.Count;
                            for (int q = 0; q < 40 && !(Street(T.AtLap(s)) && Street(T.AtLap(s + 8.0)) && T.RoadDist(T.AtLap(s)).D < 0.5); q++)
                                s = (s + 6.0) % T.LapLen;
                            var d = DirAtLap(s);
                            float side = k % 2 == 0 ? 1f : -1f;
                            var r = new Vec2(-d.Y, d.X) * side;
                            w.A = T.AtLap(s) + r * 7.6f;
                            w.B = w.A + d * 7f;
                            if (RoadDist(w.B) < 7.3 || RoadDist(w.A) < 7.3 || ShortcutDist(w.A) < 5.0 || ShortcutDist(w.B) < 5.0)
                                w.B = w.A;
                            if (RoadDist(w.A) < 7.0 || ShortcutDist(w.A) < 5.0)
                                continue;
                            w.Aside = r;
                            break;
                        }
                        case "commuter":
                            break;
                        case "bellhop":
                        {
                            var g = T.Openings[0];
                            w.A = w.B = (k == 0 ? g.A : g.B) + V(-1.3, k == 0 ? 0.9 : -0.9);
                            w.Aside = V(0, k == 0 ? -1.5 : 1.5);
                            break;
                        }
                        case "builder":
                            w.A = w.B = AlleyTrack.Site.Position + V(4.0 + 3.6 * k, 24.8 - (k % 2) * 6.0);
                            w.Y = (float)(SiteFloor * (1 + k % 3) + 0.2);
                            break;
                        case "rat":
                        {
                            var c = _cuts[1];
                            double s = c.Roof0 + 5.0 + (c.Roof1 - c.Roof0 - 14.0) * k / slot.Count;
                            var d = DirAtLap(s);
                            w.A = T.AtLap(s) + new Vec2(-d.Y, d.X) * (k % 2 == 0 ? 5.6f : -5.6f);
                            w.B = w.A + d * 4f;
                            w.Y = (float)FloorAt(w.A) + 0.12f;
                            if (RoadDist(w.B) < 5.0 || RoadDist(w.B) > 6.8)
                                w.B = w.A;
                            w.Aside = d * 9f;
                            break;
                        }
                        default:
                            continue;   // (a cabbie, a bin man, a hot dog seller: their hazards' own)
                    }
                    w.Body = Node(slot.Id);
                    var look = slot.Id == "rat" ? Rat(w.Body) : Person(w.Body, k * 7 + slot.Id.Length * 31, slot.Id == "bellhop" ? C.Wine : slot.Id == "builder" ? C.Orange : (C?)null,
                        slot.Id == "commuter" && k % 3 == 0, slot.Id == "bellhop" ? C.Red : slot.Id == "builder" ? C.Yellow : (C?)null);
                    if (look != null)
                        _people.Add(w);
                }
        }

        void PeopleFrame(double t, float now)
        {
            _karts.Clear();
            foreach (var v in M.Game.Vehicles())
                _karts.Add(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z));
            KartHazard? jam = T.Hazards.Find(h => h.Id == "commuters");
            float rush = (float)CityMotion.Rush(T.Erupt, t);
            foreach (var w in _people)
            {
                float ph = w.K * 1.7f, run = w.Slot.Id == "rat" ? 2.2f : 1.1f + 1.2f * rush;
                if (w.Slot.Id == "commuter")
                {
                    Commute(w, jam!, t, now);
                    continue;
                }
                float len = Vec2.Distance(w.A, w.B), way = Beat(w.Body, now, run) + ph * 3f, go = len < 0.1f ? 0f : Mathf.PingPong(way, len);
                bool back = len > 0.1f && Mathf.Repeat(way, len * 2f) > len;
                var at = len < 0.1f ? w.A : Vec2.Lerp(w.A, w.B, go / len);
                bool near = _karts.Exists(k => Vec2.DistanceSquared(k, at) < (w.Slot.Id == "rat" ? 100f : 49f));
                w.Hop = Mathf.MoveTowards(w.Hop, near ? 1f : 0f, Time.deltaTime * (near ? 6f : 1.2f));
                bool still = len < 0.1f || w.Slot.Id == "builder";
                float leap = w.Slot.Id == "rat" ? 0f : 0.7f * Mathf.Sin(Mathf.Clamp01(w.Hop) * Mathf.PI);
                w.Body.localPosition = U(at + w.Aside * (w.Slot.Id == "pedestrian" ? 0.35f * w.Hop : w.Hop), w.Y + leap + (still ? 0.02f * Mathf.Sin(now * 3f + ph) : 0.07f * Mathf.Abs(Mathf.Sin(now * 7f + ph))));
                Vec2 face = still ? (w.Slot.Id == "builder" ? V(96, 49) - at : w.Aside.LengthSquared() > 0.01f ? -w.Aside : V(0, 1)) : back ? w.A - w.B : w.B - w.A;
                w.Body.localRotation = Along(face) * Quaternion.Euler(-14f * w.Hop, 0, still ? 0f : 4f * Mathf.Sin(now * 7f + ph));
            }
        }

        /// <summary>The rush: in at the hotel's front door through the warning, packed along the shortcut (inside the hazards' own boxes)
        /// while it's shut, out at the side after.</summary>
        void Commute(Walker w, KartHazard jam, double t, float now)
        {
            double c = KaboomMotion.Into(jam, t);
            bool there = c >= 0.3 && c < jam.Warn + jam.On + 2.6;
            Shown(w.Body, there);
            if (!there)
                return;
            var pts = new[] { V(56, -84), V(80, -88), V(104, -87) };
            double full = 48.3, lane = (w.K % 5 - 2) * 0.85, spot = 1.2 + (full - 2.4) * ((w.K * 11) % 30 + 0.5) / 30.0;
            // (all on their spots as the shortcut shuts; shuffling on the spot; then away)
            double s = c < jam.Warn ? spot - (1.0 - ManorMotion.Smooth(0.0, jam.Warn, c)) * (spot + 14.0) : c < jam.Warn + jam.On ? spot + 0.8 * Math.Sin(now * 1.6 + w.K) : spot + (c - jam.Warn - jam.On) * 22.0;
            double l0 = Vec2.Distance(pts[0], pts[1]);
            Vec2 a = s < l0 ? pts[0] : pts[1], d = Vec2.Normalize((s < l0 ? pts[1] : pts[2]) - a);
            var p = a + d * (float)(s < l0 ? s : s - l0) + new Vec2(-d.Y, d.X) * (float)lane;
            Shown(w.Body, s > -13.0 && s < full + 9.0);
            w.Body.localPosition = U(p, 0.05 + 0.16 * Math.Abs(Math.Sin(now * 10.0 + w.K * 1.7)));
            w.Body.localRotation = Along(d) * Quaternion.Euler(8f, 25f * Mathf.Sin(now * 3f + w.K), 6f * Mathf.Sin(now * 10f + w.K));
        }
    }
}
