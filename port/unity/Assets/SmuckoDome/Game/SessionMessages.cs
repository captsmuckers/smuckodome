using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game
{
    /// <summary>game.gd:214 <c>_c_load_mode(id)</c> (MessageIds.LoadMode, reliable).</summary>
    public sealed class LoadModeMsg : INetMessage
    {
        public string Id = "";
        public void Write(NetWriter w) => w.String(Id);
        public void Read(NetReader r) => Id = r.String();
    }

    /// <summary>game.gd:251 <c>_c_spawn(id, kind, xf, data)</c> (MessageIds.Spawn, reliable). The transform is sent
    /// as origin + rotation (every spawn is a rigid transform: game.gd:241 Transform3D(Basis(), where) or a caller's
    /// rotation-only basis). Godot space.</summary>
    public sealed class SpawnMsg : INetMessage
    {
        public int Eid;
        public string Kind = "";
        public Vec3 Pos;
        public Quat Rot = Quat.Identity;
        public GdDict<string, object?> Data = new GdDict<string, object?>();

        public void Write(NetWriter w)
        {
            w.VarInt(Eid);
            w.String(Kind);
            w.Vec3(Pos);
            w.Quat(Rot);
            w.Var(Data);
        }

        public void Read(NetReader r)
        {
            Eid = (int)r.VarInt();
            Kind = r.String();
            Pos = r.Vec3();
            Rot = r.Quat();
            Data = r.Var() as GdDict<string, object?> ?? new GdDict<string, object?>();
        }
    }

    /// <summary>game.gd:290 <c>_c_despawn(id)</c> (MessageIds.Despawn, reliable).</summary>
    public sealed class DespawnMsg : INetMessage
    {
        public int Eid;
        public void Write(NetWriter w) => w.VarInt(Eid);
        public void Read(NetReader r) => Eid = (int)r.VarInt();
    }
}
