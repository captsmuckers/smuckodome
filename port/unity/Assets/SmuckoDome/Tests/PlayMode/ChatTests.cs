using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Chat;
using SmuckoDome.Game.UI;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>scripts/chat.gd + chat_box.gd (Game/Chat/ChatNet, Game/UI/ChatBox): the cleaning, the relay over the
    /// net (names stamped by the server, All to everyone, Team to the team only), the rate limit (RATE_N in RATE_T, then
    /// "Slow down" to the sender only), join / leave lines, and the box's markup and fade.</summary>
    public class ChatTests
    {
        [Test]
        public void CleanAsChatGd()
        {
            Assert.AreEqual("hi there", ChatNet.Clean("  hi \u0001\t there\n "));
            Assert.AreEqual("a b", ChatNet.Clean("a‮b"), "bidi tricks become spaces");
            Assert.AreEqual("ab c", ChatNet.Clean("ab​​c"), "zero-width marks too, squashed");
            Assert.AreEqual(ChatNet.MaxLen, ChatNet.Clean(new string('x', 900)).Length);
            Assert.AreEqual("", ChatNet.Clean(" \u0007 "));
        }

        [Test]
        public void BoxMarkupAndFade()
        {
            var box = new ChatBox();
            Assert.AreEqual("<i><color=#D8D0B8><noparse>Bob joined</noparse></color></i>", ChatBox.Markup(new ChatLine(ChatNet.System, 0, "", Rgba.White, "Bob joined")));
            string m = ChatBox.Markup(new ChatLine(ChatNet.Team, 2, "Ann", new Rgba(1, 0, 0), "<b>go</b>"));
            StringAssert.StartsWith("<color=#7DFF7D>[TEAM]</color> <b><color=#FF4040><noparse>Ann</noparse></color></b>: ", m);
            StringAssert.Contains("<noparse><b>go</b></noparse>", m, "what people type is never markup");
            for (int i = 0; i < 9; i++)
                box.AddLine(new ChatLine(ChatNet.All, 2, "Ann", Rgba.White, "line " + i), 100.0 + i * 0.1);
            box.Tick(101.0);
            int shown = Enumerable.Range(0, box.LineCount).Count(i => box.LineAt(i).style.display.value != UnityEngine.UIElements.DisplayStyle.None);
            Assert.AreEqual(ChatBox.Shown, shown, "the last SHOWN lines only");
            box.Tick(100.8 + ChatBox.ShowT - ChatBox.FadeT * 0.5);
            Assert.AreEqual(0.5f, box.LineAt(8).style.opacity.value, 0.06f, "fading over FADE_T");
            box.Open(false);
            box.Tick(200.0);
            Assert.IsTrue(Enumerable.Range(0, box.LineCount).All(i => box.LineAt(i).style.opacity.value == 1f), "typing shows the whole history");
            var sent = new List<(string, bool)>();
            box.Send = (t, team) => sent.Add((t, team));
            box.Submit("  ");
            Assert.IsFalse(box.Typing);
            Assert.AreEqual(0, sent.Count, "blank lines aren't sent");
            box.Open(true);
            box.Submit("hello");
            Assert.AreEqual(("hello", false), sent[0], "no team: sent to all");
            for (int i = 0; i < 70; i++)
                box.AddLine(new ChatLine(ChatNet.All, 2, "Ann", Rgba.White, "x"), 300.0);
            Assert.AreEqual(ChatBox.KeepLines, box.LineCount);
        }

        static SessionPeer Join(string name, ushort port, out Roster r)
        {
            var node = SmuckoDome.Net.NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", port);
            return cl;
        }

        static List<string> Texts(ChatNet c) => c.Log.Select(l => (l.Kind == ChatNet.System ? "" : l.Name + ": ") + l.Text).ToList();

        [UnityTest]
        public IEnumerator RelayTeamsRateAndLeave()
        {
            ushort port = LabPort.At(0);
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            using var ann = Join("Ann", port, out _);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "Ann registered");
            var bob = Join("Bob", port, out _);
            try
            {
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "Bob registered");
                yield return NetHandshakeTests.Until(() => ann.Session.ModeId == "lobby" && bob.Session.ModeId == "lobby", 10, "both in the yard");
                var host = srv.Session.Chat;
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Bob joined"), 10, "Ann sees Bob join");
                Assert.Contains("Ann joined", Texts(host), "the host (a player too) sees joins");

                // All: cleaned, the server's name for the sender
                ann.Session.Chat.Send("hi \u0001  there");
                yield return NetHandshakeTests.Until(() => Texts(bob.Session.Chat).Contains("Ann: hi there"), 10, "Bob gets Ann's line");
                Assert.Contains("Ann: hi there", Texts(host));
                // the sender's own copy can arrive after Bob's: wait for it
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Ann: hi there"), 10, "the sender sees their own line from the server");
                Assert.AreEqual(ChatNet.All, bob.Session.Chat.Log.Last().Kind);

                // Team without a team match is All
                bob.Session.Chat.Send("no teams here", team: true);
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Bob: no teams here"), 10, "a team line with no teams goes to all");

                // Team: host + Ann red, Bob blue
                int a = ann.Net.MyId, b = bob.Net.MyId;
                srv.Session.Mode!.Teams[1] = 0;
                srv.Session.Mode.Teams[a] = 0;
                srv.Session.Mode.Teams[b] = 1;
                int bobHad = bob.Session.Chat.Log.Count;
                srv.Session.Chat.Send("ann go left", team: true);   // (the host types)
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Any(t => t.EndsWith("ann go left")), 10, "Ann gets the team line");
                Assert.AreEqual(ChatNet.Team, ann.Session.Chat.Log.Last().Kind);
                Assert.AreEqual(Core.Modes.TeamRules.TeamColors[0], ann.Session.Chat.Log.Last().Color, "the team's colour");
                ann.Session.Chat.Send("ping");
                yield return NetHandshakeTests.Until(() => Texts(bob.Session.Chat).Contains("Ann: ping"), 10, "a later All line");
                Assert.IsFalse(Texts(bob.Session.Chat).Any(t => t.EndsWith("ann go left")), "Bob never saw the other team's line");
                srv.Session.Mode.Teams.Clear();

                // the rate limit: 5 in 4 s, then "Slow down" to the sender only
                double now = 1000.0;
                host.Clock = () => now;
                for (int i = 0; i < ChatNet.RateN + 1; i++)
                    bob.Session.Chat.Send("spam " + i);
                yield return NetHandshakeTests.Until(() => Texts(bob.Session.Chat).Contains("Slow down: too many messages."), 10, "Bob is told to slow down");
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Bob: spam 4"), 10, "five got through");
                Assert.IsFalse(Texts(ann.Session.Chat).Contains("Bob: spam 5"), "the sixth didn't");
                Assert.IsFalse(Texts(ann.Session.Chat).Contains("Slow down: too many messages."), "only the sender is told");
                now += ChatNet.RateT;
                bob.Session.Chat.Send("calm now");
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Bob: calm now"), 10, "after RATE_T Bob may talk again");

                // leave
                bob.Dispose();
                bob = null!;
                yield return NetHandshakeTests.Until(() => Texts(ann.Session.Chat).Contains("Bob left"), 10, "Ann sees Bob leave");
            }
            finally
            {
                bob?.Dispose();
            }
        }
    }
}
