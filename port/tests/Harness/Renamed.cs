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

        /// <summary>EVIDENCE ROOM (2026-12-23, once Just a Lamp): what one hides as in a police store.</summary>
        public static readonly (string Old, string New)[] Evidence =
        {
            ("\"Toilet\"", "\"Safe\""), ("JUST A TOILET\"", "JUST A SAFE\""), ("(the toilet)", "(the safe)"),
            ("\"Plant\"", "\"Dummy\""), ("JUST A PLANT\"", "JUST A DUMMY\""), ("(the plant)", "(the dummy)"),
            ("\"Fridge\"", "\"Locker\""), ("JUST A FRIDGE\"", "JUST A LOCKER\""), ("(the fridge)", "(the locker)"),
            ("\"Stove\"", "\"Tool chest\""), ("JUST A STOVE\"", "JUST A TOOL CHEST\""), ("(the stove)", "(the tool chest)"),
            ("\"Washer\"", "\"Money pallet\""), ("JUST A WASHER\"", "JUST A MONEY PALLET\""), ("(the washer)", "(the money pallet)"),
            ("\"Speaker\"", "\"Gas bottle\""), ("JUST A SPEAKER\"", "JUST A GAS BOTTLE\""), ("(the speaker)", "(the gas bottle)"),
            ("\"Gnome\"", "\"Bust\""), ("JUST A GNOME\"", "JUST A BUST\""), ("(the gnome)", "(the bust)"),
            ("\"Grill\"", "\"Still\""), ("JUST A GRILL\"", "JUST A STILL\""), ("(the grill)", "(the still)"),
            ("\"Lounge chair\"", "\"Armchair\""), ("JUST A LOUNGE CHAIR\"", "JUST AN ARMCHAIR\""), ("(the lounge chair)", "(the armchair)"),
            ("\"Microwave\"", "\"Gun case\""), ("JUST A MICROWAVE\"", "JUST A GUN CASE\""), ("(the microwave)", "(the gun case)"),
        };

        /// <summary>PAWN SHOP (2026-12-23, once Yard Sale): what it sells and who buys.</summary>
        public static readonly (string Old, string New)[] Pawn =
        {
            ("\"Radio\"", "\"Boombox\""), ("HALF PRICE: RADIO\"", "HALF PRICE: BOOMBOX\""), ("\"Radio (", "\"Boombox ("),
            ("\"Potted plant\"", "\"Case of gin\""), ("HALF PRICE: POTTED PLANT\"", "HALF PRICE: CASE OF GIN\""), ("\"Potted plant (", "\"Case of gin ("),
            ("\"Gnome\"", "\"Bronze head\""), ("HALF PRICE: GNOME\"", "HALF PRICE: BRONZE HEAD\""), ("\"Gnome (", "\"Bronze head ("),
            ("\"Lamp\"", "\"Water pipe\""), ("HALF PRICE: LAMP\"", "HALF PRICE: WATER PIPE\""), ("\"Lamp (", "\"Water pipe ("),
            ("\"Speaker\"", "\"One-armed bandit\""), ("HALF PRICE: SPEAKER\"", "HALF PRICE: ONE-ARMED BANDIT\""), ("\"Speaker (", "\"One-armed bandit ("),
            ("\"TV\"", "\"Strongbox\""), ("HALF PRICE: TV\"", "HALF PRICE: STRONGBOX\""), ("\"TV (", "\"Strongbox ("),
            ("\"Helium balloon\"", "\"Skull balloon\""), ("HALF PRICE: HELIUM BALLOON\"", "HALF PRICE: SKULL BALLOON\""), ("\"Helium balloon (", "\"Skull balloon ("),
            ("\"Golden Flamingo\"", "\"Golden cobra\""), ("HALF PRICE: GOLDEN FLAMINGO\"", "HALF PRICE: GOLDEN COBRA\""), ("\"Golden Flamingo (", "\"Golden cobra ("),
            ("GOLDEN FLAMINGO  $", "GOLDEN COBRA  $"), ("BARGAIN BARB!", "VINNIE THE FENCE!"), ("RAIN IN ", "SPRINKLERS IN "), ("\"RAIN!\"", "\"SPRINKLERS!\""), ("\"SOGGY x", "\"WET x"),
        };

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
