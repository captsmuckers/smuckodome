using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    public sealed class ModePanelsLabMode : ModeBase
    {
        public bool ShopOpen, BoardOn;
        public int Paints, Made;
        public override IReadOnlyList<ModeHudPanel> HudPanels() => new[]
        {
            new ModeHudPanel
            {
                Id = "t.bar", At = new HudAnchor(0.5f, 1, 0.5f, 1, -300, -172, 300, -6),
                Make = () => { Made++; var e = new VisualElement(); e.Add(new Label("0") { name = "n" }); return e; },
                Paint = e => { Paints++; e.Q<Label>("n").text = Paints.ToString(); },
                Model = () => Paints,
            },
            new ModeHudPanel { Id = "t.shop", Shown = () => ShopOpen, Close = () => ShopOpen = false },
            new ModeHudPanel { Id = "t.board", Shown = () => BoardOn, TakesTab = true },
        };
    }

    /// <summary>
    /// The mode HUD panel API (Game.UI.ModePanels, ModeBase.HudPanels): UiRoot's layer mounts what the active mode
    /// returns (each hidden until its first tick), shows and paints them while the HUD is up and they want to be, Esc
    /// closes the shown one that closes, a shown scoreboard takes Tab, and a mode change (or none) unmounts them. Built
    /// without a panel, as in a batch test.
    /// </summary>
    public class ModePanelsTests
    {
        [Test]
        public void MountShowCloseUnmount()
        {
            var go = new GameObject("panel_mode");
            var go2 = new GameObject("other_mode");
            try
            {
                var m = go.AddComponent<ModePanelsLabMode>();
                var mp = new ModePanels();
                mp.Mount(m);
                Assert.AreEqual(3, mp.Mounted.Count, "every panel the mode returns");
                Assert.AreEqual(3, mp.Root.childCount);
                Assert.AreSame(m, mp.For);
                Assert.IsFalse(mp.IsShown("t.bar"), "hidden until the first tick");
                mp.Mount(m);
                Assert.AreEqual(1, m.Made, "the same mode again: not rebuilt");
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("t.bar"));
                Assert.IsFalse(mp.IsShown("t.shop"), "the shop only when open");
                Assert.AreEqual("1", mp.Element("t.bar")!.Q<Label>("n").text, "painted while shown");
                Assert.AreEqual(1, mp.Panel("t.bar")!.Model!());
                mp.Tick(false);
                Assert.IsFalse(mp.IsShown("t.bar"), "the HUD down (a menu, the results): all hidden, not painted");
                Assert.AreEqual(1, m.Paints);
                // Esc closes the open shop, and only while it is shown
                Assert.IsFalse(mp.TryClose());
                m.ShopOpen = true;
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("t.shop"));
                Assert.IsTrue(mp.TryClose());
                Assert.IsFalse(m.ShopOpen);
                // Tab: a shown scoreboard takes it
                Assert.IsFalse(mp.TabTaken);
                m.BoardOn = true;
                mp.Tick(true);
                Assert.IsTrue(mp.TabTaken);
                // anchors: Godot's (0.5, 1) + (-300, -172 .. 300, -6) = a 600 x 166 box centred at the bottom
                var e = mp.Element("t.bar")!;
                Assert.AreEqual(Position.Absolute, e.style.position.value);
                Assert.AreEqual(50f, e.style.left.value.value);
                Assert.AreEqual(-300f, e.style.marginLeft.value.value);
                Assert.AreEqual(600f, e.style.width.value.value);
                Assert.AreEqual(166f, e.style.height.value.value);
                // a mode change: the old panels go
                var other = go2.AddComponent<ModePanelsLabMode>();
                mp.Mount(other);
                Assert.AreSame(other, mp.For);
                Assert.AreEqual(3, mp.Root.childCount, "only the new mode's");
                Assert.IsNull(e.parent, "the old mode's panel is gone");
                mp.Mount(null);
                Assert.AreEqual(0, mp.Root.childCount, "no mode: none");
                Assert.IsNull(mp.For);
                // a destroyed mode counts as none
                mp.Mount(m);
                Object.DestroyImmediate(go);
                mp.Mount(null);
                Assert.AreEqual(0, mp.Mounted.Count);
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
                Object.DestroyImmediate(go2);
            }
        }
    }
}
