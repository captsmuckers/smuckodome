using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Yard;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-YARD-07, the vote menu's logic (scripts/ui/vote_menu.gd) with no UI in it; <see cref="VoteMenu"/> draws it.
    /// - Cards: one per all_games() row in its home order, plus a card for any Random pick someone voted for (:723).
    /// - show_votes (:719-777): the server's {id: [voter names]} -&gt; the VOTED row (most votes first, ties by name), my
    ///   vote as the server counted it, each card's count and voter chips, the tally line and the status line.
    /// - Filters and search (:480-509), the tags (:275-280: TYPE · LENGTH · NEEDS / MAX), greying out games outside
    ///   their player range (:847-853).
    /// - Selecting and voting (:413-419, :687-704): a click selects; a second press on the selected card votes (a
    ///   mouse re-click within 400 ms only selects). A game outside its range can't be voted unless you're the host.
    ///   TOWER WARS votes the type picked on its card, else teams from 4 players (:287-290).
    /// - Start now (:666-684): the tile the host is looking at starts; no tile shown = their vote.
    /// - The details panel (:421-466): name, tag, goal and how-to-play from the intro card, who voted; Random shows
    ///   "N GAMES IN THE HAT".
    /// </summary>
    public sealed class VoteMenuModel
    {
        public sealed class Card
        {
            public string Id = "", Title = "", Kind = "";
            public int Home;
            public List<string> Voters = new List<string>();
            public int Count => Voters.Count;
        }

        readonly YardVote _v;
        readonly Func<string, IntroCard?> _metaCard;
        public readonly List<Card> Cards = new List<Card>();
        readonly Dictionary<string, Card> _byId = new Dictionary<string, Card>();
        public GdDict<string, List<string>> ByGame = new GdDict<string, List<string>>();
        public List<string> VotedIds = new List<string>();
        public string MyVote = "", Filter = "all", Search = "", Shown = "", TowerPick = "";
        public string Status = "", Tally = "No votes yet. Pick something!";
        public int Humans = 1;
        public bool Host;
        string _startShown = "";
        public bool StartDisabled;
        /// <summary>Clock for the mouse re-click rule (ms); tests set it.</summary>
        public Func<long> NowMs = () => Environment.TickCount & 0x7fffffffL;
        long _mouseT = -10000;

        public VoteMenuModel(YardVote v, Func<string, IntroCard?>? metaCard = null)
        {
            _v = v;
            _metaCard = metaCard ?? (_ => null);
            foreach (var g in v.AllGames())
                Add(g[0], g[1], g[2]);
        }

        Card Add(string id, string title, string kind)
        {
            var c = new Card { Id = id, Title = title, Kind = kind, Home = Cards.Count };
            Cards.Add(c);
            _byId[id] = c;
            return c;
        }

        public Card? Of(string id) => _byId.TryGetValue(id, out var c) ? c : null;

        /// <summary>vote_menu.gd:827-831 _title_of.</summary>
        public string TitleOf(string id)
        {
            foreach (var g in _v.AllGames())
                if (g[0] == id)
                    return g[1];
            return YardVote.RandomName(id);
        }

        /// <summary>:275-280 _tag_text.</summary>
        public string TagText(string id, string kind)
        {
            if (id.StartsWith("random", StringComparison.Ordinal))
                return "RANDOM PICK";
            string note = _v.RangeNote(id, Humans);
            return kind.ToUpperInvariant() + "  ·  " + _v.LengthOf(id) + (note != "" ? "  ·  " + note : "");
        }

        /// <summary>:847-853: greyed out (outside its player range).</summary>
        public bool Out(string id) => !id.StartsWith("random", StringComparison.Ordinal) && _v.RangeNote(id, Humans) != "";

        /// <summary>:287-290 tower_vote.</summary>
        public string TowerVote() => TowerPick != "" ? TowerPick : (Humans >= 4 ? "towers:tltw" : "towers:ltw");

        public string RandomId() => Filter != "all" ? "random:" + Filter : "random";

        /// <summary>:473-477 _chip_name.</summary>
        public static string ChipName(string f)
        {
            foreach (var x in YardVote.Filters)
                if (x[0] == f)
                    return x[1];
            return f;
        }

        /// <summary>:116-125 the filter chips: [filter, "Name  N"], skipping empty pools.</summary>
        public List<(string F, string Text)> Chips()
        {
            var o = new List<(string, string)>();
            foreach (var f in YardVote.Filters)
            {
                int n = _v.Pool(f[0]).Count;
                if (n == 0)
                    continue;
                o.Add((f[0], GdFormat.F("%s  %d", f[1], (long)n)));
            }
            return o;
        }

        public string RandomButton => "?  " + YardVote.RandomName(RandomId());

        /// <summary>:490-494 passes: the main grid shows it (filter + search).</summary>
        public bool Passes(string id)
        {
            if (id.StartsWith("random", StringComparison.Ordinal) || !_v.Pool(Filter).Contains(id))
                return false;
            return Search == "" || TitleOf(id).ToLowerInvariant().Contains(Search) || id.Contains(Search);
        }

        /// <summary>The main grid, in home order (cards not in the VOTED row).</summary>
        public List<Card> Grid()
        {
            var o = new List<Card>();
            foreach (var c in Cards)
                if (!VotedIds.Contains(c.Id))
                    o.Add(c);
            o.Sort((a, b) => a.Home.CompareTo(b.Home));
            return o;
        }

        public List<Card> Voted()
        {
            var o = new List<Card>();
            foreach (var id in VotedIds)
                o.Add(_byId[id]);
            return o;
        }

        /// <summary>A grid card is shown (voted cards always are: :764-765).</summary>
        public bool Visible(Card c) => VotedIds.Contains(c.Id) || Passes(c.Id);

        /// <summary>:496-503 the ALL GAMES head.</summary>
        public string AllHead()
        {
            int n = 0;
            foreach (var c in Grid())
                if (Passes(c.Id)) n++;
            return (Filter == "all" ? "ALL GAMES" : ChipName(Filter).ToUpperInvariant()) + (Search != "" ? "  ·  \"" + Search + "\"" : "")
                + GdFormat.F("  (%d)", (long)n);
        }

        public void SetFilter(string f)
        {
            Filter = f;
            ApplyFilter();
        }

        public void SetSearch(string s)
        {
            Search = s.Trim().ToLowerInvariant();
            ApplyFilter();
        }

        /// <summary>:504-508: keep a shown card, or show the first visible one (else Random).</summary>
        void ApplyFilter()
        {
            if (Shown == "" || (Shown != "random" && !Shown.StartsWith("random", StringComparison.Ordinal) && !Passes(Shown) && !VotedIds.Contains(Shown)))
            {
                string first = "";
                foreach (var c in Grid())
                    if (Passes(c.Id)) { first = c.Id; break; }
                Shown = first != "" ? first : "random";
            }
        }

        /// <summary>:706-716 voted_order: ids with votes, most first, ties by title.</summary>
        public List<string> VotedOrder(GdDict<string, List<string>> byGame)
        {
            var ids = new List<string>();
            foreach (var kv in byGame)
                if (kv.Value.Count > 0)
                    ids.Add(kv.Key);
            ids.Sort((a, b) =>
            {
                int na = byGame[a].Count, nb = byGame[b].Count;
                if (na != nb) return nb.CompareTo(na);
                return string.CompareOrdinal(TitleOf(a), TitleOf(b));
            });
            return ids;
        }

        /// <summary>:779-787 tally_text.</summary>
        public string TallyText(GdDict<string, List<string>> byGame, string sep = " · ", int most = 3)
        {
            var parts = new List<string>();
            var order = VotedOrder(byGame);
            for (int i = 0; i < Math.Min(most, order.Count); i++)
                parts.Add(NiceName(order[i]) + " " + byGame[order[i]].Count);
            if (order.Count > most)
                parts.Add(GdFormat.F("+%d more", (long)(order.Count - most)));
            return string.Join(sep, parts);
        }

        /// <summary>:791-805 nice_name: "ELEVATOR OF DOOM" -&gt; "Elevator of Doom"; Random picks -&gt; "Random", "Random Teams".</summary>
        public string NiceName(string id)
        {
            if (id.StartsWith("random", StringComparison.Ordinal))
            {
                string f = YardVote.FilterOf(id);
                return f == "" || f == "all" ? "Random" : "Random " + GdStrings.Capitalize(f);
            }
            var words = new List<string>();
            foreach (var w in TitleOf(id).Split(' '))
            {
                string lw = w.ToLowerInvariant();
                if (words.Count > 0 && Array.IndexOf(new[] { "of", "the", "a", "and", "in", "on" }, lw) >= 0)
                    words.Add(lw);
                else
                {
                    var parts = new List<string>();
                    foreach (var p in lw.Split('-'))
                        // (Godot: `a if p.length() > 0 and parts.is_empty() or p.length() > 3 else p`: and binds first)
                        // GODOT-BUG? Godot's "CUL-DE-SAC CUP" -> "Cul-de-sac Cup" ("sac" is 3 letters); hud.gd's comment says "Cul-de-Sac".
                        parts.Add((p.Length > 0 && parts.Count == 0) || p.Length > 3 ? p.Substring(0, 1).ToUpperInvariant() + p.Substring(1) : p);
                    words.Add(string.Join("-", parts));
                }
            }
            return string.Join(" ", words);
        }

        /// <summary>:719-777 show_votes: the server's {id: [voter names]} and the status line. me: my name.</summary>
        public void ShowVotes(GdDict<string, List<string>> byGame, string line, string me)
        {
            ByGame = byGame;
            foreach (var kv in byGame)
                if (me != "" && kv.Value.Contains(me))
                    MyVote = kv.Key;   // what the server counted for me
            var order = VotedOrder(byGame);
            foreach (var id in order)
                if (Of(id) == null)
                    Add(id, YardVote.RandomName(id), "");   // a Random pick someone voted for
            if (!Same(order, VotedIds))
            {
                VotedIds = order;
                ApplyFilter();
            }
            foreach (var c in Cards)
                c.Voters = byGame.TryGetValue(c.Id, out var n) ? n : new List<string>();
            Tally = order.Count > 0 ? TallyText(byGame, "   ·   ", 99) : "No votes yet. Pick something!";
            Status = line;
            if (!line.Contains(" in ") || _startShown != Shown)
                StartDisabled = false;   // re-enabled once the countdown is over / reset, or the host picks another tile
        }

        static bool Same(List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>:468-470 _voters_text.</summary>
        public string VotersText(string id)
            => ByGame.TryGetValue(id, out var n) && n.Count > 0 ? "Voted: " + string.Join(", ", n) : "";

        /// <summary>:808-824 the chips: the first 4 names (9 letters), then "+N".</summary>
        public static (List<string> Names, string More) ChipNames(List<string> names)
        {
            var o = new List<string>();
            for (int i = 0; i < Math.Min(4, names.Count); i++)
                o.Add(names[i].Length > 9 ? names[i].Substring(0, 9) : names[i]);
            return (o, names.Count > 4 ? GdFormat.F("+%d", (long)(names.Count - 4)) : "");
        }

        /// <summary>
        /// :413-419 _select: show a card; pressing the shown card again votes (a mouse re-click within 400 ms of the
        /// click only selects). Returns the id to send as a vote, or null. mouse: this press came from a mouse click.
        /// </summary>
        public string? Select(string id, bool mouse = false)
        {
            bool again = id == Shown;
            Shown = id;
            if (mouse)
                _mouseT = NowMs();   // (gui_input sets _mouse_t before pressed fires: a mouse click never votes here)
            if (again && NowMs() - _mouseT > 400)
                return Vote(id == "random" ? RandomId() : id);
            return null;
        }

        /// <summary>A mouse double click on a tile: select and vote (:215-220).</summary>
        public string? DoubleClick(string id)
        {
            Shown = id;
            return Vote(id);
        }

        /// <summary>
        /// :687-704 _vote: my vote (the id to send: TOWER WARS sends its type), or null when the game is outside its
        /// player range and I'm not the host (the tile says why).
        /// </summary>
        public string? Vote(string id)
        {
            if (!id.StartsWith("random", StringComparison.Ordinal) && _v.RangeNote(id, Humans) != "" && !Host)
                return null;
            MyVote = id;
            return id == "towers" ? TowerVote() : id;
        }

        /// <summary>:337-345 the TOWER WARS type buttons: pick it, re-cast if TOWER WARS is my vote (the id to send).</summary>
        public string? PickTower(string typeId)
        {
            TowerPick = typeId;
            Shown = "towers";
            return MyVote == "towers" ? Vote("towers") : null;
        }

        /// <summary>:666-684 _start_now: what the host starts (the tile shown, else their vote).</summary>
        public string StartNowPick()
        {
            string sel = Shown == "random" ? RandomId() : Shown;
            string pick = sel != "" ? sel : MyVote;
            if (pick == "towers")
                pick = TowerVote();
            StartDisabled = true;
            _startShown = Shown;
            return pick;
        }

        /// <summary>The details panel (:421-466).</summary>
        public sealed class Details
        {
            public string Name = "", Tag = "", Goal = "", How = "", Votes = "", VoteButton = "VOTE";
            public bool RandomCard, Teams, TowerTypes, VoteBlocked;
            public string TowerOn = "";
        }

        public Details Detail(Func<string, string>? fill = null)
        {
            fill ??= s => s;
            var d = new Details();
            string id = Shown;
            if (id.StartsWith("random", StringComparison.Ordinal))
            {
                string rid = id == "random" ? RandomId() : id;
                string f = YardVote.FilterOf(rid);
                d.RandomCard = true;
                d.Name = YardVote.RandomName(rid);
                d.Tag = GdFormat.F("%d GAMES IN THE HAT", (long)_v.Pool(f, Humans, true).Count);
                d.Goal = "Can't decide? Let fate pick.";
                d.How = GdFormat.F("If Random gets the most votes, the yard picks a game%s at random that fits this many players. It never picks the game you just played%s.",
                    f == "all" ? "" : GdFormat.F(" from the %s filter", ChipName(f)), f == "all" ? ", or a LONG game" : "");
                d.Votes = VotersText(rid);
            }
            else if (id != "")
            {
                string title = "", kind = "";
                foreach (var g in _v.AllGames())
                    if (g[0] == id) { title = g[1]; kind = g[2]; }
                string cardId = id;
                d.TowerTypes = id == "towers";
                if (d.TowerTypes)
                {
                    d.TowerOn = TowerVote();
                    cardId = d.TowerOn.Split(':')[1];
                }
                var card = Intros.Card(cardId, _metaCard);
                d.Name = title;
                d.Tag = TagText(id, kind);
                d.Teams = kind == "Teams";
                d.Goal = fill(card.Goal ?? "");
                var lines = new List<string>();
                if (card.How != null)
                    foreach (var l in card.How)
                        lines.Add("•  " + fill(l));
                d.How = string.Join("\n", lines);
                d.Votes = VotersText(id);
            }
            // :862-873 the VOTE button: YOUR VOTE on my vote, blocked outside the range (not for the host)
            string sid = Shown == "random" ? RandomId() : Shown;
            bool mine = sid == MyVote;
            d.VoteButton = mine ? "YOUR VOTE" : "VOTE";
            d.VoteBlocked = (!sid.StartsWith("random", StringComparison.Ordinal) && _v.RangeNote(sid, Humans) != "" && !Host) || sid == "";
            return d;
        }
    }
}
