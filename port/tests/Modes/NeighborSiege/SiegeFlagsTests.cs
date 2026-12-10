// Card P4-NS-04: scripts/modes/neighbor_siege.gd synced flags and the client side read from them (lit, labels, LEDs,
// role, prompt), hud, is_over, results -> port/core/Modes/NeighborSiege/SiegeFlags.cs, against golden/siege_rules
// flags + hud (tools/port_export/siege_rules.gd runs the real functions). Passes as "stub" until P4-NS-04 fills the bodies (SiegeStub.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.NeighborSiege
{
    public class SiegeFlagsTests
    {
        [SetUp]
        public void SkipWhileStub() => SiegeStub.SkipWhileStub("P4-NS-04", () => SiegeFlags.ClTeam(new SgPlayer()));

        static float[] V3(Vector3 v) => ModeJson.V3(v);
        static float[] C4(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        static readonly List<string> Bids = Enumerable.Range(0, 2).SelectMany(t =>
            Enumerable.Range(0, 4).Select(i => "shop." + GdFormat.Str(t) + "." + GdFormat.Str(i))
                .Concat(Enumerable.Range(0, 3).Select(i => "upg." + GdFormat.Str(t) + "." + GdFormat.Str(i)))
                .Concat(new[] { "gun." + GdFormat.Str(t), "brace." + GdFormat.Str(t) })).ToList();

        [Test]
        public void Flags() => Golden.Run("siege_rules", "flags", item =>
        {
            var i = item.In;
            var s = new SgState();
            SiegeRulesBTests.Load(s, i.Get("state"));
            SiegeRules.SyncFlags(s);
            var v = new SgClientView();
            var yaws = i.DoubleList("yaws");
            for (int t = 0; t < 2; t++)
            {
                v.BaseFlags[t] = s.Cats[t].BaseFlags;
                v.ArmFlags[t] = s.Cats[t].ArmFlags;
                v.BaseX[t] = new Vector3((float)Math.Cos(yaws[t]), 0f, (float)-Math.Sin(yaws[t]));
            }
            if (i.Bool("no_arm1"))
            {
                v.BaseFlags[1] = null;
                v.ArmFlags[1] = null;
            }
            var mj = i.Get("me");
            var me = new SgPlayer { Pid = 2, Team = mj.Int("team"), Pos = ModeJson.Vec(mj.Get("pos")), NetFlags = mj.Int("net_flags") };
            var held = i.Get("held");
            if (held.ValueKind == System.Text.Json.JsonValueKind.Array && (me.NetFlags >> 8) == 77)
                v.Entities.Add(new SgPiece { Eid = 77, Data = SiegeRulesATests.Data(held) });
            foreach (var e in i.List("ents"))
                v.Entities.Add(new SgPiece { Eid = e.Int(0), Pos = ModeJson.Vec(e[1]), Rigid = e[2].GetBoolean() });
            v.Me = i.Bool("me_known") ? me : null;
            var role = new List<string>();
            if (v.Me != null)
                for (int t = 0; t < 2; t++)
                    role.Add(SiegeFlags.ClRole(me, t, SiegeFlags.ClFlags(v, t)));
            return new
            {
                flags = new[] { s.Cats[0].BaseFlags, s.Cats[0].ArmFlags, s.Cats[1].BaseFlags, s.Cats[1].ArmFlags },
                cl_flags = new[] { SiegeFlags.ClFlags(v, 0), SiegeFlags.ClFlags(v, 1) },
                cl_yaw = new[] { SiegeFlags.ClYaw(v, 0), SiegeFlags.ClYaw(v, 1) },
                cl_dist = new[] { SiegeFlags.ClDist(v, 0), SiegeFlags.ClDist(v, 1) },
                loaded = new[] { SiegeFlags.ClLoaded(v, 0, yaws[0]), SiegeFlags.ClLoaded(v, 1, yaws[1]) },
                lit = Bids.Select(b => new object[] { b, SiegeFlags.ButtonLit(v, b) }).ToList(),
                label = Bids.Select(b => new object[] { b, SiegeFlags.ButtonLabel(v, b) }).ToList(),
                led = Bids.Select(b =>
                {
                    var l = SiegeFlags.LedText(v, b);
                    return new object?[] { b, l == null ? null : new object[] { l.Value.Text, C4(l.Value.Col) } };
                }).ToList(),
                role,
                prompt = SiegeFlags.PromptFor(v, me),
                cl_team = SiegeFlags.ClTeam(me),
            };
        });

        [Test]
        public void HudAndResults() => Golden.Run("siege_rules", "hud", item =>
        {
            var i = item.In;
            var s = new SgState();
            var roster = new FakeRoster();
            var bots = i.IntList("bots");
            var gone = i.IntList("gone");
            var pids = i.IntList("pids");
            for (int j = 0; j < pids.Count; j++)
            {
                int pid = pids[j];
                string nm = "P" + GdFormat.Str(pid);
                s.Teams[pid] = j % 2;
                if (gone.Contains(pid))
                {
                    roster.Roster[pid] = nm;
                    continue;
                }
                roster.Join(pid, nm, bots.Contains(pid) ? "botclient" : "human");
                s.Players.Add(new SgPlayer { Pid = pid, Name = nm, Team = j % 2 });
            }
            var hp = i.DoubleList("hp");
            s.Hp[0] = hp[0];
            s.Hp[1] = hp[1];
            s.Winner = i.Int("winner");
            s.TimeLeft = i.Double("time_left");
            var st = i.Get("stats");
            foreach (var kv in st.Get("damage").EnumerateArray())
                s.Damage[kv[0].GetInt32()] = kv[1].GetDouble();
            void Ints(string key, GdDict<int, long> d)
            {
                foreach (var kv in st.Get(key).EnumerateArray())
                    d[kv[0].GetInt32()] = kv[1].GetInt64();
            }
            Ints("wrecks", s.Wrecks);
            Ints("catches", s.Catches);
            Ints("blocks", s.Blocks);
            Ints("shots", s.Shots);
            Ints("snaps", s.Snaps);
            Ints("spenders", s.Spenders);
            Ints("braces", s.Braces);
            Ints("sent_home", s.SentHome);
            var scoring = new ModeScoring(roster);
            var hud = SiegeFlags.Hud(s, "NEIGHBOR SIEGE");
            var hudOut = new List<object[]>
            {
                new object[] { "title", hud.Title }, new object[] { "timer", hud.Timer }, new object[] { "lines", new List<object>() },
                new object[] { "bars", hud.Bars.Select(b => new object[]
                    { new object[] { "text", b.Text }, new object[] { "v", b.V }, new object[] { "c", C4(b.C) } }).ToList() },
            };
            bool over = SiegeFlags.IsOver(s, false);
            string results = SiegeFlags.ResultsText(s, scoring);
            return new
            {
                hud = hudOut,
                over,
                results,
                awarded = scoring.Awarded.Select(a => new object[] { a.Peer, a.Title, a.Kind }).ToList(),
                detail = scoring.AwardDetail.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            };
        });
    }
}
