// scripts/lobby/casino/blackjack.gd:69-120 _ang / seat_pos / spot / con_frame / on_con / total_pos -> port/core/Casino/BjSeats.cs,
// against golden/casino_blackjack (tools/port_export/casino_blackjack.gd). Card P4-CAS-02a.
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BjSeatsTests
    {
        static List<double> L(Vector3 v) => new List<double> { v.X, v.Y, v.Z };

        [Test]
        public void Seats() => Golden.Run("casino_blackjack", "seats", item =>
        {
            int i = item.In.Int("i");
            var f = BjSeats.ConFrame(i);
            var on = new List<object>();
            foreach (var uz in item.In.List("uz"))
                on.Add(L(BjSeats.OnCon(f, uz.Double(0), uz.Double(1))));
            return new
            {
                seat = L(BjSeats.SeatPos(i)), spot = L(BjSeats.Spot(i)),
                frame = new { c = L(f.C), n = L(f.N), d = L(f.D), right = L(f.Right), @out = L(f.Out) },
                on_con = on, total = L(BjSeats.TotalPos(i)),
            };
        }, Tol.Exact);
    }
}
