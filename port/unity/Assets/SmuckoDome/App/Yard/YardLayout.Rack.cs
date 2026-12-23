using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>THE YARD's toy corner: the rack, the balloon post, the trampoline, the grill and the pool.</summary>
    public static partial class YardLayout
    {
        /// <summary>The looks over it all, where something draws (YardGear).</summary>
        static readonly System.Collections.Generic.List<GameObject> _plain = new System.Collections.Generic.List<GameObject>();

        static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f);

        /// <summary>The last yard built here: its looks (Toys draws them on; null where nothing draws).</summary>
        public static YardGear? Gear { get; private set; }

        /// <summary>lobby.gd:151-153: the grill and the kiddie pool (the pool washes paint off).</summary>
        static void Fire(Transform t)
        {
            // Grill and the sad kiddie pool (the pool washes paint off)
            _plain.Clear();
            _plain.Add(World.Cyl(t, 0.5, 0.9, new Vec3(-12, 0.45f, 6), ModeBase.Black));
            _plain.Add(World.Cyl(t, 1.8, 0.35, new Vec3(-11, 0.17f, -1), new Rgba(0.3f, 0.7f, 1.0f)));
        }

        /// <summary>yard.gd:79-94 _rack: the workbench, pegboard, balloon post and trampoline.</summary>
        static void Rack(Transform t)
        {
            var r = Y.Rack;
            float bh = (float)Y.BenchH;
            _plain.Add(World.Box(t, new Vec3(7.2f, 0.1f, 1.1f), r + new Vec3(0, bh, 0), Wood));
            foreach (float lx in new[] { -3.4f, 3.4f })
                foreach (float lz in new[] { -0.45f, 0.45f })
                    _plain.Add(World.Box(t, new Vec3(0.12f, bh, 0.12f), r + new Vec3(lx, bh * 0.5f, lz), Dark, default, false));
            _plain.Add(World.Box(t, new Vec3(7.2f, 1.7f, 0.08f), r + new Vec3(0, bh + 1.0f, -0.62f), new Rgba(0.78f, 0.62f, 0.42f)));
            _plain.Add(World.Cyl(t, 0.07, 1.5, Y.BalloonPost + new Vec3(0, 0.75f, 0), new Rgba(0.9f, 0.9f, 0.9f)));
            var tp = Y.Tramp;
            float top = (float)Y.TrampTop;
            _plain.Add(World.Cyl(t, Y.TrampR, top, tp + new Vec3(0, top * 0.5f, 0), new Rgba(0.2f, 0.45f, 0.85f)));
            _plain.Add(World.Cyl(t, Y.TrampR - 0.15, 0.04, tp + new Vec3(0, top + 0.01f, 0), new Rgba(0.1f, 0.1f, 0.12f), default, false));
            Gear = YardGear.Build(t, _plain);
            _plain.Clear();
        }
    }
}
