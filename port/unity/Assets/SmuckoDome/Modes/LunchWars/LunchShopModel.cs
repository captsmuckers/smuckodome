using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-36 (model), scripts/modes/lunch_ui.gd 747-812 / 1164-1176 / 2038-2066: the SNACK SHACK as data the panel
    /// draws. The cells (LunchItems.ShopRows of LunchItems.Order), each with its price for your current items (a
    /// recipe's parts you hold count off), whether you can buy it now (money and in your own yard), and a tick if you
    /// hold one; the wallet line ("$W", "HOME ONLY" away from your yard); the key line (keyboard or pad); the pad's
    /// highlighted cell (rows / columns; ORDER.size() + k = your item slot k, to sell). Buy / sell go out as _s_act
    /// (LunchWarsMode.RequestAct 4 / 5). It opens on the SNACK SHACK button (the shop relay) and closes with X / Esc / P.
    /// The panel itself (UI Toolkit) is part of the HUD cards.
    /// </summary>
    public sealed class LunchShopModel
    {
        public sealed class Cell
        {
            public string Key = "", Name = "";
            public int Row, Col;
            public long Price;
            public bool Afford, Owned;
            public Rgba C;
        }

        public bool Open;
        /// <summary>The pad's highlighted cell (_pad_shop): 0..ORDER-1 the shop, ORDER.Length + k your slot k.</summary>
        public int Pad;
        public readonly List<Cell> Cells = new List<Cell>();
        public string Wallet = "", Foot = "";

        public LunchShopModel()
        {
            int at = 0;
            for (int r = 0; r < LunchItems.ShopRows.Length; r++)
                for (int c = 0; c < LunchItems.ShopRows[r]; c++, at++)
                {
                    string key = LunchItems.Order[at];
                    var it = LunchItems.Items[key];
                    Cells.Add(new Cell { Key = key, Name = it.Name, Row = r, Col = c, C = it.C });
                }
        }

        /// <summary>lunch_ui.gd 799-806 _shop_rc: a cell index -&gt; [row, column].</summary>
        public static (int Row, int Col) Rc(int i)
        {
            int r = 0;
            foreach (int len in LunchItems.ShopRows)
            {
                if (i < len)
                    return (r, i);
                i -= len;
                r++;
            }
            return (LunchItems.ShopRows.Length - 1, 0);
        }

        /// <summary>lunch_ui.gd 809-813 _shop_cell: [row, column] -&gt; a cell index (the column clamped to the row).</summary>
        public static int CellAt(int row, int col)
        {
            int at = 0;
            for (int k = 0; k < row; k++)
                at += LunchItems.ShopRows[k];
            return at + Math.Clamp(col, 0, LunchItems.ShopRows[row] - 1);
        }

        /// <summary>lunch_ui.gd 2038-2066 _shop_tick: the cells, the wallet and the key line from the client state.</summary>
        public void Refresh(LunchCs? cs, int me, bool pad)
        {
            var mine = cs?.Me;
            long w = mine?.W ?? 0;
            bool home = mine != null && mine.Home == 1;
            Wallet = "$" + w + (home ? "" : "   ·   HOME ONLY");
            Foot = pad
                ? (Pad >= LunchItems.Order.Length ? "[D-PAD] PICK   ·   [R3] SELL   ·   [L3] CLOSE" : "[D-PAD] PICK   ·   [R3] BUY   ·   [D-PAD ▼] YOUR SLOTS   ·   [L3] CLOSE")
                : "[LMB] BUY   ·   [RMB] ON YOUR SLOT: SELL   ·   [Esc] / [P] CLOSE";
            var items = new List<ItemSlot?>();
            var owned = new HashSet<string>();
            if (cs != null && cs.Kids.TryGetValue(me, out var kd))
                foreach (int ii in kd.It)
                {
                    if (ii > 0 && ii - 1 < LunchItems.Order.Length)
                    {
                        string k = LunchItems.Order[ii - 1];
                        owned.Add(k);
                        items.Add(new ItemSlot { K = k, N = 1, Cd = 0.0 });
                    }
                    else
                        items.Add(null);
                }
            while (items.Count < LunchItems.Slots)
                items.Add(null);
            foreach (var c in Cells)
            {
                c.Price = LunchItems.Price(items, c.Key).Cost;
                c.Afford = w >= c.Price && home;
                c.Owned = owned.Contains(c.Key);
            }
        }

        /// <summary>lunch_ui.gd 1164-1166 _shop_click: buy (_s_act 4, the ORDER index). Returns what was asked.</summary>
        public static (int Kind, int Arg) Buy(string key) => (4, LunchItems.Idx(key));

        /// <summary>A right click on your item slot k (or R3 on it): sell (_s_act 5).</summary>
        public static (int Kind, int Arg) Sell(int slot) => (5, slot);
    }
}
