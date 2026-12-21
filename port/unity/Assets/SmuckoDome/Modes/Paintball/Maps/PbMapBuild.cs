using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball.Maps
{
    /// <summary>What a map builder needs from the mode (pb_map.gd's `m`: the mode node).</summary>
    public interface IPbMapHost
    {
        /// <summary>The mode's node: level geometry goes under it.</summary>
        Transform Root { get; }
        /// <summary>mode.gd wall_in(lo, hi): the hard walls round the level.</summary>
        void WallIn(Vec3 lo, Vec3 hi);
        /// <summary>mode.gd:347 furniture(pname, d, pos, yaw): a prop the server spawns (props() only).</summary>
        void Furniture(string pname, GdDict<string, object?> d, Vec3 pos, double yawDeg = 0.0);
    }

    /// <summary>
    /// scripts/modes/paintball/pb_map.gd (card P4-PB-10): one map's level builder. The map's DATA (bases, nav, cover,
    /// hedges...) is Core's <see cref="PbMapData"/> (PaintballRules.MakeMap); this class only builds what you see and
    /// collide with (build, every peer) and the server's loose props (props). Models are not in the Unity port yet, so
    /// every model call takes the path Godot takes when the model file is missing (pb_kit.gd fallbacks).
    /// </summary>
    public abstract class PbMapBuild
    {
        public PbMapData Data = null!;
        /// <summary>pb_map.gd ground: the lawn body (the storm makes it slippery).</summary>
        public GameObject? Ground;
        /// <summary>pb_map.gd:94 cage_rect: x / z of the arena cage (size zero = only the hard walls).</summary>
        public Rect CageRect;
        public const double CageH = 40.0;

        /// <summary>pb_map.gd build: geometry, colliders, visuals (every peer).</summary>
        public abstract void Build(IPbMapHost m);
        /// <summary>pb_map.gd props: movable furniture / cover props (server only).</summary>
        public virtual void Props(IPbMapHost m) { }

        /// <summary>maps.gd make(id): the builder for a map id, its data from Core.</summary>
        public static PbMapBuild Make(string id)
        {
            PbMapBuild b = id switch
            {
                "culdesac" => new CuldesacMap(),
                "park" => new ParkMap(),
                "site" => new SiteMap(),
                "mall" => new MallMap(),
                _ => new BackyardMap(),
            };
            b.Data = PaintballRules.MakeMap(b is BackyardMap ? "backyard" : id);
            return b;
        }

        /// <summary>pb_map.gd:97-106 cage: invisible player-only walls (layer 2, friction 0) CAGE_H tall round the fight.</summary>
        public void Cage(IPbMapHost m, double xHalf, double zHalf)
        {
            CageRect = new Rect((float)-xHalf, (float)-zHalf, (float)(xHalf * 2.0), (float)(zHalf * 2.0));
            PbKit.Cage(m.Root, xHalf, zHalf, CageH);
        }
    }
}
