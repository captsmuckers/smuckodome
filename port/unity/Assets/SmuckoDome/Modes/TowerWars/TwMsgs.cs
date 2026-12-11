using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// Tower Wars' messages (PHASE4 6.3 "Messages"; MessageIds.Ltw 400-419, Tltw 420-439). The shared four (the player's
    /// requests up, the tell back down) sit at Ltw + 10..13 and both modes register them. The facade decodes every
    /// client message into one reused instance per type: handlers copy what they keep.
    /// </summary>
    public static class TwMsgIds
    {
        public const ushort LtwSetup = MessageIds.Ltw + 1, LtwGrid = MessageIds.Ltw + 2, LtwState = MessageIds.Ltw + 3, LtwCreeps = MessageIds.Ltw + 4;
        public const ushort Pick = MessageIds.Ltw + 10, Req = MessageIds.Ltw + 11, ReqMany = MessageIds.Ltw + 12, Tell = MessageIds.Ltw + 13;
        public const ushort TltwCreeps = MessageIds.Tltw + 1, TltwDead = MessageIds.Tltw + 2, TltwState = MessageIds.Tltw + 3, TltwText = MessageIds.Tltw + 4,
            TltwProps = MessageIds.Tltw + 5;

        public static void RegisterShared(INetFacade n)
        {
            n.Register<TwPickMsg>(Pick);
            n.Register<TwReqMsg>(Req);
            n.Register<TwReqManyMsg>(ReqMany);
            n.Register<TwTellMsg>(Tell);
        }

        public static void WriteBytes(NetWriter w, byte[] b)
        {
            w.VarInt(b.Length);
            foreach (var x in b)
                w.Byte(x);
        }

        public static byte[] ReadBytes(NetReader r)
        {
            var b = new byte[(int)r.VarInt()];
            for (int i = 0; i < b.Length; i++)
                b[i] = r.Byte();
            return b;
        }
    }

    /// <summary>_s_pick(r): my race on the pick card (Races.Random = RANDOM).</summary>
    public sealed class TwPickMsg : INetMessage
    {
        public int R;
        public void Write(NetWriter w) => w.VarInt(R);
        public void Read(NetReader r) => R = (int)r.VarInt();
    }

    /// <summary>_s_req(a, arg): one order from the command card (build / upgrade / sell / research / send ...).</summary>
    public sealed class TwReqMsg : INetMessage
    {
        public int A, Arg;
        public void Write(NetWriter w) { w.VarInt(A); w.VarInt(Arg); }
        public void Read(NetReader r) { A = (int)r.VarInt(); Arg = (int)r.VarInt(); }
    }

    /// <summary>_s_req_many(a, cells): a group order (upgrade / sell every selected gadget).</summary>
    public sealed class TwReqManyMsg : INetMessage
    {
        public int A;
        public int[] Cells = Array.Empty<int>();
        public void Write(NetWriter w) { w.VarInt(A); w.VarInt(Cells.Length); foreach (var c in Cells) w.VarInt(c); }
        public void Read(NetReader r)
        {
            A = (int)r.VarInt();
            var c = new int[(int)r.VarInt()];
            for (int i = 0; i < c.Length; i++)
                c[i] = (int)r.VarInt();
            Cells = c;
        }
    }

    /// <summary>_c_tell(text): why an order was refused, or a note, on the HUD's flash line (the Tower Wars HUD is the one
    /// place the owner allows on-screen words: the RTS card).</summary>
    public sealed class TwTellMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>LTW _c_setup(n): the yard count (every peer builds the yards).</summary>
    public sealed class LtwSetupMsg : INetMessage
    {
        public int N;
        public void Write(NetWriter w) => w.VarInt(N);
        public void Read(NetReader r) => N = (int)r.VarInt();
    }

    /// <summary>LTW _c_grid(i, kinds, lvls | busy &lt;&lt; 4): one yard's gadget grid, reliable, when it changes. Kinds empty =
    /// unchanged (a level / busy change only).</summary>
    public sealed class LtwGridMsg : INetMessage
    {
        public int I;
        public byte[] Kinds = Array.Empty<byte>(), Lvls = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(I); TwMsgIds.WriteBytes(w, Kinds); TwMsgIds.WriteBytes(w, Lvls); }
        public void Read(NetReader r) { I = (int)r.VarInt(); Kinds = TwMsgIds.ReadBytes(r); Lvls = TwMsgIds.ReadBytes(r); }
    }

    /// <summary>One yard's row of LTW _shared_state (line_tower_wars.gd:2070-2106).</summary>
    public sealed class LtwRow
    {
        public long Pid;
        public string Name = "";
        public long Lives;
        public bool Alive;
        public long Gold, Income;
        public int Target, PathLen10;
        /// <summary>stock per kind, refill % per kind, research per slot, research s left per slot, gadget count, race + 1.</summary>
        public byte[] Pk = Array.Empty<byte>();
        /// <summary>Pests coming at this yard per kind (queue + rush queue + walking).</summary>
        public byte[] Coming = Array.Empty<byte>();
    }

    /// <summary>LTW _c_state(d): every yard's row, the income clock, the match clock, rush hour, the pick's seconds left.
    /// Unreliable-ordered, 4 a second.</summary>
    public sealed class LtwStateMsg : INetMessage
    {
        public int N, It, El, Pick = -1;
        public bool Rush;
        public List<LtwRow> L = new List<LtwRow>();
        public void Write(NetWriter w)
        {
            w.VarInt(N); w.VarInt(It); w.VarInt(El); w.VarInt(Pick); w.Bool(Rush);
            w.VarInt(L.Count);
            foreach (var r in L)
            {
                w.VarInt(r.Pid); w.String(r.Name); w.VarInt(r.Lives); w.Bool(r.Alive); w.VarInt(r.Gold); w.VarInt(r.Income);
                w.VarInt(r.Target); w.VarInt(r.PathLen10); TwMsgIds.WriteBytes(w, r.Pk); TwMsgIds.WriteBytes(w, r.Coming);
            }
        }
        public void Read(NetReader rd)
        {
            N = (int)rd.VarInt(); It = (int)rd.VarInt(); El = (int)rd.VarInt(); Pick = (int)rd.VarInt(); Rush = rd.Bool();
            int n = (int)rd.VarInt();
            var l = new List<LtwRow>(n);
            for (int i = 0; i < n; i++)
                l.Add(new LtwRow
                {
                    Pid = rd.VarInt(), Name = rd.String(), Lives = rd.VarInt(), Alive = rd.Bool(), Gold = rd.VarInt(), Income = rd.VarInt(),
                    Target = (int)rd.VarInt(), PathLen10 = (int)rd.VarInt(), Pk = TwMsgIds.ReadBytes(rd), Coming = TwMsgIds.ReadBytes(rd),
                });
            L = l;
        }
    }

    /// <summary>LTW _c_creeps(buf): every pest (u16 id, u8 lane, u8 kind, s16 x, s16 z in cm, u8 hp, u8 flags) then the shots
    /// (u16 n, 4 bytes each: lane, cell, u16 pest id). Unreliable, 10 a second.</summary>
    public sealed class LtwCreepsMsg : INetMessage
    {
        public byte[] Buf = Array.Empty<byte>();
        public void Write(NetWriter w) => TwMsgIds.WriteBytes(w, Buf);
        public void Read(NetReader r) => Buf = TwMsgIds.ReadBytes(r);
    }

    /// <summary>TLTW _c_creeps(data, shots): 10 bytes a pest (u16 id, u8 kind | sender team &lt;&lt; 4, u8 hp, s16 x, s16 z in
    /// 1/20 m, u8 height, u8 flags) and the shots as int pairs (tower key | kind &lt;&lt; 12, pest id). 8 a second,
    /// chunked under STATE_MAX.</summary>
    public sealed class TltwCreepsMsg : INetMessage
    {
        public byte[] Data = Array.Empty<byte>();
        public int[] Shots = Array.Empty<int>();
        public void Write(NetWriter w) { TwMsgIds.WriteBytes(w, Data); w.VarInt(Shots.Length); foreach (var x in Shots) w.VarInt(x); }
        public void Read(NetReader r)
        {
            Data = TwMsgIds.ReadBytes(r);
            var s = new int[(int)r.VarInt()];
            for (int i = 0; i < s.Length; i++)
                s[i] = (int)r.VarInt();
            Shots = s;
        }
    }

    /// <summary>TLTW _c_dead(ids): pests gone this step (id | leaked &lt;&lt; 16), reliable.</summary>
    public sealed class TltwDeadMsg : INetMessage
    {
        public int[] Ids = Array.Empty<int>();
        public void Write(NetWriter w) { w.VarInt(Ids.Length); foreach (var x in Ids) w.VarInt(x); }
        public void Read(NetReader r)
        {
            var s = new int[(int)r.VarInt()];
            for (int i = 0; i < s.Length; i++)
                s[i] = (int)r.VarInt();
            Ids = s;
        }
    }

    /// <summary>TLTW _c_state for one peer (team_line_tower_wars.gd:3864-3884 _peer_state): my yard's record only, every
    /// yard as 5 ints (L, pid, pests, queued | race+1 &lt;&lt; 20, income), each team as 9 ints (flamingos, max, pressure,
    /// flamingos bought, HOA fund x3, income, pests), the clocks. Unreliable, 4 a second.</summary>
    public sealed class TltwStateMsg : INetMessage
    {
        public bool HasMe;
        public long MeGold, MeInc;
        public int MeKit, MeL, MeRace;
        public byte[] MeStock = Array.Empty<byte>(), MeRefill = Array.Empty<byte>(), MeRes = Array.Empty<byte>();
        public int[] MeResLeft = Array.Empty<int>();
        public int[] Ln = Array.Empty<int>(), Team = Array.Empty<int>(), Unl = Array.Empty<int>();
        public int Ts, IncT, PartyUnl, WaveT, WaveN, El, Pick = -1;
        public bool Party;
        public void Write(NetWriter w)
        {
            w.Bool(HasMe);
            if (HasMe)
            {
                w.VarInt(MeGold); w.VarInt(MeInc); w.VarInt(MeKit); w.VarInt(MeL); w.VarInt(MeRace);
                TwMsgIds.WriteBytes(w, MeStock); TwMsgIds.WriteBytes(w, MeRefill); TwMsgIds.WriteBytes(w, MeRes);
                Ints(w, MeResLeft);
            }
            Ints(w, Ln); Ints(w, Team); Ints(w, Unl);
            w.VarInt(Ts); w.VarInt(IncT); w.VarInt(PartyUnl); w.VarInt(WaveT); w.VarInt(WaveN); w.VarInt(El); w.VarInt(Pick); w.Bool(Party);
        }
        public void Read(NetReader r)
        {
            HasMe = r.Bool();
            if (HasMe)
            {
                MeGold = r.VarInt(); MeInc = r.VarInt(); MeKit = (int)r.VarInt(); MeL = (int)r.VarInt(); MeRace = (int)r.VarInt();
                MeStock = TwMsgIds.ReadBytes(r); MeRefill = TwMsgIds.ReadBytes(r); MeRes = TwMsgIds.ReadBytes(r);
                MeResLeft = Ints(r);
            }
            Ln = Ints(r); Team = Ints(r); Unl = Ints(r);
            Ts = (int)r.VarInt(); IncT = (int)r.VarInt(); PartyUnl = (int)r.VarInt(); WaveT = (int)r.VarInt(); WaveN = (int)r.VarInt(); El = (int)r.VarInt();
            Pick = (int)r.VarInt(); Party = r.Bool();
        }
        public static void Ints(NetWriter w, int[] a) { w.VarInt(a.Length); foreach (var x in a) w.VarInt(x); }
        public static int[] Ints(NetReader r)
        {
            var a = new int[(int)r.VarInt()];
            for (int i = 0; i < a.Length; i++)
                a[i] = (int)r.VarInt();
            return a;
        }
    }

    /// <summary>TLTW _c_text: yard names, each yard's send log, the feed. Reliable, only when it changed (at most once a
    /// second).</summary>
    public sealed class TltwTextMsg : INetMessage
    {
        public List<(int L, string Name)> Names = new List<(int, string)>();
        public List<(int L, string[] Log)> Logs = new List<(int, string[])>();
        public List<(int T, string Line)> Feed = new List<(int, string)>();
        public void Write(NetWriter w)
        {
            w.VarInt(Names.Count); foreach (var (l, n) in Names) { w.VarInt(l); w.String(n); }
            w.VarInt(Logs.Count); foreach (var (l, g) in Logs) { w.VarInt(l); w.VarInt(g.Length); foreach (var x in g) w.String(x); }
            w.VarInt(Feed.Count); foreach (var (t, x) in Feed) { w.VarInt(t); w.String(x); }
        }
        public void Read(NetReader r)
        {
            var names = new List<(int, string)>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) names.Add(((int)r.VarInt(), r.String()));
            var logs = new List<(int, string[])>(); n = (int)r.VarInt();
            for (int i = 0; i < n; i++) { int l = (int)r.VarInt(); var g = new string[(int)r.VarInt()]; for (int k = 0; k < g.Length; k++) g[k] = r.String(); logs.Add((l, g)); }
            var feed = new List<(int, string)>(); n = (int)r.VarInt(); for (int i = 0; i < n; i++) feed.Add(((int)r.VarInt(), r.String()));
            Names = names; Logs = logs; Feed = feed;
        }
    }
}
