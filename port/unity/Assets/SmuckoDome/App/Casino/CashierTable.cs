using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using CR = SmuckoDome.Core.Casino.CashierRules;
using Bld = SmuckoDome.Game.World.Build;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/cashier.gd (P4-CAS-34, over Core <see cref="CashierRules"/> and <see cref="WalletRules"/>.BuyChips /
    /// CashOutChips): the CASHIER, a booth window on the north wall. Buy casino chips with Smuckbucks or cash chips back out
    /// (a round trip loses half; only chips above the free daily 1,000 and above any free chips won at poker can go). Walk up
    /// to the counter: BUY $10 / $25 / $50 / $100 and CASH OUT $5 / $10 / $25 / $50 pick an amount (my pick on the counter's
    /// LED), CONFIRM does it. Several people can use the counter at once (each pick is per player). All of it is checked on
    /// the server (real wallet, amount, range, the 0.3 s gap, balance, floor, the day's cap); both balances change in one
    /// step and the wallet is saved, re-signed and sent. Bots and lab-only accounts can't. Results flash on the LED and
    /// "+250 chips" rises out of the window (a local word). The booth's looks are the PC's.
    /// </summary>
    public sealed class CashierTable : CasinoTable
    {
        public const string Tid = "cashier";
        public override string Id => Tid;
        public const float PanelW = 1.8f, PanelD = 0.36f;
        public const double TiltDeg = 30.0;
        static readonly float[] ColX = { -0.58f, -0.38f, -0.18f, 0.02f };
        public static readonly List<CashierOption> Opts = CR.Options();

        /// <summary>Server: pid -&gt; the amount they picked (an index into Opts).</summary>
        public readonly GdDict<int, int> Sel = new GdDict<int, int>();
        public int Bought, CoinsIn, ChipsOut, Cashed, CashedCoins, CashedChips;
        public readonly GdDict<string, int> Refused = new GdDict<string, int>();
        /// <summary>Server: pid -&gt; the clock of their last exchange (labs clear it, as cs._last.clear()).</summary>
        public readonly GdDict<int, double> Last = new GdDict<int, double>();
        readonly HashSet<string> _logged = new HashSet<string>();
        readonly GdDict<int, string> _mineSent = new GdDict<int, string>();
        double _clock, _mineT;
        /// <summary>The counter's LED (a keypad used for its display only).</summary>
        public CasinoKeypad Kp = null!;

        public CashierTable()
        {
            Steps = new long[] { 0 };
        }

        public override string PlayName() => Help.Tables.TryGetValue(Id, out var h) ? h.Name : base.PlayName();

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static Vec3 Spot() => L.At(CasinoRoom.Cashier + new Vec3(0, 0, 1.15f));

        /// <summary>cashier.gd:58-60 at_window: standing at the counter (casino_layout zone "cashier", Godot area 180).</summary>
        public static bool AtWindow(Vec3 pos)
        {
            var d = pos - Spot();
            return Math.Abs(d.X) < 0.9f && d.Z > -0.2f && d.Z < 0.8f && d.Y < 2.0f;
        }

        public static Vec3 PanelC() => L.At(CasinoRoom.Cashier + new Vec3(0, 1.04f, 0.74f));
        static float Rad(double deg) => (float)(deg * Math.PI / 180.0);
        public static Vec3 DeskN() => new Vec3(0, MathF.Cos(Rad(TiltDeg)), MathF.Sin(Rad(TiltDeg)));
        public static Vec3 DeskD() => new Vec3(0, -MathF.Sin(Rad(TiltDeg)), MathF.Cos(Rad(TiltDeg)));
        /// <summary>cashier.gd:84-85 on_desk: u toward the player, x across (+X is your right facing the counter).</summary>
        public static Vec3 OnDesk(float u, float x) => PanelC() + DeskD() * u + new Vec3(x, 0, 0);

        /// <summary>cashier.gd:97-98 _today: the server day (the top-up's 06:00 day).</summary>
        static string Today() => ChipsRules.DayId(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0);

        /// <summary>cashier.gd:101-104 left_today (CashierRules.LeftToday over the Wallet object).</summary>
        public static long LeftToday(Wallet w, string day) => Math.Max(0, CR.DailyCap - (w.ChipsBoughtDay == day ? w.ChipsBought : 0));

        /// <summary>cashier.gd:107-110 cashout_left_today.</summary>
        public static long CashoutLeftToday(Wallet w, string day) => Math.Max(0, CR.CashoutDailyCap - (w.ChipsCashedDay == day ? w.ChipsCashed : 0));

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>cashier.gd:117-141 build + :148-182 _panel: the booth's colliders, the buttons (BUY on the far row, CASH OUT on
        /// the near row), the LED and a big CONFIRM; a placeholder booth.</summary>
        public override void Build()
        {
            var c = L.At(CasinoRoom.Cashier);
            Bld.Collider(Root, new Vec3(1.9f, 2.6f, 1.0f), c + new Vec3(0, 1.3f, 0));
            Bld.Collider(Root, new Vec3(1.9f, 0.9f, 0.42f), c + new Vec3(0, 0.45f, 0.72f));   // (under the button panel)
            var n = DeskN();
            var d = DeskD();
            for (int k = 0; k < CR.Amounts.Length; k++)
            {
                long a = CR.Amounts[k];
                Btn.Add(this, "buy" + a, Root, WorldButtonPose.Face(OnDesk(-0.075f, ColX[k]), n, -d), new ButtonOptions
                {
                    Glyph = "$" + a, Label = GdFormat.F("BUY %s CHIPS ($%d)", ChipsRules.Fmt(CR.ChipsFor("buy", a)), a), Color = new Rgba(0.4f, 0.88f, 0.4f),
                    Size = new Vec3(0.175f, 0.045f, 0.12f), GlyphH = 0.05,
                });
            }
            for (int k = 0; k < CR.CashoutAmounts.Length; k++)
            {
                long a = CR.CashoutAmounts[k];
                Btn.Add(this, "out" + a, Root, WorldButtonPose.Face(OnDesk(0.075f, ColX[k]), n, -d), new ButtonOptions
                {
                    Glyph = "$" + a, Label = GdFormat.F("CASH OUT %s CHIPS ($%d)", ChipsRules.Fmt(CR.ChipsFor("out", a)), a), Color = new Rgba(0.35f, 0.65f, 1.0f),
                    Size = new Vec3(0.175f, 0.045f, 0.12f), GlyphH = 0.05,
                });
            }
            Btn.Add(this, "confirm", Root, WorldButtonPose.Face(OnDesk(0.0f, 0.68f), n, -d), new ButtonOptions
            {
                Glyph = "OK", Label = "CONFIRM BUTTON", Color = new Rgba(1.0f, 0.75f, 0.15f), Size = new Vec3(0.26f, 0.06f, 0.26f), GlyphH = 0.09,
            });
            Kp = new CasinoKeypad(Btn, this, "led.", 0, 0, 0);
            Kp.BuildLed(Root, OnDesk(0.0f, 0.32f) + n * 0.001f, -d, n, 0.38f, 0.26f);
            Kp.LimText = "";
            DrawLed();
            if (!Bld.Draws)
                return;
            float tilt = (float)TiltDeg;   // (the panel's +Y turned toward the room, +Z)
            Bld.Box(Root, new Vec3(PanelW, 0.05f, PanelD), PanelC() - n * 0.025f, CasinoRoom.Panel, new Vec3(tilt, 0, 0), false);
            Bld.Box(Root, new Vec3(PanelW - 0.04f, 0.88f, 0.36f), PanelC() + new Vec3(0, -0.6f, -0.02f), CasinoRoom.Panel, default, false);
            Bld.Box(Root, new Vec3(1.9f, 1.05f, 1.0f), c + new Vec3(0, 0.525f, 0), CasinoRoom.Panel, default, false);
            Bld.Box(Root, new Vec3(2.0f, 0.06f, 1.1f), c + new Vec3(0, 1.08f, 0.03f), CasinoRoom.Counter, default, false);
            foreach (float sx in new[] { -1f, 1f })
                Bld.Box(Root, new Vec3(0.2f, 1.6f, 1.0f), c + new Vec3(sx * 0.85f, 1.9f, 0), CasinoRoom.Panel, default, false);
            Bld.Box(Root, new Vec3(1.9f, 0.5f, 1.0f), c + new Vec3(0, 2.45f, 0), new Rgba(0.12f, 0.08f, 0.1f), default, false);
            Bld.Box(Root, new Vec3(1.5f, 1.1f, 0.04f), c + new Vec3(0, 1.65f, -0.45f), new Rgba(0.95f, 0.8f, 0.45f), default, false);   // (the lit window: the PC's glow)
            var cn = CasinoRoom.Neon(Root, "CASHIER", c + new Vec3(0, 2.45f, 0.52f), 64, new Rgba(0.4f, 1.0f, 0.55f));   // (cashier.gd:136-137)
            if (SmuckoDome.Game.World.WorldText.Of(cn) is SmuckoDome.Game.World.WorldText cw)
                cw.PixelSize = 0.006;
            // cashier.gd:138-140: the rates over the window
            Bld.LabelText(Root, GdFormat.F("BUY  1 SMUCKBUCK = %d CHIPS  (%d a day)\nCASH OUT  %d CHIPS = 1  (above %s, %d a day)", CR.Rate, CR.DailyCap,
                CR.CashoutRate, ChipsRules.Fmt(CR.CashoutFloor), CR.CashoutDailyCap), c + new Vec3(0, 2.92f, 0.05f), 20, new Rgba(1, 0.95f, 0.7f), false, 0.0045, 6);
            // cashier.gd:175-185: BUY / CASH OUT printed on the panel beside their rows
            foreach (var (txt, u, col) in new[] { ("BUY", -0.075f, new Rgba(0.6f, 1, 0.6f)), ("CASH\nOUT", 0.075f, new Rgba(0.6f, 0.85f, 1)) })
            {
                var l = Bld.LabelText(Root, txt, OnDesk(u, -0.78f) + n * 0.003f, 40, col, false, 0.03 / 40.0, 6, new Rgba(0.08f, 0.05f, 0.03f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = SmuckoDome.Game.World.WorldText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
            }
        }

        // ------------------------------------------------------------------ server

        /// <summary>cashier.gd:187-193 tick: walked away = the pick is forgotten; my_state (cash_left, cash_out_left, gift) to
        /// each player inside when it changes.</summary>
        public override void Tick(double dt)
        {
            _clock += dt;
            foreach (var pid in Sel.Keys())
            {
                var p = Casino.PlayerOf(pid);
                if (p == null || Vec3.Distance(p.Position, PanelC()) > CasinoButtons.Reach + 0.6)
                {
                    Sel.Remove(pid);
                    ToPeerMsg(pid, "_c_sel", -1L);
                }
            }
            _mineT -= dt;
            if (_mineT <= 0.0)
            {
                _mineT = 0.25;
                SendMine();
            }
        }

        public override void OnButton(int pid, string bid)
        {
            if (bid == "confirm")
            {
                if (!Sel.TryGetValue(pid, out int k))
                {
                    Kp.Flash(pid, "PICK AN AMOUNT", new Rgba(1, 0.85f, 0.3f));
                    return;
                }
                var o = Opts[k];
                if (Exchange(pid, o.Kind, o.Coins) == "")
                {
                    Sel.Remove(pid);
                    ToPeerMsg(pid, "_c_sel", -1L);
                }
                return;
            }
            for (int k = 0; k < Opts.Count; k++)
                if (CR.BidOf(Opts[k]) == bid)
                {
                    Sel[pid] = k;
                    ToPeerMsg(pid, "_c_sel", (long)k);
                }
        }

        public override bool ButtonEnabled(int pid, string bid) => bid != "confirm" || Sel.ContainsKey(pid);

        public string TryBuy(int pid, long coins) => Exchange(pid, "buy", coins);
        public string TryCashOut(int pid, long coins) => Exchange(pid, "out", coins);

        /// <summary>The wallet of a real player (not a bot, not a lab-only account): Session.Wallets, the same object the bank
        /// uses (net.gd _wallets[pid].w).</summary>
        public (string Key, Wallet W)? RealWallet(int pid)
        {
            var ro = (Roster)Casino.Session.Roster;
            if (ro.Players.TryGetValue(pid, out var re) && re.Bot)
                return null;
            return Casino.Session.Wallets.Wallets.TryGetValue(pid, out var e) ? e : ((string, Wallet)?)null;
        }

        /// <summary>casino.gd _touch(pid, true): the chips' bookkeeping, the wallet saved, re-signed and sent. (Casino.Touch is
        /// private: AddChips(pid, 0, true) does exactly Bank.Touch(pid, true); see the hook in the report.)</summary>
        public static void TouchWallet(Casino c, int pid) => c.AddChips(pid, 0, true);

        /// <summary>cashier.gd:233-280 exchange: the one way in. kind "buy" = Smuckbucks -&gt; chips, "out" = chips -&gt; Smuckbucks;
        /// coins = the Smuckbucks side. "" = done; else why not (wallet, amount, range, rate, coins, chips, cap).</summary>
        public string Exchange(int pid, string kind, long coins)
        {
            string err = Check(pid, kind, coins);
            string day = Today();
            if (err == "")
            {
                var w = RealWallet(pid)!.Value.W;
                if (kind == "buy")
                    err = WalletRules.BuyChips(w, coins, day, CR.Rate, CR.DailyCap);
                else   // (poker anti-dumping: free chips won at the poker table raise the floor)
                    err = WalletRules.CashOutChips(w, coins, day, CR.CashoutRate, CR.CashoutDailyCap, CR.CashoutFloor + ChipsRules.GiftOf(w, Casino.HeldTotal(pid)));
                if (err == "")
                {
                    Last[pid] = _clock;
                    long n = CR.ChipsFor(kind, coins);
                    TouchWallet(Casino, pid);
                    if (kind == "buy")
                    {
                        Bought++;
                        CoinsIn += (int)coins;
                        ChipsOut += (int)n;
                        Debug.Log(GdFormat.F("cashier: %s bought %d chips for %d Smuckbucks (%d/%d today)", Casino.Mode.PNameOf(pid), n, coins, w.ChipsBought, CR.DailyCap));
                        Bcast("_c_pop", "+" + ChipsRules.Fmt(n) + " chips", 0L);
                        Kp.Flash(pid, "+" + ChipsRules.Fmt(n) + " CHIPS", new Rgba(0.5f, 1.0f, 0.45f), 3.0);
                    }
                    else
                    {
                        Cashed++;
                        CashedCoins += (int)coins;
                        CashedChips += (int)n;
                        Debug.Log(GdFormat.F("cashier: %s cashed %d chips out for %d Smuckbucks (%d/%d today)", Casino.Mode.PNameOf(pid), n, coins, w.ChipsCashed, CR.CashoutDailyCap));
                        Bcast("_c_pop", "+" + coins + " Smuckbucks", 1L);
                        Kp.Flash(pid, "+$" + coins, new Rgba(0.5f, 1.0f, 0.45f), 3.0);
                    }
                    Casino.Game.Sfx("cash", Spot() + new Vec3(0, 1.3f, -0.4f), 1.0, 1.1);
                    Casino.Game.Sfx("clink", Spot() + new Vec3(0, 1.1f, -0.2f), 0.8, 1.0);
                    _mineT = 0.0;
                    return "";
                }
            }
            Refuse(pid, err, kind, coins);
            // (refusals you can hit from the counter flash on its LED; junk from a client stays silent)
            var rw = RealWallet(pid);
            if (err == "coins")
                Kp.Flash(pid, "NOT ENOUGH $");
            else if (err == "chips" && rw != null)
            {
                long g = ChipsRules.GiftOf(rw.Value.W, Casino.HeldTotal(pid));
                Kp.Flash(pid, g <= 0 ? "ONLY ABOVE " + ChipsRules.Fmt(CR.CashoutFloor) : "FREE CHIPS: " + ChipsRules.Fmt(g));
            }
            else if (err == "cap" && rw != null)
            {
                long left = kind == "buy" ? LeftToday(rw.Value.W, day) : CashoutLeftToday(rw.Value.W, day);
                Kp.Flash(pid, "DAILY LIMIT: $" + left + " LEFT");
            }
            else if (err == "wallet")
                Kp.Flash(pid, "REAL WALLETS ONLY");
            return err;
        }

        /// <summary>cashier.gd:283-297 _check.</summary>
        string Check(int pid, string kind, long coins)
        {
            if (RealWallet(pid) == null)
                return "wallet";
            if (!((kind == "buy" && Array.IndexOf(CR.Amounts, coins) >= 0) || (kind == "out" && Array.IndexOf(CR.CashoutAmounts, coins) >= 0)))
                return "amount";
            var p = Casino.PlayerOf(pid);
            if (p == null)
                return "wallet";
            if (Vec3.Distance(p.Position, PanelC()) > CasinoButtons.Reach + 0.3)
                return "range";
            if (Last.TryGetValue(pid, out var lt) && _clock - lt < CR.BuyGap)
                return "rate";
            return "";
        }

        void Refuse(int pid, string err, string kind, long coins)
        {
            Refused[err] = Refused.Get(err, 0) + 1;
            if (_logged.Add(pid + "/" + err))
                Debug.Log(GdFormat.F("cashier: refused an exchange from %s (%s: %s %d Smuckbucks)", Casino.Mode.PNameOf(pid), err, kind, coins));
        }

        /// <summary>cashier.gd:316-322 my_state: what I can still buy / cash out today, my free chips (the buttons' lit state).</summary>
        public GdDict<string, object?>? MyState(int pid)
        {
            var e = RealWallet(pid);
            if (e == null)
                return null;
            var w = e.Value.W;
            string day = Today();
            return new GdDict<string, object?>
            {
                ["cash_left"] = LeftToday(w, day), ["cash_out_left"] = CashoutLeftToday(w, day), ["gift"] = ChipsRules.GiftOf(w, Casino.HeldTotal(pid)),
            };
        }

        void SendMine()
        {
            foreach (var p in Casino.InsidePlayers())
            {
                var d = MyState(p.PeerId);
                if (d == null)
                    continue;
                string key = GdJson.Stringify(d);
                if (_mineSent.Get(p.PeerId, "") == key)
                    continue;
                _mineSent[p.PeerId] = key;
                ToPeerMsg(p.PeerId, "_c_mine", d);
            }
        }

        public override void OnJoin(int pid) => _mineSent.Remove(pid);

        public override void Teardown()
        {
            Sel.Clear();
            _mineSent.Clear();
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: my pick (mirrored from the server; -1 = none) and my limits today.</summary>
        public int MySel = -1;
        public GdDict<string, object?> MyCash = new GdDict<string, object?>();
        public int PopsSeen;

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_sel":
                    MySel = (int)I(a[0]);
                    DrawLed();
                    break;
                case "_c_mine":
                    if (a[0] is GdDict<string, object?> d)
                        MyCash = d;
                    break;
                case "_c_pop":
                    PopsSeen++;
                    if (!Casino.Game.Roster.Dedicated)
                    {
                        var col = I(a[1]) == 0 ? new Rgba(1.0f, 0.85f, 0.3f) : new Rgba(0.5f, 1.0f, 0.55f);
                        WinFx.Word(Casino, Spot() + new Vec3(0, 1.7f, -0.2f), a[0] as string ?? "", col, 1.0);
                        SmuckoDome.Game.Audio.AudioSystem.At("jingle", Spot() + new Vec3(0, 1.2f, 0), 0.6, 1.3);
                    }
                    break;
            }
        }

        /// <summary>cashier.gd:337-350 _draw_led: my pick ("BUY $25 / +250 CHIPS"), or PICK AN AMOUNT.</summary>
        void DrawLed()
        {
            if (Kp == null)
                return;
            if (MySel < 0 || MySel >= Opts.Count)
            {
                Kp.Status = "PICK AN AMOUNT";
                Kp.StatusCol = new Rgba(0.75f, 0.75f, 0.6f);
            }
            else
            {
                var o = Opts[MySel];
                long n = CR.ChipsFor(o.Kind, o.Coins);
                Kp.Status = o.Kind == "buy" ? "BUY $" + o.Coins + "\n+" + ChipsRules.Fmt(n) + " CHIPS" : "CASH OUT $" + o.Coins + "\n-" + ChipsRules.Fmt(n) + " CHIPS";
                Kp.StatusCol = o.Kind == "buy" ? new Rgba(0.5f, 1.0f, 0.5f) : new Rgba(0.55f, 0.8f, 1.0f);
            }
            Kp.Redraw(0);
        }

        /// <summary>cashier.gd:354-366 button_lit: lit = I could do it now (enough Smuckbucks / chips above the floor, inside
        /// today's limits).</summary>
        public override bool ButtonLit(string bid)
        {
            if (bid == "confirm")
                return MySel >= 0;
            long have = Casino.Session.Wallets.Mine?.Coins ?? 0;
            long chips = Math.Max(0, Casino.Me.Chips);
            foreach (var o in Opts)
                if (CR.BidOf(o) == bid)
                {
                    if (o.Kind == "buy")
                        return o.Coins <= have && o.Coins <= I(MyCash.Get("cash_left", (object?)CR.DailyCap));
                    return CR.ChipsFor("out", o.Coins) <= CR.Cashable(chips - I(MyCash.Get("gift", (object?)0L)))
                        && o.Coins <= I(MyCash.Get("cash_out_left", (object?)CR.CashoutDailyCap));
                }
            return true;
        }

        /// <summary>cashier.gd:385-390 focus_xf: at my eyes in front of the counter after my first press here.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (!Btn.Engaged(Id))
                return null;
            var c = L.At(CasinoRoom.Cashier);
            var pos = c + new Vec3(0.15f, 1.95f, 2.05f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(c + new Vec3(0, 1.2f, 0.6f) - pos), Key = "counter" };
        }
    }
}
