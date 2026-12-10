using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>pb_bots.gd:236-254 _walkable: five rays between two feet points (PhysX in Unity, a table in the test).</summary>
    public interface IPbNavWorld
    {
        bool Walkable(Vector3 a, Vector3 b);
    }

    /// <summary>
    /// scripts/modes/paintball/pb_bots.gd, the waypoint graph (card P4-PB-07): 199 NAV_LINK, 257-281 _links (cached on
    /// the map), 284-327 _path (Dijkstra over the links), 331-346 _near, 374-389 _nearest_refill, 393-410 _cover_spot.
    /// Golden: port/golden/pb_bots/{links,near,path,refill,cover}.json.
    /// </summary>
    public static class PbNav
    {
        /// <summary>pb_bots.gd:199 waypoints further apart than this are never linked.</summary>
        public const double NavLink = 24.0;

        /// <summary>pb_bots.gd:257-281 _links.</summary>
        public static List<List<(int To, double Cost)>> Links(PbMapData m, IPbNavWorld w) => throw new NotImplementedException();

        /// <summary>pb_bots.gd:284-327 _path: waypoint indices, [] when there is none.</summary>
        public static List<int> Path(PbMapData m, IPbNavWorld w, Vector3 from, Vector3 goal) => throw new NotImplementedException();

        /// <summary>pb_bots.gd:331-346 _near: the nearest few waypoints a body at pos can walk to.</summary>
        public static List<int> Near(PbMapData m, IPbNavWorld w, Vector3 pos) => throw new NotImplementedException();

        /// <summary>pb_bots.gd:374-389 _nearest_refill (team 0/1).</summary>
        public static Vector3 NearestRefill(PbMapData m, int team, Vector3 pos, IReadOnlyList<PbPickup> pickups)
            => throw new NotImplementedException();

        /// <summary>pb_bots.gd:393-410 _cover_spot (enemy null: the enemy base). All +inf (Vector3.INF) = none.</summary>
        public static Vector3 CoverSpot(PbMapData m, int team, Vector3 pos, Vector3? enemy) => throw new NotImplementedException();
    }
}
