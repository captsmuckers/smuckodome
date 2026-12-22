#nullable enable
using System;
using SmuckoDome.Game.Camera;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// Look behind you (held): whatever the chase camera did this frame, seen from the other side of the kart. A turn of half a circle around
    /// it, there and gone in one frame; the chase camera never knows (<see cref="Off"/> before its step, <see cref="Set"/> after it).
    /// </summary>
    public sealed class KartRearView
    {
        /// <summary>The view is turned round now.</summary>
        public bool On { get; private set; }

        public void Off(IChaseRig rig)
        {
            if (On)
                rig.Yaw = (float)(rig.Yaw - Math.PI);
            On = false;
        }

        public void Set(IChaseRig rig, bool back)
        {
            On = back;
            if (back)
                rig.Yaw = (float)(rig.Yaw + Math.PI);
        }
    }
}
