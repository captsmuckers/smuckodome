using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd (BIG RICK, co-op boss) on RoundModeBase, card P4-BR-14 (E1): META, _init, build_static and
    /// the _build_* parts (deck, grill, tables, kegs with their PUMP hold buttons and pressure LEDs, trampoline, pool,
    /// melon cooler) and Rick's body (<see cref="RickRig"/>, BR-15) at home, stepped every tick (server) / frame (clients).
    /// The layout numbers are Core's (<see cref="RickRules"/>).
    /// NOT YET (they wait for Core BR-02..13): the rules, food, Rick's brain and attacks, snacks, kegs' pressure (OnHold
    /// does nothing yet), the finale, bots, the rent prop and messages (BR-16..18), labs (BR-19..23).
    /// TODO-L2: models (Rick's house, the lights, lounge chairs, tables and benches are boxes or skipped), grill smoke.
    /// </summary>
    public sealed partial class BigRickMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "big_rick",
            Name = "BIG RICK",
            Type = "Co-op",
            Quick = false,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Feed Big Rick until he passes out: three courses, one AWAKE bar.",
                How = new[]
                {
                    "{grab} food, hold {slap} to wind up, throw it in his MOUTH (glowing mouth = double).",
                    GdFormat.F("Red on the ground: get out. A friend DOWN? {slap} them %d times.", (long)R.ReviveSlaps),
                    "MAIN COURSE: {grab} a beer hose, spray his mouth while a friend holds {grab} on the keg's PUMP. Tipped over? {slap} his face.",
                    "Win: AWAKE to 0 (last bite: 2-4 of you carry the cake to his lap). Lose: DESSERT's clock runs out.",
                },
                Tip = GdFormat.F("If he grabs your friend, you could save them. Or throw another friend in: %d damage.", (long)R.SnackDmg),
                Team = "Co-op",
            },
            ShotCam = "0,9,22,0,4.5,-4",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "bots" },
                new GdDict<string, object?>
                {
                    ["id"] = "difficulty", ["label"] = "DIFFICULTY", ["applies"] = "level", ["default"] = "normal",
                    ["choices"] = new List<object?> { new List<object?> { "easy", "EASY" }, new List<object?> { "normal", "NORMAL" }, new List<object?> { "hard", "HARD" } },
                    ["help"] = "How much food Big Rick takes: EASY 70%, HARD 135%.",
                },
            },
            Labs = new[] { "boss_mouth", "boss_mouth_reach", "boss_keg", "boss_tells", "boss_snack", "boss_run", "boss_scale", "boss_scale_16", "boss_leave", "big_rick_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        public RickRig Rick = null!;
        /// <summary>The kegs' pump handles (they bob while someone pumps: BR-11 / BR-17).</summary>
        public readonly List<Transform> Handles = new List<Transform>();
        public readonly List<string> Built = new List<string>();

        /// <summary>game.gd:263-270 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            RoundTime = R.CourseTime[0];
            CamDist = 13.0;
            CamPitch = -12.0;
            SpawnCenter = new Vec3(0, 1.0f, 9.0f);
            KillY = -8.0;
        }

        // ================================================================== the level (every peer, game.gd:274-397)

        static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f), DarkWood = new Rgba(0.32f, 0.2f, 0.12f), White = new Rgba(0.95f, 0.95f, 0.95f),
            Grass = new Rgba(0.36f, 0.62f, 0.28f), Water = new Rgba(0.3f, 0.6f, 1.0f, 0.6f), Iron = new Rgba(0.16f, 0.16f, 0.18f);

        void Box(Vec3 size, Vec3 pos, Rgba c, Vec3 rotDeg = default, bool collide = true) => Build.Box(transform, size, pos, c, rotDeg, collide);
        void Cyl(double r, double h, Vec3 pos, Rgba c, bool collide = true, Transform? parent = null, Vec3 rotDeg = default) =>
            Build.Cyl(parent ?? transform, r, h, pos, c, rotDeg, collide);

        /// <summary>build.gd:521-524 ramp: a slab rising toward local -Z.</summary>
        void Ramp(double width, double length, double rise, Vec3 center, double yawDeg, Rgba c)
        {
            double slope = Math.Sqrt(length * length + rise * rise);
            double ang = GdMath.RadToDeg(Math.Atan2(rise, length));
            Box(new Vec3((float)width, 0.2f, (float)slope), center, c, new Vec3((float)ang, (float)yawDeg, 0));
        }

        /// <summary>game.gd:274-305 build_static.</summary>
        public override void BuildStatic()
        {
            var half = R.Half;
            Box(new Vec3(half.X * 2.0f + 2.0f, 1, half.Y * 2.0f + 2.0f), new Vec3(0, -0.5f, 0), Grass);
            Build.Surround(transform, Vec3.Zero, half + new Vec2(1, 1), 11, "swe");
            Build.FenceWall(transform, new Vec3(half.X * 2.0f, 1.2f, 0.2f), new Vec3(0, 0.6f, half.Y));
            Build.FenceWall(transform, new Vec3(half.X * 2.0f, 1.2f, 0.2f), new Vec3(0, 0.6f, -half.Y));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, half.Y * 2.0f), new Vec3(-half.X, 0.6f, 0));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, half.Y * 2.0f), new Vec3(half.X, 0.6f, 0));
            Build.Barrier(transform, new Vec3(half.X * 2.0f, 14, 0.2f), new Vec3(0, 8.2f, half.Y));
            Build.Barrier(transform, new Vec3(half.X * 2.0f, 14, 0.2f), new Vec3(0, 8.2f, -half.Y));
            Build.Barrier(transform, new Vec3(0.2f, 14, half.Y * 2.0f), new Vec3(-half.X, 8.2f, 0));
            Build.Barrier(transform, new Vec3(0.2f, 14, half.Y * 2.0f), new Vec3(half.X, 8.2f, 0));
            // (Rick's house, building-type-c north of the deck: a model, TODO-L2)
            BuildDeck();
            BuildGrill();
            foreach (var t in R.Tables)
                BuildTable(t);
            for (int i = 0; i < R.Kegs.Length; i++)
                BuildKeg(i);
            BuildTramp();
            BuildPool();
            Box(new Vec3(1.4f, 0.6f, 0.8f), R.Cooler + new Vec3(0, 0.3f, 0), new Rgba(0.2f, 0.45f, 0.85f));
            Box(new Vec3(1.45f, 0.08f, 0.85f), R.Cooler + new Vec3(0, 0.64f, 0), White, default, false);
            Build.Board(transform, "MELONS", R.Cooler + new Vec3(0, 0, 0.9f), 0.0, 30);
            Build.Board(transform, "RICK'S BBQ", new Vec3(-4.5f, 0, -8.6f), 0.0, 44);
            Built.Add("cooler");
            Rick = RickRig.Create(transform, !Game.Roster.Dedicated, R.RickHome);
        }

        /// <summary>game.gd:307-322 _build_deck.</summary>
        void BuildDeck()
        {
            var c = (R.DeckLo + R.DeckHi) * 0.5f;
            var sz = R.DeckHi - R.DeckLo;
            float y = (float)R.DeckY;
            Box(new Vec3(sz.X, 0.3f, sz.Y), new Vec3(c.X, y - 0.15f, c.Y), Wood);
            foreach (float x in new[] { -9.5f, -4.75f, 0.0f, 4.75f, 9.5f })
                Box(new Vec3(0.3f, y - 0.3f, 0.3f), new Vec3(x, (y - 0.3f) * 0.5f, R.DeckHi.Y - 0.2f), DarkWood, default, false);
            Box(new Vec3(sz.X - 0.4f, 0.12f, 0.12f), new Vec3(c.X, y + 0.9f, R.DeckHi.Y - 0.1f), White, default, false);
            for (int x = -9; x < 10; x += 3)
                Box(new Vec3(0.08f, 0.9f, 0.08f), new Vec3(x, y + 0.45f, R.DeckHi.Y - 0.1f), White, default, false);
            Ramp(2.6, 5.0, R.DeckY, new Vec3(R.DeckLo.X - 2.5f, y * 0.5f - 0.05f, c.Y), -90.0, Wood);
            Ramp(2.6, 5.0, R.DeckY, new Vec3(R.DeckHi.X + 2.5f, y * 0.5f - 0.05f, c.Y), 90.0, Wood);
            Built.Add("deck");
        }

        /// <summary>game.gd:325-341 _build_grill (the smoke is an Fx emitter: TODO-L2).</summary>
        void BuildGrill()
        {
            var g = R.Grill;
            var s = R.GrillSize;
            Box(s, g + new Vec3(0, s.Y * 0.5f, 0), Iron);
            Box(new Vec3(s.X - 0.3f, 0.06f, s.Z - 0.3f), g + new Vec3(0, s.Y + 0.03f, 0), new Rgba(0.42f, 0.4f, 0.38f), default, false);
            Box(new Vec3(s.X, 1.6f, 0.12f), g + new Vec3(0, s.Y + 0.75f, -s.Z * 0.5f - 0.25f), Iron, new Vec3(-20, 0, 0), false);
            for (int k = 0; k < 6; k++)
                Cyl(0.28, 0.1, g + new Vec3(-2.2f + k * 0.9f, s.Y + 0.1f, -0.3f + (k % 2) * 0.6f), new Rgba(0.45f, 0.25f, 0.12f), false);
            Built.Add("grill");
        }

        /// <summary>game.gd:344-351 _build_table: a table (model: a drawn box here) and two benches, with their colliders.</summary>
        void BuildTable(Vec3 t)
        {
            Box(new Vec3(1.3f, 0.8f, 2.4f), t + new Vec3(0, 0.4f, 0), Wood, default, false);
            Build.Collider(transform, new Vec3(1.3f, 0.8f, 2.4f), t + new Vec3(0, 0.4f, 0));
            foreach (float sx in new[] { -1.0f, 1.0f })
            {
                Box(new Vec3(0.5f, 0.45f, 2.2f), t + new Vec3(sx * 1.25f, 0.225f, 0), DarkWood, default, false);
                Build.Collider(transform, new Vec3(0.5f, 0.45f, 2.2f), t + new Vec3(sx * 1.25f, 0.225f, 0));
            }
            Box(new Vec3(1.32f, 0.02f, 2.42f), t + new Vec3(0, 0.81f, 0), new Rgba(0.9f, 0.25f, 0.25f), default, false);
            Built.Add("table");
        }

        /// <summary>game.gd:356-374 _build_keg: the barrel, the pump head and T-handle, a big round PUMP hold button on the
        /// front ({grab} held on it) and a pressure LED above it.</summary>
        void BuildKeg(int i)
        {
            var k = R.Kegs[i];
            Cyl(0.55, 1.4, k + new Vec3(0, 0.7f, 0), new Rgba(0.55f, 0.36f, 0.2f), false);
            Build.Collider(transform, new Vec3(1.0f, 1.4f, 1.0f), k + new Vec3(0, 0.7f, 0));
            Box(new Vec3(0.5f, 0.3f, 0.5f), k + new Vec3(0, 1.5f, 0), new Rgba(0.6f, 0.6f, 0.62f), default, false);
            var handle = new GameObject(GdFormat.F("PumpHandle%d", (long)i)).transform;
            handle.SetParent(transform, false);
            handle.localPosition = (k + new Vec3(0, 1.65f, 0)).ToUnityPos();
            Cyl(0.04, 0.5, new Vec3(0, 0.25f, 0), new Rgba(0.75f, 0.75f, 0.78f), false, handle);
            Cyl(0.06, 0.6, new Vec3(0, 0.52f, 0), new Rgba(0.85f, 0.2f, 0.15f), false, handle, new Vec3(0, 0, 90));
            Handles.Add(handle);
            var front = k + new Vec3(0, 0, 0.56f);
            WorldBtns.Add(this, GdFormat.F("pump%d", (long)i), transform, WorldButtonPose.Face(front + new Vec3(0, 0.95f, 0), new Vec3(0, 0, 1), Vec3.UnitY),
                new ButtonOptions { Label = "KEG PUMP (HOLD)", Glyph = "PUMP", Round = true, Color = new Rgba(0.95f, 0.65f, 0.12f), Hold = true,
                    Size = new Vec3(0.34f, 0.1f, 0.34f) });
            WorldBtns.Led(this, GdFormat.F("psi%d", (long)i), transform, WorldButtonPose.Face(k + new Vec3(0, 1.5f, 0.26f), new Vec3(0, 0, 1), Vec3.UnitY),
                new LedOptions { Size = new Vec2(0.46f, 0.2f), Text = "OFF" });
            Build.Board(transform, "BEER", k + new Vec3(Math.Sign(k.X) * 1.25f, 0, 0.5f), 0.0, 28);
            Built.Add("keg" + i);
        }

        /// <summary>game.gd:377-383 _build_tramp.</summary>
        void BuildTramp()
        {
            var t = R.Tramp;
            float r = (float)R.TrampR;
            Cyl(r + 0.15, 0.1, t + new Vec3(0, 0.75f, 0), new Rgba(0.2f, 0.45f, 0.9f), false);
            Cyl(r, 0.12, t + new Vec3(0, 0.74f, 0), new Rgba(0.1f, 0.1f, 0.12f));
            for (int k = 0; k < 6; k++)
            {
                double a = Math.PI * 2.0 * k / 6.0;
                Box(new Vec3(0.12f, 0.75f, 0.12f), t + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * r + new Vec3(0, 0.37f, 0), new Rgba(0.5f, 0.5f, 0.55f), default, false);
            }
            Build.Board(transform, "TRAMPOLINE", t + new Vec3(0, 0, r + 0.8f), 0.0, 26);
            Built.Add("tramp");
        }

        /// <summary>game.gd:386-394 _build_pool: 16 wall panels round the water.</summary>
        void BuildPool()
        {
            var p0 = R.Pool;
            float r = (float)R.PoolR;
            const int n = 16;
            for (int k = 0; k < n; k++)
            {
                double a = Math.PI * 2.0 * k / n;
                var p = p0 + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * r;
                Box(new Vec3((float)(r * Math.PI * 2.0 / n + 0.1), 1.0f, 0.25f), p + new Vec3(0, 0.5f, 0), new Rgba(0.75f, 0.85f, 0.95f),
                    new Vec3(0, (float)(-GdMath.RadToDeg(a) + 90.0), 0));
            }
            Cyl(r - 0.1, 0.05, p0 + new Vec3(0, 0.82f, 0), Water, false);
            Cyl(r - 0.1, 0.1, p0 + new Vec3(0, 0.05f, 0), new Rgba(0.55f, 0.75f, 0.9f), false);
            Built.Add("pool");
        }

        // ================================================================== Rick's body (game.gd:1580-1584 _process: every peer)

        public override void ServerTick(double dt)
        {
            Rick.Step(dt);
            base.ServerTick(dt);
        }

        public override void ClientFrame(double dt)
        {
            if (!Game.IsServer)
                Rick.Step(dt);
        }

        // ================================================================== keg buttons (game.gd:3113-3154; the pressure is BR-11)

        public int PumpHeldTicks;

        public override void OnHold(int pid, string bid, double dt)
        {
            if (bid.StartsWith("pump", StringComparison.Ordinal))
                PumpHeldTicks += 1;   // (BR-11: psi rises while held)
        }
    }

    static class BrSpace
    {
        public static Vector3 ToUnityPos(this Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
    }
}
