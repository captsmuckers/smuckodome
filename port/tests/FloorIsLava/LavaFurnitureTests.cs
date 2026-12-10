// Card P4-FIL-12: game.gd KINDS / FURN, _spawn_floor, _furn_blocked, _spawn_piece, top_of_piece, perches, _float_tick,
// _sink_tick, _burn_tick, lava_amb_db -> port/core/FloorIsLava/LavaFurniture.cs, against golden/lava_rules/furniture.json
// (tools/port_export/lava_rules.gd, card P4-FIL-02).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaFurnitureTests
    {
        /// <summary>Every floor's furniture on 5 towers x 4 head counts: the spawn calls, the blocked slots, the pieces.</summary>
        [Test]
        public void Spawn()
        {
            foreach (var item in Golden.Items("lava_rules", "furniture"))
                if (item.Id.StartsWith("spawn"))
                    Golden.Check(item, SpawnOf(item), "", Tol.Float32);
        }

        static object SpawnOf(GoldenItem item)
        {
            var m = LavaRulesJson.Mk(item.In.Long("s"));
            LavaRulesJson.AddPlayers(m, item.In.Int("n"));
            var floors = new List<object>();
            for (int k = 0; k < 8; k++)
            {
                m.SpawnFloor(k);
                var bl = new List<object>();
                if (k < 7)
                    foreach (var l in LavaRules.Furn[m.Tower.Order[k]])
                        bl.Add(m.FurnBlocked(k, l));
                floors.Add(new Dictionary<string, object?> { ["k"] = k, ["blocked"] = bl, ["calls"] = LavaRulesJson.Drain(m) });
            }
            var pcs = m.Pieces.Select(pc => (object)LavaRulesJson.PieceOut(pc).Concat(new object?[] { pc.Lift, pc.Sink, pc.Burn, pc.F, LavaBuildJson.V3(pc.S) }).ToList()).ToList();
            return new { floors, pieces = pcs, peak = m.PeakPieces };
        }

        /// <summary>One piece of every kind, turned and moving, at a seeded lava height: top_of_piece, perches, then one
        /// _sink_tick or _float_tick (+ _burn_tick): its state after and the forces in order. Tower 0, 3 players.</summary>
        [Test]
        public void Pieces()
        {
            var m = LavaRulesJson.Mk(0);
            LavaRulesJson.AddPlayers(m, 3);
            foreach (var item in Golden.Items("lava_rules", "furniture"))
            {
                if (!item.Id.StartsWith("piece"))
                    continue;
                m.Pieces.Clear();
                m.Clock = item.In.Double("clock");
                int k = item.In.Int("k");
                var st = item.In.Get("start");
                var at = LavaBuildJson.ReadV3(st[7]);
                var pc = m.SpawnPiece(item.In.Str("kind"), new System.Numerics.Vector3(at.X, (float)LavaBuild.B(k), at.Z), 0.0, k);
                var e = pc.E;
                var bs = item.In.Get("basis");
                e.BX = LavaBuildJson.ReadV3(bs[0]);
                e.BY = LavaBuildJson.ReadV3(bs[1]);
                e.BZ = LavaBuildJson.ReadV3(bs[2]);
                e.Pos = at;
                e.LinearVelocity = LavaBuildJson.ReadV3(item.In.Get("lin"));
                e.AngularVelocity = LavaBuildJson.ReadV3(item.In.Get("ang"));
                pc.Wet = st[2].GetBoolean();
                pc.B = st[3].GetDouble();
                m.LavaY = item.In.Double("lava_y");
                LavaRulesJson.Drain(m);
                double top = LavaRules.TopOfPiece(pc);
                var per = m.Perches().Where(q => q.Pc != null).Select(q => (object)new object[] { LavaBuildJson.V3(q.P), q.R }).ToList();
                m.G.Seed(item.In.Long("rseed"));
                double dt = item.In.Double("dt");
                if (pc.Sink)
                    m.SinkTick(pc, dt);
                else
                    m.FloatTick(pc, dt);
                if (pc.Burn > 0.0)
                    m.BurnTick(pc, dt);
                Golden.Check(item, new { top, perches = per, after = LavaRulesJson.PieceOut(pc), calls = LavaRulesJson.Drain(m) }, "", Tol.Float32);
            }
        }

        /// <summary>lava_amb_db over -3..12 m.</summary>
        [Test]
        public void Amb()
        {
            var item = Golden.Items("lava_rules", "furniture").First(i => i.Id == "amb");
            var amb = item.Out.List("amb").Select(e => (object)new object[] { e[0].GetDouble(), LavaRules.LavaAmbDb(e[0].GetDouble()) }).ToList();
            Golden.Check(item, new { amb }, "", Tol.Float32);
        }
    }
}
