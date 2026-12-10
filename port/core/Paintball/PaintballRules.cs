using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>The HUD dictionary (paintball.gd:1899-1916 hud): "pb" 12 ints, "pbp" the active problems, "center" or null.</summary>
    public sealed record PbHud(int[] Pb, int[] Pbp, string? Center);

    /// <summary>
    /// scripts/modes/paintball.gd, the pure rules, part A (card P4-PB-02): constants, map data, spawn / home / deck
    /// points, settings, buttons and the bucket refill, round length, prompts, HUD, results, the client spread,
    /// unstuck. Parts B (PaintballRules.Round.cs), C (PaintballRules.Players.cs), the codecs (PaintballCodec.cs), the
    /// problems (PaintballProblems.cs) and the bot graph (PbNav.cs) are their own cards.
    /// Golden: port/golden/paintball_rules/{consts,maps,misc,jet,hud,spread}.json.
    /// </summary>
    public static partial class PaintballRules
    {
        /// <summary>paintball.gd:42</summary>
        public const double ShotSpeed = 30.0;
        /// <summary>paintball.gd:43</summary>
        public const double ShotG = 6.0;
        /// <summary>paintball.gd:44</summary>
        public const double ElevBias = 22.0;
        /// <summary>paintball.gd:45</summary>
        public const double AssistDeg = 9.0;
        /// <summary>paintball.gd:46</summary>
        public const double AssistRange = 30.0;
        /// <summary>paintball.gd:48</summary>
        public const double RoundTimeDefault = 90.0;
        /// <summary>paintball.gd:49</summary>
        public const double PauseTime = 4.0;
        /// <summary>paintball.gd:50</summary>
        public const double OutToDeck = 2.2;
        /// <summary>paintball.gd:51 seconds without a hit before paint health comes back...</summary>
        public const double RegenDelay = 4.5;
        /// <summary>paintball.gd:52 ...at this many HP per second.</summary>
        public const double RegenRate = 14.0;
        /// <summary>paintball.gd:53 HP per second in the kiddie pool.</summary>
        public const double PoolHeal = 25.0;
        /// <summary>paintball.gd:54 a sprinkler soak / a friendly water balloon.</summary>
        public const double WashHeal = 30.0;
        /// <summary>paintball.gd:55 profiles.gd MOVE.shooter.ads: walk speed x while aiming down sights.</summary>
        public const double AdsSpeed = 0.55;
        /// <summary>paintball.gd:56</summary>
        public const double CrouchSpeed = 0.5;
        /// <summary>paintball.gd:57</summary>
        public const double SlideTime = 0.65;
        /// <summary>paintball.gd:58</summary>
        public const double SlideCd = 0.9;
        /// <summary>paintball.gd:59</summary>
        public const double DiveCd = 1.4;
        /// <summary>paintball.gd:60</summary>
        public const double JugRespawn = 15.0;
        /// <summary>paintball.gd:61</summary>
        public const double WeaponRespawn = 20.0;
        /// <summary>paintball.gd:62</summary>
        public const double BigHeadTime = 15.0;
        /// <summary>paintball.gd:63 buttons this mode uses itself while your marker is out (2|4|8|32|64|128|256).</summary>
        public const int ButtonsMine = 2 | 4 | 8 | 32 | 64 | 128 | 256;
        /// <summary>paintball.gd:64</summary>
        public static readonly string[] Problems = { "sprinklers", "dog", "blower", "mower", "storm", "supply" };
        /// <summary>paintball.gd:65-66</summary>
        public static readonly GdDict<string, string> ProblemNames = new GdDict<string, string>
        {
            ["sprinklers"] = "SPRINKLERS", ["dog"] = "BISCUIT", ["blower"] = "LEAF BLOWER", ["mower"] = "ROBO-MOWER",
            ["storm"] = "THUNDERSTORM", ["supply"] = "SUPPLY DROPS",
        };
        /// <summary>paintball.gd:67</summary>
        public static readonly GdDict<string, string> CrateNames = new GdDict<string, string>
        {
            ["slugger"] = "SLUGGER", ["splatter"] = "SPLATTER", ["bighead"] = "BIG HEAD", ["jug"] = "PAINT",
        };
        /// <summary>paintball.gd:68</summary>
        public static readonly GdDict<string, Rgba> CrateColors = new GdDict<string, Rgba>
        {
            ["slugger"] = new Rgba(1.0f, 0.8f, 0.15f), ["splatter"] = new Rgba(1.0f, 0.35f, 0.75f),
            ["bighead"] = new Rgba(0.55f, 0.95f, 0.4f), ["jug"] = new Rgba(0.9f, 0.95f, 1.0f),
        };
        /// <summary>paintball.gd:71 m/s up off a trampoline.</summary>
        public const double TrampV = 10.5;
        /// <summary>paintball.gd:73 seconds between strikes.</summary>
        public static readonly double[] BoltEvery = { 3.5, 5.5 };
        /// <summary>paintball.gd:74 chance a strike is aimed near someone.</summary>
        public const double BoltAimed = 0.35;
        /// <summary>paintball.gd:75 seconds the ring shows before it strikes.</summary>
        public const double BoltWarn = 2.4;
        /// <summary>paintball.gd:76 ring radius (the strike reaches 2.8 m).</summary>
        public const double BoltR = 2.6;
        /// <summary>paintball.gd:77</summary>
        public const double BoltPlayerCd = 15.0;
        /// <summary>paintball.gd:78 a shove, never a knock-down.</summary>
        public const double BoltShove = 4.5;
        /// <summary>paintball.gd:81 HP per second.</summary>
        public const double OtDrip = 6.0;
        /// <summary>paintball.gd:82</summary>
        public const double OtMax = 20.0;
        /// <summary>paintball.gd:83</summary>
        public const double BalloonCd = 4.0;
        /// <summary>paintball.gd:84</summary>
        public const double BalloonRefill = 3.0;
        /// <summary>paintball.gd:85 reserve paint per second while you hold LMB on your base's paint bucket.</summary>
        public const double BucketRate = 40.0;
        /// <summary>paintball.gd:86</summary>
        public const int DogHits = 4;
        /// <summary>paintball.gd:87</summary>
        public const double DogImmune = 20.0;
        /// <summary>paintball.gd:88</summary>
        public const double DogChaseMax = 6.0;

    }
}
