using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Sentai
{
    // MessageIds.Sentai block (860): 861 state (_c_st), 862 caption (_c_cap), 863 sound (_c_snd), 864 fx (_c_fx), 865 the
    // flattened buildings (_c_flat_all), 866 a lab client's report. (_c_seed is the shared LevelSeed message, id 40.)

    static class SenWire
    {
        public static void V(NetWriter w, Vec3 v) { w.Float(v.X); w.Float(v.Y); w.Float(v.Z); }
        public static Vec3 V(NetReader r) => new Vec3(r.Float(), r.Float(), r.Float());
        public static void C(NetWriter w, Rgba c) { w.Float(c.R); w.Float(c.G); w.Float(c.B); w.Float(c.A); }
        public static Rgba C(NetReader r) => new Rgba(r.Float(), r.Float(), r.Float(), r.Float());
        public static void D(NetWriter w, double d) => w.Float((float)d);
        public static double D(NetReader r) => r.Float();
    }

    /// <summary>game.gd:2599-2644 _send_state -> _c_st (15 Hz, unreliable ordered): Core's <see cref="SentaiStateMsg"/>.</summary>
    public sealed class SentaiStMsg : INetMessage
    {
        public SentaiStateMsg M = new SentaiStateMsg();

        public void Write(NetWriter w)
        {
            w.VarInt(M.K.Count);
            foreach (var k in M.K)
            {
                w.VarInt(k.Pid); w.VarInt(k.St); SenWire.D(w, k.HpShare); SenWire.D(w, k.Grow); SenWire.D(w, k.Yaw); w.VarInt(k.Sw); w.VarInt(k.Br);
                w.String(k.Name); w.VarInt(k.Sl); SenWire.D(w, k.T); w.VarInt(k.Nm); w.VarInt(k.Form); w.VarInt(k.Wind); SenWire.D(w, k.WindP);
                SenWire.D(w, k.BeamA); w.Bool(k.Air); w.VarInt(k.Phase); w.VarInt(k.Sq);
            }
            w.VarInt(M.S.Count);
            foreach (var q in M.S)
            {
                w.VarInt(q.St); SenWire.D(w, q.HpShare); SenWire.V(w, q.Pos); SenWire.D(w, q.Face); SenWire.D(w, q.Lean);
                w.VarInt(q.Slots.Count); foreach (int x in q.Slots) w.VarInt(x);
                w.VarInt(q.Pcs.Count); foreach (int x in q.Pcs) w.VarInt(x);
                w.VarInt(q.Blk.Count); foreach (bool x in q.Blk) w.Bool(x);
                w.VarInt(q.Open);
                w.VarInt(q.Pips.Count); foreach (var p in q.Pips) { w.VarInt(p.Pid); w.String(p.Color); w.Bool(p.In); }
                SenWire.D(w, q.T); SenWire.D(w, q.Walk); w.VarInt(q.Sup); SenWire.D(w, q.SupP); SenWire.D(w, q.Gauge); SenWire.D(w, q.BustT);
                SenWire.D(w, q.SinceParry); SenWire.D(w, q.Fwd);
            }
            w.VarInt(M.H.Count);
            foreach (var kv in M.H)
            {
                var h = kv.Value;
                w.VarInt(kv.Key); w.VarInt(h.Sq); w.VarInt(h.Ci); w.Bool(h.Armed); w.Bool(h.Max); w.VarInt(h.Mv); w.VarInt(h.MvN); SenWire.D(w, h.Charge); w.Bool(h.Inv);
            }
            SenWire.D(w, M.Ct); SenWire.D(w, M.Tg); SenWire.D(w, M.Rt); SenWire.D(w, M.Bt); w.String(M.Ph); w.Bool(M.Bn);
        }

        public void Read(NetReader r)
        {
            M = new SentaiStateMsg();   // (the net layer reuses message instances; a client keeps the last state it got)
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++)
                M.K.Add(new SentaiKaijuRow
                {
                    Pid = (int)r.VarInt(), St = (int)r.VarInt(), HpShare = SenWire.D(r), Grow = SenWire.D(r), Yaw = SenWire.D(r), Sw = (int)r.VarInt(), Br = (int)r.VarInt(),
                    Name = r.String(), Sl = (int)r.VarInt(), T = SenWire.D(r), Nm = (int)r.VarInt(), Form = (int)r.VarInt(), Wind = (int)r.VarInt(), WindP = SenWire.D(r),
                    BeamA = SenWire.D(r), Air = r.Bool(), Phase = (int)r.VarInt(), Sq = (int)r.VarInt(),
                });
            n = (int)r.VarInt();
            for (int i = 0; i < n; i++)
            {
                var q = new SentaiSquadRow { St = (int)r.VarInt(), HpShare = SenWire.D(r), Pos = SenWire.V(r), Face = SenWire.D(r), Lean = SenWire.D(r) };
                int m = (int)r.VarInt(); for (int j = 0; j < m; j++) q.Slots.Add((int)r.VarInt());
                m = (int)r.VarInt(); for (int j = 0; j < m; j++) q.Pcs.Add((int)r.VarInt());
                m = (int)r.VarInt(); for (int j = 0; j < m; j++) q.Blk.Add(r.Bool());
                q.Open = (int)r.VarInt();
                m = (int)r.VarInt(); for (int j = 0; j < m; j++) q.Pips.Add(((int)r.VarInt(), r.String(), r.Bool()));
                q.T = SenWire.D(r); q.Walk = SenWire.D(r); q.Sup = (int)r.VarInt(); q.SupP = SenWire.D(r); q.Gauge = SenWire.D(r); q.BustT = SenWire.D(r);
                q.SinceParry = SenWire.D(r); q.Fwd = SenWire.D(r);
                M.S.Add(q);
            }
            n = (int)r.VarInt();
            for (int i = 0; i < n; i++)
            {
                int pid = (int)r.VarInt();
                M.H[pid] = new SentaiHeroRow { Sq = (int)r.VarInt(), Ci = (int)r.VarInt(), Armed = r.Bool(), Max = r.Bool(), Mv = (int)r.VarInt(), MvN = (int)r.VarInt(),
                    Charge = SenWire.D(r), Inv = r.Bool() };
            }
            M.Ct = SenWire.D(r); M.Tg = SenWire.D(r); M.Rt = SenWire.D(r); M.Bt = SenWire.D(r); M.Ph = r.String(); M.Bn = r.Bool();
        }
    }

    /// <summary>game.gd:2732 _c_cap(text, sub, colour, vo): a telop on every screen.</summary>
    public sealed class SentaiCapMsg : INetMessage
    {
        public string Text = "", Sub = "", Vo = "";
        public Rgba Color;
        public void Write(NetWriter w) { w.String(Text); w.String(Sub); SenWire.C(w, Color); w.String(Vo); }
        public void Read(NetReader r) { Text = r.String(); Sub = r.String(); Color = SenWire.C(r); Vo = r.String(); }
    }

    /// <summary>game.gd:2751 _c_snd(ev, at, size, pitch, ui).</summary>
    public sealed class SentaiSndMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 At;
        public float Size = 1f, Pitch = 1f;
        public bool Ui;
        public void Write(NetWriter w) { w.String(Ev); SenWire.V(w, At); w.Float(Size); w.Float(Pitch); w.Bool(Ui); }
        public void Read(NetReader r) { Ev = r.String(); At = SenWire.V(r); Size = r.Float(); Pitch = r.Float(); Ui = r.Bool(); }
    }

    /// <summary>game.gd:2768 _c_fx(kind, a, b, colour, size, word).</summary>
    public sealed class SentaiFxMsg : INetMessage
    {
        public string Kind = "", Word = "";
        public Vec3 A, B;
        public Rgba Color;
        public float Size = 1f;
        public void Write(NetWriter w) { w.String(Kind); SenWire.V(w, A); SenWire.V(w, B); SenWire.C(w, Color); w.Float(Size); w.String(Word); }
        public void Read(NetReader r) { Kind = r.String(); A = SenWire.V(r); B = SenWire.V(r); Color = SenWire.C(r); Size = r.Float(); Word = r.String(); }
    }

    /// <summary>game.gd:2781 _c_flat_all(list): every flattened building (reliable; late joiners too).</summary>
    public sealed class SentaiFlatMsg : INetMessage
    {
        public List<int> Ids = new List<int>();
        public void Write(NetWriter w) { w.VarInt(Ids.Count); foreach (int i in Ids) w.VarInt(i); }
        public void Read(NetReader r) { Ids = new List<int>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) Ids.Add((int)r.VarInt()); }
    }

    /// <summary>A lab client's report (game.gd:3247-3256 _lab_seed_rep / _s_net_report).</summary>
    public sealed class SentaiLabRepMsg : INetMessage
    {
        public string Json = "";
        public void Write(NetWriter w) => w.String(Json);
        public void Read(NetReader r) => Json = r.String();
    }
}
