// games/floor_is_lava/procgen.gd: the tower generator. Ported so far: the floor order and hole_rect (the room
// layouts themselves are LavaRooms.cs). The rest (gen_floor, the ways up, the room groups' placement, validate) is
// listed in port/INVENTORY.md L1-23.
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    public static partial class LavaProcgen
    {
        /// <summary>procgen.gd:39 NF: floors in the tower.</summary>
        public const int NF = 7;
        /// <summary>procgen.gd:40 THEMES.</summary>
        public static readonly string[] Themes = { "garage", "kitchen", "kids", "laundry", "living", "library", "attic" };

        /// <summary>procgen.gd:127 floor_order: the theme on each floor: garage, five shuffled, attic.</summary>
        public static List<int> FloorOrder(long tseed)
        {
            if (tseed == 0)
                return new List<int> { 0, 1, 2, 3, 4, 5, 6 };
            var r = new Seeded(tseed, new object[] { "fil", "order" });
            var output = new List<int> { 0 };
            output.AddRange(r.Shuffled(new[] { 1, 2, 3, 4, 5 }));
            output.Add(6);
            return output;
        }

        /// <summary>procgen.gd:476 hole_rect: [x, z, w, d] -> the hatch's rect.</summary>
        public static Rect2 HoleRect(IReadOnlyList<double> h) =>
            new Rect2((float)(h[0] - h[2] * 0.5), (float)(h[1] - h[3] * 0.5), (float)h[2], (float)h[3]);
    }
}
