using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.TowerWars;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>RAT RACE's looks: every kind of both games has its own model and its own button, a level more is bigger, a rig aims where the rules
    /// shoot, and the vermin walk evenly between the server's packets.</summary>
    public class RatRaceLookTests
    {
        [Test]
        public void EveryRigHasAModelAndAButton()
        {
            var seen = new HashSet<(int, int, int)>();
            for (int k = 1; k < LtwTables.Towers.Count; k++)
                for (int lv = 1; lv <= 5; lv++)
                {
                    var id = RatRigs.OfLtw(k, lv);
                    Assert.IsTrue(seen.Add(id), "two kinds, one look: " + k + " level " + lv);
                    Assert.Greater(RatRigs.Get(id.Item1, id.Item2, id.Item3).Base.vertexCount, 0);
                    if (lv >= 2 && lv != 3)
                        Assert.IsNotNull(RatIcons.Of(lv < 4 ? "t" + k : "t" + k + "_" + (lv - 4), false), "a button for " + k + " level " + lv);
                }
            seen.Clear();
            for (int k = TltwRules.KindFor(0, 0); k < TltwTables.Towers.Count; k++)
                for (int lv = 1; lv <= 5; lv++)
                {
                    Assert.IsTrue(seen.Add(RatRigs.OfTltw(k, lv)), "team: two kinds, one look: " + k + " level " + lv);
                    Assert.IsNotNull(RatIcons.Of(lv < 4 ? "t" + k : "t" + k + "_" + (lv - 4), true), "team: a button for " + k);
                }
            for (int c = 0; c < Races.N; c++)
                Assert.IsNotNull(RatIcons.CrewOf(c), "crew " + c + "'s picture");
        }

        [Test]
        public void ALevelMoreIsBigger()
        {
            for (int c = 0; c < 5; c++)
                for (int s = 0; s < 5; s++)
                {
                    float was = 0f;
                    for (int lv = 1; lv <= 3; lv++)
                    {
                        var l = RatRigs.Get(c, s, lv);
                        float v = l.Base.bounds.size.x * l.Base.bounds.size.z + l.Top;
                        Assert.Greater(v, was, "crew " + c + " slot " + s + " level " + lv);
                        was = v;
                    }
                }
        }

        [Test]
        public void EveryAnimalHasAModelAndFlyersFly()
        {
            Assert.AreEqual(LtwTables.Creeps.Length, RatVermin.Ltw.Length);
            Assert.AreEqual(TltwTables.Creeps.Length, RatVermin.Tltw.Length);
            for (int k = 0; k < RatVermin.Ltw.Length; k++)
            {
                Assert.AreEqual(LtwTables.Creeps[k].Fly, RatVermin.Get(RatVermin.Ltw[k]).Air > 0f, LtwTables.Creeps[k].Name);
                Assert.IsNotNull(RatIcons.Of("c" + k, false), LtwTables.Creeps[k].Name);
            }
            for (int k = 0; k < RatVermin.Tltw.Length; k++)
            {
                Assert.AreEqual(TltwTables.Creeps[k].Air, RatVermin.Get(RatVermin.Tltw[k]).Air > 0f, TltwTables.Creeps[k].Name);
                Assert.IsNotNull(RatIcons.Of("c" + k, true), TltwTables.Creeps[k].Name);
            }
        }

        /// <summary>Packets every 0.1 s, up to 30 ms early or late, places rounded as on the wire; 120 pictures a second: no step more than a third
        /// off the pace, none backwards.</summary>
        [TestCase(0.1, 2.6, 100.0), TestCase(0.125, 1.0, 20.0)]
        public void TheyWalkEvenly(double step, double speed, double round)
        {
            var root = new GameObject("rats").transform;
            var rats = new RatPests(root, step, 1.0f, 1f);
            var rnd = new System.Random(7);
            double t = 0.0;
            int sent = 0;
            double next = 0.0;
            float last = float.NaN;
            double lo = 1e9, hi = -1e9;
            for (int f = 0; f < 120 * 8; f++)
            {
                t += 1.0 / 120.0;
                if (t >= next)
                {
                    double z = System.Math.Round(sent * step * speed * round) / round;
                    rats.Packet();
                    rats.Say(1, "rat", 0, new Vec3(0, 0, (float)z), 1f, false, false);
                    sent++;
                    next = sent * step + (rnd.NextDouble() - 0.5) * 0.06;
                }
                rats.Frame(1f / 120f);
                float at = rats.At(1)?.ToGd().Z ?? 0f;
                if (t > 1.5)
                {
                    double v = (at - last) * 120.0 / speed;
                    lo = System.Math.Min(lo, v);
                    hi = System.Math.Max(hi, v);
                }
                last = at;
            }
            Object.DestroyImmediate(root.gameObject);
            Assert.Greater(lo, 0.66, "never stops or steps back (slowest " + lo + ", fastest " + hi + " of its pace)");
            Assert.Less(hi, 1.34, "never jumps (slowest " + lo + ", fastest " + hi + " of its pace)");
        }

        /// <summary>A corner without a normal is lit like a lamp for a frame here and there: a white flash. None, in any model.</summary>
        [Test]
        public void EveryCornerHasANormal()
        {
            void Check(Mesh? m)
            {
                if (m == null)
                    return;
                foreach (var n in m.normals)
                    Assert.AreEqual(1f, n.magnitude, 0.01f, m.name);
            }
            for (int c = 0; c < 5; c++)
                for (int s = 0; s < 5; s++)
                    for (int lv = 1; lv <= 5; lv++)
                    {
                        Check(RatRigs.Get(c, s, lv).Base);
                        Check(RatRigs.Get(c, s, lv).Head);
                    }
            foreach (var l in new[] { RatVermin.Ltw, RatVermin.Tltw })
                foreach (var v in l)
                    Check(RatVermin.Get(v).Mesh);
            Check(RatRigs.Site);
            Check(RatRigs.Cones);
            Check(RatRigs.Neon(true));
            Check(RatRigs.Neon(false));
        }

        /// <summary>Who lost what stands in the list of alleys, for a few seconds, not across the picture.</summary>
        [Test]
        public void TheListShowsWhatWasLost()
        {
            var h = new TwHud();
            h.RowLives(0, 20);
            Assert.AreEqual("", h.LostSign(0));
            h.RowLives(0, 15);
            h.RowLives(0, 14);
            Assert.AreEqual("-6", h.LostSign(0));
            h.RowLives(0, 16);
            Assert.AreEqual("-6", h.LostSign(0), "winning some back doesn't take the sign away");
            h.Tick(5.0);
            Assert.AreEqual("", h.LostSign(0));
        }

        [Test]
        public void ARigTurnsToTheOneItShoots()
        {
            var root = new GameObject("rigs").transform;
            var rats = new RatPests(root, 0.1, 1.0f, 1f);
            var rig = RatRig.Put(root, Vector3.zero, (0, 1, 1), 0, 1f, "spud gun");
            rats.Packet();
            rats.Say(5, "rat", 0, new Vec3(3f, 0, 0), 1f, false, false);
            rats.Frame(0.01f);
            rig.Fired(5, rats.At(5)!.Value);
            for (int i = 0; i < 60; i++)
            {
                rats.Frame(1f / 60f);
                rig.Frame(1f / 60f, rats);
            }
            var d = rig.Muzzle;
            Assert.Greater(d.x, 0.5f, "its mouth is on the rat's side");
            Assert.Less(Mathf.Abs(d.z), 0.1f);
            Object.DestroyImmediate(root.gameObject);
        }
    }
}
