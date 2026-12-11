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
        }
    }
}
