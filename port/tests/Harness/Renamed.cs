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
