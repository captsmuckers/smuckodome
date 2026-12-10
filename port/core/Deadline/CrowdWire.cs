using System;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-14: crowd.gd:483-511 send(): u16 count, 12 bytes per coworker (id u16, kind u8, x s16 cm, z s16 cm,
    /// y u8 dm, yaw u8, hp u8, state u8, speed u8 dm/s), u16 deaths + 4 bytes each (little-endian, Godot's encode_*).
    /// The delivery (_c_crowd to every peer) stays engine side. Gate: DeadlineCrowdTests.Sessions ("sent").
    /// </summary>
    public sealed partial class CrowdSim
    {
        /// <summary>crowd.gd:483-505 build the packet, clear the deaths, count it.</summary>
        public byte[] Send() => throw new NotImplementedException();
    }
}
