// scripts/lobby/casino/layout.gd:143-188 at / inside / in_wing / in_back / wall_box / on_door / at_exit / slot_pos / stool_pos
// -> port/core/Casino/CasinoLayout.cs, against golden/casino_layout (tools/port_export/casino_layout.gd). Card P4-CAS-07.
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CasinoLayoutTests
    {
        static Vector3 V(JsonElement e, string k)
        {
            var l = e.DoubleList(k);
            return new Vector3((float)l[0], (float)l[1], (float)l[2]);
        }

        static List<double> L(Vector3 v) => new List<double> { v.X, v.Y, v.Z };

        [Test]
        public void Zones() => Golden.Run("casino_layout", "zones", item =>
        {
            var p = V(item.In, "p");
            return new
            {
                inside = CasinoLayout.Inside(p), wing = CasinoLayout.InWing(p), back = CasinoLayout.InBack(p),
                door = CasinoLayout.OnDoor(p), exit = CasinoLayout.AtExit(p),
            };
        });

        [Test]
        public void Places() => Golden.Run("casino_layout", "places", item =>
        {
            switch (item.In.Str("op"))
            {
                case "slot":
                    int i = item.In.Int("i");
                    return new { slot = L(CasinoLayout.SlotPos(i)), stool = L(CasinoLayout.StoolPos(i)) };
                case "at":
                    return L(CasinoLayout.At(V(item.In, "v")));
                default:
                    var b = CasinoLayout.WallBox();
                    return new { position = L(b.Position), size = L(b.Size) };
            }
        }, Tol.Exact);
    }
}
