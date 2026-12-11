using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;

namespace SmuckoDome.Game.UI
{
    /// <summary>My wallet as the server last sent it (net.gd my_wallet: coins, chips, owned, outfit).</summary>
    public sealed class ClientWallet
    {
        public long Coins, Chips;
        public List<string> Owned = new List<string>();
        public GdDict<string, string> Outfit = new GdDict<string, string>();
    }

    /// <summary>
    /// P4-YARD-17, the mirror's shop (scripts/ui/shop.gd) with no UI in it; <see cref="ShopPanel"/> draws it.
    /// Tabs Body / Hats / Face / Back. Body lists the characters (free; the one you just picked is lit). The other tabs
    /// list "Nothing" and every item of that slot: WEARING / OWNED / $price / "Prize counter only" (casino chip items),
    /// dimmed when you can't afford it. Clicking something you don't own tries it on (only on your screen) and shows a
    /// Buy line; clicking something you own wears it, or takes it off when you're wearing it. The server checks every
    /// purchase (YARD-17b); this only says what to ask for.
    /// </summary>
    public sealed class ShopModel
    {
        public static readonly string[][] Tabs = { new[] { "body", "Body" }, new[] { "head", "Hats" }, new[] { "face", "Face" }, new[] { "back", "Back" } };

        public string Tab = "body", Preview = "", Picked = "", Msg = "";
        public ClientWallet Wallet = new ClientWallet();
        /// <summary>My body's resolved look right now (Looks.Resolve(look, name)).</summary>
        public string MyLook = "";
        public bool Pad;
        static Cosmetics C => Cosmetics.Catalog;

        public sealed class Entry
        {
            public string Title = "", Sub = "", Bg = "paper", Id = "";
            public int Look = -1;
            public bool Dim, Focus;
        }

        /// <summary>A request for the server (YARD-17b) or the body (set_look), or a local re-dress.</summary>
        public sealed class Ask
        {
            public string Kind = "";   // "look", "wear", "buy", "preview"
            public string Slot = "", Id = "";
            public int Look = -1;
        }

        public string Welcome() => "Try things on for free, buy what you like." + (Pad ? "  LB / RB: tabs, A: pick, X: done." : "");

        /// <summary>:127-137 open.</summary>
        public void Open()
        {
            Preview = "";
            Picked = "";
            Msg = Welcome();
        }

        /// <summary>:140-146 set_tab: a try-on of another slot comes off. Returns a re-dress ask when it did.</summary>
        public Ask? SetTab(string t)
        {
            Tab = t;
            if (Preview != "" && C.SlotOf(Preview) != t)
                return SetPreview("");
            return null;
        }

        /// <summary>:149-155 tab_step (LB / RB).</summary>
        public Ask? TabStep(int d)
        {
            int i = 0;
            for (int j = 0; j < Tabs.Length; j++)
                if (Tabs[j][0] == Tab) i = j;
            return SetTab(Tabs[(int)GdMath.PosMod(i + d, Tabs.Length)][0]);
        }

        Ask SetPreview(string id)
        {
            Preview = id;
            return new Ask { Kind = "preview", Id = id, Slot = id != "" ? C.SlotOf(id) : "" };
        }

        /// <summary>The outfit to draw on my own body: what I wear plus the try-on (:233-241 _set_preview).</summary>
        public GdDict<string, string> ShownOutfit()
        {
            var o = new GdDict<string, string>();
            foreach (var kv in Wallet.Outfit) o[kv.Key] = kv.Value;
            if (Preview != "")
                o[C.SlotOf(Preview)] = Preview;
            return o;
        }

        /// <summary>:168-210 _fill: the grid for this tab.</summary>
        public List<Entry> Entries()
        {
            var o = new List<Entry>();
            if (Tab == "body")
            {
                string cur = Looks.Valid(Picked) ? Picked : MyLook;
                for (int i = 0; i < Looks.List.Count; i++)
                {
                    bool on = Looks.List[i].Id == cur;
                    o.Add(new Entry { Title = Looks.List[i].Nice, Sub = "FREE", Bg = on ? "yellow" : "paper", Look = i, Focus = on });
                }
                return o;
            }
            string worn = Wallet.Outfit.TryGetValue(Tab, out var wv) ? wv : "";
            o.Add(new Entry { Title = "Nothing", Sub = "take it off", Bg = worn == "" && Preview == "" ? "yellow" : "paper", Id = "" });
            foreach (var id in C.InSlot(Tab))
            {
                bool owned = Wallet.Owned.Contains(id);
                bool prize = C.Currency(id) == "chips";   // casino prize counter items: bought with chips there
                string sub = worn == id ? "WEARING" : owned ? "OWNED" : prize ? "Prize counter only" : GdFormat.F("$%d", C.Price(id));
                string bg = worn == id ? "yellow" : id == Preview ? "orange_light" : owned ? "green_light" : "paper";
                o.Add(new Entry
                {
                    Title = Cosmetics.Items[id].Name, Sub = sub, Bg = bg, Id = id,
                    Dim = !owned && (prize || Wallet.Coins < C.Price(id)), Focus = id == worn || id == Preview,
                });
            }
            return o;
        }

        /// <summary>Body tab: pick a character (:181-185, hud.gd _set_look).</summary>
        public Ask PickLook(int i)
        {
            Picked = Looks.List[i].Id;
            return new Ask { Kind = "look", Look = i, Id = Picked };
        }

        /// <summary>"Nothing": take off this slot (:190-193).</summary>
        public List<Ask> PickNothing()
        {
            var o = new List<Ask>();
            if (Preview != "") o.Add(SetPreview(""));
            else o.Add(new Ask { Kind = "preview", Id = "" });
            o.Add(new Ask { Kind = "wear", Slot = Tab, Id = "" });
            return o;
        }

        /// <summary>:221-230 _on_item: own it -&gt; wear / take off; else try it on (again: take the try-on off).</summary>
        public List<Ask> PickItem(string id)
        {
            var o = new List<Ask>();
            string name = Cosmetics.Items[id].Name;
            if (Wallet.Owned.Contains(id))
            {
                o.Add(SetPreview(""));
                string worn = Wallet.Outfit.TryGetValue(Tab, out var wv) ? wv : "";
                o.Add(new Ask { Kind = "wear", Slot = Tab, Id = worn == id ? "" : id });
                Msg = GdFormat.F(worn == id ? "Took off the %s." : "Wearing the %s.", name);
            }
            else
            {
                o.Add(SetPreview(Preview != id ? id : ""));
                Msg = Preview != "" ? GdFormat.F("Trying on the %s (only you can see it until you buy it).", name) : "";
            }
            return o;
        }

        /// <summary>:244-259 _update_buy: (shown, text, enabled, green).</summary>
        public (bool Shown, string Text, bool Enabled, bool Green) BuyLine()
        {
            if (Preview == "")
                return (false, "", false, false);
            long p = C.Price(Preview);
            long shortBy = p - Wallet.Coins;
            string name = Cosmetics.Items[Preview].Name;
            if (C.Currency(Preview) == "chips")
                return (true, GdFormat.F("%s: win it at the casino prize counter (%d chips)", name, p), false, false);
            return (true, shortBy <= 0 ? GdFormat.F("Buy the %s for $%d", name, p) : GdFormat.F("%s: $%d. You need $%d more.", name, p, shortBy),
                shortBy <= 0, shortBy <= 0);
        }

        /// <summary>:262-266 _on_buy.</summary>
        public Ask? Buy() => Preview == "" ? null : new Ask { Kind = "buy", Id = Preview };

        /// <summary>:269-278 _on_wallet: the server's answer (msg: why not, or ""). Returns true when a jingle plays.</summary>
        public bool OnWallet(ClientWallet w, string msg)
        {
            Wallet = w;
            if (msg != "")
            {
                Msg = msg;
                return false;
            }
            if (Preview != "" && w.Owned.Contains(Preview))
            {
                Msg = GdFormat.F("Bought the %s! Looking good.", Cosmetics.Items[Preview].Name);
                Preview = "";
                return true;
            }
            return false;
        }

        /// <summary>:282-284 closed: back to what you're really wearing.</summary>
        public Ask? Closed() => Preview != "" ? SetPreview("") : null;

        public string CoinsText => GdFormat.F("$%d", Wallet.Coins);

        public const string EarnHint = "Earn Smuckbucks by playing: +10 a game, +30 a win,\n+15 an award, +20 a shame award.";
    }
}
