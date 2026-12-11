// Shared readers / writers for the casino_poker golden data (tools/port_export/casino_poker.gd _state_in / _dump).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    internal static class PkData
    {
        public static readonly string[] Names = { "Ann", "Bob", "Zoë", "", "Cy", "日本", "Earl", "Dot", "Moe" };
        public static readonly long[] Pids = { 11, 12, 13, 14, 15, 16, 17, 18, 19 };

        static GdDict<long, long> LongPairs(JsonElement e)
        {
            var d = new GdDict<long, long>();
            foreach (var p in e.List())
                d[p.Long(0)] = p.Long(1);
            return d;
        }

        /// <summary>A table from its input form.</summary>
        public static PokerTable Table(JsonElement e)
        {
            var t = new PokerTable();
            var occ = e.List("occ");
            var hs = e.List("hs");
            for (int i = 0; i < PokerTable.Seats; i++)
            {
                var o = occ[i];
                t.Occ[i] = o.GetArrayLength() == 0 ? null : new PkSeat
                {
                    Pid = o.Long(0), Name = o.Str(1), Stack = o.Long(2), Buy = o.Long(3), Out = o[4].GetBoolean(), To = o.Long(5),
                    New = o[6].GetBoolean(), Free = o.Long(7),
                };
                var h = hs[i];
                t.Hs[i] = new PkHand
                {
                    Pid = h.Long(0), Live = h[1].GetBoolean(), Fold = h[2].GetBoolean(), Allin = h[3].GetBoolean(), Acted = h[4].GetBoolean(),
                    Lock = h[5].GetBoolean(), Bet = h.Long(6), Tot = h.Long(7), Cards = h[8].IntList(), Last = h.Str(9), Shown = h[10].GetBoolean(),
                    Ftot = h.Long(11), Away = h[12].GetBoolean(),
                };
                var pend = e.List("pend")[i];
                foreach (var p in pend[0].EnumerateArray())
                    t.Kps[i].Pend[p.Long(0)] = p.Long(1);
                foreach (var p in pend[1].EnumerateArray())
                    t.Kps[i].Typing[p.GetInt64()] = true;
            }
            foreach (var p in e.List("claims"))
                t.Claims[p.Int(0)] = p.Long(1);
            t.Stage = e.Str("stage");
            t.StageT = e.Double("stage_t");
            t.Dealer = e.Int("dealer");
            t.Actor = e.Int("actor");
            t.ActT = e.Double("act_t");
            t.CurBet = e.Long("cur_bet");
            t.MinRaise = e.Long("min_raise");
            t.Board = e.IntList("board");
            t.Deck = e.IntList("deck");
            t.HandNo = e.Long("hand_no");
            t.Order = e.IntList("order");
            var r = e.Get("result");
            if (r.EnumerateObject().Any())
            {
                t.Result = new PkResult();
                foreach (var w in r.List("won"))
                    t.Result.Won.Add((w.Int(0), w.Long(1)));
                if (r.Has("name"))
                    t.Result.Name = r.Str("name");
                if (r.Has("desc"))
                    t.Result.Desc = r.Str("desc");
            }
            var st = e.LongList("st");
            t.St = new PkStats { Hands = st[0], Showdowns = st[1], SidePots = st[2], Timeouts = st[3], Buyins = st[4], Cashouts = st[5], AwayPaid = st[6] };
            t.Rng.State = e.Long("rng");
            t.Escrow = LongPairs(e.Get("escrow"));
            t.FreeHeld = LongPairs(e.Get("free_held"));
            t.Wallets = e.LongList("wallets");
            foreach (var n in e.List("nights"))
                t.Nights[n.Long(0)] = new NightRow { Won = n.Long(1), Lost = n.Long(2), Best = n.Long(3) };
            return t;
        }

        static List<object> Pairs(GdDict<long, long> d) => d.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();

        public static Dictionary<string, object?> Result(PkResult? r)
        {
            var d = new Dictionary<string, object?>();
            if (r == null)
                return d;
            d["won"] = r.Won.Select(w => (object)new List<long> { w.Place, w.Net }).ToList();
            if (r.Name != null)
                d["name"] = r.Name;
            if (r.Desc != null)
                d["desc"] = r.Desc;
            return d;
        }

        /// <summary>casino_poker.gd _dump (clears the logs).</summary>
        public static Dictionary<string, object?> Dump(PokerTable t)
        {
            var d = new Dictionary<string, object?>
            {
                ["occ"] = t.Occ.Select(o => (object)(o == null ? new List<object>() : new List<object> { o.Pid, o.Name, o.Stack, o.Buy, o.Out, o.To, o.New, o.Free })).ToList(),
                ["hs"] = t.Hs.Select(h => (object)new List<object> { h.Pid, h.Live, h.Fold, h.Allin, h.Acted, h.Lock, h.Bet, h.Tot, h.Cards.ToList(), h.Last, h.Shown, h.Ftot, h.Away }).ToList(),
                ["claims"] = t.Claims.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
                ["stage"] = t.Stage, ["stage_t"] = t.StageT, ["dealer"] = t.Dealer, ["actor"] = t.Actor, ["act_t"] = t.ActT,
                ["cur_bet"] = t.CurBet, ["min_raise"] = t.MinRaise, ["board"] = t.Board.ToList(), ["deck"] = t.Deck.ToList(),
                ["hand_no"] = t.HandNo, ["order"] = t.Order.ToList(), ["result"] = Result(t.Result),
                ["st"] = new List<long> { t.St.Hands, t.St.Showdowns, t.St.SidePots, t.St.Timeouts, t.St.Buyins, t.St.Cashouts, t.St.AwayPaid },
                ["rng"] = t.Rng.State, ["escrow"] = Pairs(t.Escrow), ["free_held"] = Pairs(t.FreeHeld),
                ["pend"] = t.Kps.Select(k => (object)new List<object>
                {
                    k.Pend.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(), k.Typing.Keys().ToList(),
                }).ToList(),
                ["holes"] = t.Holes.Select(h => (object)new List<object> { h.Pid, h.Hand, h.Place, h.Cards.ToList() }).ToList(),
                ["credits"] = t.Credits.Select(c => (object)new List<long> { c.Pid, c.N, c.Free }).ToList(),
                ["settles"] = t.Settles.Select(s => (object)new List<object> { s.Tid, s.Pid, s.Stake, s.Pay, s.SaveNow }).ToList(),
                ["flashes"] = t.Flashes.OrderBy(f => f.Place).Select(f => (object)new List<object> { f.Place, f.Pid, f.Text }).ToList(),
            };
            t.Holes.Clear();
            t.Credits.Clear();
            t.Settles.Clear();
            t.Flashes.Clear();
            return d;
        }

        public static List<object> Nights(PokerTable t) =>
            t.Nights.Select(kv => (object)new List<long> { kv.Key, kv.Value.Won, kv.Value.Lost, kv.Value.Best }).ToList();

        /// <summary>casino_poker.gd _seat: as on_bet does after casino.try_bet (test code, not a card).</summary>
        public static void Seat(PokerTable t, int i, long pid, long stack, long free)
        {
            t.Occ[i] = new PkSeat
            {
                Pid = pid, Name = Names[System.Array.IndexOf(Pids, pid)], Stack = stack, Buy = stack, Out = false, To = 0, New = t.InHand(), Free = free,
            };
            t.Claims[i] = pid;
            t.Esc(i);
            if (t.Stage == "wait")
                t.MaybeStart();
        }

        /// <summary>One op of casino_poker.gd _step / _hand.</summary>
        public static void Step(PokerTable t, JsonElement op)
        {
            switch (op.Str(0))
            {
                case "act": t.Act(op.Int(1), op.Str(2), op.Long(3)); break;
                case "tick": t.Tick(op.Double(1)); break;
                case "seat": Seat(t, op.Int(1), op.Long(2), op.Long(3), op.Long(4)); break;
                default: t.Leave(op.Int(1)); t.Claims.Remove(op.Int(1)); break;
            }
        }
    }
}
