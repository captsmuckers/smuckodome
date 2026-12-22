using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>No key stays down behind a controller; the Steam Controller's own reports.</summary>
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

        /// <summary>A key down (the pad's own, as a keyboard) and no key up: it's let go of when the pad wakes, and when it goes; a key pressed
        /// after that counts.</summary>
        [UnityTest]
        public IEnumerator NoKeyStaysDown()
        {
            var kb = InputSystem.AddDevice<Keyboard>("padkeys");
            var steer = new InputAction("steer", InputActionType.Value, "<Keyboard>/leftArrow");
            steer.Enable();
            try
            {
                Plug("Valve Software", "Wireless Steam Controller");
                yield return null;
                var w = new PadWatch();
                w.Tick();
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftArrow));
                yield return null;
                w.Tick();
                Assert.AreEqual(1f, steer.ReadValue<float>(), "steering by its arrow key");
                InputSystem.QueueStateEvent(_pad!, new GamepadState { leftStick = new UnityEngine.Vector2(0, 1) });
                yield return null;
                w.Tick();
                Assert.IsFalse(kb.leftArrowKey.isPressed, "let go as the pad woke");
                Assert.AreEqual(0f, steer.ReadValue<float>(), "nothing steers");
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.LeftArrow));
                yield return null;
                w.Tick();
                Assert.IsTrue(kb.leftArrowKey.isPressed, "a new press counts");
                InputSystem.RemoveDevice(_pad!);
                yield return null;
                w.Tick();
                Assert.IsFalse(kb.leftArrowKey.isPressed, "let go as the pad went");
            }
            finally
            {
                steer.Dispose();
                InputSystem.RemoveDevice(kb);
            }
        }

        /// <summary>A Steam Controller's own report, as this PC's sent it, and what it means.</summary>
        [Test]
        public void ItsReportsAreRead()
        {
            var d = new byte[54];
            d[0] = 0x42;
            Assert.IsTrue(SteamPad.Parse(d, 54, out var s));
            Assert.AreEqual(UnityEngine.Vector2.zero, s.leftStick);
            BitConverter.GetBytes(0x1u | 0x40u | 0x80000u | 0x1000u).CopyTo(d, 2);
            BitConverter.GetBytes((short)32767).CopyTo(d, 8);
            BitConverter.GetBytes((short)-32768).CopyTo(d, 10);
            BitConverter.GetBytes((short)16384).CopyTo(d, 12);
            Assert.IsTrue(SteamPad.Parse(d, 54, out s));
            var b = s.buttons;
            Assert.AreEqual((1u << (int)GamepadButton.South) | (1u << (int)GamepadButton.Start) | (1u << (int)GamepadButton.LeftShoulder) | (1u << (int)GamepadButton.DpadLeft), b);
            Assert.AreEqual(1f, s.rightTrigger, 1e-4f);
            Assert.AreEqual(0f, s.leftTrigger, 1e-4f);
            Assert.AreEqual(-1f, s.leftStick.x, 1e-4f);
            Assert.AreEqual(0.5f, s.leftStick.y, 1e-3f);
            d[0] = 0x43;
            Assert.IsFalse(SteamPad.Parse(d, 15, out _), "its battery isn't its sticks");
            string U(string id, int n) => "DRIVER=hid-steam\nHID_ID=0003:000028DE:0000" + id + "\nHID_NAME=x\nHID_PHYS=usb-0000:71:00.4-2.4.3.1.2/input" + n + "\nHID_UNIQ=\n";
            Assert.IsTrue(SteamPad.IsController(U("1304", 2)));
            Assert.IsFalse(SteamPad.IsController(U("1304", 6)), "the puck itself");
            Assert.IsFalse(SteamPad.IsController(U("1102", 2)), "the old one");
            Assert.IsFalse(SteamPad.IsController("HID_ID=0003:0000046D:0000C547\nHID_PHYS=usb/input2\n"));
        }

        /// <summary>Kart on a controller as the owner wants it: the left stick steers, A gas, RT drift, LT items; the stick neither brakes nor
        /// drives; a button chosen in Settings counts.</summary>
        [UnityTest]
        public IEnumerator KartsOwnControls()
        {
            Bindings.UseMemory();
            var c = new GameControls();
            c.Enable();
            try
            {
                Plug("Valve Software", SteamPad.Product);
                yield return null;
                var mode = new UnityEngine.GameObject("kart").AddComponent<SmuckoDome.Modes.Kart.KartRaceMode>();
                (double Steer, double Thr, bool Drift) Now(out int b)
                {
                    var raw = new System.Numerics.Vector2(9, 9);
                    b = 1 | 2 | 4 | 16;   // (what the game's other controls would say)
                    mode.LocalDrive(c.Drive(), ref raw, ref b);
                    var k = SmuckoDome.Core.Kart.KartRace.CtlFrom(raw, b, 0);
                    return (k.Steer, k.Thr, k.Drift);
                }
                IEnumerator Say(GamepadState s) { InputSystem.QueueStateEvent(_pad!, s); yield return null; }
                yield return Say(new GamepadState { leftStick = new UnityEngine.Vector2(0, -1) });
                Assert.AreEqual((0.0, 0.0, false), Now(out int b0), "the stick back does nothing by itself");
                Assert.AreEqual(0, b0 & ~SmuckoDome.Core.Kart.KartHelp.Bit, "no button (the steering help, on by default, says so every tick)");
                yield return Say(new GamepadState { leftStick = new UnityEngine.Vector2(-1, 0), rightTrigger = 1f }.WithButton(GamepadButton.South));
                var n = Now(out _);
                Assert.AreEqual(-1.0, n.Steer, 1e-3);
                Assert.AreEqual(1.0, n.Thr, 1e-3);
                Assert.IsTrue(n.Drift);
                yield return Say(new GamepadState { leftStick = new UnityEngine.Vector2(0.2f, 0) }.WithButton(GamepadButton.South));
                Assert.Greater(Now(out _).Steer, 0.01, "a little stick is a little steering");
                yield return Say(new GamepadState { leftStick = new UnityEngine.Vector2(0, -1), leftTrigger = 1f }.WithButton(GamepadButton.South));
                n = Now(out int bi);
                Assert.AreEqual(4, bi & 4, "LT: the item");
                Assert.AreEqual(1.0, n.Thr, 1e-3, "the gas stays on as it goes behind");
                yield return Say(new GamepadState().WithButton(GamepadButton.East));
                Assert.AreEqual(-1.0, Now(out _).Thr, 1e-3, "B brakes");
                yield return Say(new GamepadState().WithButton(GamepadButton.West));
                Assert.IsTrue(c.Drive().Rear, "X looks back");
                Bindings.Rebind("kart_drift", "<Gamepad>/buttonNorth");
                yield return Say(new GamepadState { rightTrigger = 1f });
                Assert.IsFalse(Now(out _).Drift);
                yield return Say(new GamepadState().WithButton(GamepadButton.North));
                Assert.IsTrue(Now(out _).Drift, "the button the player chose");
                UnityEngine.Object.Destroy(mode.gameObject);
            }
            finally
            {
                c.Disable();
                Bindings.UseMemory();
            }
        }
    }
}
