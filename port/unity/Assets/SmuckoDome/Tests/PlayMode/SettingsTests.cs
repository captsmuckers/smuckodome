using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The settings / Esc menu job: controls.gd's rebindable map (Input.Bindings: defaults, describe, rebind one column,
    /// reset, the scheme), GameControls binding from it (a rebound key really fires the action), the prompts / key_of / the
    /// Lunch Wars key chips reading the bound keys, settings.gd's Controls listening (columns, Esc / Back cancel, the menu
    /// key itself), the Profile code, the option / check / volume controls writing UserSettings and the volumes, the
    /// screen effects reaching Lunch Wars' feel, and hud.gd's pause menu entries (PauseModel).
    /// </summary>
    public class SettingsTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        [TearDown]
        public void Back() => UserSettings.UseMemory();

        static void Click(Button b) =>
            typeof(Clickable).GetMethod("Invoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(EventBase) }, null)!
                .Invoke(b.clickable, new object?[] { null });

        /// <summary>Off as a rule, on at once when it's switched, kept, and off again.</summary>
        [Test]
        public void ReduceFlashingIsAskedInOnePlace()
        {
            Assert.IsFalse(SmuckoDome.Game.Feel.Flashing.Reduced, "off as a rule");
            var s = new SettingsScreen();
            var b = s.Root.Q("chk_reduce_flashing").Q<Button>("toggle");
            Assert.AreEqual("OFF", b.text);
            Click(b);
            Assert.AreEqual("ON", b.text);
            Assert.IsTrue(SmuckoDome.Game.Feel.Flashing.Reduced, "at once");
            Assert.AreEqual("1", UserSettings.Get("video.reduce_flashing"), "kept");
            Click(b);
            Assert.IsFalse(SmuckoDome.Game.Feel.Flashing.Reduced);
        }

        [Test]
        public void BindingsAsControlsGd()
        {
            Assert.AreEqual("E", Bindings.TextFor("use", false));
            Assert.AreEqual("X", Bindings.TextFor("use", true));
            Assert.AreEqual("W / Up", Bindings.TextFor("move_up", false));
            Assert.AreEqual("L-stick up", Bindings.TextFor("move_up", true));
            Assert.AreEqual("Left click", Bindings.TextFor("grab", false));
            Assert.AreEqual("RT", Bindings.TextFor("grab", true));
            Assert.AreEqual("C / Ctrl", Bindings.TextFor("crouch", false));
            Assert.AreEqual("Wheel up", Bindings.TextFor("zoom_in", false));
            Assert.AreEqual("-", Bindings.TextFor("brake", false), "nothing bound");
            Assert.AreEqual("Enter / Kp Enter", Bindings.TextFor("chat", false));
            Assert.AreEqual(Bindings.Order.Length, Bindings.Defaults.Count, "every action in the order");
            // rebind one column: just that column's list becomes the new key
            Bindings.Rebind("use", "<Keyboard>/f");
            Assert.AreEqual("F", Bindings.TextFor("use", false));
            Assert.AreEqual("X", Bindings.TextFor("use", true), "the controller column untouched");
            Assert.AreEqual("F", PromptText.KeyOf("use", false), "hud.gd key_of reads the bound key");
            StringAssert.Contains("[F]", PromptText.FillPrompt("{use} open", false), "the prompts too");
            Assert.AreEqual("F", SmuckoDome.Modes.LunchWars.LunchHudModel.KbKey(1), "Lunch Wars' E chip follows it");
            Bindings.Rebind("use", "<Gamepad>/buttonNorth");
            Assert.AreEqual("Y", Bindings.TextFor("use", true));
            Assert.AreEqual("F", Bindings.TextFor("use", false));
            // kept: a fresh read of the store gets the same
            Bindings.Reload();
            Assert.AreEqual("F", Bindings.TextFor("use", false), "kept in the store");
            Bindings.Reset();
            Assert.AreEqual("E", Bindings.TextFor("use", false), "reset to defaults");
            // another scheme's saved bindings are dropped once (controls.gd SCHEME)
            Bindings.Save("controls.use.kb", "<Keyboard>/z");
            Bindings.Save("controls.use.pad", "<Gamepad>/buttonNorth");
            Bindings.Save("controls.scheme", "1");
            Bindings.Reload();
            Assert.AreEqual("E", Bindings.TextFor("use", false), "the old scheme's binding dropped");
            Assert.AreEqual("X", Bindings.TextFor("use", true), "both columns");
            // describe() and the pressed control -> code
            Assert.AreEqual("Shift", Bindings.Describe("<Keyboard>/shift"));
            Assert.AreEqual("F8", Bindings.Describe("<Keyboard>/f8"));
            Assert.AreEqual("Mouse 4", Bindings.Describe("<Mouse>/backButton"));
            Assert.AreEqual("D-pad left", Bindings.Describe("<Gamepad>/dpad/left"));
            Assert.AreEqual("R-stick down", Bindings.Describe("<Gamepad>/rightStick/down"));
            Assert.AreEqual("<Keyboard>/shift", Bindings.CodeOf("/Keyboard/leftShift", true, false, false), "either Shift, as KEY_SHIFT");
            Assert.AreEqual("<Keyboard>/g", Bindings.CodeOf("/Keyboard/g", true, false, false));
            Assert.AreEqual("", Bindings.CodeOf("/Mouse/position", false, true, false), "the pointer isn't bindable");
            Assert.AreEqual("<Gamepad>/leftStick/up", Bindings.CodeOf("/XInputControllerWindows/leftStick/up", false, false, true));
            Assert.AreEqual("<Gamepad>/buttonSouth", Bindings.CodeOf("/DualShock4GamepadHID/buttonSouth", false, false, true));
        }

        [UnityTest]
        public IEnumerator ReboundKeyFiresTheAction()
        {
            var bg = InputSystem.settings.backgroundBehavior;
            var ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;   // (a headless runner has no focus)
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var kb = InputSystem.AddDevice<Keyboard>("settings_kb");
            var c = new GameControls();
            c.Enable();
            try
            {
                Assert.IsTrue(c.Use.bindings.Any(b => b.path == "<Keyboard>/e"));
                Bindings.Rebind("use", "<Keyboard>/f");
                Assert.IsTrue(c.Use.bindings.Any(b => b.path == "<Keyboard>/f"), "the live map rebuilt");
                Assert.IsFalse(c.Use.bindings.Any(b => b.path == "<Keyboard>/e"), "E no longer");
                Assert.IsTrue(c.Use.bindings.Any(b => b.path == "<Gamepad>/buttonWest"), "the pad's X kept");
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.F));
                InputSystem.Update();
                yield return null;
                Assert.IsTrue(c.Use.IsPressed(), "F fires Interact");
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                InputSystem.Update();
                yield return null;
                Assert.IsFalse(c.Use.IsPressed(), "E doesn't any more");
                // a rebound move key joins the composite
                Bindings.Rebind("move_up", "<Keyboard>/i");
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.I));
                InputSystem.Update();
                yield return null;
                Assert.Greater(c.Move.ReadValue<Vector2>().y, 0.5f, "I moves forward");
                Assert.IsTrue(c.Move.bindings.Any(b => b.path == "<Gamepad>/leftStick"), "the stick whole, its dead zone kept");
                Bindings.Rebind("move_up", "<Gamepad>/dpad/up");
                Assert.IsFalse(c.Move.bindings.Any(b => b.path == "<Gamepad>/leftStick"), "a rebound stick direction: a composite");
                Assert.IsTrue(c.Move.bindings.Any(b => b.path == "<Gamepad>/dpad/up"));
                Bindings.Reset();
                Assert.IsTrue(c.Use.bindings.Any(b => b.path == "<Keyboard>/e"), "reset rebuilds the defaults");
            }
            finally
            {
                c.Disable();
                Bindings.Changed -= c.ApplyBindings;
                InputSystem.RemoveDevice(kb);
                InputSystem.settings.backgroundBehavior = bg;
                InputSystem.settings.editorInputBehaviorInPlayMode = ed;
            }
        }

        [Test]
        public void ControlsPageListens()
        {
            var s = new SettingsScreen();
            s.Open();
            s.StartListen("jump", "kb");
            Assert.AreEqual("Press a key or mouse button...", s.Root.Q("row_jump").Q<Button>("bind_kb").text);
            Assert.IsFalse(s.Offer("<Gamepad>/buttonSouth"), "the keyboard column takes no pad button");
            Assert.IsTrue(s.Listen != null);
            Assert.IsTrue(s.Offer("<Keyboard>/g"));
            Assert.IsNull(s.Listen);
            Assert.AreEqual("G", Bindings.TextFor("jump", false));
            Assert.AreEqual("G", s.Root.Q("row_jump").Q<Button>("bind_kb").text, "the row redrawn");
            s.StartListen("jump", "kb");
            Assert.IsTrue(s.Offer("<Keyboard>/escape"), "Esc cancels");
            Assert.AreEqual("G", Bindings.TextFor("jump", false), "unchanged");
            Bindings.Rebind("menu", "<Keyboard>/p");
            s.StartListen("menu", "kb");
            Assert.IsTrue(s.Offer("<Keyboard>/escape"), "except when it's the pause key being bound");
            Assert.AreEqual("Escape", Bindings.TextFor("menu", false), "Esc bound to the pause menu");
            s.StartListen("jump", "kb");
            Assert.IsFalse(s.Offer("<Gamepad>/select"), "Back cancels only the controller column");
            Assert.IsNotNull(s.Listen, "still listening");
            Assert.IsTrue(s.Offer("<Keyboard>/escape"));
            Bindings.Rebind("scores", "<Gamepad>/buttonNorth");
            s.StartListen("scores", "pad");
            Assert.IsTrue(s.Offer("<Gamepad>/select"), "Back binds the scores key");
            Assert.AreEqual("Back", Bindings.TextFor("scores", true));
            s.StartListen("jump", "pad");
            Assert.IsFalse(s.Offer("<Keyboard>/h"), "the controller column takes no key");
            Assert.IsTrue(s.Offer("<Gamepad>/select"), "Back cancels on the controller");
            Assert.AreEqual("A", Bindings.TextFor("jump", true));
            s.StartListen("jump", "pad");
            Assert.IsTrue(s.Offer("<Gamepad>/buttonNorth"));
            Assert.AreEqual("Y", Bindings.TextFor("jump", true));
            Click(s.Root.Q<Button>("reset"));
            Assert.AreEqual("Space", Bindings.TextFor("jump", false), "Reset to defaults");
            Assert.AreEqual("A", Bindings.TextFor("jump", true));
            Assert.AreEqual("Space", s.Root.Q("row_jump").Q<Button>("bind_kb").text);
        }

        [Test]
        public void OptionsWriteSettings()
        {
            var s = new SettingsScreen();
            s.Open();
            // Video: the frame cap steps 0 -> 30, the screen effects full -> reduced -> off
            Click(s.Root.Q("opt_fps").Q<Button>("next"));
            Assert.AreEqual("30", UserSettings.Video("max_fps"));
            Assert.AreEqual("30", s.Root.Q("opt_fps").Q<Label>("value").text);
            Assert.AreEqual(1.0, SmuckoDome.Modes.LunchWars.LunchFeel.FxScale, "screen effects: full");
            Click(s.Root.Q("opt_screen_fx").Q<Button>("next"));
            Assert.AreEqual("reduced", UserSettings.ScreenFx);
            Assert.AreEqual(0.4, SmuckoDome.Modes.LunchWars.LunchFeel.FxScale, 1e-9, "Lunch Wars' feel reads it");
            Click(s.Root.Q("opt_screen_fx").Q<Button>("next"));
            Assert.AreEqual(0.0, SmuckoDome.Modes.LunchWars.LunchFeel.FxScale);
            Click(s.Root.Q("opt_screen_fx").Q<Button>("prev"));
            Assert.AreEqual("reduced", UserSettings.ScreenFx, "back one");
            Click(s.Root.Q("chk_vsync").Q<Button>("toggle"));
            Assert.AreEqual("0", UserSettings.Video("vsync"));
            Assert.AreEqual("OFF", s.Root.Q("chk_vsync").Q<Button>("toggle").text);
            // Controls: the camera feel
            Assert.AreEqual(0.25, UserSettings.MouseSensNow);
            Click(s.Root.Q("opt_mouse_sens").Q<Button>("next"));
            Assert.AreEqual(0.35, UserSettings.MouseSensNow, 1e-9);
            Click(s.Root.Q("chk_invert").Q<Button>("toggle"));
            Assert.IsTrue(UserSettings.InvertYNow);
            Click(s.Root.Q("chk_ltw_grid").Q<Button>("toggle"));
            Assert.IsTrue(UserSettings.LtwGrid);
            // Audio: - / + in 5 % steps
            double was = SmuckoDome.Game.Audio.Volumes.Get("SFX");
            try
            {
                SmuckoDome.Game.Audio.Volumes.Set("SFX", 0.5);
                Click(s.Root.Q("vol_SFX").Q<Button>("plus"));
                Assert.AreEqual(0.55, SmuckoDome.Game.Audio.Volumes.Get("SFX"), 1e-9);
                Assert.AreEqual("55%", s.Root.Q("vol_SFX").Q<Label>("pct").text);
                Click(s.Root.Q("vol_SFX").Q<Button>("minus"));
                Click(s.Root.Q("vol_SFX").Q<Button>("minus"));
                Assert.AreEqual(0.45, SmuckoDome.Game.Audio.Volumes.Get("SFX"), 1e-9);
            }
            finally
            {
                SmuckoDome.Game.Audio.Volumes.Set("SFX", was);
            }
            // the pages and Done
            s.Show("Credits");
            Assert.AreEqual(DisplayStyle.Flex, s.Root.Q("page_Credits").style.display.value);
            Assert.AreEqual(DisplayStyle.None, s.Root.Q("page_Video").style.display.value);
            Assert.Greater(s.Root.Q("page_Credits").Query<Label>("track").ToList().Count, 0, "the music credits");
            bool closed = false;
            s.Closed = () => closed = true;
            Click(s.Root.Q<Button>("done"));
            Assert.IsFalse(s.IsOpen);
            Assert.IsTrue(closed);
        }

        sealed class FakeModes : SmuckoDome.Game.Modes.IModeRegistry
        {
            public bool Has(string id) => id == "prop_hunt" || id == "nameless";
            public SmuckoDome.Game.Modes.ModeBase Create(string id, GameObject host) => throw new NotSupportedException();
            public SmuckoDome.Game.Modes.ModeMeta? MetaOf(string id) =>
                id == "prop_hunt" ? new SmuckoDome.Game.Modes.ModeMeta { Id = id, Name = "Prop Hunt" } : new SmuckoDome.Game.Modes.ModeMeta { Id = id };
            public System.Collections.Generic.IReadOnlyList<string> Ids => new[] { "prop_hunt", "nameless" };
        }

        [Test]
        public void CreditsPlaces()
        {
            var fm = new FakeModes();
            Assert.AreEqual("The yard", SettingsScreen.PlaceName("lobby", fm), "SET_NAMES first");
            Assert.AreEqual("Tower Wars (teams)", SettingsScreen.PlaceName("tltw", fm));
            Assert.AreEqual("Prop Hunt", SettingsScreen.PlaceName("prop_hunt", fm), "a game's META name");
            Assert.AreEqual("Nameless", SettingsScreen.PlaceName("nameless", fm), "no name: the id, capitalized");
            Assert.AreEqual("prop_hunt", SettingsScreen.PlaceName("prop_hunt", null), "no registry: the id");
            Assert.AreEqual("odd_set", SettingsScreen.PlaceName("odd_set", fm), "unknown: as is");
            var s = new SettingsScreen { Modes = fm };
            s.Open();
            s.Show("Credits");
            var lines = s.Root.Q("page_Credits").Query<Label>("where").ToList().Select(l => l.text).ToList();
            Assert.IsTrue(lines.Any(t => t.Contains("Prop Hunt")), "the page uses it");
            Assert.IsFalse(lines.Any(t => t.Contains("prop_hunt")));
        }

        [Test]
        public void ProfileCode()
        {
            var s = new SettingsScreen();
            string? used = null;
            s.UseToken = t => used = t;
            StringAssert.StartsWith("That doesn't look like", s.TryUse("not a code"));
            Assert.IsNull(used);
            StringAssert.StartsWith("Done.", s.TryUse("0123-4567-89AB-CDEF 0123-4567-89ab-cdef"));
            Assert.AreEqual("0123456789abcdef0123456789abcdef", used, "dashes / spaces gone, lower case");
            Assert.AreEqual("0123-4567-89AB-CDEF", SettingsScreen.Pretty("0123456789abcdef"));
            Assert.AreEqual("Licensed under Creative Commons: By Attribution 4.0", SettingsScreen.Licence("CC BY 4.0"));
        }

        [Test]
        public void PauseEntries()
        {
            var m = PauseModel.From(false, true, false, false, false);
            Assert.AreEqual(new[] { "resume", "howto", "settings", "yard", "leave", "unstuck", "report" }, m.Entries.Select(e => e.Id).ToArray(), "a match, the host");
            Assert.AreEqual("Back to the yard", m.TextOf("yard"));
            var y = PauseModel.From(true, true, false, false, false);
            Assert.IsFalse(y.Has("yard"), "in the yard: no Back to the yard");
            var g = PauseModel.From(false, false, false, false, false);
            Assert.AreEqual("Vote: back to the yard", g.TextOf("yard"));
            Assert.AreEqual("Agree: back to the yard", PauseModel.From(false, false, false, false, true).TextOf("yard"));
            var p = PauseModel.From(false, true, true, false, false);
            Assert.AreEqual(new[] { "resume", "howto", "settings", "start", "back", "yard", "leave", "unstuck", "report" }, p.Entries.Select(e => e.Id).ToArray(), "practice, the host");
            Assert.AreEqual("Start match", p.TextOf("start"));
            var pg = PauseModel.From(false, false, true, true, false);
            Assert.AreEqual("Agree: start the match", pg.TextOf("start"));
            Assert.IsFalse(pg.Has("back"), "Back to settings: the host only");
            StringAssert.Contains("practice", pg.Entries.Find(e => e.Id == "yard").Tip);
            var menu = new PauseMenu();
            string asked = "";
            menu.Ask = id => asked = id;
            menu.Set(true, p);
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(9, menu.Root.Query<Button>().ToList().Count);
            Click(menu.Root.Q<Button>("btn_settings"));
            Assert.AreEqual("settings", asked);
            menu.Set(false, p);
            Assert.IsFalse(menu.IsOpen);
        }
    }
}
