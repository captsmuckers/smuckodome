using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What answers the karts and the beat in NEON CITY: the arcade machine's floor lights up under whoever drives over it, its level
    /// is built of blocks and swept by scan lines; the club's floor has patterns of light going round it, and a rail with people at it.</summary>
    public sealed partial class NeonView
    {
        readonly List<(Renderer R, Vector3 At, Color C)> _cells = new List<(Renderer, Vector3, Color)>();
        readonly List<Transform> _sweeps = new List<Transform>();
        readonly List<(Transform T, float R, float Speed, float Phase)> _spots = new List<(Transform, float, float, float)>();
        Transform? _pattern;

        void ArcadeLevel(Vec2 a, Vec2 d, Vec2 n, float len, float half, float high)
        {
            var q = Turned(d);
            var h = new Heap();
            // the level along both walls: steps and stacks of blocks, coins over them, hearts and stars up high
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < (int)(len / 0.8f); k++)
                {
                    var p = a + d * (0.4f + 0.8f * k) + n * s * (half - 0.45f);
                    int side = s < 0 ? 1 : 2, tall = 1 + (int)(4f * Fog2(k * 0.23f, side * 9f, 7801, 2));
                    for (int j = 0; j < tall; j++)
                        h.Box(j == tall - 1 ? Tube(4) : (k / 4 + j) % 3 == 0 ? Tube(5) : Tube(2), U(p, 0.4 + 0.8 * j), Vector3.one * 0.7f, q);
                    if (k % 3 == 1)
                        h.Box(Tube(3), U(p, 0.8 * tall + 1.0), new Vector3(0.14f, 0.5f, 0.36f), q);
                    for (int j = 0; j < 3; j++)
                        if (RockMesh.Hash(k, j * 2 + side, 7802) < 0.4f)
                            h.Box(Tube(k + j), U(a + d * (0.8f * k) + n * s * (half - 0.08f), 4.6 + 8.6 * RockMesh.Hash(k, j * 2 + side, 7803)), Vector3.one * 0.22f, q);
                }
            // blocks hanging from the lid, in runs
            for (int k = 0; k < (int)(len / 0.9f); k++)
                for (int j = -9; j <= 9; j++)
                {
                    float v = Fog2(k * 0.2f, j * 0.2f + 30f, 7804, 2);
                    if (v > 0.47f)
                        h.Box(v > 0.56f ? Tube(0) : Tube(1), U(a + d * (0.45f + 0.9f * k) + n * (j * half / 9.6f), high - 0.35 - (v > 0.56f ? 0.5 : 0.0)), Vector3.one * 0.6f, q);
                }
            h.Put(Root, "level");
            for (int k = 0; k < 6; k++)
            {
                var g = PixelArt(Root, k % 2 == 0 ? 6 : 7, 0.24f);
                g.localPosition = U(a + d * (len * (k + 0.5f) / 6f) + n * (k % 2 == 0 ? 1f : -1f) * (half - 0.2f), 11.6);
                g.localRotation = Quaternion.LookRotation(Face(-n) * (k % 2 == 0 ? 1f : -1f));
            }
            // the floor: cells that light up near a kart
            for (float s = 0.9f; s < len - 0.8f; s += 1.75f)
                foreach (float x in new[] { -8.9f, -7.2f, -4.6f, -1.55f, 1.55f, 4.6f, 7.2f, 8.9f })
                {
                    bool road = Mathf.Abs(x) < 6f;
                    var m = new RockMesh();
                    float w = road ? 1.4f : 0.74f;
                    m.Quad(new Vector3(-w, 0, -0.78f), new Vector3(w, 0, -0.78f), new Vector3(w, 0, 0.78f), new Vector3(-w, 0, 0.78f), Vector3.up);
                    if (m.Commit(Root, "cell", CellMat, false) is not GameObject g)
                        continue;
                    g.transform.localPosition = U(a + d * s + n * x, road ? 0.062 : 0.045);
                    g.transform.localRotation = q;
                    var c = Neons[((Calm.On ? 0 : (int)(s / 1.75f)) + (int)(x + 9f)) % 5]   /* (calm: one colour all the way along: changing every 1.75 m they flickered under a kart) */;
                    _cells.Add((g.GetComponent<Renderer>(), g.transform.localPosition, new Color(c.R, c.G, c.B)));
                }
            // bars of light that sweep through it, like a tube redrawing its picture
            for (int k = 0; k < 3; k++)
            {
                var g = Node("scan line");
                new Heap().Box(Tube(1), new Vector3(-half + 0.1f, high * 0.5f, 0), new Vector3(0.08f, high, 0.12f)).Box(Tube(1), new Vector3(half - 0.1f, high * 0.5f, 0), new Vector3(0.08f, high, 0.12f)).Box(Tube(1), new Vector3(0, high - 0.1f, 0), new Vector3(half * 2f, 0.08f, 0.12f)).Put(g, "scan line");
                g.localRotation = q;
                _sweeps.Add(g);
            }
        }

        /// <summary>The pads in light, on top of the plates every track has: a boost pad framed in white with orange arrows, a jump pad in white with blue
        /// ones up its slope and a bar at its lip. Nothing else on the road is framed in white; they stay on in the surge.</summary>
        void PadLights()
        {
            if (!Draws)
                return;
            foreach (var pd in T.Pads)
            {
                double y = GroundH(pd.C), rise = pd.Jump ? 0.55 : 0.0, half = pd.Jump ? 1.7 : KartTrack.PadLen * 0.5, w = KartTrack.PadW * 0.5 + 0.12;
                var side = new Vec2(-pd.D.Y, pd.D.X);
                Vec2 At(double along, double lat) => pd.C + pd.D * (float)along + side * (float)lat;
                double Up(double along) => y + (along / (half * 2.0) + 0.5) * rise;
                Rgba white = Col(1.0, 0.97, 0.9), arrow = pd.Jump ? Col(0.1, 0.55, 1.0) : Col(1.0, 0.42, 0.05);
                foreach (double s in new[] { -1.0, 1.0 })
                    Strip(At(-half, s * w), At(half, s * w), Up(-half), Up(half), 0.14, 0.13, white, (Calm.On ? 0.8 : 1.5));
                foreach (double e in new[] { -half, half })
                    Strip(At(e, -w), At(e, w), Up(e), Up(e), e > 0 && pd.Jump ? 0.26 : 0.14, 0.13, e > 0 && pd.Jump ? arrow : white, e > 0 && pd.Jump ? (Calm.On ? 0.9 : 2.6) : (Calm.On ? 0.8 : 1.5));
                for (int k = 0; k < 3; k++)
                    foreach (double s in new[] { -1.0, 1.0 })
                    {
                        double tip = half * (-0.4 + 0.62 * k), tail = tip - half * 0.42;
                        Strip(At(tail, s * w * 0.72), At(tip, 0.0), Up(tail), Up(tip), 0.3, 0.16, arrow, (Calm.On ? 0.7 : 1.7));
                    }
            }
        }

        static Material? _cellMat;
        static Material CellMat => _cellMat != null ? _cellMat : _cellMat = Mats.Glowing(new Color(0.02f, 0.02f, 0.035f), new Color(0.04f, 0.05f, 0.09f), "neon_cell");

        // ------------------------------------------------------------------ the club

        /// <summary>The rail between the dancers and the road, round the outside (solid, on every peer): its points, clear of the doors and the bar.</summary>
        IEnumerable<(Vec2 A, Vec2 B, Vec2 In)> ClubRail()
        {
            var floor = Hall("club").Floor.Grow(-1.2f);
            double r = NeonTrack.RingR + W * 0.5 + Clear + 0.9;
            Vec2 At(double deg) => NeonTrack.DanceFloor + V(Math.Sin(deg * Math.PI / 180.0), -Math.Cos(deg * Math.PI / 180.0)) * (float)r;
            for (double a = 62.0; a < 296.0; a += 4.0)
            {
                Vec2 p = At(a), q = At(a + 4.0), mid = (p + q) * 0.5f;
                if (!floor.HasPoint(p) || !floor.HasPoint(q) || RoadDist(mid) < W * 0.5 + Clear + 0.4 || a > 150.0 && a < 208.0)
                    continue;
                yield return (p, q, Vec2.Normalize(NeonTrack.DanceFloor - mid));
            }
        }

        void ClubRailSolid()
        {
            foreach (var (a, b, _) in ClubRail())
                Collider(V3(0.16, 1.1, Vec2.Distance(a, b) + 0.1), W3((a + b) * 0.5f, 0.55), YawDeg(b - a));
        }

        void ClubFloor()
        {
            // patterns thrown on the floor, turning; spots of colour going round the road
            var tex = Pic("neon_gobo", 256, (x, y) =>
            {
                float u = (x + 0.5f) / 128f - 1f, v = (y + 0.5f) / 128f - 1f, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u) / (Mathf.PI * 2f) + 1f;
                float ray = Mathf.Clamp01(1.4f - 5f * Mathf.Abs(Mathf.Repeat(a * 16f + r * 2.5f, 1f) - 0.5f)), band = Mathf.Repeat(r * 9f, 1f) < 0.62f ? 1f : 0.12f;
                return new Color(1f, 1f, 1f, ray * band * Mathf.Clamp01((r - 0.44f) * 12f) * Mathf.Clamp01((1f - r) * 7f));
            });
            var m = Mats.Unlit(new Color(0.55f, 0.25f, 1f, 0.55f), "neon_gobo", true, true);
            m.SetTexture("_BaseMap", tex);
            if (RockMesh.Put(Root, "floor pattern", SoftPuff.Quad, m, false) is GameObject g)
            {
                _pattern = g.transform;
                _pattern.localPosition = U(NeonTrack.DanceFloor, 0.082);
                _pattern.localRotation = Quaternion.Euler(90f, 0, 0);
                _pattern.localScale = new Vector3(28f, 28f, 1f);
            }
            for (int k = 0; k < 12; k++)
            {
                var c = Neons[k % 5];
                var s = Mats.Unlit(new Color(c.R, c.G, c.B, 0.75f), "neon_club_spot", true, true);
                s.SetTexture("_BaseMap", Soft());
                if (RockMesh.Put(Root, "spot", SoftPuff.Quad, s, false) is not GameObject o)
                    continue;
                o.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                o.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
                _spots.Add((o.transform, 17f + 3.4f * (k % 4), (k % 2 == 0 ? 0.32f : -0.24f), k * 0.9f));
            }
            // the rail, and people two deep at it
            var iron = Lit("club_iron", new Color(0.12f, 0.12f, 0.15f), 0.6f, 0.6f);
            var h = new Heap();
            var crowd = new CrowdMesh();
            Color[] wear = { new Color(0.95f, 0.15f, 0.5f), new Color(0.15f, 0.75f, 0.9f), new Color(0.6f, 0.25f, 0.95f), new Color(0.95f, 0.75f, 0.2f), new Color(0.1f, 0.09f, 0.13f), new Color(0.85f, 0.85f, 0.9f) };
            int n = 0;
            foreach (var (a, b, i) in ClubRail())
            {
                var mid = (a + b) * 0.5f;
                var q = Turned(Vec2.Normalize(b - a));
                float len = Vec2.Distance(a, b);
                h.Box(iron, U(mid, 1.05), new Vector3(0.12f, 0.1f, len + 0.1f), q).Box(iron, U(a, 0.55), new Vector3(0.1f, 1.1f, 0.1f), q).Box(Tube(n / 2), U(mid, 0.6), new Vector3(0.07f, 0.07f, len + 0.1f), q);
                for (int k = 0; k < 4; k++)
                {
                    n++;
                    var p = Vec2.Lerp(a, b, (k % 2 + 0.3f + 0.4f * RockMesh.Hash(n, 1, 7811)) * 0.5f) - i * (0.65f + 0.95f * (k / 2));
                    if (RockMesh.Hash(n, 2, 7811) < 0.12f || !Hall("club").Floor.Grow(-0.9f).HasPoint(p) || RoadDist(p) < W * 0.5 + Clear)
                        continue;
                    crowd.Person(U(p), Face(i), 2000 + n, false, wear[n * 5 % wear.Length]);
                }
            }
            crowd.Commit(Root, "at the rail");
            h.Put(Root, "rail");
        }

        void PulseFrame(double t)
        {
            float now = (float)t;
            if (_pattern != null)
                _pattern.localRotation = Quaternion.Euler(90f, now * 11f, 0);
            foreach (var (o, r, v, ph) in _spots)
            {
                float a = now * v + ph;
                o.localPosition = U(NeonTrack.DanceFloor, 0.084) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r + 1.5f * Mathf.Sin(now * 0.8f + ph));
            }
            if (_cells.Count == 0 || _mpb == null || Camera.main is not Camera cam)
                return;
            var sh = Arcade;
            Vec2 a0 = T.AtLap(sh.S0), a1 = T.AtLap(sh.S1);
            for (int k = 0; k < _sweeps.Count; k++)
                _sweeps[k].localPosition = U(Vec2.Lerp(a0, a1, Mathf.Repeat(now * (Calm.On ? 0.1f : 0.45f) + k / 3f, 1f)));
            if ((Root.InverseTransformPoint(cam.transform.position) - U((a0 + a1) * 0.5f)).sqrMagnitude > 90f * 90f)
                return;
            _kartsNow.Clear();
            foreach (var kv in M.Game.Entities)
                if (kv.Value is SmuckoDome.Game.Entities.VehicleBody v && v.Valid && v.VehicleKind == "kart")
                {
                    var p = Root.InverseTransformPoint(v.transform.position);
                    if (ByArcade(new Vec2(p.x, -p.z), 4.0))
                        _kartsNow.Add(p);
                }
            foreach (var (r, at, c) in _cells)
            {
                float k = Calm.On ? 0.1f + 0.04f * Mathf.Sin(now * 1.1f - at.x * 0.5f) : 0.05f + 0.1f * Mathf.Max(0f, Mathf.Sin(now * 2.2f - at.x * 0.5f));   // (a slow wave when nobody's in)
                // (a kart lights the wall it passes, and it stays lit for two seconds: a trail, not a flash)
                bool by = false;
                foreach (var p in _kartsNow)
                {
                    by |= (p - at).sqrMagnitude < 25f;
                    if (!Calm.On)
                        k = Mathf.Max(k, 1.5f * Mathf.Clamp01(1.25f - (p - at).magnitude / 4.2f));
                }
                if (Calm.On && Calm.Held(r, by))
                    k = 0.5f;
                _mpb.Clear();
                _mpb.SetColor(EmitId, Calm.Glow(r, c * k * _power));
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
