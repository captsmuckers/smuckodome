using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>One tower bar of hud() (neighbor_siege.gd:1860).</summary>
    public sealed record SgBar(string Text, double V, Rgba C);

    /// <summary>neighbor_siege.gd:1857-1861 hud(): title, the clock and the two tower bars ("lines" is always empty).</summary>
    public sealed class SgHud
    {
        public string Title = "";
        public double Timer;
        public List<SgBar> Bars = new List<SgBar>();
    }

    /// <summary>
    /// neighbor_siege.gd net_flags and what the client reads from them (card P4-NS-04; the server side, _sync_flags
    /// 1369-1385, is SiegeRules.SyncFlags in SiegeRules.Economy.cs because every buy calls it): the client decode 1691-1729, button_lit 467-483,
    /// button_label 486-491, led_text 496-522, prompt_for 1818-1846, is_over 1849-1852, hud 1857-1861,
    /// results_text 1864-1904, _cl_role 2932-2937.
    /// </summary>
    public static class SiegeFlags
    {
        /// <summary>neighbor_siege.gd:1691-1693 _cl_flags (0 when the base is not found).</summary>
        public static int ClFlags(SgClientView v, int t) => v.BaseFlags[t] ?? 0;

        /// <summary>neighbor_siege.gd:1696-1701 _cl_yaw: the base's turn from its basis x.</summary>
        public static double ClYaw(SgClientView v, int t)
        {
            if (v.BaseFlags[t] == null)
                return SiegeRules.BaseYaw(t);
            Vector3 bx = v.BaseX[t];
            return Math.Atan2(-bx.Z, bx.X);
        }

        /// <summary>neighbor_siege.gd:1704-1707 _cl_dist: the synced range (PIVOT_X + 12 until known).</summary>
        public static double ClDist(SgClientView v, int t)
        {
            double d = v.ArmFlags[t] != null ? ((v.ArmFlags[t]!.Value >> 1) & 32767) / 10.0 : 0.0;
            return d > 1.0 ? d : SiegeRules.PivotX + 12.0;
        }

        /// <summary>neighbor_siege.gd:1717-1718 _cl_team</summary>
        public static int ClTeam(SgPlayer p) => p.Team >= 0 ? p.Team : 0;

        /// <summary>neighbor_siege.gd:1722-1727 _cl_loaded: a rigid body within 0.95 m of the bucket.</summary>
        public static bool ClLoaded(SgClientView v, int t, double yaw)
        {
            Vector3 b = SiegeRules.RestBucket(t, yaw) + GdVec.Up * 0.35f;
            foreach (var e in v.Entities)
                if (e.Rigid && e.Pos.DistanceTo(b) < 0.95)
                    return true;
            return false;
        }

        /// <summary>neighbor_siege.gd:467-483 button_lit</summary>
        public static bool ButtonLit(SgClientView v, string bid)
        {
            var parts = bid.Split('.');
            int t = PInt(parts[1]);
            int fl = ClFlags(v, t);
            switch (parts[0])
            {
                case "upg":
                    string id = SiegeRules.Upgrades[PInt(parts[2])].Id;
                    if (id == "patch")
                        return ((fl >> 29) & 3) < SiegeRules.PatchMax;
                    return (fl & (1 << (id == "reload" ? 26 : 27))) == 0;
                case "gun":
                    return (fl & 128) == 0 || OnSeat(v.Me, t, fl);
                case "brace":
                    return (fl & 32) == 0 && (fl & (1 << 28)) != 0;
            }
            return true;
        }

        static int PInt(string x) => int.Parse(x, NumberStyles.Integer, CultureInfo.InvariantCulture);

        /// <summary>me is on team t's manned gunner post.</summary>
        static bool OnSeat(SgPlayer? me, int t, int fl)
            => me != null && (fl & 128) != 0 && SiegeRules.Near2(me.Pos, SiegeRules.SeatPos(t), 0.8);

        /// <summary>neighbor_siege.gd:486-491 button_label ("" = the default label)</summary>
        public static string ButtonLabel(SgClientView v, string bid)
        {
            if (bid.StartsWith("gun.", StringComparison.Ordinal))
            {
                int t = PInt(bid.Split('.')[1]);
                if (OnSeat(v.Me, t, ClFlags(v, t)))
                    return "GET OFF";
            }
            return "";
        }

        /// <summary>neighbor_siege.gd:496-522 led_text: [text, colour], or null (the server's text).</summary>
        public static (string Text, Rgba Col)? LedText(SgClientView v, string lid)
        {
            var parts = lid.Split('.');
            int t = PInt(parts[1]);
            int fl = ClFlags(v, t);
            int cash = (fl >> 8) & 1023;
            var ok = new Rgba(0.55f, 1.0f, 0.55f);
            var shortC = new Rgba(1.0f, 0.4f, 0.3f);
            switch (parts[0])
            {
                case "shop":
                {
                    var it = SiegeRules.Shop[PInt(parts[2])];
                    return (GdFormat.F("%s\n$%d", it.Name, (long)it.Cost), cash >= it.Cost ? ok : shortC);
                }
                case "upg":
                {
                    int i = PInt(parts[2]);
                    var up = SiegeRules.Upgrades[i];
                    int np = (fl >> 29) & 3;
                    if (up.Id == "patch")
                    {
                        if (np >= SiegeRules.PatchMax)
                            return ("BRICK PATCH\nSOLD OUT", new Rgba(0.7f, 0.7f, 0.7f));
                        int cost = SiegeRules.UpgCost(null, t, i, np);
                        return (GdFormat.F("BRICK PATCH %d/%d\n$%d", (long)(np + 1), (long)SiegeRules.PatchMax, (long)cost), cash >= cost ? ok : shortC);
                    }
                    if ((fl & (1 << (up.Id == "reload" ? 26 : 27))) != 0)
                        return (GdFormat.F("%s\nOWNED", up.Name), new Rgba(1f, 0.85f, 0.35f));
                    return (GdFormat.F("%s\n$%d", up.Name, (long)up.Cost), cash >= up.Cost ? ok : shortC);
                }
                case "brace":
                    if ((fl & 32) != 0)
                        return ("BUILD", shortC);   // (BRACE opens when the siege starts)
                    break;
            }
            return null;
        }

        /// <summary>neighbor_siege.gd:2932-2937 _cl_role</summary>
        public static string ClRole(SgPlayer me, int t, int fl)
        {
            if (OnSeat(me, t, fl))
                return "GUNNER";
            if ((me.NetFlags & 1) != 0)
                return "CARRYING";
            return (fl & 32) != 0 ? "BUILDER" : "CREW";
        }

        /// <summary>neighbor_siege.gd:1818-1846 prompt_for (the held entity is looked up in v.Entities by
        /// p.NetFlags &gt;&gt; 8).</summary>
        public static string PromptFor(SgClientView v, SgPlayer p)
        {
            Vector3 pos = p.Pos;
            int myT = ClTeam(p);
            SgPiece? held = null;
            if ((p.NetFlags & 1) != 0)
                foreach (var e in v.Entities)
                    if (e.Eid == p.NetFlags >> 8)
                    {
                        held = e;
                        break;
                    }
            if (held != null && held.Data != null)
            {
                var d = held.Data;
                if (d.Shield)
                    return "SHIELD UP";
                if (SiegeRules.Near2(pos, SiegeRules.RestBucket(myT, ClYaw(v, myT)), 2.6))
                    return "{use} load";
                if (d.Fort)
                {
                    if (SiegeRules.Near2(pos, SiegeRules.TowerPos(myT) + new Vector3((float)(SiegeRules.F(myT) * 0.7), 0f, 0f), SiegeRules.SnapR))
                        return "{use} snap on";
                    return "carry to TOWER";
                }
                if (d.Ammo)
                    return "carry to BUCKET    {slap} throw";
                return "";
            }
            for (int t = 0; t < 2; t++)
            {
                int fl = ClFlags(v, t);
                if (SiegeRules.Near2(pos, SiegeRules.SeatPos(t), 0.8) && (fl & 128) != 0 && t == myT)
                {
                    if ((fl & 32) != 0)
                        return "{aim} aim    LOCKED    {use} get off";
                    return "{aim} aim    {jump} FIRE    {use} get off";
                }
                if (SiegeRules.Near2(pos, SiegeRules.SeatPos(t), 1.1) && t != myT && (fl & 128) != 0)
                    return "{slap} knock gunner off";
            }
            if ((ClFlags(v, myT) & 32) != 0)
                return "{grab} grab a piece";
            return "";
        }

        /// <summary>neighbor_siege.gd:1849-1852 is_over (labSiege: Net.lab begins with "siege").</summary>
        public static bool IsOver(SgState s, bool labSiege)
        {
            if (labSiege)
                return false;   // the lab reports (and quits) by itself
            return s.Winner >= 0 || s.TimeLeft == 0.0;
        }

        /// <summary>neighbor_siege.gd:1857-1861 hud</summary>
        public static SgHud Hud(SgState s, string title)
        {
            var h = new SgHud { Title = title, Timer = s.TimeLeft };
            for (int t = 0; t < 2; t++)
                h.Bars.Add(new SgBar(GdFormat.F("%s TOWER  %d HP", TeamRules.TeamNames[t], GdMath.CeilI(s.Hp[t])), s.Hp[t] / SiegeRules.TowerHp, TeamRules.TeamColors[t]));
            return h;
        }

        /// <summary>neighbor_siege.gd:1864-1904 results_text (awards and notes through scoring; team names from
        /// s.Teams, bodies from s.Players).</summary>
        public static string ResultsText(SgState s, ModeScoring scoring)
        {
            var lines = new List<string> { "NEIGHBOR SIEGE", "" };
            int w = s.Winner;
            if (w < 0)
            {
                long h0 = GdMath.CeilI(s.Hp[0]), h1 = GdMath.CeilI(s.Hp[1]);
                w = h0 > h1 ? 0 : (h1 > h0 ? 1 : -1);
            }
            if (w >= 0)
            {
                var names = new List<string>();
                var ids = new List<int>();
                foreach (var kv in s.Teams)
                {
                    if (kv.Value != w)
                        continue;
                    SgPlayer? body = null;
                    foreach (var p in s.Players)
                        if (p.Pid == kv.Key)
                        {
                            body = p;
                            break;
                        }
                    if (body == null)
                        continue;
                    names.Add(body.Name != "" ? body.Name : "someone");
                    ids.Add(kv.Key);
                }
                if (s.Hp[1 - w] <= 0.0)
                    lines.Add(GdFormat.F("%s WINS: the %s tower is rubble", TeamRules.TeamNames[w], TeamRules.TeamNames[1 - w]));
                else
                    lines.Add(GdFormat.F("%s WINS on tower HP, %d to %d", TeamRules.TeamNames[w], GdMath.CeilI(s.Hp[w]), GdMath.CeilI(s.Hp[1 - w])));
                scoring.NoteAll(ids, "Won the siege");
                lines.Add(string.Join(", ", names));
            }
            else
                lines.Add("A DRAW. Both towers are judging you.");
            lines.Add("");
            scoring.AwardTop(lines, s.Damage, "Tower buster: %s (%d HP of damage)");
            scoring.AwardTop(lines, s.Wrecks, "Wrecking ball: %s (%d fort pieces knocked loose)");
            scoring.AwardTop(lines, s.Catches, "Safe hands: %s (%d catches)");
            scoring.AwardTop(lines, s.Blocks, "Lid lord: %s (%d blocks)");
            scoring.AwardTop(lines, s.Shots, "Artillery officer: %s (%d shots fired)");
            scoring.AwardTop(lines, s.Snaps, "Architect: %s (%d fort pieces snapped on)");
            scoring.AwardTop(lines, s.Spenders, "Big spender: %s ($%d of allowance)");
            scoring.AwardTop(lines, s.Braces, "Foreman: %s (%d BRACEs)");
            scoring.AwardTop(lines, s.SentHome, "Border jumper: %s (sent home %d times)", AwardKind.Shame);
            return string.Join("\n", lines);
        }
    }
}
