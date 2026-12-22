using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The rest of the city's life. Solid, on every peer: the closed side streets' mouths, and the taxis and hot dog carts while they
    /// wait off the road. Looks only: a crowd behind each barrier with traffic crossing behind it, people along the walls and
    /// at their windows, pigeons that go up when a kart comes.
    /// </summary>
    public sealed partial class GridlockView
    {
        // ------------------------------------------------------------------ closed side streets

        /// <summary>A street off the course, closed at its mouth: M the mouth's middle on the fronts' line, D away from the course, X along it.</summary>
        sealed class Side
        {
            public Vec2 M, D, X;
        }

        const double SideHalf = 4.2, SideLen = 32.0, CrossAt = 19.0, CrossHalf = 3.6, CrossReach = 17.0;
        readonly List<Side> _sides = new List<Side>();

        /// <summary>No grandstands: the towers stand there, and the crowd is behind the barriers.</summary>
        protected override void Stands() { }

        void SidePlan()
        {
            foreach (var (seg, t, sd) in new[] { (0, 0.55, -1), (0, 0.55, 1), (32, 0.5, -1), (32, 0.5, 1), (1, 0.5, -1), (1, 0.5, 1), (7, 0.3, -1), (7, 0.3, 1), (7, 0.75, -1), (9, 0.6, -1), (9, 0.6, 1),
                (16, 0.45, -1), (16, 0.45, 1), (24, 0.6, -1), (24, 0.6, 1), (25, 0.5, -1), (25, 0.5, 1), (28, 0.55, -1), (28, 0.55, 1), (30, 0.5, -1), (30, 0.5, 1) })
            {
                Vec2 a = Wp[seg], b = Wp[(seg + 1) % Wp.Count], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X) * sd, p = Vec2.Lerp(a, b, (float)t);
                if (!Street(p) || !Street(p - d * 7f) || !Street(p + d * 7f))
                    continue;
                bool Free(Vec2 q, double road)
                {
                    if (RoadDist(q) < road || ShortcutDist(q) < 7.0 || T.Rooms[0].Floor.Grow(5f).HasPoint(q) || AlleyTrack.Site.Grow(5f).HasPoint(q))
                        return false;
                    foreach (var c in _cuts)
                        if (c.Dig.Grow(5f).HasPoint(q))
                            return false;
                    foreach (var o in _sides)
                        for (double u = 0.0; u < SideLen; u += 3.0)
                            if (Vec2.Distance(q, o.M + o.D * (float)u) < 11.0 || Vec2.Distance(q, o.M + o.D * (float)CrossAt + o.X * (float)(u - SideLen * 0.5)) < 9.0)
                                return false;
                    return true;
                }
                bool ok = true;
                for (double u = 3.0; u <= SideLen && ok; u += 2.0)
                    ok = Free(p + r * (float)(Front + u), Front + Math.Min(u, 6.0) - 0.4);
                for (double x = -CrossReach; x <= CrossReach && ok; x += 2.0)
                    ok = Free(p + r * (float)(Front + CrossAt) + d * (float)x, Front + CrossHalf);
                if (!ok)
                    continue;
                var s = new Side { M = p + r * (float)Front, D = r, X = d };
                _sides.Add(s);
                for (double u = 0.0; u <= SideLen; u += 0.5)
                    Keep(s.M + r * (float)u, SideHalf);
                for (double x = -CrossReach; x <= CrossReach; x += 0.5)
                    Keep(s.M + r * (float)CrossAt + d * (float)x, CrossHalf);
                // (between the fronts either side, and into them: nobody gets past the barrier)
                Collider(V3(SideHalf * 2 + 5.0, 7.0, 0.4), W3(s.M + r * 0.35f, 3.5), YawDeg(r));
            }
        }

        /// <summary>The building that closes the view down a side street.</summary>
        void SideEnds()
        {
            int seed = 90000;
            foreach (var s in _sides)
                foreach (var (w, dp) in new[] { (16.0, 13.0), (12.0, 11.0), (9.5, 8.0) })
                {
                    var t = new Tower { X = s.X, Z = -s.D, Wide = w, Deep = dp, Seed = ++seed, C = s.M + s.D * (float)(SideLen + 0.6 + dp * 0.5) };
                    if (!Fits(t))
                        continue;
                    Dress(t, 0);
                    _towers.Add(t);
                    break;
                }
        }

        sealed class Mover
        {
            public Transform Body = null!;
            public Vec2 From, Way;
            public float Speed, Phase, Loop;
        }

        readonly List<Mover> _movers = new List<Mover>();
        /// <summary>People who stay where they are: bobbing, some with their arms up.</summary>
        readonly List<(Transform Body, Vector3 P, Quaternion R, float Phase, bool Up)> _extras = new List<(Transform, Vector3, Quaternion, float, bool)>();
        readonly Dictionary<int, Transform> _casts = new Dictionary<int, Transform>();

        /// <summary>One of two dozen people (each made once, the rest share its mesh).</summary>
        Transform? Cast(Transform parent, int k, bool up)
        {
            int key = k % 12 * 2 + (up ? 1 : 0);
            if (_casts.TryGetValue(key, out var p))
            {
                var g = UnityEngine.Object.Instantiate(p.gameObject, parent, false);
                return g.transform;
            }
            var made = Person(parent, 300 + key, null, up);
            if (made != null)
                _casts[key] = made;
            return made;
        }

        void Extra(Vec2 p, double y, Vec2 face, int k, bool up, float lean = 0f)
        {
            if (Cast(Root, k, up) is not Transform b)
                return;
            var at = U(p, y);
            var r = Along(face) * Quaternion.Euler(lean, 0, 0);
            b.localPosition = at;
            b.localRotation = r;
            _extras.Add((b, at, r, k * 1.7f, up));
        }

        static readonly C[] Paints = { C.Yellow, C.Red, C.Blue, C.Teal, C.White, C.Dark, C.Yellow, C.Wine, C.Green, C.Yellow, C.Beige };
        readonly Dictionary<C, Transform> _cars = new Dictionary<C, Transform>();

        Transform Car(int k)
        {
            var c = Paints[k % Paints.Length];
            var n = Node("car");
            if (_cars.TryGetValue(c, out var had))
                UnityEngine.Object.Instantiate(had.gameObject, n, false);
            else
            {
                Cab(n, 4.3f, 0f, -1, c, c == C.Yellow);
                _cars[c] = n.GetChild(0);
            }
            return n;
        }

        void SideStreets()
        {
            var orange = _cloth[3];
            int car = 0, who = 0;
            foreach (var s in _sides)
            {
                Vec2 P(double u, double x) => s.M + s.D * (float)u + s.X * (float)x;
                var road = Batch(_asphalt, s.M);
                Vec2 a = P(-3.6, 0), b = P(SideLen, 0);
                Stripe(road, a, b, 6.6f, 0.034, 0f);
                Stripe(road, P(CrossAt, -CrossReach), P(CrossAt, CrossReach), 6.6f, 0.038, 0f);
                foreach (float o in new[] { -0.14f, 0.14f })
                {
                    Stripe(Batch(_yellow, s.M), P(4, 0), P(CrossAt - 4, 0), 0.1f, 0.046, o);
                    Stripe(Batch(_yellow, s.M), P(CrossAt, -CrossReach), P(CrossAt, CrossReach), 0.1f, 0.046, o);
                }
                // the barrier: sawhorses from front to front, striped, lamps on the ends
                for (int k = 0; k < 4; k++)
                {
                    double x = -SideHalf + 1.05 + k * (SideHalf * 2 - 2.1) / 3.0;
                    Vec2 c = P(0.35, x);
                    foreach (var (y0, y1) in new[] { (0.5, 0.75), (0.95, 1.2) })
                        for (int q = 0; q < 6; q++)
                            Bar(Batch(q % 2 == 0 ? orange : _awn, c), c + s.X * (-1.05f + 0.35f * q), c + s.X * (-0.7f + 0.35f * q), 0.08f, y0, y1);
                    foreach (float e in new[] { -0.9f, 0.9f })
                    {
                        Bar(Batch(_iron, c), c + s.X * (e - 0.05f), c + s.X * (e + 0.05f), 0.6f, 0.0, 0.5);
                        Bar(Batch(_iron, c), c + s.X * (e - 0.04f), c + s.X * (e + 0.04f), 0.08f, 0.5, 1.2);
                    }
                    Bar(Batch(_red, c), c - s.X * 0.09f, c + s.X * 0.09f, 0.14f, 1.2, 1.42);
                }
                // who came to watch
                for (int k = 0; k < 9; k++, who++)
                    Extra(P(1.3 + 0.95 * (k % 2) + 0.4 * RockMesh.Hash(who, 1, 8911), -3.5 + 0.87 * k), 0.03, -s.D, who, RockMesh.Hash(who, 2, 8911) < 0.55f);
                // parked either side, and the traffic that crosses behind
                foreach (double x in new[] { -3.0, 3.0 })
                {
                    var c = Car(car++);
                    c.localPosition = U(P(8.6 + 1.2 * RockMesh.Hash(car, 1, 8912), x), 0.03);
                    c.localRotation = Along(x < 0 ? s.D : -s.D);
                }
                for (int k = 0; k < 4; k++, car++)
                {
                    float way = k % 2 == 0 ? 1f : -1f;
                    var m = new Mover { Body = Car(car), Way = s.X * way, From = P(CrossAt + 1.65 * way, -CrossReach * way), Speed = 8.5f + 3f * RockMesh.Hash(car, 2, 8912), Loop = 52f };
                    m.Phase = 26f * (k / 2) + 14f * RockMesh.Hash(car, 3, 8912);
                    m.Body.localRotation = Along(m.Way);
                    _movers.Add(m);
                }
            }
        }

        // ------------------------------------------------------------------ along the walls, at the windows

        void Onlookers()
        {
            int who = 100, win = 0;
            foreach (var t in _towers)
            {
                if (t.Row != 0)
                    continue;
                float H(int k) => RockMesh.Hash(t.Seed, k, 8913);
                // by a shop's window, talking or gaping at the road
                if (t.Seed < 90000 && H(1) < 0.42f)
                    for (int k = 0; k < 2; k++, who++)
                    {
                        var p = t.C + t.X * (float)((H(2) - 0.5) * (t.Wide - 3.0) + 0.85 * k) + t.Z * (float)(t.Deep * 0.5 + 0.55);
                        if (RoadDist(p) > 7.3 && ShortcutDist(p) > 5.0 && Street(OnRoad(p)))
                            Extra(p, 0.03, k == 0 ? t.Z : Vec2.Normalize(t.Z - t.X), who, H(3 + k) < 0.3f);
                    }
                // leaning out: a window on the first three floors
                int bays = Math.Max(1, (int)Math.Round(t.Wide / Bay));
                for (int k = 0; k < 2; k++)
                {
                    if (H(10 + k) > 0.34f || t.Style == 3 || t.Bare)
                        continue;
                    int bay = (int)(H(12 + k) * (bays - 0.01f)), f = 1 + (int)(H(14 + k) * 2.99f);
                    double y = ShopH + f * Storey + Storey * 0.24;
                    if (y > t.High * 0.5 || k == 1 && bay == (int)(H(12) * (bays - 0.01f)))
                        continue;
                    var p = t.C + t.X * (float)(-t.Wide * 0.5 + t.Wide * (bay + 0.5) / bays) + t.Z * (float)(t.Deep * 0.5 - 0.28);
                    Extra(p, y - 0.72, t.Z, 200 + win++, true, 24f);
                }
            }
        }

        // ------------------------------------------------------------------ pigeons

        sealed class Flock
        {
            public Vec2 At;
            public readonly List<(Transform Body, Transform L, Transform R, Vector3 P, Vector3 Off)> Birds = new List<(Transform, Transform, Transform, Vector3, Vector3)>();
            /// <summary>Since they went up (&lt; 0: on the ground).</summary>
            public float Up = -1f;
        }

        readonly List<Flock> _flocks = new List<Flock>();
        const float FlyFor = 2.4f, StayAway = 6.5f, LandIn = 1.6f;

        void Pigeons()
        {
            var body = new ToyMesh().Lathe(new Vector3(0, 0.17f, -0.2f), C.Grey, new[] { (0f, 0f), (0.05f, 0.06f), (0.1f, 0.2f), (0.08f, 0.34f), (0f, 0.4f) }, 8, Quaternion.Euler(80, 0, 0))
                .Ball(new Vector3(0, 0.33f, 0.17f), 0.065f, C.Teal).Ball(new Vector3(0, 0.33f, 0.25f), 0.022f, C.Orange).Rod(new Vector3(0.03f, 0, 0), new Vector3(0.03f, 0.12f, 0), 0.012f, C.Orange, 4)
                .Rod(new Vector3(-0.03f, 0, 0), new Vector3(-0.03f, 0.12f, 0), 0.012f, C.Orange, 4).Done("pigeon");
            var wing = new ToyMesh().Box(new Vector3(0.17f, 0, 0), new Vector3(0.34f, 0.02f, 0.18f), C.Silver).Box(new Vector3(0.38f, 0, -0.03f), new Vector3(0.16f, 0.02f, 0.12f), C.Dark).Done("wing");
            int made = 0;
            for (double s = 14.0; s < T.LapLen && made < 9; s += 11.0)
            {
                var p = T.AtLap(s);
                if (!Street(p) || !Street(T.AtLap(s + 4.0)) || RockMesh.Hash((int)s, 1, 8914) < 0.35f)
                    continue;
                var d = DirAtLap(s);
                var c = p + new Vec2(-d.Y, d.X) * (made % 2 == 0 ? 6.2f : -6.2f);
                if (RoadDist(c) < 5.8 || ShortcutDist(c) < 4.0)
                    continue;
                made++;
                var f = new Flock { At = c };
                for (int k = 0; k < 7; k++)
                {
                    float H(int j) => RockMesh.Hash(k + made * 20, j, 8915);
                    var n = Node("pigeon");
                    RockMesh.Put(n, "pigeon", body, ToyMesh.Mat, false);
                    var wings = new Transform[2];
                    for (int q = 0; q < 2; q++)
                    {
                        wings[q] = RockMesh.Put(n, "wing", wing, ToyMesh.Mat, false)!.transform;
                        wings[q].localPosition = new Vector3(q == 0 ? 0.05f : -0.05f, 0.27f, 0);
                    }
                    var at = U(c + d * ((H(1) - 0.5f) * 3.4f) + new Vec2(-d.Y, d.X) * ((H(2) - 0.5f) * 1.5f), 0.03);
                    f.Birds.Add((n, wings[0], wings[1], at, new Vector3((H(3) - 0.5f) * 13f, 9f + 5f * H(4), (H(5) - 0.5f) * 13f)));
                }
                _flocks.Add(f);
            }
        }

        void LifeLook()
        {
            SideStreets();
            Onlookers();
            Pigeons();
            FlushBlocks("side streets");
        }

        void LifeFrame(float now)
        {
            foreach (var m in _movers)
            {
                float x = Mathf.Repeat(now * m.Speed + m.Phase, m.Loop);
                bool on = x < CrossReach * 2.0;
                Shown(m.Body, on);
                if (on)
                    m.Body.localPosition = U(m.From + m.Way * x, 0.04 + 0.015 * Mathf.Sin(now * 23f + m.Phase));
            }
            var cam = Camera.main;
            var eye = cam != null ? Root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            foreach (var (b, p, r, ph, up) in _extras)
            {
                if ((p - eye).sqrMagnitude > 4900f)
                    continue;   // (too far off to tell)
                float w = now * (up ? 8.5f : 2.2f) + ph;
                b.localPosition = p + Vector3.up * (up ? 0.13f * Mathf.Abs(Mathf.Sin(w)) : 0f);
                b.localRotation = r * Quaternion.Euler(0, up ? 0f : 16f * Mathf.Sin(w * 0.4f), (up ? 6f : 2f) * Mathf.Sin(w));
            }
            foreach (var f in _flocks)
            {
                bool near = _karts.Exists(k => Vec2.DistanceSquared(k, f.At) < (f.Up < 0f ? 72f : 200f));
                if (f.Up < 0f && near)
                    f.Up = 0f;
                else if (f.Up >= 0f)
                {
                    f.Up += Time.deltaTime;
                    if (near && f.Up > StayAway)
                        f.Up = StayAway;
                    if (f.Up > StayAway + LandIn)
                        f.Up = -1f;
                }
                for (int k = 0; k < f.Birds.Count; k++)
                {
                    var (b, l, r, p, off) = f.Birds[k];
                    float ph = k * 1.9f;
                    bool air = f.Up >= 0f;
                    Shown(b, !air || f.Up < FlyFor || f.Up > StayAway);
                    Shown(l, air);
                    Shown(r, air);
                    if (!air)
                    {   // pecking about
                        float a = now * 0.5f + ph;
                        b.localPosition = p + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a * 0.8f)) * 0.25f;
                        b.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(now * 5f + ph * 3f)) * 38f, a * 90f, 0);
                        continue;
                    }
                    float g = f.Up < FlyFor ? f.Up / FlyFor : 1f - (f.Up - StayAway) / LandIn;
                    g = Mathf.Clamp01(g);
                    b.localPosition = p + new Vector3(off.x * g, off.y * Mathf.Pow(g, 0.8f), off.z * g);
                    b.localRotation = Quaternion.LookRotation(new Vector3(off.x, 0, off.z) * (f.Up < FlyFor ? 1f : -1f)) * Quaternion.Euler(f.Up < FlyFor ? -25f : 15f, 0, 0);
                    float flap = 55f * Mathf.Sin(now * 34f + ph);
                    l.localRotation = Quaternion.Euler(0, 0, flap);
                    r.localRotation = Quaternion.Euler(0, 180f, flap);
                }
            }
        }

        // ------------------------------------------------------------------ waiting off the road: solid

        /// <summary>How far out from its lane a taxi of the rank waits, and a cart from its spot.</summary>
        const double RankOut = 4.7, CartOut = 4.9;

        /// <summary>Off the road at a hazard's place: which way that is.</summary>
        Vec2 OutAt(Vec2 p, Vec2 other)
        {
            var road = OnRoad(p);
            return Vec2.Distance(p, road) > 0.1f ? Vec2.Normalize(p - road) : other;
        }

        (Vec2 P, Quaternion R, double Aside) RankPose(KartHazard h, Vec2 from, double t)
        {
            CityMotion.Rank(h, t, out double along, out double aside);
            var at = Vec2.Lerp(h.A, h.B, (float)along) + from * (float)(aside * RankOut);
            return (at, Along(h.B - h.A) * Quaternion.Euler(0, (float)(aside * (1.0 - aside)) * 40f * (from.X * (h.B - h.A).Y > 0 ? 1f : -1f), 0), aside);
        }

        sealed class Waiting
        {
            public KartHazard H = null!;
            public Vec2 From;
            public Rigidbody Body = null!;
            public BoxCollider Box = null!;
        }

        readonly List<Waiting> _waiting = new List<Waiting>();

        void WaitingSolid()
        {
            foreach (var h in T.Hazards)
            {
                bool rank = h.Id == "cab_rank";
                if (!rank && h.Id != "hot_dog_cart")
                    continue;
                var g = Node("waiting " + h.Id).gameObject;
                var w = new Waiting { H = h, From = OutAt(h.A, V(1, 0)), Body = g.AddComponent<Rigidbody>(), Box = g.AddComponent<BoxCollider>() };
                w.Body.isKinematic = true;
                w.Body.useGravity = false;
                w.Box.size = rank ? new Vector3(1.8f, 1.6f, 7.9f) : new Vector3(1.1f, 1.5f, 1.9f);
                w.Box.center = Vector3.up * (w.Box.size.y * 0.5f);
                _waiting.Add(w);
            }
            WaitingFrame(0.0);
        }

        /// <summary>Solid only while they stand (or creep back) at the kerb: on the road the hazard's own rule does the hitting. Never
        /// closed on a kart that's already there.</summary>
        void WaitingFrame(double t)
        {
            foreach (var w in _waiting)
            {
                Vec2 p;
                Quaternion r;
                double aside;
                if (w.H.Id == "cab_rank")
                    (p, r, aside) = RankPose(w.H, w.From, t);
                else
                {
                    var spot = w.H.Pos(t);
                    var o = OutAt(spot, w.From);
                    aside = CityMotion.Aside(w.H, t);
                    p = spot + o * (float)(aside * CartOut);
                    r = Along(new Vec2(-o.Y, o.X));
                }
                bool on = aside > 0.985;
                if (on && !w.Box.enabled && M.Game != null)
                    foreach (var v in M.Game.Vehicles())
                        on &= Vec2.Distance(new Vec2(v.DrawnPosition.X, v.DrawnPosition.Z), p) > (w.H.Id == "cab_rank" ? 5.4f : 2.4f);
                if (w.Box.enabled != on)
                    w.Box.enabled = on;
                w.Body.transform.localPosition = U(p, 0.05);
                w.Body.transform.localRotation = r;
            }
        }
    }
}
