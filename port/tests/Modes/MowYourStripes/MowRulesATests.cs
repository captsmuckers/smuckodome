// Card 96: games/mow_your_stripes/game.gd pure parts, part A (the lawn grid, spawns, parking spots, gnome layouts) ->
// port/core/Modes/MowYourStripes/MowRules.cs, against golden/mow_your_stripes
// (tools/port_export/mow_your_stripes.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Modes.MowYourStripes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.MowYourStripes
{
    public class MowRulesATests
    {
        [Test]
        public void Consts() => Golden.Run("mow_your_stripes", "consts", item => new
        {
            round_t = MowRules.RoundT, nx = MowRules.NX, nz = MowRules.NZ, cell = MowRules.Cell, hx = MowRules.HX, hz = MowRules.HZ,
            n = MowRules.N, cut_r = MowRules.CutR, deck_fwd = MowRules.DeckFwd, mower_speed = MowRules.MowerSpeed, ram_r = MowRules.RamR,
            ram_v = MowRules.RamV, headon_dv = MowRules.HeadonDv, stall_t = MowRules.StallT, stall_immune = MowRules.StallImmune,
            ram_knock = MowRules.RamKnock, gnome_hit_r = MowRules.GnomeHitR, gnome_v = MowRules.GnomeV, gnome_stall = MowRules.GnomeStall,
            sprink_first = MowRules.SprinkFirst, sprink_every = ModeJson.V2(MowRules.SprinkEvery), sprink_warn = MowRules.SprinkWarn,
            sprink_t = MowRules.SprinkT0, sprink_r = MowRules.SprinkR, dog_first = MowRules.DogFirst, dog_every = ModeJson.V2(MowRules.DogEvery),
            dog_warn = MowRules.DogWarn, dog_v = MowRules.DogV, dog_hit_r = MowRules.DogHitR, dog_stall = MowRules.DogStall,
            sync_dt = MowRules.SyncDt, credit_cd = MowRules.CreditCd, max_players = MowRules.MaxPlayers, bot_names = MowRules.BotNames,
            lab_solo = new[] { "mow_paint", "mow_ram", "mow_rules" }, gnome_gap = MowRules.GnomeGap, spot_gap = MowRules.SpotGap,
            round_time = MowRules.RoundTime,
        });

        [Test]
        public void Lawn() => Golden.Run("mow_your_stripes", "lawn", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "center": v = ModeJson.V3(MowRules.CellCenter(i.Int("i"))); break;
                case "at": v = MowRules.CellAt(ModeJson.Vec(i.Get("p"))); break;
                case "hash": v = MowRules.Hash(i.Int("i")); break;
                case "misc":
                    v = new object[] { MowRules.Side(0), MowRules.Side(1), ModeJson.V3(MowRules.BenchSpot()), MowRules.SpawnYaw(0),
                        MowRules.SpawnYaw(1), ModeJson.V3(MowRules.DogPark()), ModeJson.V3(MowRules.HomeDir(new Vector3(3, 1, 2))) };
                    break;
                default:
                {
                    var r = new MwRoster();
                    var rows = i.List("rows");
                    foreach (var row in rows)
                    {
                        r.Teams[row[0].GetInt32()] = row[1].GetInt32();
                        if (row[2].GetBoolean())
                            r.Bodies[row[0].GetInt32()] = new MwBody { Pid = row[0].GetInt32() };
                    }
                    v = rows.Select(row => ModeJson.V3(MowRules.RoundSpawn(r, row[0].GetInt32()))).ToList();
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Gnomes() => Golden.Run("mow_your_stripes", "gnomes", item => new
        {
            spots = MowRules.GnomeSpots(item.In.Long("seed"), item.In.Int("round"), item.In.Int("want"))
                .Select(g => new object[] { ModeJson.V3(g.Pos), g.Yaw }).ToList(),
        }, Tol.Exact);

        [Test]
        public void Spots() => Golden.Run("mow_your_stripes", "spots", item =>
        {
            var r = new MwRoster();
            var s = new MwState();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                bool mower = row[4].ValueKind != JsonValueKind.Null;
                r.Bodies[pid] = new MwBody { Pid = pid, Pos = ModeJson.Vec(row[2]), Benched = row[3].GetBoolean(), InVehicle = mower };
                if (mower)
                    s.Mowers[pid] = new MwMower { Pid = pid, Pos = ModeJson.Vec(row[4]) };
            }
            return new { v = ModeJson.V3(MowRules.FreeSpot(s, r, item.In.Int("pid"))) };
        }, Tol.Float32);
    }
}
