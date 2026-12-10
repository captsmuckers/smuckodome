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

    /// <summary>world_buttons.gd:592 s_press(tid, bid) and :600 s_hover(key) (client -&gt; server, reliable).
    /// Kind 0 = press (A = tid, B = bid), 1 = hover (A = key).</summary>
    public sealed class ButtonMsg : INetMessage
    {
        public byte Kind;
        public string A = "", B = "";
        public void Write(NetWriter w) { w.Byte(Kind); w.String(A); w.String(B); }
        public void Read(NetReader r) { Kind = r.Byte(); A = r.String(); B = r.String(); }
    }

    /// <summary>world_buttons.gd:657 _c_led(key, text) and :668 _c_flash(key, text, secs) (server -&gt; clients).</summary>
    public sealed class LedMsg : INetMessage
    {
        public string Key = "", Text = "";
        public double Secs;   // > 0: a flash for this player
        public void Write(NetWriter w) { w.String(Key); w.String(Text); w.Double(Secs); }
        public void Read(NetReader r) { Key = r.String(); Text = r.String(); Secs = r.Double(); }
    }

    /// <summary>lobby.gd:665 cast_vote(id) and :826 start_now(pick) (client -&gt; server, reliable). Start = the host's
    /// Start now (Id = the tile they have selected, "" = none).</summary>
    public sealed class VoteMsg : INetMessage
    {
        public string Id = "";
        public bool Start;
        public void Write(NetWriter w) { w.String(Id); w.Bool(Start); }
        public void Read(NetReader r) { Id = r.String(); Start = r.Bool(); }
    }

    /// <summary>game.gd:1127 _c_announce(text, big) (MessageIds.Announce, server -&gt; clients, reliable).</summary>
    public sealed class AnnounceMsg : INetMessage
    {
        public string Text = "";
        public bool Big;
        public void Write(NetWriter w) { w.String(Text); w.Bool(Big); }
        public void Read(NetReader r) { Text = r.String(); Big = r.Bool(); }
    }
}
