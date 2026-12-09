using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.ReadyOrNot
{
    /// <summary>
    /// games/ready_or_not/game.gd, the pure parts: the hide spots and cover, the head start, holding the seeker, the
    /// trampoline, tags by grabbing, noise, the round end, the HUD lines and the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static (house, fences, hedge, shed, tree house, yard stuff),
    /// server_start (lab / screenshot bots), _pick_its / _forced_it / _ensure_its, server_tick wiring (_now += dt,
    /// bot inputs, then <see cref="HoldSeekers"/>, then the round machine), _broadcast_state and the whole client side
    /// (blackout, hidden name tags, cones, rustle sounds, puffs), hud center text, extra_results award lines,
    /// prompt_for, labs. The bot seeker's line-of-sight ray (bot_sees) comes in as <c>los</c>. Global randomness comes
    /// in as a GodotGlobalRandom.
    /// </summary>
    public static class RonRules
    {
        /// <summary>game.gd:61 includes the head start (so ~60 s of seeking).</summary>
        public const double RoundTime = 70.0;
        /// <summary>game.gd:62 seconds after GO the seeker still counts (plus the 3 s countdown).</summary>
        public const double Headstart = 10.0;
        /// <summary>game.gd:63 moving faster than this inside foliage rustles...</summary>
        public const double RustleSpeed = 1.0;
        /// <summary>game.gd:64 ...if a seeker is this close.</summary>
        public const double RustleR = 13.0;
        /// <summary>game.gd:65 sprinting (walk 5.5, sprint 8) in the open makes footsteps...</summary>
        public const double StepSpeed = 6.4;
        /// <summary>game.gd:66 ...if a seeker is this close.</summary>
        public const double StepR = 9.0;
        /// <summary>game.gd:67 per hider.</summary>
        public const double NoiseCd = 0.7;
        /// <summary>game.gd:68 a hider's voice louder than this (voice_level, speech ~0.03-0.2)...</summary>
        public const double TalkLevel = 0.03;
        /// <summary>game.gd:69 ...with a seeker this close rustles too (wherever they hide).</summary>
        public const double TalkR = 10.0;
        /// <summary>game.gd:70 bot seekers see an unhidden hider this far (with line of sight).</summary>
        public const double BotSeeR = 13.0;
        /// <summary>game.gd:71 and anyone this close, hidden or not.</summary>
        public const double BotTouchR = 2.3;
        /// <summary>game.gd:72 behind the sheets you're only seen up close (feet).</summary>
        public const double SheetSeeR = 6.0;
        /// <summary>game.gd:73</summary>
        public const double TrampVy = 9.0;
        /// <summary>game.gd:76</summary>
        public const double HalfX = 14.0;
        /// <summary>game.gd:77 back wall of the house.</summary>
        public const double ZN = -11.0;
        /// <summary>game.gd:78 back fence.</summary>
        public const double ZS = 13.5;
        /// <summary>game.gd:79</summary>
        public const double CountZ = -10.35;
        /// <summary>game.gd:80 counting spots by seeker count (1, 2).</summary>
        public static readonly double[][] CountX = { new[] { 0.0 }, new[] { -1.4, 1.4 } };
        /// <summary>game.gd:82-83 walk-in bushes: [x, z, radius, height]. No collider: you step inside.</summary>
        public static readonly double[][] Bushes =
        {
            new[] { -11.0, -6.0, 1.3, 2.1 }, new[] { -11.8, 2.5, 1.3, 2.1 }, new[] { 0.0, 7.0, 1.35, 2.15 }, new[] { 11.6, 6.0, 1.3, 2.1 },
            new[] { 3.0, -1.0, 1.3, 2.1 }, new[] { -4.0, 3.0, 1.25, 2.05 }, new[] { 7.0, -9.0, 1.2, 2.0 }, new[] { -7.5, -9.2, 1.2, 2.0 },
        };
        /// <summary>game.gd:84</summary>
        public static readonly Vector3 Hedge = new Vector3(4.0f, 0, 11.9f);
        /// <summary>game.gd:85</summary>
        public static readonly Vector3 HedgeSize = new Vector3(12.0f, 2.15f, 1.7f);
        /// <summary>game.gd:86</summary>
        public static readonly Vector3 Shed = new Vector3(10.6f, 0, -4.0f);
        /// <summary>game.gd:87 door: west side.</summary>
        public static readonly Vector3 ShedSize = new Vector3(3.4f, 2.6f, 3.2f);
        /// <summary>game.gd:88</summary>
        public static readonly Vector3 Tree = new Vector3(-10.5f, 0, 9.0f);
        /// <summary>game.gd:89</summary>
        public const double DeckY = 2.8;
        /// <summary>game.gd:90</summary>
        public const double DeckHalf = 1.75;
        /// <summary>game.gd:91</summary>
        public static readonly Vector3 Tramp = new Vector3(6.0f, 0, 4.0f);
        /// <summary>game.gd:92</summary>
        public const double TrampR = 1.5;
        /// <summary>game.gd:93</summary>
        public const double TrampTop = 0.45;
        /// <summary>game.gd:94</summary>
        public static readonly Vector3 Pool = new Vector3(-4.5f, 0, -3.5f);
        /// <summary>game.gd:95</summary>
        public const double PoolR = 1.4;
        /// <summary>game.gd:96</summary>
        public const double SheetsZ = 1.6;
        /// <summary>game.gd:97</summary>
        public static readonly double[] SheetsX = { 7.6, 9.5, 11.4 };
        /// <summary>game.gd:98</summary>
        public static readonly Vector3 Sofa = new Vector3(-6.5f, 0, 6.0f);

        /// <summary>One bot hide spot (game.gd:105-111): x, z, approach x, approach z (99 = none), kind.</summary>
        public sealed record HideSpot(double X, double Z, double ViaX, double ViaZ, string Kind);

        /// <summary>game.gd:105-111 bot hide spots (approach = walk here first; kind for seeing rules).</summary>
        public static readonly HideSpot[] Spots =
        {
            new HideSpot(-11.0, -6.0, 99.0, 0.0, "bush"), new HideSpot(-11.8, 2.5, 99.0, 0.0, "bush"), new HideSpot(0.0, 7.0, 99.0, 0.0, "bush"),
            new HideSpot(11.6, 6.0, 99.0, 0.0, "bush"), new HideSpot(3.0, -1.0, 99.0, 0.0, "bush"), new HideSpot(-4.0, 3.0, 99.0, 0.0, "bush"),
            new HideSpot(7.0, -9.0, 99.0, 0.0, "bush"), new HideSpot(-7.5, -9.2, 99.0, 0.0, "bush"),
            new HideSpot(0.0, 11.9, 0.0, 10.0, "hedge"), new HideSpot(4.5, 11.9, 4.5, 10.0, "hedge"), new HideSpot(8.8, 11.9, 8.8, 10.0, "hedge"),
            new HideSpot(11.0, -4.0, 7.9, -4.0, "shed"), new HideSpot(9.5, 2.3, 9.5, 0.6, "sheet"), new HideSpot(-6.5, 7.2, -4.6, 7.4, "behind"),
        };

        /// <summary>game.gd:147-153 _init: camera.</summary>
        public const double CamDist = 8.0;
        /// <summary>game.gd:151</summary>
        public const double CamPitch = -28.0;
        /// <summary>game.gd:152</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(0, 1.0f, -7.0f);
        /// <summary>game.gd:153</summary>
        public const double KillY = -6.0;

        // ------------------------------------------------------------ geometry (both sides)

        /// <summary>game.gd:325 _flat: distance on the floor plane.</summary>
        public static double Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd();

        /// <summary>game.gd:330-343 cover_at: what hides you at pos: "bush", "hedge", "shed", "tree", "sheet" or "".</summary>
        public static string CoverAt(Vector3 pos)
        {
            double feet = pos.Y - 0.85;
            foreach (var b in Bushes)
                if (Flat(pos, new Vector3((float)b[0], 0, (float)b[1])) < b[2] - 0.1 && feet < 0.6)
                    return "bush";
            if (Math.Abs((double)pos.X - Hedge.X) < HedgeSize.X * 0.5 - 0.15 && Math.Abs((double)pos.Z - Hedge.Z) < HedgeSize.Z * 0.5 && feet < 0.6)
                return "hedge";
            if (Math.Abs((double)pos.X - Shed.X) < ShedSize.X * 0.5 && Math.Abs((double)pos.Z - Shed.Z) < ShedSize.Z * 0.5 && feet < 1.0)
                return "shed";
            if (Math.Abs((double)pos.X - Tree.X) < DeckHalf + 0.2 && Math.Abs((double)pos.Z - Tree.Z) < DeckHalf + 0.2 && feet > DeckY - 0.5)
                return "tree";
            if (pos.Z > SheetsZ && pos.Z < SheetsZ + 1.4 && pos.X > SheetsX[0] - 1.0 && pos.X < SheetsX[2] + 1.0 && feet < 0.5)
                return "sheet";
            return "";
        }

        /// <summary>game.gd:346 leafy.</summary>
        public static bool Leafy(string cover) => cover == "bush" || cover == "hedge" || cover == "tree";

        /// <summary>game.gd:421-423 _count_spot: seeker k's counting spot at the back door.</summary>
        public static Vector3 CountSpot(int nIts, int k)
        {
            double[] xs = CountX[(int)GdMath.ClampI(nIts, 1, 2) - 1];
            return new Vector3((float)xs[Math.Min(k, xs.Length - 1)], 0.95f, (float)CountZ);
        }

        /// <summary>game.gd:426-427 _patio_spot: 6 across, two rows.</summary>
        public static Vector3 PatioSpot(int i) =>
            new Vector3((float)(-5.0 + (i % 6) * 2.0), 1.0f, (float)(-7.4 + (double)(i / 6 % 2) * 1.2));

        /// <summary>game.gd:1005 _spot_pos.</summary>
        public static Vector3 SpotPos(int i) => new Vector3((float)Spots[i].X, 0, (float)Spots[i].Z);

        /// <summary>game.gd:1010 _spot_via: the approach point, or INF.</summary>
        public static Vector3 SpotVia(int i) =>
            Spots[i].ViaX < 90.0 ? new Vector3((float)Spots[i].ViaX, 0, (float)Spots[i].ViaZ) : GdVec.Inf;

        /// <summary>game.gd:481-491 round_spawn (with the labs' fixed spots; <paramref name="lab"/> = Net.lab).</summary>
        public static Vector3 RoundSpawn(IReadOnlyList<int> its, string lab, int pid, int i)
        {
            int k = -1;
            for (int j = 0; j < its.Count; j++)
                if (its[j] == pid)
                {
                    k = j;
                    break;
                }
            if (k >= 0)
                return CountSpot(its.Count, k);
            if (lab == "ron_hide" && pid == 1)
                return new Vector3((float)Bushes[4][0], 0.95f, (float)Bushes[4][1]);
            if (lab == "ron_tag" && pid == 900)
                return new Vector3(1.5f, 0.95f, -4.0f);
            if (lab == "ron_blind" && pid >= 900)
                return new Vector3((float)(-2.0 + (pid - 900) * 4.0), 0.95f, -6.5f);
            return PatioSpot(i);
        }

        // ------------------------------------------------------------ who is who

        static RonBody? Player(RonRoster r, int pid) => r.Bodies.Get(pid, null!);

        /// <summary>mode.gd:283 pname_of.</summary>
        public static string PNameOf(RonRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            var b = Player(r, pid);
            return b != null && b.PName != "" ? b.PName : "someone";
        }

        /// <summary>game.gd:355 _nm: the body's name when there is a body (even an empty one), else pname_of.</summary>
        public static string Nm(RonRoster r, int pid)
        {
            var p = Player(r, pid);
            return p != null ? p.PName : PNameOf(r, pid);
        }

        /// <summary>game.gd:367 _present_its.</summary>
        public static List<int> PresentIts(RonState s, RonRoster r)
        {
            var o = new List<int>();
            foreach (int x in s.Its)
                if (Player(r, x) != null)
                    o.Add(x);
            return o;
        }

        /// <summary>game.gd:371 is_seeker: the IT or a found hider (helper).</summary>
        public static bool IsSeeker(RonState s, int pid) => s.Its.Contains(pid) || s.Found.Contains(pid);

        /// <summary>game.gd:375 _hiders (players() order).</summary>
        public static List<RonBody> Hiders(RonState s, RonRoster r)
        {
            var o = new List<RonBody>();
            foreach (var kv in r.Bodies)
                if (!IsSeeker(s, kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:383 _seekers (players() order).</summary>
        public static List<RonBody> Seekers(RonState s, RonRoster r)
        {
            var o = new List<RonBody>();
            foreach (var kv in r.Bodies)
                if (IsSeeker(s, kv.Key))
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>game.gd:391 hiding: the countdown and the head start.</summary>
        public static bool Hiding(RonState s) => s.Phase == "countdown" || (s.Phase == "play" && !s.Released);

        /// <summary>game.gd:396 freeze_in_countdown: only the seekers wait frozen.</summary>
        public static bool FreezeInCountdown(RonState s, int pid) => s.Its.Contains(pid);

        /// <summary>game.gd:474-478 timeout_winners: every hider still hidden.</summary>
        public static List<int> TimeoutWinners(RonState s, RonRoster r)
        {
            var o = new List<int>();
            foreach (var h in Hiders(s, r))
                o.Add(h.Pid);
            return o;
        }

        /// <summary>game.gd:1298-1301 unstuck_allowed.</summary>
        public static string UnstuckAllowed(RonState s, int pid) =>
            s.Its.Contains(pid) && !s.Released ? "No peeking: wait until you're released." : "";

        // ------------------------------------------------------------ round machine hooks

        /// <summary>game.gd:498 on_player_spawned: respawn at round_spawn(pid, players().size()).</summary>
        public static void OnPlayerSpawned(RonState s, RonRoster r, int pid, RonEvents ev) =>
            Respawn(ev, pid, RoundSpawn(s.Its, s.Lab, pid, r.Bodies.Count));

        /// <summary>game.gd:502 on_player_fell: back to the patio.</summary>
        public static void OnPlayerFell(int pid, GodotGlobalRandom g, RonEvents ev) =>
            Respawn(ev, pid, PatioSpot((int)(g.Randi() % 12)));

        /// <summary>game.gd:506-514 setup_round.</summary>
        public static void SetupRound(RonState s)
        {
            s.Found.Clear();
            s.PlayT = 0.0;
            s.Released = false;
            s.NoiseCd.Clear();
            s.Noises.Clear();
            s.Bs.Clear();
            s.Taken.Clear();
            s.TrampCd.Clear();
        }

        /// <summary>game.gd:556-572 _hold_seekers: while hiders hide, the seeker can't move or press anything and
        /// stays on the counting spot (facing the house).</summary>
        public static void HoldSeekers(RonState s, RonRoster r, RonEvents ev)
        {
            if (!Hiding(s))
                return;
            for (int k = 0; k < s.Its.Count; k++)
            {
                var p = Player(r, s.Its[k]);
                if (p == null)
                    continue;
                s.Inputs[p.Pid] = new RonInput { B = 0, M = Vector2.Zero, Held = true };
                Vector3 spot = CountSpot(s.Its.Count, k);
                if (p.GrabTarget != null)
                    Release(ev, p);
                if (Flat(p.Pos, spot) > 0.35 || p.Pos.Y > 2.0)
                    Respawn(ev, p.Pid, spot);
                p.Facing = new Vector3(0, 0, -1);
            }
        }

        /// <summary>game.gd:575-588 end_round: count the side, every hider who won survived; then the round machine's
        /// end_round (<see cref="RonCallKind.End"/>). Only in "play".</summary>
        public static void EndRound(RonState s, List<int> winners, RonEvents ev)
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
            ev.Calls.Add(new RonCall(RonCallKind.End, 0, default, 0, 0, "", new List<int>(winners)));
        }

        // ------------------------------------------------------------ the game (server)

        /// <summary>game.gd:591-606 round_tick: the head start, trampolines, tags, noise, everyone found.</summary>
        public static void RoundTick(RonState s, RonRoster r, double dt, RonEvents ev)
        {
            s.PlayT += dt;
            if (!s.Released && s.PlayT >= Headstart)
            {
                s.Released = true;
                ev.Said.Add(("READY OR NOT, HERE I COME!", true));
                foreach (var p in Seekers(s, r))
                    Sound(ev, "jingle", p.Pos, 1.2, 0.8);
            }
            foreach (var p in r.Bodies.Values())
                Trampoline(s, p, dt, ev);
            if (s.Released)
            {
                TickTags(s, r, ev);
                TickNoise(s, r, dt, ev);
            }
            if (s.Phase == "play" && s.Released && Hiders(s, r).Count == 0 && PresentIts(s, r).Count > 0)
            {
                ev.Said.Add(("EVERYONE FOUND!", true));
                EndRound(s, PresentIts(s, r), ev);
            }
        }

        /// <summary>game.gd:609-618 _trampoline.</summary>
        public static void Trampoline(RonState s, RonBody p, double dt, RonEvents ev)
        {
            int pid = p.Pid;
            s.TrampCd[pid] = Math.Max(0.0, s.TrampCd.Get(pid, 0.0) - dt);
            double feet = p.Pos.Y - 0.85;
            if (Flat(p.Pos, Tramp) < TrampR - 0.1 && feet > TrampTop - 0.2 && feet < TrampTop + 0.35
                && p.Vel.Y < 1.5 && s.TrampCd[pid] <= 0.0 && !p.InVehicle)
            {
                p.Vel = new Vector3(p.Vel.X, (float)TrampVy, p.Vel.Z);
                s.TrampCd[pid] = 0.6;
                Sound(ev, "jump", p.Pos, 1.0, 0.7);
            }
        }

        /// <summary>game.gd:621-630 _tick_tags: a seeker (or helper) holding a hider tags him.</summary>
        public static void TickTags(RonState s, RonRoster r, RonEvents ev)
        {
            foreach (var sk in Seekers(s, r))
            {
                int? t = sk.GrabTarget;
                if (t == null || t.Value == RonBody.GrabProp)
                    continue;
                int hid = t.Value;
                if (IsSeeker(s, hid))
                    continue;
                Tag(s, r, hid, sk.Pid, ev);
                Release(ev, sk);
            }
        }

        /// <summary>game.gd:633-650 _tag: the hider joins the hunt.</summary>
        public static void Tag(RonState s, RonRoster r, int hid, int by, RonEvents ev)
        {
            if (s.Found.Contains(hid))
                return;
            if (s.Found.Count == 0)
                s.FirstFound[hid] = s.FirstFound.Get(hid, 0) + 1;
            s.Found.Add(hid);
            s.TagsBy[by] = s.TagsBy.Get(by, 0) + 1;
            var h = Player(r, hid);
            if (h != null)
            {
                Sound(ev, "poof", h.Pos + GdVec.Up * 0.5f, 1.3, 1.1);
                ev.Calls.Add(new RonCall(RonCallKind.Puff, hid, h.Pos + GdVec.Up * 0.6f, 0, 0, "tag", null));
                Knock(ev, h, 0.6);
            }
            if (s.Bs.Has(hid))
                s.Bs.Remove(hid);
            int left = Hiders(s, r).Count;
            ev.Said.Add((GdFormat.F("FOUND %s! (by %s)  %d still hiding", Nm(r, hid), Nm(r, by), left), left > 0));
            s.LabM["tags"] = s.LabM.Get("tags", 0) + 1;
        }

        /// <summary>game.gd:653-690 _tick_noise: moving in foliage, sprinting or talking near a seeker makes noise.</summary>
        public static void TickNoise(RonState s, RonRoster r, double dt, RonEvents ev)
        {
            var keep = new List<RonNoise>();
            foreach (var n in s.Noises)
                if (s.Now - n.T < 4.0)
                    keep.Add(n);
            s.Noises = keep;
            var seekers = Seekers(s, r);
            foreach (var h in Hiders(s, r))
            {
                int pid = h.Pid;
                s.NoiseCd[pid] = s.NoiseCd.Get(pid, 0.0) - dt;
                if (s.NoiseCd[pid] > 0.0)
                    continue;
                Vector3 pos = h.Pos;
                double sp = new Vector2(h.Vel.X, h.Vel.Z).LengthGd();
                string cov = CoverAt(pos);
                string kind = "";
                double rr = 0.0;
                if (Leafy(cov) && sp > RustleSpeed)
                {
                    kind = "rustle";
                    rr = RustleR;
                }
                else if (sp > StepSpeed)
                {
                    kind = "step";
                    rr = StepR;
                }
                else if (h.Voice > TalkLevel)
                {
                    kind = "rustle";   // talking gives you away (bots never talk)
                    rr = TalkR;
                }
                if (kind == "")
                    continue;
                bool near = false;
                foreach (var sk in seekers)
                    if (sk.Pos.DistanceTo(pos) < rr)
                        near = true;
                if (!near)
                    continue;
                s.NoiseCd[pid] = NoiseCd;
                if (rr == TalkR)
                    s.LabM["talk_noises"] = s.LabM.Get("talk_noises", 0) + 1;
                s.Noises.Add(new RonNoise(pos, s.Now));
                if (kind == "rustle")
                    s.Rustles[pid] = s.Rustles.Get(pid, 0) + 1;
                s.LabM["noises"] = s.LabM.Get("noises", 0) + 1;
                ev.Calls.Add(new RonCall(RonCallKind.Noise, pid, pos, 0, 0, kind, null));
            }
        }

        /// <summary>game.gd:693-706 round_lines: hiding time, how many are still hidden, who was found.</summary>
        public static List<string> RoundLines(RonState s, RonRoster r)
        {
            var o = new List<string>();
            if (Hiding(s))
                o.Add(GdFormat.F("Hiding time: %d", GdMath.CeilI(Headstart - s.PlayT + (s.Phase == "countdown" ? s.PhaseT : 0.0))));
            int hn = Hiders(s, r).Count;
            o.Add(GdFormat.F("Still hidden: %d", hn));
            if (s.Found.Count > 0)
            {
                var fn = new List<string>();
                foreach (int pid in s.Found)
                    fn.Add(Nm(r, pid));
                o.Add("Found: " + string.Join(", ", fn));
            }
            return o;
        }

        // ------------------------------------------------------------ bots

        /// <summary>game.gd:988-994 bot_input. <paramref name="los"/> = bot_sees' line-of-sight ray from the seeker to a
        /// hider is clear (game.gd:1093-1096, engine side).</summary>
        public static InputFrame? BotInput(RonState s, RonRoster r, int pid, double t, Func<RonBody, RonBody, bool> los, GodotGlobalRandom g)
        {
            var p = Player(r, pid);
            if (p == null)
                return null;
            if (IsSeeker(s, pid))
                return BotSeeker(s, r, pid, p, los, g);
            return BotHider(s, r, pid, p, g);
        }

        /// <summary>game.gd:999-1002 _brain.</summary>
        public static RonBrain Brain(RonState s, int pid)
        {
            if (!s.Bs.Has(pid))
                s.Bs[pid] = new RonBrain();
            return s.Bs[pid];
        }

        static InputFrame Frame(Vector2 m, Vector2 raw, Vector3 a, int b) => new InputFrame { Move = m, Raw = raw, Aim = a, Held = (Buttons)b };

        /// <summary>game.gd:1016-1037 _steer: walk toward goal (via an approach point first if far from it), with a
        /// jump when stuck.</summary>
        public static InputFrame Steer(RonBrain br, RonBody p, Vector3 goal, Vector3 via, bool sprint, GodotGlobalRandom g)
        {
            Vector3 pos = p.Pos;
            Vector3 to = goal;
            if (via != GdVec.Inf && Flat(pos, goal) > 1.2 && Flat(pos, via) > 0.7 && br.Leg == 0)
                to = via;
            else if (via != GdVec.Inf && Flat(pos, via) <= 0.7)
                br.Leg = 1;
            // Leaving the shed: out through the door first (it only has one).
            if (CoverAt(pos) == "shed" && CoverAt(new Vector3(goal.X, 0.9f, goal.Z)) != "shed")
                to = pos.X < Shed.X - 0.6
                    ? Shed + new Vector3((float)(-ShedSize.X * 0.5 - 0.8), 0, 0)
                    : Shed + new Vector3((float)(-ShedSize.X * 0.5 + 0.4), 0, 0);
            var d = new Vector2(to.X - pos.X, to.Z - pos.Z);
            if (d.LengthGd() < 0.35)
                return Frame(Vector2.Zero, Vector2.Zero, p.Facing, 0);
            Vector2 m = d.Normalized() * (float)GdMath.Clamp(d.LengthGd() / 1.2, 0.25, 1.0);
            int b = sprint && d.LengthGd() > 2.0 ? 16 : 0;
            double hv = new Vector2(p.Vel.X, p.Vel.Z).LengthGd();
            br.Stuck = hv < 0.4 ? br.Stuck + 0.0167 : 0.0;
            if (br.Stuck > 0.8)
            {
                b |= 1;
                br.Stuck = 0.0;
                m = m.Rotated(g.RandfRange(-1.2, 1.2));
            }
            return Frame(m, m, new Vector3(m.X, 0, m.Y), b);
        }

        /// <summary>game.gd:1040-1058 _bot_hider: go to a spot; flee (coin flip) when a seeker comes really close.</summary>
        public static InputFrame BotHider(RonState s, RonRoster r, int pid, RonBody p, GodotGlobalRandom g)
        {
            var br = Brain(s, pid);
            Vector3 pos = p.Pos;
            if (br.Spot < 0)
                PickSpot(s, pid, br, pos, false, g);
            // Flee if a seeker comes really close (once per approach, coin flip).
            RonBody? near = null;
            foreach (var sk in Seekers(s, r))
                if (Flat(sk.Pos, pos) < 2.9)
                    near = sk;
            if (near != null && br.FleeFrom == 0 && s.Released)
            {
                br.FleeFrom = g.Randf() < 0.4 ? near.Pid : -1;
                if (br.FleeFrom > 0)
                    PickSpot(s, pid, br, near.Pos, true, g);
            }
            else if (near == null)
            {
                br.FleeFrom = 0;
            }
            int i = br.Spot;
            bool sprint = Hiding(s) || br.FleeFrom > 0;
            return Steer(br, p, SpotPos(i), SpotVia(i), sprint, g);
        }

        /// <summary>game.gd:1061-1080 _pick_spot: a random free spot (or the one farthest from <paramref name="from"/>).</summary>
        public static void PickSpot(RonState s, int pid, RonBrain br, Vector3 from, bool far, GodotGlobalRandom g)
        {
            if (br.Spot >= 0)
                s.Taken.Remove(br.Spot);
            int best = -1;
            double score = double.NegativeInfinity;
            for (int i = 0; i < Spots.Length; i++)
            {
                if (s.Taken.Has(i) || i == br.Spot)
                    continue;
                double sc = g.Randf() * 10.0;
                if (far)
                    sc = Flat(SpotPos(i), from) + g.Randf() * 4.0;
                if (sc > score)
                {
                    score = sc;
                    best = i;
                }
            }
            if (best < 0)
                best = (int)(g.Randi() % (uint)Spots.Length);
            br.Spot = best;
            br.Leg = 0;
            s.Taken[best] = pid;
        }

        /// <summary>game.gd:1083-1096 bot_sees: close = always; otherwise not inside cover, in range, line of sight.</summary>
        public static bool BotSees(RonBody sk, RonBody h, Func<RonBody, RonBody, bool> los)
        {
            double d = sk.Pos.DistanceTo(h.Pos);
            if (d < BotTouchR)
                return true;
            string cov = CoverAt(h.Pos);
            if (cov == "sheet")
                return d < SheetSeeR;
            if (cov != "" || d > BotSeeR)
                return false;
            return los(sk, h);
        }

        /// <summary>game.gd:1098-1144 _bot_seeker: chase a seen hider and grab him, else investigate fresh noise, else
        /// sweep the hide spots.</summary>
        public static InputFrame BotSeeker(RonState s, RonRoster r, int pid, RonBody p, Func<RonBody, RonBody, bool> los, GodotGlobalRandom g)
        {
            var br = Brain(s, pid);
            if (Hiding(s))
                return Frame(Vector2.Zero, Vector2.Zero, new Vector3(0, 0, -1), 0);
            Vector3 pos = p.Pos;
            br.Re = br.Re - 0.0167;
            var tgt = Player(r, br.Tgt);
            if (tgt != null && IsSeeker(s, tgt.Pid))
                tgt = null;
            if (br.Re <= 0.0)
            {
                br.Re = 0.25;
                tgt = null;
                double bd = double.PositiveInfinity;
                foreach (var h in Hiders(s, r))
                {
                    if (BotSees(p, h, los))
                    {
                        double d = h.Pos.DistanceTo(pos);
                        if (d < bd)
                        {
                            bd = d;
                            tgt = h;
                        }
                    }
                }
                br.Tgt = tgt != null ? tgt.Pid : 0;
                if (tgt == null)
                {
                    // A fresh noise nearby beats the sweep.
                    foreach (var n in s.Noises)
                    {
                        if (n.T > br.NoiseT && Flat(n.Pos, pos) < 18.0)
                        {
                            br.NoiseT = n.T;
                            br.Goal = n.Pos;
                            br.Leg = 0;
                        }
                    }
                }
            }
            if (tgt != null)
            {
                var o = Steer(br, p, tgt.Pos, GdVec.Inf, true, g);
                if (tgt.Pos.DistanceTo(pos) < 2.2)
                {
                    o.Held = (Buttons)((int)o.Held | 2);
                    Vector3 to = tgt.Pos - pos;
                    o.Aim = to.Normalized();
                    o.Move = new Vector2(to.X, to.Z).Normalized();
                }
                return o;
            }
            Vector3 goal = br.Goal;
            if (goal == GdVec.Inf || Flat(goal, pos) < 0.9)
            {
                if (goal != GdVec.Inf)
                    br.Visited.Add(goal);
                goal = NextSweep(pid, br, pos, g);
                br.Goal = goal;
                br.Leg = 0;
            }
            Vector3 via = GdVec.Inf;
            for (int i = 0; i < Spots.Length; i++)
                if (SpotPos(i).IsEqualApprox(new Vector3(goal.X, 0, goal.Z)))
                    via = SpotVia(i);
            return Steer(br, p, goal, via, false, g);
        }

        /// <summary>game.gd:1147-1168 _next_sweep: the nearest unvisited spot (with a per-bot shuffle); all visited =
        /// start over at a random one.</summary>
        public static Vector3 NextSweep(int pid, RonBrain br, Vector3 pos, GodotGlobalRandom g)
        {
            var visited = br.Visited;
            Vector3 best = GdVec.Inf;
            double bd = double.PositiveInfinity;
            for (int i = 0; i < Spots.Length; i++)
            {
                Vector3 sp = SpotPos(i);
                bool seen = false;
                foreach (var v in visited)
                    if (Flat(v, sp) < 1.0)
                        seen = true;
                if (seen)
                    continue;
                double d = Flat(sp, pos) + (double)((pid * 7 + i * 13) % 5);
                if (d < bd)
                {
                    bd = d;
                    best = sp;
                }
            }
            if (best == GdVec.Inf)
            {
                visited.Clear();
                return SpotPos((int)(g.Randi() % (uint)Spots.Length));
            }
            return best;
        }

        // ------------------------------------------------------------ calls

        static void Respawn(RonEvents ev, int pid, Vector3 where) =>
            ev.Calls.Add(new RonCall(RonCallKind.Respawn, pid, where, 0, 0, "", null));

        static void Sound(RonEvents ev, string e, Vector3 pos, double size, double pitch) =>
            ev.Calls.Add(new RonCall(RonCallKind.Sound, 0, pos, size, pitch, e, null));

        /// <summary>player.gd:296 knock: knocked = maxf(knocked, t).</summary>
        static void Knock(RonEvents ev, RonBody b, double t)
        {
            b.Knocked = Math.Max(b.Knocked, t);
            ev.Calls.Add(new RonCall(RonCallKind.Knock, b.Pid, default, t, 0, "", null));
        }

        /// <summary>player.gd _release: let go of what you hold.</summary>
        static void Release(RonEvents ev, RonBody b)
        {
            b.GrabTarget = null;
            ev.Calls.Add(new RonCall(RonCallKind.Release, b.Pid, default, 0, 0, "", null));
        }
    }
}
