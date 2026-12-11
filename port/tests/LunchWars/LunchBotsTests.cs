// scripts/modes/lunch_wars.gd 2697-3925 (pings, the bots: routes and the driver, the plan, pushes and steals) ->
// port/core/LunchWars/LunchRules.Pings / .BotRoute / .BotPlan / .BotPush.cs (P4-LW-20, 23..25), against golden/lunch_bots
// (tools/port_export/lunch_bots.gd: lunch_world.gd's fake world with more functions cut, the bots' brains, team pushes,
// inputs and pings in the snapshot, and fake world buttons). The world replay is LunchWorldTests'.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;
using W = SmuckoDome.Core.Tests.LunchWars.LunchWorldTests;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchBotsTests
    {
        /// <summary>lunch_bots.gd _bj: a Vector3 with no finite value is "INF" (JSON has no infinity).</summary>
        static object? Vi(Vector3 v) => v.IsFinite() ? W.V(v) : "INF";

        static Dictionary<string, object?> Brain(LunchBrain b)
        {
            var o = new Dictionary<string, object?>();
            if (b.PickAt != null) o["pick_at"] = b.PickAt.Value;
            if (b.Think != null) o["think"] = b.Think.Value;
            if (b.Goal != null) o["goal"] = Vi(b.Goal.Value);
            if (b.Do != null) o["do"] = b.Do;
            if (b.HasTgt) o["tgt"] = W.RefOrNull(b.Tgt);
            if (b.Pb != null) o["pb"] = b.Pb.Value;
            if (b.Front != null) o["front"] = b.Front.Value;
            if (b.AbT != null) o["ab_t"] = b.AbT.Value;
            if (b.ShopT != null) o["shop_t"] = b.ShopT.Value;
            if (b.SendT != null) o["send_t"] = b.SendT.Value;
            if (b.HasFoe) o["foe"] = W.RefOrNull(b.Foe);
            if (b.Chase != null) o["chase"] = b.Chase.Value;
            if (b.Sieging != null) o["sieging"] = b.Sieging.Value;
            if (b.Healing != null) o["healing"] = b.Healing.Value;
            if (b.Inside != null) o["inside"] = b.Inside.Value;
            if (b.Held != null) o["held"] = b.Held.Value;
            if (b.CarrySince != null) o["carry_since"] = b.CarrySince.Value;
            if (b.RepSkip != null) o["rep_skip"] = W.D(b.RepSkip, v => v);
            if (b.Piece != null) o["piece"] = b.Piece.Value;
            if (b.RepSince != null) o["rep_since"] = b.RepSince.Value;
            if (b.Key != null) o["key"] = b.Key;
            if (b.PressUntil != null) o["press_until"] = b.PressUntil.Value;
            if (b.Pressed != null) o["pressed"] = b.Pressed;
            if (b.Wall != null) o["wall"] = Vi(b.Wall.Value);
            if (b.Stuck != null) o["stuck"] = b.Stuck.Value;
            if (b.SideT != null) o["side_t"] = b.SideT.Value;
            if (b.Side != null) o["side"] = new List<object?> { (double)b.Side.Value.X, (double)b.Side.Value.Y };
            if (b.HasPing)
                o["ping"] = b.Ping == null ? new Dictionary<string, object?>() : new Dictionary<string, object?>
                {
                    ["at"] = W.V(b.Ping.At), ["kind"] = b.Ping.Kind, ["until"] = b.Ping.Until, ["arrived"] = b.Ping.Arrived,
                };
            return o;
        }

        static Dictionary<string, object?> Push(LunchPush? p)
        {
            var o = new Dictionary<string, object?>();
            if (p == null)
                return o;
            o["on"] = p.On;
            o["next"] = p.Next;
            o["until"] = p.Until;
            o["start"] = p.Start;
            o["lane"] = p.Lane;
            o["thief"] = p.Thief;
            o["gx"] = p.Gx;
            o["n"] = p.N;
            o["pushes"] = p.Pushes;
            if (p.Why != null) o["why"] = p.Why;
            if (p.All != null) o["all"] = p.All.Value;
            return o;
        }

        static List<object?> V2(Vector2 v) => new List<object?> { (double)v.X, (double)v.Y };

        static void ExtraSnap(LunchRules r, W.WEngine g, Dictionary<string, object?> s)
        {
            var brains = new Dictionary<string, object?>();
            for (int t = 0; t < 2; t++)
                foreach (var sl in r.Slots[t])
                    brains[sl.Pid.ToString()] = Brain(sl.Brain);
            s["brains"] = brains;
            s["push"] = new List<object?> { Push(r.Push[0]), Push(r.Push[1]) };
            var inp = new Dictionary<string, object?>();
            foreach (var kv in g.Inputs)
            {
                var o = new Dictionary<string, object?>();
                if (kv.Value.M != null) o["m"] = V2(kv.Value.M.Value);
                if (kv.Value.R != null) o["r"] = V2(kv.Value.R.Value);
                if (kv.Value.A != null) o["a"] = W.V(kv.Value.A.Value);
                if (kv.Value.B != null) o["b"] = kv.Value.B.Value;
                inp[kv.Key.ToString()] = o;
            }
            s["inputs"] = inp;
            s["walkies"] = (int[])r.Walkies.Clone();
            s["pings_sent"] = r.PingsSent.Select(x => (object?)new List<object?> { x.T, x.Kind, x.Pid }).ToList();
            s["ping_log"] = W.D(r.PingLog, v => (object?)v.Select(c => (object?)c).ToList());
        }

        static (bool, object?) ExtraOp(LunchRules r, W.WEngine g, JsonElement op)
        {
            int I(int k) => op[k].GetInt32();
            LunchSlot S(int k) => r.SlotOf(op[k].GetInt32())!;
            ILunchBody P(int k) => g.ByPeer[op[k].GetInt32()];
            switch (op[0].GetString())
            {
                case "bots_tick":
                    r.Clock += op[1].GetDouble();
                    r.BotsTick(op[1].GetDouble());
                    r.LaterTick();
                    return (true, null);
                case "bot":
                {
                    var s = S(1);
                    r.Bot(r.SlotTeam(s), s, op[2].GetDouble());
                    return (true, null);
                }
                case "brain":
                {
                    var b = S(1).Brain;
                    var v = op[3];
                    switch (op[2].GetString())
                    {
                        case "do": b.Do = v.GetString(); break;
                        case "send_t": b.SendT = v.GetDouble(); break;
                        case "think": b.Think = v.GetDouble(); break;
                        case "healing": b.Healing = v.GetBoolean(); break;
                        case "inside": b.Inside = v.GetBoolean(); break;
                        case "key": b.Key = v.GetString(); break;
                        case "goal": b.Goal = W.Vec(v); break;
                        case "tgt": b.SetTgt(v.ValueKind == JsonValueKind.Null ? null : W.By(r, g, v)); break;
                        case "ping":
                            b.HasPing = true;
                            b.Ping = new LunchPing { At = W.Vec(v.Get("at")), Kind = v.Str("kind"), Until = v.Double("until"), Arrived = v.Double("arrived") };
                            break;
                        default: throw new InvalidOperationException("brain " + op[2].GetString());
                    }
                    return (true, null);
                }
                case "push_set":
                {
                    var pu = r.Push[I(1)]!;
                    var v = op[3];
                    switch (op[2].GetString())
                    {
                        case "next": pu.Next = v.GetDouble(); break;
                        case "on": pu.On = v.GetBoolean(); break;
                        case "until": pu.Until = v.GetDouble(); break;
                        case "start": pu.Start = v.GetDouble(); break;
                        case "lane": pu.Lane = v.GetInt32(); break;
                        case "gx": pu.Gx = v.GetDouble(); break;
                        case "thief": pu.Thief = v.GetInt32(); break;
                        default: throw new InvalidOperationException("push_set " + op[2].GetString());
                    }
                    return (true, null);
                }
                case "plan":
                {
                    var s = S(1);
                    int t = r.SlotTeam(s);
                    r.BotPlan(t, s, P(1), s.Brain);
                    r.BotWalkie(t, s, P(1), s.Brain);
                    return (true, null);
                }
                case "push_tick": r.PushTick(I(1)); return (true, null);
                case "push_plan": { var s = S(1); return (true, r.BotPushPlan(r.SlotTeam(s), s, P(1), s.Brain)); }
                case "lane_target": { var s = S(1); return (true, W.Ref(r.BotLaneTarget(r.SlotTeam(s), s, P(1).Position))); }
                case "shop": { var s = S(1); r.BotShop(r.SlotTeam(s), s, s.Brain); return (true, null); }
                case "fed": { var s = S(1); return (true, r.EnemyFed(r.SlotTeam(s), I(1))); }
                case "send_bot": { var s = S(1); return (true, r.BotSend(r.SlotTeam(s), s, s.Brain)); }
                case "buyback_bot": { var s = S(1); r.BotBuyback(r.SlotTeam(s), s, P(1)); return (true, null); }
                case "ping": return (true, r.Ping(I(1), W.Vec(op[2])));
                case "ping_kind": return (true, r.PingKind(I(1), W.Vec(op[2])));
                case "ping_plan": { var s = S(1); return (true, r.BotPingPlan(r.SlotTeam(s), s, P(1), s.Brain)); }
                case "bot_client": g.NetBots.Add(I(1)); return (true, null);
                case "strength":
                {
                    int t = I(1);
                    var pos = W.Vec(op[2]);
                    return (true, new List<object?>
                    {
                        r.Edge(t, 0.0), r.Edge(t, 8.0), r.Edge(t, 20.0), r.Rating(t), r.TeamPower(t), r.TeamPower(t, true, 4.0), r.KidsUp(t), r.KidsNear(t, pos, 9.0),
                        r.WavePower(t, pos, 14.0), r.BigWaveLane(t), r.StealWindow(t), r.FrontX(t, 0), r.FrontX(t, 1), r.WallHp(t), r.Repairers(t), r.TowersUp(t), r.TruckUp(),
                    });
                }
                case "gaps":
                {
                    int t = I(1);
                    var p3 = W.Vec(op[2]);
                    return (true, new List<object?> { LunchRules.InBox(p3, t), Vi(r.GapDoor(t, p3)), Vi(r.NearestGap(t, p3)), W.Ref(r.NearestEnemy(t, p3, 9.0)), Vi(r.CarryRoute(t, p3)) });
                }
                case "steal_goal": { var s = S(1); return (true, Vi(r.StealGoal(r.SlotTeam(s), P(1).Position, s.Brain))); }
                case "escort": return (true, W.Ref(r.EscortTarget(I(1), P(2))));
                case "me": g.Me = I(1); return (true, null);
                case "clear_items":
                {
                    var items = r.Heroes!.Kid(I(1)).Items;
                    for (int i = 0; i < items.Count; i++)
                        items[i] = null;
                    return (true, null);
                }
                case "lunch_state": r.LunchState[I(1)] = I(2); return (true, null);
                case "tower_set" when op[3].GetString() == "hp": r.Towers[I(1)][I(2)]!.Hp = op[4].GetDouble(); return (true, null);
                case "toy_set" when op[2].GetString() == "hp": r.Toys[W.ToyId(r, I(1))].Hp = op[3].GetDouble(); return (true, null);
            }
            return (false, null);
        }

        static List<object?> Session(GoldenItem item) => W.Session(item, ExtraOp, ExtraSnap);

        static readonly Vector3[] DetourPts =
        {
            new Vector3(-47, 0, -5), new Vector3(-47, 0, 3.7f), new Vector3(-41, 0, 0), new Vector3(-45, 0, 4.5f), new Vector3(-50, 0, 0), new Vector3(-44, 0, 1), new Vector3(47, 0, 4.4f),
            new Vector3(40.5f, 0, -0.5f), new Vector3(49.5f, 0, 2.0f), new Vector3(-45.5f, 0, -4.4f), new Vector3(-41.3f, 0, 4.4f),
        };
        static readonly Vector3[] DetourGoals =
        {
            new Vector3(-39, 0, 5.5f), new Vector3(-50, 0, 12), new Vector3(-29, 0, 0), new Vector3(-45, 0, 0), new Vector3(50, 0, -3), new Vector3(39, 0, 5.5f), new Vector3(29, 0, -16.25f),
        };
        static readonly Vector3[] CarryPts =
        {
            new Vector3(44, 0, 0), new Vector3(36, 0, -10), new Vector3(20, 0, -16.25f), new Vector3(20, 0, 3), new Vector3(0, 0, -9), new Vector3(-35, 0, 2), new Vector3(5, 0, -16),
        };

        [Test]
        public void Route() => Golden.Run("lunch_bots", "route", item =>
        {
            switch (item.Id)
            {
                case "zones":
                    return item.In.List("pts").Select(p => (object?)LunchRules.Zone(W.Vec(p))).ToList();
                case "routes":
                {
                    var goals = item.In.List("goals").Select(W.Vec).ToList();
                    var pts = Golden.Items("lunch_bots", "route").First(x => x.Id == "zones").In.List("pts").Select(W.Vec).ToList();
                    var o = new List<object?>();
                    for (int i = 0; i < pts.Count; i += 3)
                        o.Add(goals.Select(g => (object?)W.V(LunchRules.BotRoute(pts[i], g))).ToList());
                    return o;
                }
                case "detours":
                    return DetourPts.Select(p => (object?)DetourGoals.Select(g => (object?)W.V(LunchRules.Detour(p, g))).ToList()).ToList();
                case "segs":
                {
                    var o = new List<object?>();
                    foreach (var a in new[] { new Vector2(-50, 0), new Vector2(-45, -10), new Vector2(-40, 3.6f), new Vector2(-45, 0) })
                        foreach (var b in new[] { new Vector2(-40, 0), new Vector2(-45, 10), new Vector2(-50, 3.6f), new Vector2(-30, -5), new Vector2(-45, -1) })
                            o.Add(LunchRules.SegHitsBox(a, b, new Vector2(-45, 0), 3.7));
                    return o;
                }
                default:
                {
                    var (r, g) = W.World(61, 3, new List<int> { 1, 2 });
                    var o = new List<object?>();
                    var states = new[] { new (int, int)[0], new[] { (1, 0) }, new[] { (1, 2), (1, 3) }, new[] { (1, 0), (1, 1), (1, 2) } };
                    foreach (var state in states)
                    {
                        foreach (var (t, i) in state)
                        {
                            var tw = r.Towers[t][i];
                            if (tw != null)
                            {
                                g.Despawn(tw.Eid);
                                r.Towers[t][i] = null;
                            }
                        }
                        g.Flush();
                        o.Add(CarryPts.Select(p => (object?)W.V(r.CarryRoute(0, p))).ToList());
                    }
                    return o;
                }
            }
        });

        [Test] public void Plan() => Golden.Run("lunch_bots", "plan", Session);
        [Test] public void Push() => Golden.Run("lunch_bots", "push", Session);
        [Test] public void Pings() => Golden.Run("lunch_bots", "pings", Session);
        [Test] public void Drive() => Golden.Run("lunch_bots", "drive", Session);
        [Test] public void Probes() => Golden.Run("lunch_bots", "probes", Session);
    }
}
