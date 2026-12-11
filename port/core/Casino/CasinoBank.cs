using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>A wallet entry on the server (Net._wallets[pid] = {"key", "w"}): the wallet file key and the wallet.</summary>
    public sealed class BankEntry
    {
        public string Key = "";
        public Wallet W = new Wallet();
    }

    /// <summary>What the bank asks a table (table.gd: steps, bet_min, bet_max, limit, betting_open, in_range, legal, on_bet,
    /// on_gone). InRange takes the player's pid (the GDScript passes the body; the reach check is the Unity table's).</summary>
    public interface IBankTable
    {
        List<long> Steps { get; }
        long BetMin { get; }
        long BetMax { get; }
        long Limit { get; }
        bool BettingOpen();
        bool InRange(long pid);
        bool Legal(string kind);
        void OnBet(long pid, string kind, long amount);
        bool OnGone(long pid);
    }

    /// <summary>casino.gd:64 stats (the parts the bank writes).</summary>
    public sealed class BankStats
    {
        public long Bets;
        public GdDict<string, long> Rejected = new GdDict<string, long>();
        public long Refunded;
        public long Saves;
        public long Pity;
    }

    /// <summary>casino.gd:80 _results["tid|pid"] = [tid, pid, stake, pay, first msec] (the msec is the engine's: left out).</summary>
    public sealed class BankResult
    {
        public string Tid = "";
        public long Pid;
        public long Stake;
        public long Pay;
    }

    /// <summary>
    /// The casino's bank, the money side of scripts/lobby/casino.gd (wallets, credit, spend, try_bet, escrow, settle,
    /// refunds, leavers, pity). Cards P4-CAS-06a .Wallets.cs, 06b .Chips.cs, 06c .Bets.cs, 06d .Settle.cs, 06e .Leave.cs.
    /// Golden: port/golden/casino_bank (tools/port_export/casino_bank.gd). The server's side is plain state here: who is
    /// online with which wallet (Net._wallets), the bots, the wallet files (Net.Wallet.load_wallet / save_wallet), the
    /// players with a body (game.players_by_peer), names (mode.pname_of). Labs' lab-only wallets are left out.
    /// </summary>
    public sealed partial class CasinoBank
    {
        public const long BetRate = 8;                                         // casino.gd:52 BET_RATE

        public GdDict<long, BankEntry> Online = new GdDict<long, BankEntry>(); // Net._wallets
        public HashSet<long> Bots = new HashSet<long>();                       // Net.is_bot
        public GdDict<long, BankEntry> Left = new GdDict<long, BankEntry>();   // _left: pid -> their entry (the same object)
        public GdDict<long, string> Keys = new GdDict<long, string>();         // _keys (Store.keys): pid -> wallet key
        public GdDict<string, Wallet> Files = new GdDict<string, Wallet>();    // the wallet files: key -> wallet
        public List<string> Saved = new List<string>();                        // save_wallet(key, w) calls (logged)
        public List<long> Sent = new List<long>();                             // Net._send_wallet(pid, ...) calls (logged)
        public GdDict<string, GdDict<long, long>> Escrow = new GdDict<string, GdDict<long, long>>();     // table -> pid -> chips
        public GdDict<string, GdDict<long, long>> FreeHeld = new GdDict<string, GdDict<long, long>>();  // table -> pid -> free chips
        public GdDict<long, bool> Dirty = new GdDict<long, bool>();            // _dirty
        public NightBoard Night = new NightBoard();
        public GdDict<long, string> Names = new GdDict<long, string>();        // mode.pname_of (missing = "someone")
        public HashSet<long> Players = new HashSet<long>();                    // game.players_by_peer has a body for pid
        public GdDict<string, IBankTable> Tables = new GdDict<string, IBankTable>();
        public double Clock;                                                   // _clock (game time)
        public GdDict<long, long[]> Rate = new GdDict<long, long[]>();         // _rate: pid -> [second, count]
        public BankStats Stats = new BankStats();
        public GdDict<string, bool> Logged = new GdDict<string, bool>();       // _logged
        public GdDict<string, BankResult> Results = new GdDict<string, BankResult>();   // _results
        public long NowUnix;                                                   // Time.get_unix_time_from_system() (pity)
        public List<long> Pops = new List<long>();                             // pop_head(pid, "GRANDMA", ...) calls

        /// <summary>A copy of a wallet's fields (a GDScript Dictionary.duplicate()). Written, not a card.</summary>
        public static Wallet Copy(Wallet w) => new Wallet
        {
            Coins = w.Coins, Owned = new List<string>(w.Owned), Outfit = w.Outfit.Duplicate(), Earned = w.Earned, Name = w.Name, Rev = w.Rev,
            Chips = w.Chips, ChipsDay = w.ChipsDay, PityT = w.PityT, ChipsBought = w.ChipsBought, ChipsBoughtDay = w.ChipsBoughtDay,
            ChipsCashed = w.ChipsCashed, ChipsCashedDay = w.ChipsCashedDay, ChipsGift = w.ChipsGift,
        };

        /// <summary>Net.Wallet.load_wallet(key): a copy of the file (a fresh wallet when there is none). Written, not a card.</summary>
        public Wallet LoadWallet(string key) => Files.Has(key) ? Copy(Files[key]) : new Wallet { Earned = 0, Name = "" };

        /// <summary>Net.Wallet.save_wallet(key, w): the file becomes a copy of w; logged. Written, not a card.</summary>
        public void SaveWallet(string key, Wallet w)
        {
            Files[key] = Copy(w);
            Saved.Add(key);
        }

        /// <summary>mode.pname_of(pid). Written, not a card.</summary>
        public string PnameOf(long pid) => Names.Get(pid, "someone");
    }
}
