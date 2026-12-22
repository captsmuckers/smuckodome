using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>A player at the pool table or the dartboard to the server (<see cref="DuelTable.OnReq"/>).</summary>
    public sealed class DuelReq : INetMessage
    {
        public string Tid = "", Op = "";
        public List<object?> Args = new List<object?>();
        public void Write(NetWriter w) { w.String(Tid); w.String(Op); w.VarInt(Args.Count); foreach (var a in Args) w.Var(a); }
        public void Read(NetReader r)
        {
            Tid = r.String();
            Op = r.String();
            int n = (int)Math.Min(r.VarInt(), 32);
            Args = new List<object?>(n);
            for (int i = 0; i < n; i++)
                Args.Add(r.Var());
        }
    }

    /// <summary>
    /// A game for two in LILITH'S lounge (2026-12-22, the owner: "yes, make them playable"): what the pool table and the dartboard
    /// share, over Core <see cref="DuelRules"/>. LEFT-CLICK the thing itself and one of its two places is yours; a small slate there
    /// has the stake (up, down) and the button that starts: alone that's practice, for nothing; with somebody at the other place both
    /// must press it, and the stakes go into the bank's escrow together. Coming up to somebody practising disturbs nothing: your slate
    /// waits, and theirs shows you're there when they put the cue down ({use}). {jump} leaves; in a game you have twenty seconds to
    /// come back (as when your connection drops) before it's the other's. The players' bodies are the server's while they play: they walk
    /// round by themselves to where they shoot or throw from, nobody can touch them (CasinoFair: they're inside a place), and nothing
    /// anybody else does reaches the balls or the darts, which are Core's own numbers. The state is on the things: the slates, the lamps
    /// along the rail, the balls. No words on the screen.
    /// </summary>
    public abstract class DuelTable : CasinoTable
    {
        public static readonly string[] Places = { "a1", "b1" };
        public DuelRules D = null!;
        /// <summary>Where each player's body is (server; world, the body's middle).</summary>
        readonly Vec3[] _at = new Vec3[2];
        readonly long[] _held = new long[2];
        string _sent = "";
        double _slow;
        DuelStage _was;
        int _wasGame;
        /// <summary>A standing body's middle over the floor.</summary>
        protected const float BodyY = 0.86f;
        /// <summary>How fast they walk round (m/s).</summary>
        protected const float Walk = 2.3f;
        public int Refused2, Asked;

        protected DuelTable()
        {
            Steps = Array.Empty<long>();
            BetMin = 1;
            BetMax = Limit = DuelRules.Stakes[DuelRules.Stakes.Length - 1];
        }

        public static int PlaceI(string place) => place == "a1" ? 0 : place == "b1" ? 1 : -1;

        // ------------------------------------------------------------------ what a game adds

        /// <summary>The slate at place i: its middle, the way it faces (out and up), its right as you read it.</summary>
        protected abstract (Vec3 At, Vec3 Normal, Vec3 Right) Slate(int i);
        /// <summary>Where the body at place i belongs now (feet, world) and the way it faces.</summary>
        protected abstract (Vec3 Foot, Vec3 Facing) StanceOf(int i);
        /// <summary>The next step from here toward there, round whatever is in the way.</summary>
        protected abstract Vec3 StepTo(Vec3 from, Vec3 to, float most);
        /// <summary>A game (or a practice) begins; the stage changed otherwise.</summary>
        protected abstract void Begin(bool alone);
        protected virtual void Ended() { }
        protected abstract void PlayTick(double dt);
        protected abstract void OnAsk(int pid, int place, string op, List<object?> a);
        /// <summary>The game's own state for somebody who has just come down.</summary>
        protected abstract void SendGame(int pid);

        // ------------------------------------------------------------------ build (every peer)

        protected readonly Transform[] Slates = new Transform[2];
        readonly WorldText?[] _line1 = new WorldText?[2], _line2 = new WorldText?[2];
        protected const float SlateW = 0.36f, SlateH = 0.2f;

        /// <summary>The two slates: a chalked line for the stake, one for who's in, and three caps in brass.</summary>
        protected void BuildSlates(string alone)
        {
            for (int i = 0; i < 2; i++)
            {
                var (at, n, right) = Slate(i);
                var up = Vec3.Cross(n, right);
                var t = new GameObject("slate" + i).transform;
                t.SetParent(Root, false);
                Slates[i] = t;
                string p = Places[i];
                void Cap(string bid, float u, float w, string glyph, string label, Rgba col) =>
                    Btn.Add(this, p + "." + bid, t, WorldButtonPose.Face(at + right * u - up * 0.058f + n * 0.004f, n, up), new ButtonOptions
                    {
                        Glyph = glyph, Label = label, Color = col, Size = new Vec3(w, 0.016f, 0.05f), GlyphH = glyph.Length > 1 ? 0.02 : 0.032, Ink = glyph.Length > 1 ? new Rgba(0.9f, 0.82f, 0.66f) : new Rgba(0.07f, 0.04f, 0.02f),
                    });
                var brass = new Rgba(0.42f, 0.31f, 0.15f);
                Cap("dn", -0.14f, 0.052f, "-", "LOWER STAKE", brass);
                Cap("up", -0.075f, 0.052f, "+", "HIGHER STAKE", brass);
                Cap("go", 0.062f, 0.17f, alone, alone, new Rgba(0.30f, 0.055f, 0.05f));
                if (!Bld.Draws)
                    continue;
                var rot = Quaternion.LookRotation(-n.ToUnity(), up.ToUnity());
                GameObject? Slab(Vec3 size, float back, Rgba col, float rough, float metal = 0f)
                {
                    var g = CasinoRoom.VBox(t, size, default, col);
                    if (g == null)
                        return null;
                    g.transform.SetPositionAndRotation((at - n * back).ToUnity(), rot);
                    CasinoRoom.Shade(g, rough, metal);
                    return g;
                }
                Slab(new Vec3(SlateW + 0.03f, SlateH + 0.03f, 0.018f), 0.014f, new Rgba(0.16f, 0.06f, 0.035f), 0.35f);
                Slab(new Vec3(SlateW + 0.008f, SlateH + 0.008f, 0.016f), 0.009f, new Rgba(0.62f, 0.45f, 0.2f), 0.3f, 0.85f);
                Slab(new Vec3(SlateW, SlateH, 0.014f), 0.0065f, new Rgba(0.03f, 0.032f, 0.034f), 0.85f);
                WorldText Line(float v, int size, double px, Color c)
                {
                    var w = WorldText.Make(t, "", Vector3.zero, size, c, false, px, 0);
                    w.transform.SetPositionAndRotation((at + up * v + n * 0.002f).ToUnity(), WorldText.Facing(n.ToUnity(), up.ToUnity()));
                    return w;
                }
                _line1[i] = Line(0.06f, 64, 0.0008, new Color(0.93f, 0.9f, 0.82f));
                _line2[i] = Line(0.006f, 48, 0.0007, new Color(0.72f, 0.7f, 0.64f));
            }
        }

        public override string? PlayLabel(string place) => "";   // (no words: the glow is the cue)
        public override bool Wordless => true;
        public override bool QuietEnter(string place) => true;
        public override bool ZoneUseful(string place) => Mine < 0 && V.Stage != DuelStage.Play && V.Stage != DuelStage.Over || Mine >= 0 && Btn.At == null;

        // ------------------------------------------------------------------ server

        /// <summary>The bank's side: every call goes through the casino's own bracket (live wallets in, files and messages out).</summary>
        sealed class Bank : IDuelBank
        {
            readonly DuelTable _t;
            readonly DuelBank _b;
            public Bank(DuelTable t)
            {
                _t = t;
                _b = new DuelBank(t.Casino.Bank, t.Id, (pid, n) => t.Casino.TryBet((int)pid, t.Id, "stake", n));
            }
            public bool Take(long pid, long chips) => _t.Casino.Banked(() => _b.Take(pid, chips), (int)pid);
            public void Pay(long winner, long loser, long stake) => _t.Casino.Banked(() => _b.Pay(winner, loser, stake), (int)winner);
            public void Refund(long pid) => _t.Casino.Banked(() => _b.Refund(pid), (int)pid);
        }

        public override void ServerStart() => D = new DuelRules(new Bank(this));

        public override bool BettingOpen() => D.Stage == DuelStage.Setup;
        public override bool InRange(IPlayer p) => D.PlaceOf(p.PeerId) >= 0;
        public override bool Legal(string kind) => kind == "stake";
        /// <summary>A stake riding on a game stays when its owner drops: the game decides (or the grace runs out).</summary>
        public override bool OnGone(int pid) => D == null || D.Stage != DuelStage.Play;

        public override long OwnerOf(string place)
        {
            int i = PlaceI(place);
            return D == null || i < 0 ? 0 : D.P[i].Pid;
        }

        static string KeyOf(int pid) => Store.Keys.TryGetValue(pid, out var k) && k != null && !k.StartsWith("lab", StringComparison.Ordinal) ? k : "";

        public override bool ButtonEnabled(int pid, string bid) => D.Stage == DuelStage.Setup && D.PlaceOf(pid) == PlaceI(ButtonRules.PlaceOf(bid));

        public override void OnButton(int pid, string bid)
        {
            string what = bid.Substring(bid.IndexOf('.') + 1);
            if (what == "go")
                D.Ready(pid);
            else
                D.ChangeStake(pid, what == "up" ? 1 : -1);
        }

        /// <summary>Server: is this player here, at this table's place i?</summary>
        protected bool In(int i) => D.Here(i) && Btn.InOf((int)D.P[i].Pid) is { } e && e.Tid == Id;

        public void OnReq(int pid, DuelReq m)
        {
            if (D == null)
                return;
            Asked++;
            int i = D.PlaceOf(pid);
            if (i < 0 || !D.Here(i))
            {
                Refused2++;   // (not a player here: nobody else can touch a game)
                return;
            }
            if (m.Op == "s_end")
            {
                if (D.Stage == DuelStage.Practice && D.Practiser == i)
                    D.EndPractice();
                return;
            }
            OnAsk(pid, i, m.Op, m.Args);
        }

        public override void Tick(double dt)
        {
            foreach (var pid in Btn.Inside.Keys())
            {
                var (tid, place) = Btn.Inside[pid];
                if (tid != Id || D.PlaceOf(pid) is int have && have >= 0 && D.Here(have))
                    continue;
                int got = D.Join(pid, KeyOf(pid), Casino.Mode.PNameOf(pid), PlaceI(place));
                if (got < 0)
                    Btn.Drop(pid);
                else if (Places[got] != place)
                {
                    Btn.Drop(pid, false);   // (back in the game they left: their own place, whichever side they clicked)
                    Btn.Enter(pid, Id, Places[got], true);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                long pid = D.P[i].Pid;
                if (pid != 0 && D.P[i].Away < 0 && !(Casino.PlayerOf((int)pid) != null && Btn.InOf((int)pid)?.Tid == Id))
                    D.Left(pid);
            }
            D.Tick(dt);
            if (D.Game != _wasGame)
            {
                _wasGame = D.Game;
                if (D.Stage == DuelStage.Practice || D.Stage == DuelStage.Play)
                    Begin(D.Stage == DuelStage.Practice);
            }
            if (D.Stage != _was)
            {
                _was = D.Stage;
                if (D.Stage == DuelStage.Setup || D.Stage == DuelStage.Over)
                    Ended();
            }
            if (D.Stage == DuelStage.Practice || D.Stage == DuelStage.Play)
                PlayTick(dt);
            Bodies(dt);
            _slow += dt;
            SendState();
        }

        /// <summary>The players' bodies walk to where they belong and stay there, out of everyone's reach.</summary>
        void Bodies(double dt)
        {
            for (int i = 0; i < 2; i++)
            {
                long pid = D.Here(i) ? D.P[i].Pid : 0;
                if (_held[i] != 0 && _held[i] != pid)
                {
                    LetGo((int)_held[i]);
                    _held[i] = 0;
                }
                if (pid == 0 || !(Casino.PlayerOf((int)pid) is PlayerBody p))
                    continue;
                if (_held[i] == 0)
                {
                    _held[i] = pid;
                    p.Release();
                    p.PlacedQuietly();
                    p.Freeze = true;
                    _at[i] = p.Position;
                }
                p.GrabLock = true;
                var (foot, face) = StanceOf(i);
                var to = foot + Vec3.UnitY * BodyY;
                var flat = StepTo(new Vec3(_at[i].X, to.Y, _at[i].Z), to, Walk * (float)dt);
                var move = flat - new Vec3(_at[i].X, to.Y, _at[i].Z);
                float y = _at[i].Y + Math.Clamp(to.Y - _at[i].Y, -3f * (float)dt, 3f * (float)dt);
                _at[i] = new Vec3(flat.X, y, flat.Z);
                // (walking they look where they go; there, at the game)
                var want = move.Length() > 0.4f * Walk * (float)dt && Vec3.Distance(flat, to) > 0.25f ? Vec3.Normalize(move) : face;
                var f = Vec3.Normalize(Vec3.Lerp(p.Facing, want, 1f - MathF.Exp(-9f * (float)dt)) + new Vec3(1e-5f, 0, 0));
                p.Position = _at[i];
                p.Velocity = Vec3.Zero;
                p.AngularVelocity = Vec3.Zero;
                p.Facing = f;
                p.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, MathF.Atan2(-f.X, -f.Z));
            }
        }

        void LetGo(int pid)
        {
            if (!(Casino.PlayerOf(pid) is PlayerBody p) || Casino.Seats.ContainsKey(pid))
                return;
            p.Freeze = false;
            p.GrabLock = false;
            p.SwallowJump();
            p.PlacedQuietly();
        }

        protected Vec3 BodyAt(int i) => _at[i];
        /// <summary>Is this body where it belongs (give or take)?</summary>
        protected bool Arrived(int i) => Vec3.Distance(new Vec3(_at[i].X, 0, _at[i].Z), new Vec3(StanceOf(i).Foot.X, 0, StanceOf(i).Foot.Z)) < 0.35f;

        List<object?> StateList()
        {
            var o = new List<object?> { (long)D.Stage, (long)D.StakeI, D.Riding, (long)D.Winner, D.Forfeit, (long)D.Short, (long)D.Game, (long)D.Practiser };
            for (int i = 0; i < 2; i++)
            {
                o.Add(D.P[i].Pid);
                o.Add(D.P[i].Name);
                o.Add(D.P[i].Ready);
                o.Add(D.P[i].Away >= 0);
            }
            return o;
        }

        void SendState()
        {
            var l = StateList();
            string s = string.Join("|", l);
            if (s == _sent)
                return;
            _sent = s;
            Bcast("_c_st", l.ToArray());
        }

        public override void OnJoin(int pid)
        {
            if (D == null)
                return;
            ToPeerMsg(pid, "_c_st", StateList().ToArray());
            SendGame(pid);
        }

        /// <summary>SMUCKO'S is closing: everybody's own chips back (the casino refunds the escrow after us; there's nothing left in it).</summary>
        public override void Teardown()
        {
            if (D == null)
                return;
            D.CallOff();
            for (int i = 0; i < 2; i++)
                if (_held[i] != 0)
                    LetGo((int)_held[i]);
        }

        /// <summary>To everybody but one player, for things that don't matter if they're lost (aim).</summary>
        protected void Stream(int but, string op, params object?[] args)
        {
            foreach (var p in Casino.Mode.Players())
                if (p.PeerId != but && CasinoRoom.InCasino(p.Position))
                    Casino.ToPeer(p.PeerId, new CasinoTableMsg { Tid = Id, Op = op, Args = new List<object?>(args) }, Delivery.UnreliableOrdered);
        }

        // ------------------------------------------------------------------ client

        /// <summary>The table as this client knows it.</summary>
        public sealed class View
        {
            public DuelStage Stage;
            public int StakeI, Winner = -1, Short = -1, Game, Practiser;
            public long Riding;
            public bool Forfeit;
            public readonly long[] Pid = new long[2];
            public readonly string[] Name = { "", "" };
            public readonly bool[] Ready = new bool[2], Away = new bool[2];
        }
        public readonly View V = new View();
        public int StatesSeen;

        protected int MeId => Casino.Game.Net.MyId;
        protected bool Dedicated => Casino.Game.Roster.Dedicated;
        /// <summary>Which place is mine (-1: none).</summary>
        public int Mine => MeId == 0 ? -1 : V.Pid[0] == MeId ? 0 : V.Pid[1] == MeId ? 1 : -1;
        /// <summary>I'm standing at it (not away from my game).</summary>
        public bool AtIt => Mine >= 0 && Btn.At?.Tid == Id;

        public override void OnMsg(string op, List<object?> a)
        {
            if (op == "_c_st" && a.Count >= 16)
            {
                StatesSeen++;
                var was = V.Stage;
                int wasShort = V.Short;
                bool other = Mine >= 0 && V.Pid[1 - Mine] != 0;
                V.Stage = (DuelStage)I(a[0]);
                V.StakeI = (int)Math.Clamp(I(a[1]), 0, DuelRules.Stakes.Length - 1);
                V.Riding = I(a[2]);
                V.Winner = (int)I(a[3]);
                V.Forfeit = a[4] is bool f && f;
                V.Short = (int)I(a[5]);
                V.Game = (int)I(a[6]);
                V.Practiser = (int)I(a[7]);
                for (int i = 0; i < 2; i++)
                {
                    V.Pid[i] = I(a[8 + i * 4]);
                    V.Name[i] = a[9 + i * 4] as string ?? "";
                    V.Ready[i] = a[10 + i * 4] is bool r && r;
                    V.Away[i] = a[11 + i * 4] is bool w && w;
                }
                if (!Dedicated)
                {
                    var at = Slate(0).At;
                    if (Mine >= 0 && !other && V.Pid[1 - Mine] != 0)
                        AudioSystem.At("cs_chip_lay", Slate(1 - Mine).At, 0.6, 0.9);   // (somebody puts a chip on the rail: a game?)
                    if (was != DuelStage.Play && V.Stage == DuelStage.Play && V.Riding > 0)
                        AudioSystem.At("cs_chips", at, 0.7, 0.95);
                    if (was == DuelStage.Play && V.Stage == DuelStage.Over && V.Winner >= 0)
                        AudioSystem.At("cs_chips", Slate(V.Winner).At, 0.8, 0.9);
                    if (V.Short >= 0 && wasShort < 0)
                        AudioSystem.At("clunk", Slate(V.Short).At, 0.35, 1.4);
                }
                Changed(was);
                return;
            }
            GameMsg(op, a);
        }

        protected virtual void Changed(DuelStage was) { }
        protected abstract void GameMsg(string op, List<object?> a);

        protected void Ask(string op, Delivery d, params object?[] args)
        {
            var m = new DuelReq { Tid = Id, Op = op, Args = new List<object?>(args) };
            if (Casino.Game.Net.IsServer)
                OnReq(MeId, m);
            else
                Casino.Game.Net.ToServer(m, d);
        }

        public override bool ButtonLit(string bid)
        {
            int i = PlaceI(ButtonRules.PlaceOf(bid));
            if (V.Stage != DuelStage.Setup || i != Mine)
                return false;
            return bid.EndsWith(".up", StringComparison.Ordinal) ? V.StakeI < DuelRules.Stakes.Length - 1 : !bid.EndsWith(".dn", StringComparison.Ordinal) || V.StakeI > 0;
        }

        protected abstract string GoLabel(bool alone);

        /// <summary>The controls, off while no menu or chat has them (labs: <see cref="LabHand"/> plays instead).</summary>
        protected SmuckoDome.Game.Input.GameControls? Hands()
        {
            if (Dedicated || Casino.Session.Sampler == null)
                return null;
            bool focus = Application.isFocused || Casino.Session.Sampler.IgnoreFocus;
            return focus && !(Casino.Session.UiBlocking?.Invoke() ?? false) ? Casino.Session.Sampler.Controls : null;
        }

        bool _picks = true;
        string _s1 = "", _s2 = "", _go = "";

        /// <summary>The slates fold away under the edge while a game is on.</summary>
        protected virtual Vec3 FoldTo(int i) => new Vec3(-MathF.Sign(Slate(i).Normal.X) * 0.13f, -0.16f, 0);
        float _fold;

        protected void Fold(float dt)
        {
            float want = V.Stage == DuelStage.Practice || V.Stage == DuelStage.Play ? 1f : 0f;
            if (_fold == want)
                return;
            _fold = Mathf.MoveTowards(_fold, want, dt * 2.2f);
            float k = _fold * _fold * (3f - 2f * _fold);
            for (int i = 0; i < 2; i++)
            {
                Slates[i].localPosition = (FoldTo(i) * k).ToUnity();
                bool away = _fold >= 1f && FoldTo(i) != default;
                if (Slates[i].gameObject.activeSelf == away)
                    Slates[i].gameObject.SetActive(!away);
            }
        }

        /// <summary>What the slates say, and whether their caps can be picked (only between games).</summary>
        protected void SlatesTick()
        {
            bool setup = V.Stage == DuelStage.Setup;
            if (_picks != setup)
            {
                _picks = setup;
                foreach (var p in Places)
                    foreach (var b in new[] { "dn", "up", "go" })
                        if (Btn.All.TryGetValue(CasinoButtons.Key(Id, p + "." + b), out var e) && e.Root != null)
                            e.Root.transform.Find("pick").gameObject.SetActive(setup);
            }
            if (_line1[0] == null)
                return;
            bool both = V.Pid[0] != 0 && V.Pid[1] != 0;
            long s = DuelRules.Stakes[V.StakeI];
            string l1 = V.Stage == DuelStage.Over && V.Winner >= 0 ? V.Name[V.Winner] + " wins" : s == 0 ? "for fun" : s + " chips each";
            string Mark(int i) => V.Pid[i] == 0 ? "" : V.Name[i] + (V.Short == i ? " is short" : V.Ready[i] ? "  ✓" : "");
            string l2 = V.Stage == DuelStage.Over ? (V.Forfeit ? "walked away" : "") : both ? Mark(0) + "   v   " + Mark(1) : V.Pid[0] != 0 ? Mark(0) : Mark(1);
            string go = GoLabel(!both);
            if (l1 != _s1 || l2 != _s2)
                for (int i = 0; i < 2; i++)
                {
                    _line1[i]!.Text = l1;
                    _line2[i]!.Text = l2;
                }
            _s1 = l1;
            _s2 = l2;
            if (go != _go)
                foreach (var p in Places)
                    if (Btn.All.TryGetValue(CasinoButtons.Key(Id, p + ".go"), out var e) && e.Glyph != null)
                        e.Glyph.Text = go;
            _go = go;
        }

        public override string ButtonLabel(string bid) => bid.EndsWith(".go", StringComparison.Ordinal) ? GoLabel(V.Pid[0] == 0 || V.Pid[1] == 0) : "";

        /// <summary>A vantage at my slate: standing there, looking down at it, free to look about.</summary>
        protected CasinoFocus SlateView(int i)
        {
            var (at, n, right) = Slate(i);
            var pos = at + new Vec3(n.X, 0, n.Z) / MathF.Max(0.2f, MathF.Sqrt(n.X * n.X + n.Z * n.Z)) * 0.42f + Vec3.UnitY * 0.62f;
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(at - pos), Look = true, Key = "slate" + i };
        }
    }
}
