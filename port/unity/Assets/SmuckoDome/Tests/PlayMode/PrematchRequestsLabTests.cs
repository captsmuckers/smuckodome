using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-S-FW-07: the pre-match requests over Core PrematchClock + SettingsStore (PrematchNode), ported from
    /// prematch_lab.gd _force_lab (:218-237), _off_lab (:238-255, practice off: the slice's setting) and _afk_lab
    /// (:391-435). Not yet: _away_lab (the AWAY team-plan reload) and _pv_settle_lab (practice running).</summary>
    public class PrematchRequestsLabTests
    {
        sealed class Lab : IDisposable
        {
            public SessionPeer Srv = null!;
            public PrematchNode Pg = null!;
            public double Clock;
            public GameSession Gs => Srv.Session;
            public void Tick(double secs = 1.0 / 60.0) { for (double t = 0; t < secs - 1e-9; t += 1.0 / 60.0) { Gs.Tick(); Clock += 1.0 / 60.0; } }
            public bool Until(Func<bool> c, double max = 30) { for (int i = 0; i < max * 60; i++) { if (c()) return true; Tick(); } return c(); }
            public void Dispose() => Srv.Dispose();
        }

        static Lab Open(ushort port, int standIns)
        {
            PrematchNode.Played.Clear();
            MemorySettings.Process.Clear();
            var lab = new Lab { Srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry()) };
            lab.Srv.Manual = true;
            lab.Gs.PrematchOn = true;
            var players = (GdDict<int, RosterEntry>)lab.Gs.Roster.Players;
            for (int k = 0; k < standIns; k++)   // prematch_lab.gd:68-70 _stand_ins
                players[901 + k] = new RosterEntry { Name = "Stand" + k };
            lab.Gs.ServerLoadMode("sprinkler_jump");
            lab.Pg = lab.Gs.PrematchN!;
            Assert.AreEqual("intro", lab.Gs.State, "on the screen");
            return lab;
        }

        static void Report(string name, Dictionary<string, object?> log, bool ok)
        {
            var parts = new List<string>();
            foreach (var kv in log)
                parts.Add(kv.Key + "=" + (kv.Value is System.Collections.IEnumerable e && !(kv.Value is string) ? "[" + string.Join(",", System.Linq.Enumerable.Cast<object>(e)) + "]" : kv.Value));
            Debug.Log("PCLAB " + name + ": " + (ok ? "PASS " : "FAIL ") + string.Join(" ", parts));
            Assert.IsTrue(ok, name + ": " + string.Join(" ", parts));
        }

        /// <summary>_force_lab: a guest's START does nothing; the host's START is a countdown that a guest un-readying
        /// doesn't stop; the match 5 s later ("host"), nobody AWAY, no practice.</summary>
        [UnityTest]
        public IEnumerator PrematchForce()
        {
            using var lab = Open(7864, 3);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            lab.Tick(1.0);
            pg.Ask(901, "start");
            log["guest_start"] = pg.Clock.GoT;
            pg.Ask(901, "ready");
            pg.Ask(1, "start");
            log["host_start"] = pg.Clock.GoWhy;
            pg.Ask(901, "ready");   // un-ready: a host countdown goes on
            log["kept"] = pg.Clock.GoT > 0.0;
            double mark = lab.Clock;
            lab.Until(() => lab.Gs.State == "play");
            log["after"] = Math.Round(lab.Clock - mark, 1);
            log["how"] = pg.Clock.How;
            log["away"] = pg.Clock.Away.Keys();
            yield return null;
            Report("prematch_force", log, (double)log["guest_start"]! < 0.0 && (string)log["host_start"]! == "host" && (bool)log["kept"]!
                && pg.Clock.How == "host" && (double)log["after"]! >= 4.5 && (double)log["after"]! <= 5.6 && !pg.Clock.Practicing && pg.Clock.Away.IsEmpty);
        }

        /// <summary>_off_lab: practice switched off (prematch_off; the slice's default): practice votes open nothing,
        /// the host's START plays the match.</summary>
        [UnityTest]
        public IEnumerator PrematchOff()
        {
            using var lab = Open(7865, 3);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            lab.Tick(1.0);
            foreach (int pid in new[] { 901, 902, 903 })
                pg.Ask(pid, "practice");
            pg.Ask(1, "practice");
            log["vote"] = pg.Clock.PvT;
            log["practice_in"] = pg.Clock.PracInT;
            pg.Ask(1, "start");
            lab.Until(() => lab.Gs.State == "play");
            log["how"] = pg.Clock.How;
            yield return null;
            Report("prematch_off", log, pg.Clock.PvT < 0.0 && (double)log["vote"]! < 0.0 && (double)log["practice_in"]! < 0.0 && !pg.Clock.Practicing && pg.Clock.How == "host");
        }

        /// <summary>_afk_lab (:391-430, the settings part): a guest's set: is refused and becomes a suggestion (one, with a
        /// 10 s cooldown); after the host is away 46 s a guest is offered the host's seat, takes over, changes settings
        /// (no 30 s top-up for the acting host), can't RESET.</summary>
        [UnityTest]
        public IEnumerator PrematchAfk()
        {
            using var lab = Open(7866, 1);
            var pg = lab.Pg;
            var c = pg.Clock;
            var vals = pg.Store.Values;
            var log = new Dictionary<string, object?>();
            lab.Tick(0.5);
            pg.Ask(901, "take_over");   // no offer yet: nothing
            log["early_take"] = c.ActingHost;
            pg.Ask(901, "set:bots:off");
            log["guest_refused"] = Convert.ToString(vals.Get("bots", null)) == "yard";
            log["suggest"] = c.Suggestions.Count == 1 && c.Suggestions[0].Row == "bots";
            log["no_offer_yet"] = !c.Take.Has(901);
            pg.Ask(901, "suggest:bots:on");   // (10 s cooldown: dropped)
            log["cooldown"] = c.Suggestions.Count == 1 && Convert.ToString(c.Suggestions[0].Value) == "off";
            c.HostIdle = PrematchClock.Afk + 1.0;   // (the host has been away 46 s)
            pg.Ask(901, "set:bots:off");
            log["offer"] = c.Take.Has(901);
            pg.Ask(901, "take_over");
            log["acting"] = c.ActingHost == 901 && c.Editor(901);
            pg.Ask(901, "set:bots:off");
            log["acting_set"] = Convert.ToString(vals.Get("bots", null)) == "off";
            c.T = 10.0;
            pg.Ask(901, "set:bots:on");   // the acting host's change: no 30 s top-up
            log["acting_no_topup"] = Convert.ToString(vals.Get("bots", null)) == "on" && c.T < 11.0;
            pg.Ask(901, "set:bots:off");
            pg.Ask(901, "reset");   // RESET (forgets the remembered settings): the host only
            log["acting_no_reset"] = Convert.ToString(vals.Get("bots", null)) == "off";
            yield return null;
            bool ok = (int)log["early_take"]! == 0;
            foreach (var k in new[] { "guest_refused", "suggest", "no_offer_yet", "cooldown", "offer", "acting", "acting_set", "acting_no_topup", "acting_no_reset" })
                ok = ok && (bool)log[k]!;
            Report("prematch_afk", log, ok);
        }
    }
}
