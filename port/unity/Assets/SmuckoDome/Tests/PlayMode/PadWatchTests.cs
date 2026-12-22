using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A Steam Controller that sends nothing gets the hint until it is used; any other pad never does.</summary>
    public class PadWatchTests
    {
        InputDevice? _pad;
        InputSettings.BackgroundBehavior _bg;
        InputSettings.EditorInputBehaviorInPlayMode _ed;

        [SetUp]
        public void Background()
        {
            _bg = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void Remove()
        {
            if (_pad != null && _pad.added)
                InputSystem.RemoveDevice(_pad);
            _pad = null;
            InputSystem.settings.backgroundBehavior = _bg;
            InputSystem.settings.editorInputBehaviorInPlayMode = _ed;
        }

        /// <summary>As Unity's Linux player describes them (read from the build with each pad plugged in).</summary>
        void Plug(string maker, string product) =>
            _pad = InputSystem.AddDevice(new InputDeviceDescription { interfaceName = "SDL", deviceClass = "Gamepad", manufacturer = maker, product = product });

        [UnityTest]
        public IEnumerator SilentSteamControllerGetsTheHintUntilUsed()
        {
            Plug("Valve Software", "Wireless Steam Controller");
            Assert.IsInstanceOf<Gamepad>(_pad);
            yield return null;
            var w = new PadWatch();
            Assert.IsFalse(w.Tick(10.0), "time to send something first");
            Assert.IsFalse(w.Tick(10.0 + PadWatch.Wait - 0.1));
            Assert.IsTrue(w.Tick(10.0 + PadWatch.Wait));
            Assert.IsTrue(w.Tick(100.0), "as long as it sleeps");
            InputSystem.QueueStateEvent(_pad!, new GamepadState { leftStick = new UnityEngine.Vector2(0, 1) });
            yield return null;
            Assert.IsFalse(w.Tick(101.0), "it works now");
            InputSystem.QueueStateEvent(_pad!, new GamepadState());
            yield return null;
            Assert.IsFalse(w.Tick(130.0), "and stays quiet at rest");
        }

        [UnityTest]
        public IEnumerator OtherPadsGetNoHint()
        {
            Plug("8BitDo", "8BitDo Ultimate Wireless Controller");
            yield return null;
            var w = new PadWatch();
            for (double t = 0; t < 60; t += 0.5)
                Assert.IsFalse(w.Tick(t));
        }
    }
}
