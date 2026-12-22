using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// SMUCKO'S messages (MessageIds.Casino 140-219). Each Godot RPC of casino_area.gd, casino.gd, casino/buttons.gd and the
    /// blackjack table becomes one message; the server sends the casino's own only to peers that have it built
    /// (<see cref="CasinoArea.PeerOk"/>, part.gd _peer_ok).
    /// </summary>
    public static class CasinoMsgs
    {
        public const ushort Zones = MessageIds.Casino + 1, Fade = MessageIds.Casino + 2, Ready = MessageIds.Casino + 3, ReadyOk = MessageIds.Casino + 4,
            PressReq = MessageIds.Casino + 5, Pressed = MessageIds.Casino + 6, EnterReq = MessageIds.Casino + 7, LeaveReq = MessageIds.Casino + 8,
            Nope = MessageIds.Casino + 9, Entered = MessageIds.Casino + 10, Out = MessageIds.Casino + 11, Pend = MessageIds.Casino + 12,
            Flash = MessageIds.Casino + 13, HoverReq = MessageIds.Casino + 14, Me = MessageIds.Casino + 15, Result = MessageIds.Casino + 16,
            Bj = MessageIds.Casino + 17, LetGo = MessageIds.Casino + 18, Ban = MessageIds.Casino + 19, Pop = MessageIds.Casino + 20, Board = MessageIds.Casino + 21, Stage = MessageIds.Casino + 22,
            Poker = MessageIds.Casino + 23, PokerHole = MessageIds.Casino + 24, Table = MessageIds.Casino + 25, PinballReq = MessageIds.Casino + 26,
            // (Casino + 27 retired: Lilith's line audio as 16 kHz ADPCM, until 2026-12-20; now 16-bit PCM at the TTS rate)
            LilithAudio = MessageIds.Casino + 28, DuelReq = MessageIds.Casino + 29;   // (DuelTable: pool, darts)

        public static void Register(INetFacade n)
        {
            n.Register<CasinoZonesMsg>(Zones);
            n.Register<CasinoFadeMsg>(Fade);
            n.Register<CasinoReadyMsg>(Ready);
            n.Register<CasinoReadyOkMsg>(ReadyOk);
            n.Register<CbtnPressReq>(PressReq);
            n.Register<CbtnPressedMsg>(Pressed);
            n.Register<CbtnEnterReq>(EnterReq);
            n.Register<CbtnLeaveReq>(LeaveReq);
            n.Register<CbtnNopeMsg>(Nope);
            n.Register<CbtnEnteredMsg>(Entered);
            n.Register<CbtnOutMsg>(Out);
            n.Register<CbtnPendMsg>(Pend);
            n.Register<CbtnFlashMsg>(Flash);
            n.Register<CbtnHoverReq>(HoverReq);
            n.Register<CasinoMeMsg>(Me);
            n.Register<CasinoResultMsg>(Result);
            n.Register<BjStateWire>(Bj);
            n.Register<CasinoLetGoMsg>(LetGo);
            n.Register<CasinoBanMsg>(Ban);
            n.Register<CasinoPopMsg>(Pop);
            n.Register<CasinoBoardMsg>(Board);
            n.Register<CasinoStageMsg>(Stage);
            n.Register<PkStateWire>(Poker);
            n.Register<PkHoleMsg>(PokerHole);
            n.Register<CasinoTableMsg>(Table);
            n.Register<PinballReq>(PinballReq);
            n.Register<LilithAudioMsg>(LilithAudio);
            n.Register<DuelReq>(DuelReq);
        }
    }

    /// <summary>table.gd bcast / to_peer: one of a table's own client RPCs (Op = the Godot method, "_c_spin"), its arguments
    /// as Godot variants (ints arrive as long, floats as double). The client routes it to <see cref="CasinoTable.OnMsg"/>.
    /// (FishNet reuses one instance per type: the router hands the table a copy of Args.)</summary>
    public sealed class CasinoTableMsg : INetMessage
    {
        public string Tid = "", Op = "";
        public List<object?> Args = new List<object?>();
        public void Write(NetWriter w) { w.String(Tid); w.String(Op); w.VarInt(Args.Count); foreach (var a in Args) w.Var(a); }
        public void Read(NetReader r)
        {
            Tid = r.String();
            Op = r.String();
            int n = (int)r.VarInt();
            Args = new List<object?>(n);
            for (int i = 0; i < n; i++)
                Args.Add(r.Var());
        }
    }

    /// <summary>casino_area.gd _c_zones: the pids down in the casino.</summary>
    public sealed class CasinoZonesMsg : INetMessage
    {
        public List<int> Ids = new List<int>();
        public void Write(NetWriter w) { w.VarInt(Ids.Count); foreach (var i in Ids) w.VarInt(i); }
        public void Read(NetReader r) { int n = (int)r.VarInt(); Ids.Clear(); for (int i = 0; i < n; i++) Ids.Add((int)r.VarInt()); }
    }

    /// <summary>casino_area.gd _c_fade: black, then the client's area fades back in.</summary>
    public sealed class CasinoFadeMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>casino_area.gd s_ready (client to server): my casino is built (Up = s_unready: a spectator's went).</summary>
    public sealed class CasinoReadyMsg : INetMessage
    {
        public bool Up;
        public void Write(NetWriter w) => w.Bool(Up);
        public void Read(NetReader r) => Up = r.Bool();
    }

    /// <summary>casino_area.gd _c_ready_ok.</summary>
    public sealed class CasinoReadyOkMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>casino.gd _c_let_go: the server let go of you (UNSTUCK): leave your machine and its camera.</summary>
    public sealed class CasinoLetGoMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>casino_area.gd _c_ban: my 86'd time (the doors' LED counts it down on my screen).</summary>
    public sealed class CasinoBanMsg : INetMessage
    {
        public float Secs;
        public void Write(NetWriter w) => w.Float(Secs);
        public void Read(NetReader r) => Secs = r.Float();
    }

    /// <summary>casino.gd _c_pop: a word or two rising at a spot in the room.</summary>
    public sealed class CasinoPopMsg : INetMessage
    {
        public System.Numerics.Vector3 At;
        public string Text = "";
        public Rgba Col;
        public float Size = 1f;
        public void Write(NetWriter w) { w.Vec3(At); w.String(Text); w.Color(Col); w.Float(Size); }
        public void Read(NetReader r) { At = r.Vec3(); Text = r.String(); Col = r.Color(); Size = r.Float(); }
    }

    /// <summary>casino.gd _c_board: the High Rollers board's text.</summary>
    public sealed class CasinoBoardMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>stage.gd _c_state: someone is on the karaoke stage (the spotlight).</summary>
    public sealed class CasinoStageMsg : INetMessage
    {
        public bool On;
        public void Write(NetWriter w) => w.Bool(On);
        public void Read(NetReader r) => On = r.Bool();
    }

    /// <summary>buttons.gd s_press (client to server).</summary>
    public sealed class CbtnPressReq : INetMessage
    {
        public string Tid = "", Bid = "";
        public void Write(NetWriter w) { w.String(Tid); w.String(Bid); }
        public void Read(NetReader r) { Tid = r.String(); Bid = r.String(); }
    }

    /// <summary>buttons.gd _c_press: everyone sees it dip in.</summary>
    public sealed class CbtnPressedMsg : INetMessage
    {
        public string Tid = "", Bid = "";
        public int Pid;
        public void Write(NetWriter w) { w.String(Tid); w.String(Bid); w.VarInt(Pid); }
        public void Read(NetReader r) { Tid = r.String(); Bid = r.String(); Pid = (int)r.VarInt(); }
    }

    /// <summary>buttons.gd s_enter (client to server).</summary>
    public sealed class CbtnEnterReq : INetMessage
    {
        public string Tid = "", Place = "";
        public void Write(NetWriter w) { w.String(Tid); w.String(Place); }
        public void Read(NetReader r) { Tid = r.String(); Place = r.String(); }
    }

    /// <summary>buttons.gd s_leave (client to server: Space at a machine).</summary>
    public sealed class CbtnLeaveReq : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>buttons.gd _c_nope: a refused press or enter, and why.</summary>
    public sealed class CbtnNopeMsg : INetMessage
    {
        public string Tid = "", Bid = "", Why = "";
        public void Write(NetWriter w) { w.String(Tid); w.String(Bid); w.String(Why); }
        public void Read(NetReader r) { Tid = r.String(); Bid = r.String(); Why = r.String(); }
    }

    /// <summary>buttons.gd _c_enter: you are in that machine (bid: the button the camera frames first).</summary>
    public sealed class CbtnEnteredMsg : INetMessage
    {
        public string Tid = "", Place = "", Bid = "";
        public void Write(NetWriter w) { w.String(Tid); w.String(Place); w.String(Bid); }
        public void Read(NetReader r) { Tid = r.String(); Place = r.String(); Bid = r.String(); }
    }

    /// <summary>buttons.gd _c_out: out of your machine (walked away, a teleport).</summary>
    public sealed class CbtnOutMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>buttons.gd _c_pend: my pending bet on one keypad ("tid|prefix").</summary>
    public sealed class CbtnPendMsg : INetMessage
    {
        public string Key = "";
        public long V;
        public void Write(NetWriter w) { w.String(Key); w.VarInt(V); }
        public void Read(NetReader r) { Key = r.String(); V = r.VarInt(); }
    }

    /// <summary>keypad.gd flash / buttons.gd _c_flash: a message on my LED for a moment.</summary>
    public sealed class CbtnFlashMsg : INetMessage
    {
        public string Key = "", Text = "";
        public Rgba Col;
        public float Secs;
        public void Write(NetWriter w) { w.String(Key); w.String(Text); w.Color(Col); w.Float(Secs); }
        public void Read(NetReader r) { Key = r.String(); Text = r.String(); Col = r.Color(); Secs = r.Float(); }
    }

    /// <summary>buttons.gd s_hover: what I aim at ("" none, "@tid|place" a PLAY zone).</summary>
    public sealed class CbtnHoverReq : INetMessage
    {
        public string Key = "";
        public void Write(NetWriter w) => w.String(Key);
        public void Read(NetReader r) => Key = r.String();
    }

    /// <summary>casino.gd _c_me: my own casino state (chips -1 = no wallet; seat "" = standing).</summary>
    public sealed class CasinoMeMsg : INetMessage
    {
        public long Chips = -1;
        public bool In;
        public string SeatTid = "";
        public int SeatIdx;
        public int Ban;
        public GdDict<string, long> Held = new GdDict<string, long>();
        public void Write(NetWriter w)
        {
            w.VarInt(Chips); w.Bool(In); w.String(SeatTid); w.VarInt(SeatIdx); w.VarInt(Ban);
            w.VarInt(Held.Count);
            foreach (var kv in Held) { w.String(kv.Key); w.VarInt(kv.Value); }
        }
        public void Read(NetReader r)
        {
            Chips = r.VarInt(); In = r.Bool(); SeatTid = r.String(); SeatIdx = (int)r.VarInt(); Ban = (int)r.VarInt();
            int n = (int)r.VarInt();
            Held = new GdDict<string, long>();
            for (int i = 0; i < n; i++) { string k = r.String(); Held[k] = r.VarInt(); }
        }
        public bool Same(CasinoMeMsg o)
        {
            if (o.Chips != Chips || o.In != In || o.SeatTid != SeatTid || o.SeatIdx != SeatIdx || o.Ban != Ban || o.Held.Count != Held.Count)
                return false;
            foreach (var kv in Held)
                if (!o.Held.TryGetValue(kv.Key, out var v) || v != kv.Value)
                    return false;
            return true;
        }
    }

    /// <summary>casino.gd _c_result: a bet settled (the win effects; the wallet widget).</summary>
    public sealed class CasinoResultMsg : INetMessage
    {
        public string Tid = "";
        public int Pid;
        public long Stake, Pay;
        public void Write(NetWriter w) { w.String(Tid); w.VarInt(Pid); w.VarInt(Stake); w.VarInt(Pay); }
        public void Read(NetReader r) { Tid = r.String(); Pid = (int)r.VarInt(); Stake = r.VarInt(); Pay = r.VarInt(); }
    }

    /// <summary>blackjack.gd _c_state: the table (the hole card is -1 until Grandma turns it over).</summary>
    public sealed class BjStateWire : INetMessage
    {
        public Core.Casino.BjStateMsg S = new Core.Casino.BjStateMsg("bets", 0, new List<int>(), new List<Core.Casino.BjSeatRow>());
        public void Write(NetWriter w)
        {
            w.String(S.Ph); w.VarInt(S.T);
            w.VarInt(S.Dealer.Count); foreach (var c in S.Dealer) w.VarInt(c);
            w.VarInt(S.Seats.Count);
            foreach (var s in S.Seats)
            {
                w.String(s.Name); w.VarInt(s.Cards.Count); foreach (var c in s.Cards) w.VarInt(c);
                w.VarInt(s.Bet); w.VarInt(s.Pid); w.Bool(s.Done);
            }
        }
        public void Read(NetReader r)
        {
            string ph = r.String(); long t = r.VarInt();
            var d = new List<int>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) d.Add((int)r.VarInt());
            var seats = new List<Core.Casino.BjSeatRow>(); int m = (int)r.VarInt();
            for (int i = 0; i < m; i++)
            {
                string name = r.String(); var cs = new List<int>(); int k = (int)r.VarInt(); for (int j = 0; j < k; j++) cs.Add((int)r.VarInt());
                long bet = r.VarInt(), pid = r.VarInt(); bool done = r.Bool();
                seats.Add(new Core.Casino.BjSeatRow(name, cs, bet, pid, done));
            }
            S = new Core.Casino.BjStateMsg(ph, t, d, seats);
        }
    }

    /// <summary>poker.gd _c_state: the packed public state (PokerTable.Pack: no unshown hole card in it).</summary>
    public sealed class PkStateWire : INetMessage
    {
        public object?[] A = new object?[0];
        public void Write(NetWriter w)
        {
            w.VarInt(Convert.ToInt64(A[0])); w.VarInt((int)A[1]!); w.VarInt((int)A[2]! + 1); w.VarInt((int)A[3]! + 1); w.VarInt(Convert.ToInt64(A[4]));
            var b = (byte[])A[5]!; w.VarInt(b.Length); foreach (var x in b) w.Byte(x);
            var nums = (int[])A[6]!; w.VarInt(nums.Length); foreach (var x in nums) w.VarInt(x);
            var cards = (byte[])A[7]!; w.VarInt(cards.Length); foreach (var x in cards) w.Byte(x);
            var names = (string[])A[8]!; w.VarInt(names.Length); foreach (var x in names) w.String(x);
            var o = (int[])A[9]!; w.VarInt(o.Length); foreach (var x in o) w.VarInt(x);
            w.Float((float)(double)A[10]!);
            var r = (object?[])A[11]!;
            w.Bool(r.Length > 0);
            if (r.Length > 0)
            {
                w.String((string)r[0]!);
                var won = (int[])r[1]!; w.VarInt(won.Length); foreach (var x in won) w.VarInt(x);
            }
        }
        public void Read(NetReader r)
        {
            long h = r.VarInt(); int ph = (int)r.VarInt(), d = (int)r.VarInt() - 1, a = (int)r.VarInt() - 1; long pot = r.VarInt();
            var b = new byte[(int)r.VarInt()]; for (int i = 0; i < b.Length; i++) b[i] = r.Byte();
            var nums = new int[(int)r.VarInt()]; for (int i = 0; i < nums.Length; i++) nums[i] = (int)r.VarInt();
            var cards = new byte[(int)r.VarInt()]; for (int i = 0; i < cards.Length; i++) cards[i] = r.Byte();
            var names = new string[(int)r.VarInt()]; for (int i = 0; i < names.Length; i++) names[i] = r.String();
            var o = new int[(int)r.VarInt()]; for (int i = 0; i < o.Length; i++) o[i] = (int)r.VarInt();
            double t = r.Float();
            object?[] res = new object?[0];
            if (r.Bool())
            {
                string nm = r.String();
                var won = new int[(int)r.VarInt()]; for (int i = 0; i < won.Length; i++) won[i] = (int)r.VarInt();
                res = new object?[] { nm, won };
            }
            A = new object?[] { h, ph, d, a, pot, b, nums, cards, names, o, Math.Round(t, 1), res };
        }
    }

    /// <summary>poker.gd _c_hole: my own hole cards (to their owner only).</summary>
    public sealed class PkHoleMsg : INetMessage
    {
        public long H;
        public int I;
        public List<int> C = new List<int>();
        public void Write(NetWriter w) { w.VarInt(H); w.VarInt(I); w.VarInt(C.Count); foreach (var c in C) w.VarInt(c); }
        public void Read(NetReader r)
        {
            H = r.VarInt(); I = (int)r.VarInt();
            var c = new List<int>(); int n = (int)r.VarInt(); for (int k = 0; k < n; k++) c.Add((int)r.VarInt());
            C = c;
        }
    }
}
