// P4-ELV-01: scripts/modes/elevator.gd pure part A (consts, geometry, spawn spots, gates, the global-rand draws) ->
// port/core/Modes/Elevator/ElevatorRules.cs, against golden/elevator (tools/port_export/elevator.gd runs the real code).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Modes.Elevator.ElevatorKit;

namespace SmuckoDome.Core.Tests.Modes.Elevator
{
    public class ElevatorRulesATests
    {
        static float[] C(SmuckoDome.Core.Gd.Rgba c) => new[] { c.R, c.G, c.B, c.A };

        [Test]
        public void Consts() => Golden.Run("elevator", "consts", item => new Dictionary<string, object?>
        {
            ["EVENTS"] = ElevatorRules.Events, ["TILT_PER_M"] = ElevatorRules.TiltPerM, ["TILT_MAX"] = ElevatorRules.TiltMax,
            ["TILT_ALL"] = ElevatorRules.TiltAll, ["SAFE_DEG"] = ElevatorRules.SafeDeg, ["SLIDE"] = ElevatorRules.Slide,
            ["BALCONY"] = ModeJson.V3(ElevatorRules.Balcony), ["BALCONY_W"] = ElevatorRules.BalconyW,
            ["FLOORS"] = ElevatorRules.FloorsDefault, ["TILE"] = ElevatorRules.Tile, ["CRACK_TIME"] = ElevatorRules.CrackTime,
            ["START_DELAY"] = ElevatorRules.StartDelay, ["DEMO_TIME"] = ElevatorRules.DemoTime,
            ["FREEFALL_TIME"] = ElevatorRules.FreefallTime, ["SETTLE_TIME"] = ElevatorRules.SettleTime,
            ["CW_POS"] = ModeJson.V3(ElevatorRules.CwPos), ["TILE_COL"] = C(ElevatorRules.TileCol),
            ["CRACK_COL"] = C(ElevatorRules.CrackCol), ["LAVA_COL"] = C(ElevatorRules.LavaCol),
            ["GAUGE_POS"] = ModeJson.V3(ElevatorRules.GaugePos), ["DIAL_POS"] = ModeJson.V3(ElevatorRules.DialPos),
            ["GAUGE_R"] = ElevatorRules.GaugeR, ["DOOM_X"] = ElevatorRules.DoomX, ["DOOM_NAMES"] = ElevatorRules.DoomNames,
            ["DOOM_POOLS"] = ElevatorRules.DoomPools, ["DOOM_CD"] = ElevatorRules.DoomCd,
            ["DOOM_SHARED_CD"] = ElevatorRules.DoomSharedCd, ["MAX_ACTIVE"] = ElevatorRules.MaxActive,
            ["OT_MAX"] = ElevatorRules.OtMax, ["OT_CRACK"] = ElevatorRules.OtCrack, ["SLAP_KEEP"] = ElevatorRules.SlapKeep,
            ["KO_CREDIT"] = ElevatorRules.KoCredit, ["COMEBACK_HITS"] = ElevatorRules.ComebackHits,
            ["LAVA_WARN"] = ElevatorRules.LavaWarn, ["LAVA_ON"] = ElevatorRules.LavaOn, ["TRAP_WARN"] = ElevatorRules.TrapWarn,
            ["TRAP_OPEN"] = ElevatorRules.TrapOpen, ["BEAM_TIME"] = ElevatorRules.BeamTime,
        }, Tol.Exact);

        [Test]
        public void Geo() => Golden.Run("elevator", "geo", item =>
        {
            if (item.Id.StartsWith("grid_for"))
                return new
                {
                    grid_for = Enumerable.Range(0, 18).Select(ElevatorRules.GridFor).ToList(),
                    settings = ElevatorRules.SettingsRows(),
                    events_for = Enumerable.Range(0, 12).Select(k => new[] { ElevatorRules.EventsFor(k, 1), ElevatorRules.EventsFor(k, 6),
                        ElevatorRules.EventsFor(k, 7), ElevatorRules.EventsFor(k, 16) }).ToList(),
                };
            var m = new ElevatorRules(new GodotGlobalRandom(0));
            if (item.Id.StartsWith("schedule"))
            {
                m.Floors = item.In.Int("floors");
                m.Demo = item.In.Bool("demo");
                return new { schedule_s = m.ScheduleS(), floor_time = Enumerable.Range(0, m.Floors + 1).Select(ElevatorRules.FloorTime).ToList() };
            }
            int g = item.In.Int("grid");
            m.SetGrid(g);
            var at = new List<object>();
            foreach (var r in item.Out.List("tile_at"))
            {
                var e = ModeJson.Vec(r[0]);
                var sh = ModeJson.Vec(r[1]);
                var p = ModeJson.Vec(r[2]);
                m.PlatformXf = ElvXf.FromEuler(e, sh);
                at.Add(new object[] { ModeJson.V3(e), ModeJson.V3(sh), ModeJson.V3(p), m.TileAt(p), Xf(m.PlatformXf) });
            }
            var onp = item.Out.List("on_platform").Select(r =>
            {
                var p = ModeJson.Vec(r[0]);
                return new object[] { ModeJson.V3(p), m.OnPlatform(p), m.OnPlatform(p, 1.3) };
            }).ToList();
            var mid = new List<object>();
            foreach (var r in item.In.List("mid_pos"))
            {
                if (r[1].ValueKind != System.Text.Json.JsonValueKind.Null)
                    m.LastPos[r[0].GetInt32()] = ModeJson.Vec(r[1]);
                mid.Add(m.MidD(r[0].GetInt32()));
            }
            return new
            {
                half = m.Half,
                cam_dist = m.CamDist,
                rail_def = m.RailDef.Select(r => new object[] { ModeJson.V3(r.Size), ModeJson.V3(r.Pos) }).ToList(),
                min_tiles = m.MinTiles(),
                spots = m.SpawnSpots().Select(ModeJson.V3).ToList(),
                spawn = Enumerable.Range(0, 20).Select(i => ModeJson.V3(m.SpawnPoint(i + 2, i))).ToList(),
                local = Enumerable.Range(0, g * g).Select(i => ModeJson.V3(m.TileLocal(i))).ToList(),
                cap = new[] { ModeJson.V3(ElevatorRules.CapPos(0, false)), ModeJson.V3(ElevatorRules.CapPos(1, true)), ModeJson.V3(ElevatorRules.CapPos(2, false)) },
                tile_at = at,
                on_platform = onp,
                mid_d = mid,
            };
        }, Tol32);

        [Test]
        public void Gates() => Golden.Run("elevator", "gates", item =>
        {
            var m = new ElevatorRules(new GodotGlobalRandom(0))
            {
                Floors = item.In.Int("floors"), Begun = item.In.Bool("begun"), FloorN = item.In.Int("floor_n"),
                FreefallT = item.In.Double("freefall_t"), Landed = item.In.Bool("landed"), Winner = item.In.Int("winner"),
                T = item.In.Double("t"), DoomCdLeft = item.In.DoubleList("doom_cd").ToArray(), DoomShared = item.In.Double("doom_shared"),
                EvUntil = item.In.DoubleList("ev_until"),
            };
            foreach (int p in item.In.IntList("alive"))
                m.Alive[p] = true;
            foreach (int p in item.In.IntList("starters"))
                m.Starters[p] = true;
            foreach (int p in item.In.IntList("came_back"))
                m.CameBack[p] = true;
            return new
            {
                ready = m.DoomReady(),
                free = new[] { m.DoomFree(0), m.DoomFree(1), m.DoomFree(2) },
                active = m.ActiveEvents(),
                comeback = new[] { 2, 3, 4, 5, 6 }.Select(m.ComebackOpen).ToList(),
            };
        }, Tol.Exact);

        [Test]
        public void Draws() => Golden.Run("elevator", "draws", item =>
        {
            if (item.Id.StartsWith("bag"))
            {
                var b = new ElevatorRules(new GodotGlobalRandom(item.In.Long("seed")));
                int pre = item.In.Int("pre");
                var seq = new List<object>();
                for (int k = 0; k < 45; k++)
                {
                    string e = b.NextEvent();
                    if ((k + pre) % 5 != 0)
                        b.EventName = e;
                    seq.Add(new object[] { e, b.Bag.Count });
                }
                return new { seq };
            }
            var m = Mode(item.In.Int("n"));
            m.TileState = item.In.IntList("tile_state");
            m.Overtime = item.In.Bool("overtime");
            SetPlayers(m, item.In.Get("players"));
            m.Rand.Seed(item.In.Long("seed"));
            var picks = new List<int>();
            for (int k = 0; k < 6; k++)
                picks.Add(m.PickTile());
            return new { intact = m.IntactTiles(), picks };
        }, Tol.Exact);
    }
}
