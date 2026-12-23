using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using World = SmuckoDome.Game.World.Build;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// How the yard's boards and corners look (2026-12-23), over the shapes that collide: the signpost's painted arrows, the Hall of
    /// Fame's chalk board, the dressing-room mirrors, the steel doors down to SMUCKO'S. Drawing only. Vec3s are yard metres (Godot axes).
    /// </summary>
    public static class YardBoards
    {
        static readonly Rgba Iron = new Rgba(0.1f, 0.1f, 0.115f), Timber = new Rgba(0.2f, 0.12f, 0.075f), Brass = new Rgba(0.62f, 0.43f, 0.17f);
        static readonly Color Bulb = new Color(2.7f, 1.8f, 0.85f, 1f);

        static GameObject Box(Transform t, Vec3 size, Vec3 at, Rgba c, Vec3 rot = default) => World.Box(t, size, at, c, rot, false);

        static void Metal(GameObject g, float metal, float smooth)
        {
            if (g.GetComponent<Renderer>() is not Renderer r)
                return;
            var m = r.material;
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
        }

        static Material? _wood;

        /// <summary>Our own boards (Signs/yd_wood: tools/signs/make_yard_signs.py), stained c.</summary>
        static Material Wood(Color c)
        {
            if (_wood == null)
            {
                _wood = Mats.Lit(Color.white, "yard_wood");
                _wood.SetTexture("_BaseMap", Resources.Load<Texture2D>("Signs/yd_wood"));
                _wood.SetFloat("_Smoothness", 0.28f);
            }
            var m = new Material(_wood);
            m.SetColor("_BaseColor", c);
            return m;
        }

        // ------------------------------------------------------------------ the signpost

        static readonly Dictionary<string, Material> _planks = new Dictionary<string, Material>();

        /// <summary>The arrow's outline in its picture (512 x 176, from the top left): tools/signs/make_yard_signs.py.</summary>
        static readonly Vector2[] Outline = { new Vector2(14, 20), new Vector2(404, 12), new Vector2(500, 88), new Vector2(404, 166), new Vector2(10, 158), new Vector2(26, 120), new Vector2(8, 84) };

        /// <summary>An arrow plank w metres wide, its middle at `at`, pointing right (as seen from the south) or left, turned yawDeg.</summary>
        static void Arrow(Transform t, string pic, Vec3 at, float w, bool left, float yawDeg, float tilt)
        {
            if (!_planks.TryGetValue(pic, out var m) || m == null)
            {
                m = Mats.Lit(Color.white, "yard_" + pic);
                m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Signs/" + pic));
                m.SetFloat("_Smoothness", 0.15f);
                _planks[pic] = m;
            }
            var o = new Vector2[Outline.Length];
            var uv = new Vector2[Outline.Length];
            for (int i = 0; i < o.Length; i++)
            {
                var p = Outline[i];
                o[i] = new Vector2((p.x - 256f) * (left ? -1f : 1f), 88f - p.y) * (w / 512f);
                uv[i] = new Vector2(p.x / 512f, 1f - p.y / 176f);
            }
            var b = new YardMesh();
            b.Board(o, uv, 0.045f);
            var g = b.Done(t, "arrow_" + pic, m, true).transform;
            g.localPosition = at.ToUnity();
            g.localRotation = Quaternion.Euler(0, -yawDeg, tilt);
        }

        /// <summary>The post at the spawn: four painted arrows for the four corners of the lot, a lamp over them.</summary>
        public static void Signpost(Transform t, Vec3 foot)
        {
            Box(t, new Vec3(0.5f, 0.16f, 0.5f), foot + new Vec3(0, 0.08f, -0.06f), new Rgba(0.3f, 0.29f, 0.28f));
            Metal(World.Cyl(t, 0.055, 3.0, foot + new Vec3(0, 1.5f, -0.06f), Iron, default, false), 0.6f, 0.45f);
            Arrow(t, "yd_rack", foot + new Vec3(0.34f, 2.5f, 0.03f), 1.5f, false, -14f, 2f);
            Arrow(t, "yd_hoop", foot + new Vec3(0.3f, 1.98f, 0.03f), 1.5f, false, 8f, -2.5f);
            Arrow(t, "yd_kart", foot + new Vec3(-0.34f, 1.46f, 0.03f), 1.5f, true, 12f, 2f);
            Arrow(t, "yd_cans", foot + new Vec3(-0.3f, 0.94f, 0.03f), 1.5f, true, -8f, -1.5f);
            Lamp(t, foot + new Vec3(0, 3.0f, -0.06f), 0.62f);
        }

        /// <summary>A swan-neck lamp from `at`, reaching out over the front by reach.</summary>
        static void Lamp(Transform t, Vec3 at, float reach)
        {
            var b = new YardMesh();
            Vector3 P(float y, float z) => (at + new Vec3(0, y, z)).ToUnity();
            var pts = new[] { P(0, 0), P(0.22f, 0.04f), P(0.36f, reach * 0.35f), P(0.36f, reach * 0.75f), P(0.24f, reach) };
            for (int i = 0; i + 1 < pts.Length; i++)
                b.Bar(pts[i], pts[i + 1], 0.02f);
            b.Done(t, "lamp arm", Mats.Lit(new Color(0.08f, 0.08f, 0.09f), "yard_iron"));
            Box(t, new Vec3(0.26f, 0.09f, 0.26f), at + new Vec3(0, 0.22f, reach), Iron);
            Lights.Glow(t, new Vec3(0.19f, 0.03f, 0.19f), at + new Vec3(0, 0.165f, reach), new Rgba(1f, 0.72f, 0.38f), 0.0, 2.6);
        }

        // ------------------------------------------------------------------ the Hall of Fame

        static readonly Vector2[] Cup = { new Vector2(0.13f, 0f), new Vector2(0.13f, 0.03f), new Vector2(0.045f, 0.07f), new Vector2(0.03f, 0.15f), new Vector2(0.05f, 0.18f), new Vector2(0.14f, 0.24f), new Vector2(0.17f, 0.34f), new Vector2(0.18f, 0.46f),
            new Vector2(0.165f, 0.455f), new Vector2(0.15f, 0.34f), new Vector2(0.1f, 0.25f), new Vector2(0f, 0.23f) };

        /// <summary>A party cup on the ledge, its foot at `at`, scale s.</summary>
        static void Trophy(YardMesh cups, YardMesh feet, Vec3 at, float s, float tilt, int seed, float dents)
        {
            var p = System.Array.ConvertAll(Cup, q => q * s);
            var foot = (at + new Vec3(0, 0.09f * s, 0)).ToUnity();
            var lean = Quaternion.Euler(0, seed * 50f, tilt);
            cups.Turn(foot, p, lean, dents, seed);
            foreach (float side in new[] { -1f, 1f })   // the ears (one is off on the worst of them)
            {
                if (dents > 0.5f && side > 0f)
                    continue;
                Vector3 E(float x, float y) => foot + lean * new Vector3(side * x * s, y * s, 0);
                var pts = new[] { E(0.17f, 0.43f), E(0.25f, 0.42f), E(0.27f, 0.33f), E(0.2f, 0.26f), E(0.13f, 0.25f) };
                for (int i = 0; i + 1 < pts.Length; i++)
                    cups.Bar(pts[i], pts[i + 1], 0.014f * s);
            }
            feet.Pane((at + new Vec3(0, 0.045f * s, 0)).ToUnity(), new Vector3(0.15f, 0.045f, 0.15f) * s);
        }

        /// <summary>The party's words lie in the middle of the board: this much room (m, wide and high).</summary>
        public static readonly System.Numerics.Vector2 HallText = new System.Numerics.Vector2(4.1f, 3.5f);

        /// <summary>The Hall of Fame over its slab (6.5 x 6 x 0.3 m, middle `at`): a bar's board in a timber frame. In the middle the slate with
        /// the party's standings (written by the game; chalk scrawls round them), down both sides brass hooks with their name plates and what
        /// hangs on them, below a ledge with dented cups and empties, lamps and a neon crown on top.</summary>
        public static void HallOfFame(Transform t, GameObject slab, Vec3 at)
        {
            Mats.SetColor(slab.GetComponent<Renderer>(), new Color(0.12f, 0.075f, 0.05f));
            float f = at.Z + 0.15f;   // (the slab's face)
            var frame = new YardMesh();
            var panels = new YardMesh();
            void Beam(Vec3 size, Vec3 p, float light = 1f) => (light < 1f ? panels : frame).Plank(p.ToUnity(), new Vector3(size.X, size.Y, size.Z), 1.1f);
            // panelling behind it all, the outer frame, the slate's own frame
            for (int i = 0; i < 13; i++)
                Beam(new Vec3(0.485f, 5.7f, 0.04f), new Vec3(at.X - 3f + i * 0.5f, at.Y, f + 0.02f), i % 3 == 1 ? 0.62f : 0.74f);
            foreach (float s in new[] { -1f, 1f })
            {
                Beam(new Vec3(0.3f, 6.2f, 0.46f), new Vec3(at.X + s * 3.18f, 3.1f, at.Z + 0.03f));
                Beam(new Vec3(6.66f, 0.28f, 0.46f), new Vec3(at.X, at.Y + s * 2.9f, at.Z + 0.03f));
                Beam(new Vec3(0.14f, 4.2f, 0.12f), new Vec3(at.X + s * 2.27f, 3.55f, f + 0.08f), 1.25f);
                Beam(new Vec3(4.68f, 0.14f, 0.12f), new Vec3(at.X, 3.55f + s * 2.07f, f + 0.08f), 1.25f);
                foreach (float v in new[] { -1f, 1f })
                    Metal(Box(t, new Vec3(0.56f, 0.56f, 0.03f), new Vec3(at.X + s * 3.05f, at.Y + v * 2.77f, at.Z + 0.27f), Brass), 0.75f, 0.45f);
            }
            var slate = Mats.Prim(PrimitiveType.Quad);
            Object.DestroyImmediate(slate.GetComponent<Collider>());
            slate.name = "slate";
            slate.transform.SetParent(t, false);
            slate.transform.localPosition = new Vec3(at.X, 3.55f, f + 0.045f).ToUnity();   // (the words stand at + 0.05: LobbyMode's Board)
            slate.transform.localScale = new Vector3(4.42f, 4.02f, 1f);
            var chalk = Mats.Lit(Color.white, "yard_slate");
            chalk.SetTexture("_BaseMap", Resources.Load<Texture2D>("Signs/yd_slate"));
            chalk.SetFloat("_Smoothness", 0.12f);
            slate.GetComponent<Renderer>().sharedMaterial = chalk;

            // hooks and plates, five a side; keys, dog tags, a bottle opener, a lost horseshoe on some
            var brass = new YardMesh();
            var iron = new YardMesh();
            var rnd = new System.Random(12);
            for (int i = 0; i < 10; i++)
            {
                float x = at.X + (i < 5 ? -2.68f : 2.68f), y = 5.0f - i % 5 * 0.78f, z = f + 0.05f;
                Vector3 U(float dx, float dy, float dz) => new Vec3(x + dx, y + dy, z + dz).ToUnity();
                brass.Pane(U(0, 0.13f, 0), new Vector3(0.21f, 0.055f, 0.012f));   // the plate
                foreach (float e in new[] { -0.035f, 0f, 0.025f })
                    iron.Pane(U(rnd.Next(-3, 4) * 0.01f, 0.13f + e, 0.0135f), new Vector3(0.1f + rnd.Next(5) * 0.012f, 0.0045f, 0.001f));   // (scratched in, long rubbed off)
                brass.Pane(U(0, -0.02f, 0), new Vector3(0.05f, 0.05f, 0.012f));
                foreach (var (a, b2) in new[] { (U(0, 0, 0.01f), U(0, 0, 0.09f)), (U(0, 0, 0.09f), U(0, -0.05f, 0.12f)), (U(0, -0.05f, 0.12f), U(0, -0.02f, 0.155f)) })
                    brass.Bar(a, b2, 0.013f);
                switch (i)
                {
                    case 0: case 6:   // keys on a ring
                        for (int k = 0; k < 10; k++)
                            iron.Bar(U(Mathf.Cos(k * 0.628f) * 0.06f, -0.1f + Mathf.Sin(k * 0.628f) * 0.06f, 0.1f), U(Mathf.Cos((k + 1) * 0.628f) * 0.06f, -0.1f + Mathf.Sin((k + 1) * 0.628f) * 0.06f, 0.1f), 0.006f);
                        foreach (float d in new[] { -0.05f, 0.01f, 0.06f })
                        {
                            brass.Pane(U(d, -0.19f, 0.1f), new Vector3(0.022f, 0.022f, 0.005f));
                            brass.Pane(U(d * 1.3f, -0.26f, 0.1f), new Vector3(0.008f, 0.055f, 0.005f));
                        }
                        break;
                    case 2: case 9:   // a medal on its ribbon
                        iron.Pane(U(-0.02f, -0.16f, 0.09f), new Vector3(0.028f, 0.12f, 0.004f));
                        brass.Turn(U(0, -0.33f, 0.07f), new[] { new Vector2(0f, 0f), new Vector2(0.085f, 0f), new Vector2(0.085f, 0.02f), new Vector2(0f, 0.02f) }, Quaternion.Euler(90f, 0, 0));
                        break;
                    case 4: case 7:   // a horseshoe
                        for (int k = 0; k < 9; k++)
                        {
                            float w0 = -0.7f + k * 0.505f, w1 = w0 + 0.505f;
                            iron.Bar(U(Mathf.Cos(w0) * 0.1f, -0.13f + Mathf.Sin(w0) * 0.13f, 0.1f), U(Mathf.Cos(w1) * 0.1f, -0.13f + Mathf.Sin(w1) * 0.13f, 0.1f), 0.018f);
                        }
                        break;
                    case 5:   // a lone boxing-day bell
                        brass.Turn(U(0, -0.3f, 0.1f), new[] { new Vector2(0.11f, 0f), new Vector2(0.085f, 0.05f), new Vector2(0.07f, 0.14f), new Vector2(0.04f, 0.19f), new Vector2(0f, 0.2f) }, Quaternion.Euler(0, 0, 8f), 0.4f, 3);
                        break;
                }
            }
            // the ledge: cups that have been fallen on, empties, a skull with a candle
            Beam(new Vec3(6.0f, 0.12f, 0.5f), new Vec3(at.X, 0.62f, f + 0.26f), 1.2f);
            foreach (float x in new[] { -2.4f, 0f, 2.4f })
                Beam(new Vec3(0.12f, 0.4f, 0.34f), new Vec3(at.X + x, 0.38f, f + 0.18f));
            var gold = new YardMesh();
            Vec3 L(float x, float z = 0.27f) => new Vec3(at.X + x, 0.68f, f + z);
            Trophy(gold, iron, L(-0.05f), 1.55f, 0f, 2, 0.35f);
            Trophy(gold, iron, L(-1.3f), 1.05f, -7f, 4, 0.8f);
            Trophy(gold, iron, L(1.25f, 0.3f), 1.2f, 4f, 7, 0.55f);
            Trophy(gold, iron, L(2.3f), 0.8f, 0f, 9, 0.25f);
            World.Model(t, "lounge/skull_candle", L(-2.3f), new Vec3(0, 0.34f, 0), 160.0);
            foreach (var (x, z, y) in new[] { (-1.85f, 0.32f, 10.0), (-1.7f, 0.2f, 80.0), (0.65f, 0.33f, 40.0), (1.8f, 0.2f, 200.0) })
                World.Model(t, "bar/beer_bottle", L(x, z), new Vec3(0, 0.27f, 0), y);
            Material M(string name, Color c, float metal, float smooth)
            {
                var m = Mats.Lit(c, name);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            frame.Done(t, "frame", Wood(new Color(0.82f, 0.55f, 0.34f)), true);
            panels.Done(t, "panels", Wood(new Color(0.5f, 0.31f, 0.19f)));
            gold.Done(t, "cups", M("yard_cup", new Color(0.95f, 0.66f, 0.24f), 0.7f, 0.62f), true);
            brass.Done(t, "hooks", M("yard_brass", new Color(0.72f, 0.5f, 0.2f), 0.7f, 0.5f));
            iron.Done(t, "ironware", M("yard_dark", new Color(0.13f, 0.11f, 0.1f), 0.3f, 0.35f));
            foreach (float x in new[] { -2.1f, 0f, 2.1f })
                Lamp(t, new Vec3(at.X + x, 6.15f, at.Z + 0.1f), 0.95f);
            Lights.Omni(t, new Vec3(at.X, 4.6f, at.Z + 2.6f), new Rgba(1f, 0.76f, 0.5f), 8.0, 9.0);
            new SignKit(t, 5).Neon("crown", new Vec3(at.X, 6.35f, at.Z).ToUnity(), new Vec3(0, 0, 1).ToUnity(), 1.25f);
        }

        // ------------------------------------------------------------------ the mirrors

        static readonly List<PlanarMirror> _glass = new List<PlanarMirror>();

        /// <summary>The dressing corner over its wall (5.2 x 2.2 m, front at z = foot.Z - 1.6): red velvet, two real mirrors where the
        /// buttons are, bulbs round them. at: the booth's middle on the ground.</summary>
        public static void Booth(Transform t, GameObject wall, GameObject rack, Vec3 at, IReadOnlyList<Vec3> glasses, float w, float h)
        {
            Mats.SetColor(wall.GetComponent<Renderer>(), new Color(0.34f, 0.045f, 0.07f));
            YardLot.Off(rack);
            float back = at.Z - 1.66f, front = back + 0.06f;
            var wood = new YardMesh();
            void Beam(Vec3 size, Vec3 p) => wood.Plank(p.ToUnity(), new Vector3(size.X, size.Y, size.Z), 1.1f);
            // the frame, a boarded back (you see it from the house), a little roof
            foreach (float s in new[] { -1f, 1f })
                Beam(new Vec3(0.2f, 2.75f, 0.24f), new Vec3(at.X + s * 2.6f, 1.375f, back));
            Beam(new Vec3(5.5f, 0.2f, 0.24f), new Vec3(at.X, 2.3f, back));
            for (int i = 0; i < 13; i++)
                Beam(new Vec3(0.37f, 2.16f + (i * 5 % 3) * 0.03f, 0.04f), new Vec3(at.X - 2.4f + i * 0.4f, 1.1f, back - 0.09f));
            var roof = Box(t, new Vec3(5.9f, 0.06f, 1.15f), new Vec3(at.X, 2.86f, back + 0.35f), new Rgba(0.33f, 0.1f, 0.08f), new Vec3(7, 0, 0));
            Metal(roof, 0.5f, 0.35f);
            wood.Done(t, "booth", Wood(new Color(0.62f, 0.38f, 0.23f)), true);
            // velvet: heavy folds at both ends and in the middle, over a dark red wall
            var velvet = new YardMesh();
            foreach (float x in new[] { -2.02f, 0f, 2.02f })
                velvet.Curtain(new Vec3(at.X + x, 0.05f, front + 0.075f).ToUnity(), x == 0f ? 0.92f : 0.96f, 2.16f, 5, 0.06f);
            var red = Mats.Lit(new Color(0.55f, 0.035f, 0.07f), "yard_velvet");
            red.SetFloat("_Smoothness", 0.38f);
            velvet.Done(t, "velvet", red);
            _glass.Clear();
            var bulbs = new YardMesh();
            foreach (var g in glasses)
            {
                // gilt frame, the glass, bulbs up both sides and along the top
                foreach (float s in new[] { -1f, 1f })
                {
                    Metal(Box(t, new Vec3(0.1f, h + 0.2f, 0.07f), new Vec3(g.X + s * (w * 0.5f + 0.05f), g.Y, front + 0.045f), Brass), 0.75f, 0.55f);
                    Metal(Box(t, new Vec3(w, 0.1f, 0.07f), new Vec3(g.X, g.Y + s * (h * 0.5f + 0.05f), front + 0.045f), Brass), 0.75f, 0.55f);
                    for (int k = 0; k < 6; k++)
                        bulbs.Ball(new Vec3(g.X + s * (w * 0.5f + 0.05f), g.Y - h * 0.5f + 0.08f + k * (h - 0.1f) / 5f, front + 0.115f).ToUnity(), 0.042f);
                }
                for (int k = 1; k < 4; k++)
                    bulbs.Ball(new Vec3(g.X - w * 0.5f + k * w / 4f, g.Y + h * 0.5f + 0.05f, front + 0.115f).ToUnity(), 0.042f);
                var q = Mats.Prim(PrimitiveType.Quad);
                q.name = "mirror glass";
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(t, false);
                q.transform.localPosition = new Vec3(g.X, g.Y, front + 0.03f).ToUnity();
                q.transform.localRotation = Quaternion.identity;   // (its glass looks to Unity's -Z: the south, where you stand)
                q.transform.localScale = new Vector3(w, h, 1f);
                if (PlanarMirror.Make(q, 1f) is PlanarMirror pm)
                {
                    pm.Range = 16f;   // (the camera hangs back some 9 m behind you; what costs is gated by where you stand: AtMirror)
                    pm.Edge = 0.05f;
                    pm.Age = 0.05f;   // (sharp: the picture is only the glass's own patch of the screen, so its size costs little)
                    pm.Silver = new Color(0.92f, 0.88f, 0.86f, 1f);
                    pm.Lamp = t.TransformPoint(new Vec3(g.X, g.Y + 1f, front + 0.6f).ToUnity());
                    _glass.Add(pm);
                }
                else
                    Mats.SetColor(q.GetComponent<Renderer>(), new Color(0.5f, 0.58f, 0.66f));
            }
            bulbs.Done(t, "mirror bulbs", Mats.Unlit(Bulb, "yard_mirror_bulb"));
            Lights.Omni(t, new Vec3(at.X, 1.9f, front + 1.9f), new Rgba(1f, 0.78f, 0.52f), 6.0, 4.0);
            // a hat stand, a stool, what people leave behind
            var stand = new YardMesh();
            var f0 = new Vec3(at.X - 2.95f, 0, at.Z - 1.2f);
            stand.Bar(f0.ToUnity(), (f0 + new Vec3(0, 1.95f, 0)).ToUnity(), 0.03f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.5708f + 0.4f;
                var d = new Vec3(Mathf.Cos(a), 0, Mathf.Sin(a));
                stand.Bar((f0 + new Vec3(0, 0.22f, 0)).ToUnity(), (f0 + d * 0.27f).ToUnity(), 0.022f);
                stand.Bar((f0 + new Vec3(0, 1.72f, 0)).ToUnity(), (f0 + d * 0.2f + new Vec3(0, 1.9f, 0)).ToUnity(), 0.016f);
            }
            stand.Done(t, "hat stand", Mats.Lit(new Color(0.16f, 0.09f, 0.05f), "yard_stand"));
            World.Model(t, "yard/metal_stool", new Vec3(at.X + 2.95f, 0, at.Z - 1.25f), new Vec3(0, 0.78f, 0), 20.0);
            new SignKit(t, 9).Neon("lips", new Vec3(at.X, 2.98f, back + 0.3f).ToUnity(), new Vec3(0, 0, 1).ToUnity(), 0.8f);
        }

        /// <summary>Do the yard's mirrors reflect: only while I stand in front of them (each is a second picture of the yard).</summary>
        public static bool AtMirror(Vec3 me)
        {
            var d = me - Mirror.Wardrobe;
            return _glass.Count > 0 && Mathf.Abs(d.X) < 4.2f && d.Z > -1.7f && d.Z < 4.2f;
        }

        // ------------------------------------------------------------------ the BOTS box

        /// <summary>The BOTS box's housing: an old switch box on a pipe in concrete, its hood striped yellow, a cable down the post. (Local axes of
        /// the box; the LED, the caps and their word are BotsBoard's.)</summary>
        public static void SwitchBox(Transform t, GameObject post, GameObject box, GameObject lid)
        {
            YardLot.Off(post);
            YardLot.Off(lid);
            Mats.SetColor(box.GetComponent<Renderer>(), new Color(0.115f, 0.13f, 0.135f));
            Metal(box, 0.5f, 0.4f);
            Metal(World.Cyl(t, 0.05, 1.0, new Vec3(0, 0.5f, 0), Iron, default, false), 0.7f, 0.45f);
            World.Cyl(t, 0.2, 0.14, new Vec3(0, 0.07f, 0), new Rgba(0.33f, 0.32f, 0.31f), default, false);
            var hood = Box(t, new Vec3(1.05f, 0.045f, 0.42f), new Vec3(0, 1.655f, 0.07f), new Rgba(0.72f, 0.5f, 0.07f), new Vec3(9, 0, 0));
            Metal(hood, 0.3f, 0.35f);
            foreach (float s in new[] { -1f, 1f })
            {
                Metal(Box(t, new Vec3(0.035f, 0.74f, 0.27f), new Vec3(s * 0.485f, 1.25f, 0), Iron), 0.6f, 0.4f);
                foreach (float y in new[] { 0.98f, 1.53f })
                    Metal(Box(t, new Vec3(0.045f, 0.045f, 0.02f), new Vec3(s * 0.42f, y, 0.115f), Brass), 0.8f, 0.55f);
            }
            var cable = new YardMesh();
            var pts = new[] { new Vec3(0.3f, 0.92f, -0.02f), new Vec3(0.26f, 0.78f, -0.03f), new Vec3(0.09f, 0.66f, -0.06f), new Vec3(0.075f, 0.1f, -0.04f), new Vec3(0.3f, 0.02f, -0.3f) };
            for (int i = 0; i + 1 < pts.Length; i++)
                cable.Bar(pts[i].ToUnity(), pts[i + 1].ToUnity(), 0.016f);
            cable.Done(t, "cable", Mats.Lit(new Color(0.05f, 0.05f, 0.055f), "yard_cable"));
        }

        // ------------------------------------------------------------------ the doors down to SMUCKO'S

        /// <summary>The bulkhead over the cellar stairs (foot d, size x by z; the slab under it collides): concrete cheeks up to the
        /// steel doors (they slant away from you, as the button on them always has), pink light from below in the cracks. flaps: the two old door plates (tilted; the button's handle lies on them).</summary>
        public static void CellarDoors(Transform t, Vec3 d, float x, float z, GameObject slab, IReadOnlyList<GameObject> flaps)
        {
            Dress.Skin(slab, "concrete_b", 1.6f, new Color(0.8f, 0.78f, 0.78f));
            var cheeks = new YardMesh();
            float zb = d.Z - z * 0.5f - 0.02f, zf = d.Z + z * 0.5f + 0.02f, y0 = 0.3f, yb = 0.55f - Mathf.Tan(14f * Mathf.Deg2Rad) * z * 0.5f - 0.05f, yf = 0.55f + Mathf.Tan(14f * Mathf.Deg2Rad) * z * 0.5f - 0.05f;
            foreach (float s in new[] { -1f, 1f })
            {
                float xo = d.X + s * (x * 0.5f + 0.13f), xi = d.X + s * (x * 0.5f - 0.02f);
                cheeks.Wedge(new[] { new Vec3(xo, y0, zf), new Vec3(xi, y0, zf), new Vec3(xi, y0, zb), new Vec3(xo, y0, zb) }, new[] { yf + 0.07f, yf + 0.07f, yb + 0.07f, yb + 0.07f });
            }
            cheeks.Wedge(new[] { new Vec3(d.X - x * 0.5f - 0.13f, y0, zb), new Vec3(d.X + x * 0.5f + 0.13f, y0, zb), new Vec3(d.X + x * 0.5f + 0.13f, y0, zb - 0.14f), new Vec3(d.X - x * 0.5f - 0.13f, y0, zb - 0.14f) }, new[] { yb + 0.07f, yb + 0.07f, yb + 0.07f, yb + 0.07f });
            // the front wall, up to the doors' high edge
            cheeks.Wedge(new[] { new Vec3(d.X - x * 0.5f - 0.13f, y0, zf - 0.1f), new Vec3(d.X + x * 0.5f + 0.13f, y0, zf - 0.1f), new Vec3(d.X + x * 0.5f + 0.13f, y0, zf), new Vec3(d.X - x * 0.5f - 0.13f, y0, zf) }, new[] { yf - 0.03f, yf - 0.03f, yf - 0.03f, yf - 0.03f });
            cheeks.Done(t, "cheeks", Mats.Lit(new Color(0.3f, 0.29f, 0.3f), "yard_cheek"), true);
            foreach (var f in flaps)
            {
                Mats.SetColor(f.GetComponent<Renderer>(), new Color(0.4f, 0.06f, 0.07f));
                Metal(f, 0.25f, 0.45f);
            }
            var tilt = new Vec3(-14, 0, 0);
            Vec3 On(float u, float v) => d + new Vec3(u, 0.55f + Mathf.Sin(14f * Mathf.Deg2Rad) * v + 0.045f, Mathf.Cos(14f * Mathf.Deg2Rad) * v);
            foreach (float s in new[] { -1f, 1f })
            {
                // ribs across each door, hinges on the outer edge
                foreach (float v in new[] { -0.68f, 0.72f })
                    Metal(Box(t, new Vec3(x * 0.5f - 0.2f, 0.035f, 0.09f), On(s * x * 0.25f, v), new Rgba(0.26f, 0.045f, 0.05f), tilt), 0.25f, 0.45f);
                foreach (float v in new[] { -0.55f, 0.55f })
                    Metal(Box(t, new Vec3(0.22f, 0.06f, 0.14f), On(s * (x * 0.5f - 0.05f), v), Iron, tilt), 0.7f, 0.45f);
            }
            // the light down there, in the crack between the doors and under their front edge
            Lights.Glow(t, new Vec3(0.045f, 0.03f, z * 0.94f), d + new Vec3(0, 0.56f, 0), new Rgba(1f, 0.16f, 0.5f), 0.0, 3.0).transform.localRotation = World.EulerDeg(tilt);
            Lights.Glow(t, new Vec3(x * 0.94f, 0.035f, 0.03f), new Vec3(d.X, yf + 0.0f, zf + 0.0f), new Rgba(1f, 0.16f, 0.5f), 0.0, 2.2);
            Lights.Omni(t, d + new Vec3(0, 1.5f, 1.2f), new Rgba(1f, 0.3f, 0.55f), 6.5, 3.2);
        }
    }
}
