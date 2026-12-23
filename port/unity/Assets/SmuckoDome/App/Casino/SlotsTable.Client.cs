using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using S = SmuckoDome.Core.Casino.SlotsRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// slots.gd:886-1241 (P4-CAS-26 / 27, the client state; every peer with the casino): who has each machine (the LED reads
    /// IN USE on someone else's), the spin each machine shows (reel_p: from where the reel stood, landing on the server's stops
    /// with a bounce; the tease crawl), what it paid when reel 3 lands (worked out here from the same Core functions: the
    /// level 0..3, the winning reels, WIN 250 on my LED), the pot and the jackpot's spray. Buttons are lit only when I can press
    /// them; the machine camera frames my machine. The drawing of all of it (reels, bulbs, beacon, paytable, coins, the
    /// spray's chips) is the PC's view card: it reads <see cref="Mc"/>, <see cref="Owner"/>, <see cref="JpShown"/>,
    /// <see cref="SprayShown"/>.
    /// </summary>
    public sealed partial class SlotsTable
    {
        public const double Speed = 15.0, Crawl = 4.0, CrawlT = 0.9;

        /// <summary>One machine's spin as this client shows it (slots.gd mc.anim; null = idle).</summary>
        public sealed class Anim
        {
            public double T;
            public List<int> Stops = new List<int>();
            public List<string> Names = new List<string>();
            public double[] Old = new double[3];
            public bool[] Done = new bool[3];
            public long Bet;
            public bool Over;
        }

        /// <summary>What a landed spin showed (slots.gd _result: level 0..3 = small / WIN! / BIG WIN! / JACKPOT!!!; -1 = lost,
        /// NearMiss = SO CLOSE!).</summary>
        public sealed class Shown
        {
            public int Mult, Lvl = -1, NearMiss = -1;
            public long Amount;
            public List<int> Win = new List<int>();
        }

        public sealed class MachineView
        {
            public double[] Pos = new double[3];
            public Anim? Anim;
            public Shown? Last;
            public long Bet = S.StartBet;
            public int Fumbles;
            public GameObject? Cab;
            /// <summary>The drawn WIN read-out over the reels and the paytable lines (null where nothing draws), and the bet /
            /// jackpot the paytable was last filled for.</summary>
            internal WText? WinT;
            internal readonly List<WText?> PayT = new List<WText?>();
            internal (long Bet, long Jp) PayKey = (-1, -1);
        }

        /// <summary>Client: per machine (the view card draws from it).</summary>
        public readonly List<MachineView> Mc = new List<MachineView>();
        /// <summary>Client: who has each machine (0 = free).</summary>
        public readonly List<int> Owner = new List<int>();
        public long JpShown = S.JackpotSeed;
        public readonly List<(float X, float Z, long Chips)> SprayShown = new List<(float, float, long)>();
        public int SpinsSeen;

        int MeId => Casino.Game.Net.MyId;

        /// <summary>slots.gd:745-754 _cabinet: the placeholder cabinet (simple shapes), per machine (its console desk with it).</summary>
        void BuildLooks()
        {
            for (int i = 0; i < Roots.Count; i++)
            {
                var r = Roots[i];
                var col = Cols[i];
                var dk = Dark(col, 0.25f);
                Mc[i].Cab = Bld.Box(r, new Vec3(0.8f, 0.88f, 1.12f), new Vec3(0, 0.44f, 0), dk, default, false);
                Bld.Box(r, new Vec3(0.9f, 0.62f, 0.08f), new Vec3(-0.05f, 1.32f, -0.56f), col, default, false);
                Bld.Box(r, new Vec3(0.9f, 0.62f, 0.08f), new Vec3(-0.05f, 1.32f, 0.56f), col, default, false);
                Bld.Box(r, new Vec3(0.12f, 0.62f, 1.12f), new Vec3(-0.44f, 1.32f, 0), new Rgba(0.12f, 0.08f, 0.1f), default, false);
                Bld.Box(r, new Vec3(0.9f, 0.7f, 1.2f), new Vec3(-0.05f, 2.0f, 0), col, default, false);
                Bld.Box(r, new Vec3(0.92f, 0.08f, 1.24f), new Vec3(-0.05f, 2.36f, 0), Dark(col, 0.35f), default, false);
                Bld.Box(r, new Vec3(0.4f, 0.78f, 1.1f), new Vec3(0.6f, 0.39f, 0), Dark(col, 0.35f), default, false);   // (under the desk)
                Bld.Box(r, new Vec3(1.12f, 0.05f, (float)DeskDepth), Desk - DeskN() * 0.025f, Dark(col, 0.5f), new Vec3(0, 0, -(float)Tilt), false);
                // slots.gd:676 + 786-793 _led: the WIN read-out on the frame over the reels
                Mc[i].WinT = Bld.LabelText(r, "", new Vec3(0.44f, 1.67f, 0), 40, new Rgba(0.5f, 1, 0.5f), false, 0.0025, 0, null, 90.0, false);
                Paytable(r, Mc[i]);
                FillPaytable(Mc[i]);
            }
        }

        /// <summary>slots.gd:795-823 PAY_ROWS: the symbol and the name of each paytable line.</summary>
        static (int, string) Row(int sym) => (sym, "3 " + S.Symbols[sym].Many);
        static readonly (int Sym, string Name)[] PayRows =
        {
            Row(5), Row(4), Row(3), Row(0), Row(2), Row(1), (0, "ANY 2 " + S.Symbols[0].Many), (0, "ANY " + S.Symbols[0].Name),
        };
        /// <summary>slots.gd:40 TILE: each symbol's tile colour.</summary>
        static readonly Rgba[] Tile =
        {
            new Rgba(1.0f, 0.55f, 0.5f), new Rgba(1.0f, 0.72f, 0.88f), new Rgba(1.0f, 0.8f, 0.5f), new Rgba(0.62f, 0.88f, 0.55f), new Rgba(0.78f, 0.66f, 1.0f),
            new Rgba(1.0f, 0.88f, 0.4f),
        };

        /// <summary>slots.gd:800-823 _paytable: the paytable on the top glass (the head, then a name and its pay a line).</summary>
        static void Paytable(Transform root, MachineView mc)
        {
            const float x = 0.42f;
            mc.PayT.Add(Bld.LabelText(root, "PAYS", new Vec3(x, 2.25f, 0), 30, new Rgba(1, 0.95f, 0.7f), false, 0.0022, 0, null, 90.0, false));
            for (int k = 0; k < PayRows.Length; k++)
            {
                float y = 2.17f - k * 0.058f;
                Bld.LabelText(root, PayRows[k].Name, new Vec3(x, y, 0.46f), 26, Tile[PayRows[k].Sym].Lightened(0.15), false, 0.0022, 0, null, 90.0, false)?.Align(-1);
                var pay = Bld.LabelText(root, "", new Vec3(x, y, -0.46f), 26, k > 0 ? new Rgba(1, 1, 0.85f) : new Rgba(1, 0.85f, 0.25f), false, 0.0022, 0, null, 90.0, false);
                pay?.Align(1);
                mc.PayT.Add(pay);
            }
        }

        /// <summary>slots.gd:826-832 _fill_paytable: the pays in chips at the machine's bet (the jackpot's share of the pot).</summary>
        void FillPaytable(MachineView mc)
        {
            if (mc.PayT.Count == 0 || mc.PayKey == (mc.Bet, JpShown))
                return;
            mc.PayKey = (mc.Bet, JpShown);
            if (mc.PayT[0] is WText head)
                head.Text = "PAYS  (bet " + mc.Bet + ")";
            for (int k = 0; k < PayRows.Length && k + 1 < mc.PayT.Count; k++)
            {
                int x = k < 6 ? S.Three[PayRows[k].Sym] : S.Dogs[8 - k];
                if (mc.PayT[k + 1] is WText pl)
                    pl.Text = x < 0 ? ChipsRules.Fmt(JpShown * mc.Bet / S.MaxBet) : ChipsRules.Fmt(mc.Bet * x);
            }
        }

        static Rgba Dark(Rgba c, float k) => new Rgba(c.R * (1 - k), c.G * (1 - k), c.B * (1 - k), c.A);

        /// <summary>slots.gd:886-890 _rem: how far a reel turns in s seconds (the tease crawls on reel 3).</summary>
        public static double Rem(int r, double s, bool tease)
        {
            if (r == 2 && tease)
                return s <= CrawlT ? Crawl * s : Crawl * CrawlT + Speed * (s - CrawlT);
            return Speed * s;
        }

        static double PosMod(double a, double n) => a - Math.Floor(a / n) * n;

        /// <summary>slots.gd:893-907 reel_p: where reel r is t seconds into the spin (continuous from where it stood, landing on
        /// its stop with a bounce).</summary>
        public static double ReelP(Anim a, int r, double t)
        {
            double T = S.StopAt(r, a.Names);
            double fin = a.Stops[r];
            if (t >= T)
            {
                double u = t - T;
                return fin + (u > 0.6 ? 0.0 : 0.22 * Math.Exp(-9.0 * u) * Math.Sin(u * 20.0));
            }
            double old = a.Old[r];
            bool tz = S.Teases(a.Names);
            double whole = Rem(r, T, tz);
            double d = PosMod(fin - old - whole, S.N);
            double p = old + whole + d - Rem(r, T - t, tz);
            if (t < 0.3)
                p -= d * Math.Pow(1.0 - t / 0.3, 2.0);
            return p;
        }

        // ------------------------------------------------------------------ the server's word

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_spin":
                    OnSpin((int)I(a[0]), I(a[1]), I(a[2]));
                    break;
                case "_c_owner":
                {
                    int i = (int)I(a[0]);
                    int pid = (int)I(a[1]);
                    if (i < Owner.Count)
                    {
                        Owner[i] = pid;
                        var kp = Kps[i];
                        kp.Status = pid != 0 && pid != MeId ? "IN USE" : "";
                        kp.StatusCol = new Rgba(1, 0.6f, 0.3f);
                        kp.Redraw(Casino.Me.Chips);
                    }
                    break;
                }
                case "_c_jp":
                    JpShown = I(a[0]);
                    if (_jpT != null)
                        _jpT.Text = "JACKPOT " + SmuckoDome.Core.Economy.ChipsRules.Fmt(JpShown);
                    break;
                case "_c_spray":
                    SprayShown.Clear();
                    if (a[0] is System.Collections.IList l)
                        foreach (var o in l)
                            if (o is System.Collections.IList c && c.Count >= 3)
                                SprayShown.Add(((float)F(c[0]), (float)F(c[1]), I(c[2])));
                    break;
                case "_c_fumble":
                {
                    int i = (int)I(a[0]);
                    if (i < Mc.Count)
                    {
                        Mc[i].Fumbles++;
                        if (!Casino.Game.Roster.Dedicated)
                            WinFx.Word(Casino, L.SlotPos(i) + new Vec3(0.65f, 2.0f, 0), "MISSED!", new Rgba(0.8f, 0.8f, 0.8f), 0.6);
                    }
                    break;
                }
            }
        }

        /// <summary>slots.gd:910-931 _c_spin.</summary>
        void OnSpin(int i, long code, long bet)
        {
            if (i >= Mc.Count)
                return;
            var mc = Mc[i];
            var stops = S.Unpack(code);
            var an = new Anim { Stops = stops, Names = S.NamesOf(stops), Bet = bet };
            for (int r = 0; r < 3; r++)
                an.Old[r] = PosMod(mc.Pos[r], S.N);
            mc.Anim = an;
            mc.Bet = bet;
            mc.Last = null;
            SpinsSeen++;
            if (mc.WinT != null)   // (slots.gd:921-923)
                mc.WinT.Text = "";
            FillPaytable(mc);
            if (Casino.Game.Roster.Dedicated)
                return;
            var at = L.SlotPos(i);
            AudioSystem.At("slot_lever", at + new Vec3(0.4f, 1.3f, -0.6f), 0.9, 1.0);
            AudioSystem.At("slot_spin", at + new Vec3(0.4f, 1.3f, 0), 0.8, 1.0);
        }

        /// <summary>slots.gd:982-1040 _process / _animate (the state; the drawing is the view card's).</summary>
        public override void ClientTick(double dt)
        {
            for (int i = 0; i < Mc.Count; i++)
            {
                var mc = Mc[i];
                var a = mc.Anim;
                if (a == null)
                {
                    long want = Kps[i].Shown;   // (the paytable follows the bet I'm typing, between spins)
                    if (want >= S.MinBet && want != mc.Bet && (Owner[i] == 0 || Owner[i] == MeId))
                        mc.Bet = want;
                    FillPaytable(mc);   // (slots.gd:974 / 993: the bet or the jackpot changed)
                    continue;
                }
                a.T += dt;
                for (int r = 0; r < 3; r++)
                {
                    mc.Pos[r] = ReelP(a, r, a.T);
                    if (a.T >= S.StopAt(r, a.Names))
                        a.Done[r] = true;
                }
                if (!a.Over && a.Done[2])
                {
                    a.Over = true;
                    Result(i, mc, a);
                }
                if (a.T > S.StopAt(2, a.Names) + 0.7)
                    mc.Anim = null;
            }
        }

        /// <summary>slots.gd:1042-1087 _result: what the landed reels show (the effects are the view's).</summary>
        void Result(int i, MachineView mc, Anim a)
        {
            var s = a.Names;
            int m = S.Pays(s);
            var sh = new Shown { Mult = m };
            mc.Last = sh;
            if (m == 0)
            {
                sh.NearMiss = S.NearMiss(a.Stops);
                return;
            }
            for (int r = 0; r < 3; r++)
                if (m < 0 || (s[0] == s[1] && s[1] == s[2]) || s[r] == S.Syms[S.HotDog])
                    sh.Win.Add(r);
            sh.Amount = m > 0 ? a.Bet * m : JpShown * a.Bet / S.MaxBet;
            sh.Lvl = m < 0 ? 3 : (m >= 15 ? 2 : (m >= 5 ? 1 : 0));
            if (mc.WinT != null)   // (slots.gd:1060)
                mc.WinT.Text = "WIN " + ChipsRules.Fmt(sh.Amount);
            if (Owner[i] == MeId)
            {
                Kps[i].FlashNow("WIN " + ChipsRules.Fmt(sh.Amount), new Rgba(0.5f, 1.0f, 0.45f), 2.5);
                Kps[i].Redraw(Casino.Me.Chips);
            }
        }

        /// <summary>slots.gd:1212-1220 focus_xf: in front of my machine, looking down at the reels and the console.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int i = Split(lp.Value.Bid).I;
            if (i < 0 || i >= CasinoRoom.SlotN)
                return null;
            var o = L.SlotPos(i);
            var pos = o + new Vec3(1.75f, 1.78f, 0.0f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(o + new Vec3(0.5f, 1.12f, 0.0f) - pos), Look = true, Key = i.ToString() };
        }

        /// <summary>slots.gd:1223-1234 button_lit: not someone else's machine; SPIN / the lever not while the reels turn.</summary>
        public override bool ButtonLit(string bid)
        {
            int i = Split(bid).I;
            if (i < 0 || i >= Owner.Count)
                return false;
            int own = Owner[i];
            if (own != 0 && own != MeId)
                return false;
            if (bid.EndsWith(".spin", StringComparison.Ordinal) || bid.EndsWith(".lever", StringComparison.Ordinal))
                return i >= Mc.Count || Mc[i].Anim == null;
            return true;
        }
    }
}
