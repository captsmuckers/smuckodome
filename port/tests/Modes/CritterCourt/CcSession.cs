// The C# half of tools/port_export/_cc_src.gd's recorder: rebuilds a Critter Court session from its set-up, applies each
// op's world rows ("w") and inputs ("in"), runs the op through CourtRules, and returns {s0, b0, steps: [{calls, d, bd}]}
// built exactly like the exporter (snap / bsnap / diff), for Golden.Run to compare.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using C = SmuckoDome.Core.Modes.CritterCourt.CourtRules;

namespace SmuckoDome.Core.Tests.Modes.CritterCourt
{
    /// <summary>The engine fake: the rocket ray answers what the GDScript fake answered (read from the golden step being
    /// replayed) and logs the query like the exporter; spawns count eids from 1001 and log like FakeGame.spawn.</summary>
    sealed class ReplayWorld : ICcWorld
    {
        public CcEvents Ev = new CcEvents();
        public Queue<JsonElement> Rays = new Queue<JsonElement>();
        public int NextEid = 1000;

        public CcRayHit? Ray(Vector3 from, Vector3 to, int excludePid)
        {
            JsonElement? res = null;
            if (Rays.Count > 0)
            {
                var e = Rays.Dequeue();
                res = e[4];
            }
            Ev.Add("ray", from, to, excludePid, res == null || res.Value.ValueKind == JsonValueKind.Null ? null : CcSession.ToObj(res.Value));
            if (res == null || res.Value.ValueKind == JsonValueKind.Null)
                return null;
            var r = res.Value;
            string kind = r[0].GetString()!;
            int id = r[1].GetInt32();
            var pos = ModeJson.Vec(r[2]);
            return kind switch
            {
                "player" => new CcRayHit(pos, id, 0, Vector3.Zero, false),
                "prop" => new CcRayHit(pos, 0, id, ModeJson.Vec(r[3]), r[4].GetBoolean()),
                _ => new CcRayHit(pos, 0, 0, Vector3.Zero, false),
            };
        }

        public int Spawn(string kind, Vector3 at, double yaw)
        {
            NextEid++;
            Ev.Add("spawn", kind, NextEid, at, GdMath.Snapped(GdMath.Wrapf(yaw, -Math.PI + 0.001, Math.PI + 0.001), 0.001));
            return NextEid;
        }
    }

    static class CcSession
    {
        public static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };
        public static double[] V2(Vector2 v) => new double[] { v.X, v.Y };

        public static object? ToObj(JsonElement e) => e.ToObject();

        /// <summary>A call / value as the exporter's JSON shape (vectors as arrays).</summary>
        public static object? Conv(object? v)
        {
            switch (v)
            {
                case null: return null;
                case Vector3 v3: return V(v3);
                case Vector2 v2: return V2(v2);
                case Rgba c: return new double[] { c.R, c.G, c.B, c.A };
                case CcSync sy: return Conv(sy.ToDict());
                case string _: return v;
                case IDictionary d:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (DictionaryEntry kv in d)
                        o[kv.Key.ToString()!] = Conv(kv.Value);
                    return o;
                }
                case IEnumerable en: return en.Cast<object?>().Select(Conv).ToList();
            }
            return v;
        }

        public static List<object?> Call(CcCall c)
        {
            var o = new List<object?> { c.Kind };
            foreach (var a in c.Args)
                o.Add(Conv(a));
            return o;
        }

        static List<object?> Pairs<TV>(GdDict<int, TV> d) => d.Select(kv => (object?)new List<object?> { kv.Key, kv.Value }).ToList();
        static List<object?> Pairs<TV>(GdDict<string, TV> d) => d.Select(kv => (object?)new List<object?> { kv.Key, kv.Value }).ToList();

        static List<object?> PsRow(CcPlayer st) => new List<object?>
        {
            st.Form, st.Kind, st.Cone, st.Tube, st.Spare, st.Gold, st.Reload, st.Prot, st.Beat, st.GrabT, st.DiveCd, st.DiveT,
            st.Refill, st.LastKind, st.InPen, st.LastShove, st.LastShoveT, st.MudT, st.OutT, st.Ticket, st.LaunchT, st.LandT,
            st.Flying, st.RootT, st.DizzyT, st.ChargeT, V(st.ChargeDir), st.ChargeV, st.ChargeK, st.Wind, st.DashT,
            V(st.DashDir), st.Shell, st.ShellT, st.AtkCd, st.Flaps, st.Hover, st.Cling, st.Flop, st.PeckN, st.PeckT,
            st.DeniedT, st.YankBy, st.SlimeT, st.Ball, st.BallT, st.RefillQ, st.FfBy, st.FfT, st.SlimeDrop,
        };

        /// <summary>_cc_src.gd snap.</summary>
        public static Dictionary<string, object?> Snap(CcCtx c)
        {
            var s = c.S;
            var ps = new Dictionary<string, object?>();
            foreach (var kv in s.Ps)
                ps[kv.Key.ToString()] = PsRow(kv.Value);
            var rk = new Dictionary<string, object?>();
            foreach (var r in s.Rockets)
                rk[r.Id.ToString()] = new List<object?> { V(r.Pos), V(r.Vel), r.Team, r.By, r.T, r.Gold, r.Soft };
            var inputs = new Dictionary<string, object?>();
            foreach (var kv in s.Inputs)
                inputs[kv.Key.ToString()] = new List<object?> { V2(kv.Value.M), kv.Value.B, kv.Value.F };
            var press = new Dictionary<string, object?>();
            foreach (var kv in s.Press)
                press[kv.Key.ToString()] = new List<object?> { kv.Value, s.RPrev.Has(kv.Key) ? s.RPrev[kv.Key] : null };
            var bots = new Dictionary<string, object?>();
            foreach (var kv in s.Bot)
            {
                var b = kv.Value;
                bots[kv.Key.ToString()] = new List<object?> { b.DodgeT, b.CatchT, b.Strafe, b.NextFire,
                    b.Seen.Select(x => (object?)new List<object?> { x.Key, x.Value.React, x.Value.Catch, x.Value.Err }).ToList(), b.LastB, b.WindGoal };
            }
            object? pst = null;
            if (s.PeteSt != null)
            {
                var q = s.PeteSt;
                pst = new List<object?> { q.LastShove, q.LastShoveT, q.MudT, q.Cd, q.DeadT, q.DeadCd, q.RootT, q.YankBy };
            }
            return new Dictionary<string, object?>
            {
                ["ps"] = ps,
                ["rockets"] = rk,
                ["golds"] = s.Golds.Select(g => (object?)new List<object?> { V(g.Pos), g.Team }).ToList(),
                ["feed"] = s.Feed.Select(f => (object?)new List<object?> { f.Text, f.T }).ToList(),
                ["clouds"] = s.Clouds.Select(x => (object?)new List<object?> { V(x.Pos), x.T, x.Team, x.By }).ToList(),
                ["webs"] = s.Webs.Select(x => (object?)new List<object?> { x.Id, V(x.Pos), V(x.Vel), x.T, x.By, x.Team }).ToList(),
                ["slime"] = s.Slime.Select(x => (object?)new List<object?> { V(x.Pos), x.T, x.Team }).ToList(),
                ["inputs"] = inputs,
                ["press"] = press,
                ["bots"] = bots,
                ["pete"] = s.Pete?.Eid,
                ["pete_st"] = pst,
                ["balls"] = Pairs(s.Balls),
                ["ball_hit"] = Pairs(s.BallHit),
                ["cows"] = s.Cows.Select(x => (object?)x.Eid).ToList(),
                ["cow_hit"] = Pairs(s.CowHit),
                ["event"] = new List<object?> { s.Event, s.EventT, s.EventDone, s.RainLeft, s.RainCd, s.EventsSeen.ToList() },
                ["misc"] = new List<object?> { s.Clock, s.RoundT, s.PenT, s.AloneT, s.LastOut, s.Rid, s.Dirty, s.CcOt, s.OtTurned.ToList(),
                    s.OtRounds, s.LastHumanCalled.ToList(), s.Phase, s.RoundLeft, s.Turned.ToList(), s.SizeI, s.RoundN },
                ["stats"] = new List<object?> { Pairs(s.Zookeeper), Pairs(s.Butterfingers), Pairs(s.ShieldHolder), Pairs(s.ShieldTaken),
                    Pairs(s.FriendlyFire), Pairs(s.Catches), Pairs(s.RocketJumps), s.Shots, s.RoundLengths.ToList(), s.CatchesTotal,
                    s.ComebacksTotal, s.RepeatRolls, Pairs(s.ComebackKid), Pairs(s.Apex), Pairs(s.Denied), Pairs(s.SelfFalls),
                    Pairs(s.CameBack), s.PenOuts, s.Petes, Pairs(s.Soaked), Pairs(s.Trampled) },
                ["teams"] = Pairs(c.R.Teams),
            };
        }

        /// <summary>_cc_src.gd bsnap.</summary>
        public static Dictionary<string, object?> BSnap(CcCtx c)
        {
            var b = new Dictionary<string, object?>();
            foreach (var kv in c.R.Bodies)
            {
                var p = kv.Value;
                b[kv.Key.ToString()] = new List<object?> { V(p.Pos), V(p.Vel), V(p.AngVel), p.Knocked, p.Mass, p.CollisionMask, p.Eliminated,
                    p.Grab, V(p.Up), p.AxisLockX, p.AxisLockZ, p.AnimalShape, p.FeelOff, V(p.Facing) };
            }
            var pr = new Dictionary<string, object?>();
            foreach (var kv in c.S.Props)
            {
                var e = kv.Value;
                pr[kv.Key.ToString()] = new List<object?> { V(e.Pos), V(e.Vel), V(e.AngVel), e.RotY };
            }
            return new Dictionary<string, object?> { ["b"] = b, ["p"] = pr };
        }

        static string Js(object? v) => JsonSerializer.Serialize(v);

        static object? RDiff(object? a, object? b)
        {
            if (a is not IList la || b is not IList lb || la.Count != lb.Count)
                return b;
            var o = new List<object?> { "~" };
            for (int i = 0; i < lb.Count; i++)
            {
                if (Js(la[i]) != Js(lb[i]))
                {
                    o.Add(i);
                    o.Add(lb[i]);
                }
            }
            return o.Count > 1 ? o : null;
        }

        static readonly string[] Rows = { "ps", "inputs", "bots", "b", "p", "rockets", "press" };
        static readonly string[] Flat = { "misc", "event", "stats" };

        /// <summary>_cc_src.gd diff.</summary>
        public static Dictionary<string, object?> Diff(Dictionary<string, object?> a, Dictionary<string, object?> b)
        {
            var o = new Dictionary<string, object?>();
            foreach (var kv in b)
            {
                string k = kv.Key;
                if (Rows.Contains(k))
                {
                    var pa = a.TryGetValue(k, out var x) && x is Dictionary<string, object?> dx ? dx : new Dictionary<string, object?>();
                    var pb = (Dictionary<string, object?>)kv.Value!;
                    var sub = new Dictionary<string, object?>();
                    foreach (var e in pb)
                    {
                        if (!pa.TryGetValue(e.Key, out var old))
                            sub[e.Key] = e.Value;
                        else
                        {
                            var r = RDiff(old, e.Value);
                            if (r != null)
                                sub[e.Key] = r;
                        }
                    }
                    foreach (var e in pa)
                        if (!pb.ContainsKey(e.Key))
                            sub[e.Key] = "gone";
                    if (sub.Count > 0)
                        o[k] = sub;
                }
                else if (Flat.Contains(k) && a.ContainsKey(k))
                {
                    var r = RDiff(a[k], kv.Value);
                    if (r != null)
                        o[k] = r;
                }
                else if (!a.ContainsKey(k) || Js(a[k]) != Js(kv.Value))
                    o[k] = kv.Value;
            }
            return o;
        }

        // ------------------------------------------------------------ applying the engine side

        static void ApplyRow(JsonElement row, Action<int, JsonElement> set)
        {
            if (row.ValueKind == JsonValueKind.Array && row.GetArrayLength() > 0 && row[0].ValueKind == JsonValueKind.String
                && row[0].GetString() == "~")
            {
                for (int i = 1; i + 1 < row.GetArrayLength(); i += 2)
                    set(row[i].GetInt32(), row[i + 1]);
            }
            else
            {
                for (int i = 0; i < row.GetArrayLength(); i++)
                    set(i, row[i]);
            }
        }

        static void SetBody(CcBody p, int i, JsonElement v)
        {
            switch (i)
            {
                case 0: p.Pos = ModeJson.Vec(v); break;
                case 1: p.Vel = ModeJson.Vec(v); break;
                case 2: p.Aim = ModeJson.Vec(v); break;
                case 3: p.AimFlat = ModeJson.Vec(v); break;
                case 4: p.Facing = ModeJson.Vec(v); break;
                case 5: p.Knocked = v.GetDouble(); break;
                case 6: p.Grounded = v.GetBoolean(); break;
                case 7: p.Grab = v.GetInt32(); break;
                case 8: p.Up = ModeJson.Vec(v); break;
                case 9: p.RotY = v.GetDouble(); break;
                case 10: p.Vehicle = v.GetBoolean(); break;
            }
        }

        static void SetProp(CcProp e, int i, JsonElement v)
        {
            switch (i)
            {
                case 0: e.Pos = ModeJson.Vec(v); break;
                case 1: e.Vel = ModeJson.Vec(v); break;
                case 2: e.RotY = v.GetDouble(); break;
            }
        }

        /// <summary>Applies a world diff ({"b": {pid: row}, "p": {eid: row}}).</summary>
        public static void ApplyWorld(CcCtx c, JsonElement w)
        {
            if (w.TryGetProperty("b", out var bs))
                foreach (var e in bs.EnumerateObject())
                {
                    var p = c.R.Body(int.Parse(e.Name));
                    if (p != null)
                        ApplyRow(e.Value, (i, v) => SetBody(p, i, v));
                }
            if (w.TryGetProperty("p", out var es))
                foreach (var e in es.EnumerateObject())
                {
                    int eid = int.Parse(e.Name);
                    if (c.S.Props.Has(eid))
                        ApplyRow(e.Value, (i, v) => SetProp(c.S.Props[eid], i, v));
                }
        }

        /// <summary>_cc_src.gd set_inputs: fresh raw inputs (no "_f").</summary>
        public static void SetInputs(CcCtx c, JsonElement rows)
        {
            foreach (var r in rows.EnumerateArray())
            {
                var inp = new CcInput { M = ModeJson.Vec2(r[1]), B = r[2].GetInt32() };
                if (r[3].ValueKind != JsonValueKind.Null)
                    inp.A = ModeJson.Vec(r[3]);
                c.S.Inputs[r[0].GetInt32()] = inp;
            }
        }

        // ------------------------------------------------------------ set-up

        /// <summary>Rebuilds the set-up of cc_rules.gd _court_bodies (+ golds, covers, clock, roster names, round) and
        /// the initial world w0.</summary>
        public static CcCtx Build(GoldenItem item, ReplayWorld w)
        {
            var i = item.In;
            var su = i.Get("setup");
            var s = new CcState { SizeI = su.Int("size_i"), Lab = su.Str("lab") };
            var r = new CcRoster();
            var c = new CcCtx(s, r, w.Ev, w, new GodotGlobalRandom(i.Long("seed")));
            foreach (var row in su.List("rows"))
            {
                int pid = row[0].GetInt32();
                int t = row[1].GetInt32();
                r.Bodies[pid] = new CcBody { Pid = pid, Team = t, PName = row[2].GetString()! };
                r.Teams[pid] = t;
                var st = C.Ensure(s, pid);
                st.Tube = row[3].GetInt32();
                st.Spare = row[4].GetInt32();
                st.Gold = row[5].GetInt32();
                st.Reload = row[6].GetDouble();
                st.Prot = row[7].GetDouble();
                st.LastKind = row[8].GetInt32();
                st.Form = row[9].GetInt32();
                st.Kind = row[10].GetInt32();
                st.Beat = row[11].GetDouble();
            }
            if (su.Has("golds"))
                foreach (var g in su.List("golds"))
                    s.Golds.Add((ModeJson.Vec(g[0]), g[1].GetInt32()));
            if (su.Has("covers"))
                foreach (var cv in su.List("covers"))
                    if (cv[0].GetInt32() > 0)
                        s.Covers.Add(new CcProp { Eid = cv[0].GetInt32(), Pos = ModeJson.Vec(cv[1]), Mass = cv[2].GetDouble(), Kind = "cover" });
            if (su.Has("clock"))
                s.Clock = su.Double("clock");
            if (su.Has("net"))
                foreach (var pid in su.IntList("net"))
                    r.NetNames[pid] = "Net" + pid;
            if (su.Has("round_n"))
                s.RoundN = su.Int("round_n");
            if (su.Has("round_left"))
                s.RoundLeft = su.Double("round_left");
            ApplyWorld(c, i.Get("w0"));
            return c;
        }

        /// <summary>Runs a recorded session: exec runs one op (already given its world rows and inputs).</summary>
        public static object Run(GoldenItem item, Action<CcCtx, JsonElement> exec, Func<GoldenItem, ReplayWorld, CcCtx>? build = null)
        {
            var w = new ReplayWorld();
            var c = (build ?? Build)(item, w);
            var steps = new List<object?>();
            var outSteps = item.Out.List("steps");
            var prev = Snap(c);
            var s0 = prev;
            var b0 = BSnap(c);
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                w.Rays.Clear();
                if (k < outSteps.Count)
                    foreach (var call in outSteps[k].List("calls"))
                        if (call[0].GetString() == "ray")
                            w.Rays.Enqueue(call);
                if (op.Has("w"))
                    ApplyWorld(c, op.Get("w"));
                if (op.Has("in"))
                    SetInputs(c, op.Get("in"));
                var bpre = BSnap(c);
                c.Ev.Calls.Clear();
                exec(c, op);
                var snap = Snap(c);
                var st = new Dictionary<string, object?>
                {
                    ["calls"] = c.Ev.Calls.Select(Call).ToList(),
                    ["d"] = Diff(prev, snap),
                };
                var bd = Diff(bpre, BSnap(c));
                if (bd.Count > 0)
                    st["bd"] = bd;
                steps.Add(st);
                prev = snap;
            }
            return new { s0, b0, steps };
        }

        /// <summary>The "set" op: raw buttons, ps fields, mode vars.</summary>
        public static void Set(CcCtx c, JsonElement op)
        {
            if (op.Has("raw"))
                foreach (var r in op.List("raw"))
                    c.S.Raw[r[0].GetInt32()] = new CcInput { B = r[1].GetInt32() };
            if (op.Has("ps"))
                foreach (var r in op.List("ps"))
                {
                    var st = C.Ensure(c.S, r[0].GetInt32());
                    switch (r[1].GetString())
                    {
                        case "grab_t": st.GrabT = r[2].GetDouble(); break;
                        case "atk_cd": st.AtkCd = r[2].GetDouble(); break;
                        case "wind": st.Wind = r[2].GetDouble(); break;
                        case "charge_t": st.ChargeT = r[2].GetDouble(); break;
                        case "dash_t": st.DashT = r[2].GetDouble(); break;
                        case "reload": st.Reload = r[2].GetDouble(); break;
                        case "beat": st.Beat = r[2].GetDouble(); break;
                        case "peck_n": st.PeckN = r[2].GetInt32(); break;
                        case "tube": st.Tube = r[2].GetInt32(); break;
                        case "shell": st.Shell = r[2].GetBoolean(); break;
                        default: throw new ArgumentException("set ps " + r[1].GetString());
                    }
                }
            if (op.Has("m"))
                foreach (var r in op.List("m"))
                {
                    switch (r[0].GetString())
                    {
                        case "round_t": c.S.RoundT = r[1].GetDouble(); break;
                        default: throw new ArgumentException("set m " + r[0].GetString());
                    }
                }
        }
    }
}
