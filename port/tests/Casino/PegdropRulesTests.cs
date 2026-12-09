// Card L1-39 pegdrop: scripts/lobby/casino/pegdrop.gd rules -> port/core/Casino/PegdropRules.cs,
// against golden/casino_pegdrop (tools/port_export/casino_pegdrop.gd).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PegdropRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_pegdrop", "consts", item => new
        {
            pays = PegdropRules.Pays,
            odds = PegdropRules.Odds,
            min_bet = PegdropRules.MinBet,
            max_bet = PegdropRules.MaxBet,
            cost = PegdropRules.Cost,
            pos_u = PegdropRules.PosU,
            cooldown = PegdropRules.Cooldown,
            w = PegdropRules.W,
            h = PegdropRules.H,
            slot_h = PegdropRules.SlotH,
            ball_r = PegdropRules.BallR,
            peg_r = PegdropRules.PegR,
            div_r = PegdropRules.DivR,
            entry_v = PegdropRules.EntryV,
            g = PegdropRules.G,
            rest = PegdropRules.Rest,
            settle = PegdropRules.Settle,
            drop_t = PegdropRules.DropT,
            bins = PegdropRules.Bins,
            limit = PegdropRules.Limit,
        });

        [Test]
        public void Roll() => Golden.Run("casino_pegdrop", "roll", item =>
        {
            if (item.In.Has("lab"))
            {
                var r = PegdropRules.LabRtp(item.In.Int("lab"));
                return (object)new { rtp = r.Rtp, slots = r.Slots, ok = r.Ok };
            }
            var rng = new GodotRng(item.In.Long("seed"));
            var slots = new List<int>();
            for (int i = 0; i < item.In.Int("n"); i++)
                slots.Add(PegdropRules.RollSlot(rng));
            return new { slots, state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Bet() => Golden.Run("casino_pegdrop", "bet", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var r = PegdropRules.RollBet(rng, item.In.Double("u"), item.In.Bool("drunk"));
            return new { lu = r.Lu, slot = r.Slot, pay = PegdropRules.PayOf(item.In.Int("stake"), r.Slot), state = rng.State };
        });

        [Test]
        public void Pegs() => Golden.Run("casino_pegdrop", "pegs", item =>
        {
            if (item.In.Has("s"))
            {
                var seq = new List<long>();
                long x = item.In.Long("s");
                for (int m = 0; m < 20; m++)
                {
                    x = PegdropRules.Lcg(x);
                    seq.Add(x);
                }
                return (object)new { seq };
            }
            if (item.In.Has("u"))
            {
                double u = item.In.Double("u");
                return new { slot_of = PegdropRules.SlotOf(u), u_to_lu = PegdropRules.UToLu(u) };
            }
            if (item.In.Has("lu"))
            {
                int lu = item.In.Int("lu");
                return new { lu_to_u = PegdropRules.LuToU(lu), bin_of = PegdropRules.BinOf(lu) };
            }
            var rows = new List<object>();
            foreach (var r in PegdropRules.PegRows())
                rows.Add(new object[] { r.V, r.Pegs });
            return new { pegs = V2s(PegdropRules.Pegs()), rows };
        }, Tol.Exact);

        [Test]
        public void Sim() => Golden.Run("casino_pegdrop", "sim", item =>
        {
            int lu = item.In.Int("lu"), lv = item.In.Int("lv"), sd = item.In.Int("seed");
            var r = PegdropRules.Sim(lu, lv, sd, true);
            var r2 = PegdropRules.Sim(lu, lv, sd, false);
            return new
            {
                slot = r.Slot,
                t = r.T,
                end = new[] { r.End.X, r.End.Y },
                hits = r.Hits,
                path = V2s(r.Path),
                nopath_slot = r2.Slot,
                nopath_len = r2.Path.Count,
            };
        }, Tol.Exact);

        [Test]
        public void Pack() => Golden.Run("casino_pegdrop", "pack", item =>
        {
            var a = item.In.Get("a");
            long code = PegdropRules.Pack(a.Int(0), a.Int(1), a.Int(2), a.Int(3), a.Int(4), a.Double(5));
            return new { code, unpack = PegdropRules.Unpack(code) };
        }, Tol.Exact);

        static List<float[]> V2s(List<Vector2> l)
        {
            var o = new List<float[]>();
            foreach (var v in l)
                o.Add(new[] { v.X, v.Y });
            return o;
        }
    }
}
