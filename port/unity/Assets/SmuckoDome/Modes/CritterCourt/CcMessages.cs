using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.CritterCourt
{
    // MessageIds.CritterCourt block (600): 601 state, 602 tell, 603 rocket, 604 boom, 605 turn, 606 fx (sound, carrier, cloud,
    // web, web_end, wave, launch), 607 the seed lab's report. (_c_seed is the shared LevelSeed message, id 40.)

    static class CcWire
    {
        public static void V(NetWriter w, Vec3 v) { w.Float(v.X); w.Float(v.Y); w.Float(v.Z); }
        public static Vec3 V(NetReader r) => new Vec3(r.Float(), r.Float(), r.Float());
    }

    /// <summary>game.gd:2214-2235 _c_state (unreliable ordered, 10 Hz or when dirty): Core <see cref="CcSync"/>.</summary>
    public sealed class CcStateMsg : INetMessage
    {
        public GdDict<int, long> P = new GdDict<int, long>();
        public int S = 2, N;
        public List<Vec3> G = new List<Vec3>();
        public float R = 6f, J = -1f;
        public bool W, Ot, HasPt;
        public string E = "";
        public Vec3 Pt;

        public static CcStateMsg From(CcSync d) => new CcStateMsg
        {
            P = d.P, S = d.S, G = d.G, R = (float)d.R, W = d.W, N = d.N, E = d.E, J = (float)d.J, HasPt = d.Pt != null, Pt = d.Pt ?? default, Ot = d.Ot,
        };

        public void Write(NetWriter w)
        {
            w.VarInt(P.Count);
            foreach (var kv in P) { w.VarInt(kv.Key); w.VarInt(kv.Value); }
            w.VarInt(S); w.VarInt(G.Count);
            foreach (var g in G) CcWire.V(w, g);
            w.Float(R); w.Bool(W); w.VarInt(N); w.String(E); w.Float(J); w.Bool(HasPt);
            if (HasPt) CcWire.V(w, Pt);
            w.Bool(Ot);
        }

        public void Read(NetReader r)
        {
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++) { int k = (int)r.VarInt(); P[k] = r.VarInt(); }
            S = (int)r.VarInt();
            int gn = (int)r.VarInt();
            for (int i = 0; i < gn; i++) G.Add(CcWire.V(r));
            R = r.Float(); W = r.Bool(); N = (int)r.VarInt(); E = r.String(); J = r.Float(); HasPt = r.Bool();
            if (HasPt) Pt = CcWire.V(r);
            Ot = r.Bool();
        }
    }

    /// <summary>game.gd:2189 _c_tell.</summary>
    public sealed class CcTellMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>game.gd:2238 _c_rocket(id, pos, vel, team, gold): a rocket the client flies itself (with the prediction ray).</summary>
    public sealed class CcRocketMsg : INetMessage
    {
        public int Id, Team;
        public Vec3 Pos, Vel;
        public bool Gold;
        public void Write(NetWriter w) { w.VarInt(Id); CcWire.V(w, Pos); CcWire.V(w, Vel); w.VarInt(Team); w.Bool(Gold); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = CcWire.V(r); Vel = CcWire.V(r); Team = (int)r.VarInt(); Gold = r.Bool(); }
    }

    /// <summary>game.gd:2324 _c_boom(id, pos, kind): 0 explode, 1 caught, 2 rockets collide, 3 fizzle / gone.</summary>
    public sealed class CcBoomMsg : INetMessage
    {
        public int Id, Kind;
        public Vec3 Pos;
        public void Write(NetWriter w) { w.VarInt(Id); CcWire.V(w, Pos); w.VarInt(Kind); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = CcWire.V(r); Kind = (int)r.VarInt(); }
    }

    /// <summary>game.gd:2366 _c_turn(pid, kind, team, why): somebody became an animal.</summary>
    public sealed class CcTurnMsg : INetMessage
    {
        public int Pid, Kind, Team;
        public string Why = "";
        public void Write(NetWriter w) { w.VarInt(Pid); w.VarInt(Kind); w.VarInt(Team); w.String(Why); }
        public void Read(NetReader r) { Pid = (int)r.VarInt(); Kind = (int)r.VarInt(); Team = (int)r.VarInt(); Why = r.String(); }
    }

    /// <summary>The small visual rpcs (game.gd _c_sound 2209, _c_carrier 3016, _c_cloud 3041, _c_web 3067, _c_web_end 3081,
    /// _c_wave 3103, _c_launch 3115): the method name and its arguments in a fixed shape.</summary>
    public sealed class CcFxMsg : INetMessage
    {
        public string Method = "", Text = "";
        public int Id;
        public Vec3 A, B;
        public float F;
        public bool Flag;
        public void Write(NetWriter w) { w.String(Method); w.String(Text); w.VarInt(Id); CcWire.V(w, A); CcWire.V(w, B); w.Float(F); w.Bool(Flag); }
        public void Read(NetReader r) { Method = r.String(); Text = r.String(); Id = (int)r.VarInt(); A = CcWire.V(r); B = CcWire.V(r); F = r.Float(); Flag = r.Bool(); }
    }

    /// <summary>game.gd:4398 _lab_seed_rep (any peer, lab only): a client's built court.</summary>
    public sealed class CcSeedRepMsg : INetMessage
    {
        public long Seed;
        public string Hash = "";
        public int Covers;
        public void Write(NetWriter w) { w.VarInt(Seed); w.String(Hash); w.VarInt(Covers); }
        public void Read(NetReader r) { Seed = r.VarInt(); Hash = r.String(); Covers = (int)r.VarInt(); }
    }
}
