using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Yard;
using SmuckoDome.Game.UI;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-YARD-07: the vote menu (vote_menu.gd) over YardVote's real list (GAMES minus PARKED, as Godot's labs see it).
    /// VoteOrder is lobby.gd:390-471 _vote_order_lab with the same votes and the same asserts, on the drawn menu.
    /// VoteTowers is the UI half of _vote_towers_lab (one TOWER WARS card, the type pick).
    /// </summary>
    public class VoteMenuTests
    {
        sealed class Room : IYardRoom
        {
            public readonly List<int> B = new List<int>();
            public IReadOnlyList<int> Bodies => B;
            public bool InRoster(int pid) => true;
            public string RosterName(int pid) => "P" + pid;
            public string BodyName(int pid) => "";
            public bool IsHost(int pid) => pid == 1;
            public void Announce(string text) { }
            public void Log(string line) { }
            public void RequestMode(string id) { }
        }

        internal static (VoteMenu V, VoteMenuModel M, YardVote Y) Make(int humans = 6, bool host = false)
        {
            var room = new Room();
            for (int i = 0; i < humans; i++) room.B.Add(i + 1);
            var y = new YardVote(room, new GodotGlobalRandom(1)) { BotsOn = true };
            var m = new VoteMenuModel(y) { Humans = humans, Host = host };
            var v = new VoteMenu();
            v.Bind(m);
            v.Open();
            return (v, m, y);
        }

        static GdDict<string, List<string>> By(params (string Id, string[] Names)[] e)
        {
            var d = new GdDict<string, List<string>>();
            foreach (var (id, n) in e) d[id] = new List<string>(n);
            return d;
        }

        /// <summary>(2026-12-23: every game was an empty blue box.) A new game needs a picture: tools/vote_pictures.</summary>
        [Test]
        public void EveryGameHasAPicture()
        {
            var none = new List<string>();
            foreach (var id in new List<string>(new SmuckoDome.App.ModeRegistry().Ids) { "towers" })
                if (id != "lobby" && id != "template" && System.Array.IndexOf(SmuckoDome.Core.Yard.YardVote.Parked, id) < 0 && VoteMenu.Picture(id) == null)
                    none.Add(id);
            Assert.IsEmpty(none, "no Resources/UI/Games/<id>.jpg for " + string.Join(", ", none));
        }

        [Test]
        public void VoteOrder()
        {
            var (v, m, y) = Make();
            string me = "Me";
            var all = new List<string>();
            foreach (var g in y.AllGames()) all.Add(g[0]);
            Assert.IsFalse(all.Contains("yard_sale"), "PAWN SHOP is shelved: not on the board and never the random pick");
            Assert.IsFalse(all.Contains("sentai"), "the robot fight is tabled");
            var first = By(("kart", new[] { me, "Ann" }), ("elevator", new[] { "Bob", "Cat", "Dan" }), ("random:Teams", new[] { "Eve" }));
            m.ShowVotes(first, "4 / 6 voted", me);
            v.Paint();
            CollectionAssert.AreEqual(new[] { "elevator", "kart", "random:Teams" }, v.Ids(true), "voted_row");
            Assert.IsFalse(v.Ids(false).Contains("kart"), "kart_in_grid");
            Assert.AreEqual("kart", m.MyVote, "mine");
            Assert.IsTrue(v.MineShown("kart") && !v.MineShown("elevator"), "mine_tag");
            Assert.AreEqual("3", v.CountText("elevator"));
            CollectionAssert.AreEqual(new[] { "Bob", "Cat", "Dan" }, v.VoterChips("elevator"));
            StringAssert.StartsWith("Elevator of Doom 3 · ", m.TallyText(first));
            Assert.AreEqual("4 / 6 voted", v.Root.Q<Label>("status").text);

            // Kart overtakes, the elevator voters leave: kart first, the elevator goes home in the grid.
            m.ShowVotes(By(("kart", new[] { me, "Ann", "Bob", "Cat" }), ("random:Teams", new[] { "Eve" })), "", me);
            v.Paint();
            CollectionAssert.AreEqual(new[] { "kart", "random:Teams" }, v.Ids(true), "voted_row_2");
            var grid = v.Ids(false);
            Assert.AreEqual(all.IndexOf("elevator"), grid.IndexOf("elevator"), "elevator_home");
            Assert.IsTrue(v.Ids(false, true).Contains("elevator"), "the elevator card is visible again");

            // Nobody votes: the VOTED row hides, every game is back in order.
            m.ShowVotes(new GdDict<string, List<string>>(), "", me);
            v.Paint();
            grid = v.Ids(false);
            for (int i = 0; i < all.Count; i++)
                Assert.AreEqual(all[i], grid[i], "back_in_order " + i);
            Assert.IsFalse(v.VotedRowShown, "voted_hidden");
            Assert.AreEqual("No votes yet. Pick something!", v.Root.Q<Label>("tally").text);

            // Search + filter
            m.SetFilter("Teams");
            m.SetSearch("tug");
            v.Paint();
            CollectionAssert.AreEqual(new[] { "tug" }, v.Ids(false, true), "search_tug");
            StringAssert.StartsWith("TEAMS  ·  \"tug\"  (1)", v.Root.Q<Label>("all_head").text);
        }

        [Test]
        public void VoteTowers()
        {
            var (v, m, y) = Make(humans: 3);
            int towers = 0;
            foreach (var c in m.Cards)
                if (c.Id == "towers") towers++;
                else Assert.IsFalse(c.Id == "ltw" || c.Id == "tltw" || c.Id == "poker" || c.Id == "blackjack", c.Id);
            Assert.AreEqual(1, towers, "one TOWER WARS card");
            Assert.AreEqual("towers:ltw", m.Vote("towers"), "3 players: free-for-all by default");
            m.Humans = 4;
            Assert.AreEqual("towers:tltw", m.Vote("towers"), "4 players: teams");
            Assert.AreEqual("towers:ltw", m.PickTower("towers:ltw"), "picking a type re-casts my TOWER WARS vote");
            var d = m.Detail();
            Assert.IsTrue(d.TowerTypes);
            Assert.AreEqual("towers:ltw", d.TowerOn);
            Assert.AreEqual("YOUR VOTE", d.VoteButton);
            StringAssert.StartsWith("FREE-FOR-ALL / TEAMS  ·  LONG", m.TagText("towers", "Free-for-all / Teams"));
            v.Paint();
            Assert.AreEqual(S(v, "type_ltw"), "yellow");
        }

        static string S(VoteMenu v, string name)
            => v.Root.Q<Button>(name).style.backgroundColor.value == UiStyle.Yellow ? "yellow" : "other";

        /// <summary>:687-692: a game outside its player range can't be voted (the tile says why), except by the host;
        /// out-of-range tiles are greyed.</summary>
        [Test]
        public void RangeBlocksAVoteButNotTheHost()
        {
            var (v, m, _) = Make(humans: 17);
            Assert.AreEqual("MAX 16", m.TagText("kart", "Free-for-all").Split(new[] { "  ·  " }, System.StringSplitOptions.None)[2]);
            Assert.IsNull(m.Vote("kart"));
            Assert.AreNotEqual("kart", m.MyVote);
            Assert.IsTrue(m.Out("kart"));
            m.Shown = "kart";
            Assert.IsTrue(m.Detail().VoteBlocked);
            m.Host = true;
            Assert.AreEqual("kart", m.Vote("kart"), "the host may still pick it");
            Assert.IsFalse(m.Detail().VoteBlocked);
            Assert.AreEqual("random", m.Vote("random"), "Random is never out of range");
        }

        /// <summary>:413-419 + the owner's 2026-11-29 rule: a click selects; pressing the shown card again votes
        /// (a pad's A), but a mouse re-click only selects; a double click votes. Start now takes the shown tile.</summary>
        [Test]
        public void SelectThenVoteAndStartNow()
        {
            var (_, m, _) = Make(host: true);
            long now = 100000;
            m.NowMs = () => now;
            Assert.IsNull(m.Select("tug", mouse: true));
            Assert.AreEqual("tug", m.Shown);
            now += 2000;
            Assert.IsNull(m.Select("tug", mouse: true), "a mouse re-click never votes");
            now += 2000;
            Assert.AreEqual("tug", m.Select("tug"), "A again on the selected card votes");
            Assert.AreEqual("bridge", m.DoubleClick("bridge"));
            Assert.AreEqual("bridge", m.MyVote);
            m.Shown = "kart";
            Assert.AreEqual("kart", m.StartNowPick(), "the tile the host is looking at starts");
            Assert.IsTrue(m.StartDisabled);
            m.ShowVotes(new GdDict<string, List<string>>(), "1 / 6 voted", "Me");
            Assert.IsFalse(m.StartDisabled, "no countdown: Start is back");
            m.SetFilter("Teams");
            m.Shown = "random";
            Assert.AreEqual("random:Teams", m.StartNowPick(), "Random takes the filter");
            m.Shown = "";
            Assert.AreEqual("bridge", m.StartNowPick(), "nothing shown: my vote");
        }

        /// <summary>:779-805 tally_text / nice_name.</summary>
        [Test]
        public void TallyAndNiceNames()
        {
            var (_, m, _) = Make();
            Assert.AreEqual("Smuckodome Grand Prix", m.NiceName("kart"));
            Assert.AreEqual("Elevator of Doom", m.NiceName("elevator"));
            Assert.AreEqual("Duct Tape Bridge", m.NiceName("bridge"));
            Assert.AreEqual("Random", m.NiceName("random"));
            Assert.AreEqual("Random Teams", m.NiceName("random:Teams"));
            var by = By(("kart", new[] { "A", "B" }), ("elevator", new[] { "C", "D", "E" }), ("tug", new[] { "F" }), ("bridge", new[] { "G" }));
            Assert.AreEqual("Elevator of Doom 3 · Smuckodome Grand Prix 2 · Duct Tape Bridge 1 · +1 more", m.TallyText(by));
            var (names, more) = VoteMenuModel.ChipNames(new List<string> { "Alexandrina", "B", "C", "D", "E", "F" });
            CollectionAssert.AreEqual(new[] { "Alexandri", "B", "C", "D" }, names);
            Assert.AreEqual("+2", more);
        }
    }
}
