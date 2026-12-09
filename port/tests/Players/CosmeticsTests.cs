// scripts/cosmetics.gd (catalogue functions) -> port/core/Players/Cosmetics.cs, against golden/cosmetics
// (tools/port_export/cosmetics.gd). Card L1-25.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Players
{
    public class CosmeticsTests
    {
        static readonly Cosmetics C = Cosmetics.Catalog;

        /// <summary>A golden input as a loose GDScript value: GdDict&lt;string, object?&gt; / List&lt;object?&gt; / long / double / string / bool / null.</summary>
        static object? Loose(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    var d = new GdDict<string, object?>();
                    foreach (var p in e.EnumerateObject())
                        d[p.Name] = Loose(p.Value);
                    return d;
                case JsonValueKind.Array:
                    return e.EnumerateArray().Select(Loose).ToList();
                default:
                    return e.ToObject();
            }
        }

        [Test]
        public void Items() => Golden.Run("cosmetics", "items", item =>
        {
            string id = item.In.Str("id");
            Assert.That(Cosmetics.Items.Keys()[item.In.Int("index")], Is.EqualTo(id), "ITEMS order");
            var it = Cosmetics.Items[id];
            return new
            {
                name = it.Name,
                slot = it.Slot,
                price = it.Price,
                w = it.W,
                at = new[] { it.At.X, it.At.Y, it.At.Z },
                yaw = it.Yaw,
                tilt = it.Tilt,
                currency = it.Currency,
                model = it.Model ?? id,
                tint = it.Tint.HasValue ? new[] { it.Tint.Value.R, it.Tint.Value.G, it.Tint.Value.B, it.Tint.Value.A } : null,
            };
        }, Tol.Exact);

        [Test]
        public void Constants() => Golden.Run("cosmetics", "constants", item => new
        {
            order = Cosmetics.Items.Keys(),
            slots = Cosmetics.SlotIds,
            slot_names = Cosmetics.SlotNames,
            slot_names_order = Cosmetics.SlotNames.Keys(),
        });

        [Test]
        public void SlotsProperty()
        {
            Assert.That(C.Slots, Is.EqualTo(new[] { "head", "face", "back" }));
        }

        [Test]
        public void Lookups() => Golden.Run("cosmetics", "lookups", item =>
        {
            string id = item.In.Str("id");
            return new { valid = C.Valid(id), slot_of = C.SlotOf(id), price = C.Price(id), currency = C.Currency(id) };
        });

        [Test]
        public void InSlot() => Golden.Run("cosmetics", "in_slot", item => C.InSlot(item.In.Str("slot")));

        [Test]
        public void Clean() => Golden.Run("cosmetics", "clean", item => C.Clean(Loose(item.In.Get("outfit"))));
    }
}
