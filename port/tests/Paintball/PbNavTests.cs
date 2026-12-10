// Card P4-PB-07: scripts/modes/paintball/pb_bots.gd 236-410 (the waypoint graph) -> port/core/Paintball/PbNav.cs,
// against golden/pb_bots (tools/port_export/pb_bots.gd runs the real functions over each map's nav). _walkable is
// answered from the map's recorded walk table (every query Godot made, with its answer); a query that is not in the
// table fails the test. Passes as a stub until P4-PB-07 fills the stubs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PbNavTests
    {
        /// <summary>Passes as "stub" while P4-PB-07 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-07", () => PbNav.Links(null!, null!));

        sealed class Table : IPbNavWorld
        {
            readonly Dictionary<(float, float, float, float, float, float), bool> _walk = new Dictionary<(float, float, float, float, float, float), bool>();
            public Table(JsonElement walk)
            {
                foreach (var w in walk.EnumerateArray())
                    _walk[((float)w[0].GetDouble(), (float)w[1].GetDouble(), (float)w[2].GetDouble(), (float)w[3].GetDouble(),
                        (float)w[4].GetDouble(), (float)w[5].GetDouble())] = w[6].GetBoolean();
            }
            public bool Walkable(Vector3 a, Vector3 b)
            {
                if (_walk.TryGetValue((a.X, a.Y, a.Z, b.X, b.Y, b.Z), out bool ok))
                    return ok;
                throw new InvalidOperationException($"_walkable({a}, {b}) was never asked in Godot (a different query order or point)");
            }
        }

        /// <summary>Per map: its data (from the links case) with the link cache filled, and its walk table.</summary>
        static readonly Dictionary<string, (PbMapData Map, Table World)> Maps = new Dictionary<string, (PbMapData, Table)>();

        static (PbMapData Map, Table World) MapOf(string id)
        {
            if (Maps.TryGetValue(id, out var got))
                return got;
            var item = Golden.Items("pb_bots", "links").First(i => i.In.Str("map") == id);
            var m = new PbMapData { Id = id };
            m.Nav = item.In.List("nav").Select(V).ToList();
            m.Bases = item.In.List("bases").Select(V).ToList();
            m.Buckets = item.In.List("buckets").Select(V).ToList();
            m.Cover = item.In.List("cover").Select(c => (V(c[0]), V(c[1]))).ToList();
            var w = new Table(item.In.Get("walk"));
            PbNav.Links(m, w);   // (the exporter links first: the later cases use the cache)
            Maps[id] = (m, w);
            return (m, w);
        }

        static object LinksOut(List<List<(int To, double Cost)>> links)
            => links.Select(l => (object?)l.Select(e => (object?)new List<object?> { e.To, e.Cost }).ToList()).ToList();

        [Test]
        public void Links() => Golden.Run("pb_bots", "links", item =>
        {
            var m = new PbMapData { Id = item.In.Str("map") };
            m.Nav = item.In.List("nav").Select(V).ToList();
            var w = new Table(item.In.Get("walk"));
            var links = PbNav.Links(m, w);
            var lo = LinksOut(links);
            bool cached = ReferenceEquals(PbNav.Links(m, w), links) || LinksOut(PbNav.Links(m, w)).Equals(lo);
            return new Dictionary<string, object?> { ["links"] = lo, ["cached"] = cached };
        });

        [Test]
        public void Near() => Golden.Run("pb_bots", "near", item =>
        {
            var (m, w) = MapOf(item.In.Str("map"));
            return PbNav.Near(m, w, V(item.In.Get("pos")));
        });

        [Test]
        public void Path() => Golden.Run("pb_bots", "path", item =>
        {
            var (m, w) = MapOf(item.In.Str("map"));
            return PbNav.Path(m, w, V(item.In.Get("from")), V(item.In.Get("goal")));
        });

        [Test]
        public void Refill() => Golden.Run("pb_bots", "refill", item =>
        {
            var (m, _) = MapOf(item.In.Str("map"));
            var pks = new List<PbPickup>();
            foreach (var pk in item.In.List("pickups"))
            {
                int st = pk[1].GetInt32();   // 0 live, 1 null, 2 despawned
                var at = V(pk[2]);
                pks.Add(new PbPickup { Kind = pk[0].GetString()!, Pos = at, Ent = st == 1 ? null : new PbProp { Pos = at, Dead = st == 2 } });
            }
            return J(PbNav.NearestRefill(m, item.In.Int("team"), V(item.In.Get("pos")), pks));
        });

        [Test]
        public void Cover() => Golden.Run("pb_bots", "cover", item =>
        {
            var (m, _) = MapOf(item.In.Str("map"));
            var en = item.In.Get("enemy");
            var r = PbNav.CoverSpot(m, item.In.Int("team"), V(item.In.Get("pos")), en.ValueKind == JsonValueKind.Null ? (Vector3?)null : V(en));
            return float.IsPositiveInfinity(r.X) ? null : J(r);
        });
    }
}
