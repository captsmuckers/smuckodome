// Shared by the paintball rule tests (card P4-PB-01): builds PbState from the exporters' inputs and turns calls and
// state back into the JSON shapes tools/port_export/paintball_rules.gd / paintball_net.gd write.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Paintball
{
    internal static class PbTestKit
    {
        /// <summary>
        /// Plain JSON shapes: Vector3/2 -> float[], Rgba -> [r, g, b, a], byte[] -> int list, PbCall -> [kind, args...],
        /// arrays / lists -> lists, non-finite floats -> "nan" / "inf" / "-inf" (as the exporters write them).
        /// </summary>
        public static object? J(object? x)
        {
            switch (x)
            {
                case null: return null;
                case string _: return x;
                case bool _: return x;
                case float f: return Fin(f);
                case double d: return Fin(d);
                case Vector3 v: return new List<object?> { Fin(v.X), Fin(v.Y), Fin(v.Z) };
                case Vector2 v2: return new List<object?> { Fin(v2.X), Fin(v2.Y) };
                case Rgba c: return new[] { c.R, c.G, c.B, c.A };
                case byte[] b:
                {
                    var o = new List<int>(b.Length);
                    foreach (byte e in b)
                        o.Add(e);
                    return o;
                }
                case PbCall call:
                {
                    var o = new List<object?> { call.Kind };
                    foreach (var a in call.Args)
                        o.Add(J(a));
                    return o;
                }
                case GdDict<string, object?> gd:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (var kv in gd)
                        o[kv.Key] = J(kv.Value);
                    return o;
                }
                case IDictionary dict:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (DictionaryEntry e in dict)
                        o[(string)e.Key] = J(e.Value);
                    return o;
                }
                case IEnumerable seq:
                {
                    var o = new List<object?>();
                    foreach (var e in seq)
                        o.Add(J(e));
                    return o;
                }
            }
            return x;
        }

        static object Fin(double d)
        {
            if (double.IsNaN(d))
                return "nan";
            if (double.IsInfinity(d))
                return d > 0 ? "inf" : "-inf";
            return d;
        }

        static object Fin(float f)
        {
            if (float.IsNaN(f))
                return "nan";
            if (float.IsInfinity(f))
                return f > 0 ? "inf" : "-inf";
            return f;
        }

        /// <summary>The log as the exporters' _drain writes it, then cleared.</summary>
        public static List<object?> Calls(PbState s)
        {
            var o = new List<object?>();
            foreach (var c in s.Log)
                o.Add(J(c));
            s.Log.Clear();
            return o;
        }

        /// <summary>[[k, v], ...] of a GdDict (the exporters' _pairs).</summary>
        public static List<object?> Pairs<TK, TV>(GdDict<TK, TV> d) where TK : notnull
        {
            var o = new List<object?>();
            foreach (var kv in d)
                o.Add(new List<object?> { J(kv.Key), J(kv.Value) });
            return o;
        }

        public static Dictionary<string, object?> StrDict<TV>(GdDict<string, TV> d)
        {
            var o = new Dictionary<string, object?>();
            foreach (var kv in d)
                o[kv.Key] = J(kv.Value);
            return o;
        }

        /// <summary>A fresh state on a map (the exporters' _fresh_mode).</summary>
        public static PbState State(string mapId)
        {
            var s = new PbState { MapId = mapId, Map = PaintballRules.MakeMap(mapId) };
            s.Scoring = new ModeScoring(new Roster(s));
            return s;
        }

        /// <summary>The exporters' _body: eid = pid + 100, into Bodies, Entities and Teams.</summary>
        public static PbBody Body(PbState s, int pid, int team, Vector3 pos, string name = "")
        {
            var p = new PbBody { Pid = pid, Eid = pid + 100, PName = name != "" ? name : "P" + pid, Team = team, Pos = pos };
            s.Bodies[pid] = p;
            s.Entities[p.Eid] = p;
            s.Teams[pid] = team;
            return p;
        }

        /// <summary>pl[pid] as the golden dict (the late keys only when set).</summary>
        public static Dictionary<string, object?> Pl(PbPlayer p)
        {
            var o = new Dictionary<string, object?>
            {
                ["hp"] = p.Hp, ["w"] = p.W, ["mag"] = p.Mag, ["res"] = p.Res, ["rl"] = p.Rl, ["cd"] = p.Cd, ["bloom"] = p.Bloom,
                ["bt"] = p.Bt, ["hurt"] = p.Hurt, ["crouch"] = p.Crouch, ["ads"] = p.Ads, ["slide"] = p.Slide,
                ["slide_cd"] = p.SlideCd, ["dive_cd"] = p.DiveCd, ["sprint"] = p.Sprint, ["regen"] = p.Regen, ["rf"] = p.Rf,
                ["fired"] = p.Fired,
            };
            if (p.AdsK.HasValue) o["ads_k"] = p.AdsK.Value;
            if (p.Buf != null) o["buf"] = StrDict(p.Buf);
            if (p.Run.HasValue) o["run"] = p.Run.Value;
            if (p.Raise.HasValue) o["raise"] = p.Raise.Value;
            if (p.Nosprint.HasValue) o["nosprint"] = p.Nosprint.Value;
            if (p.RlIn.HasValue) o["rl_in"] = p.RlIn.Value;
            if (p.RlInDone.HasValue) o["rl_in_done"] = p.RlInDone.Value;
            if (p.RefT.HasValue) o["ref_t"] = p.RefT.Value;
            return o;
        }

        public static Vector3 V(JsonElement e) => ModeJson.Vec(e);

        /// <summary>mode.gd is_bot_id / pname_of over the state (the exporters' FakeNet + players_by_peer).</summary>
        public sealed class Roster : IRosterView
        {
            readonly PbState _s;
            public Roster(PbState s) => _s = s;
            public bool IsBotClient(int pid) => _s.BotClients.Contains(pid);
            public bool InRoster(int pid) => _s.Roster.Has(pid);
            public bool HasBody(int pid) => _s.Bodies.Has(pid);
            public bool InLab => _s.Lab != "";
            public string NameOf(int pid)
            {
                if (_s.Roster.Has(pid))
                    return _s.Roster[pid];
                return _s.Bodies.Has(pid) && _s.Bodies[pid].PName != "" ? _s.Bodies[pid].PName : "someone";
            }
        }
    }
}
