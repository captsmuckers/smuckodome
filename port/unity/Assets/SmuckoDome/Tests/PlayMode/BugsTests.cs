using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Bugs;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Bugs;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// scripts/bugs.gd + bug_report.gd + bug_log.gd in Unity: the categories and the server's checks (BugRules), a
    /// client's report written as one JSON line in the server's own folder (a temp folder here) and its own copy kept,
    /// the refusals coming back, UNSTUCK on the host and from a client (the auto report, the cooldown, the note
    /// offer), forwarding to a room manager on loopback (and writing it locally when none answers), the report window,
    /// and the default unstuck points (mode.gd / round_mode.gd: 8 spawn points from your place in the list).
    /// Nothing here talks to anything but 127.0.0.1.
    /// </summary>
    public class BugsTests
    {
        string _tmp = "";
        Func<string, string>? _was;

        [SetUp]
        public void Temp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "sd_bugs_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            _was = BugsNet.RootFactory;
            BugsNet.RootFactory = name => Path.Combine(_tmp, name);
            UserSettings.UseMemory();
        }

        [TearDown]
        public void Back()
        {
            BugsNet.RootFactory = _was!;
            try { Directory.Delete(_tmp, true); } catch (IOException) { }
        }

        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["zed"] = "Zed Game", ["alpha"] = "ALPHA BOUT", ["mid"] = "Mid" };

        [Test]
        public void RulesAsBugsGd()
        {
            Assert.AreEqual("Peg Drop", BugRules.Pretty("PegDrop"));
            Assert.AreEqual("Hi Lo", BugRules.Pretty("HiLo"));
            Assert.AreEqual("Bar", BugRules.Pretty("Bar"));
            Assert.AreEqual("ABCDef", BugRules.Pretty("ABCDef"), "no space after a capital (bugs.gd: after a lower-case one only)");
            var c = BugRules.Categories(Names);
            Assert.AreEqual("The yard", c[0]);
            Assert.AreEqual("Casino (general)", c[1]);
            Assert.AreEqual("Casino: Bar", c[2]);
            Assert.Contains("Casino: Peg Drop", c);
            int g = c.IndexOf("Game: Alpha Bout");
            Assert.Greater(g, 0, "an all-caps name is capitalized");
            Assert.AreEqual("Game: Mid", c[g + 1], "sorted by name");
            Assert.AreEqual("Game: Zed Game", c[g + 2]);
            Assert.AreEqual("Controls / Camera", c[g + 3], "then the fixed rest (without the first two)");
            Assert.AreEqual("Other", c[c.Count - 1]);
            Assert.AreEqual("Other", BugRules.GameLabel("nope", Names));
            Assert.IsTrue(BugRules.ValidCategory(BugRules.AutoCat, Names));
            Assert.IsTrue(BugRules.ValidCategory("Lobby", Names), "old clients");
            Assert.IsFalse(BugRules.ValidCategory("Game: Nope", Names));
            // clean_text: controls and bidi out, newlines / tabs kept, edges stripped, capped
            Assert.AreEqual("a\nb\tc", BugRules.CleanText("  a\nb\tc\u0001‮ ​ ", 100));
            Assert.AreEqual("abc", BugRules.CleanText("abcdef", 3));
            Assert.AreEqual("😀b", BugRules.CleanText("😀bc", 2), "code points, not UTF-16 units");
            // clean_value: 3 levels deep, 40 per level, strings 400, NaN -> 0
            var deep = new GdDict<string, object?> { ["a"] = new GdDict<string, object?> { ["b"] = new GdDict<string, object?> { ["c"] = new GdDict<string, object?> { ["d"] = 1L } } } };
            var cl = (GdDict<string, object?>)BugRules.CleanValue(deep, 0)!;
            Assert.IsNull(((GdDict<string, object?>)((GdDict<string, object?>)cl["a"]!)["b"]!)["c"], "a 4th level is dropped");
            var many = new List<object?>(Enumerable.Range(0, 60).Select(i => (object?)(long)i));
            Assert.AreEqual(40, ((List<object?>)BugRules.CleanValue(many, 0)!).Count);
            Assert.AreEqual(400, ((string)BugRules.CleanValue(new string('x', 900), 0)!).Length);
            Assert.AreEqual(0.0, BugRules.CleanValue(double.NaN, 0));
            // to_line: under 32000 bytes, the logs halved first, then the client part trimmed
            var log = new List<object?>(Enumerable.Range(0, 200).Select(i => (object?)new string('L', 390)));
            var rep = new GdDict<string, object?> { ["category"] = "Other", ["server_log"] = log,
                ["client"] = new GdDict<string, object?> { ["where"] = "The yard", ["log"] = new List<object?>(log), ["junk"] = new string('j', 30000) } };
            string line = BugRules.ToLine(rep);
            Assert.LessOrEqual(Encoding.UTF8.GetByteCount(line), BugRules.MaxLineBytes);
            var back = (GdDict<string, object?>)GdJson.Parse(line)!;
            Assert.AreEqual(true, ((GdDict<string, object?>)back["client"]!)["trimmed"], "too big even halved: the client part trimmed");
            Assert.AreEqual("The yard", ((GdDict<string, object?>)back["client"]!)["where"]);
            var small = new GdDict<string, object?> { ["server_log"] = new List<object?>(log.Take(40)) };
            Assert.AreEqual(40, ((List<object?>)((GdDict<string, object?>)GdJson.Parse(BugRules.ToLine(small))!)["server_log"]!).Count, "small enough: untouched");
            // the server's checks, in order
            Assert.AreEqual("unknown", BugRules.Check(false, true, 10, "Other", true, null, 0).Why);
            Assert.AreEqual("malformed", BugRules.Check(true, false, 10, "Other", true, null, 0).Why);
            Assert.AreEqual("too_big", BugRules.Check(true, true, 30000, "Other", true, null, 0).Why);
            Assert.AreEqual("bad_category", BugRules.Check(true, true, 10, BugRules.AutoCat, true, null, 0).Why, "nobody files the auto category");
            Assert.AreEqual("bad_category", BugRules.Check(true, true, 10, "x", false, null, 0).Why);
            Assert.AreEqual(("rate", "One report every 30 s, please (13 s to go)."), BugRules.Check(true, true, 10, "Other", true, 17.2, 0));
            Assert.AreEqual("", BugRules.Check(true, true, 10, "Other", true, 30.0, 0).Why, "30 s later is fine");
            Assert.AreEqual("too_many", BugRules.Check(true, true, 10, "Other", true, null, 30).Why);
            Assert.AreEqual("", BugRules.Check(true, true, 10, "Other", true, null, 29).Why);
            Assert.AreEqual("You don't have a body right now.", BugRules.UnstuckRefusal(false, null, false, () => ""));
            Assert.AreEqual("Unstuck is cooling down: 15 s.", BugRules.UnstuckRefusal(true, 5.5, false, () => ""));
            Assert.AreEqual("The game is over: you'll be back in the yard in a moment.", BugRules.UnstuckRefusal(true, 20.0, true, () => ""));
            Assert.AreEqual("You're on a ball", BugRules.UnstuckRefusal(true, null, false, () => "You're on a ball"));
        }

        static List<GdDict<string, object?>> Lines(string path) =>
            File.Exists(path) ? File.ReadAllLines(path).Where(l => l.Trim() != "").Select(l => (GdDict<string, object?>)GdJson.Parse(l)!).ToList() : new List<GdDict<string, object?>>();

        [UnityTest]
        public IEnumerator ReportsAndUnstuckOverTheNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var node = SmuckoDome.Net.NetNode.Client("cl_Bug", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Buggy" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            int pid = cl.Net.MyId;
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "lobby", 10, "the client is in the yard");
            var sb = srv.Session.Bugs;
            var cb = cl.Session.Bugs;
            StringAssert.StartsWith(_tmp, sb.FilePath, "the server writes in its own folder");
            var answers = new List<(bool, long, string)>();
            cb.ReportResult += (ok, n, msg) => answers.Add((ok, n, msg));
            var toasts = new List<(string, bool)>();
            cb.Toast = (t, note) => toasts.Add((t, note));
            // a report
            var ctx = cb.ClientContext();
            Assert.AreEqual("The yard", ctx["where"]);
            cb.SendReport("Controls / Camera", "The camera spins\nwhen I jump", ctx);
            yield return NetHandshakeTests.Until(() => answers.Count == 1, 10, "the server answers");
            Assert.AreEqual((true, 1L, ""), answers[0]);
            Assert.AreEqual(("Thanks! Report #1 sent.", false), toasts[0]);
            var rows = Lines(sb.FilePath);
            Assert.AreEqual(1, rows.Count, "one JSON line");
            Assert.AreEqual("Buggy", rows[0]["player"]);
            Assert.AreEqual("manual", rows[0]["kind"]);
            Assert.AreEqual("Controls / Camera", rows[0]["category"]);
            Assert.AreEqual("The camera spins\nwhen I jump", rows[0]["details"]);
            Assert.AreEqual("host", rows[0]["room"]);
            Assert.AreEqual(1L, rows[0]["n"]);
            Assert.AreEqual("lobby", ((GdDict<string, object?>)rows[0]["server"]!)["mode"]);
            Assert.AreEqual("The yard", ((GdDict<string, object?>)rows[0]["client"]!)["where"]);
            Assert.AreEqual(1, Lines(cb.MyPath).Count, "the client keeps its own copy");
            // refused: too soon
            cb.SendReport("Other", "again", ctx);
            yield return NetHandshakeTests.Until(() => answers.Count == 2, 10, "the refusal");
            Assert.IsFalse(answers[1].Item1);
            StringAssert.StartsWith("One report every 30 s, please", answers[1].Item3);
            Assert.AreEqual(1, Lines(sb.FilePath).Count, "nothing written");
            Assert.AreEqual(1, sb.Rejected["rate"]);
            // refused: no such category (a fresh clock: past the gap)
            double shift = 0;
            sb.Clock = () => 1000 + shift;
            cb.SendReport("Game: Nope", "x", ctx);
            yield return NetHandshakeTests.Until(() => answers.Count == 3, 10, "the category refusal");
            Assert.AreEqual((false, 0L, "Pick a category for the report."), answers[2]);
            // UNSTUCK on the host (pid 1)
            yield return NetHandshakeTests.Until(() => srv.Session.PlayersByPeer.ContainsKey(1) && srv.Session.PlayersByPeer.ContainsKey(pid), 10, "bodies in the yard");
            var me = srv.Session.PlayersByPeer[1];
            me.Knocked = 3.0;
            var hostToasts = new List<(string, bool)>();
            sb.Toast = (t, note) => hostToasts.Add((t, note));
            Assert.AreEqual("", sb.DoUnstuck(1, sb.ClientContext()));
            Assert.AreEqual(0.0, me.Knocked, "free_player: awake");
            rows = Lines(sb.FilePath);
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("auto", rows[1]["kind"]);
            Assert.AreEqual(BugRules.AutoCat, rows[1]["category"]);
            Assert.AreEqual("The yard", rows[1]["where"]);
            Assert.AreEqual("lobby", ((GdDict<string, object?>)rows[1]["unstuck"]!)["mode"]);
            Assert.AreEqual(("Unstuck! Report #2 was sent. Add a note?", true), hostToasts[0], "the note offer");
            Assert.AreEqual(2L, sb.PendingFollowUp()["n"]);
            Assert.AreEqual("Unstuck is cooling down: 20 s.", sb.DoUnstuck(1, null), "20 s apart");
            shift = 61;
            Assert.AreEqual(0, sb.PendingFollowUp().Count, "the note offer lasts a minute");
            // UNSTUCK from the client
            var got = new List<GdDict<string, object?>>();
            cb.UnstuckResult += got.Add;
            cb.RequestUnstuck();
            yield return NetHandshakeTests.Until(() => got.Count == 1, 10, "the client's unstuck answer");
            Assert.AreEqual(true, got[0]["ok"]);
            Assert.AreEqual(3L, got[0]["n"]);
            Assert.AreEqual(3L, cb.PendingFollowUp()["n"], "the client can add a note");
            Assert.AreEqual("The yard", cb.PendingFollowUp()["cat"]);
            // the note on it
            shift = 200;
            cb.SendReport("The yard", "I was inside the fence", cb.ClientContext(), 3);
            yield return NetHandshakeTests.Until(() => answers.Count == 4, 10, "the note");
            Assert.IsTrue(answers[3].Item1);
            rows = Lines(sb.FilePath);
            Assert.AreEqual("note", rows[3]["kind"]);
            Assert.AreEqual(3L, rows[3]["re"]);
            Assert.AreEqual(0, cb.FollowUp.Count, "sent: no more offer");
        }

        [UnityTest]
        public IEnumerator ForwardsToTheManager()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var b = srv.Session.Bugs;
            double now = 0;
            b.Clock = () => now;
            using var mgr = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            b.ForwardPort = ((IPEndPoint)mgr.Client.LocalEndPoint).Port;
            b.ServerPort = 7811;
            var answers = new List<(bool, long, string)>();
            b.ReportResult += (ok, n, msg) => answers.Add((ok, n, msg));
            b.SendReport("Other", "forward me", new GdDict<string, object?>());
            var from = new IPEndPoint(IPAddress.Any, 0);
            float t0 = Time.realtimeSinceStartup;
            while (mgr.Available == 0 && Time.realtimeSinceStartup - t0 < 5)
                yield return null;
            var pkt = (GdDict<string, object?>)GdJson.Parse(Encoding.UTF8.GetString(mgr.Receive(ref from)))!;
            Assert.AreEqual("bug", pkt["op"]);
            Assert.AreEqual(7811L, pkt["port"]);
            Assert.AreEqual("forward me", ((GdDict<string, object?>)GdJson.Parse((string)pkt["line"]!)!)["details"]);
            Assert.AreEqual(IPAddress.Loopback, from.Address, "loopback only");
            var ok = Encoding.UTF8.GetBytes(GdJson.Stringify(new GdDict<string, object?> { ["op"] = "bug_ok", ["tag"] = pkt["tag"], ["n"] = 77L }));
            mgr.Send(ok, ok.Length, from);
            t0 = Time.realtimeSinceStartup;
            while (answers.Count == 0 && Time.realtimeSinceStartup - t0 < 5)
            {
                b.Tick();
                yield return null;
            }
            Assert.AreEqual((true, 77L, ""), answers[0], "the manager's number");
            Assert.AreEqual(1, b.Forwarded);
            Assert.IsFalse(File.Exists(b.FilePath), "the manager wrote it");
            // no answer in 4 s: written here
            now = 100;
            b.SendReport("Other", "nobody home", new GdDict<string, object?>());
            b.Tick();
            Assert.AreEqual(1, answers.Count);
            now = 104.5;
            b.Tick();
            Assert.AreEqual(2, answers.Count);
            Assert.AreEqual((true, 1L, ""), answers[1], "kept locally");
            Assert.AreEqual("nobody home", Lines(b.FilePath)[0]["details"]);
        }

        [Test]
        public void ReportWindow()
        {
            var w = new BugReportWindow();
            var sent = new List<(string, string, long)>();
            w.Send = (c, t, ctx, re) => sent.Add((c, t, re));
            int closed = 0;
            w.Closed = () => closed++;
            var cats = BugRules.Categories(Names);
            var ctx = new GdDict<string, object?> { ["where"] = "Casino: Bar", ["log"] = new List<object?> { "a line" } };
            w.Open(cats, ctx, new GdDict<string, object?>());
            Assert.IsTrue(w.IsOpen);
            Assert.AreEqual("REPORT A BUG", w.Root.Q<Label>("title").text);
            Assert.AreEqual("Where I am: Casino: Bar", w.Items[0].Label, "preselected: where you are");
            Assert.AreEqual("Casino: Bar", w.Category);
            Assert.AreEqual(cats.Count + 1, w.Items.Count);
            StringAssert.Contains("Last log lines:\na line", BugReportWindow.InfoText(ctx));
            StringAssert.DoesNotContain("\"log\"", BugReportWindow.InfoText(ctx), "the log goes under, not in the JSON");
            Assert.IsFalse(w.InfoShown);
            Click(w.Root.Q<Button>("info"));
            Assert.IsTrue(w.InfoShown, "the attached info opens");
            Click(w.Root.Q<Button>("category"));
            Assert.IsTrue(w.ListOpen);
            Click(w.Root.Q<Button>("cat_5"));
            Assert.IsFalse(w.ListOpen);
            Assert.AreEqual(w.Items[5].Cat, w.Category);
            Click(w.Root.Q<Button>("send"));
            Assert.AreEqual("Tell us what happened first (a sentence is plenty).", w.Status);
            Assert.AreEqual(0, sent.Count);
            w.Text = new string('y', 2500);
            Assert.AreEqual(2000, w.Text.Length, "2000 characters at most");
            Assert.AreEqual("2000 / 2000", w.Root.Q<Label>("count").text);
            w.Text = "It broke";
            Click(w.Root.Q<Button>("send"));
            Click(w.Root.Q<Button>("send"));
            Assert.AreEqual(1, sent.Count, "once");
            Assert.AreEqual((w.Items[5].Cat, "It broke", 0L), sent[0]);
            Assert.AreEqual("Sending...", w.Status);
            w.OnResult(false, 0, "One report every 30 s, please (3 s to go).", 10);
            Assert.AreEqual("One report every 30 s, please (3 s to go).", w.Status);
            Click(w.Root.Q<Button>("send"));
            Assert.AreEqual(2, sent.Count, "a refusal lets you send again");
            w.OnResult(true, 4, "", 20);
            Assert.AreEqual("Thanks! Report #4 sent.", w.Status);
            w.Tick(21.0);
            Assert.IsTrue(w.IsOpen);
            w.Tick(21.5);
            Assert.IsFalse(w.IsOpen, "closes 1.4 s after the thanks");
            Assert.AreEqual(1, closed);
            // the note after an unstuck
            var follow = new GdDict<string, object?> { ["n"] = 5L, ["cat"] = "The yard", ["ctx"] = new GdDict<string, object?> { ["where"] = "The yard" } };
            w.Open(cats, ctx, follow);
            Assert.AreEqual("ADD A NOTE TO REPORT #5", w.Root.Q<Label>("title").text);
            Assert.AreEqual("Where I am: The yard", w.Items[0].Label);
            Assert.AreEqual("No thanks", w.Root.Q<Button>("cancel").text);
            Assert.AreEqual("Send note", w.Root.Q<Button>("send").text);
            Click(w.Root.Q<Button>("send"));
            Assert.IsFalse(w.IsOpen, "an empty note just closes");
            w.Open(cats, ctx, follow);
            w.Text = "Stuck in the hedge";
            Click(w.Root.Q<Button>("send"));
            Assert.AreEqual(("The yard", "Stuck in the hedge", 5L), sent[2], "a note on report 5");
        }

        static void Click(Button b) =>
            typeof(Clickable).GetMethod("Invoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(EventBase) }, null)!
                .Invoke(b.clickable, new object?[] { null });

        [UnityTest]
        public IEnumerator DefaultUnstuckPoints()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("bucket_brigade");
            yield return NetHandshakeTests.Until(() => srv.Session.PlayersByPeer.ContainsKey(1), 10, "a body");
            var m = (SmuckoDome.Game.Modes.RoundModeBase)srv.Session.Mode!;
            var p = srv.Session.PlayersByPeer[1];
            var at = m.UnstuckPoint(p);
            var sp = m.RoundSpawn(1, 0);
            Assert.AreEqual(sp.X, at.X, 0.01f, "round_mode.gd: the round spawns, mine first");
            Assert.AreEqual(sp.Z, at.Z, 0.01f);
            Assert.Less(Math.Abs(at.Y - sp.Y), 3f, "stood on the floor there");
            Assert.AreEqual("", srv.Session.Bugs.DoUnstuck(1, null));
            Assert.Less(System.Numerics.Vector3.Distance(p.Position, at), 1.0f, "put there");
        }
    }
}
