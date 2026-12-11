// Shared readers for the tw_grid golden data (tools/port_export/tw_grid.gd): "inf" is written as a string.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class TwGridData
    {
        public static byte[] Bytes(JsonElement e, string key) => e.IntList(key).Select(x => (byte)x).ToArray();

        public static float[] Floats(JsonElement e, string key) => e.List(key)
            .Select(x => x.ValueKind == JsonValueKind.String ? float.PositiveInfinity : (float)x.GetDouble()).ToArray();

        /// <summary>A float (or double) as the golden writes it: infinity -> "inf", else the number widened to double.</summary>
        public static object Num(double x) => double.IsPositiveInfinity(x) ? (object)"inf" : x;

        public static List<object> Nums(IEnumerable<float> xs) => xs.Select(x => Num(x)).ToList();
    }
}
