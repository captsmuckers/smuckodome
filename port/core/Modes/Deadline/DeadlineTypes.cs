using System.Collections.Generic;

namespace SmuckoDome.Core.Modes.Deadline
{
    /// <summary>One WEAPONS row (game.gd:98-124): damage, cooldown, magazine (-1 = melee), reserve, reload s, kind,
    /// push, and the optional range / pierce / pellets / wall price / refill price (null = not in the row).</summary>
    public sealed record DlWeapon(double Dmg, double Cd, int Mag, int Res, double Rl, string Kind, double Push)
    {
        public double? Rng { get; init; }
        public int? Pierce { get; init; }
        public int? Pellets { get; init; }
        public int? Price { get; init; }
        public int? Refill { get; init; }
    }

    /// <summary>One GUN_SFX row (game.gd:126-130): event, pitch, size.</summary>
    public sealed record DlSfx(string Event, double Pitch, double Size);

    /// <summary>One PERK_INFO row (game.gd:161-169): price, model, look (bottle / pills / shot), what it does.</summary>
    public sealed record DlPerk(int Price, string Model, string Look, string What);

    /// <summary>A carried weapon (a slot dict: "w", "ammo", "res" (absent = 0), "up" = an AUGMENTOR copy).</summary>
    public sealed class DlGun
    {
        public string W = "";
        public int Ammo;
        public int? Res;
        public bool Up;
    }

    /// <summary>The parts of a player's state (pl[pid]) these rules read: perks, weapon slots, the reload timer.</summary>
    public sealed class DlPlayer
    {
        public List<string> Perks = new List<string>();
        public List<DlGun> Slots = new List<DlGun>();
        public double Rl;
    }

    /// <summary>A crate (Black Budget box) as _box_state reads it: spot, state, item, owner, timer.</summary>
    public sealed class DlBox
    {
        public int Spot;
        public string State = "idle";
        public string Item = "";
        public int Owner;
        public double T;
    }
}
