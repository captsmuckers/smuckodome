using System;
using SmuckoDome.Game.World;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>Card P4-FIL-26 (pk_lab.gd / reach_lab.gd) and the net labs (P4-FIL-25 lava_jump_net): see the partials.</summary>
    public sealed partial class FloorIsLavaMode
    {
        void PkBuild() { }
        void PkTick(double dt) { }
        void LabJnetTick(double dt) { }
    }
}
