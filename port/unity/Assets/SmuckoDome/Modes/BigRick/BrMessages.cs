using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd's rpcs (card P4-BR-16), block <see cref="SmuckoDome.Net.MessageIds.BigRick"/> (500):
    /// 501 _c_status (the boss bar numbers, only when they change, at most 5 a second), 502 _c_decal (a ground mark),
    /// 503 _c_sound (a stock sound at a point), 504 _c_sfx (one of Rick's own lines, with its stock fallback),
    /// 505 the small effects (_c_clear / _c_jiggle / _c_hop / _c_shake). Godot sends each from _fx_all: the host runs its
    /// own copy, then every client in the audience.
    /// </summary>
    static class BrWire
    {
        public static void V(NetWriter w, Vec3 v) { w.Float(v.X); w.Float(v.Y); w.Float(v.Z); }
        public static Vec3 V(NetReader r) => new Vec3(r.Float(), r.Float(), r.Float());
    }

    /// <summary>game.gd:1484-1495 _send_status's dictionary. Rent: the eid of the invisible prop Rick's body follows on a
    /// client (Godot's clients find it by its "rick" data; Unity's props don't carry that, so the status names it).</summary>
    public sealed class BrStatusMsg : INetMessage
    {
        public double Aw;
        public int C;
        public string Ph = "";
        public int El;
        public List<int> Dn = new List<int>();
        public int Ag;
        public string St = "";
        public double Wb;
        public int Held, Eat;
        public int[] Hb = { 0, 0 };
        public bool[] Pu = { false, false };
        public double[] Pr = { 0.0, 0.0 };
        public bool Kg, Fin, Won;
        public int Rent;

        public void Write(NetWriter w)
        {
            w.Double(Aw); w.VarInt(C); w.String(Ph); w.VarInt(El);
            w.VarInt(Dn.Count); foreach (int d in Dn) w.VarInt(d);
            w.VarInt(Ag); w.String(St); w.Double(Wb); w.VarInt(Held); w.VarInt(Eat);
            for (int i = 0; i < 2; i++) { w.VarInt(Hb[i]); w.Bool(Pu[i]); w.Double(Pr[i]); }
            w.Bool(Kg); w.Bool(Fin); w.Bool(Won); w.VarInt(Rent);
        }

        public void Read(NetReader r)
        {
            Aw = r.Double(); C = (int)r.VarInt(); Ph = r.String(); El = (int)r.VarInt();
            Dn = new List<int>(); int n = (int)r.VarInt(); for (int i = 0; i < n; i++) Dn.Add((int)r.VarInt());
            Ag = (int)r.VarInt(); St = r.String(); Wb = r.Double(); Held = (int)r.VarInt(); Eat = (int)r.VarInt();
            Hb = new int[2]; Pu = new bool[2]; Pr = new double[2];
            for (int i = 0; i < 2; i++) { Hb[i] = (int)r.VarInt(); Pu[i] = r.Bool(); Pr[i] = r.Double(); }
            Kg = r.Bool(); Fin = r.Bool(); Won = r.Bool(); Rent = (int)r.VarInt();
        }

        /// <summary>(the "only when they change" test: d == _status_last)</summary>
        public string Key() => GdFormat.F("%s|%d|%s|%d|%s|%d|%s|%s|%d|%d|%d,%d|%s,%s|%s,%s|%s%s%s|%d", Aw, (long)C, Ph, (long)El, string.Join(",", Dn), (long)Ag, St, Wb,
            (long)Held, (long)Eat, (long)Hb[0], (long)Hb[1], Pu[0], Pu[1], Pr[0], Pr[1], Kg, Fin, Won, (long)Rent);
    }

    /// <summary>game.gd:1513-1515 _c_decal: kind, centre, yaw, size a, size b, seconds.</summary>
    public sealed class BrDecalMsg : INetMessage
    {
        public string K = "";
        public Vec3 P;
        public double Yaw, A, B, T;
        public void Write(NetWriter w) { w.String(K); BrWire.V(w, P); w.Double(Yaw); w.Double(A); w.Double(B); w.Double(T); }
        public void Read(NetReader r) { K = r.String(); P = BrWire.V(r); Yaw = r.Double(); A = r.Double(); B = r.Double(); T = r.Double(); }
    }

    /// <summary>game.gd:1518-1520 _c_sound: a stock event at a point.</summary>
    public sealed class BrSoundMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 P;
        public double Size, Pitch;
        public void Write(NetWriter w) { w.String(Ev); BrWire.V(w, P); w.Double(Size); w.Double(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); P = BrWire.V(r); Size = r.Double(); Pitch = r.Double(); }
    }

    /// <summary>game.gd:1529-1553 _c_sfx: one of Rick's own .ogg lines (VOICE), else the stock fallback.</summary>
    public sealed class BrSfxMsg : INetMessage
    {
        public string Name = "", Fallback = "";
        public Vec3 P;
        public double Pitch, FbPitch;
        public void Write(NetWriter w) { w.String(Name); BrWire.V(w, P); w.Double(Pitch); w.String(Fallback); w.Double(FbPitch); }
        public void Read(NetReader r) { Name = r.String(); P = BrWire.V(r); Pitch = r.Double(); Fallback = r.String(); FbPitch = r.Double(); }
    }

    /// <summary>game.gd:1556-1576 the small client effects: Method "_c_clear" | "_c_jiggle" (F) | "_c_hop" (F) |
    /// "_c_shake" (F, P).</summary>
    public sealed class BrFxMsg : INetMessage
    {
        public string Method = "";
        public double F;
        public Vec3 P;
        public void Write(NetWriter w) { w.String(Method); w.Double(F); BrWire.V(w, P); }
        public void Read(NetReader r) { Method = r.String(); F = r.Double(); P = BrWire.V(r); }
    }
}
