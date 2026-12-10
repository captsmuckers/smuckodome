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

        /// <summary>maps.gd make(id) + maps/&lt;id&gt;.gd _init: the map's data (an unknown id makes the backyard).</summary>
        public static PbMapData MakeMap(string id) => throw new NotImplementedException();

        /// <summary>pb_map.gd spawn_point(t, k): global randf_range for the jitter.</summary>
        public static Vector3 MapSpawnPoint(PbMapData m, int t, int k, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>pb_map.gd deck_point(side): global randf_range.</summary>
        public static Vector3 MapDeckPoint(PbMapData m, double side, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>pb_map.gd supports(problem).</summary>
        public static bool MapSupports(PbMapData m, string problem) => throw new NotImplementedException();

        /// <summary>paintball.gd:430-438 _fresh: a fresh loadout (the shot count carries over).</summary>
        public static PbPlayer Fresh(PbState s, int pid) => throw new NotImplementedException();

        /// <summary>paintball.gd:440-441 _ps.</summary>
        public static PbPlayer Ps(PbState s, int pid) => throw new NotImplementedException();

        /// <summary>mode.gd:290-295 players(): the bodies in game.players_by_peer order.</summary>
        public static List<PbBody> Players(PbState s) => throw new NotImplementedException();

        /// <summary>mode.gd:651-656 team_players(t).</summary>
        public static List<PbBody> TeamPlayers(PbState s, int t) => throw new NotImplementedException();

        /// <summary>mode.gd:520-525 team_ids(t).</summary>
        public static List<int> TeamIds(PbState s, int t) => throw new NotImplementedException();

        /// <summary>paintball.gd:232-233 spawn_data -> mode.gd team_spawn_data: (team, hat colour).</summary>
        public static (int Team, Rgba Hat) SpawnData(PbState s, int pid) => throw new NotImplementedException();

        /// <summary>paintball.gd:236-237 spawn_point.</summary>
        public static Vector3 SpawnPoint(PbState s, int pid, int idx, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>paintball.gd:241-244 home_dir.</summary>
        public static Vector3 HomeDir(PbState s, int team, Vector3 from) => throw new NotImplementedException();

        /// <summary>paintball.gd:247-248 _deck_point.</summary>
        public static Vector3 DeckPoint(PbState s, double side, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>paintball.gd:253-261 settings(): the pre-match rows (loose: the prematch layer reads them).</summary>
        public static List<GdDict<string, object?>> Settings() => throw new NotImplementedException();

        /// <summary>paintball.gd:264-265 wins_needed.</summary>
        public static int WinsNeeded(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:547-553 round_time.</summary>
        public static double RoundTime(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:337-341 button_enabled.</summary>
        public static bool ButtonEnabled(PbState s, int pid, string bid) => throw new NotImplementedException();

        /// <summary>paintball.gd:349-362 on_hold: the bucket refill.</summary>
        public static void OnHold(PbState s, int pid, string bid, double dt) => throw new NotImplementedException();

        /// <summary>paintball.gd:538-544 alive_of.</summary>
        public static int AliveOf(PbState s, int t) => throw new NotImplementedException();

        /// <summary>paintball.gd:1020-1021 _wname.</summary>
        public static string WName(PbState s, int pid) => throw new NotImplementedException();

        /// <summary>paintball.gd:1443-1444 jet_angle.</summary>
        public static double JetAngle(int i, double phase) => throw new NotImplementedException();

        /// <summary>paintball.gd:2903-2906 unstuck_point (modeDefault = mode.gd unstuck_point, the super call).</summary>
        public static Vector3 UnstuckPoint(PbState s, PbBody p, GodotGlobalRandom g, Func<PbBody, Vector3> modeDefault)
            => throw new NotImplementedException();

        /// <summary>paintball.gd:2909-2915 unstuck_allowed ("" = allowed).</summary>
        public static string UnstuckAllowed(PbState s, PbBody p) => throw new NotImplementedException();

        /// <summary>paintball.gd:1899-1916 hud.</summary>
        public static PbHud Hud(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:1875-1892 prompt_for (client: _st, pred_mag, _cl_t, Controls.using_pad).</summary>
        public static string PromptFor(PbClient c, int pid) => throw new NotImplementedException();

        /// <summary>paintball.gd:1919-1921 records_stats labels: (outs, hits).</summary>
        public static (string Outs, string Hits) RecordsLabels() => throw new NotImplementedException();

        /// <summary>paintball.gd:1924-1946 results_text (awards and notes into s.Scoring).</summary>
        public static string ResultsText(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:1949-1953 _nm.</summary>
        public static string Nm(PbState s, int pid) => throw new NotImplementedException();

        /// <summary>
        /// paintball.gd:2520-2535 my_spread. me = the body of my peer id (null: none; _me() is also null when
        /// !c.Multiplayer, which MySpread checks); sndV = its "_snd_v" (null: not a Vector3); puppet = me.puppet.
        /// local_buttons() = c.LocalButtons.
        /// </summary>
        public static double MySpread(PbClient c, PbBody? me, Vector3? sndV, bool puppet) => throw new NotImplementedException();
    }
}
