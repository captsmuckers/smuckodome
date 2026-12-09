using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>
    /// One row of games/artillery/weapons.gd LIST (weapons.gd:18-33). GDScript rows only have some keys; a key the row
    /// does not have is null here (the code reads them with <c>w.get(key, default)</c>: use <c>?? default</c> there).
    /// kind: "launched", "thrown", "hitscan", "strike", "jetpack", "plate", "skip" (weapons.gd:5-14).
    /// </summary>
    public sealed record WeaponRow
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Kind { get; init; } = "";
        /// <summary>-1 = unlimited, otherwise per squad per match.</summary>
        public int Ammo { get; init; } = -1;
        public double? Speed { get; init; }
        public double? Wind { get; init; }
        public int? Dmg { get; init; }
        public double? Radius { get; init; }
        public double? Knock { get; init; }
        public double? Bounce { get; init; }
        /// <summary>Thrown weapons: the default fuse in whole seconds (an int in GDScript).</summary>
        public int? Fuse { get; init; }
        public int? Shots { get; init; }
        public double? Range { get; init; }
        public int? Bombs { get; init; }
        public double? Spacing { get; init; }
        public double? Fuel { get; init; }
        public double? Len { get; init; }
        public double? Thick { get; init; }
        public double? Reach { get; init; }
        public Rgba Color { get; init; }
    }

    /// <summary>A map hazard's blast (weapons.gd:37-40 HAZARDS).</summary>
    public sealed record HazardRow
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public int Dmg { get; init; }
        public double Radius { get; init; }
        public double Knock { get; init; }
        /// <summary>Only mines have a trigger radius.</summary>
        public double? Trigger { get; init; }
        public double Fuse { get; init; }
    }

    /// <summary>games/artillery/weapons.gd: the arsenal as data. Code reads rows by <c>Id</c>; <c>Name</c> is only shown.</summary>
    public static class Weapons
    {
        /// <summary>weapons.gd:18-33 LIST.</summary>
        public static readonly IReadOnlyList<WeaponRow> List = new[]
        {
            new WeaponRow { Id = "rocket", Name = "Rocket Launcher", Kind = "launched", Ammo = -1,
                Speed = 30.0, Wind = 1.0, Dmg = 45, Radius = 2.6, Knock = 14.0, Color = new Rgba(0.35f, 0.4f, 0.3f) },
            new WeaponRow { Id = "grenade", Name = "Frag Grenade", Kind = "thrown", Ammo = -1,
                Speed = 20.0, Wind = 0.0, Dmg = 50, Radius = 2.6, Knock = 14.0, Bounce = 0.45, Fuse = 3,
                Color = new Rgba(0.25f, 0.32f, 0.2f) },
            new WeaponRow { Id = "shotgun", Name = "Combat Shotgun", Kind = "hitscan", Ammo = -1, Shots = 2,
                Range = 36.0, Dmg = 25, Radius = 0.9, Knock = 12.0, Color = new Rgba(0.3f, 0.22f, 0.15f) },
            new WeaponRow { Id = "airstrike", Name = "Airstrike", Kind = "strike", Ammo = 1, Bombs = 5, Spacing = 1.8,
                Wind = 0.35, Dmg = 30, Radius = 2.2, Knock = 11.0, Color = new Rgba(0.5f, 0.5f, 0.55f) },
            new WeaponRow { Id = "jetpack", Name = "Jump Pack", Kind = "jetpack", Ammo = 2, Fuel = 5.0, Color = new Rgba(0.6f, 0.55f, 0.2f) },
            new WeaponRow { Id = "plate", Name = "Steel Plate", Kind = "plate", Ammo = 2, Len = 3.0, Thick = 0.45, Reach = 7.0,
                Color = new Rgba(0.55f, 0.58f, 0.62f) },
            new WeaponRow { Id = "skip", Name = "Hold Position", Kind = "skip", Ammo = -1, Color = new Rgba(0.5f, 0.5f, 0.5f) },
        };

        /// <summary>weapons.gd:37-40 HAZARDS (order: mine, drum).</summary>
        public static readonly GdDict<string, HazardRow> Hazards = new GdDict<string, HazardRow>
        {
            ["mine"] = new HazardRow { Id = "mine", Name = "Land Mine", Dmg = 45, Radius = 2.2, Knock = 13.0, Trigger = 1.4, Fuse = 1.0 },
            ["drum"] = new HazardRow { Id = "drum", Name = "Fuel Drum", Dmg = 50, Radius = 3.0, Knock = 15.0, Fuse = 0.2 },
        };

        /// <summary>weapons.gd:43-47 index_of: -1 when unknown.</summary>
        public static int IndexOf(string id)
        {
            for (int i = 0; i < List.Count; i++)
                if (List[i].Id == id)
                    return i;
            return -1;
        }

        /// <summary>weapons.gd:50-51 get_w: the index is clamped into the list.</summary>
        public static WeaponRow GetW(int i) => List[(int)GdMath.ClampI(i, 0, List.Count - 1)];

        /// <summary>weapons.gd:54-56 by_id: null where GDScript returned {}.</summary>
        public static WeaponRow? ById(string id)
        {
            int i = IndexOf(id);
            return i >= 0 ? List[i] : null;
        }

        /// <summary>weapons.gd:60-64 locker: a squad's starting locker, weapon index -&gt; rounds left (-1 = unlimited).</summary>
        public static GdDict<int, int> Locker()
        {
            var d = new GdDict<int, int>();
            for (int i = 0; i < List.Count; i++)
                d[i] = List[i].Ammo;
            return d;
        }
    }
}
