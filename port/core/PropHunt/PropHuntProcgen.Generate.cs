using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.PropHunt
{
    /// <summary>
    /// games/prop_hunt/procgen.gd part B: generate (:419-434), _try (:437-610), _set_kind, _all_fit, _relocate (:629-694),
    /// _inner_normal (:698-703), _kind_ok (:707-716), _fp (:719-720), _fits (:745-774), validate (:814-863),
    /// reachable (:867-879), grid (:883-892). Part A (PropHuntProcgen.cs) has the tables, the plan and obb_overlap.
    /// The walk grid is port/core/Procgen/Walk.cs (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public sealed partial class PropHuntProcgen
    {
        /// <summary>:419-434 generate(s): seed 0 = the classic house; MAX_ATT failures = the classic house, fallback.</summary>
        public GenerateResult Generate(long s) => throw new NotImplementedException();

        /// <summary>:698-703 _inner_normal: the unit normal of wall line L into `room` at p, or zero.</summary>
        public static Vector2 InnerNormal(LineDef l, string room, Vector2 p) => throw new NotImplementedException();

        /// <summary>:814-863 validate: "" when fine, else why ("kind_count", "kind_room", "total", "spots",
        /// "wall_overlap", "fixture_overlap", "doorway", "piece_overlap", "blocked", "unreachable_piece").
        /// plan null = CLASSIC_PLAN. Leaves that plan in use (it calls _use_plan).</summary>
        public string Validate(IReadOnlyList<PieceRow> rows, IReadOnlyList<int>? plan = null) => throw new NotImplementedException();
    }
}
