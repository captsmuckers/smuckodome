using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>A small picture of a Steam Controller with its menu button lit, and "HOLD": how to wake one that is on but silent
    /// (Input/PadWatch.cs). In menus and on the starting grid only (App/ClientUi.cs).</summary>
    public sealed class PadHint
    {
        const float W = 168, H = 132;
        public readonly VisualElement Root = new VisualElement { name = "PadHint", pickingMode = PickingMode.Ignore };
        readonly VisualElement _lit = new VisualElement { pickingMode = PickingMode.Ignore };

        /// <summary>The menu button's middle in the picture.</summary>
        static readonly Vector2 Menu = new Vector2(102, 41);

        public PadHint()
        {
            UiStyle.Box(Root, UiStyle.Cream);
            var s = Root.style;
            s.position = Position.Absolute;
            s.right = 24;
            s.bottom = 24;
            s.width = W;
            s.height = H;
            Root.Add(Layer(new VisualElement { pickingMode = PickingMode.Ignore }, Body));
            Root.Add(Layer(_lit, Lit));
            var hold = UiStyle.Text("HOLD", 18, UiStyle.Ink, true, "hold");
            hold.pickingMode = PickingMode.Ignore;
            hold.style.position = Position.Absolute;
            hold.style.left = hold.style.right = 0;
            hold.style.bottom = 4;
            hold.style.unityTextAlign = TextAnchor.LowerCenter;
            Root.Add(hold);
            UiStyle.Show(Root, false);
        }

        public void Set(bool on, double now)
        {
            UiStyle.Show(Root, on);
            if (on)
                _lit.style.opacity = 0.65f + 0.35f * Mathf.Cos((float)(now % 1.2) / 1.2f * 2f * Mathf.PI);
        }

        static VisualElement Layer(VisualElement e, System.Action<Painter2D> draw)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
            e.generateVisualContent += c => draw(c.painter2D);
            return e;
        }

        static void Disc(Painter2D p, float x, float y, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(new Vector2(x, y), r, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        static void Bar(Painter2D p, float x0, float y0, float x1, float y1, float w, Color c)
        {
            p.strokeColor = c;
            p.lineWidth = w;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y0));
            p.LineTo(new Vector2(x1, y1));
            p.Stroke();
        }

        static void Body(Painter2D p)
        {
            Color ink = UiStyle.Ink, part = new Color(0.45f, 0.41f, 0.55f), pad = new Color(0.3f, 0.26f, 0.4f);
            // the shell: a wide body and two grips
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(new Vector2(40, 18));
            p.LineTo(new Vector2(124, 18));
            p.BezierCurveTo(new Vector2(148, 18), new Vector2(156, 62), new Vector2(154, 92));
            p.BezierCurveTo(new Vector2(153, 110), new Vector2(136, 108), new Vector2(128, 92));
            p.LineTo(new Vector2(122, 84));
            p.LineTo(new Vector2(42, 84));
            p.LineTo(new Vector2(36, 92));
            p.BezierCurveTo(new Vector2(28, 108), new Vector2(11, 110), new Vector2(10, 92));
            p.BezierCurveTo(new Vector2(8, 62), new Vector2(16, 18), new Vector2(40, 18));
            p.ClosePath();
            p.Fill();
            Bar(p, 30, 38, 44, 38, 5, part);   // the d-pad
            Bar(p, 37, 31, 37, 45, 5, part);
            foreach (var (x, y) in new[] { (127f, 31f), (134f, 38f), (127f, 45f), (120f, 38f) })
                Disc(p, x, y, 3.4f, part);   // A B X Y
            Disc(p, 62, 58, 9.5f, part);   // the sticks
            Disc(p, 102, 58, 9.5f, part);
            Disc(p, 62, 58, 5.5f, ink);
            Disc(p, 102, 58, 5.5f, ink);
            Bar(p, 40, 74, 50, 74, 11, pad);   // the touch pads
            Bar(p, 114, 74, 124, 74, 11, pad);
            Disc(p, 62, 35, 3.5f, part);   // the view button
            Disc(p, 82, 40, 5, part);   // the Steam button
        }

        static void Lit(Painter2D p)
        {
            var c = Menu;
            Disc(p, c.x, c.y - 6, 14, new Color(1f, 0.82f, 0.25f, 0.35f));
            Disc(p, c.x, c.y - 6, 9.5f, UiStyle.Yellow);
            for (int i = -1; i <= 1; i++)
                Bar(p, c.x - 4.2f, c.y - 6 + i * 3.6f, c.x + 4.2f, c.y - 6 + i * 3.6f, 1.7f, UiStyle.Ink);
        }
    }
}
