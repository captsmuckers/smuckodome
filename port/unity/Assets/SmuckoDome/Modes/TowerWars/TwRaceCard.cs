using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-28, scripts/ui/ltw_race_card.gd: the builder RACE PICK card both Tower Wars modes show while the pick runs: a
    /// row of crew cards (+ RANDOM) with each crew's picture and rigs, who picked it (name chips; a RANDOM pick
    /// stays hidden), the strip underneath with the focused race's gadgets (name + role), the time left and the keys line.
    /// Keys: A / D or Left / Right (or 1-6) choose, Enter / Space lock in, R = random; mouse: hover chooses, a click locks
    /// in; pad: D-pad choose, A lock in, Y random. Chosen(r) = the mode's Pick (r = Races.N: RANDOM).
    /// </summary>
    public sealed class TwRaceCard
    {
        public const float CARD_W = 192f, CARD_H = 300f, GAP = 10f;

        public readonly List<RaceInfo> Races_ = new List<RaceInfo>();
        /// <summary>Per race: [icon id, name, role] per gadget.</summary>
        public readonly List<List<(string Icon, string Name, string Tip)>> Towers = new List<List<(string, string, string)>>();
        public Action<int> Chosen = _ => { };
        public Func<bool> KeysLive = () => true;

        /// <summary>The team game's kinds (RatIcons).</summary>
        public bool Team;
        public int Focus, Locked = -1, TimeLeft = -1;
        /// <summary>Who picked what: [name, colour, race].</summary>
        public readonly List<(string Name, Rgba C, int Race)> Picks = new List<(string, Rgba, int)>();
        public bool Shown => TimeLeft >= 0 && Races_.Count > 0;
        public int Cards => Races_.Count + 1;
        public readonly List<int> ChosenLog = new List<int>();

        public TwRaceCard(Func<int, int, int> kindFor, Func<int, string> name, Func<int, int, string> role, Func<int, int> slots)
        {
            for (int r = 0; r < Races.N; r++)
            {
                Races_.Add(Races.RaceInfos[r]);
                var row = new List<(string, string, string)>();
                for (int s = 0; s < slots(r); s++)
                {
                    int k = kindFor(r, s);
                    row.Add(("t" + k, name(k), role(r, s)));
                }
                Towers.Add(row);
            }
        }

        /// <summary>ltw_race_card.gd 193-217 show_pick: t seconds left (-1 hides), my locked race (-1 none), the picks.</summary>
        public void Show(int t, int mine, IEnumerable<(string, Rgba, int)> picks)
        {
            TimeLeft = Races_.Count > 0 ? t : -1;
            Picks.Clear();
            Picks.AddRange(picks);
            if (TimeLeft < 0)
                return;
            Locked = mine;
            if (mine >= 0)
                Focus = mine;
        }

        public void Move(int d)
        {
            Focus = ((Focus + d) % Cards + Cards) % Cards;
        }

        /// <summary>ltw_race_card.gd 264-269 _lock.</summary>
        public void Lock(int i)
        {
            if (Locked >= 0 || i < 0 || i >= Cards)
                return;
            Focus = i;
            ChosenLog.Add(i);
            Chosen(i);
        }

        /// <summary>The strip under the cards: the focused race's gadgets (RANDOM: "?" in the middle).</summary>
        public List<(string Name, string Tip)> Strip()
        {
            var o = new List<(string, string)>();
            for (int j = 0; j < 5; j++)
            {
                bool have = Focus < Towers.Count && j < Towers[Focus].Count;
                o.Add(have ? (Towers[Focus][j].Name, Towers[Focus][j].Tip) : (j == 2 ? ("?", "Any crew, by chance") : ("", "")));
            }
            return o;
        }

        public string KeysLine => Locked >= 0 ? "LOCKED IN"
            : SmuckoDome.Game.Input.InputDevices.UsingPad ? "D-pad: choose    A: lock in    Y: random" : "A / D: choose    Enter / click: lock in    R: random";

        /// <summary>ltw_race_card.gd 281-335 _input (the keyboard and pad halves; the mouse is the panel's).</summary>
        public void Tick()
        {
            if (!Shown || !KeysLive())
                return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (Locked < 0 && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) Move(-1);
                if (Locked < 0 && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) Move(1);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Lock(Focus);
                if (kb.rKey.wasPressedThisFrame) Lock(Cards - 1);
                for (int i = 0; i < Math.Min(9, Cards); i++)
                    if (Locked < 0 && kb[Key.Digit1 + i].wasPressedThisFrame)
                        Focus = i;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (Locked < 0 && pad.dpad.left.wasPressedThisFrame) Move(-1);
                if (Locked < 0 && pad.dpad.right.wasPressedThisFrame) Move(1);
                if (pad.buttonSouth.wasPressedThisFrame) Lock(Focus);
                if (pad.buttonNorth.wasPressedThisFrame) Lock(Cards - 1);
            }
        }

        // ------------------------------------------------------------------ the panel (ltw_race_card.gd 37-190)

        sealed class CardView { public VisualElement P = null!, Chips = null!; public Label Lock = null!; }
        readonly List<CardView> _cards = new List<CardView>();
        readonly List<(Label Name, Label Tip, VisualElement Pic)> _strip = new List<(Label, Label, VisualElement)>();
        Label? _time, _keys;

        static T Ig<T>(T e) where T : VisualElement { e.pickingMode = PickingMode.Ignore; return e; }

        static Label Lbl(int size, Color c, bool bold = true, float outline = 4f)
        {
            var l = Ig(new Label(""));
            l.style.fontSize = size;
            l.style.color = c;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.style.unityTextOutlineWidth = Mathf.Min(1.5f, outline * 0.25f);
            l.style.unityTextOutlineColor = new Color(0, 0, 0, 0.9f);
            return l;
        }

        static VisualElement Box(Color bg, Color border, float bw, float r)
        {
            var e = Ig(new VisualElement());
            var s = e.style;
            s.backgroundColor = bg;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = r;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = bw;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = border;
            return e;
        }

        static void At(VisualElement e, float x, float y, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        public ModeHudPanel Panel() => new ModeHudPanel { Id = "tw.race", At = HudAnchor.Full, Make = Make, Paint = Paint, Model = () => this, Shown = () => Shown };

        VisualElement Make()
        {
            var root = Ig(new VisualElement());
            int n = Cards;
            float x0 = (1280f - n * CARD_W - (n - 1) * GAP) * 0.5f;
            var title = Lbl(30, TwHud.Gold, true, 7);
            title.text = "PICK YOUR CREW";
            At(title, 0, 24, 1280, 40);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(title);
            _time = Lbl(22, TwHud.Cream, true, 5);
            At(_time, 0, 58, 1280, 28);
            _time.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(_time);
            _cards.Clear();
            for (int i = 0; i < n; i++)
            {
                bool rnd = i == Races_.Count;
                var col = rnd ? new Color(0.75f, 0.72f, 0.85f) : C(Races_[i].Col);
                var p = Box(new Color(0.12f, 0.1f, 0.19f, 0.96f), TwHud.Edge, 2, 12);
                At(p, x0 + i * (CARD_W + GAP), 92, CARD_W, CARD_H);
                p.pickingMode = PickingMode.Position;
                int ii = i;
                p.RegisterCallback<MouseEnterEvent>(_ => { if (Locked < 0) Focus = ii; });
                p.RegisterCallback<ClickEvent>(_ => Lock(ii));
                var band = Box(col * 0.85f, Color.clear, 0, 10);
                At(band, 6, 6, CARD_W - 12, 46);
                var nm = Lbl(rnd ? 22 : 20, TwHud.Cream, true, 6);
                nm.text = rnd ? "RANDOM" : Races_[i].Name;
                nm.style.position = Position.Absolute;
                nm.style.left = nm.style.right = nm.style.top = nm.style.bottom = 0;
                nm.style.unityTextAlign = TextAnchor.MiddleCenter;
                band.Add(nm);
                p.Add(band);
                var tag = Lbl(15, Color.Lerp(col, Color.white, 0.35f), true, 4);
                tag.text = rnd ? "" : Races_[i].Tag;
                At(tag, 0, 56, CARD_W, 22);
                tag.style.unityTextAlign = TextAnchor.MiddleCenter;
                p.Add(tag);
                if (rnd)
                {
                    var q = Lbl(72, TwHud.Gold, true, 8);
                    q.text = "?";
                    At(q, 0, 90, CARD_W, 90);
                    q.style.unityTextAlign = TextAnchor.MiddleCenter;
                    p.Add(q);
                }
                else
                {
                    // (the crew's five rigs together, then one by one: no letters, no list of what they do)
                    var pic = Ig(new VisualElement());
                    At(pic, 4, 78, CARD_W - 8, 104);
                    RatIcons.Put(pic, RatIcons.CrewOf(i));
                    p.Add(pic);
                    for (int j = 0; j < Towers[i].Count; j++)
                    {
                        var ic = Box(TwHud.Plum, col, 1, 5);
                        At(ic, 6 + j * 36f, 186, 35, 35);
                        var s = RatIcons.Of(Towers[i][j].Icon, Team);
                        RatIcons.Put(ic, s);
                        if (s == null)
                        {
                            var il = Lbl(14, TwHud.Cream, true, 3);
                            il.text = Towers[i][j].Name.Length > 0 ? Towers[i][j].Name.Substring(0, 1) : "";
                            il.style.position = Position.Absolute;
                            il.style.left = il.style.right = il.style.top = il.style.bottom = 0;
                            il.style.unityTextAlign = TextAnchor.MiddleCenter;
                            ic.Add(il);
                        }
                        p.Add(ic);
                    }
                }
                var chips = Ig(new VisualElement());
                chips.style.flexDirection = FlexDirection.Row;
                chips.style.flexWrap = Wrap.Wrap;
                At(chips, 6, CARD_H - 74, CARD_W - 12, 46);
                p.Add(chips);
                var lk = Lbl(15, TwHud.Green, true, 4);
                lk.text = "LOCKED IN";
                At(lk, 0, CARD_H - 26, CARD_W, 20);
                lk.style.unityTextAlign = TextAnchor.MiddleCenter;
                p.Add(lk);
                root.Add(p);
                _cards.Add(new CardView { P = p, Chips = chips, Lock = lk });
            }
            var strip = Ig(new VisualElement());
            strip.style.flexDirection = FlexDirection.Row;
            At(strip, x0, 92 + CARD_H + 16, n * CARD_W + (n - 1) * GAP, 70);
            _strip.Clear();
            for (int j = 0; j < 5; j++)
            {
                var col = Ig(new VisualElement());
                col.style.flexGrow = 1;
                col.style.flexBasis = 0;
                col.style.paddingLeft = 62;
                var pc = Ig(new VisualElement());
                At(pc, 0, 0, 58, 58);
                col.Add(pc);
                var a = Lbl(15, TwHud.Gold, true, 4);
                var b = Lbl(13, TwHud.Cream, false, 3);
                b.style.whiteSpace = WhiteSpace.Normal;
                col.Add(a);
                col.Add(b);
                strip.Add(col);
                _strip.Add((a, b, pc));
            }
            root.Add(strip);
            _keys = Lbl(15, TwHud.Muted, true, 4);
            At(_keys, 0, 92 + CARD_H + 92, 1280, 24);
            _keys.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(_keys);
            return root;
        }

        void Paint(VisualElement _)
        {
            _time!.text = GdFormat.F("0:%02d", (long)Math.Max(0, TimeLeft));
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                bool foc = i == Focus, lk = i == Locked;
                var s = c.P.style;
                s.backgroundColor = foc ? new Color(0.18f, 0.15f, 0.28f, 0.98f) : new Color(0.12f, 0.1f, 0.19f, 0.96f);
                s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = lk ? TwHud.Green : (foc ? TwHud.Gold : TwHud.Edge);
                s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = foc || lk ? 4 : 2;
                s.top = foc ? 84 : 92;
                c.Lock.style.display = lk ? DisplayStyle.Flex : DisplayStyle.None;
                c.Chips.Clear();
                foreach (var (nm, col, race) in Picks)
                    if (race == i)
                    {
                        var chip = Box(C(col) * 0.65f, C(col), 2, 6);
                        chip.style.paddingLeft = chip.style.paddingRight = 5;
                        chip.style.marginRight = 3;
                        chip.style.marginBottom = 3;
                        var l = Lbl(11, TwHud.Cream, true, 2);
                        l.text = nm.Length > 10 ? nm.Substring(0, 10) : nm;
                        chip.Add(l);
                        c.Chips.Add(chip);
                    }
            }
            var st = Strip();
            for (int j = 0; j < _strip.Count; j++)
            {
                _strip[j].Name.text = st[j].Name;
                _strip[j].Tip.text = st[j].Tip;
                RatIcons.Put(_strip[j].Pic, Focus < Towers.Count && j < Towers[Focus].Count ? RatIcons.Of(Towers[Focus][j].Icon, Team) : null);
            }
            _keys!.text = KeysLine;
        }
    }
}
