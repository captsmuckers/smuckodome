using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// The client's mirror of the server state the button text reads (game.gd `_cl` after _c_state 4635, the perk order
    /// and my peer id). The Unity mode keeps one and refreshes it on every DlStateMsg.
    /// </summary>
    public sealed class DlClientView
    {
        /// <summary>_cl: the last state packet; null before the first one (_cl.is_empty()).</summary>
        public DlStateMsg? Cl;
        /// <summary>_cl["p"] as _c_state leaves it (DeadlineWire.DecodePlayers(UnpackPlayers(packet.P))): pid -&gt;
        /// [money, hp, max, st, bleed, perk bits, weapon name, mag, revive 0..1, other, third, reserve, reloading,
        /// [weapon codes], toner]. Numbers may be any boxed integer / double type. Empty while Cl is null.</summary>
        public GdDict<int, List<object>> P = new GdDict<int, List<object>>();
        /// <summary>_my_id() (game.gd:4807): Net.my_id() with a peer, else 1.</summary>
        public int MyId = 1;
        /// <summary>perks: the perk name at each Floor.PERKS position (the shift's seeded order).</summary>
        public List<string> Perks = new List<string>();
    }

    /// <summary>
    /// Card P4-DL-28 (+ button_lit 3343-3378 from card 26's range): what a button and its LED say on this client,
    /// game.gd:3343-3389 (button_lit, button_label, button_chip), 3392-3496 (_hover_info), 3499-3501 (box_price_cl),
    /// 3505-3609 (led_text), with the client helpers _me 4811 and _my_gun 4544 (card 07's range; no stub there).
    /// A missing packet (Cl null) reads like GDScript's <c>_cl.get(key, default)</c> on an empty dictionary.
    /// Golden: deadline_text/buttons (tools/port_export/deadline_text.gd); gate: DeadlineTextTests.Buttons.
    /// </summary>
    public static class DeadlineText
    {
        static readonly List<object> Empty = new List<object>();

        /// <summary>game.gd:4811-4812 my decoded row, or an empty list.</summary>
        public static List<object> Me(DlClientView c) => c.P.Get(c.MyId, Empty);

        /// <summary>game.gd:4544-4552 am I carrying this gun (any slot)? its code (+100 = a COPY), or -1.</summary>
        public static int MyGun(DlClientView c, string wname)
        {
            var me = Me(c);
            if (me.Count < 14)
                return -1;
            int i = Array.IndexOf(DeadlineTables.WKeys, wname);
            foreach (var x in (IEnumerable)me[13])
            {
                long code = GdVar.Int(x);
                if (code >= 0 && code % 100 == i)
                    return (int)code;
            }
            return -1;
        }

        static long I(object x) => GdVar.Int(x);
        static int Part(string[] parts, int i) => (int)GdVar.Int(parts[i]);
        static bool Pw(DlClientView c) => c.Cl != null && c.Cl.Pw;
        static string Stage(DlClientView c) => c.Cl != null ? c.Cl.S : "";
        static int BoardsN(DlClientView c) => c.Cl != null ? c.Cl.B.Length : 0;
        static bool Solo(DlClientView c) => c.P.Count == 1;
        static DlBoxWire? ClBox(DlClientView c, int spot) => c.Cl != null ? DeadlineWire.ClBox(c.Cl, spot) : null;
        static bool HasPerk(List<object> me, string pk) => me.Count > 0 && DeadlineWire.PerkList((int)I(me[5])).Contains(pk);
        static int NPerks(List<object> me) => DeadlineWire.PerkList((int)I(me[5])).Count;

        /// <summary>game.gd:3343-3378 lit = worth pressing for me now (dark: open, elsewhere, full, no power).</summary>
        public static bool ButtonLit(DlClientView c, string bid)
        {
            if (c.Cl == null)
                return true;
            var cl = c.Cl;
            var me = Me(c);
            if (me.Count == 0 || I(me[3]) != (int)DlSt.Up)
                return false;
            var parts = bid.Split('.');
            bool pw = cl.Pw;
            switch (parts[0])
            {
                case "win":
                {
                    int i = Part(parts, 1);
                    return i < cl.B.Length && cl.B[i] < Floor.BoardsPerWindow;
                }
                case "breaker":
                    return !pw;
                case "clockout":
                    return cl.S == "elevator";
                case "perk":
                {
                    string pk = c.Perks[Part(parts, 1)];
                    return (pw || (Solo(c) && pk == "LAZARUS PILLS")) && !DeadlineWire.PerkList((int)I(me[5])).Contains(pk);
                }
                case "copier":
                {
                    var cp = cl.Cp;
                    return pw && (cp.State == "idle" || cp.State == "jam" || (cp.State == "ready" && cp.Owner == c.MyId));
                }
                case "trap":
                {
                    int i = Part(parts, 1);
                    return pw && (cl.Tr.Count <= i || cl.Tr[i].State == "ready");
                }
                case "box":
                {
                    var bx = ClBox(c, Part(parts, 1));
                    return bx != null && (bx.State == "idle" || bx.State == "offer");
                }
                case "safe":
                    return !cl.Egg.Safe;
            }
            return true;
        }

        /// <summary>game.gd:3382-3383 the hover name line: what it is and what it does.</summary>
        public static string ButtonLabel(DlClientView c, string bid) => HoverInfo(c, bid).Name;

        /// <summary>game.gd:3387-3388 the key chip under it: what a press does and costs, or why not now.</summary>
        public static string ButtonChip(DlClientView c, string bid, bool lit) => HoverInfo(c, bid).Chip;

        /// <summary>game.gd:3392-3496 [name line, chip] for a button, from the synced state.</summary>
        public static (string Name, string Chip) HoverInfo(DlClientView c, string bid)
        {
            var parts = bid.Split('.');
            var me = Me(c);
            long money = me.Count > 0 ? I(me[0]) : 0;
            bool pw = Pw(c);
            const string use = "{use}";
            int i = parts.Length > 1 ? Part(parts, 1) : 0;
            var cl = c.Cl;
            switch (parts[0])
            {
                case "door":
                {
                    var dd = Floor.Doors[i];
                    int far = Floor.DoorFarRoom(dd, parts.Length > 2 && parts[2] == "0" ? 1.0 : -1.0);
                    bool deb = dd.Debris;
                    string nm = GdFormat.F("%s TO %s", deb ? "DEBRIS" : "DOOR", Floor.Rooms[far].Name);
                    int paid = cl != null && i < cl.D.Length ? cl.D[i] : 0;
                    long rest = dd.Price - paid;
                    string verb = deb ? "clear" : "open";
                    if (money >= rest)
                        return (nm, GdFormat.F("%s %s $%d", use, verb, rest));
                    if (money >= 250)
                        return (nm, GdFormat.F("%s chip in $250    $%d / %d", use, paid, dd.Price));
                    return (nm, GdFormat.F("NEED $%d", rest));
                }
                case "wall":
                {
                    string wname = Floor.WallBuys[i].Name;
                    var spec = DeadlineTables.Weapons[wname];
                    int price = spec.Price ?? 0;
                    string nm2 = GdFormat.F("%s  ·  %s", wname, Floor.GunShort.Get(wname, ""));
                    if (wname == "FRAG GRENADES")
                    {
                        if (me.Count > 14 && I(me[14]) >= DeadlineTables.NadeMax)
                            return (nm2, GdFormat.F("FULL (%d)", DeadlineTables.NadeMax));
                        return (nm2, money >= price ? GdFormat.F("%s buy $%d", use, price) : GdFormat.F("NEED $%d", price));
                    }
                    int have = MyGun(c, wname);
                    if (have >= 0)
                    {
                        int rp = have >= 100 ? DeadlineTables.CopyRefill : spec.Refill ?? 0;
                        return (GdFormat.F("%s AMMO", have >= 100 ? DeadlineTables.CopyNames.Get(wname, wname) : wname),
                            money >= rp ? GdFormat.F("%s ammo $%d", use, rp) : GdFormat.F("NEED $%d", rp));
                    }
                    return (nm2, money >= price ? GdFormat.F("%s buy $%d", use, price) : GdFormat.F("NEED $%d", price));
                }
                case "perk":
                {
                    string pk = c.Perks[i];
                    bool solo = Solo(c);
                    string what = solo && pk == "LAZARUS PILLS" ? "PICK YOURSELF UP" : Floor.PerkShort.Get(pk, "");
                    string nm3 = GdFormat.F("%s  ·  %s", pk, what);
                    if (HasPerk(me, pk))
                        return (nm3, "HAVE IT");
                    if (!pw && !(solo && pk == "LAZARUS PILLS"))
                        return (nm3, "NO POWER");
                    if (me.Count > 0 && NPerks(me) >= DeadlineTables.MaxPerks)
                        return (nm3, GdFormat.F("MAX %d PERKS", DeadlineTables.MaxPerks));
                    int p2 = DeadlineRules.PerkPrice(pk, solo);
                    return (nm3, money >= p2 ? GdFormat.F("%s buy $%d", use, p2) : GdFormat.F("NEED $%d", p2));
                }
                case "breaker":
                    if (pw)
                        return ("POWER  ·  ON", "ON");
                    return ("POWER  ·  PERKS, AUGMENTOR, TRAPS", GdFormat.F("%s turn on", use));
                case "box":
                {
                    var bx = ClBox(c, i);
                    int bp = BoxPriceCl(c);
                    if (bx != null)
                    {
                        switch (bx.State)
                        {
                            case "spin":
                                return ("BLACK BUDGET", "ROLLING");
                            case "offer":
                                if (bx.Owner == c.MyId || bx.T >= 8.0)
                                    return (GdFormat.F("BLACK BUDGET  ·  %s", bx.Item), GdFormat.F("%s take", use));
                                return (GdFormat.F("BLACK BUDGET  ·  %s", bx.Item), GdFormat.F("NOT YOURS %d", GdMath.CeilI(8.0 - bx.T)));
                        }
                    }
                    return ("BLACK BUDGET  ·  RANDOM GUN", money >= bp ? GdFormat.F("%s spin $%d", use, bp) : GdFormat.F("NEED $%d", bp));
                }
                case "copier":
                {
                    const string nm4 = "THE AUGMENTOR  ·  UPGRADES YOUR GUN";
                    if (!pw)
                        return (nm4, "NO POWER");
                    if (cl != null)
                    {
                        var cp = cl.Cp;
                        switch (cp.State)
                        {
                            case "copy":
                                return (nm4, "AUGMENTING");
                            case "jam":
                                return (nm4, GdFormat.F("%s whack it %d/3", use, cp.Slaps));
                            case "ready":
                                return cp.Owner == c.MyId ? (nm4, GdFormat.F("%s take", use)) : (nm4, "NOT YOURS");
                        }
                    }
                    int cpp = DeadlineTables.CopierPrice;
                    return (nm4, money >= cpp ? GdFormat.F("%s upgrade $%d", use, cpp) : GdFormat.F("NEED $%d", cpp));
                }
                case "trap":
                {
                    string nm5 = GdFormat.F("%s  ·  %s %d s", Floor.Traps[i].Name, i < Floor.TrapShort.Length ? Floor.TrapShort[i] : "",
                        (long)DeadlineTables.TrapOn);
                    if (!pw)
                        return (nm5, "NO POWER");
                    var tr = cl!.Tr;
                    if (tr.Count > i && tr[i].State == "on")
                        return (nm5, "ON");
                    if (tr.Count > i && tr[i].State == "cool")
                        return (nm5, "COOLING DOWN");
                    int tp = DeadlineTables.TrapPrice;
                    return (nm5, money >= tp ? GdFormat.F("%s start $%d", use, tp) : GdFormat.F("NEED $%d", tp));
                }
                case "win":
                {
                    int n = i < BoardsN(c) ? cl!.B[i] : Floor.BoardsPerWindow;
                    string nm6 = GdFormat.F("WINDOW  ·  %d/%d BOARDS", n, Floor.BoardsPerWindow);
                    if (n >= Floor.BoardsPerWindow)
                        return (nm6, "BOARDED UP");
                    return (nm6, GdFormat.F("hold %s rebuild +$10", use));
                }
                case "pa":
                    return ("PA  ·  EVERYONE HEARS YOU 10 s", GdFormat.F("%s talk", use));
                case "clockout":
                    if (Stage(c) != "elevator")
                        return ("CLOCK OUT  ·  THE ELEVATOR ISN'T HERE", "");
                    return ("CLOCK OUT  ·  CASH OUT AND RIDE DOWN", GdFormat.F("%s leave now", use));
                case "safe":
                    return ("SAFE", "");
            }
            return ("", "");
        }

        /// <summary>game.gd:3499-3501 what the Secret Santa costs right now (BUDGET SURPLUS: $10).</summary>
        public static int BoxPriceCl(DlClientView c) =>
            c.Cl != null && c.Cl.Fx.SurplusT > 0.0 ? DeadlineTables.SurplusPrice : DeadlineTables.BoxPrice;

        /// <summary>game.gd:3505-3609 an LED's text and colour from the synced state (prices go green when you can pay,
        /// amber = chip in, red = short), or null.</summary>
        public static (string Text, Rgba Col)? LedText(DlClientView c, string lid)
        {
            if (c.Cl == null)
                return null;
            var cl = c.Cl;
            var me = Me(c);
            long money = me.Count > 0 ? I(me[0]) : 0;
            bool pw = cl.Pw;
            var parts = lid.Split('.');
            Rgba Pay(long price) => money >= price ? DeadlineRules.BtnOk : DeadlineRules.BtnShort;
            switch (parts[0])
            {
                case "door":
                {
                    int d = Part(parts, 1);
                    if (d >= cl.D.Length)
                        return null;
                    int price = Floor.Doors[d].Price;
                    long rest = price - cl.D[d];
                    var col = money >= rest ? DeadlineRules.BtnOk : (money >= 250 ? DeadlineRules.BtnChip : DeadlineRules.BtnShort);
                    return (cl.D[d] == 0 ? GdFormat.F("$%d", rest) : GdFormat.F("$%d / %d", cl.D[d], price), col);
                }
                case "wall":
                {
                    string wname = Floor.WallBuys[Part(parts, 1)].Name;
                    var spec = DeadlineTables.Weapons[wname];
                    int price = spec.Price ?? 0;
                    if (wname == "FRAG GRENADES")
                    {
                        if (me.Count > 14 && I(me[14]) >= DeadlineTables.NadeMax)
                            return ("FULL", DeadlineRules.BtnDim);
                        return (GdFormat.F("$%d", price), Pay(price));
                    }
                    int have = MyGun(c, wname);
                    if (have >= 0)
                    {
                        int rp = have >= 100 ? DeadlineTables.CopyRefill : spec.Refill ?? 0;
                        return (GdFormat.F("AMMO $%d", rp), Pay(rp));
                    }
                    return (GdFormat.F("$%d", price), Pay(price));
                }
                case "perk":
                {
                    string pk = c.Perks[Part(parts, 1)];
                    bool solo = Solo(c);
                    string nm = pk.Replace("OFFICE ", "").Replace("SECOND ", "2ND ").Replace("DRIVE-THRU ", "");
                    if (HasPerk(me, pk))
                        return (GdFormat.F("%s\nHAVE IT", nm), DeadlineRules.BtnChip);
                    if (!pw && !(solo && pk == "LAZARUS PILLS"))
                        return (GdFormat.F("%s\nNO POWER", nm), DeadlineRules.BtnDim);
                    if (me.Count > 0 && NPerks(me) >= DeadlineTables.MaxPerks)
                        return (GdFormat.F("%s\nMAX %d", nm, DeadlineTables.MaxPerks), DeadlineRules.BtnDim);
                    int p2 = DeadlineRules.PerkPrice(pk, solo);
                    return (GdFormat.F("%s\n$%d", nm, p2), Pay(p2));
                }
                case "breaker":
                    return pw ? ("POWER ON", DeadlineRules.BtnOk) : ("POWER", DeadlineRules.BtnShort);
                case "box":
                {
                    var bx = ClBox(c, Part(parts, 1)) ?? cl.Bx;   // (no box at this spot: its hidden LED keeps the price)
                    switch (bx.State)
                    {
                        case "spin":
                            return ("?", DeadlineRules.BtnChip);
                        case "offer":
                            if (bx.Owner == c.MyId)
                                return ("TAKE IT", DeadlineRules.BtnOk);
                            if (bx.T >= 8.0)
                                return ("ANYONE", DeadlineRules.BtnOk);
                            return (GdFormat.Str(GdMath.CeilI(8.0 - bx.T)), DeadlineRules.BtnChip);
                    }
                    int bp = cl.Fx.SurplusT > 0.0 ? DeadlineTables.SurplusPrice : DeadlineTables.BoxPrice;
                    return (GdFormat.F("$%d", bp), Pay(bp));
                }
                case "copier":
                {
                    var cp = cl.Cp;
                    if (!pw)
                        return ("NO POWER", DeadlineRules.BtnDim);
                    switch (cp.State)
                    {
                        case "copy":
                            return ("AUGMENTING", DeadlineRules.BtnChip);
                        case "jam":
                            return (GdFormat.F("JAM %d/3", cp.Slaps), DeadlineRules.BtnShort);
                        case "ready":
                            long left = GdMath.CeilI(DeadlineTables.TrayT - cp.T);
                            return cp.Owner == c.MyId ? (GdFormat.F("TAKE %d", left), DeadlineRules.BtnOk) : (GdFormat.F("MOD %d", left), DeadlineRules.BtnChip);
                    }
                    return (GdFormat.F("$%d", DeadlineTables.CopierPrice), Pay(DeadlineTables.CopierPrice));
                }
                case "clockout":
                {
                    double el = cl.El;
                    if (cl.S != "elevator" || el < 0.0)
                        return ("NOT HERE", DeadlineRules.BtnDim);
                    return el <= DeadlineTables.ElWarn ? (GdFormat.F("DOWN IN %d", GdMath.CeilI(el)), DeadlineRules.BtnShort) : ("CLOCK OUT", DeadlineRules.BtnOk);
                }
                case "trap":
                {
                    int i = Part(parts, 1);
                    if (!pw)
                        return ("NO POWER", DeadlineRules.BtnDim);
                    if (cl.Tr.Count > i)
                    {
                        var t = cl.Tr[i];
                        if (t.State == "on")
                            return (GdFormat.F("ON %d", GdMath.CeilI(t.T)), DeadlineRules.BtnOk);
                        if (t.State == "cool")
                            return (GdFormat.F("%d:%02d", (long)t.T / 60, (long)t.T % 60), DeadlineRules.BtnDim);
                    }
                    return (GdFormat.F("$%d", DeadlineTables.TrapPrice), Pay(DeadlineTables.TrapPrice));
                }
                case "pa":
                    return ("PA", DeadlineRules.BtnChip);
                case "safe":
                {
                    var eg = cl.Egg;
                    return eg.Safe ? ("OPEN", DeadlineRules.BtnOk) : (GdFormat.F("%d/3", eg.Cards), eg.Cards >= 3 ? DeadlineRules.BtnChip : DeadlineRules.BtnDim);
                }
                case "win":
                {
                    int w = Part(parts, 1);
                    if (w >= cl.B.Length)
                        return null;
                    return (GdFormat.F("%d/%d", (int)cl.B[w], Floor.BoardsPerWindow), cl.B[w] >= Floor.BoardsPerWindow ? DeadlineRules.BtnOk : DeadlineRules.BtnShort);
                }
            }
            return null;
        }
    }
}
