// games/floor_is_lava/game.gd 727-733, 788-853, 1367-1390: the slabs with their hatches, the hatch lids, the roof
// (card P4-FIL-06). _room / _room_lights are looks (PC FIL-15): LavaBuild.Room records one op. See LavaBuild.cs.
using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaBuild
    {
        /// <summary>game.gd:727-731 _hits_hatch: does r (local x, z) touch one of floor k's hatches (grown 0.1)?</summary>
        public bool HitsHatch(int k, Rect2 r) => throw new NotImplementedException();

        /// <summary>game.gd:788-813 _slab: a slab (top yTop) with rectangular holes, cut into strips round them; its
        /// boxes go on the mode node ("root").</summary>
        public void SlabBoxes(int k, double yTop, List<List<double>> holes, Rgba col) => throw new NotImplementedException();

        /// <summary>game.gd:817-852 _lids: floor k's hatch lids: a "lid" op each (then, on a client, the lid board and its
        /// latch on the hinge: par "lid"), and the Lids record for the floor (appended).</summary>
        public void LidsOf(int k) => throw new NotImplementedException();

        /// <summary>game.gd:1367-1390 _f_roof: parapets, the water tower and its ladder (a route), AC units, the chimney.</summary>
        public void FRoof(int k) => throw new NotImplementedException();
    }
}
