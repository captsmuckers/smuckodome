using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// S-UI-00..15 (theme.gd, hud.gd, prematch_hud.gd) as data + UI Toolkit views, and game.gd's end-match vote. The
    /// models come from a real session's messages; the views are built without a panel and read back through their
    /// named labels.
    /// </summary>
    public class UiScreenTests
    {
        static string Txt(VisualElement root, string name) => root.Q<Label>(name)?.text ?? "<none>";

        /// <summary>The pre-match screen on the host: title, tags, the settings rows with their values (a step changes
        /// one through the same ask a click sends), the ready bar (n / N ready, READY / START), MATCH IN once everyone
        /// is ready; then PRACTICE: PRACTICE IN, and the practice badge while it runs.</summary>
        /// <summary>Section 7 item #18: the pre-match screen on a real 1280 x 720 panel. The CONTROLS / SETTINGS / TEAMS tabs
        /// are one line each (SETTINGS used to wrap to "SETTING / S") and all three fit in the right card; the backdrop is
        /// opaque (a world sign read through the title bar).</summary>
        [UnityTest]
        public IEnumerator PrematchTabsAndBackdrop()
        {
            // (a panel set up as UiRoot.Create / OnEnable: scale with screen at 1280 x 720, the theme sheet, the runtime font;
            // UiRoot itself builds its screens in field initialisers, which the editor refuses on AddComponent in a test)
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1280, 720);
            ps.match = 0.5f;
            var holder = new GameObject("ui_holder");
            try
            {
                var doc = holder.AddComponent<UIDocument>();
                doc.panelSettings = ps;
                yield return null;
                var root = doc.rootVisualElement;
                if (UiStyle.Sheet != null)
                    root.styleSheets.Add(UiStyle.Sheet);
                root.style.position = Position.Absolute;
                root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
                var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (f != null)
                    root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
                var v = new PrematchScreen();
                root.Add(v.Root);
                // a long HOW IT PLAYS, as the kart cup's (it used to grow the left card and squeeze the right one)
                v.Root.Q<Label>("how").text = string.Concat(System.Linq.Enumerable.Repeat("Hop into a turn with Shift or Space and hold it to DRIFT: blue, orange, purple sparks. ", 8));
                v.Root.Q<Label>("goal").text = "Race round the neighbourhood in a go-kart: the best-placed human across the line wins (alone with the CPU neighbours, only 1st place counts).";
                for (int i = 0; i < 6; i++)
                    yield return null;
                var c = v.Root.Q<Button>("tab_controls");
                var st = v.Root.Q<Button>("tab_settings");
                var te = v.Root.Q<Button>("tab_teams");
                var right = v.Root.Q("right");
                Debug.Log(GdFormat.F("PCLAB prematch_tabs screen %dx%d controls %s settings %s teams %s right %s", (long)Screen.width, (long)Screen.height,
                    c.worldBound.ToString(), st.worldBound.ToString(), te.worldBound.ToString(), right.worldBound.ToString()));
                Assert.Greater(st.worldBound.height, 0f, "laid out");
                if (st.worldBound.width > 40f)   // (text is measured only when the editor has graphics: -nographics gives 0-wide text)
                {
                    Assert.AreEqual(c.worldBound.height, st.worldBound.height, 0.5f, "SETTINGS one line, as tall as CONTROLS");
                    Assert.LessOrEqual(te.worldBound.xMax, right.worldBound.xMax + 0.5f, "TEAMS inside the card");
                    Assert.AreEqual(st.worldBound.y, te.worldBound.y, 0.5f, "one row");
                }
                var left = v.Root.Q("left");
                if (left.worldBound.width > 0f)
                    Assert.AreEqual(1.25f, (left.worldBound.width + 14f) / (right.worldBound.width), 0.08f, "left : right = 1.25 : 1 whatever the text");
                Assert.AreEqual(0f, st.resolvedStyle.flexShrink, "the tabs never shrink (so never wrap)");
                Assert.AreEqual(WhiteSpace.NoWrap, st.resolvedStyle.whiteSpace);
                Assert.AreEqual(1f, v.Root.resolvedStyle.backgroundColor.a, "an opaque backdrop");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(ps);
            }
        }

        /// <summary>Kart's pre-match screen has the steering help under the controls: mine alone, on and off, the same as in Settings. No other mode does.</summary>
        [Test]
        public void KartsSteeringHelpBeforeARace()
        {
            UserSettings.UseMemory();
            try
            {
                var v = new PrematchScreen();
                v.Set(new PrematchModel { Open = true, SteerHelp = true });
                Button B() => v.Root.Q("mine").Q("chk_steer_help").Q<Button>("toggle");
                Assert.AreEqual("ON", B().text, "a new player has it");
                UserSettings.SteerHelp = false;
                v.Set(new PrematchModel { Open = true, SteerHelp = true });
                Assert.AreEqual("OFF", B().text);
                Assert.AreEqual(DisplayStyle.Flex, v.Root.Q("mine").style.display.value);
                typeof(Clickable).GetMethod("Invoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(EventBase) }, null)!
                    .Invoke(B().clickable, new object?[] { null });
                Assert.IsTrue(UserSettings.SteerHelp);
                v.Set(new PrematchModel { Open = true, SteerHelp = true });
                Assert.AreEqual("ON", B().text);
                UserSettings.SteerHelp = false;   // (in Settings)
                v.Set(new PrematchModel { Open = true, SteerHelp = true });
                Assert.AreEqual("OFF", B().text);
                v.SetTab("settings");
                Assert.AreEqual(DisplayStyle.None, v.Root.Q("mine").style.display.value);
                v.SetTab("controls");
                v.Set(new PrematchModel { Open = true });
                Assert.AreEqual(DisplayStyle.None, v.Root.Q("mine").style.display.value, "another mode");
            }
            finally
            {
                UserSettings.UseMemory();
            }
        }

        [UnityTest]
        public IEnumerator PrematchScreenHost()
        {
            using var srv = SessionPeer.Server(LabPort.At(14), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.PrematchOn = true;
            gs.ServerLoadMode("siege");
            for (int i = 0; i < 30; i++) gs.Tick();
            yield return null;
            Assert.AreEqual("intro", gs.State);
            PrematchModel M() => PrematchModel.From(gs.PrematchView!.H, gs.PrematchView.Open, gs.ModeId, gs.Modes, gs.Mode, 1, true, false, pid => "Host");
            var m = M();
            var v = new PrematchScreen();
            var asks = new List<string>();
            v.Ask = a => { asks.Add(a); gs.AskPrematch(a); };
            v.Set(m);
            var rows = new List<string>();
            foreach (var r in m.Settings) rows.Add(r.Id + "=" + r.Value);
            Debug.Log(GdFormat.F("PCLAB ui_prematch title '%s' tags '%s' clock %s count '%s' rows [%s] controls %d ready '%s' start %s practice %s",
                m.Title, m.Tags, m.Clock, m.Count, string.Join(", ", rows), (long)m.Controls.Count, m.ReadyButton, m.StartButton ? "y" : "n", m.PracticeButton ? "y" : "n"));
            Assert.AreEqual("NEIGHBOR SIEGE", Txt(v.Root, "title"));
            Assert.AreEqual("0 / 1 ready", Txt(v.Root, "count"));
            Assert.IsTrue(m.StartButton && m.PracticeButton);
            var rt = m.Settings.Find(r => r.Id == "round_time");
            Assert.IsNotNull(rt, "the ROUND TIME row");
            Assert.AreEqual("3:00", rt!.Value);
            Assert.AreEqual("3:00", v.Root.Q("row_round_time").Q<Label>("value").text);
            Assert.AreEqual("{move}", m.Controls[0].Key);
            // a step: the host sets the next value
            gs.AskPrematch(m.StepAsk(rt, +1));
            for (int i = 0; i < 20; i++) gs.Tick();
            m = M();
            v.Set(m);
            Assert.AreEqual("5:00", m.Settings.Find(r => r.Id == "round_time")!.Value);
            Assert.AreEqual("5:00", v.Root.Q("row_round_time").Q<Label>("value").text);
            // PRACTICE: PRACTICE IN, then the badge
            gs.AskPrematch("practice");
            for (int i = 0; i < 20; i++) gs.Tick();
            m = M();
            v.Set(m);
            Debug.Log("PCLAB ui_practice_in " + m.BigLabel + " " + m.BigNumber);
            Assert.AreEqual("PRACTICE IN", Txt(v.Root, "big_label"));
            for (int i = 0; i < 60 * 5 && gs.State != "play"; i++) gs.Tick();
            for (int i = 0; i < 30; i++) gs.Tick();
            yield return null;
            var pm = PracticeModel.From(gs.PrematchView!.H, 1);
            var pb = new PracticeBar();
            pb.Set(pm);
            Debug.Log("PCLAB ui_practice chips " + string.Join(" | ", pm.Chips) + " keys " + string.Join(" | ", pm.Keys));
            Assert.IsTrue(pm.Shown, "the practice badge");
            StringAssert.StartsWith("PRACTICE  ", pm.Chips[0].Text);
            Assert.AreEqual(pm.Chips[0].Text, pb.Root.Q("chips").Q<Label>().text);
        }

        /// <summary>The same screen on a real client: the pre-match message carries the dictionary, the client's model
        /// matches the host's (rows, count); READY from the client shows on both.</summary>
        [UnityTest]
        public IEnumerator PrematchScreenClient()
        {
            var kids = new List<SessionPeer>();
            try
            {
                var srv = SessionPeer.Server(LabPort.At(15), dedicated: false, modes: new ModeRegistry());
                kids.Add(srv);
                srv.Session.PrematchOn = true;
                var cl = DeadlineLabTests.Join(LabPort.At(15), "Ann", kids);
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
                srv.Session.RequestMode("tug");
                yield return NetHandshakeTests.Until(() => cl.Session.State == "intro" && cl.Session.PrematchView != null && cl.Session.PrematchView.H.Count > 0, 20, "the screen on the client");
                int me = cl.Net.MyId;
                PrematchModel Cm() => PrematchModel.From(cl.Session.PrematchView!.H, true, cl.Session.ModeId, cl.Session.Modes, cl.Session.Mode, me, false, false, pid => "?");
                PrematchModel Hm() => PrematchModel.From(srv.Session.PrematchView!.H, true, srv.Session.ModeId, srv.Session.Modes, srv.Session.Mode, 1, true, false, pid => "?");
                var c = Cm();
                var h = Hm();
                Debug.Log(GdFormat.F("PCLAB ui_prematch_client title '%s' count '%s' rows %d (host %d) start %s practice '%s'", c.Title, c.Count, (long)c.Settings.Count, (long)h.Settings.Count, c.StartButton ? "y" : "n", c.PracticeLabel));
                Assert.AreEqual(h.Title, c.Title);
                Assert.AreEqual(h.Settings.Count, c.Settings.Count);
                Assert.IsFalse(c.StartButton, "START is the host's");
                Assert.AreEqual("VOTE PRACTICE", c.PracticeLabel);
                Assert.AreEqual("0 / 2 ready", c.Count);
                cl.Session.AskPrematch("ready");
                yield return NetHandshakeTests.Until(() => Cm().Count == "1 / 2 ready" && Hm().Count == "1 / 2 ready", 5, "READY on both");
                Assert.AreEqual("UNREADY  [{vote}]", Cm().ReadyButton);
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>game.gd:440-528 the end-match vote: a non-host asks, the HUD line shows it (n/N agree, need), a
        /// second agrees: more than half, back to the yard (the early results card).</summary>
        [UnityTest]
        public IEnumerator EndVote()
        {
            var kids = new List<SessionPeer>();
            try
            {
                var srv = SessionPeer.Server(LabPort.At(16), dedicated: false, modes: new ModeRegistry());
                kids.Add(srv);
                var a = DeadlineLabTests.Join(LabPort.At(16), "Ann", kids);
                var b = DeadlineLabTests.Join(LabPort.At(16), "Bea", kids);
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "two clients registered");
                srv.Session.RequestMode("tug");
                yield return NetHandshakeTests.Until(() => a.Session.ModeId == "tug" && b.Session.ModeId == "tug" && srv.Session.State == "play", 15, "the match");
                a.Session.AskEndMatch();
                yield return NetHandshakeTests.Until(() => EndVoteModel.From(b.Session.LastHud).On, 5, "the vote on the HUD");
                var ev = EndVoteModel.From(b.Session.LastHud);
                Debug.Log("PCLAB endvote " + ev.Line);
                StringAssert.StartsWith("BACK TO THE YARD?  1/3 agree (need 2)", ev.Line);
                Assert.AreNotEqual("results", srv.Session.State);
                b.Session.AskEndMatch();
                yield return NetHandshakeTests.Until(() => srv.Session.State == "results", 5, "the vote passed");
                Debug.Log("PCLAB endvote_passed " + srv.Session.LastCard?.Head);
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>The yard's VOTE board: a tile per game (the META names) and RANDOM, my vote marked, START NOW for the host.</summary>
        /// <summary>hud.gd: the HUD view shows HudData (title, clock, lines, center, chips, bars) and announcements.</summary>
        [Test]
        public void HudScreenShows()
        {
            var h = new Core.Modes.HudData { Title = "TUG OF WAR", Timer = 65, Center = "2", Lines = new List<string> { "a", "b" } };
            h.Extra["chips"] = "RED 0 - 0 BLUE";
            h.Extra["bars"] = new List<object?> { new GdDict<string, object?> { ["text"] = "RED", ["v"] = 0.5, ["c"] = new List<object?> { 1.0, 0.0, 0.0, 1.0 } } };
            var v = new HudScreen();
            v.Set(ModeHudView.Describe(h), false);
            v.Announce("GO!", true);
            Assert.AreEqual("TUG OF WAR", Txt(v.Root, "title"));
            Assert.AreEqual("1:05", Txt(v.Root, "clock"));
            Assert.AreEqual("a\nb", Txt(v.Root, "lines"));
            Assert.AreEqual("2", Txt(v.Root, "center"));
            Assert.AreEqual("RED 0 - 0 BLUE", v.Root.Q("chip").Q<Label>().text);
            Assert.AreEqual("RED", v.Root.Q("bar0").Q<Label>("text").text);
            CollectionAssert.Contains(new List<string>(v.Said()), "GO!");
            v.Set(ModeHudView.Describe(h), true);
            Assert.AreEqual("", Txt(v.Root, "title"), "a mode with its own top bar");
        }

        /// <summary>One big text at a time: a round's heading isn't said twice, a new big one takes the old one's place, a small one waits.</summary>
        [Test]
        public void OneTextAtATime()
        {
            Assert.AreEqual("3", ModeHudView.Describe(new Core.Modes.HudData { Center = "ROUND 1  ·  3" }).Center, "the round is announced; here only the count");
            Assert.AreEqual("OVERTIME", ModeHudView.Describe(new Core.Modes.HudData { Center = "OVERTIME" }).Center);
            var v = new HudScreen();
            v.Announce("ROUND 1", true);
            v.Announce("GRANDMA: H", true);
            Assert.AreEqual(new[] { "GRANDMA: H" }, new List<string>(v.Said()).ToArray());
            v.Announce("FULL CREW!", false);
            v.Announce("FULL CREW!", false);
            Assert.AreEqual(new[] { "GRANDMA: H" }, new List<string>(v.Said()).ToArray(), "a small one doesn't push a big one away");
            var w = new HudScreen();
            w.Announce("FULL CREW!", false);
            w.Announce("FULL CREW!", false);
            Assert.AreEqual(new[] { "FULL CREW!" }, new List<string>(w.Said()).ToArray(), "never twice");
        }

        /// <summary>The cursor's camera stops at the field's edge, whoever's yard it starts from, with the mouse left at the window's edge for a minute.</summary>
        [Test]
        public void TheCursorsCameraStaysOnTheField()
        {
            var c = new SmuckoDome.Game.Camera.CursorRig { Field = (-42f, 42f, -18f, 19f) };
            foreach (float x in new[] { -31f, 0f, 31f })
            {
                c.Me = new System.Numerics.Vector3(x, 0f, 13f);
                foreach (var push in new[] { new System.Numerics.Vector3(70, 0, 0), new System.Numerics.Vector3(-70, 0, 0), new System.Numerics.Vector3(0, 0, 70), new System.Numerics.Vector3(0, 0, -70) })
                {
                    var at = c.Me + c.Keep(push);
                    Assert.That(at.X, Is.InRange(-42.001f, 42.001f));
                    Assert.That(at.Z, Is.InRange(-18.001f, 19.001f));
                }
                Assert.AreEqual(new System.Numerics.Vector3(3, 0, -6), c.Keep(new System.Numerics.Vector3(3, 0, -6)), "inside: as ever");
            }
            c.Field = null;
            Assert.AreEqual(new System.Numerics.Vector3(70, 0, 0), c.Keep(new System.Numerics.Vector3(70, 0, 0)));
        }

        /// <summary>prematch_hud.gd controls_rows: read from the card's lines ({token} + the words after it), Move first,
        /// at most 8, a card's own rows win.</summary>
        [Test]
        public void ControlsRowsFromCard()
        {
            var r = ControlsRows.For("Pull the rope.", new[] { "{grab} the rope and pull together.", "{jump} to dig in your heels.", "{vote} to vote." }, "");
            Debug.Log("PCLAB ui_controls " + string.Join(" | ", r));
            Assert.AreEqual(("{move}", "Move"), r[0]);
            Assert.AreEqual(("{grab}", "Grab"), r[1]);   // ("the ..." is not an action: the token's name; Godot printed the same)
            Assert.AreEqual(("{jump}", "Dig in your heels"), r[2]);
            Assert.AreEqual(3, r.Count, "{vote} is skipped");
            // Godot 4 on this PC: [{move} Move, {grab} Grab, {use} It on the hut, {slap} FIRES the catapult, {jump} Jump]
            var r2 = ControlsRows.For("Knock their TOWER down.", new[] { "{grab} a box and {use} it on the hut", "{slap} FIRES the catapult; {aim} slides the ring" }, "A {jump} over the fence sends you home.");
            Assert.AreEqual("({move}, Move)|({grab}, Grab)|({use}, It on the hut)|({slap}, FIRES the catapult)|({jump}, Jump)", string.Join("|", r2));
            var own = ControlsRows.For("", new string[0], "", new[] { ("{grab}", "Fire") });
            Assert.AreEqual(1, own.Count);
        }
    
        /// <summary>S-UI-03: controls.gd describe() of the default bindings, as Godot 4 printed them on this PC (action|kb|pad),
        /// and the token fill per device.</summary>
        [Test]
        public void PromptTextKeys()
        {
            var golden = new[]
            {
                "move_up|W / Up|L-stick up",
                "move_down|S / Down|L-stick down",
                "move_left|A / Left|L-stick left",
                "move_right|D / Right|L-stick right",
                "jump|Space|A",
                "grab|Left click|RT",
                "slap|Right click|RB",
                "use|E|X",
                "rotate|Q|LT",
                "sprint|Shift|LB",
                "reload|R|X",
                "crouch|C / Ctrl|B",
                "brake||LT",
                "vote|V|Y",
                "scores|Tab|Back",
                "zoom_in|Wheel up|D-pad up",
                "zoom_out|Wheel down|D-pad down",
                "look_left||R-stick left",
                "look_right||R-stick right",
                "look_up||R-stick up",
                "look_down||R-stick down",
                "menu|Escape|Start",
                "chat|Enter / Kp Enter|",
                "chat_team|Y|",
                "voice_ptt|T|D-pad left",
                "bug_report|F8|",
            };
            foreach (var g in golden)
            {
                var p = g.Split('|');
                Assert.AreEqual(p[1] == "" ? "-" : p[1], PromptText.TextFor(p[0], false), p[0] + " keyboard");
                Assert.AreEqual(p[2] == "" ? "-" : p[2], PromptText.TextFor(p[0], true), p[0] + " pad");
            }
            Assert.AreEqual("[LMB] fire    [E] use", PromptText.FillPrompt("{grab} fire    {use} use", false));
            Assert.AreEqual("[RT] fire    [X] use", PromptText.FillPrompt("{grab} fire    {use} use", true));
            Assert.AreEqual("Right click fires", PromptText.Fill("{slap|grab} fires", false));
            Assert.AreEqual("RT fires", PromptText.Fill("{slap|grab} fires", true));
            Assert.AreEqual("WASD to move", PromptText.Fill("{move} to move", false));
            var chips = PromptText.Chips("[E] build GRILL $45    [RMB] battery");
            Assert.AreEqual(2, chips.Count);
            Assert.AreEqual((true, "E"), chips[0][0]);
            Assert.AreEqual((false, "build GRILL $45"), chips[0][1]);
        }
    }
}