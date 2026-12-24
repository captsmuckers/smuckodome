using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The casino floor's, the Rec Room's and the Back Room's light (2026-12-23; the lounge has its own, CasinoRoom.Lounge.cs).
    /// Why the port was nearly black, measured: carpet, paper and plaster in Godot's colours give back 2 to 6 % of the light here, the old lamps were
    /// weak and their light ended short of the walls and the ceiling. The renderer's limit (the 8 strongest lights an object) came second: the floor,
    /// one box of 30 x 24 m, had 28 lights in reach, but cutting it up alone changed the pictures by less than 1 %; under more and stronger lamps it
    /// decides which pools are there at all. So:
    /// - lighter surfaces, and light in pools from above, each on a table, a row of machines or a walkway; bare bulbs over the walkways, which
    ///   light fronts and faces too;
    /// - the light on the walls (sconces, uplights on the cornice) isn't light but <see cref="WallGlow"/>: with it as lamps a view had 60 of them in
    ///   reach, and what is drawn then depends on the graphics card (OpenGL keeps 32 in a picture, the others 256);
    /// - what's drawn is in pieces of <see cref="PieceM"/> m (CasinoRoom.Panels.cs), each with its own eight; the colliders stay the boxes they were.
    /// Nothing here reaches THE LOUNGE: every light ends at the main room's east wall (x <see cref="LoungeX0"/>).
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>How long a drawn piece of floor, wall or ceiling is at most (m).</summary>
        public const float PieceM = 3.1f;

        static readonly Rgba Amber = new Rgba(1f, 0.77f, 0.47f), Warm = new Rgba(1f, 0.84f, 0.64f), Rose = new Rgba(1f, 0.55f, 0.62f), Ember = new Rgba(1f, 0.64f, 0.33f);

        /// <summary>A light: a pool from At onto To (Angle wide, B bright where it lands), or with no angle a glow round At (B its energy).</summary>
        readonly struct Pool
        {
            public readonly Vec3 At, To;
            public readonly float Angle, B, Range;
            public readonly Rgba Col;
            public Pool(Vec3 at, Vec3 to, float angle, float b, Rgba col, float range = 0f) { At = at; To = to; Angle = angle; B = b; Col = col; Range = range; }
            /// <summary>Straight down onto a table's height.</summary>
            public static Pool Down(float x, float y, float z, float angle, float b, Rgba col) => new Pool(new Vec3(x, y, z), new Vec3(x, 0.8f, z), angle, b, col);
            public static Pool Glow(float x, float y, float z, float energy, float range, Rgba col) => new Pool(new Vec3(x, y, z), default, 0f, energy, col, range);
            /// <summary>A lamp whose bulb shines all round.</summary>
            public static Pool Bulb(float x, float z, float range) => new Pool(new Vec3(x, LampY, z), default, 0f, 11.5f, Amber, range);
        }

        /// <summary>The height the lamps over the tables hang at (their light's).</summary>
        const float LampY = 3.45f;

        static readonly Vec3 FanLight = new Vec3(0, 4.1f, -4.6f), StairLight = new Vec3(0, 6.0f, 5.0f);   // (their lamp isn't seen)
        /// <summary>The peg wall's light: no lamp, it would hang in front of the board in the ball's camera.</summary>
        static readonly Vec3 PegLight = new Vec3(11.2f, 6.8f, -6.4f);

        static readonly Pool[] MainPools =
        {
            // the tables
            Pool.Down(-1.7f, LampY, 0.6f, 100f, 2.5f, Amber), Pool.Down(1.7f, LampY, 0.6f, 100f, 2.5f, Amber),   // roulette's felt
            Pool.Down(0, 4.1f, -4.6f, 100f, 2.8f, Warm),                                                       // the wheel (under the fan)
            Pool.Down(-12.0f, LampY, 3.2f, 108f, 2.8f, Amber),                                                 // hold'em
            Pool.Down(-7.4f, LampY, 7.0f, 108f, 2.8f, Amber),                                                  // blackjack
            // the walls' machines, from in front and above
            new Pool(new Vec3(-10.6f, 4.6f, -3.0f), new Vec3(-13.8f, 1.1f, -3.0f), 78f, 2.0f, Warm),              // slots
            new Pool(new Vec3(-10.6f, 4.6f, -8.0f), new Vec3(-13.8f, 1.2f, -8.6f), 70f, 1.1f, Warm),              // pachinko
            new Pool(new Vec3(-8.0f, 4.4f, -7.4f), new Vec3(-8.3f, 1.2f, -10.6f), 66f, 1.8f, Amber),             // the prize cage
            new Pool(new Vec3(-5.1f, 4.2f, -8.2f), new Vec3(-5.1f, 1.1f, -11.3f), 54f, 1.5f, Amber),             // the cashier
            new Pool(new Vec3(-1.0f, 5.0f, -7.2f), new Vec3(-1.0f, 0.8f, -10.9f), 62f, 2.5f, Rose),              // the stage
            new Pool(new Vec3(5.0f, 4.6f, -8.8f), new Vec3(5.0f, 1.8f, -11.7f), 62f, 2.2f, Warm),               // the High Rollers
            new Pool(PegLight, new Vec3(11.6f, 2.6f, -10.9f), 82f, 2.0f, Rose),              // the peg wall
            new Pool(new Vec3(-11.0f, 7.6f, 6.6f), new Vec3(-14.4f, 1.6f, 8.9f), 62f, 1.4f, Warm),               // the big wheel
            // the walkways
            // (bare bulbs in open shades: they light what stands round them too, the fronts of the machines and the faces)
            Pool.Bulb(-6.6f, -0.4f, 7.0f), Pool.Bulb(-5.4f, -5.6f, 6.4f), Pool.Bulb(6.6f, -3.6f, 7.0f), Pool.Bulb(6.8f, 3.2f, 7.0f), Pool.Bulb(3.4f, 9.6f, 5.5f), Pool.Bulb(-3.4f, 9.6f, 5.5f), Pool.Bulb(-10.6f, 6.2f, 5.0f),
            Pool.Down(11.6f, LampY, 7.6f, 100f, 1.6f, Amber), Pool.Down(11.4f, LampY, 0.2f, 96f, 1.6f, Amber),
            new Pool(new Vec3(0, 6.0f, 5.0f), new Vec3(0, 1.6f, 8.6f), 74f, 1.4f, Warm),                        // the stairs
            // up under the ceiling
            Pool.Glow(-7.5f, 7.6f, -6.0f, 26f, 7.4f, Ember), Pool.Glow(-7.5f, 7.6f, 6.0f, 26f, 7.4f, Ember),
            Pool.Glow(7.5f, 7.6f, -4.5f, 26f, 7.4f, Ember), Pool.Glow(7.5f, 7.6f, 6.0f, 26f, 7.4f, Ember), Pool.Glow(1.5f, 7.0f, 1.5f, 26f, 7.4f, Ember),
            Pool.Glow(11.6f, 4.0f, -8.6f, 4.5f, 4.9f, new Rgba(1, 0.78f, 0.88f)),   // the peg wall, from close by
        };

        /// <summary>The Rec Room: a rail of small spots over the middle (never in front of a sign on the walls).</summary>
        const float RailX = 8.8f, RailY = 6.3f, RailZ0 = 13.6f, RailZ1 = 22.4f;

        static readonly Pool[] WingPools =
        {
            new Pool(new Vec3(RailX, RailY, 15.8f), new Vec3(3.3f, 1.3f, 15.8f), 46f, 1.3f, Warm), new Pool(new Vec3(RailX, RailY, 21.2f), new Vec3(3.3f, 1.3f, 21.2f), 46f, 1.3f, Warm),
            new Pool(new Vec3(RailX, RailY, 16.2f), new Vec3(14.4f, 1.6f, 15.8f), 48f, 1.3f, Warm), new Pool(new Vec3(RailX, RailY, 21.6f), new Vec3(14.4f, 1.3f, 21.2f), 46f, 1.3f, Warm),
            new Pool(new Vec3(RailX, RailY, 22.2f), new Vec3(8.8f, 1.4f, 26.9f), 62f, 1.9f, Rose), new Pool(new Vec3(RailX, RailY, 16.8f), new Vec3(11.4f, 1.0f, 13.6f), 46f, 1.3f, Warm),
            Pool.Glow(RailX, 3.6f, 15.2f, 9f, 7.5f, Amber), Pool.Glow(RailX, 3.6f, 20.6f, 9f, 7.5f, Amber),
            Pool.Glow(8.8f, 8.2f, 17.0f, 19f, 7.0f, Ember),
        };

        static readonly Pool[] BackPools =
        {
            Pool.Down(-10.9f, LampY, 16.9f, 100f, 2.5f, Amber), Pool.Down(-7.9f, LampY, 16.9f, 100f, 2.5f, Amber),   // craps
            Pool.Bulb(-4.6f, 14.8f, 6.0f), Pool.Bulb(-6.0f, 21.2f, 6.5f), Pool.Bulb(-11.8f, 21.2f, 6.5f),
            new Pool(new Vec3(-6.2f, 4.9f, 22.6f), new Vec3(-6.6f, 0.9f, 25.9f), 80f, 1.4f, Warm), new Pool(new Vec3(-11.4f, 4.9f, 22.6f), new Vec3(-11.2f, 0.9f, 25.9f), 80f, 1.4f, Warm),   // the derby
            Pool.Glow(-8.8f, 8.2f, 18.0f, 19f, 7.0f, Ember),
        };

        /// <summary>A room's lights (none where nothing draws).</summary>
        static void Pools(Transform m, Pool[] pools)
        {
            if (!Bld.Draws)
                return;
            foreach (var p in pools)
            {
                if (p.Angle == 0f)
                {
                    PointLight(m, C + p.At - new Vec3(0, p.At.Y == LampY ? 0.7f : 0f, 0), p.Col, p.B, p.Range, true);
                    continue;
                }
                SpotLight(m, p, p.At, p.To);
            }
            Fuse(m, 100f, t =>
            {
                foreach (var p in pools)
                    if (p.At.Y == LampY)
                        Lamp(t, p.At);
                    else if (p.Angle > 0f && p.At != FanLight && p.At != StairLight && p.At != PegLight)
                        Can(t, p.At, p.To, p.At.X != RailX);
            });
        }

        static void SpotLight(Transform m, Pool p, Vec3 at, Vec3 to)
        {
            var g = new GameObject("pool");
            g.transform.SetParent(m, false);
            g.transform.localPosition = (C + at).ToUnity();
            var way = to.ToUnity() - at.ToUnity();
            g.transform.localRotation = Quaternion.LookRotation(way, Mathf.Abs(way.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
            var l = g.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = p.Col.ToUnity();
            l.intensity = p.B * way.sqrMagnitude;
            l.range = p.Range > 0f ? p.Range : way.magnitude * 1.7f + 0.8f;
            l.spotAngle = p.Angle;
            l.innerSpotAngle = l.spotAngle * 0.35f;   // (a soft edge)
            l.shadows = LightShadows.None;
            l.cullingMask = ~(1 << PlanarMirror.HiddenLayer);   // (not on the lamps themselves, a hand away: they'd burn white)
        }

        // ------------------------------------------------------------------ light on the walls

        /// <summary>
        /// Lamplight on the walls without lamps: a sheet a hand's breadth in front of a room's walls that multiplies what's behind it, as light from a
        /// sconce or from the cornice would fall there (worked out a point at a time from a lamp's place, its cone and the distance). One mesh and one
        /// draw a room, no light, so none of an object's eight is taken and nothing gets through a wall.
        /// </summary>
        sealed class WallGlow
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            /// <summary>How much a lamp `off` m from the wall at height lampY, pointed at the wall at aimY, lights the wall's point (x along from the
            /// lamp, y): 1 / distance squared, the angle, a soft cone of half angle `half` degrees.</summary>
            static float Fall(float x, float y, float lampY, float off, float aimY, float half)
            {
                var p = new Vector3(x, y - lampY, off);
                float a = Vector3.Angle(p, new Vector3(0, aimY - lampY, off)) / half;
                float cone = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 1f, a));
                return cone * off / Mathf.Pow(p.sqrMagnitude, 1.5f);
            }

            void Sheet(Vec3 at, Vec3 into, float wide, float y0, float y1, float off, Func<float, float, float> f, Color col)
            {
                var o = (C + at).ToUnity();
                var n = into.ToUnity();
                var side = Vector3.Cross(Vector3.up, n);
                int nx = Mathf.CeilToInt(wide / 0.3f), ny = Mathf.CeilToInt((y1 - y0) / 0.27f), b = _v.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float x = (i / (float)nx - 0.5f) * wide, y = Mathf.Lerp(y0, y1, j / (float)ny);
                        _v.Add(o + side * x + Vector3.up * y + n * off);
                        bool rim = i == 0 || i == nx || j == 0 && y0 > 0f;
                        var c = rim ? Color.black : col * f(x, y);
                        c.a = 1f;
                        _c.Add(c);
                    }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = b + j * (nx + 1) + i;
                        _t.AddRange(new[] { a, a + 1, a + nx + 2, a, a + nx + 2, a + nx + 1 });
                    }
            }

            static readonly Color Tone = new Color(1f, 0.86f, 0.42f);

            /// <summary>A sconce's light, up and down the wall, soft and weakest at the lamp itself.</summary>
            public void Sconce(Vec3 at, Vec3 into) => Sheet(at, into, 4.4f, 0f, WallH - 0.02f, 0.145f,
                (x, y) => (Fall(x, y, SconceY + 0.3f, 0.62f, SconceY + 1.9f, 62f) + Fall(x, y, SconceY, 0.62f, SconceY - 1.6f, 62f)) * Mathf.Clamp01((2.2f - Mathf.Abs(x)) * 2f) * 3.6f, Tone);

            /// <summary>An uplight behind the cornice.</summary>
            public void Up(Vec3 at, Vec3 into, float wide) => Sheet(at, into, wide, WallH + 0.07f, CeilH - 0.3f, 0.06f,
                (x, y) => Fall(x, y, WallH - 0.1f, 1.15f, WallH + 5.2f, 58f) * Mathf.Clamp01((wide * 0.5f - Mathf.Abs(x)) * 1.6f) * 19f, Tone);

            public void Done(Transform m)
            {
                if (_t.Count == 0)
                    return;
                var mesh = new Mesh { name = "wall glow", indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(_v);
                mesh.SetColors(_c);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                Part(m, "wall glow", mesh, Material(), default).transform.localPosition = Vector3.zero;
            }

            static Material? _mat;
            static Material Material()
            {
                if (_mat != null)
                    return _mat;
                _mat = Mats.VertexUnlit(Color.white, "wall glow");
                _mat.SetFloat("_SrcBlend", (float)BlendMode.DstColor);   // (what's there, times the light, on top of what's there)
                _mat.SetFloat("_DstBlend", (float)BlendMode.One);
                _mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                _mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                return _mat;
            }
        }

        const float SconceY = 2.05f;

        /// <summary>A wall lamp: an opal tube between two brass caps on a brass plate (at: the wall's point on the floor; into: the room's side).</summary>
        static void Sconce(Transform m, WallGlow glow, float x, float z, Vec3 into)
        {
            var at = new Vec3(x, 0, z);
            glow.Sconce(at, into);
            var g = new KitBuilder(m, C + at + new Vec3(0, SconceY, 0), new Vec3(0, MathF.Atan2(into.X, into.Z) * 180f / MathF.PI, 0), "sconce");   // (+z: the room)
            var opal = RoomMat("sconce opal", new Rgba(1f, 0.80f, 0.52f), 0.5f, 0f, 1.15f);
            g.Box(CasinoKit.Brass, new Vec3(0.13f, 0.46f, 0.025f), new Vec3(0, 0.02f, 0.025f), 0.01f);
            g.Rod(opal, 0.048f, 0.27f, new Vec3(0, 0.02f, 0.115f), sides: 16);
            foreach (float s in new[] { -1f, 1f })
            {
                g.Rod(CasinoKit.Brass, 0.062f, 0.035f, new Vec3(0, 0.02f + s * 0.15f, 0.115f), sides: 16);
                g.Rod(CasinoKit.Brass, 0.045f, 0.03f, new Vec3(0, 0.02f + s * 0.18f, 0.115f), sides: 16);
                g.Box(CasinoKit.Brass, new Vec3(0.05f, 0.022f, 0.08f), new Vec3(0, 0.02f + s * 0.15f, 0.06f), 0.006f);
            }
            g.Done();
        }

        static Mesh? _shade;
        static readonly Dictionary<string, Material> _roomMats = new Dictionary<string, Material>();

        /// <summary>One material of the rooms' own (shared: never changed after).</summary>
        static Material RoomMat(string name, Rgba col, float rough, float metal = 0f, float emit = 0f)
        {
            if (_roomMats.TryGetValue(name, out var m) && m != null)
                return m;
            var c = col.ToUnity();
            m = emit > 0f ? Mats.Glowing(c, c * emit, name) : Mats.Lit(c, name);
            m.SetFloat("_Smoothness", 1f - rough);
            m.SetFloat("_Metallic", metal);
            return _roomMats[name] = m;
        }

        /// <summary>A drawn mesh of the room (room space; no collider).</summary>
        static GameObject Part(Transform m, string name, Mesh mesh, Material mat, Vec3 at)
        {
            var g = new GameObject(name);
            g.transform.SetParent(m, false);
            g.transform.localPosition = (C + at).ToUnity();
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (name == "lamp" || name == "spot")
                g.layer = PlanarMirror.HiddenLayer;   // (Pools: their own light isn't on them)
            return g;
        }

        /// <summary>What `build` makes under the transform it gets, as few objects: one a material and `cell` metres of floor. For parts that never move or
        /// hide, of our own meshes. (An object takes eight lights: big cells are for what few lamps reach.)</summary>
        static void Fuse(Transform m, float cell, Action<Transform> build)
        {
            if (!Bld.Draws)
                return;
            var t = new GameObject("fuse").transform;
            t.SetParent(m, false);
            build(t);
            var b = new Dictionary<(Material, int, int, int), List<CombineInstance>>();
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
                var x = m.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var at = x.MultiplyPoint3x4(mf.sharedMesh.bounds.center);
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                {
                    var k = (mats[i], mf.gameObject.layer, Mathf.FloorToInt(at.x / cell + 0.5f), Mathf.FloorToInt(at.z / cell + 0.5f));
                    if (!b.TryGetValue(k, out var l))
                        b[k] = l = new List<CombineInstance>();
                    l.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = i, transform = x });
                }
            }
            foreach (var kv in b)
            {
                var mesh = new Mesh { name = "fused", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                var g = Part(m, "fused", mesh, kv.Key.Item1, default);
                g.transform.localPosition = Vector3.zero;
                g.layer = kv.Key.Item2;
            }
            UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        static Material BrassMat => CasinoKit.Brass;
        static Material IronMat => RoomMat("room iron", new Rgba(0.045f, 0.04f, 0.04f), 0.5f, 0.3f);
        static Material BulbMat => RoomMat("room bulb", new Rgba(1f, 0.78f, 0.48f), 0.6f, 0f, 1.35f);

        /// <summary>A lamp over a table: a deep brass shade on a stem from the ceiling, lit glass in its mouth.</summary>
        static void Lamp(Transform m, Vec3 at)
        {
            if (_shade == null)
                _shade = ArtMesh.Lathe(new[] { new Vector2(0.36f, 0f), new Vector2(0.375f, 0.025f), new Vector2(0.35f, 0.05f), new Vector2(0.31f, 0.13f), new Vector2(0.22f, 0.21f), new Vector2(0.09f, 0.26f),
                    new Vector2(0.06f, 0.3f), new Vector2(0.075f, 0.33f), new Vector2(0.045f, 0.37f), new Vector2(0.02f, 0.39f) }, 28, "lamp shade");
            Part(m, "lamp", _shade, BrassMat, at + new Vec3(0, 0.02f, 0));
            Part(m, "lamp", RodMesh, IronMat, at + new Vec3(0, 0.38f, 0)).transform.localScale = new Vector3(0.011f, CeilH - at.Y - 0.38f, 0.011f);
            Part(m, "lamp", RodMesh, BulbMat, at + new Vec3(0, 0.005f, 0)).transform.localScale = new Vector3(0.30f, 0.02f, 0.30f);
        }

        static Mesh? _rod;
        /// <summary>A round rod: radius 1, from 0 to 1 up.</summary>
        static Mesh RodMesh => _rod != null ? _rod : _rod = ArtMesh.Lathe(new[] { new Vector2(1f, 0f), new Vector2(1f, 1f) }, 20, "rod");

        /// <summary>A small black spot, aimed: on a stem of its own, or on the Rec Room's rail.</summary>
        static void Can(Transform m, Vec3 at, Vec3 to, bool stem)
        {
            var way = Quaternion.LookRotation(to.ToUnity() - at.ToUnity(), Vector3.right) * Quaternion.Euler(90f, 0f, 0f);   // (+y: where it shines)
            var can = Part(m, "spot", RodMesh, IronMat, at);
            can.transform.localRotation = way;
            can.transform.localScale = new Vector3(0.075f, 0.2f, 0.075f);
            can.transform.localPosition -= way * new Vector3(0, 0.2f, 0);
            var eye = Part(m, "spot", RodMesh, BulbMat, at);
            eye.transform.localRotation = way;
            eye.transform.localScale = new Vector3(0.055f, 0.006f, 0.055f);
            if (stem)
                Part(m, "spot", RodMesh, IronMat, at + new Vec3(0, 0.08f, 0)).transform.localScale = new Vector3(0.012f, CeilH - at.Y - 0.08f, 0.012f);
            else
                Part(m, "spot", RodMesh, IronMat, at + new Vec3(0, 0.05f, 0)).transform.localScale = new Vector3(0.012f, 0.22f, 0.012f);
        }

        /// <summary>The Rec Room's rail over the middle, on four rods.</summary>
        static void LampRail(Transform m)
        {
            var r = Part(m, "rail", RodMesh, BrassMat, new Vec3(RailX, RailY + 0.28f, RailZ0));
            r.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // (+y to Unity's -z: Godot's +z)
            r.transform.localScale = new Vector3(0.028f, RailZ1 - RailZ0, 0.028f);
            for (int i = 0; i < 4; i++)
                Part(m, "rail", RodMesh, IronMat, new Vec3(RailX, RailY + 0.28f, RailZ0 + 0.4f + i * (RailZ1 - RailZ0 - 0.8f) / 3f)).transform.localScale = new Vector3(0.012f, CeilH - RailY - 0.28f, 0.012f);
        }

        // ------------------------------------------------------------------ what's drawn, in pieces

        /// <summary>A solid box of the room (on every peer). What's seen of it is CasinoRoom.Panels.cs's.</summary>
        static GameObject Solid(Transform m, Vec3 size, Vec3 pos, Rgba col)
        {
            var g = Bld.Box(m, size, pos, col);
            if (Bld.Draws)
                g.GetComponent<Renderer>().enabled = false;
            return g;
        }

        static int Cuts(float len) => len <= PieceM ? 1 : (int)MathF.Ceiling(len / PieceM);
    }
}
