using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Game
{
    /// <summary>net.gd:245 <c>register(pname, pw, ver)</c> (MessageIds.Register, client -&gt; server, reliable).</summary>
    public sealed class RegisterMsg : INetMessage
    {
        public string Name = "";
        public string Pass = "";
        public string Version = "";
        /// <summary>main.gd --bot: a test client that plays itself (Net.players[pid].bot, net.gd:419 is_bot).</summary>
        public bool Bot;

        public void Write(NetWriter w)
        {
            w.String(Name);
            w.String(Pass);
            w.String(Version);
            w.Bool(Bot);
        }

        public void Read(NetReader r)
        {
            Name = r.String();
            Pass = r.String();
            Version = r.String();
            Bot = r.Bool();
        }
    }

    /// <summary>net.gd:478 <c>_c_rejected(msg)</c> (MessageIds.Rejected).</summary>
    public sealed class RejectedMsg : INetMessage
    {
        public string Text = "";
        public void Write(NetWriter w) => w.String(Text);
        public void Read(NetReader r) => Text = r.String();
    }

    /// <summary>net.gd:472 <c>_c_bots_mode(m)</c> (MessageIds.BotsMode).</summary>
    public sealed class BotsModeMsg : INetMessage
    {
        public string Mode = "";
        public void Write(NetWriter w) => w.String(Mode);
        public void Read(NetReader r) => Mode = r.String();
    }

    /// <summary>net.gd:350 <c>set_look(look)</c> (client -&gt; server, MessageIds.SetLook): the mirror's Body tab.</summary>
    public sealed class SetLookMsg : INetMessage
    {
        public string Look = "";
        public void Write(NetWriter w) => w.String(Look);
        public void Read(NetReader r) => Look = r.String();
    }

    /// <summary>One roster row: net.gd:300 <c>players[id] = {"name", "color", "look", "outfit", "seq"}</c> plus
    /// "host" (net.gd:323-324). The outfit dictionary is not in the slice (shop/wardrobe are phase 3).</summary>
    public struct PlayerRow
    {
        public int Pid;
        public string Name;
        public Rgba Color;
        public string Look;
        public int Seq;
        public bool Host;
        /// <summary>net.gd:300 "outfit" (slot -&gt; item id): what the player wears (rig part c4).</summary>
        public SmuckoDome.Core.Gd.GdDict<string, string>? Outfit;
    }

    /// <summary>net.gd:483 <c>_c_players(p)</c> (MessageIds.Players): the whole roster in the server's order.</summary>
    public sealed class PlayersMsg : INetMessage
    {
        public readonly List<PlayerRow> Rows = new List<PlayerRow>();

        public void Write(NetWriter w)
        {
            w.VarInt(Rows.Count);
            for (int i = 0; i < Rows.Count; i++)
            {
                var p = Rows[i];
                w.VarInt(p.Pid);
                w.String(p.Name);
                w.Color(p.Color);
                w.String(p.Look);
                w.VarInt(p.Seq);
                w.Bool(p.Host);
                var o = p.Outfit;
                w.VarInt(o != null ? o.Count : 0);
                if (o != null)
                    foreach (var kv in o) { w.String(kv.Key); w.String(kv.Value); }
            }
        }

        public void Read(NetReader r)
        {
            Rows.Clear();
            long n = r.VarInt();
            for (long i = 0; i < n; i++)
                Rows.Add(new PlayerRow
                {
                    Pid = (int)r.VarInt(),
                    Name = r.String(),
                    Color = r.Color(),
                    Look = r.String(),
                    Seq = (int)r.VarInt(),
                    Host = r.Bool(),
                    Outfit = ReadOutfit(r),
                });
        }

        static SmuckoDome.Core.Gd.GdDict<string, string> ReadOutfit(NetReader r)
        {
            var o = new SmuckoDome.Core.Gd.GdDict<string, string>();
            long n = r.VarInt();
            for (long i = 0; i < n; i++)
            {
                string k = r.String();
                o[k] = r.String();
            }
            return o;
        }
    }
}
