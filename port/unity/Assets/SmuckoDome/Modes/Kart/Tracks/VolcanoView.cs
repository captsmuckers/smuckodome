using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12, reworked 2026-12-21 ("the volcano should explode and it should be something we drive through"): MOUNT
    /// KABOOM. Up the ash straight, past the fumaroles, in through the mountain's mouth, round (or straight over) the lava
    /// lake inside it, out under the lava fall, over the channel jump, through the boulder gully and home; and every half
    /// minute it blows. The course and the timed hazards are Core's <see cref="VolcanoTrack"/>; this file is the ground
    /// outside the mountain, .Mountain the mountain and its cavern, .Valley the ranges, pools and start, .Hazards what moves (<see cref="KaboomMotion"/>). Kept
    /// from the earlier passes: the lava and basalt ground, the ruins, the embers, the dusk sky. Everything solid is a plain box or
    /// cylinder built the same on every peer; all the looks are made only where something draws, and the packs' pieces have a
    /// plain stand-in.
    /// </summary>
    public sealed partial class VolcanoView : KitView
    {
        /// <summary>volcano.gd:9 ROCK (Core's copy is private).</summary>
        static readonly Rgba Rock = new Rgba(0.2f, 0.18f, 0.18f);
        /// <summary>volcano.gd:10 BASALT.</summary>
        static readonly Rgba Basalt = new Rgba(0.28f, 0.25f, 0.24f);

        /// <summary>volcano.gd:30, :39-42 (define's visual half: ground colour and the dusk sky).</summary>
        protected override void Define()
        {
            GroundC = Basalt;
            GroundSurface = "kart_lava_rock";   // (ground pass: cracked black rock, glowing fissures)
            GroundTile = 7f;
            GroundTint = new Color(1.9f, 1.75f, 1.9f);   // (the black rock, lifted a little out of the dark)
            Look["top"] = Col(0.12, 0.05, 0.08);
            Look["horizon"] = Col(0.75, 0.25, 0.1);
            Look["haze"] = Col(1.0, 0.45, 0.15);
            Look["ground"] = Col(0.1, 0.05, 0.05);
            Look["clouds"] = 0.7;
            Look["cloud_lit"] = Col(0.9, 0.4, 0.2);
            Look["cloud_shade"] = Col(0.2, 0.1, 0.12);
            Look["ambient"] = 0.85;
            Look["sun"] = 1.7;
            Look["sun_color"] = Col(1.0, 0.5, 0.3);
            Look["sun_rot"] = new List<object?> { -22.0, 60.0, 0.0 };
            Look["fog"] = Col(0.52, 0.2, 0.13);
            Look["fog_begin"] = 70.0;
            Look["fog_end"] = 460.0;
            Look["exposure"] = 1.1;
        }

        protected override void BuildScene()
        {
            RockMaterials();
            BuildGround();
            Later(Road);
            MountainWalls();   // (claims the mountain: nothing below is put in it)
            RockRamp();
            Gully();
            AshStraight();
            Fumaroles();
            var rng = new GodotRng(7401);
            var spires = Draws ? new RockMesh() : null;
            // rock spires and boulders along the road
            AlongRoad(W * 0.5 + 5.0, 12.0, (p, face, f) =>
            {
                double h = rng.RandfRange(1.0f, 7.0f);
                double r = rng.RandfRange(0.8f, 2.2f);
                if (rng.Randf() < 0.55f && SpotOk(p, r))
                {
                    Claim(p, r);
                    var spire = Cyl(r, h, W3(p, h * 0.5), Rock.Lightened(rng.Randf() * 0.1));
                    if (spires != null && spire != null && spire.GetComponentInChildren<Renderer>() is Renderer sr)
                    {
                        // (what shows is a butte of the mountain's own rock, about the cylinder)
                        sr.enabled = false;
                        spires.Butte(U(p), (float)r * 1.05f, (float)r * 1.05f, (float)h * 1.15f, p.X * 37f, 1700 + (int)(p.X * 3 + p.Y), 8, 0.55f);
                    }
                }
            });
            spires?.Commit(Root, "spires", _rock);
            WarningSign(V(13, -30), Vec2.Normalize(V(-0.35, 1)));
            Later(MountainLooks);
            Later(FallDressing);
            Later(HazardLooks);
            Later(Outcrops);
            Later(Valley);
            Later(Shores);
            Later(Dress);
        }

        /// <summary>The road (visual, as every flat road): worn basalt, one texture laid over the whole course, in short pieces
        /// (each lit by the lava near it), and open over the channel the ramp jumps.</summary>
        void Road()
        {
            if (!Draws)
                return;
            var mat = Rocky(new Color(0.72f, 0.64f, 0.64f), "kaboom_road");
            float hw = (float)W * 0.5f;
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b);
                int n = Math.Max(1, (int)Math.Round(len / 8f));
                for (int k = 0; k < n; k++)
                {
                    float s0 = len * k / n, s1 = len * (k + 1) / n;
                    var m = new RockMesh();
                    for (float s = s0; s < s1 - 0.01f; s += 0.5f)
                    {
                        float e = Mathf.Min(s + 0.5f, s1);
                        if (K.IsWater(a + d * (s + e) * 0.5f))
                            continue;
                        for (int q = -2; q < 2; q++)
                            m.Quad(U(a + d * s + r * (hw * q * 0.5f), 0.05), U(a + d * s + r * (hw * (q + 1) * 0.5f), 0.05),
                                U(a + d * e + r * (hw * (q + 1) * 0.5f), 0.05), U(a + d * e + r * (hw * q * 0.5f), 0.05), Vector3.up, 8f);
                    }
                    if (k == 0)
                        for (int q = 0; q < 28; q++)
                        {
                            float a0 = q * Mathf.PI * 2f / 28f, a1 = (q + 1) * Mathf.PI * 2f / 28f;
                            m.Tri(U(a, 0.049), U(a + V(Math.Cos(a0), Math.Sin(a0)) * hw, 0.049), U(a + V(Math.Cos(a1), Math.Sin(a1)) * hw, 0.049), Vector3.up, 8f);
                        }
                    m.Commit(Root, "road", mat, false);
                }
            }
        }

        // ------------------------------------------------------------------ the gully (solid: its cliffs)

        /// <summary>The boulder gully: cliffs both sides of the road heading east, with a cleft each side where the boulders
        /// roll across (their hazards' lines).</summary>
        void Gully()
        {
            var near = new RockMesh();
            var far = new RockMesh();
            var clefts = new List<Vec2>();
            foreach (var h in T.Hazards)
                if (h.Id == "boulder")
                    clefts.Add((h.A + h.B) * 0.5f);
            int n = 0;
            foreach (var (seg, from, to) in new[] { (21, 7.0, 38.0), (22, 0.0, 27.0) })
            {
                var a = Wp[seg];
                var d = Vec2.Normalize(Wp[seg + 1] - a);
                var r = new Vec2(-d.Y, d.X);
                double yaw = YawDeg(d);
                foreach (int side in new[] { -1, 1 })
                    for (double s = from; s < to; s += 5.2)
                    {
                        n++;
                        var on = a + d * (float)s;
                        var p = on + r * (side * 12.6f);
                        bool cleft = clefts.Exists(c => Math.Abs(Vec2.Dot(c - on, d)) < 4.9);
                        // (the mountain's side is lower: the eruption shows over it)
                        float hgt = side < 0 ? 4.2f + 2f * RockMesh.Hash(n, 1, 1201) : 8.5f + 5f * RockMesh.Hash(n, 1, 1201);
                        Claim(p, 4.0);
                        if (!cleft)
                        {
                            Collider(V3(5.4, 9.0, 5.4), W3(p, 4.5), yaw);
                            if (Draws)
                                near.Butte(U(p), 3.0f, 2.7f, hgt, YawF(d) + 90f * (n % 4), 1210 + n, 9, 0.72f);
                        }
                        var q = on + r * (side * 18.6f);
                        Claim(q, 4.5);
                        Collider(V3(5.0, 9.0, 5.6), W3(q, 4.5), yaw);   // (the back of a cleft; behind the front row elsewhere)
                        if (Draws)
                            far.Butte(U(q), 3.9f, 3.4f, hgt + (side < 0 ? 1.5f : 3f) + 3f * RockMesh.Hash(n, 2, 1201), YawF(d) + 40f * n, 1310 + n, 9, 0.6f);
                    }
            }
            if (!Draws)
                return;
            var wall = Rocky(new Color(0.86f, 0.64f, 0.58f), "kaboom_gully");
            near.Commit(Root, "gully", wall);
            far.Commit(Root, "gully back", wall);
            GullyLava();
            foreach (var h in T.Hazards)
            {
                if (h.Id != "boulder")
                    continue;
                var d = Vec2.Normalize(h.B - h.A);
                var r = new Vec2(-d.Y, d.X);
                // the rut its boulders have worn across the road: always there, as wide as they are
                var rut = new RockMesh();
                for (int k = 0; k < 14; k++)
                {
                    float s0 = -3f + 26f * k / 14f, s1 = -3f + 26f * (k + 1) / 14f;
                    Vector3 C(float s, float l) => U(h.A + d * s + r * (l * ((float)h.R + 0.25f * RockMesh.Hash(k, (int)(l + 2), 1401))), 0.06);
                    rut.Quad(C(s0, -1f), C(s1 + 0.1f, -1f), C(s1 + 0.1f, 1f), C(s0, 1f), Vector3.up, 3f);
                }
                rut.Commit(Root, "boulder rut", Rocky(new Color(0.42f, 0.33f, 0.29f), "kaboom_rut"), false);
                // the clefts: dark mouths, broken rock at their feet
                foreach (var (at, o) in new[] { (h.A, -d), (h.B, d) })
                {
                    var c = new RockMesh();
                    foreach (int side in new[] { -1, 1 })
                        c.Butte(U(at + o * 4.2f + r * (side * 4.3f)), 1.7f, 2.4f, 5.6f + side, 25f * side, (int)(1410 + at.X + side), 8, 0.55f);
                    c.Commit(Root, "cleft", _rock);
                    var stones = new RockMesh();
                    for (int k = 0; k < 7; k++)
                        stones.Butte(U(at + o * (0.4f + 2f * RockMesh.Hash(k, 1, 1420)) + r * ((RockMesh.Hash(k, 2, 1420) - 0.5f) * 6f)), 0.35f, 0.3f, 0.35f + 0.3f * RockMesh.Hash(k, 3, 1420), 50f * k, 1430 + k, 5, 0.6f);
                    stones.Commit(Root, "cleft stones", _stone, false);
                }
                Light(W3(h.A + d * 4f, 6.0), Col(1.0, 0.5, 0.24), 28.0, 80.0);
            }
        }

        /// <summary>Lava seeping down the gully's cliffs into little pools at their feet, and the light it throws on the road:
        /// staggered side to side the whole way through.</summary>
        void GullyLava()
        {
            var m = new RockMesh();
            int k = 0;
            foreach (var (seg, s) in new[] { (21, 9.5), (21, 13.0), (21, 30.5), (21, 35.0), (22, 2.5), (22, 15.5), (22, 19.0), (22, 26.0) })
            {
                var a = Wp[seg];
                var d = Vec2.Normalize(Wp[seg + 1] - a);
                var r = new Vec2(-d.Y, d.X) * (k % 2 == 0 ? 1f : -1f);
                var at = a + d * (float)s;
                float top = k % 2 == 0 ? 7.5f : 4.6f, ph = k * 1.7f;
                m.Sheet(5, 12, 2.6f, top, (u, v) => U(at + r * (9.0f + 0.9f * (1f - v)) + d * ((u - 0.5f) * (0.9f + 1.1f * v) + 0.35f * Mathf.Sin(v * 6f + ph)), top * (1f - v) + 0.05f),
                    (u, v) => 1.55f - 2.3f * Mathf.Abs(u - 0.5f) - Mathf.Max(0f, 0.15f - v) * 6f);
                m.Sheet(9, 5, 4f, 2f, (u, v) => U(at + d * ((u - 0.5f) * 4.6f) + r * (9.6f - 1.5f * v), 0.05f), (u, v) => 1.7f - 3f * Mathf.Abs(u - 0.5f) - 0.9f * v);
                Light(W3(at + r * 7.0f, 4.2), Col(1.0, 0.5, 0.2), 26.0, 48.0);
                k++;
            }
            m.Commit(Root, "gully lava", _lava, false);
        }

        // ------------------------------------------------------------------ the ash straight, the fumaroles

        /// <summary>The start straight runs over grey ash: a deep drift both sides over the hot rock, burnt trees.</summary>
        void AshStraight()
        {
            // (burnt trunks: solid, off the road by CLEAR like the rest)
            int k = 0;
            for (double z = 30.0; z > -100.0; z -= 13.0)
                foreach (int side in new[] { -1, 1 })
                {
                    k++;
                    var p = V(side * (11.5 + 5.0 * RockMesh.Hash(k, 1, 1501)), z + 6.0 * RockMesh.Hash(k, 2, 1501));
                    if (!SpotOk(p, 0.8) || (p.Y > 8f && p.Y < 40f))   // (not before the grandstands)
                        continue;
                    Claim(p, 0.8);
                    Trunk(W3(p), 0.6, 3.0);
                    if (!Draws)
                        continue;
                    var t = new RockMesh();
                    float h = 4.2f + 3.2f * RockMesh.Hash(k, 3, 1501);
                    t.Spike(U(p, -0.1), 0.42f, h, 1510 + k, 6);
                    for (int b = 0; b < 4; b++)
                    {
                        // a branch: a thin wedge up and out
                        float a = b * 1.9f + k, y = h * (0.38f + 0.13f * b);
                        var o = new Vector3(Mathf.Cos(a), 0.75f, Mathf.Sin(a)) * (1.7f - 0.28f * b);
                        var root = U(p, y);
                        var sd = Vector3.Cross(o, Vector3.up).normalized * 0.11f;
                        t.Tri(root - sd, root + sd, root + o, Vector3.up);
                        t.Tri(root + Vector3.up * 0.2f, root - sd, root + o, -sd);
                        t.Tri(root + Vector3.up * 0.2f, root + sd, root + o, sd);
                    }
                    t.Commit(Root, "burnt tree", _burnt ??= Mats.Lit(new Color(0.07f, 0.055f, 0.055f), "kaboom_burnt"));
                }
            if (!Draws)
                return;
            // the ash itself, in 12 m pieces: from the road's edge out, drifted, its far edge broken
            foreach (int side in new[] { -1, 1 })
                for (int c = 0; c < 13; c++)
                {
                    var m = new RockMesh();
                    float z0 = 48f - c * 12f;
                    const int Nx = 9, Nz = 6;
                    Vector3 P(int i, int j)
                    {
                        int gz = c * Nz + j;
                        float x = 5.7f + 2.1f * i + (i > 0 ? 1.3f * (RockMesh.Hash(i, gz, 1551 + side) - 0.5f) : 0f), z = z0 - 2f * j;
                        float drift = i < 2 ? 0f : 0.34f * RockMesh.Hash(i, gz, 1561 + side) * Mathf.Min(1f, (Nx - i) * 0.5f);
                        if (i == 0)
                            return U(V(side * (5.35f + 0.75f * RockMesh.Hash(gz, 3, 1581 + side)), z), 0.056f);   // (blown over the road's edge, unevenly)
                        return U(V(side * x, z), 0.042f + drift);
                    }
                    for (int i = 0; i < Nx; i++)
                        for (int j = 0; j < Nz; j++)
                        {
                            if (i > 5 && RockMesh.Hash(i, c * Nz + j, 1571 + side) < (i - 5) * 0.28f)
                                continue;
                            var q = Flat2((P(i, j) + P(i + 1, j + 1)) * 0.5f);
                            if (K.IsWater(q) || (i > 0 && RoadDist(q) < W * 0.5 - 0.6) || (i == 0 && z0 < -80f))
                                continue;
                            m.Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), Vector3.up, 5f);
                        }
                    m.Commit(Root, "ash", _ash, false);
                }
        }

        Material? _burnt;

        /// <summary>The fumarole field: little sulphur cones smoking away off the road, yellow crust round them.</summary>
        void Fumaroles()
        {
            int k = 0, steam = 0;
            var cones = Draws ? new RockMesh() : null;
            var crust = Draws ? new RockMesh() : null;
            for (int seg = 2; seg <= 6; seg++)
            {
                var a = Wp[seg];
                var b = Wp[seg + 1];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                for (float s = 3f; s < Vec2.Distance(a, b); s += 4.6f)
                    foreach (int side in new[] { -1, 1 })
                    {
                        k++;
                        var p = a + d * s + r * (side * (11.0f + 9f * RockMesh.Hash(k, 1, 1601)));
                        double rad = 0.8 + 1.0 * RockMesh.Hash(k, 2, 1601);
                        if (RockMesh.Hash(k, 3, 1601) < 0.25f || !SpotOk(p, rad))
                            continue;
                        Claim(p, rad);
                        double h = rad * 1.35;
                        Collider(V3(rad * 1.5, h, rad * 1.5), W3(p, h * 0.5), k * 31.0);
                        if (cones == null || crust == null)
                            continue;
                        cones.Butte(U(p), (float)rad, (float)rad, (float)h, k * 31f, 1610 + k, 8, 0.42f);
                        for (int i = 0; i < 10; i++)
                        {
                            float a0 = i * Mathf.PI * 0.2f, a1 = (i + 1) * Mathf.PI * 0.2f;
                            Vec2 C(float an, int q) => p + V(Math.Cos(an), Math.Sin(an)) * (float)(rad * (1.7 + 0.9 * RockMesh.Hash(q % 10, k, 1620)));
                            crust.Tri(U(p, 0.03), U(C(a0, i), 0.02), U(C(a1, i + 1), 0.02), Vector3.up, 3f);
                        }
                        Glow(V3(rad * 0.5, 0.05, rad * 0.5), W3(p, h * 1.03), Col(1.0, 0.45, 0.1), k * 20.0, 1.8);
                        if (steam++ % 2 == 0 && steam < 24)
                            Fx("steam", W3(p, h), 0.2f + 0.14f * RockMesh.Hash(k, 4, 1601));
                    }
            }
            cones?.Commit(Root, "sulphur cones", Rocky(new Color(0.82f, 0.68f, 0.26f), "kaboom_sulphur_rock"));
            crust?.Commit(Root, "sulphur crust", Rocky(new Color(0.75f, 0.64f, 0.2f), "kaboom_sulphur_crust"), false);
        }

        static readonly (string Name, float W)[] Rubble =
        {
            ("kart/volcano/rock_a", 1f), ("kart/volcano/rock_c", 1f), ("kart/volcano/rock_e", 1f), ("kart/volcano/rock_g", 1f), ("kart/volcano/rock_i", 1f),
            ("kart/volcano/boulder_a", 0.6f), ("kart/volcano/boulder_c", 0.6f),
        };

        /// <summary>Ground pass (visual only, after every solid piece; no game random draws): cooled crust patches and rubble off
        /// the road, cliffs round the volcano's foot, smoke and embers from the crater, embers over the lava, warm light
        /// from the lava on the rocks.</summary>
        void Dress()
        {
            if (!Draws)
                return;
            Patches(7451, "kart_crust", 3.0, 8.0, DressOk);
            Patches(7452, "kart_crust", 2.0, 5.0, DressOk);
            EdgeScatter(7453, Rubble, 1.6, 6.0, 1.6, DressOk, 0.5f, 1.4f, 0.45f);
            // the mountain's foot: crags leaning on the cone, clear of its mouths and the road
            var foot = new RockMesh();
            for (int k = 0; k < 22; k++)
            {
                double a = k * GdMath.TAU / 22.0 + 0.2;
                var d = V(Math.Cos(a), Math.Sin(a));
                var p = Mid + d * 51.5f;
                if (RoadDist(p) < W * 0.5 + Clear + 6.0 || (Math.Abs(_north.To(p).Lat) < 26.0 && p.Y < Mid.Y) || (Math.Abs(_west.To(p).Lat) < 26.0 && p.X < Mid.X))
                    continue;
                foot.Butte(U(p), 5.5f + (k % 3), 3.6f, 4.5f + (k % 4) * 1.6f, YawF(d) + 90f + (k % 3 - 1) * 14f, 1850 + k, 9, 0.5f);
                foot.Butte(U(p + new Vec2(-d.Y, d.X) * 5f + d * 1.5f), 3f, 2.4f, 2.4f + (k % 3), k * 40f, 1880 + k, 7, 0.5f);
            }
            foot.Commit(Root, "mountain foot", _rock);
            Ruins();
            // the crater: smoke rolling up, embers
            Fx("crater_smoke", W3(Mid, 45.0), 9f);
            Fx("embers", W3(Mid, 45.0), 4f);
            Fx("embers", W3(JetAt, -0.6), 3f);
            Fx("embers", W3(V(-91, -34), -0.6), 2.4f);
            // the lava: embers rising off each pool and the channel, a low warm light from below
            foreach (var r in Water)
            {
                var pc = r.GetCenter();
                if (Vec2.Distance(pc, Mid) < 24f)
                    continue;   // (the lake has its own)
                Fx("embers", W3(pc, -0.8), Math.Max(r.Size.X, r.Size.Y) > 20f ? 2.2f : 1.4f);
                Light(W3(pc, 3.0), Col(1.0, 0.38, 0.08), 26.0, 34.0);
            }
        }

        /// <summary>Crags of the mountain's own rock over the empty ground round the loop (visual only, no colliders, off the
        /// road by CLEAR; never claimed).</summary>
        void Outcrops()
        {
            if (!Draws)
                return;
            var e = K.Extent().Grow((float)(K.Margin * 0.6));
            var m = new RockMesh();
            for (int i = 0; i < 18; i++)
                for (int j = 0; j < 18; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 18f + (float)Math.Sin(i * 7.7 + j) * 4f,
                        e.Position.Y + (j + 0.5f) * e.Size.Y / 18f + (float)Math.Cos(j * 5.3 + i) * 4f);
                    if (((i * 7 + j * 11) % 5) != 0 || !SpotOk(p, 7.0))
                        continue;
                    // (three or four crags leaning together, the middle one tallest)
                    float s = 3.2f + ((i * 13 + j * 5) % 7) * 0.45f;
                    int id = i * 18 + j;
                    m.Butte(U(p), s * 0.8f, s * 0.7f, s * 1.5f, id * 31f, 1900 + id, 8, 0.42f);
                    for (int k = 0; k < 3; k++)
                    {
                        double a = k * 2.1 + id;
                        m.Butte(U(p + V(Math.Cos(a), Math.Sin(a)) * s * 0.85f), s * 0.6f, s * 0.5f, s * (0.55f + 0.5f * RockMesh.Hash(id, k, 1801)), id * 17f + k * 50f, 2300 + id * 4 + k, 7, 0.5f);
                    }
                }
            m.Commit(Root, "outcrops", Rocky(new Color(0.66f, 0.5f, 0.52f), "kaboom_outcrop"));
        }

        /// <summary>Ground pass: Inferno World's ruins (visual only, off everything solid): colonnades of whole and broken
        /// columns on the open ground, a ruined tower and a knight on his pedestal far out, braziers burning by
        /// the road. (The mountains round the valley: .Valley.)</summary>
        void Ruins()
        {
            if (Models.Load("kart/volcano/column") == null)
                return;
            var e = K.Extent().Grow(20f);
            string[] cols = { "kart/volcano/column", "kart/volcano/column_broken_a", "kart/volcano/column_broken_b" };
            int clusters = 0;
            for (int i = 0; i < 7 && clusters < 4; i++)
                for (int j = 0; j < 7 && clusters < 4; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 7f, e.Position.Y + (j + 0.5f) * e.Size.Y / 7f);
                    if (((i * 3 + j * 5) % 4) != 1 || !DressOk(p, 9.0))
                        continue;
                    for (int k = 0; k < 4; k++)
                    {
                        double a = k * GdMath.TAU / 4.0 + i;
                        var q = p + V(Math.Cos(a), Math.Sin(a)) * 5.0f;
                        string n = cols[(i + j + k) % cols.Length];
                        Model(n, W3(q), V3(0, n == "kart/volcano/column" ? 8.0 : 4.5, 0), k * 37.0 + j * 11.0);
                    }
                    clusters++;
                }
            // the tower and the knight: the two open spots furthest from the road
            var far = new List<(double D, Vec2 P)>();
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 9; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 9f, e.Position.Y + (j + 0.5f) * e.Size.Y / 9f);
                    if (DressOk(p, 13.0))
                        far.Add((RoadDist(p), p));
                }
            far.Sort((a, b) => b.D.CompareTo(a.D));
            if (far.Count > 0)
                Model("kart/volcano/tower", W3(far[0].P), V3(0, 26, 0), far[0].P.X * 7.0);
            if (far.Count > 1 && Vec2.Distance(far[0].P, far[1].P) > 30f)
            {
                Model("kart/volcano/pedestal", W3(far[1].P), V3(16, 0, 0), 0.0);
                Model("kart/volcano/statue", W3(far[1].P, 4.4), V3(0, 13, 0), YawDeg(Wp[T.RoadDist(far[1].P).I] - far[1].P));
            }
            // braziers burning by the road, past the runoff
            int n2 = 0;
            AlongRoad(W * 0.5 + Clear + 1.4, 26.0, (p, face, f) =>
            {
                if ((n2++ % 2) != 0 || Vec2.Distance(p, Mid) < 52f || !DressOk(p, 1.2))
                    return;
                if (Model(n2 % 4 == 1 ? "kart/volcano/brazier_a" : "kart/volcano/brazier_b", W3(p), V3(0, 1.5, 0), YawDeg(face)) != null)
                {
                    Fx("embers", W3(p, 1.5), 0.35f);
                    Light(W3(p, 2.0), Col(1.0, 0.5, 0.15), 12.0, 7.0);
                }
            }, 0.4);
        }

        /// <summary>volcano.gd:77-88 _ramp: the rock ramp across the whole west road (heading south), 1.3 m up; the lava
        /// channel right after it.</summary>
        void RockRamp()
        {
            const double x = VolcanoTrack.RampX, z0 = VolcanoTrack.RampZ0, z1 = VolcanoTrack.RampZ1, len = z1 - z0;
            Ramp(W, len, 1.3, V3(x, 0.6, (z0 + z1) * 0.5), 180.0, Col(0.32, 0.28, 0.26));
            Box(V3(W, 1.3, 0.3), V3(x, 0.65, z1), Col(0.25, 0.22, 0.2));
            if (Draws)
            {
                // the road runs up it, amber arrows on the way
                var top = new RockMesh();
                var arrows = new RockMesh();
                Vector3 P(double lat, double s, double lift) => U(V(x + lat, z0 + s), 0.062 + 1.3 * s / len + lift);
                for (int k = 0; k < 5; k++)
                    top.Quad(P(-W * 0.5, k * 2.0, 0), P(W * 0.5, k * 2.0, 0), P(W * 0.5, k * 2.0 + 2.0, 0), P(-W * 0.5, k * 2.0 + 2.0, 0), Vector3.up, 8f);
                for (int k = 0; k < 3; k++)
                    foreach (int side in new[] { -1, 1 })
                        arrows.Quad(P(0, 3.4 + k * 2.4, 0.015), P(side * 2.6, 1.6 + k * 2.4, 0.015), P(side * 2.6, 0.9 + k * 2.4, 0.015), P(0, 2.7 + k * 2.4, 0.015), Vector3.up);
                top.Commit(Root, "ramp road", Rocky(new Color(0.72f, 0.64f, 0.64f), "kaboom_ramp"), false);
                arrows.Commit(Root, "ramp arrows", Mats.Glowing(new Color(0.5f, 0.25f, 0.03f), new Color(0.9f, 0.4f, 0.04f), "kaboom_arrows"), false);
            }
            foreach (double side in new[] { -1.0, 1.0 })
                Cyl(0.25, 2.0, V3(x + side * (W * 0.5 + 0.8), 1.0, z0 - 1.0), Col(0.95, 0.75, 0.2));
            NoScenery.Add(new Rect2(V(x - W, z0 - 6.0), V(W * 2.0, len + 22.0)));
            Light(V3(x, 2.0, z1 + 1.0 + VolcanoTrack.Channel * 0.5), Col(1.0, 0.45, 0.15), 18.0, 14.0);
        }
    }
}
