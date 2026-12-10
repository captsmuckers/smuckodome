// P4-ELV-03: scripts/modes/elevator.gd pure part C (the _tick schedule, falls, slaps, the demo, hazards, DOOM buttons,
// the comeback, hud, finish order, results) -> port/core/Modes/Elevator/ElevatorRules.cs, against golden/elevator.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Modes.Elevator.ElevatorKit;

namespace SmuckoDome.Core.Tests.Modes.Elevator
{
    public class ElevatorRulesCTests
    {
        static Dictionary<string, object?> State(ElevatorRules m) => new Dictionary<string, object?>
        {
            ["floor_n"] = m.FloorN, ["floor_t"] = m.FloorT, ["speed"] = m.Speed, ["begun"] = m.Begun, ["started_with"] = m.StartedWith,
            ["alive"] = m.Alive.Keys(), ["winner"] = m.Winner, ["why"] = m.EndWhy, ["overtime"] = m.Overtime, ["ot_t"] = m.OtT,
            ["freefall_t"] = m.FreefallT, ["landed"] = m.Landed, ["settle_t"] = m.SettleT, ["tile_state"] = m.TileState.ToList(),
            ["cracks_due"] = m.CracksDue, ["crack_at"] = m.CrackAt, ["rail_gone"] = m.RailGone, ["weight_tilt"] = ModeJson.V3(m.WeightTilt),
            ["tilt"] = ModeJson.V3(m.Tilt), ["demo_step"] = m.DemoStep, ["doom_cd"] = m.DoomCdLeft.ToList(), ["doom_shared"] = m.DoomShared,
            ["pie_t"] = m.PieT, ["balance"] = Pairs(m.BalanceS), ["drops"] = Pairs(m.TileDrops), ["first_off"] = m.FirstOff,
            ["knocked_off"] = Pairs(m.KnockedOff), ["comeback_hits"] = Pairs(m.ComebackHitsOf), ["came_back"] = m.CameBack.Keys(),
            ["event_name"] = m.EventName, ["bag"] = m.Bag.ToList(), ["norail_t"] = m.NorailT, ["rail_drop"] = m.RailDrop.ToList(),
            ["ev_until"] = m.EvUntil.ToList(), ["doom_presses"] = Pairs(m.DoomPresses), ["fell_t"] = Pairs(m.FellT),
            ["fell_floor"] = Pairs(m.FellFloor), ["last_pos"] = PairsV(m.LastPos), ["lab_recent"] = m.LabRecent,
            ["masks"] = m.PlayerList().Select(p => p.ButtonMask).ToList(), ["platform"] = Xf(m.PlatformXf),
        };

        /// <summary>The session players are quiet bodies in the exporter (their forces are not logged).</summary>
        static List<object> Loud(List<object> calls) =>
            calls.Where(c => { var a = (object[])c; return !((string)a[0] == "force" && ((string)a[1]).StartsWith("p") && char.IsDigit(((string)a[1])[1])); }).ToList();

        static readonly string[] Big = { "say", "event", "respawn", "reskin" };

        [Test]
        public void Sessions() => Golden.Run("elevator", "sessions", item =>
        {
            var i = item.In;
            var m = Mode(i.Int("n"), i.Int("floors"), i.Bool("demo"));
            foreach (int h in i.IntList("hecklers"))
                Player(m, h, false);
            m.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            int k = 0;
            foreach (var op in i.List("ticks"))
            {
                double dt = op.Double("dt");
                foreach (var r in op.Get("players").EnumerateArray())
                {
                    var p = m.Players[r[0].GetInt32()];
                    p.Pos = ModeJson.Vec(r[1]);
                    p.Vel = ModeJson.Vec(r[2]);
                }
                var dj = op.Get("dummy");
                if (dj.ValueKind != JsonValueKind.Null)
                    m.Dummy!.Pos = ModeJson.Vec(dj);
                var pre = new List<object>();
                if (op.Has("fell"))
                    foreach (int pid in op.IntList("fell"))
                        m.OnPlayerFell(m.Players[pid]);
                if (op.Has("slap"))
                {
                    var s = op.IntList("slap");
                    var b = m.Players[s[1]];
                    m.OnSlap(m.Players[s[0]], b);
                    pre.Add(new object[] { "vel", s[1], ModeJson.V3(b.Vel) });
                }
                if (op.Has("pie"))
                    m.HecklerHit(op.Int("pie"));
                if (op.Has("doom"))
                {
                    var d = op.Get("doom");
                    int h = d[0].GetInt32(), bi = d[1].GetInt32();
                    if (m.ButtonEnabled(h, "doom" + bi))
                        m.OnButton(h, "doom" + bi);
                }
                pre.AddRange(Loud(Calls(m)));
                m.Tick(dt);
                var calls = Loud(Calls(m));
                bool big = calls.Any(c => Big.Contains((string)((object[])c)[0]));
                if (k % 25 == 0 || big || pre.Count > 0)
                    steps.Add(new { pre, calls, state = State(m) });
                else
                    steps.Add(new { pre, calls });
                k++;
            }
            return new { steps, final = State(m) };
        }, Tol32);

        [Test]
        public void Hazards() => Golden.Run("elevator", "hazards", item =>
        {
            var i = item.In;
            var m = Mode(i.Int("n"));
            m.PlatformXf = ElvXf.FromEuler(ModeJson.Vec(i.Get("euler")), ModeJson.Vec(i.Get("origin")));
            m.T = i.Double("t");
            m.GreaseT = i.Double("grease_t");
            m.WindT = i.Double("wind_t");
            m.WindDir = ModeJson.Vec(i.Get("wind_dir"));
            m.BounceT = i.Double("bounce_t");
            m.BounceNext = i.Double("bounce_next");
            m.BeamT = i.Double("beam_t");
            m.BeamAxis = i.Int("beam_axis");
            m.BeamDir = i.Double("beam_dir");
            m.Beam = i.Bool("beam");
            m.LavaT = i.Double("lava_t");
            m.LavaTiles = i.IntList("lava_tiles");
            m.TileState = i.IntList("tile_state");
            var ticks = i.List("ticks");
            int nu = ticks.Count > 0 ? ticks[0].Get("uncles").GetArrayLength() : 0;
            for (int u = 0; u < nu; u++)
                m.Uncles.Add(new ElvBody { Tag = "uncle" + u, Mass = 150.0 });
            m.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var tk in ticks)
            {
                double dt = tk.Double("dt");
                SetPlayers(m, tk.Get("players"));
                int ui = 0;
                foreach (var u in tk.Get("uncles").EnumerateArray())
                {
                    m.Uncles[ui].Pos = ModeJson.Vec(u[0]);
                    m.Uncles[ui].Vel = ModeJson.Vec(u[1]);
                    ui++;
                }
                m.T += dt;
                m.TickHazards(dt);
                steps.Add(new
                {
                    calls = Calls(m), grease_t = m.GreaseT, wind_t = m.WindT, bounce_t = m.BounceT, bounce_next = m.BounceNext,
                    beam_t = m.BeamT, beam = m.Beam ? Xf(m.BeamXf) : null, lava_cd = Pairs(m.LavaCd),
                });
            }
            return new { steps };
        }, Tol32);

        [Test]
        public void End() => Golden.Run("elevator", "end", item =>
        {
            var i = item.In;
            var m = Mode(i.Int("n"));
            foreach (var r in i.List("net_names"))
                m.NetNames[r[0].GetInt32()] = r[1].GetString()!;
            m.Begun = true;
            m.StartedWith = i.Int("n");
            m.FloorN = i.Int("floor_n");
            m.FreefallT = i.Double("freefall_t");
            m.Overtime = i.Bool("overtime");
            m.OtT = i.Double("ot_t");
            m.Landed = i.Bool("landed");
            m.Alive.Clear();
            foreach (int p in i.IntList("alive"))
                m.Alive[p] = true;
            foreach (int p in i.IntList("starters"))
                m.Starters[p] = true;
            foreach (var r in i.List("fell_t"))
                m.FellT[r[0].GetInt32()] = r[1].GetDouble();
            foreach (var r in i.List("fell_floor"))
                m.FellFloor[r[0].GetInt32()] = r[1].GetInt32();
            foreach (var r in i.List("comeback_hits"))
                m.ComebackHitsOf[r[0].GetInt32()] = r[1].GetInt64();
            foreach (int p in i.IntList("came_back"))
                m.CameBack[p] = true;
            foreach (var r in i.List("knocked_off"))
                m.KnockedOff[r[0].GetInt32()] = r[1].GetDouble();
            foreach (var r in i.List("pie_hits"))
                m.PieHits[r[0].GetInt32()] = r[1].GetDouble();
            foreach (var r in i.List("doom_presses"))
                m.DoomPresses[r[0].GetInt32()] = r[1].GetInt64();
            m.Winner = i.Int("winner");
            m.EndWhy = i.Str("why");
            m.FirstOff = i.Int("first_off");
            var h = m.Hud();
            var hud = new { title = h.Title, timer = h.Timer, center = h.Center, chips = h.Chips, back = Pairs(h.Back), fl = h.Fl };
            var order = m.FinishOrder();
            string text = m.ResultsText();
            return new
            {
                hud, order, text,
                awarded = m.Awarded.Select(a => new object[] { a.Peer, a.Title, a.Kind }).ToList(),
                detail = m.AwardDetail.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                masks = m.PlayerList().Select(p => new object[] { p.ButtonMask, p.GravityScale }).ToList(),
            };
        }, Tol32);
    }
}
