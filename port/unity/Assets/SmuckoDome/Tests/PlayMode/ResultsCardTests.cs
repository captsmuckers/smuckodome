using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-UI-09 / section 7 item #12: results_card.gd as ResultsCardView (UI Toolkit). The pure helpers (ordinal,
    /// val_text, the count-up, the grid's columns, the fit, the ribbon colour, the tips) as Godot's; the card message
    /// carries the whole card (teams, colours, awards, MVP pay); on a panel: 16 players = a podium of three + 13 cards,
    /// what the cards show = the data (results_lab.gd widget_rows / widget_my_pay), revealed from last place up with the
    /// pay counting to the paid amount, WATCHING for a viewer who didn't play, fits 1280 x 720 at 0.75 or more; the teams
    /// layout (banners, team ranks, reveal row by row); an early end (NO PAYOUT, no pay box).
    /// </summary>
    public class ResultsCardTests
    {
        static ResultsCard Card(int n, string layout = "ffa", string unit = "PTS")
        {
            var c = new ResultsCard { Kind = "match", Mode = "patio_panic", Title = "Patio Panic", Fmt = layout == "teams" ? "Teams" : "Free-for-all", Layout = layout,
                Head = "BOB WINS!", Sub = "12 PTS", Unit = unit, Details = "Bob 12\nYou 9", Time = 10.0 };
            for (int i = 0; i < n; i++)
            {
                var r = new ResultsRow { Pid = i == 1 ? 1 : 100 + i, Name = i == 0 ? "Bob" : (i == 1 ? "Host" : "Player" + i), Color = new Rgba(0.2f + i * 0.04f, 0.5f, 0.8f), Rank = i + 1,
                    Win = i == 0, Mvp = i == 0, MvpPay = 25, Val = 12 - i * 0.5, Pay = 100 - i * 5, Bot = i >= 4, Team = layout == "teams" ? i % 2 : -1, Pts = 3, Total = 9, Secs = 125 };
                r.Tcol = r.Team == 0 ? new Rgba(0.95f, 0.25f, 0.2f) : new Rgba(0.25f, 0.5f, 1.0f);
                r.Look = SmuckoDome.Core.Players.Looks.List[i % SmuckoDome.Core.Players.Looks.List.Count].Id;
                r.Outfit["hat"] = i % 2 == 0 ? "cap" : "";
                if (i == 2)
                {
                    r.Awards.Add(("Pusher", "fame", "7 shoves"));
                    r.Awards.Add(("Butterfingers", "shame", "dropped it 4 times"));
                    r.Awards.Add(("Sniper", "fame", "3 goals"));
                }
                c.Rows.Add(r);
            }
            if (layout == "teams")
            {
                c.Teams.Add(new ResultsTeam { T = 0, Name = "RED", Color = new Rgba(0.95f, 0.25f, 0.2f), Score = 1, Won = false });
                c.Teams.Add(new ResultsTeam { T = 1, Name = "BLUE", Color = new Rgba(0.25f, 0.5f, 1.0f), Score = 2, Won = true });
            }
            return c;
        }

        [Test]
        public void HelpersAsGodot()
        {
            Assert.AreEqual(new[] { "1ST", "2ND", "3RD", "4TH", "11TH", "12TH", "13TH", "21ST", "22ND", "111TH", "103RD" },
                new[] { 1, 2, 3, 4, 11, 12, 13, 21, 22, 111, 103 }.Select(ResultsCardView.Ordinal).ToArray());
            Assert.AreEqual("", ResultsCardView.ValText(-1, "PTS"), "no number");
            Assert.AreEqual("", ResultsCardView.ValText(3, ""), "no unit");
            Assert.AreEqual("12 PTS", ResultsCardView.ValText(12.0, "PTS"));
            Assert.AreEqual("12.5 m", ResultsCardView.ValText(12.5, "m"));
            Assert.AreEqual("$40", ResultsCardView.ValText(40, "$"));
            Assert.AreEqual(0, ResultsCardView.Count(100, 0.35), "counting starts 0.35 s after the reveal");
            Assert.AreEqual(50, ResultsCardView.Count(100, 0.8));
            Assert.AreEqual(100, ResultsCardView.Count(100, 1.25), "done 0.9 s later");
            Assert.AreEqual(100, ResultsCardView.Count(100, 9));
            Assert.AreEqual(0, ResultsCardView.Count(-1, 9), "no wallet: 0");
            Assert.AreEqual(new[] { 1, 1, 3, 2, 2, 2, 3, 3, 4 }, new[] { 1, 2, 3, 4, 5, 6, 7, 12, 13 }.Select(ResultsCardView.GridCols).ToArray());
            Assert.AreEqual(1f, ResultsCardView.FitScale(new Vector2(1280, 720), new Vector2(600, 400)), "never grows");
            Assert.AreEqual((720f - 24f) / 900f, ResultsCardView.FitScale(new Vector2(1280, 720), new Vector2(900, 900)), 1e-5f);
            var c = Card(4);
            Assert.AreEqual(ResultsCardView.Gold, ResultsCardView.RibbonColor(c));
            c.Head = "DRAW";
            Assert.AreNotEqual(ResultsCardView.Gold, ResultsCardView.RibbonColor(c), "a draw is grey");
            var t = Card(4, "teams");
            Assert.AreEqual(new Color(0.25f, 0.5f, 1.0f, 1f), ResultsCardView.RibbonColor(t), "the winning team's colour");
            Assert.AreEqual("Bob\n2:05 in play\n+3 party pts (9 total)\nMVP +25", ResultsCardView.TipFor(c.Rows[0]));
            Assert.AreEqual("Butterfingers\ndropped it 4 times\n(shame)", ResultsCardView.TipAward(("Butterfingers", "shame", "dropped it 4 times")));
        }

        [Test]
        public void CardMessageCarriesTheWholeCard()
        {
            var c = Card(6, "teams");
            var w = new NetWriter();
            CardMsg.From(c).Write(w);
            var m = new CardMsg();
            m.Read(new NetReader(w.ToSegment()));
            var b = m.ToCard();
            Assert.AreEqual("teams", b.Layout);
            Assert.AreEqual("Teams", b.Fmt);
            Assert.AreEqual(2, b.Teams.Count);
            Assert.IsTrue(b.Teams[1].Won);
            Assert.AreEqual("BLUE", b.Teams[1].Name);
            Assert.AreEqual(c.Rows.Count, b.Rows.Count);
            for (int i = 0; i < c.Rows.Count; i++)
            {
                Assert.AreEqual(c.Rows[i].Team, b.Rows[i].Team);
                Assert.AreEqual(c.Rows[i].Tcol, b.Rows[i].Tcol);
                Assert.AreEqual(c.Rows[i].Color, b.Rows[i].Color);
                Assert.AreEqual(c.Rows[i].Bot, b.Rows[i].Bot);
                Assert.AreEqual(c.Rows[i].MvpPay, b.Rows[i].MvpPay);
                Assert.AreEqual(c.Rows[i].Secs, b.Rows[i].Secs);
                CollectionAssert.AreEqual(c.Rows[i].Awards, b.Rows[i].Awards);
                Assert.AreEqual(c.Rows[i].Look, b.Rows[i].Look, "the look (the portrait)");
                Assert.AreEqual(i % 2 == 0 ? "cap" : null, b.Rows[i].Outfit.Get("hat", null), "the outfit (worn items only)");
            }
        }

        static UIDocument Doc(GameObject holder, PanelSettings ps)
        {
            var doc = holder.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            return doc;
        }

        static PanelSettings Ps()
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1280, 720);
            ps.match = 0.5f;
            return ps;
        }

        static void Mount(UIDocument doc, VisualElement e)
        {
            var root = doc.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
                root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
            root.Add(e);
        }

        static string Txt(VisualElement e, string name) => e.Q<Label>(name)?.text ?? "(none)";

        [UnityTest]
        public IEnumerator SixteenPlayers()
        {
            var ps = Ps();
            var holder = new GameObject("results_doc");
            try
            {
                var doc = Doc(holder, ps);
                yield return null;
                var v = new ResultsCardView();
                Mount(doc, v.Root);
                var c = Card(16);
                v.Show(c, 1);
                // results_lab.gd widget_rows / widget_my_pay
                CollectionAssert.AreEqual(c.Rows.Select(r => (r.Name, r.Rank, r.Pay)).ToList(), v.ShownRows.Select(r => (r.Name, r.Rank, r.Pay)).ToList());
                Assert.AreEqual(95, v.MyPay, "the host's own pay in the footer");
                Assert.IsNotNull(v.Root.Q("podium0"));
                Assert.IsNotNull(v.Root.Q("podium1"));
                Assert.IsNotNull(v.Root.Q("podium2"));
                Assert.AreEqual(13, v.Root.Query("row").ToList().Count, "13 cards under the podium");
                var pod = v.Root.Q("podium");
                Assert.AreEqual(new[] { "podium1", "podium0", "podium2" }, pod.Children().Select(x => x.name).ToArray(), "2nd, 1st, 3rd");
                for (int i = 0; i < 3; i++)
                    yield return null;
                v.Tick(0.0, false);
                yield return null;
                var size = v.BoxSize;
                float s720 = ResultsCardView.FitScale(new Vector2(1280, 720), size);
                Debug.Log(GdFormat.F("PCLAB results_card_16 box %.0fx%.0f scale_720 %.2f", size.x, size.y, s720));
                Assert.GreaterOrEqual(s720, 0.75f, "16 players fit 1280 x 720 at 0.75 or more (results_lab.gd fits_720)");
                // the reveal: last place first, the winner last; nothing before 0.2 s
                var first = v.Root.Q("podium0").Children().First();
                var last = v.Root.Query("row").ToList().Last().Children().First();
                Assert.AreEqual(0f, first.style.opacity.value, "the winner hidden at first");
                v.Tick(0.25, false);
                Assert.AreEqual(1f, last.style.opacity.value, "last place pops in first");
                Assert.AreEqual(0f, first.style.opacity.value, "the winner still hidden");
                v.Tick(1.6, false);
                Assert.AreEqual(1f, first.style.opacity.value, "the podium after the rows (results_card.gd's order: 1st, 2nd, 3rd)");
                v.Tick(1.5, false);
                Assert.AreEqual("+100", v.Root.Q("podium0").Q<Label>("pay").text, "the winner's pay counted up");
                Assert.AreEqual("+95", Txt(v.Root.Q("footer"), "my_pay"), "the footer's pay counted up");
                Assert.IsTrue(v.CoinDone, "the coin landed (cash)");
                Assert.AreEqual("1ST", Txt(v.Root.Q("podium0"), "place"));
                Assert.IsNotNull(v.Root.Q("podium1").Q("you"), "YOU on the host's card");
                Assert.IsNotNull(v.Root.Q("podium0").Q("mvp"), "the MVP badge");
                Assert.AreEqual(3, v.Root.Q("podium2").Query<VisualElement>().ToList().Count(x => x.name.StartsWith("chip_")), "the three award chips");
                CollectionAssert.Contains(v.Tips(), "Pusher\n7 shoves", "a chip's tip: title + detail");
                CollectionAssert.Contains(v.Tips(), "MVP  +25");
                StringAssert.StartsWith("TO THE YARD", Txt(v.Root, "to_yard"));
                // Tab: the details
                v.Tick(0.1, true);
                Assert.IsTrue(v.DetailsOpen);
                Assert.AreEqual(DisplayStyle.Flex, v.Root.Q("details").style.display.value);
                Assert.AreEqual("Bob 12\nYou 9", Txt(v.Root, "details_text"));
                v.Tick(0.1, false);
                Assert.AreEqual(DisplayStyle.None, v.Root.Q("details").style.display.value);
                // a viewer who didn't play: WATCHING, no pay of their own
                v.Show(c, 777);
                Assert.AreEqual(-1, v.MyPay);
                Assert.AreEqual("WATCHING", Txt(v.Root, "watching"));
                Assert.IsNull(v.Root.Q("my_pay"));
                v.Clear();
                Assert.AreEqual(DisplayStyle.None, v.Root.style.display.value);
                Assert.AreEqual(0, v.Root.childCount);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(ps);
            }
        }

        /// <summary>portrait.gd as the card uses it (results_card.gd:485-487, 578): the podium asks for each placed player's
        /// waist-up picture, live (the winning 1st cheers: emote-yes), the cards for a still head shot; the team tint goes
        /// with a team row; with no picture (nothing draws) the initial stays.</summary>
        [Test]
        public void PortraitsAsked()
        {
            var v = new ResultsCardView();
            var asked = new List<(string Name, Vector2Int Px, string Shot, string Anim, bool Live)>();
            v.MakePortrait = (r, px, shot, anim, live) => { asked.Add((r.Name, px, shot, anim, live)); return null; };
            v.Show(Card(6), 1);
            Assert.AreEqual(6, asked.Count, "one picture a card");
            var bob = asked.Find(a => a.Name == "Bob");
            Assert.AreEqual(("body", "emote-yes", true), (bob.Shot, bob.Anim, bob.Live), "the winner on the podium cheers, live");
            Assert.AreEqual(new Vector2Int((int)(196 * 1.4f), (int)(196 * 0.74f * 1.4f)), bob.Px, "196 px wide (6 players), 1.4x");
            var host = asked.Find(a => a.Name == "Host");
            Assert.AreEqual(("body", "idle", true), (host.Shot, host.Anim, host.Live));
            var p4 = asked.Find(a => a.Name == "Player4");
            Assert.AreEqual(("head", "idle", false, new Vector2Int(96, 96)), (p4.Shot, p4.Anim, p4.Live, p4.Px), "a card: a still head shot");
            Assert.AreEqual(6, v.Root.Query<Label>("initial").ToList().Count, "no pictures: the initials");
            Assert.AreEqual(0, v.Portraits.Count);
        }

        [UnityTest]
        public IEnumerator TeamsAndEarly()
        {
            var ps = Ps();
            var holder = new GameObject("results_doc");
            try
            {
                var doc = Doc(holder, ps);
                yield return null;
                var v = new ResultsCardView();
                Mount(doc, v.Root);
                var c = Card(6, "teams");
                v.Show(c, 1);
                Assert.IsNull(v.Root.Q("podium"), "no podium in teams");
                Assert.AreEqual("RED", Txt(v.Root.Q("banner0"), "team_name"));
                Assert.IsNotNull(v.Root.Q("banner1").Q("win"), "WIN on the winning team's banner");
                Assert.IsNull(v.Root.Q("banner0").Q("win"));
                Assert.AreEqual("2", Txt(v.Root.Q("banner1"), "score"));
                var red = v.Root.Q("team0").Query("row").ToList();
                Assert.AreEqual(3, red.Count);
                Assert.AreEqual(new[] { "1", "2", "3" }, red.Select(r => Txt(r, "rank")).ToArray(), "team ranks, not overall");
                // row by row, both teams together, from the banners down (results_card.gd:196-206)
                v.Tick(0.25, false);
                Assert.AreEqual(1f, v.Root.Q("banner0").Children().First().style.opacity.value, "the banners first");
                Assert.AreEqual(0f, v.Root.Q("team1").Query("row").ToList().Last().Children().First().style.opacity.value, "the last row not yet");
                v.Tick(2.0, false);
                Assert.AreEqual(1f, v.Root.Q("team1").Query("row").ToList().Last().Children().First().style.opacity.value);
                // ended early
                var e = new ResultsCard { Kind = "early", Title = "Patio Panic", Head = "MATCH ENDED EARLY", Sub = "HOST CALLED IT", Time = 5 };
                v.Show(e, 1);
                Assert.AreEqual("NO PAYOUT", Txt(v.Root, "stamp_text"));
                Assert.IsNull(v.Root.Q("my_pay"), "no pay box");
                Assert.IsNull(v.Root.Q("watching"));
                Assert.AreEqual(ResultsCardView.Shame, ResultsCardView.RibbonColor(e));
                yield return null;
                v.Tick(0.1, false);
                StringAssert.StartsWith("TO THE YARD  5", Txt(v.Root, "to_yard"));
            }
            finally
            {
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(ps);
            }
        }
    }
}
