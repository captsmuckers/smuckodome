using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Players;
using SmuckoDome.Game.Platform;
using SmuckoDome.Net;

namespace SmuckoDome.Game.Economy
{
    /// <summary>net.gd:612 wallet_hello(token, copies) (client -&gt; server, MessageIds.WalletHello).</summary>
    public sealed class WalletHelloMsg : INetMessage
    {
        public string Token = "";
        public List<SignedCopy> Copies = new List<SignedCopy>();
        public void Write(NetWriter w)
        {
            w.String(Token);
            w.Int(Copies.Count);
            foreach (var c in Copies) WalletMsg.WriteCopy(w, c);
        }
        public void Read(NetReader r)
        {
            Token = r.String();
            int n = r.Checked(r.Int(), 3, 8);   // (MyCopies keeps at most 8)
            Copies.Clear();
            for (int i = 0; i < n; i++) Copies.Add(WalletMsg.ReadCopy(r));
        }
    }

    /// <summary>net.gd:635 shop_buy(id) (client -&gt; server, MessageIds.ShopBuy).</summary>
    public sealed class ShopBuyMsg : INetMessage
    {
        public string Id = "";
        public void Write(NetWriter w) => w.String(Id);
        public void Read(NetReader r) => Id = r.String();
    }

    /// <summary>net.gd:642 shop_wear(slot, id) (client -&gt; server, MessageIds.ShopWear).</summary>
    public sealed class ShopWearMsg : INetMessage
    {
        public string Slot = "", Id = "";
        public void Write(NetWriter w) { w.String(Slot); w.String(Id); }
        public void Read(NetReader r) { Slot = r.String(); Id = r.String(); }
    }

    /// <summary>net.gd:700 _c_wallet(w, earned, msg) (server -&gt; one client, MessageIds.Wallet): coins, chips, owned,
    /// outfit, the signed backup to keep, what the last game paid, why a request was refused.</summary>
    public sealed class WalletMsg : INetMessage
    {
        public long Coins, Chips, Earned;
        public List<string> Owned = new List<string>();
        public GdDict<string, string> Outfit = new GdDict<string, string>();
        public SignedCopy? Backup;
        public string Msg = "";

        public static void WriteCopy(NetWriter w, SignedCopy c) { w.String(c.Server); w.String(c.Data); w.String(c.Sig); }
        public static SignedCopy ReadCopy(NetReader r) => new SignedCopy { Server = r.String(), Data = r.String(), Sig = r.String() };

        public void Write(NetWriter w)
        {
            w.Long(Coins); w.Long(Chips); w.Long(Earned); w.String(Msg);
            w.Int(Owned.Count);
            foreach (var s in Owned) w.String(s);
            w.Int(Outfit.Count);
            foreach (var kv in Outfit) { w.String(kv.Key); w.String(kv.Value); }
            w.Bool(Backup != null);
            if (Backup != null) WriteCopy(w, Backup);
        }

        public void Read(NetReader r)
        {
            Coins = r.Long(); Chips = r.Long(); Earned = r.Long(); Msg = r.String();
            Owned = new List<string>();   // (a fresh list: FishNetFacade reuses one message instance per type and WalletNet keeps it)
            int n = r.Int();
            for (int i = 0; i < n; i++) Owned.Add(r.String());
            Outfit = new GdDict<string, string>();
            n = r.Int();
            for (int i = 0; i < n; i++) { string k = r.String(); Outfit[k] = r.String(); }
            Backup = r.Bool() ? ReadCopy(r) : null;
        }
    }

    /// <summary>
    /// P4-YARD-17b, Smuckbucks and the mirror shop over the network (net.gd:602-730 on Core WalletRules / WalletStore,
    /// wallet.gd:41-55 / 258-287 for the client's token and backups).
    /// Server: a wallet per peer, opened from the player's token when they say hello (the host's own when it joins),
    /// restored from the player's signed copy when ours is missing or older (a copy someone edited is refused: a fresh
    /// wallet); buy / wear (WalletRules, checked here, logged); the outfit on the roster (_dress); every finished game
    /// pays everyone who played (_pay_round: PLAYED + awards; <see cref="LastPay"/> is what the results card shows);
    /// each change goes to that player with a fresh signed backup.
    /// Client: the token (made once), the newest backup from each server kept, <see cref="Mine"/> and <see cref="Changed"/>.
    /// Files: <see cref="PlatformFactory"/> (the game: Unity's persistent data; tests: a temp folder per peer).
    /// </summary>
    public sealed class WalletNet : IDisposable
    {
        /// <summary>The platform for a peer, by its name ("srv", "cl_Ann"); tests point it at a temp folder.</summary>
        public static Func<string, UnityPlatform> PlatformFactory = _ => UnityPlatform.Default();

        readonly INetFacade _net;
        readonly Roster _ro;
        readonly UnityPlatform _pf;
        public readonly WalletStore Store;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        bool _helloSent;

        /// <summary>Server: peer -&gt; (key, wallet) (net.gd _wallets).</summary>
        public readonly GdDict<int, (string Key, Wallet W)> Wallets = new GdDict<int, (string, Wallet)>();
        /// <summary>Server: what the last finished game paid each peer (net.gd last_pay).</summary>
        public readonly GdDict<int, long> LastPay = new GdDict<int, long>();
        /// <summary>Client: my wallet as the server last sent it (net.gd my_wallet; null until it arrives).</summary>
        public WalletMsg? Mine;
        /// <summary>Client: my wallet changed (earned, msg) (net.gd wallet_changed).</summary>
        public event Action<long, string>? Changed;
        /// <summary>Server: pid's outfit changed (net.gd look_changed after _dress).</summary>
        public event Action<int>? Dressed;

        public static void RegisterMessages(INetFacade net)
        {
            net.Register<WalletMsg>(MessageIds.Wallet);
            net.Register<WalletHelloMsg>(MessageIds.WalletHello);
            net.Register<ShopBuyMsg>(MessageIds.ShopBuy);
            net.Register<ShopWearMsg>(MessageIds.ShopWear);
        }

        public WalletNet(INetFacade net, Roster roster, string peerName)
        {
            _net = net;
            _ro = roster;
            _pf = PlatformFactory(peerName);
            Store = new WalletStore(_pf, _pf, _pf, Cosmetics.Catalog);
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<WalletHelloMsg>((pid, m) => Open(pid, m.Token, Copies(m.Copies))));
                _subs.Add(net.OnServer<ShopBuyMsg>((pid, m) => ShopDo(pid, "buy", m.Id, "")));
                _subs.Add(net.OnServer<ShopWearMsg>((pid, m) => ShopDo(pid, "wear", m.Id, m.Slot)));
                roster.PlayerJoined += OnJoined;
                roster.PlayerLeft += OnLeft;
                if (roster.Players.ContainsKey(1))
                    OnJoined(1);
            }
            else
            {
                _subs.Add(net.OnClient<WalletMsg>(OnWallet));
                roster.PlayersUpdated += Hello;
            }
        }

        public void Dispose()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            _ro.PlayerJoined -= OnJoined;
            _ro.PlayerLeft -= OnLeft;
            _ro.PlayersUpdated -= Hello;
        }

        static GdDict<string, SignedCopy> Copies(List<SignedCopy> l)
        {
            var d = new GdDict<string, SignedCopy>();
            foreach (var c in l) d[c.Server] = c;
            return d;
        }

        /// <summary>net.gd:300-301: the host's own wallet (Host Here) when it joins.</summary>
        void OnJoined(int id)
        {
            if (id == 1 && !_ro.Dedicated)
                Open(1, LocalToken(), MyCopies());
        }

        /// <summary>net.gd:497 a peer left: forget its wallet (it's on disk).</summary>
        void OnLeft(int id) => Wallets.Remove(id);

        // ------------------------------------------------------------------ server

        /// <summary>Server: kick.gd's ban for a wallet (peer, key -&gt; why its owner may not be here, "" = they may).</summary>
        public Func<int, string, string>? Turned;

        /// <summary>net.gd:617-630 _wallet_open. One for each connection (another needs another), and a player's wallet is open once: on two
        /// connections (an old one that hasn't timed out yet) both hold the same, or each save would undo the other's.</summary>
        public void Open(int pid, string token, GdDict<string, SignedCopy>? copies = null)
        {
            if (Wallets.ContainsKey(pid) || !_ro.Players.TryGetValue(pid, out var e) || token.Length < 16 || token.Length > 128)
                return;
            string key = Store.KeyOf(token);
            string turned = Turned?.Invoke(pid, key) ?? "";
            if (turned != "")
            {
                _ro.Remove(pid, turned);
                return;
            }
            var also = Wallets.Keys().FindAll(o => Wallets[o].Key == key);
            var ghosts = also.FindAll(o => o != 1 && _ro.OutOfTouch(o));   // (their own from before the crash: they needn't stand next to it for a minute)
            var w = also.Count > 0 ? Wallets[also[0]].W : Store.Load(key);
            var theirs = copies != null && copies.TryGetValue(Store.ServerId(), out var c) ? Store.CheckCopy(c, key) : null;
            if (theirs != null && theirs.Rev > w.Rev)
            {
                _ro.LogLine(GdFormat.F("Restored %s's Smuckbucks from their backup ($%d, %d items)", e.Name, theirs.Coins, (long)theirs.Owned.Count));
                w = theirs;
                foreach (int o in also)
                    Wallets[o] = (key, w);   // (what we had was out of date for them too)
            }
            else
                also.Clear();   // (nothing new for them)
            w.Name = e.Name;
            Wallets[pid] = (key, w);
            if (w.Rev > 0)
                Store.Save(key, w);   // (a new one with nothing in it yet is saved with its first change)
            also.Add(pid);
            foreach (int o in also)
            {
                Dress(o);
                Send(o, 0, "");
            }
            foreach (int o in ghosts)
                _ro.Remove(o, "You joined this game again on another connection.");
        }

        /// <summary>net.gd:648-661 shop_do (the host calls it directly for itself).</summary>
        public void ShopDo(int pid, string what, string id, string slot)
        {
            if (pid == 0)
                pid = 1;
            if (!Wallets.TryGetValue(pid, out var e))
                return;
            long had = e.W.Coins;
            string err = what == "buy" ? WalletRules.Buy(e.W, id, Cosmetics.Catalog) : WalletRules.Wear(e.W, slot, id, Cosmetics.Catalog);
            if (err == "")
            {
                Store.Save(e.Key, e.W);
                if (what == "buy" && e.W.Coins < had)
                    _ro.LogLine(GdFormat.F("%s bought %s", _ro.Players[pid].Name, Cosmetics.Items[id].Name));
                Dress(pid);
            }
            Send(pid, 0, err);
        }

        /// <summary>net.gd:664-670 _dress: the roster's outfit follows the wallet's (the yard re-dresses you).</summary>
        void Dress(int pid)
        {
            var w = Wallets[pid].W;
            var e = _ro.Players[pid];
            if (Same(e.Outfit, w.Outfit))
                return;
            var o = new GdDict<string, string>();
            foreach (var kv in w.Outfit) o[kv.Key] = kv.Value;
            e.Outfit = o;
            _ro.Resync();   // (net.gd:669 _sync: every peer's roster has it)
            Dressed?.Invoke(pid);   // (net.gd:670 look_changed: the yard re-dresses you where you stand)
        }

        static bool Same(GdDict<string, string> a, GdDict<string, string> b)
        {
            if (a.Count != b.Count) return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out var v) || v != kv.Value) return false;
            return true;
        }

        /// <summary>net.gd:674-686 _pay_round: after every finished game, everyone who played earns Smuckbucks.</summary>
        public void PayRound(IReadOnlyList<Award> awarded)
        {
            LastPay.Clear();
            foreach (var kv in _ro.Players)
            {
                int pid = kv.Key;
                if (!Wallets.TryGetValue(pid, out var e))
                    continue;
                long n = WalletRules.Earnings(pid, awarded);
                LastPay[pid] = n;
                e.W.Coins += n;
                e.W.Earned += n;
                Store.Save(e.Key, e.W);
                Send(pid, n, "");
            }
        }

        /// <summary>The platform's files (the casino's night board file lives next to the wallets).</summary>
        public SmuckoDome.Core.Platform.IFiles Files => _pf;

        /// <summary>net.gd:689-696 _send_wallet with Smuckbucks earned (the casino's nightly prizes).</summary>
        public void SendWalletEarned(int pid, long earned)
        {
            if (Wallets.ContainsKey(pid))
                Send(pid, earned, "");
        }

        /// <summary>net.gd:689-696 _send_wallet with nothing earned (the casino's chips moved).</summary>
        public void SendWallet(int pid)
        {
            if (Wallets.ContainsKey(pid))
                Send(pid, 0, "");
        }

        /// <summary>net.gd:689-696 _send_wallet.</summary>
        void Send(int pid, long earned, string msg)
        {
            var e = Wallets[pid];
            var m = new WalletMsg { Coins = e.W.Coins, Chips = e.W.Chips, Earned = earned, Msg = msg, Backup = Store.SignedCopy(e.Key, e.W) };
            m.Owned.AddRange(e.W.Owned);
            foreach (var kv in e.W.Outfit) m.Outfit[kv.Key] = kv.Value;
            if (pid == 1 && !_ro.Dedicated)
                OnWallet(m);
            else if (pid != 1)
                _net.ToPeer(pid, m, Delivery.Reliable);
        }

        // ------------------------------------------------------------------ client

        /// <summary>net.gd:700-705 _c_wallet: keep the backup, then my wallet.</summary>
        void OnWallet(WalletMsg m)
        {
            if (m.Backup != null)
                KeepCopy(m.Backup);
            Mine = m;
            Changed?.Invoke(m.Earned, m.Msg);
        }

        /// <summary>net.gd:609-614: a client says hello once its roster has it (right after register).</summary>
        void Hello()
        {
            if (_helloSent || !_ro.Players.ContainsKey(_net.MyId))
                return;
            _helloSent = true;
            var hm = new WalletHelloMsg { Token = LocalToken() };
            foreach (var kv in MyCopies()) hm.Copies.Add(kv.Value);
            _net.ToServer(hm, Delivery.Reliable);
        }

        /// <summary>net.gd:716-728 shop_request_buy / shop_request_wear.</summary>
        public void RequestBuy(string id)
        {
            if (_net.IsServer) ShopDo(1, "buy", id, "");
            else _net.ToServer(new ShopBuyMsg { Id = id }, Delivery.Reliable);
        }

        public void RequestWear(string slot, string id)
        {
            if (_net.IsServer) ShopDo(1, "wear", id, slot);
            else _net.ToServer(new ShopWearMsg { Slot = slot, Id = id }, Delivery.Reliable);
        }

        /// <summary>wallet.gd:45-53 local_token: 16 random bytes as hex, made once (Godot keeps it in settings.cfg
        /// [profile] token; here profile_token.txt in the same folder).</summary>
        public string LocalToken()
        {
            string t = GdStrings.StripEdges(_pf.ReadOrNull("profile_token.txt") ?? "");
            if (t.Length < 16)
            {
                var b = _pf.RandomBytes(16);
                var sb = new System.Text.StringBuilder();
                foreach (var x in b) sb.Append(x.ToString("x2"));
                t = sb.ToString();
                _pf.WriteAtomic("profile_token.txt", t);
            }
            return t;
        }

        /// <summary>settings.gd:151-163 (Settings &gt; Profile): use another PC's profile code from the next join on; the old one
        /// is kept beside it (profile_token.old.txt), as Godot keeps [profile] old_token.</summary>
        public void UseToken(string token)
        {
            string old = _pf.ReadOrNull("profile_token.txt") ?? "";
            if (old != "")
                _pf.WriteAtomic("profile_token.old.txt", old);
            _pf.WriteAtomic("profile_token.txt", token);
        }

        string BackupDir => "wallet_backups" + Store.LabTag();

        /// <summary>wallet.gd:258-272 keep_copy: the newest signed copy from each server.</summary>
        public void KeepCopy(SignedCopy copy)
        {
            string sid = copy.Server;
            if (sid.Length != 12 || !IsHex(sid))
                return;
            var d = new GdDict<string, object?> { ["server"] = copy.Server, ["data"] = copy.Data, ["sig"] = copy.Sig };
            try
            {
                _pf.MakeDir(BackupDir);
                _pf.WriteAtomic(BackupDir + "/" + sid + ".json", GdJson.Stringify(d));
            }
            catch (System.IO.IOException e)
            {
                // a backup that can't be written must never stop the wallet message (or the rest of the packet)
                UnityEngine.Debug.LogWarning("wallet backup not kept: " + e.Message);
            }
        }

        static bool IsHex(string s)
        {
            foreach (char ch in s)
                if (!Uri.IsHexDigit(ch)) return false;
            return true;
        }

        /// <summary>wallet.gd:275-287 my_copies: every copy we have, {server id: copy} (at most 8).</summary>
        public GdDict<string, SignedCopy> MyCopies()
        {
            var o = new GdDict<string, SignedCopy>();
            foreach (var fn in _pf.List(BackupDir))
            {
                if (!fn.EndsWith(".json", StringComparison.Ordinal) || o.Count >= 8)
                    continue;
                if (GdJson.Parse(_pf.ReadOrNull(BackupDir + "/" + fn) ?? "") is GdDict<string, object?> c)
                {
                    var sc = new SignedCopy { Server = GdVar.Str(c.Get("server", (object?)"")), Data = GdVar.Str(c.Get("data", (object?)"")), Sig = GdVar.Str(c.Get("sig", (object?)"")) };
                    o[sc.Server] = sc;
                }
            }
            return o;
        }

        /// <summary>Tests: the platform (a temp folder) this peer uses.</summary>
        public UnityPlatform Platform => _pf;
    }
}
