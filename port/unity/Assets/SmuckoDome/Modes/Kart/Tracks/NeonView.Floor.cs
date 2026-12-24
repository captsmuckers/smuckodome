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
    /// Kart ground pass (2026-12-20): NEON CITY's floor, kept in its own style. All of it is made in code (no pack needed),
    /// visual only and built only where something draws; no game random number is drawn (its own System.Random).
    /// <list type="bullet">
    /// <item>Wet dark asphalt on the road and the plaza; the open ground dark too, a faint light grid glowing on it (thin
    /// lines every 12 m, nodes at the crossings).</item>
    /// <item>Glowing edge strips (cyan left, magenta right) and amber lane dashes instead of the white paint.</item>
    /// <item>Chevrons on the runoff at every bend, pointing into it, pulsing in sequence (<see cref="NeonPulse"/>).</item>
    /// <item>Puddles (near-mirror discs) that catch the signs through one realtime reflection probe, rendered once.</item>
    /// <item>Steam from street vents and a low mist (Hovl's smoke, recoloured: only with the pack).</item>
    /// </list>
    /// </summary>
    public sealed partial class NeonView
    {
        static readonly Color EdgeL = new Color(0.2f, 0.9f, 1.0f), EdgeR = new Color(1.0f, 0.2f, 0.65f), Amber = new Color(1.0f, 0.72f, 0.18f);
        NeonPulse? _pulse;

        /// <summary>The road's wet asphalt and the ground's grid (made once per run, shared).</summary>
        void NeonMaterials()
        {
            if (!Draws)
                return;
            var asphalt = AsphaltTex(256, 9001);
            var road = Mats.Lit(new Color(0.2f, 0.2f, 0.24f), "neon_wet_asphalt");
            road.SetTexture("_BaseMap", asphalt);
            road.SetFloat("_Smoothness", 0.42f);   // (lamps lie on it as a sheen; the signs' colours on the wet are drawn: Smear)
            road.SetFloat("_Metallic", 0.0f);
            RoadMaterial = road;
            RoadTile = 5f;
            // (the open ground: the same wet dark asphalt, a little duller; its light grid is drawn as lines, NeonGrid: the game's
            // look swaps the Lit shader, which loses an emission map)
            var ground = Mats.Lit(new Color(0.11f, 0.11f, 0.14f), "neon_ground");
            ground.SetTexture("_BaseMap", asphalt);
            ground.SetFloat("_Smoothness", 0.72f);
            GroundMaterial = ground;
            GroundTile = 8f;
        }

        /// <summary>Glowing edge strips along both road edges and amber dashes down the middle (not round the plaza ring).</summary>
        void NeonLines()
        {
            if (!Draws)
                return;
            // (in pieces that follow the road down into the tunnel; the edges' own mitred lines, so they meet at the bends)
            for (int i = 0; i < Wp.Count; i++)
            {
                double s0 = T.Cum[i], s1 = T.Cum[i + 1], mid = (s0 + s1) * 0.5;
                bool deep = T.Dips[0].S1 > s0 && T.Dips[0].S0 < s1;
                int n = deep ? Math.Max(1, (int)Math.Ceiling((s1 - s0) / 2.0)) : 1;
                for (int k = 0; k < n; k++)
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        var c = side < 0 ? EdgeL : EdgeR;
                        double u0 = s0 + (s1 - s0) * k / n, u1 = s0 + (s1 - s0) * (k + 1) / n, lat = side * (W * 0.5 - 0.35);
                        Strip(_cut.Mitred(u0, lat, mid), _cut.Mitred(u1, lat, mid), -T.Dips[0].DepthAt(u0), -T.Dips[0].DepthAt(u1), 0.16, 0.065, Col(c.r, c.g, c.b), 2.6);
                    }
                if (IsRing(i) || s1 - s0 < 18.0)
                    continue;
                for (double u = s0 + 3.0; u < s1 - 3.0; u += 5.0)
                    Strip(T.AtLap(u - 0.9), T.AtLap(u + 0.9), -T.Dips[0].DepthAt(u - 0.9), -T.Dips[0].DepthAt(u + 0.9), 0.16, 0.065, Col(Amber.r, Amber.g, Amber.b), (Calm.On ? 0.5 : 1.6));
            }
        }

        /// <summary>A glowing line on the road from a (ya high) to b (yb high), w wide, `lift` over it.</summary>
        void Strip(Vec2 a, Vec2 b, double ya, double yb, double w, double lift, Rgba c, double energy)
        {
            var g = Glow(V3(w, 0.02, Math.Sqrt(Vec2.DistanceSquared(a, b) + (yb - ya) * (yb - ya)) + 0.02), W3((a + b) * 0.5f, (ya + yb) * 0.5 + lift), c, YawDeg(b - a), energy);
            if (g != null && g.GetComponent<Renderer>() is Renderer r)
                _always.Add(r.sharedMaterial);   // (the road's lines stay on when the town goes dark)
            if (g != null && Math.Abs(yb - ya) > 0.001)
                g.transform.localRotation = Quaternion.LookRotation(U(b, yb) - U(a, ya), Vector3.up);
        }

        /// <summary>The light grid on the open ground: thin glowing lines every 12 m both ways (cyan one way, violet the other)
        /// and a node at every other crossing, all sharing two materials; under the road and the buildings they don't show.</summary>
        void NeonGrid()
        {
            var e = K.Extent().Grow((float)(K.Margin * 0.7));
            const float Cell = 12f;
            var cyan = Mats.Glowing(new Color(0.02f, 0.06f, 0.08f), new Color(0.12f, 0.6f, 0.85f), "neon_grid_cyan");
            var violet = Mats.Glowing(new Color(0.05f, 0.02f, 0.08f), new Color(0.5f, 0.15f, 0.8f), "neon_grid_violet");
            var node = Mats.Glowing(new Color(0.08f, 0.08f, 0.1f), new Color(0.9f, 0.8f, 1.2f), "neon_grid_node");
            // (in pieces, so none hangs over the tunnel's open ramps or runs over the road)
            void Line(Vec2 c, double sx, double sz, Material m)
            {
                var r = new RockMesh();
                bool x = sx > sz;
                double len = Math.Max(sx, sz), w = Math.Min(sx, sz) * 0.5;
                int n = Math.Max(1, (int)Math.Ceiling(len / 2.0));
                for (int k = 0; k < n; k++)
                {
                    double u0 = -len * 0.5 + len * k / n, u1 = -len * 0.5 + len * (k + 1) / n;
                    Vec2 a = x ? c + V(u0, -w) : c + V(-w, u0), b = x ? c + V(u1, w) : c + V(w, u1), mid = (a + b) * 0.5f;
                    if (RoadDist(mid) < W * 0.5 + 0.2 || _cut.FloorY(mid) < -0.0001 && T.DipAt(mid).Dip != null && !T.Dips[0].RoofedAt(T.DipAt(mid).S))
                        continue;
                    r.Quad(U(V(a.X, a.Y), 0.011), U(V(b.X, a.Y), 0.011), U(V(b.X, b.Y), 0.011), U(V(a.X, b.Y), 0.011), Vector3.up);
                }
                r.Commit(Root, "light grid", m, false);
            }
            float x0 = Mathf.Ceil(e.Position.X / Cell) * Cell, z0 = Mathf.Ceil(e.Position.Y / Cell) * Cell;
            for (float x = x0; x < e.End.X; x += Cell)
                Line(new Vec2(x, e.GetCenter().Y), 0.09, e.Size.Y, cyan);
            for (float z = z0; z < e.End.Y; z += Cell)
                Line(new Vec2(e.GetCenter().X, z), e.Size.X, 0.09, violet);
            int k = 0;
            for (float x = x0; x < e.End.X; x += Cell)
                for (float z = z0; z < e.End.Y; z += Cell)
                    if ((k++ & 1) == 0 && RoadDist(new Vec2(x, z)) > W * 0.5 + 1.0)
                        Line(new Vec2(x, z), 0.45, 0.45, node);
        }

        static readonly System.Numerics.Vector3 Vec3Zero = System.Numerics.Vector3.Zero;

        /// <summary>The bends' chevrons, puddles, steam vents, mist, the reflection probe.</summary>
        void NeonDress()
        {
            if (!Draws)
                return;
            NeonGrid();
            var rnd = new System.Random(7202);
            _pulse = Root.gameObject.AddComponent<NeonPulse>();
            int n = Wp.Count;
            int chev = 0;
            for (int i = 0; i < n; i++)
            {
                if (IsRing(i) && IsRing((i - 1 + n) % n))
                    continue;   // (the plaza ring turns all the way round: its island is the sign)
                var a = Wp[(i - 1 + n) % n];
                var b = Wp[i];
                var c = Wp[(i + 1) % n];
                var d0 = Vec2.Normalize(b - a);
                var d1 = Vec2.Normalize(c - b);
                double turn = Math.Atan2(d0.X * d1.Y - d0.Y * d1.X, Vec2.Dot(d0, d1));
                if (Math.Abs(turn) < 0.4)
                    continue;
                // inward: toward the bend's inside; the chevrons sit on the outside runoff, pointing in
                var mi = Vec2.Normalize(new Vec2(-d0.Y, d0.X) + new Vec2(-d1.Y, d1.X));
                var inward = turn > 0 ? mi : -mi;
                var along = Vec2.Normalize(d0 + d1);
                for (int k = -2; k <= 2; k++)
                {
                    var p = b - inward * (float)(W * 0.5 + 1.7) + along * (k * 3.2f);
                    if (!DressOk(p) || T.IsWater(p))
                        continue;
                    Chevron(p, inward, chev * 0.18f + (k + 2) * 0.22f);
                }
                chev++;
            }
            // puddles: on the road's edges and the pavement round it
            var puddle = Mats.Lit(new Color(0.09f, 0.11f, 0.2f), "neon_puddle");
            puddle.SetFloat("_Smoothness", 0.96f);
            puddle.SetFloat("_Metallic", 0.3f);
            for (int k = 0; k < 70; k++)
            {
                int i = rnd.Next(n);
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var f = Vec2.Normalize(b - a);
                var rt = new Vec2(-f.Y, f.X);
                var p = Vec2.Lerp(a, b, (float)rnd.NextDouble()) + rt * (float)((rnd.NextDouble() < 0.5 ? -1 : 1) * (W * 0.5 - 1.5 + rnd.NextDouble() * 5.0));
                double r = 0.5 + rnd.NextDouble() * 1.3;
                if (!DressOk(p) || T.IsWater(p))
                    continue;
                for (int j = 0; j < 2; j++)
                {
                    var q = p + new Vec2((float)(rnd.NextDouble() - 0.5), (float)(rnd.NextDouble() - 0.5)) * (float)r;
                    if (Cyl(r * (0.6 + 0.4 * rnd.NextDouble()), 0.01, W3(q, 0.056 + j * 0.001), Col(0.03, 0.035, 0.06), Yaw(0), false) is GameObject g
                        && g.GetComponent<MeshRenderer>() is MeshRenderer mr)
                    {
                        mr.sharedMaterial = puddle;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
            // steam vents on the pavements (a grate; the steam with the pack)
            var grate = Mats.Lit(new Color(0.06f, 0.06f, 0.07f), "neon_grate");
            for (int k = 0; k < 16; k++)
            {
                int i = rnd.Next(n);
                if (IsRing(i))
                    continue;
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var f = Vec2.Normalize(b - a);
                var rt = new Vec2(-f.Y, f.X);
                var p = Vec2.Lerp(a, b, (float)(0.15 + 0.7 * rnd.NextDouble())) + rt * (float)((rnd.NextDouble() < 0.5 ? -1 : 1) * (W * 0.5 + 2.2));
                if (!DressOk(p) || T.IsWater(p))
                    continue;
                if (Box(V3(1.4, 0.03, 1.0), W3(p, 0.06), Col(0.06, 0.06, 0.07), Yaw(YawDeg(f)), false) is GameObject g && g.GetComponent<MeshRenderer>() is MeshRenderer gr)
                    gr.sharedMaterial = grate;
                Glow(V3(1.2, 0.01, 0.8), W3(p, 0.05), Col(1.0, 0.45, 0.15), YawDeg(f), 0.6);
                Fx("steam", W3(p, 0.1), 0.22f + (float)rnd.NextDouble() * 0.12f);
            }
            // a low haze over the plaza and the waterfront
            foreach (double x in new[] { -20.0, 30.0, 80.0 })
                Fx("mist", V3(x, 0.4, 128), 1.4f);
            // one realtime reflection probe over the whole city, rendered once: the wet road and the puddles catch the neon
            var probeGo = new GameObject("neon_reflections");
            probeGo.transform.SetParent(Root, false);
            var e = K.Extent();
            probeGo.transform.localPosition = U(e.GetCenter(), 3.0);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(e.Size.X + 120f, 80f, e.Size.Y + 120f);
            probe.resolution = 256;
            probe.hdr = true;
            probe.importance = 2;
            probe.boxProjection = false;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.04f, 0.02f, 0.08f);
            probe.RenderProbe();
        }

        /// <summary>A "&gt;" on the ground at p pointing along dir, glowing amber, pulsing at phase.</summary>
        void Chevron(Vec2 p, Vec2 dir, float phase)
        {
            var tip = p + dir * 0.7f;
            foreach (float s in new[] { -1f, 1f })
            {
                // an arm runs back from the tip at 45 degrees either side of -dir
                float ang = s * Mathf.PI * 0.25f;
                var back = -dir;
                var arm = new Vec2(back.X * Mathf.Cos(ang) - back.Y * Mathf.Sin(ang), back.X * Mathf.Sin(ang) + back.Y * Mathf.Cos(ang));
                var centre = tip + arm * 0.8f;
                if (Glow(V3(0.32, 0.03, 1.7), W3(centre, 0.07), Col(Amber.r, Amber.g, Amber.b), YawDeg(arm), 3.0) is GameObject g
                    && g.GetComponent<Renderer>() is Renderer r)
                    _pulse?.Add(r, Amber * 3.0f, phase);
            }
        }

        /// <summary>Tiling dark asphalt: grain and soft patches (value noise on a wrapping lattice), grey.</summary>
        static Texture2D AsphaltTex(int size, int seed)
        {
            var sheet = new Pics.Sheet<Color32>(size * size, px =>
            {
                Pics.Rows(size, y =>
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (float)x / size, v = (float)y / size;
                        float n = 0.45f * Noise(u, v, 4, seed) + 0.3f * Noise(u, v, 16, seed + 1) + 0.25f * Noise(u, v, 64, seed + 2);
                        float speck = Hash(x, y, seed + 3) > 0.985f ? 0.25f : 0f;
                        float g = Mathf.Clamp01(0.62f + 0.5f * (n - 0.5f) + speck);
                        byte b = (byte)(g * 255f);
                        px[y * size + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 6), 255);
                    }
                });
            });
            return Pics.Of("neon_asphalt", sheet, () => new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 });
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>Value noise at (u, v) in [0, 1) on a period-wrapping lattice of `period` cells.</summary>
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float H(int i, int j) => Hash(((i % period) + period) % period, ((j % period) + period) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }
    }

    /// <summary>Kart ground pass: the neon track's chevrons, lit steadily.</summary>
    public sealed class NeonPulse : MonoBehaviour
    {
        readonly List<(Renderer R, Color E, float Phase)> _items = new List<(Renderer, Color, float)>();
        MaterialPropertyBlock? _mpb;

        public void Add(Renderer r, Color emission, float phase) => _items.Add((r, emission, phase));

        void Update()
        {
            _mpb ??= new MaterialPropertyBlock();
            float t = Time.time * 1.6f;
            foreach (var (r, e, ph) in _items)
            {
                if (r == null)
                    continue;
                // (a light runs along them; calm: steady)
                float w = Mathf.Repeat(t - ph, 1f), k = Calm.On ? 0.35f : 0.2f + 0.8f * Mathf.Pow(Mathf.Max(0f, 1f - w * 2.2f), 1.5f);
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", e * k);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
