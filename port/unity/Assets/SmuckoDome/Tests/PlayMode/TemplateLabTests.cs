using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Template;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Template;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-TPL-01: games/_template/game.gd (King of the Kiddie Pool) runs as TemplateMode: 2 bots driven by its
    /// BotInput (server-driven --bot peers) reach the pool and score; RoundLines equals Core TemplateRules (the golden
    /// side's code) for the same points; the match ends with a results card and the yard loads after it.</summary>
    public class TemplateLabTests
    {
        [UnityTest]
        public IEnumerator TemplateMatch()
        {
            using var srv = SessionPeer.Server(LabPort.At(13), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            var roster = (GdDict<int, RosterEntry>)gs.Roster.Players;
            gs.ServerLoadMode("template");
            var mode = (TemplateMode)gs.Mode!;
            foreach (int pid in new[] { 900, 901 })
            {
                roster[pid] = new RosterEntry { Name = "Bot" + (pid - 899), Bot = true };   // driven by mode.BotInput
                var p = gs.SpawnAt("player", mode.SpawnPoint(pid, gs.PlayersByPeer.Count) + Vec3.UnitY, Quat.Identity,
                    new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot" + (pid - 899) });
                mode.OnPlayerSpawned((IPlayer)p);
            }
            var best = new Dictionary<int, double> { [900] = 0, [901] = 0 };
            double minPoolDist = 99;
            int linesChecked = 0, linesSame = 0;
            string lastLines = "";
            int ticks = 0, cardTick = -1;
            while (gs.ModeId == "template" && ticks < 400 * 60)
            {
                for (int i = 0; i < 120 && gs.ModeId == "template"; i++, ticks++)
                {
                    gs.Tick();
                    if (gs.ModeId != "template" || gs.Mode != mode)
                        break;
                    foreach (int pid in new[] { 900, 901 })
                        if (mode.RoundPoints.TryGetValue(pid, out var pts))
                            best[pid] = Math.Max(best[pid], pts);
                    if (gs.PlayersByPeer.TryGetValue(900, out var b0))
                        minPoolDist = Math.Min(minPoolDist, new Vec2(b0.Position.X, b0.Position.Z).Length());
                    if (ticks % 60 == 0 && !mode.RoundPoints.IsEmpty)
                    {
                        var mine = string.Join("|", mode.RoundLines());
                        var gold = string.Join("|", TemplateRules.RoundLines(mode.RoundPoints, mode.PNameOf));
                        linesChecked++;
                        if (mine == gold)
                            linesSame++;
                        lastLines = mine;
                    }
                    if (cardTick < 0 && gs.State == "results")
                        cardTick = ticks;
                }
                yield return null;
            }
            var c = gs.LastCard;
            Debug.Log(GdFormat.F("PCLAB template: bot1 best %.1f, bot2 best %.1f, closest to the pool %.2f m, lines %d/%d same as TemplateRules (last \"%s\"), card at %.1f s: %s, then %s",
                best[900], best[901], minPoolDist, (long)linesSame, (long)linesChecked, lastLines, cardTick / 60.0, c != null ? c.Line() : "(none)", gs.ModeId));
            Assert.Less(minPoolDist, 2.2, "a bot reached the pool (r 2.2)");
            Assert.Greater(best[900] + best[901], 1.0, "the bots scored");
            Assert.Greater(linesChecked, 0);
            Assert.AreEqual(linesChecked, linesSame, "RoundLines = TemplateRules.RoundLines");
            Assert.IsNotNull(c, "a results card");
            Assert.AreEqual("match", c!.Kind);
            Assert.GreaterOrEqual(c.Rows.Count, 3, "host and both bots on the card");
            Assert.AreEqual("lobby", gs.ModeId, "back in the yard after it");
        }
    }
}
