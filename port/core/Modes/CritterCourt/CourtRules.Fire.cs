using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A2 (P4-CC-03): the fire side of the launcher: golden rockets on the court, the muzzle, aim
    /// candidates, firing and launching, a body's capsule axis and the segment maths the hit tests use.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:934-946 _give_rocket with its _dirty mark.</summary>
        public static bool GiveRocket(CcState s, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:949-971 _tick_golds: a human (not in the beat) within 1.1 m of a golden rocket picks it up
        /// if the launcher has room.</summary>
        public static void TickGolds(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:1020-1021 _muzzle.</summary>
        public static Vector3 Muzzle(CcBody p) => throw new NotImplementedException();

        /// <summary>game.gd:1024-1030 _cands: the humans (not in the beat) the aim assist may pick: (position, team).</summary>
        public static List<(Vector3 Pos, int Team)> Cands(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:1033-1045 _fire: a shot along aim_dir (a golden one if the player has one), the reload, the
        /// facing, the recoil impulse.</summary>
        public static void Fire(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1049-1056 launch: a rocket starts flying (server). Returns its id.</summary>
        public static int Launch(CcCtx c, int by, Vector3 pos, Vector3 vel, int team, bool gold = false, bool soft = false)
            => throw new NotImplementedException();

        /// <summary>game.gd:1130-1134 _axis: the capsule axis of a body (low when it lies flat: dives go under rockets).</summary>
        public static (Vector3 Lo, Vector3 Hi) Axis(CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1137-1139 _seg_seg_dist.</summary>
        public static double SegSegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2) => throw new NotImplementedException();

        /// <summary>Geometry3D.get_closest_points_between_segments (Godot 4.7, float32).</summary>
        public static (Vector3 Ps, Vector3 Qt) ClosestPointsBetweenSegments(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1)
            => throw new NotImplementedException();

        /// <summary>Geometry3D.get_closest_point_to_segment (Godot 4.7, float32).</summary>
        public static Vector3 ClosestPointToSegment(Vector3 point, Vector3 a, Vector3 b) => throw new NotImplementedException();
    }
}
