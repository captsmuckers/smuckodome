using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd, the pure core: tunables and layout, throw maths (_fly, _closest, _height_at), wedges,
    /// HP for the crew (difficulty, joins, leaves), courses, tells, which attacks Rick can use, aggro and his
    /// target, damage, the attack pick.
    /// Engine side / NOT PORTED YET (phase 4): Rick's body (rick.gd: skeleton, mouth, poses), _start / _tell / _hit
    /// and every attack's effect, DOWN timers and revives, food (spawn, cap, flips, tables, aim assist, eating),
    /// players (out of bounds, trampoline), kegs, hoses, WOBBLE, chug, DESSERT (flop, cannon, wave, pool, cake,
    /// finale), the boss bar, decals, voice / sounds, results, bots, labs.
    /// </summary>
    public static partial class RickRules
    {
        /// <summary>game.gd:55</summary>
        public static readonly string[] Courses = { "APPETIZERS", "MAIN COURSE", "DESSERT: LAST CALL" };
        /// <summary>game.gd:56</summary>
        public static readonly double[] CourseTime = { 60.0, 70.0, 75.0 };
        /// <summary>game.gd:57 a course ends early when AWAKE reaches its notch.</summary>
        public static readonly double[] Notch = { 0.66, 0.33, 0.0 };
        /// <summary>game.gd:58 mouth hit radius (m) ...</summary>
        public const double MouthR = 1.1;
        /// <summary>game.gd:59 ... during a WIDE OPEN window (and the damage doubles).</summary>
        public const double WideR = 2.0;
        /// <summary>game.gd:60 a hit inside this (but not the mouth) is a boop.</summary>
        public const double HeadR = 1.9;
        /// <summary>game.gd:61</summary>
        public const double Boop = 0.5;
        /// <summary>game.gd:62 tune here (boss_run / boss_scale).</summary>
        public const double HpScale = 1.0;
        /// <summary>game.gd:63 the pre-match DIFFICULTY row: AWAKE x this.</summary>
        public static readonly GdDict<string, double> DifficultyHp = new GdDict<string, double> { ["easy"] = 0.7, ["normal"] = 1.0, ["hard"] = 1.35 };
        /// <summary>game.gd:64 a throw whose path passes this close to the mouth gets nudged in.</summary>
        public const double AssistR = 1.8;
        /// <summary>game.gd:65</summary>
        public const double AssistK = 0.85;
        /// <summary>game.gd:66</summary>
        public static readonly double[] FlipEvery = { 6.0, 8.0 };
        /// <summary>game.gd:67</summary>
        public const double TableEvery = 10.0;
        /// <summary>game.gd:68</summary>
        public const int TableStock = 6;
        /// <summary>game.gd:69</summary>
        public const double OobT = 1.5;
        /// <summary>game.gd:71 windup length per attack.</summary>
        public static readonly GdDict<string, double> Tell = new GdDict<string, double>
        {
            ["swat"] = 1.2, ["burp"] = 1.0, ["stomp"] = 1.0, ["grab"] = 1.2, ["flop"] = 1.4, ["double"] = 1.0,
        };
        /// <summary>game.gd:72-73 first-time callouts.</summary>
        public static readonly GdDict<string, string> Callout = new GdDict<string, string>
        {
            ["swat"] = "SPATULA SWAT!", ["burp"] = "BURP BLAST!", ["stomp"] = "STOMP!", ["grab"] = "GRAB & SNACK!",
            ["flop"] = "BELLY FLOP!", ["cannon"] = "CANNONBAAALL!", ["chug"] = "KEG CHUG!", ["double"] = "DOUBLE STOMP!",
        };
        /// <summary>game.gd:74</summary>
        public const double SwatR = 7.5;
        /// <summary>game.gd:75</summary>
        public const double SwatHalf = 50.0;
        /// <summary>game.gd:76</summary>
        public const double BurpR = 14.0;
        /// <summary>game.gd:77</summary>
        public const double BurpHalf = 30.0;
        /// <summary>game.gd:78</summary>
        public const double LaughT = 2.5;
        /// <summary>game.gd:79</summary>
        public static readonly double[] DownT = { 10.0, 10.0, 8.0 };
        /// <summary>game.gd:80</summary>
        public const double WipeHeal = 0.08;
        /// <summary>game.gd:81 slaps from friends that get a DOWN player up.</summary>
        public const int ReviveSlaps = 2;
        /// <summary>game.gd:82 seconds after getting up before he can put you DOWN again.</summary>
        public const double UpGrace = 1.5;
        /// <summary>game.gd:83</summary>
        public const double AggroBoop = 3.0;
        /// <summary>game.gd:84</summary>
        public const double AggroAnkle = 4.0;
        /// <summary>game.gd:86</summary>
        public static readonly double[] WalkSpeed = { 0.0, 2.2, 2.8 };
        /// <summary>game.gd:87</summary>
        public const double StompR = 2.5;
        /// <summary>game.gd:88</summary>
        public const double GrabR = 1.5;
        /// <summary>game.gd:89</summary>
        public const double LiftT = 3.5;
        /// <summary>game.gd:90 face hits that make him drop his snack (1 in the mouth does it too).</summary>
        public const int RescueHits = 3;
        /// <summary>game.gd:91</summary>
        public const double ChewT = 2.0;
        /// <summary>game.gd:92</summary>
        public const double SnackDmg = 12.0;
        /// <summary>game.gd:93 one human snack per player per 15 s.</summary>
        public const double SnackCap = 15.0;
        /// <summary>game.gd:94</summary>
        public const double HoseTether = 7.0;
        /// <summary>game.gd:95 per second of beer in his mouth at full pressure (lab boss_keg).</summary>
        public const double WobbleRate = 0.25;
        /// <summary>game.gd:96 flow with nobody on the pump, crews of 3 or less ...</summary>
        public const double SelfPump = 0.5;
        /// <summary>game.gd:97 seconds of pumping from empty to FULL BLAST (the keg's LED).</summary>
        public const double PsiUp = 0.8;
        /// <summary>game.gd:98 seconds for a full keg to bleed back to nothing once nobody pumps.</summary>
        public const double PsiDown = 2.5;
        /// <summary>game.gd:99 ... and bigger crews.</summary>
        public const double Trickle = 0.35;
        /// <summary>game.gd:100</summary>
        public const double WobbleDecay = 0.03;
        /// <summary>game.gd:101</summary>
        public const double TippedT = 6.0;
        /// <summary>game.gd:102</summary>
        public const double FaceSlap = 2.0;
        /// <summary>game.gd:103</summary>
        public const double ChugHeal = 1.0;
        /// <summary>game.gd:104</summary>
        public const double ChugMax = 8.0;
        /// <summary>game.gd:106</summary>
        public const double FlopW = 4.0;
        /// <summary>game.gd:107</summary>
        public const double FlopL = 10.0;
        /// <summary>game.gd:108</summary>
        public const double FlopLie = 3.0;
        /// <summary>game.gd:109 seconds into DESSERT (scaled with its clock).</summary>
        public const double CannonAt = 35.0;
        /// <summary>game.gd:110</summary>
        public const double CannonAir = 1.2;
        /// <summary>game.gd:111</summary>
        public const double PoolSit = 5.0;
        /// <summary>game.gd:112</summary>
        public const double WaveSpeed = 6.5;
        /// <summary>game.gd:113</summary>
        public const double WaveMax = 30.0;
        /// <summary>game.gd:114</summary>
        public const double WaveH = 0.8;
        /// <summary>game.gd:115 AWAKE fraction where he sits down for the cake.</summary>
        public const double FinishAt = 0.10;
        /// <summary>game.gd:116 rolls out of the house onto the lawn by the deck.</summary>
        public static readonly Vector3 CakeSpot = new Vector3(0, 0, -10.5f);
        /// <summary>game.gd:117</summary>
        public static readonly Vector3 FinaleSpot = new Vector3(6.5f, 0, -1.5f);
        /// <summary>game.gd:118</summary>
        public const double CakeR = 2.4;
        /// <summary>game.gd:119</summary>
        public const double CakeBurp = 4.0;
        /// <summary>game.gd:122</summary>
        public static readonly Vector2 Half = new Vector2(22.0f, 17.0f);
        /// <summary>game.gd:123</summary>
        public static readonly Vector3 Grill = new Vector3(0, 0, -6.5f);
        /// <summary>game.gd:124</summary>
        public static readonly Vector3 GrillSize = new Vector3(6.0f, 1.0f, 2.5f);
        /// <summary>game.gd:125</summary>
        public static readonly Vector3 RickHome = new Vector3(0, 0, -3.0f);
        /// <summary>game.gd:126</summary>
        public static readonly Vector2 DeckLo = new Vector2(-10.0f, -17.0f);
        /// <summary>game.gd:127</summary>
        public static readonly Vector2 DeckHi = new Vector2(10.0f, -13.0f);
        /// <summary>game.gd:128</summary>
        public const double DeckY = 2.5;
        /// <summary>game.gd:129</summary>
        public static readonly Vector3[] Tables = { new Vector3(-12.5f, 0, -4.0f), new Vector3(12.5f, 0, -4.0f) };
        /// <summary>game.gd:130</summary>
        public static readonly Vector3[] Kegs = { new Vector3(-18.5f, 0, -12.5f), new Vector3(18.5f, 0, -12.5f) };
        /// <summary>game.gd:131</summary>
        public static readonly Vector3 Tramp = new Vector3(-14.0f, 0, 9.0f);
        /// <summary>game.gd:132</summary>
        public const double TrampR = 2.4;
        /// <summary>game.gd:133</summary>
        public static readonly Vector3 Pool = new Vector3(14.0f, 0, 9.0f);
        /// <summary>game.gd:134</summary>
        public const double PoolR = 3.6;
        /// <summary>game.gd:135</summary>
        public static readonly Vector3 Cooler = new Vector3(-5.0f, 0, 14.5f);
        /// <summary>game.gd:137-152 FOOD: name, model, mass, AWAKE damage.</summary>
        public static readonly GdDict<string, RickFood> Food = new GdDict<string, RickFood>
        {
            ["burger"] = new RickFood("Burger", "food/burger", 0.6, 4.0),
            ["hotdog"] = new RickFood("Hot Dog", "food/hot-dog", 0.5, 4.0),
            ["fries"] = new RickFood("Fries", "food/fries", 0.5, 4.0),
            ["donut"] = new RickFood("Donut", "food/donut-sprinkles", 0.4, 4.0),
            ["soda"] = new RickFood("Soda", "food/soda-can", 0.4, 4.0),
            ["pie"] = new RickFood("Pie", "food/pie", 1.5, 5.0),
            ["melon"] = new RickFood("Watermelon", "food/watermelon", 12.0, 10.0),
        };
        /// <summary>game.gd:153</summary>
        public static readonly string[] GrillFood = { "burger", "burger", "hotdog", "hotdog", "burger" };
        /// <summary>game.gd:154</summary>
        public static readonly string[] TableFood = { "burger", "hotdog", "fries", "donut", "soda", "pie" };

        /// <summary>One VOICE row (game.gd:450-455): this folder's sound, its pitch, the stock fallback, its pitch.</summary>
        public sealed record VoiceLine(string Sound, double Pitch, string Stock, double StockPitch);

        /// <summary>game.gd:450-455 Rick's voice lines.</summary>
        public static readonly GdDict<string, VoiceLine> Voice = new GdDict<string, VoiceLine>
        {
            ["swat"] = new VoiceLine("whoa", 0.8, "oof", 0.5), ["inhale"] = new VoiceLine("inhale", 0.9, "steam", 0.5),
            ["burp"] = new VoiceLine("burp", 1.0, "steam", 0.3), ["laugh"] = new VoiceLine("laugh", 1.0, "oof", 0.65),
            ["stomp"] = new VoiceLine("whoa", 0.7, "oof", 0.45), ["grab"] = new VoiceLine("laugh", 1.25, "oof", 0.6),
            ["chew"] = new VoiceLine("chew", 1.0, "splat", 0.5), ["blegh"] = new VoiceLine("blegh", 1.0, "oof", 0.4),
            ["whoa"] = new VoiceLine("whoa", 1.0, "oof", 0.55), ["chug"] = new VoiceLine("gulp", 0.7, "splash", 0.5),
            ["cannon"] = new VoiceLine("whoa", 0.6, "oof", 0.5), ["snore"] = new VoiceLine("snore", 1.0, "steam", 0.4),
            ["hiccup"] = new VoiceLine("hiccup", 1.0, "jump", 1.4), ["gulp"] = new VoiceLine("gulp", 1.0, "oof", 0.45),
            ["thud"] = new VoiceLine("stomp", 1.0, "impact_heavy", 0.5), ["sizzle"] = new VoiceLine("sizzle", 1.0, "steam", 1.4),
        };

        /// <summary>game.gd:453-456 _voice: one of Rick's lines (at his head unless <paramref name="at"/>), its pitch
        /// x randf_range(0.95, 1.05) from the global generator.</summary>
        public static void PlayVoice(RickState s, GodotGlobalRandom g, RickEvents ev, string n, Vector3? at = null)
        {
            var v = Voice.Has(n) ? Voice[n] : new VoiceLine("", 1.0, "oof", 0.5);
            Vector3 pos = at ?? RickRig.Head(s);
            double pitch = v.Pitch * g.RandfRange(0.95, 1.05);
            ev.Calls.Add(new RickCall(RickCallKind.Voice, 0, pitch, n, pos));
        }

        /// <summary>game.gd:438-439 _sound.</summary>
        public static void Sound(RickEvents ev, string e, Vector3 pos, double size = 1.0, double pitch = 1.0) =>
            ev.Calls.Add(new RickCall(RickCallKind.Sound, 0, size, e, pos, pitch));

        /// <summary>_fx_all(method, args): a client effect on every peer.</summary>
        public static void FxAll(RickEvents ev, string method, params object[] args) =>
            ev.Calls.Add(new RickCall(RickCallKind.FxAll, 0, 0, method, null, 0, null, args));

        /// <summary>game.gd:3277-3278 _shake.</summary>
        public static void Shake(RickEvents ev, double amount, Vector3 at) => FxAll(ev, "_c_shake", amount, at);

        /// <summary>game.gd:3272-3274 _clear_decals: the red marks go (landing rings stay).</summary>
        public static void ClearDecals(RickState s, RickEvents ev)
        {
            s.Decals = s.Decals.FindAll(d => d.K == "land");
            FxAll(ev, "_c_clear");
        }

        /// <summary>game.despawn(eid).</summary>
        public static void Despawn(RickWorld w, int eid)
        {
            w.S.Ents.Remove(eid);
            w.Ev.Calls.Add(new RickCall(RickCallKind.Despawn, eid, 0, ""));
        }

        /// <summary>game.fx(kind, pos, size): a local effect.</summary>
        public static void Gfx(RickEvents ev, string kind, Vector3 pos, double size = 1.0) =>
            ev.Calls.Add(new RickCall(RickCallKind.Gfx, 0, size, kind, pos));

        /// <summary>game.announce(text, big).</summary>
        public static void Say(RickEvents ev, string text, bool big = false) =>
            ev.Calls.Add(new RickCall(RickCallKind.Say, 0, big ? 1.0 : 0.0, text));

        /// <summary>game.gd:263-270 _init: the camera and kill height (round_time = COURSE_TIME[0]).</summary>
        public const double CamDist = 13.0;
        /// <summary>game.gd:267</summary>
        public const double CamPitch = -12.0;
        /// <summary>game.gd:268</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(0, 1.0f, 9.0f);
        /// <summary>game.gd:269</summary>
        public const double KillY = -8.0;
        /// <summary>round_mode.gd:51 ROUNDS: three courses.</summary>
        public const int Rounds = 3;

        // ------------------------------------------------------------ statics

        /// <summary>game.gd:412 _flat.</summary>
        public static Vector2 Flat(Vector3 v) => new Vector2(v.X, v.Z);

        /// <summary>game.gd:416 _flat3.</summary>
        public static Vector3 Flat3(Vector3 v) => new Vector3(v.X, 0, v.Z);

        /// <summary>game.gd:420-426 _seg_dist: distance from c to the segment a-b.</summary>
        public static double SegDist(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a;
            double l2 = ab.LengthSquared();
            if (l2 < 1e-6)
                return a.DistanceTo(c);
            double t = GdMath.Clamp((c - a).Dot(ab) / l2, 0.0, 1.0);
            return (a + ab * (float)t).DistanceTo(c);
        }

        static void Step(ref Vector3 p, ref Vector3 v)
        {
            v = (v + new Vector3(0, -9.8f, 0) * 0.02f) * (float)(1.0 - 0.15 * 0.02);
            p += v * 0.02f;
        }

        /// <summary>game.gd:2154-2161 _fly: where a throw is after t seconds (gravity and the props' air drag).</summary>
        public static Vector3 Fly(Vector3 p0, Vector3 v0, double t)
        {
            Vector3 p = p0, v = v0;
            long n = GdMath.RoundI(t / 0.02);
            for (long i = 0; i < n; i++)
                Step(ref p, ref v);
            return p;
        }

        /// <summary>game.gd:2164-2174 _closest: the throw's closest approach to target (3 s at most).</summary>
        public static double Closest(Vector3 p0, Vector3 v0, Vector3 target)
        {
            Vector3 p = p0, v = v0;
            double best = p.DistanceTo(target);
            for (int i = 0; i < 150; i++)
            {
                Step(ref p, ref v);
                best = Math.Min(best, p.DistanceTo(target));
                if (p.Y < -0.5)
                    break;
            }
            return best;
        }

        /// <summary>game.gd:2400-2411 _height_at: the throw's height where it passes the target's distance (-99 if it
        /// comes down short).</summary>
        public static double HeightAt(Vector3 p0, Vector3 v0, Vector3 target)
        {
            Vector3 p = p0, v = v0;
            double want = Flat(target - p0).LengthGd();
            for (int i = 0; i < 200; i++)
            {
                Step(ref p, ref v);
                if (Flat(p - p0).LengthGd() >= want)
                    return p.Y;
                if (p.Y < -0.5)
                    break;
            }
            return -99.0;
        }

        /// <summary>game.gd:987-994 _in_wedge: inside the ground wedge (radius r, half angle in degrees, about yaw);
        /// close in always counts.</summary>
        public static bool InWedge(Vector3 pos, Vector3 origin, double yaw, double r, double halfDeg)
        {
            Vector2 to = Flat(pos - origin);
            if (to.LengthGd() > r)
                return false;
            if (to.LengthGd() < 1.2)
                return true;
            double a = Math.Abs(GdMath.RadToDeg(GdMath.Wrapf(Math.Atan2(to.X, to.Y) - yaw, -Math.PI, Math.PI)));
            return a <= halfDeg;
        }

        /// <summary>game.gd:3592-3596 _cake_status: the cake's tag per hands on it ("0/k" .. "k/k").</summary>
        public static List<string> CakeStatus(int k)
        {
            var o = new List<string>();
            for (int i = 0; i < k + 1; i++)
                o.Add(GdFormat.F("%d/%d", i, k));
            return o;
        }

        /// <summary>game.gd:3747 _sumf.</summary>
        public static double Sumf(GdDict<int, double> d)
        {
            double n = 0.0;
            foreach (var kv in d)
                n += kv.Value;
            return n;
        }

        /// <summary>game.gd:3754 _sum.</summary>
        public static long Sum(GdDict<int, double> d) => (long)Sumf(d);

        // ------------------------------------------------------------ HP and courses

        /// <summary>game.gd:713-714 _hp_for: AWAKE units for a crew of n (200 * (n/2)^0.76, x difficulty).</summary>
        public static double HpFor(string difficulty, double n) =>
            HpScale * DifficultyHp.Get(difficulty, 1.0) * 200.0 * Math.Pow(Math.Max(n, 2.0) / 2.0, 0.76);

        /// <summary>game.gd:718-725 _rescale_hp: course 1 only, a bigger crew raises his HP (damage done stays).</summary>
        public static void RescaleHp(RickState s, int crewN)
        {
            if (s.RoundN != 1 || s.Lab.StartsWith("boss_mouth", StringComparison.Ordinal))
                return;
            double want = HpFor(s.Difficulty, crewN);
            if (want > s.Total + 0.01)
            {
                s.Awake += want - s.Total;
                s.Total = want;
            }
        }

        /// <summary>game.gd:728-733 _resize_hp: HP for a new crew size, keeping how far down AWAKE is.</summary>
        public static void ResizeHp(RickState s, double want)
        {
            if (Math.Abs(want - s.Total) < 0.01)
                return;
            s.Awake = s.Awake * want / Math.Max(s.Total, 1.0);
            s.Total = want;
        }

        /// <summary>game.gd:736-743 recompute_target: someone left: a smaller crew gets a smaller Rick (same AWAKE %).
        /// (The keg jobs of players who left are dropped engine side.)</summary>
        public static void RecomputeTarget(RickState s, int crewN)
        {
            if (s.Lab.StartsWith("boss_mouth", StringComparison.Ordinal) || s.Won)
                return;
            ResizeHp(s, HpFor(s.Difficulty, Math.Max(crewN, 2.0)));
        }

        /// <summary>game.gd:459 _course_i.</summary>
        public static int CourseI(int roundN) => (int)GdMath.ClampI(roundN - 1, 0, 2);

        /// <summary>game.gd:532 _match_decided: all three courses always play (unless he's out cold).</summary>
        public static bool MatchDecided(RickState s) => s.RoundN >= Rounds || s.Won;

        /// <summary>game.gd:536 timeout_winners: nobody (the course ends; DESSERT's clock is the loss).</summary>
        public static List<int> TimeoutWinners() => new List<int>();

        /// <summary>game.gd:540-545 _round_result_text.</summary>
        public static string RoundResultText(RickState s)
        {
            if (s.Won)
                return "BIG RICK IS OUT COLD!";
            if (s.RoundN >= Rounds)
                return "LAST CALL: RICK'S OFF TO THE PARTY";
            return GdFormat.F("%s DONE", Courses[CourseI(s.RoundN)]);
        }

        /// <summary>game.gd:548-549 round_spawn: rows of six on the lawn.</summary>
        public static Vector3 RoundSpawn(int i) => new Vector3((float)(-6.0 + (i % 6) * 2.4), 1.0f, (float)(8.0 + (i / 6) * 2.4));

        /// <summary>game.gd:746-748 bench_spot: mid-course joiners wait on the deck.</summary>
        public static Vector3 BenchSpot(int pid)
        {
            int i = Math.Abs(pid) % 5;
            return new Vector3((float)(-6.0 + i * 3.0), (float)(DeckY + 1.0), -15.0f);
        }

        /// <summary>game.gd:1147 _food_cap: loose food allowed.</summary>
        public static int FoodCap(int crewN) => 8 + 2 * crewN;

        /// <summary>game.gd:905-907 _tell_len: windup seconds (shorter in DESSERT).</summary>
        public static double TellLen(string id, int roundN)
        {
            double t = Tell.Get(id, 1.0);
            bool dessert = CourseI(roundN) == 2;
            return Math.Max(t * (dessert ? 0.75 : 1.0), dessert ? 0.75 : 1.0);
        }

        /// <summary>game.gd:3047-3048 _chug_wanted: the hoses are out and nobody has fed him beer for a while.</summary>
        public static bool ChugWanted(RickState s) => s.Hoses.Count > 0 && s.ChugCd <= 0.0 && s.UnmannedT > 6.0 && s.Awake < s.Total * 0.9;

        /// <summary>game.gd:895-902 + 2734-2744 + 3416-3425 _attack_options: what Rick can use on a target at distance
        /// d and angle ang (degrees off his facing); weights by repetition.</summary>
        public static List<string> AttackOptions(RickState s, double tpY, double d, double ang, int crewN)
        {
            var o = new List<string>();
            if (d < SwatR + 0.5 && ang < 70.0)
                o.AddRange(new[] { "swat", "swat" });
            if (d < BurpR)
                o.Add("burp");
            int c = CourseI(s.RoundN);
            if (c >= 1)
            {
                if (d < 6.0)
                    o.AddRange(new[] { "stomp", "stomp" });
                if (d < 7.0 && s.SnackCd <= 0.0 && tpY < 2.0)
                    o.Add("grab");
            }
            if (c >= 1 && ChugWanted(s))
            {
                o.Clear();
                o.Add("chug");
            }
            if (c < 2)
                return o;
            if (d < 10.0 && ang < 40.0)
                o.AddRange(new[] { "flop", "flop" });
            if (crewN >= 7 && d < 7.0)
                o.Add("double");
            if (!s.CannonDone && s.RoundTime - s.RoundLeft > CannonAt * s.RoundTime / CourseTime[2])
            {
                o.Clear();
                o.Add("cannon");
            }
            return o;
        }

        // ------------------------------------------------------------ aggro, damage, the pick

        /// <summary>game.gd:983 _hittable: not in his hand or mouth, and in this course.</summary>
        public static bool Hittable(RickState s, RickRoster r, int pid) =>
            pid != s.HeldPid && pid != s.EatenPid && !r.Benched.Contains(pid);

        /// <summary>game.gd:1096-1098 _aggro_add.</summary>
        public static void AggroAdd(RickState s, int pid, double amt)
        {
            if (pid != 0)
                s.Aggro.Add(new RickAggro(s.Now, pid, amt));
        }

        /// <summary>game.gd:1102-1119 _pick_target: whoever hurt him most in the last 8 s (ties: the nearest one
        /// standing).</summary>
        public static void PickTarget(RickState s, RickRoster r)
        {
            var keep = new List<RickAggro>();
            foreach (var e in s.Aggro)
                if (s.Now - e.T < 8.0)
                    keep.Add(e);
            s.Aggro = keep;
            var score = new Dictionary<int, double>();
            foreach (var e in s.Aggro)
                score[e.Pid] = (score.TryGetValue(e.Pid, out double v) ? v : 0.0) + e.Amt;
            int best = 0;
            double bs = -1.0;
            double bd = 1e9;
            foreach (var p in r.Bodies.Values())
            {
                if (s.Down.Has(p.Pid) || !Hittable(s, r, p.Pid))
                    continue;
                double sc = score.TryGetValue(p.Pid, out double v2) ? v2 : 0.0;
                double d = Flat(p.Pos - s.RickPos).LengthGd();
                if (sc > bs + 0.01 || (Math.Abs(sc - bs) <= 0.01 && d < bd))
                {
                    bs = sc;
                    bd = d;
                    best = p.Pid;
                }
            }
            s.Target = best;
        }

        /// <summary>game.gd:1362-1368 _damage: AWAKE goes down (never below 1 before DESSERT); credit and aggro.</summary>
        public static void Damage(RickState s, int by, double dmg, RickEvents ev)
        {
            double floorV = s.RoundN < Rounds ? 1.0 : 0.0;
            s.Awake = Math.Max(floorV, s.Awake - dmg);
            if (by != 0)
            {
                s.Dealt[by] = s.Dealt.Get(by, 0.0) + dmg;
                ev.Calls.Add(new RickCall(RickCallKind.Points, by, dmg, ""));
                AggroAdd(s, by, dmg);
            }
        }

        /// <summary>game.gd:874-892 _choose_attack: a random usable attack on his target (never three in a row), then
        /// _start it (<see cref="RickCallKind.Start"/>); none: wait a little.</summary>
        public static void ChooseAttack(RickState s, RickRoster r, GodotGlobalRandom g, RickEvents ev)
        {
            string? pick = PickAttack(s, r, g, out var tp);
            if (pick != null)
                ev.Calls.Add(new RickCall(RickCallKind.Start, tp!.Pid, 0, pick));
        }

        /// <summary>game.gd:874-891 _choose_attack without its _start: the pick (null: none; Cool set) and its target.</summary>
        public static string? PickAttack(RickState s, RickRoster r, GodotGlobalRandom g, out RickBody? tp)
        {
            tp = r.Bodies.Get(s.Target, null!);
            if (tp == null)
            {
                s.Cool = 1.0;
                return null;
            }
            Vector3 to = tp.Pos - s.RickPos;
            double d = Flat(to).LengthGd();
            double ang = Math.Abs(GdMath.RadToDeg(GdMath.Wrapf(Math.Atan2(to.X, to.Z) - s.Yaw, -Math.PI, Math.PI)));
            var opts = AttackOptions(s, tp.Pos.Y, d, ang, r.Everyone.Count);
            if (opts.Count == 0)
            {
                s.Cool = 0.5;
                return null;
            }
            string pick = opts[(int)(g.Randi() % (uint)opts.Count)];
            if (opts.Count > 1 && pick == s.LastAtk && pick == s.LastAtk2)   // not three times in a row
            {
                while (pick == s.LastAtk)
                    pick = opts[(int)(g.Randi() % (uint)opts.Count)];
            }
            s.LastAtk2 = s.LastAtk;
            s.LastAtk = pick;
            return pick;
        }

        // ------------------------------------------------------------ food supply

        /// <summary>game.gd:1133-1144 _spawn_food: make room, spawn (a random turn; <paramref name="newEid"/> = the
        /// engine's eid), and track it (flipped food is flying).</summary>
        public static int SpawnFood(RickState s, int crewN, string kind, Vector3 pos, Vector3 vel, bool flip, Func<int> newEid,
            GodotGlobalRandom g, RickEvents ev)
        {
            CapFood(s, crewN, 1, ev);
            var f = Food[kind];
            double yaw = g.Randf() * GdMath.TAU;
            int eid = newEid();
            s.Ents[eid] = new RickEnt { Eid = eid, Pos = pos, Vel = vel, Mass = f.Mass, FoodKind = kind };
            ev.Calls.Add(new RickCall(RickCallKind.Spawn, eid, yaw, f.Name, pos, 0.0, vel != Vector3.Zero ? vel : (Vector3?)null));
            s.Food[eid] = new RickFoodState { K = kind, Fly = flip, Held = false, By = 0, Flip = flip, Prev = pos, T = s.Now, Boop = false };
            s.FoodOrder.Add(eid);
            return eid;
        }

        /// <summary>game.gd:1152-1166 _cap_food: make room for <paramref name="need"/> more: the oldest food that's
        /// just lying there goes.</summary>
        public static void CapFood(RickState s, int crewN, int need, RickEvents ev)
        {
            int i = 0;
            while (s.Food.Count + need > FoodCap(crewN) && i < s.FoodOrder.Count)
            {
                int id = s.FoodOrder[i];
                var e = s.Ents.Get(id, null!);
                var st = s.Food.Get(id, null!);
                if (e == null || st == null)
                {
                    s.FoodOrder.RemoveAt(i);
                    s.Food.Remove(id);
                    continue;
                }
                if (e.Grabbers > 0 || st.Fly)
                {
                    i += 1;
                    continue;
                }
                Gfx(ev, "poof", e.Pos, 0.5);
                DropFood(s, id, ev);
            }
        }

        /// <summary>game.gd:1169-1172 _drop_food.</summary>
        public static void DropFood(RickState s, int id, RickEvents ev)
        {
            s.Food.Remove(id);
            s.FoodOrder.Remove(id);
            s.Ents.Remove(id);
            ev.Calls.Add(new RickCall(RickCallKind.Despawn, id, 0, ""));
        }

        /// <summary>game.gd:1175-1183 _stock_table: top a table up to TABLE_STOCK.</summary>
        public static void StockTable(RickState s, int crewN, Vector3 t, int n, Func<int> newEid, GodotGlobalRandom g, RickEvents ev)
        {
            int have = 0;
            foreach (var kv in s.Food)
            {
                var e = s.Ents.Get(kv.Key, null!);
                if (e != null && Flat(e.Pos - t).LengthGd() < 1.6 && e.Pos.Y > 0.7)
                    have += 1;
            }
            for (int k = 0; k < Math.Min(n, TableStock - have); k++)
            {
                string kind = TableFood[g.Randi() % (uint)TableFood.Length];
                float x = (float)g.RandfRange(-0.4, 0.4);
                float z = (float)g.RandfRange(-0.9, 0.9);
                SpawnFood(s, crewN, kind, t + new Vector3(x, (float)(1.15 + k * 0.05), z), Vector3.Zero, false, newEid, g, ev);
            }
        }

        /// <summary>game.gd:1187-1197 _grill_flip: patties and dogs fly off the grill, each with a landing ring.</summary>
        public static void GrillFlip(RickState s, int crewN, Func<int> newEid, GodotGlobalRandom g, RickEvents ev)
        {
            int n = g.RandiRange(3, 6);
            PlayVoice(s, g, ev, "sizzle", Grill + GdVec.Up);
            Sound(ev, "splat", Grill + GdVec.Up, 0.8, 0.6);
            for (int k = 0; k < n; k++)
            {
                float lx = (float)g.RandfRange(-15, 15);
                float lz = (float)g.RandfRange(-1, 13);
                var land = new Vector3(lx, 0.2f, lz);
                Vector3 p0 = Grill + new Vector3((float)g.RandfRange(-2, 2), 1.3f, 0);
                double tf = g.RandfRange(1.3, 1.7);
                Vector3 v = (land - p0 - new Vector3(0, -4.9f, 0) * (float)tf * (float)tf) / (float)tf;
                string kind = GrillFood[g.Randi() % (uint)GrillFood.Length];
                SpawnFood(s, crewN, kind, p0, v, true, newEid, g, ev);
                AddDecal(s, "land", land, 0.0, 0.7, 0.0, tf, ev);
            }
        }

        /// <summary>game.gd:1479-1481 _add_decal.</summary>
        public static void AddDecal(RickState s, string k, Vector3 p, double yaw, double a, double b, double t, RickEvents ev)
        {
            s.Decals.Add(new RickDecal { K = k, P = p, Yaw = yaw, A = a, B = b, T = t, TT = t });
            ev.Calls.Add(new RickCall(RickCallKind.Decal, 0, 0, "_c_decal", null, 0, null, new object[] { k, p, yaw, a, b, t }));
        }

        /// <summary>game.gd:1200-1214 _tick_supply: grill flips every FLIP_EVERY, tables restocked every TABLE_EVERY,
        /// ground marks fade.</summary>
        public static void TickSupply(RickState s, int crewN, double dt, Func<int> newEid, GodotGlobalRandom g, RickEvents ev)
        {
            s.FlipT -= dt;
            if (s.FlipT <= 0.0)
            {
                s.FlipT = g.RandfRange(FlipEvery[0], FlipEvery[1]);
                if (!s.Lab.StartsWith("boss_mouth", StringComparison.Ordinal))
                    GrillFlip(s, crewN, newEid, g, ev);
            }
            s.TableT -= dt;
            if (s.TableT <= 0.0)
            {
                s.TableT = TableEvery;
                if (!s.Lab.StartsWith("boss_mouth", StringComparison.Ordinal))
                    foreach (var t in Tables)
                        StockTable(s, crewN, t, TableStock, newEid, g, ev);
            }
            foreach (var d in s.Decals)
                d.T = d.T - dt;
            s.Decals = s.Decals.FindAll(d => d.T > 0.0);
        }

        // ------------------------------------------------------------ DOWN, revives, wipes

        /// <summary>game.gd:404-405 _in_play: the crew playing this course (players() order).</summary>
        public static List<RickBody> InPlay(RickRoster r)
        {
            var o = new List<RickBody>();
            foreach (var p in r.Bodies.Values())
                if (!r.Benched.Contains(p.Pid))
                    o.Add(p);
            return o;
        }

        /// <summary>game.gd:1019-1023 _maybe_laugh: after putting someone DOWN he laughs (7 s cooldown).</summary>
        public static void MaybeLaugh(RickState s)
        {
            if (s.LaughCd > 0.0 || !s.AttacksOn)
                return;
            s.LaughCd = 7.0;
            s.LaughPending = true;
        }

        /// <summary>game.gd:1035-1044 down_player: on the lawn for DOWN_T (not twice, not right after getting up). by =
        /// what did it ("stomp", "flop", "wave", "spat"; game.gd's default ""), only for LabTellHit.</summary>
        public static void DownPlayer(RickState s, RickRoster r, RickBody p, RickEvents ev, string by = "")
        {
            int pid = p.Pid;
            if (s.Down.Has(pid) || !Hittable(s, r, pid) || s.Now < s.UpT.Get(pid, -9.0))
                return;   // (just back up: UP_GRACE seconds before anything can put you DOWN again, no down-locks)
            s.Down[pid] = new RickDown { T = DownT[CourseI(s.RoundN)], Slaps = 0 };
            Knock(p, 0.5, ev);
            s.Downs[pid] = s.Downs.Get(pid, 0) + 1;
            s.LabTellHit?.Invoke(pid, by);
            MaybeLaugh(s);
        }

        /// <summary>game.gd:1047-1075 _tick_downs: the clock (tapping jump takes 0.5 s off), and a WIPE when the whole
        /// crew is down (he heals, everyone gets up).</summary>
        public static void TickDowns(RickState s, RickRoster r, double dt, GodotGlobalRandom g, RickEvents ev)
        {
            foreach (int pid in s.Down.Keys())
            {
                var p = r.Bodies.Get(pid, null!);
                if (p == null)
                {
                    s.Down.Remove(pid);
                    continue;
                }
                var d = s.Down[pid];
                int b = s.InputB.TryGetValue(pid, out int bb) ? bb : 0;
                if ((b & 1) != 0 && ((s.PrevB.TryGetValue(pid, out int pb) ? pb : 0) & 1) == 0)
                    d.T = d.T - 0.5;
                d.T = d.T - dt;
                Knock(p, 0.15, ev);
                if (d.T <= 0.0)
                    BackUp(s, pid);
            }
            var ps = InPlay(r);
            if (ps.Count == 0 || !s.AttacksOn)
                return;
            foreach (var p in ps)
                if (!s.Down.Has(p.Pid))
                    return;
            // WIPE: everyone's on the lawn. Rick celebrates with a chug, and everyone gets up.
            foreach (int pid in s.Down.Keys())
                BackUp(s, pid);
            s.Awake = Math.Min(s.Total, s.Awake + s.Total * WipeHeal);
            s.Wipes += 1;
            Say(ev, GdFormat.F("WIPE!  +%d%% AWAKE", GdMath.RoundI(WipeHeal * 100.0)), true);
            PlayVoice(s, g, ev, "laugh");
            foreach (var p in ps)
                p.Knocked = 0.0;
        }

        /// <summary>game.gd:1078-1080 _back_up.</summary>
        public static void BackUp(RickState s, int pid)
        {
            s.Down.Remove(pid);
            s.UpT[pid] = s.Now + UpGrace;
        }

        /// <summary>game.gd:1083-1093 on_slap: REVIVE_SLAPS slaps from friends get a DOWN player up
        /// (<paramref name="b"/> null = the slap hit something that isn't a player).</summary>
        public static void OnSlap(RickState s, int a, RickBody? b, RickEvents ev)
        {
            if (b == null)
                return;
            int pid = b.Pid;
            if (s.Down.TryGetValue(pid, out var d))
            {
                d.Slaps = d.Slaps + 1;
                if (d.Slaps >= ReviveSlaps)
                {
                    BackUp(s, pid);
                    b.Knocked = 0.0;
                    s.Medic[a] = s.Medic.Get(a, 0) + 1;
                    Gfx(ev, "poof", b.Pos + GdVec.Up, 0.6);
                }
            }
        }

        /// <summary>player.gd:296 knock: knocked = maxf(knocked, t).</summary>
        static void Knock(RickBody p, double t, RickEvents ev)
        {
            p.Knocked = Math.Max(p.Knocked, t);
            ev.Calls.Add(new RickCall(RickCallKind.Knock, p.Pid, t, ""));
        }

        /// <summary>game.gd:702-706 pname_of: the roster name, else the body's name (lab bots), else "someone".</summary>
        public static string PNameOf(RickRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            var p = r.Bodies.Get(pid, null!);
            return p != null ? p.PName : "someone";
        }
    }
}
