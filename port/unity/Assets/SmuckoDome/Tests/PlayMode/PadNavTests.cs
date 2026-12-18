using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// A controller in the UI Toolkit menus (Game/UI/PadNav): Godot's focus neighbour rule (the nearest control lying
    /// wholly past the focused one; no wrap), the candidates (shown, enabled, not FOCUS_NONE), A pressing the focused
    /// button through a real navigation submit, the ring over it, the D-pad / stick / A / B / LB / RB read from a pad,
    /// and each menu's start focus and LB / RB steps (pause Resume, Settings' tab and the rebound button, pre-match tabs,
    /// vote filters and my vote's tile, the mirror's lit item and tabs).
    /// </summary>
    public class PadNavTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        static Rect R(float x, float y, float w = 100, float h = 40) => new Rect(x, y, w, h);

        [Test]
        public void PickIsGodotsNeighbour()
        {
            //  [0] (0,0)      [2] (200,0)
            //  [1] (0,60)  [3] (120,60)
            var r = new List<Rect> { R(0, 0), R(0, 60), R(200, 0), R(120, 60) };
            Assert.AreEqual(1, PadNav.Pick(r, 0, new Vector2Int(0, 1)), "down: straight below (20 px) beats the diagonal");
            Assert.AreEqual(3, PadNav.Pick(r, 0, new Vector2Int(1, 0)), "right: the nearest wholly to the right (Godot's rect distance)");
            Assert.AreEqual(-1, PadNav.Pick(r, 0, new Vector2Int(0, -1)), "nothing above: no wrap");
            Assert.AreEqual(-1, PadNav.Pick(r, 0, new Vector2Int(-1, 0)));
            Assert.AreEqual(0, PadNav.Pick(r, 1, new Vector2Int(0, -1)), "back up");
            Assert.AreEqual(3, PadNav.Pick(r, 1, new Vector2Int(1, 0)));
            Assert.AreEqual(2, PadNav.Pick(r, 3, new Vector2Int(0, -1)), "up from the diagonal: the one above it (nearer than [0])");
            // the same gap across, one level and one lower: the level one is nearer (the distance is 2-D)
            var lv = new List<Rect> { R(0, 100), R(150, 200), R(150, 100) };
            Assert.AreEqual(2, PadNav.Pick(lv, 0, new Vector2Int(1, 0)), "level beats lower at the same gap");
            // a rect overlapping the focused one along the direction isn't "past" it
            var o = new List<Rect> { R(0, 0), R(50, 20), R(0, 300) };
            Assert.AreEqual(2, PadNav.Pick(o, 0, new Vector2Int(0, 1)), "the overlapping one is skipped");
            Assert.AreEqual(-1, PadNav.Pick(o, 0, Vector2Int.zero));
            Assert.AreEqual(-1, PadNav.Pick(o, 5, new Vector2Int(0, 1)));
        }

        [Test]
        public void CandidatesShowAndTakeFocus()
        {
            var scope = new VisualElement();
            var a = new Button { name = "a" };
            var hidden = new Button { name = "hidden" };
            hidden.style.display = DisplayStyle.None;
            var box = new VisualElement();
            box.style.display = DisplayStyle.None;
            var inHidden = new Button { name = "in_hidden" };
            box.Add(inHidden);
            var none = new Button { name = "none", focusable = false };
            var off = new Button { name = "off" };
            off.SetEnabled(false);
            var b = new Button { name = "b" };
            scope.Add(a); scope.Add(hidden); scope.Add(box); scope.Add(none); scope.Add(off); scope.Add(b);
            Assert.AreEqual(new[] { "a", "b" }, PadNav.Candidates(scope).Select(x => x.name).ToArray());
            var outside = new Button();
            Assert.IsFalse(PadNav.Shows(outside, scope), "not in the scope");
            var nav = new PadNav();
            nav.Use(scope);
            Assert.AreSame(a, nav.Focus, "no start given: the first");
            nav.Use(scope, hidden);
            Assert.AreSame(a, nav.Focus, "a start that doesn't show: keep the focus");
            nav.Set(b);
            Assert.AreSame(b, nav.Focus);
            nav.Set(none);
            Assert.AreSame(b, nav.Focus, "FOCUS_NONE never takes it");
            nav.Drop();
            Assert.IsNull(nav.Focus);
            Assert.IsFalse(nav.Submit());
        }

        static IEnumerator Doc(List<GameObject> keep, VisualElement e, VisualElement? ring = null)
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            var go = new GameObject("doc");
            keep.Add(go);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            yield return null;
            var root = doc.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            root.Add(e);
            if (ring != null)
                root.Add(ring);
            for (int i = 0; i < 4; i++)
                yield return null;
        }

        [UnityTest]
        public IEnumerator PauseMenuOnAPad()
        {
            var keep = new List<GameObject>();
            var m = new PauseMenu();
            var asked = new List<string>();
            m.Ask = asked.Add;
            m.Set(true, PauseModel.From(false, true, false, false, false));
            var nav = new PadNav();
            yield return Doc(keep, m.Root, nav.Ring);
            try
            {
                var resume = m.Root.Q<Button>("btn_resume");
                Assert.Greater(resume.worldBound.height, 10, "laid out");
                nav.Use(m.Root, resume);
                Assert.AreSame(resume, nav.Focus, "hud.gd:428 Start opens it on Resume");
                Assert.IsTrue(nav.Move(new Vector2Int(0, 1)));
                Assert.AreEqual("btn_howto", nav.Focus!.name);
                Assert.IsTrue(nav.Move(new Vector2Int(0, 1)));
                Assert.AreEqual("btn_settings", nav.Focus!.name, "pad_lab pad_menu: D-pad down x2 = Settings");
                Assert.IsFalse(nav.Move(new Vector2Int(1, 0)), "nothing to the right");
                Assert.IsTrue(nav.Submit());
                yield return null;
                Assert.AreEqual(new[] { "settings" }, asked.ToArray(), "A presses it (a navigation submit = the click)");
                nav.Paint();
                yield return null;
                var wb = nav.Focus.worldBound;
                Assert.AreEqual(DisplayStyle.Flex, nav.Ring.style.display.value, "the focus ring shows");
                Assert.AreEqual(wb.xMin - 3, nav.Ring.style.left.value.value, 0.5f, "3 px outside (theme.gd focus box)");
                Assert.AreEqual(wb.height + 6, nav.Ring.style.height.value.value, 0.5f);
                nav.ShowRing = false;
                nav.Paint();
                Assert.AreEqual(DisplayStyle.None, nav.Ring.style.display.value, "no ring for the mouse");
                Assert.IsTrue(nav.Move(new Vector2Int(0, 1)) && nav.Move(new Vector2Int(0, 1)));
                Assert.AreEqual("btn_leave", nav.Focus!.name);
                Assert.IsTrue(nav.Move(new Vector2Int(0, 1)) && nav.Move(new Vector2Int(0, 1)));
                Assert.AreEqual("btn_report", nav.Focus!.name, "the extras under Leave server");
                Assert.IsFalse(nav.Move(new Vector2Int(0, 1)), "no wrap at the bottom");
            }
            finally
            {
                foreach (var g in keep) Object.Destroy(g);
            }
        }

        [UnityTest]
        public IEnumerator SettingsKeepsThePadsPlace()
        {
            var keep = new List<GameObject>();
            var s = new SettingsScreen();
            var nav = new PadNav();
            s.FocusTo = e => nav.Set(e);
            s.Open();
            yield return Doc(keep, s.Root, nav.Ring);
            try
            {
                nav.Use(s.Root, s.TabButton(s.Page));
                Assert.AreEqual("tab_Video", nav.Focus!.name, "settings.gd:93 the page's tab");
                Assert.IsTrue(nav.Move(new Vector2Int(1, 0)));
                Assert.AreEqual("tab_Audio", nav.Focus!.name, "the tabs are a row");
                Assert.IsTrue(nav.Submit());
                yield return null;
                Assert.AreEqual("Audio", s.Page, "A opens the page");
                Assert.AreEqual("tab_Audio", nav.Focus!.name);
                s.Show("Controls");
                Assert.AreEqual("tab_Controls", nav.Focus!.name, "a page shown: its tab");
                yield return null;
                s.StartListen("jump", "kb");
                Assert.IsTrue(s.Offer("<Keyboard>/g"));
                Assert.AreEqual("bind_kb", nav.Focus!.name, "settings.gd _refocus: the rebound button");
                Assert.AreEqual("row_jump", nav.Focus.parent.name);
                s.StartListen("jump", "pad");
                Assert.IsTrue(s.Offer("<Gamepad>/select"), "cancelled");
                Assert.AreEqual("bind_pad", nav.Focus!.name, "cancelling keeps the place too");
                Assert.AreEqual("row_jump", nav.Focus.parent.name);
            }
            finally
            {
                SmuckoDome.Game.Input.Bindings.Reset();
                foreach (var g in keep) Object.Destroy(g);
            }
        }

        [Test]
        public void MenusStartAndStep()
        {
            // the vote menu: the filter chips never take focus; LB / RB step the filters (wrapping); my vote's tile first
            var (v, m, _) = VoteMenuTests.Make();
            var chips = m.Chips().Select(c => c.F).ToList();
            Assert.Greater(chips.Count, 1);
            Assert.IsFalse(PadNav.Candidates(v.Root).Any(b => b.name.StartsWith("chip_")), "vote_menu.gd:126 FOCUS_NONE");
            Assert.AreEqual("all", m.Filter);
            v.StepFilter(1);
            Assert.AreEqual(chips[1], m.Filter);
            v.StepFilter(-1);
            v.StepFilter(-1);
            Assert.AreEqual(chips[chips.Count - 1], m.Filter, "LB from the first wraps to the last");
            v.StepFilter(1);
            var first = v.StartFocus() as Button;
            Assert.IsNotNull(first);
            StringAssert.StartsWith("tile_", first!.name);
            var tiles = PadNav.Candidates(v.Root).Where(b => b.name.StartsWith("tile_")).ToList();
            var other = tiles[tiles.Count - 1];
            m.MyVote = other.name.Substring(5);
            Assert.AreSame(other, v.StartFocus(), "vote_menu.gd:588 my vote's tile");
            // the pre-match screen: LB / RB step controls / settings (/ teams when it shows)
            var p = new PrematchScreen();
            UiStyle.Show(p.Root.Q("tab_teams"), false);
            Assert.AreEqual("controls", p.Tab);
            p.StepTab(1);
            Assert.AreEqual("settings", p.Tab);
            p.StepTab(1);
            Assert.AreEqual("controls", p.Tab, "two tabs: wraps");
            p.StepTab(-1);
            Assert.AreEqual("settings", p.Tab);
            UiStyle.Show(p.Root.Q("tab_teams"), true);
            p.StepTab(1);
            Assert.AreEqual("teams", p.Tab, "teams when it shows");
            Assert.IsNotNull(p.Root.Q<Button>("ready"), "the pad starts on READY");
            // the mirror: its tabs never take focus; the lit item first; "Nothing" on a slot worn empty; LB / RB the tabs
            var sp = new ShopPanel();
            sp.M.MyLook = "character-female-b";
            sp.Open();
            Assert.IsFalse(PadNav.Candidates(sp.Root).Any(b => b.name.StartsWith("tab_")), "shop.gd:66 FOCUS_NONE");
            Assert.AreEqual("item_look3", sp.StartFocus()!.name, "my body (lit)");
            sp.StepTab(1);
            Assert.AreEqual("head", sp.M.Tab);
            Assert.AreEqual("item_none", sp.StartFocus()!.name, "wearing no hat: Nothing");
            var w = new ClientWallet { Coins = 0 };
            w.Owned.Add("ballcap");
            w.Outfit["head"] = "ballcap";
            sp.M.Wallet = w;
            sp.Paint();
            Assert.AreEqual("item_ballcap", sp.StartFocus()!.name, "wearing a hat: the hat, not Nothing");
            sp.StepTab(-1);
            Assert.AreEqual("body", sp.M.Tab);
        }

        [UnityTest]
        public IEnumerator ReadsThePad()
        {
            var bg = InputSystem.settings.backgroundBehavior;
            var ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var g = InputSystem.AddDevice<Gamepad>("padnav_pad");
            var nav = new PadNav();
            try
            {
                PadInput Push(GamepadState st)
                {
                    InputSystem.QueueStateEvent(g, st);
                    InputSystem.Update();
                    return nav.Read(g);
                }
                Assert.IsFalse(nav.Read(null).Any);
                var i = Push(new GamepadState().WithButton(GamepadButton.DpadDown));
                Assert.AreEqual(new Vector2Int(0, 1), i.Dir, "D-pad down = screen down");
                i = Push(new GamepadState().WithButton(GamepadButton.DpadDown));
                Assert.AreEqual(Vector2Int.zero, i.Dir, "held: once");
                i = Push(new GamepadState { leftStick = new Vector2(0, 0.9f) });
                Assert.AreEqual(new Vector2Int(0, -1), i.Dir, "stick up = screen up");
                i = Push(new GamepadState { leftStick = new Vector2(0, 0.95f) });
                Assert.AreEqual(Vector2Int.zero, i.Dir, "held: once per push");
                i = Push(new GamepadState { leftStick = new Vector2(0.2f, 0.3f) });
                Assert.AreEqual(Vector2Int.zero, i.Dir, "under 0.5: nothing");
                i = Push(new GamepadState { leftStick = new Vector2(-0.8f, 0.3f) });
                Assert.AreEqual(new Vector2Int(-1, 0), i.Dir, "left (the larger axis)");
                i = Push(new GamepadState().WithButton(GamepadButton.South));
                Assert.IsTrue(i.Accept && !i.Cancel, "A");
                i = Push(new GamepadState().WithButton(GamepadButton.East));
                Assert.IsTrue(i.Cancel && !i.Accept, "B");
                i = Push(new GamepadState().WithButton(GamepadButton.LeftShoulder));
                Assert.IsTrue(i.Lb && !i.Rb);
                i = Push(new GamepadState().WithButton(GamepadButton.RightShoulder));
                Assert.IsTrue(i.Rb && !i.Lb);
                i = Push(new GamepadState());
                Assert.IsFalse(i.Any);
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(g);
                InputSystem.settings.backgroundBehavior = bg;
                InputSystem.settings.editorInputBehaviorInPlayMode = ed;
            }
        }
    }
}
