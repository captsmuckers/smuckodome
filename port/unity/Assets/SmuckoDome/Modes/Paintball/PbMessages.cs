using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// paintball.gd's rpcs (card P4-PB-15), block <see cref="SmuckoDome.Net.MessageIds.Paintball"/> (320): 321 _c_map,
    /// 322 _c_state (unreliable, Core's packed bytes), 323 _c_board, 324 _c_feed, 325 _c_hm, 326 _c_hurt, 327 _c_rev,
    /// 328 _c_tr (unreliable, packed tracers), 329 _c_wash, 330 _c_clear, 331 _c_refuse, 332 _lab_heard (labs).
    /// </summary>
    static class PbWire
    {
        public static void V(NetWriter w, Vec3 v) { w.Float(v.X); w.Float(v.Y); w.Float(v.Z); }
        public static Vec3 V(NetReader r) => new Vec3(r.Float(), r.Float(), r.Float());

        public static void Bytes(NetWriter w, byte[] b)
        {
            w.VarInt(b.Length);
            foreach (var x in b) w.Byte(x);
        }

        public static byte[] Bytes(NetReader r)
        {
            int n = (int)r.VarInt();
            var b = new byte[n];
            for (int i = 0; i < n; i++) b[i] = r.Byte();
            return b;
        }
    }

    public sealed class PbMapMsg : INetMessage
    {
        public string Id = "";
        public void Write(NetWriter w) => w.String(Id);
        public void Read(NetReader r) => Id = r.String();
    }

    /// <summary>_c_state / _c_board / _c_tr: Core's packed bytes (PaintballCodec).</summary>
    public sealed class PbStateMsg : INetMessage
    {
        public byte[] B = new byte[0];
        public void Write(NetWriter w) => PbWire.Bytes(w, B);
        public void Read(NetReader r) => B = PbWire.Bytes(r);
    }

    public sealed class PbBoardMsg : INetMessage
    {
        public byte[] B = new byte[0];
        public void Write(NetWriter w) => PbWire.Bytes(w, B);
        public void Read(NetReader r) => B = PbWire.Bytes(r);
    }

    public sealed class PbTracersMsg : INetMessage
    {
        public byte[] B = new byte[0];
        public void Write(NetWriter w) => PbWire.Bytes(w, B);
        public void Read(NetReader r) => B = PbWire.Bytes(r);
    }

    public sealed class PbFeedMsg : INetMessage
    {
        public int By, Pid, Bw, Kt, Vt;
        public bool Head;
        public void Write(NetWriter w) { w.VarInt(By); w.VarInt(Pid); w.VarInt(Bw); w.Bool(Head); w.VarInt(Kt); w.VarInt(Vt); }
        public void Read(NetReader r) { By = (int)r.VarInt(); Pid = (int)r.VarInt(); Bw = (int)r.VarInt(); Head = r.Bool(); Kt = (int)r.VarInt(); Vt = (int)r.VarInt(); }
    }

    public sealed class PbHitMarkMsg : INetMessage
    {
        public int Dmg, Fl;
        public Vec3 At;
        public void Write(NetWriter w) { w.VarInt(Dmg); w.VarInt(Fl); PbWire.V(w, At); }
        public void Read(NetReader r) { Dmg = (int)r.VarInt(); Fl = (int)r.VarInt(); At = PbWire.V(r); }
    }

    public sealed class PbHurtMsg : INetMessage
    {
        public Vec3 From;
        public int Dmg;
        public void Write(NetWriter w) { PbWire.V(w, From); w.VarInt(Dmg); }
        public void Read(NetReader r) { From = PbWire.V(r); Dmg = (int)r.VarInt(); }
    }

    public sealed class PbRevMsg : INetMessage
    {
        public double Dir;
        public void Write(NetWriter w) => w.Double(Dir);
        public void Read(NetReader r) => Dir = r.Double();
    }

    public sealed class PbWashMsg : INetMessage
    {
        public int Eid;
        public void Write(NetWriter w) => w.VarInt(Eid);
        public void Read(NetReader r) => Eid = (int)r.VarInt();
    }

    public sealed class PbClearMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    public sealed class PbRefuseMsg : INetMessage
    {
        public int Why, Mag, Fired, Res;
        public void Write(NetWriter w) { w.VarInt(Why); w.VarInt(Mag); w.VarInt(Fired); w.VarInt(Res); }
        public void Read(NetReader r) { Why = (int)r.VarInt(); Mag = (int)r.VarInt(); Fired = (int)r.VarInt(); Res = (int)r.VarInt(); }
    }

    /// <summary>paintball_sfx_net: the --join client's sound tally (event -&gt; count), labs only.</summary>
    public sealed class PbLabHeardMsg : INetMessage
    {
        public string Tally = "";
        public void Write(NetWriter w) => w.String(Tally);
        public void Read(NetReader r) => Tally = r.String();
    }
}
