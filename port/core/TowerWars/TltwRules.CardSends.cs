using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3552-3564 _tier_tabs: the send-tier tabs in the card's header (WC3 LTW Reforged's
        /// tier buttons): open once the tier's first send unlocks; a newly opened one glows until you look at it.</summary>
        public static List<GdDict<string, object?>> TierTabs(TltwClient v)
        {
            var out_ = new List<GdDict<string, object?>>();
            int[] unlAll = v.Cs.Unl;
            for (int t = 0; t < TltwSetup.Tiers; t++)
            {
                int k0 = t * TltwTables.TierN;
                long unl = k0 < unlAll.Length ? unlAll[k0] : 0;
                var names = new List<string>();
                for (int s = 0; s < TltwTables.TierN; s++)
                    names.Add(GdStrings.Capitalize(TltwTables.Creeps[k0 + s].Name));
                out_.Add(new GdDict<string, object?>
                {
                    ["text"] = TltwIds.TierNames[t],
                    ["state"] = unl > 0 ? 2L : 0L,
                    ["new"] = unl <= 0 && !v.TierSeen.Has(t),
                    ["name"] = GdFormat.F("SEND TIER %s", TltwIds.TierNames[t]),
                    ["tip"] = new List<string>
                    {
                        string.Join(", ", names) + ".",
                        GdFormat.F("Opens at %s · ` (LB) switches tiers", Mmss((long)(TltwTables.Creeps[k0].At / v.Cs.Pace))),
                    },
                    ["why"] = unl > 0 ? GdFormat.F("Opens in %s", Mmss(unl)) : "",
                });
            }
            return out_;
        }

        /// <summary>team_line_tower_wars.gd:3567-3607 _card_sends (items[6..11]); returns the portrait ({} unless a pad's cursor is on a send).</summary>
        public static GdDict<string, object?> CardSends(TltwClient v, GdDict<string, object?>?[] items, int L, long gold, TltwMeRow? mine)
        {
            int target = (1 - L / TltwGrid.MaxLanes) * TltwGrid.MaxLanes + L % TltwGrid.MaxLanes;
            string tname = v.Cs.Lanes != null && v.Cs.Lanes.Has(target) ? v.Cs.Lanes[target].Name : "nobody";
            byte[] stock = mine?.Stock ?? new byte[0];
            byte[] rf = mine?.Refill ?? new byte[0];
            double pace = v.Cs.Pace;
            int[] unlAll = v.Cs.Unl;
            for (int slot = 0; slot < TltwTables.TierN; slot++)
            {
                int k = v.Tier * TltwTables.TierN + slot;
                var u = TltwTables.Creeps[k];
                long unl = k < unlAll.Length ? unlAll[k] : 0;
                long st = k < stock.Length ? stock[k] : u.Stock;
                long stt = unl > 0 ? 2L : (st <= 0 ? 3L : (gold < u.Cost ? 1L : 0L));
                long refill = (long)Math.Ceiling(u.Rs / pace * (1.0 - (k < rf.Length ? rf[k] / 100.0 : 0.0)));
                var tip = new List<string>
                {
                    GdFormat.F("Into %s's yard (across from the yard you're in).", tname),
                    GdFormat.F("HP %d · speed %.1f · %s", (long)u.Hp, u.Spd, ArmorLine(u.Arm)),
                    GdFormat.F("Steals %d flamingo%s if it gets in · +%d income for you", u.Lives, u.Lives == 1 ? "" : "s", u.Inc),
                    GdFormat.F("Stock %d / %d, one more every %ds", st, u.Stock, (long)(u.Rs / pace)),
                };
                if (u.Air)
                    tip.Add("Flies over the maze (only hoses and sprinklers hit it).");
                if (u.Heavy)
                    tip.Add("Heavy: can't be bounced, slows work half as well.");
                items[6 + slot] = new GdDict<string, object?>
                {
                    ["a"] = (long)(LtwHudIds.ASend + slot),
                    ["icon"] = GdFormat.F("c%d", k),
                    ["c"] = TltwTables.CreepCol[VisOf(k)],
                    ["name"] = GdFormat.F("SEND %d %s", u.N, u.Name),
                    ["cost"] = GdFormat.F("$%d", u.Cost),
                    ["state"] = stt,
                    ["note"] = Mmss(unl),
                    ["tip"] = tip,
                    ["stock"] = unl <= 0 ? st : -1L,
                    ["cd"] = unl <= 0 && st < u.Stock ? (k < rf.Length ? rf[k] / 100.0 : 0.0) : 0.0,
                    ["why"] = unl > 0 ? GdFormat.F("Unlocks in %s", Mmss(unl)) : (st <= 0 ? GdFormat.F("Out of stock: one more in %ds", refill) : (gold < u.Cost ? GdFormat.F("Need $%d more", u.Cost - gold) : "")),
                };
            }
            items[11] = new GdDict<string, object?>
            {
                ["a"] = (long)(LtwHudIds.APage + 1),
                ["glyph"] = "water",
                ["c"] = TltwTables.HoaCol[0],
                ["name"] = "HOA BOARD",
                ["cost"] = "",
                ["state"] = 0L,
                ["tip"] = new List<string> { "Team buys everyone chips in for: water pressure, more flamingos, a block party, help a neighbor." },
            };
            int pk = -1;
            if (v.UsingPad && v.CurView >= LtwHudIds.ASend && v.CurView < LtwHudIds.ASend + TltwTables.TierN)
                pk = v.Tier * TltwTables.TierN + v.CurView - LtwHudIds.ASend;
            if (pk < 0)
                return new GdDict<string, object?>();
            var pu = TltwTables.Creeps[pk];
            long punl = pk < unlAll.Length ? unlAll[pk] : 0;
            List<object?> bar = new List<object?> { 0.0, GdFormat.F("Opens in %s", Mmss(punl)), new Rgba(0.5f, 0.5f, 0.55f) };
            if (punl <= 0)
                bar = new List<object?>
                {
                    Math.Min(1.0, (double)gold / pu.Cost),
                    GdFormat.F("$%d / $%d", Math.Min(gold, pu.Cost), pu.Cost),
                    gold >= pu.Cost ? new Rgba(0.3f, 0.7f, 0.35f) : new Rgba(0.75f, 0.3f, 0.3f),
                };
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("c%d", pk),
                ["c"] = TltwTables.CreepCol[VisOf(pk)],
                ["title"] = GdFormat.F("%d %s", pu.N, pu.Name),
                ["sub"] = GdFormat.F("Into %s's yard", tname),
                ["stats"] = new List<object?>
                {
                    new List<string> { "HP", GdFormat.F("%d", (long)pu.Hp) },
                    new List<string> { "Speed", GdFormat.F("%.1f", pu.Spd) },
                    new List<string> { "Flamingos", GdFormat.F("%d", pu.Lives) },
                    new List<string> { "Bounty", GdFormat.F("$%d", pu.Bounty) },
                    new List<string> { "Income", GdFormat.F("+%d", pu.Inc) },
                    new List<string> { "Flies", pu.Air ? "yes" : "no" },
                },
                ["bar"] = bar,
            };
        }
    }
}