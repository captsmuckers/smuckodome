using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/game.gd, the pure game rules (the house generator is Core/GrandmasNap/GrandmasNapProcgen):
    /// the creaky boards, rooms, the fort and jars, Grandma's sleep / look state machine, swivel, what she sees, busts,
    /// the cane, noise and startles, raiders' noise (thump, step, creak, voice), the cookie jar, eating, delivery, the
    /// target and the win.
    /// Engine side (phase 4, on RoundModeBase): META, build_static / _build_level (house, cover, creak boards), the
    /// level seed, server_start, _pick_its / _forced_it / _ensure_its, the recliners (_seat, the vehicle transform from
    /// <see cref="NapIt.Yaw"/>), _spawn_props / _spawn_cat and the noisy props and cats (_tick_props, _crash, _hiss,
    /// on_prop_jolt, on_prop_damaged: they call <see cref="Noise"/>), the eye-line rays of _see (passed in as
    /// <c>clear</c>), _grounded (a ray: <see cref="NapBody.Grounded"/>), grab_lock / grab_local on the body, the bots
    /// (_bot_raider, _bot_it, routes), extra_results award lines, the client (pings, lids, wedges, tags, camera),
    /// prompts, labs. No randomness here.
    /// </summary>
    public static class NapRules
    {
        /// <summary>game.gd:77 (2026-12-05: was 60 in the 22 m house; a trip is now ~1.7x longer).</summary>
        public const double RoundTime = 90.0;
        /// <summary>game.gd:78</summary>
        public const double DeepSleep = 4.0;
        /// <summary>game.gd:79</summary>
        public const double Stir = 0.6;
        /// <summary>game.gd:80</summary>
        public const double LookMax = 2.5;
        /// <summary>game.gd:81</summary>
        public const double CoolBase = 1.0;
        /// <summary>game.gd:82</summary>
        public const double CoolPerS = 0.8;
        /// <summary>game.gd:83</summary>
        public const double CoolMax = 3.0;
        /// <summary>game.gd:84</summary>
        public const double SnortCool = 2.0;
        /// <summary>game.gd:85</summary>
        public const double RestlessAt = 15.0;
        /// <summary>game.gd:86</summary>
        public const double RestlessMult = 0.6;
        /// <summary>game.gd:87</summary>
        public const double ConeHalf = 35.0;
        /// <summary>game.gd:88 (review 3.21 S1: was 16 with an 8 m floor wedge; now both 12).</summary>
        public const double SightRange = 12.0;
        /// <summary>game.gd:89 a kid slapped or caned this recently isn't "moving" (review 3.21 S2).</summary>
        public const double ShoveGrace = 1.5;
        /// <summary>game.gd:90 players: a second cookie jar opens on the dining table (review 3.21 S3).</summary>
        public const int Jar2From = 7;
        /// <summary>game.gd:91</summary>
        public const int TargetMax = 8;
        /// <summary>game.gd:92</summary>
        public const double MoveSpeed = 0.9;
        /// <summary>game.gd:93</summary>
        public const double MoveVy = 2.0;
        /// <summary>game.gd:94</summary>
        public const double SpotTime = 0.15;
        /// <summary>game.gd:95</summary>
        public const double Grounded = 3.0;
        /// <summary>game.gd:96</summary>
        public const double SwivelNap = 90.0;
        /// <summary>game.gd:97</summary>
        public const double SwivelAwake = 150.0;
        /// <summary>game.gd:98</summary>
        public const double SwivelStartle = 300.0;
        /// <summary>game.gd:99</summary>
        public const double CaneReach = 2.6;
        /// <summary>game.gd:100</summary>
        public const double CaneArc = 40.0;
        /// <summary>game.gd:101</summary>
        public const double CaneCd = 1.5;
        /// <summary>game.gd:102</summary>
        public const double StartleStir = 0.35;
        /// <summary>game.gd:103</summary>
        public const double StartleLook = 1.8;
        /// <summary>game.gd:104</summary>
        public const double StartleCd = 6.0;
        /// <summary>game.gd:105</summary>
        public const double StartleR = 14.0;
        /// <summary>game.gd:106</summary>
        public const double StartleSpin = 0.5;
        /// <summary>game.gd:107</summary>
        public const double CreakSpeed = 1.2;
        /// <summary>game.gd:108</summary>
        public const double SprintNoise = 6.0;
        /// <summary>game.gd:109</summary>
        public const double StepGap = 0.6;
        /// <summary>game.gd:110</summary>
        public const double HearCreak = 10.0;
        /// <summary>game.gd:111</summary>
        public const double HearStep = 8.0;
        /// <summary>game.gd:112</summary>
        public const double JarR = 1.6;
        /// <summary>game.gd:113</summary>
        public const double JarHold = 0.5;
        /// <summary>game.gd:114</summary>
        public const int TargetBonus1It = 2;
        /// <summary>game.gd:115</summary>
        public const int TargetBonus2It = 1;
        /// <summary>game.gd:116</summary>
        public const int MaxCookies = 30;
        /// <summary>game.gd:117 a kid's voice_level above this near her counts as talking loudly (speech ~0.03-0.2).</summary>
        public const double TalkLoud = 0.06;
        /// <summary>game.gd:118 this loud, and the full meter startles her instead of just pinging.</summary>
        public const double TalkShout = 0.2;
        /// <summary>game.gd:119 metres from her chair.</summary>
        public const double TalkHear = 9.0;
        /// <summary>game.gd:120 seconds of loud talking (at TALK_LOUD; louder fills faster, up to 3x) per ping.</summary>
        public const double TalkFill = 1.5;
        /// <summary>game.gd:121 meter drained per second of quiet.</summary>
        public const double TalkDrain = 0.5;

        /// <summary>game.gd:124 wall height.</summary>
        public const double H = 2.6;
        /// <summary>game.gd:125</summary>
        public static readonly Vector3[] Seats = { new Vector3(0, 0.45f, -1.5f), new Vector3(17.0f, 0.45f, 2.5f) };
        /// <summary>game.gd:126 Grandma faces north, Grandpa faces west down the hallway.</summary>
        public static readonly double[] SeatYaw = { 0.0, Math.PI * 0.5 };
        /// <summary>game.gd:127 eyes above the recliner origin (y ~1.7).</summary>
        public const double EyeUp = 1.25;
        /// <summary>game.gd:128</summary>
        public static readonly Vector3 Jar = new Vector3(16.8f, 0.95f, -7.2f);
        /// <summary>game.gd:129 on the dining table (only with JAR2_FROM+ players).</summary>
        public static readonly Vector3 Jar2Pos = new Vector3(7.0f, 0.78f, -2.5f);
        /// <summary>game.gd:130</summary>
        public static readonly Vector2 FortLo = new Vector2(-17.0f, -7.0f);
        /// <summary>game.gd:131</summary>
        public static readonly Vector2 FortHi = new Vector2(-14.0f, -4.0f);
        /// <summary>game.gd:132</summary>
        public static readonly Vector3 FortC = new Vector3(-15.5f, 0.0f, -5.5f);
        /// <summary>game.gd:133</summary>
        public static readonly Vector3[] Beds = { new Vector3(-12.0f, 1.5f, -6.8f), new Vector3(-18.4f, 1.5f, -1.0f) };

        /// <summary>One ROOMS row (game.gd:134-135): name, x0, x1, z0, z1.</summary>
        public sealed record Room(string Name, double X0, double X1, double Z0, double Z1);

        /// <summary>game.gd:134-135</summary>
        public static readonly Room[] Rooms =
        {
            new Room("Bedroom", -19.0, -11.0, -8.0, 1.0), new Room("Playroom", -11.0, -4.0, -8.0, 1.0), new Room("Living room", -4.0, 4.0, -8.0, 1.0),
            new Room("Dining room", 4.0, 11.0, -8.0, 1.0), new Room("Kitchen", 11.0, 18.0, -8.0, 1.0), new Room("Hallway", -19.0, 18.0, 1.0, 4.0),
        };
        /// <summary>game.gd:136 the kitchen counter's west end (the jar's creak columns start 1.5 m on).</summary>
        public const double KitchenX = 14.0;
        /// <summary>game.gd:139 the classic hallway's silent path row per column.</summary>
        public static readonly int[] PathRows = { 0, 0, 1, 2, 2, 1, 0, 0, 1, 2, 2, 1 };
        /// <summary>game.gd:140</summary>
        public const double HallX0 = -6.0;
        /// <summary>game.gd:141</summary>
        public const double HallZ0 = 1.15;
        /// <summary>game.gd:142</summary>
        public const double HallRow = 0.9;
        /// <summary>game.gd:145-151 raider routes (bots): fort -&gt; jar. 0 = through the rooms, 1 = the hallway.</summary>
        public static readonly Vector3[][] Routes =
        {
            new[] { new Vector3(-15.5f, 0, -5.5f), new Vector3(-12.6f, 0, -4.25f), new Vector3(-11.6f, 0, -4.25f), new Vector3(-10.4f, 0, -4.25f),
                new Vector3(10.4f, 0, -4.25f), new Vector3(11.6f, 0, -4.25f), new Vector3(13.2f, 0, -5.0f), new Vector3(16.75f, 0, -6.2f) },
            new[] { new Vector3(-15.5f, 0, -5.5f), new Vector3(-15.25f, 0, -3.0f), new Vector3(-15.25f, 0, 0.4f), new Vector3(-15.25f, 0, 2.5f),
                new Vector3(13.75f, 0, 2.5f), new Vector3(13.75f, 0, 0.4f), new Vector3(13.6f, 0, -1.2f), new Vector3(13.6f, 0, -3.6f), new Vector3(16.75f, 0, -6.2f) },
        };
        /// <summary>game.gd:152-163 kind: [hear range, loud (can startle), ping text, sound event, size, pitch].</summary>
        public static readonly GdDict<string, NapNoiseDef> NoiseDefs = new GdDict<string, NapNoiseDef>
        {
            ["creak"] = new NapNoiseDef(HearCreak, false, "*creak*", "impact", 0.5, 0.55),
            ["step"] = new NapNoiseDef(HearStep, false, "*thud thud*", "impact_light", 0.4, 0.7),
            ["thump"] = new NapNoiseDef(HearStep, false, "*thump*", "impact_light", 0.4, 0.7),
            ["clink"] = new NapNoiseDef(99.0, false, "*clink*", "impact_light", 0.4, 1.6),
            ["clatter"] = new NapNoiseDef(10.0, false, "*clatter*", "impact_light", 0.5, 1.3),
            ["crash"] = new NapNoiseDef(99.0, true, "*CRASH*", "impact_heavy", 1.2, 1.0),
            ["hiss"] = new NapNoiseDef(99.0, true, "*HISS*", "steam", 0.8, 1.9),
            ["mrrp"] = new NapNoiseDef(6.0, false, "*mrrp*", "steam", 0.3, 2.4),
            ["chatter"] = new NapNoiseDef(TalkHear + 1.0, false, "*whispering*", "", 0.0, 1.0),   // voice chat (no sound: she hears you)
            ["shout"] = new NapNoiseDef(TalkHear + 1.0, true, "*CHATTER*", "", 0.0, 1.0),
        };

        /// <summary>game.gd:235-242 _init: camera.</summary>
        public const double CamDist = 11.0;
        /// <summary>game.gd:239</summary>
        public const double CamPitch = -55.0;
        /// <summary>game.gd:240</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(-15.5f, 0.5f, -2.5f);
        /// <summary>game.gd:241</summary>
        public const double KillY = -6.0;

        // ------------------------------------------------------------ the house (every peer)

        /// <summary>game.gd:384-399 creak_rects: every creaky board as a Rect2 on the floor (x, z).</summary>
        public static List<Rect2> CreakRects(IReadOnlyList<int> rows, int kitchenCol = 1)
        {
            var o = new List<Rect2>();
            for (int c = 0; c < rows.Count; c++)
            {
                int a = rows[c];
                int b = c > 0 ? rows[c - 1] : a;
                for (int r = 0; r < 3; r++)
                    if (r != a && r != b)
                        o.Add(new Rect2((float)(HallX0 + c), (float)(HallZ0 + r * HallRow), 1.0f, (float)HallRow));
            }
            for (int c = 0; c < 3; c++)   // kitchen, in front of the jar: one column is safe
            {
                if (c == kitchenCol)
                    continue;
                for (int r = 0; r < 2; r++)
                    o.Add(new Rect2((float)(KitchenX - 0.5 + c * (2.5 / 3.0)), (float)(-6.8 + r * 0.5), (float)(2.5 / 3.0), 0.5f));
            }
            return o;
        }

        /// <summary>game.gd:402-408 silent_path: the hallway's silent cells, west to east (cell centres).</summary>
        public static List<Vector3> SilentPath(IReadOnlyList<int> rows)
        {
            var o = new List<Vector3>();
            for (int c = 0; c < rows.Count; c++)
            {
                if (c > 0 && rows[c] != rows[c - 1])
                    o.Add(new Vector3((float)(HallX0 + c + 0.5), 0, (float)(HallZ0 + (rows[c - 1] + 0.5) * HallRow)));
                o.Add(new Vector3((float)(HallX0 + c + 0.5), 0, (float)(HallZ0 + (rows[c] + 0.5) * HallRow)));
            }
            return o;
        }

        /// <summary>game.gd:412 kitchen_safe_x: the kitchen's silent creak column's middle x.</summary>
        public static double KitchenSafeX(int kitchenSafe) => KitchenX - 0.5 + (kitchenSafe + 0.5) * (2.5 / 3.0);

        // ------------------------------------------------------------ helpers

        /// <summary>game.gd:508 _yaw_of.</summary>
        public static double YawOf(Vector3 v) => Math.Atan2(-v.X, -v.Z);

        /// <summary>game.gd:512 _fwd.</summary>
        public static Vector3 Fwd(double yaw) => new Vector3((float)-Math.Sin(yaw), 0, (float)-Math.Cos(yaw));

        /// <summary>game.gd:516 _flat.</summary>
        public static Vector2 Flat(Vector3 v) => new Vector2(v.X, v.Z);

        /// <summary>game.gd:520-524 room_of.</summary>
        public static string RoomOf(Vector3 pos)
        {
            foreach (var r in Rooms)
                if (pos.X >= r.X0 && pos.X <= r.X1 && pos.Z >= r.Z0 && pos.Z <= r.Z1)
                    return r.Name;
            return "Outside";
        }

        /// <summary>game.gd:527 in_fort.</summary>
        public static bool InFort(Vector3 pos) =>
            pos.X >= FortLo.X && pos.X <= FortHi.X && pos.Z >= FortLo.Y && pos.Z <= FortHi.Y && pos.Y < 2.5;

        /// <summary>game.gd:531-538 _on_creak: standing on one of this house's creaky boards.</summary>
        public static bool OnCreak(NapState s, Vector3 pos)
        {
            if (pos.Y > 1.3)
                return false;
            var q = new Vector2(pos.X, pos.Z);
            foreach (var r in s.Creaks)
                if (r.HasPoint(q))
                    return true;
            return false;
        }

        /// <summary>game.gd:1286 _jars: the jars open this round.</summary>
        public static List<Vector3> Jars(NapState s) => s.Jar2 >= 0 ? new List<Vector3> { Jar, Jar2Pos } : new List<Vector3> { Jar };

        /// <summary>game.gd:1290-1294 _near_jar: the jar within JAR_R, or INF.</summary>
        public static Vector3 NearJar(NapState s, Vector3 pos)
        {
            foreach (var j in Jars(s))
                if (Flat(pos - j).LengthGd() <= JarR)
                    return j;
            return GdVec.Inf;
        }

        static NapBody? Player(NapRoster r, int pid) => r.Bodies.Get(pid, null!);

        /// <summary>game.gd:1150-1157 pname_of / _nm: the body's name (bots), else the roster name, else "someone".</summary>
        public static string Nm(NapRoster r, int pid)
        {
            var p = Player(r, pid);
            if (p != null)
                return p.PName;
            return r.Names.TryGetValue(pid, out var n) ? n : "someone";
        }

        /// <summary>game.gd:549-555 _raiders: bodies that are not Grandma (all in the round here; round_mode benches).</summary>
        public static List<NapBody> Raiders(NapState s, NapRoster r)
        {
            var o = new List<NapBody>();
            foreach (var kv in r.Bodies)
                if (!s.It.Has(kv.Key) && !s.Its.Contains(kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:558 bench_spot: the front lawn.</summary>
        public static readonly Vector3 BenchSpot = new Vector3(-3.0f, 1.0f, 6.5f);

        /// <summary>game.gd:562-567 _present_its.</summary>
        public static List<int> PresentIts(NapState s, NapRoster r)
        {
            var o = new List<int>();
            foreach (int pid in s.Its)
                if (Player(r, pid) != null)
                    o.Add(pid);
            return o;
        }

        /// <summary>round_mode.gd:282 crowd_ids.</summary>
        public static List<int> CrowdIds(NapState s, NapRoster r)
        {
            var o = new List<int>();
            foreach (int pid in r.Everyone)
                if (!s.Its.Contains(pid))
                    o.Add(pid);
            return o;
        }

        /// <summary>game.gd:570-573 _rsd: a raider's state, made on first use.</summary>
        public static NapRaider Rsd(NapState s, int pid)
        {
            if (!s.Rs.Has(pid))
                s.Rs[pid] = new NapRaider();
            return s.Rs[pid];
        }

        /// <summary>game.gd:582 _hv: horizontal speed.</summary>
        public static double Hv(NapBody b) => new Vector2(b.Vel.X, b.Vel.Z).LengthGd();

        /// <summary>game.gd:586-590 _held_cookie: the live cookie in their hands, or null.</summary>
        public static NapCookie? HeldCookie(NapState s, NapBody p) =>
            p.GrabCookie != 0 && s.CookieEnts.TryGetValue(p.GrabCookie, out var c) ? c : null;

        /// <summary>game.gd:663 timeout_winners: Grandma wins on the clock.</summary>
        public static List<int> TimeoutWinners(NapState s, NapRoster r) => PresentIts(s, r);

        /// <summary>game.gd:667-671 round_spawn: Grandma at her seat, kids in the bedroom by the fort (16 spots).</summary>
        public static Vector3 RoundSpawn(IReadOnlyList<int> its, int pid, int i)
        {
            int k = -1;
            for (int j = 0; j < its.Count; j++)
                if (its[j] == pid)
                {
                    k = j;
                    break;
                }
            if (k >= 0 && k < Seats.Length)
                return Seats[k] + GdVec.Up;
            return new Vector3((float)(-17.3 + (i % 4) * 1.05), 1.0f, (float)(-3.0 + (i / 4 % 4) * 1.05));
        }

        /// <summary>game.gd:750 target_for: cookies needed (flat, capped).</summary>
        public static int TargetFor(int raiders, int nIts) =>
            (int)GdMath.ClampI(GdMath.RoundI(raiders * 0.8) + (nIts <= 1 ? TargetBonus1It : TargetBonus2It), 3, TargetMax);

        /// <summary>game.gd:754-760 _calc_target (also recompute_target).</summary>
        public static void CalcTarget(NapState s, NapRoster r)
        {
            int nIts = PresentIts(s, r).Count;
            int raiders = Math.Max(0, r.Everyone.Count - nIts);
            s.Target = TargetFor(raiders, nIts);
            if (s.Lab == "gn_run")
                s.Target = 99;
        }

        /// <summary>game.gd:1446-1453 _state_word: her state over her chair.</summary>
        public static string StateWord(string st, double tl)
        {
            switch (st)
            {
                case "deep": return GdFormat.F("deep sleep (%d)", GdMath.CeilI(tl));
                case "nap": return "zzz";
                case "stir": case "snort": return "HM?!";
                case "look": return "EYES OPEN";
                case "cool": return "...zzz";
            }
            return "zzz";
        }

        /// <summary>game.gd:1456 round_lines: the cookie count.</summary>
        public static List<string> RoundLines(NapState s) => new List<string> { GdFormat.F("COOKIES %d / %d", s.CookiesN, s.Target) };

        /// <summary>game.gd:2288-2291 unstuck_allowed (<paramref name="inVehicle"/> = p.vehicle != null).</summary>
        public static string UnstuckAllowed(NapState s, int pid, bool inVehicle) =>
            s.It.Has(pid) && inVehicle ? "You're Grandma: stay in your chair!" : "";

        // ------------------------------------------------------------ round setup

        /// <summary>game.gd:687-706 setup_round (state; the recliners, props and cats are engine side).
        /// <paramref name="spawnJar2"/> spawns the second jar and returns its eid.</summary>
        public static void SetupRound(NapState s, NapRoster r, Func<int> spawnJar2, NapEvents ev)
        {
            foreach (int id in s.Cookies)
                Despawn(s, id, ev);
            s.Cookies.Clear();
            s.Rs.Clear();
            s.SlappedBy.Clear();
            s.Shoved.Clear();
            s.It.Clear();
            s.CookiesN = 0;
            s.Restless = false;
            SetupIts(s, r);
            OpenJar2(s, r, spawnJar2);
        }

        /// <summary>game.gd:709-721 _open_jar2: a second jar when the house is busy.</summary>
        public static void OpenJar2(NapState s, NapRoster r, Func<int> spawnJar2)
        {
            if (s.Jar2 >= 0)
                s.Jar2 = -1;   // (the engine despawns the old one)
            if (r.Everyone.Count < Jar2From && s.Lab != "gn_rules")
                return;
            s.Jar2 = spawnJar2();
        }

        /// <summary>game.gd:724-743 _setup_its: Grandma (and Grandpa) states for this round's ITs.</summary>
        public static void SetupIts(NapState s, NapRoster r)
        {
            s.It.Clear();
            for (int k = 0; k < Math.Min(s.Its.Count, Seats.Length); k++)
                s.It[s.Its[k]] = new NapIt { Idx = k, St = "deep", T = DeepSleep, Yaw = SeatYaw[k], Seat = Seats[k] };
            CalcTarget(s, r);
        }

        // ------------------------------------------------------------ Grandma

        /// <summary>game.gd:876-912 _it_inputs: remember her buttons, hand the engine an empty input (the aim stays),
        /// swivel toward the camera (or snap toward a startling noise). The engine then turns the recliner to Yaw.</summary>
        public static void ItInputs(NapState s, NapRoster r, double dt)
        {
            foreach (var kv in s.It)
            {
                int pid = kv.Key;
                var it = kv.Value;
                if (Player(r, pid) == null)
                    continue;
                var inp = s.Inputs.Get(pid, null!) ?? new NapInput();
                if (!inp.Gn)
                    it.Raw = inp;
                var raw = it.Raw;
                int b = raw.B;
                it.Pressed = it.Pressed | (b & ~it.Prev);
                it.Prev = b;
                Vector3 a = raw.A ?? Fwd(it.Yaw);
                s.Inputs[pid] = new NapInput { B = 0, A = a, Gn = true };
                double want = it.Yaw;
                double rate = SwivelNap;
                if (it.Spin > 0.0)
                {
                    want = it.SpinYaw;
                    rate = SwivelStartle;
                }
                else
                {
                    if (new Vector2(a.X, a.Z).LengthGd() > 0.1)
                        want = YawOf(a);
                    if (it.St == "stir" || it.St == "look")
                        rate = SwivelAwake;
                }
                double d = GdMath.Wrapf(want - it.Yaw, -Math.PI, Math.PI);
                double step = GdMath.Clamp(d, -GdMath.DegToRad(rate) * dt, GdMath.DegToRad(rate) * dt);
                it.Yaw = GdMath.Wrapf(it.Yaw + step, -Math.PI, Math.PI);
            }
        }

        static double Mult(NapState s) => s.Restless ? RestlessMult : 1.0;

        /// <summary>game.gd:927-948 round_tick. <paramref name="clear"/> = a clear line from her eyes to that raider
        /// (_see's rays, engine side); <paramref name="spawnCookie"/> spawns a cookie at a point and returns its eid.</summary>
        public static void RoundTick(NapState s, NapRoster r, double dt, Func<int, NapBody, bool> clear,
            Func<Vector3, int> spawnCookie, NapEvents ev)
        {
            if (!s.Restless && s.RoundLeft <= RestlessAt)
            {
                s.Restless = true;
                ev.Said.Add(("Grandma is getting restless...", true));
            }
            var seen = new GdDict<int, int>();
            foreach (int pid in s.It.Keys())
                TickIt(s, r, pid, dt, seen, clear, ev);
            foreach (var b in Raiders(s, r))
            {
                var rs = Rsd(s, b.Pid);
                if (seen.Has(b.Pid))
                {
                    rs.Spot = rs.Spot + dt;
                    if (rs.Spot >= SpotTime)
                        Bust(s, r, b, seen[b.Pid], ev);
                }
                else
                {
                    rs.Spot = Math.Max(0.0, rs.Spot - 2.0 * dt);
                }
            }
            TickRaiders(s, r, dt, spawnCookie, ev);
            TickCookies(s, r, ev);
            if (s.Phase == "play" && s.CookiesN >= s.Target)
            {
                ev.Said.Add(("The kids pulled it off!", true));
                EndRound(s, CrowdIds(s, r), ev);
            }
        }

        /// <summary>game.gd:915-924 end_round (only in "play").</summary>
        public static void EndRound(NapState s, List<int> winners, NapEvents ev)
        {
            if (s.Phase != "play")
                return;
            ev.Calls.Add(new NapCall(NapCallKind.End, 0, 0, default, 0, 0, "", null, new List<int>(winners)));
        }

        /// <summary>game.gd:955-1004 _tick_it: Grandma's state machine (deep / nap / stir / look / cool / snort) and
        /// the cane.</summary>
        public static void TickIt(NapState s, NapRoster r, int pid, double dt, GdDict<int, int> seen,
            Func<int, NapBody, bool> clear, NapEvents ev)
        {
            var it = s.It[pid];
            if (Player(r, pid) == null)
                return;
            int pressed = it.Pressed;
            it.Pressed = 0;
            it.Cane = it.Cane - dt;
            it.Scd = it.Scd - dt;
            it.Spin = it.Spin - dt;
            switch (it.St)
            {
                case "deep":
                    it.T = it.T - dt;
                    if ((pressed & 1) != 0)
                        Snort(it, ev);
                    else if (it.T <= 0.0)
                        it.St = "nap";
                    break;
                case "nap":
                    if ((pressed & 8) != 0)
                        StirUp(it, false, ev);
                    else if ((pressed & 1) != 0)
                        Snort(it, ev);
                    break;
                case "stir":
                    it.T = it.T - dt;
                    if (it.T <= 0.0)
                    {
                        it.St = "look";
                        it.T = it.Startled ? StartleLook : LookMax;
                        it.LookT = 0.0;
                        Sound(ev, "hover", it.Seat + GdVec.Up, 0.8, 0.6);
                    }
                    break;
                case "look":
                    it.LookT = it.LookT + dt;
                    it.T = it.T - dt;
                    See(s, r, pid, it, dt, seen, clear);
                    if ((pressed & 8) != 0 || it.T <= 0.0)
                        CloseEyes(s, it);
                    break;
                case "cool":
                    it.T = it.T - dt;
                    if (it.T <= 0.0)
                        it.St = "nap";
                    break;
                case "snort":
                    it.T = it.T - dt;
                    if (it.T <= 0.0)
                    {
                        it.St = "cool";
                        it.T = SnortCool * Mult(s);
                    }
                    break;
            }
            if ((pressed & 4) != 0 && it.Cane <= 0.0)
                Cane(s, r, pid, it, ev);
        }

        /// <summary>game.gd:1007-1011 _stir.</summary>
        static void StirUp(NapIt it, bool startle, NapEvents ev)
        {
            it.St = "stir";
            it.T = startle ? StartleStir : Stir;
            it.Startled = startle;
            Sound(ev, "oof", it.Seat + GdVec.Up, 1.0, 0.5);
        }

        /// <summary>game.gd:1014-1017 _snort: exactly like a stir.</summary>
        static void Snort(NapIt it, NapEvents ev)
        {
            it.St = "snort";
            it.T = Stir;
            Sound(ev, "oof", it.Seat + GdVec.Up, 1.0, 0.5);
        }

        /// <summary>game.gd:1020-1036 _close_eyes: bank hidden seconds, then cool down (or resume after a startle).</summary>
        static void CloseEyes(NapState s, NapIt it)
        {
            foreach (var kv in s.Rs)
            {
                var rs = kv.Value;
                if (rs.Hide > 0.0)
                {
                    s.HiddenS[kv.Key] = s.HiddenS.Get(kv.Key, 0.0) + rs.Hide;
                    rs.Hide = 0.0;
                }
            }
            if (it.Startled)
            {
                it.Startled = false;
                it.St = it.ResumeSt;
                it.T = it.ResumeT;
                if (it.St == "cool" && it.T <= 0.0)
                    it.St = "nap";
            }
            else
            {
                it.St = "cool";
                it.T = Math.Min(CoolBase + CoolPerS * it.LookT, CoolMax) * Mult(s);
            }
        }

        /// <summary>game.gd:1039-1056 _startle: loud noise nearby: she wakes up for free, on its own cooldown.</summary>
        public static bool Startle(NapState s, int pid, Vector3 pos, NapEvents ev)
        {
            var it = s.It[pid];
            if (it.Scd > 0.0 || !(it.St == "nap" || it.St == "cool" || it.St == "snort") || s.Lab == "gn_win" || s.Lab == "gn_run")
                return false;   // (those labs measure a Grandma who never looks)
            if (it.St == "cool")
            {
                it.ResumeSt = "cool";
                it.ResumeT = it.T;
            }
            else if (it.St == "snort")
            {
                it.ResumeSt = "cool";
                it.ResumeT = SnortCool * Mult(s);
            }
            else
            {
                it.ResumeSt = "nap";
                it.ResumeT = 0.0;
            }
            StirUp(it, true, ev);
            it.Spin = StartleSpin;
            it.SpinYaw = YawOf(pos - it.Seat);
            it.Scd = StartleCd;
            Send(ev, pid, "_c_startle", new object[] { it.SpinYaw });
            return true;
        }

        /// <summary>game.gd:1059 _eye.</summary>
        public static Vector3 Eye(NapIt it) => it.Seat + GdVec.Up * (float)EyeUp;

        /// <summary>game.gd:1064-1106 _see: in the cone, a clear line (<paramref name="clear"/>), and moving = seen;
        /// still = hiding seconds.</summary>
        public static void See(NapState s, NapRoster r, int pid, NapIt it, double dt, GdDict<int, int> seen, Func<int, NapBody, bool> clear)
        {
            Vector3 eye = Eye(it);
            Vector3 fwd = Fwd(it.Yaw);
            foreach (var b in Raiders(s, r))
            {
                Vector3 to = b.Pos - eye;
                var fl = new Vector2(to.X, to.Z);
                if (fl.LengthGd() > SightRange || fl.LengthGd() < 0.01)
                    continue;
                if (Math.Abs(GdMath.RadToDeg(new Vector2(fwd.X, fwd.Z).AngleTo(fl))) > ConeHalf)
                    continue;
                if (!clear(pid, b))
                    continue;
                bool moving = Hv(b) > MoveSpeed || Math.Abs(b.Vel.Y) > MoveVy || b.Knocked > 0.0;
                // Not their fault: slapped or caned into motion just now; a busted kid lying in bed can't be seen.
                var rs0 = Rsd(s, b.Pid);
                if (s.Now - s.Shoved.Get(b.Pid, -99.0) <= ShoveGrace || s.Now < rs0.BedUntil)
                    moving = false;
                if (moving)
                {
                    if (!seen.Has(b.Pid))
                        seen[b.Pid] = pid;
                }
                else
                {
                    var rs = Rsd(s, b.Pid);
                    rs.Hide = rs.Hide + dt;
                }
            }
        }

        /// <summary>game.gd:1109-1147 _bust: back to bed (the cookie in hand is lost).</summary>
        public static void Bust(NapState s, NapRoster r, NapBody b, int by, NapEvents ev)
        {
            int pid = b.Pid;
            var c = HeldCookie(s, b);
            if (c != null)
            {
                s.Cookies.Remove(c.Eid);
                Despawn(s, c.Eid, ev);
            }
            ev.Calls.Add(new NapCall(NapCallKind.Fx, pid, 0, b.Pos, 1.0, 0, "poof", null, null));
            Sound(ev, "jingle", b.Pos, 1.0, 1.0);
            Knock(ev, b, 0.05);
            Respawn(ev, pid, Beds[s.BedI % Beds.Length]);
            s.BedI += 1;
            Knock(ev, b, Grounded);
            var rs = Rsd(s, pid);
            rs.BedUntil = s.Now + Grounded + 0.3;   // in bed: unseen until they're up (review 3.21 S4)
            rs.Spot = 0.0;
            rs.Hide = 0.0;
            rs.Jar = 0.0;
            s.Busted[pid] = s.Busted.Get(pid, 0) + 1;
            if (s.Its.Contains(by))
                s.Catches[by] = s.Catches.Get(by, 0) + 1;
            s.TotBusts += 1;
            string blame = "";
            if (s.SlappedBy.TryGetValue(pid, out var sl) && s.Now - sl.T <= ShoveGrace + 1.5 && sl.By != pid)
            {
                s.Snitch[sl.By] = s.Snitch.Get(sl.By, 0) + 1;
                if (!s.Its.Contains(sl.By))
                    ev.Calls.Add(new NapCall(NapCallKind.Helper, sl.By, 0, default, 0, 0, "", null, null));
                blame = GdFormat.F("   (thanks, %s)", Nm(r, sl.By));
            }
            ev.Said.Add((GdFormat.F("BUSTED! %s → back to bed%s", b.PName, blame), true));
            foreach (int ip in s.It.Keys())
                Send(ev, ip, "_c_flash", new object[] { GdFormat.F("BUSTED %s!", b.PName) });
        }

        /// <summary>game.gd:1160-1173 _cane: knocks raiders in front of her chair (never busts).</summary>
        public static void Cane(NapState s, NapRoster r, int pid, NapIt it, NapEvents ev)
        {
            it.Cane = CaneCd;
            Sound(ev, "slap", it.Seat + Fwd(it.Yaw) * 1.2f + GdVec.Up, 1.0, 0.8);
            Vector3 fwd = Fwd(it.Yaw);
            foreach (var b in Raiders(s, r))
            {
                Vector3 to = b.Pos - it.Seat;
                var fl = new Vector2(to.X, to.Z);
                if (fl.LengthGd() > CaneReach || Math.Abs(GdMath.RadToDeg(new Vector2(fwd.X, fwd.Z).AngleTo(fl))) > CaneArc)
                    continue;
                Knock(ev, b, 1.0);   // drops what they hold
                ev.Calls.Add(new NapCall(NapCallKind.Impulse, b.Pid, 0,
                    (new Vector3(to.X, 0, to.Z).Normalized() * 3.0f + GdVec.Up * 1.5f) * (float)b.Mass, 0, 0, "", null, null));
                s.Shoved[b.Pid] = s.Now;
                ev.Calls.Add(new NapCall(NapCallKind.Fx, b.Pid, 0, b.Pos, 0.4, 0, "poof", null, null));
            }
        }

        /// <summary>game.gd:1176-1179 on_slap (b is a player).</summary>
        public static void OnSlap(NapState s, int a, int b)
        {
            s.SlappedBy[b] = (a, s.Now);
            s.Shoved[b] = s.Now;
        }

        /// <summary>game.gd:1186-1211 _noise: everyone hears the sound; each Grandma in range gets a ping; loud ones
        /// can startle. Returns true if it startled someone.</summary>
        public static bool Noise(NapState s, string kind, Vector3 pos, int src, NapEvents ev)
        {
            var n = NoiseDefs[kind];
            if (n.Event != "")
                Sound(ev, n.Event, pos, n.Size, n.Pitch);
            bool startled = false;
            foreach (int pid in s.It.Keys())
            {
                var it = s.It[pid];
                double d = Flat(pos - it.Seat).LengthGd();
                if (d > n.Hear)
                    continue;
                it.Heard.Add(new NapHeard(s.Now, pos, kind));
                if (it.Heard.Count > 8)
                    it.Heard.RemoveAt(0);
                it.Pings += 1;
                Send(ev, pid, "_c_ping", new object[] { n.Ping, pos, n.Loud, RoomOf(pos) });
                if (n.Loud && d <= StartleR && Startle(s, pid, pos, ev))
                    startled = true;
            }
            return startled;
        }

        // ------------------------------------------------------------ the kids

        /// <summary>game.gd:1214-1283 _tick_raiders: thumps, footsteps, creaks, voice, the jar, eating.</summary>
        public static void TickRaiders(NapState s, NapRoster r, double dt, Func<Vector3, int> spawnCookie, NapEvents ev)
        {
            foreach (var b in Raiders(s, r))
            {
                int pid = b.Pid;
                var rs = Rsd(s, pid);
                var inp = s.Inputs.Get(pid, null!);
                int bt = inp != null ? inp.B : 0;
                int pressed = bt & ~rs.Prev;
                rs.Prev = bt;
                double hv = Hv(b);
                bool ground = b.Grounded;
                if (!ground)
                {
                    rs.Air = rs.Air + dt;
                }
                else
                {
                    if (rs.Air > 0.5 && b.Knocked <= 0.0)
                        Noise(s, "thump", b.Pos, pid, ev);
                    rs.Air = 0.0;
                }
                if ((bt & 16) != 0 && hv > SprintNoise && ground)
                {
                    rs.Step = rs.Step - dt;
                    if (rs.Step <= 0.0)
                    {
                        rs.Step = StepGap;
                        Noise(s, "step", b.Pos, pid, ev);
                    }
                }
                else
                {
                    rs.Step = StepGap * 0.5;
                }
                rs.Creak = rs.Creak - dt;
                if (ground && hv > CreakSpeed && rs.Creak <= 0.0 && OnCreak(s, b.Pos))
                {
                    rs.Creak = 0.45;
                    Noise(s, "creak", b.Pos, pid, ev);
                }
                // Voice chat: talking loudly near her chair fills a wake-up meter.
                double lv = b.Voice;
                bool nearIt = false;
                foreach (var kv in s.It)
                    if (Flat(b.Pos - kv.Value.Seat).LengthGd() <= TalkHear)
                        nearIt = true;
                if (lv > TalkLoud && nearIt)
                {
                    rs.Talk = rs.Talk + dt / TalkFill * Math.Min(lv / TalkLoud, 3.0);
                    rs.TalkPeak = Math.Max(rs.TalkPeak, lv);
                }
                else
                {
                    rs.Talk = Math.Max(0.0, rs.Talk - TalkDrain * dt);
                }
                if (rs.Talk >= 1.0)
                {
                    bool shout = rs.TalkPeak >= TalkShout;
                    rs.Talk = 0.0;
                    rs.TalkPeak = 0.0;
                    Noise(s, shout ? "shout" : "chatter", b.Pos, pid, ev);
                }
                // Cookie jar: hold grab next to it.
                rs.Jcd = rs.Jcd - dt;
                bool nearJar = NearJar(s, b.Pos) != GdVec.Inf;
                // At the jar, {grab} means "a cookie": let go of people there (the engine also sets grab_lock).
                if (nearJar && b.GrabPlayer != 0)
                    Release(ev, b);
                if ((bt & 2) != 0 && nearJar && HeldCookie(s, b) == null && b.Knocked <= 0.0 && rs.Jcd <= 0.0)
                {
                    rs.Jar = rs.Jar + dt;
                    if (rs.Jar >= JarHold)
                    {
                        rs.Jar = 0.0;
                        rs.Jcd = 0.8;
                        TakeCookie(s, b, spawnCookie, ev);
                    }
                }
                else
                {
                    rs.Jar = 0.0;
                }
                // Eat the evidence.
                var c = HeldCookie(s, b);
                if (c != null && (pressed & 8) != 0)
                {
                    s.Cookies.Remove(c.Eid);
                    Despawn(s, c.Eid, ev);
                    s.Eaten[pid] = s.Eaten.Get(pid, 0) + 1;
                    ev.Said.Add((GdFormat.F("%s ate the evidence. Nom.", b.PName), false));
                    Sound(ev, "grab", b.Pos, 0.5, 0.7);
                }
            }
        }

        /// <summary>game.gd:1297-1321 _take_cookie: a cookie straight into their hands, a clink, at most MAX_COOKIES.</summary>
        public static void TakeCookie(NapState s, NapBody b, Func<Vector3, int> spawnCookie, NapEvents ev)
        {
            Vector3 at = b.Pos + b.AimFlat * 0.7f + GdVec.Up * 0.1f;
            at.Y = (float)Math.Max(at.Y, 1.1);
            int eid = spawnCookie(at);
            s.CookieEnts[eid] = new NapCookie { Eid = eid, Pos = at, LastToucher = b.Pid };
            ev.Calls.Add(new NapCall(NapCallKind.Spawn, b.Pid, eid, at, 0, 0, "", null, null));
            s.Cookies.Add(eid);
            if (b.GrabPlayer != 0 || b.GrabCookie != 0)
                Release(ev, b);
            b.GrabCookie = eid;
            ev.Calls.Add(new NapCall(NapCallKind.Grab, b.Pid, eid, default, 0, 0, "", null, null));
            Vector3 jat = NearJar(s, b.Pos);
            Noise(s, "clink", jat == GdVec.Inf ? Jar : jat, b.Pid, ev);
            while (s.Cookies.Count > MaxCookies)
            {
                var old = s.CookieEnts.Get(s.Cookies[0], null!);
                s.Cookies.RemoveAt(0);
                if (old != null && old.Grabbers == 0)
                    Despawn(s, old.Eid, ev);
            }
        }

        /// <summary>game.gd:1324-1339 _tick_cookies: loose cookies in the fort and kids carrying one into it deliver.</summary>
        public static void TickCookies(NapState s, NapRoster r, NapEvents ev)
        {
            var keep = new List<int>();
            foreach (int id in s.Cookies)
            {
                var c = s.CookieEnts.Get(id, null!);
                if (c == null)
                    continue;
                if (InFort(c.Pos) && c.Grabbers == 0)
                {
                    Deliver(s, r, c, ev);
                    continue;
                }
                keep.Add(id);
            }
            s.Cookies = keep;
            foreach (var b in Raiders(s, r))
            {
                var c = HeldCookie(s, b);
                if (c != null && InFort(b.Pos))
                {
                    s.Cookies.Remove(c.Eid);
                    Deliver(s, r, c, ev);
                }
            }
        }

        /// <summary>game.gd:1342-1355 _deliver.</summary>
        static void Deliver(NapState s, NapRoster r, NapCookie c, NapEvents ev)
        {
            int who = c.LastToucher;
            Despawn(s, c.Eid, ev);
            s.CookiesN += 1;
            s.TotCookies += 1;
            if (who != 0)
            {
                s.Delivered[who] = s.Delivered.Get(who, 0) + 1;
                ev.Calls.Add(new NapCall(NapCallKind.Points, who, 0, default, 1.0, 0, "", null, null));
            }
            Sound(ev, "grab", FortC + GdVec.Up, 1.0, 1.2);
            ev.Said.Add((GdFormat.F("+1 COOKIE   %s   (%d / %d)", who != 0 ? Nm(r, who) : "Somebody", s.CookiesN, s.Target), false));
        }

        // ------------------------------------------------------------ noisy props and cats

        static double HvProp(NapProp p) => new Vector2(p.Vel.X, p.Vel.Z).LengthGd();

        /// <summary>game.gd:1358-1392 _tick_props: a noisy prop that tips over crashes; cats hiss when picked up, get
        /// thrown, or get run past, and creak the boards.</summary>
        public static void TickProps(NapState s, NapRoster r, NapEvents ev)
        {
            foreach (int id in s.Noisy.Keys())
            {
                var pr = s.Props.Get(id, null!);
                if (pr == null)
                {
                    s.Noisy.Remove(id);
                    continue;
                }
                var info = s.Noisy[id];
                double up = pr.Up;
                if (up < 0.4 && !info.Tipped)
                {
                    info.Tipped = true;
                    Crash(s, pr, ev);
                }
                else if (up > 0.8)
                {
                    info.Tipped = false;
                }
            }
            foreach (int id in s.Cats)
            {
                var cat = s.Props.Get(id, null!);
                if (cat == null)
                    continue;
                var cs = s.CatSt[id];
                bool held = cat.Grabbers > 0;
                if (held && !cs.Held)
                    Hiss(s, cat, false, ev);
                if (!held && cs.Held)
                {
                    cs.Thrown = true;   // let go: a hard landing now is a throw
                    cs.ThrownT = s.Now;
                }
                cs.Held = held;
                if (cs.Thrown && s.Now - (cs.ThrownT ?? 0.0) > 2.0)
                    cs.Thrown = false;
                foreach (var b in Raiders(s, r))
                {
                    if (Flat(b.Pos - cat.Pos).LengthGd() < 0.8 && Hv(b) > 2.0)
                    {
                        Hiss(s, cat, true, ev);
                        break;
                    }
                }
                cs.CreakT = cs.CreakT - 1.0 / 60.0;
                if (HvProp(cat) > CreakSpeed && cs.CreakT <= 0.0 && OnCreak(s, cat.Pos))
                {
                    cs.CreakT = 0.6;
                    Noise(s, "creak", cat.Pos, 0, ev);
                }
            }
        }

        /// <summary>game.gd:1395-1404 _hiss: a mrrp (picked up) or a HISS (loud: can startle her); a thrown cat that
        /// startles her counts for the thrower.</summary>
        public static void Hiss(NapState s, NapProp cat, bool loud, NapEvents ev)
        {
            var cs = s.CatSt[cat.Eid];
            if (s.Now - cs.HissT < 1.5)
                return;
            cs.HissT = s.Now;
            bool startled = Noise(s, loud ? "hiss" : "mrrp", cat.Pos, 0, ev);
            if (loud && startled && cs.Thrown)
            {
                int who = cat.LastToucher;
                if (who != 0)
                    s.Wrangler[who] = s.Wrangler.Get(who, 0) + 1;
            }
        }

        /// <summary>game.gd:1407-1415 _crash: a CRASH (once per 3 s per prop), blamed on whoever touched it last.</summary>
        public static void Crash(NapState s, NapProp pr, NapEvents ev)
        {
            if (!s.Noisy.TryGetValue(pr.Eid, out var info) || s.Now - info.CrashT < 3.0)
                return;
            info.CrashT = s.Now;
            int who = pr.LastToucher;
            if (who != 0 && !s.Its.Contains(who))
                s.Clumsy[who] = s.Clumsy.Get(who, 0) + 1;
            Noise(s, "crash", pr.Pos, who, ev);
        }

        /// <summary>game.gd:1418-1430 on_prop_jolt: a hard knock on a cat (HISS), a cookie or a noisy prop (clatter,
        /// once per 0.5 s).</summary>
        public static void OnPropJolt(NapState s, NapProp prop, double dv, NapEvents ev)
        {
            if (s.Phase != "play" || dv < 3.0 || prop.Grabbers > 0)
                return;
            if (prop.IsCat)
            {
                if (dv > 4.0)
                    Hiss(s, prop, true, ev);
                return;
            }
            if (!(prop.IsCookie || s.Noisy.Has(prop.Eid)))
                return;
            if (s.Now - s.JoltT.Get(prop.Eid, -10.0) < 0.5)
                return;
            s.JoltT[prop.Eid] = s.Now;
            Noise(s, "clatter", prop.Pos, prop.LastToucher, ev);
        }

        /// <summary>game.gd:1433-1436 on_prop_damaged: a broken noisy prop crashes (mode.gd's damage accounting first,
        /// engine side).</summary>
        public static void OnPropDamaged(NapState s, NapProp prop, double dollars, NapEvents ev)
        {
            if (s.Phase == "play" && dollars > 0.0 && s.Noisy.Has(prop.Eid))
                Crash(s, prop, ev);
        }

        // ------------------------------------------------------------ calls

        static void Respawn(NapEvents ev, int pid, Vector3 where) =>
            ev.Calls.Add(new NapCall(NapCallKind.Respawn, pid, 0, where, 0, 0, "", null, null));

        static void Sound(NapEvents ev, string e, Vector3 pos, double size, double pitch) =>
            ev.Calls.Add(new NapCall(NapCallKind.Sound, 0, 0, pos, size, pitch, e, null, null));

        static void Send(NapEvents ev, int pid, string method, object[] args) =>
            ev.Calls.Add(new NapCall(NapCallKind.Send, pid, 0, default, 0, 0, method, args, null));

        static void Despawn(NapState s, int eid, NapEvents ev)
        {
            s.CookieEnts.Remove(eid);
            ev.Calls.Add(new NapCall(NapCallKind.Despawn, 0, eid, default, 0, 0, "", null, null));
        }

        /// <summary>player.gd:296 knock: knocked = maxf(knocked, t).</summary>
        static void Knock(NapEvents ev, NapBody b, double t)
        {
            b.Knocked = Math.Max(b.Knocked, t);
            ev.Calls.Add(new NapCall(NapCallKind.Knock, b.Pid, 0, default, t, 0, "", null, null));
        }

        /// <summary>player.gd _release.</summary>
        static void Release(NapEvents ev, NapBody b)
        {
            b.GrabPlayer = 0;
            b.GrabCookie = 0;
            ev.Calls.Add(new NapCall(NapCallKind.Release, b.Pid, 0, default, 0, 0, "", null, null));
        }
    }
}
