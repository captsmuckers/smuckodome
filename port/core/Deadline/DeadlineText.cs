using System;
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
    /// Golden: deadline_text/buttons (tools/port_export/deadline_text.gd); gate: DeadlineTextTests.Buttons.
    /// </summary>
    public static class DeadlineText
    {
        /// <summary>game.gd:4811-4812 my decoded row, or an empty list.</summary>
        public static List<object> Me(DlClientView c) => throw new NotImplementedException();

        /// <summary>game.gd:4544-4552 am I carrying this gun (any slot)? its code (+100 = a COPY), or -1.</summary>
        public static int MyGun(DlClientView c, string wname) => throw new NotImplementedException();

        /// <summary>game.gd:3343-3378 lit = worth pressing for me now.</summary>
        public static bool ButtonLit(DlClientView c, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3382-3383 the hover name line.</summary>
        public static string ButtonLabel(DlClientView c, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3387-3388 the key chip under it.</summary>
        public static string ButtonChip(DlClientView c, string bid, bool lit) => throw new NotImplementedException();

        /// <summary>game.gd:3392-3496 [name line, chip] for a button.</summary>
        public static (string Name, string Chip) HoverInfo(DlClientView c, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3499-3501 what the Secret Santa costs right now (BUDGET SURPLUS: $10).</summary>
        public static int BoxPriceCl(DlClientView c) => throw new NotImplementedException();

        /// <summary>game.gd:3505-3609 an LED's text and colour, or null (no LED text: keep what it shows).</summary>
        public static (string Text, Rgba Col)? LedText(DlClientView c, string lid) => throw new NotImplementedException();
    }
}
