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
    ///   light fronts and faces too; sconces; hidden lights on the cornice, up the walls;
    /// - what's drawn is cut into pieces of <see cref="PieceM"/> m (<see cref="Solid"/>), each with its own eight; the colliders stay the boxes they were.
    /// Nothing here reaches THE LOUNGE: a light either ends at the main room's east wall or lights that wall alone (<see cref="WallLayer"/>).
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>The main room's east wall has a layer of its own: its sconces light that alone, THE LOUNGE is right behind it.</summary>
        const int WallLayer = 23;

        /// <summary>How long a drawn piece of floor, wall or ceiling is at most (m).</summary>
        public const float PieceM = 3.1f;

        static readonly Rgba Amber = new Rgba(1f, 0.70f, 0.40f), Warm = new Rgba(1f, 0.80f, 0.58f), Rose = new Rgba(1f, 0.55f, 0.62f), Ember = new Rgba(1f, 0.50f, 0.24f);

        /// <summary>A light: a pool from At onto To (Angle wide, B bright where it lands), or with no angle a glow round At (B its energy).</summary>
        readonly struct Pool
        {
            public readonly Vec3 At, To;
            public readonly float Angle, B, Range;
            public readonly Rgba Col;
            /// <summary>Lights the east wall only (it stands in front of THE LOUNGE, which must not get any); its lamp isn't seen.</summary>
            public readonly bool WallOnly, Hidden;
            public Pool(Vec3 at, Vec3 to, float angle, float b, Rgba col, float range = 0f, bool wallOnly = false, bool hidden = false)
            {
                At = at; To = to; Angle = angle; B = b; Col = col; Range = range; WallOnly = wallOnly; Hidden = hidden;
            }
            /// <summary>Straight down onto a table's height.</summary>
            public static Pool Down(float x, float y, float z, float angle, float b, Rgba col) => new Pool(new Vec3(x, y, z), new Vec3(x, 0.8f, z), angle, b, col);
            public static Pool Glow(float x, float y, float z, float energy, float range, Rgba col) => new Pool(new Vec3(x, y, z), default, 0f, energy, col, range);
            /// <summary>A lamp whose bulb shines all round.</summary>
            public static Pool Bulb(float x, float z, float range) => new Pool(new Vec3(x, LampY, z), default, 0f, 26f, Amber, range);
            /// <summary>A sconce on a wall (the wall's point, the yaw that faces it into the room: Build.Model's) and its light.</summary>
            public static Pool Sconce(float x, float z, float yaw, bool wallOnly = false) => new Pool(new Vec3(x, SconceY, z), new Vec3(-MathF.Sin(yaw * MathF.PI / 180f), 0, -MathF.Cos(yaw * MathF.PI / 180f)), -1f, 6.5f, Ember, 5f, wallOnly);
            /// <summary>A hidden light on the cornice, washing the wall over it (the wall's point, the way into the room).</summary>
            public static Pool Up(float x, float z, float ix, float iz) => new Pool(new Vec3(x + ix * 1.5f, WallH + 0.2f, z + iz * 1.5f), new Vec3(x, 8.2f, z), 70f, 5f, Amber, 0f, x == 15f && z < 12f, true);
        }

        const float SconceY = 2.0f;

        /// <summary>The height the lamps over the tables hang at (their light's).</summary>
        const float LampY = 3.45f;

        static readonly Pool[] MainPools =
        {
            // the tables
            Pool.Down(-1.7f, LampY, 0.6f, 100f, 4.9f, Amber), Pool.Down(1.7f, LampY, 0.6f, 100f, 4.9f, Amber),   // roulette's felt
            Pool.Down(0, 4.1f, -4.6f, 100f, 5.5f, Warm),                                                       // the wheel (under the fan)
            Pool.Down(-12.0f, LampY, 3.2f, 108f, 5.5f, Amber),                                                 // hold'em
            Pool.Down(-7.4f, LampY, 7.0f, 108f, 5.5f, Amber),                                                  // blackjack
            // the walls' machines, from in front and above
            new Pool(new Vec3(-10.6f, 4.6f, -3.0f), new Vec3(-13.8f, 1.1f, -3.0f), 78f, 4.6f, Warm),              // slots
            new Pool(new Vec3(-10.6f, 4.6f, -8.0f), new Vec3(-13.8f, 1.2f, -8.6f), 70f, 2.7f, Warm),              // pachinko
            new Pool(new Vec3(-8.0f, 4.4f, -7.4f), new Vec3(-8.3f, 1.2f, -10.6f), 66f, 6.0f, Amber),             // the prize cage
            new Pool(new Vec3(-5.1f, 4.2f, -8.2f), new Vec3(-5.1f, 1.1f, -11.3f), 54f, 6.0f, Amber),             // the cashier
            new Pool(new Vec3(-1.0f, 5.0f, -7.2f), new Vec3(-1.0f, 0.8f, -10.9f), 62f, 5.0f, Rose),              // the stage
            new Pool(new Vec3(5.0f, 4.6f, -8.8f), new Vec3(5.0f, 1.8f, -11.7f), 62f, 4.5f, Warm),               // the High Rollers
            new Pool(new Vec3(11.2f, 6.8f, -6.4f), new Vec3(11.6f, 2.6f, -10.9f), 82f, 5.1f, Rose),              // the peg wall
            new Pool(new Vec3(-11.0f, 5.4f, 6.6f), new Vec3(-14.4f, 1.6f, 8.9f), 62f, 3.1f, Warm),               // the big wheel
            // the walkways
            // (bare bulbs in open shades: they light what stands round them too, the fronts of the machines and the faces)
            Pool.Bulb(-6.6f, -0.4f, 7.0f), Pool.Bulb(-5.4f, -5.6f, 6.4f), Pool.Bulb(6.6f, -3.6f, 7.0f), Pool.Bulb(6.8f, 3.2f, 7.0f), Pool.Bulb(3.4f, 9.6f, 5.5f), Pool.Bulb(-3.4f, 9.6f, 5.5f), Pool.Bulb(-10.6f, 6.2f, 5.0f),
            Pool.Down(11.6f, LampY, 7.6f, 100f, 3.1f, Amber), Pool.Down(11.4f, LampY, 0.2f, 96f, 3.1f, Amber),
            new Pool(new Vec3(0, 6.0f, 5.0f), new Vec3(0, 1.6f, 8.6f), 74f, 3.0f, Warm),                        // the stairs
            // the walls, from sconces
            Pool.Sconce(-15f, 1.0f, -90f), Pool.Sconce(-15f, 5.9f, -90f),
            Pool.Sconce(-12.6f, 12f, 0f), Pool.Sconce(-8.6f, 12f, 0f), Pool.Sconce(12.4f, 12f, 0f),
            Pool.Sconce(8.3f, -12f, 180f),
            Pool.Sconce(15f, -7.8f, 90f, true), Pool.Sconce(15f, -2.4f, 90f, true), Pool.Sconce(15f, 5.6f, 90f, true),
            // hidden on the cornice, up the walls
            Pool.Up(-10.5f, -12f, 0, 1), Pool.Up(-4.2f, -12f, 0, 1), Pool.Up(3.4f, -12f, 0, 1),
            Pool.Up(-9.5f, 12f, 0, -1), Pool.Up(0f, 12f, 0, -1), Pool.Up(12.0f, 12f, 0, -1),
            Pool.Up(-15f, -7.5f, 1, 0), Pool.Up(-15f, 0f, 1, 0), Pool.Up(-15f, 7.5f, 1, 0), Pool.Up(15f, -7.5f, -1, 0), Pool.Up(15f, -1.5f, -1, 0), Pool.Up(15f, 6.5f, -1, 0),
            // up under the ceiling
            Pool.Glow(-7.5f, 7.6f, -6.0f, 57f, 7.4f, Ember), Pool.Glow(-7.5f, 7.6f, 6.0f, 57f, 7.4f, Ember),
            Pool.Glow(7.5f, 7.6f, -4.5f, 57f, 7.4f, Ember), Pool.Glow(7.5f, 7.6f, 6.0f, 57f, 7.4f, Ember), Pool.Glow(0, 7.8f, 0, 57f, 7.4f, Ember),
            Pool.Glow(11.6f, 4.0f, -8.6f, 19f, 4.9f, new Rgba(1, 0.78f, 0.88f)),   // the peg wall, from close by
        };

        /// <summary>The Rec Room: a rail of small spots over the middle (never in front of a sign on the walls).</summary>
        const float RailX = 8.8f, RailY = 5.0f, RailZ0 = 13.6f, RailZ1 = 22.4f;

        static readonly Pool[] WingPools =
        {
            new Pool(new Vec3(RailX, RailY, 15.8f), new Vec3(3.3f, 1.3f, 15.8f), 46f, 4.2f, Warm), new Pool(new Vec3(RailX, RailY, 21.2f), new Vec3(3.3f, 1.3f, 21.2f), 46f, 4.2f, Warm),
            new Pool(new Vec3(RailX, RailY, 16.2f), new Vec3(14.4f, 1.6f, 15.8f), 48f, 2.6f, Warm), new Pool(new Vec3(RailX, RailY, 21.6f), new Vec3(14.4f, 1.3f, 21.2f), 46f, 4.2f, Warm),
            new Pool(new Vec3(RailX, RailY, 22.2f), new Vec3(8.8f, 1.4f, 26.9f), 62f, 3.9f, Rose), new Pool(new Vec3(RailX, RailY, 16.8f), new Vec3(11.4f, 1.0f, 13.6f), 46f, 4.2f, Warm),
            Pool.Glow(RailX, 3.6f, 15.2f, 16f, 7.5f, Amber), Pool.Glow(RailX, 3.6f, 20.6f, 16f, 7.5f, Amber),
            Pool.Sconce(2.6f, 17.6f, -90f), Pool.Sconce(15f, 18.5f, 90f), Pool.Sconce(4.2f, 28.4f, 0f), Pool.Sconce(13.4f, 28.4f, 0f),
            Pool.Up(2.6f, 18.5f, 1, 0), Pool.Up(2.6f, 25.5f, 1, 0), Pool.Up(15f, 19.0f, -1, 0), Pool.Up(15f, 25.5f, -1, 0), Pool.Up(8.8f, 12.4f, 0, 1), Pool.Up(5.2f, 28.4f, 0, -1), Pool.Up(12.4f, 28.4f, 0, -1),
            Pool.Glow(8.8f, 8.2f, 17.0f, 40f, 7.0f, Ember),
        };

        static readonly Pool[] BackPools =
        {
            Pool.Down(-10.9f, LampY, 16.9f, 100f, 4.9f, Amber), Pool.Down(-7.9f, LampY, 16.9f, 100f, 4.9f, Amber),   // craps
            Pool.Bulb(-4.6f, 14.8f, 6.0f), Pool.Bulb(-6.0f, 21.2f, 6.5f), Pool.Bulb(-11.8f, 21.2f, 6.5f),
            new Pool(new Vec3(-6.2f, 4.9f, 22.6f), new Vec3(-6.6f, 0.9f, 25.9f), 80f, 4.6f, Warm), new Pool(new Vec3(-11.4f, 4.9f, 22.6f), new Vec3(-11.2f, 0.9f, 25.9f), 80f, 4.6f, Warm),   // the derby
            Pool.Sconce(-15f, 19.0f, -90f), Pool.Sconce(-15f, 27.4f, -90f), Pool.Sconce(-2.6f, 19.6f, 90f), Pool.Sconce(-2.6f, 27.8f, 90f),
            Pool.Sconce(-15f, 13.8f, -90f),
            Pool.Up(-15f, 17.0f, 1, 0), Pool.Up(-15f, 25.0f, 1, 0), Pool.Up(-2.6f, 18.0f, -1, 0), Pool.Up(-2.6f, 25.5f, -1, 0), Pool.Up(-8.8f, 12.4f, 0, 1), Pool.Up(-13.0f, 30.4f, 0, -1), Pool.Up(-4.6f, 30.4f, 0, -1),
            Pool.Glow(-8.8f, 8.2f, 18.0f, 40f, 7.0f, Ember),
        };

        /// <summary>A room's lights (none where nothing draws).</summary>
        static void Pools(Transform m, Pool[] pools)
        {
            if (!Bld.Draws)
                return;
            HookBarMood();   // (the sconces' own flames, toned down as the lounge's)
            foreach (var p in pools)
            {
                if (p.Angle < 0f)
                {
                    Bld.Model(m, "lounge/sconce", C + p.At, new Vec3(0, 0.6f, 0), MathF.Atan2(-p.To.X, -p.To.Z) * 180f / MathF.PI);
                    PointLight(m, C + p.At + p.To * 0.6f + new Vec3(0, 0.35f, 0), p.Col, p.B, p.Range, true, p.WallOnly ? 1 << WallLayer : -1);
                    continue;
                }
                if (p.Angle == 0f)
                {
                    PointLight(m, C + p.At - new Vec3(0, p.At.Y == LampY ? 0.7f : 0f, 0), p.Col, p.B, p.Range, true);
                    if (p.At.Y == LampY)
                        Lamp(m, p.At);
                    continue;
                }
                var g = new GameObject("pool");
                g.transform.SetParent(m, false);
                g.transform.localPosition = (C + p.At).ToUnity();
                var way = p.To.ToUnity() - p.At.ToUnity();
                g.transform.localRotation = Quaternion.LookRotation(way, Mathf.Abs(way.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
                var l = g.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = p.Col.ToUnity();
                l.intensity = p.B * way.sqrMagnitude;
                l.range = p.Range > 0f ? p.Range : way.magnitude * 1.7f + 0.8f;
                l.spotAngle = p.Angle;
                l.innerSpotAngle = p.Angle * 0.35f;   // (a soft edge)
                l.shadows = LightShadows.None;
                l.cullingMask = p.WallOnly ? 1 << WallLayer : ~(1 << PlanarMirror.HiddenLayer);   // (not on the lamps themselves, a hand away: they'd burn white)
                if (p.At.Y == LampY)
                    Lamp(m, p.At);
                else if (!p.Hidden && p.At != FanLight && p.At != StairLight)
                    Can(m, p.At, p.To, p.At.X != RailX);
            }
        }

        static readonly Vec3 FanLight = new Vec3(0, 4.1f, -4.6f), StairLight = new Vec3(0, 6.0f, 5.0f);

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

        static Material BrassMat => RoomMat("room brass", new Rgba(0.62f, 0.43f, 0.18f), 0.34f, 0.55f);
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

        /// <summary>A solid box of the room (on every peer), drawn in pieces of <see cref="PieceM"/> m so that each gets its own lights.</summary>
        static GameObject Solid(Transform m, Vec3 size, Vec3 pos, Rgba col, int layer = 0)
        {
            var g = Bld.Box(m, size, pos, col);
            if (!Bld.Draws)
                return g;
            g.GetComponent<Renderer>().enabled = false;
            Cut(m, size, pos, col, layer);
            return g;
        }

        /// <summary>A long drawn box (a rail, a border, a beam, a wall) in pieces of <see cref="PieceM"/> m; no collider.</summary>
        static void Cut(Transform m, Vec3 size, Vec3 pos, Rgba col, int layer = 0)
        {
            if (!Bld.Draws)
                return;
            int nx = Cuts(size.X), ny = size.Y > 1.5f ? Cuts(size.Y) : 1, nz = Cuts(size.Z);
            var one = new Vec3(size.X / nx, size.Y / ny, size.Z / nz);
            for (int x = 0; x < nx; x++)
                for (int y = 0; y < ny; y++)
                    for (int z = 0; z < nz; z++)
                    {
                        var p = VBox(m, one, pos - size * 0.5f + new Vec3(one.X * (x + 0.5f), one.Y * (y + 0.5f), one.Z * (z + 0.5f)), col);
                        if (p == null)
                            continue;
                        p.GetComponent<MeshFilter>().sharedMesh = CubeMesh();   // (no chamfer: the cuts don't show)
                        p.layer = layer;
                    }
        }

        static int Cuts(float len) => len <= PieceM ? 1 : (int)MathF.Ceiling(len / PieceM);

        static Mesh? _cube;
        static Mesh CubeMesh()
        {
            if (_cube != null)
                return _cube;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = g.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(g);
            return _cube;
        }
    }
}
