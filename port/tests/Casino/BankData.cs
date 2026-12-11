// Shared readers / writers for the casino_bank golden sessions (tools/port_export/casino_bank.gd _input / _dump / _sessions).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    /// <summary>casino_bank.gd FakeTable.</summary>
    internal sealed class FakeBankTable : IBankTable
    {
        public List<long> Steps { get; set; } = new List<long>();
        public long BetMin { get; set; }
        public long BetMax { get; set; }
        public long Limit { get; set; }
        public bool Open;
        public List<long> Reach = new List<long>();
        public List<string> Kinds = new List<string>();
        public bool GoneOk;
        public List<(long Pid, string Kind, long Amount)> Bets = new List<(long Pid, string Kind, long Amount)>();
        public bool BettingOpen() => Open;
        public bool InRange(long pid) => Reach.Contains(pid);
        public bool Legal(string kind) => Kinds.Contains(kind);
        public void OnBet(long pid, string kind, long amount) => Bets.Add((pid, kind, amount));
        public bool OnGone(long pid) => GoneOk;
    }

    internal static class BankData
    {
        static Wallet W(JsonElement w) => new Wallet
        {
            Chips = w.Long(0), ChipsDay = w.Str(1), PityT = w.Long(2), ChipsGift = w.Long(3), Earned = w.Long(4), Name = w.Str(5),
        };

        static List<object> Wj(Wallet w) => new List<object> { w.Chips, w.ChipsDay, w.PityT, w.ChipsGift, w.Earned, w.Name };

        static GdDict<long, long> Pairs(JsonElement e)
        {
            var d = new GdDict<long, long>();
            foreach (var p in e.List())
                d[p.Long(0)] = p.Long(1);
            return d;
        }

        public static CasinoBank Bank(JsonElement e)
        {
            var b = new CasinoBank { Clock = e.Double("clock"), NowUnix = e.Long("now") };
            foreach (var o in e.List("online"))
                b.Online[o.Long(0)] = new BankEntry { Key = o.Str(1), W = W(o[2]) };
            foreach (var o in e.List("left"))
                b.Left[o.Long(0)] = b.Online.Has(o.Long(0)) ? b.Online[o.Long(0)] : new BankEntry { Key = o.Str(1), W = W(o[2]) };
            foreach (var p in e.List("keys"))
                b.Keys[p.Long(0)] = p.Str(1);
            foreach (var f in e.List("files"))
                b.Files[f.Str(0)] = W(f[1]);
            foreach (var t in e.List("escrow"))
                b.Escrow[t.Str(0)] = Pairs(t[1]);
            foreach (var t in e.List("free_held"))
                b.FreeHeld[t.Str(0)] = Pairs(t[1]);
            foreach (var r in e.List("rows"))
                b.Night.Rows[r.Str(0)] = new NightRow
                {
                    Name = r.Str(1), Stack = r.Long(2), Lost = r.Long(3), Won = r.Long(4), Best = r.Long(5), Drinks = r.Long(6), Played = r[7].GetBoolean(),
                };
            foreach (var p in e.LongList("bots"))
                b.Bots.Add(p);
            foreach (var p in e.List("names"))
                b.Names[p.Long(0)] = p.Str(1);
            foreach (var p in e.LongList("players"))
                b.Players.Add(p);
            foreach (var t in e.List("tables"))
                b.Tables[t.Str(0)] = new FakeBankTable
                {
                    Steps = t[1].EnumerateArray().Select(x => x.GetInt64()).ToList(), BetMin = t.Long(2), BetMax = t.Long(3), Limit = t.Long(4),
                    Open = t[5].GetBoolean(), Reach = t[6].EnumerateArray().Select(x => x.GetInt64()).ToList(), Kinds = t[7].EnumerateArray().Select(x => x.GetString()!).ToList(),
                    GoneOk = t[8].GetBoolean(),
                };
            return b;
        }

        static List<object> P(GdDict<long, long> d) => d.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();

        public static Dictionary<string, object?> Dump(CasinoBank b)
        {
            var bets = new List<object>();
            foreach (var kv in b.Tables)
            {
                var t = (FakeBankTable)kv.Value;
                foreach (var x in t.Bets)
                    bets.Add(new List<object> { kv.Key, x.Pid, x.Kind, x.Amount });
                t.Bets.Clear();
            }
            var d = new Dictionary<string, object?>
            {
                ["online"] = b.Online.Select(kv => (object)new List<object> { kv.Key, kv.Value.Key, Wj(kv.Value.W) }).ToList(),
                ["left"] = b.Left.Select(kv => (object)new List<object> { kv.Key, kv.Value.Key, Wj(kv.Value.W) }).ToList(),
                ["keys"] = b.Keys.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                ["files"] = b.Files.Select(kv => (object)new List<object> { kv.Key, Wj(kv.Value) }).ToList(),
                ["saved"] = b.Saved.ToList(), ["sent"] = b.Sent.ToList(),
                ["escrow"] = b.Escrow.Select(kv => (object)new List<object> { kv.Key, P(kv.Value) }).ToList(),
                ["free_held"] = b.FreeHeld.Select(kv => (object)new List<object> { kv.Key, P(kv.Value) }).ToList(),
                ["dirty"] = b.Dirty.Keys().ToList(),
                ["rows"] = b.Night.Rows.Select(kv => (object)new List<object>
                {
                    kv.Key, kv.Value.Name, kv.Value.Stack, kv.Value.Lost, kv.Value.Won, kv.Value.Best, kv.Value.Drinks, kv.Value.Played,
                }).ToList(),
                ["stats"] = new List<object>
                {
                    b.Stats.Bets, b.Stats.Rejected.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(), b.Stats.Refunded,
                    b.Stats.Saves, b.Stats.Pity,
                },
                ["logged"] = b.Logged.Keys().ToList(),
                ["rate"] = b.Rate.Select(kv => (object)new List<long> { kv.Key, kv.Value[0], kv.Value[1] }).ToList(),
                ["results"] = b.Results.Select(kv => (object)new List<object> { kv.Key, kv.Value.Tid, kv.Value.Pid, kv.Value.Stake, kv.Value.Pay }).ToList(),
                ["bets"] = bets, ["pops"] = b.Pops.ToList(),
            };
            b.Saved.Clear();
            b.Sent.Clear();
            b.Pops.Clear();
            return d;
        }

        /// <summary>Replays a casino_bank session.</summary>
        public static object Session(GoldenItem item)
        {
            var b = Bank(item.In);
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "wallet":
                    {
                        var w = b.WalletOf(op.Long(1));
                        res = w == null ? new List<object>() : Wj(w);
                        break;
                    }
                    case "chips_of": res = b.ChipsOf(op.Long(1)); break;
                    case "held_total": res = b.HeldTotal(op.Long(1)); break;
                    case "held_on": res = b.HeldOn(op.Str(1), op.Long(2)); break;
                    case "night_row":
                    {
                        var r = b.NightRowOf(op.Long(1));
                        res = r == null ? new List<object>() : new List<object> { r.Name, r.Stack, r.Lost, r.Won, r.Best, r.Drinks, r.Played };
                        break;
                    }
                    case "drop":
                        b.Online.Remove(op.Long(1));
                        b.Players.Remove(op.Long(1));
                        break;
                    case "rejoin":
                        b.Online[op.Long(1)] = new BankEntry { Key = op.Str(2), W = b.LoadWallet(op.Str(2)) };
                        b.Players.Add(op.Long(1));
                        break;
                    case "add": res = b.AddChips(op.Long(1), op.Long(2), op[3].GetBoolean()); break;
                    case "credit": res = b.Credit(op.Long(1), op.Long(2), op.Long(3)); break;
                    case "spend": res = b.Spend(op.Long(1), op.Long(2)); break;
                    case "bet": res = b.TryBet(op.Long(1), op.Str(2), op.Str(3), op.Long(4)); break;
                    case "burst":
                        res = Enumerable.Range(0, 10).Select(_ => b.TryBet(op.Long(1), op.Str(2), op.Str(3), op.Long(4))).ToList();
                        break;
                    case "clock": b.Clock += op.Double(1); break;
                    case "settle": b.Settle(op.Str(1), op.Long(2), op.Long(3), op.Long(4), op[5].GetBoolean()); break;
                    case "refund": b.Refund(op.Str(1), op.Long(2)); break;
                    case "take_free": res = b.TakeFree(op.Str(1), op.Long(2), op.Long(3)); break;
                    case "leavers": b.RefundLeavers(); break;
                    case "pity": b.PityCheck(op.Long(1)); break;
                    default: b.NowUnix += op.Long(1); break;
                }
                var out_ = Dump(b);
                out_["res"] = res;
                steps.Add(out_);
            }
            return new { steps };
        }
    }
}
