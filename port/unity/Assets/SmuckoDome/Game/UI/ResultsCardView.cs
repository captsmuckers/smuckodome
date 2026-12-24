using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-S-UI-09 / section 7 item #12: scripts/ui/results_card.gd, the end-of-match results card, in UI Toolkit (it was an
    /// IMGUI list over the yard, so the world signs read through it). Data: Core Results.Build (results.gd).
    ///   Free-for-all / 1 vs All / Co-op: a podium for the top three (2nd, 1st, 3rd on pedestals), everyone else as small
    ///     cards in a grid below, best first. Teams: two columns under their colour banners (name, score, WIN), the players
    ///     as cards; a teamless helper under both. Ended early: a NO PAYOUT stamp.
    ///   Every card: place, portrait, name, the mode's number (round pips for best-of-3), award chips (gold fame, red shame;
    ///   hover one for its title and detail), the MVP badge, YOU / BOT, and the Smuckbucks they were paid counting up with a
    ///   coin bounce. Your own pay counts up in the footer (it replaces the toast), with the Tab chip and the bar to the yard.
    ///   Hold Tab for the mode's full results text; hover a card for its numbers. Revealed from last place up, the podium
    ///   last; the whole card scales down to fit (16 players at 1280 x 720).
    /// The portraits are portrait.gd's (Portrait.cs: the real character, live on the podium, a still head on the cards);
    /// where nothing draws, Godot's no-texture path (the name's initial on the player's colour).
    /// </summary>
    public sealed class ResultsCardView
    {
        public static readonly Color Gold = Hex(0xffd23f), GoldDk = Hex(0xc98a00), Shame = Hex(0xef476f), ShameDk = Hex(0x9e1f3f), Coin = Hex(0xf5b82e);
        static readonly Color CoinHi = Hex(0xffd76a), CoinInk = Hex(0x8a5a00), PayInk = Hex(0x7a5200), MeBg = Hex(0xfff1b0), Silver = Hex(0xd9dde6);
        static readonly Color[] Medal = { Hex(0xffd23f), Hex(0xd9dde6), Hex(0xe3a36b) };
        static readonly float[] Ped = { 66f, 44f, 28f };
        public const double CountAt = 1.6, CountLen = 1.1;

        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        public readonly VisualElement Root = new VisualElement { name = "results" };
        public ResultsCard? Data;
        public int Me;
        public double T;
        /// <summary>(labs) what the cards show: name, rank, pay, mvp, awards, team, win, pid.</summary>
        public readonly List<(string Name, int Rank, long Pay, bool Mvp, int Awards, int Team, bool Win, int Pid)> ShownRows = new List<(string, int, long, bool, int, int, bool, int)>();
        /// <summary>(labs) the footer's number (-1: not playing, WATCHING).</summary>
        public long MyPay = -1;
        public float Scale = 1f;
        public bool DetailsOpen;
        public Func<string> TabKey = () => "Tab";
        /// <summary>The coin landed in the footer (the "cash" sound plays once).</summary>
        public bool CoinDone;
        public Action<string, double> Sound = (ev, vol) => { };

        VisualElement? _box, _details, _tip;
        /// <summary>The portraits on the cards (portrait.gd), disposed with the card.</summary>
        public readonly List<Portrait> Portraits = new List<Portrait>();
        /// <summary>How a portrait is made (Portrait.Make; labs may swap it).</summary>
        public Func<ResultsRow, Vector2Int, string, string, bool, Portrait?> MakePortrait = (r, px, shot, anim, live) =>
            Portrait.Make(r.Look, r.Outfit, r.Team >= 0 ? r.Tcol : (Rgba?)null, px, shot, anim, live);
        Label? _tipL;
        readonly List<Piece> _cards = new List<Piece>();
        readonly List<Action> _ticks = new List<Action>();

        public ResultsCardView()
        {
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            Root.style.display = DisplayStyle.None;
            Root.pickingMode = PickingMode.Position;
            Root.RegisterCallback<PointerMoveEvent>(e => Hover(e.position));
            Root.RegisterCallback<PointerLeaveEvent>(_ => Hover(null));
        }

        public void Clear()
        {
            foreach (var p in Portraits)
                p.Dispose();
            Portraits.Clear();
            Root.Clear();
            Root.style.display = DisplayStyle.None;
            Data = null;
            ShownRows.Clear();
            MyPay = -1;
            _cards.Clear();
            _ticks.Clear();
            _box = _details = _tip = null;
        }

        /// <summary>results_card.gd:54-106 show_data.</summary>
        public void Show(ResultsCard d, int me)
        {
            Clear();
            Data = d;
            Me = me;
            T = 0.0;
            CoinDone = false;
            Root.style.display = DisplayStyle.Flex;
            var dim = Abs(new VisualElement { name = "dim" }, 0, 0);
            dim.style.right = dim.style.bottom = 0;
            dim.style.backgroundColor = new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.5f);
            dim.pickingMode = PickingMode.Ignore;
            Root.Add(dim);
            _box = new VisualElement { name = "box" };
            _box.style.position = Position.Absolute;
            _box.style.alignItems = Align.Center;
            _box.style.transformOrigin = new TransformOrigin(0, 0);
            _box.pickingMode = PickingMode.Ignore;
            Root.Add(_box);
            _box.Add(Header());
            foreach (var r in d.Rows)
            {
                ShownRows.Add((r.Name, r.Rank, r.Pay, r.Mvp, r.Awards.Count, r.Team, r.Win, r.Pid));
                if (r.Pid == me)
                    MyPay = r.Pay;
            }
            if (d.Kind == "early")
                _box.Add(Stamp());
            else if (d.Layout == "teams")
                BuildTeams(d.Rows);
            else
                BuildFfa(d.Rows);
            _box.Add(Footer());
            // Tab: the mode's own results text
            _details = S.Pad(S.Box(new VisualElement { name = "details" }, S.Cream, 14, 3, 6), 24, 16);
            _details.style.position = Position.Absolute;
            _details.pickingMode = PickingMode.Ignore;
            var dl = Txt(d.Details, 17, S.Ink, 0, "details_text");
            dl.style.position = Position.Relative;
            dl.style.unityTextAlign = TextAnchor.UpperCenter;
            _details.Add(dl);
            _details.style.display = DisplayStyle.None;
            Root.Add(_details);
            // the hover tip
            _tip = S.Pad(S.Box(new VisualElement { name = "tip" }, S.Paper, 8, 2, 2), 8, 4);
            _tip.style.position = Position.Absolute;
            _tip.pickingMode = PickingMode.Ignore;
            _tipL = Txt("", 14, S.Ink, 0, "tip_text");
            _tipL.style.position = Position.Relative;
            _tip.Add(_tipL);
            _tip.style.display = DisplayStyle.None;
            Root.Add(_tip);
            // reveal from last place up, the podium last
            var order = new List<Piece>(_cards);
            order.Reverse();
            double step = Math.Min(0.12, 1.4 / Math.Max(1.0, order.Count));
            for (int i = 0; i < order.Count; i++)
                order[i].At = 0.2 + i * step;
        }

        /// <summary>results_card.gd:228-239 _process + :209-221 _fit: the clock, the details on Tab, the reveal, the coin.</summary>
        public void Tick(double dt, bool tabHeld)
        {
            if (Data == null)
                return;
            T += dt;
            Fit();
            if (_details != null)
                _details.style.display = tabHeld && Data.Details != "" ? DisplayStyle.Flex : DisplayStyle.None;
            DetailsOpen = tabHeld && Data.Details != "";
            foreach (var a in _ticks)
                a();
            if (!CoinDone && MyPay > 0 && T > CountAt + CountLen)
            {
                CoinDone = true;
                Sound("cash", 0.7);
            }
        }

        /// <summary>Scale the whole card down until it fits (the screen less 32 x 24), and centre it.</summary>
        void Fit()
        {
            if (_box == null)
                return;
            float vw = Root.resolvedStyle.width, vh = Root.resolvedStyle.height;
            float mw = _box.resolvedStyle.width, mh = _box.resolvedStyle.height;
            if (float.IsNaN(vw) || float.IsNaN(mw) || mw <= 0f || mh <= 0f || vw <= 0f)
                return;
            Scale = FitScale(new Vector2(vw, vh), new Vector2(mw, mh));
            _box.style.scale = new StyleScale(new Vector2(Scale, Scale));
            _box.style.left = Mathf.Floor((vw - mw * Scale) * 0.5f);
            _box.style.top = Mathf.Floor((vh - mh * Scale) * 0.5f);
            if (_details != null)
            {
                float dw = _details.resolvedStyle.width, dh = _details.resolvedStyle.height;
                if (!float.IsNaN(dw))
                {
                    _details.style.left = Mathf.Floor((vw - dw) * 0.5f);
                    _details.style.top = Mathf.Floor((vh - dh) * 0.5f);
                }
            }
        }

        /// <summary>results_card.gd:216: min(1, (w - 32) / box w, (h - 24) / box h).</summary>
        public static float FitScale(Vector2 screen, Vector2 box) =>
            Mathf.Min(1f, Mathf.Min((screen.x - 32f) / Mathf.Max(box.x, 1f), (screen.y - 24f) / Mathf.Max(box.y, 1f)));

        /// <summary>(labs) the card's natural size (before the fit), NaN before layout.</summary>
        public Vector2 BoxSize => _box == null ? new Vector2(float.NaN, float.NaN) : new Vector2(_box.resolvedStyle.width, _box.resolvedStyle.height);

        // ------------------------------------------------------------------ pure helpers (results_card.gd)

        /// <summary>:243-246 count: a row's pay counting up, 0..pay from 0.35 s after its reveal over 0.9 s.</summary>
        public static long Count(long pay, double since)
        {
            if (pay <= 0)
                return Math.Max(pay, 0);
            return (long)Math.Round(pay * Math.Clamp((since - 0.35) / 0.9, 0.0, 1.0), MidpointRounding.AwayFromZero);
        }

        /// <summary>:393-397 val_text.</summary>
        public static string ValText(double v, string unit)
        {
            if (v < 0.0 || unit == "")
                return "";
            string n = Math.Abs(v - Math.Round(v)) < 1e-6 ? ((long)Math.Round(v)).ToString(System.Globalization.CultureInfo.InvariantCulture) : GdFormat.F("%.1f", v);
            return unit == "$" ? "$" + n : n + " " + unit;
        }

        /// <summary>:400-403 ordinal.</summary>
        public static string Ordinal(int n)
        {
            if (n % 100 >= 11 && n % 100 <= 13)
                return n + "TH";
            return n + new[] { "TH", "ST", "ND", "RD", "TH", "TH", "TH", "TH", "TH", "TH" }[((n % 10) + 10) % 10];
        }

        /// <summary>:406-414 tip_for.</summary>
        public static string TipFor(ResultsRow r)
        {
            var parts = new List<string> { r.Name };
            if (r.Secs > 0)
                parts.Add(GdFormat.F("%d:%02d in play", r.Secs / 60, r.Secs % 60));
            if (r.Total > 0 || r.Pts > 0)
                parts.Add(GdFormat.F("+%d party pts (%d total)", r.Pts, r.Total));
            if (r.Mvp)
                parts.Add(GdFormat.F("MVP +%d", r.MvpPay));
            return string.Join("\n", parts);
        }

        /// <summary>:417-419 tip_award.</summary>
        public static string TipAward((string Title, string Kind, string Detail) a) =>
            a.Title + (a.Detail != "" ? "\n" + a.Detail : "") + (a.Kind == "shame" ? "\n(shame)" : "");

        /// <summary>:131-133 the grid's columns for the cards under the podium.</summary>
        public static int GridCols(int rest)
        {
            int cols = rest <= 2 ? 1 : (rest <= 6 ? 2 : (rest <= 12 ? 3 : 4));
            if (rest > 2 && rest <= 3)
                cols = 3;
            return cols;
        }

        /// <summary>:705-715 the ribbon's colour: gold, red for an early end / GAME OVER, grey for a draw, green for NAILED
        /// IT!, the winning team's colour.</summary>
        public static Color RibbonColor(ResultsCard d)
        {
            var col = Gold;
            if (d.Kind == "early" || d.Head == "GAME OVER")
                col = Shame;
            else if (d.Head == "DRAW" || d.Head == "NO WINNER")
                col = Hex(0xb8b3c7);
            else if (d.Head == "NAILED IT!")
                col = S.Green;
            foreach (var tm in d.Teams)
                if (tm.Won)
                    col = C(tm.Color);
            return col;
        }

        // ------------------------------------------------------------------ building blocks

        static T Abs<T>(T e, float x, float y) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            return e;
        }

        /// <summary>A bold label (Godot's ResultsCard.text); outline &gt; 0: the ink rim.</summary>
        static Label Txt(string text, int size, Color col, float outline = 0f, string name = "")
        {
            var l = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.position = Position.Absolute;
            s.fontSize = size;
            s.color = col;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.whiteSpace = WhiteSpace.NoWrap;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            if (outline > 0f)
            {
                s.unityTextOutlineWidth = Mathf.Min(2.5f, outline * 0.3f);
                s.unityTextOutlineColor = S.Ink;
            }
            return l;
        }

        /// <summary>A label centred in [x, x + w] with its baseline near y (Godot draws at the baseline).</summary>
        static Label TxtAt(string text, int size, Color col, float x, float baseline, float w = -1f, float outline = 0f, TextAnchor align = TextAnchor.UpperLeft, string name = "")
        {
            var l = Txt(text, size, col, outline, name);
            l.style.left = x;
            l.style.top = baseline - size * 0.95f;
            if (w > 0f)
            {
                l.style.width = w;
                l.style.unityTextAlign = align;
                l.style.overflow = Overflow.Hidden;
            }
            return l;
        }

        static VisualElement BoxAt(float x, float y, float w, float h, Color bg, float radius, float border, float shadow, Color? edge = null)
        {
            var b = S.Box(new VisualElement { pickingMode = PickingMode.Ignore }, bg, radius, border, shadow, edge);
            Abs(b, x, y);
            b.style.width = w;
            b.style.height = h;
            return b;
        }

        /// <summary>A drawn layer (Painter2D) the size of its parent.</summary>
        static VisualElement Ink(Action<Painter2D> draw, string name = "")
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
            e.generateVisualContent += mgc => draw(mgc.painter2D);
            return e;
        }

        // ---- Painter2D shapes (results_card.gd:276-390)

        static void Circle(Painter2D p, Vector2 c, float r, Color col)
        {
            if (r <= 0f)
                return;
            p.fillColor = col;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        static void Poly(Painter2D p, IList<Vector2> pts, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++)
                p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();
        }

        static void Rect(Painter2D p, float x, float y, float w, float h, Color col) =>
            Poly(p, new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, col);

        static void ArcStroke(Painter2D p, Vector2 c, float r, float a0, float a1, Color col, float width)
        {
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, r, a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg);
            p.Stroke();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Color col, float width)
        {
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        /// <summary>:276-283 coin (the "$" is a label beside it: Coin()).</summary>
        static void CoinShape(Painter2D p, Vector2 c, float r)
        {
            Circle(p, c + new Vector2(1.5f, 2f), r, new Color(0, 0, 0, 0.25f));
            Circle(p, c, r, S.Ink);
            Circle(p, c, r - Mathf.Max(1.5f, r * 0.18f), Coin);
            Circle(p, c, r - Mathf.Max(3f, r * 0.4f), CoinHi);
        }

        /// <summary>:286-298 star.</summary>
        static void Star(Painter2D p, Vector2 c, float r, Color col, bool ink = true)
        {
            if (r < 1f)
                return;
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? r : r * 0.45f);
            }
            if (ink)
            {
                var big = new Vector2[10];
                for (int i = 0; i < 10; i++)
                    big[i] = pts[i] + (pts[i] - c).normalized * 2.2f;
                Poly(p, big, S.Ink);
            }
            Poly(p, pts, col);
        }

        /// <summary>:302-321 icon: fame = a gold star disc, shame = a red splat face, win = a trophy, mvp = the badge.</summary>
        static void Icon(Painter2D p, string kind, Vector2 c, float r)
        {
            switch (kind)
            {
                case "fame":
                    Circle(p, c, r, S.Ink);
                    Circle(p, c, r - 2f, Gold);
                    Star(p, c, r * 0.62f, Color.white, false);
                    break;
                case "shame":
                    Circle(p, c, r, S.Ink);
                    Circle(p, c, r - 2f, Shame);
                    float e = r * 0.28f;
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var ec = c + new Vector2(sx * r * 0.36f, -r * 0.18f);
                        Line(p, ec - new Vector2(e, e) * 0.6f, ec + new Vector2(e, e) * 0.6f, Color.white, 2f);
                        Line(p, ec + new Vector2(-e, e) * 0.6f, ec + new Vector2(e, -e) * 0.6f, Color.white, 2f);
                    }
                    ArcStroke(p, c + new Vector2(0, r * 0.55f), r * 0.32f, Mathf.PI * 1.15f, Mathf.PI * 1.85f, Color.white, 2f);
                    break;
                case "win":
                    Trophy(p, c, r);
                    break;
                case "mvp":
                    MvpRosette(p, c, r);
                    break;
            }
        }

        /// <summary>:324-337 trophy.</summary>
        static void Trophy(Painter2D p, Vector2 c, float r)
        {
            var cup = new[] { c + new Vector2(-r * 0.7f, -r * 0.8f), c + new Vector2(r * 0.7f, -r * 0.8f), c + new Vector2(r * 0.45f, r * 0.1f), c + new Vector2(-r * 0.45f, r * 0.1f) };
            ArcStroke(p, c + new Vector2(-r * 0.68f, -r * 0.4f), r * 0.32f, Mathf.PI * 0.5f, Mathf.PI * 1.5f, S.Ink, 5f);
            ArcStroke(p, c + new Vector2(r * 0.68f, -r * 0.4f), r * 0.32f, -Mathf.PI * 0.5f, Mathf.PI * 0.5f, S.Ink, 5f);
            ArcStroke(p, c + new Vector2(-r * 0.68f, -r * 0.4f), r * 0.32f, Mathf.PI * 0.5f, Mathf.PI * 1.5f, Gold, 2.5f);
            ArcStroke(p, c + new Vector2(r * 0.68f, -r * 0.4f), r * 0.32f, -Mathf.PI * 0.5f, Mathf.PI * 0.5f, Gold, 2.5f);
            var grown = new Vector2[4];
            for (int i = 0; i < 4; i++)
                grown[i] = c + (cup[i] - c) * 1.12f;
            Poly(p, grown, S.Ink);
            Poly(p, cup, Gold);
            Rect(p, c.x - r * 0.14f, c.y + r * 0.05f, r * 0.28f, r * 0.45f, S.Ink);
            Rect(p, c.x - r * 0.55f, c.y + r * 0.5f, r * 1.1f, r * 0.34f, S.Ink);
            Rect(p, c.x - r * 0.45f, c.y + r * 0.56f, r * 0.9f, r * 0.22f, GoldDk);
        }

        /// <summary>:340-361 mvp_badge's shapes (the "MVP" is a label: Mvp()).</summary>
        static void MvpRosette(Painter2D p, Vector2 c, float r)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                var tail = new[] { c + new Vector2(sx * r * 0.15f, r * 0.2f), c + new Vector2(sx * r * 0.7f, r * 0.3f), c + new Vector2(sx * r * 0.55f, r * 1.25f), c + new Vector2(sx * r * 0.35f, r * 1.0f), c + new Vector2(sx * r * 0.1f, r * 1.2f) };
                Poly(p, tail, S.Ink);
                var inner = new Vector2[5];
                var to = c + new Vector2(sx * r * 0.38f, r * 0.7f);
                for (int i = 0; i < 5; i++)
                    inner[i] = tail[i] + (to - tail[i]) * 0.22f;
                Poly(p, inner, S.Blue);
            }
            var pts = new Vector2[16];
            var ink = new Vector2[16];
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? r : r * 0.84f);
                ink[i] = c + (pts[i] - c) * 1.12f;
            }
            Poly(p, ink, S.Ink);
            Poly(p, pts, Gold);
            Circle(p, c, r * 0.66f, Hex(0xfff1b0));
        }

        /// <summary>:383-390 pips: won rounds gold, out of 3 (more after sudden death). Returns the width.</summary>
        static float Pips(Painter2D p, Vector2 at, int won, float r)
        {
            int n = Math.Max(3, won);
            for (int i = 0; i < n; i++)
            {
                var c = at + new Vector2(r + i * (r * 2f + 4f), r);
                Circle(p, c, r, S.Ink);
                Circle(p, c, r - 2f, i < won ? Gold : new Color(1, 1, 1, 0.75f));
            }
            return n * (r * 2f + 4f);
        }

        /// <summary>An MVP badge with its label at c (r: the rosette radius), its tip.</summary>
        static VisualElement Mvp(Vector2 c, float r, string tip)
        {
            var e = new VisualElement { name = "mvp", userData = tip, pickingMode = PickingMode.Position };
            Abs(e, c.x - r * 1.2f, c.y - r * 1.2f);
            e.style.width = r * 2.4f;
            e.style.height = r * 2.6f;
            var o = new Vector2(r * 1.2f, r * 1.2f);
            e.Add(Ink(p => MvpRosette(p, o, r)));
            int fs = Mathf.Max(6, (int)(r * 0.62f));
            e.Add(TxtAt("MVP", fs, S.Ink, 0, o.y + fs * 0.36f, r * 2.4f, 0, TextAnchor.UpperCenter));
            return e;
        }

        static VisualElement TrophyAt(Vector2 c, float r)
        {
            var e = Abs(new VisualElement { name = "trophy", pickingMode = PickingMode.Ignore }, c.x - r * 1.2f, c.y - r * 1.2f);
            e.style.width = e.style.height = r * 2.4f;
            var o = new Vector2(r * 1.2f, r * 1.2f);
            e.Add(Ink(p => Trophy(p, o, r)));
            return e;
        }

        /// <summary>:364-380 chip: [icon TITLE] (compact: the icon only), its tip as userData. Width via size.</summary>
        static VisualElement Chip((string Title, string Kind, string Detail) a, int size, bool compact, out float w)
        {
            float h = size + 10f, r = h * 0.5f - 1f;
            var e = new VisualElement { name = "chip_" + a.Kind, userData = TipAward(a), pickingMode = PickingMode.Position };
            e.style.position = Position.Absolute;
            e.style.height = h;
            if (compact)
            {
                w = h;
                e.style.width = h;
                e.Add(Ink(p => Icon(p, a.Kind, new Vector2(h, h) * 0.5f, r)));
                return e;
            }
            string title = a.Title.ToUpperInvariant();
            if (title.Length > 18)
                title = title.Substring(0, 17) + "…";
            float tw = title.Length * size * 0.62f;
            w = tw + h + 10f;
            S.Box(e, a.Kind == "fame" ? Hex(0xfff3c4) : Hex(0xffd9e1), h * 0.5f, 2, 0, a.Kind == "fame" ? GoldDk : ShameDk);
            e.style.width = w;
            e.Add(Ink(p => Icon(p, a.Kind, new Vector2(h * 0.5f, h * 0.5f) - new Vector2(2, 2), r - 1f)));
            var l = TxtAt(title, size, a.Kind == "fame" ? GoldDk * 0.65f : ShameDk, h - 2f, h * 0.5f + size * 0.36f - 2f);
            l.style.color = new Color(l.style.color.value.r, l.style.color.value.g, l.style.color.value.b, 1f);
            e.Add(l);
            return e;
        }

        // ------------------------------------------------------------------ the pieces

        /// <summary>:424-469 Piece: a card that pops in at At, then counts its Smuckbucks.</summary>
        sealed class Piece
        {
            public VisualElement E = null!, Body = null!;
            public double At;
            public ResultsRow? Row;
        }

        double Since(Piece pc) => T - pc.At;

        static float PopK(double since)
        {
            if (since <= 0.0)
                return 0f;
            float k = Mathf.Clamp01((float)(since / 0.28));
            return k + Mathf.Sin(k * Mathf.PI) * 0.1f;
        }

        bool IsMe(ResultsRow? r) => r != null && r.Pid == Me;

        /// <summary>:451-469 pay_box: "+N" with a coin to the left of atRight, counting up after the reveal, a bounce and a
        /// sparkle when it lands. -1 = no wallet: nothing.</summary>
        void PayBox(Piece pc, VisualElement into, Vector2 atRight, int size)
        {
            var row = pc.Row!;
            if (row.Pay < 0)
                return;
            float r = size * 0.55f;
            // a right-aligned row: the coin, then "+N" ending at atRight (baseline atRight.y)
            var box = new VisualElement { name = "paybox", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.right = 0;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.height = size * 1.4f;
            box.style.top = atRight.y - size * 0.36f - size * 0.7f;
            var coin = CoinElement(r, out var setLand);
            coin.style.marginRight = 4;
            box.Add(coin);
            var lbl = Txt("+0", size, S.Ink, 0, "pay");
            lbl.style.position = Position.Relative;
            box.Add(lbl);
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.position = Position.Absolute;
            holder.style.left = 0;
            holder.style.top = 0;
            holder.style.bottom = 0;
            holder.style.width = atRight.x;
            holder.Add(box);
            into.Add(holder);
            _ticks.Add(() =>
            {
                double since = Since(pc);
                long n = Count(row.Pay, since);
                double land = since - 1.25;
                float bounce = land > 0.0 ? Mathf.Sin(Mathf.Clamp01((float)(land / 0.3)) * Mathf.PI) * 5f : 0f;
                lbl.text = "+" + n;
                lbl.style.color = n < row.Pay ? S.Ink : PayInk;
                coin.style.translate = new Translate(0, -bounce);
                setLand(land, Feel.Flashing.Reduced ? 1.4 : 0.6, 5, 3.5f, 6f, 22f, Feel.Flashing.Reduced ? 0.8 : 3.0);
            });
        }

        /// <summary>A coin (the shape and its "$") in a square r * 2 + 4 wide, with its landing sparkle (setLand: since it
        /// landed, how long the sparkle lasts, stars, star size, start radius past the rim, its growth, spin).</summary>
        static VisualElement CoinElement(float r, out Action<double, double, int, float, float, float, double> setLand)
        {
            float side = r * 2f + 4f;
            var coin = new VisualElement { name = "coin", pickingMode = PickingMode.Ignore };
            coin.style.width = coin.style.height = side;
            coin.style.overflow = Overflow.Visible;
            var o = new Vector2(side * 0.5f, side * 0.5f);
            double land = 0, dur = 0.6, spin = 3.0;
            int stars = 5;
            float ssize = 3.5f, start = 6f, grow = 22f;
            var ink = Ink(p =>
            {
                CoinShape(p, o, r);
                if (land > 0.0 && land < dur)
                    for (int i = 0; i < stars; i++)
                    {
                        float a = i * Mathf.PI * 2f / stars + (float)(land * spin);
                        Star(p, o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + start + (float)land * grow), ssize * (1f - (float)(land / dur)), Gold, false);
                    }
            });
            coin.Add(ink);
            int cs = Mathf.Max(6, (int)(r * 1.2f));
            var dl = Txt("$", cs, CoinInk, 0, "dollar");
            dl.style.left = 0;
            dl.style.right = 0;
            dl.style.top = 0;
            dl.style.bottom = 0;
            dl.style.unityTextAlign = TextAnchor.MiddleCenter;
            coin.Add(dl);
            setLand = (l, d, n, sz, st, g, sp) =>
            {
                land = l; dur = d; stars = n; ssize = sz; start = st; grow = g; spin = sp;
                ink.MarkDirtyRepaint();
            };
            return coin;
        }

        /// <summary>:473-563 PodiumCard: a placed player on a pedestal (place 0 = 1st).</summary>
        VisualElement PodiumCard(ResultsRow row, int place, bool big)
        {
            float w = (place == 0 ? 196f : 172f) * (big ? 1f : 0.86f);
            float ph = w * 0.74f, ped = Ped[place], top = 24f;
            float h = top + ph + 118f + ped;
            var pc = new Piece { Row = row };
            var e = new VisualElement { name = "podium" + place, userData = TipFor(row), pickingMode = PickingMode.Position };
            e.style.width = w;
            e.style.height = h;
            e.style.alignSelf = Align.FlexEnd;
            e.style.marginLeft = e.style.marginRight = 7;
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.position = Position.Absolute;
            body.style.left = body.style.top = body.style.right = body.style.bottom = 0;
            e.Add(body);
            pc.E = e;
            pc.Body = body;
            bool me = IsMe(row);
            // the pedestal with its place
            // (by the place they came in: two firsts are both gold. Nobody won: no places, and no medals)
            bool none = Data?.Head == "NO WINNER";
            body.Add(BoxAt(6, h - ped, w - 12, ped, none ? Hex(0xb8b3c7) : Medal[Mathf.Clamp((int)row.Rank - 1, 0, 2)], 8, 3, 4));
            body.Add(TxtAt(none ? "" : Ordinal(row.Rank), place == 0 ? 30 : 26, Color.white, 6, h - ped * 0.5f + 13f, w - 12, 6, TextAnchor.UpperCenter, "place"));
            // the card
            float ch = h - ped - top - 4f;
            body.Add(BoxAt(0, top, w, ch, me ? MeBg : S.Cream, 16, me ? 4 : 3, 5, me ? S.Orange : S.Ink));
            if (row.Team >= 0)
            {
                var stripe = BoxAt(10, top + 6, w - 20, 5, C(row.Tcol), 0, 0, 0);
                body.Add(stripe);
            }
            // the portrait: the initial on a coloured disc (portrait.gd renders not ported)
            var pcen = new Vector2(w * 0.5f, top + ph * 0.52f);
            var col = C(row.Color);
            body.Add(Ink(p => Circle(p, pcen, ph * 0.42f, new Color(col.r, col.g, col.b, 0.35f))));
            // the portrait: their real character waist up, animating (the winner cheers); else the initial
            var pt = MakePortrait(row, new Vector2Int((int)(w * 1.4f), (int)(ph * 1.4f)), "body", row.Win && place == 0 ? "emote-yes" : "idle", true);
            if (pt != null)
            {
                Portraits.Add(pt);
                var img = new VisualElement { name = "portrait", pickingMode = PickingMode.Ignore };
                Abs(img, 0, top - 8f);
                img.style.width = w;
                img.style.height = ph;
                img.style.backgroundImage = Background.FromRenderTexture(pt.Tex);
                body.Add(img);
            }
            else
                body.Add(TxtAt(row.Name.Length > 0 ? row.Name.Substring(0, 1).ToUpperInvariant() : "?", 52, col, pcen.x - 40f, pcen.y + 18f, 80f, 8, TextAnchor.UpperCenter, "initial"));
            if (row.Win)
                body.Add(TrophyAt(new Vector2(26, top + 4), 16f));
            if (row.Mvp)
                body.Add(Mvp(new Vector2(w - 28, top + 8), 20f, GdFormat.F("MVP  +%d", row.MvpPay)));
            if (me)
            {
                body.Add(BoxAt(w * 0.5f - 26f, top - 12f, 52, 22, S.Orange, 8, 2, 0));
                body.Add(TxtAt("YOU", 15, Color.white, w * 0.5f - 26f, top + 4f, 52, 0, TextAnchor.UpperCenter, "you"));
            }
            // name + number
            float y = top + ph + 6f;
            int ns = place == 0 ? 22 : 19;
            body.Add(TxtAt(row.Name, ns, S.Ink, 8, y + 16f, w - 16, 0, TextAnchor.UpperCenter, "name"));
            y += 22f;
            string unit = Data!.Unit;
            if (unit == "ROUNDS")
            {
                int won = Math.Max(0, (int)row.Val);
                float pw = Math.Max(3, won) * 18f - 4f;
                float yy = y;
                body.Add(Ink(p => Pips(p, new Vector2((w - pw) * 0.5f, yy + 2f), won, 7f), "pips"));
            }
            else
                body.Add(TxtAt(ValText(row.Val, unit), 15, S.Muted, 0, y + 15f, w, 0, TextAnchor.UpperCenter, "val"));
            y += 22f;
            // the award chips: the first with its title if it fits, the rest as icons
            if (row.Awards.Count > 0)
            {
                var first = Chip(row.Awards[0], 12, false, out float fw);
                float titleW = fw + 2f, total = titleW + (row.Awards.Count - 1) * 24f;
                if (total > w - 12f)
                {
                    float x = (w - row.Awards.Count * 24f) * 0.5f;
                    foreach (var a in row.Awards)
                    {
                        var c = Chip(a, 12, true, out _);
                        c.style.left = x;
                        c.style.top = y;
                        body.Add(c);
                        x += 24f;
                    }
                }
                else
                {
                    float x = (w - total) * 0.5f;
                    first.style.left = x;
                    first.style.top = y;
                    body.Add(first);
                    x += titleW;
                    for (int i = 1; i < row.Awards.Count; i++)
                    {
                        var c = Chip(row.Awards[i], 12, true, out _);
                        c.style.left = x;
                        c.style.top = y;
                        body.Add(c);
                        x += 24f;
                    }
                }
            }
            PayBox(pc, body, new Vector2(w * 0.5f + 34f, top + ch - 10f), 22);
            _ticks.Add(() =>
            {
                float k = PopK(Since(pc));
                body.style.opacity = k <= 0f ? 0f : 1f;
                body.style.translate = new Translate(0, (1f - Mathf.Clamp01(k)) * 60f);
            });
            _cards.Add(pc);
            return e;
        }

        /// <summary>:569-653 RowCard: place, portrait, name, number, award icons, MVP, pay.</summary>
        VisualElement RowCard(ResultsRow row, float w, int teamRank, List<Piece> into)
        {
            const float H = 62f;
            var pc = new Piece { Row = row };
            var e = new VisualElement { name = "row", userData = TipFor(row), pickingMode = PickingMode.Position };
            e.style.width = w;
            e.style.height = H;
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.position = Position.Absolute;
            body.style.left = body.style.top = body.style.right = body.style.bottom = 0;
            e.Add(body);
            pc.E = e;
            pc.Body = body;
            bool me = IsMe(row);
            var bg = me ? MeBg : S.Cream;
            if (row.Win && row.Team >= 0)
                bg = Color.Lerp(bg, new Color(row.Tcol.R, row.Tcol.G, row.Tcol.B, 1f), 0.12f);
            body.Add(BoxAt(0, 0, w, H, bg, 12, me ? 4 : 3, 4, me ? S.Orange : S.Ink));
            if (row.Team >= 0)
                body.Add(BoxAt(4, 6, 5, H - 12, C(row.Tcol), 0, 0, 0));
            // place
            var rc = new Vector2(26, H * 0.5f);
            bool win = row.Win;
            body.Add(Ink(p =>
            {
                Circle(p, rc, 15, S.Ink);
                Circle(p, rc, 13, win ? Silver : Color.white);
            }));
            string rs = (teamRank > 0 ? teamRank : row.Rank).ToString();
            body.Add(TxtAt(rs, rs.Length < 2 ? 16 : 13, S.Ink, rc.x - 15, rc.y + 6, 30, 0, TextAnchor.UpperCenter, "rank"));
            // portrait: the initial on the player's colour
            var col = C(row.Color);
            var pbg = Color.Lerp(new Color(col.r, col.g, col.b, 0.45f), Color.white, 0.3f);
            body.Add(BoxAt(46, 5, H - 10, H - 10, pbg, 10, 2, 0));
            // the portrait: their head and shoulders, a still picture; else the initial
            var pt = MakePortrait(row, new Vector2Int(96, 96), "head", "idle", false);
            if (pt != null)
            {
                Portraits.Add(pt);
                var img = new VisualElement { name = "portrait", pickingMode = PickingMode.Ignore };
                Abs(img, 48, 7);
                img.style.width = img.style.height = H - 14;
                img.style.backgroundImage = Background.FromRenderTexture(pt.Tex);
                img.style.borderTopLeftRadius = img.style.borderTopRightRadius = img.style.borderBottomLeftRadius = img.style.borderBottomRightRadius = 8;
                img.style.overflow = Overflow.Hidden;
                body.Add(img);
            }
            else
                body.Add(TxtAt(row.Name.Length > 0 ? row.Name.Substring(0, 1).ToUpperInvariant() : "?", 28, col, 46, 5 + (H - 10) * 0.5f + 10f, H - 10, 6, TextAnchor.UpperCenter, "initial"));
            if (row.Mvp)
                body.Add(Mvp(new Vector2(46 + H - 10 - 4, 5 + 8), 12f, GdFormat.F("MVP  +%d", row.MvpPay)));
            if (row.Win)
                body.Add(TrophyAt(new Vector2(46 + 8, 5 + 8), 8f));
            float x = 46 + (H - 10) + 8f, payW = 66f;
            body.Add(TxtAt(row.Name, 18, S.Ink, x, 25, w - x - payW - 4f, 0, TextAnchor.UpperLeft, "name"));
            float lx = x;
            if (me)
            {
                body.Add(BoxAt(x, 34, 34, 18, S.Orange, 6, 2, 0));
                body.Add(TxtAt("YOU", 12, Color.white, x, 48, 34, 0, TextAnchor.UpperCenter, "you"));
                lx += 40f;
            }
            else if (row.Bot)
            {
                body.Add(TxtAt("BOT", 12, S.Muted, x, 48, -1, 0, TextAnchor.UpperLeft, "bot"));
                lx += 32f;
            }
            string unit = Data!.Unit;
            if (unit == "ROUNDS")
            {
                int won = Math.Max(0, (int)row.Val);
                float px = lx;
                body.Add(Ink(p => Pips(p, new Vector2(px, 37), won, 6f), "pips"));
                lx += Math.Max(3, won) * 16f + 4f;
            }
            else
            {
                string vt = ValText(row.Val, unit);
                if (vt != "")
                {
                    body.Add(TxtAt(vt, 13, S.Muted, lx, 49, -1, 0, TextAnchor.UpperLeft, "val"));
                    lx += vt.Length * 13 * 0.6f + 6f;
                }
            }
            int room = (int)((w - payW - lx) / 21f);
            float cx = lx;
            for (int i = 0; i < row.Awards.Count; i++)
            {
                if (i == room - 1 && row.Awards.Count > room)
                {
                    var more = TxtAt("+" + (row.Awards.Count - i), 13, S.Muted, cx, 49, -1, 0, TextAnchor.UpperLeft, "more");
                    var rest = new List<string>();
                    for (int j = i; j < row.Awards.Count; j++)
                        rest.Add(TipAward(row.Awards[j]));
                    more.userData = string.Join("\n\n", rest);
                    more.pickingMode = PickingMode.Position;
                    body.Add(more);
                    break;
                }
                var c = Chip(row.Awards[i], 9, true, out _);
                c.style.left = cx;
                c.style.top = 34;
                body.Add(c);
                cx += 21f;
            }
            PayBox(pc, body, new Vector2(w - 10f, H * 0.5f + 8f), 18);
            _ticks.Add(() =>
            {
                float k = PopK(Since(pc));
                body.style.opacity = k <= 0f ? 0f : 1f;
                body.style.translate = new Translate((1f - Mathf.Clamp01(k)) * 24f, 0);
            });
            into.Add(pc);
            return e;
        }

        /// <summary>:656-678 TeamBanner: the team colour (greyed when it lost), name, a trophy + WIN, the score.</summary>
        VisualElement TeamBanner(ResultsTeam tm, List<Piece> into)
        {
            var pc = new Piece();
            var e = new VisualElement { name = "banner" + tm.T, pickingMode = PickingMode.Ignore };
            e.style.width = 330;
            e.style.height = 64;
            e.style.marginBottom = 6;
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.position = Position.Absolute;
            body.style.left = body.style.top = body.style.right = body.style.bottom = 0;
            e.Add(body);
            pc.E = e;
            pc.Body = body;
            var col = C(tm.Color);
            body.Add(BoxAt(0, 0, 330, 64, tm.Won ? col : Color.Lerp(col, new Color(0.55f, 0.55f, 0.6f), 0.55f), 14, 3, 5));
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = 18;
            line.style.top = 0;
            line.style.bottom = 0;
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            var tn = Txt(tm.Name, 32, Color.white, 8, "team_name");
            tn.style.position = Position.Relative;
            line.Add(tn);
            if (tm.Won)
            {
                var tr = TrophyAt(Vector2.zero, 15f);
                tr.style.position = Position.Relative;
                tr.style.left = tr.style.top = StyleKeyword.Auto;
                tr.style.marginLeft = 10;
                line.Add(tr);
                var wl = Txt("WIN", 22, Gold, 6, "win");
                wl.style.position = Position.Relative;
                wl.style.marginLeft = 2;
                line.Add(wl);
            }
            body.Add(line);
            if (tm.Score >= 0)
                body.Add(TxtAt(tm.Score.ToString(), 42, Color.white, 330 - 18 - 120, 49, 120, 8, TextAnchor.UpperRight, "score"));
            _ticks.Add(() => body.style.opacity = PopK(Since(pc)) <= 0f ? 0f : 1f);
            into.Add(pc);
            return e;
        }

        /// <summary>:109-151 _build_ffa.</summary>
        void BuildFfa(List<ResultsRow> rows)
        {
            int n = rows.Count;
            int podN = n >= 2 ? Math.Min(3, n) : n;
            var pod = new VisualElement { name = "podium", pickingMode = PickingMode.Ignore };
            pod.style.flexDirection = FlexDirection.Row;
            pod.style.justifyContent = Justify.Center;
            pod.style.alignItems = Align.FlexEnd;
            pod.style.marginTop = 10;
            _box!.Add(pod);
            bool big = n <= 8;
            var pods = new VisualElement?[3];
            var podPieces = new List<Piece>();
            for (int i = 0; i < podN; i++)
            {
                int before = _cards.Count;
                pods[i] = PodiumCard(rows[i], i, big);
                podPieces.Add(_cards[before]);
                _cards.RemoveAt(before);
            }
            foreach (int i in new[] { 1, 0, 2 })   // 2nd, 1st, 3rd
                if (pods[i] != null)
                    pod.Add(pods[i]);
            var rowPieces = new List<Piece>();
            if (n > podN)
            {
                int rest = n - podN, cols = GridCols(rest);
                var grid = new VisualElement { name = "grid", pickingMode = PickingMode.Ignore };
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.justifyContent = Justify.FlexStart;   // (a GridContainer: a short last row starts on the left)
                float cw = cols <= 3 ? 300f : 290f;
                grid.style.width = cols * cw + (cols - 1) * 10f;
                grid.style.marginTop = 10;
                _box.Add(grid);
                for (int i = podN; i < n; i++)
                {
                    var rc = RowCard(rows[i], cw, 0, rowPieces);
                    rc.style.marginRight = (i - podN) % cols == cols - 1 ? 0 : 10;
                    rc.style.marginBottom = 8;
                    grid.Add(rc);
                }
            }
            // reveal: the rows (best first) then the podium on top: 3rd, 2nd, 1st last
            podPieces.Reverse();
            _cards.Clear();
            _cards.AddRange(podPieces);
            _cards.AddRange(rowPieces);
        }

        /// <summary>:154-206 _build_teams.</summary>
        void BuildTeams(List<ResultsRow> rows)
        {
            var h = new VisualElement { name = "teams", pickingMode = PickingMode.Ignore };
            h.style.flexDirection = FlexDirection.Row;
            h.style.justifyContent = Justify.Center;
            h.style.marginTop = 10;
            _box!.Add(h);
            var cols = new List<List<Piece>>();
            foreach (var tm in Data!.Teams)
            {
                var col = new VisualElement { name = "team" + tm.T, pickingMode = PickingMode.Ignore };
                col.style.marginLeft = col.style.marginRight = 11;
                h.Add(col);
                var pieces = new List<Piece>();
                col.Add(TeamBanner(tm, pieces));
                int k = 0;
                foreach (var r in rows)
                    if (r.Team == tm.T)
                    {
                        var rc = RowCard(r, 330f, ++k, pieces);
                        rc.style.marginBottom = 6;
                        col.Add(rc);
                    }
                cols.Add(pieces);
            }
            var loosePieces = new List<Piece>();
            var loose = rows.FindAll(r => r.Team < 0);
            if (loose.Count > 0)
            {
                var g = new VisualElement { name = "loose", pickingMode = PickingMode.Ignore };
                g.style.flexDirection = FlexDirection.Row;
                g.style.justifyContent = Justify.Center;
                _box.Add(g);
                foreach (var r in loose)
                {
                    var rc = RowCard(r, 260f, 0, loosePieces);
                    rc.style.marginLeft = rc.style.marginRight = 4;
                    g.Add(rc);
                }
            }
            // reveal row by row, both teams together (cards are revealed in reverse order)
            var seq = new List<Piece>();
            int most = 0;
            foreach (var c in cols)
                most = Math.Max(most, c.Count);
            for (int i = 0; i < most; i++)
                foreach (var c in cols)
                    if (i < c.Count)
                        seq.Add(c[i]);
            seq.Reverse();
            _cards.Clear();
            _cards.AddRange(seq);
            _cards.AddRange(loosePieces);
        }

        /// <summary>The ribbon's letters: 50, smaller for a long word, so that ribbon and ends stay on the card (560 at least).</summary>
        public static int HeadSize(string head) => head.Length <= 12 ? 50 : Mathf.Max(30, 50 * 12 / head.Length);

        /// <summary>:681-743 Header: the game's name + its format chip, the big result ribbon growing in, the sub chip.</summary>
        VisualElement Header()
        {
            var d = Data!;
            var e = new VisualElement { name = "header", pickingMode = PickingMode.Ignore };
            e.style.minWidth = 560;          // (results_card.gd:686: as wide as the card, at least 560)
            e.style.alignSelf = Align.Stretch;
            e.style.height = 104;
            string title = d.Title.ToUpperInvariant(), fmt = d.Fmt.ToUpperInvariant();
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.position = Position.Absolute;
            top.style.left = top.style.right = 0;
            top.style.top = 0;
            top.style.height = 28;
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.Center;
            top.style.alignItems = Align.Center;
            var tl = Txt(title, 22, S.Cream, 6, "title");
            tl.style.position = Position.Relative;
            top.Add(tl);
            if (fmt != "")
            {
                var chip = S.Pad(S.Box(new VisualElement { name = "fmt" }, fmt == "TEAMS" ? S.Blue : (fmt == "CO-OP" ? S.Green : S.Orange), 8, 2, 0), 9, 2);
                chip.style.marginLeft = 10;
                var fl = Txt(fmt, 13, Color.white, 0, "fmt_text");
                fl.style.position = Position.Relative;
                chip.Add(fl);
                top.Add(chip);
            }
            e.Add(top);
            // the ribbon
            var col = RibbonColor(d);
            var rib = new VisualElement { name = "ribbon", pickingMode = PickingMode.Ignore };
            rib.style.position = Position.Absolute;
            rib.style.top = 34;
            rib.style.height = 66;
            rib.style.flexDirection = FlexDirection.Row;
            rib.style.alignSelf = Align.Center;
            rib.style.left = 0;
            rib.style.right = 0;
            rib.style.justifyContent = Justify.Center;
            var tailsAndBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tailsAndBox.style.flexDirection = FlexDirection.Row;
            tailsAndBox.style.alignItems = Align.Center;
            tailsAndBox.style.flexShrink = 0;   // (squeezed, its end lay over the last letters: MATCH ENDED EAR_Y)
            tailsAndBox.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            var dark = col * 0.75f;
            dark.a = 1f;
            VisualElement Tail(float s)
            {
                var t = new VisualElement { pickingMode = PickingMode.Ignore };
                t.style.width = 44;
                t.style.height = 66;
                t.style.marginLeft = s < 0 ? 0 : -10;
                t.style.marginRight = s < 0 ? -10 : 0;
                t.Add(Ink(p =>
                {
                    float ex = s < 0 ? 44f : 0f;
                    Poly(p, new[] { new Vector2(ex - s * 10, 14), new Vector2(ex + s * 34, 14), new Vector2(ex + s * 22, 40), new Vector2(ex + s * 34, 66), new Vector2(ex - s * 10, 66) }, S.Ink);
                    Poly(p, new[] { new Vector2(ex - s * 8, 17), new Vector2(ex + s * 29, 17), new Vector2(ex + s * 18, 40), new Vector2(ex + s * 29, 63), new Vector2(ex - s * 8, 63) }, dark);
                }));
                return t;
            }
            tailsAndBox.Add(Tail(-1));
            var hb = S.Pad(S.Box(new VisualElement { name = "head_box" }, col, 10, 4, 6), 35, 2);
            hb.style.height = 66;
            hb.style.justifyContent = Justify.Center;
            hb.style.flexShrink = 0;
            var hl = Txt(d.Head, HeadSize(d.Head), Color.white, 10, "head");
            hl.style.position = Position.Relative;
            hb.Add(hl);
            tailsAndBox.Add(hb);
            tailsAndBox.Add(Tail(1));
            rib.Add(tailsAndBox);
            e.Add(rib);
            // the sub chip, once the ribbon has landed
            VisualElement? sub = null;
            if (d.Sub != "")
            {
                sub = S.Pad(S.Box(new VisualElement { name = "sub" }, S.Cream, 10, 3, 3), 11, 3);
                sub.style.position = Position.Absolute;
                sub.style.left = 0;
                sub.style.top = 52;
                var sl = Txt(d.Sub, 18, S.Ink, 0, "sub_text");
                sl.style.position = Position.Relative;
                sub.Add(sl);
                sub.style.display = DisplayStyle.None;
                e.Add(sub);
            }
            _ticks.Add(() =>
            {
                float k = Mathf.Clamp01((float)(T / 0.35));
                float sx = Mathf.Lerp(0.3f, 1f, Ease(k, 0.3f)) + Mathf.Sin(k * Mathf.PI) * 0.06f;
                tailsAndBox.style.scale = new StyleScale(new Vector2(sx, sx));
                if (sub != null)
                {
                    sub.style.display = k >= 1f ? DisplayStyle.Flex : DisplayStyle.None;
                    // :733-738: 42 px right of the ribbon box, else at the header's right edge, up top
                    float rx = rib.layout.x + tailsAndBox.layout.x + hb.layout.xMax + 42f, sw = sub.layout.width, hw = e.layout.width;
                    if (!float.IsNaN(rx) && !float.IsNaN(sw) && !float.IsNaN(hw))
                    {
                        bool over = rx + sw > hw;
                        sub.style.left = over ? hw - sw : rx;
                        sub.style.top = over ? 4f : 52f;
                    }
                }
            });
            return e;
        }

        /// <summary>Godot's ease(x, c) for c in (0, 1): 1 - (1 - x)^(1 / c).</summary>
        static float Ease(float x, float c)
        {
            x = Mathf.Clamp01(x);
            if (c > 0f && c < 1f)
                return 1f - Mathf.Pow(1f - x, 1f / c);
            return c > 0f ? Mathf.Pow(x, c) : x;
        }

        /// <summary>:746-758 Stamp: NO PAYOUT, tilted.</summary>
        VisualElement Stamp()
        {
            var e = new VisualElement { name = "stamp", pickingMode = PickingMode.Ignore };
            e.style.width = 560;
            e.style.height = 120;
            var b = BoxAt(110, 20, 340, 80, new Color(1, 1, 1, 0.9f), 12, 6, 0, Shame);
            b.style.rotate = new Rotate(new Angle(-0.06f, AngleUnit.Radian));
            b.Add(TxtAt("NO PAYOUT", 42, Shame, 0, 54, 340, 0, TextAnchor.UpperCenter, "stamp_text"));
            e.Add(b);
            return e;
        }

        /// <summary>:761-816 Footer: your Smuckbucks counting up (or WATCHING), the Tab chip + DETAILS, the bar to the yard.</summary>
        VisualElement Footer()
        {
            var d = Data!;
            var e = new VisualElement { name = "footer", pickingMode = PickingMode.Ignore };
            e.style.minWidth = 640;           // (a VBox child: as wide as the card, at least 640; the bar at its right)
            e.style.alignSelf = Align.Stretch;
            e.style.height = 52;
            e.style.marginTop = 10;
            bool early = d.Kind == "early";
            if (!early)
            {
                float x;
                if (MyPay >= 0)
                {
                    var pb = BoxAt(0, 2, 250, 48, S.Cream, 14, 3, 4);
                    pb.style.flexDirection = FlexDirection.Row;
                    pb.style.alignItems = Align.Center;
                    pb.style.paddingLeft = 10;
                    e.Add(pb);
                    var coinE = CoinElement(15f, out var setLand);
                    coinE.style.marginRight = 8;
                    pb.Add(coinE);
                    var n = Txt("+0", 28, S.Ink, 0, "my_pay");
                    n.style.position = Position.Relative;
                    pb.Add(n);
                    var sb = Txt("SMUCKBUCKS", 12, S.Muted, 0, "smuckbucks");
                    sb.style.position = Position.Relative;
                    sb.style.marginLeft = 8;
                    sb.style.marginTop = 6;
                    pb.Add(sb);
                    _ticks.Add(() =>
                    {
                        double since = T - CountAt;
                        long v = (long)Math.Round(MyPay * Math.Clamp(since / CountLen, 0.0, 1.0), MidpointRounding.AwayFromZero);
                        double land = since - CountLen;
                        float bounce = land > 0.0 ? Mathf.Sin(Mathf.Clamp01((float)(land / 0.3)) * Mathf.PI) * 6f : 0f;
                        n.text = "+" + v;
                        n.style.color = land > 0.0 ? PayInk : S.Ink;
                        coinE.style.translate = new Translate(0, -bounce);
                        setLand(land, Feel.Flashing.Reduced ? 1.4 : 0.7, 6, 4f, 5f, 30f, Feel.Flashing.Reduced ? 0.8 : 2.0);
                    });
                    x = 250 + 16;
                }
                else
                {
                    e.Add(BoxAt(0, 2, 150, 48, new Color(S.Cream.r, S.Cream.g, S.Cream.b, 0.85f), 14, 3, 4));
                    e.Add(TxtAt("WATCHING", 18, S.Muted, 0, 34, 150, 0, TextAnchor.UpperCenter, "watching"));
                    x = 150 + 16;
                }
                string key = TabKey();
                float kw = key.Length * 14 * 0.65f + 14f;
                e.Add(BoxAt(x, 12, kw, 26, Color.white, 6, 2, 2));
                e.Add(TxtAt(key, 14, S.Ink, x, 30, kw, 0, TextAnchor.UpperCenter, "tab_key"));
                e.Add(TxtAt("DETAILS", 14, S.Cream, x + kw + 8, 30, -1, 4, TextAnchor.UpperLeft, "details_chip"));
            }
            // back to the yard: a shrinking bar
            float bw = 200f;
            var bar = BoxAt(0, 14, bw, 24, new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.6f), 12, 3, 0, S.Cream);
            bar.style.left = StyleKeyword.Auto;
            bar.style.right = 0;
            e.Add(bar);
            var fill = BoxAt(0, 17, bw - 6, 18, S.Green, 10, 0, 0);
            fill.style.left = StyleKeyword.Auto;
            fill.style.right = 3;
            e.Add(fill);
            var yl = TxtAt("", 14, Color.white, 0, 32, bw, 4, TextAnchor.UpperCenter, "to_yard");
            yl.style.left = StyleKeyword.Auto;
            yl.style.right = 0;
            e.Add(yl);
            _ticks.Add(() =>
            {
                double total = Math.Max(1.0, d.Time);
                float left = Mathf.Clamp01((float)(1.0 - T / total));
                fill.style.width = (bw - 6f) * left;
                fill.style.right = 3f + (bw - 6f) * (1f - left);   // (anchored at the bar's left: it empties towards it)
                fill.style.display = left > 0f ? DisplayStyle.Flex : DisplayStyle.None;
                yl.text = "TO THE YARD  " + Mathf.CeilToInt(left * (float)total);
            });
            return e;
        }

        // ------------------------------------------------------------------ hover tips (Godot's Control tooltips)

        /// <summary>The tip of whatever the pointer is over: a chip / the MVP badge (its own tip) else the card (its
        /// numbers); null hides it.</summary>
        void Hover(Vector2? at)
        {
            if (_tip == null || _tipL == null)
                return;
            string? tip = null;
            if (at != null && Root.panel != null)
            {
                var e = Root.panel.Pick(at.Value);
                while (e != null && e != Root && tip == null)
                {
                    if (e.userData is string s && s != "")
                        tip = s;
                    e = e.parent;
                }
            }
            HoverTip = tip;
            _tip.style.display = tip != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (tip == null)
                return;
            _tipL.text = tip;
            var local = Root.WorldToLocal(at!.Value);
            _tip.style.left = local.x + 16f;
            _tip.style.top = local.y + 18f;
        }

        /// <summary>(labs) the tip shown now.</summary>
        public string? HoverTip;

        /// <summary>(labs) the tips the card offers: every element with one.</summary>
        public List<string> Tips()
        {
            var o = new List<string>();
            Root.Query<VisualElement>().ForEach(e =>
            {
                if (e.userData is string s && s != "")
                    o.Add(s);
            });
            return o;
        }
    }
}
