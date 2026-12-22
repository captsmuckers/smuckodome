using System.Collections;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What the kart race puts on the glass (KartRaceMode.Hud.cs): the track's name on the grid, gone before the green; the place and
    /// the laps in the corner; a countdown only once someone is home; the buttons on the grid of a player's first races; no title,
    /// no clock, no board on a pole over the kart.</summary>
    public class KartHudTests
    {
        [Test]
        public void EveryTracksNameCanBeWritten()
        {
            foreach (var id in KartRace.TrackIds)
                foreach (char c in KartTracks.Make(id)!.Title)
                    Assert.IsTrue(RaceLetters.Has(c), id + ": " + c);
            foreach (char c in "0123456789" + string.Concat(Enumerable.Range(1, 16).Select(i => KartRace.Ord(i))))
                Assert.IsTrue(RaceLetters.Has(c), c.ToString());
            Assert.Greater(RaceLetters.Width("16", 90f), RaceLetters.Width("1", 90f));
            Assert.Less(RaceLetters.Width("16", 92f) + RaceLetters.Width("th", 42f) + 42f, KartBadge.W, "the widest place fits the badge");
        }

        /// <summary>The look round the track before the green (KartRaceMode.Warm.cs): all of the lap, over the road, and done in the wait even at 60 Hz.</summary>
        [Test]
        public void EveryTrackIsLookedAtOnceBeforeTheGreen()
        {
            foreach (var id in KartRace.TrackIds)
            {
                var t = KartTracks.Make(id)!;
                var way = KartRaceMode.WarmWay(t);
                Assert.LessOrEqual(way.Count, 180, id + ": three seconds at 60 Hz");
                foreach (var p in t.Wp.Concat(t.Shortcuts.SelectMany(s => s.Pts)))
                    Assert.LessOrEqual(way.Min(w => System.Numerics.Vector2.Distance(p, new System.Numerics.Vector2(w.At.X, w.At.Z))), KartRaceMode.WarmStep + 0.1f, id);
                foreach (var w in way)
                {
                    Assert.AreEqual(t.SurfaceH(new System.Numerics.Vector2(w.At.X, w.At.Z)) + KartRaceMode.WarmEye, w.At.Y, 0.01, id);
                    Assert.Greater(System.Numerics.Vector3.Distance(w.At, w.To), 1f, id);
                }
            }
        }

        [UnityTest]
        public IEnumerator FromTheGridToTheFlag()
        {
            KartRaceMode.LabOverride = "kart_items";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            string? kept = UserSettings.Get("kart.races");
            try
            {
                UserSettings.Set("kart.races", null);
                for (int race = 0; race < 5; race++)
                {
                    using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    srv.Session.ServerLoadMode("kart");
                    var m = (KartRaceMode)srv.Session.Mode!;
                    bool named = false, hinted = false;
                    double gone = -1.0;
                    for (int i = 0; i < 60 * 8 && m.Race!.State != "race"; i++)
                    {
                        srv.Session.Tick();
                        m.ClientFrame(1.0 / 60.0);
                        named |= m.HudNow.Track == m.T!.Title && m.HudNow.In > 0.99f && m.HudNow.Out < 0.01f;
                        if (m.HudNow.Track == "" && named && gone < 0.0)
                            gone = m.Start.ToGreen ?? 0.0;
                        hinted |= m.PromptFor(null!) != "";
                        Assert.AreEqual(0, m.HudNow.Place, "no place on the grid");
                    }
                    Assert.IsTrue(named, "the track's name stood there");
                    Assert.GreaterOrEqual(gone, 0.9, "and was gone well before the green");
                    Assert.AreEqual(race < KartRaceMode.HintRaces, hinted, "race " + (race + 1) + ": the buttons");
                    for (int i = 0; i < 30; i++)
                    {
                        srv.Session.Tick();
                        m.ClientFrame(1.0 / 60.0);
                    }
                    Assert.AreEqual("", m.PromptFor(null!), "never in the race");
                    Assert.AreEqual(("", -1.0), (m.Hud().Title, m.Hud().Timer));
                    Assert.IsNull(GameObject.Find("KartDash"));
                    var h = m.HudNow;
                    Assert.IsTrue(h.Place >= 1 && h.Place <= m.Racers.Count);
                    Assert.AreEqual((0, m.RaceLaps, -1), (h.Done, h.Laps, h.Left));
                    if (race == 0)
                    {
                        // my second lap, then someone is home: the seconds, from 30 on; then I am
                        var R = m.Race!;
                        m.ByPid[1].R.Laps = 1;
                        void Frames(int n) { for (int i = 0; i < n; i++) { srv.Session.Tick(); m.ClientFrame(1.0 / 60.0); } }
                        Frames(30);
                        Assert.AreEqual(1, h.Done);
                        R.FirstFinT = R.RaceT;
                        Frames(30);
                        Assert.That(h.Left, Is.InRange(29, 30));
                        Frames(60 * 5);
                        Assert.That(h.Left, Is.InRange(24, 25));
                        R.FirstFinT = -1.0;   // (or the race is over)
                        m.ByPid[1].R.Fin = true;
                        Frames(30);
                        Assert.AreEqual((true, h.Laps, -1), (h.Home, h.Done, h.Left), "home: all the lamps, no hurry");
                        var panels = m.HudPanels();
                        CollectionAssert.AreEqual(new[] { "kart_badge", "kart_slots", "kart_lap", "kart_map", "kart_way", "kart_title" }, panels.Select(p => p.Id));
                        // my weapons, the lap, every kart on the map
                        var sc = m.ScreenNow;
                        Assert.AreEqual((2, m.RaceLaps), (sc.Lap, sc.Laps));
                        Assert.AreEqual(m.Racers.Count, sc.Karts.Count, "every kart is on the map");
                        Assert.AreEqual(1, sc.Karts.Count(k => k.Me));
                        var me = m.ByPid[1].R;
                        foreach (var slot in me.Slots)
                            slot.Clear();
                        Assert.IsTrue(R.Give(me, "minigun", 40) && R.Give(me, "mines", 3));
                        Frames(5);
                        Assert.AreEqual(("minigun", 40, "mines", 3), (sc.Item[0], sc.Ammo[0], sc.Item[1], sc.Ammo[1]));
                        // F9: the Bat Phone, only with the playtest's keys; both hands full: instead of the second weapon
                        bool keys = KartRaceMode.TuneKeys;
                        KartRaceMode.TuneKeys = false;
                        Assert.IsFalse(m.PhoneKey());
                        KartRaceMode.TuneKeys = true;
                        m.ByPid[1].R.Fin = false;
                        Assert.IsTrue(m.PhoneKey());
                        Assert.IsFalse(m.PhoneKey(), "one at a time");
                        KartRaceMode.TuneKeys = keys;
                        Frames(5);
                        Assert.AreEqual(("minigun", KartRace.Phone), (sc.Item[0], sc.Item[1]));
                        foreach (var it in KartRace.ItemTable)
                            Assert.IsNotNull(SmuckoDome.Modes.Kart.Items.KartWeaponIcons.Of(it.Id), it.Id + " has a picture");
                        var map = new KartMap();
                        foreach (var id in KartRace.TrackIds)
                        {
                            var t = KartTracks.Make(id)!;
                            map.Set(new KartScreenModel { Track = t });
                            for (double q = 0.0; q < t.LapLen; q += 5.0)
                            {
                                var o = map.On(t.AtLap(q));
                                Assert.IsTrue(o.x >= 0f && o.y >= 0f && o.x <= KartMap.W && o.y <= KartMap.H, id + " fits the map at " + q);
                            }
                        }
                        var badge = (KartBadge)panels[0].Make();
                        panels[0].Paint!(badge);
                        Assert.AreEqual(h.Place, badge.Shown.Place);
                    }
                    yield return null;
                }
            }
            finally
            {
                UserSettings.Set("kart.races", kept);
                KartRaceMode.LabOverride = "";
            }
        }
    }
}
