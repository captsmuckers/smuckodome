using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The climb's looks (2026-12-23; the owner's new name for it: FIRE ESCAPE): a brick back wall by night, eight landings of rusty iron
    /// steps, a roof with its door open at the top, and a grown man with a helmet lamp and a rope who hauls himself up from step to step.
    /// The step he's on when the round is lost tears off its front bolts and swings down, and he drops into the rubbish bags in the alley.
    /// Every step is made by its place (row and number), never by the round: nothing on it says it's rotten before the rules do.
    /// Machine-local Unity space (+X to the player, +Z their right).
    /// </summary>
    internal sealed class ClimbLook
    {
        const int Rows = 8, Max = 4;
        const float Tall = 0.235f, BoardL = 0.34f, BoardT = 0.042f;
        const float BoardW = ClimbTable.BoardW;

        readonly Transform _m;
        readonly Transform[,] _board = new Transform[Rows, Max];
        readonly Renderer[,] _look = new Renderer[Rows, Max];
        readonly Material[] _wood = new Material[4];
        readonly Mesh[] _cut = new Mesh[5];
        readonly MiniFigure _man;
        readonly ParticleSystem _rust, _litter;
        readonly Transform _rope;
        readonly Func<int, int, int, Vector3> _at;
        int _boards = -1, _brokenR = -1, _brokenI = -1;
        float _breakT = -1f, _clock, _go = 1f, _goT = 0.28f, _landed = -1f;
        Vector3 _from, _to, _pos;
        enum Way { Hop, Rope, Up, Rise }
        Way _way;
        bool _top, _fell;
        readonly bool[,] _rotten = new bool[Rows, Max];

        /// <summary>From a step's middle to the edge it hangs by.</summary>
        static readonly Vector3 Hinge = new Vector3(-BoardL * 0.5f, 0, 0);
        /// <summary>The landing at the roof.</summary>
        static readonly Vector3 Porch = new Vector3(0.30f, 4.415f, 0.0f);

        /// <summary>at(boards on a row, row, i): where a board is; foot / pile: where he starts and where he lands.</summary>
        public ClimbLook(Transform m, Func<int, int, int, Vector3> at, Vector3 foot, Vector3 pile)
        {
            _m = m;
            _at = at;
            Scene(m, foot, pile);
            _wood[0] = WingMats.Boards(new Color(0.40f, 0.20f, 0.11f), 0.45f, "climb step");
            _wood[1] = WingMats.Boards(new Color(0.66f, 0.38f, 0.16f), 0.50f, "climb step next");
            SmuckoDome.Game.World.Mats.Glow(_wood[1], new Color(0.16f, 0.09f, 0.03f));
            _wood[2] = WingMats.Boards(new Color(0.85f, 0.60f, 0.20f), 0.60f, "climb step held");
            SmuckoDome.Game.World.Mats.Glow(_wood[2], new Color(0.24f, 0.14f, 0.03f));
            _wood[3] = WingMats.Boards(new Color(0.115f, 0.075f, 0.060f), 0.15f, "climb step rotten");
            for (int i = 0; i < _cut.Length; i++)
                _cut[i] = Tread(i);
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < Max; i++)
                {
                    var g = new GameObject("climb board " + r + " " + i);
                    g.transform.SetParent(m, false);
                    g.AddComponent<MeshFilter>().sharedMesh = _cut[(r * 3 + i * 2 + r * i) % _cut.Length];
                    var mr = g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _wood[0];
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    _board[r, i] = g.transform;
                    _look[r, i] = mr;
                }
            _man = new MiniFigure(m, "climb climber", MiniFigure.Kind.Climber, Tall);
            _pos = _to = _from = foot;
            _rust = WingMats.Bits(m, "climb rust", 30, new Color(0.42f, 0.17f, 0.05f), new Color(0.17f, 0.08f, 0.04f), 1.1f, 0.045f, 0.9f, 0.55f, 0.06f);
            _litter = WingMats.Bits(m, "climb litter", 30, new Color(0.42f, 0.39f, 0.32f), new Color(0.20f, 0.13f, 0.07f), 1.25f, 0.055f, 1.7f, 0.14f, 0.10f);
            _litter.transform.localPosition = pile + Vector3.up * 0.06f;
            var rp = new WingPile();
            rp.Rod(WingMats.Paint, Vector3.zero, Vector3.up, 0.006f, 0.006f, new Color(0.72f, 0.56f, 0.24f), 6);
            _rope = rp.Put(m, "climb rope").transform;
            _rope.gameObject.SetActive(false);
        }

        /// <summary>One iron step, its length along X, its top at the origin's height: an angle-iron frame, a grating in it, bolts at the
        /// corners; bent a little by its years. The origin is at the edge by the wall, where it hangs from when the front goes.</summary>
        static Mesh Tread(int cut)
        {
            var r = new System.Random(100 + cut * 17);
            float R(float a) => ((float)r.NextDouble() - 0.5f) * 2f * a;
            var p = new WingPile();
            var m = WingMats.Wood;   // (each step's own material is put on its renderer)
            float hw = BoardW * 0.5f - 0.003f;
            var skew = Quaternion.Euler(0, R(0.8f), 0);
            foreach (float s in new[] { -1f, 1f })
                p.Box(m, new Vector3(BoardL, BoardT, 0.013f), new Vector3(BoardL * 0.5f, -BoardT * 0.5f, s * (hw - 0.0065f)), Color.white, skew, 0.004f, 0.25f);
            foreach (float x in new[] { 0.007f, BoardL - 0.007f })
                p.Box(m, new Vector3(0.014f, BoardT, hw * 2f - 0.02f), new Vector3(x, -BoardT * 0.5f, 0), Color.white, skew, 0.004f, 0.25f);
            for (int i = 0; i < 9; i++)
                p.Box(m, new Vector3(BoardL - 0.02f, 0.016f, 0.0075f), new Vector3(BoardL * 0.5f, -0.010f + R(0.0015f), -hw + 0.032f + i * (hw * 2f - 0.064f) / 8f), Color.white, Quaternion.Euler(R(3f), R(0.5f), 0), 0.002f, 0.25f);
            for (int i = 1; i < 4; i++)
                p.Box(m, new Vector3(0.008f, 0.010f, hw * 2f - 0.02f), new Vector3(BoardL * i / 4f, -0.020f, 0), Color.white, null, 0.002f, 0.25f);
            foreach (float x in new[] { 0.024f, BoardL - 0.024f })
                foreach (float s in new[] { -1f, 1f })
                    p.Ball(m, 0.0085f, new Vector3(x, 0.001f, s * (hw - 0.010f)), Color.white, new Vector3(1f, 0.6f, 1f), 6);
            return p.Mesh("climb step");
        }

        // ------------------------------------------------------------------ the wall, the iron, the alley

        void Scene(Transform m, Vector3 foot, Vector3 pile)
        {
            var p = new WingPile();
            var paint = WingMats.Paint;
            var lum = WingMats.Lum;
            float y0 = foot.y, roof = Porch.y;
            const float bx = -0.315f, w = 1.03f, top = 5.52f, wall = -0.02f;
            var r = new System.Random(4);
            float R() => (float)r.NextDouble();
            // the night over the roof: a glow of the town low down, stars, the moon
            var low = new Color(0.115f, 0.075f, 0.090f);
            var high = new Color(0.010f, 0.012f, 0.032f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f, b = (i + 1f) / 6f;
                p.Quad(lum, new Vector3(bx, Mathf.Lerp(roof - 0.1f, top, a), -w), new Vector3(bx, Mathf.Lerp(roof - 0.1f, top, a), w), new Vector3(bx, Mathf.Lerp(roof - 0.1f, top, b), w), new Vector3(bx, Mathf.Lerp(roof - 0.1f, top, b), -w), Vector3.right,
                    Color.Lerp(low, high, Mathf.Sqrt(a)), Color.Lerp(low, high, Mathf.Sqrt(b)));
            }
            for (int i = 0; i < 50; i++)
            {
                float y = Mathf.Lerp(roof + 0.35f, top - 0.05f, R()), z = (R() * 2f - 1f) * (w - 0.04f), s = 0.0025f + 0.004f * R() * R(), g = 0.35f + 0.6f * R();
                p.Quad(lum, new Vector3(bx + 0.004f, y - s, z), new Vector3(bx + 0.004f, y, z + s), new Vector3(bx + 0.004f, y + s, z), new Vector3(bx + 0.004f, y, z - s), Vector3.right, new Color(g, g, g * 1.1f));
            }
            var moon = new Vector3(bx + 0.008f, 5.02f, 0.66f);
            p.Pool(WingMats.Glow, moon, new Vector3(0, 0, 0.36f), new Vector3(0, 0.36f, 0), new Color(0.35f, 0.42f, 0.5f, 0.35f), 24);
            p.Lathe(lum, new[] { new V2(0.105f, 0), new V2(0, 0.001f) }, moon + Vector3.right * 0.004f, new Color(0.85f, 0.83f, 0.68f), Quaternion.Euler(0, 0, -90f), 28);
            foreach (var (dy, dz, s) in new[] { (0.03f, 0.03f, 0.024f), (-0.04f, -0.02f, 0.018f), (0.01f, -0.05f, 0.013f) })
                p.Lathe(lum, new[] { new V2(s, 0), new V2(0, 0.0005f) }, moon + new Vector3(0.006f, dy, dz), new Color(0.68f, 0.67f, 0.56f), Quaternion.Euler(0, 0, -90f), 14);

            // the brick wall, laid brick by brick in its picture, a stone base and bands
            var brick = WingMats.Brick;
            float bh = roof - y0 + 0.02f;
            const float Tile = 0.5f;
            int v0 = p.Vert(new Vector3(wall, y0 - 0.02f, -w), Vector3.right, Color.white, new Vector2(0, 0)), v1 = p.Vert(new Vector3(wall, y0 - 0.02f, w), Vector3.right, Color.white, new Vector2(2f * w / Tile, 0)),
                v2 = p.Vert(new Vector3(wall, roof, w), Vector3.right, Color.white, new Vector2(2f * w / Tile, bh / Tile)), v3 = p.Vert(new Vector3(wall, roof, -w), Vector3.right, Color.white, new Vector2(0, bh / Tile));
            p.Tri(brick, v0, v3, v2);
            p.Tri(brick, v0, v2, v1);
            var stone = new Color(0.20f, 0.185f, 0.17f);
            p.Box(paint, new Vector3(0.05f, 0.12f, 2f * w), new Vector3(wall + 0.012f, y0 + 0.04f, 0), stone * 0.8f, null, 0.008f);
            // windows, two to a storey behind the iron, one on the left higher up; most are dark, a few are lived in
            int n = 0;
            for (int f = 0; f < 4; f++)
                foreach (float z in new[] { -0.30f, 0.30f, -0.80f })
                {
                    n++;
                    if (z < -0.5f && f < 2)
                        continue;   // (the machine's screen hangs there)
                    Window(p, new Vector3(wall, y0 + 0.36f + f * 0.66f + (z < -0.5f ? 0.05f : 0f), z), n, r);
                }
            // a drainpipe, and wires
            p.Rod(paint, new Vector3(wall + 0.035f, y0, 0.60f), new Vector3(wall + 0.035f, roof - 0.03f, 0.60f), 0.018f, 0.018f, new Color(0.13f, 0.14f, 0.13f), 10);
            for (int i = 0; i < 6; i++)
                p.Rod(paint, new Vector3(wall + 0.035f, y0 + 0.3f + i * 0.5f, 0.60f), new Vector3(wall + 0.035f, y0 + 0.33f + i * 0.5f, 0.60f), 0.023f, 0.023f, new Color(0.10f, 0.11f, 0.10f), 10);

            // the iron: uprights against the wall, a shelf of angle iron under every row, stairs zigzagging behind, all rust and old paint
            int f0 = p.Count;
            var iron = new Color(0.27f, 0.125f, 0.065f);
            float yTop = _at(4, Rows - 1, 0).y + 0.10f;
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(paint, new Vector3(0.026f, roof - y0 + 0.10f, 0.026f), new Vector3(0.10f, (roof + y0 + 0.10f) * 0.5f, s * 0.585f), iron, null, 0.004f);
                p.Box(paint, new Vector3(0.020f, yTop - y0, 0.020f), new Vector3(0.475f, (yTop + y0) * 0.5f, s * 0.605f), iron, null, 0.003f);
            }
            for (int k = 0; k < Rows; k++)
            {
                float y = _at(4, k, 0).y - BoardT - 0.012f;
                foreach (float x in new[] { 0.145f, 0.445f })
                    p.Box(paint, new Vector3(0.018f, 0.018f, 1.22f), new Vector3(x, y, 0), iron, null, 0.003f);
                foreach (float s in new[] { -1f, 1f })
                {
                    p.Box(paint, new Vector3(0.36f, 0.018f, 0.018f), new Vector3(0.285f, y, s * 0.60f), iron, null, 0.003f);
                    // the bracket down to the wall, a rail at the side
                    p.Rod(paint, new Vector3(0.43f, y - 0.005f, s * 0.60f), new Vector3(wall, y - 0.17f, s * 0.60f), 0.007f, 0.007f, iron, 6);
                    p.Rod(paint, new Vector3(0.10f, y + 0.185f, s * 0.60f), new Vector3(0.475f, y + 0.185f, s * 0.605f), 0.007f, 0.007f, iron, 6);
                }
                // the stair behind, to the next landing: two strings and its treads
                if (k == Rows - 1)
                    continue;
                float dir = k % 2 == 0 ? 1f : -1f, rise = ClimbTable.RowDy;
                Vector3 a = new Vector3(0.06f, y + 0.02f, -dir * 0.30f), b = new Vector3(0.06f, y + rise, dir * 0.30f);
                foreach (float x in new[] { 0.025f, 0.095f })
                    p.Rod(paint, new Vector3(x, a.y, a.z), new Vector3(x, b.y, b.z), 0.0075f, 0.0075f, iron * 0.8f, 6);
                for (int q = 1; q < 7; q++)
                {
                    var c = Vector3.Lerp(a, b, q / 7f);
                    p.Box(paint, new Vector3(0.075f, 0.006f, 0.046f), c, iron * 0.7f, null, 0.002f);
                }
            }
            p.Tint(f0, (v, nn, c) =>
            {
                float g = Mathf.PerlinNoise(v.y * 9f + v.x * 5f + 3f, v.z * 9f + 7f), h = Mathf.PerlinNoise(v.y * 31f, v.z * 27f + v.x * 13f);
                var o = Color.Lerp(c * 0.55f, c * 1.5f, g);
                o = Color.Lerp(o, new Color(0.055f, 0.085f, 0.070f), Mathf.Clamp01((h - 0.52f) * 5f) * 0.75f);   // (the green it was painted once)
                o.a = 1f;
                return o;
            });

            // the alley: wet paving, a bin, and the heap of bags and boxes he lands in
            p.Box(paint, new Vector3(0.62f, 0.10f, 2f * w), new Vector3(0.0f, y0 - 0.055f, 0), new Color(0.060f, 0.060f, 0.066f), null, 0.012f);
            p.Pool(WingMats.Glow, new Vector3(0.20f, y0 - 0.003f, -0.12f), new Vector3(0, 0, 0.40f), new Vector3(0.13f, 0, 0), new Color(1f, 0.60f, 0.25f, 0.30f));
            foreach (var (dx, dy, dz, s, sh) in new[] { (0.02f, 0.03f, 0.0f, 0.105f, 0), (-0.03f, 0.03f, 0.16f, 0.095f, 1), (0.03f, 0.02f, -0.15f, 0.090f, 2), (0.10f, 0.0f, 0.09f, 0.075f, 1), (0.11f, 0.0f, -0.07f, 0.070f, 0), (-0.10f, 0.07f, 0.05f, 0.080f, 2) })
                Bag(p, new Vector3(pile.x + dx, y0 + dy, pile.z + dz), s, sh);
            foreach (var (dx, dz, yaw, s) in new[] { (0.10f, 0.25f, 24f, 0.11f), (-0.02f, -0.27f, -14f, 0.13f) })
            {
                p.Box(paint, new Vector3(s, s * 0.7f, s * 1.1f), new Vector3(pile.x + dx, y0 + s * 0.35f - 0.004f, pile.z + dz), new Color(0.33f, 0.215f, 0.115f), Quaternion.Euler(0, yaw, 0), 0.004f);
                p.Box(paint, new Vector3(s * 1.01f, s * 0.705f, s * 0.16f), new Vector3(pile.x + dx, y0 + s * 0.35f - 0.004f, pile.z + dz), new Color(0.44f, 0.31f, 0.17f), Quaternion.Euler(0, yaw, 0), 0.002f);
            }
            var can = new Vector3(0.12f, y0 - 0.004f, -0.72f);
            p.Lathe(paint, new[] { new V2(0.070f, 0), new V2(0.078f, 0.02f), new V2(0.074f, 0.03f), new V2(0.080f, 0.09f), new V2(0.076f, 0.10f), new V2(0.084f, 0.19f), new V2(0.090f, 0.195f), new V2(0.088f, 0.21f), new V2(0.05f, 0.235f), new V2(0, 0.24f) }, can, new Color(0.21f, 0.225f, 0.23f), Quaternion.Euler(0, 0, 0), 20);
            // the lamp over the alley door
            var lamp = new Vector3(wall + 0.10f, y0 + 0.30f, -0.04f);
            p.Tube(paint, new[] { new Vector3(wall, lamp.y + 0.02f, lamp.z), new Vector3(wall + 0.05f, lamp.y + 0.045f, lamp.z), lamp + Vector3.up * 0.03f }, 0.006f, new Color(0.08f, 0.08f, 0.08f), 6);
            p.Lathe(paint, new[] { new V2(0.046f, 0), new V2(0.022f, 0.022f), new V2(0.010f, 0.034f), new V2(0, 0.036f) }, lamp, new Color(0.06f, 0.11f, 0.09f), null, 16);
            p.Ball(lum, 0.019f, lamp, new Color(2.4f, 1.5f, 0.65f), new Vector3(1f, 0.8f, 1f), 10);
            Roof(p, r);
            p.Put(m, "climb wall");
            WingMats.Lamp(m, new Vector3(0.30f, y0 + 0.30f, 0.0f), new Color(1f, 0.68f, 0.36f), 0.65f, 1.0f);
            WingMats.Lamp(m, new Vector3(0.52f, 2.60f, 0.35f), new Color(0.72f, 0.84f, 1.0f), 0.65f, 1.15f);
            WingMats.Lamp(m, new Vector3(0.50f, 3.70f, -0.25f), new Color(1f, 0.80f, 0.55f), 0.65f, 1.15f);
        }

        /// <summary>A full rubbish bag: a slumped ball with folds up to its knot.</summary>
        static void Bag(WingPile p, Vector3 at, float s, int seed)
        {
            int f = p.Count;
            var col = seed == 1 ? new Color(0.035f, 0.045f, 0.060f) : new Color(0.028f, 0.028f, 0.030f);
            p.Lathe(WingMats.Plastic, new[] { new V2(0, 0), new V2(0.8f, 0), new V2(1.0f, 0.22f), new V2(0.98f, 0.5f), new V2(0.72f, 0.82f), new V2(0.35f, 1.02f), new V2(0.10f, 1.13f), new V2(0.07f, 1.19f), new V2(0.20f, 1.34f), new V2(0.05f, 1.30f) }, Vector3.zero, col, null, 26);
            p.Bend(f, v =>
            {
                float a = Mathf.Atan2(v.z, v.x), k = 1f + 0.055f * Mathf.Sin(a * 7f + seed * 2f + v.y * 3f) + 0.035f * Mathf.Sin(a * 13f + v.y * 7f);
                return at + new Vector3(v.x * k, v.y * 0.85f, v.z * k) * s;
            });
        }

        static void Window(WingPile p, Vector3 at, int n, System.Random r)
        {
            var paint = WingMats.Paint;
            const float hw = 0.105f, hh = 0.165f;
            var frame = new Color(0.17f, 0.155f, 0.13f);
            float x = at.x + 0.003f;
            // (lit: a warm room or a television's blue; the light is fixed, it says nothing about the round)
            int kind = n % 4 == 1 ? 1 : n % 5 == 2 ? 2 : 0;
            Color lo = kind == 1 ? new Color(1.05f, 0.58f, 0.22f) : kind == 2 ? new Color(0.20f, 0.36f, 0.58f) : new Color(0.018f, 0.024f, 0.036f), hi = kind == 0 ? new Color(0.045f, 0.055f, 0.075f) : lo * 0.6f;
            lo.a = hi.a = 1f;
            p.Quad(WingMats.Lum, new Vector3(x, at.y - hh, at.z - hw), new Vector3(x, at.y - hh, at.z + hw), new Vector3(x, at.y + hh, at.z + hw), new Vector3(x, at.y + hh, at.z - hw), Vector3.right, lo, hi);
            if (kind != 0)
                for (int i = 0; i < 5; i++)   // (a blind, half down)
                    p.Box(paint, new Vector3(0.004f, 0.010f, hw * 1.9f), new Vector3(x + 0.004f, at.y + hh - 0.018f - i * 0.022f, at.z), new Color(0.30f, 0.25f, 0.18f), null, 0.001f);
            foreach (float s in new[] { -1f, 1f })
                p.Box(paint, new Vector3(0.022f, hh * 2f + 0.03f, 0.018f), new Vector3(x + 0.006f, at.y, at.z + s * hw), frame, null, 0.003f);
            foreach (float y in new[] { -1f, 0f, 1f })
                p.Box(paint, new Vector3(0.020f, y == 0 ? 0.013f : 0.020f, hw * 2f), new Vector3(x + 0.006f, at.y + y * hh, at.z), frame, null, 0.003f);
            p.Box(paint, new Vector3(0.010f, hh * 2f, 0.008f), new Vector3(x + 0.004f, at.y, at.z), frame, null, 0.002f);
            p.Box(paint, new Vector3(0.050f, 0.026f, hw * 2f + 0.06f), new Vector3(x + 0.016f, at.y - hh - 0.018f, at.z), new Color(0.24f, 0.22f, 0.20f), null, 0.005f);
            p.Box(paint, new Vector3(0.030f, 0.045f, hw * 2f + 0.05f), new Vector3(x + 0.006f, at.y + hh + 0.028f, at.z), new Color(0.22f, 0.20f, 0.18f), null, 0.005f);
        }

        /// <summary>The roof: a coping stone, the last landing, a stair-house with its door open and light inside, a water tank on legs.</summary>
        static void Roof(WingPile p, System.Random r)
        {
            var paint = WingMats.Paint;
            float y = Porch.y;
            p.Box(paint, new Vector3(0.36f, 0.05f, 2.06f), new Vector3(-0.14f, y + 0.01f, 0), new Color(0.24f, 0.22f, 0.20f), null, 0.010f);
            var iron = new Color(0.27f, 0.125f, 0.065f);
            for (int i = 0; i < 16; i++)
                p.Box(paint, new Vector3(0.40f, 0.010f, 0.034f), new Vector3(0.27f, y - 0.008f, -0.36f + i * 0.048f), iron * (0.8f + 0.4f * (float)r.NextDouble()), null, 0.002f);
            foreach (float s in new[] { -1f, 1f })
                p.Rod(paint, new Vector3(0.45f, y - 0.02f, s * 0.40f), new Vector3(0.0f, y - 0.24f, s * 0.40f), 0.009f, 0.009f, iron, 6);
            // the stair-house
            var wall = new Color(0.155f, 0.075f, 0.055f);
            p.Box(paint, new Vector3(0.20f, 0.50f, 0.62f), new Vector3(-0.17f, y + 0.27f, -0.08f), wall, null, 0.008f);
            p.Box(paint, new Vector3(0.26f, 0.035f, 0.70f), new Vector3(-0.15f, y + 0.53f, -0.08f), new Color(0.20f, 0.18f, 0.16f), Quaternion.Euler(0, 0, -5f), 0.006f);
            p.Quad(WingMats.Lum, new Vector3(-0.067f, y + 0.035f, -0.17f), new Vector3(-0.067f, y + 0.035f, 0.01f), new Vector3(-0.067f, y + 0.40f, 0.01f), new Vector3(-0.067f, y + 0.40f, -0.17f), Vector3.right, new Color(1.25f, 0.72f, 0.27f), new Color(0.75f, 0.38f, 0.13f));
            foreach (float z in new[] { -0.18f, 0.02f })
                p.Box(paint, new Vector3(0.02f, 0.39f, 0.022f), new Vector3(-0.062f, y + 0.225f, z), new Color(0.12f, 0.12f, 0.12f), null, 0.003f);
            p.Box(paint, new Vector3(0.02f, 0.022f, 0.22f), new Vector3(-0.062f, y + 0.41f, -0.08f), new Color(0.12f, 0.12f, 0.12f), null, 0.003f);
            p.Box(paint, new Vector3(0.17f, 0.36f, 0.014f), new Vector3(0.015f, y + 0.22f, 0.045f), new Color(0.10f, 0.17f, 0.15f), Quaternion.Euler(0, 18f, 0), 0.004f);
            p.Pool(WingMats.Glow, new Vector3(0.20f, y + 0.001f, -0.08f), new Vector3(0, 0, 0.22f), new Vector3(0.18f, 0, 0), new Color(1f, 0.58f, 0.22f, 0.42f));
            // the tank
            var t = new Vector3(-0.18f, y + 0.04f, -0.72f);
            foreach (float a in new[] { 0.6f, 2.1f, 3.8f, 5.4f })
                p.Rod(paint, t + new Vector3(Mathf.Cos(a) * 0.10f, 0, Mathf.Sin(a) * 0.15f), t + new Vector3(Mathf.Cos(a) * 0.075f, 0.30f, Mathf.Sin(a) * 0.12f), 0.010f, 0.010f, new Color(0.10f, 0.08f, 0.07f), 6);
            p.Lathe(paint, new[] { new V2(0.0f, 0.29f), new V2(0.165f, 0.29f), new V2(0.165f, 0.29f), new V2(0.155f, 0.62f), new V2(0.175f, 0.62f), new V2(0.02f, 0.76f), new V2(0, 0.76f) }, t, new Color(0.17f, 0.095f, 0.055f), null, 20, null, 1f);
            foreach (float h in new[] { 0.34f, 0.45f, 0.56f })
                p.Lathe(paint, new[] { new V2(0.160f, -0.006f), new V2(0.169f, 0), new V2(0.160f, 0.006f) }, t + Vector3.up * h, new Color(0.06f, 0.055f, 0.05f), null, 20);
        }

        // ------------------------------------------------------------------ a frame

        /// <summary>He's at the top: over the last board and onto the porch (the table was only ever told of seven boards).</summary>
        public void Top() => _top = true;

        /// <summary>The board he just trod on breaks: row and number.</summary>
        public void Break(int row, int i)
        {
            _brokenR = row;
            _brokenI = i;
            _breakT = 0f;
            _rust.transform.localPosition = _at(_boards < 1 ? 4 : _boards, row, i) + new Vector3(0, -0.02f, 0);
            _rust.Clear();
            _rust.Play();
        }

        /// <summary>One drawn frame. boards: how many a row has; kid: where the table has him; fallT, fallFrom: his fall (-1: none);
        /// col(row, i): 0 plain, 1 the row to choose on, 2 the board he took, 3 rotten; live: a round is on.</summary>
        public void Tick(double dt, int boards, Vector3 kid, double fallT, Vector3 fallFrom, Vector3 foot, Vector3 pile, Func<int, int, int> col, bool live)
        {
            float d = Mathf.Min((float)dt, 0.1f);
            _clock += d;
            bool falling = fallT >= 0.0;
            if (live && !falling && _brokenR >= 0)
                Mend();
            if (live)
                _top = false;
            if (boards != _boards)
            {
                _boards = boards;
                for (int r = 0; r < Rows; r++)
                    for (int i = 0; i < Max; i++)
                    {
                        _board[r, i].gameObject.SetActive(i < boards);
                        if (i < boards)
                            _board[r, i].localPosition = _at(boards, r, i) + Hinge;
                    }
            }
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < boards; i++)
                {
                    int c = col(r, i);
                    // (what was shown rotten stays so until the next round: the table forgets it with the bet)
                    if (c == 3)
                        _rotten[r, i] = true;
                    else if (_rotten[r, i])
                        c = 3;
                    if (_look[r, i].sharedMaterial != _wood[c])
                        _look[r, i].sharedMaterial = _wood[c];
                }
            Broken(d);
            Man(d, kid, falling ? (float)fallT : -1f, fallFrom, foot, pile, live);
        }

        void Mend()
        {
            _brokenR = -1;
            _breakT = -1f;
            Array.Clear(_rotten, 0, _rotten.Length);
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < Max; i++)
                    _board[r, i].localRotation = Quaternion.identity;
        }

        void Broken(float d)
        {
            if (_brokenR < 0 || _boards < 1)
                return;
            _breakT += d;
            // the front bolts go, one corner a breath before the other, and it swings down against the wall side, once past and back
            float t = _breakT, a = 78f * (1f - Mathf.Exp(-6.5f * t) * Mathf.Cos(t * 10f)), skew = 9f * (1f - Mathf.Exp(-14f * t));
            _board[_brokenR, _brokenI].localRotation = Quaternion.Euler(skew, 0, 0) * Quaternion.Euler(0, 0, -a);
        }

        void Man(float d, Vector3 kid, float fall, Vector3 fallFrom, Vector3 foot, Vector3 pile, bool live)
        {
            const float Back = -90f;   // (facing the wall; +90 = the player)
            var land = pile + new Vector3(0.02f, 0.075f, 0.10f);
            if (fall >= 0f)
            {
                if (!_fell)
                {
                    _fell = true;
                    _from = _pos;
                }
                // up onto the step as it goes, then down past it
                float up = Mathf.Clamp01(fall / 0.13f), k = Mathf.Clamp01((fall - 0.13f) / 0.57f);
                var p = Vector3.Lerp(_from, fallFrom, Mathf.SmoothStep(0, 1, up));
                if (k > 0f)
                {
                    p.x = Mathf.Lerp(fallFrom.x, land.x, k) + 0.27f * Mathf.Sin(k * Mathf.PI);
                    p.z = Mathf.Lerp(fallFrom.z, land.z, Mathf.SmoothStep(0, 1, k));
                    p.y = Mathf.Lerp(fallFrom.y, land.y, k * k);
                }
                _pos = p;
                var lie = Quaternion.AngleAxis(-78f, Vector3.right);
                var rot = Quaternion.Slerp(Quaternion.Euler(0, Back, 0), lie, Mathf.SmoothStep(0, 1, k));
                Show(_pos, rot, MiniFigure.Pose.Mix(MiniFigure.Pull, MiniFigure.Falling, Mathf.Clamp01(k * 4f)));
                _landed = 0f;
                _go = 1f;
                _to = land;
                return;
            }
            if (_fell)
            {
                // in the bags, until the table stands him at the foot again
                if (_landed == 0f)
                {
                    _litter.Clear();
                    _litter.Play();
                }
                _landed += d;
                if (!live && (kid - foot).sqrMagnitude > 1e-4f || _landed < 0.9f)
                {
                    float sink = Mathf.Exp(-_landed * 7f);
                    _pos = land + Vector3.up * (0.03f * sink * Mathf.Cos(_landed * 9f));
                    Show(_pos, Quaternion.AngleAxis(-78f, Vector3.right), MiniFigure.Pose.Mix(MiniFigure.Flat, MiniFigure.Falling, sink));
                    return;
                }
                _fell = false;
                Go(land, foot, Way.Rise, 0.8f);
            }
            if (_top)
                kid = Porch;
            if ((kid - _to).sqrMagnitude > 1e-5f)
            {
                bool down = kid.y < _to.y - 0.4f;
                Go(_pos, kid, down ? Way.Rope : _top ? Way.Up : Way.Hop, down ? Mathf.Clamp((_to.y - kid.y) * 0.42f, 0.5f, 1.1f) : _top ? 0.6f : 0.28f);
            }
            bool rope = false;
            if (_go < 1f)
            {
                _go = Mathf.Min(1f, _go + d / _goT);
                float g = _go;
                switch (_way)
                {
                    case Way.Rope:
                    {
                        float e = Mathf.SmoothStep(0, 1, g);
                        var a = _from;
                        a.x = Mathf.Lerp(_from.x, 0.46f, Mathf.Clamp01(g * 5f));
                        _pos = new Vector3(Mathf.Lerp(a.x, _to.x, Mathf.Clamp01((g - 0.85f) / 0.15f)), Mathf.Lerp(_from.y, _to.y, e), Mathf.Lerp(_from.z, _to.z, e));
                        rope = g < 0.96f;
                        if (rope)
                        {
                            _rope.localPosition = new Vector3(_pos.x - 0.05f, _to.y, _pos.z);
                            _rope.localScale = new Vector3(1f, Mathf.Max(0.05f, _from.y + 0.25f - _to.y), 1f);
                        }
                        Show(_pos, Quaternion.Euler(0, Back, 0), MiniFigure.Rope);
                        break;
                    }
                    case Way.Rise:
                        _pos = Vector3.Lerp(_from, _to, Mathf.SmoothStep(0, 1, Mathf.Clamp01((g - 0.35f) / 0.65f)));
                        Show(_pos, Quaternion.Slerp(Quaternion.AngleAxis(-78f, Vector3.right), Quaternion.Euler(0, 180f, 0), Mathf.SmoothStep(0, 1, Mathf.Clamp01(g / 0.4f))),
                            MiniFigure.Pose.Mix(MiniFigure.Flat, g > 0.4f ? MiniFigure.Walk((g - 0.4f) * 3.4f) : MiniFigure.Stand(_clock), Mathf.Clamp01(g * 2.5f)));
                        break;
                    default:
                    {
                        // arms up, hauls himself over the edge, stands
                        float e = Mathf.SmoothStep(0, 1, g);
                        _pos = Vector3.Lerp(_from, _to, e);
                        _pos.x += 0.085f * Mathf.Sin(g * Mathf.PI);
                        _pos.y += 0.05f * Mathf.Sin(g * Mathf.PI);
                        var q = g < 0.45f ? MiniFigure.Pose.Mix(MiniFigure.Stand(_clock), MiniFigure.Reach, Mathf.SmoothStep(0, 1, g / 0.3f))
                            : g < 0.8f ? MiniFigure.Pose.Mix(MiniFigure.Reach, MiniFigure.Pull, Mathf.SmoothStep(0, 1, (g - 0.45f) / 0.25f)) : MiniFigure.Pose.Mix(MiniFigure.Pull, MiniFigure.Stand(_clock), (g - 0.8f) / 0.2f);
                        Show(_pos, Quaternion.Euler(0, Back, 0), q);
                        break;
                    }
                }
                _landed = 0f;
            }
            else
            {
                _pos = _to;
                _landed += d;
                // turns round to you between boards
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((_landed - 0.25f) / 0.5f));
                float yaw = Mathf.Lerp(Back, 62f + Mathf.Sin(_clock * 0.5f) * 8f, k);
                var q = _top ? MiniFigure.Pose.Mix(MiniFigure.Stand(_clock), MiniFigure.Cheer, k) : MiniFigure.Stand(_clock);
                Show(_pos, Quaternion.Euler(0, yaw, 0), q);
            }
            if (_rope.gameObject.activeSelf != rope)
                _rope.gameObject.SetActive(rope);
        }

        void Go(Vector3 from, Vector3 to, Way way, float t)
        {
            _from = from;
            _to = to;
            _way = way;
            _goT = t;
            _go = 0f;
        }

        void Show(Vector3 at, Quaternion rot, in MiniFigure.Pose q)
        {
            _man.T.localPosition = at;
            _man.T.localRotation = rot;
            _man.Set(q);
        }
    }
}
