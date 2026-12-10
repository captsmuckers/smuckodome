// Card P4-PB-05: scripts/modes/paintball.gd byte codecs -> port/core/Paintball/PaintballCodec.cs, against
// golden/paintball_net (tools/port_export/paintball_net.gd runs the real encoders, then the real decoders on the bytes).
// Passes as a stub until P4-PB-05 fills the stubs.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PaintballCodecTests
    {
        /// <summary>Passes as "stub" while P4-PB-05 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-05", () => PaintballCodec.NetCount(new PbState(), 0));

        static byte[] Bytes(JsonElement e) => e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();

        /// <summary>The exporter's _st_out: [st rows, cl_wind, cl_sprk, cl_heads, cl_rain, board rows].</summary>
        static object? ClientOut(PbClient c) => J(new List<object?>
        {
            c.St.Select(kv => (object?)new List<object?> { kv.Key, kv.Value.Hp, kv.Value.Mag, kv.Value.Res, kv.Value.Fl, kv.Value.W, kv.Value.Rl, kv.Value.Ay }).ToList(),
            c.ClWind, c.ClSprk, c.ClHeads.ToList(), c.ClRain,
            c.Board.Select(kv => (object?)new List<object?> { kv.Key, kv.Value.ToList() }).ToList(),
        });

        [Test]
        public void Tracers() => Golden.Run("paintball_net", "tracers", item =>
        {
            var s = new PbState();
            var tr = new List<byte>();
            foreach (var t in item.In.List("tracers"))
                PaintballCodec.QueueTracer(tr, V(t[0]), V(t[1]), V(t[2]), t[3].GetInt32(), t[4].GetInt32(), t[5].GetInt64(),
                    t[6].GetInt64(), V(t[7]), t[8].GetBoolean(), t[9].GetBoolean());
            PaintballCodec.FlushTracers(s, tr);
            var sentCalls = s.Log.ToList();
            var sent = Calls(s);
            var bytes = (byte[])((object?[])sentCalls[0].Args[1]!)[0]!;
            var c = new PbClient { LastLocalShot = item.In.Double("last_local_shot") };
            var meEl = item.In.Get("me_eid");
            long me = meEl.ValueKind == JsonValueKind.Null ? -1 : meEl.GetInt64();
            var log = new List<PbCall>();
            PaintballCodec.DecodeTracers(c, bytes, !item.In.Bool("no_map"), me, item.In.Long("ms"), item.In.Double("rtt"), log);
            return new Dictionary<string, object?>
            {
                ["sent"] = sent, ["net_bytes"] = s.NetBytes, ["decoded"] = log.Select(J).ToList(), ["gf_late"] = c.GfLate,
                ["own_echo_balls"] = c.OwnEchoBalls,
            };
        });

        [Test]
        public void State() => Golden.Run("paintball_net", "state", item =>
        {
            var s = new PbState { Map = new PbMapData { Id = "park" } };
            foreach (var d in item.In.List("players"))
            {
                int pid = d.Int("pid");
                var p = new PbBody { Pid = pid, Aim = new System.Numerics.Vector3(0f, d.Float("ay"), -1f) };
                s.Bodies[pid] = p;
                var ps = new PbPlayer
                {
                    W = d.Str("w"), Hp = d.Double("hp"), Mag = d.Int("mag"), Res = d.Int("res"), Rl = d.Double("rl"),
                    Crouch = d.Bool("crouch"), Ads = d.Bool("ads"), Slide = d.Double("slide"), Regen = d.Bool("regen"),
                };
                s.Pl[pid] = ps;
                if (d.Bool("out"))
                    s.Out[pid] = true;
                if (d.Has("outs") && d.Long("outs") != 0) s.OutsBy[pid] = d.Long("outs");
                if (d.Long("deaths") != 0) s.Deaths[pid] = d.Long("deaths");
                if (d.Long("tags") != 0) s.Tags[pid] = d.Long("tags");
                if (d.Double("dmg") != 0.0) s.DmgBy[pid] = d.Double("dmg");
                if (d.Long("heads") != 0) s.Heads[pid] = d.Long("heads");
                if (d.Int("team") >= 0)
                    s.Teams[pid] = d.Int("team");
            }
            s.SprkOn = item.In.Bool("sprk_on");
            s.SprkPhase = item.In.Double("sprk_phase");
            s.Wind = V(item.In.Get("wind"));
            s.HeadT = item.In.DoubleList("head_t").ToArray();
            s.BoardDirty = item.In.Bool("board_dirty");
            PaintballCodec.Sync(s);
            var sentCalls = s.Log.ToList();
            var sent = Calls(s);
            var c = new PbClient();
            foreach (var call in sentCalls)
            {
                var b = (byte[])((object?[])call.Args[1]!)[0]!;
                if ((string)call.Args[0]! == "_c_state")
                    PaintballCodec.DecodeState(c, b);
                else if ((string)call.Args[0]! == "_c_board")
                    PaintballCodec.DecodeBoard(c, b);
            }
            return new Dictionary<string, object?>
            {
                ["sent"] = sent, ["net_bytes"] = s.NetBytes, ["board_dirty"] = s.BoardDirty, ["decoded"] = ClientOut(c),
            };
        });

        [Test]
        public void Garbage() => Golden.Run("paintball_net", "garbage", item =>
        {
            var b = Bytes(item.In.Get("bytes"));
            var c = new PbClient();
            PaintballCodec.DecodeState(c, b);
            PaintballCodec.DecodeBoard(c, b);
            var log = new List<PbCall>();
            PaintballCodec.DecodeTracers(c, b, true, -1, 0, 0.1, log);
            return new Dictionary<string, object?> { ["state"] = ClientOut(c), ["tr"] = log.Select(J).ToList() };
        });

        [Test]
        public void Events() => Golden.Run("paintball_net", "events", item =>
        {
            var s = new PbState();
            int pid = item.In.Int("pid");
            var p = new PbBody { Pid = pid, HasCam = item.In.Bool("has_cam") };
            s.Bodies[pid] = p;
            if (item.In.Bool("peer"))
                s.Peers.Add(pid);
            if (item.In.Bool("bot"))
                s.BotClients.Add(pid);
            var ps = new PbPlayer { Mag = Guns.W("marker").Mag, Res = Guns.W("marker").Reserve };   // (_fresh)
            s.Pl[pid] = ps;
            foreach (var op in item.In.List("ops"))
            {
                s.Clock = op[1].GetDouble();
                switch (op[0].GetString())
                {
                    case "tell":
                        ps.Mag = op[3].GetInt32();
                        ps.Fired = op[4].GetInt32();
                        PaintballCodec.TellCount(s, p, ps, op[2].GetInt32());
                        break;
                    case "hm":
                        PaintballCodec.HitMark(s, op[2].GetInt32(), op[3].GetInt32(), op[4].GetBoolean(), op[5].GetBoolean(), V(op[6]));
                        break;
                    case "hurt":
                        PaintballCodec.HurtNote(s, op[2].GetInt32(), V(op[3]), op[4].GetInt32());
                        break;
                }
            }
            return new Dictionary<string, object?>
            {
                ["sent"] = Calls(s), ["refusals"] = s.Refusals, ["ref_t"] = ps.RefT,
            };
        });
    }
}
