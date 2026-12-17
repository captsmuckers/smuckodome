using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Artillery
{
    // ------------------------------------------------------------------ the 11 messages (game.gd:988-1145, card P4-ART-09)
    // MessageIds.Artillery block: 480 ctl, 481 pick, 482 fix, 483 lab, 484 level, 485 grid, 486 reset, 487 roster,
    // 488 events, 489 state, 490 chunks.

    /// <summary>game.gd:988-990 _s_ctl(dir, b, ap): a client's controls for its squad's turn (unreliable ordered).</summary>
    public sealed class ArtCtlMsg : INetMessage
    {
        public int Dir, B;
        public Vec2 Ap;
        public void Write(NetWriter w) { w.VarInt(Dir); w.VarInt(B); w.Float(Ap.X); w.Float(Ap.Y); }
        public void Read(NetReader r) { Dir = (int)r.VarInt(); B = (int)r.VarInt(); Ap = new Vec2(r.Float(), r.Float()); }
    }

    /// <summary>game.gd:1006-1008 _s_pick(w, fz): the weapon and the grenade fuse.</summary>
    public sealed class ArtPickMsg : INetMessage
    {
        public int W, Fz;
        public void Write(NetWriter w) { w.VarInt(W); w.VarInt(Fz); }
        public void Read(NetReader r) { W = (int)r.VarInt(); Fz = (int)r.VarInt(); }
    }

    static class ArtIo
    {
        public static void Ints(NetWriter w, IReadOnlyList<int> a)
        {
            w.VarInt(a.Count);
            foreach (int x in a) w.Int(x);
        }

        public static List<int> Ints(NetReader r)
        {
            int n = (int)r.VarInt();
            var o = new List<int>(n);
            for (int i = 0; i < n; i++) o.Add(r.Int());
            return o;
        }

        public static void Bytes(NetWriter w, byte[] b)
        {
            w.VarInt(b.Length);
            foreach (byte x in b) w.Byte(x);
        }

        public static byte[] Bytes(NetReader r)
        {
            int n = (int)r.VarInt();
            var b = new byte[n];
            for (int i = 0; i < n; i++) b[i] = r.Byte();
            return b;
        }

        public static void Floats(NetWriter w, float[] a)
        {
            w.VarInt(a.Length);
            foreach (float x in a) w.Float(x);
        }

        public static float[] Floats(NetReader r)
        {
            int n = (int)r.VarInt();
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = r.Float();
            return a;
        }

        public static byte[] Deflate(byte[] raw)
        {
            using var ms = new MemoryStream();
            using (var z = new DeflateStream(ms, CompressionLevel.Optimal, true))
                z.Write(raw, 0, raw.Length);
            return ms.ToArray();
        }

        public static byte[] Inflate(byte[] packed, int size)
        {
            var o = new byte[size];
            using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            int got = 0;
            while (got < size)
            {
                int n = z.Read(o, got, size - got);
                if (n <= 0) break;
                got += n;
            }
            return o;
        }
    }

    /// <summary>game.gd:1027-1034 _s_fix(cids): the chunks whose hashes differ after a turn.</summary>
    public sealed class ArtFixMsg : INetMessage
    {
        public List<int> Cids = new List<int>();
        public void Write(NetWriter w) => ArtIo.Ints(w, Cids);
        public void Read(NetReader r) => Cids = ArtIo.Ints(r);
    }

    /// <summary>game.gd:1057-1060 _s_lab(rep): an art_net client's report (loose dict, lab only).</summary>
    public sealed class ArtLabReportMsg : INetMessage
    {
        public GdDict<string, object?> Rep = new GdDict<string, object?>();
        public void Write(NetWriter w) => w.Var(Rep);
        public void Read(NetReader r) => Rep = r.Var() as GdDict<string, object?> ?? new GdDict<string, object?>();
    }

    /// <summary>game.gd:1101 _c_level({map, seed, squads}): generate the same island.</summary>
    public sealed class ArtLevelMsg : INetMessage
    {
        public string Map = "";
        public long Seed;
        public int Squads;
        public void Write(NetWriter w) { w.String(Map); w.VarInt(Seed); w.VarInt(Squads); }
        public void Read(NetReader r) { Map = r.String(); Seed = r.VarInt(); Squads = (int)r.VarInt(); }
    }

    /// <summary>terrain.gd:239-250 pack() / unpack(): the whole grid for a late joiner (_c_grid) or a practice restart
    /// (_c_reset). Godot deflates d and m (FileAccess.COMPRESSION_DEFLATE); here System.IO.Compression's deflate.</summary>
    public sealed class ArtGridMsg : INetMessage
    {
        public int W, H, Squads;
        public long Seq, Seed;
        public string Map = "";
        public byte[] D = Array.Empty<byte>(), M = Array.Empty<byte>();

        public static ArtGridMsg Pack(Terrain t) => new ArtGridMsg
        {
            W = t.W, H = t.H, Seq = t.Seq, Map = t.MapId, Seed = t.SeedN, Squads = t.Squads, D = ArtIo.Deflate(t.D), M = ArtIo.Deflate(t.M),
        };

        public Terrain Unpack()
        {
            var t = new Terrain();
            t.Setup(W, H);
            t.D = ArtIo.Inflate(D, W * H);
            t.M = ArtIo.Inflate(M, W * H);
            t.Seq = Seq;
            t.MapId = Map;
            t.SeedN = Seed;
            t.Squads = Squads;
            return t;
        }

        public void Write(NetWriter w)
        {
            w.VarInt(W); w.VarInt(H); w.VarInt(Seq); w.String(Map); w.VarInt(Seed); w.VarInt(Squads);
            ArtIo.Bytes(w, D);
            ArtIo.Bytes(w, M);
        }

        public void Read(NetReader r)
        {
            W = (int)r.VarInt(); H = (int)r.VarInt(); Seq = r.VarInt(); Map = r.String(); Seed = r.VarInt(); Squads = (int)r.VarInt();
            D = ArtIo.Bytes(r);
            M = ArtIo.Bytes(r);
        }
    }

    /// <summary>game.gd:1113 _c_reset(pack): practice starts over (a fresh island, no units, props or shots).</summary>
    public sealed class ArtResetMsg : INetMessage
    {
        public ArtGridMsg Grid = new ArtGridMsg();
        public void Write(NetWriter w) => Grid.Write(w);
        public void Read(NetReader r) => Grid.Read(r);
    }

    /// <summary>game.gd:1120 _c_roster(r): the squads, their colours, looks and units.</summary>
    public sealed class ArtRosterMsg : INetMessage
    {
        public List<ArtRosterSquad> Roster = new List<ArtRosterSquad>();

        public void Write(NetWriter w)
        {
            w.VarInt(Roster.Count);
            foreach (var s in Roster)
            {
                w.VarInt(s.Pid); w.String(s.Name); w.Color(s.Color); w.String(s.Look);
                w.VarInt(s.Units.Count);
                foreach (var (id, nm) in s.Units)
                {
                    w.VarInt(id);
                    w.String(nm);
                }
            }
        }

        public void Read(NetReader r)
        {
            Roster.Clear();
            int n = (int)r.VarInt();
            for (int k = 0; k < n; k++)
            {
                var s = new ArtRosterSquad { Pid = (int)r.VarInt(), Name = r.String(), Color = r.Color(), Look = r.String() };
                int u = (int)r.VarInt();
                for (int i = 0; i < u; i++)
                    s.Units.Add(((int)r.VarInt(), r.String()));
                Roster.Add(s);
            }
        }
    }

    /// <summary>game.gd:1126 _c_ev(ev): one ordered event ([tag, ...]: d/h/o/w/f/s/l/g/p/c/q/m), loose values.</summary>
    public sealed class ArtEventsMsg : INetMessage
    {
        public object?[] Ev = Array.Empty<object?>();
        public void Write(NetWriter w) => w.Var(new List<object?>(Ev));
        public void Read(NetReader r) => Ev = r.Var() is System.Collections.IList l ? ToArray(l) : Array.Empty<object?>();

        static object?[] ToArray(System.Collections.IList l)
        {
            var a = new object?[l.Count];
            for (int i = 0; i < l.Count; i++) a[i] = l[i];
            return a;
        }
    }

    /// <summary>game.gd:1132 _c_st(a, st): the 30 Hz state (Core ArtStatePacket, typed; unreliable ordered).</summary>
    public sealed class ArtStateMsg : INetMessage
    {
        public ArtStatePacket P = new ArtStatePacket();

        public void Write(NetWriter w)
        {
            ArtIo.Floats(w, P.Units); ArtIo.Floats(w, P.Shots); ArtIo.Floats(w, P.Props);
            w.String(P.Ph); w.Double(P.Tl); w.VarInt(P.Au);
            w.Float(P.Aim.X); w.Float(P.Aim.Y); w.Float(P.Ap.X); w.Float(P.Ap.Y);
            w.Double(P.Pw); w.VarInt(P.Wp); w.VarInt(P.Fz); w.Double(P.Wind); w.Double(P.Sea);
            w.VarInt(P.Rot); w.VarInt(P.Sdr); w.Bool(P.Sd); w.VarInt(P.Sh);
            ArtIo.Ints(w, P.Lk);
            w.Bool(P.Fd); w.VarInt(P.Pid); w.VarInt(P.Tn);
        }

        public void Read(NetReader r)
        {
            P = new ArtStatePacket
            {
                Units = ArtIo.Floats(r), Shots = ArtIo.Floats(r), Props = ArtIo.Floats(r),
                Ph = r.String(), Tl = r.Double(), Au = (int)r.VarInt(),
                Aim = new Vec2(r.Float(), r.Float()), Ap = new Vec2(r.Float(), r.Float()),
                Pw = r.Double(), Wp = (int)r.VarInt(), Fz = (int)r.VarInt(), Wind = r.Double(), Sea = r.Double(),
                Rot = (int)r.VarInt(), Sdr = (int)r.VarInt(), Sd = r.Bool(), Sh = (int)r.VarInt(),
            };
            P.Lk = ArtIo.Ints(r);
            P.Fd = r.Bool();
            P.Pid = (int)r.VarInt();
            P.Tn = (int)r.VarInt();
        }
    }

    /// <summary>game.gd:1138-1145 _c_chunks(cids, data, seq): the repaired chunks' bytes.</summary>
    public sealed class ArtChunksMsg : INetMessage
    {
        public List<int> Cids = new List<int>();
        public List<byte[]> Data = new List<byte[]>();
        public long Seq;

        public void Write(NetWriter w)
        {
            ArtIo.Ints(w, Cids);
            w.VarInt(Data.Count);
            foreach (var b in Data) ArtIo.Bytes(w, b);
            w.VarInt(Seq);
        }

        public void Read(NetReader r)
        {
            Cids = ArtIo.Ints(r);
            int n = (int)r.VarInt();
            Data = new List<byte[]>(n);
            for (int i = 0; i < n; i++) Data.Add(ArtIo.Bytes(r));
            Seq = r.VarInt();
        }
    }

    /// <summary>The send / receive half of game.gd:988-1145 and _welcome / server_start's _c_level (237-276).</summary>
    public sealed partial class ArtilleryMode
    {
        readonly List<IDisposable> _subs = new List<IDisposable>();
        public ArtilleryView? View;

        /// <summary>Section 7 item #2: the WIND / SEA / ROUND line as a rimmed HUD label (top left, under the chips).</summary>
        public override IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels() => new List<SmuckoDome.Game.UI.ModeHudPanel>
        {
            SmuckoDome.Game.UI.HudText.Line("art.wind", SmuckoDome.Game.UI.HudText.TopLeft(14, 44, 640, 28), () => View != null ? View.WindLine() : "", 20,
                () => View?.St != null && View.St.Sd ? new UnityEngine.Color(1f, 0.45f, 0.35f) : SmuckoDome.Game.UI.UiStyle.Cream, UnityEngine.TextAnchor.UpperLeft),
        };

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.Artillery;
            n.Register<ArtCtlMsg>(b);
            n.Register<ArtPickMsg>((ushort)(b + 1));
            n.Register<ArtFixMsg>((ushort)(b + 2));
            n.Register<ArtLabReportMsg>((ushort)(b + 3));
            n.Register<ArtLevelMsg>((ushort)(b + 4));
            n.Register<ArtGridMsg>((ushort)(b + 5));
            n.Register<ArtResetMsg>((ushort)(b + 6));
            n.Register<ArtRosterMsg>((ushort)(b + 7));
            n.Register<ArtEventsMsg>((ushort)(b + 8));
            n.Register<ArtStateMsg>((ushort)(b + 9));
            n.Register<ArtChunksMsg>((ushort)(b + 10));
            _subs.Add(n.OnServer<ArtCtlMsg>((pid, m) => { if (Game.IsServer && M.Started) M.TakeCtl(pid, m.Dir, m.B, m.Ap); }));
            _subs.Add(n.OnServer<ArtPickMsg>((pid, m) => { if (Game.IsServer && M.Started) M.TakePick(pid, m.W, m.Fz); }));
            _subs.Add(n.OnServer<ArtFixMsg>(OnFix));
            _subs.Add(n.OnServer<ArtLabReportMsg>((pid, m) => LabClientReport(pid, m.Rep)));
            _subs.Add(n.OnClient<ArtLevelMsg>(m => View?.OnLevel(m.Map, m.Seed, m.Squads)));
            _subs.Add(n.OnClient<ArtGridMsg>(m => View?.OnGrid(m)));
            _subs.Add(n.OnClient<ArtResetMsg>(m => { View?.ResetMatch(); View?.OnGrid(m.Grid); }));
            _subs.Add(n.OnClient<ArtRosterMsg>(m => View?.SetRoster(m.Roster)));
            _subs.Add(n.OnClient<ArtEventsMsg>(m => View?.OnEv(m.Ev, false)));
            _subs.Add(n.OnClient<ArtStateMsg>(m => View?.OnState(m.P)));
            _subs.Add(n.OnClient<ArtChunksMsg>(m => View?.OnChunks(m.Cids, m.Data, m.Seq)));
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            View?.Dispose();
            View = null;
        }

        /// <summary>game.gd:1076-1081 _audience: the connected peers but the host.</summary>
        static bool Others(int pid) => pid != 1;

        void OnFix(int pid, ArtFixMsg m)
        {
            if (!Game.IsServer || M.Terrain == null)
                return;
            var rep = M.FixReply(pid, m.Cids);
            if (rep is { } r)
                Game.Net.ToPeer(pid, new ArtChunksMsg { Cids = r.Cids, Data = r.Data, Seq = r.Seq }, Delivery.Reliable);
        }

        /// <summary>game.gd:259-270 _welcome: catch a peer up (the level, the roster).</summary>
        void Welcome(int pid)
        {
            if (pid == 1 || M.Terrain == null || !Game.IsServer)
                return;
            if (M.Terrain.Seq == 0)
                Game.Net.ToPeer(pid, new ArtLevelMsg { Map = M.Terrain.MapId, Seed = M.Terrain.SeedN, Squads = M.Terrain.Squads }, Delivery.Reliable);
            else
                Game.Net.ToPeer(pid, ArtGridMsg.Pack(M.Terrain), Delivery.Reliable);
            if (M.Started)
                Game.Net.ToPeer(pid, new ArtRosterMsg { Roster = M.Roster() }, Delivery.Reliable);
        }

        public override void OnPlayerSpawned(IPlayer p) => Welcome(p.PeerId);

        // IMatchHost: the view and the rpcs
        void Emit(object?[] ev)
        {
            View?.OnEv(ev, true);
            Game.Net.ToSome(Others, new ArtEventsMsg { Ev = ev }, Delivery.Reliable);
        }

        void SendStateNow()
        {
            var p = M.PackState();
            View?.OnState(p);
            Game.Net.ToSome(Others, new ArtStateMsg { P = p }, Delivery.UnreliableOrdered, 2);
        }

        void SendRoster()
        {
            var r = M.Roster();
            View?.SetRoster(r);
            Game.Net.ToSome(Others, new ArtRosterMsg { Roster = r }, Delivery.Reliable);
        }

        void SendReset()
        {
            if (View != null)
            {
                View.ResetMatch();
                View.SetTerrain(M.Terrain, true);
            }
            Game.Net.ToSome(Others, new ArtResetMsg { Grid = ArtGridMsg.Pack(M.Terrain) }, Delivery.Reliable);
        }

        void SendLevelToAll() =>
            Game.Net.ToSome(Others, new ArtLevelMsg { Map = M.Terrain.MapId, Seed = M.Terrain.SeedN, Squads = M.Terrain.Squads }, Delivery.Reliable);

        // the client's side: what its view sends (view.gd:1081-1133, the host's view calls Match directly)
        public void SendCtl(int dir, int b, Vec2 ap)
        {
            if (Game.IsServer)
                M.TakeCtl(Game.Net.MyId, dir, b, ap);
            else
                Game.Net.ToServer(new ArtCtlMsg { Dir = dir, B = b, Ap = ap }, Delivery.UnreliableOrdered, 1);
        }

        public void SendPick(int w, int fz)
        {
            if (Game.IsServer)
                M.TakePick(Game.Net.MyId, w, fz);
            else
                Game.Net.ToServer(new ArtPickMsg { W = w, Fz = fz }, Delivery.Reliable);
        }

        public void SendFix(List<int> cids) => Game.Net.ToServer(new ArtFixMsg { Cids = cids }, Delivery.Reliable);
        public void SendLabReport(GdDict<string, object?> rep) => Game.Net.ToServer(new ArtLabReportMsg { Rep = rep }, Delivery.Reliable);
    }
}
