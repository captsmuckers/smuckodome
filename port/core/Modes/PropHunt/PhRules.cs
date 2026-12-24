using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PropHunt
{
    /// <summary>
    /// games/prop_hunt/game.gd ("Just a Lamp"), the pure game rules (the house generator is Core/PropHunt): rooms,
    /// spots, round seeds, the walk points, the disguise collider's points, what {use} copies, holding hunters, the
    /// input filter (disguise, lock, taunt, speed), disguises, tags and wrong grabs, taunts, scrapes, ball hits and
    /// misses, the round end.
    /// Engine side (phase 4, on RoundModeBase): META, build_static (walls, fixtures, dressing, yard), server_start
    /// (settings, lab / screenshot bots), _pick_its / _forced_its / _ensure_its, setup_round's layout (_new_layout:
    /// Core/PropHunt) and scenery / balls (_reset_scenery), on_prop_fell (balls back to the pile), the collider swap
    /// (<see cref="PhCallKind.Shape"/>), rotations and axis locks, _broadcast_state + the client (blind, tags, looks,
    /// cones, markers), bots, extra_results award lines, prompt_for, labs. Global randomness comes in as a
    /// GodotGlobalRandom.
    /// </summary>
    public static class PhRules
    {
        /// <summary>game.gd:95 includes the head start.</summary>
        public const double RoundTime = 90.0;
        /// <summary>game.gd:96 seconds after GO the hunter still counts (plus the 3 s countdown) (review 3.25: was 22).</summary>
        public const double Headstart = 16.0;
        /// <summary>game.gd:97 every prop taunts this often...</summary>
        public const double TauntT = 20.0;
        /// <summary>game.gd:98 ...this often for the last quarter alive, and in the last LATE_T seconds.</summary>
        public const double TauntFast = 10.0;
        /// <summary>game.gd:99</summary>
        public const double LateT = 20.0;
        /// <summary>game.gd:100 {slap} taunts at most this often.</summary>
        public const double TauntMinGap = 2.0;
        /// <summary>game.gd:101 wrong grab: stunned this long...</summary>
        public const double StunBase = 1.5;
        /// <summary>game.gd:102 ...plus this per earlier miss this round...</summary>
        public const double StunStep = 0.75;
        /// <summary>game.gd:103 ...up to this.</summary>
        public const double StunMax = 4.5;
        /// <summary>game.gd:104 a disguised prop moving faster than this...</summary>
        public const double ScrapeSpeed = 1.3;
        /// <summary>game.gd:105 ...this close to a hunter scrapes.</summary>
        public const double ScrapeR = 10.0;
        /// <summary>game.gd:106</summary>
        public const double ScrapeCd = 0.8;
        /// <summary>game.gd:107 {use} reaches things this far (and within USE_ANG of where you look).</summary>
        public const double UseR = 4.5;
        /// <summary>game.gd:108</summary>
        public const double UseAng = 26.0;
        /// <summary>game.gd:109</summary>
        public const double UseCd = 0.8;
        /// <summary>game.gd:110</summary>
        public const double BallHitV = 5.5;
        /// <summary>game.gd:111 a hunter's ball that hits real scenery stuns the thrower (review 3.25 S1).</summary>
        public const double BallMissStun = 0.75;
        /// <summary>game.gd:112 a prop's voice louder than this near a hunter scrapes (review 3.25 S2).</summary>
        public const double TalkLevel = 0.03;
        /// <summary>game.gd:113</summary>
        public const int NBalls = 6;

        /// <summary>game.gd:128-148 KINDS (id, label, size, mass, speed).</summary>
        public static readonly PhKind[] Kinds =
        {
            new PhKind("chair", "Chair", new Vector3(0.43f, 1.0f, 0.43f), 12.0, 0.95),
            new PhKind("lamp", "Lamp", new Vector3(0.28f, 1.6f, 0.33f), 10.0, 0.9),
            new PhKind("toilet", "Safe", new Vector3(0.56f, 0.81f, 0.86f), 40.0, 0.75),
            new PhKind("bin", "Trash can", new Vector3(0.5f, 1.03f, 0.56f), 14.0, 0.9),
            new PhKind("plant", "Dummy", new Vector3(0.36f, 1.11f, 0.41f), 14.0, 0.9),
            new PhKind("box", "Box", new Vector3(0.51f, 0.67f, 0.51f), 10.0, 1.0),
            new PhKind("fridge", "Locker", new Vector3(0.86f, 1.84f, 0.58f), 90.0, 0.55),
            new PhKind("stove", "Tool chest", new Vector3(0.86f, 0.9f, 0.9f), 70.0, 0.6),
            new PhKind("washer", "Money pallet", new Vector3(0.78f, 0.94f, 0.78f), 70.0, 0.6),
            new PhKind("tv", "TV", new Vector3(0.82f, 0.54f, 0.54f), 18.0, 0.85),
            new PhKind("speaker", "Gas bottle", new Vector3(0.27f, 1.15f, 0.27f), 12.0, 0.95),
            new PhKind("barrel", "Barrel", new Vector3(0.61f, 0.89f, 0.61f), 40.0, 0.75),
            new PhKind("bucket", "Bucket", new Vector3(0.32f, 0.42f, 0.32f), 6.0, 1.05),
            new PhKind("cone", "Cone", new Vector3(0.57f, 0.71f, 0.57f), 6.0, 1.0),
            new PhKind("tire", "Tire", new Vector3(0.39f, 0.66f, 0.66f), 15.0, 0.9),
            new PhKind("gnome", "Bust", new Vector3(0.36f, 0.75f, 0.36f), 14.0, 1.0),
            new PhKind("grill", "Still", new Vector3(0.7f, 0.95f, 0.7f), 30.0, 0.8),
            new PhKind("lounger", "Armchair", new Vector3(0.88f, 0.83f, 0.74f), 16.0, 0.8),
            new PhKind("microwave", "Gun case", new Vector3(0.58f, 0.36f, 0.46f), 14.0, 1.0),
        };

        /// <summary>game.gd:151 wall height.</summary>
        public const double H = 2.4;
        /// <summary>game.gd:152</summary>
        public const double X0 = -17.0;
        /// <summary>game.gd:153</summary>
        public const double X1 = 17.0;
        /// <summary>game.gd:154 back wall of the house.</summary>
        public const double ZB = -13.0;
        /// <summary>game.gd:155 front wall of the house (patio side).</summary>
        public const double ZF = -1.0;
        /// <summary>game.gd:156 yard fence (street side).</summary>
        public const double ZY = 13.0;
        /// <summary>game.gd:157</summary>
        public const double CounterTop = 0.9;
        /// <summary>game.gd:158</summary>
        public const double CabTop = 0.62;
        /// <summary>game.gd:159</summary>
        public static readonly Vector3 KitchenTable = new Vector3(-2.0f, 0, -6.5f);
        /// <summary>game.gd:160</summary>
        public static readonly Vector3 PatioTable = new Vector3(-6.0f, 0, 1.7f);
        /// <summary>game.gd:169</summary>
        public static readonly Vector3 BallsAt = new Vector3(11.8f, 0, 9.8f);
        /// <summary>game.gd:170</summary>
        public const double CountZ = 11.6;
        /// <summary>game.gd:171 count spots by hunter count (1, 2).</summary>
        public static readonly double[][] CountX = { new[] { 9.0 }, new[] { 8.0, 10.0 } };
        /// <summary>game.gd:172</summary>
        public static readonly string[] Taunts = { "taunt_squeak", "taunt_giggle", "taunt_honk", "taunt_boing", "taunt_kazoo" };
        /// <summary>game.gd:174 the front doors: room -&gt; [x, width].</summary>
        public static readonly GdDict<string, double[]> Doors = new GdDict<string, double[]>
        {
            ["living"] = new[] { -12.0, 1.5 },
            ["kitchen"] = new[] { -2.0, 1.5 },
            ["garage"] = new[] { 10.0, 3.5 },
        };
        /// <summary>game.gd:175</summary>
        public static readonly Vector3 BathDoor = new Vector3(-13.8f, 0, -9.0f);
        /// <summary>game.gd:176-177</summary>
        public static readonly Vector3[] Wander =
        {
            new Vector3(-12, 0, -6), new Vector3(-15, 0, -11), new Vector3(-2, 0, -9), new Vector3(-2, 0, -3), new Vector3(8, 0, -9),
            new Vector3(14, 0, -4), new Vector3(-12, 0, 2), new Vector3(-1, 0, 2), new Vector3(-9, 0, 8), new Vector3(3, 0, 9),
            new Vector3(14, 0, 9), new Vector3(-14, 0, 10),
        };
        /// <summary>game.gd:987 the disguise collider's bottom chamfer.</summary>
        public const double Chamfer = 0.12;

        /// <summary>game.gd:289-297 _init: camera.</summary>
        public const double CamDist = 8.0;
        /// <summary>game.gd:294</summary>
        public const double CamPitch = -42.0;
        /// <summary>game.gd:295</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(0, 1.0f, 6.0f);
        /// <summary>game.gd:296</summary>
        public const double KillY = -6.0;

        // ------------------------------------------------------------ geometry (both sides)

        /// <summary>game.gd:439 _flat.</summary>
        public static double Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        /// <summary>game.gd:443-448 room_of.</summary>
        public static string RoomOf(Vector3 p)
        {
            if (p.Z >= ZF)
                return "yard";
            if (p.X < -7.0)
                return p.X < -13.0 && p.Z < -9.0 ? "bath" : "living";
            return p.X < 3.0 ? "kitchen" : "garage";
        }

        /// <summary>game.gd:536-538 _count_spot.</summary>
        public static Vector3 CountSpot(int nIts, int k)
        {
            double[] xs = CountX[(int)GdMath.ClampI(nIts, 1, 2) - 1];
            return new Vector3((float)xs[Math.Min(k, xs.Length - 1)], 0.95f, (float)CountZ);
        }

        /// <summary>game.gd:541-542 _prop_spot: 18 spots (16 players).</summary>
        public static Vector3 PropSpot(int i) =>
            new Vector3((float)(-4.0 + (i % 6) * 1.6), 1.0f, (float)(5.2 + (double)(i / 6 % 3) * 1.6));

        /// <summary>game.gd:639-643 round_spawn.</summary>
        public static Vector3 RoundSpawn(IReadOnlyList<int> its, int pid, int i)
        {
            for (int k = 0; k < its.Count; k++)
                if (its[k] == pid)
                    return CountSpot(its.Count, k);
            return PropSpot(i);
        }

        /// <summary>game.gd:688-696 walk_points: the doors, WANDER, the bathroom door, the count spots, the ball pile.</summary>
        public static List<Vector3> WalkPoints()
        {
            var pts = new List<Vector3> { new Vector3(-12.0f, 0, (float)(ZF + 1.0)) };
            foreach (var kv in Doors)
            {
                pts.Add(new Vector3((float)kv.Value[0], 0, (float)(ZF - 1.0)));
                pts.Add(new Vector3((float)kv.Value[0], 0, (float)(ZF + 1.0)));
            }
            pts.AddRange(Wander);
            pts.Add(BathDoor + new Vector3(0, 0, -1.0f));
            pts.Add(BathDoor + new Vector3(0, 0, 1.0f));
            pts.Add(new Vector3(8.0f, 0, (float)CountZ));
            pts.Add(new Vector3(10.0f, 0, (float)CountZ));
            pts.Add(BallsAt);
            return pts;
        }

        /// <summary>game.gd:707-710 round_seed: the match seed for round 1, then one derived per round; 0 stays 0.</summary>
        public static long RoundSeed(long matchSeed, int n)
        {
            if (matchSeed <= 0 || n <= 1)
                return Math.Max(matchSeed, 0);
            return 1 + Seeded.Derive(matchSeed, new object[] { "ph_round", (long)n }) % 999999;
        }

        /// <summary>game.gd:988-999 disguise_shape: the thing's box (a bit narrower) with its bottom edges cut off, as
        /// the convex shape's points.</summary>
        public static List<Vector3> DisguiseShape(Vector3 size)
        {
            Vector3 h = size * new Vector3(0.95f, 1.0f, 0.95f) * 0.5f;
            double c = Math.Min(Chamfer, Math.Min(h.X, h.Z) * 0.45);
            var pts = new List<Vector3>();
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                foreach (double sz in new[] { -1.0, 1.0 })
                {
                    pts.Add(new Vector3((float)(sx * h.X), h.Y, (float)(sz * h.Z)));
                    pts.Add(new Vector3((float)(sx * h.X), (float)(-h.Y + c), (float)(sz * h.Z)));
                    pts.Add(new Vector3((float)(sx * (h.X - c)), -h.Y, (float)(sz * (h.Z - c))));
                }
            }
            return pts;
        }

        /// <summary>game.gd:547-571 use_target: the best real scenery in reach of {use} from pos looking along aim
        /// (horizontal aim only), or null. <paramref name="ents"/> = game.entities in order.</summary>
        public static PhEnt? UseTarget(IEnumerable<PhEnt> ents, Vector3 pos, Vector3 aim)
        {
            Vector3 chest = pos + GdVec.Up * 0.3f;
            var af = new Vector3(aim.X, 0, aim.Z);
            if (af.LengthGd() < 0.05)
                return null;
            af = af.Normalized();
            PhEnt? best = null;
            double bs = double.PositiveInfinity;
            foreach (var e in ents)
            {
                if (e.Kind < 0)
                    continue;
                Vector3 to = e.Pos - chest;
                var flat = new Vector3(to.X, 0, to.Z);
                double d = flat.LengthGd();
                if (d > UseR || Math.Abs(to.Y) > 2.5)
                    continue;
                double ang = d < 0.05 ? 0.0 : af.AngleTo(flat / (float)d);
                if (ang > GdMath.DegToRad(UseAng) && d > 1.3)
                    continue;
                double sc = ang * 3.0 + d * 0.25;
                if (sc < bs)
                {
                    bs = sc;
                    best = e;
                }
            }
            return best;
        }

        // ------------------------------------------------------------ who is who

        static PhBody? Player(PhRoster r, int pid) => r.Bodies.Get(pid, null!);

        /// <summary>game.gd:457-464 pname_of / _nm: the body's name (bots), else the roster name, else "someone".</summary>
        public static string Nm(PhRoster r, int pid)
        {
            var p = Player(r, pid);
            if (p != null)
                return p.PName;
            return r.Names.TryGetValue(pid, out var n) ? n : "someone";
        }

        /// <summary>game.gd:474 _present_its.</summary>
        public static List<int> PresentIts(PhState s, PhRoster r)
        {
            var o = new List<int>();
            foreach (int x in s.Its)
                if (Player(r, x) != null)
                    o.Add(x);
            return o;
        }

        /// <summary>game.gd:478 is_hunter: the IT or a found prop.</summary>
        public static bool IsHunter(PhState s, int pid) => s.Its.Contains(pid) || s.Found.Contains(pid);

        /// <summary>game.gd:482-487 _props (all in the round here; round_mode benches).</summary>
        public static List<PhBody> Props(PhState s, PhRoster r)
        {
            var o = new List<PhBody>();
            foreach (var kv in r.Bodies)
                if (!IsHunter(s, kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:490-496 _hunters.</summary>
        public static List<PhBody> Hunters(PhState s, PhRoster r)
        {
            var o = new List<PhBody>();
            foreach (var kv in r.Bodies)
                if (IsHunter(s, kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:499 bench_spot: the driveway by the ball pile.</summary>
        public static readonly Vector3 BenchSpot = new Vector3(13.4f, 1.0f, (float)CountZ);

        /// <summary>game.gd:503 hiding.</summary>
        public static bool Hiding(PhState s) => s.Phase == "countdown" || (s.Phase == "play" && !s.Released);

        /// <summary>game.gd:508 freeze_in_countdown.</summary>
        public static bool FreezeInCountdown(PhState s, int pid) => s.Its.Contains(pid);

        /// <summary>game.gd:632-636 timeout_winners: every prop still unfound.</summary>
        public static List<int> TimeoutWinners(PhState s, PhRoster r)
        {
            var o = new List<int>();
            foreach (var p in Props(s, r))
                o.Add(p.Pid);
            return o;
        }

        /// <summary>game.gd:2362-2367 unstuck_allowed.</summary>
        public static string UnstuckAllowed(PhState s, int pid)
        {
            if (s.Disg.Has(pid) || s.Locked.Has(pid))
                return "You're disguised: drop the disguise first.";
            if (s.Its.Contains(pid) && !s.Released)
                return "Wait for the head start to end.";
            return "";
        }

        /// <summary>game.gd:1224 round_lines.</summary>
        public static List<string> RoundLines(PhState s, PhRoster r) => new List<string> { GdFormat.F("PROPS LEFT %d", Props(s, r).Count) };

        /// <summary>game.gd:650 on_player_spawned (in the round).</summary>
        public static void OnPlayerSpawned(PhState s, PhRoster r, int pid, PhEvents ev) =>
            Respawn(ev, pid, RoundSpawn(s.Its, pid, r.Bodies.Count));

        /// <summary>game.gd:656 on_player_fell.</summary>
        public static void OnPlayerFell(int pid, GodotGlobalRandom g, PhEvents ev) =>
            Respawn(ev, pid, PropSpot((int)(g.Randi() % 12)));

        /// <summary>game.gd:665-684 setup_round, the rules state (undisguise everyone first; the layout and scenery
        /// are engine side).</summary>
        public static void SetupRound(PhState s, PhRoster r, PhEvents ev)
        {
            foreach (var p in r.Bodies.Values())
                Undisguise(s, p, ev);
            s.Found.Clear();
            s.Disg.Clear();
            s.Locked.Clear();
            s.TauntT.Clear();
            s.LastTaunt.Clear();
            s.UseCd.Clear();
            s.ScrapeCd.Clear();
            s.Miss.Clear();
            s.Noises.Clear();
            s.PlayT = 0.0;
            s.Released = false;
        }

        // ------------------------------------------------------------ inputs

        /// <summary>game.gd:852-868 _hold_hunters: while props hide, hunters can't move or press anything.</summary>
        public static void HoldHunters(PhState s, PhRoster r, PhEvents ev)
        {
            if (!Hiding(s))
                return;
            for (int k = 0; k < s.Its.Count; k++)
            {
                var p = Player(r, s.Its[k]);
                if (p == null)
                    continue;
                s.Inputs[p.Pid] = new PhInput { B = 0, M = Vector2.Zero, A = new Vector3(0, 0, 1), F = true };
                Vector3 spot = CountSpot(s.Its.Count, k);
                if (p.GrabPlayer != 0 || p.GrabEnt != 0)
                    Release(ev, p);
                if (Flat(p.Pos, spot) > 0.35 || p.Pos.Y > 2.0)
                    Respawn(ev, p.Pid, spot);
                p.Facing = new Vector3(0, 0, 1);
            }
        }

        /// <summary>game.gd:871-917 _filter_inputs: props' {use} disguises, {grab} locks, {slap} taunts; movement is
        /// scaled by what you are. Hunters: no empty-handed slap.</summary>
        public static void FilterInputs(PhState s, PhRoster r, GodotGlobalRandom g, PhEvents ev)
        {
            if (s.Phase == "done")
                return;
            foreach (var p in r.Bodies.Values())
            {
                int pid = p.Pid;
                var inp = s.Inputs.Get(pid, null!);
                if (inp == null)
                    continue;
                bool fresh = !inp.F;
                int b = inp.B;
                int raw = fresh ? b : s.RawB.Get(pid, 0);
                int pressed = fresh ? (raw & ~s.RawB.Get(pid, 0)) : 0;
                s.RawB[pid] = raw;
                var o = inp.Copy();
                o.F = true;
                if (IsHunter(s, pid))
                {
                    if (p.GrabPlayer == 0 && p.GrabEnt == 0)
                        b &= ~4;
                    o.B = b;
                    s.Inputs[pid] = o;
                    continue;
                }
                if (s.Phase == "play" || s.Phase == "countdown")
                {
                    if ((pressed & 8) != 0)
                        TryDisguise(s, r, p, g, ev);
                    if ((pressed & 2) != 0 && s.Disg.Has(pid))
                        SetLock(s, p, !s.Locked.Has(pid), ev);
                    if ((pressed & 4) != 0 && s.Released && s.Now - s.LastTaunt.Get(pid, -99.0) > TauntMinGap)
                        Taunt(s, r, p, true, g, ev);
                }
                b &= ~(2 | 4 | 8);
                // Scale the RAW stick, never an already-scaled one (review 3.25 S4).
                if (fresh)
                    s.RawM[pid] = inp.M;
                Vector2 m = s.RawM.Get(pid, inp.M);
                if (s.Disg.Has(pid))
                {
                    var kd = Kinds[s.Disg[pid]];
                    m *= (float)kd.Speed;
                    if (kd.Speed < 0.7)
                        b &= ~1;   // fridges don't jump
                }
                if (s.Locked.Has(pid))
                {
                    m = Vector2.Zero;
                    b &= ~(1 | 16);
                    if (p.GrabPlayer != 0 || p.GrabEnt != 0)
                        Release(ev, p);
                }
                o.M = m;
                o.B = b;
                s.Inputs[pid] = o;
            }
        }

        /// <summary>game.gd:920-930 _try_disguise: become what you look at.</summary>
        public static void TryDisguise(PhState s, PhRoster r, PhBody p, GodotGlobalRandom g, PhEvents ev)
        {
            int pid = p.Pid;
            if (s.Now < s.UseCd.Get(pid, 0.0) || p.Knocked > 0.0)
                return;
            Vector3 aim = p.Aim.LengthGd() > 0.1 ? p.Aim : p.Facing;
            var t = UseTarget(s.Ents.Values(), p.Pos, aim);
            if (t == null)
                return;
            s.UseCd[pid] = s.Now + UseCd;
            Disguise(s, r, p, t.Kind, t, g, ev);
        }

        /// <summary>game.gd:949-985 _disguise: the collider, the weight and the facing of what you copy; a first
        /// disguise starts the taunt clock.</summary>
        public static void Disguise(PhState s, PhRoster r, PhBody p, int k, PhEnt? src, GodotGlobalRandom g, PhEvents ev)
        {
            int pid = p.Pid;
            if (!s.OrigShape.Has(pid))
                s.OrigShape[pid] = true;
            Vector3 size = Kinds[k].Size;
            ev.Calls.Add(new PhCall(PhCallKind.Shape, pid, new Vector3(0, (float)(-0.85 + size.Y * 0.5), 0), 0, "", k, null, null));
            bool was = s.Disg.Has(pid);
            s.Disg[pid] = k;
            // Weigh what you copy (review 3.25 S1).
            if (!s.OrigMass.Has(pid))
                s.OrigMass[pid] = p.Mass;
            p.Mass = Kinds[k].Mass;
            if (src != null)
            {
                float a = (float)src.Yaw;
                var f = new Vector3(-MathF.Sin(a), 0, -MathF.Cos(a));   // -Basis(UP, yaw).z
                if (f.LengthGd() > 0.1)
                {
                    f = f.Normalized();
                    p.Facing = f;
                    ev.Calls.Add(new PhCall(PhCallKind.Turn, pid, default, Math.Atan2(-f.X, -f.Z), "", 0, null, null));
                }
            }
            if (s.Locked.Has(pid))
                SetLock(s, p, false, ev);
            Sound(ev, "poof", p.Pos, 0.8, 1.3);
            Fx(ev, "_c_puff", p.Pos, "poof");
            if (!was)
                s.TauntT[pid] = g.RandfRange(8.0, TauntT);
            s.LabM["disguises"] = (int)s.LabM.Get("disguises", 0) + 1;
        }

        /// <summary>game.gd:1002-1012 _undisguise.</summary>
        public static void Undisguise(PhState s, PhBody p, PhEvents ev)
        {
            int pid = p.Pid;
            if (s.OrigShape.Has(pid))
                ev.Calls.Add(new PhCall(PhCallKind.ShapeRestore, pid, default, 0, "", 0, null, null));
            if (s.OrigMass.Has(pid))
            {
                p.Mass = s.OrigMass[pid];
                s.OrigMass.Remove(pid);
            }
            s.Disg.Remove(pid);
            SetLock(s, p, false, ev);
        }

        /// <summary>game.gd:1015-1025 _set_lock: locked = upright and no turning.</summary>
        public static void SetLock(PhState s, PhBody p, bool on, PhEvents ev)
        {
            int pid = p.Pid;
            if (on)
            {
                s.Locked[pid] = true;
                ev.Calls.Add(new PhCall(PhCallKind.Turn, pid, default, p.Yaw, "", 0, null, null));
            }
            else
            {
                s.Locked.Remove(pid);
            }
            p.AxisLock = on;
            ev.Calls.Add(new PhCall(PhCallKind.Lock, pid, default, 0, "", on ? 1 : 0, null, null));
        }

        // ------------------------------------------------------------ the game (server)

        /// <summary>game.gd:1028-1038 end_round (only in "play"): the side and every prop who won survived.</summary>
        public static void EndRound(PhState s, List<int> winners, PhEvents ev)
        {
            if (s.Phase != "play")
                return;
            bool itWon = winners.Count > 0 && s.Its.Contains(winners[0]);
            if (itWon)
                s.SideIt += 1;
            else
                s.SideCrowd += 1;
            foreach (int pid in winners)
                if (!s.Its.Contains(pid))
                    s.Survived[pid] = s.Survived.Get(pid, 0) + 1;
            ev.Calls.Add(new PhCall(PhCallKind.End, 0, default, 0, "", 0, null, new List<int>(winners)));
        }

        /// <summary>game.gd:1042-1061 round_tick.</summary>
        public static void RoundTick(PhState s, PhRoster r, double dt, GodotGlobalRandom g, PhEvents ev)
        {
            s.PlayT += dt;
            if (!s.Released && s.PlayT >= s.Headstart)
            {
                s.Released = true;
                ev.Said.Add(("READY OR NOT... THE HUNT IS ON!", true));
                foreach (var p in Hunters(s, r))
                    Sound(ev, "jingle", p.Pos, 1.2, 0.8);
                foreach (var p in Props(s, r))
                    if (!s.TauntT.Has(p.Pid))
                        s.TauntT[p.Pid] = g.RandfRange(8.0, TauntT);
            }
            if (s.Released)
            {
                TickChecks(s, r, ev);
                TickTaunts(s, r, dt, g, ev);
                TickScrapes(s, r, dt, g, ev);
                TickBalls(s, r, ev);
            }
            if (s.Phase == "play" && s.Released && Props(s, r).Count == 0 && PresentIts(s, r).Count > 0)
            {
                ev.Said.Add(("EVERY PROP FOUND!", true));
                EndRound(s, PresentIts(s, r), ev);
            }
        }

        /// <summary>game.gd:1064-1077 _tick_checks: a hunter holding a prop-player tags it; real scenery buzzes.</summary>
        public static void TickChecks(PhState s, PhRoster r, PhEvents ev)
        {
            foreach (var h in Hunters(s, r))
            {
                if (h.GrabPlayer != 0)
                {
                    int tid = h.GrabPlayer;
                    if (!IsHunter(s, tid))
                    {
                        Release(ev, h);
                        Tag(s, r, tid, h.Pid, ev);
                        if (!s.Its.Contains(h.Pid))
                            ev.Calls.Add(new PhCall(PhCallKind.Helper, h.Pid, default, 0, "", 0, null, null));
                    }
                }
                else if (h.GrabEnt != 0 && s.Ents.TryGetValue(h.GrabEnt, out var e) && e.Kind >= 0)
                {
                    Wrong(s, h, e, ev);
                }
            }
        }

        /// <summary>game.gd:1080-1091 _wrong: real furniture: stunned (longer every miss), "JUST A LAMP".</summary>
        static void Wrong(PhState s, PhBody h, PhEnt t, PhEvents ev)
        {
            int pid = h.Pid;
            int n = s.Miss.Get(pid, 0);
            s.Miss[pid] = n + 1;
            s.WrongBy[pid] = s.WrongBy.Get(pid, 0) + 1;
            double stun = Math.Min(StunBase + StunStep * n, StunMax);
            Knock(ev, h, stun);
            Sfx(ev, "buzz", t.Pos + GdVec.Up * 0.5f, 1.0);
            Fx(ev, "_c_puff", t.Pos + GdVec.Up * 0.4f, "dust");
            ev.Calls.Add(new PhCall(PhCallKind.Tell, pid, default, 0, ("AEIOU".IndexOf(Kinds[t.Kind].Label[0]) >= 0 ? "JUST AN " : "JUST A ") + Kinds[t.Kind].Label.ToUpperInvariant(), 0, null, null));
            s.LabM["wrong"] = (int)s.LabM.Get("wrong", 0) + 1;
            s.LabM["last_stun"] = stun;
        }

        /// <summary>game.gd:1094-1113 _tag: a found prop hunts with the hunters.</summary>
        public static void Tag(PhState s, PhRoster r, int pid, int by, PhEvents ev)
        {
            if (s.Found.Contains(pid))
                return;
            s.Found.Add(pid);
            s.TagsBy[by] = s.TagsBy.Get(by, 0) + 1;
            var p = Player(r, pid);
            if (p != null)
            {
                int was = s.Disg.Get(pid, -1);
                Undisguise(s, p, ev);
                Knock(ev, p, 0.6);
                ev.Calls.Add(new PhCall(PhCallKind.Impulse, pid, GdVec.Up * 3.0f * (float)p.Mass, 0, "", 0, null, null));
                Sfx(ev, "ding", p.Pos + GdVec.Up, 1.0);
                Fx(ev, "_c_puff", p.Pos + GdVec.Up * 0.6f, "tag");
                string what = was >= 0 ? GdFormat.F(" (the %s)", Kinds[was].Label.ToLowerInvariant()) : "";
                int left = Props(s, r).Count;
                ev.Said.Add((GdFormat.F("FOUND %s%s! (by %s)  %d still hiding", Nm(r, pid), what, Nm(r, by), left), left > 0));
            }
            s.TauntT.Remove(pid);
            s.LabM["tags"] = (int)s.LabM.Get("tags", 0) + 1;
        }

        /// <summary>game.gd:1116-1121 _taunt_gap: faster for the last quarter alive and in the last LATE_T seconds.</summary>
        public static double TauntGap(PhState s, PhRoster r)
        {
            int alive = Props(s, r).Count;
            int total = alive + s.Found.Count;
            if ((alive <= Math.Max(1, GdMath.CeilI(total * 0.25)) && total > 1) || s.RoundLeft <= LateT)
                return TauntFast;
            return TauntT;
        }

        /// <summary>game.gd:1124-1133 _tick_taunts: every prop taunts on its clock.</summary>
        public static void TickTaunts(PhState s, PhRoster r, double dt, GodotGlobalRandom g, PhEvents ev)
        {
            double gap = TauntGap(s, r);
            foreach (var p in Props(s, r))
            {
                int pid = p.Pid;
                double t = s.TauntT.Get(pid, gap) - dt;
                t = Math.Min(t, gap);   // the pace picks up the moment you're one of the last
                if (t <= 0.0)
                {
                    Taunt(s, r, p, false, g, ev);
                    t = gap;
                }
                s.TauntT[pid] = t;
            }
        }

        /// <summary>game.gd:1136-1150 _taunt: a random taunt sound, a note puff, a noise bot hunters hear.</summary>
        public static void Taunt(PhState s, PhRoster r, PhBody p, bool onPurpose, GodotGlobalRandom g, PhEvents ev)
        {
            int pid = p.Pid;
            Vector3 pos = p.Pos + GdVec.Up * 0.2f;
            string snd = Taunts[g.Randi() % (uint)Taunts.Length];
            Sfx(ev, snd, pos, g.RandfRange(0.9, 1.15));
            Fx(ev, "_c_puff", pos + GdVec.Up * 0.4f, "note");
            s.Noises.Add(new PhNoise(p.Pos, s.Now));
            s.LastTaunt[pid] = s.Now;
            s.TauntT[pid] = TauntGap(s, r);
            if (onPurpose)
                s.TauntsBy[pid] = s.TauntsBy.Get(pid, 0) + 1;
            var tl = s.LabM.Has("_taunts") ? (List<object>)s.LabM["_taunts"] : new List<object>();
            tl.Add(new object[] { pid, GdMath.Snapped(s.PlayT, 0.01), onPurpose });
            s.LabM["_taunts"] = tl;
        }

        /// <summary>game.gd:1153-1175 _tick_scrapes: a disguised prop shuffling (or talking) near a hunter scrapes.</summary>
        public static void TickScrapes(PhState s, PhRoster r, double dt, GodotGlobalRandom g, PhEvents ev)
        {
            var keep = new List<PhNoise>();
            foreach (var n in s.Noises)
                if (s.Now - n.T < 6.0)
                    keep.Add(n);
            s.Noises = keep;
            var hs = Hunters(s, r);
            foreach (var p in Props(s, r))
            {
                int pid = p.Pid;
                s.ScrapeCd[pid] = s.ScrapeCd.Get(pid, 0.0) - dt;
                if (!s.Disg.Has(pid) || s.ScrapeCd[pid] > 0.0)
                    continue;
                bool talking = p.Voice > TalkLevel;
                if (new Vector2(p.Vel.X, p.Vel.Z).LengthGd() < ScrapeSpeed && !talking)
                    continue;
                bool near = false;
                foreach (var h in hs)
                    if (h.Pos.DistanceTo(p.Pos) < ScrapeR)
                        near = true;
                if (!near)
                    continue;
                s.ScrapeCd[pid] = ScrapeCd;
                s.Noises.Add(new PhNoise(p.Pos, s.Now));
                Sfx(ev, "scrape", p.Pos, g.RandfRange(0.85, 1.2));
                Fx(ev, "_c_puff", p.Pos + GdVec.Down * 0.7f, "dust");
                s.LabM["scrapes"] = (int)s.LabM.Get("scrapes", 0) + 1;
            }
        }

        /// <summary>game.gd:1178-1221 _tick_balls: a hunter's fast ball inside a disguised prop's box squeaks and
        /// knocks it; inside real scenery's box it stuns the thrower.</summary>
        public static void TickBalls(PhState s, PhRoster r, PhEvents ev)
        {
            foreach (int id in s.Balls)
            {
                var b = s.Ents.Get(id, null!);
                if (b == null || b.Grabbers > 0)
                    continue;
                if (b.Vel.LengthGd() < BallHitV || s.Now < b.HitCd)
                    continue;
                int by = b.LastToucher;
                if (!IsHunter(s, by))
                    continue;
                foreach (var p in Props(s, r))
                {
                    if (!s.Disg.Has(p.Pid))
                        continue;
                    Vector3 size = Kinds[s.Disg[p.Pid]].Size;
                    Vector3 lp = ToLocal(p.Yaw, p.Pos, b.Pos) - new Vector3(0, (float)(-0.85 + size.Y * 0.5), 0);
                    Vector3 half = size * 0.5f + Vector3.One * 0.2f;
                    if (Math.Abs(lp.X) < half.X && Math.Abs(lp.Y) < half.Y && Math.Abs(lp.Z) < half.Z)
                    {
                        b.HitCd = s.Now + 0.6;
                        s.HitBy[by] = s.HitBy.Get(by, 0) + 1;
                        Sfx(ev, "taunt_squeak", p.Pos, 1.5);
                        Fx(ev, "_c_puff", p.Pos + GdVec.Up * 0.3f, "note");
                        s.Noises.Add(new PhNoise(p.Pos, s.Now));
                        if (!s.Locked.Has(p.Pid))
                            Knock(ev, p, 0.5);
                        s.LabM["ball_hits"] = (int)s.LabM.Get("ball_hits", 0) + 1;
                        break;
                    }
                }
                if (s.Now < b.HitCd)
                    continue;
                // A ball that hits real scenery: the thrower is stunned a moment (review 3.25 S1).
                foreach (int did in s.Decoys)
                {
                    var e = s.Ents.Get(did, null!);
                    if (e == null)
                        continue;
                    Vector3 size = Kinds[e.Kind].Size;
                    Vector3 lp = ToLocal(e.Yaw, e.Pos, b.Pos);
                    Vector3 half = size * 0.5f + Vector3.One * 0.16f;
                    if (Math.Abs(lp.X) < half.X && Math.Abs(lp.Y) < half.Y && Math.Abs(lp.Z) < half.Z)
                    {
                        b.HitCd = s.Now + 0.6;
                        var h = Player(r, by);
                        if (h != null && h.Knocked <= 0.0)
                        {
                            Knock(ev, h, BallMissStun);
                            Sfx(ev, "buzz", e.Pos + GdVec.Up * 0.5f, 1.3);
                            s.LabM["ball_misses"] = (int)s.LabM.Get("ball_misses", 0) + 1;
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>Transform3D(Basis(UP, yaw), origin).affine_inverse() * p, in Godot's float order (Basis::invert by
        /// cofactors, then xform).</summary>
        public static Vector3 ToLocal(double yaw, Vector3 origin, Vector3 p)
        {
            // Basis::set_axis_angle with axis (0, 1, 0).
            float a = (float)yaw;
            float cos = MathF.Cos(a);
            float sin = MathF.Sin(a);
            float t = 1 - cos;
            float r00 = 0f + cos * (1.0f - 0f), r11 = 1f + cos * (1.0f - 1f), r22 = 0f + cos * (1.0f - 0f);
            float xyzt = 0f * 1f * t, zyxs = 0f * sin;
            float r01 = xyzt - zyxs, r10 = xyzt + zyxs;
            xyzt = 0f * 0f * t;
            zyxs = 1f * sin;
            float r02 = xyzt + zyxs, r20 = xyzt - zyxs;
            xyzt = 1f * 0f * t;
            zyxs = 0f * sin;
            float r12 = xyzt - zyxs, r21 = xyzt + zyxs;
            // Basis::invert.
            float co0 = r11 * r22 - r12 * r21, co1 = r12 * r20 - r10 * r22, co2 = r10 * r21 - r11 * r20;
            float det = r00 * co0 + r01 * co1 + r02 * co2;
            float s = 1.0f / det;
            float i00 = co0 * s, i01 = (r02 * r21 - r01 * r22) * s, i02 = (r01 * r12 - r02 * r11) * s;
            float i10 = co1 * s, i11 = (r00 * r22 - r02 * r20) * s, i12 = (r02 * r10 - r00 * r12) * s;
            float i20 = co2 * s, i21 = (r01 * r20 - r00 * r21) * s, i22 = (r00 * r11 - r01 * r10) * s;
            Vector3 no = -origin;
            var o = new Vector3(i00 * no.X + i01 * no.Y + i02 * no.Z, i10 * no.X + i11 * no.Y + i12 * no.Z, i20 * no.X + i21 * no.Y + i22 * no.Z);
            var x = new Vector3(i00 * p.X + i01 * p.Y + i02 * p.Z, i10 * p.X + i11 * p.Y + i12 * p.Z, i20 * p.X + i21 * p.Y + i22 * p.Z);
            return x + o;
        }

        // ------------------------------------------------------------ calls

        static void Respawn(PhEvents ev, int pid, Vector3 where) =>
            ev.Calls.Add(new PhCall(PhCallKind.Respawn, pid, where, 0, "", 0, null, null));

        /// <summary>game.gd:1263 _sound: _fx_all("_c_sound", [event, pos, size, pitch]).</summary>
        static void Sound(PhEvents ev, string e, Vector3 pos, double size, double pitch) =>
            ev.Calls.Add(new PhCall(PhCallKind.Fx, 0, pos, 0, "_c_sound", 0, new object[] { e, pos, size, pitch }, null));

        /// <summary>game.gd:1267 _play_sfx: _fx_all("_c_sfx", [name, pos, pitch]).</summary>
        static void Sfx(PhEvents ev, string name, Vector3 pos, double pitch) =>
            ev.Calls.Add(new PhCall(PhCallKind.Fx, 0, pos, 0, "_c_sfx", 0, new object[] { name, pos, pitch }, null));

        static void Fx(PhEvents ev, string method, Vector3 pos, string kind) =>
            ev.Calls.Add(new PhCall(PhCallKind.Fx, 0, pos, 0, method, 0, new object[] { pos, kind }, null));

        /// <summary>player.gd:296 knock: knocked = maxf(knocked, t).</summary>
        static void Knock(PhEvents ev, PhBody b, double t)
        {
            b.Knocked = Math.Max(b.Knocked, t);
            ev.Calls.Add(new PhCall(PhCallKind.Knock, b.Pid, default, t, "", 0, null, null));
        }

        /// <summary>player.gd _release.</summary>
        static void Release(PhEvents ev, PhBody b)
        {
            b.GrabPlayer = 0;
            b.GrabEnt = 0;
            ev.Calls.Add(new PhCall(PhCallKind.Release, b.Pid, default, 0, "", 0, null, null));
        }
    }
}
