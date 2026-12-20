using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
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
    /// <remarks>Kind 0 = s_press (A tid, B bid), 1 = s_hover (A key), 2 = s_hello (world_buttons.gd:592-608).</remarks>
    public sealed class ButtonMsg : INetMessage
    {
        public byte Kind;
        public string A = "", B = "";
        public void Write(NetWriter w) { w.Byte(Kind); w.String(A); w.String(B); }
        public void Read(NetReader r) { Kind = r.Byte(); A = r.String(); B = r.String(); }
    }

    /// <summary>world_buttons.gd:642 _c_press(key, pid): someone pressed it (every client animates it; MessageIds.ButtonPressed).</summary>
    public sealed class ButtonPressedMsg : INetMessage
    {
        public string Key = "";
        public int Pid;
        public void Write(NetWriter w) { w.String(Key); w.VarInt(Pid); }
        public void Read(NetReader r) { Key = r.String(); Pid = (int)r.VarInt(); }
    }

    /// <summary>world_buttons.gd:650 _c_nope(key, why): my press was refused (MessageIds.ButtonNope).</summary>
    public sealed class ButtonNopeMsg : INetMessage
    {
        public string Key = "", Why = "";
        public void Write(NetWriter w) { w.String(Key); w.String(Why); }
        public void Read(NetReader r) { Key = r.String(); Why = r.String(); }
    }

    /// <summary>world_buttons.gd:662 _c_leds(d): every LED text the server set, for a client's hello (MessageIds.ButtonLeds).</summary>
    public sealed class ButtonLedsMsg : INetMessage
    {
        public readonly List<(string Key, string Text)> Leds = new List<(string, string)>();
        public void Write(NetWriter w)
        {
            w.VarInt(Leds.Count);
            foreach (var (k, t) in Leds) { w.String(k); w.String(t); }
        }
        public void Read(NetReader r)
        {
            Leds.Clear();
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++)
                Leds.Add((r.String(), r.String()));
        }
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
    /// <summary>game.gd:1139 _c_board(text): the yard's Hall of Fame board (MessageIds.Board, reliable).</summary>
    public sealed class BoardMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    public sealed class AnnounceMsg : INetMessage
    {
        public string Text = "";
        public bool Big;
        public void Write(NetWriter w) { w.String(Text); w.Bool(Big); }
        public void Read(NetReader r) { Text = r.String(); Big = r.Bool(); }
    }

    /// <summary>
    /// game.gd:397-421 / 1178 _c_hud: the mode's hud() dictionary at 5 Hz (HUD_INTERVAL): title, timer, lines, center and
    /// the mode keys (Extra: "chips", "bars", a mode's own like paintball's "pb"). Extra values go as NetWriter.Var values;
    /// arrays become lists and colours [r, g, b, a] (<see cref="Wire"/>).
    /// </summary>
    public sealed class ModeHudMsg : INetMessage
    {
        public HudData H = new HudData();

        public static object? Wire(object? v)
        {
            switch (v)
            {
                case null: case bool _: case int _: case long _: case float _: case double _: case string _: return v;
                case Rgba c: return new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
                case GdDict<string, object?> d:
                {
                    var o = new GdDict<string, object?>();
                    foreach (var kv in d) o[kv.Key] = Wire(kv.Value);
                    return o;
                }
                case System.Collections.IDictionary dd:
                {
                    var o = new GdDict<string, object?>();   // (GdDict<int, ...> and other keyed dicts: string keys on the wire)
                    foreach (System.Collections.DictionaryEntry kv in dd)
                        o[Convert.ToString(kv.Key, System.Globalization.CultureInfo.InvariantCulture) ?? ""] = Wire(kv.Value);
                    return o;
                }
                case System.Collections.IEnumerable e:
                {
                    var o = new List<object?>();
                    foreach (var x in e) o.Add(Wire(x));
                    return o;
                }
            }
            return v.ToString();
        }

        public void Write(NetWriter w)
        {
            w.String(H.Title);
            w.Double(H.Timer);
            w.VarInt(H.Lines.Count);
            foreach (var l in H.Lines) w.String(l);
            w.String(H.Center);
            w.Var(Wire(H.Extra));
        }

        public void Read(NetReader r)
        {
            H = new HudData { Title = r.String(), Timer = r.Double() };
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++) H.Lines.Add(r.String());
            H.Center = r.String();
            if (r.Var() is GdDict<string, object?> x)
                H.Extra = x;
        }
    }

    /// <summary>Player teams (pid -&gt; team) that changed since the last send (a newcomer gets them all).</summary>
    public sealed class TeamsMsg : INetMessage
    {
        public List<(int Pid, int Team)> T = new List<(int, int)>();
        public void Write(NetWriter w)
        {
            w.VarInt(T.Count);
            foreach (var (p, t) in T) { w.VarInt(p); w.VarInt(t); }
        }
        public void Read(NetReader r)
        {
            T = new List<(int, int)>();
            int n = (int)r.VarInt();
            for (int i = 0; i < n; i++) T.Add(((int)r.VarInt(), (int)r.VarInt()));
        }
    }

    /// <summary>game.gd:1081-1084 _c_fx: a one-shot effect (FxTable) at pos on every peer that draws.</summary>
    public sealed class FxMsg : INetMessage
    {
        public string Kind = "";
        public Vec3 Pos;
        public float Size = 1f;
        public void Write(NetWriter w) { w.String(Kind); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Size); }
        public void Read(NetReader r) { Kind = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Size = r.Float(); }
    }

    /// <summary>game.gd:1104-1109 _c_sfx: a sound only (no visual): 3D at pos, or 2D (ui) for one player.</summary>
    public sealed class SfxMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 Pos;
        public float Size = 1f, Pitch = 1f;
        public bool Ui;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Size); w.Float(Pitch); w.Bool(Ui); }
        public void Read(NetReader r) { Ev = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Size = r.Float(); Pitch = r.Float(); Ui = r.Bool(); }
    }

    /// <summary>
    /// player.gd:2045-2092 _c_hand (P4-S-AIM-03): what the holder's hands are doing, for their own screen. gm the grab mode
    /// (0 = not holding); mash: someone holds you (how far you've wriggled, -1 = not held); ho: hold-to-hang-on only; the
    /// throw ARC while winding up (p0, v0, the landing, the charge 0..1); the place GHOST for a tap (the plan's spot and
    /// turn, the carried thing's box in its own frame, ok, and why not). Server to that player, ~20 times a second
    /// (unreliable ordered); one "off" when the hands go empty.
    /// </summary>
    public sealed class HandMsg : INetMessage
    {
        public int Gm;
        public float Mash = -1f;
        public bool Ho, HasArc, HasGhost, GhostOk;
        public Vec3 ArcP0, ArcV0, ArcLand;
        public float ArcC;
        public Vec3 GhostPos, BoxPos, BoxSize;
        public System.Numerics.Quaternion GhostRot = System.Numerics.Quaternion.Identity;
        public string Why = "";

        public HandMsg Copy() => (HandMsg)MemberwiseClone();

        public void Write(NetWriter w)
        {
            w.VarInt(Gm); w.Float(Mash); w.Bool(Ho);
            w.Bool(HasArc);
            if (HasArc) { w.Vec3(ArcP0); w.Vec3(ArcV0); w.Vec3(ArcLand); w.Float(ArcC); }
            w.Bool(HasGhost);
            if (HasGhost)
            {
                w.Vec3(GhostPos); w.Float(GhostRot.X); w.Float(GhostRot.Y); w.Float(GhostRot.Z); w.Float(GhostRot.W);
                w.Vec3(BoxPos); w.Vec3(BoxSize); w.Bool(GhostOk); w.String(Why);
            }
        }

        public void Read(NetReader r)
        {
            Gm = (int)r.VarInt(); Mash = r.Float(); Ho = r.Bool();
            HasArc = r.Bool();
            if (HasArc) { ArcP0 = r.Vec3(); ArcV0 = r.Vec3(); ArcLand = r.Vec3(); ArcC = r.Float(); }
            HasGhost = r.Bool();
            if (HasGhost)
            {
                GhostPos = r.Vec3(); GhostRot = new System.Numerics.Quaternion(r.Float(), r.Float(), r.Float(), r.Float());
                BoxPos = r.Vec3(); BoxSize = r.Vec3(); GhostOk = r.Bool(); Why = r.String();
            }
            else
                Why = "";
        }
    }
}
