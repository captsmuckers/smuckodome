using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Feel
{
    /// <summary>scripts/feel/profiles.gd:27 MOVE row (speeds in m/s, times in seconds; field docs at profiles.gd:13-25).</summary>
    public sealed record MoveProfile
    {
        public double Walk { get; init; }
        public double Sprint { get; init; }
        public double Accel { get; init; }
        public double TFull { get; init; }
        public double TStop { get; init; }
        public double Strafe { get; init; }
        public double Back { get; init; }
        /// <summary>"move" = the body turns to where it moves; "aim" = always faces where the camera aims.</summary>
        public string Turn { get; init; } = "move";
        public double TurnGain { get; init; }
        public double TurnMax { get; init; }
        public double AirSteer { get; init; }
        public double Ads { get; init; }
    }

    /// <summary>scripts/feel/profiles.gd:48 CAM row (field docs at profiles.gd:37-47). Shoulder offsets are Godot
    /// Vector2 (32-bit): metres right, up.</summary>
    public sealed record CamProfile
    {
        public double Fov { get; init; }
        public double Follow { get; init; }
        public double SpeedFov { get; init; }
        public double Lead { get; init; }
        public double FallDrop { get; init; }
        public double Dist { get; init; }
        public double Pitch { get; init; }
        public Vector2 Shoulder { get; init; }
        public Vector2 ShoulderAds { get; init; }
    }

    /// <summary>
    /// scripts/feel/profiles.gd: movement and camera profiles per genre. A mode picks one by name with
    /// <c>move_profile</c> (default "party"). Party modes must not get crisper: the wobble is the joke.
    /// </summary>
    public static class Profiles
    {
        /// <summary>profiles.gd:27-34 MOVE (order: party, shooter, platformer).</summary>
        public static readonly GdDict<string, MoveProfile> Move = new GdDict<string, MoveProfile>
        {
            ["party"] = new MoveProfile { Walk = 5.5, Sprint = 1.45, Accel = 14.0, TFull = 0.0, TStop = 0.0, Strafe = 1.0, Back = 1.0,
                Turn = "move", TurnGain = 14.0, TurnMax = 16.0, AirSteer = 18.0, Ads = 1.0 },
            ["shooter"] = new MoveProfile { Walk = 4.8, Sprint = 6.8 / 4.8, Accel = 14.0, TFull = 0.10, TStop = 0.08, Strafe = 0.9, Back = 0.8,
                Turn = "aim", TurnGain = 30.0, TurnMax = 30.0, AirSteer = 9.0, Ads = 0.55 },
            ["platformer"] = new MoveProfile { Walk = 6.0, Sprint = 8.5 / 6.0, Accel = 14.0, TFull = 0.15, TStop = 0.12, Strafe = 1.0, Back = 1.0,
                Turn = "move", TurnGain = 30.0, TurnMax = 32.0, AirSteer = 18.0, Ads = 1.0 },
        };

        /// <summary>profiles.gd:48-55 CAM.</summary>
        public static readonly GdDict<string, CamProfile> Cam = new GdDict<string, CamProfile>
        {
            ["party"] = new CamProfile { Fov = 62.0, Follow = 14.0, SpeedFov = 0.0, Lead = 0.0, FallDrop = 0.0,
                Dist = 7.5, Pitch = -22.0, Shoulder = Vector2.Zero, ShoulderAds = Vector2.Zero },
            ["shooter"] = new CamProfile { Fov = 62.0, Follow = 40.0, SpeedFov = 4.0, Lead = 0.0, FallDrop = 0.0,
                Dist = 2.1, Pitch = -5.0, Shoulder = new Vector2(0.78f, -0.22f), ShoulderAds = new Vector2(0.95f, -0.1f) },
            ["platformer"] = new CamProfile { Fov = 66.0, Follow = 10.0, SpeedFov = 5.0, Lead = 1.2, FallDrop = 0.9,
                Dist = 9.0, Pitch = -14.0, Shoulder = Vector2.Zero, ShoulderAds = Vector2.Zero },
        };

        /// <summary>profiles.gd:59-63 name_of(mode), taking the mode's <c>move_profile</c> value (null = the mode has
        /// none, or there is no mode): "party" when it is null or not a MOVE key.</summary>
        public static string NameOf(string? moveProfile) =>
            moveProfile != null && Move.Has(moveProfile) ? moveProfile : "party";

        /// <summary>profiles.gd:66-67 move(mode).</summary>
        public static MoveProfile MoveOf(string? moveProfile) => Move[NameOf(moveProfile)];

        /// <summary>profiles.gd:70-71 cam(mode).</summary>
        public static CamProfile CamOf(string? moveProfile) => Cam[NameOf(moveProfile)];
    }
}
