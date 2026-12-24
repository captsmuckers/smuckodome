using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/wallet_hud.gd (P4-CAS-24), the model: the wallet card top right. A coin and your SMUCKBUCKS; in SMUCKO'S
    /// also a poker chip and your CHIPS, and (once you've had a drink) the BUZZ as four little mugs. Numbers count to the
    /// new value; every change pops a "+250" / "-50" beside it; a win (Result, from the casino) flashes the chip row gold
    /// (a big win: longer). Pure state, stepped by <see cref="Tick"/>; <see cref="WalletCardView"/> draws it.
    /// </summary>
    public sealed class WalletCard
    {
        /// <summary>-1 = hidden.</summary>
        public long Coins = -1, Chips = -1;
        /// <summary>Inside SMUCKO'S: the chip row (and the buzz) show.</summary>
        public bool Casino;
        /// <summary>0..4 mugs (-1 = hidden).</summary>
        public int Buzz = -1;
        public string BuzzName = "";
        public bool Hic;

        public sealed class Pop
        {
            public string Row = "", Text = "";
            public bool Up;
            public double T;
        }

        public readonly Dictionary<string, double> Shown = new Dictionary<string, double> { ["coins"] = 0.0, ["chips"] = 0.0 };
        readonly Dictionary<string, long> _last = new Dictionary<string, long> { ["coins"] = -1, ["chips"] = -1 };
        public readonly List<Pop> Pops = new List<Pop>();
        /// <summary>(labs) every pop text, newest last (20 at most).</summary>
        public readonly List<string> ShownPops = new List<string>();
        /// <summary>The chip row's win flash (seconds left), big or not; the card's bump.</summary>
        public double Flash, Bump;
        CalmLamp _lit;
        /// <summary>The lamps of the numbers beside the rows.</summary>
        public readonly Dictionary<string, CalmLamp> PopLit = new Dictionary<string, CalmLamp>();
        /// <summary>How lit the chip row is, 0..1.</summary>
        public float Lit;
        public bool FlashBig;

        /// <summary>wallet_hud.gd:40-44 result: a bet's result from the casino: the chip row lights up softly on a win.</summary>
        public void Result(long net, bool big)
        {
            if (net > 0)
            {
                Flash = big ? 3.2 : 1.6;
                FlashBig = big;
                Bump = 1.0;
            }
        }

        /// <summary>wallet_hud.gd:47-79 _process.</summary>
        public void Tick(double dt)
        {
            foreach (var k in new[] { "coins", "chips" })
            {
                long v = k == "coins" ? Coins : Chips;
                if (v < 0)
                {
                    _last[k] = -1;
                    continue;
                }
                if (_last[k] < 0)
                    Shown[k] = v;   // (first time: no count, no pop)
                else if (v != _last[k])
                {
                    long d = v - _last[k];
                    string t = (d > 0 ? "+" : "-") + ChipsRules.Fmt(Math.Abs(d));
                    Pops.Add(new Pop { Row = k, Text = t, Up = d > 0 });
                    ShownPops.Add(t);
                    if (ShownPops.Count > 20)
                        ShownPops.RemoveAt(0);
                    if (d > 0)
                        Bump = Math.Max(Bump, 0.6);
                }
                _last[k] = v;
                // count: fast for big jumps, never longer than ~0.8 s
                double gap = v - Shown[k];
                if (Math.Abs(gap) < 0.5)
                    Shown[k] = v;
                else
                    Shown[k] = Shown[k] + gap * Math.Min(1.0, dt * 7.0) + Math.Sign(gap) * Math.Min(Math.Abs(gap), dt * 20.0);
            }
            foreach (var p in Pops)
                p.T += dt;
            Pops.RemoveAll(p => p.T >= 1.6);
            foreach (var k in new[] { "coins", "chips" })
            {
                var l = PopLit.TryGetValue(k, out var had) ? had : default;
                l.Step(Pops.Exists(p => p.Row == k), (float)dt);
                PopLit[k] = l;
            }
            Lit = _lit.Step(Flash > 0.0, (float)dt);
            Flash = Math.Max(0.0, Flash - dt);
            Bump = Math.Max(0.0, Bump - dt * 3.0);
        }

        /// <summary>wallet_hud.gd:82-90 _rows.</summary>
        public List<string> Rows()
        {
            var r = new List<string>();
            if (Coins >= 0)
                r.Add("coins");
            if (Casino && Chips >= 0)
                r.Add("chips");
            if (Casino && Buzz >= 0)
                r.Add("buzz");
            return r;
        }
    }

    /// <summary>wallet_hud.gd:93-191 _draw as UI Toolkit: the cream card top right, a row per kind (the icon, the counting
    /// number, its name; the buzz as four mugs), the rising pops, the chip row's win flash.</summary>
    public sealed class WalletCardView
    {
        public readonly VisualElement Root = new VisualElement { name = "walletcard" };
        readonly Dictionary<string, (VisualElement Row, Label Num, Label Pop)> _rows = new Dictionary<string, (VisualElement, Label, Label)>();
        readonly Dictionary<string, Label> _names = new Dictionary<string, Label>();
        readonly Label _buzz;
        readonly VisualElement _buzzRow;

        public WalletCardView()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.right = 16;
            Root.style.top = 12;
            Root.style.width = 236;
            S.Box(Root, S.Cream, 14, 3, 5);
            S.Pad(Root, 8, 6);
            foreach (var (k, icon, name, col) in new[] { ("coins", "●", "SMUCKBUCKS", S.Yellow), ("chips", "◉", "CHIPS", new Color(0.85f, 0.2f, 0.25f)) })
            {
                var row = new VisualElement { name = k };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 40;
                S.Box(row, new Color(0, 0, 0, 0), 10, 0, 0);
                var ic = S.Text(icon, 26, col, true);
                ic.style.width = 34;
                row.Add(ic);
                var num = S.Text("0", 22, S.Ink, true, "num");
                num.style.whiteSpace = WhiteSpace.NoWrap;
                num.style.flexShrink = 0;
                row.Add(num);
                var lbl = S.Text(name, 13, S.Ink, true);
                lbl.style.marginLeft = 8;
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                lbl.style.flexShrink = 0;
                row.Add(lbl);
                var pop = S.Text("", 16, S.Ink, true, "pop");
                pop.style.marginLeft = 6;
                pop.style.whiteSpace = WhiteSpace.NoWrap;
                pop.style.flexShrink = 0;
                row.Add(pop);
                Root.Add(row);
                _rows[k] = (row, num, pop);
                _names[k] = lbl;
            }
            _buzzRow = new VisualElement { name = "buzz" };
            _buzzRow.style.flexDirection = FlexDirection.Row;
            _buzzRow.style.height = 40;
            _buzzRow.style.alignItems = Align.Center;
            _buzz = S.Text("", 18, S.Ink, true);
            _buzzRow.Add(_buzz);
            Root.Add(_buzzRow);
        }

        /// <summary>Do the number, the change and the name stand in one line of the card (its 236, less the edges and the coin)?</summary>
        public static bool Fits(string num, string pop, string name) => num.Length * 14f + pop.Length * 11f + name.Length * 10.5f + 20f < 180f || pop == "";

        public void Set(WalletCard c, double clock)
        {
            var rows = c.Rows();
            S.Show(Root, rows.Count > 0);
            foreach (var kv in _rows)
            {
                bool on = rows.Contains(kv.Key);
                S.Show(kv.Value.Row, on);
                if (!on)
                    continue;
                kv.Value.Num.text = ChipsRules.Fmt((long)Math.Round(c.Shown[kv.Key]));
                WalletCard.Pop? last = null;
                foreach (var p in c.Pops)
                    if (p.Row == kv.Key)
                        last = p;
                float popLit = c.PopLit.TryGetValue(kv.Key, out var pl) ? pl.V : 0f;
                if (last != null)
                {
                    kv.Value.Pop.text = last.Text;
                    kv.Value.Pop.style.color = last.Up ? new Color(0.2f, 0.65f, 0.3f) : new Color(0.85f, 0.25f, 0.2f);
                }
                else if (popLit <= 0f)
                    kv.Value.Pop.text = "";
                // (a long number and a long "-5,000" don't both fit beside the name: the name steps aside for as long as it shows. Until 2026-12-23 "4,000" broke in two.)
                S.Show(_names[kv.Key], Fits(kv.Value.Num.text, kv.Value.Pop.text, _names[kv.Key].text));
                kv.Value.Pop.style.opacity = popLit;   // (one that comes up, stays while there are more, and fades)
                if (kv.Key == "chips")
                {
                    // (one soft fade up and away, never a blink: CalmLamp)
                    kv.Value.Row.style.backgroundColor = new Color(S.Yellow.r, S.Yellow.g, S.Yellow.b, (c.FlashBig ? 0.7f : 0.5f) * c.Lit);
                }
            }
            bool bz = rows.Contains("buzz");
            S.Show(_buzzRow, bz);
            if (bz)
                _buzz.text = new string('■', Math.Clamp(c.Buzz, 0, 4)) + new string('□', 4 - Math.Clamp(c.Buzz, 0, 4)) + "  " + c.BuzzName + (c.Hic ? "  hic!" : "");
            float bump = Mathf.Sin((float)c.Bump * Mathf.PI) * 4f;
            Root.style.scale = new Scale(new Vector3(1 + bump / 236f, 1 + bump / 236f, 1));
        }
    }
}
