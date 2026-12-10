using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>One ball's handling state (the <c>balls[eid]</c> Dictionary, game.gd:119, :628-629): the rider's peer,
    /// its base mass, cooldowns, last buttons, the rider's yaw, and the keys set later (brace :704, soak :806-807).
    /// Passed by reference, like the Dictionary was.</summary>
    public sealed class BallState
    {
        public int Pid;
        public double Mass;
        public double JumpCd;
        public double DashCd;
        public double DashT;
        public int PrevB;
        public double Yaw;
        /// <summary><c>st.brace</c> (absent before the first step: false).</summary>
        public bool Brace;
        /// <summary><c>st.soak_t</c> / <c>st.soak_cap</c> (absent until a braced hit: 0).</summary>
        public double SoakT;
        public double SoakCap;
    }

    /// <summary>The parts of the ball's rigid body vehicle_step and _punch read and write (Godot space).</summary>
    public sealed class BallBody
    {
        public Vector3 Pos;
        public Vector3 Vel;
        public double Mass;
        public double LinearDamp;
    }

    /// <summary>A <c>game.fx(kind, pos, size)</c> call, in order.</summary>
    public sealed class BallFx
    {
        public string Kind = "";
        public Vector3 Pos;
        public double Size;
    }

    /// <summary>What one vehicle_step did besides the body fields it set: the forces it applied (apply_central_force,
    /// in order), fx, and where it put the rider (<c>d.global_transform</c> = Basis(UP, SeatYaw) at SeatPos, only when
    /// Seat). NetFlags = <c>v.net_flags</c>; the engine also sets <c>v.action_cd = 1.0</c> on every handled step.</summary>
    public sealed class BallStepResult
    {
        public bool Handled;
        public int NetFlags;
        public readonly List<Vector3> Forces = new List<Vector3>();
        public readonly List<BallFx> Fx = new List<BallFx>();
        public bool Seat;
        public double SeatYaw;
        public Vector3 SeatPos;
    }

    /// <summary><c>last_hit[victim]</c> = [attacker pid, clock, "ball"/"pie"] (game.gd:123).</summary>
    public sealed class BumperHit
    {
        public int By;
        public double At;
        public string Kind = "";
    }
}
