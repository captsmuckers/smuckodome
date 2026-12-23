using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using B = SmuckoDome.Core.Casino.BalloonRules;
using BState = SmuckoDome.Core.Casino.BalloonTable;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/balloon.gd (P4-CAS-45, over Core <see cref="BalloonRules"/>): BALLOON POP, the Rec Room's big one
    /// against the south wall: a helium tank with a giant balloon on its nozzle, a scoreboard over it, and 4 stations in an
    /// arc in front (each a console: the bet keypad 10-250 + LED, PLAY, CASH OUT). One shared round for everyone at the
    /// stations: BETS (someone presses PLAY: a 6 s window, everyone else can PLAY in too), UP (the multiplier climbs from
    /// x1.00 as e^(0.12 t); CASH OUT before it pops: paid bet x the multiplier then, and your name pops up over the balloon),
    /// POP (everyone still in loses their bet). The pop point (P(pop &gt; x) = 0.95 / x) is picked at lift-off and never sent
    /// before the pop. Fair: a station is its player's while their chips ride (OwnerOf), you can't press someone else's
    /// station, and nobody's cash-out touches anyone else's bet. Walking away while it rises cashes you out then; before
    /// lift-off the bet comes back. The scoreboard, the multiplier on the balloon and the station signs are drawn here (world
    /// text); the tank, balloon and confetti are the PC's view: it reads
    /// <see cref="CPh"/>, <see cref="ShownMult"/>, <see cref="BoardText"/>, <see cref="StationText"/>, <see cref="Popped"/>.
    /// </summary>
    public sealed class BalloonTable : CasinoTable, IHoverLabel
    {
        public const string Tid = "balloon";
        public override string Id => Tid;
        public static readonly double[] Angles = { -48.0, -16.0, 16.0, 48.0 };
        public const float R0 = 1.9f;
        // balloon.gd:110-113 a station's console: steeper and higher than the machines' (you see the balloon over it)
        public static readonly Vec3 Sd = new Vec3(0.62f, 1.12f, 0.0f);
        public const double STilt = 58.0;
        public const float SdDepth = 0.48f;
        public static readonly Vec3 CamFrom = new Vec3(3.0f, 1.45f, 0);
        static readonly Rgba[] StCols = { new Rgba(1.0f, 0.3f, 0.5f), new Rgba(0.3f, 0.6f, 1.0f), new Rgba(1.0f, 0.8f, 0.2f), new Rgba(0.4f, 0.9f, 0.45f) };

        /// <summary>Server: the round's rule state (phase, pop point, bets, stations) and the phase clock.</summary>
        public readonly BState S = new BState();
        public double Timer;
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<Transform> Roots = new List<Transform>();
        GodotRng _rng = new GodotRng(1);
        bool _dirty = true;
        /// <summary>balloon.gd:38 st (labs).</summary>
        public long Rounds, BetSum, Paid, Cashouts, PoppedN;

        public BalloonTable()
        {
            Steps = Array.Empty<long>();
            BetMin = B.MinBet;
            BetMax = B.MaxBet;
            Limit = B.MaxBet;
        }

        // ------------------------------------------------------------------ positions (world, Godot space)

        public static Vec3 Centre() => L.At(CasinoRoom.Balloon);
        static Quat StRot(int i) => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI * 0.5 - Angles[i] * Math.PI / 180.0));

        static Vec3 StOrigin(int i)
        {
            double a = Angles[i] * Math.PI / 180.0;
            return L.At(CasinoRoom.Balloon + new Vec3((float)Math.Sin(a), 0, -(float)Math.Cos(a)) * R0);
        }

        /// <summary>balloon.gd:91-94 station_xf: station-space point v in world space (+X toward the player).</summary>
        public static Vec3 StAt(int i, Vec3 v) => StOrigin(i) + Vec3.Transform(v, StRot(i));
        public static Vec3 StDir(int i, Vec3 v) => Vec3.Transform(v, StRot(i));
        /// <summary>balloon.gd:98 stand_pos: where you stand to play station i (labs, bots).</summary>
        public static Vec3 StandPos(int i) => StAt(i, new Vec3(1.5f, 1.0f, 0.0f));
        public static Vec3 DeskAt(int i) => StAt(i, Sd);
        public static Vec3 SdN() => new Vec3((float)Math.Sin(STilt * Math.PI / 180.0), (float)Math.Cos(STilt * Math.PI / 180.0), 0);
        public static Vec3 SdD() => new Vec3((float)Math.Cos(STilt * Math.PI / 180.0), -(float)Math.Sin(STilt * Math.PI / 180.0), 0);
        public static Vec3 OnSd(double u, double z) => Sd + SdD() * (float)u + new Vec3(0, 0, (float)z);

        /// <summary>balloon.gd:128-133 zone_at (casino_layout; Godot area 520): in front of a station.</summary>
        public static bool AtStation(Vec3 pos)
        {
            for (int i = 0; i < B.Stations; i++)
            {
                var d = Vec3.Transform(pos - StOrigin(i), Quat.Inverse(StRot(i)));
                if (d.X > 0.9f && d.X < 2.2f && Math.Abs(d.Z) < 0.5f && d.Y < 2.0f)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>balloon.gd:143-169 build: per station its root, keypad, LED, presets, PLAY, CASH OUT; the tank's collider.</summary>
        public override void Build()
        {
            var n = SdN();
            var dd = SdD();
            var across = new Vec3(0, 0, -1);
            for (int i = 0; i < B.Stations; i++)
            {
                var root = new GameObject("Station" + i).transform;
                root.SetParent(Root, false);
                root.localPosition = StOrigin(i).ToUnity();
                root.localRotation = StRot(i).ToUnity();
                Roots.Add(root);
                Bld.Collider(Root, new Vec3(0.4f, 1.0f, 1.0f), StAt(i, new Vec3(0.62f, 0.5f, 0)), 90.0 - Angles[i]);
                var kp = new CasinoKeypad(Btn, this, "s" + i + ".", B.MinBet, B.MaxBet, B.StartBet);
                Kps.Add(kp);
                kp.BuildKeys(root, StAt(i, OnSd(-0.138, 0.44) + n * 0.002f), StDir(i, across), StDir(i, dd), StDir(i, n), 0.08f, 0.092f);
                kp.BuildLed(root, StAt(i, OnSd(-0.07, 0.12) + n * 0.001f), StDir(i, -dd), StDir(i, n), 0.17f, 0.2f);
                kp.BuildPresets(root, StAt(i, OnSd(-0.138, -0.04)), StDir(i, across), StDir(i, dd), StDir(i, n), 0.08f, 0.092f);
                Btn.Add(this, "s" + i + ".play", root, WorldButtonPose.Face(StAt(i, OnSd(-0.09, -0.3)), StDir(i, n), StDir(i, -dd)), new ButtonOptions
                {
                    Glyph = "PLAY", Label = "PLAY (BET IN)", Color = new Rgba(0.35f, 0.9f, 0.3f), Size = new Vec3(0.3f, 0.05f, 0.16f), GlyphH = 0.07,
                });
                Btn.Add(this, "s" + i + ".cash", root, WorldButtonPose.Face(StAt(i, OnSd(0.12, -0.3)), StDir(i, n), StDir(i, -dd)), new ButtonOptions
                {
                    Glyph = "CASH OUT", Label = "CASH OUT", Color = new Rgba(1.0f, 0.75f, 0.15f), Size = new Vec3(0.3f, 0.05f, 0.16f), GlyphH = 0.05,
                });
                if (Bld.Draws)
                {
                    Bld.Box(root, new Vec3(SdDepth, 0.3f, 1.0f), Sd - n * 0.15f, WingMachine.Dark(StCols[i], 0.55f), new Vec3(0, 0, -(float)STilt), false);
                    Bld.Box(root, new Vec3(0.34f, 0.95f, 1.0f), new Vec3(0.6f, 0.475f, 0), WingMachine.Dark(StCols[i], 0.35f), default, false);
                    // balloon.gd:575-585: the station's little status sign on the pedestal's front (for the people behind you)
                    _stT[i] = Bld.LabelText(root, "", new Vec3(0.78f, 0.55f, 0), 48, new Rgba(1, 0.95f, 0.7f), false, 0.0015, 10,
                        new Rgba(0.05f, 0.03f, 0.05f), 90.0, false);
                }
            }
            Bld.Collider(Root, new Vec3(1.0f, 1.3f, 1.0f), Centre() + new Vec3(0, 0.65f, 0));
            if (Bld.Draws)
            {
                Bld.Cyl(Root, 0.45, 1.0, Centre() + new Vec3(0, 0.5f, 0), new Rgba(0.95f, 0.95f, 0.95f), default, false);
                BalloonGo = Bld.Box(Root, new Vec3(1, 1, 1), Centre() + new Vec3(0, 1.32f + 0.5f, 0), new Rgba(1.0f, 0.2f, 0.45f), default, false);
                // balloon.gd:509-518: the multiplier on the balloon's front (placed and sized each frame in ClientTick)
                _multT = Bld.LabelText(Root, "", Centre() + new Vec3(0, 1.32f, 0), 96, new Rgba(1, 1, 1), false, 0.004, 16,
                    new Rgba(0.45f, 0.02f, 0.15f), 180.0, false);
                // balloon.gd:524-534: the scoreboard on the wall over the balloon (its dark board, then the text)
                float wz = L.WingHi.Y - 0.06f;
                Bld.Box(Root, new Vec3(4.2f, 1.2f, 0.1f), L.At(new Vec3(CasinoRoom.Balloon.X, 5.1f, wz)), new Rgba(0.06f, 0.04f, 0.08f), default, false);
                _boardT = Bld.LabelText(Root, BoardText, L.At(new Vec3(CasinoRoom.Balloon.X, 5.1f, wz - 0.07f)), 120, BoardCol, false, 0.0068, 0, null,
                    180.0, false);
                CasinoSigns.Plate(Root, "balloon", "BALLOON POP", 'p', L.At(new Vec3(CasinoRoom.Balloon.X, 6.3f, wz - 0.02f)), 0.9f, 180f);   // (balloon.gd:535)
            }
        }

        public override void ServerStart() => _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));

        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ server

        public override bool BettingOpen() => B.BettingOpen(S);

        int StationOf(int pid) => Array.IndexOf(S.SeatOf, pid);

        public override bool InRange(IPlayer p)
        {
            int i = StationOf(p.PeerId);
            return i >= 0 && Vec3.Distance(p.Position, DeskAt(i)) <= CasinoButtons.Reach + 0.3;
        }

        public override bool Legal(string kind) => kind == "play";

        /// <summary>balloon.gd:186-193 on_bet.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            int i = StationOf(pid);
            S.Bets[pid] = new BalloonBet { Bet = (int)amount, St = i, Out = 0.0 };
            BetSum += amount;
            if (S.Phase == "idle")
            {
                S.Phase = "bets";
                Timer = B.BetT;
            }
            _dirty = true;
            if (i >= 0)
                Casino.Game.Sfx("clink", DeskAt(i), 0.7, 1.1);
        }

        public override long OwnerOf(string place) => B.OwnerOf(S, place);

        public override bool ButtonEnabled(int pid, string bid) => B.ButtonEnabled(S, pid, bid);

        /// <summary>balloon.gd:232-257 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, key) = B.Split(bid);
            if (i < 0 || i >= B.Stations)
                return;
            if (S.SeatOf[i] != pid)
            {
                int old = StationOf(pid);
                if (old >= 0 && !S.Bets.Has(pid))
                    S.SeatOf[old] = 0;
                S.SeatOf[i] = pid;
                _dirty = true;
            }
            var kp = Kps[i];
            if (kp.Handles(bid))
            {
                kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            if (key == "play")
            {
                if (!kp.K.Ok(pid, Chips(pid)))
                {
                    long v = kp.K.Value(pid);
                    kp.Flash(pid, v > Chips(pid) && v >= B.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", B.MinBet, B.MaxBet));
                    if (v > Chips(pid))
                        Casino.PityCheck(pid);
                    return;
                }
                string err = Casino.TryBet(pid, Id, "play", kp.K.Value(pid));
                kp.K.Used(pid);
                if (err == "balance")
                    kp.Flash(pid, "NOT ENOUGH CHIPS");
            }
            else if (key == "cash")
                CashOut(pid);
        }

        /// <summary>balloon.gd:261-278 cash_out: now, at the multiplier then. Returns the payout (0 = too late or not in).</summary>
        public long CashOut(int pid)
        {
            string nm = Casino.Mode.PNameOf(pid);
            int pay = B.CashOut(S, pid, nm, out bool settled, out string? callout);
            if (!settled)
                return 0;
            var b = S.Bets[pid];
            Casino.Settle(Id, pid, b.Bet, pay, true);
            Paid += pay;
            Cashouts++;
            if (b.St >= 0 && b.St < Kps.Count)
                Kps[b.St].Flash(pid, "WIN " + WingMachineRules.Fmt(pay), new Rgba(0.5f, 1.0f, 0.45f), 3.0);
            if (callout != null)
                Casino.Callout(callout);
            Bcast("_c_out", nm, b.Out, (long)pay, (long)b.St);
            _dirty = true;
            return pay;
        }

        /// <summary>balloon.gd:281-325 tick.</summary>
        public override void Tick(double dt)
        {
            // stations: walked away = free (and cashed out if still in a rising round)
            for (int i = 0; i < B.Stations; i++)
            {
                int pid = S.SeatOf[i];
                if (pid == 0)
                    continue;
                var p = Casino.PlayerOf(pid);
                if (p == null)
                {
                    // gone (a disconnect): like walking off; the bet back before the start
                    if (S.Bets.Has(pid) && S.Bets[pid].Out <= 0.0)
                    {
                        if (S.Phase == "up")
                            CashOut(pid);
                        else if (S.Phase == "bets")
                            Casino.Settle(Id, pid, S.Bets[pid].Bet, S.Bets[pid].Bet, true);
                    }
                    S.SeatOf[i] = 0;
                    S.Bets.Remove(pid);
                    _dirty = true;
                }
                else if (!Casino.IsInside(p) || Vec3.Distance(p.Position, DeskAt(i)) > CasinoButtons.Reach + 0.6)
                {
                    if (S.Bets.Has(pid))
                    {
                        if (S.Phase == "up")
                            CashOut(pid);
                        else if (S.Phase == "bets" && S.Bets[pid].Out <= 0.0)
                        {
                            Casino.Settle(Id, pid, S.Bets[pid].Bet, S.Bets[pid].Bet, true);   // (left before it started: the bet back)
                            S.Bets.Remove(pid);
                        }
                    }
                    if (!S.Bets.Has(pid) || S.Bets[pid].Out > 0.0 || S.Phase != "up")
                    {
                        S.SeatOf[i] = 0;
                        _dirty = true;
                    }
                }
            }
            switch (S.Phase)
            {
                case "bets":
                    Timer -= dt;
                    if (S.Bets.Count == 0)
                    {
                        S.Phase = "idle";
                        _dirty = true;
                    }
                    else if (Timer <= 0.0)
                        StartUp();
                    break;
                case "up":
                    S.TUp += dt;
                    if (B.MultAt(S.TUp) >= S.PopAt)
                        PopNow();
                    break;
                case "pop":
                    Timer -= dt;
                    if (Timer <= 0.0)
                    {
                        S.Phase = "idle";
                        S.Bets.Clear();
                        _dirty = true;
                    }
                    break;
            }
            if (_dirty)
            {
                _dirty = false;
                Bcast("_c_state", State());
            }
        }

        void StartUp()
        {
            B.Start(S, _rng);
            Rounds++;
            Bcast("_c_up");
            _dirty = true;
        }

        void PopNow()
        {
            S.Phase = "pop";
            Timer = B.PopT;
            PoppedN++;
            foreach (var kv in S.Bets)
            {
                var b = kv.Value;
                if (b.Out <= 0.0 && Casino.PlayerOf(kv.Key) != null)
                {
                    Casino.Settle(Id, kv.Key, b.Bet, 0, true);
                    if (Casino.ChipsOf(kv.Key) < B.MinBet)
                        Casino.PityCheck(kv.Key);
                }
            }
            Bcast("_c_pop", S.PopAt);
            _dirty = true;
        }

        /// <summary>Gone: Tick hands the bet back before the start and cashes a rising balloon out at the multiplier then.</summary>
        public override bool OnGone(int pid) => false;

        public override void Teardown()
        {
            S.Bets.Clear();   // (the casino refunds the escrow)
            S.Phase = "idle";
        }

        /// <summary>balloon.gd:376-381 _state (never the pop point).</summary>
        public GdDict<string, object?> State()
        {
            var who = new List<object?>();
            foreach (var kv in S.Bets)
                who.Add(new List<object?> { Casino.Mode.PNameOf(kv.Key), (long)kv.Value.St, (long)kv.Value.Bet, kv.Value.Out, (long)kv.Key });
            var seats = new List<object?>();
            foreach (int s in S.SeatOf)
                seats.Add((long)s);
            return new GdDict<string, object?> { ["ph"] = S.Phase, ["left"] = Timer, ["t"] = S.TUp, ["who"] = who, ["seats"] = seats };
        }

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_state", State());

        public static BalloonLab LabRtp(int n, long seed = 71) => B.LabRtp(n, seed);

        // ------------------------------------------------------------------ client

        /// <summary>Client: the round as the server says (phase, seconds left to bet, who is in: name, station, bet, out, pid;
        /// who holds each station).</summary>
        public string CPh = "idle";
        public double CLeft;
        public readonly List<(string Name, int St, long Bet, double Out, int Pid)> CWho = new List<(string, int, long, double, int)>();
        public readonly int[] CSeats = new int[B.Stations];
        /// <summary>Seconds since the inflate began (client clock), the multiplier the balloon shows, its radius (the PC sizes
        /// the balloon with it), the pop (true from the bang until the next round), the scoreboard text and colour.</summary>
        public double T;
        public double ShownMult = 1.0;
        public bool Popped;
        public double PoppedAt;
        public string BoardText = "×1.00";
        public Rgba BoardCol = new Rgba(1, 0.95f, 0.6f);
        public readonly string[] StationText = new string[B.Stations];
        public readonly Rgba[] StationCol = new Rgba[B.Stations];
        public int Outs, Pops;
        public GameObject? BalloonGo;
        /// <summary>The drawn scoreboard, multiplier and station signs (null where nothing draws); DrawTexts copies the fields in.</summary>
        WText? _boardT, _multT;
        readonly WText?[] _stT = new WText?[B.Stations];
        double _squeak;
        int MeId => Casino.Game.Net.MyId;
        bool Dedicated => Casino.Game.Roster.Dedicated;

        public static double Radius(double m) => 0.45 + 0.32 * Math.Log(Math.Max(1.0, m));

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_state":
                    if (a[0] is GdDict<string, object?> s)
                    {
                        string was = CPh;
                        CPh = s.Get("ph", "idle") as string ?? "idle";
                        CLeft = F(s.Get("left", 0.0));
                        CWho.Clear();
                        if (s.Get("who", null) is System.Collections.IList w)
                            foreach (var o in w)
                                if (o is System.Collections.IList e && e.Count >= 5)
                                    CWho.Add((e[0] as string ?? "", (int)I(e[1]), I(e[2]), F(e[3]), (int)I(e[4])));
                        if (s.Get("seats", null) is System.Collections.IList se)
                            for (int i = 0; i < B.Stations && i < se.Count; i++)
                                CSeats[i] = (int)I(se[i]);
                        if (CPh == "up" && was != "up")
                            T = F(s.Get("t", 0.0));
                        Draw();
                    }
                    break;
                case "_c_up":
                    T = 0.0;
                    Popped = false;
                    if (!Dedicated)
                        AudioSystem.At("steam", Centre() + new Vec3(0, 1.6f, 0), 0.6, 1.4);
                    break;
                case "_c_out":
                {
                    string nm = a[0] as string ?? "";
                    double m = F(a[1]);
                    long pay = I(a[2]);
                    int i = (int)I(a[3]);
                    Outs++;
                    if (Dedicated)
                        break;
                    float side = i < 2 ? -1f : 1f;
                    WinFx.Word(Casino, Centre() + new Vec3(side * (0.9f + 0.25f * (i % 2)), 2.4f + 0.35f * (Outs % 3), -0.6f),
                        nm + "\n×" + GdFormat.F("%.2f", m) + "  +" + WingMachineRules.Fmt(pay), new Rgba(0.6f, 1.0f, 0.5f), 1.0);
                    AudioSystem.At("cash", Centre() + new Vec3(0, 2.0f, -1.0f), 0.8, 1.0 + 0.1 * (i % 3));
                    if (i >= 0 && i < B.Stations && CSeats[i] == MeId)
                        AudioSystem.At("slot_coins", DeskAt(i), 0.9, 1.0);
                    break;
                }
                case "_c_pop":
                {
                    double m = F(a[0]);
                    Popped = true;
                    PoppedAt = m;
                    Pops++;
                    BoardText = "POP!  ×" + GdFormat.F("%.2f", m);
                    BoardCol = new Rgba(1.0f, 0.4f, 0.35f);
                    if (Dedicated)
                        break;
                    var at = Centre() + new Vec3(0, 1.32f + (float)Radius(m), 0);
                    AudioSystem.At("boom", at, 1.6, 1.4);
                    AudioSystem.At("kart_pop", at, 1.4, 0.8);
                    foreach (var w in CWho)
                        if (w.Pid == MeId && w.Out <= 0.0)
                            AudioSystem.At("trombone", Centre() + new Vec3(0, 2, -2), 0.7, 1.0);
                    break;
                }
            }
        }

        /// <summary>balloon.gd:557-588 _draw: the scoreboard (idle / bets), each station's sign, my LED's status.</summary>
        void Draw()
        {
            if (CPh == "idle")
            {
                BoardText = "×1.00";
                BoardCol = new Rgba(1, 0.95f, 0.6f);
                Popped = false;
                T = 0.0;
            }
            else if (CPh == "bets")
            {
                BoardText = "BETS IN: " + CWho.Count + "\nINFLATING IN " + (long)Math.Ceiling(CLeft);
                BoardCol = new Rgba(0.6f, 1.0f, 0.7f);
            }
            for (int i = 0; i < B.Stations; i++)
            {
                string txt = "";
                var col = new Rgba(1, 0.95f, 0.7f);
                foreach (var w in CWho)
                    if (w.St == i)
                    {
                        if (w.Out > 0.0)
                        {
                            txt = w.Name + "\nOUT ×" + GdFormat.F("%.2f", w.Out);
                            col = new Rgba(0.5f, 1.0f, 0.5f);
                        }
                        else
                        {
                            txt = w.Name + "\nIN " + WingMachineRules.Fmt(w.Bet);
                            col = new Rgba(1, 0.85f, 0.35f);
                        }
                    }
                StationText[i] = txt;
                StationCol[i] = col;
                var kp = Kps[i];
                kp.Status = "";
                if (CSeats[i] == MeId)
                    foreach (var w in CWho)
                        if (w.Pid == MeId)
                        {
                            kp.Status = w.Out > 0.0 ? "OUT ×" + GdFormat.F("%.2f", w.Out) : "IN " + WingMachineRules.Fmt(w.Bet);
                            kp.StatusCol = w.Out > 0.0 ? new Rgba(0.5f, 1.0f, 0.5f) : new Rgba(1, 0.85f, 0.3f);
                        }
                kp.Redraw(Casino.Me.Chips);
            }
            DrawTexts();
        }

        /// <summary>The scoreboard and station signs as drawn text (where something draws), when they changed.</summary>
        void DrawTexts()
        {
            if (_boardT != null)
            {
                _boardT.Text = BoardText;
                var bc = BoardCol.ToUnity();
                if (_boardT.Color != bc)
                    _boardT.Color = bc;
            }
            for (int i = 0; i < B.Stations; i++)
                if (_stT[i] is WText st)
                {
                    st.Text = StationText[i] ?? "";
                    var sc = StationCol[i].ToUnity();
                    if (st.Color != sc)
                        st.Color = sc;
                }
        }

        /// <summary>balloon.gd:591-620 _process: the multiplier climbs on the client clock; the squeak.</summary>
        public override void ClientTick(double dt)
        {
            double m = 1.0;
            if (CPh == "up")
            {
                T += dt;
                m = B.MultAt(T);
                BoardText = "×" + GdFormat.F("%.2f", m);
                BoardCol = m < 2.0 ? new Rgba(0.45f, 1.0f, 0.55f) : (m < 5.0 ? new Rgba(1.0f, 0.9f, 0.3f) : new Rgba(1.0f, 0.45f, 0.35f));
                _squeak -= dt;
                if (_squeak <= 0.0)
                {
                    _squeak = Math.Max(0.25, 0.9 - 0.08 * m);
                    if (!Dedicated)
                        AudioSystem.At("tick", Centre() + new Vec3(0, 1.6f, -0.5f), 0.35, 0.8 + 0.15 * Math.Log(m + 1.0));
                }
            }
            else if (CPh == "bets")
            {
                CLeft = Math.Max(0.0, CLeft - dt);
                BoardText = "BETS IN: " + CWho.Count + "\nINFLATING IN " + (long)Math.Ceiling(CLeft);
            }
            ShownMult = m;
            if (BalloonGo != null)
            {
                float r = (float)Radius(m);
                BalloonGo.SetActive(!Popped);
                BalloonGo.transform.localScale = new Vector3(r * 2f, r * 2.2f, r * 2f);
                BalloonGo.transform.localPosition = (Centre() + new Vec3(0, 1.32f + r * 1.1f, 0)).ToUnity();
            }
            if (_multT != null)
            {
                // balloon.gd:639-641: on the balloon's front, the multiplier while it rises, the countdown during bets
                float r = (float)Radius(m);
                _multT.gameObject.SetActive(!Popped);
                _multT.transform.localPosition = (Centre() + new Vec3(0, 1.32f + r * 1.1f, -r - 0.02f)).ToUnity();
                _multT.Text = CPh == "up" ? "×" + GdFormat.F("%.2f", m) : (CPh != "bets" ? "" : ((long)Math.Ceiling(Math.Max(0.0, CLeft))).ToString());
                double px = 0.0028 + 0.0016 * r;
                if (Math.Abs(_multT.PixelSize - px) > 1e-6)
                    _multT.PixelSize = px;
            }
            DrawTexts();
        }

        /// <summary>balloon.gd:623-645 button_lit.</summary>
        public override bool ButtonLit(string bid)
        {
            var (i, key) = B.Split(bid);
            if (i < 0 || i >= B.Stations)
                return false;
            int own = CSeats[i];
            if (own != 0 && own != MeId)
                return false;
            int mySt = -1;
            double myOut = 0.0;
            foreach (var w in CWho)
                if (w.Pid == MeId)
                {
                    mySt = w.St;
                    myOut = w.Out;
                }
            if (mySt >= 0 && mySt != i)
                return false;
            if (key == "play")
                return (CPh == "idle" || CPh == "bets") && mySt < 0;
            if (key == "cash")
                return CPh == "up" && mySt >= 0 && myOut <= 0.0;
            return true;
        }

        /// <summary>balloon.gd:648-654 button_label: "CASH OUT 75" while I'm in a rising round.</summary>
        public string HoverLabel(string bid)
        {
            if (B.Split(bid).Key == "cash" && CPh == "up")
                foreach (var w in CWho)
                    if (w.Pid == MeId && w.Out <= 0.0)
                        return "CASH OUT " + WingMachineRules.Fmt(B.PayOf((int)w.Bet, B.MultAt(T)));
            return "";
        }

        public string GlyphText(string bid) => "";

        /// <summary>balloon.gd:659-667 focus_xf: from behind my station's console, looking at the balloon.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (!Btn.Engaged(Id) || Btn.LastPress == null)
                return null;
            int i = B.Split(Btn.LastPress.Value.Bid).Station;
            if (i < 0 || i >= B.Stations)
                return null;
            var pos = StAt(i, CamFrom);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(StAt(i, new Vec3(-1.5f, 1.75f, 0)) - pos), Look = true, Key = "st" + i };
        }
    }
}
