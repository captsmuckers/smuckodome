using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-LW-38 (part), lunch_ui.gd 2112-2286: the world effects from the relays. shot_sfx (towers fire, toys pew, slow
    /// ones whoosh mid-air), and on the host's window: a shot flies for its time and leaves a trail, a zone lasts its
    /// time, your coins pop (+$N; a last hit with the coin sound).
    /// </summary>
    public class LunchWorldFxTests
    {
        [Test]
        public void ShotSounds()
        {
            string S(string kind, double dur) => string.Join(" ", LunchWorldFx.ShotSfx(kind, dur).ConvertAll(x => x.Ev + "@" + x.Pitch + "/" + x.Along));
            Assert.AreEqual("lw_tower_dart@1/0", S("dart", 0.6), "a tower dart: its fire sound, no whoosh");
            Assert.AreEqual("lw_tower_water@1/0", S("water", 1.0));
            Assert.AreEqual("lw_toy_shot@1/0", S("brick", 0.2), "a toy's brick: a pew, too quick to whoosh");
            Assert.AreEqual("lw_toy_shot@0.8/0 lw_flight@0.9/0.5", S("glue", 0.5), "glue: a lower pew, and a whoosh halfway");
            Assert.AreEqual("lw_flight@1.2/0.5", S("pea", 0.35), "a slow pea whooshes, higher");
            Assert.AreEqual("", S("pea", 0.34), "a quick one doesn't");
            Assert.AreEqual("", S("zap", 2.0), "zaps never whoosh");
            Assert.AreEqual("lw_flight@0.9/0.5", S("rock", 0.8));
        }

        /// <summary>lunch_ui.gd 861-873 _ping's spot: the camera ray to the ground when looking down; 20 m ahead on the flat
        /// otherwise; never more than 60 m from you.</summary>
        [Test]
        public void PingSpot()
        {
            var me = new Vec3(10, 1, 10);
            // looking down at 45 degrees from 4 m up, behind you: the ray meets the ground 4 m ahead of the camera
            var cam = new Vec3(10, 4, 14);
            var down = Vec3.Normalize(new Vec3(0, -1, -1));
            var s = LunchWorldFx.PingSpot(me, cam, down);
            Assert.AreEqual(10f, s.X, 1e-4f);
            Assert.AreEqual(0f, s.Y);
            Assert.AreEqual(10f, s.Z, 1e-4f, "4 m from the camera = right at your feet here");
            // level: 20 m ahead of you on the flat
            var lvl = LunchWorldFx.PingSpot(me, cam, new Vec3(1, 0, 0));
            Assert.AreEqual(30f, lvl.X, 1e-4f);
            Assert.AreEqual(10f, lvl.Z, 1e-4f);
            // nearly level but down: far away, clamped to 60 m
            var far = LunchWorldFx.PingSpot(me, new Vec3(10, 4, 10), Vec3.Normalize(new Vec3(0, -0.03f, -1)));
            Assert.AreEqual(60f, new Vec3(far.X - me.X, 0, far.Z - me.Z).Length(), 1e-3f);
            // looking up a little (above -0.02): the flat 20 m, not the ray
            var up = LunchWorldFx.PingSpot(me, cam, Vec3.Normalize(new Vec3(0, -0.01f, -1)));
            Assert.AreEqual(-10f, up.Z, 1e-3f);
        }

        [UnityTest]
        public IEnumerator ShotsZonesCoins()
        {
            using var srv = SessionPeer.Server(LabPort.At(12), dedicated: false, modes: new ModeRegistry());
            var gs = srv.Session;
            gs.ServerLoadMode("lunch");
            yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode lm && lm.WorldFx != null && gs.PlayersByPeer.ContainsKey(1), 20, "the host's window");
            var m = (LunchWarsMode)gs.Mode!;
            var w = m.WorldFx!;
            var E = (ILunchEngine)m;
            var me = gs.PlayersByPeer[1].Position;
            int sparks0 = m.Feel!.SparksLive;
            E.ShotFx(me, me + new Vec3(0, 0, -10f), 0.5, "juice");
            E.ZoneFx(me, 2.0, 0.4, "glue");
            E.CoinFx(1, me, 35, true);
            E.CoinFx(-900, me, 5, false);   // (a bot's coins: not on your screen)
            Assert.AreEqual(1, w.ShotsLive);
            Assert.AreEqual(1, w.ZonesLive);
            Assert.AreEqual(1, w.CoinsLive);
            Assert.AreEqual("+$35", w.LastCoin);
            CollectionAssert.AreEqual(new[] { "lw_flight", "slot_coins" }, w.Sounds, "the juice's whoosh, the last hit's coins");
            yield return null;
            yield return null;
            Assert.Greater(m.Feel.SparksLive, sparks0, "the shot leaves a trail");
            yield return new WaitForSecondsRealtime(0.7f);
            w.Tick(0.7);
            Assert.AreEqual(0, w.ShotsLive, "the shot landed");
            Assert.AreEqual(0, w.ZonesLive, "the zone's time is up");
            Assert.AreEqual(1, w.CoinsLive, "the coin still rising");
            w.Tick(1.0);
            Assert.AreEqual(0, w.CoinsLive, "and gone after 1.6 s");
            // a ping on your team: a beam and a ring for 4 s, GO's clink
            w.Sounds.Clear();
            E.ShowPingLocal(0, me, 1);
            Assert.AreEqual(1, w.PingsLive);
            CollectionAssert.AreEqual(new[] { "clink" }, w.Sounds);
            yield return new WaitForSecondsRealtime(4.1f);
            w.Tick(0.0);
            Assert.AreEqual(0, w.PingsLive, "gone after 4 s");
        }
    }
}
