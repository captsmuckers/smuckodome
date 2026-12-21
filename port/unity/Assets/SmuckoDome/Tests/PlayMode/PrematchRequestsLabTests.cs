using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-S-FW-07: the pre-match requests over Core PrematchClock + SettingsStore (PrematchNode), ported from
    /// prematch_lab.gd _force_lab (:218-237), _off_lab (:238-255, practice off: the slice's setting) and _afk_lab
    /// (:391-435) and _away_lab (:585-608, the AWAY team-plan reload).</summary>
    public class PrematchRequestsLabTests
    {
        public sealed class Lab : IDisposable
        {
            public SessionPeer Srv = null!;
            public PrematchNode Pg = null!;
            public double Clock;
            public GameSession Gs => Srv.Session;
            public void Tick(double secs = 1.0 / 60.0) { for (double t = 0; t < secs - 1e-9; t += 1.0 / 60.0) { Gs.Tick(); Clock += 1.0 / 60.0; } }
            public bool Until(Func<bool> c, double max = 30) { for (int i = 0; i < max * 60; i++) { if (c()) return true; Tick(); } return c(); }
            public void Dispose() => Srv.Dispose();
        }

        /// <summary>The build's modes, with one mode's META type swapped (a game with sides for the AWAY lab: Godot's runs
        /// in tug, not ported yet).</summary>
        public sealed class TypedRegistry : SmuckoDome.Game.Modes.IModeRegistry
        {
            readonly ModeRegistry _r = new ModeRegistry();
            readonly string _id, _type;
            public TypedRegistry(string id, string type) { _id = id; _type = type; }
            public bool Has(string id) => _r.Has(id);
            public SmuckoDome.Game.Modes.ModeBase Create(string id, GameObject host) => _r.Create(id, host);
            public SmuckoDome.Game.Modes.ModeMeta? MetaOf(string id) => id == _id && _r.MetaOf(id) is { } m ? m with { Type = _type } : _r.MetaOf(id);
            public IReadOnlyList<string> Ids => _r.Ids;
        }

        public static Lab Open(ushort port, int standIns, SmuckoDome.Game.Modes.IModeRegistry? modes = null)
        {
            PrematchNode.Played.Clear();
            MemorySettings.Process.Clear();
            var lab = new Lab { Srv = SessionPeer.Server(port, dedicated: false, modes: modes ?? new ModeRegistry()) };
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

        public static void Report(string name, Dictionary<string, object?> log, bool ok)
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
            using var lab = Open(LabPort.At(15), 3);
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

        /// <summary>_off_lab: practice switched off (prematch_off / --no-practice): practice votes open nothing, the
        /// host's START plays the match.</summary>
        [UnityTest]
        public IEnumerator PrematchOff()
        {
            using var lab = Open(LabPort.At(16), 3);
            var pg = lab.Pg;
            pg.Clock.Allowed = false;   // (prematch.gd:117: --no-practice or the prematch_off lab)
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
            using var lab = Open(LabPort.At(17), 1);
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

        /// <summary>_away_lab (prematch_away, tug in Godot; here sprinkler_jump typed "Teams"): 2 of 4 ready when the soft
        /// clock runs out: the other 2 are AWAY; the level reloads once with the 2 who are here on different teams and the
        /// AWAY ones added last (2 v 2); an AWAY stand-in's first input brings them back.</summary>
        [UnityTest]
        public IEnumerator PrematchAway()
        {
            using var lab = Open(LabPort.At(18), 3, new TypedRegistry("sprinkler_jump", "Teams"));
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            log["role_game"] = pg.RoleGame();
            lab.Tick(0.5);
            pg.Ask(1, "ready");
            pg.Ask(901, "ready");
            var modeBefore = lab.Gs.Mode;
            pg.Clock.T = 0.2;   // the soft clock runs out: the 2 who aren't READY are AWAY
            lab.Until(() => lab.Gs.State == "play" && pg.Events.Contains("go"));
            var plan = lab.Gs.Mode!.TeamPlan;
            var n = new int[2];
            foreach (var kv in plan)
                n[Math.Clamp(kv.Value, 0, 1)] += 1;
            log["away"] = pg.Clock.Away.Keys();
            log["split"] = plan.Has(1) && plan.Has(901) && plan[1] != plan[901];
            log["even"] = n[0] == 2 && n[1] == 2;
            log["reloaded"] = pg.SwitchWhy == "AWAY players" && !ReferenceEquals(modeBefore, lab.Gs.Mode) && pg.Events.FindAll(e => e == "switch").Count == 1;
            log["away_last"] = plan.Has(902) && plan.Has(903) && plan[902] != plan[903];
            log["still_away"] = lab.Gs.Mode.IsAway(902) && lab.Gs.Mode.IsAway(903);
            lab.Tick(0.2);
            lab.Gs.Inputs[902] = InputFrame.Of(new System.Numerics.Vector2(1, 0), 0);   // Stand1's first input: back
            lab.Tick(0.3);
            log["back"] = !pg.Clock.Away.Has(902) && pg.Clock.Away.Has(903) && !lab.Gs.Mode.IsAway(902) && lab.Gs.Mode.IsAway(903);
            log["how"] = pg.Clock.How;
            yield return null;
            var away = (List<int>)log["away"]!;
            bool ok = away.Count == 2 && away.Contains(902) && away.Contains(903) && pg.Clock.How == "time" && pg.Events.Contains("away_back");
            foreach (var k in new[] { "role_game", "split", "even", "reloaded", "away_last", "still_away", "back" })
                ok = ok && (bool)log[k]!;
            Report("prematch_away", log, ok);
        }
    }
}
