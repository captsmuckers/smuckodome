using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3587-3588 _n_of: "5 " for tier-I groups.</summary>
        public static string NOf(int k)
        {
            var cd = LtwTables.Creeps[k];
            return cd.N > 1 && k < LtwTables.TierN ? GdFormat.F("%d ", cd.N) : "";
        }

        /// <summary>line_tower_wars.gd:3593-3603 _tier_tabs: the send-tier tabs.</summary>
        public static List<GdDict<string, object?>> TierTabs(LtwClient v)
        {
            var out_ = new List<GdDict<string, object?>>();
            for (int t = 0; t < LtwTables.Tiers; t++)
            {
                double first = LtwTables.Creeps[t * LtwTables.TierN].Unlock;
                long unl = Math.Max(0, (long)first - v.Cel);
                var names = new List<string>();
                for (int s = 0; s < LtwTables.TierN; s++)
                    names.Add(GdStrings.Capitalize(LtwTables.Creeps[t * LtwTables.TierN + s].Name));
                out_.Add(new GdDict<string, object?>
                {
                    ["text"] = LtwHudIds.TierNames[t],
                    ["state"] = unl > 0 ? 2L : 0L,
                    ["new"] = unl <= 0 && !v.TierSeen.Has(t),
                    ["name"] = GdFormat.F("SEND TIER %s", LtwHudIds.TierNames[t]),
                    ["tip"] = new List<string>
                    {
                        string.Join(", ", names) + ".",
                        GdFormat.F("Opens at %s · ` (LB) switches tiers", Mmss((long)first)),
                    },
                    ["why"] = unl > 0 ? GdFormat.F("Opens in %s", Mmss(unl)) : "",
                });
            }
            return out_;
        }

        /// <summary>line_tower_wars.gd:3606-3648 _card_sends: the bottom row (items[6..10]); returns the portrait ({} unless a pad's card cursor is on a send).</summary>
        public static GdDict<string, object?> CardSends(LtwClient v, GdDict<string, object?>?[] items, long gold, int tgt, LtwClRow me)
        {
            string who = tgt >= 0 ? v.Cl[tgt].Name : "nobody";
            double bold = BoldAt((double)v.Cel);
            var stock = me.Stock;
            var rf = me.Refill;
            for (int slot = 0; slot < LtwTables.TierN; slot++)
            {
                int k = v.Tier * LtwTables.TierN + slot;
                var cd = LtwTables.Creeps[k];
                long unl = Math.Max(0, (long)cd.Unlock - v.Cel);
                long st = k < stock.Count ? stock[k] : cd.Stock;
                long stt = unl > 0 ? 2L : (st <= 0 ? 3L : (gold < cd.Cost ? 1L : 0L));
                long refill = (long)Math.Ceiling(cd.Rs * (1.0 - (k < rf.Count ? rf[k] / 100.0 : 0.0)));
                var tip = new List<string>
                {
                    GdFormat.F("To %s: %s.", who, cd.Tip),
                    GdFormat.F("HP %d · speed %.1f · %s", (long)(cd.Hp * bold), cd.Spd, ArmorLine(cd.Arm)),
                    GdFormat.F("Steals %d li%s if it gets in · +%d income for you", cd.Lives, cd.Lives == 1 ? "fe" : "ves", cd.Inc),
                    GdFormat.F("Stock %d / %d, one more every %ds", st, cd.Stock, (long)cd.Rs),
                };
                if (cd.Heavy)
                    tip.Insert(2, "Heavy: mattresses can't throw it, slows work half as well");
                items[6 + slot] = new GdDict<string, object?>
                {
                    ["a"] = (long)(LtwHudIds.ASend + slot),
                    ["icon"] = GdFormat.F("c%d", k),
                    ["c"] = LtwTables.CreepCol[VisOf(k)],
                    ["name"] = GdFormat.F("SEND %s%s", NOf(k), cd.Name),
                    ["cost"] = GdFormat.F("$%d", cd.Cost),
                    ["state"] = stt,
                    ["note"] = Mmss(unl),
                    ["tip"] = tip,
                    ["stock"] = unl <= 0 ? st : -1L,
                    ["cd"] = unl <= 0 && st < cd.Stock ? (k < rf.Count ? (double)rf[k] / 100.0 : 0.0) : 0.0,
                    ["why"] = unl > 0 ? GdFormat.F("Unlocks in %s", Mmss(unl)) : (st <= 0 ? GdFormat.F("Out of stock: one more in %ds", refill) : (gold < cd.Cost ? GdFormat.F("Need $%d more", cd.Cost - gold) : "")),
                };
            }
            int pk = -1;
            if (v.UsingPad && v.CurView >= LtwHudIds.ASend && v.CurView < LtwHudIds.ASend + LtwTables.TierN)
                pk = v.Tier * LtwTables.TierN + v.CurView - LtwHudIds.ASend;
            if (pk < 0)
                return new GdDict<string, object?>();
            var pc = LtwTables.Creeps[pk];
            long punl = Math.Max(0, (long)pc.Unlock - v.Cel);
            List<object?> bar = new List<object?> { 0.0, GdFormat.F("Unlocks in %s", Mmss(punl)), new Rgba(0.5f, 0.5f, 0.55f) };
            if (punl <= 0)
                bar = new List<object?>
                {
                    Math.Min(1.0, (double)gold / pc.Cost),
                    GdFormat.F("$%d / $%d", Math.Min(gold, pc.Cost), pc.Cost),
                    gold >= pc.Cost ? new Rgba(0.3f, 0.7f, 0.35f) : new Rgba(0.75f, 0.3f, 0.3f),
                };
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("c%d", pk),
                ["c"] = LtwTables.CreepCol[VisOf(pk)],
                ["title"] = NOf(pk) + pc.Name,
                ["sub"] = GdFormat.F("To %s: %s", who, pc.Tip),
                ["stats"] = new List<object?>
                {
                    new List<string> { "HP", GdFormat.F("%d", (long)(pc.Hp * bold)) },
                    new List<string> { "Speed", GdFormat.F("%.1f", pc.Spd) },
                    new List<string> { "Armor", ArmWord(pc.Arm) },
                    new List<string> { "Lives", GdFormat.F("%d", pc.Lives) },
                    new List<string> { "Bounty", GdFormat.F("$%d", pc.Bounty) },
                    new List<string> { "Income", GdFormat.F("+%d", pc.Inc) },
                },
                ["bar"] = bar,
            };
        }
    }
}