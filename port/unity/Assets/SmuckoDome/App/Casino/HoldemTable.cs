using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Pk = SmuckoDome.Core.Casino.PokerTable;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/poker.gd (P4-CAS-37, the server half over Core <see cref="Pk"/>): THE BACK TABLE, drop-in
    /// no-limit Hold'em for six places, player against player (no rake). Each place has a console on the rail: a keypad
    /// (the buy-in, raise amounts) with MIN / HALF / POT / MAX, an LED, and FOLD / CHECK / CALL / RAISE / ALL IN / BUY IN /
    /// CASH OUT, lit only when legal for you. Your first press at a console takes the place; walking away (out of reach)
    /// folds a live hand and cashes your stack out (an all-in rides on). Money: the stack is the bank's escrow for this
    /// table (Core <see cref="Pk.Escrow"/> IS <c>Casino.Bank.Escrow["poker"]</c>), so a crash or a drop gives it back; free
    /// chips stay free (FreeHeld follows the stacks). What the Core logs (settles, credits, hole cards, LED flashes) is
    /// done here after every call (<see cref="Drain"/>). Fair: your place, keypad and hole cards are yours alone; the
    /// public state never carries an unshown hole card. Named HoldemTable (the Core class is PokerTable).
    /// The client state (LEDs, lit buttons, camera) is HoldemTable.Client.cs; the felt's cards and chips are the PC card.
    /// </summary>
    public sealed partial class HoldemTable : CasinoTable
    {
        public override string Id => Pk.Id;
        public readonly Pk T = new Pk();
        public readonly CasinoKeypad[] Kps = new CasinoKeypad[Pk.Seats];
        /// <summary>poker.gd:84 rig (labs): the next hand's hole cards per place and the 5 board cards.</summary>
        public GdDict<int, List<int>>? RigHoles;
        public List<int>? RigBoard;
        /// <summary>poker.gd:84 audit (labs): every message this table sent: (target, -1 = everyone; the message).</summary>
        public List<(int To, INetMessage M, int Bytes)>? Audit;
        /// <summary>Labs: the bytes of every state / hole message sent.</summary>
        public long SentBytes;
        public bool HoldShow;
        bool _dirty = true;
        double _refresh;
        long _rigHand = -1;

        public override bool QuietPush => true;   // (cashing out your stack is not a push)

        public HoldemTable()
        {
            Steps = Array.Empty<long>();
            BetMin = Pk.BuyMin;
            BetMax = Pk.BuyMax;
            Limit = Pk.BuyMax;
        }

        // ------------------------------------------------------------------ geometry (casino coordinates unless said; poker.gd:41-128)

        public static readonly Vec3 PkAt = new Vec3(-12.0f, 0, 3.2f);
        public const float A = 0.85f, B = 1.45f, Top = 0.92f, Tilt = 32.0f;
        static readonly float[] Angs = { 30f, 90f, 150f, 210f, 270f, 330f };

        static double Th(int i) => Angs[i] * Math.PI / 180.0;

        /// <summary>poker.gd:135-137 out_of: out of the oval at place i.</summary>
        public static Vec3 OutOf(int i)
        {
            double t = Th(i);
            return Vec3.Normalize(new Vec3((float)(Math.Cos(t) / A), 0, (float)(Math.Sin(t) / B)));
        }

        /// <summary>poker.gd:141-143 rim: d metres out from the felt edge at place i (table-relative).</summary>
        public static Vec3 Rim(int i, float d)
        {
            double t = Th(i);
            return new Vec3((float)(A * Math.Cos(t)), 0, (float)(B * Math.Sin(t))) + OutOf(i) * d;
        }

        /// <summary>poker.gd:147-148 seat_pos: where you stand to play place i (world, on the floor).</summary>
        public static Vec3 SeatPos(int i) => L.At(PkAt + Rim(i, 0.95f));

        public struct Frame { public Vec3 C, N, D, Right, Out; }

        /// <summary>poker.gd:159-163 con_frame: place i's console, a slanted desk on the rail (world).</summary>
        public static Frame ConFrame(int i)
        {
            var o = OutOf(i);
            double t = Tilt * Math.PI / 180.0;
            return new Frame
            {
                C = L.At(PkAt + Rim(i, 0.3f)) + new Vec3(0, 1.0f, 0),
                N = o * (float)Math.Sin(t) + Vec3.UnitY * (float)Math.Cos(t),
                D = o * (float)Math.Cos(t) - Vec3.UnitY * (float)Math.Sin(t),
                Right = new Vec3(o.Z, 0, -o.X),
                Out = o,
            };
        }

        public static Vec3 OnCon(Frame f, float u, float z) => f.C + f.D * u - f.Right * z;

        // ------------------------------------------------------------------ building (every peer; poker.gd:204-292)

        static readonly (string Id, string Glyph, Rgba Col, float U, float Z, float W)[] Acts =
        {
            ("buyin", "BUY IN", new Rgba(0.3f, 0.85f, 0.35f), -0.14f, -0.285f, 0.1f),
            ("fold", "FOLD", new Rgba(0.92f, 0.22f, 0.2f), -0.015f, -0.04f, 0.095f),
            ("check", "CHECK", new Rgba(0.3f, 0.6f, 1.0f), -0.015f, -0.16f, 0.095f),
            ("call", "CALL", new Rgba(0.35f, 0.85f, 0.3f), -0.015f, -0.28f, 0.095f),
            ("raise", "RAISE", new Rgba(1.0f, 0.6f, 0.12f), 0.08f, -0.04f, 0.095f),
            ("allin", "ALL IN", new Rgba(0.62f, 0.42f, 1.0f), 0.08f, -0.16f, 0.095f),
            ("cashout", "CASH\nOUT", new Rgba(0.75f, 0.75f, 0.7f), 0.08f, -0.28f, 0.095f),
        };
        static readonly string[][] Presets = { new[] { "xmin", "MIN", "MIN RAISE" }, new[] { "xhalf", "HALF", "HALF POT" }, new[] { "xpot", "POT", "POT RAISE" }, new[] { "xmax", "MAX", "MAX" } };
        static readonly Rgba PresetCol = new Rgba(1.0f, 0.82f, 0.25f);
        static readonly Rgba Felt = new Rgba(0.09f, 0.38f, 0.22f), Wood = new Rgba(0.4f, 0.22f, 0.12f), Desk = new Rgba(0.16f, 0.1f, 0.07f), Post = new Rgba(0.3f, 0.18f, 0.1f);

        public override void Build()
        {
            var c = L.At(PkAt);
            Bld.Collider(Root, new Vec3(A * 1.6f, 0.9f, B * 1.6f), L.At(PkAt + new Vec3(0, 0.45f, 0)));
            Bld.Collider(Root, new Vec3(A * 1.95f, 0.9f, B * 1.1f), L.At(PkAt + new Vec3(0, 0.45f, 0)));
            // (the placeholder oval, poker.gd:296-318 _look: the felt and the wood under it; the rail torus, the betting line,
            // the rings, the pot and the dealer button are the client view's)
            var felt = Bld.Cyl(Root, 1.0, 0.06, c + new Vec3(0, Top - 0.03f, 0), Felt, default, false);
            felt.transform.localScale = new Vector3(A * 2f, 0.03f, B * 2f);   // (Unity's cylinder: 1 m across, 2 m tall)
            var wood = Bld.Cyl(Root, 1.0, 0.08, c + new Vec3(0, Top - 0.07f, 0), Wood, default, false);
            wood.transform.localScale = new Vector3((A + 0.2f) * 2f, 0.04f, (B + 0.2f) * 2f);
            var bse = Bld.Cyl(Root, 1.0, Top - 0.12, c + new Vec3(0, (Top - 0.12f) * 0.5f, 0), new Rgba(0.25f, 0.15f, 0.09f), default, false);
            bse.transform.localScale = new Vector3(A * 0.55f * 2f, (Top - 0.12f) * 0.5f, B * 0.6f * 2f);
            for (int i = 0; i < Pk.Seats; i++)
                Console(i);
            if (Bld.Draws)
            {
                // poker.gd:290-296: the winning hand's name over the pot, and who won what under it (DrawPlaque fills them)
                _plaqueT = Bld.LabelText(Root, "", c + new Vec3(0, Top + 0.85f, 0), 64, new Rgba(1, 0.85f, 0.25f), true, 0.0042, 14, new Rgba(0.25f, 0.05f, 0.05f));
                _plaque2T = Bld.LabelText(Root, "", c + new Vec3(0, Top + 0.62f, 0), 34, new Rgba(1, 1, 0.92f), true, 0.0036, 10);
                BuildChips();
                BuildView();   // (HoldemTable.View.cs: the rail, the betting line, the turn rings, the lamp)
            }
        }

        /// <summary>poker.gd:217-249 _console.</summary>
        void Console(int i)
        {
            var f = ConFrame(i);
            var n = f.N;
            var d = f.D;
            double yaw = Math.Atan2(-f.Out.Z, f.Out.X) * 180.0 / Math.PI;
            Bld.Collider(Root, new Vec3(0.34f, 0.85f, 0.34f), f.C + f.Out * 0.05f - new Vec3(0, 0.6f, 0), yaw);
            var kp = new CasinoKeypad(Btn, this, "s" + i + ".", Pk.BuyMin, Pk.BuyMax, Pk.BuyStart);
            Kps[i] = kp;
            T.Kps[i] = kp.K;   // (the Core reads the keypads: SetActor starts the raise at the smallest raise)
            kp.BuildKeys(Root, OnCon(f, -0.1f, 0.36f), f.Right, d, n, 0.06f, 0.068f);
            for (int k = 0; k < Presets.Length; k++)
                Btn.Add(this, "s" + i + "." + Presets[k][0], Root, WorldButtonPose.Face(OnCon(f, -0.1f + k * 0.068f, 0.12f), n, -d), new ButtonOptions
                {
                    Glyph = Presets[k][1], Label = Presets[k][2], Color = PresetCol, Size = new Vec3(0.075f, 0.022f, 0.055f), GlyphH = 0.021,
                });
            kp.BuildLed(Root, OnCon(f, -0.14f, -0.085f) + n * 0.001f, -d, n, 0.25f, 0.12f);
            foreach (var a in Acts)
                Btn.Add(this, "s" + i + "." + a.Id, Root, WorldButtonPose.Face(OnCon(f, a.U, a.Z), n, -d), new ButtonOptions
                {
                    Glyph = a.Glyph, Label = a.Glyph.Replace("\n", " ") + " BUTTON", Color = a.Col, Size = new Vec3(a.W, 0.04f, 0.07f),
                    GlyphH = a.Glyph.Length > 5 ? 0.022 : 0.028,
                });
            if (!Casino.Game.Roster.Dedicated)
            {
                new KitBuilder(Root).Desk(f.C, n, d, 0.83f, 0.42f, thick: 0.04f).Done();
                Bld.Box(Root, new Vec3(0.12f, 0.9f, 0.12f), f.C - new Vec3(0, 0.55f, 0), Post, new Vec3(0, (float)yaw, 0), false);
            }
        }

        public override void ServerStart()
        {
            T.Rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));   // (poker.gd:390: a random seed)
            Bind();
        }

        // ------------------------------------------------------------------ the bank's side of the Core table

        /// <summary>The Core's escrow and free_held ARE the bank's entries for this table.</summary>
        void Bind()
        {
            var b = Casino.Bank;
            if (b.Escrow.TryGetValue(Id, out var e))
                T.Escrow = e;
            else
                b.Escrow[Id] = T.Escrow;
            if (b.FreeHeld.TryGetValue(Id, out var fh))
                T.FreeHeld = fh;
            else
                b.FreeHeld[Id] = T.FreeHeld;
        }

        /// <summary>Before a Core call: who has a wallet (casino.wallet is not {}) and their night rows.</summary>
        void Prep()
        {
            Bind();
            T.Wallets.Clear();
            T.Nights.Clear();
            void Add(long pid)
            {
                if (pid == 0 || T.Wallets.Contains(pid))
                    return;
                if (Casino.WalletOf((int)pid) != null)
                {
                    T.Wallets.Add(pid);
                    var r = Casino.Bank.NightRowOf(pid);
                    if (r != null)
                        T.Nights[pid] = r;
                }
            }
            foreach (var o in T.Occ)
                if (o != null)
                    Add(o.Pid);
            foreach (var h in T.Hs)
                Add(h.Pid);
        }

        /// <summary>After a Core call: the rig (labs), then what it logged: hole cards to their owners, the bank's settles and
        /// credits, LED flashes.</summary>
        void Drain()
        {
            if (T.HandNo != _rigHand && (T.Stage == "bet" || T.Stage == "deal" || T.Stage == "runout") && (RigHoles != null || RigBoard != null))
                RigDeck();
            _rigHand = T.HandNo;
            foreach (var h in T.Holes)
                Send((int)h.Pid, new PkHoleMsg { H = h.Hand, I = h.Place, C = new List<int>(h.Cards) });
            T.Holes.Clear();
            var settles = new List<(string Tid, long Pid, long Stake, long Pay, bool SaveNow)>(T.Settles);
            T.Settles.Clear();
            foreach (var s in settles)
                Casino.Settle(s.Tid, (int)s.Pid, s.Stake, s.Pay, s.SaveNow);
            var credits = new List<(long Pid, long N, long Free)>(T.Credits);
            T.Credits.Clear();
            foreach (var c in credits)
                Casino.Credit((int)c.Pid, c.N, c.Free);
            foreach (var f in T.Flashes)
            {
                var kp = Kps[f.Place];
                if (f.Text.StartsWith("CASHED OUT", StringComparison.Ordinal))
                    kp.Flash((int)f.Pid, f.Text, new Rgba(0.5f, 1, 0.45f), 2.5);
                else if (f.Text == "BUSTED")
                    kp.Flash((int)f.Pid, f.Text, new Rgba(1, 0.4f, 0.35f), 3.0);
                else
                    kp.Flash((int)f.Pid, f.Text);
            }
            T.Flashes.Clear();
            if (T.Actor >= 0 && T.ActT == Pk.Turn && T.Hs[T.Actor].Pid != 0)
                Btn.Mirror((int)T.Hs[T.Actor].Pid, Kps[T.Actor]);   // (poker.gd:818 _set_actor: the raise starts at the smallest raise, on their LED too)
            _dirty = true;
        }

        void Core(Action f)
        {
            Prep();
            f();
            Drain();
        }

        /// <summary>poker.gd:737-751 _rig_deck (labs, screenshots): the rigged hole cards replace the dealt ones and the deck
        /// is stacked so the deal comes out as the rigged board. Used once. (Run just after the deal: the hole messages the
        /// Core logged for this hand carry the rigged cards.)</summary>
        void RigDeck()
        {
            var used = new List<int>(RigBoard ?? new List<int>());
            if (RigHoles != null)
                foreach (var kv in RigHoles)
                {
                    used.AddRange(kv.Value);
                    if (T.Hs[kv.Key].Live)
                        T.Hs[kv.Key].Cards = new List<int>(kv.Value);
                }
            foreach (int j in T.Order)
                used.AddRange(T.Hs[j].Cards);
            var deck = new List<int>();
            for (int c = 0; c < 52; c++)
                if (!used.Contains(c))
                    deck.Add(c);
            var bd = RigBoard;
            if (bd != null && bd.Count == 5)
            {
                int Pf() { int x = deck[0]; deck.RemoveAt(0); return x; }
                int a = Pf(), b = Pf(), c = Pf();
                deck.AddRange(new[] { bd[4], a, bd[3], b, bd[2], bd[1], bd[0], c });
            }
            T.Deck = deck;
            for (int k = 0; k < T.Holes.Count; k++)
            {
                var h = T.Holes[k];
                if (h.Hand == T.HandNo)
                    T.Holes[k] = (h.Pid, h.Hand, h.Place, new List<int>(T.Hs[h.Place].Cards));
            }
            RigHoles = null;
            RigBoard = null;
        }

        // ------------------------------------------------------------------ server: money (poker.gd:354-390)

        public override bool BettingOpen() => true;

        /// <summary>poker.gd:363-365 in_range: at the console you've taken.</summary>
        public override bool InRange(IPlayer p)
        {
            int i = T.ClaimOf(p.PeerId);
            return i >= 0 && Vec3.Distance(p.Position, ConFrame(i).C) <= CasinoButtons.Reach + 0.5;
        }

        public override bool Legal(string kind) => kind == "buyin";

        /// <summary>poker.gd:373-389 on_bet: a buy-in passed try_bet: the chips are this table's escrow; the place is yours.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            int i = T.ClaimOf(pid);
            if (i < 0 || T.Occ[i] != null)
            {
                Casino.Refund(Id, pid);   // (can't happen: BUY IN checks first)
                return;
            }
            var w = Casino.WalletOf(pid);
            long free = w != null ? ChipsRules.TakeFree(w, amount, Casino.HeldTotal(pid) - amount) : 0;
            T.Occ[i] = new PkSeat { Pid = pid, Name = Casino.Mode.PNameOf(pid), Stack = amount, Buy = amount, Out = false, To = 0, New = T.InHand(), Free = free };
            T.St.Buyins += 1;
            T.Esc(i);
            if (T.Stage == "wait")
                Core(T.MaybeStart);
            _dirty = true;
        }

        public override long OwnerOf(string place) => T.OwnerOf(place);
        public override bool ButtonEnabled(int pid, string bid) => T.ButtonEnabled(pid, bid);

        /// <summary>poker.gd:537-588 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, k) = Pk.Split(bid);
            if (i < 0 || i >= Pk.Seats)
                return;
            var kp = Kps[i];
            Claim(i, pid);
            var o = T.Occ[i];
            if (o != null)
                o.To = 0;   // (you're here: the time outs in a row start again)
            if (o != null && o.Out)
            {
                o.Out = false;   // (back from sitting out: dealt in next hand)
                _dirty = true;
                if (T.Stage == "wait")
                    Core(T.MaybeStart);
            }
            if (kp.Handles(bid))
            {
                if (o == null)
                {
                    kp.K.Mn = Pk.BuyMin;
                    kp.K.Mx = Pk.BuyMax;
                    kp.K.OnKey(pid, bid, Chips(pid));
                }
                else
                {
                    var op = T.OptionsFor(i);
                    kp.K.Mn = op.Min;
                    kp.K.Mx = Math.Max(1, op.Max);
                    kp.K.OnKey(pid, bid, op.Max);
                }
                return;
            }
            switch (k)
            {
                case "xmin":
                case "xhalf":
                case "xpot":
                case "xmax":
                    Preset(i, pid, k);
                    break;
                case "buyin":
                {
                    long v = kp.K.Value(pid);
                    if (v < Pk.BuyMin || v > Pk.BuyMax)
                    {
                        kp.Flash(pid, GdFormat.F("BUY IN %d-%s", Pk.BuyMin, ChipsRules.Fmt(Pk.BuyMax)));
                        return;
                    }
                    string err = Casino.TryBet(pid, Id, "buyin", v);
                    if (err == "balance")
                    {
                        kp.Flash(pid, "NOT ENOUGH CHIPS");
                        Casino.PityCheck(pid);
                    }
                    else if (err != "")
                        kp.Flash(pid, "NOT NOW");
                    kp.K.Used(pid);
                    break;
                }
                case "cashout":
                    Core(() => T.Leave(i));
                    break;
                case "fold":
                case "check":
                case "call":
                case "allin":
                    Core(() => T.Act(i, k));
                    Casino.Game.Sfx("cs_chips", L.At(PkAt + new Vec3(0, 1, 0)), 0.7, 1.0);
                    break;
                case "raise":
                {
                    var op = T.OptionsFor(i);
                    long v = kp.K.Value(pid);
                    if (v < op.Min && v < op.Max)
                    {
                        kp.Flash(pid, "MIN RAISE " + ChipsRules.Fmt(op.Min));
                        return;
                    }
                    Core(() => T.Act(i, "raise", v));
                    kp.K.Used(pid);
                    break;
                }
            }
        }

        /// <summary>poker.gd:592-608 _preset: MIN / HALF / POT / MAX: a raise-to (in a hand) or a buy-in (at a free place).</summary>
        void Preset(int i, int pid, string k)
        {
            var kp = Kps[i];
            long v;
            if (T.Occ[i] == null)
                v = k == "xmin" ? Pk.BuyMin : (k == "xhalf" || k == "xpot" ? Pk.BuyMax / 2 : Math.Clamp(Chips(pid), Pk.BuyMin, Pk.BuyMax));
            else
            {
                var op = T.OptionsFor(i);
                long pot = T.PotTotal() + op.Call;   // (the pot once you've called)
                v = k switch
                {
                    "xmin" => op.Min,
                    "xhalf" => T.CurBet + pot / 2,
                    "xpot" => T.CurBet + pot,
                    _ => op.Max,
                };
                v = Math.Clamp(v, op.Min, Math.Max(op.Min, op.Max));
            }
            kp.K.Pend[pid] = v;
            kp.K.Typing.Remove(pid);
            Btn.Mirror(pid, kp);
        }

        /// <summary>poker.gd:612-620 _claim: place i is this player's console now (one at a time).</summary>
        void Claim(int i, long pid)
        {
            if (T.Claims.Get(i, 0) == pid)
                return;
            int old = T.ClaimOf(pid);
            if (old >= 0)
                Unclaim(old);
            T.Claims[i] = pid;
            _dirty = true;
        }

        /// <summary>poker.gd:624-628 _unclaim: walked away (or gone): the console is free; a seat there cashes out.</summary>
        void Unclaim(int i)
        {
            T.Claims.Remove(i);
            if (T.Occ[i] != null)
                Core(() => T.Leave(i));
            _dirty = true;
        }

        IPlayer? PlayerAt(int i) => Casino.PlayerOf((int)T.Claims.Get(i, 0));

        // ------------------------------------------------------------------ tick (server; poker.gd:1021-1056)

        public override void Tick(double dt)
        {
            foreach (var i in T.Claims.Keys())
            {
                var p = PlayerAt(i);
                if (p == null || !Casino.IsInside(p) || Vec3.Distance(p.Position, ConFrame(i).C) > CasinoButtons.Reach + 0.5)
                    Unclaim(i);
            }
            string st0 = T.Stage;
            long hand0 = T.HandNo;
            int actor0 = T.Actor;
            int board0 = T.Board.Count;
            if (HoldShow && T.Stage == "show")
                T.StageT = Math.Max(T.StageT, 1.0);   // (screenshots: the showdown stays up)
            Prep();
            T.Tick(dt);
            if (T.Stage != st0 || T.HandNo != hand0 || T.Actor != actor0 || T.Board.Count != board0 || T.Holes.Count > 0 || T.Settles.Count > 0 || T.Credits.Count > 0 || T.Flashes.Count > 0)
                Drain();
            _refresh -= dt;
            if (_dirty || _refresh <= 0.0)
            {
                _dirty = false;
                _refresh = 10.0;   // (a slow refresh; joiners get OnJoin)
                SendState();
            }
        }

        /// <summary>poker.gd:1059-1068 teardown (the casino refunded the escrow first): the pot of an unfinished hand goes
        /// back to whoever put it in.</summary>
        public override void Teardown()
        {
            foreach (var h in T.Hs)
            {
                if (h.Tot > 0 && h.Pid != 0)
                    Casino.Credit((int)h.Pid, h.Tot, h.Ftot);   // (credit: even if they've gone)
                h.Tot = 0;
                h.Ftot = 0;
            }
            for (int i = 0; i < Pk.Seats; i++)
                T.Occ[i] = null;
        }

        // ------------------------------------------------------------------ what goes out (poker.gd:1165-1190)

        void Send<TM>(int to, TM m) where TM : INetMessage
        {
            int n = MsgBytes(m);
            SentBytes += n;
            Audit?.Add((to, m, n));
            if (to == -1)
                Casino.ToLoaded(m, Delivery.Reliable);
            else
                Casino.ToPeer(to, m, Delivery.Reliable);
        }

        static int MsgBytes(INetMessage m)
        {
            var w = new NetWriter();
            m.Write(w);
            return w.ToSegment().Count + 12;
        }

        public PkStateWire StateMsg() => new PkStateWire { A = Pk.Pack(T.State()) };

        void SendState() => Send(-1, StateMsg());

        /// <summary>poker.gd:1169-1173 on_join: the state, and a seated player's own hole cards.</summary>
        public override void OnJoin(int pid)
        {
            Send(pid, StateMsg());
            int i = T.SeatOfPid(pid);
            if (i >= 0 && T.Hs[i].Live && T.Hs[i].Pid == pid)
                Send(pid, new PkHoleMsg { H = T.HandNo, I = i, C = new List<int>(T.Hs[i].Cards) });
        }
    }
}
