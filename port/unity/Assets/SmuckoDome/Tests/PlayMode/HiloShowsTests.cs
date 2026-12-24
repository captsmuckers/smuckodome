using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Gd;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Hi-Lo says nothing about the next card before it has turned: not the display, not the odds on the buttons, not which of them are lit; right or wrong.</summary>
    public class HiloShowsTests
    {
        static GdDict<string, object?> St(bool on, double mult, long step, long card, double prod, string last, params long[] hist)
        {
            var l = new List<object?>();
            foreach (long c in hist)
                l.Add(c);
            var d = new GdDict<string, object?> { ["own"] = 1L, ["nm"] = "me", ["on"] = on, ["bet"] = 25L, ["mult"] = mult, ["step"] = step };
            if (on)
                (d["card"], d["prod"], d["last"], d["hist"]) = (card, prod, last, l);
            return d;
        }

        [UnityTest]
        public IEnumerator TheNumberWaitsForTheCard([Values(true, false)] bool right)
        {
            using var srv = SessionPeer.Server(LabPort.At(17), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 600 && !(gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1)); i++)
            {
                gs.Tick();
                yield return null;
            }
            var y = (LobbyMode)gs.Mode!;
            y.Area.Keep = true;
            var c = y.Area.Make();
            var h = (HiloTable)c.Tables["hilo"];
            var clock = typeof(CasinoButtons).GetField("_cl", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;   // (the screen's own clock: nothing ticks it here)
            void Run(double s)
            {
                for (int i = 0; i < s * 60; i++)
                {
                    clock.SetValue(c.Btn, c.Btn.ClientClock + 1.0 / 60.0);
                    h.ClientTick(1.0 / 60.0);
                }
            }
            h.OnMsg("_c_st", new List<object?> { St(true, 1.0, 0, 3, 1.0, "deal", 3) });   // (a 5)
            Run(1.0);
            string led = h.LedText, hi = h.Odds(true);
            Assert.IsFalse(h.Turning, "the first card is just there");
            StringAssert.Contains("×1.00", led);
            Assert.AreNotEqual("", hi);
            bool cash = h.ButtonLit("cash"), play = h.ButtonLit("play");
            // the next card: a queen (right), or a 2 (wrong, and the round is over at once)
            h.OnMsg("_c_st", new List<object?> { right ? St(true, 1.425, 1, 10, 1.5, "right", 3, 10) : St(true, 1.0, 0, 0, 1.0, "wrong", 3, 0) });
            if (!right)
            {
                h.OnMsg("_c_end", new List<object?> { "bust", 0L, 1.0 });
                h.OnMsg("_c_st", new List<object?> { St(false, 1.0, 0, -1, 1.0, "") });
            }
            for (double t = 0; t < HiloTable.TurnTime - 0.05; t += 1.0 / 60.0)
            {
                Assert.AreEqual(led, h.LedText, "the display keeps still at " + t);
                Assert.AreEqual("", h.Odds(true) + h.Odds(false), "no odds of a card nobody has seen");
                Assert.AreEqual(cash, h.ButtonLit("cash"));
                Assert.AreEqual(play, h.ButtonLit("play"), "and DEAL doesn't say it's over");
                Run(1.0 / 60.0);
            }
            Run(0.12);
            Assert.IsFalse(h.Turning);
            if (right)
            {
                StringAssert.Contains("×1.4", h.LedText);
                Assert.AreNotEqual("", h.Odds(true));
                Assert.IsTrue(h.ButtonLit("cash"));
            }
            else
            {
                StringAssert.Contains("BUSTED", h.LedText);
                Assert.IsTrue(h.ButtonLit("play"));
            }
        }
    }
}
