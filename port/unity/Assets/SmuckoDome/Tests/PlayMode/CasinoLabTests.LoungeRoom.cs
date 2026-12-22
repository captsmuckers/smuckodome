using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE LOUNGE, LILITH'S own room (2026-12-20, port only): its zone counts as the casino (Core's zones are Godot's
    /// three rooms), its music is its own set with its own jukebox, every stool's drink lands in reach, and its mirror never
    /// shows the vampire.</summary>
    public partial class CasinoLabTests
    {
        /// <summary>The lounge's playlist: "Just As Soon" first, then the rest of the owner's shortlist, then the ska (Blue Ska
        /// from the menu's set last); every line is credited (CC BY).</summary>
        [Test]
        public void LoungePlaylist()
        {
            var pl = AudioSystem.Playlist(LoungeTable.LoungeMusic);
            Assert.That(pl, Is.EqualTo(new[] { "Just_As_Soon", "Night_on_the_Docks_Sax", "Mystery_Sax", "I_Knew_a_Guy", "Covert_Affair", "Sunday_Dub", "Slow_Ska_Game_Loop", "Blue_Ska" }));
            Assert.That(AudioSystem.Ordered, Does.Contain(LoungeTable.LoungeMusic), "the jukebox's order, not a shuffle");
            foreach (var r in AudioSystem.MusicTracks())
                if (r.Sets.Contains(LoungeTable.LoungeMusic))
                {
                    Assert.That(r.Author, Does.Contain("Kevin MacLeod"), r.File);
                    Assert.That(r.Licence, Is.EqualTo("CC BY 4.0"), r.File);
                    Assert.That(r.Url, Does.StartWith("https://incompetech.com"), r.File);
                }
        }

        /// <summary>The mirror's culling: everything the game camera draws and my own body, never the vampire's layer (her body
        /// and Earl's stand-in are put there), nor UI.</summary>
        [Test]
        public void LoungeMirrorHidesTheVampire()
        {
            int mask = PlanarMirror.MaskFor(~0);
            Assert.AreEqual(0, mask & (1 << PlanarMirror.HiddenLayer), "no vampire in the glass");
            Assert.AreNotEqual(0, mask & 1, "the room (Default)");
            Assert.AreNotEqual(0, mask & (1 << 20), "my own body, even when my machine camera hides it");
            Assert.AreEqual(0, mask & (1 << 5), "no UI");
            Assert.AreEqual(0, PlanarMirror.MaskFor(1 << PlanarMirror.HiddenLayer) & (1 << PlanarMirror.HiddenLayer));
        }

        /// <summary>The lounge has three mirrors: no more than two reflect in one frame (the biggest in view), a small one only from near,
        /// none from behind.</summary>
        [UnityTest]
        public IEnumerator LoungeMirrorsTwoAtMost()
        {
            var made = new List<UnityEngine.GameObject>();
            bool was = PlanarMirror.Active;
            try
            {
                var cg = new UnityEngine.GameObject("eye") { tag = "MainCamera" };
                made.Add(cg);
                cg.AddComponent<UnityEngine.Camera>();
                cg.transform.position = new UnityEngine.Vector3(500f, 0f, 0f);
                var ms = new List<PlanarMirror>();
                foreach (var (x, z) in new[] { (-2f, 6f), (0f, 5f), (2f, 7f) })
                {
                    var q = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Quad);   // (its glass faces -Z: the eye)
                    q.transform.position = new UnityEngine.Vector3(500f + x, 0f, z);
                    made.Add(q);
                    var pm = q.AddComponent<PlanarMirror>();
                    pm.Range = 8f;
                    ms.Add(pm);
                }
                PlanarMirror.Active = true;
                yield return null;
                yield return null;
                PlanarMirror.Active = true;
                yield return null;
                Assert.AreEqual(new[] { true, true, false }, ms.ConvertAll(m => m.Reflecting).ToArray(), "the two nearest");
                cg.transform.position += new UnityEngine.Vector3(0, 0, -3f);
                yield return null;
                yield return null;
                Assert.AreEqual(new[] { false, true, false }, ms.ConvertAll(m => m.Reflecting).ToArray(), "8 m at most");
                cg.transform.SetPositionAndRotation(new UnityEngine.Vector3(500f, 0f, 12f), UnityEngine.Quaternion.Euler(0, 180f, 0));
                yield return null;
                yield return null;
                Assert.IsFalse(ms.Exists(m => m.Reflecting), "none from behind");
            }
            finally
            {
                PlanarMirror.Active = was;
                foreach (var g in made)
                    UnityEngine.Object.Destroy(g);
            }
        }

        /// <summary>Her lane (2026-12-20: a narrower counter, drinks in her natural reach): 0.55-0.65 m in front of her feet, on the
        /// counter's top with a glass's room either side, and from every stool the mark is in a seated player's reach.</summary>
        [Test]
        public void LoungeLaneInReach()
        {
            float her = CasinoRoom.LilithX - BarTable.LaneX;
            Assert.That(her, Is.InRange(0.55f, 0.65f), "from her feet");
            float topFront = CasinoRoom.BarX - (CasinoRoom.BarD + 0.2f) * 0.5f, topBack = CasinoRoom.BarX + (CasinoRoom.BarD + 0.2f) * 0.5f;
            Assert.That(BarTable.LaneX - 0.13f, Is.GreaterThan(topFront), "the widest glass stays on the top (front)");
            Assert.That(BarTable.LaneX + 0.13f, Is.LessThan(topBack + 0.02f), "and at the back");
            Assert.AreEqual(5, LoungeTable.StoolZ.Length, "5 stools");
            for (int i = 0; i < 5; i++)
            {
                var s = LoungeTable.Seats()[i];
                float lo = CasinoRoom.BarZ0 + 0.3f, hi = CasinoRoom.BarZ1 - 0.3f;
                var (tz, dir, spot) = BarTable.FreeSlide(Math.Clamp(s.At.Z, lo, hi), BarTable.StationAt("glasses").Z, new List<float>(), lo, hi);
                float d = new System.Numerics.Vector2(BarTable.LaneX - s.At.X, tz - s.At.Z).Length();
                Assert.That(d, Is.LessThan(1.35f), "stool " + i + ": the drink stops in reach");
                Assert.That(spot, Is.InRange(BarTable.SpotZ0 - 1e-4f, BarTable.SpotZ1 + 1e-4f), "stool " + i + ": she releases it from her aisle");
                Assert.That(BarTable.InAisle(BarTable.SpotX, spot), "stool " + i);
            }
        }

        /// <summary>casino_lounge_room: the lounge is in the casino (Unity's InCasino; Core's Inside is Godot's three rooms) and its
        /// own zone; its music is the lounge's set; its jukebox moves the lounge's song on for the room (the client keeps the
        /// server's song); and from each of LILITH'S five stools an order (water) is made, slid and stops within reach.</summary>
        [UnityTest]
        public IEnumerator LoungeRoom() => Run("casino_lounge_room", 170, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var Lo = c.Lounge;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.WildChance = 0f;
                y.Respawn(me, L.At(new Vec3(19.0f, 1.0f, 2.0f)));
            }
            else if (lab.At(1.2))
            {
                var p = me.Position;
                m["zones"] = new List<object?> { CasinoRoom.InCasino(p), CasinoRoom.InLounge(p), L.Inside(p), c.IsInside(me) };
                m["music_lounge"] = SmuckoDome.App.ClientUi.MusicInLounge(gs) && SmuckoDome.App.ClientUi.MusicInCasino(gs);
                m["requested"] = AudioSystem.Requested;
                var floor = L.At(new Vec3(0, 1.0f, 4.0f));
                m["floor_not_lounge"] = CasinoRoom.InCasino(floor) && !CasinoRoom.InLounge(floor);
                y.Respawn(me, L.At(LoungeTable.Juke2 + new Vec3(1.2f, 1.0f, 0)));
            }
            else if (lab.At(1.8))
            {
                c.Btn.LabResetRate(1);
                c.Btn.Enter(1, "lounge", "j1", true);
            }
            else if (lab.At(2.6))
            {
                m["juke2"] = new List<object?> { (long)Lo.LoungeSongs, (long)Lo.LoungeSong, (long)AudioSystem.SongOf(LoungeTable.LoungeMusic), (long)Lo.Songs };
                c.Btn.LabResetRate(1);
                c.Btn.Enter(1, "lounge", "j1", true);   // (too soon: nothing)
                m["_stool"] = 0;
                m["_ph"] = 0;
                m["_t0"] = lab.T;
            }
            else if (lab.T > 2.6 && m.ContainsKey("_stool") && !m.ContainsKey("reach"))
            {
                int i = (int)m["_stool"]!, ph = (int)m["_ph"]!;
                double since = lab.T - (double)m["_t0"]!;
                if (ph == 0)
                {
                    if (i == 0)
                        m["juke2_soon"] = (long)Lo.LoungeSongs;
                    bar.LabClearOrders();
                    foreach (var id in new List<int>(bar.Mugs.Keys()))
                        bar.LabDrop(id);
                    y.Respawn(me, Lo.StandSpot(i)!.Value);
                    m["_ph"] = 1;
                    m["_t0"] = lab.T;
                }
                else if (ph == 1 && since > 0.3)
                {
                    m["sat" + i] = Lo.SitDown(me, i);
                    m["_served0"] = bar.Served;
                    m["order" + i] = bar.Order(1, BarMenu.ById("water"));
                    m["_ph"] = 2;
                    m["_t0"] = lab.T;
                }
                else if (ph == 2 && (bar.MakingNow == null && bar.Served > (int)m["_served0"]! && since > 1.5 || since > 30.0))
                {
                    IEntity? best = null;
                    foreach (var kv in bar.Mugs)
                        if (kv.Value.By == 1 && gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                            best = e;
                    var flat = best != null ? new System.Numerics.Vector2(best.Position.X - me.Position.X, best.Position.Z - me.Position.Z).Length() : -1f;
                    bool onTop = best != null && best.Position.Y > L.C.Y + CasinoRoom.BarH - 0.1f;
                    m["d" + i] = Math.Round((double)flat, 2);
                    if (best == null || flat > 1.5f || !onTop)
                        m["fail_reach" + i] = (best == null ? "no drink" : "d " + flat.ToString("0.00") + " y " + (best.Position.Y - L.C.Y).ToString("0.00"));
                    c.Stand(me);
                    m["_ph"] = 0;
                    m["_stool"] = i + 1;
                    if (i + 1 >= LoungeTable.StoolZ.Length)
                    {
                        var ds = new List<object?>();
                        for (int k = 0; k < LoungeTable.StoolZ.Length; k++)
                            ds.Add(m["d" + k]);
                        m["reach"] = ds;
                        bool fails = false;
                        foreach (var k in m.Keys)
                            fails |= k.StartsWith("fail", StringComparison.Ordinal);
                        var z = (List<object?>)m["zones"]!;
                        var j = (List<object?>)m["juke2"]!;
                        string req = (string)m["requested"]!;
                        lab.Ok = !fails && (bool)z[0]! && (bool)z[1]! && !(bool)z[2]! && (bool)z[3]! && (bool)m["music_lounge"]! && (req == "" || req == "lounge")
                            && (bool)m["floor_not_lounge"]! && (long)j[0]! == 1 && (long)j[1]! == 1 && (long)j[2]! == 1 && (long)j[3]! == 0 && (long)m["juke2_soon"]! == 1;
                        lab.Done = true;
                    }
                }
            }
        }, "port only: zones [in casino, in lounge, not Core's Inside, IsInside], music_lounge, requested lounge (or \"\" with no client UI), floor_not_lounge, juke2 [1 song, song 1, the client's 1, the casino's 0], juke2_soon 1 (a second press too soon does nothing), reach from all 5 stools < 1.5 m on the counter, ok", prebuilt: true);
    }
}
