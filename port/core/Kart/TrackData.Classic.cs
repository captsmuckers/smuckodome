using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>P4-KART-04: the list of tracks. The three original tracks' own data is gone: court is TrackData.Speedway.cs now,
    /// alley TrackData.Gridlock.cs, park TrackData.Park.cs.</summary>
    public static partial class KartTracks
    {
        public static readonly string[] Ids = { "court", "park", "alley", "beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space" };

        /// <summary>A new track of this id, set up (define, cum, lap_len, auto pads); null for an unknown id.</summary>
        public static KartTrack? Make(string id)
        {
            KartTrack? t = id switch
            {
                "court" => new CourtTrack(), "park" => new ParkTrack(), "alley" => new AlleyTrack(),
                "beach" => new BeachTrack(), "jungle" => new JungleTrack(), "factory" => new FactoryTrack(),
                "harbour" => new HarbourTrack(), "snow" => new SnowTrack(), "neon" => new NeonTrack(),
                "haunted" => new HauntedTrack(), "volcano" => new VolcanoTrack(), "space" => new SpaceTrack(),
                _ => null,
            };
            t?.Setup();
            return t;
        }
    }
}
