using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Card P4-DL-48 (part): game.gd:5557-5593 prompt_for (client): the key chips at the crosshair from the mirrored
    /// state: out cold (bleed-out seconds, the pistol), watching a teammate, revive a downed friend in reach (with the
    /// drag), unjam the copier, rebuild a window, reload, swap. Keys stay {action} tokens; the HUD fills them per device.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        /// <summary>game.gd:3935 _watch: the teammate my camera follows while I'm out (0 = my own body).</summary>
        public int Watch;

        public override string PromptFor(IPlayer p)
        {
            if (Cl == null)
                return "";
            var ps = View.P;
            if (!ps.TryGetValue(p.PeerId, out var me) || me.Count == 0)
                return "";
            int st = Convert.ToInt32(me[3]);
            switch ((DlSt)st)
            {
                case DlSt.Down:
                    return GdFormat.F("=OUT COLD %d    {grab} pistol", (long)Math.Ceiling(Convert.ToDouble(me[4])));
                case DlSt.Bench:
                case DlSt.Hire:
                    return Watch != 0 ? "{grab} {slap} watch " + ClName(Watch) : "";
                case DlSt.Out:
                    return "";
            }
            // a downed friend next to you (the one thing that isn't a button: you revive a person)
            foreach (var kv in ps)
            {
                var o = kv.Value;
                if (kv.Key == p.PeerId || o.Count < 9 || Convert.ToInt32(o[3]) != (int)DlSt.Down)
                    continue;
                var q = PlayerOf(kv.Key);
                if (q != null && Vec3.Distance(q.Position, p.Position) < DeadlineTables.ReviveR)
                    return GdFormat.F("{use} revive %d%%    {crouch} drag", (long)(Convert.ToDouble(o[8]) * 100.0));
            }
            if (Cl.Cp.State == "jam" && Vec2.Distance(new Vec2(p.Position.X, p.Position.Z), Floor.Copier) < 2.2f)
                return GdFormat.F("{use} unjam %d/3", (long)Cl.Cp.Slaps);
            var chips = new List<string>();
            if (ClWindowNear() >= 0 && (!(Btns is SmuckoDome.Game.WorldButtons.WorldButtonsNode) || LocalHover() == ""))
                chips.Add("{use} rebuild");   // (hold it; the missing boards glow at the window)
            if (me.Count >= 14 && Convert.ToInt32(me[7]) >= 0 && Convert.ToInt32(me[11]) > 0 && me[13] is System.Collections.IList codes && codes.Count > 0
                && Convert.ToInt32(me[7]) < DeadlineRules.FullMag(Convert.ToInt32(codes[0])) && !Convert.ToBoolean(me[12]))
                chips.Add("{reload} reload");
            if (Convert.ToString(me[9]) != "")
                chips.Add("{rotate|vote} swap");
            return string.Join("    ", chips);
        }

        /// <summary>game.gd:5058-5061 _cl_name.</summary>
        string ClName(int pid)
        {
            var q = PlayerOf(pid);
            return q != null ? PNameOf(pid) : "someone";
        }

        /// <summary>game.gd:5459-5476 _cl_window_near: the window with boards missing that I stand inside (REBUILD_R).</summary>
        int ClWindowNear()
        {
            var body = PlayerOf(Game.Net.MyId);
            var st = DeadlineText.Me(View);
            if (body == null || st.Count < 4 || Convert.ToInt32(st[3]) != (int)DlSt.Up || Cl == null)
                return -1;
            var bd = Cl.B;
            var p2 = new Vec2(body.Position.X, body.Position.Z);
            int best = -1;
            double dist = DeadlineTables.RebuildR;
            for (int w = 0; w < Math.Min(bd.Length, Floor.Windows.Length); w++)
            {
                if (bd[w] >= Floor.BoardsPerWindow)
                    continue;
                var g = Floor.WindowGeo(w);
                double dd = Vec2.Distance(p2, g[0] - g[1] * 0.6f);
                if (dd < dist && Vec2.Dot(p2 - g[0], g[1]) < 0.3f)
                {
                    dist = dd;
                    best = w;
                }
            }
            return best;
        }
    }
}
