using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One place's player (poker.gd:69 occ[i] = {"pid", "name", "stack", "buy", "out", "to", "new", "free"});
    /// an empty place ({}) is null.</summary>
    public sealed class PkSeat
    {
        public long Pid;
        public string Name = "";
        public long Stack;
        public long Buy;
        public bool Out;        // sitting out (two time outs in a row)
        public long To;         // time outs in a row
        public bool New;        // sat down during a hand
        public long Free;       // how much of the stack is free (gift) chips
    }

    /// <summary>One place in this hand (poker.gd:125-126 _blank(), plus "away" when an all-in player walked off).</summary>
    public sealed class PkHand
    {
        public long Pid;
        public bool Live;
        public bool Fold;
        public bool Allin;
        public bool Acted;
        public bool Lock;       // a short all-in: may call, may not re-raise
        public long Bet;        // this street
        public long Tot;        // this hand
        public List<int> Cards = new List<int>();
        public string Last = "";
        public bool Shown;
        public long Ftot;       // free chips put in this hand
        public bool Away;       // h.get("away", false)
    }

    /// <summary>poker.gd:85 result: the last showdown. The GDScript {} is a null PokerTable.Result; Name / Desc are
    /// null while the dictionary has no such key.</summary>
    public sealed class PkResult
    {
        public List<(int Place, long Net)> Won = new List<(int Place, long Net)>();
        public string? Name;
        public string? Desc;
    }

    /// <summary>poker.gd:88 st (the lab counters; "away_paid" reads as 0 until set).</summary>
    public sealed class PkStats
    {
        public long Hands, Showdowns, SidePots, Timeouts, Buyins, Cashouts, AwayPaid;
    }

    /// <summary>poker.gd:490-495 options_for: to call, the smallest / biggest raise-to, may raise.</summary>
    public sealed record PkOptions(long Call, long Min, long Max, bool Raise);

    /// <summary>
    /// The casino's back poker table, server side, without the engine (scripts/lobby/casino/poker.gd): no-limit
    /// Hold'em for six places. Cards: P4-CAS-03a PokerTable.Flags.cs, 03b .Query.cs, 04a .Money.cs, 04b .Pay.cs,
    /// 04c .Street.cs, 04d .Act.cs, 04e .Hand.cs, 05 .Pack.cs. Golden: port/golden/casino_poker
    /// (tools/port_export/casino_poker.gd). The GDScript _dirty flag (refresh the clients), sfx and the bodies' reach
    /// check are the Unity view's business: these methods leave them out.
    /// The casino side the GDScript calls (casino.escrow / free_held for this table, wallet, held_on, settle, credit,
    /// night_row) is kept here as plain state and logs, wired to the bank by the Unity table.
    /// </summary>
    public sealed partial class PokerTable
    {
        public const string Id = "poker";
        public const int Seats = 6;                 // :34 SEATS
        public const long Sb = 10;                  // :35 SB
        public const long Bb = 20;                  // :36 BB
        public const long BuyMin = 200;             // :37 BUY_MIN
        public const long BuyMax = 2000;            // :38 BUY_MAX
        public const long BuyStart = 1000;          // :39 BUY_START
        public const double Turn = 20.0;            // :41 TURN
        public const double DealGap = 0.9;          // :42 DEAL_GAP
        public const double RunoutGap = 1.4;        // :43 RUNOUT_GAP
        public const double Show = 5.5;             // :44 SHOW
        public const double ShowFold = 2.5;         // :45 SHOW_FOLD
        public const double Between = 2.5;          // :46 BETWEEN
        public const long SitOutAfter = 2;          // :47 SIT_OUT_AFTER
        public const int FSeat = 1, FLive = 2, FFold = 4, FAllin = 8, FOut = 16, FNew = 32, FShown = 64;   // :61-67
        public static readonly string[] Phases = { "wait", "between", "bet", "deal", "runout", "show" };          // :1114
        public static readonly string[] Lasts = { "", "SB", "BB", "FOLD", "CHECK", "CALL", "BET", "RAISE", "ALL IN", "WIN" };   // :1115

        public PkSeat?[] Occ = new PkSeat?[Seats];                       // :70 occ (null = an empty place)
        public PkHand[] Hs = NewHands();                                 // :71 hs
        public GdDict<int, long> Claims = new GdDict<int, long>();       // :72 claims: place -> pid
        public Keypad[] Kps = NewKeypads();                              // :73 kps
        public string Stage = "wait";                                    // :74 wait / between / bet / deal / runout / show
        public double StageT;                                            // :75
        public int Dealer = -1;                                          // :76
        public int Actor = -1;                                           // :77
        public double ActT;                                              // :78
        public long CurBet;                                              // :79
        public long MinRaise = Bb;                                       // :80
        public List<int> Board = new List<int>();                       // :81
        public List<int> Deck = new List<int>();                         // :82
        public long HandNo;                                              // :83
        public List<int> Order = new List<int>();                        // :84 this hand's places from the dealer's left
        public PkResult? Result;                                         // :85 (null = {})
        public PkStats St = new PkStats();                               // :88
        public GodotRng Rng = new GodotRng(0);                           // :89 _rng

        // The casino's side (see the class summary):
        public GdDict<long, long> Escrow = new GdDict<long, long>();     // casino.escrow["poker"]: pid -> chips held
        public GdDict<long, long> FreeHeld = new GdDict<long, long>();   // casino.free_held["poker"]: pid -> free chips held
        public List<long> Wallets = new List<long>();                    // pids for which casino.wallet(pid) is not {}
        public GdDict<long, NightRow> Nights = new GdDict<long, NightRow>();   // casino.night_row(pid) (missing = {})
        // What the GDScript sends or asks the casino for, logged:
        public List<(long Pid, long Hand, int Place, List<int> Cards)> Holes = new List<(long Pid, long Hand, int Place, List<int> Cards)>();   // to_peer(pid, "_c_hole", [hand_no, i, cards])
        public List<(long Pid, long N, long Free)> Credits = new List<(long Pid, long N, long Free)>();                                         // casino.credit(pid, n, free)
        public List<(string Tid, long Pid, long Stake, long Pay, bool SaveNow)> Settles = new List<(string Tid, long Pid, long Stake, long Pay, bool SaveNow)>();   // casino.settle(...)
        public List<(int Place, long Pid, string Text)> Flashes = new List<(int Place, long Pid, string Text)>();                               // kps[i].flash(pid, text, ...)

        /// <summary>poker.gd:125-126 _blank.</summary>
        public static PkHand Blank() => new PkHand();

        static PkHand[] NewHands()
        {
            var h = new PkHand[Seats];
            for (int i = 0; i < Seats; i++)
                h[i] = Blank();
            return h;
        }

        static Keypad[] NewKeypads()
        {
            var k = new Keypad[Seats];
            for (int i = 0; i < Seats; i++)
                k[i] = new Keypad(GdFormat.F("s%d.", i), BuyMin, BuyMax, BuyStart);
            return k;
        }
    }
}
