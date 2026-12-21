using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Theme.uss's scroll bars (theme.gd:69-77 VScrollBar: thin and quiet): a list longer than its box shows a
    /// 14 px bar with a grabber sized to the view and no arrow buttons; a list that fits shows none; dragging the view
    /// moves the grabber.</summary>
    public class ScrollBarTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        [UnityTest]
        public IEnumerator BarsWhereTheyScroll()
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            var go = new GameObject("doc");
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            yield return null;
            try
            {
                var root = doc.rootVisualElement;
                Assert.IsNotNull(UiStyle.Sheet, "Resources/UI/Theme.uss");
                root.styleSheets.Add(UiStyle.Sheet);
                root.style.position = Position.Absolute;
                root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
                var s = new SettingsScreen();
                s.Open();
                s.Show("Controls");
                root.Add(s.Root);
                for (int i = 0; i < 6; i++)
                    yield return null;
                var sv = s.Root.Q<ScrollView>("bindings");
                var bar = sv.verticalScroller;
                Assert.Greater(sv.contentContainer.layout.height, sv.contentViewport.layout.height, "the bindings overflow");
                Assert.AreEqual(DisplayStyle.Flex, bar.resolvedStyle.display, "so the bar shows");
                Assert.AreEqual(14f, bar.layout.width, 0.5f, "14 px wide");
                Assert.AreEqual(DisplayStyle.None, bar.lowButton.resolvedStyle.display, "no arrow buttons");
                Assert.AreEqual(DisplayStyle.None, bar.highButton.resolvedStyle.display);
                var drag = bar.slider.Q(className: "unity-base-slider__dragger");
                var track = bar.slider.Q(className: "unity-base-slider__tracker");
                Assert.Greater(drag.layout.height, 4f, "a grabber");
                Assert.Less(drag.layout.height, track.layout.height, "shorter than the track (part of the list shows)");
                Assert.AreEqual(0.35f, drag.resolvedStyle.backgroundColor.a, 0.01f, "theme.gd: ink at 35 %");
                float y0 = drag.worldBound.y;
                sv.scrollOffset = new Vector2(0, 300);
                for (int i = 0; i < 3; i++)
                    yield return null;
                Assert.Greater(sv.scrollOffset.y, 100f, "scrolled");
                Assert.Greater(drag.worldBound.y, y0 + 1f, "the grabber follows the view");
                // a page that fits: no bar
                s.Show("Audio");
                var cred = s.Root.Q<ScrollView>("page_Credits");
                Assert.IsNotNull(cred);
                s.Show("Video");
                var shop = new ShopPanel();
                shop.M.MyLook = "character-female-b";
                shop.Open();
                root.Add(shop.Root);
                for (int i = 0; i < 4; i++)
                    yield return null;
                var gs = shop.Root.Q<ScrollView>("grid_scroll");
                Assert.LessOrEqual(gs.contentContainer.layout.height, gs.contentViewport.layout.height + 0.5f, "the body tab fits");
                Assert.AreEqual(DisplayStyle.None, gs.verticalScroller.resolvedStyle.display, "so no bar");
                Assert.AreEqual(DisplayStyle.None, gs.horizontalScroller.resolvedStyle.display, "never a sideways one");
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(ps);
            }
        }
    }
}
