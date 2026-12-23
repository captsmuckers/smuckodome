using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/cage.gd (P4-CAS-34, over Core <see cref="CageRules"/>): the PRIZE COUNTER, a wire cage with the
    /// casino-only wearables (cosmetics "currency": "chips") on a pegboard; a counter ledge along the outside of the wire with
    /// one button under each prize: BUY (trade the chips for it and wear it), then WEAR / OFF once it's yours. An LED on the
    /// counter front shows my chips. Chips buy nothing else, ever (no Smuckbucks, no gifts); bots can't. The counter is one
    /// shared place (several can shop at once); a trade only ever reads the presser's own wallet (fair play). Each prize's
    /// name and price are printed on the ledge (world text); the prize models and the BUY / WEAR / OFF glyphs are the PC's
    /// view (<see cref="CapOf"/>, <see cref="Prizes"/>).
    /// </summary>
    public sealed class CageTable : CasinoTable
    {
        public const string Tid = "cage";
        public override string Id => Tid;
        public const double TiltDeg = 30.0;
        /// <summary>cage.gd:22 cage space: the ledge's middle, just outside the wire (at 1.2).</summary>
        public const float LedgeZ = 1.42f;

        /// <summary>The prizes (item ids), cheapest first.</summary>
        public readonly List<string> Prizes = CageRules.Prizes(Catalog());
        public int Bought;
        /// <summary>The chips LED (a display-only keypad: each viewer sees their own chips).</summary>
        public CasinoKeypad Led = null!;

        public override string PlayName() => Help.Tables.TryGetValue(Id, out var h) ? h.Name : base.PlayName();

        /// <summary>The cosmetics catalog as the cage reads it (Core Cosmetics.Items, in catalog order).</summary>
        public static List<CageItem> Catalog()
        {
            var o = new List<CageItem>();
            foreach (var kv in Cosmetics.Items)
                o.Add(new CageItem(kv.Key, kv.Value.Currency, kv.Value.Price, kv.Value.Model ?? kv.Key));
            return o;
        }

        /// <summary>cage.gd:40-46 model_names: the prize models to preload (the PC's).</summary>
        public static List<string> ModelNames() => CageRules.ModelNames(Catalog());

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static Vec3 LedgeC(int i) => L.At(CasinoRoom.Cage + new Vec3(-1.8f + i * 0.9f, 0.98f, LedgeZ));
        static float Rad(double deg) => (float)(deg * Math.PI / 180.0);
        public static Vec3 DeskN() => new Vec3(0, MathF.Cos(Rad(TiltDeg)), MathF.Sin(Rad(TiltDeg)));
        public static Vec3 DeskD() => new Vec3(0, -MathF.Sin(Rad(TiltDeg)), MathF.Cos(Rad(TiltDeg)));
        /// <summary>cage.gd:98-99 spot: where you stand to buy prize i (in front of the counter, south side).</summary>
        public static Vec3 Spot(int i) => L.At(CasinoRoom.Cage + new Vec3(-1.8f + i * 0.9f, 0, 1.95f));

        /// <summary>cage.gd:102-107 prize_at.</summary>
        public int PrizeAt(Vec3 pos)
        {
            for (int i = 0; i < Prizes.Count; i++)
            {
                var d = pos - Spot(i);
                if (Math.Abs(d.X) < 0.45f && Math.Abs(d.Z) < 0.5f && d.Y < 2.0f)
                    return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>cage.gd:50-94 build: a button under each prize, the ledge's collider, the chips LED on the counter front; a
        /// placeholder ledge.</summary>
        public override void Build()
        {
            var n = DeskN();
            var d = DeskD();
            for (int i = 0; i < Prizes.Count; i++)
            {
                var it = Cosmetics.Items[Prizes[i]];
                Btn.Add(this, "p" + i, Root, WorldButtonPose.Face(LedgeC(i) + d * 0.05f, n, -d), new ButtonOptions
                {
                    Glyph = "BUY", Label = "BUY THE " + it.Name.ToUpperInvariant(), Color = new Rgba(1.0f, 0.8f, 0.2f), Size = new Vec3(0.3f, 0.05f, 0.11f), GlyphH = 0.06,
                });
            }
            float w = Prizes.Count * 0.9f + 0.1f;
            var mid = L.At(CasinoRoom.Cage + new Vec3(-1.8f + (Prizes.Count - 1) * 0.45f, 0.98f, LedgeZ));
            Bld.Collider(Root, new Vec3(w, 0.9f, 0.3f), new Vec3(mid.X, L.C.Y + 0.45f, mid.Z - 0.05f));
            Led = new CasinoKeypad(Btn, this, "led.", 0, 0, 0);
            Led.BuildLed(Root, new Vec3(mid.X, L.C.Y + 0.6f, mid.Z + 0.09f), Vec3.UnitY, Vec3.UnitZ, 0.6f, 0.22f);   // (on the counter front)
            Led.LimText = "YOUR CHIPS";
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(w, 0.05f, 0.34f), mid - n * 0.025f, new Rgba(0.28f, 0.17f, 0.1f), new Vec3((float)TiltDeg, 0, 0), false);
            Bld.Box(Root, new Vec3(w - 0.04f, 0.86f, 0.26f), new Vec3(mid.X, L.C.Y + 0.43f, mid.Z - 0.05f), new Rgba(0.55f, 0.42f, 0.28f), default, false);
            for (int i = 0; i < Prizes.Count; i++)   // (a tinted block where each prize hangs on the pegboard: the PC puts the model there)
            {
                var tint = Cosmetics.Items[Prizes[i]].Tint ?? new Rgba(0.8f, 0.8f, 0.8f);
                Bld.Box(Root, new Vec3(0.3f, 0.2f, 0.2f), Spot(i) + new Vec3(0, 1.45f, -0.9f), tint, default, false);
                // cage.gd:62-71: the prize's name and price printed on the ledge behind its button
                var it = Cosmetics.Items[Prizes[i]];
                var l = Bld.LabelText(Root, it.Name.ToUpperInvariant() + "\n" + ChipsRules.Fmt(it.Price) + " CHIPS", LedgeC(i) - d * 0.1f + n * 0.003f, 40,
                    new Rgba(1, 0.95f, 0.7f), false, 0.036 / 40.0, 8, new Rgba(0.1f, 0.06f, 0.02f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = WText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
            }
        }

        // ------------------------------------------------------------------ server

        /// <summary>cage.gd:111-114 on_button: "p&lt;i&gt;" buys / wears / takes off prize i.</summary>
        public override void OnButton(int pid, string bid)
        {
            if (bid.Length > 1 && int.TryParse(bid.Substring(1), out int i) && i >= 0 && i < Prizes.Count)
                Trade(pid, Prizes[i]);
        }

        /// <summary>cage.gd:118-143 trade: buy (with chips) and wear, or wear / take off one you own. "" = done, else why not
        /// (wallet, chips). The wallet is the player's real one (Session.Wallets: net.gd _wallets); WalletNet.ShopDo saves it,
        /// re-dresses you and sends it.</summary>
        public string Trade(int pid, string item)
        {
            var ro = (Roster)Casino.Session.Roster;
            var wn = Casino.Session.Wallets;
            if (!wn.Wallets.TryGetValue(pid, out var e) || (ro.Players.TryGetValue(pid, out var re) && re.Bot))
                return "wallet";
            var w = e.W;
            string slot = Cosmetics.Catalog.SlotOf(item);
            if (w.Owned.Contains(item))
            {
                bool off = w.Outfit.Get(slot, "") == item;
                wn.ShopDo(pid, "wear", off ? "" : item, slot);
                Led.Flash(pid, off ? "TAKEN OFF" : "WEARING IT", new Rgba(0.6f, 0.85f, 1.0f), 2.0);
                return "";
            }
            long price = Cosmetics.Catalog.Price(item);
            long have = Casino.ChipsOf(pid);
            if (have < price)
            {
                Led.Flash(pid, ChipsRules.Fmt(price - have) + " MORE CHIPS");
                return "chips";
            }
            if (!Casino.Spend(pid, price))
                return "chips";
            w.Owned.Add(item);
            Bought++;
            wn.ShopDo(pid, "wear", item, slot);   // (saves, re-dresses you, sends the wallet)
            Led.Flash(pid, "PRIZE!\nIT'S YOURS", new Rgba(0.5f, 1.0f, 0.45f), 4.0);
            Casino.Game.Sfx("cash", Spot(0) + new Vec3(0, 1.5f, 0), 1.2, 1.2);
            Casino.Callout(GdFormat.F("%s traded %s chips for the %s", Casino.Mode.PNameOf(pid), ChipsRules.Fmt(price), Cosmetics.Items[item].Name));
            return "";
        }

        // ------------------------------------------------------------------ client

        /// <summary>cage.gd:149-154 _state_of: BUY until it's mine, then WEAR / OFF (from my own wallet copy).</summary>
        public string StateOf(int i)
        {
            string item = Prizes[i];
            var wl = Casino.Session.Wallets.Mine;
            if (wl == null || !wl.Owned.Contains(item))
                return "buy";
            return wl.Outfit.Get(Cosmetics.Catalog.SlotOf(item), "") == item ? "off" : "wear";
        }

        /// <summary>Prize i's button glyph now (BUY / WEAR / OFF): the PC's view draws it on the cap.</summary>
        public string CapOf(int i) => StateOf(i) switch { "wear" => "WEAR", "off" => "OFF", _ => "BUY" };

        /// <summary>cage.gd:157-167 _process: the LED shows my chips.</summary>
        public override void ClientTick(double dt)
        {
            if (Led == null)
                return;
            string txt = ChipsRules.Fmt(Math.Max(0, Casino.Me.Chips));
            if (Led.Status == txt)
                return;
            Led.Status = txt;
            Led.StatusCol = new Rgba(1, 0.85f, 0.3f);
            Led.Redraw(0);
        }

        /// <summary>cage.gd:170-180 button_label: the hover name follows the state.</summary>
        public override string ButtonLabel(string bid)
        {
            if (bid.Length < 2 || !int.TryParse(bid.Substring(1), out int i) || i < 0 || i >= Prizes.Count)
                return "";
            var it = Cosmetics.Items[Prizes[i]];
            return StateOf(i) switch
            {
                "wear" => "WEAR THE " + it.Name,
                "off" => "TAKE OFF THE " + it.Name,
                _ => GdFormat.F("BUY THE %s (%s CHIPS)", it.Name, ChipsRules.Fmt(it.Price)),
            };
        }

        /// <summary>cage.gd:184-188 button_lit: BUY is lit only when I have the chips.</summary>
        public override bool ButtonLit(string bid)
        {
            if (bid.Length < 2 || !int.TryParse(bid.Substring(1), out int i) || i < 0 || i >= Prizes.Count)
                return false;
            return StateOf(i) != "buy" || Casino.Me.Chips >= Cosmetics.Catalog.Price(Prizes[i]);
        }

        /// <summary>cage.gd:193-198 focus_xf: at my eyes over the prize I pressed.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int.TryParse(lp.Value.Bid.Length > 1 ? lp.Value.Bid.Substring(1) : "0", out int i);
            i = Math.Clamp(i, 0, Math.Max(0, Prizes.Count - 1));
            var c = LedgeC(i);
            var pos = c + new Vec3(0, 0.95f, 1.6f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(c + new Vec3(0, 0.55f, -0.9f) - pos), Look = true, Key = i.ToString() };
        }
    }
}
