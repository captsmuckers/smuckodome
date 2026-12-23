using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// P4-CAS-06: the casino's bank is the Core <see cref="CasinoBank"/> (casino.gd:296-660, 989-1002; golden
    /// casino_bank). This file is the bridge between it and the live server:
    /// - Before every bank call (<see cref="Prep"/>) the bank sees the live state: who is online with which wallet
    ///   (Session.Wallets: the same Wallet objects, so a change lands in the real wallet), the players with a body, the
    ///   names, the wallet keys (Store.Keys), the clock, the tables (through <see cref="BankTable"/>) and the wallet files
    ///   of gone players who still hold chips here (loaded fresh, so a stale copy never overwrites a newer file).
    /// - After it (<see cref="Drain"/>) what the bank asked for happens: wallet files saved, wallets sent, GRANDMA pops,
    ///   result rows started, new wallet keys kept.
    /// Labs (Casino.LabChips / --casino-smoke): a player with no wallet key plays a lab-only account ("lab&lt;pid&gt;", never
    /// saved or sent; casino.gd:308-312), and a bot with a real wallet plays lab chips only, never its real wallet.
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>The Core bank (CAS-06). Read its state freely; change money only through the methods below.</summary>
        public readonly CasinoBank Bank = new CasinoBank();
        /// <summary>casino.gd:61 escrow: table id -&gt; {pid: chips held} (the bank's).</summary>
        public GdDict<string, GdDict<long, long>> Escrow => Bank.Escrow;
        public int Bets => (int)Bank.Stats.Bets;
        public int Refunded => (int)Bank.Stats.Refunded;
        /// <summary>casino.gd stats.saves: real wallet writes (a lab-only "lab&lt;pid&gt;" account is in the bank's Online here, but
        /// in Godot it never is, so its flushes don't count).</summary>
        public int Saves => (int)(Bank.Stats.Saves - _labSaves);
        long _labSaves;
        public int Pities => (int)Bank.Stats.Pity;
        public GdDict<string, long> Rejected => Bank.Stats.Rejected;
        public int TopUps, EnteredN, LeftN;
        /// <summary>Labs: lab-only chip accounts for players with no wallet (casino.gd:308-312, Net.lab "casino*").</summary>
        public static bool LabChips;
        /// <summary>Labs: pids that play a real wallet (Session.Wallets) without a real connection (fix_lab.gd _real: a
        /// player the lab can make drop). Unity counts any pid that isn't a connected peer as a bot; Godot only flagged bots.</summary>
        public static readonly HashSet<int> LabReal = new HashSet<int>();
        readonly GdDict<int, Wallet> _labW = new GdDict<int, Wallet>();
        readonly GdDict<int, BankEntry> _entries = new GdDict<int, BankEntry>();
        readonly GdDict<CasinoTable, BankTable> _bankTables = new GdDict<CasinoTable, BankTable>();
        readonly HashSet<string> _logged = new HashSet<string>();
        int _bankDepth;

        /// <summary>A CasinoTable as the bank sees it (table.gd's bet questions; the pid is a long there).</summary>
        sealed class BankTable : IBankTable
        {
            readonly Casino _c;
            readonly CasinoTable _t;
            public BankTable(Casino c, CasinoTable t) { _c = c; _t = t; }
            public List<long> Steps => new List<long>(_t.Steps);
            public long BetMin => _t.BetMin;
            public long BetMax => _t.BetMax;
            public long Limit => _t.Limit;
            public bool BettingOpen() => _t.BettingOpen();
            public bool InRange(long pid) => _c.PlayerOf((int)pid) is IPlayer p && _t.InRange(p);
            public bool Legal(string kind) => _t.Legal(kind);
            public void OnBet(long pid, string kind, long amount) => _t.OnBet((int)pid, kind, amount);
            public bool OnGone(long pid) => _t.OnGone((int)pid);
        }

        bool IsBot(int pid)
        {
            var ro = (Roster)Session.Roster;
            if (LabReal.Contains(pid))
                return false;
            return (!ro.IsPeer(pid) && pid != 1) || (Smoke && ro.Players.TryGetValue(pid, out var re) && re.Bot);   // (--casino-smoke: --bot clients play lab chips)
        }

        BankEntry EntryOf(int pid, string key, Wallet w)
        {
            if (!_entries.TryGetValue(pid, out var e) || e.Key != key || !ReferenceEquals(e.W, w))
                _entries[pid] = e = new BankEntry { Key = key, W = w };
            return e;
        }

        /// <summary>The live state into the bank. `ask`: a pid that may need a lab account now.</summary>
        void Prep(int ask = int.MinValue)
        {
            var b = Bank;
            var wn = Session.Wallets;
            b.Clock = _clock;
            b.NowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            b.Night = Night;
            b.Online.Clear();
            b.Bots.Clear();
            b.Players.Clear();
            b.Keys.Clear();
            foreach (var kv in Store.Keys)
                b.Keys[kv.Key] = kv.Value;
            foreach (var kv in wn.Wallets)
                if (!IsBot(kv.Key))
                {
                    b.Online[kv.Key] = EntryOf(kv.Key, kv.Value.Key, kv.Value.W);
                    b.Names[kv.Key] = Mode.PNameOf(kv.Key);
                }
            if (LabChips || Smoke)
            {
                if (ask != int.MinValue && !b.Online.Has(ask) && !Store.Keys.ContainsKey(ask) && !_labW.ContainsKey(ask))
                    _labW[ask] = new Wallet { Chips = 0, ChipsDay = "", PityT = 0, Earned = 10 };
                foreach (var kv in _labW)
                    if (!b.Online.Has(kv.Key) && !Store.Keys.ContainsKey(kv.Key))
                        b.Online[kv.Key] = EntryOf(kv.Key, "lab" + kv.Key, kv.Value);
            }
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid)
                    b.Players.Add(kv.Key);
            b.Tables.Clear();
            foreach (var kv in Tables)
            {
                if (!_bankTables.TryGetValue(kv.Value, out var bt))
                    _bankTables[kv.Value] = bt = new BankTable(this, kv.Value);
                b.Tables[kv.Key] = bt;
            }
            // the wallet files of gone players who still hold chips here (Credit loads them)
            b.Files.Clear();
            foreach (var es in b.Escrow.Values())
                foreach (var pid in es.Keys())
                {
                    string key = b.Keys.Get(pid, "");
                    if (key == "" || key.StartsWith("lab", StringComparison.Ordinal) || b.Online.Has(pid) || b.Files.Has(key))
                        continue;
                    bool online = false;
                    foreach (var o in b.Online.Values())
                        online |= o.Key == key;
                    if (!online)
                        b.Files[key] = wn.Store.Load(key);
                }
            // chips owed to a gone player with nothing left in escrow (a result that lands after the leaver refund gave the
            // stake back: casino.gd:337-353 credit loads their wallet file then; without it Credit saved a fresh wallet)
            if (ask != int.MinValue && !b.Online.Has(ask))
            {
                string ak = b.Keys.Get(ask, "");
                if (ak != "" && !ak.StartsWith("lab", StringComparison.Ordinal) && !b.Files.Has(ak))
                {
                    bool online = false;
                    foreach (var o in b.Online.Values())
                        online |= o.Key == ak;
                    if (!online)
                        b.Files[ak] = wn.Store.Load(ak);
                }
            }
        }

        /// <summary>What the bank asked for, done on the server.</summary>
        void Drain()
        {
            var b = Bank;
            var wn = Session.Wallets;
            foreach (var key in b.Saved)
                if (key.StartsWith("lab", StringComparison.Ordinal))
                    _labSaves++;
                else if (b.Files.TryGetValue(key, out var w))
                    wn.Store.Save(key, w);
            b.Saved.Clear();
            foreach (var pid in b.Sent)
                if (wn.Wallets.ContainsKey((int)pid))
                    wn.SendWallet((int)pid);
            b.Sent.Clear();
            foreach (var kv in b.Keys)
                if (!kv.Value.StartsWith("lab", StringComparison.Ordinal))
                    Store.Keys[(int)kv.Key] = kv.Value;
            foreach (var rk in b.Results.Keys())
                ResultStarted(rk);
            foreach (var pid in b.Pops)
                PopHead((int)pid, "THE COUNTESS", PopPink, 1.1);   // ("Don't tell your mother." The +100 pops on the wallet card)
            b.Pops.Clear();
        }

        /// <summary>One bank call: prepared, run, drained (a call made from inside another only runs).</summary>
        internal T Banked<T>(Func<T> f, int ask = int.MinValue)
        {
            if (_bankDepth > 0)
                return f();
            Prep(ask);
            _bankDepth++;
            try { return f(); }
            finally
            {
                _bankDepth--;
                Drain();
            }
        }

        internal void Banked(Action f, int ask = int.MinValue) => Banked(() => { f(); return true; }, ask);

        // ------------------------------------------------------------------ the bank, as the tables and labs use it (server)

        /// <summary>casino.gd:296-312 wallet: the wallet chips live in (labs: a lab-only account); null = can't play.</summary>
        public Wallet? WalletOf(int pid) => Banked(() => Bank.WalletOf(pid), pid);
        public long ChipsOf(int pid) => Banked(() => Bank.ChipsOf(pid), pid);
        /// <summary>casino.gd:324-333 add_chips: chips in or out, never below zero.</summary>
        public bool AddChips(int pid, long n, bool saveNow = false) => Banked(() => Bank.AddChips(pid, n, saveNow), pid);
        /// <summary>casino.gd:374-375 spend: buying from the house.</summary>
        public bool Spend(int pid, long n) => Banked(() => Bank.Spend(pid, n), pid);
        void Touch(int pid, bool saveNow) => Banked(() => Bank.Touch(pid, saveNow), pid);
        /// <summary>casino.gd _flush: this player's wallet saved and sent now.</summary>
        public void Flush(int pid) => Banked(() => Bank.Flush(pid), pid);

        void FlushAll()
        {
            Banked(() =>
            {
                foreach (var pid in Bank.Dirty.Keys())
                    Bank.Flush(pid);
            });
            SaveNight();   // (casino.gd:436: the night board with every flush)
        }
        /// <summary>casino.gd:337-355 credit: chips owed to someone who may have gone (their wallet, or their wallet file).</summary>
        public bool Credit(int pid, long n, long free = 0) => Banked(() => Bank.Credit(pid, n, free), pid);
        /// <summary>casino.gd:396-419 _refund_leavers (every 30 ticks; labs call it to order a drop and a result).</summary>
        public void RefundLeavers() => Banked(() => Bank.RefundLeavers());

        /// <summary>casino.gd:447-467 try_bet: "" = taken into escrow; else why not (dropped silently, logged once).</summary>
        public string TryBet(int pid, string tid, string kind, long amount)
        {
            string err = Banked(() => Bank.TryBet(pid, tid, kind, amount), pid);
            if (err != "" && _logged.Add(pid + "/" + err))
                Debug.Log("casino: dropped a bet from " + Mode.PNameOf(pid) + " (" + err + ": " + tid + " " + kind + " " + amount + ")");
            return err;
        }

        /// <summary>casino.gd:502-513 held_total: chips riding on every table (and under an older peer id, same wallet).</summary>
        public long HeldTotal(int pid) => Banked(() => Bank.HeldTotal(pid));
        public long HeldOn(string tid, int pid) => Bank.HeldOn(tid, pid);
        /// <summary>casino.gd:521-554 settle: `stake` out of escrow, `pay` to the player (0 lost, stake push, more a win).</summary>
        public void Settle(string tid, int pid, long stake, long pay, bool saveNow = true) => Banked(() => Bank.Settle(tid, pid, stake, pay, saveNow), pid);
        /// <summary>casino.gd:631-647 refund: everything a table holds goes back (pid -1 = everyone).</summary>
        public void Refund(string tid, int pid = -1) => Banked(() => Bank.Refund(tid, pid));
        /// <summary>casino.gd:989-1000 pity_check: bust out, Grandma's pity stack (once every 10 minutes).</summary>
        public void PityCheck(int pid) => Banked(() => Bank.PityCheck(pid), pid);

        /// <summary>Server: chips held on every table right now (the area frees an empty casino only at 0, or late).</summary>
        public long HeldAll()
        {
            long n = 0;
            foreach (var es in Escrow.Values())
                foreach (var kv in es)
                    n += kv.Value;
            return n;
        }
    }
}
