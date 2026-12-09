using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Template
{
    /// <summary>
    /// WORKED EXAMPLE: games/_template/game.gd (94 lines, "King of the Kiddie Pool") ported line by line against the
    /// skeleton. It shows the conventions every mode port follows (CONVENTIONS.md, CHEATSHEET.md): Godot-space
    /// System.Numerics vectors, GdFormat for every player-visible string, GdDict for peer maps, Build.* with the
    /// GDScript arguments, PascalCase overrides of the GDScript hooks. It compiles against the skeleton; it runs once
    /// the phase-2/3 bodies exist.
    /// </summary>
    public sealed class TemplateMode : RoundModeBase
    {
        // game.gd:7-30
        static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "template",
            Name = "KING OF THE KIDDIE POOL",
            Type = "Free-for-all",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 12,
            Author = "template",
            Card = new ModeCard
            {
                Goal = "Stand in the kiddie pool. Most time in the pool wins the round. Best of 3.",
                How = new[]
                {
                    "Get in the pool and stay there. {grab} people and drag them out.",
                    "{slap} knocks people over. {sprint} to get back in fast.",
                    "Points only count while you're in the water.",
                },
                Tip = "Three people in one kiddie pool is a party. Four is a fight.",
                Team = "Free-for-all",
            },
            ShotCam = "0,14,16,0,0,0",
        };

        public override ModeMeta Meta => MetaTable;

        static readonly Vec3 Pool = new Vec3(0, 0, 0);   // game.gd:32
        const float PoolR = 2.2f;                        // :33
        const float Arena = 9.0f;                        // :34

        // game.gd:37-41 _init
        public override void Configure()
        {
            base.Configure();
            RoundTime = 45.0;
            CamDist = 10.0;
            CamPitch = -35.0;
            SpawnCenter = new Vec3(0, 1.0f, 6);
        }

        // game.gd:45-53: runs on every computer, must come out the same everywhere
        public override void BuildStatic()
        {
            Build.Box(transform, new Vec3(Arena * 2, 1, Arena * 2), new Vec3(0, -0.5f, 0), Grass);
            Build.Surround(transform, Vec3.Zero, new Vec2(Arena, Arena), 3);
            Build.Cyl(transform, PoolR, 0.5, Pool + new Vec3(0, 0.25f, 0), new Rgba(0.3f, 0.65f, 0.95f), Vec3.Zero, false);
            Build.Board(transform, "KIDDIE POOL", Pool + new Vec3(0, 0, -PoolR - 0.6f));
            Build.FenceWall(transform, new Vec3(Arena * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, -Arena));
            Build.FenceWall(transform, new Vec3(Arena * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, Arena));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, Arena * 2), new Vec3(-Arena, 0.6f, 0));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, Arena * 2), new Vec3(Arena, 0.6f, 0));
        }

        // game.gd:57-59: TAU * i / maxf(players().size(), 1.0) is float (double) math, then a Vector3 (float32)
        public override Vec3 RoundSpawn(int pid, int i)
        {
            double a = GdMath.TAU * i / Math.Max(Players().Count, 1.0);
            return Pool + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 6.0f + GdVec.Up;
        }

        public override void SetupRound(int n)
        {
            // reset props, hazards... for the next round (game.gd:62-63)
        }

        // game.gd:68-72
        public override void RoundTick(double dt)
        {
            foreach (var p in Players())
            {
                Vec3 d = p.Position - Pool;
                if (new Vec2(d.X, d.Z).LengthGd() < PoolR && d.Y < 1.5f)
                    AddPoints(p.PeerId, dt);
            }
        }

        // game.gd:75-79: "%s %.0f" per player, joined with two spaces
        public override List<string> RoundLines()
        {
            var parts = new List<string>();
            foreach (var kv in RoundPoints)
                parts.Add(GdFormat.F("%s %.0f", PNameOf(kv.Key), kv.Value));
            return parts.Count > 0 ? new List<string> { "In the pool: " + string.Join("  ", parts) } : new List<string>();
        }

        // game.gd:83-89: an empty Dictionary for a missing body becomes null (= no input this tick)
        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var p)) return null;
            Vec3 to = Pool - p.Position;
            Vec2 m = new Vec2(to.X, to.Z).LimitLength(1.0);
            var held = (GdMath.FMod(t + pid, 3.0) < 1.0 ? Buttons.Grab : Buttons.None)
                     | (GdMath.FMod(t + pid, 2.3) < 0.1 ? Buttons.Slap : Buttons.None);
            var f = InputFrame.Of(m, held);
            f.Raw = m;
            f.Aim = new Vec3(m.X, 0, m.Y);
            return f;
        }

        public override List<string> ExtraResults() => new List<string>();
    }
}
