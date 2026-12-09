using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Core.Economy
{
    /// <summary>
    /// A player's server wallet: the dictionary built by scripts/wallet.gd:63-94 (_from), typed. Mutable and passed by
    /// reference like the GDScript Dictionary. The JSON file shape (user://wallets/&lt;key&gt;.json) must not change:
    /// a wallet the Godot server saved has to load here and the other way round (field names = the JSON keys).
    /// Casino fields are documented at scripts/lobby/casino/chips.gd:1-9 and wallet.gd:64-70.
    /// </summary>
    public sealed class Wallet
    {
        public long Coins = WalletRules.StartCoins;
        public List<string> Owned = new List<string>();
        /// <summary>slot -&gt; cosmetic id (only owned ids survive _from).</summary>
        public GdDict<string, string> Outfit = new GdDict<string, string>();
        public long Earned;
        public string Name = "";
        /// <summary>Save counter: every save is rev + 1; backups compare it (wallet.gd:99).</summary>
        public long Rev;
        public long Chips;
        public string ChipsDay = "";
        public long PityT;
        public long ChipsBought;
        public string ChipsBoughtDay = "";
        public long ChipsCashed;
        public string ChipsCashedDay = "";
        public long ChipsGift;
    }

    /// <summary>
    /// scripts/wallet.gd rules as pure functions. Every function that changed the Dictionary changes the Wallet object.
    /// Return strings are the exact player-facing texts ("" = success), including the codes "amount", "cap", "coins", "chips".
    /// </summary>
    public static class WalletRules
    {
        public const long StartCoins = 150;    // wallet.gd:9
        public const long Played = 10;         // :11
        public const long PerMinute = 5;       // :20
        public const long FreeMinutes = 2;     // :21
        public const long MaxMinutes = 20;     // :22
        public const long MvpBase = 10;        // :23
        /// <summary>:15 PER_AWARD.</summary>
        public static long PerAward(string kind) => throw new NotImplementedException();

        /// <summary>:63-94 _from: a wallet from parsed JSON (GdJson.Parse result), cleaned. Missing fields get defaults,
        /// unknown owned ids are kept, outfit keeps only owned items (via the cosmetics catalogue).</summary>
        public static Wallet FromJson(GdDict<string, object?>? d, ICosmeticsCatalog cosmetics) => throw new NotImplementedException();
        /// <summary>The JSON object for saving (same keys as GDScript wrote; key order is irrelevant, Godot sorts on save).</summary>
        public static GdDict<string, object?> ToJson(Wallet w) => throw new NotImplementedException();
        /// <summary>:113-119 earnings for one finished game.</summary>
        public static long Earnings(int pid, IReadOnlyList<Award> awarded) => throw new NotImplementedException();
        /// <summary>:123-124 length_pay.</summary>
        public static long LengthPay(double seconds) => throw new NotImplementedException();
        /// <summary>:128-129 mvp_pay.</summary>
        public static long MvpPay(double seconds) => throw new NotImplementedException();
        /// <summary>:133-145 buy (and wear).</summary>
        public static string Buy(Wallet w, string id, ICosmeticsCatalog cosmetics) => throw new NotImplementedException();
        /// <summary>:152-164 buy_chips.</summary>
        public static string BuyChips(Wallet w, long coins, string day, long rate, long cap) => throw new NotImplementedException();
        /// <summary>:170-182 cash_out_chips.</summary>
        public static string CashOutChips(Wallet w, long coins, string day, long rate, long cap, long floor) => throw new NotImplementedException();
        /// <summary>:186-195 wear ("" id = take off).</summary>
        public static string Wear(Wallet w, string slot, string id, ICosmeticsCatalog cosmetics) => throw new NotImplementedException();
    }

    /// <summary>The cosmetics catalogue facts the wallet needs (scripts/cosmetics.gd: valid, currency, price, slot_of, SLOTS, clean).</summary>
    public interface ICosmeticsCatalog
    {
        bool Valid(string id);
        /// <summary>"coins" or "chips".</summary>
        string Currency(string id);
        long Price(string id);
        string SlotOf(string id);
        IReadOnlyList<string> Slots { get; }
        /// <summary>cosmetics.gd clean(outfit): drop unknown slots / ids.</summary>
        GdDict<string, string> Clean(object? outfit);
    }

    /// <summary>
    /// Wallet files and signed backups (wallet.gd:26-59, 97-110, 198-287). One instance per server (holds the secret).
    /// Files go through IFiles under "wallets{tag}/"; tag = "" or "_lab_&lt;port&gt;" (wallet.gd:32-38 lab_tag).
    /// The signed copy's "data" text travels as a string and is verified as-is, so C# never needs to reproduce
    /// Godot's JSON bytes to verify a copy the Godot server signed; it only needs the same secret file.
    /// </summary>
    public sealed class WalletStore
    {
        public WalletStore(IFiles files, ICrypto crypto, IRunInfo run, ICosmeticsCatalog cosmetics) => throw new NotImplementedException();

        /// <summary>:32-38.</summary>
        public string LabTag() => throw new NotImplementedException();
        /// <summary>:41-42 key_of: sha256(token) first 32 hex chars.</summary>
        public string KeyOf(string token) => throw new NotImplementedException();
        /// <summary>:56-59.</summary>
        public Wallet Load(string key) => throw new NotImplementedException();
        /// <summary>:98-110 (bumps Rev, atomic write, indent "  ").</summary>
        public void Save(string key, Wallet w) => throw new NotImplementedException();
        /// <summary>:209-221 the server secret (user://wallet_secret{tag}.txt, 64 hex chars; made when missing).</summary>
        public byte[] Secret() => throw new NotImplementedException();
        /// <summary>:225-226 server_id.</summary>
        public string ServerId() => throw new NotImplementedException();
        /// <summary>:234-241 signed_copy: {"server", "data", "sig"}.</summary>
        public SignedCopy SignedCopy(string key, Wallet w) => throw new NotImplementedException();
        /// <summary>:245-254 check_copy: the wallet if genuine and theirs, else null.</summary>
        public Wallet? CheckCopy(SignedCopy? copy, string key) => throw new NotImplementedException();
    }

    /// <summary>The signed wallet backup a client keeps (wallet.gd:234-241).</summary>
    public sealed class SignedCopy
    {
        public string Server = "";
        public string Data = "";
        public string Sig = "";
    }

    /// <summary>scripts/lobby/casino/chips.gd: chip balance rules (pure functions on the wallet).</summary>
    public static class ChipsRules
    {
        public const long Daily = 1000, Pity = 100, PityGap = 600, PityBelow = 10, DayStartH = 6;   // :12-16
        public static readonly long[] NightPrizes = { 40, 25, 15 };                                  // :17
        public const long DownBad = 20, HouseThanks = 15, MinPlayers = 2;                            // :18-20

        /// <summary>:35-37 day_id: "YYYY-MM-DD" of (unix + bias - 6 h).</summary>
        public static string DayId(double unix, int biasMinutes) => throw new NotImplementedException();
        /// <summary>:44-52 top_up: chips added (0 = nothing).</summary>
        public static long TopUp(Wallet w, string day, long held = 0) => throw new NotImplementedException();
        /// <summary>:55-60 pity.</summary>
        public static long PityStack(Wallet w, long now) => throw new NotImplementedException();
        /// <summary>:76 gift_of.</summary>
        public static long GiftOf(Wallet w, long held = 0) => throw new NotImplementedException();
        /// <summary>:81 norm.</summary>
        public static void Norm(Wallet w, long held = 0) => throw new NotImplementedException();
        /// <summary>:87 cashable.</summary>
        public static long Cashable(Wallet w) => throw new NotImplementedException();
        /// <summary>:92 free_in.</summary>
        public static long FreeIn(Wallet w) => throw new NotImplementedException();
        /// <summary>:99 take_free.</summary>
        public static long TakeFree(Wallet w, long amount, long held = 0) => throw new NotImplementedException();
        /// <summary>:111 receive.</summary>
        public static void Receive(Wallet w, long n, long free = 0) => throw new NotImplementedException();
        /// <summary>:119 board_stack.</summary>
        public static long BoardStack(Wallet w) => throw new NotImplementedException();
        /// <summary>:126 row: the night board row for a wallet key (made when missing).</summary>
        public static NightRow Row(NightBoard night, string key, string pname) => throw new NotImplementedException();
        /// <summary>:138-158 night_payout: (key, smuckbucks, title) rows.</summary>
        public static List<(string Key, long Coins, string Title)> NightPayout(NightBoard night) => throw new NotImplementedException();
        /// <summary>:173-201 board_text.</summary>
        public static string BoardText(NightBoard night) => throw new NotImplementedException();
        /// <summary>:204 fmt: 12345 -&gt; "12,345".</summary>
        public static string Fmt(long n) => throw new NotImplementedException();
    }

    /// <summary>chips.gd:65 night = {"night": day id, "rows": {key: row}}.</summary>
    public sealed class NightBoard
    {
        public string Night = "";
        public GdDict<string, NightRow> Rows = new GdDict<string, NightRow>();
    }

    /// <summary>chips.gd:65 row {"name", "stack", "lost", "won", "best", "drinks", "played"}.</summary>
    public sealed class NightRow
    {
        public string Name = "";
        public long Stack, Lost, Won, Best, Drinks;
        public bool Played;
    }

    /// <summary>
    /// The party ledger (scripts/net.gd:506-586): party points, wins, titles and shames per player NAME for the
    /// server session, and the lobby board text. Wallet pay is separate (WalletRules.Earnings).
    /// </summary>
    public sealed class PartyLedger
    {
        /// <summary>net.gd:509 POINTS.</summary>
        public static long Points(string kind) => throw new NotImplementedException();

        public GdDict<string, LedgerEntry> Ledger { get; } = new GdDict<string, LedgerEntry>();
        public long RoundsPlayed { get; private set; }
        public GdDict<string, long> PlayedGames { get; } = new GdDict<string, long>();

        /// <summary>net.gd:512-533 record_round (minus _pay_round, which the server does with WalletRules).
        /// roster: peer -&gt; name of everyone connected.</summary>
        public void RecordRound(IReadOnlyList<Award> awarded, GdDict<int, string> roster) => throw new NotImplementedException();
        /// <summary>:536-539 standings: names by points, high first (GdSort.Custom).</summary>
        public List<string> Standings() => throw new NotImplementedException();
        /// <summary>:543-547 standings_line.</summary>
        public string StandingsLine() => throw new NotImplementedException();
        /// <summary>:560-585 board_text.</summary>
        public string BoardText() => throw new NotImplementedException();
    }

    public sealed class LedgerEntry
    {
        public long Pts;
        public long Wins;
        public GdDict<string, long> Titles = new GdDict<string, long>();
        public GdDict<string, long> Shame = new GdDict<string, long>();
    }
}
