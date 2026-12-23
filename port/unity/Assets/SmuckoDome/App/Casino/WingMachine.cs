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
using W = SmuckoDome.Core.Casino.WingMachineRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>A table whose buttons say more than their fixed name while aimed at ("HIGHER ×1.34 · 71%"): buttons.gd's
    /// button_label hook (client). GlyphText: the cap's printed text now ("" = the fixed glyph), for the PC's view.</summary>
    public interface IHoverLabel
    {
        string HoverLabel(string bid);
        string GlyphText(string bid);
    }

    /// <summary>
    /// scripts/lobby/casino/wing_machine.gd (P4-CAS-43, over Core <see cref="WingMachineRules"/>): the base of THE REC ROOM's
    /// one-player machines (HI-LO, KENO, TREEHOUSE CLIMB, CROSS THE STREET). Each is a cabinet against a wall with a slanted
    /// console in front of it, built from machine buttons: the bet keypad (10 to 100) + its LED + presets on the left, the
    /// game's own buttons on the right; a status LED on the cabinet says BET / the multiplier / the result. No floor pads,
    /// no screen text. One player at a time (fair play): your first press takes the machine (OwnerOf keeps it yours,
    /// ButtonEnabled refuses anyone else); walking out of reach frees it. A round: PLAY takes the keypad bet through
    /// Casino.TryBet (into escrow), the game steps the multiplier up or busts (the stake stays with the house), CASH OUT pays
    /// floor(bet x multiplier). Walking away mid-round cashes out what you've got (the stake back before your first step);
    /// so do a disconnect and the casino closing (<see cref="CashUp"/>, before the escrow is refunded).
    /// Machine space: +X toward the player, +Y up, +Z the player's left; the machine stands at L.At(Spot) turned by Yaw
    /// (0: faces +X; 180: faces -X). A game supplies its round (Live / SetMult / DropRound), Can / Act (server), View /
    /// ReadView (the state for clients), Lit (client), and builds its own buttons in BuildGame.
    /// </summary>
    public abstract class WingMachine : CasinoTable, IHoverLabel
    {
        public const int MinBet = W.MinBet, MaxBet = W.MaxBet, StartBet = W.StartBet;
        // wing_machine.gd:93-95 the console (machine space)
        public static readonly Vec3 Desk = new Vec3(0.64f, 0.9f, 0.0f);
        public const double Tilt = 35.0;
        public const float DeskDepth = 0.48f;
        public static readonly Rgba Brass = new Rgba(0.78f, 0.6f, 0.25f);

        /// <summary>Room space, on the floor (L.At gives the world point).</summary>
        public Vec3 Spot;
        public double Yaw;
        public string Title = "";
        public Rgba Tint = new Rgba(0.9f, 0.3f, 0.3f);
        public float DeskW = 1.5f;
        /// <summary>Every peer: the machine's own root (machine space, faces +X) and its bet keypad.</summary>
        public Transform Mroot = null!;
        public CasinoKeypad Kp = null!;

        // server
        /// <summary>wing_machine.gd:34 player: whose machine it is (0 = free).</summary>
        public int Player;
        public readonly WingStats St = new WingStats();
        protected GodotRng Rng = new GodotRng(1);
        protected bool Dirty = true;

        protected WingMachine()
        {
            Steps = Array.Empty<long>();
            BetMin = MinBet;
            BetMax = MaxBet;
            Limit = MaxBet;
        }

        // ------------------------------------------------------------------ machine space

        public static Quat RotOf(double yawDeg) => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(yawDeg * Math.PI / 180.0));
        /// <summary>A machine-space direction in world space.</summary>
        public Vec3 R(Vec3 v) => Vec3.Transform(v, RotOf(Yaw));
        /// <summary>wing_machine.gd:58 w: a machine-space point in world space.</summary>
        public Vec3 Wp(Vec3 v) => L.At(Spot) + R(v);
        public static Vec3 DeskN() => new Vec3((float)Math.Sin(Tilt * Math.PI / 180.0), (float)Math.Cos(Tilt * Math.PI / 180.0), 0);
        /// <summary>Along the desk, toward the player.</summary>
        public static Vec3 DeskD() => new Vec3((float)Math.Cos(Tilt * Math.PI / 180.0), -(float)Math.Sin(Tilt * Math.PI / 180.0), 0);
        /// <summary>wing_machine.gd:107 on_desk: u along it toward the player (0 = the middle), z across (+Z = left).</summary>
        public static Vec3 OnDesk(double u, double z) => Desk + DeskD() * (float)u + new Vec3(0, 0, (float)z);

        /// <summary>wing_machine.gd:545-547 zone_at (casino_layout): in front of the console of a machine at spot / yaw.</summary>
        public static bool ZoneAt(Vec3 spot, double yaw, float deskW, Vec3 pos)
        {
            var d = Vec3.Transform(pos - L.At(spot), Quat.Inverse(RotOf(yaw)));
            return d.X > 0.9f && d.X < 2.3f && Math.Abs(d.Z) < deskW * 0.5f && d.Y < 2.0f;
        }

        public bool InZone(Vec3 pos) => ZoneAt(Spot, Yaw, DeskW, pos);

        /// <summary>wing_machine.gd:540 stand_pos: where you stand to play (labs, bots), world space.</summary>
        public Vec3 StandPos() => Wp(new Vec3(1.55f, 1.0f, 0.0f));

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>wing_machine.gd:62-80 build.</summary>
        public override void Build()
        {
            Mroot = new GameObject("Machine").transform;
            Mroot.SetParent(Root, false);
            Mroot.localPosition = L.At(Spot).ToUnity();
            Mroot.localRotation = RotOf(Yaw).ToUnity();
            Console();
            BuildGame();
            foreach (var k in Btn.All.Keys())
                if (Btn.All[k].Tid == Id && !Kp.Handles(Btn.All[k].Bid))
                    FitCap(Btn.All[k]);
        }

        /// <summary>The word on a cap keeps clear of the cap's edges (looks only: the button stays its size).</summary>
        internal static void FitCap(CasinoButtons.Btn e)
        {
            if (e.Glyph == null || e.Glyph.Text == "")
                return;
            var m = SmuckoDome.Game.World.WorldText.Measure(e.Glyph.Text, e.Glyph.Size, e.Glyph.PixelSize);
            e.Glyph.transform.localScale = Vector3.one * Math.Min(1f, Math.Min(e.Size.X * 0.80f / Math.Max(0.001f, m.X), e.Size.Z * 0.86f / Math.Max(0.001f, m.Y)));
        }

        protected virtual void BuildGame() { }

        /// <summary>wing_machine.gd:112 desk_btn: a button on the desk (machine space u, z).</summary>
        protected CasinoButtons.Btn DeskBtn(string bid, double u, double z, ButtonOptions o) =>
            Btn.Add(this, bid, Mroot, WorldButtonPose.Face(Wp(OnDesk(u, z)), R(DeskN()), R(-DeskD())), o);

        /// <summary>A button anywhere on the machine (machine-space pose).</summary>
        protected CasinoButtons.Btn MBtn(string bid, Vec3 at, Vec3 normal, Vec3 textUp, ButtonOptions o) =>
            Btn.Add(this, bid, Mroot, WorldButtonPose.Face(Wp(at), R(normal), R(textUp)), o);

        /// <summary>A collider in machine space (world: under the table's root).</summary>
        protected void MCollider(Vec3 size, Vec3 at) => Bld.Collider(Root, size, Wp(at), Yaw);

        /// <summary>wing_machine.gd:116-145 _console: the keypad, its LED and presets; the desk (WingCab).</summary>
        void Console()
        {
            var n = DeskN();
            var d = DeskD();
            var across = new Vec3(0, 0, -1);
            float hw = DeskW * 0.5f;
            MCollider(new Vec3(0.42f, 0.72f, DeskW), new Vec3(0.61f, 0.36f, 0));
            Kp = new CasinoKeypad(Btn, this, "", MinBet, MaxBet, StartBet);
            Kp.BuildKeys(Mroot, Wp(OnDesk(-0.138, hw - 0.06) + n * 0.002f), R(across), R(d), R(n), 0.08f, 0.092f);
            Kp.BuildLed(Mroot, Wp(OnDesk(-0.07, hw - 0.357) + n * 0.001f), R(-d), R(n), 0.135f, 0.2f);
            Kp.BuildPresets(Mroot, Wp(OnDesk(-0.138, hw - 0.48)), R(across), R(d), R(n), 0.08f, 0.092f);
            if (!Bld.Draws)
                return;
            WingCab.Desk(Mroot, Desk, n, d, DeskW, DeskDepth, WingCab.Coat(Id));
        }

        /// <summary>wing_machine.gd:165-182 build_led: the status LED, a dark screen on the cabinet face (machine space centre c,
        /// facing +X), wd x ht metres, its text drawn from <see cref="LedText"/> (shrunk to fit the width). Visual only.</summary>
        protected void BuildLed(Vec3 c, float wd, float ht)
        {
            if (!Bld.Draws)
                return;
            WingCab.Screen(Mroot, c, wd, ht);
            _ledT = Bld.LabelText(Mroot, "", c + new Vec3(0.015f, 0, 0), 64, new Rgba(1, 1, 1), false, ht * 0.28 / 64.0, 0, null, 90.0, false);
            _ledFit = wd * 0.90;
            _ledTall = ht * 0.92;
            LedSet(LedText, LedCol);
        }

        public static Rgba Dark(Rgba c, float k) => new Rgba(c.R * (1 - k), c.G * (1 - k), c.B * (1 - k), c.A);

        public override void ServerStart() => Rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));

        /// <summary>Labs: a seeded RNG.</summary>
        public void LabSeed(long seed) => Rng = new GodotRng(seed);

        // ------------------------------------------------------------------ the round (the game's)

        /// <summary>The live round's money part (null = no round: rnd = {}).</summary>
        protected abstract WingRound? Live();
        protected abstract void SetMult(double m);
        /// <summary>rnd = {}.</summary>
        protected abstract void DropRound();
        /// <summary>wing_machine.gd:236 begin: the round starts (the bet is in escrow).</summary>
        protected abstract void Begin(int pid, int bet);
        protected virtual void Act(int pid, string bid) { }
        protected virtual bool Can(int pid, string bid) => true;
        /// <summary>wing_machine.gd:396 view: the game's part of the state (server).</summary>
        protected virtual void View(GdDict<string, object?> v) { }
        protected virtual void GameTick(double dt) { }
        public bool On => Live() != null;

        // ------------------------------------------------------------------ server

        public override bool BettingOpen() => Live() == null;

        public override bool InRange(IPlayer p) => p.PeerId == Player && Vec3.Distance(p.Position, Wp(Desk)) <= CasinoButtons.Reach + 0.3;

        public override bool Legal(string kind) => W.Legal(kind);

        /// <summary>wing_machine.gd:228-233 on_bet.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            W.OnBet(St, pid, (int)amount);   // (the tally; the round itself is the game's)
            Begin(pid, (int)amount);
            Dirty = true;
        }

        /// <summary>wing_machine.gd:250-256 owner_of: the machine is its player's, or, before anyone has pressed anything,
        /// whoever stepped up to it first.</summary>
        public override long OwnerOf(string place)
        {
            if (Player != 0)
                return Player;
            foreach (var kv in Btn.Inside)
                if (kv.Value.Tid == Id)
                    return kv.Key;
            return 0;
        }

        /// <summary>wing_machine.gd:259-264 button_enabled: someone else's machine is hands off.</summary>
        public override bool ButtonEnabled(int pid, string bid)
        {
            if (Player != 0 && Player != pid)
                return false;
            if (Kp.Handles(bid))
                return true;
            return Can(pid, bid);
        }

        /// <summary>wing_machine.gd:267-274 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            if (Player != pid)
            {
                Player = pid;
                Dirty = true;
            }
            if (Kp.Handles(bid))
            {
                Kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            Act(pid, bid);
        }

        /// <summary>wing_machine.gd:278-293 play: take the keypad's bet (LED messages when it can't).</summary>
        protected bool Play(int pid)
        {
            if (Live() != null)
                return false;
            if (!Kp.K.Ok(pid, Chips(pid)))
            {
                if (Kp.K.Value(pid) > Chips(pid) && Kp.K.Value(pid) >= MinBet)
                {
                    Kp.Flash(pid, "NOT ENOUGH CHIPS");
                    Casino.PityCheck(pid);
                }
                else
                    Kp.Flash(pid, GdFormat.F("BET %d-%d", MinBet, MaxBet));
                return false;
            }
            string err = Casino.TryBet(pid, Id, "play", Kp.K.Value(pid));
            Kp.K.Used(pid);
            if (err == "balance")
            {
                Kp.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
            return err == "";
        }

        static WingRound Copy(WingRound r) => new WingRound { Pid = r.Pid, Bet = r.Bet, Mult = r.Mult, Step = r.Step };

        /// <summary>wing_machine.gd:297-314 cash_out: won at the multiplier (floored to 2 decimals): pays floor(bet x mult).</summary>
        public long CashOut(string why = "cash", bool quiet = false)
        {
            var r = Live();
            if (r == null)
                return 0;
            var s = W.CashOut(Copy(r), St, Casino.Mode.PNameOf(r.Pid), Title)!;
            double mult = W.SnappedMult(r.Mult);
            Casino.Settle(Id, s.Pid, s.Bet, s.Pay, true);
            if (s.Pay > s.Bet && !quiet)
                Kp.Flash(s.Pid, "WIN " + W.Fmt(s.Pay), new Rgba(0.5f, 1.0f, 0.45f), 3.0);
            if (s.Callout != null)
                Casino.Callout(s.Callout);
            Bcast("_c_end", why, s.Pay, mult);
            DropRound();
            Dirty = true;
            return s.Pay;
        }

        /// <summary>wing_machine.gd:318-328 bust: the stake stays with the house.</summary>
        public void Bust(string why = "bust")
        {
            var r = Live();
            if (r == null)
                return;
            var s = W.Bust(Copy(r), St, Casino.ChipsOf(r.Pid))!;
            Casino.Settle(Id, s.Pid, s.Bet, 0, true);
            Bcast("_c_end", why, 0L, r.Mult);
            DropRound();
            Dirty = true;
            if (Casino.ChipsOf(s.Pid) < MinBet)
                Casino.PityCheck(s.Pid);
        }

        /// <summary>wing_machine.gd:343-357 tick: walked off (or gone) = cashed out and free; the state when it changed.</summary>
        public override void Tick(double dt)
        {
            if (Player != 0)
            {
                var p = Casino.PlayerOf(Player);
                if (p == null || !Casino.IsInside(p) || Vec3.Distance(p.Position, Wp(Desk)) > CasinoButtons.Reach + 0.6)
                {
                    WalkAway();   // (gone: cashed out like walking off; Casino.Settle finds their wallet)
                    Player = 0;
                    Dirty = true;
                }
            }
            GameTick(dt);
            if (Dirty)
            {
                Dirty = false;
                Bcast("_c_st", State());
            }
        }

        /// <summary>wing_machine.gd:365-370 walk_away: cash out what you've got (the stake back before your first step).</summary>
        public virtual void WalkAway(bool quiet = false)
        {
            var r = Live();
            if (r == null)
                return;
            if (r.Step <= 0)
                SetMult(1.0);
            CashOut("away", quiet);
        }

        /// <summary>wing_machine.gd:375 on_gone: Tick cashes the round out like walking off; nothing is refunded early.</summary>
        public override bool OnGone(int pid) => false;

        /// <summary>wing_machine.gd:380 cash_up: the casino is closing (Casino.Teardown calls this before it refunds the escrow).</summary>
        public void CashUp() => WalkAway(true);

        public override void Teardown()
        {
            DropRound();   // (CashUp paid a live round; the casino refunds any escrow left)
            Player = 0;
        }

        /// <summary>wing_machine.gd:389-393 state.</summary>
        public GdDict<string, object?> State()
        {
            var r = Live();
            var s = new GdDict<string, object?>
            {
                ["own"] = (long)Player,
                ["nm"] = Player != 0 ? Casino.Mode.PNameOf(Player) : "",
                ["on"] = r != null,
                ["bet"] = (long)(r?.Bet ?? 0),
                ["mult"] = r?.Mult ?? 1.0,
                ["step"] = (long)(r?.Step ?? 0),
            };
            View(s);
            return s;
        }

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_st", State());

        /// <summary>wing_machine.gd:525-528 focus_xf: after your first press, at your eyes in front of the console.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (!Btn.Engaged(Id))
                return null;
            var pos = Wp(CamFrom());
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(Wp(CamTo()) - pos), Look = true, Key = Id };
        }

        protected virtual Vec3 CamFrom() => new Vec3(1.75f, 1.78f, 0.0f);
        protected virtual Vec3 CamTo() => new Vec3(0.45f, 1.15f, 0.0f);

        /// <summary>A result pops up over this machine (casino.gd fx_pos).</summary>
        public override Vec3? FxPos(int pid) => Wp(new Vec3(0.5f, 2.45f, 0));

        // ------------------------------------------------------------------ client (every peer with the casino)

        /// <summary>Client: the machine's state from the server (wing_machine.gd cs).</summary>
        public int COwn;
        public string CNm = "";
        public bool COn;
        public long CBet;
        public double CMult = 1.0;
        public int CStep;
        /// <summary>The cabinet's status LED (the PC draws it): three short lines, and its colour.</summary>
        public string LedText = "";
        public Rgba LedCol = new Rgba(1.0f, 0.85f, 0.35f);
        double _holdUntil = -1.0;
        /// <summary>The drawn status LED (null where nothing draws or the game has none) and the width it fits.</summary>
        SmuckoDome.Game.World.WorldText? _ledT;
        double _ledFit, _ledTall;
        /// <summary>The last round's end as shown (labs / the view): why, pay, mult.</summary>
        public (string Why, long Pay, double Mult)? Ended;
        /// <summary>Coin bursts out of the machine toward the player (wins; the PC's effect), and the coins of the last one.</summary>
        public int CoinBursts, CoinN;
        readonly List<(double At, Action Fn)> _later = new List<(double, Action)>();

        protected int MeId => Casino.Game.Net.MyId;
        protected double Clock => Btn.ClientClock;
        protected bool Dedicated => Casino.Game.Roster.Dedicated;

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_st":
                    if (a.Count > 0 && a[0] is GdDict<string, object?> s)
                    {
                        COwn = (int)I(s.Get("own", 0L));
                        CNm = s.Get("nm", "") as string ?? "";
                        COn = s.Get("on", false) is bool b && b;
                        CBet = I(s.Get("bet", 0L));
                        CMult = F(s.Get("mult", 1.0));
                        CStep = (int)I(s.Get("step", 0L));
                        ReadView(s);
                        var kp = Kp;
                        kp.Status = COwn != 0 && COwn != MeId ? "IN USE" : "";
                        kp.StatusCol = new Rgba(1, 0.6f, 0.3f);
                        kp.Redraw(Casino.Me.Chips);
                        Draw();
                    }
                    break;
                case "_c_end":
                    Ended = (a[0] as string ?? "", I(a[1]), F(a[2]));
                    OnEnded(a[0] as string ?? "", I(a[1]), F(a[2]));
                    break;
                default:
                    OnGameMsg(op, a);
                    break;
            }
        }

        protected virtual void ReadView(GdDict<string, object?> s) { }
        protected virtual void OnGameMsg(string op, List<object?> a) { }
        /// <summary>wing_machine.gd draw: the state as shown (the LED's lines; the game's own pieces).</summary>
        protected virtual void Draw() { }
        protected virtual void OnEnded(string why, long pay, double mult) => After(0.0, () => ShowEnd(why, pay, mult));

        /// <summary>Run fn on the client clock secs from now (Godot's create_timer).</summary>
        protected void After(double secs, Action fn) => _later.Add((Clock + secs, fn));

        public override void ClientTick(double dt)
        {
            for (int i = 0; i < _later.Count; i++)
                if (Clock >= _later[i].At)
                {
                    var fn = _later[i].Fn;
                    _later.RemoveAt(i--);
                    fn();
                }
            GameClientTick(dt);
        }

        protected virtual void GameClientTick(double dt) { }

        /// <summary>wing_machine.gd's games print on their own caps (the odds, the picked difficulty): <see cref="GlyphText"/> on each of these.</summary>
        protected void Caps(params string[] bids)
        {
            foreach (var bid in bids)
                if (Btn.All.TryGetValue(CasinoButtons.Key(Id, bid), out var e) && e.Glyph != null && GlyphText(bid) is { Length: > 0 } t && e.Glyph.Text != t)
                {
                    e.Glyph.Text = t;
                    FitCap(e);
                }
        }

        /// <summary>wing_machine.gd:189 led_idle: the LED's idle line (not while a result is held on it).</summary>
        protected void LedIdle(string txt, Rgba col)
        {
            if (Clock >= _holdUntil)
                LedSet(txt, col);
        }

        /// <summary>wing_machine.gd:195 led_hold: a result on the LED for secs.</summary>
        protected void LedHold(string txt, Rgba col, double secs = 3.5)
        {
            LedSet(txt, col);
            _holdUntil = Clock + secs;
        }

        protected void HoldFor(double secs) => _holdUntil = Clock + secs;

        /// <summary>wing_machine.gd:201 led_text: the LED's text now.</summary>
        protected void LedSet(string txt, Rgba col)
        {
            LedText = txt;
            LedCol = col;
            if (_ledT == null || (_ledT.Text == txt && _ledT.Color == col.ToUnity()))
                return;
            // wing_machine.gd:199-210 led_text: the colour, and shrunk to fit the screen's width
            _ledT.Text = txt;
            _ledT.Color = col.ToUnity();
            var size = SmuckoDome.Game.World.WorldText.Measure(txt, _ledT.Size, _ledT.PixelSize);
            _ledT.transform.localScale = Vector3.one * (float)Math.Min(1.0, Math.Min(_ledFit / Math.Max(0.001, size.X), _ledTall / Math.Max(0.001, size.Y)));
        }

        protected bool Mine() => COwn == MeId;

        /// <summary>wing_machine.gd:430-436 button_lit: it's mine (or free) and the game says it's legal now.</summary>
        public override bool ButtonLit(string bid)
        {
            if (COwn != 0 && COwn != MeId)
                return false;
            if (Kp.Handles(bid))
                return true;
            return Lit(bid);
        }

        protected virtual bool Lit(string bid) => true;

        public virtual string HoverLabel(string bid) => "";
        public virtual string GlyphText(string bid) => "";

        /// <summary>wing_machine.gd:444 pop: a line of text springs up over the machine (local).</summary>
        protected void Pop(string text, Rgba c, double size = 1.0)
        {
            if (!Dedicated)
                WinFx.Word(Casino, Wp(new Vec3(0.5f, 2.45f, 0)), text, c, size);
        }

        protected void Sound(string ev, Vec3 machineAt, double size, double pitch)
        {
            if (!Dedicated)
                AudioSystem.At(ev, Wp(machineAt), size, pitch);
        }

        /// <summary>wing_machine.gd:488 coins: a coin burst toward the player (the PC draws it).</summary>
        protected void Coins(int n)
        {
            CoinBursts++;
            CoinN = n;
        }

        /// <summary>wing_machine.gd:508-521 show_end: the standard win / loss show (pop + sounds + coins).</summary>
        protected void ShowEnd(string why, long pay, double mult, string loseText = "BUSTED!")
        {
            var at = new Vec3(0.5f, 1.6f, 0);
            if (pay > 0 && mult > 1.0)
            {
                bool big = mult >= 5.0;
                Pop((big ? "BIG WIN!\n" : "WIN!  ") + W.Fmt(pay), new Rgba(1, 0.9f, 0.3f), big ? 1.1 : 0.85);
                Sound(big ? "slot_bigwin" : "slot_win", at, big ? 1.1 : 0.9, 1.0);
                Sound("slot_coins", at, 0.9, 1.0);
                Coins(big ? 70 : 35);
            }
            else if (pay > 0)
            {
                Pop("+" + W.Fmt(pay), new Rgba(1, 0.95f, 0.6f), 0.7);
                Sound("cash", at, 0.7, 1.0);
            }
            else
            {
                Pop(loseText, new Rgba(1, 0.45f, 0.35f), 0.9);
                Sound("trombone", at, 0.6, 1.0);
            }
        }

        /// <summary>"x1.34" as the machines print it ("×1.34").</summary>
        public static string MultX(double m) => W.MultS(m).Replace("x", "×");
    }
}
