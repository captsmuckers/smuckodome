using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game.Modes;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// S-UI-01..15, the data half of hud.gd / prematch_hud.gd (no UnityEngine here): what each screen shows, built from
    /// the messages the client has (the 5 Hz HudData, the pre-match message's dictionary, the roster) so a test can check
    /// it without drawing. The views (UiViews.cs) only turn these into UI Toolkit elements.
    /// </summary>
    public static class UiData
    {
        public static long L(object? o) => o == null ? 0 : Convert.ToInt64(o);
        public static bool B(object? o) => o is bool b && b;
        public static string S(object? o) => o?.ToString() ?? "";

        public static List<int> Pids(object? o)
        {
            var r = new List<int>();
            if (o is System.Collections.IList l)
                foreach (var x in l) r.Add((int)L(x));
            return r;
        }

        public static string Clock(long t) => GdFormat.F("%d:%02d", t / 60, t % 60);
    }

    /// <summary>prematch_hud.gd:948-981 controls_rows: [token, action] rows from a card's controls, else read from its lines.</summary>
    public static class ControlsRows
    {
        static readonly Regex Re = new Regex("(\\{[a-z_]+(?:\\|[a-z_]+)?\\})([^{.,;:!?()]*)");
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["{grab}"] = "Grab", ["{slap}"] = "Slap / throw", ["{use}"] = "Use", ["{jump}"] = "Jump", ["{sprint}"] = "Sprint",
            ["{drive}"] = "Drive", ["{reload}"] = "Reload", ["{crouch}"] = "Crouch", ["{rotate}"] = "Rotate", ["{brake}"] = "Brake",
        };
        static readonly HashSet<string> Skip = new HashSet<string> { "{vote}", "{scores}", "{menu}", "{camera}", "{zoom}", "{choose}", "{aim}", "{talk}", "{chat}" };
        static readonly HashSet<string> Lead = new HashSet<string> { "to", "and", "or", "then", "=", "-" };
        static readonly HashSet<string> Tail = new HashSet<string> { "to", "it", "the", "a", "an", "and", "or", "your", "on", "in", "at", "of", "for" };
        static readonly HashSet<string> BadFirst = new HashSet<string> { "by", "on", "at", "near", "in", "back", "from", "with", "over", "a", "the" };

        static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public static List<(string Key, string Text)> For(string goal, IReadOnlyList<string> how, string tip,
            IReadOnlyList<(string, string)>? controls = null, IReadOnlyList<(string, string)>? controlsPad = null, bool pad = false)
        {
            if (pad && controlsPad != null)
                return new List<(string, string)>(controlsPad);
            if (controls != null)
                return new List<(string, string)>(controls);
            var o = new List<(string Key, string Text)> { ("{move}", "Move") };
            var seen = new HashSet<string> { "{move}" };
            var src = new List<string> { goal };
            src.AddRange(how);
            src.Add(tip);
            foreach (var line in src)
                foreach (Match m in Re.Matches(line))
                {
                    string tok = m.Groups[1].Value;
                    if (seen.Contains(tok) || Skip.Contains(tok))
                        continue;
                    var words = new List<string>(m.Groups[2].Value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
                    while (words.Count > 0 && Lead.Contains(words[0].ToLowerInvariant()))
                        words.RemoveAt(0);
                    if (words.Count > 4)
                        words = words.GetRange(0, 4);
                    while (words.Count > 0 && Tail.Contains(words[words.Count - 1].ToLowerInvariant()))
                        words.RemoveAt(words.Count - 1);
                    string act = string.Join(" ", words).Trim();
                    if (act == "" || act.Length > 26 || BadFirst.Contains(words[0].ToLowerInvariant()))
                        act = Names.TryGetValue(tok, out var n) ? n : Cap(tok.Trim('{', '}'));
                    seen.Add(tok);
                    o.Add((tok, Cap(act)));
                    if (o.Count >= 8)
                        return o;
                }
            return o;
        }

        /// <summary>prematch_hud.gd:721-729 score_line.</summary>
        public static string ScoreLine(string? score, IReadOnlyList<string> how)
        {
            if (score != null)
                return score;
            foreach (var w in new[] { "Best of", "wins", "Most ", "points", "Ends when", "Last " })
                foreach (var l in how)
                    if (l.Contains(w))
                        return l;
            return how.Count > 0 ? how[0] : "";
        }
    }

    /// <summary>prematch_hud.gd:607-699 _show_screen + :1015-1120 settings rows + :1201-1291 teams / faces, as data.</summary>
    public sealed class PrematchModel
    {
        public bool Open;
        public string Title = "", Tags = "", Clock = "", Goal = "", Score = "";
        public List<string> How = new List<string>();
        public string Tip = "";
        public List<(string Key, string Text)> Controls = new List<(string, string)>();
        public sealed class Row { public string Id = "", Label = "", Value = "", Help = "", Prev = "", Next = ""; public bool Votable, Adv; }
        public List<Row> Settings = new List<Row>();
        public bool Editor;
        public string Acting = "";
        public sealed class Face { public int Pid; public string Name = ""; public bool Ready, Bot; public int Team = -1; }
        public List<Face> Faces = new List<Face>();
        public string Count = "";
        public string Soon = "";
        public string Pv = "";
        public bool PvYes, PvNo;
        public string ReadyButton = "";
        public bool StartButton, PracticeButton, HoldButton;
        public string PracticeLabel = "";
        public string BigLabel = "", BigNumber = "";
        public List<string>[] Teams = { new List<string>(), new List<string>() };
        public bool HasTeams, TakeOffer;

        /// <summary>prematch_hud.gd:1140-1164 step_row: what a step sends (the host / acting host sets, anyone else suggests).</summary>
        public string StepAsk(Row r, int d) => r.Id == "map" ? "set:map:step" + (d > 0 ? "+1" : "-1")
            : GdFormat.F(Editor ? "set:%s:%s" : "suggest:%s:%s", r.Id, d > 0 ? r.Next : r.Prev);

        /// <summary>Build from the pre-match dictionary (PrematchNode.HudDict / prematch.gd hud()).</summary>
        public static PrematchModel From(GdDict<string, object?> pm, bool open, string modeId, IModeRegistry? reg, ModeBase? mode,
            int me, bool host, bool spect, Func<int, string> nameOf)
        {
            var m = new PrematchModel { Open = open };
            var meta = reg?.MetaOf(modeId);
            var card = TabCardData.For(mode, reg, modeId);
            m.Title = (meta?.Name ?? card?.Title ?? modeId).ToUpperInvariant();
            if (meta != null)
                m.Tags = GdFormat.F("%s · %s · %d-%d", meta.Type.ToUpperInvariant(), meta.Length, (long)meta.MinPlayers, (long)meta.MaxPlayers);
            long t = UiData.L(pm.Get("t", 0L));
            m.Clock = UiData.Clock(t);
            int acting = (int)UiData.L(pm.Get("acting", 0L));
            if (acting != 0)
                m.Acting = GdFormat.F("SETTINGS: %s (HOST AWAY)", nameOf(acting).ToUpperInvariant());
            if (card != null)
            {
                m.Goal = "★  " + card.Goal;
                m.Score = "●  " + ControlsRows.ScoreLine(null, card.How);
                m.How.AddRange(card.How);
                m.Tip = card.Tip;
                m.Controls = ControlsRows.For(card.Goal, card.How, card.Tip);
            }
            m.Editor = host || acting == me;
            if (pm.Get("rows", null) is System.Collections.IList rows)
                foreach (var o in rows)
                    if (o is GdDict<string, object?> r)
                        m.Settings.Add(new Row
                        {
                            Id = UiData.S(r.Get("id", "")), Label = UiData.S(r.Get("label", "")), Value = UiData.S(r.Get("value", "")),
                            Help = UiData.S(r.Get("help", "")), Votable = UiData.B(r.Get("votable", false)), Adv = UiData.B(r.Get("adv", false)),
                            Prev = UiData.S(r.Get("prev", "")), Next = UiData.S(r.Get("next", "")),
                        });
            // teams (read-only)
            if (pm.Get("teams", null) is GdDict<string, object?> tp)
            {
                m.HasTeams = true;
                foreach (var kv in tp)
                {
                    int tt = (int)UiData.L(kv.Value);
                    if (tt == 0 || tt == 1)
                        m.Teams[tt].Add(nameOf(int.Parse(kv.Key)));
                }
            }
            // take-over offer
            m.TakeOffer = UiData.Pids(pm.Get("take", null)).Contains(me) && !spect;
            // the ready bar
            var ready = UiData.Pids(pm.Get("ready", null));
            var people = UiData.Pids(pm.Get("people", null));
            var bots = UiData.Pids(pm.Get("bots", null));
            var teams = pm.Get("teams", null) as GdDict<string, object?>;
            foreach (int pid in people)
                m.Faces.Add(new Face { Pid = pid, Name = nameOf(pid), Ready = ready.Contains(pid), Team = teams != null && teams.Has(pid.ToString()) ? (int)UiData.L(teams[pid.ToString()]) : -1 });
            foreach (int pid in bots)
                m.Faces.Add(new Face { Pid = pid, Name = nameOf(pid), Bot = true, Ready = true });
            int nReady = 0;
            foreach (int p in people)
                if (ready.Contains(p)) nReady++;
            m.Count = GdFormat.F("%d / %d ready", (long)nReady, (long)people.Count);
            long go = UiData.L(pm.Get("go", -1L)), pin = UiData.L(pm.Get("pin", -1L));
            m.Soon = UiData.B(pm.Get("most", false)) && go < 0 && pin < 0 ? GdFormat.F("STARTING IN %d", t) : "";
            var pv = pm.Get("pv", null) as GdDict<string, object?>;
            if (pv != null)
            {
                var yes = UiData.Pids(pv.Get("yes", null));
                var no = UiData.Pids(pv.Get("no", null));
                m.Pv = GdFormat.F("%s WANTS PRACTICE  %d/%d  ·  %d", nameOf((int)UiData.L(pv.Get("by", 0L))).ToUpperInvariant(), (long)yes.Count, (long)people.Count, UiData.L(pv.Get("t", 0L)));
                m.PvYes = !spect && !yes.Contains(me);
                m.PvNo = !spect && !no.Contains(me);
            }
            bool iReady = ready.Contains(me);
            m.ReadyButton = spect ? "" : (iReady ? "UNREADY  [{vote}]" : "READY  [{vote}]");
            m.StartButton = host && !spect;
            m.PracticeButton = !spect && UiData.B(pm.Get("offer", true)) && pv == null && pin < 0 && (host || !UiData.B(pm.Get("pv_used", false)));
            m.PracticeLabel = host ? "PRACTICE" : "VOTE PRACTICE";
            m.HoldButton = !spect && go >= 0 && UiData.S(pm.Get("why", "")) == "auto";
            if (pin >= 0)
            {
                m.BigLabel = "PRACTICE IN";
                m.BigNumber = Math.Max(pin, 1).ToString();
            }
            else if (go >= 0)
            {
                m.BigLabel = UiData.S(pm.Get("why", "")) == "auto" ? "STARTING IN" : "MATCH IN";
                m.BigNumber = Math.Max(go, 1).ToString();
            }
            return m;
        }
    }

    /// <summary>prematch_hud.gd:1321-1355 _show_practice: the badge row, the end-practice vote, the key chips, BACK IN.</summary>
    public sealed class PracticeModel
    {
        public bool Shown;
        public List<(string Text, string Color)> Chips = new List<(string, string)>();
        public List<string> Keys = new List<string>();
        public string BigLabel = "", BigNumber = "";

        public static PracticeModel From(GdDict<string, object?> p, int me)
        {
            var m = new PracticeModel { Shown = UiData.B(p.Get("practice", false)) };
            if (!m.Shown)
                return m;
            long s = UiData.L(p.Get("t", 0L));
            long back = UiData.L(p.Get("back", -1L)), go = UiData.L(p.Get("go", -1L));
            var ep = p.Get("ep", null) as GdDict<string, object?>;
            string bg = s <= 10 ? "red" : s <= 60 ? "yellow" : "orange";
            m.Chips.Add(("PRACTICE  " + UiData.Clock(s), bg));
            bool epOn = ep != null && ep.Count > 0;
            if (epOn)
                m.Chips.Add((GdFormat.F("START?  %d/%d  ·  %d", UiData.L(ep!.Get("y", 0L)), UiData.L(p.Get("n", 0L)), UiData.L(ep.Get("t", 0L))), "blue"));
            bool voted = epOn && UiData.Pids(ep!.Get("yes", null)).Contains(me);
            if (back < 0 && go < 0)
                m.Keys.Add("{vote} " + (voted ? "Voted: start" : epOn ? "Agree: start the match" : "Vote: start the match"));
            m.Keys.Add("{scores} How to play");
            if (back >= 0 || go >= 0)
            {
                m.BigLabel = back >= 0 ? "BACK TO SETTINGS IN" : "MATCH IN";
                m.BigNumber = Math.Max(back >= 0 ? back : go, 1).ToString();
            }
            return m;
        }
    }

    /// <summary>The yard's VOTE board (vote_menu.gd, the slice's version): a tile per game, my vote, the host's START NOW.</summary>
    public sealed class VoteBoardModel
    {
        public sealed class Tile { public string Id = "", Name = "", Type = "", Players = ""; public bool Mine; }
        public List<Tile> Tiles = new List<Tile>();
        public bool StartNow;

        public static VoteBoardModel From(IModeRegistry reg, string myVote, bool host)
        {
            var m = new VoteBoardModel { StartNow = host };
            foreach (var id in reg.Ids)
            {
                if (id == "lobby" || id == "template")
                    continue;
                var meta = reg.MetaOf(id);
                m.Tiles.Add(new Tile
                {
                    Id = id, Name = meta?.Name ?? id.ToUpperInvariant(), Type = meta?.Type ?? "",
                    Players = meta != null ? GdFormat.F("%d-%d", (long)meta.MinPlayers, (long)meta.MaxPlayers) : "", Mine = id == myVote,
                });
            }
            m.Tiles.Add(new Tile { Id = "random", Name = "RANDOM", Mine = myVote == "random" });
            return m;
        }
    }

    /// <summary>game.gd:416-419 / hud.gd:737 the end-match vote as the HUD carries it ("endvote" + its line).</summary>
    public sealed class EndVoteModel
    {
        public bool On;
        public string Line = "";

        public static EndVoteModel From(HudData? h)
        {
            var m = new EndVoteModel();
            if (h == null || !(h.Extra.TryGetValue("endvote", out var e) && UiData.B(e)))
                return m;
            m.On = true;
            foreach (var l in h.Lines)
                if (l.StartsWith("BACK TO THE YARD?", StringComparison.Ordinal))
                    m.Line = l;
            return m;
        }
    }
}
