using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/modes/kart/standings_ui.gd (P4-KART-25), the model: the cup standings between races. No sentences: the cup
    /// and the race ("<CUP>  ·  RACE 2/4"), the track just run, a row per racer (place, name, + points this race, total),
    /// mine highlighted, CPUs greyed; and the next track's title. A full board like the results card (the owner's rule:
    /// no new screen text lines).
    /// </summary>
    public sealed class StandingsBoard
    {
        public sealed class Row
        {
            public int Place;
            public string Name = "";
            public long Got, Pts;
            public bool Mine, Cpu;
        }

        public string Head = "", Track = "", Next = "", NextTitle = "";
        public readonly List<Row> Rows = new List<Row>();

        /// <summary>(labs) every board built (its head), newest last.</summary>
        public static readonly List<string> Log = new List<string>();
        /// <summary>(labs) the last board built.</summary>
        public static StandingsBoard? Last;

        public static StandingsBoard From(KartStandings s, int me)
        {
            var b = new StandingsBoard { Head = s.Cup + "  ·  RACE " + s.Race + "/" + KartRace.CupRaces(s.Cup), Track = s.Track, Next = s.Next, NextTitle = s.NextTitle };
            for (int i = 0; i < s.Rows.Count; i++)
            {
                var r = s.Rows[i];
                b.Rows.Add(new Row { Place = i + 1, Name = r.Name, Got = r.Got, Pts = r.Pts, Mine = r.Pid == me, Cpu = r.Cpu });
            }
            Log.Add(b.Head);
            Last = b;
            if (Log.Count > 40)
                Log.RemoveAt(0);
            return b;
        }
    }

    /// <summary>standings_ui.gd show_board as UI Toolkit: the dark board in the middle, yellow-framed; the head, the track,
    /// a 4-column grid (place, name, +got in green, total), mine yellow, CPUs grey; NEXT and the next track's title on
    /// the right (the level clip waits for S-UI's clip view: its title only).</summary>
    public sealed class StandingsBoardView
    {
        public readonly VisualElement Root = new VisualElement { name = "standings" };
        readonly VisualElement _panel, _grid, _next;
        readonly Label _head, _track, _nextTitle;
        StandingsBoard? _shown;

        public StandingsBoardView()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            Root.style.alignItems = Align.Center;
            Root.style.justifyContent = Justify.Center;
            _panel = new VisualElement { name = "panel" };
            _panel.style.flexDirection = FlexDirection.Row;
            S.Box(_panel, new Color(0.08f, 0.06f, 0.14f, 0.9f), 14, 3, 4, S.Yellow);
            S.Pad(_panel, 18, 12);
            Root.Add(_panel);
            var v = new VisualElement();
            _panel.Add(v);
            v.Add(_head = S.Text("", 26, S.Yellow, true, "head"));
            v.Add(_track = S.Text("", 16, S.Cream, true, "track"));
            _grid = new VisualElement { name = "rows" };
            v.Add(_grid);
            _next = new VisualElement { name = "next" };
            _next.style.marginLeft = 22;
            _next.Add(S.Text("NEXT", 18, S.Yellow, true));
            _next.Add(_nextTitle = S.Text("", 18, S.Cream, true, "nexttitle"));
            _panel.Add(_next);
            S.Show(Root, false);
        }

        public void Set(StandingsBoard? b)
        {
            S.Show(Root, b != null);
            if (b == null || b == _shown)
                return;
            _shown = b;
            _head.text = b.Head;
            _track.text = b.Track;
            _grid.Clear();
            foreach (var r in b.Rows)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                var c = r.Mine ? S.Yellow : r.Cpu ? new Color(0.75f, 0.75f, 0.8f) : S.Cream;
                row.Add(Cell(r.Place.ToString(), 20, c, 34));
                row.Add(Cell(r.Name, 20, c, 200, true));
                row.Add(Cell("+" + r.Got, 18, new Color(0.35f, 0.85f, 0.45f), 60));
                row.Add(Cell(r.Pts.ToString(), 22, c, 60));
                _grid.Add(row);
            }
            S.Show(_next, b.Next != "");
            _nextTitle.text = b.NextTitle;
        }

        static Label Cell(string t, int size, Color c, float w, bool left = false)
        {
            var l = S.Text(t, size, c, true);
            l.style.width = w;
            l.style.unityTextAlign = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            return l;
        }
    }
}
