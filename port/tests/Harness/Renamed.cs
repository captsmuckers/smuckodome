using System.Collections.Generic;
using System.Text.Json;

namespace SmuckoDome.Core.Tests.Harness
{
    /// <summary>Names the Unity port changed on the owner's word, for the golden data Godot recorded with the old ones: a test
    /// passes <c>names: Renamed.Kart</c> to <see cref="Golden.Run"/> and the recorded answers are read with the new names in
    /// them. Everything else is compared as it was recorded.</summary>
    public static class Renamed
    {
        /// <summary>Kart (2026-12-21): old, new, in every spelling the texts use. (Paintball's CUL-DE-SAC SHOWDOWN keeps its name.)</summary>
        public static readonly (string Old, string New)[] Kart =
        {
            ("CUL-DE-SAC CUP", "SMUCKODOME GRAND PRIX"), ("Cul-de-sac Cup", "Smuckodome Grand Prix"),
            ("PICNIC CUP", "ROOKIE CUP"), ("Picnic Cup", "Rookie Cup"),
            // (the how-to's line about the countdown: start lights now, Core/Kart/KartStart.cs)
            ("Floor it just as the 1 shows for a rocket start (too early floods it).", "Floor it on YELLOW for a rocket start (before the red light it floods)."),
            // (the suburb is gone from Kart's words, on the owner's word)
            ("Race round the neighbourhood in a go-kart: the best-placed human across the line wins (alone with the CPU neighbours, only 1st place counts).",
                "A grand prix for people who shouldn't be driving: the best-placed human across the line wins (alone with the CPU drivers, only 1st place counts)."),
            ("The neighbours took the cup.", "The computers took the cup. They felt nothing."),
            ("No human finished. The neighbours are insufferable now.", "No human finished. The computers are being gracious about it, which is worse."),
            ("Menace to the neighbourhood", "Uninsurable"),
            ("MAPLE COURT", "SMUCKODOME SPEEDWAY"), ("BACK ALLEY 500", "GRIDLOCK"), ("Back Alley 500", "Gridlock"),
            ("GIZMO WORKS", "BOOM & SONS"), ("Gizmo Works", "Boom & Sons"),
            // (the cup's track, by its neighbour, and Kart's own choice, by its one player: Paintball's PINECONE PARK, from 6, keeps
            // its name)
            ("\"id\":\"park\",\"lo\":1,\"name\":\"PINECONE PARK\"", "\"id\":\"park\",\"lo\":1,\"name\":\"STAMPEDE VALLEY\""),
            ("\"PINECONE PARK\",\"PIRATE COVE\"", "\"STAMPEDE VALLEY\",\"PIRATE COVE\""),
        };

        /// <summary>The casino's grown-up names (2026-12-23): signs, titles and help.</summary>
        public static readonly (string Old, string New)[] Casino =
        {
            ("Aunt Dot just runs the clock.", "The house just runs the clock."),
            ("Three golden toilets win", "Three golden skulls win"),
            ("A hot dog pays 2x;", "A cherry pays 2x;"),
            ("6x, GRANDMA 12x", "6x, COUNTESS 12x"),
            ("GRANDMA also buys everyone", "COUNTESS also buys everyone"),
            ("Beat Grandma's hand", "Beat the Countess's hand"),
            ("BALLOON POP", "BLOWOUT"),
            ("TREEHOUSE CLIMB", "FIRE ESCAPE"),
            ("Climb the treehouse a board at a time. A rotten board drops you in the leaves.", "Climb a rusty fire escape a step at a time. A bad step drops you in the trash."),
            ("Press a BOARD button to step up a row;", "Press a STEP button to go up a row;"),
            ("CROSS THE STREET", "JAYWALK"),
            ("Hop the kid across 8 lanes of toy traffic.", "Walk a drunk home across 8 lanes of night traffic."),
            ("STEP hops one lane;", "STEP crosses one lane;"),
            ("A car means BONK: the stake is gone.", "A car means the stake is gone."),
            ("The ice cream truck waits on the far side.", "The crosswalk was right there."),
            // (the pinball machine: bootleg whiskey at night)
            ("COSMIC\\nCOOKOUT", "MOONSHINE\\nRUN"),
            ("B-B-Q!", "R-Y-E!"),
            ("SHOOT THE GRILL", "SHOOT THE STILL"),
            ("SKY RAMP\\n", "RIDGE RAMP\\n"),
            ("BUNS FLIPPED", "TRUCK LOADED"),
            ("COSMIC COOKOUT", "MOONSHINE RUN"),
            ("B-B-Q lanes raise", "R-Y-E lanes raise"),
            ("the SKY RAMP lights LOCK; 2 locks in the GRILL", "the RIDGE RAMP lights LOCK; 2 locks in the STILL"),
            ("LIGHT THE COALS", "LIGHT THE STILL"),
            ("FLIP THE BUNS", "LOAD THE TRUCK"),
            ("ORBIT THE YARD", "LAP THE COUNTY"),
            ("SKY RAMP RUN", "OUTRUN THE LAW"),
            ("HIT THE LANES", "TAKE BACK ROADS"),
            // (the derby's sixth snail, the Big Spin's 12x, the pinball ranks)
            ("DOT JR.", "HANGOVER"), ("[\"GRANDMA\",12,2]", "[\"COUNTESS\",12,2]"),
            ("BACKYARD ROOKIE", "BARFLY"),
            ("LAWN RANGER", "REGULAR"),
            ("PATIO PILOT", "HUSTLER"),
            ("GRILL SERGEANT", "CARD SHARP"),
            ("PITMASTER", "HIGH ROLLER"),
            ("SPACE CHEF", "PIT BOSS"),
            ("COSMIC GRILLMASTER", "HOUSE LEGEND"),
        };

        /// <summary>The slot reels' symbols, id by id.</summary>
        public static readonly (string Old, string New)[] Slots =
        {
            ("\"HOT DOG\"", "\"CHERRY\""), ("\"DONUT\"", "\"HORSESHOE\""), ("\"PIE\"", "\"DICE\""), ("\"BURGER\"", "\"WHISKEY\""),
            ("\"CAKE\"", "\"DIAMOND\""), ("\"TOILET\"", "\"GOLDEN SKULL\""),
        };

        /// <summary>The scratch card's.</summary>
        public static readonly (string Old, string New)[] Scratch = { ("GNOME", "LIPS"), ("PIE", "DICE"), ("FLAMINGO", "ACE"), ("BISCUIT", "BONES"), ("TOILET", "SKULL") };

        /// <summary>The recorded JSON with each old name read as the new one.</summary>
        public static JsonElement Read(JsonElement recorded, IEnumerable<(string Old, string New)> names)
        {
            string s = recorded.GetRawText(), t = s;
            foreach (var (a, b) in names)
                t = t.Replace(a, b);
            return t == s ? recorded : JsonDocument.Parse(t).RootElement;
        }
    }
}
