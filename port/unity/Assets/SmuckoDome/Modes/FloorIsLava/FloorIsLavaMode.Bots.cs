using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Quat = System.Numerics.Quaternion;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// BOTS ON (scripts/bots.gd fill / drive, which FIL used as is: it has no filler of its own): at the match start
    /// the squad is topped up to FILL_TO (here MinPlayers 2 .. 16) with filler bots (peers 800+), each driven by the
    /// mode's own bot_input every tick. As Firefighters / Tape Bridge / Cookout Line (one FillBots per mode); labs only
    /// fill in a bots_ lab, BOTS OFF never.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public readonly List<int> Fillers = new List<int>();
        bool _filled;

        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>bots.gd:98-121 fill.</summary>
        void FillBots()
        {
            if (_filled)
                return;
            _filled = true;
            string lab = Lab;
            if (!BotsOn() || (lab != "" && !lab.StartsWith("bots_", StringComparison.Ordinal)))
                return;
            int want = Math.Min(Math.Max(BotRules.FillTo, MetaTable.MinPlayers), MetaTable.MaxPlayers);
            int have = 0;
            foreach (int pid in Game.PlayersByPeer.Keys())
                if (Game.Roster.Players.ContainsKey(pid))
                    have++;
            for (int k = 0; have < want; k++, have++)
            {
                int pid = BotRules.FirstId + k;
                while (Game.PlayersByPeer.ContainsKey(pid))
                    pid++;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var (name, col) = BotRules.Filler(k);
                d["peer"] = (long)pid;
                d["name"] = name;
                d["color"] = PlayerBody.ColorData(col);
                Fillers.Add(pid);
                var p = Gs.SpawnAt("player", SpawnPoint(pid, have), Quat.Identity, d);
                if (p is IPlayer ip)
                    OnPlayerSpawned(ip);
                if (PlayerOf(pid) is PlayerBody b)
                    b.Parkour = true;
            }
        }

        /// <summary>bots.gd:125-138 drive: the fillers press what bot_input says. True when any were driven.</summary>
        bool DriveFillers()
        {
            if (!_filled && Players().Count > 0)
                FillBots();
            bool any = false;
            foreach (int pid in Fillers)
                if (Game.PlayersByPeer.ContainsKey(pid))
                {
                    Game.Inputs[pid] = BotInput(pid, Bt) is InputFrame f ? f : InputFrame.Of(System.Numerics.Vector2.Zero, Buttons.None);
                    any = true;
                }
            return any;
        }
    }
}
