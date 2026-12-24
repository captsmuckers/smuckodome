using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.PatioPanic;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using R = SmuckoDome.Core.Modes.PatioPanic.PatioRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.PatioPanic
{
    /// <summary>
    /// games/patio_panic/game.gd on RoundModeBase (port/PHASE4.md P4-PP-02..07). The rules are Core PatioRules (cards
    /// 82/83); this class builds the pool yard, keeps the board and flag entities (kinematic, re-spawned on every reskin
    /// and call), poses the boards from their state (shake / fall / rise), tints shaking boards through net_flags, feeds
    /// the rules the bodies and applies their calls (respawn, say, sfx, flags, reskin, imp, end), drives its lab bots,
    /// and runs the game's labs (pp_call, pp_judge, pp_shove, pp_match, pp_big, pp_overtime; Lab = Net.lab).
    /// The pure board/flag part lists and poses (P4-PP-01) live here, engine side.
    /// TODO-L2: real models (lounge chairs, scenery houses/trees/bushes are placeholder primitives), board text,
    /// unstuck_point (needs ModeBase.SafeSpot).
    /// </summary>
    public sealed class PatioPanicMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "patio_panic",
            Name = "PATIO PANIC",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Stand on the colour that's called. Everything else drops into the pool. Last one dry wins the round.",
                How = new[]
                {
                    "Watch the corner flags (a colour and its shape) and get onto a board of that colour before the rest drop.",
                    "{slap} gives a light bump: nudge someone off the safe board. {sprint} when the safe colour is far away.",
                    GdFormat.F("Calls come faster; from %d s only two boards of the called colour are left.", (long)R.SqueezeAt),
                    "Best of 3. At the buzzer: one safe board per call until one of you is dry.",
                },
                Tip = "There's always room on the blue boards. Until you get there.",
                Team = "Free-for-all",
            },
            ShotCam = "0,15,15,0,-1,0",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "pp_call", "pp_match", "pp_shove", "pp_judge", "pp_overtime", "pp_big", "patio_panic_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        // game.gd:72-75 (the colours; the names are Core ColNames)
        static readonly Rgba[] Cols =
        {
            new Rgba(0.92f, 0.2f, 0.18f), new Rgba(0.2f, 0.45f, 0.98f), new Rgba(0.25f, 0.78f, 0.3f),
            new Rgba(0.62f, 0.3f, 0.88f), new Rgba(1.0f, 0.45f, 0.72f), new Rgba(0.96f, 0.96f, 0.93f),
        };
        static readonly Rgba IdleFlag = new Rgba(0.3f, 0.3f, 0.32f);   // game.gd:82
        static readonly string[] Houses = { "building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
            "building-type-f", "building-type-h", "building-type-j", "building-type-k", "building-type-n", "building-type-o",
            "building-type-s", "building-type-t", "building-type-u" };   // build.gd:316-318
        const int TreeKinds = 6, BushKinds = 6;   // build.gd:319-320 (sizes only: the models are placeholders)

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;

        public readonly PpState S = new PpState();
        readonly PpRoster _roster = new PpRoster();
        readonly Dictionary<int, (Vec3 Vel, double Knocked)> _synced = new Dictionary<int, (Vec3, double)>();
        /// <summary>The board entities (tiles), one per board, and the 4 corner flags.</summary>
        public readonly List<IEntity?> Tiles = new List<IEntity?>();
        public readonly List<IEntity?> Flags = new List<IEntity?>();
        public readonly List<int> MyBots = new List<int>();
        /// <summary>Labs: the biggest deck dealt this match (round 1 has everyone; later rounds may be smaller).</summary>
        public int MaxGrid;
        double _bt;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        int _labA = -1, _labB = -1;
        InputFrame? _labInp;
        readonly List<double> _roundLens = new List<double>();
        readonly List<long> _timeouts = new List<long>();
        bool _endedInOt;
        double _otLen;

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            CamDist = 13.0;
            CamPitch = -42.0;
            SpawnCenter = new Vec3(0, 1.0f, 0);
            KillY = R.KillY;
        }

        // ------------------------------------------------------------------ level (every peer)

        /// <summary>game.gd:142-192 build_static.</summary>
        public override void BuildStatic()
        {
            WallIn(new Vec3(-60, -8, -60), new Vec3(60, 0, 60), 55.0);   // hard walls; the pool stays inside
            float ph = (float)R.PoolH;
            float outer = ph + 0.8f;
            float yard = 60f;
            var t = transform;
            Build.Box(t, new Vec3(yard * 2, 1, yard - outer), new Vec3(0, -0.5f, -(outer + (yard - outer) * 0.5f)), Grass);
            Build.Box(t, new Vec3(yard * 2, 1, yard - outer), new Vec3(0, -0.5f, outer + (yard - outer) * 0.5f), Grass);
            Build.Box(t, new Vec3(yard - outer, 1, outer * 2), new Vec3(-(outer + (yard - outer) * 0.5f), -0.5f, 0), Grass);
            Build.Box(t, new Vec3(yard - outer, 1, outer * 2), new Vec3(outer + (yard - outer) * 0.5f, -0.5f, 0), Grass);
            var stone = new Rgba(0.85f, 0.82f, 0.75f);
            foreach (float s in new[] { -1f, 1f })
            {
                Build.Box(t, new Vec3(outer * 2, 0.3f, 0.8f), new Vec3(0, -0.12f, s * (ph + 0.4f)), stone);
                Build.Box(t, new Vec3(0.8f, 0.3f, ph * 2), new Vec3(s * (ph + 0.4f), -0.12f, 0), stone);
            }
            Scenery();
            // The pool: tiled basin, see-through water (no collider), floor.
            float fy = (float)R.FloorY, wy = (float)R.WaterY;
            var tileC = new Rgba(0.55f, 0.8f, 0.9f);
            Build.Box(t, new Vec3(ph * 2, 0.4f, ph * 2), new Vec3(0, fy - 0.2f, 0), tileC);
            foreach (float s in new[] { -1f, 1f })
            {
                Build.Box(t, new Vec3(ph * 2, -fy, 0.2f), new Vec3(0, fy * 0.5f, s * (ph + 0.1f)), tileC, Vec3.Zero, false);
                Build.Box(t, new Vec3(0.2f, -fy, ph * 2), new Vec3(s * (ph + 0.1f), fy * 0.5f, 0), tileC, Vec3.Zero, false);
            }
            Build.Box(t, new Vec3(ph * 2, wy - fy, ph * 2), new Vec3(0, (wy + fy) * 0.5f, 0), new Rgba(0.35f, 0.7f, 1.0f, 0.55f), Vec3.Zero, false).name = "water";
            // Deck posts standing in the water (looks only).
            foreach (float x in new[] { -4f, 0f, 4f })
                foreach (float z in new[] { -4f, 0f, 4f })
                    Build.Cyl(t, 0.12, -fy - 0.3, new Vec3(x, (fy - 0.3f) * 0.5f, z), Wood, Vec3.Zero, false);
            // Invisible rim wall: the soaked can't get back on, the living can't hop out.
            foreach (float s in new[] { -1f, 1f })
            {
                Build.Collider(t, new Vec3(ph * 2 + 1.0f, 8.0f, 0.4f), new Vec3(0, 0.8f, s * (ph + 0.25f))).name = "rim";
                Build.Collider(t, new Vec3(0.4f, 8.0f, ph * 2 + 1.0f), new Vec3(s * (ph + 0.25f), 0.8f, 0)).name = "rim";
            }
            // Corner flagpoles (the flags are kinematic, they show the call).
            foreach (var c in FlagSpots())
            {
                Build.Cyl(t, 0.09, 5.0, new Vec3(c.X, 2.5f, c.Z), new Rgba(0.9f, 0.9f, 0.92f));
                Build.Cyl(t, 0.14, 0.14, new Vec3(c.X, 5.07f, c.Z), new Rgba(0.95f, 0.75f, 0.2f), Vec3.Zero, false);
            }
            // Dad's lifeguard chair at the north end.
            var lg = new Vec3(0, 0, -(ph + 2.2f));
            var white = new Rgba(0.96f, 0.96f, 0.96f);
            var red = new Rgba(0.9f, 0.25f, 0.2f);
            foreach (float x in new[] { -0.6f, 0.6f })
                foreach (float z in new[] { -0.4f, 0.4f })
                    Build.Box(t, new Vec3(0.12f, 2.4f, 0.12f), lg + new Vec3(x, 1.2f, z), white);
            Build.Box(t, new Vec3(1.5f, 0.12f, 1.0f), lg + new Vec3(0, 2.4f, 0), red);
            Build.Box(t, new Vec3(1.5f, 1.0f, 0.1f), lg + new Vec3(0, 2.95f, -0.45f), red);
            for (int k = 0; k < 4; k++)
                Build.Box(t, new Vec3(1.3f, 0.06f, 0.12f), lg + new Vec3(0, 0.45f + k * 0.5f, 0.55f), white);
            Build.Board(t, "PATIO PANIC", lg + new Vec3(-4.5f, 0, 0.5f), 0.0, 56);
            Build.Board(t, "NO RUNNING", lg + new Vec3(4.5f, 0, 0.5f), 0.0, 40);
            // The lounge where the soaked drip dry.
            var lounge = R.Lounge;
            Build.Box(t, new Vec3(12, 0.25f, 3.6f), lounge + new Vec3(0, 0.12f, 0.6f), Wood);
            Build.Board(t, "DRIP DRY", lounge + new Vec3(0, 0.25f, 2.3f), 0.0, 40);
            foreach (float x in new[] { -4.5f, -1.5f, 1.5f, 4.5f })
                if (Build.Model(t, "furniture/loungeChair", lounge + new Vec3(x, 0.25f, 1.2f), new Vec3(0.9f, 0, 0), 180.0) == null && Build.Draws)
                    Build.Box(t, new Vec3(0.8f, 0.35f, 1.9f), lounge + new Vec3(x, 0.42f, 1.2f), White, Vec3.Zero, false);   // placeholder chair
        }

        /// <summary>game.gd:195-214 _scenery: houses, trees and bushes round the yard from a seeded RNG (seed 11), client
        /// only. The models are placeholder boxes / cylinders until the art pass; every RNG draw is kept in order.</summary>
        void Scenery()
        {
            if (Game.Roster.Dedicated || !Build.Draws)
                return;
            var rng = new GodotRng(11);
            var t = transform;
            var sides = new (Vec3 O, Vec3 Along, float Yaw)[]
            {
                (new Vec3(0, 0, -1), new Vec3(1, 0, 0), 0f), (new Vec3(-1, 0, 0), new Vec3(0, 0, 1), 90f), (new Vec3(1, 0, 0), new Vec3(0, 0, 1), -90f),
            };
            foreach (var sd in sides)
            {
                float tt = -32f;
                while (tt <= 32f)
                {
                    if (rng.Randf() < 0.85f)
                    {
                        rng.Randi();   // the house kind (Houses[randi() % size])
                        float w = rng.RandfRange(11, 14);
                        var at = sd.O * 30f + sd.Along * tt;
                        Build.Box(t, new Vec3(w, w * 0.55f, w * 0.7f), at + new Vec3(0, w * 0.275f, 0), new Rgba(0.72f, 0.7f, 0.66f), new Vec3(0, sd.Yaw, 0), false);
                    }
                    rng.Randi();   // tree kind
                    var tp = sd.O * 19f + sd.Along * (tt + 8f + rng.RandfRange(-2, 2));
                    float th = rng.RandfRange(5f, 8f);
                    rng.Randf();   // yaw
                    Build.Cyl(t, th * 0.3, th, tp + new Vec3(0, th * 0.5f, 0), new Rgba(0.3f, 0.55f, 0.3f), Vec3.Zero, false);
                    for (int k = 0; k < 2; k++)
                    {
                        rng.Randi();   // bush kind
                        float r = rng.RandfRange(12.5f, 14.5f);
                        var bp = sd.O * r + sd.Along * (tt + rng.RandfRange(-6, 6));
                        float bh = rng.RandfRange(0.6f, 1.3f);
                        rng.Randf();
                        Build.Cyl(t, bh * 0.6, bh, bp + new Vec3(0, bh * 0.5f, 0), new Rgba(0.28f, 0.5f, 0.25f), Vec3.Zero, false);
                    }
                    tt += 16f;
                }
            }
        }

        /// <summary>mode.gd:225-242 wall_in (barriers: player-only walls) round lo..hi.</summary>
        new void WallIn(Vec3 lo, Vec3 hi, double height = 45.0, bool floor = false, bool solid = false)
        {
            float th = 1f;
            var c = (lo + hi) * 0.5f;
            float sx = hi.X - lo.X, sz = hi.Z - lo.Z;
            float y = lo.Y + (float)height * 0.5f;
            for (int k = 0; k < 4; k++)
            {
                bool alongX = k < 2;
                float s = k % 2 == 0 ? -1f : 1f;
                var size = alongX ? new Vec3(sx + 2f * th, (float)height, th) : new Vec3(th, (float)height, sz + 2f * th);
                var pos = alongX ? new Vec3(c.X, y, c.Z + s * (sz * 0.5f + th * 0.5f)) : new Vec3(c.X + s * (sx * 0.5f + th * 0.5f), y, c.Z);
                if (solid) Build.Collider(transform, size, pos);
                else Build.Barrier(transform, size, pos);
            }
            if (floor)
                Build.Collider(transform, new Vec3(sx, 1f, sz), new Vec3(c.X, lo.Y - 0.5f, c.Z));
            PlayAreas.Add(new Aabb(lo, new Vec3(sx, (float)height, sz)));
        }

        /// <summary>game.gd:217-222 _flag_spots.</summary>
        public static Vec3[] FlagSpots()
        {
            float c = (float)R.PoolH + 1.2f;
            return new[] { new Vec3(-c, 0, -c), new Vec3(c, 0, -c), new Vec3(-c, 0, c), new Vec3(c, 0, c) };
        }

        // ------------------------------------------------------------------ board and flag parts (P4-PP-01)

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> L(Vec3 v) => L(v.X, v.Y, v.Z);
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B, c.A);

        /// <summary>One part before it becomes a spawn-data dict (offset kept as a vector for the flag's back copy).</summary>
        sealed class Part
        {
            public string Shape = "box";
            public Vec3 Size;
            public double Radius, Height;
            public Vec3 Offset, Rot;
            public Rgba Color;
            public bool NoCol;

            public GdDict<string, object?> Dict()
            {
                var d = new GdDict<string, object?>();
                if (Shape != "box")
                {
                    d["shape"] = Shape;
                    d["radius"] = Radius;
                    d["height"] = Height;
                }
                else
                    d["size"] = L(Size);
                d["offset"] = L(Offset);
                if (Rot != Vec3.Zero)
                    d["rot"] = L(Rot);
                d["color"] = C(Color);
                if (NoCol)
                    d["nocol"] = true;
                return d;
            }
        }

        /// <summary>game.gd:257-261 _board_parts: the board (solid) and its colour's shape on top.</summary>
        public static List<object?> BoardParts(int ci)
        {
            var parts = new List<object?>
            {
                new GdDict<string, object?> { ["size"] = L(R.T - 0.08, R.BoardH, R.T - 0.08), ["color"] = C(Cols[ci]) },
            };
            foreach (var p in ShapeParts(ci, new Vec3(0, (float)(R.BoardH * 0.5 + 0.006), 0), false, 1.0))
                parts.Add(p.Dict());
            return parts;
        }

        /// <summary>game.gd:264-304 _shape_parts: the colour's shape as flat parts, lying on a board (vertical false)
        /// or standing on a flag (true, both faces). Ink: the colour much darker (light grey on the white).</summary>
        static List<Part> ShapeParts(int ci, Vec3 at, bool vertical, double k)
        {
            var c = Cols[ci];
            var ink = ci != 5 ? c.Darkened(0.55) : new Rgba(0.45f, 0.47f, 0.5f);
            const float th = 0.012f;
            var outl = new List<Part>();
            Part Flat(double sx, double sz, Vec3 off, float turn) => vertical
                ? new Part { Size = new Vec3((float)sx, (float)sz, th), Offset = at + new Vec3(off.X, -off.Z, 0), Rot = new Vec3(0, 0, turn), Color = ink, NoCol = true }
                : new Part { Size = new Vec3((float)sx, th, (float)sz), Offset = at + off, Rot = new Vec3(0, turn, 0), Color = ink, NoCol = true };
            Part Disc(double r, Rgba col, float lift) => vertical
                ? new Part { Shape = "cyl", Radius = r, Height = th, Offset = at + new Vec3(0, 0, lift), Rot = new Vec3(90, 0, 0), Color = col, NoCol = true }
                : new Part { Shape = "cyl", Radius = r, Height = th, Offset = at + new Vec3(0, lift, 0), Color = col, NoCol = true };
            float kk = (float)k;
            switch (R.Shapes[ci % R.Shapes.Length])
            {
                case "circle":
                    outl.Add(Disc(0.45 * k, ink, 0f));
                    break;
                case "square":
                    outl.Add(Flat(0.8 * k, 0.8 * k, Vec3.Zero, 0f));
                    break;
                case "plus":
                    outl.Add(Flat(0.95 * k, 0.26 * k, Vec3.Zero, 0f));
                    outl.Add(Flat(0.26 * k, 0.95 * k, Vec3.Zero, 0f));
                    break;
                case "diamond":
                    outl.Add(Flat(0.66 * k, 0.66 * k, Vec3.Zero, 45f));
                    break;
                case "ring":
                    outl.Add(Disc(0.48 * k, ink, 0f));
                    outl.Add(Disc(0.28 * k, c, th * 0.6f));
                    break;
                case "bars":
                    outl.Add(Flat(0.9 * k, 0.2 * k, new Vec3(0, 0, -0.22f * kk), 0f));
                    outl.Add(Flat(0.9 * k, 0.2 * k, new Vec3(0, 0, 0.22f * kk), 0f));
                    break;
            }
            if (vertical)
            {
                // the same shape on the back of the flag
                var back = new List<Part>();
                foreach (var pt in outl)
                {
                    var o = pt.Offset;
                    back.Add(new Part { Shape = pt.Shape, Size = pt.Size, Radius = pt.Radius, Height = pt.Height, Rot = pt.Rot, Color = pt.Color, NoCol = pt.NoCol,
                        Offset = new Vec3(o.X, o.Y, at.Z - (o.Z - at.Z) - 0.1f) });
                }
                outl.AddRange(back);
            }
            return outl;
        }

        /// <summary>game.gd:377-390 _set_flags: the 4 corner flags (re-spawned) in the call's colour and shape, or idle grey.</summary>
        void SetFlags(int ci)
        {
            foreach (var e in Flags)
                if (e != null && e.Valid)
                    Game.Despawn(e.Eid);
            Flags.Clear();
            var c = ci < 0 ? IdleFlag : Cols[ci];
            foreach (var s in FlagSpots())
            {
                float yaw = (float)Math.Atan2(-s.X, -s.Z);   // the flag faces the pool
                var parts = new List<object?>
                {
                    new GdDict<string, object?> { ["size"] = L(2.2, 1.4, 0.08), ["offset"] = L(1.15, 0, 0), ["color"] = C(c), ["nocol"] = true },
                };
                if (ci >= 0)
                    foreach (var p in ShapeParts(ci, new Vec3(1.15f, 0, 0.05f), true, 1.15))
                        parts.Add(p.Dict());
                Flags.Add(Spawn(new Vec3(s.X, 4.3f, s.Z), Quat.CreateFromAxisAngle(Vec3.UnitY, yaw), parts));
            }
        }

        IEntity Spawn(Vec3 pos, Quat rot, List<object?> parts)
        {
            var e = ((GameSession)Game).SpawnAt("kinematic", pos, rot, new GdDict<string, object?> { ["parts"] = parts });
            e.NetFlags = 0;
            return e;
        }

        /// <summary>game.gd:578-609 _tiles_tick, the pose part: where board i is drawn for its state (a rattle, or a slow sink and
        /// lean; the fall, the rise; up = its place). Null = state 3 (it waits under the water where it was reskinned).</summary>
        public static (Vec3 Pos, Quat Rot)? BoardPose(PpState s, int i, double bt)
        {
            var bp = R.TilePos(s.Grid, i);
            double tt = s.TT[i];
            switch (s.TState[i])
            {
                case 1:
                {
                    double k = GdMath.Clamp(tt / R.WarnTime(s.Calls), 0.0, 1.0);
                    if (!SmuckoDome.Game.Feel.Flashing.Reduced)
                    {
                        var jit = new Vec3((float)Math.Sin(bt * 57.0 + i * 1.3), 0, (float)Math.Cos(bt * 49.0 + i * 2.1)) * (float)(0.02 + 0.05 * k);
                        var rattle = Quat.CreateFromYawPitchRoll(0f, (float)(Math.Sin(bt * 41.0 + i) * 0.05 * k), (float)(Math.Cos(bt * 37.0 + i) * 0.05 * k));
                        return (bp + jit + GdVec.Down * (float)(0.08 * k), rattle);
                    }
                    // (Reduce flashing, the host's: it sinks and leans over once, slowly; it doesn't rattle)
                    var tilt = Quat.CreateFromYawPitchRoll(0f, (float)(0.06 * k), (float)((i % 2 == 0 ? 0.05 : -0.05) * k));
                    return (bp + GdVec.Down * (float)(0.08 * k), tilt);
                }
                case 2:
                {
                    double y = bp.Y - 0.08 - 0.5 * R.FallG * tt * tt;
                    return (new Vec3(bp.X, (float)Math.Max(y, R.DownY), bp.Z), Quat.CreateFromYawPitchRoll(0f, (float)(0.15 * tt), (float)(0.1 * tt)));
                }
                case 3:
                    return null;
                case 4:
                {
                    double k = GdMath.SmoothStep(0.0, 1.0, GdMath.Clamp(tt / R.Rise, 0.0, 1.0));
                    return (new Vec3(bp.X, (float)GdMath.Lerp(R.DownY, bp.Y, k), bp.Z), Quat.Identity);
                }
                default:
                    return (bp, Quat.Identity);
            }
        }

        /// <summary>Every server tick after the rules: each board entity to its pose, its net_flags to Lit (_flag :626-634).</summary>
        void PoseBoards()
        {
            for (int i = 0; i < Tiles.Count && i < S.TState.Count; i++)
            {
                var e = Tiles[i];
                if (e == null || !e.Valid)
                    continue;
                var pose = BoardPose(S, i, _bt);
                if (pose.HasValue)
                {
                    e.Position = pose.Value.Pos;
                    e.Rotation = pose.Value.Rot;
                }
                // FOR A PUBLIC RELEASE: many boards blink here up to 7 times a second, a large part of the picture. A player with Reduce flashing sees one steady tint (KinematicBody).
                int lit = S.Lit[i];
                if (e.NetFlags != lit)
                    e.NetFlags = lit;
            }
        }

        // ------------------------------------------------------------------ rules wiring (server)

        string PhaseName => Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";

        /// <summary>The rules' view of the round: everyone, the bodies (now), the roster names.</summary>
        PpRoster Sync()
        {
            _roster.Everyone = Everyone();
            _roster.Bodies.Clear();
            _synced.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null || !p.Valid) continue;
                var v = p.Velocity;
                _roster.Bodies[kv.Key] = new PpBody
                {
                    Pid = kv.Key, PName = p.PName, Pos = p.Position, Vel = v, Facing = p.Facing,
                    Knocked = p.Knocked, Eliminated = p.Eliminated, SlapCd = p.SlapCooldown,
                };
                _synced[kv.Key] = (v, p.Knocked);
            }
            _roster.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _roster.Names[kv.Key] = kv.Value.Name;
            return _roster;
        }

        /// <summary>Write the bodies back (eliminated, a bump's velocity / knock) and do the logged calls in order.</summary>
        void Apply()
        {
            foreach (var b in _roster.Bodies.Values())
            {
                if (!Game.PlayersByPeer.TryGetValue(b.Pid, out var p) || p == null || !p.Valid)
                    continue;
                p.Eliminated = b.Eliminated;
                if (_synced.TryGetValue(b.Pid, out var was))
                {
                    if (b.Vel != was.Vel) p.Velocity = b.Vel;
                    if (b.Knocked != was.Knocked) p.Knocked = b.Knocked;
                }
            }
            _synced.Clear();
            if (S.Log.Count == 0)
                return;
            var log = new List<PpCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "respawn":
                        if (p != null && p.Valid) Respawn(p, c.V);
                        if (p != null && p.Valid) p.Eliminated = true;   // _to_lounge
                        break;
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "sfx":
                        Game.Sfx("creak", new Vec3(0, 0.3f, 0), 1.6, c.X);
                        break;
                    case "flags":
                        SetFlags(c.A);
                        break;
                    case "reskin":
                        while (Tiles.Count <= c.A) Tiles.Add(null);
                        if (Tiles[c.A] is IEntity old && old.Valid)
                            Game.Despawn(old.Eid);
                        Tiles[c.A] = Spawn(c.V, Quat.Identity, BoardParts(c.B));
                        break;
                    case "imp":
                        if (p != null && p.Valid) p.ApplyCentralImpulse(c.V * p.Mass);
                        break;
                    case "end":
                        if (Phase == RoundPhase.Play)
                        {
                            _endedInOt = Overtime;
                            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
                            _roundLens.Add(Math.Round(S.Clock, 1));
                        }
                        EndRound(c.W ?? new List<int>());
                        break;
                }
            }
        }

        /// <summary>game.gd:1084-1095 unstuck_point: out: the lounge; else the six nearest boards still up (else the round default).</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (S.Out.Has(p.PeerId) || p.Eliminated)
                return SafeSpot(p, new List<Vec3> { R.Lounge + new Vec3(0, 1.4f, 0.3f), R.Lounge + new Vec3(2, 1.4f, 0.3f) });
            var up = new List<Vec3>();
            for (int i = 0; i < Tiles.Count && i < S.TState.Count; i++)
                if (S.TState[i] == 0)
                    up.Add(R.TilePos(S.Grid, i) + Vec3.UnitY);
            if (up.Count == 0)
                return base.UnstuckPoint(p);
            var here = p.Position;
            GdSort.Custom(up, (x, y) => Vec3.Distance(x, here) < Vec3.Distance(y, here));
            return SafeSpot(p, up.GetRange(0, Math.Min(6, up.Count)));
        }

        public override Vec3 RoundSpawn(int pid, int i)
            => R.RoundSpawn(i, Everyone().Count, R.Headcount(SuddenDeath, RoundN, Everyone().Count, Game.Roster.Players.Count));
        public override Vec3? BenchSpot(IPlayer p) => R.LoungeSpot(Game.Rng);
        public override Vec3 OvertimeCenter() => R.OvertimeCenter(S);
        public override List<int> AliveIds() => R.AliveIds(S, Sync());
        public override List<int> TimeoutWinners()
        {
            var a = R.AliveIds(S, Sync());
            _timeouts.Add(a.Count);
            return a;   // 2+ dry: overtime (never a shared round)
        }
        public override bool OvertimeBegin(List<int> tied) => R.OvertimeBegin(S);
        public override List<string> RoundLines() => new List<string>();   // the flags and the big call say it
        public override string PromptFor(IPlayer p) => (p.NetFlags & 8) != 0 ? "OUT" : "";

        /// <summary>game.gd:705-711: in the water = muffled.</summary>
        public override string VoiceFx(int pid)
        {
            if (Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid && R.InWater(p.Position))
                return "muffled";
            return base.VoiceFx(pid);
        }

        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            var surv = new GdDict<int, double>();
            foreach (var kv in S.Survived)
                surv[kv.Key] = kv.Value;
            Award(lines, S.ShovesIn, "Deck bully: %s (%d people shoved in the pool)");
            Award(lines, surv, "Board certified: %s (%d calls survived)");
            Award(lines, S.FirstIn, "First in the pool: %s (%d times)", AwardKind.Shame);
            return lines;
        }

        /// <summary>game.gd:1098-1105 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p)
        {
            if (S.Out.Has(p.PeerId) || p.Eliminated)
                return "";
            if (S.Pending.Has(p.PeerId))
                return "Too late: you're going in the pool!";
            if (Phase == RoundPhase.Play && S.Cyc != "calm")
                return "Not while the boards are moving!";
            return "";
        }

        public override void SetupRound(int n)
        {
            string lab = Lab;
            if (n == 1 && MyBots.Count == 0)
            {
                if (lab == "pp_match") SpawnMyBots(7);
                else if (lab == "pp_call" || lab == "pp_shove" || lab == "pp_judge") SpawnMyBots(1);
                else if (lab == "pp_overtime") { SpawnMyBots(2); RoundTime = 6.0; }   // the buzzer before the first drop
                else if (lab == "pp_big") SpawnMyBots(15);   // 16 players: the lobby cap
            }
            foreach (var e in Tiles)
                if (e != null && e.Valid) Game.Despawn(e.Eid);
            foreach (var e in Flags)
                if (e != null && e.Valid) Game.Despawn(e.Eid);
            Tiles.Clear();
            Flags.Clear();
            R.SetupRound(S, Sync(), n, SuddenDeath, Game.Roster.Players.Count, Game.Rng);
            MaxGrid = Math.Max(MaxGrid, S.Grid);
            for (int i = 0; i < S.Grid * S.Grid; i++)
                Tiles.Add(Spawn(R.TilePos(S.Grid, i), Quat.Identity, BoardParts(S.TCol[i])));
            Apply();
            if (lab == "pp_call" || lab == "pp_judge")
            {
                RoundTime = 999.0;
                _labA = S.Grid + 1;
                for (int i = 0; i < Tiles.Count; i++)
                {
                    float d = R.TilePos(S.Grid, i).DistanceTo(R.TilePos(S.Grid, _labA));
                    if (S.TCol[i] != S.TCol[_labA] && d > 2.5 * R.T)
                    {
                        _labB = i;
                        break;
                    }
                }
                S.CycT = 3.0;   // the host and the bot are placed on their boards when the round starts (round_tick)
            }
            if (lab == "pp_shove")
            {
                RoundTime = 999.0;
                S.CycT = 999.0;   // no calls: the deck stays up while we measure bumps
            }
            PoseBoards();
        }

        void SpawnMyBots(int count)
        {
            var gs = (GameSession)Game;
            for (int k = 0; k < count; k++)
            {
                int pid = 950 + k;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                d["peer"] = (long)pid;
                d["name"] = R.BotNames[k];
                d["color"] = PlayerBody.ColorData(Rgba.FromHsv(GdMath.FMod(k * 0.14 + 0.05, 1.0), 0.65, 0.95));
                var p = gs.SpawnAt("player", RoundSpawn(pid, k + 1), Quat.Identity, d);
                if (p is IPlayer ip) OnPlayerSpawned(ip);
                MyBots.Add(pid);
            }
            int i = 0;
            foreach (var p in Game.PlayersByPeer.Values())
                Respawn(p, RoundSpawn(p.PeerId, i++) + new Vec3(0, 0.5f, 0));
        }

        public override InputFrame? BotInput(int pid, double t)
        {
            var sk = BotRules.Skill(pid, PNameOf(pid), null, Game.Rng);
            return R.BotInput(S, pid, t, PhaseName, Sync(), sk);
        }

        public override void ServerTick(double dt)
        {
            _bt += dt;
            string lab = Lab;
            bool still = lab == "pp_call" || lab == "pp_judge";
            foreach (int pid in MyBots)
            {
                if (still) Game.Inputs[pid] = new InputFrame();
                else if (BotInput(pid, _bt) is InputFrame f) Game.Inputs[pid] = f;
            }
            if ((lab == "pp_match" || lab == "pp_overtime" || lab == "pp_big") && BotInput(1, _bt) is InputFrame hf)
                Game.Inputs[1] = hf;
            else if (lab == "pp_call")
                Game.Inputs[1] = new InputFrame();
            else if (lab == "pp_judge")
                Game.Inputs[1] = new InputFrame { Held = GdMath.FMod(_bt, 0.9) < 0.05 ? (Buttons)1 : 0 };   // hops the whole time
            if (lab == "pp_overtime" && Phase == RoundPhase.Post && !LabM.Has("_done"))
            {
                LabM["_done"] = true;
                LabM["winners"] = (long)Rounds.LastWinners.Count;
                LabM["overtimes"] = (long)S.OtRounds;
                LabM["ended_in_overtime"] = _endedInOt;
                LabM["overtime_s"] = Math.Round(_otLen, 1);
                LabM["squeeze_max"] = (long)S.SqueezeMax;
                if (S.OtRounds < 1 || !_endedInOt || Rounds.LastWinners.Count != 1)
                    LabM["FAIL"] = "a buzzer with three dry didn't end in overtime with one winner";
                LabDone = true;
            }
            else if (lab == "pp_shove")
            {
                foreach (int pid in MyBots)
                    Game.Inputs[pid] = new InputFrame();
                Game.Inputs[1] = _labInp ?? new InputFrame();
            }
            base.ServerTick(dt);
            R.TilesTick(S, dt, PhaseName, Game.Rng);
            Apply();
            R.BumpTick(S, dt, Sync());
            Apply();
            R.PendingTick(S, dt, Sync(), Game.Rng);
            Apply();
            PoseBoards();
        }

        public override void RoundTick(double dt)
        {
            string lab = Lab;
            var ro = Sync();
            int outBefore = S.OutsTotal;
            string cycBefore = S.Cyc;
            if (lab == "pp_call" || lab == "pp_shove" || lab == "pp_judge")
            {
                S.Clock += dt;
                S.FellNow.Clear();
                if (lab == "pp_shove") R.CycleTick(S, dt, Overtime, ro, Game.Rng);
                else LabCycleTick(dt, ro);
                R.JudgeTick(S, dt, ro);
                R.OutTick(S, ro);
                SplashFx(cycBefore, outBefore, ro);
                Apply();
                if (lab == "pp_call") LabCallTick();
                else if (lab == "pp_shove") LabShoveTick(dt);
                else LabJudgeTick();
                return;
            }
            R.RoundTick(S, dt, Overtime, ro, Game.Rng);
            SplashFx(cycBefore, outBefore, ro);
            Apply();
        }

        /// <summary>The fx the rules leave out (game.gd:510-511 every 4th dropping board, :675 a splash-out).</summary>
        void SplashFx(string cycBefore, int outBefore, PpRoster ro)
        {
            float wy = (float)R.WaterY + 0.2f;
            if (cycBefore == "warn" && S.Cyc == "drop")
            {
                int k = 0;
                for (int i = 0; i < S.TState.Count; i++)
                    if (S.TState[i] == 2 && S.TT[i] == 0.0 && ++k % 4 == 1)
                    {
                        var tp = R.TilePos(S.Grid, i);
                        Game.Fx("splash", new Vec3(tp.X, wy, tp.Z), 1.6);
                    }
            }
            if (S.OutsTotal > outBefore)
                foreach (int pid in S.FellNow)
                    if (ro.Bodies.TryGetValue(pid, out var b))
                        Game.Fx("splash", new Vec3(b.Pos.X, wy, b.Pos.Z), 1.4);
        }

        /// <summary>_cycle_tick with the pp_call / pp_judge branches (game.gd:482-487): the call is board A's colour
        /// and there's no squeeze (outside overtime). Every other step is Core CycleTick.</summary>
        void LabCycleTick(double dt, PpRoster ro)
        {
            if (S.Cyc != "calm" || S.CycT - dt > 0.0)
            {
                R.CycleTick(S, dt, Overtime, ro, Game.Rng);
                return;
            }
            S.CycT -= dt;
            R.PickCall(S, Game.Rng);   // (the draw stays; the lab overrides the pick)
            S.CallCol = S.TCol[_labA];
            if (S.CallCol == S.PrevCall)
                S.Repeats += 1;
            S.PrevCall = S.CallCol;
            if (Overtime)
                R.Squeeze(S, 1, Game.Rng);
            for (int i = 0; i < S.TCol.Count; i++)
                if (S.TState[i] == 0 && S.TCol[i] != S.CallCol)
                {
                    S.TState[i] = 1;
                    S.TT[i] = 0.0;
                }
            S.Log.Add(new PpCall("flags", S.CallCol));
            S.Log.Add(new PpCall("say", Text: GdFormat.F("%s!", R.ColNames[S.CallCol]), Big: true));
            S.Cyc = "warn";
            S.CycT = Overtime ? R.OtWarn : R.WarnTime(S.Calls);
            S.CallsTotal += 1;
            S.Log.Add(new PpCall("sfx", X: Game.Rng.RandfRange(0.85, 1.15)));
        }

        public override void OnPlayerFell(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerFell(S, b, PhaseName, Game.Rng);
            Apply();
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerSpawned(S, b, RoundN, PhaseName, Game.Rng);
            Apply();
        }

        /// <summary>game.gd:757-775 on_slap: the stock slap is swapped for the light bump (its impulse taken back, no
        /// knockdown, a short glide in ServerTick's BumpTick).</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is IPlayer bp))
                return;
            var ro = Sync();
            if (ro.Bodies.TryGetValue(a.PeerId, out var ba) && ro.Bodies.TryGetValue(bp.PeerId, out var bb))
            {
                ba.Facing = a.Facing;
                R.OnSlap(S, ba, bb);
            }
            Apply();
        }

        public override bool IsOver()
        {
            bool over = base.IsOver();
            string lab = Lab;
            if (over && (lab == "pp_match" || lab == "pp_big") && !LabM.Has("_done"))
            {
                long Sum(GdDict<int, double> d) { double s = 0; foreach (var v in d.Values()) s += v; return (long)s; }
                var mw = Rounds.MatchWinners();
                LabM["_done"] = true;
                LabM["rounds"] = (long)RoundN;
                LabM["winners"] = (long)mw.Count;
                LabM["round_lens"] = string.Join(",", _roundLens);
                LabM["timeout_survivors"] = string.Join(",", _timeouts);
                LabM["calls"] = (long)S.CallsTotal;
                LabM["outs"] = (long)S.OutsTotal;
                LabM["shoved_in"] = Sum(S.ShovesIn);
                LabM["players"] = (long)Game.PlayersByPeer.Count;
                LabM["grid"] = (long)S.Grid;
                LabM["repeats"] = (long)S.Repeats;
                LabM["squeeze_max"] = (long)S.SqueezeMax;
                LabM["overtimes"] = (long)S.OtRounds;
                LabM["judged"] = (long)S.Judged;
                if (mw.Count != 1)
                    LabM["FAIL"] = "the match should end with one winner";
                else if (S.OutsTotal < Game.PlayersByPeer.Count)
                    LabM["FAIL"] = "hardly anyone fell in";
                else if (S.Repeats != 0)
                    LabM["FAIL"] = "a call repeated the one before";
                else if (S.SqueezeMax > R.SqueezeSafe)
                    LabM["FAIL"] = GdFormat.F("a late call left more than %d safe boards", (long)R.SqueezeSafe);
                foreach (double l in _roundLens)
                    if (l < 5.0 || l > RoundTime + RoundMachine.OvertimeMax + 1.0)
                        LabM["FAIL"] = GdFormat.F("round length %.1f s out of range", l);
                LabDone = true;
            }
            return over;
        }

        // ------------------------------------------------------------------ labs (game.gd:910-1050)

        IPlayer? Body(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? p : null;

        /// <summary>pp_call: the host stands on board A, a bot on board B (another colour). The call is A's colour.</summary>
        void LabCallTick()
        {
            if (LabDone) return;
            if (!LabM.Has("_placed"))
            {
                var host = Body(1);
                var bot = MyBots.Count > 0 ? Body(MyBots[0]) : null;
                if (host == null || bot == null)
                    return;
                LabM["_placed"] = true;
                Respawn(host, R.TilePos(S.Grid, _labA) + GdVec.Up * 1.2f);
                Respawn(bot, R.TilePos(S.Grid, _labB) + GdVec.Up * 1.2f);
            }
            if (S.Cyc == "warn" && !LabM.Has("_checked"))
            {
                LabM["_checked"] = true;
                long wrong = 0, shaking = 0;
                for (int i = 0; i < Tiles.Count; i++)
                {
                    if (S.TState[i] == 1)
                    {
                        shaking++;
                        if (S.TCol[i] == S.CallCol) wrong++;
                    }
                    else if (S.TCol[i] != S.CallCol)
                        wrong++;
                }
                LabM["shaking"] = shaking;
                LabM["wrong_boards"] = wrong;
                LabM["boards"] = (long)Tiles.Count;
            }
            if (S.Cyc == "drop")
            {
                LabM["_dropped"] = true;
                LabM["host_y_min"] = Math.Min(GdVar.Float(LabM.Get("host_y_min", 99.0)), Body(1)!.Position.Y);
                LabM["board_a_y"] = (double)Tiles[_labA]!.Position.Y;
                LabM["bot_y_min"] = Math.Min(GdVar.Float(LabM.Get("bot_y_min", 99.0)), Body(MyBots[0])!.Position.Y);
            }
            if (S.Cyc == "calm" && LabM.Has("_dropped"))
            {
                long back = 0;
                for (int i = 0; i < Tiles.Count; i++)
                    if (S.TState[i] == 0 && Tiles[i] is IEntity e && e.Valid && Math.Abs(e.Position.Y - R.TilePos(S.Grid, i).Y) < 0.05)
                        back++;
                LabM["boards_back"] = back;
                LabM["host_safe"] = !S.Out.Has(1);
                LabM["bot_out"] = S.Out.Has(MyBots[0]);
                LabM["bot_on_lounge"] = Body(MyBots[0])!.Position.DistanceTo(R.Lounge) < 8.0;
                if (GdVar.Int(LabM["wrong_boards"]) != 0 || GdVar.Int(LabM["shaking"]) == 0)
                    LabM["FAIL"] = "the wrong boards were set to drop";
                else if (!(bool)LabM["host_safe"]!)
                    LabM["FAIL"] = "standing on the called colour got you out";
                else if (!(bool)LabM["bot_out"]! || !(bool)LabM["bot_on_lounge"]!)
                    LabM["FAIL"] = "standing on another colour didn't drop you in the pool";
                else if (back != Tiles.Count)
                    LabM["FAIL"] = "dropped boards didn't come back";
                LabDone = true;
            }
            else if (S.Clock > 30.0)
            {
                LabM["FAIL"] = "timeout";
                LabDone = true;
            }
        }

        /// <summary>pp_judge: the host hops on a board that's not the call; JUDGE_T after the drop they're out (in the
        /// air or not); the bot stands on a called board and stays in.</summary>
        void LabJudgeTick()
        {
            if (LabDone) return;
            if (!LabM.Has("_placed"))
            {
                var host = Body(1);
                var bot = MyBots.Count > 0 ? Body(MyBots[0]) : null;
                if (host == null || bot == null)
                    return;
                LabM["_placed"] = true;
                Respawn(bot, R.TilePos(S.Grid, _labA) + GdVec.Up * 1.2f);
                Respawn(host, R.TilePos(S.Grid, _labB) + GdVec.Up * 1.2f);
            }
            if (S.Cyc == "drop" && !LabM.Has("_drop_at"))
                LabM["_drop_at"] = S.Clock;
            if (S.Out.Has(1) && !LabM.Has("out_after_drop"))
            {
                LabM["out_after_drop"] = Math.Round(S.Clock - GdVar.Float(LabM.Get("_drop_at", S.Clock)), 2);
                LabM["host_y_at_out"] = Math.Round((double)Body(1)!.Position.Y, 2);
                LabM["judged"] = (long)S.Judged;
            }
            if (S.Cyc == "rise" && LabM.Has("_drop_at"))
            {
                LabM["bot_in"] = !S.Out.Has(MyBots[0]);
                LabM["host_out"] = S.Out.Has(1);
                double tOut = GdVar.Float(LabM.Get("out_after_drop", 99.0));
                if (!(bool)LabM["host_out"]! || !(bool)LabM["bot_in"]! || tOut > R.JudgeT + 0.05 || GdVar.Int(LabM.Get("judged", 0L)) < 1)
                    LabM["FAIL"] = GdFormat.F("the position judgement didn't put the hopping host out at the drop + %.1f s", R.JudgeT);
                LabDone = true;
            }
            else if (S.Clock > 30.0)
            {
                LabM["FAIL"] = "timeout";
                LabDone = true;
            }
        }

        /// <summary>pp_shove: the host bumps a standing bot. Trial "mid" in the middle of the deck, trial "edge" on the
        /// edge board, outwards: how far the bot goes, whether it was knocked down, whether it stays dry.</summary>
        void LabShoveTick(double dt)
        {
            if (LabDone) return;
            var host = Body(1);
            var bot = MyBots.Count > 0 ? Body(MyBots[0]) : null;
            if (host == null || bot == null)
                return;
            int k = (int)GdVar.Int(LabM.Get("_trial", 0L));
            double half = S.Grid * R.T * 0.5;
            float bx = k == 0 ? 0f : (float)(half - 0.6);
            double t0 = GdVar.Float(LabM.Get("_t", 0.0)) + dt;
            LabM["_t"] = t0;
            int b = 0;
            if (t0 < dt * 1.5)
            {
                Respawn(bot, new Vec3(bx, 1.0f, 0.5f));
                Respawn(host, new Vec3(bx - 1.0f, 1.0f, 0.5f));
            }
            else if (t0 < 0.8)
                LabM["_start"] = bot.Position;
            else if (t0 < 0.85)
                b = 4;   // one slap press
            else
            {
                var st = (Vec3)LabM["_start"]!;
                double d = new Vec2(bot.Position.X - st.X, bot.Position.Z - st.Z).Length();
                string key = k == 0 ? "mid" : "edge";
                LabM[key + "_dist"] = d;
                LabM[key + "_peak"] = Math.Max(GdVar.Float(LabM.Get(key + "_peak", 0.0)), d);
                LabM[key + "_rise"] = Math.Max(GdVar.Float(LabM.Get(key + "_rise", 0.0)), bot.Position.Y - st.Y);
                if (bot.Knocked > 0.0 || (bot.NetFlags & 2) != 0)
                    LabM[key + "_knocked"] = true;
                LabM[key + "_hit"] = S.LastShove.Has(bot.PeerId);
                LabM[key + "_out"] = S.Out.Has(bot.PeerId);
                LabM[key + "_x"] = (double)bot.Position.X;
                if (t0 > 3.0)
                {
                    LabM["_trial"] = (long)(k + 1);
                    LabM["_t"] = 0.0;
                    S.LastShove.Clear();
                    if (k == 1)
                        LabShoveVerdict();
                }
            }
            _labInp = new InputFrame { Held = (Buttons)b, Aim = GdVec.Right };
        }

        void LabShoveVerdict()
        {
            foreach (var key in new[] { "mid", "edge" })
            {
                if (!(LabM.Get(key + "_hit", false) is bool h && h))
                    LabM["FAIL"] = key + ": the slap didn't reach the bot";
                else if (LabM.Get(key + "_knocked", false) is bool kn && kn)
                    LabM["FAIL"] = key + ": a bump knocked the bot down";
                else if (LabM.Get(key + "_out", false) is bool o && o)
                    LabM["FAIL"] = key + ": a bump alone put the bot in the pool";
            }
            if (LabM.Has("FAIL")) { }
            else if (GdVar.Float(LabM["mid_dist"]) < 0.8 || GdVar.Float(LabM["mid_peak"]) > 1.6)
                LabM["FAIL"] = GdFormat.F("mid: the bump moved the bot %.2f m (want about 1-1.5)", GdVar.Float(LabM["mid_peak"]));
            else if (GdVar.Float(LabM["edge_x"]) > S.Grid * R.T * 0.5 - 0.2)
                LabM["FAIL"] = GdFormat.F("edge: the bump pushed the bot over the deck edge (x %.2f)", GdVar.Float(LabM["edge_x"]));
            else if (GdVar.Float(LabM["mid_rise"]) > 0.5)
                LabM["FAIL"] = GdFormat.F("the bump threw the bot up %.2f m", GdVar.Float(LabM["mid_rise"]));
            LabM["grid"] = (long)S.Grid;
            LabDone = true;
        }
    }
}
