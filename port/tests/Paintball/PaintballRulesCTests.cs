// Card P4-PB-04: scripts/modes/paintball.gd per-player state (part C) -> port/core/Paintball/PaintballRules.Players.cs,
// against golden/paintball_rules/players.json: 6 seeded sessions of the real _tick_players at 60 Hz with scripted
// inputs and body pokes, plus _damage / _eliminate / _take / _heal / on_hold ops; _fire is a logging hook.
// Passes as a stub until P4-PB-04 fills the stubs.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PaintballRulesCTests
    {
        /// <summary>Passes as "stub" while P4-PB-04 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-04", () => PaintballRules.Heal(new PbState(), new PbBody(), 1.0));

        sealed class FireLog : IPbFire
        {
            readonly PbState _s;
            public FireLog(PbState s) => _s = s;
            public void Fire(PbBody p, PbPlayer s, GunStats wd) => _s.Log.Add(new PbCall("fire", p.Pid));
        }

        static object Snap(PbState s)
        {
            var ps = new List<object?>();
            foreach (var kv in s.Bodies)
            {
                var p = kv.Value;
                ps.Add(new List<object?>
                {
                    p.Pid, Pl(s.Pl.Has(p.Pid) ? s.Pl[p.Pid] : new PbPlayer()), StrDict(p.Mods), p.ButtonMask, p.FaceAim,
                    s.Out.Get(p.Pid, false), s.OutT.Get(p.Pid, -1.0), J(p.Pos),
                });
            }
            return new List<object?> { ps, Pairs(s.Dives), s.Reloads, s.BucketFills, s.Refusals, s.Clock };
        }

        static object? Apply(PbState s, JsonElement op, double dt, GodotGlobalRandom g)
        {
            string kind = op[1].GetString()!;
            PbBody? p = kind != "ot" && s.Bodies.Has(op[2].GetInt32()) ? s.Bodies[op[2].GetInt32()] : null;
            switch (kind)
            {
                case "dmg":
                    int by = op[3].GetInt32();
                    PaintballRules.Damage(s, p!, s.Bodies.Has(by) ? s.Bodies[by] : null, op[4].GetDouble(), V(op[5]), op[6].GetBoolean(),
                        Guns.W(op[7].GetString()!), g);
                    break;
                case "elim": PaintballRules.Eliminate(s, p!, op[3].GetInt32(), op[4].GetBoolean(), g); break;
                case "take": return PaintballRules.Take(s, p!, op[3].GetString()!);
                case "heal": PaintballRules.Heal(s, p!, op[3].GetDouble(), op[4].GetBoolean()); break;
                case "hold": PaintballRules.OnHold(s, op[2].GetInt32(), op[3].GetString()!, dt); break;
                case "mag": PaintballRules.Ps(s, op[2].GetInt32()).Mag = op[3].GetInt32(); break;
            }
            return null;
        }

        [Test]
        public void Players() => Golden.Run("paintball_rules", "players", item =>
        {
            var s = State(item.In.Str("map"));
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            int i = 0;
            foreach (var pj in item.In.List("players"))
            {
                int pid = pj[0].GetInt32();
                var p = Body(s, pid, pj[1].GetInt32(), V(pj[2]));
                p.Mass = pj[3].GetDouble();
                PaintballRules.Fresh(s, pid);
                if (i < 3)
                    s.Peers.Add(pid);
                if (i == 2)
                    s.BotClients.Add(pid);
                i++;
            }
            var fire = new FireLog(s);
            double dt = item.In.Double("dt");
            int n = item.In.Int("ticks");
            var inputs = item.In.List("inputs");
            var pokes = item.In.List("pokes");
            var ops = item.In.List("ops");
            int ii = 0, pi = 0, oi = 0;
            var held = new Dictionary<int, (int B, Vector2 M)>();
            var ticks = new List<object?>();
            for (int tick = 0; tick < n; tick++)
            {
                s.Clock += dt;
                foreach (var p in s.Bodies.Select(kv => kv.Value).ToList())
                {
                    while (ii < inputs.Count && inputs[ii][0].GetInt32() == tick && inputs[ii][1].GetInt32() == p.Pid)
                    {
                        var e = inputs[ii];
                        held[p.Pid] = (e[2].GetInt32(), new Vector2((float)e[3].GetDouble(), (float)e[4].GetDouble()));
                        ii++;
                    }
                    while (pi < pokes.Count && pokes[pi][0].GetInt32() == tick && pokes[pi][1].GetInt32() == p.Pid)
                    {
                        var e = pokes[pi];
                        switch (e[2].GetString())
                        {
                            case "vel": p.Vel = V(e[3]); break;
                            case "knocked": p.Knocked = e[3].GetDouble(); break;
                            case "pos": p.Pos = V(e[3]); break;
                            case "vehicle": p.InVehicle = e[3].GetBoolean(); break;
                        }
                        pi++;
                    }
                    if (p.Knocked > 0.0)
                        p.Knocked = System.Math.Max(0.0, p.Knocked - dt);
                }
                var tickOps = new List<JsonElement>();
                while (oi < ops.Count && ops[oi][0].GetInt32() == tick)
                    tickOps.Add(ops[oi++]);
                // the exporter flips overtime when it draws the "ot" op, before it applies the tick's other ops
                foreach (var op in tickOps)
                    if (op[1].GetString() == "ot")
                        s.Overtime = op[2].GetBoolean();
                var opres = tickOps.Select(op => op[1].GetString() == "ot" ? null : Apply(s, op, dt, g)).ToList();
                PaintballRules.TickPlayers(s, dt, pid => held.TryGetValue(pid, out var h) ? h : (0, Vector2.Zero), g, fire);
                var calls = Calls(s);
                if (calls.Count > 0 || tickOps.Count > 0)
                {
                    var e = new List<object?> { tick, calls, opres };
                    if (tick % 60 == 0 || tickOps.Count > 0)
                        e.Add(Snap(s));
                    ticks.Add(e);
                }
                else if (tick % 60 == 0)
                    ticks.Add(new List<object?> { tick, new List<object?>(), new List<object?>(), Snap(s) });
            }
            return new { ticks };
        });
    }
}
