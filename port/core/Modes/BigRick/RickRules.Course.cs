using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-03 (group A1, PHASE4 "BrRules.Course.cs"): courses, HP, spawns, the round machine hooks, the win.
    public static partial class RickRules
    {
        /// <summary>game.gd:463 _wide: the pose's mouth is WIDE OPEN (&gt;= 0.5).</summary>
        public static bool Wide(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:467 _mouth_r.</summary>
        public static double MouthRadius(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:471 mouth_pos: the mouth socket (RickRig).</summary>
        public static Vector3 MouthPos(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:552 spawn_point.</summary>
        public static Vector3 SpawnPoint(int idx) => throw new NotImplementedException();

        /// <summary>game.gd:556-617 setup_round: the course's clock and HP, fresh food (tables, cooler melons), Rick home,
        /// nobody held or eaten, the kegs' hoses from MAIN COURSE on.</summary>
        public static void SetupRound(RickWorld w, int n) => throw new NotImplementedException();

        /// <summary>game.gd:620-652 round_tick: every rules tick of a course in play, then the course's end (a notch:
        /// end_round([]); DESSERT at 0: the win; at FINISH_AT: the cake finale).</summary>
        public static void RoundTick(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:751-761 _win: out cold (once).</summary>
        public static void Win(RickWorld w, string how) => throw new NotImplementedException();

        /// <summary>game.gd:784-789 _set_pose (again: replay the clip).</summary>
        public static void SetPose(RickState s, string n, bool again = false) => throw new NotImplementedException();

        /// <summary>game.gd:3560-3562 _cake_needed: hands the cake needs for this crew.</summary>
        public static int CakeNeeded(int crewN) => throw new NotImplementedException();

        /// <summary>game.gd:3701-3714 _spawns_ok: every start spot for n is on the lawn, inside the fence, clear of the
        /// grill, the pool, the trampoline and each other.</summary>
        public static bool SpawnsOk(int n) => throw new NotImplementedException();

        /// <summary>game.gd:3004-3016 _spawn_hoses: a beer hose prop at each keg (Spawn calls named "Beer Hose").</summary>
        public static void SpawnHoses(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3019-3024 _despawn_hoses.</summary>
        public static void DespawnHoses(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3027-3029 _hose_home: where keg i's hose hangs.</summary>
        public static Vector3 HoseHome(int i) => throw new NotImplementedException();

        /// <summary>game.gd:2843-2851 _freeze: kinematic in his hand / mouth (knocked 0.5), or let go (still).</summary>
        public static void Freeze(RickWorld w, RickBody p, bool on) => throw new NotImplementedException();
    }
}
