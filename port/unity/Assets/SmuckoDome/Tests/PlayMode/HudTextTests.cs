using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Section 7 items #2 / #4: the IMGUI HUD texts (Paintball, Neighbor Siege, Deadline, Sentai, Artillery) are rimmed UI
    /// Toolkit labels from each mode's HudPanels() (HudText.Line): bold, an ink outline and a shadow; the text and colour
    /// follow the mode each frame; an empty text hides the panel. Siege draws no phase or role line (#4).
    /// </summary>
    public class HudTextTests
    {
        [Test]
        public void LineIsRimmedAndFollowsTheMode()
        {
            string text = "WIND +1.0";
            var col = Color.red;
            bool on = true;
            var p = HudText.Line("t.line", HudText.TopLeft(14, 44, 300, 28), () => text, 20, () => col, TextAnchor.UpperLeft, () => on);
            var e = p.Make();
            var l = e.Q<Label>("text");
            Assert.IsNotNull(l);
            Assert.AreEqual(20f, l.style.fontSize.value.value);
            Assert.AreEqual(FontStyle.Bold, l.style.unityFontStyleAndWeight.value);
            Assert.Greater(l.style.unityTextOutlineWidth.value, 0f, "a rim");
            Assert.AreEqual(HudText.Rim, l.style.unityTextOutlineColor.value);
            Assert.Greater(l.style.textShadow.value.color.a, 0.5f, "a shadow");
            Assert.AreEqual(PickingMode.Ignore, l.pickingMode, "never eats clicks");
            p.Paint!(e);
            Assert.AreEqual("WIND +1.0", l.text);
            Assert.AreEqual(Color.red, l.style.color.value);
            text = "WIND -2.5";
            col = Color.white;
            p.Paint(e);
            Assert.AreEqual("WIND -2.5", l.text, "the text each frame");
            Assert.AreEqual(Color.white, l.style.color.value, "the colour each frame");
            Assert.IsTrue(p.Shown!());
            on = false;
            Assert.IsFalse(p.Shown(), "the mode's own condition");
            on = true;
            text = "";
            Assert.IsFalse(p.Shown(), "an empty text hides it");
            var at = HudText.TopMid(-170, 12, 200, 30);
            Assert.AreEqual(0.5f, at.L);
            Assert.AreEqual(-270f, at.OL);
            Assert.AreEqual(-70f, at.OR);
            var br = HudText.BottomRight(24, 28, 360, 36);
            Assert.AreEqual(1f, br.R);
            Assert.AreEqual(-24f, br.OR);
            Assert.AreEqual(-64f, br.OT);
        }

        static List<string> Ids<T>() where T : ModeBase
        {
            var go = new GameObject("mode");
            try
            {
                var m = go.AddComponent<T>();
                var ps = m.HudPanels();
                foreach (var p in ps)
                {
                    var e = p.Make();
                    Assert.IsNotNull(e.Q<Label>("text"), p.Id + ": a rimmed label");
                    Assert.DoesNotThrow(() => p.Shown?.Invoke(), p.Id + " shown, with no data");
                    Assert.IsFalse(p.Shown?.Invoke() ?? true, p.Id + ": nothing to show before the match");
                }
                return ps.Select(p => p.Id).ToList();
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ModesMoveTheirTextOntoPanels()
        {
            CollectionAssert.AreEquivalent(new[] { "pb.round", "pb.clock", "pb.red", "pb.blue", "pb.problems", "pb.feed", "pb.gust", "pb.paint", "pb.ammo", "pb.board" },
                Ids<SmuckoDome.Modes.Paintball.PaintballMode>());
            CollectionAssert.AreEquivalent(new[] { "ns.chips0", "ns.chips1" }, Ids<SmuckoDome.Modes.NeighborSiege.NeighborSiegeMode>(),
                "Siege: the chips and money only (no BUILD YOUR HUT / SIEGE line, no role line: #4)");
            CollectionAssert.AreEquivalent(new[] { "dl.round", "dl.clock", "dl.money", "dl.gun" }, Ids<SmuckoDome.Modes.Deadline.DeadlineMode>());
            CollectionAssert.AreEquivalent(new[] { "sen.phase0", "sen.phase1", "sen.phase2", "sen.city", "sen.kaiju", "sen.card", "sen.cap", "sen.sub" },
                Ids<SmuckoDome.Modes.Sentai.SentaiMode>());
            CollectionAssert.AreEquivalent(new[] { "art.wind" }, Ids<SmuckoDome.Modes.Artillery.ArtilleryMode>());
        }
    }
}
