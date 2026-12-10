// Card P4-NS-03: scripts/modes/neighbor_siege.gd economy (world buttons, shop, upgrades, allowance, junk refills,
// tower damage, tower down, BRACE) -> port/core/Modes/NeighborSiege/SiegeRules.Economy.cs, against
// golden/siege_rules economy sessions (tools/port_export/siege_rules.gd runs the real functions).
// Passes as "stub" until P4-NS-03 fills the bodies (SiegeStub.cs).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.NeighborSiege
{
    public class SiegeRulesBTests
    {
        [SetUp]
        public void SkipWhileStub() => SiegeStub.SkipWhileStub("P4-NS-03", () => SiegeRules.BKey("x"));

        static float[] V3(Vector3 v) => ModeJson.V3(v);
        static float[] C3(Rgba c) => new[] { c.R, c.G, c.B };

        /// <summary>The calls as the exporter writes them (tools/port_export/siege_rules.gd shims), then cleared.</summary>
        internal static List<object?> Calls(SgState s)
        {
            var o = new List<object?>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "fx": o.Add(new object[] { "fx", c.Text, V3(c.V), c.X }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "say_btn": o.Add(new object[] { "say_btn", c.A, c.Lid, c.Text, c.Big, C3(c.Col) }); break;
                    case "flash": o.Add(new object[] { "flash", c.A, c.Tid, c.Lid, c.Text, c.X, C3(c.Col) }); break;
                    case "led_tick": o.Add(new object[] { "led_tick" }); break;
                    case "ammo": o.Add(new object?[] { "ammo", c.A, c.Text, c.Big, c.At == null ? null : V3(c.At.Value), c.B }); break;
                    case "unslot": o.Add(new object[] { "unslot", c.A, V3(c.V) }); break;
                    case "tower_col_off": o.Add(new object[] { "tower_col_off", c.A }); break;
                    case "shape": o.Add(new object[] { "shape", V3(c.V), c.X }); break;
                    case "steer": o.Add(new object[] { "steer", c.A, V3(c.V), c.X }); break;
                    case "aim_at": o.Add(new object[] { "aim_at", c.A, c.Lid }); break;
                    case "press": o.Add(new object[] { "press", c.A, c.Tid, c.Lid }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        internal static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        internal static List<object[]> Owned(GdDict<string, long> d)
            => d.Select(kv => new object[] { kv.Key, kv.Key == "patch" ? (object)kv.Value : true }).ToList();

        /// <summary>The state the exporter's _state_in writes.</summary>
        internal static void Load(SgState s, JsonElement st)
        {
            s.BuildT = st.Double("build_t");
            s.Clock = st.Double("clock");
            s.Winner = st.Int("winner");
            s.TimeLeft = st.Double("time_left");
            var money = st.DoubleList("money");
            var hp = st.DoubleList("hp");
            var bcd = st.DoubleList("brace_cd");
            var junk = st.DoubleList("junk_t");
            var owned = st.List("owned");
            var cats = st.List("cats");
            for (int t = 0; t < 2; t++)
            {
                s.Money[t] = money[t];
                s.Hp[t] = hp[t];
                s.BraceCd[t] = bcd[t];
                s.JunkT[t] = junk[t];
                s.Owned[t] = new GdDict<string, long>();
                foreach (var kv in owned[t].EnumerateArray())
                    s.Owned[t][kv[0].GetString()!] = kv[1].ValueKind == JsonValueKind.Number ? kv[1].GetInt64() : 1;
                var c = cats[t];
                s.Cats[t] = new SgCat
                {
                    Cd = c.Double("cd"), Swing = c.Double("swing"), Aim = c.Double("aim"), AimWant = c.Double("aim_want"),
                    Dist = c.Double("dist"), Tgt = ModeJson.Vec(c.Get("tgt")), Gunner = c.Int("gunner"),
                };
            }
        }

        static object Out(SgState s)
        {
            var slots = new List<int[]>();
            for (int t = 0; t < 2; t++)
                slots.Add(s.Slots[t].Select(pc => pc == null ? 0 : (pc.HasSlot ? pc.Hp : -1)).ToArray());
            return new
            {
                money = s.Money.ToArray(),
                hp = s.Hp.ToArray(),
                owned = new[] { Owned(s.Owned[0]), Owned(s.Owned[1]) },
                brace_cd = s.BraceCd.ToArray(),
                winner = s.Winner,
                gunner = new[] { s.Cats[0].Gunner, s.Cats[1].Gunner },
                pull = new[] { s.Cats[0].Pull, s.Cats[1].Pull },
                junk_t = s.JunkT.ToArray(),
                flags = new[] { s.Cats[0].BaseFlags, s.Cats[0].ArmFlags, s.Cats[1].BaseFlags, s.Cats[1].ArmFlags },
                spenders = Pairs(s.Spenders),
                damage = Pairs(s.Damage),
                braces = Pairs(s.Braces),
                slots,
                tower_col = s.TowerColOn.Select(on => on ? 1 : 0).ToArray(),
                lab_m = new List<object>(),
                calls = Calls(s),
            };
        }

        [Test]
        public void Economy() => Golden.Run("siege_rules", "economy", item =>
        {
            var i = item.In;
            var g = new GodotGlobalRandom(i.Long("seed"));
            var s = new SgState();
            var roster = new FakeRoster();
            for (int k = 0; k < 6; k++)
            {
                int pid = 2 + k;
                roster.Join(pid, "P" + GdFormat.Str(pid), pid == 7 ? "botclient" : "human");
                s.Teams[pid] = k % 2;
                s.Players.Add(new SgPlayer { Pid = pid, Name = "P" + GdFormat.Str(pid), Team = k % 2 });
            }
            var scoring = new ModeScoring(roster);
            Load(s, i.Get("state"));
            foreach (var p in i.List("pieces"))
            {
                int t = p.Int(0), k = p.Int(1);
                var pc = new SgPiece { Eid = 300 + t * 10 + k, Pos = SiegeRules.SlotPos(t, k), Data = new SgData { Bounce = p.Double(2) },
                    SlotTeam = t, SlotIdx = k, Hp = p.Int(3) };
                s.Slots[t][k] = pc;
                s.Entities.Add(pc);
            }
            var junk = i.IntList("junk");
            for (int t = 0; t < 2; t++)
                for (int j = 0; j < junk[t]; j++)
                    s.Entities.Add(new SgPiece { Eid = 400 + t * 20 + j, AmmoTeam = t });
            var steps = new List<object>();
            foreach (var op in i.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "press": SiegeRules.OnButton(s, op.Int(1), op.Str(2)); break;
                    case "enabled": steps.Add(SiegeRules.ButtonEnabled(s, op.Int(1), op.Str(2))); continue;
                    case "refused": SiegeRules.ButtonRefused(s, op.Int(1), op.Str(2), op.Str(3)); break;
                    case "money": SiegeRules.MoneyTick(s, op.Double(1), g); break;
                    case "damage": SiegeRules.Damage(s, scoring, op.Int(1), op.Double(2), op.Int(3), op[4].GetBoolean()); break;
                    case "set":
                        s.BuildT = op.Double(1);
                        s.BraceCd[op.Int(2)] = op.Double(3);
                        SiegeRules.SyncFlags(s);
                        break;
                }
                steps.Add(Out(s));
            }
            return new { steps };
        });
    }
}
