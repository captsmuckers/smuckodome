using System;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>One animal's numbers (animals.gd:17-42 STATS): name, weight (knockback taken is divided by it; body
    /// mass 60 kg x weight), top walking speed (m/s), attack cooldown (s), top, the prompt's key chips and the long
    /// description (both with {slap}/{jump} control tokens).</summary>
    public sealed record CcAnimalStats(string Name, double Weight, double Speed, double Cd, double Top, string Keys, string Line);

    /// <summary>games/critter_court/animals.gd:1-69, the data half: the eight animals plus Pete the Possum (the look
    /// builder, animals.gd:70-323, is client side: P4-CC-17).</summary>
    public static class CcAnimals
    {
        /// <summary>animals.gd:10 KINDS.</summary>
        public static readonly string[] Kinds = { "bee", "skunk", "chicken", "goat", "snail", "spider", "pig", "beetle" };

        /// <summary>animals.gd:11 PETE: the index used for Pete's look.</summary>
        public const int Pete = 8;

        /// <summary>animals.gd:17-42 STATS, in KINDS order.</summary>
        public static readonly CcAnimalStats[] Stats =
        {
            new CcAnimalStats("BEE", 0.6, 7.5, 1.3, 0.34, "{slap} sting dash    hold {jump} hover",
                "{slap} STING DASH (5 m dash, hard shove)   hold {jump} in the air to HOVER back to the ring"),
            new CcAnimalStats("SKUNK", 1.15, 6.5, 2.0, 0.25, "{slap} stink cloud    {jump} hop",
                "{slap} STINK CLOUD (enemies inside get DIZZY: mirrored controls)   {jump} hop"),
            new CcAnimalStats("CHICKEN", 0.75, 6.2, 1.1, 0.5, "{slap} peck    {jump} flap",
                "{slap} PECK FLURRY (4 pecks, the last one shoves)   {jump} up to 3 times in the air"),
            new CcAnimalStats("GOAT", 1.6, 5.2, 2.0, 0.55, "hold {slap} charge    {jump} hop",
                "hold {slap} to wind up, let go to CHARGE (the ring-out king)   {jump} hop"),
            new CcAnimalStats("SNAIL", 1.4, 3.6, 2.0, 0.5, "hold {slap} shell",
                "hold {slap} to hide in your SHELL: nothing can shove you, chargers bounce off   (no jumping)"),
            new CcAnimalStats("SPIDER", 0.9, 6.0, 3.0, 0.25, "{slap} web    hold {jump} cling",
                "{slap} WEB SHOT: roots them, then yanks them to you   hold {jump} off the edge to CLING"),
            new CcAnimalStats("PIG", 1.8, 5.0, 2.5, 0.45, "{jump} + {slap} belly flop    {slap} shove",
                "{jump} then {slap} in the air: BELLY FLOP shockwave   {slap} on the ground: shove"),
            new CcAnimalStats("DUNG BEETLE", 1.5, 5.0, 1.6, 0.35, "{slap} kick ball    {jump} hop",
                "{slap} KICK your dung ball (it rolls back to you and flattens everyone)   {jump} hop"),
        };

        /// <summary>animals.gd:43 PETE_STATS (no key chips or line).</summary>
        public static readonly CcAnimalStats PeteStats = new CcAnimalStats("PETE THE POSSUM", 1.4, 3.8, 2.0, 0.3, "", "");

        /// <summary>animals.gd:58-61 stats: Pete for PETE, else the kind clamped to 0..7.</summary>
        public static CcAnimalStats StatsOf(int kind) => kind == Pete ? PeteStats : Stats[Math.Clamp(kind, 0, Kinds.Length - 1)];

        /// <summary>game.gd:2110 VOICES: the voice.gd preset per kind (voice_fx).</summary>
        public static readonly string[] Voices = { "helium", "muffled", "helium", "panic", "muffled", "zapped", "radio", "radio" };

        /// <summary>animals.gd:64-65 label.</summary>
        public static string Label(int kind) => StatsOf(kind).Name;
    }
}
