using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's lot: the ground and what is beyond the fence, the fence, the house, the trees, the Hall of Fame board.</summary>
    public static partial class YardLayout
    {
        /// <summary>lobby.gd:131-135 the five yard trees (trunks are solid on every peer: lab hitbox_trees_lobby).</summary>
        public static readonly Vec3[] Trees = { new Vec3(-13, 0, -18.5f), new Vec3(13, 0, -18.5f), new Vec3(15, 0, 25.5f), new Vec3(19.5f, 0, 12.5f), new Vec3(-1.5f, 0, 25.5f) };
        /// <summary>The trunk collider: Godot's model_hull.trunk of suburban/tree-large fit 7.5 m (lab: trunk_r 0.21-0.31,
        /// mesh 0.33 at knee / 0.30 at chest height), from 0.3 m up to the crown.</summary>
        public const float TrunkR = 0.28f;
        public const float TrunkY0 = 0.3f;
        public const float TrunkY1 = 3.2f;

        /// <summary>lobby.gd:75-150 build_static: the ground, the fence, the house with its name, the trees, the Hall of Fame board.</summary>
        static void Lot(Transform t)
        {
            var c = Y.Center;
            var sz = Y.Size;
            World.Box(t, new Vec3(sz.X, 1, sz.Z), c + new Vec3(0, -0.5f, 0), ModeBase.Grass);
            // Street-level ground beyond the fence, so the neighbours' houses stand on something
            World.Box(t, new Vec3(150, 0.2f, 150), c + new Vec3(0, -0.12f, 0), ModeBase.Grass.Darkened(0.12), default, false);
            // Picket fence with invisible walls (the old white walls stand in for the fence models)
            for (int s = -1; s <= 1; s += 2)
            {
                World.Collider(t, new Vec3(sz.X, 1.2f, 0.3f), c + new Vec3(0, 0.6f, sz.Z * 0.5f * s));
                World.Collider(t, new Vec3(0.3f, 1.2f, sz.Z), c + new Vec3(sz.X * 0.5f * s, 0.6f, 0));
                if (World.Draws)
                {
                    World.Box(t, new Vec3(sz.X, 1.0f, 0.2f), c + new Vec3(0, 0.5f, sz.Z * 0.5f * s), new Rgba(0.95f, 0.95f, 0.9f), default, false);
                    World.Box(t, new Vec3(0.2f, 1.0f, sz.Z), c + new Vec3(sz.X * 0.5f * s, 0.5f, 0), new Rgba(0.95f, 0.95f, 0.9f), default, false);
                }
            }
            // The house behind the yard (the old facade until the model library: TODO-L2) with the name lettered on it
            World.Box(t, new Vec3(16, 6, 1), new Vec3(0, 3, -18.5f), ModeBase.Wall);
            World.Box(t, new Vec3(17, 0.6f, 3), new Vec3(0, 6.3f, -18), new Rgba(0.55f, 0.2f, 0.2f));
            World.Box(t, new Vec3(1.6f, 2.6f, 0.2f), new Vec3(0, 1.3f, -17.9f), ModeBase.DarkWood);
            // (lobby.gd:94-96 letters the model house's front at z -20.55, one-sided; on the old facade that is behind its
            // wall, so the letters go on the facade's front, above the door)
            World.LabelText(t, "SMUCKODOME", new Vec3(0, 4.55f, -17.94f), 150, new Rgba(1, 0.95f, 0.6f), false, doubleSided: false);
            World.LabelText(t, "Smuck Happens.", new Vec3(0, 3.35f, -17.94f), 64, new Rgba(1, 0.75f, 0.45f), false, doubleSided: false);
            // Trees: solid trunks on every peer (the dedicated server too)
            foreach (var p in Trees)
                Trunk(t, p);
            // (the mirror corner, lobby.gd:134-140, is App/Yard/Mirror: the booth and its MIRROR buttons, P4-YARD-17)
            // Hall of Fame board (text from the server's party ledger: P4-YARD-16)
            World.Box(t, new Vec3(6.5f, 6.0f, 0.3f), new Vec3(-13.5f, 3.0f, -15.0f), ModeBase.DarkWood);
            var hof = World.Label(t, "HALL OF FAME", new Vec3(-13.5f, 3.2f, -14.8f), 30, new Rgba(1, 0.95f, 0.75f), false);
            if (hof != null)
                hof.name = "Board";   // (game.gd _c_board sets its text, fitted to the 6.5 x 6 m board: LobbyMode.SetHallBoard)
        }

        /// <summary>A tree: the trunk collider (Godot static layer 1, named "tree"), and a stand-in crown when drawing.</summary>
        static void Trunk(Transform t, Vec3 p)
        {
            var g = new GameObject("tree");
            g.transform.SetParent(t, false);
            g.transform.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(p + new Vec3(0, (TrunkY0 + TrunkY1) * 0.5f, 0));
            var cap = g.AddComponent<CapsuleCollider>();
            cap.radius = TrunkR;
            cap.height = TrunkY1 - TrunkY0 + TrunkR * 2f;
            if (World.Draws)
            {
                World.Cyl(t, TrunkR, 3.4, p + new Vec3(0, 1.7f, 0), new Rgba(0.4f, 0.28f, 0.18f), default, false);
                World.Box(t, new Vec3(4.5f, 4.0f, 4.5f), p + new Vec3(0, 5.2f, 0), new Rgba(0.25f, 0.5f, 0.22f), default, false);
            }
        }
    }
}
