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
        /// <summary>:15 PER_AWARD.get(kind, 0): win 30, fame 20, shame 10, anything else 0.</summary>
        public static long PerAward(string kind)
        {
            switch (kind)
            {
                case "win": return 30;
                case "fame": return 20;
                case "shame": return 10;
                default: return 0;
            }
        }

        /// <summary>:63-94 _from: a wallet from parsed JSON (GdJson.Parse result: numbers are doubles), cleaned. null or an
        /// empty dict = a fresh wallet. Missing fields get defaults; int(x) is GdVar.Int, str(x) is GdVar.Str (so a name
        /// 5.0 becomes "5.0"); chips fields clamp at 0 (maxi); owned keeps unknown ids, drops repeats, str() of each
        /// element; outfit = cosmetics.Clean(d.get("outfit", {})) and then only slots whose id is owned (:91-93).</summary>
        public static Wallet FromJson(GdDict<string, object?>? d, ICosmeticsCatalog cosmetics)
        {
            var w = new Wallet();
            if (d != null && !d.IsEmpty)
            {
                w.Coins = GdVar.Int(d.Get("coins", (object?)StartCoins));
                w.Chips = Math.Max(0L, GdVar.Int(d.Get("chips", (object?)0L)));
                w.ChipsDay = GdVar.Str(d.Get("chips_day", (object?)""));
                w.PityT = GdVar.Int(d.Get("pity_t", (object?)0L));
                w.ChipsBought = Math.Max(0L, GdVar.Int(d.Get("chips_bought", (object?)0L)));
                w.ChipsBoughtDay = GdVar.Str(d.Get("chips_bought_day", (object?)""));
                w.ChipsCashed = Math.Max(0L, GdVar.Int(d.Get("chips_cashed", (object?)0L)));
                w.ChipsCashedDay = GdVar.Str(d.Get("chips_cashed_day", (object?)""));
                w.ChipsGift = Math.Max(0L, GdVar.Int(d.Get("chips_gift", (object?)0L)));
                w.Earned = GdVar.Int(d.Get("earned", (object?)0L));
                w.Name = GdVar.Str(d.Get("name", (object?)""));
                w.Rev = GdVar.Int(d.Get("rev", (object?)0L));
                // Keep ids this version doesn't know (renamed / removed in an update): never lose a purchase.
                if (d.Get("owned", null) is List<object?> owned)
                {
                    foreach (var id in owned)
                    {
                        string s = GdVar.Str(id);
                        if (!w.Owned.Contains(s))
                            w.Owned.Add(s);
                    }
                }
                w.Outfit = cosmetics.Clean(d.Get("outfit", (object?)new GdDict<string, object?>()));
            }
            // Only wear what you own.
            foreach (var slot in w.Outfit.Keys())
            {
                if (!w.Owned.Contains(w.Outfit[slot]))
                    w.Outfit.Remove(slot);
            }
            return w;
        }
        /// <summary>The wallet as the GDScript Dictionary (the object save_wallet stringifies, wallet.gd:105): the 14 keys
        /// coins, owned, outfit, earned, name, rev, chips, chips_day, pity_t, chips_bought, chips_bought_day, chips_cashed,
        /// chips_cashed_day, chips_gift. Numbers as long, strings as string, owned as List&lt;object?&gt; of strings,
        /// outfit as GdDict&lt;string, object?&gt; of strings (loose types, so GdJson.Stringify can write it).</summary>
        public static GdDict<string, object?> ToJson(Wallet w)
        {
            var d = new GdDict<string, object?>();
            d["coins"] = w.Coins;
            var owned = new List<object?>();
            foreach (var id in w.Owned)
                owned.Add(id);
            d["owned"] = owned;
            var outfit = new GdDict<string, object?>();
            foreach (var kv in w.Outfit)
                outfit[kv.Key] = kv.Value;
            d["outfit"] = outfit;
            d["earned"] = w.Earned;
            d["name"] = w.Name;
            d["rev"] = w.Rev;
            d["chips"] = w.Chips;
            d["chips_day"] = w.ChipsDay;
            d["pity_t"] = w.PityT;
            d["chips_bought"] = w.ChipsBought;
            d["chips_bought_day"] = w.ChipsBoughtDay;
            d["chips_cashed"] = w.ChipsCashed;
            d["chips_cashed_day"] = w.ChipsCashedDay;
            d["chips_gift"] = w.ChipsGift;
            return d;
        }
        /// <summary>:113-119 earnings for one finished game: PLAYED plus, for each of pid's rows, maxi(0, int(kind.substr(4)))
        /// for "pay:N" kinds (int() of a String = GdVar.Int(string)) else PerAward(kind).</summary>
        public static long Earnings(int pid, IReadOnlyList<Award> awarded)
        {
            long n = Played;
            foreach (var a in awarded)
            {
                if (a.Peer != pid)
                    continue;
                string k = a.Kind;
                n += k.StartsWith("pay:", StringComparison.Ordinal)
                    ? Math.Max(0L, GdVar.Int(k.Substring(4)))
                    : PerAward(k);
            }
            return n;
        }
        /// <summary>:123-124 length_pay: int(seconds / 60.0) truncates toward zero.</summary>
        public static long LengthPay(double seconds)
        {
            return PerMinute * Math.Clamp((long)(seconds / 60.0) - FreeMinutes, 0, MaxMinutes);
        }
        /// <summary>:128-129 mvp_pay (integer division).</summary>
        public static long MvpPay(double seconds)
        {
            return MvpBase + LengthPay(seconds) / 2;
        }
        /// <summary>:133-145 buy (and wear). The texts are exact, e.g. "Not enough Smuckbucks (%d more)." via GdFormat.F.</summary>
        public static string Buy(Wallet w, string id, ICosmeticsCatalog cosmetics)
        {
            if (!cosmetics.Valid(id))
                return "That's not in the shop.";
            if (!w.Owned.Contains(id) && cosmetics.Currency(id) == "chips")
                return "That one's only at the casino prize counter.";
            if (!w.Owned.Contains(id))
            {
                long p = cosmetics.Price(id);
                if (w.Coins < p)
                    return GdFormat.F("Not enough Smuckbucks (%d more).", p - w.Coins);
                w.Coins = w.Coins - p;
                w.Owned.Add(id);
            }
            w.Outfit[cosmetics.SlotOf(id)] = id;
            return "";
        }
        /// <summary>:152-164 buy_chips.</summary>
        public static string BuyChips(Wallet w, long coins, string day, long rate, long cap)
        {
            if (coins <= 0 || rate <= 0 || day == "")
                return "amount";
            long spent = w.ChipsBoughtDay == day ? w.ChipsBought : 0;
            if (spent + coins > cap)
                return "cap";
            if (w.Coins < coins)
                return "coins";
            w.Coins = w.Coins - coins;
            w.Chips = w.Chips + coins * rate;
            w.ChipsBoughtDay = day;
            w.ChipsBought = spent + coins;
            return "";
        }
        /// <summary>:170-182 cash_out_chips.</summary>
        public static string CashOutChips(Wallet w, long coins, string day, long rate, long cap, long floor)
        {
            if (coins <= 0 || rate <= 0 || day == "")
                return "amount";
            long done = w.ChipsCashedDay == day ? w.ChipsCashed : 0;
            if (done + coins > cap)
                return "cap";
            if (w.Chips - coins * rate < floor)
                return "chips";
            w.Chips = w.Chips - coins * rate;
            w.Coins = w.Coins + coins;
            w.ChipsCashedDay = day;
            w.ChipsCashed = done + coins;
            return "";
        }
        /// <summary>:186-195 wear ("" id = take off). Slot must be one of cosmetics.Slots, else "?".</summary>
        public static string Wear(Wallet w, string slot, string id, ICosmeticsCatalog cosmetics)
        {
            bool knownSlot = false;
            foreach (string s in cosmetics.Slots)
                if (s == slot)
                {
                    knownSlot = true;
                    break;
                }
            if (!knownSlot)
                return "?";
            if (id == "")
            {
                w.Outfit.Remove(slot);
                return "";
            }
            if (!w.Owned.Contains(id) || cosmetics.SlotOf(id) != slot)
                return "You don't own that yet.";
            w.Outfit[slot] = id;
            return "";
        }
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
    /// (SignedCopy and Save still write Godot-identical text through GdJson.Stringify: the tests check it.)
    /// File paths given to IFiles (user:// without the prefix), tag = LabTag():
    ///   wallets: "wallets{tag}/{key}.json" (Save: MakeDir("wallets{tag}") then WriteAtomic; Load: ReadOrNull);
    ///   secret:  "wallet_secret{tag}.txt" (written with WriteAtomic when made).
    /// The secret is read once per WalletStore and cached (the GDScript static _secret, :206).
    /// </summary>
    public sealed class WalletStore
    {
        readonly IFiles _files;
        readonly ICrypto _crypto;
        readonly IRunInfo _run;
        readonly ICosmeticsCatalog _cosmetics;
        readonly string _tag;
        byte[]? _secret;

        public WalletStore(IFiles files, ICrypto crypto, IRunInfo run, ICosmeticsCatalog cosmetics)
        {
            _files = files;
            _crypto = crypto;
            _run = run;
            _cosmetics = cosmetics;
            _tag = LabTag();
        }

        /// <summary>:32-38 lab_tag: "" when run.Lab is ""; else "_lab_%d" from the first user arg "--port=N" whose N
        /// String.is_valid_int() (digits with an optional leading + or -; "+5" gives "_lab_5", "007" gives "_lab_7");
        /// else "_lab".</summary>
        public string LabTag()
        {
            if (_run.Lab == "")
                return "";
            foreach (string a in _run.UserArgs)
            {
                if (!a.StartsWith("--port=", StringComparison.Ordinal))
                    continue;
                string v = a.Substring(7);   // str(a).substr(7): the prefix guarantees 7 chars
                if (!IsValidInt(v))
                    continue;
                long n = long.Parse(v.StartsWith("+", StringComparison.Ordinal) ? v.Substring(1) : v);
                return GdFormat.F("_lab_%d", n);
            }
            return "_lab";
        }

        /// <summary>String.is_valid_int(): an optional single leading '+' or '-', then one or more digits 0-9, nothing else.</summary>
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        string WalletPath(string key) => "wallets" + _tag + "/" + key + ".json";
        string SecretPath => "wallet_secret" + _tag + ".txt";

        /// <summary>:41-42 key_of: sha256(token) first 32 hex chars.</summary>
        public string KeyOf(string token) => _crypto.Sha256Hex(token).Substring(0, 32);

        /// <summary>:56-59 load_wallet: FromJson(parsed file if it is a JSON object, else null); missing file = fresh wallet.</summary>
        public Wallet Load(string key)
        {
            string? text = _files.ReadOrNull(WalletPath(key));
            GdDict<string, object?>? d = null;
            if (text != null)
                d = GdJson.Parse(text) as GdDict<string, object?>;
            return WalletRules.FromJson(d, _cosmetics);
        }

        /// <summary>:98-110 save_wallet: w.Rev += 1, then writes GdJson.Stringify(ToJson(w), "  ").</summary>
        public void Save(string key, Wallet w)
        {
            w.Rev += 1;
            _files.MakeDir("wallets" + _tag);
            _files.WriteAtomic(WalletPath(key), GdJson.Stringify(WalletRules.ToJson(w), "  "));
        }

        /// <summary>:209-221 the server secret: file text strip_edges (GdStrings.StripEdges); if it is not 64 characters of
        /// hex (either case), make crypto.RandomBytes(32), write its lowercase hex, use it. Cached after the first call.</summary>
        public byte[] Secret()
        {
            if (_secret != null && _secret.Length > 0)
                return _secret;
            string text = GdStrings.StripEdges(_files.ReadOrNull(SecretPath) ?? "");
            if (!IsValidHex(text))
            {
                byte[] made = _crypto.RandomBytes(32);
                text = ToHex(made);
                _files.WriteAtomic(SecretPath, text);
            }
            _secret = FromHex(text);
            return _secret;
        }

        /// <summary>The secret file is valid when it is exactly 64 characters, all 0-9 a-f A-F.</summary>
        static bool IsValidHex(string s)
        {
            if (s.Length != 64)
                return false;
            foreach (char c in s)
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex)
                    return false;
            }
            return true;
        }

        /// <summary>Lowercase hex of bytes (Convert.ToHexString is not in netstandard2.1).</summary>
        static string ToHex(byte[] bytes)
        {
            var sb = new System.Text.StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Hex text (either case) back to bytes.</summary>
        static byte[] FromHex(string hex)
        {
            var b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
                b[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return b;
        }

        /// <summary>:225-226 server_id: crypto.Sha256Hex(lowercase hex of Secret()) first 12 characters.</summary>
        public string ServerId() => _crypto.Sha256Hex(ToHex(Secret())).Substring(0, 12);

        /// <summary>:234-241 signed_copy: Data = GdJson.Stringify of the 15-key dictionary at :235-240 (key, rev, coins, owned,
        /// outfit, earned, name, chips, chips_day, pity_t, chips_bought, chips_bought_day, chips_cashed, chips_cashed_day,
        /// chips_gift; Stringify sorts keys), Sig = crypto.HmacSha256Hex(Secret(), Data) (:229-230), Server = ServerId().</summary>
        public SignedCopy SignedCopy(string key, Wallet w)
        {
            var d = new GdDict<string, object?>();
            d["key"] = key;
            d["rev"] = w.Rev;
            d["coins"] = w.Coins;
            var owned = new List<object?>();
            foreach (string id in w.Owned)
                owned.Add(id);
            d["owned"] = owned;
            var outfit = new GdDict<string, object?>();
            foreach (var kv in w.Outfit)
                outfit[kv.Key] = kv.Value;
            d["outfit"] = outfit;
            d["earned"] = w.Earned;
            d["name"] = w.Name;
            d["chips"] = w.Chips;
            d["chips_day"] = w.ChipsDay;
            d["pity_t"] = w.PityT;
            d["chips_bought"] = w.ChipsBought;
            d["chips_bought_day"] = w.ChipsBoughtDay;
            d["chips_cashed"] = w.ChipsCashed;
            d["chips_cashed_day"] = w.ChipsCashedDay;
            d["chips_gift"] = w.ChipsGift;
            string data = GdJson.Stringify(d);
            return new SignedCopy { Server = ServerId(), Data = data, Sig = _crypto.HmacSha256Hex(Secret(), data) };
        }

        /// <summary>:245-254 check_copy: the wallet (FromJson of the parsed data) if genuine and theirs, else null.
        /// null copy = not a Dictionary. Refuses: server != ServerId(); data "" or longer than 20000 characters; sig wrong;
        /// data not a JSON object; its "key" (GdVar.Str) != key.</summary>
        public Wallet? CheckCopy(SignedCopy? copy, string key)
        {
            if (copy == null || copy.Server != ServerId())
                return null;
            string data = copy.Data;
            if (data == "" || data.Length > 20000 || copy.Sig != _crypto.HmacSha256Hex(Secret(), data))
                return null;
            if (GdJson.Parse(data) is not GdDict<string, object?> d)
                return null;
            if (GdVar.Str(d.Get("key", (object?)"")) != key)
                return null;
            return WalletRules.FromJson(d, _cosmetics);
        }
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
        public static string DayId(double unix, int biasMinutes)
        {
            long secs = (long)unix + (long)biasMinutes * 60 - DayStartH * 3600;   // int(unix) truncates toward zero
            DateTime d = new DateTime(1970, 1, 1).AddSeconds(secs);               // the UTC date of that instant
            return GdFormat.F("%04d-%02d-%02d", d.Year, d.Month, d.Day);
        }
        /// <summary>:44-52 top_up: chips added (0 = nothing).</summary>
        public static long TopUp(Wallet w, string day, long held = 0)
        {
            if (w.ChipsDay == day || w.Earned <= 0)   // ensure(w): every key always exists
                return 0;
            w.ChipsDay = day;
            long add = Math.Max(0, Daily - w.Chips - Math.Max(0, held));
            w.Chips += add;
            return add;
        }
        /// <summary>:55-60 pity.</summary>
        public static long PityStack(Wallet w, long now)
        {
            if (w.Chips >= PityBelow || now - w.PityT < PityGap)
                return 0;
            w.PityT = now;
            w.Chips += Pity;
            return Pity;
        }
        /// <summary>:76 gift_of.</summary>
        public static long GiftOf(Wallet w, long held = 0)
        {
            return GdMath.ClampI(w.ChipsGift, 0, Math.Max(0, w.Chips + held - Daily));
        }
        /// <summary>:81 norm.</summary>
        public static void Norm(Wallet w, long held = 0)
        {
            w.ChipsGift = GiftOf(w, held);   // GDScript: if w.has("chips_gift") — the key always exists
        }
        /// <summary>:87 cashable.</summary>
        public static long Cashable(Wallet w)
        {
            return Math.Max(0, w.Chips - Daily - Math.Max(0, w.ChipsGift));
        }
        /// <summary>:92 free_in.</summary>
        public static long FreeIn(Wallet w)
        {
            return Math.Min(w.Chips, Daily) + Math.Max(0, w.ChipsGift);
        }
        /// <summary>:99 take_free.</summary>
        public static long TakeFree(Wallet w, long amount, long held = 0)
        {
            long before = w.Chips + amount;
            long g = Math.Max(0, w.ChipsGift);
            long free0 = Math.Min(before, Daily) + g;
            long cash = Math.Max(0, before - Daily - g);
            long free = amount - Math.Min(amount, cash);
            w.ChipsGift = Math.Max(0, free0 - free - Math.Min(w.Chips, Daily));
            return free;
        }
        /// <summary>:111 receive.</summary>
        public static void Receive(Wallet w, long n, long free = 0)
        {
            long f0 = FreeIn(w);
            w.Chips += n;
            // GDScript: if free > 0 or w.has("chips_gift") — the key always exists, so this always runs
            w.ChipsGift = Math.Max(0, f0 + GdMath.ClampI(free, 0, n) - Math.Min(w.Chips, Daily));
        }
        /// <summary>:119 board_stack.</summary>
        public static long BoardStack(Wallet w)
        {
            return w.Chips - GiftOf(w);
        }
        /// <summary>:126 row: the night board row for a wallet key (made when missing).</summary>
        public static NightRow Row(NightBoard night, string key, string pname)
        {
            if (!night.Rows.Has(key))
                night.Rows[key] = new NightRow { Name = pname };
            NightRow r = night.Rows[key];
            if (pname != "")
                r.Name = pname;
            return r;
        }
        /// <summary>:138-158 night_payout: (key, smuckbucks, title) rows.</summary>
        public static List<(string Key, long Coins, string Title)> NightPayout(NightBoard night)
        {
            var outList = new List<(string Key, long Coins, string Title)>();
            var played = new List<string>();
            foreach (var kv in night.Rows)
                if (kv.Value.Played)
                    played.Add(kv.Key);
            if (played.Count < MinPlayers)
                return outList;
            var byStack = new List<string>(played);
            GdSort.Custom(byStack, (a, b) => night.Rows[a].Stack > night.Rows[b].Stack
                || (night.Rows[a].Stack == night.Rows[b].Stack && string.CompareOrdinal(a, b) < 0));
            int count = Math.Min(NightPrizes.Length, byStack.Count);
            for (int i = 0; i < count; i++)
                if (night.Rows[byStack[i]].Stack > 0)
                    outList.Add((byStack[i], NightPrizes[i], GdFormat.F("High Roller #%d", i + 1)));
            string lost = Top(night.Rows, played, "lost");
            if (lost != "")
                outList.Add((lost, DownBad, "DOWN BAD"));
            string drinks = Top(night.Rows, played, "drinks");
            if (drinks != "")
                outList.Add((drinks, HouseThanks, "THE HOUSE THANKS YOU"));
            return outList;
        }
        /// <summary>:173-201 board_text.</summary>
        public static string BoardText(NightBoard night)
        {
            var lines = new List<string> { "HIGH ROLLERS", "tonight" };
            var ks = night.Rows.Keys();
            GdSort.Custom(ks, (a, b) => night.Rows[a].Stack > night.Rows[b].Stack);
            int n = 0;
            foreach (string k in ks)
            {
                NightRow r = night.Rows[k];
                if (!r.Played)
                    continue;
                n += 1;
                if (n > 5)
                    break;
                lines.Add(GdFormat.F("%d. %s  %s", n, r.Name, Fmt(r.Stack)));
            }
            if (n == 0)
            {
                lines.Add("");
                lines.Add("Nobody yet. Go lose some chips.");
            }
            string best = Top(night.Rows, ks, "best");
            string lost = Top(night.Rows, ks, "lost");
            string dr = Top(night.Rows, ks, "drinks");
            lines.Add("");
            if (best != "")
                lines.Add(GdFormat.F("Biggest win: %s %s", night.Rows[best].Name, Fmt(night.Rows[best].Best)));
            if (lost != "")
                lines.Add(GdFormat.F("DOWN BAD: %s (-%s)", night.Rows[lost].Name, Fmt(night.Rows[lost].Lost)));
            if (dr != "")
                lines.Add(GdFormat.F("THE HOUSE THANKS YOU: %s", night.Rows[dr].Name));
            lines.Add("Paid at 6 AM: +40 / +25 / +15 Smuckbucks");
            return string.Join("\n", lines);
        }
        /// <summary>:204 fmt: 12345 -&gt; "12,345".</summary>
        public static string Fmt(long n)
        {
            string s = AbsDigits(n);   // str(absi(n)): a digit loop (Math.Abs overflows on long.MinValue)
            string grouped = "";
            while (s.Length > 3)
            {
                grouped = "," + s.Substring(s.Length - 3) + grouped;
                s = s.Substring(0, s.Length - 3);
            }
            return (n < 0 ? "-" : "") + s + grouped;
        }

        /// <summary>:161-169 _top: the key with the biggest value of field (ties: the smaller key wins, only above 0).</summary>
        static string Top(GdDict<string, NightRow> rows, List<string> keys, string field)
        {
            string best = "";
            long bv = 0;
            foreach (string k in keys)
            {
                long v = FieldOf(rows[k], field);
                if (v > bv || (v == bv && v > 0 && string.CompareOrdinal(k, best) < 0))
                {
                    bv = v;
                    best = k;
                }
            }
            return best;
        }

        /// <summary>rows[k].get(field, 0) for the three fields _top reads.</summary>
        static long FieldOf(NightRow r, string field)
        {
            switch (field)
            {
                case "lost": return r.Lost;
                case "drinks": return r.Drinks;
                case "best": return r.Best;
                default: return 0;
            }
        }

        /// <summary>The decimal digits of |n| (str(absi(n)) without the Math.Abs overflow on long.MinValue).</summary>
        static string AbsDigits(long n)
        {
            ulong a = n >= 0 ? (ulong)n : (ulong)(-(n + 1)) + 1UL;
            if (a == 0)
                return "0";
            char[] buf = new char[20];
            int i = buf.Length;
            while (a > 0)
            {
                buf[--i] = (char)('0' + (int)(a % 10));
                a /= 10;
            }
            return new string(buf, i, buf.Length - i);
        }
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
        /// <summary>net.gd:509 POINTS.get(kind, 0): win 3, fame 1, shame 0, anything else 0.</summary>
        public static long Points(string kind)
        {
            switch (kind)
            {
                case "win": return 3;
                case "fame": return 1;
                default: return 0;   // "shame" is 0 too
            }
        }

        public GdDict<string, LedgerEntry> Ledger { get; } = new GdDict<string, LedgerEntry>();
        public long RoundsPlayed { get; private set; }
        public GdDict<string, long> PlayedGames { get; } = new GdDict<string, long>();

        /// <summary>net.gd:512-533 record_round (minus _pay_round, which the server does with WalletRules).
        /// roster: peer -&gt; name of everyone connected.</summary>
        public void RecordRound(IReadOnlyList<Award> awarded, GdDict<int, string> roster)
        {
            RoundsPlayed += 1;
            foreach (var kv in roster)
                PlayedGames[kv.Value] = PlayedGames.Get(kv.Value, 0L) + 1;
            foreach (var a in awarded)
            {
                int pid = a.Peer;
                if (!roster.Has(pid))
                    continue;
                if (a.Kind.StartsWith("pay:", StringComparison.Ordinal))
                    continue;   // coins only (Wallet.earnings): no points, no title
                string nm = roster[pid];
                if (!Ledger.Has(nm))
                    Ledger[nm] = new LedgerEntry();
                var e = Ledger[nm];
                string kind = a.Kind;
                e.Pts += Points(kind);
                if (kind == "win")
                    e.Wins += 1;
                var bucket = kind == "shame" ? e.Shame : e.Titles;
                if (kind != "win")
                    bucket[a.Title] = bucket.Get(a.Title, 0L) + 1;
            }
        }

        /// <summary>:536-539 standings: names by points, high first (GdSort.Custom).</summary>
        public List<string> Standings()
        {
            var names = Ledger.Keys();
            GdSort.Custom(names, (a, b) => Ledger[a].Pts > Ledger[b].Pts);
            return names;
        }

        /// <summary>:543-547 standings_line.</summary>
        public string StandingsLine()
        {
            var parts = new List<string>();
            foreach (string nm in Standings())
                parts.Add(GdFormat.F("%s %d", nm, Ledger[nm].Pts));
            return "PARTY POINTS:  " + string.Join("   ", parts);
        }

        /// <summary>:550-556 _fmt_titles: the top 3 titles by count, " xN" when N &gt; 1.</summary>
        static string FmtTitles(GdDict<string, long> d)
        {
            var parts = new List<string>();
            var ks = d.Keys();
            GdSort.Custom(ks, (a, b) => d[a] > d[b]);
            foreach (string k in ks)
                parts.Add(k + (d[k] > 1 ? GdFormat.F(" x%d", d[k]) : ""));
            return string.Join(", ", parts.GetRange(0, Math.Min(3, parts.Count)));
        }

        /// <summary>:560-585 board_text.</summary>
        public string BoardText()
        {
            if (RoundsPlayed == 0)
                return "HALL OF FAME\n\nNo games played yet.\nGo make some bad decisions.";
            var lines = new List<string> { GdFormat.F("HALL OF FAME  (%d round%s)", RoundsPlayed, RoundsPlayed == 1 ? "" : "s"), "" };
            int i = 0;
            foreach (string nm in Standings())
            {
                i += 1;
                var e = Ledger[nm];
                string crown = i == 1 && e.Pts > 0 ? "  <- party MVP" : "";
                lines.Add(GdFormat.F("%d. %s  %d pts%s", i, nm, e.Pts, crown));
                if (!e.Titles.IsEmpty)
                    lines.Add("     " + FmtTitles(e.Titles));
            }
            string worst = "";
            long wn = 0;
            foreach (var kv in Ledger)
            {
                long n = 0;
                foreach (var t in kv.Value.Shame)
                    n += t.Value;
                if (n > wn)
                {
                    wn = n;
                    worst = kv.Key;
                }
            }
            if (worst != "")
            {
                lines.Add("");
                lines.Add("HALL OF SHAME");
                lines.Add(GdFormat.F("%s: %s", worst, FmtTitles(Ledger[worst].Shame)));
            }
            return string.Join("\n", lines);
        }
    }

    public sealed class LedgerEntry
    {
        public long Pts;
        public long Wins;
        public GdDict<string, long> Titles = new GdDict<string, long>();
        public GdDict<string, long> Shame = new GdDict<string, long>();
    }
}
