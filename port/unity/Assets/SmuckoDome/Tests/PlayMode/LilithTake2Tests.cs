using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The PC's take-2 demo findings (2026-12-20, pc_run/lilith_take2/REPORT.md): the flute carried bowl-down, his hair
    /// hiding her in the over-the-shoulder shot, her back in the close-up while she was on a chore, and the demo calling an
    /// action ("wipe") that no longer exists.</summary>
    public class LilithTake2Tests
    {
        // ------------------------------------------------------------------ 4. unknown actions fail loudly

        [Test]
        public void UnknownActionThrowsInTests()
        {
            Assert.IsTrue(Lilith.Strict, "the test assembly sets Lilith.Strict (WalletTempFolder)");
            Assert.Throws<System.ArgumentException>(() => Lilith.CheckAction("wipe", false));
            Assert.IsTrue(Lilith.CheckAction("pour", false));
            Assert.IsTrue(Lilith.CheckAction("Bartending", true), "an installed clip's own name");
            foreach (var a in new[] { "lean_in", "wipe_glass", "pour", "slide_drink", "refuse", "ask_menu", "cant_hear", "none", "", "made_up" })
                Assert.IsTrue(Lilith.Actions.ContainsKey(Lilith.ActionFor(a)), a + " -> " + Lilith.ActionFor(a));
        }

        [Test]
        public void EveryLiteralPlayCallNamesAnAction()
        {
            // (the scripts that drive her: every Play("...") with a literal is a Lilith.Actions key)
            var root = Path.Combine(Application.dataPath, "SmuckoDome");
            var call = new Regex(@"(?:Lilith\.Current\??|\bher\??|\bb)\.Play\(""([^""]+)""");
            int n = 0;
            foreach (var f in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (f.Contains(Path.DirectorySeparatorChar + "Tests" + Path.DirectorySeparatorChar))
                    continue;
                foreach (Match m in call.Matches(File.ReadAllText(f)))
                {
                    n++;
                    Assert.IsTrue(Lilith.Actions.ContainsKey(m.Groups[1].Value), Path.GetFileName(f) + ": Play(\"" + m.Groups[1].Value + "\")");
                }
            }
            StringAssert.DoesNotContain("Play(\"wipe\")", File.ReadAllText(Path.Combine(root, "App", "Casino", "LilithDemo.cs")));
            Debug.Log("Lilith Play literals checked: " + n);
        }

        // ------------------------------------------------------------------ 2. the over-the-shoulder shot sees her

        /// <summary>Every over-the-shoulder shot (LilithDemoCam.OverShoulder: "two"; "side" and "track" since the PC's take 3,
        /// where "track" sat straight behind his head, his hair filling the frame, and "side" lost her at the glass rack) keeps
        /// her head in frame at the shot's own fov and the line to it clear of his hair. Her spots include the glass rack and
        /// the shelf, as far from his stool as she gets (3.6 m across, 2.7 m along).</summary>
        [Test]
        public void TwoShotKeepsHerInFrameAndClearOfHisHair()
        {
            int cases = 0;
            foreach (string shot in new[] { "two", "side", "track" })
                foreach (float hy in new[] { 1.25f, 1.45f, 1.6f })
                    foreach (float hz in new[] { -0.8f, 0f, 0.8f })
                        foreach (float sx in new[] { 1.4f, 2.1f, 2.8f, 3.6f })
                            foreach (float sz in new[] { -2.7f, -2.0f, -0.6f, 0f, 0.7f, 2.0f, 2.7f })
                                foreach (float st in new[] { 0f, 4f, 12f })
                                {
                                    var his = new Vector3(0f, hy, hz);
                                    var her = new Vector3(sx, 1.62f, sz);
                                    var (pos, look, fov) = LilithDemoCam.OverShoulder(shot, his, her, st);
                                    var vp = LilithDemoCam.Viewport(pos, look, fov, 16f / 9f, her);
                                    string at = shot + ": his head " + his + ", hers " + her + ", t " + st;
                                    Assert.AreEqual(shot == "two" ? 44f : 50f, fov, at + ": fov");
                                    Assert.Greater(vp.z, 0.3f, at + ": she's in front of the lens");
                                    Assert.That(vp.x, Is.InRange(0.15f, 0.85f), at + ": her head inside the frame (x)");
                                    Assert.That(vp.y, Is.InRange(0.15f, 0.85f), at + ": her head inside the frame (y)");
                                    var hair = his + Vector3.up * LilithDemoCam.HairUp;
                                    Assert.GreaterOrEqual(LilithDemoCam.SegmentDistance(hair, pos, her), LilithDemoCam.HairR, at + ": his hair doesn't cover her");
                                    Assert.Greater(Vector3.Distance(pos, hair), LilithDemoCam.HairR, at + ": the lens isn't inside his hair");
                                    cases++;
                                }
            Assert.AreEqual(3 * 3 * 3 * 4 * 7 * 3, cases);
        }

        // ------------------------------------------------------------------ 3. her close-up only when she faces him

        [Test]
        public void HerCloseUpOnlyWhenSheFacesHim()
        {
            var head = new Vector3(2f, 1.62f, 0f);
            var him = new Vector3(0f, 0f, 0f);
            Assert.AreEqual("her", LilithDemoCam.HerShot(false, false, Vector3.left, head, him));
            Assert.AreEqual("her", LilithDemoCam.HerShot(false, false, new Vector3(-1f, 0f, 1f), head, him), "45 degrees off: still her face");
            Assert.AreEqual("side", LilithDemoCam.HerShot(false, false, Vector3.right, head, him), "her back (a chore at the rack)");
            Assert.AreEqual("side", LilithDemoCam.HerShot(false, false, Vector3.forward, head, him), "side on");
            Assert.AreEqual("serve", LilithDemoCam.HerShot(true, false, Vector3.left, head, him));
            Assert.AreEqual("track", LilithDemoCam.HerShot(false, true, Vector3.right, head, him));
        }

        /// <summary>2026-12-22: two of her clips weren't installed and nobody noticed: she poured at the shelf the old way and then again, with
        /// the full glass, at the counter. With the packs every take has its clip; an order names every take it needs.</summary>
        [Test]
        public void EveryTakeHasItsClip()
        {
            foreach (var (station, counter) in new[] { ("taps", "setleft"), ("shelf", "pour"), ("shelf", "shake"), ("shelf", "set"), ("glasses", "set"), ("register", "set") })
                foreach (var t in Lilith.TakesFor(station, counter))
                    Assert.IsNotNull(Lilith.TakeOf(t), station + " / " + counter + ": " + t);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            if (ctl == null)
                Assert.Ignore("her clips aren't installed (Assets/ThirdParty)");
            var have = new System.Collections.Generic.HashSet<string>();
            foreach (var c in ctl.animationClips)
                have.Add(c.name);
            foreach (var kv in Lilith.Takes)
                Assert.IsTrue(have.Contains(kv.Value.Clip), kv.Key + " needs " + kv.Value.Clip);
        }

        // ------------------------------------------------------------------ 1. what she carries stays upright

        /// <summary>Every clip that may run while she holds something (the work clips, the slide, every talking gesture) and her
        /// walk: a glass in each hand stays within 30 degrees of upright; a bottle may tip with her hand only during the pour
        /// clip, and is upright again after it.</summary>
        [Test]
        public void HeldGlassStaysUprightOnEveryClip()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null || Resources.Load<RuntimeAnimatorController>("Models/lilith/anim") == null)
                Assert.Ignore("the bartender pack or her Mixamo clips aren't installed (Assets/ThirdParty)");
            var her = Object.Instantiate(prefab);
            try
            {
                var bounds = new Bounds(her.transform.position, Vector3.zero);
                foreach (var r in her.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(r.bounds);
                her.transform.localScale *= Lilith.Height / bounds.size.y;
                her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.right));
                var b = Lilith.Attach(her);
                b.Step(1f / 30f);
                b.LabHold("lab", false);
                b.LabHold("lab", true);
                Assert.GreaterOrEqual(b.HeldTilt(false), 0f, "a grip in the right hand");
                Assert.GreaterOrEqual(b.HeldTilt(true), 0f, "a grip in the left hand");
                float worst = 0f;
                string worstAt = "";
                foreach (var action in Lilith.Actions.Keys)
                {
                    if (!b.Play(action))
                        continue;
                    b.LabHold("lab", false);   // (Play puts the action's own prop in her right hand: none loads in batch mode)
                    for (int i = 0; i < 30 * 6 && b.Acting != ""; i++)
                    {
                        b.Step(1f / 30f);
                        foreach (bool left in new[] { false, true })
                            if (b.HeldTilt(left) > worst)
                            {
                                worst = b.HeldTilt(left);
                                worstAt = action + (left ? " L" : " R");
                            }
                    }
                }
                // the walk out with a drink (the take-2 flute)
                var w = new Lilith.WalkSpec
                {
                    Path = new System.Collections.Generic.List<Vector3> { Vector3.zero, new Vector3(0, 0, 3f) }, EndFwd = Vector3.left, Len = 3f,
                    TurnIn = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90), Move = (float)SmuckoDome.Core.Casino.BarRules.MoveTime(3f),
                    TurnOut = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90),
                };
                int walks = b.Walks;
                b.LabWalk(w, b.Clock + w.Total);
                for (int i = 0; i < (int)((w.Total + 1f) * 30f) && b.Walks == walks; i++)
                {
                    b.Step(1f / 30f);
                    foreach (bool left in new[] { false, true })
                        if (b.HeldTilt(left) > worst)
                        {
                            worst = b.HeldTilt(left);
                            worstAt = "walk" + (left ? " L" : " R");
                        }
                }
                Debug.Log("Lilith carry test: worst tilt " + worst + " deg (" + worstAt + ")");
                Assert.Less(worst, 30f, "a held glass leans " + worst + " degrees at " + worstAt);

                // 2026-12-20 (the owner: "the glass is clipping through her hand when walking"): over all of the above, no part of
                // her hand more than a centimetre inside the glass, and over the tolerance on at most one frame in twenty
                foreach (bool left in new[] { false, true })
                {
                    var (frames, bad, worstPen) = b.GripCheck(left);
                    Debug.Log("Lilith grip test " + (left ? "L" : "R") + ": " + frames + " frames, " + bad + " over " + Lilith.GripTol + " m, worst " + worstPen + " m");
                    if (frames == 0)
                        continue;   // (a rig without finger bones: nothing to check)
                    Assert.Less(worstPen, 0.01f, (left ? "left" : "right") + " hand: worst " + worstPen + " m inside the glass");
                    Assert.LessOrEqual(bad * 20, frames, (left ? "left" : "right") + " hand: " + bad + " of " + frames + " frames over the tolerance");
                }

                // a bottle tips with her hand while she pours, and is upright again after
                b.LabHold("lab_bottle", false);
                if (b.Play("pour"))
                {
                    for (int i = 0; i < 30 * 8 && b.Acting != ""; i++)
                        b.Step(1f / 30f);
                    for (int i = 0; i < 30; i++)
                        b.Step(1f / 30f);
                    Assert.Less(b.HeldTilt(false), 30f, "the bottle upright again after the pour");
                }
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }
    }
}
