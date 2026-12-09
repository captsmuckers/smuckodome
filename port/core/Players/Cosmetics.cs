using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Players
{
    /// <summary>
    /// One row of scripts/cosmetics.gd:14-60 ITEMS. Keys the GDScript row leaves out get the defaults that
    /// dress() / currency() read with .get(): At = Vector3.ZERO, Yaw = 0.0, Tilt = 0.0, Currency = "coins",
    /// Model = null (= use the item's own id), Tint = null (no recolour).
    /// </summary>
    public sealed record CosmeticItem
    {
        public string Name { get; init; } = "";
        /// <summary>"head", "face" or "back".</summary>
        public string Slot { get; init; } = "";
        public long Price { get; init; }
        /// <summary>Width in metres (GDScript float: double).</summary>
        public double W { get; init; }
        /// <summary>Offset from the bone (Godot Vector3: float components).</summary>
        public Vector3 At { get; init; }
        public double Yaw { get; init; }
        public double Tilt { get; init; }
        /// <summary>"coins" (mirror shop) or "chips" (casino prize counter).</summary>
        public string Currency { get; init; } = "coins";
        /// <summary>"model" key: another wearable's id or a models/ path; null = the item's own id.</summary>
        public string? Model { get; init; }
        /// <summary>"tint" key (Godot Color, float components); null = none.</summary>
        public Rgba? Tint { get; init; }
    }

    /// <summary>
    /// scripts/cosmetics.gd, catalogue part only (valid, slot_of, price, currency, in_slot, clean and the tables).
    /// dress / undress / mount / WearAnchor are engine code and stay in SmuckoDome.Game.
    /// Use the shared instance <see cref="Catalog"/>; the class has no state of its own.
    /// </summary>
    public sealed class Cosmetics : ICosmeticsCatalog
    {
        /// <summary>The one instance (the GDScript functions are static).</summary>
        public static readonly Cosmetics Catalog = new Cosmetics();

        /// <summary>cosmetics.gd:9 SLOTS = ["head", "face", "back"] (in this order).</summary>
        public static IReadOnlyList<string> SlotIds => throw new NotImplementedException();

        /// <summary>cosmetics.gd:10 SLOT_NAMES, in GDScript key order (head, face, back).</summary>
        public static GdDict<string, string> SlotNames => throw new NotImplementedException();

        /// <summary>cosmetics.gd:14-60 ITEMS, in GDScript key order (ballcap first, golden_toilet last). Every number
        /// exactly as written (Vector3 components as float literals, e.g. 0.27f).</summary>
        public static GdDict<string, CosmeticItem> Items => throw new NotImplementedException();

        /// <summary>ICosmeticsCatalog.Slots: the same list as <see cref="SlotIds"/>.</summary>
        public IReadOnlyList<string> Slots => throw new NotImplementedException();

        /// <summary>cosmetics.gd:72-73 valid.</summary>
        public bool Valid(string id) => throw new NotImplementedException();

        /// <summary>cosmetics.gd:76-77 slot_of ("" for unknown ids).</summary>
        public string SlotOf(string id) => throw new NotImplementedException();

        /// <summary>cosmetics.gd:80-81 price (0 for unknown ids).</summary>
        public long Price(string id) => throw new NotImplementedException();

        /// <summary>cosmetics.gd:85-86 currency ("coins" for unknown ids and rows without "currency").</summary>
        public string Currency(string id) => throw new NotImplementedException();

        /// <summary>cosmetics.gd:90-96 in_slot: ids of one slot, cheapest first, equal prices by id
        /// (sort_custom: use GdSort.Custom with the same comparison; string &lt; is ordinal).</summary>
        public List<string> InSlot(string slot) => throw new NotImplementedException();

        /// <summary>
        /// cosmetics.gd:100-107 clean. <paramref name="outfit"/> is a loose value: a GdDict&lt;string, object?&gt; is an
        /// outfit; anything else (null, List, string, number, bool) gives an empty result. For each slot in SLOTS order:
        /// id = str(outfit.get(slot, "")) (use GdFormat.Str, so 3.0 becomes "3.0" and null "&lt;null&gt;"), kept only if
        /// it is an item of that slot.
        /// </summary>
        public GdDict<string, string> Clean(object? outfit) => throw new NotImplementedException();
    }
}
