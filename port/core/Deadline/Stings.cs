using System;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-08: games/deadline/stings.gd (13-108), the synthesized cues as 16-bit mono samples at <see cref="Rate"/>
    /// (the engine wraps them in an AudioClip and caches them). The mix buffer is float32 (PackedFloat32Array: store each
    /// sum as float), the math double; "click" and "whirr" draw the global randf() per sample from `g`. Unknown names:
    /// one second of silence. Golden: deadline_stings/sounds (tools/port_export/deadline_stings.gd); gate:
    /// DeadlineStingsTests.
    /// </summary>
    public static class Stings
    {
        /// <summary>stings.gd:7</summary>
        public const int Rate = 22050;

        /// <summary>stings.gd:13-80 get_sound (no cache here).</summary>
        public static short[] GetSound(string name, GodotGlobalRandom g) => throw new NotImplementedException();
    }
}
