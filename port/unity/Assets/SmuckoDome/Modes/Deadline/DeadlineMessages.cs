using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    // MessageIds.Deadline block (620-659), card P4-DL-43: 621 state (_c_state, unreliable ordered), 622 crowd (crowd.gd
    // _c_crowd, unreliable ordered), 623 sound (_c_sound), 624 sting (_c_sting), 625 ui (_c_ui), 626 private say
    // (_c_private), 627 mark (_c_mark), 628 earn (_c_earn), 629 shot (_c_shot), 630 spray, 631 laser, 632 fax, 633 nade,
    // 634 boom, 635 board, 636 refuse, 637 fired, 638 hurt, 639 fx (game.fx), 640 / 641 the labs' client report / go
    // (test-only: _lab_seed_rep, _lab_hc_rep / _lab_hc_go, gunfeel_lab _rep / _go). The seed is the shared LevelSeed
    // message (id 40), its method saying whether the perks are shuffled.

    static class DlW
    {
        public static void V(NetWriter w, Vec3 v) { w.Float(v.X); w.Float(v.Y); w.Float(v.Z); }
        public static Vec3 V(NetReader r) => new Vec3(r.Float(), r.Float(), r.Float());
    }

    /// <summary>game.gd:4454-4482 _broadcast -> _c_state (4 Hz): Core's <see cref="DlStateMsg"/>.</summary>
    public sealed class DlStateNetMsg : INetMessage
    {
        public DlStateMsg M = new DlStateMsg();

        static void Box(NetWriter w, DlBoxWire b) { w.VarInt(b.Spot); w.String(b.State); w.String(b.Item); w.VarInt(b.Owner); w.Float((float)b.T); }
        static DlBoxWire Box(NetReader r) => new DlBoxWire((int)r.VarInt(), r.String(), r.String(), (int)r.VarInt(), r.Float());

        public void Write(NetWriter w)
        {
            w.String(M.S); w.VarInt(M.R); w.Float((float)M.T); w.VarInt(M.Q);
            w.VarInt(M.B.Length); foreach (byte b in M.B) w.Byte(b);
            w.VarInt(M.D.Length); foreach (int x in M.D) w.VarInt(x);
            w.VarInt(M.P.Length); foreach (int x in M.P) w.Int(x);
            w.Bool(M.Pw);
            Box(w, M.Bx);
            w.Bool(M.Sx != null);
            if (M.Sx != null)
            {
                w.VarInt(M.Sx.Count);
                foreach (var b in M.Sx) Box(w, b);
            }
            w.String(M.Cp.State); w.VarInt(M.Cp.Owner); w.Float((float)M.Cp.T); w.VarInt(M.Cp.Slaps); w.String(M.Cp.W ?? "");
            w.VarInt(M.Tr.Count); foreach (var t in M.Tr) { w.String(t.State); w.Float((float)t.T); }
            w.VarInt(M.Dr.Count); foreach (var d in M.Dr) { w.VarInt(d.K); w.Float((float)d.X); w.Float((float)d.Z); w.VarInt(d.Fading); }
            w.Bool(M.Wet); w.Float((float)M.El); w.VarInt(M.Se);
            w.VarInt(M.Egg.Cards); w.Bool(M.Egg.Safe); w.Float((float)M.Egg.Upload); w.Bool(M.Egg.Done);
            w.Float((float)M.Fx.DoubleT); w.Float((float)M.Fx.PinkT); w.Float((float)M.Fx.SurplusT);
        }

        public void Read(NetReader r)
        {
            var m = new DlStateMsg { S = r.String(), R = (int)r.VarInt(), T = r.Float(), Q = (int)r.VarInt() };
            int n = (int)r.VarInt(); m.B = new byte[n]; for (int i = 0; i < n; i++) m.B[i] = r.Byte();
            n = (int)r.VarInt(); m.D = new int[n]; for (int i = 0; i < n; i++) m.D[i] = (int)r.VarInt();
            n = (int)r.VarInt(); m.P = new int[n]; for (int i = 0; i < n; i++) m.P[i] = r.Int();
            m.Pw = r.Bool();
            m.Bx = Box(r);
            if (r.Bool())
            {
                n = (int)r.VarInt();
                m.Sx = new List<DlBoxWire>();
                for (int i = 0; i < n; i++) m.Sx.Add(Box(r));
            }
            m.Cp = (r.String(), (int)r.VarInt(), r.Float(), (int)r.VarInt(), r.String());
            n = (int)r.VarInt(); for (int i = 0; i < n; i++) m.Tr.Add((r.String(), r.Float()));
            n = (int)r.VarInt(); for (int i = 0; i < n; i++) m.Dr.Add(((int)r.VarInt(), r.Float(), r.Float(), (int)r.VarInt()));
            m.Wet = r.Bool(); m.El = r.Float(); m.Se = (int)r.VarInt();
            m.Egg = ((int)r.VarInt(), r.Bool(), r.Float(), r.Bool());
            m.Fx = (r.Float(), r.Float(), r.Float());
            M = m;   // (a fresh object: the client keeps the last state it got)
        }
    }

    /// <summary>crowd.gd:483-526 the 10 Hz coworker packet (Core CrowdSim.Send's bytes).</summary>
    public sealed class DlCrowdMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(B.Length); foreach (byte b in B) w.Byte(b); }
        public void Read(NetReader r) { int n = (int)r.VarInt(); B = new byte[n]; for (int i = 0; i < n; i++) B[i] = r.Byte(); }
    }

    public sealed class DlSoundMsg : INetMessage
    {
        public string Ev = ""; public Vec3 Pos; public float Size = 1f, Pitch = 1f;
        public void Write(NetWriter w) { w.String(Ev); DlW.V(w, Pos); w.Float(Size); w.Float(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); Pos = DlW.V(r); Size = r.Float(); Pitch = r.Float(); }
    }

    public sealed class DlStingMsg : INetMessage
    {
        public string Name = ""; public Vec3 Pos; public float VolDb;
        public void Write(NetWriter w) { w.String(Name); DlW.V(w, Pos); w.Float(VolDb); }
        public void Read(NetReader r) { Name = r.String(); Pos = DlW.V(r); VolDb = r.Float(); }
    }

    public sealed class DlUiMsg : INetMessage
    {
        public string Ev = ""; public float Vol = 1f;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Vol); }
        public void Read(NetReader r) { Ev = r.String(); Vol = r.Float(); }
    }

    public sealed class DlPrivateSayMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    public sealed class DlMarkMsg : INetMessage
    {
        public int K;
        public void Write(NetWriter w) => w.VarInt(K);
        public void Read(NetReader r) => K = (int)r.VarInt();
    }

    public sealed class DlEarnMsg : INetMessage
    {
        public int N;
        public void Write(NetWriter w) => w.VarInt(N);
        public void Read(NetReader r) => N = (int)r.VarInt();
    }

    public sealed class DlShotMsg : INetMessage
    {
        public Vec3 From, To; public int Vis;
        public void Write(NetWriter w) { DlW.V(w, From); DlW.V(w, To); w.VarInt(Vis); }
        public void Read(NetReader r) { From = DlW.V(r); To = DlW.V(r); Vis = (int)r.VarInt(); }
    }

    public sealed class DlSprayMsg : INetMessage
    {
        public Vec3 Pos, Dir; public int Vis;
        public void Write(NetWriter w) { DlW.V(w, Pos); DlW.V(w, Dir); w.VarInt(Vis); }
        public void Read(NetReader r) { Pos = DlW.V(r); Dir = DlW.V(r); Vis = (int)r.VarInt(); }
    }

    public sealed class DlLaserMsg : INetMessage
    {
        public Vec3 From, To;
        public void Write(NetWriter w) { DlW.V(w, From); DlW.V(w, To); }
        public void Read(NetReader r) { From = DlW.V(r); To = DlW.V(r); }
    }

    public sealed class DlFaxMsg : INetMessage
    {
        public int Id, Owner; public Vec3 Dir; public float T;
        public void Write(NetWriter w) { w.VarInt(Id); w.VarInt(Owner); DlW.V(w, Dir); w.Float(T); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Owner = (int)r.VarInt(); Dir = DlW.V(r); T = r.Float(); }
    }

    public sealed class DlNadeMsg : INetMessage
    {
        public int Id; public Vec3 Pos, Vel; public string Kind = "";
        public void Write(NetWriter w) { w.VarInt(Id); DlW.V(w, Pos); DlW.V(w, Vel); w.String(Kind); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = DlW.V(r); Vel = DlW.V(r); Kind = r.String(); }
    }

    public sealed class DlBoomMsg : INetMessage
    {
        public int Id; public Vec3 Pos; public string Kind = "";
        public void Write(NetWriter w) { w.VarInt(Id); DlW.V(w, Pos); w.String(Kind); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = DlW.V(r); Kind = r.String(); }
    }

    public sealed class DlBoardMsg : INetMessage
    {
        public int W, K, Pid, Pay;
        public void Write(NetWriter w) { w.VarInt(W); w.VarInt(K); w.VarInt(Pid); w.VarInt(Pay); }
        public void Read(NetReader r) { W = (int)r.VarInt(); K = (int)r.VarInt(); Pid = (int)r.VarInt(); Pay = (int)r.VarInt(); }
    }

    public sealed class DlRefuseMsg : INetMessage
    {
        public int Why, Mag, Fired;
        public void Write(NetWriter w) { w.VarInt(Why); w.VarInt(Mag); w.VarInt(Fired); }
        public void Read(NetReader r) { Why = (int)r.VarInt(); Mag = (int)r.VarInt(); Fired = (int)r.VarInt(); }
    }

    public sealed class DlFiredMsg : INetMessage
    {
        public int N; public Vec3 To; public int Vis;
        public void Write(NetWriter w) { w.VarInt(N); DlW.V(w, To); w.VarInt(Vis); }
        public void Read(NetReader r) { N = (int)r.VarInt(); To = DlW.V(r); Vis = (int)r.VarInt(); }
    }

    public sealed class DlHurtMsg : INetMessage
    {
        public Vec3 From;
        public void Write(NetWriter w) => DlW.V(w, From);
        public void Read(NetReader r) => From = DlW.V(r);
    }

    public sealed class DlFxMsg : INetMessage
    {
        public string Kind = ""; public Vec3 Pos; public float Size = 1f;
        public void Write(NetWriter w) { w.String(Kind); DlW.V(w, Pos); w.Float(Size); }
        public void Read(NetReader r) { Kind = r.String(); Pos = DlW.V(r); Size = r.Float(); }
    }

    /// <summary>Test-only (labs): a client's report to the server, as key / number pairs plus a text.</summary>
    public sealed class DlLabRepMsg : INetMessage
    {
        public string Lab = "", Text = "";
        public Dictionary<string, double> V = new Dictionary<string, double>();
        public void Write(NetWriter w)
        {
            w.String(Lab); w.String(Text); w.VarInt(V.Count);
            foreach (var kv in V) { w.String(kv.Key); w.Double(kv.Value); }
        }
        public void Read(NetReader r)
        {
            Lab = r.String(); Text = r.String(); V = new Dictionary<string, double>();
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++) V[r.String()] = r.Double();
        }
    }

    /// <summary>Test-only (labs): the server tells a lab client what to do next (a step name and numbers).</summary>
    public sealed class DlLabGoMsg : INetMessage
    {
        public string Step = ""; public Vec3 A, B; public int K;
        public void Write(NetWriter w) { w.String(Step); DlW.V(w, A); DlW.V(w, B); w.VarInt(K); }
        public void Read(NetReader r) { Step = r.String(); A = DlW.V(r); B = DlW.V(r); K = (int)r.VarInt(); }
    }
}
