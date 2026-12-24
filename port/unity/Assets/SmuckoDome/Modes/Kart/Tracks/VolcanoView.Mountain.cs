using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Mount Kaboom itself: a hollow cone with an open crater, the cavern inside it (a lava lake, a stone causeway over it, lava
    /// running down its walls, daylight falling in from above), and a rock gate at each mouth: the north one is the
    /// mountain's own face, eyes and fangs. The rock is made in code (<see cref="RockMesh"/>), in small panels so each is
    /// lit by the lava nearest it. What stops a kart is plain boxes, the same on every peer: the cavern's wall, the
    /// tunnels' sides, the mountain's foot, all outside the road's edge + CLEAR.
    /// </summary>
    public sealed partial class VolcanoView
    {
        static Vec2 Mid => VolcanoTrack.Mountain;

        /// <summary>A mouth: the road's own segment as its axis (O + D s, R to its right), from S0 to S1 along it, open at both
        /// ends; Out = the end that is outside the mountain (-1 = S0, 1 = S1).</summary>
        sealed class Tunnel
        {
            public Vec2 O, D, R;
            public double S0, S1;
            public int Out;
            public const float HalfW = 10.5f, High = 12f;
            public Vec2 P(double s, double lat) => O + D * (float)s + R * (float)lat;
            public (double S, double Lat) To(Vec2 p) => (Vec2.Dot(p - O, D), Vec2.Dot(p - O, R));

            /// <summary>Half the bore's width at height y, and a little more.</summary>
            static double Wide(double y)
            {
                for (int k = 1; k < ArchIn.Length; k++)
                    if (y < ArchIn[k].y)
                        return Mathf.Lerp(ArchIn[k - 1].x, ArchIn[k].x, Mathf.InverseLerp(ArchIn[k - 1].y, ArchIn[k].y, (float)y)) + 0.6;
                return 0.6;
            }

            /// <summary>Would rock at p, y be in the way: in the bore, or in front of either end of it?</summary>
            public bool InWay(Vec2 p, double y)
            {
                var (s, lat) = To(p);
                if (y > High + 0.4)
                    return false;
                // (outside, the whole way out; inside, only a step past the bore's end: the cavern's wall closes round it)
                bool before = s < S0, after = s > S1;
                if (before || after)
                    return (before == (Out < 0) ? 14.0 : 3.0) > (before ? S0 - s : s - S1) && Math.Abs(lat) < Wide(y);
                return Math.Abs(lat) < Wide(y);
            }
        }

        Tunnel _north = null!, _west = null!;

        Tunnel Bore(int seg, double s0, double s1, int outEnd)
        {
            var a = Wp[seg];
            var d = Vec2.Normalize(Wp[seg + 1] - a);
            return new Tunnel { O = a, D = d, R = new Vec2(-d.Y, d.X), S0 = s0, S1 = s1, Out = outEnd };
        }

        // (radius, height), foot to rim, then down the inside to the cavern's floor
        static readonly (float R, float Y)[] OuterProfile = { (48.5f, -0.8f), (46.4f, 2.8f), (44.2f, 6f), (41.8f, 9.6f), (39.2f, 13.4f), (36.2f, 17.4f), (33f, 21.6f),
            (29.8f, 26f), (26.6f, 30.4f), (23.4f, 35f), (20.2f, 39.8f), (16.8f, 45f) };
        static readonly (float R, float Y)[] InnerProfile = { (12.8f, 44.4f), (14.4f, 40f), (17.4f, 35.4f), (21f, 30.6f), (25f, 26f), (29.2f, 21.6f), (33.2f, 17.4f),
            (36.6f, 13f), (38.8f, 8.6f), (39.8f, 4.2f), (40.2f, -0.6f) };
        const int Sectors = 72;

        Material _rock = null!, _rockIn = null!, _ash = null!, _stone = null!, _lava = null!;

        static Material Rocky(Color c, string name)
        {
            var m = Mats.Lit(c, name);
            m.SetTexture("_BaseMap", RockMesh.Basalt());
            m.SetFloat("_Smoothness", 0.18f);
            return m;
        }

        /// <summary>The lava that runs along a mesh (LavaFlow.shader): flow m/s, crust 0..1, brightness.</summary>
        // (flow x scale / stretch = how many bright bands go by in a second: half of one at most, or the lava flickers)
        static Material Flowing(string name, float flow, float crust, float glow, float scale = 0.7f, float stretch = 2.6f)
        {
            var src = Resources.Load<Material>(Mats.Dir + "LavaFlow");
            var m = src != null ? new Material(src) : Mats.Unlit(new Color(1f, 0.4f, 0.05f), null, true);
            m.name = name;
            if (src != null)
            {
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Crust", crust);
                m.SetFloat("_Glow", glow);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_Stretch", stretch);
            }
            return m;
        }

        void RockMaterials()
        {
            if (!Draws)
                return;
            _rock = Rocky(new Color(0.5f, 0.39f, 0.38f), "kaboom_rock");
            _rockIn = Rocky(new Color(0.62f, 0.48f, 0.45f), "kaboom_cavern");
            _ash = Rocky(new Color(0.62f, 0.57f, 0.56f), "kaboom_ash");
            _stone = Rocky(new Color(0.8f, 0.68f, 0.56f), "kaboom_causeway");
            _lava = Flowing("kaboom_lava_run", (Calm.On ? 1.1f : 2.2f), 0.45f, 1.5f, 1.1f, 2.4f);
            _lava.SetFloat("_Near", 2.2f);
        }

        /// <summary>The solid half (every peer): the cavern's wall, the tunnels' sides, the mountain's foot; nothing else
        /// is built there. Called before any scenery.</summary>
        void MountainWalls()
        {
            _north = Bore(8, 2.0, 18.0, -1);
            _west = Bore(15, -7.0, 15.7, 1);
            Claim(Mid, VolcanoTrack.MountainR + 3.0);
            foreach (var tn in new[] { _north, _west })
            {
                double yaw = YawDeg(tn.D);
                foreach (int side in new[] { -1, 1 })
                {
                    Collider(V3(2.0, 11.0, tn.S1 - tn.S0), W3(tn.P((tn.S0 + tn.S1) * 0.5, side * (Tunnel.HalfW + 1.0)), 5.5), yaw);
                    // the gate's shoulder outside
                    double s = tn.Out > 0 ? tn.S1 + 2.0 : tn.S0 - 2.0;
                    Collider(V3(3.0, 7.0, 4.0), W3(tn.P(s, side * (Tunnel.HalfW + 2.4)), 3.5), yaw);
                }
            }
            Ring(VolcanoTrack.ChamberR + 0.6, 36);
            Ring(VolcanoTrack.MountainR - 1.4, 40);
        }

        void Ring(double r, int n)
        {
            for (int i = 0; i < n; i++)
            {
                double a = (i + 0.5) * GdMath.TAU / n;
                var d = V(Math.Cos(a), Math.Sin(a));
                var p = Mid + d * (float)r;
                double w = 2.0 * r * Math.Tan(Math.PI / n) + 0.4;
                var t = new Vec2(-d.Y, d.X) * (float)(w * 0.5);
                bool way = false;
                foreach (var tn in new[] { _north, _west })
                    foreach (var q in new[] { p - t, p - t * 0.5f, p, p + t * 0.5f, p + t })
                        way |= tn.InWay(q - d, 1.0) || tn.InWay(q + d, 1.0);
                if (!way)
                    Collider(V3(2.0, 10.0, w), W3(p, 5.0), YawDeg(t));
            }
        }

        Vector3 Shell((float R, float Y)[] prof, int j, int i, int seed)
        {
            i = (i % Sectors + Sectors) % Sectors;
            double a = i * GdMath.TAU / Sectors;
            float jr = (RockMesh.Hash(i, j, seed) - 0.5f) * (j == 0 ? 0.6f : 1.9f), jy = j == 0 ? 0f : (RockMesh.Hash(i, j, seed + 1) - 0.5f) * 2f;
            // (ribs down the mountain)
            float rib = prof == OuterProfile ? (i % 3 == 0 ? 0.9f : i % 3 == 1 ? -0.5f : 0f) : (i % 4 == 0 ? -0.8f : 0f);
            var p = Mid + V(Math.Cos(a), Math.Sin(a)) * (prof[j].R + jr + rib);
            return U(p, prof[j].Y + jy);
        }

        static Vec2 Flat2(Vector3 p) => new Vec2(p.x, -p.z);

        void MountainLooks()
        {
            if (!Draws)
                return;
            foreach (bool outer in new[] { true, false })
            {
                var prof = outer ? OuterProfile : InnerProfile;
                int seed = outer ? 501 : 601;
                int wide = outer ? 6 : 4, tall = outer ? 6 : 3;   // (sectors and rows to a panel)
                for (int i0 = 0; i0 < Sectors; i0 += wide)
                    for (int j0 = 0; j0 < prof.Length - 1; j0 += tall)
                    {
                        var b = new RockMesh();
                        for (int i = i0; i < i0 + wide; i++)
                            for (int j = j0; j < Math.Min(j0 + tall, prof.Length - 1); j++)
                            {
                                var q = new[] { Shell(prof, j, i, seed), Shell(prof, j, i + 1, seed), Shell(prof, j + 1, i + 1, seed), Shell(prof, j + 1, i, seed) };
                                var c = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
                                bool way = false;
                                foreach (var tn in new[] { _north, _west })
                                {
                                    way |= tn.InWay(Flat2(c), c.y);
                                    foreach (var k in q)
                                        way |= tn.InWay(Flat2(k), k.y);
                                }
                                if (way)
                                    continue;
                                var axis = c - U(Mid, c.y);
                                var face = outer ? axis + Vector3.up * axis.magnitude * 0.6f : -axis;
                                b.Quad(q[0], q[1], q[2], q[3], face, outer ? 9f : 7f);
                            }
                        b.Commit(Root, outer ? "mountain" : "cavern", outer ? _rock : _rockIn);
                    }
            }
            // the rim
            var rim = new RockMesh();
            for (int i = 0; i < Sectors; i++)
                rim.Quad(Shell(OuterProfile, OuterProfile.Length - 1, i, 501), Shell(OuterProfile, OuterProfile.Length - 1, i + 1, 501), Shell(InnerProfile, 0, i + 1, 601), Shell(InnerProfile, 0, i, 601), Vector3.up);
            rim.Commit(Root, "crater rim", _rock);
            foreach (var tn in new[] { _north, _west })
                Gate(tn);
            Face(_north);
            Rivers();
            Cavern();
            Causeway();
        }

        // the bore's arch, right foot to left (lateral, height), and the gate's outside round it
        static readonly Vector2[] ArchIn = { new Vector2(10.5f, -0.4f), new Vector2(10.6f, 3.6f), new Vector2(10.1f, 6.8f), new Vector2(8.2f, 9.6f), new Vector2(4.6f, 11.4f), new Vector2(0f, 12.1f) };
        static readonly Vector2[] ArchOut = { new Vector2(17.4f, -0.6f), new Vector2(17.2f, 6f), new Vector2(16.2f, 11.8f), new Vector2(12.8f, 15.6f), new Vector2(6.8f, 17.6f), new Vector2(0f, 18.4f) };

        void Gate(Tunnel tn)
        {
            const int Steps = 6, Half = 5;
            Vector3 P(Vector2[] arch, int k, int j, bool inside)
            {
                int m = k <= Half ? k : 2 * Half - k;
                float sg = k <= Half ? 1f : -1f;
                var a = arch[m];
                double s = tn.S0 + (tn.S1 - tn.S0) * j / Steps;
                float h1 = RockMesh.Hash(k, j, inside ? 711 : 721), h2 = RockMesh.Hash(k, j, inside ? 712 : 722);
                // (rock only ever bulges away from the road; the ends are uneven)
                float grow = inside ? 1f + 0.07f * h1 : 0.94f + 0.13f * h1;
                if (j == 0 || j == Steps)
                    s += (j == 0 ? -1 : 1) * (h2 - 0.4f) * 1.5f;
                else
                    s += (h2 - 0.5f) * 1.2f;
                return U(tn.P(s, sg * a.x * grow), a.y * (m == 0 ? 1f : grow));
            }
            for (int j = 0; j < Steps; j++)
            {
                var ins = new RockMesh();
                var outs = new RockMesh();
                for (int k = 0; k < 2 * Half; k++)
                {
                    var axis = U(tn.P(tn.S0 + (tn.S1 - tn.S0) * (j + 0.5) / Steps, 0), 4f);
                    var a = P(ArchIn, k, j, true); var b = P(ArchIn, k + 1, j, true); var c = P(ArchIn, k + 1, j + 1, true); var d = P(ArchIn, k, j + 1, true);
                    ins.Quad(a, b, c, d, axis - (a + c) * 0.5f);
                    a = P(ArchOut, k, j, false); b = P(ArchOut, k + 1, j, false); c = P(ArchOut, k + 1, j + 1, false); d = P(ArchOut, k, j + 1, false);
                    outs.Quad(a, b, c, d, (a + c) * 0.5f - axis);
                }
                ins.Commit(Root, "tunnel", _rockIn);
                outs.Commit(Root, "gate", _rock);
            }
            foreach (int j in new[] { 0, Steps })
            {
                var cap = new RockMesh();
                var f = U(tn.P(j == 0 ? -1 : 1, 0)) - U(tn.P(0, 0));
                for (int k = 0; k < 2 * Half; k++)
                    cap.Quad(P(ArchIn, k, j, true), P(ArchIn, k + 1, j, true), P(ArchOut, k + 1, j, false), P(ArchOut, k, j, false), f);
                cap.Commit(Root, "gate front", (j == 0) == (tn.Out < 0) ? _rock : _rockIn);
            }
            // rock heaped against the gate, off the road, where it meets the mountain
            var heap = new RockMesh();
            foreach (int side in new[] { -1, 1 })
            {
                double s = tn.Out > 0 ? tn.S1 : tn.S0;
                heap.Butte(U(tn.P(s + tn.Out * 2.0, side * 13.6)), 2.7f, 2.8f, 7.5f, (float)(side * 20 + s * 13), 731 + side, 8, 0.5f);
                heap.Butte(U(tn.P(s + tn.Out * 1.0, side * 18.2)), 4.0f, 3.6f, 10.5f, (float)(side * 50 + s * 7), 741 + side, 9, 0.5f);
                heap.Butte(U(tn.P(s - tn.Out * 5.0, side * 20.0)), 4.6f, 4.6f, 12.5f, side * 33f, 751 + side, 9, 0.5f);
            }
            heap.Commit(Root, "gate heap", _rock);
            // braziers' light on the way in, and the lava's glow through the bore
            foreach (double s in new[] { tn.S0 + 3.0, tn.S1 - 3.0 })
                Light(W3(tn.P(s, (s > 8 ? -1 : 1) * 7.5), 6.0), Col(1.0, 0.48, 0.18), 24.0, 42.0);
        }

        readonly List<Renderer> _eyes = new List<Renderer>();

        /// <summary>The north gate is a face: two burning eyes over the arch, fangs round the mouth (all over a kart's head).</summary>
        void Face(Tunnel tn)
        {
            double s = tn.S0 - 0.6;
            var fangs = new RockMesh();
            foreach (var (lat, y, h) in new[] { (-7.4, 10.3, -2.6), (-4.4, 11.6, -3.6), (4.4, 11.6, -3.6), (7.4, 10.3, -2.6), (-1.6, 12.3, -2.2), (1.6, 12.3, -2.2) })
                fangs.Spike(U(tn.P(s + 0.4, lat), y + 0.5), 1.0f, (float)h - 0.4f, (int)(lat * 10), 6);
            fangs.Commit(Root, "fangs", _stone);
            var glow = Mats.Glowing(new Color(0.5f, 0.12f, 0.02f), new Color(2.6f, 0.9f, 0.12f), "kaboom_eyes");
            var brow = new RockMesh();
            foreach (int side in new[] { -1, 1 })
            {
                // an eye: a slanted slit, lower toward the middle
                var eye = new RockMesh();
                Vector3 E(double lat, double y) => U(tn.P(s - 0.9, side * lat), y);
                eye.Quad(E(2.3, 13.7), E(5.0, 14.4), E(6.3, 16.0), E(3.6, 15.1), U(tn.P(-1, 0)) - U(tn.P(0, 0)));
                if (eye.Commit(Root, "eye", glow, false)?.GetComponent<Renderer>() is Renderer r)
                    _eyes.Add(r);
                brow.Quad(U(tn.P(s - 1.6, side * 1.5), 14.6f), U(tn.P(s - 1.8, side * 7.4), 17.2f), U(tn.P(s + 1.5, side * 7.6), 19.2f), U(tn.P(s + 1.5, side * 1.2), 17.4f), Vector3.up);
                brow.Quad(U(tn.P(s - 1.6, side * 1.5), 14.6f), U(tn.P(s - 1.8, side * 7.4), 17.2f), U(tn.P(s + 0.8, side * 7.4), 16.4f), U(tn.P(s + 0.8, side * 1.5), 14.0f), Vector3.down);
            }
            brow.Commit(Root, "brow", _rock);
            Light(W3(tn.P(s - 4.0, 0), 13.0), Col(1.0, 0.5, 0.12), 26.0, 46.0);
        }

        /// <summary>Lava running down the outside of the mountain, from notches in the rim.</summary>
        void Rivers()
        {
            foreach (var (deg, end, w0, w1) in new[] { (8.0, 0, 1.1f, 2.6f), (62.0, 0, 1.0f, 2.2f), (112.0, 1, 0.9f, 1.9f), (196.0, 0, 1.0f, 2.4f), (292.0, 0, 1.1f, 2.4f), (328.0, 1, 0.8f, 1.8f) })
            {
                double a0 = GdMath.DegToRad(deg);
                float len = 60f;
                var b = new RockMesh();
                b.Sheet(5, 46, 4f, len, (u, v) =>
                {
                    float f = (1f - v) * (OuterProfile.Length - 1 - end) + end;
                    int j = Mathf.Min((int)f, OuterProfile.Length - 2);
                    float k = f - j, r = Mathf.Lerp(OuterProfile[j].R, OuterProfile[j + 1].R, k), y = Mathf.Lerp(OuterProfile[j].Y, OuterProfile[j + 1].Y, k);
                    float w = Mathf.Lerp(w0, w1, v) * (0.8f + 0.35f * Mathf.Sin(v * 17f + (float)deg));
                    double a = a0 + 0.05 * Math.Sin(v * 9.0 + deg) + (u - 0.5) * 2.0 * w / Math.Max(r, 4f);
                    return U(Mid + V(Math.Cos(a), Math.Sin(a)) * (r + 1.5f - 1.0f * Mathf.Abs(u - 0.5f) * 2f), y + 0.5f);
                }, (u, v) => 1.7f - 2.4f * Mathf.Abs(u - 0.5f) - Mathf.Max(0f, v - 0.9f) * 7f);
                b.Commit(Root, "lava river", _lava, false);
            }
        }

        /// <summary>Inside: lava down the walls behind the road, stalactites, rock and ruins on the lake's far bank, the light.</summary>
        void Cavern()
        {
            // streams down the wall into a gutter at its foot (behind the road's runoff: over 3 m off its edge)
            foreach (double deg in new[] { -52.0, -14.0, 16.0, 50.0, 200.0, 160.0 })
            {
                double a0 = GdMath.DegToRad(deg);
                var b = new RockMesh();
                float top = 11f + 9f * RockMesh.Hash((int)deg, 3, 811);
                b.Sheet(7, 22, 5.5f, top, (u, v) =>
                {
                    float y = top * (1f - v);
                    int j = 0;
                    while (j < InnerProfile.Length - 2 && InnerProfile[j + 1].Y > y)
                        j++;
                    float r = Mathf.Lerp(InnerProfile[j + 1].R, InnerProfile[j].R, Mathf.InverseLerp(InnerProfile[j + 1].Y, InnerProfile[j].Y, y)) - 1.7f;
                    // (narrow out of its crack, wandering, spreading at the foot)
                    double a = a0 + ((u - 0.5) * (1.6 + 1.2 * v + 3.2 * Math.Pow(v, 6)) + 0.5 * Math.Sin(v * 6 + deg) + 0.25 * Math.Sin(v * 17 + deg)) / r;
                    return U(Mid + V(Math.Cos(a), Math.Sin(a)) * (r + 1.1f * Mathf.Abs(u - 0.5f)), y + 0.07f);
                }, (u, v) => 1.55f - 2.3f * Mathf.Abs(u - 0.5f) - Mathf.Max(0f, 0.15f - v) * 5f + 0.3f * Mathf.Sin(v * 23f + u * 9f));
                // the pool at its foot, along the wall
                b.Sheet(13, 4, 9f, 2.4f, (u, v) =>
                {
                    double a = a0 + (u - 0.5) * 9.0 / 38.0;
                    return U(Mid + V(Math.Cos(a), Math.Sin(a)) * (39.6f - 2.3f * v), 0.05f);
                }, (u, v) => 1.7f - 3f * Mathf.Abs(u - 0.5f) - 0.8f * v);
                b.Commit(Root, "wall stream", _lava, false);
                Light(W3(Mid + V(Math.Cos(a0), Math.Sin(a0)) * 34.8f, 4.0), Col(1.0, 0.42, 0.12), 20.0, 26.0);
            }
            var hang = new RockMesh();
            for (int k = 0; k < 46; k++)
            {
                double a = GdMath.TAU * RockMesh.Hash(k, 1, 821);
                float f = 1.2f + 5.4f * RockMesh.Hash(k, 2, 821);
                int j = (int)f;
                float r = Mathf.Lerp(InnerProfile[j].R, InnerProfile[j + 1].R, f - j), y = Mathf.Lerp(InnerProfile[j].Y, InnerProfile[j + 1].Y, f - j);
                hang.Spike(U(Mid + V(Math.Cos(a), Math.Sin(a)) * (r - 0.4f), y + 1.2f), 0.9f + 0.9f * RockMesh.Hash(k, 3, 821), -(3f + 5f * RockMesh.Hash(k, 4, 821)), k + 830, 6);
            }
            hang.Commit(Root, "stalactites", _rockIn);
            // the far (west) bank: rock steps up to the wall, broken columns standing in it
            var bank = new RockMesh();
            for (int k = 0; k < 15; k++)
            {
                var p = V(-101.5 - 9.5 * RockMesh.Hash(k, 1, 841), -52.0 + 2.6 * k);
                if (!BankOk(p, 3.4))
                    continue;
                float far = Vec2.Distance(p, Mid);
                bank.Butte(U(p), 2.6f, 2.4f, 1.6f + Mathf.Max(0f, far - 25f) * 0.5f + 2f * RockMesh.Hash(k, 2, 841), 47f * k, 850 + k, 7, 0.7f);
            }
            bank.Commit(Root, "cavern bank", _rockIn);
            int n = 0;
            foreach (var p in new[] { V(-101, -44), V(-101.5, -35), V(-101, -26), V(-68, -16.2), V(-60, -50.5) })
                if (BankOk(p, 1.0))
                    if (Model(n++ % 2 == 0 ? "kart/volcano/column_broken_a" : "kart/volcano/column", W3(p), V3(0, n % 2 == 0 ? 9.0 : 5.0, 0), n * 41.0) == null)
                    {
                        Cyl(0.9, 6.0 - n % 3, W3(p, 3.0 - n % 3 * 0.5), Col(0.42, 0.36, 0.34), Vec3Up(0), false);
                        Box(V3(2.4, 0.5, 2.4), W3(p, 0.25), Col(0.38, 0.32, 0.3), Vec3Up(n * 11.0), false);
                    }
            // the lake's bank: low broken rock over its straight edges (on the lava side, under a wheel's height)
            var lip = new RockMesh();
            foreach (var r in LakeRects())
                foreach (var (a, b2) in new[] { (r.Position, V(r.End.X, r.Position.Y)), (V(r.End.X, r.Position.Y), r.End), (r.End, V(r.Position.X, r.End.Y)), (V(r.Position.X, r.End.Y), r.Position) })
                {
                    float len = Vec2.Distance(a, b2);
                    for (float u = 0.8f; u < len; u += 1.7f)
                    {
                        var p = Vec2.Lerp(a, b2, u / len);
                        int h = (int)(p.X * 7 + p.Y * 13);
                        // (only where this edge meets the ground, not another piece of the lake or the causeway)
                        var o = Vec2.Normalize(p - r.GetCenter()) * 1.2f;
                        if (K.IsWater(p + o) || Math.Abs(p.X + 82f) < 4.4f || ShortcutDist(p) < 4.2)
                            continue;
                        lip.Butte(U(p, -0.9f), 1.0f + 0.6f * RockMesh.Hash(h, 1, 861), 1.0f + 0.5f * RockMesh.Hash(h, 2, 861), 1.0f + 0.35f * RockMesh.Hash(h, 3, 861), h * 31f, 870 + h, 6, 0.75f);
                    }
                }
            lip.Commit(Root, "lake bank", _rockIn);
            // daylight falling in from the crater
            var shaft = new RockMesh();
            for (int k = 0; k < 24; k++)
            {
                float a0 = k * Mathf.PI * 2f / 24, a1 = (k + 1) * Mathf.PI * 2f / 24;
                Vector3 S(float a, float r, float y, float off) => U(Mid + V(Mathf.Cos(a) * r + off, Mathf.Sin(a) * r), y);
                int i0 = shaft.Vertex(S(a0, 11.5f, 43f, 0f), Vector3.up, Vector2.zero, 1f), i1 = shaft.Vertex(S(a1, 11.5f, 43f, 0f), Vector3.up, Vector2.zero, 1f);
                int i2 = shaft.Vertex(S(a0, 15f, 0.2f, 7f), Vector3.up, Vector2.zero, 0f), i3 = shaft.Vertex(S(a1, 15f, 0.2f, 7f), Vector3.up, Vector2.zero, 0f);
                shaft.Index(i0, i1, i2);
                shaft.Index(i1, i3, i2);
            }
            var beam = Mats.VertexUnlit(new Color(1f, 0.62f, 0.4f, 0.07f), "kaboom_shaft");
            Mats.SetClear(beam, true);
            shaft.Commit(Root, "daylight", beam, false);
            if (Lights.Omni(Root, W3(Mid, 40.0), Col(1.0, 0.66, 0.5), 75.0, 1100.0) is Light sun)
            {
                sun.type = LightType.Spot;
                sun.spotAngle = 62f;
                sun.innerSpotAngle = 30f;
                sun.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        static System.Numerics.Vector3 Vec3Up(double yaw) => Yaw(yaw);

        /// <summary>The lake's own pieces of K.Water (inside the cavern).</summary>
        IEnumerable<Rect2> LakeRects()
        {
            foreach (var r in Water)
                if (Vec2.Distance(r.GetCenter(), Mid) < 24f)
                    yield return r;
        }

        /// <summary>Dry ground inside the cavern, clear of the road, the causeway and the lake by CLEAR + rad.</summary>
        bool BankOk(Vec2 p, double rad)
        {
            if (RoadDist(p) < W * 0.5 + Clear + rad || ShortcutDist(p) < 2.4 + 1.5 + rad)
                return false;
            foreach (var tn in new[] { _north, _west })
                if (tn.InWay(p, 0.0))
                    return false;
            foreach (var r in LakeRects())
                if (r.Grow((float)rad * 0.4f).HasPoint(p))
                    return false;
            return true;
        }

        /// <summary>The causeway: worn flagstones, broken edges a wheel climbs over, stumps of its old posts in the lava.</summary>
        void Causeway()
        {
            var sc = T.Shortcuts[0];
            var pts = sc.Pts;
            var flags = new RockMesh();
            int n = 0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var a = pts[i];
                var b = pts[i + 1];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b);
                bool over = i == 1;   // (over the lake)
                for (float s = 0f; s < len; s += 1.6f)
                    for (int k = -1; k <= 1; k++)
                    {
                        n++;
                        float h = RockMesh.Hash(n, 1, 901);
                        if (!over && h < 0.3f)
                            continue;   // (ashore the paving is broken up)
                        float g = 0.07f, l0 = k * 1.6f - 0.8f + g, l1 = k * 1.6f + 0.8f - g, s0 = s + g + (k == 0 ? 0.8f : 0f), s1 = Mathf.Min(len, s0 + 1.6f - 2f * g);
                        if (s1 <= s0)
                            continue;
                        float y = 0.035f + 0.02f * h;
                        Vector3 C(float ss, float ll) => U(a + d * ss + r * ll, y);
                        flags.Quad(C(s0, l0), C(s1, l0 + 0.1f * h), C(s1, l1), C(s0, l1 - 0.1f * h), Vector3.up, 2.2f);
                    }
                if (!over)
                    continue;
                foreach (int side in new[] { -1, 1 })
                {
                    for (float s = 0.6f; s < len; s += 1.25f)
                    {
                        float h = RockMesh.Hash((int)(s * 10), side, 911);
                        if (h < 0.25f)
                            continue;
                        flags.Butte(U(a + d * s + r * (side * 2.62f), -0.1f), 0.42f, 0.34f, 0.22f + 0.24f * h, s * 77f, 920 + (int)(s * 10), 5, 0.8f);
                    }
                    // its sides down to the lava, on old piers
                    for (float s = 2f; s < len; s += 5.4f)
                    {
                        flags.Butte(U(a + d * s + r * (side * 3.1f), -2.4f), 0.95f, 0.95f, 2.2f + ((s > 6 && s < 9) || s > len - 7 ? 2.6f : 0f) + 0.5f * RockMesh.Hash((int)s, side, 931), 0f, 940 + (int)s, 8, 0.9f);
                    }
                }
            }
            flags.Commit(Root, "causeway", _stone);
        }
    }
}
