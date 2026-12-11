using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino.gd (P4-CAS-17, the mode core of SMUCKO'S; built on demand by <see cref="CasinoArea"/>): the
    /// tables, the bank, the way in and out, the seats and each player's own state.
    /// - The bank (casino.gd:296-660): chips live in the server wallets (labs: lab-only accounts). A bet goes through
    ///   TryBet (rate, table, wallet, open, range, kind, amount, balance, limit) into escrow per table; Settle takes the
    ///   stake out and pays the player; Refund gives a table's chips back; a leaver's chips go back into their wallet the
    ///   moment they are gone unless they ride on an outcome (the table settles those later, into their wallet file).
    /// - Fair play: a table only ever reads the presser's own place and chips; nobody's bet, camera or outcome can be
    ///   touched by anyone else (the guard against bodies: CasinoFair, CAS-21).
    /// - Seats (S-SEAT, casino.gd:1043-1112): sitting costs no entity; the body is frozen at the seat and put back every
    ///   tick, grabbing and slapping off; {use} stands you up; a slap knocks you off (the lounge seats are the hijinks spot).
    /// - Each player's own state (_c_me: chips, in, seat, ban, chips held per table) goes to them alone, when it changes.
    /// The room is <see cref="CasinoRoom"/> (layout.gd, CAS-12 / 13).
    /// </summary>
    public sealed partial class Casino
    {
        public const double SaveEvery = 5.0;
        public const int BetRate = 8;
        public const double BounceTime = 60.0;

        public readonly LobbyMode Mode;
        public readonly CasinoArea Area;
        public IGame Game => Mode.Game;
        public GameSession Session => (GameSession)Mode.Game;
        public readonly Transform Root;
        public readonly CasinoButtons Btn;
        /// <summary>casino.gd:58 fair: fair play's guard (CAS-21; the veil is CAS-22).</summary>
        public readonly CasinoFair Fair;
        public readonly GdDict<string, CasinoTable> Tables = new GdDict<string, CasinoTable>();
        /// <summary>casino.gd:61 escrow: table id -&gt; {pid: chips held}.</summary>
        public readonly GdDict<string, GdDict<int, long>> Escrow = new GdDict<string, GdDict<int, long>>();
        public int Bets, Refunded, Saves, TopUps, Pities, EnteredN, LeftN;
        public readonly GdDict<string, int> Rejected = new GdDict<string, int>();
        /// <summary>Labs: lab-only chip accounts for players with no wallet (casino.gd:308-312, Net.lab "casino*").</summary>
        public static bool LabChips;
        readonly GdDict<int, Wallet> _labW = new GdDict<int, Wallet>();
        /// <summary>pid -&gt; their wallet entry while they're here (casino.gd:389 _left: a refund after they've gone lands).</summary>
        readonly GdDict<int, (string Key, Wallet W)> _left = new GdDict<int, (string, Wallet)>();
        readonly GdDict<int, bool> _dirty = new GdDict<int, bool>();
        readonly GdDict<int, (int Sec, int N)> _rate = new GdDict<int, (int, int)>();
        readonly HashSet<string> _logged = new HashSet<string>();
        readonly GdDict<int, int> _prevB = new GdDict<int, int>();
        readonly GdDict<int, int> _pressed = new GdDict<int, int>();
        readonly GdDict<int, int> _held = new GdDict<int, int>();
        readonly GdDict<string, (string Tid, int Pid, long Stake, long Pay)> _results = new GdDict<string, (string, int, long, long)>();
        readonly GdDict<int, CasinoMeMsg> _sent = new GdDict<int, CasinoMeMsg>();
        double _clock, _saveT, _syncT;
        long _ticks;
        /// <summary>Client (and the host's own copy): my casino state from the server.</summary>
        public CasinoMeMsg Me = new CasinoMeMsg();
        /// <summary>Client: my latest result (labs; the wallet widget).</summary>
        public CasinoResultMsg? LastResult;
        public int ResultsSeen;
        public readonly List<CbtnNopeMsg> Nopes = new List<CbtnNopeMsg>();

        public BlackjackTable Blackjack = null!;
        /// <summary>The karaoke stage (P4-CAS-25).</summary>
        public StageTable Stage = null!;

        public Casino(LobbyMode mode, CasinoArea area)
        {
            Mode = mode;
            Area = area;
            Root = new GameObject("Casino").transform;
            Root.SetParent(mode.transform, false);
            Btn = new CasinoButtons(this);
            Btn.OnOut = LeaveMachine;   // (casino.gd:165: taken out / walked away: let go of the machine camera)
            Fair = new CasinoFair(this);
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>casino.gd:109-256 build: the room, then every table (only the tables ported so far).</summary>
        public void Build()
        {
            CasinoRoom.BuildAll(Root);   // (layout.gd build: CAS-12 / 13)
            BuildBoard();
            Blackjack = new BlackjackTable();
            AddTable(Blackjack);
            Stage = new StageTable();
            AddTable(Stage);
        }

        /// <summary>casino.gd:237-254 _build_table (labs add their own: casino_lab.gd LabTable).</summary>
        public void AddTable(CasinoTable t)
        {
            t.Casino = this;
            t.Btn = Btn;
            t.Root = new GameObject(t.Id).transform;
            t.Root.SetParent(Root, false);
            t.Build();
            Tables[t.Id] = t;
        }

        public void ServerStart()
        {
            RestoreHot();
            foreach (var t in Tables.Values())
                t.ServerStart();
        }

        // ------------------------------------------------------------------ net

        /// <summary>part.gd bcast for casino nodes: every peer that has the casino built (and the host's own copy).</summary>
        public void ToLoaded<T>(T m, Delivery d) where T : INetMessage
        {
            var n = Game.Net;
            n.ToSome(p => p != n.MyId && Area.PeerOk(p), m, d);
            if (!Game.Roster.Dedicated && n.HasLocalPlayer)
                n.ToPeer(n.MyId, m, d);
        }

        /// <summary>part.gd to_peer: one player (the host's own copy runs here).</summary>
        public void ToPeer<T>(int pid, T m, Delivery d) where T : INetMessage
        {
            var n = Game.Net;
            if (pid == n.MyId)
            {
                if (!Game.Roster.Dedicated)
                    n.ToPeer(pid, m, d);
            }
            else if (Area.PeerOk(pid))
                n.ToPeer(pid, m, d);
        }

        public IPlayer? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? p : null;

        // ------------------------------------------------------------------ wallets (server)

        /// <summary>casino.gd:296-312 wallet: the wallet chips live in (labs: a lab-only account); null = can't play.</summary>
        public Wallet? WalletOf(int pid)
        {
            var wn = Session.Wallets.Wallets;
            var ro = (Roster)Session.Roster;
            bool bot = (!ro.IsPeer(pid) && pid != 1) || (Smoke && ro.Players.TryGetValue(pid, out var re) && re.Bot);   // (--casino-smoke: --bot clients play lab chips, never their real wallet)
            if (wn.TryGetValue(pid, out var e) && !bot)
            {
                _left[pid] = e;
                Store.Keys[pid] = e.Key;
                return e.W;
            }
            if (_left.TryGetValue(pid, out var lw) && !bot)
                return lw.W;
            if ((LabChips || Smoke) && !Store.Keys.ContainsKey(pid))
            {
                if (!_labW.TryGetValue(pid, out var w))
                    _labW[pid] = w = new Wallet { Chips = 0, ChipsDay = "", PityT = 0, Earned = 10 };
                return w;
            }
            return null;
        }

        public long ChipsOf(int pid) => WalletOf(pid)?.Chips ?? 0;

        /// <summary>casino.gd:324-333 add_chips: chips in or out, never below zero.</summary>
        public bool AddChips(int pid, long n, bool saveNow = false)
        {
            var w = WalletOf(pid);
            if (w == null || w.Chips + n < 0)
                return false;
            w.Chips += n;
            Touch(pid, saveNow);
            return true;
        }

        /// <summary>casino.gd:374-375 spend: buying from the house.</summary>
        public bool Spend(int pid, long n) => AddChips(pid, -n, true);

        void Touch(int pid, bool saveNow)
        {
            _dirty[pid] = true;
            var w = WalletOf(pid);
            if (w != null)
                ChipsRules.Norm(w, HeldTotal(pid));   // (losses eat free gift chips first)
            if (saveNow)
                Flush(pid);
        }

        /// <summary>casino.gd:422-430 _flush: save the wallet and send it (a lab account just stops being dirty).</summary>
        void Flush(int pid)
        {
            var wn = Session.Wallets;
            if (!wn.Wallets.ContainsKey(pid) && _left.ContainsKey(pid))
                return;   // (gone: the leaver refund saves it)
            _dirty.Remove(pid);
            if (wn.Wallets.TryGetValue(pid, out var e))
            {
                wn.Store.Save(e.Key, e.W);
                wn.SendWallet(pid);
                Saves++;
            }
        }

        void FlushAll()
        {
            foreach (var pid in _dirty.Keys())
                Flush(pid);
        }

        /// <summary>casino.gd:337-355 credit: chips owed to someone who may have gone (their wallet, or their wallet file).</summary>
        public bool Credit(int pid, long n)
        {
            if (n <= 0)
                return true;
            if (WalletOf(pid) != null)
                return AddChips(pid, n, true);
            if (!Store.Keys.TryGetValue(pid, out var key) || key == "")
                return false;
            var wn = Session.Wallets;
            foreach (var kv in wn.Wallets)
                if (kv.Value.Key == key && ((Roster)Session.Roster).IsPeer(kv.Key))
                    return AddChips(kv.Key, n, true);
            var w = wn.Store.Load(key);
            w.Chips += n;
            ChipsRules.Norm(w);
            wn.Store.Save(key, w);
            Refunded += (int)n;
            Debug.Log("casino: " + n + " chips owed to " + pid + " (gone) went into their wallet file");
            return true;
        }

        /// <summary>casino.gd:396-419 _refund_leavers: someone left with chips on a table: back into their wallet file now.</summary>
        void RefundLeavers()
        {
            var wn = Session.Wallets;
            foreach (var pid in _left.Keys())
            {
                if (wn.Wallets.ContainsKey(pid))
                    continue;
                var e = _left[pid];
                _left.Remove(pid);
                long back = 0;
                foreach (var tid in Escrow.Keys())
                {
                    var es = Escrow[tid];
                    if (!es.ContainsKey(pid))
                        continue;
                    if (Tables.TryGetValue(tid, out var t) && !t.OnGone(pid))
                        continue;   // (riding on an outcome already: the table settles it into their file)
                    back += es[pid];
                    es.Remove(pid);
                }
                if (back > 0 || _dirty.ContainsKey(pid))
                {
                    e.W.Chips += back;
                    ChipsRules.Norm(e.W);
                    wn.Store.Save(e.Key, e.W);
                    Refunded += (int)back;
                    Debug.Log("casino: " + pid + " left with " + back + " chips on the tables: refunded");
                }
                _dirty.Remove(pid);
            }
        }

        /// <summary>casino.gd:447-467 try_bet: "" = taken into escrow; else why not (dropped silently, logged once).</summary>
        public string TryBet(int pid, string tid, string kind, long amount)
        {
            string err = CheckBet(pid, tid, kind, amount);
            if (err != "")
            {
                Rejected[err] = Rejected.Get(err, 0) + 1;
                if (_logged.Add(pid + "/" + err))
                    Debug.Log("casino: dropped a bet from " + Mode.PNameOf(pid) + " (" + err + ": " + tid + " " + kind + " " + amount + ")");
                return err;
            }
            var w = WalletOf(pid)!;
            w.Chips -= amount;
            if (!Escrow.TryGetValue(tid, out var es))
                Escrow[tid] = es = new GdDict<int, long>();
            es[pid] = es.Get(pid, 0) + amount;
            Bets++;
            _dirty[pid] = true;
            Tables[tid].OnBet(pid, kind, amount);
            return "";
        }

        string CheckBet(int pid, string tid, string kind, long amount)
        {
            int sec = (int)_clock;
            var rt = _rate.Get(pid, (-1, 0));
            if (rt.Sec != sec)
                rt = (sec, 0);
            rt.N++;
            _rate[pid] = rt;
            if (rt.N > BetRate)
                return "rate";
            if (!Tables.TryGetValue(tid, out var t))
                return "table";
            var p = PlayerOf(pid);
            var w = WalletOf(pid);
            if (w == null || p == null)
                return "wallet";
            if (!t.BettingOpen())
                return "closed";
            if (!t.InRange(p))
                return "range";
            if (!t.Legal(kind))
                return "kind";
            if (amount <= 0 || (t.Steps.Length > 0 ? Array.IndexOf(t.Steps, amount) < 0 : (amount < t.BetMin || amount > t.BetMax)))
                return "amount";
            if (amount > w.Chips)
                return "balance";
            if (HeldOn(tid, pid) + amount > t.Limit)
                return "limit";
            return "";
        }

        /// <summary>casino.gd:502-513 held_total: chips this player has riding on every table (and under an older peer id
        /// of the same wallet, from before a reconnect).</summary>
        public long HeldTotal(int pid)
        {
            long n = 0;
            string key = Store.Keys.Get(pid, "");
            var wn = Session.Wallets.Wallets;
            foreach (var es in Escrow.Values())
            {
                n += es.Get(pid, 0);
                if (key == "")
                    continue;
                foreach (var kv in es)
                    if (kv.Key != pid && !wn.ContainsKey(kv.Key) && Store.Keys.Get(kv.Key, "") == key)
                        n += kv.Value;
            }
            return n;
        }

        public long HeldOn(string tid, int pid) => Escrow.TryGetValue(tid, out var es) ? es.Get(pid, 0) : 0;

        /// <summary>casino.gd:521-554 settle: `stake` out of escrow, `pay` to the player (0 lost, stake push, more a win).</summary>
        public void Settle(string tid, int pid, long stake, long pay, bool saveNow = true)
        {
            if (!Escrow.TryGetValue(tid, out var e))
                Escrow[tid] = e = new GdDict<int, long>();
            long had = e.Get(pid, 0);
            // (escrow short of the stake: that part was already given back, a leaver refund that ran first; nobody
            // gets their stake twice)
            pay = Math.Max(0, pay - Math.Max(0, stake - had));
            stake = Math.Min(stake, had);
            if (had - stake <= 0)
                e.Remove(pid);
            else
                e[pid] = had - stake;
            var w = WalletOf(pid);
            if (w == null)
            {
                Credit(pid, pay);
                return;
            }
            w.Chips += pay;
            string rk = tid + "|" + pid;
            var rr = _results.Get(rk, (tid, pid, 0L, 0L));
            _results[rk] = (tid, pid, rr.Stake + stake, rr.Pay + pay);
            ResultStarted(rk);
            Touch(pid, saveNow);
        }

        /// <summary>casino.gd:631-647 refund: everything a table holds goes back (pid -1 = everyone).</summary>
        public void Refund(string tid, int pid = -1)
        {
            if (!Escrow.TryGetValue(tid, out var e))
                return;
            foreach (var k in e.Keys())
            {
                if (pid != -1 && k != pid)
                    continue;
                long back = e[k];
                e.Remove(k);
                var w = WalletOf(k);
                if (w != null)
                {
                    w.Chips += back;
                    Refunded += (int)back;
                    Touch(k, false);
                }
                else
                    Credit(k, back);
            }
        }

        /// <summary>casino.gd:664-686 teardown: the casino is going away (freed when idle, or a match loads): every open
        /// bet goes back to its owner first, the casino's props with it.</summary>
        public void Teardown()
        {
            RefundLeavers();
            foreach (var tid in Escrow.Keys())
                Refund(tid);
            foreach (var t in Tables.Values())
                t.Teardown();
            foreach (var pid in new List<int>(Seats.Keys()))
                if (PlayerOf(pid) is PlayerBody pb)
                {
                    pb.Freeze = false;
                    pb.GrabLock = false;
                }
            Seats.Clear();
            Btn.Inside.Clear();
            Fair.Teardown();
            FlushAll();
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
                if (kv.Value != null && kv.Value.Valid && kv.Value.Kind != "player" && kv.Value.Meta.TryGetValue("zone", out var z) && z as string == "casino")
                    Game.Despawn(kv.Key);
            if (Root != null)
                UnityEngine.Object.Destroy(Root.gameObject);
        }

        /// <summary>Server: chips held on every table right now (the area frees an empty casino only at 0, or late).</summary>
        public long HeldAll()
        {
            long n = 0;
            foreach (var es in Escrow.Values())
                foreach (var kv in es)
                    n += kv.Value;
            return n;
        }

        // ------------------------------------------------------------------ in and out (server)

        public static readonly Vec3 ArriveRoom = new Vec3(0, 1.0f, 4.4f);   // layout.gd:37 ARRIVE
        public static readonly Vec3 Outside = new Vec3(9.6f, 1.0f, -15.6f);  // layout.gd:43 OUTSIDE (world)

        /// <summary>casino.gd:960-967 enter: down the cellar stairs (the area fades the screen), the daily stack.</summary>
        public void Enter(IPlayer p)
        {
            EnteredN++;
            if (p is PlayerBody pb && pb.GrabTarget != null)
                pb.Release();
            Mode.Respawn(p, L.At(ArriveRoom));
            if (p is PlayerBody b)
                b.Facing = new Vec3(0, 0, -1);
            Welcome(p.PeerId);
        }

        /// <summary>casino.gd:970-986 welcome: Earl's daily top-up, or the pity check.</summary>
        public void Welcome(int pid)
        {
            var w = WalletOf(pid);
            if (w == null)
                return;
            long add = ChipsRules.TopUp(w, ChipsRules.DayId(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0), HeldTotal(pid));
            if (add > 0)
            {
                TopUps++;
                Touch(pid, true);
                return;
            }
            if (w.Earned <= 0 && w.Chips <= 0 && w.ChipsDay == "")
                PopHead(pid, "PLAY A MATCH FIRST", PopGrey);   // (then Earl gives you 1,000 chips a day)
            PityCheck(pid);
        }

        /// <summary>casino.gd:989-1000 pity_check: bust out, Grandma's pity stack (once every 10 minutes).</summary>
        public void PityCheck(int pid)
        {
            var w = WalletOf(pid);
            if (w == null || HeldTotal(pid) > 0)
                return;
            if (ChipsRules.PityStack(w, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) > 0)
            {
                Pities++;
                Touch(pid, true);
                PopHead(pid, "GRANDMA", PopPink, 1.1);   // ("Don't tell your mother." The +100 pops on the wallet card)
            }
        }

        /// <summary>casino.gd:1003-1009 leave: up the stairs into the yard.</summary>
        public void Leave(IPlayer p)
        {
            LeftN++;
            if (p is PlayerBody pb && pb.GrabTarget != null)
                pb.Release();
            Btn.Drop(p.PeerId);
            Mode.Respawn(p, Outside);
            if (p is PlayerBody b)
                b.Facing = new Vec3(0, 0, 1);
        }

        /// <summary>casino.gd:1571-1573 let_go: out of your machine without a word (UNSTUCK); your client drops the machine's
        /// camera (CasinoLetGoMsg; the client half is CAS-23's leave_machine).</summary>
        public void LetGo(int pid)
        {
            Btn.Drop(pid, false);
            ToPeer(pid, new CasinoLetGoMsg(), Delivery.Reliable);
        }

        /// <summary>casino.gd:768-778: in the casino's walls.</summary>
        public bool IsInside(IPlayer p) => L.Inside(p.Position);

        public List<IPlayer> InsidePlayers()
        {
            var o = new List<IPlayer>();
            foreach (var p in Mode.Players())
                if (IsInside(p))
                    o.Add(p);
            return o;
        }

        public int PressedOf(int pid) => _pressed.Get(pid, 0);
        public int ButtonsOf(int pid) => _held.Get(pid, 0);

        // ------------------------------------------------------------------ seats (S-SEAT, server)

        public sealed class Seat
        {
            public string Tid = "";
            public int Idx;
            public Vec3 Pos;
            public Quat Rot;
        }
        /// <summary>casino.gd:1040 seats: pid -&gt; the seat they're in.</summary>
        public readonly GdDict<int, Seat> Seats = new GdDict<int, Seat>();

        /// <summary>casino.gd:1043-1051 sit.</summary>
        public bool Sit(IPlayer p, string tid, int idx, Vec3 pos, Quat rot)
        {
            if (p.Vehicle != null || SeatedIn(tid, idx) != null || Seats.ContainsKey(p.PeerId))
                return false;
            if (p is PlayerBody pb && pb.GrabTarget != null)
                pb.Release();
            Seats[p.PeerId] = new Seat { Tid = tid, Idx = idx, Pos = pos, Rot = rot };
            p.Freeze = true;
            Hold(p, Seats[p.PeerId], true);
            return true;
        }

        /// <summary>casino.gd:1054-1068 stand: up in front of the seat (knocked: where the slap left you).</summary>
        public void Stand(IPlayer p, bool knocked = false)
        {
            if (!Seats.TryGetValue(p.PeerId, out var s))
            {
                p.Freeze = false;
                return;
            }
            Seats.Remove(p.PeerId);
            p.Freeze = false;
            if (p is PlayerBody pb)
                pb.GrabLock = false;
            if (!knocked)
                Mode.Respawn(p, s.Pos + Vec3.Transform(new Vec3(0, 0, 0.7f), s.Rot) + Vec3.UnitY * 0.1f);
            if (Tables.TryGetValue(s.Tid, out var t))
                t.OnStand(p.PeerId, s.Idx);
        }

        /// <summary>casino.gd:1071-1080 _hold: pinned at the seat; locked = no grabbing or slapping (the table's buttons).</summary>
        void Hold(IPlayer p, Seat s, bool locked)
        {
            p.Position = s.Pos;
            p.Rotation = s.Rot;
            p.Velocity = Vec3.Zero;
            p.AngularVelocity = Vec3.Zero;
            if (p is PlayerBody pb)
            {
                pb.Facing = -Vec3.Transform(Vec3.UnitZ, s.Rot);
                if (locked)
                    pb.GrabLock = true;
            }
        }

        public IPlayer? SeatedIn(string tid, int idx)
        {
            foreach (var kv in Seats)
                if (kv.Value.Tid == tid && kv.Value.Idx == idx)
                    return PlayerOf(kv.Key);
            return null;
        }

        void TickSeats()
        {
            foreach (var pid in Seats.Keys())
            {
                var p = PlayerOf(pid);
                if (p == null)
                {
                    Seats.Remove(pid);
                    continue;
                }
                bool lounge = Seats[pid].Tid == "lounge";   // (a chair, a stool: {use} stands you up; the lounge: {jump})
                if (!lounge && (PressedOf(pid) & 8) != 0)
                {
                    _pressed[pid] = PressedOf(pid) & ~8;   // (the table doesn't see this use)
                    Stand(p);
                    continue;
                }
                Hold(p, Seats[pid], !lounge);
            }
        }

        /// <summary>casino.gd:689-695 on_slap: slapped off your seat; then every table's own.</summary>
        public void OnSlap(IPlayer a, IEntity b)
        {
            if (b is IPlayer bp && Seats.ContainsKey(bp.PeerId))
            {
                Stand(bp, true);
                var f = a is PlayerBody ab ? ab.Facing : Vec3.Zero;
                bp.ApplyCentralImpulse((f * 4.0f + Vec3.UnitY * 2.0f) * bp.Mass);
                if (bp is PlayerBody kb)
                    kb.Knock(1.0);
            }
            foreach (var t in Tables.Values())
                t.OnSlap(a, b);
        }

        // ------------------------------------------------------------------ tick (server)

        /// <summary>casino.gd:893-940 tick.</summary>
        public void Tick(double dt)
        {
            _clock += dt;
            _ticks++;
            Btn.Tick(dt);
            if (Smoke)
                SmokeTick(dt);
            TickCallouts(dt);
            foreach (var p in Mode.Players())
            {
                int pid = p.PeerId;
                int b = Game.Inputs.TryGetValue(pid, out var f) ? (int)f.Held : 0;
                _pressed[pid] = b & ~_prevB.Get(pid, 0);
                bool aim = Btn.Hovering(pid);
                if (aim && p is PlayerBody pb0 && pb0.GrabTarget == null)
                    _pressed[pid] = _pressed[pid] & ~8;   // ({use} on a machine button is the button's)
                if (p is PlayerBody pb)
                {
                    int want = aim ? ~2 : -1;   // ({grab} presses buttons too: aiming at one, your body doesn't grab)
                    if (pb.ButtonMask != want && (pb.ButtonMask == -1 || pb.ButtonMask == ~2))
                        pb.ButtonMask = want;
                }
                _held[pid] = b;
                _prevB[pid] = b;
            }
            TickSeats();
            Fair.Tick(dt);
            if (_ticks % 30 == 0)
                RefundLeavers();
            TickZones();
            foreach (var t in Tables.Values())
                t.Tick(dt);
            TickLastCall();
            FlushResults();
            TickBoard(dt);
            _saveT += dt;
            if (_saveT >= SaveEvery)
            {
                _saveT = 0.0;
                FlushAll();
            }
            Sync(dt);
        }

        /// <summary>casino.gd:943-948 _tick_zones: every player carries a "zone" meta.</summary>
        void TickZones()
        {
            foreach (var p in Mode.Players())
            {
                string z = L.Inside(p.Position) ? "casino" : "yard";
                if (!(p.Meta.TryGetValue("zone", out var cur) && cur as string == z))
                    p.Meta["zone"] = z;
            }
        }

        /// <summary>casino.gd:951-956 spawn_prop: a casino prop (tagged with its zone).</summary>
        public IEntity SpawnProp(Vec3 at, GdDict<string, object?> data)
        {
            data["zone"] = "casino";
            var e = Game.Spawn("prop", at, 0f, new SpawnData { Values = data });
            e.Meta["zone"] = "casino";
            return e;
        }

        /// <summary>casino.gd:1133-1138 on_join: every table's state to a joiner.</summary>
        public void OnJoin(int pid)
        {
            SendBoard(pid);   // (casino.gd:1133: joiners get the board and every table's state)
            foreach (var t in Tables.Values())
                t.OnJoin(pid);
        }

        /// <summary>casino.gd:1141-1173 _sync: each player's own state, to them alone when it changes (8 a second).</summary>
        void Sync(double dt)
        {
            _syncT += dt;
            if (_syncT < 0.12)
                return;
            _syncT = 0.0;
            int my = Game.Net.MyId;
            foreach (var p in Mode.Players())
            {
                int pid = p.PeerId;
                if (pid != my && !Area.PeerOk(pid))
                    continue;   // (a client without the casino built)
                if (!_sent.ContainsKey(pid) && pid != my)
                    OnJoin(pid);
                var w = WalletOf(pid);
                var d = new CasinoMeMsg { Chips = w != null ? w.Chips : -1, In = IsInside(p), Ban = (int)Math.Ceiling(Store.Banned.Get(pid, 0.0)) };
                if (Seats.TryGetValue(pid, out var s))
                {
                    d.SeatTid = s.Tid;
                    d.SeatIdx = s.Idx;
                }
                foreach (var kv in Escrow)
                    if (kv.Value.Get(pid, 0) > 0)
                        d.Held[kv.Key] = kv.Value[pid];
                if (_sent.TryGetValue(pid, out var old) && old.Same(d))
                    continue;
                _sent[pid] = d;
                ToPeer(pid, d, Delivery.Reliable);
            }
        }

        /// <summary>casino.gd:1192-1194 forget_peer: their next sync sends everything afresh.</summary>
        public void ForgetPeer(int pid) => _sent.Remove(pid);

        // ------------------------------------------------------------------ client handlers (every peer with the casino)

        /// <summary>(a copy: FishNetFacade decodes every client message into one reused instance per type)</summary>
        public void OnMe(CasinoMeMsg m) => Me = new CasinoMeMsg
        {
            Chips = m.Chips, In = m.In, SeatTid = m.SeatTid, SeatIdx = m.SeatIdx, Ban = m.Ban, Held = new GdDict<string, long>(m.Held),
        };

        /// <summary>Client: the server let go of me (casino.gd _c_let_go). CAS-23 leaves the machine camera here.</summary>
        public void OnLetGo()
        {
            LetGosSeen++;
            LeaveMachine();   // (casino.gd _c_let_go)
        }

        /// <summary>casino.gd:1832-1860 client_leave (client): put back what the casino changed outside itself (the
        /// machine camera, the Tab card, the title, the wallet card, the drunk screen: CAS-23 / 24 / 25 fill it). Called
        /// when this peer's copy goes up the stairs (CasinoArea.LeaveLocal).</summary>
        public void ClientLeave()
        {
            ClientLeaves++;
            CamRelease();   // (the machine camera hands back the orbit camera; my body back on my screen)
            SetEnv(false);   // (the sun and the yard's ambient back)
            VisionTick(false, 0.0);   // (no roll, no FOV breathing up there)
            HudInside = false;
        }
        public int ClientLeaves;
        public int LetGosSeen;

        /// <summary>Client: every result effect and pop-up word played here (WinFx; labs, CAS-25).</summary>
        public readonly List<WinFx.Shown> FxLog = new List<WinFx.Shown>();
    }
}
