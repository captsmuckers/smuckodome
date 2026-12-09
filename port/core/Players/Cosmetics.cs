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
        public static IReadOnlyList<string> SlotIds => _slots;
        static readonly string[] _slots = { "head", "face", "back" };

        /// <summary>cosmetics.gd:10 SLOT_NAMES, in GDScript key order (head, face, back).</summary>
        public static GdDict<string, string> SlotNames => _slotNames;
        static readonly GdDict<string, string> _slotNames = new GdDict<string, string>
        {
            ["head"] = "Hats",
            ["face"] = "Face",
            ["back"] = "Back",
        };

        /// <summary>cosmetics.gd:14-60 ITEMS, in GDScript key order (ballcap first, golden_toilet last). Every number
        /// exactly as written (Vector3 components as float literals, e.g. 0.27f).</summary>
        public static GdDict<string, CosmeticItem> Items => _items;
        static readonly GdDict<string, CosmeticItem> _items = new GdDict<string, CosmeticItem>
        {
            ["ballcap"] = new CosmeticItem { Name = "Ball Cap", Slot = "head", Price = 60, W = 0.5, At = new Vector3(0f, 0.27f, 0f), Yaw = 90.0 },
            ["hardhat"] = new CosmeticItem { Name = "Hard Hat", Slot = "head", Price = 80, W = 0.52, At = new Vector3(0f, 0.26f, 0f), Yaw = 90.0 },
            ["beret"] = new CosmeticItem { Name = "Beret", Slot = "head", Price = 90, W = 0.512, At = new Vector3(0f, 0.33f, 0f) },
            ["farmercap"] = new CosmeticItem { Name = "Farmer Cap", Slot = "head", Price = 100, W = 0.477, At = new Vector3(0f, 0.3f, 0f) },
            ["bigcap"] = new CosmeticItem { Name = "Trucker Cap", Slot = "head", Price = 120, W = 0.449, At = new Vector3(0f, 0.26f, 0f) },
            ["strawhat"] = new CosmeticItem { Name = "Straw Hat", Slot = "head", Price = 150, W = 0.794, At = new Vector3(0f, 0.3f, 0f) },
            ["wizardcap"] = new CosmeticItem { Name = "Feather Cap", Slot = "head", Price = 180, W = 0.578, At = new Vector3(0f, 0.3f, 0f) },
            ["pot"] = new CosmeticItem { Name = "Cooking Pot", Slot = "head", Price = 120, W = 0.42, At = new Vector3(0f, 0.33f, 0f) },
            ["cone"] = new CosmeticItem { Name = "Traffic Cone", Slot = "head", Price = 150, W = 0.32, At = new Vector3(0f, 0.4f, 0f) },
            ["pancakes"] = new CosmeticItem { Name = "Pancake Stack", Slot = "head", Price = 140, W = 0.45, At = new Vector3(0f, 0.47f, 0f) },
            ["donut"] = new CosmeticItem { Name = "Donut Halo", Slot = "head", Price = 160, W = 0.29, At = new Vector3(0f, 0.62f, 0f) },
            ["armyhelmet"] = new CosmeticItem { Name = "Army Helmet", Slot = "head", Price = 200, W = 0.542, At = new Vector3(0f, 0.14f, 0f) },
            ["racinghelmet"] = new CosmeticItem { Name = "Racing Helmet", Slot = "head", Price = 300, W = 0.523, At = new Vector3(0f, -0.08f, 0f) },
            ["astrohelmet"] = new CosmeticItem { Name = "Space Helmet", Slot = "head", Price = 400, W = 0.569, At = new Vector3(0f, -0.1f, 0f) },
            ["pumpkinhead"] = new CosmeticItem { Name = "Pumpkin Head", Slot = "head", Price = 350, W = 0.8, At = new Vector3(0f, -0.12f, 0f) },
            ["bobcut"] = new CosmeticItem { Name = "Bob Cut", Slot = "head", Price = 120, W = 0.461, At = new Vector3(0f, -0.07f, 0.02f) },
            ["pigtails"] = new CosmeticItem { Name = "Pigtails", Slot = "head", Price = 120, W = 0.617, At = new Vector3(0f, 0.1f, 0.1f) },
            ["ponytail"] = new CosmeticItem { Name = "Ponytail", Slot = "head", Price = 120, W = 0.148, At = new Vector3(0f, 0.05f, 0.28f) },
            ["ears_a"] = new CosmeticItem { Name = "Cat Ears", Slot = "head", Price = 200, W = 0.471, At = new Vector3(0f, 0.36f, 0f) },
            ["ears_b"] = new CosmeticItem { Name = "Floppy Ears", Slot = "head", Price = 200, W = 0.95, At = new Vector3(0f, 0.25f, 0f) },
            ["ears_c"] = new CosmeticItem { Name = "Bear Ears", Slot = "head", Price = 200, W = 0.513, At = new Vector3(0f, 0.36f, 0f) },
            ["ears_d"] = new CosmeticItem { Name = "Bunny Ears", Slot = "head", Price = 250, W = 0.947, At = new Vector3(0f, 0.36f, 0f) },
            ["glasses"] = new CosmeticItem { Name = "Glasses", Slot = "face", Price = 50, W = 0.37, At = new Vector3(0f, 0.17f, -0.14f) },
            ["sunglasses"] = new CosmeticItem { Name = "Sunglasses", Slot = "face", Price = 90, W = 0.37, At = new Vector3(0f, 0.17f, -0.14f) },
            ["roundglasses"] = new CosmeticItem { Name = "Round Specs", Slot = "face", Price = 80, W = 0.379, At = new Vector3(0f, 0.14f, -0.13f) },
            ["retroglasses"] = new CosmeticItem { Name = "Retro Specs", Slot = "face", Price = 100, W = 0.379, At = new Vector3(0f, 0.14f, -0.13f) },
            ["facemask"] = new CosmeticItem { Name = "Oxygen Mask", Slot = "face", Price = 60, W = 0.36, At = new Vector3(0f, 0.03f, -0.16f) },
            ["beard"] = new CosmeticItem { Name = "Big Beard", Slot = "face", Price = 200, W = 0.401, At = new Vector3(0f, -0.1f, -0.1f) },
            ["snout"] = new CosmeticItem { Name = "Animal Snout", Slot = "face", Price = 180, W = 0.236, At = new Vector3(0f, 0.02f, -0.2f) },
            ["backpack"] = new CosmeticItem { Name = "Backpack", Slot = "back", Price = 100, W = 0.433, At = new Vector3(0f, -0.03f, 0.13f) },
            ["armypack"] = new CosmeticItem { Name = "Army Pack", Slot = "back", Price = 150, W = 0.421, At = new Vector3(0f, -0.03f, 0.13f) },
            ["adventurepack"] = new CosmeticItem { Name = "Adventure Pack", Slot = "back", Price = 200, W = 0.433, At = new Vector3(0f, -0.03f, 0.13f) },
            ["jetpack"] = new CosmeticItem { Name = "Jetpack", Slot = "back", Price = 500, W = 0.444, At = new Vector3(0f, -0.03f, 0.13f) },
            ["shield"] = new CosmeticItem { Name = "Shield", Slot = "back", Price = 250, W = 0.525, At = new Vector3(0f, -0.2f, 0.14f) },
            ["tail_a"] = new CosmeticItem { Name = "Fox Tail", Slot = "back", Price = 200, W = 0.148, At = new Vector3(0f, -0.3f, 0.14f) },
            ["tail_b"] = new CosmeticItem { Name = "Bunny Tail", Slot = "back", Price = 150, W = 0.169, At = new Vector3(0f, -0.27f, 0.12f) },
            ["dealer_visor"] = new CosmeticItem { Name = "Dealer Visor", Slot = "head", Price = 5000, W = 0.5, At = new Vector3(0f, 0.27f, 0f), Yaw = 90.0, Currency = "chips", Model = "ballcap", Tint = new Rgba(0.15f, 0.6f, 0.3f) },
            ["highroller_shades"] = new CosmeticItem { Name = "High Roller Shades", Slot = "face", Price = 10000, W = 0.37, At = new Vector3(0f, 0.17f, -0.14f), Currency = "chips", Model = "sunglasses", Tint = new Rgba(1.0f, 0.8f, 0.25f) },
            ["gold_jetpack"] = new CosmeticItem { Name = "Gold Jetpack", Slot = "back", Price = 25000, W = 0.444, At = new Vector3(0f, -0.03f, 0.13f), Currency = "chips", Model = "jetpack", Tint = new Rgba(1.0f, 0.8f, 0.25f) },
            ["sequin_helmet"] = new CosmeticItem { Name = "Sequin Helmet", Slot = "head", Price = 50000, W = 0.569, At = new Vector3(0f, -0.1f, 0f), Currency = "chips", Model = "astrohelmet", Tint = new Rgba(1.0f, 0.45f, 0.85f) },
            ["golden_toilet"] = new CosmeticItem { Name = "Golden Toilet Hat", Slot = "head", Price = 250000, W = 0.42, At = new Vector3(0f, 0.36f, 0f), Currency = "chips", Model = "furniture/toilet", Tint = new Rgba(1.0f, 0.82f, 0.3f) },
        };

        /// <summary>ICosmeticsCatalog.Slots: the same list as <see cref="SlotIds"/>.</summary>
        public IReadOnlyList<string> Slots => _slots;

        /// <summary>cosmetics.gd:72-73 valid.</summary>
        public bool Valid(string id) => _items.Has(id);

        /// <summary>cosmetics.gd:76-77 slot_of ("" for unknown ids).</summary>
        public string SlotOf(string id) => _items.TryGetValue(id, out var it) ? it.Slot : "";

        /// <summary>cosmetics.gd:80-81 price (0 for unknown ids).</summary>
        public long Price(string id) => _items.TryGetValue(id, out var it) ? it.Price : 0;

        /// <summary>cosmetics.gd:85-86 currency ("coins" for unknown ids and rows without "currency").</summary>
        public string Currency(string id) => _items.TryGetValue(id, out var it) ? it.Currency : "coins";

        /// <summary>cosmetics.gd:90-96 in_slot: ids of one slot, cheapest first, equal prices by id
        /// (sort_custom: use GdSort.Custom with the same comparison; string &lt; is ordinal).</summary>
        public List<string> InSlot(string slot)
        {
            var output = new List<string>();
            foreach (var kv in _items)
                if (kv.Value.Slot == slot)
                    output.Add(kv.Key);
            GdSort.Custom(output, (a, b) => _items[a].Price < _items[b].Price
                || (_items[a].Price == _items[b].Price && string.CompareOrdinal(a, b) < 0));
            return output;
        }

        /// <summary>
        /// cosmetics.gd:100-107 clean. <paramref name="outfit"/> is a loose value: a GdDict&lt;string, object?&gt; is an
        /// outfit; anything else (null, List, string, number, bool) gives an empty result. For each slot in SLOTS order:
        /// id = str(outfit.get(slot, "")) (use GdFormat.Str, so 3.0 becomes "3.0" and null "&lt;null&gt;"), kept only if
        /// it is an item of that slot.
        /// </summary>
        public GdDict<string, string> Clean(object? outfit)
        {
            var output = new GdDict<string, string>();
            if (outfit is GdDict<string, object?> d)
            {
                foreach (string slot in _slots)
                {
                    string id = GdFormat.Str(d.Get(slot, ""));
                    if (_items.TryGetValue(id, out var it) && it.Slot == slot)
                        output[slot] = id;
                }
            }
            return output;
        }
    }
}
