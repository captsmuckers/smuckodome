using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Bots;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Elevator;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Elevator bots hold still until GO (playtest 2026-12-17: they walked off and were OUT before the round
    /// began). In the pre-match screen the server doesn't drive --bot clients; each runs ElevatorMode.BotInput on its own
    /// copy of the mode, where nobody is a rider, and used to fall back to Bots.Wander. People still walk freely.
    /// LabPort +19 (the Elevator labs' port).</summary>
    public class ElevatorBotHoldTests
    {
        [UnityTest]
        public IEnumerator BotsHoldStillUntilGo()
        {
            PrematchNode.Played.Clear();
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.PrematchOn = true;
            gs.ServerLoadMode("elevator");
            Assert.AreEqual("intro", gs.State, "the pre-match screen is up");
            var m = (ElevatorMode)gs.Mode!;
            var me = (PlayerBody)gs.PlayersByPeer[1];
            Assert.IsTrue(m.Rl.Alive.Has(1), "a rider");

            // a --bot client's own copy has no riders: it still holds (was: null, so Bots.Wander walked it off)
            m.Rl.Alive.Remove(1);
            var held = m.BotInput(1, 2.0);
            m.Rl.Alive[1] = true;
            Assert.IsTrue(held.HasValue, "an input, not Wander's");
            Assert.AreEqual(Vector2.zero, new Vector2(held!.Value.Move.X, held.Value.Move.Y), "no move");
            Assert.AreEqual(0, (int)held.Value.Held, "no buttons");

            // the host plays as a --bot client does (AppEntry: the mode's BotInput, else Bots.Wander) through 6 s of the screen
            gs.LocalBot = (pid, t) => m.BotInput(pid, t) ?? BotRules.Wander(pid, t);
            yield return null;
            var start = me.Position;
            for (int k = 0; k < 6 * 60; k++)
            {
                gs.Tick();
                if (k % 120 == 0)
                    yield return null;
            }
            Assert.AreEqual("intro", gs.State);
            float moved = new Vector2(me.Position.X - start.X, me.Position.Z - start.Z).magnitude;
            Debug.Log("PCLAB elev_bot_hold moved=" + moved.ToString("F2") + " eliminated=" + me.Eliminated);
            Assert.Less(moved, 0.3f, "stood still on its spot");
            Assert.IsFalse(me.Eliminated, "not OUT before GO");
            Assert.IsTrue(m.Rl.Alive.Has(1));

            // GO: the round begins and the bot rides as before
            gs.PrematchN!.Ask(1, "ready");
            int n = 0;
            while (gs.State != "play" && n < 10 * 60)
            {
                gs.Tick();
                if (++n % 120 == 0)
                    yield return null;
            }
            Assert.AreEqual("play", gs.State, "the match starts");
            for (int k = 0; k < 30; k++)
                gs.Tick();
            Assert.IsTrue(m.Rl.Begun, "the round began");
            Assert.IsTrue(m.Rl.Alive.Has(1), "still riding at GO");
        }
    }
}
