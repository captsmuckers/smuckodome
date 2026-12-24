// Card L1-39 slots: scripts/lobby/casino/slots.gd rules -> port/core/Casino/SlotsRules.cs,
// against golden/casino_slots (tools/port_export/casino_slots.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class SlotsRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_slots", "consts", item => new
        {
            syms = SlotsRules.Syms,
            strips = SlotsRules.Strips,
            n = SlotsRules.N,
            three = SlotsRules.Three,
            dogs = SlotsRules.Dogs,
            tease = SlotsRules.Tease,
            bets = SlotsRules.Bets,
            min_bet = SlotsRules.MinBet,
            max_bet = SlotsRules.MaxBet,
            start_bet = SlotsRules.StartBet,
            jackpot_seed = SlotsRules.JackpotSeed,
            jackpot_cut = SlotsRules.JackpotCut,
            spray = SlotsRules.Spray,
            spray_n = SlotsRules.SprayN,
            stop = SlotsRules.Stop,
            tease_stop = SlotsRules.TeaseStop,
        }, names: Renamed.Slots);

        [Test]
        public void Lines() => Golden.Run("casino_slots", "lines", item =>
        {
            var stops = item.In.IntList("stops");
            var s = SlotsRules.NamesOf(stops);
            long code = SlotsRules.Pack(stops);
            return new
            {
                names = s,
                pays = SlotsRules.Pays(s),
                teases = SlotsRules.Teases(s),
                near = SlotsRules.NearMiss(stops),
                stop2 = SlotsRules.StopAt(2, s),
                code,
                unpack = SlotsRules.Unpack(code),
            };
        }, names: Renamed.Slots);

        [Test]
        public void Stops() => Golden.Run("casino_slots", "stops", item =>
        {
            if (item.In.Has("r") && item.In.Has("stop"))
                return (object)new { sym = SlotsRules.Sym(item.In.Int("r"), item.In.Int("stop")) };
            if (item.In.Has("names"))
                return new { stop_at = SlotsRules.StopAt(item.In.Int("r"), item.In.StrList("names")) };
            if (item.In.Has("code"))
                return new { unpack = SlotsRules.Unpack(item.In.Long("code")) };
            return new { pack = SlotsRules.Pack(item.In.IntList("stops")) };
        });

        [Test]
        public void Roll() => Golden.Run("casino_slots", "roll", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var rolls = new List<List<int>>();
            for (int i = 0; i < item.In.Int("n"); i++)
                rolls.Add(SlotsRules.RollStops(rng));
            return new { rolls, state = rng.State };
        });

        [Test]
        public void Exact() => Golden.Run("casino_slots", "exact", item =>
        {
            if (!item.In.Has("n"))
            {
                var e = SlotsRules.Exact();
                return (object)new { rtp = e.Rtp, hit = e.Hit, jackpot_1_in = e.Jackpot1In };
            }
            var r = SlotsRules.LabRtp(item.In.Int("n"), item.In.Long("seed"));
            var top = new List<object>();
            foreach (var kv in r.WinsByMult)
                top.Add(new object[] { kv.Key, kv.Value });
            return new
            {
                rtp = r.Rtp,
                @base = r.Base,
                exact = r.Exact,
                exact_hit = r.ExactHit,
                jackpot_rtp = r.JackpotRtp,
                hit = r.Hit,
                near_miss = r.NearMiss,
                tease = r.Tease,
                jackpots = r.Jackpots,
                jackpot_1_in = r.Jackpot1In,
                wins_by_mult = top,
                ok = r.Ok,
            };
        }, Tol.Exact);

        [Test]
        public void Spins() => Golden.Run("casino_slots", "spins", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            int bet = item.In.Int("bet");
            long pot = SlotsRules.JackpotAfterBet(item.In.Long("jackpot"), bet);
            var rolled = SlotsRules.RollStops(rng);
            var stops = item.In.Bool("force_jackpot") ? new List<int> { 8, 1, 10 } : rolled;
            var res = SlotsRules.Resolve(pot, bet, SlotsRules.NamesOf(stops));
            var spray = new List<object>();
            if (res.Mult == -1)
                foreach (var c in SlotsRules.SprayOut(rng, res.Sprayed))
                    spray.Add(new object[] { c.Chips, 4 });
            return new
            {
                rolled,
                pot_after_bet = pot,
                settles = new List<object> { new object[] { 4, bet, res.Pay, res.Solo } },
                jackpot = res.Jackpot,
                spray,
                state = rng.State,
                store = res.Jackpot,
            };
        });
    }
}
