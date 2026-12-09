// games/artillery/weapons.gd -> port/core/Artillery/Weapons.cs, against golden/artillery/weapons_*.json (tools/port_export/artillery.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class WeaponsTests
    {
        static float[] Col(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        /// <summary>The row as the GDScript Dictionary: only the keys the row has.</summary>
        static Dictionary<string, object?> Row(WeaponRow w)
        {
            var d = new Dictionary<string, object?> { ["id"] = w.Id, ["name"] = w.Name, ["kind"] = w.Kind, ["ammo"] = w.Ammo, ["color"] = Col(w.Color) };
            void Add(string k, object? v) { if (v != null) d[k] = v; }
            Add("speed", w.Speed); Add("wind", w.Wind); Add("dmg", w.Dmg); Add("radius", w.Radius); Add("knock", w.Knock);
            Add("bounce", w.Bounce); Add("fuse", w.Fuse); Add("shots", w.Shots); Add("range", w.Range); Add("bombs", w.Bombs);
            Add("spacing", w.Spacing); Add("fuel", w.Fuel); Add("len", w.Len); Add("thick", w.Thick); Add("reach", w.Reach);
            return d;
        }

        static Dictionary<string, object?> Hazard(HazardRow h)
        {
            var d = new Dictionary<string, object?> { ["id"] = h.Id, ["name"] = h.Name, ["dmg"] = h.Dmg, ["radius"] = h.Radius, ["knock"] = h.Knock, ["fuse"] = h.Fuse };
            if (h.Trigger != null) d["trigger"] = h.Trigger;
            return d;
        }

        [Test]
        public void Tables() => Golden.Run("artillery", "weapons_tables", item =>
            item.In.Has("i") ? (object)Row(Weapons.List[item.In.Int("i")]) : Hazard(Weapons.Hazards[item.In.Str("hazard")]), Tol.Exact);

        [Test]
        public void HazardOrder() => Assert.AreEqual(new List<string> { "mine", "drum" }, Weapons.Hazards.Keys());

        [Test]
        public void Lookups() => Golden.Run("artillery", "weapons_lookups", item =>
        {
            if (item.In.Has("id"))
            {
                string id = item.In.Str("id");
                return new { index_of = Weapons.IndexOf(id), by_id = Weapons.ById(id)?.Id ?? "" };
            }
            if (item.In.Has("i"))
                return new { get_w = Weapons.GetW(item.In.Int("i")).Id };
            var lk = Weapons.Locker();
            return new { keys = lk.Keys(), values = lk.Values() };
        });
    }
}
