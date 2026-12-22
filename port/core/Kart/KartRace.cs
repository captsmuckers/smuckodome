using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A kart as the rules see it (the Unity vehicle body): where it is, how it moves, which way it faces.</summary>
    public interface IKartBody
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; set; }
        /// <summary>global_basis.z: the kart's back (-Z is forward).</summary>
        Vector3 BasisZ { get; }
    }

    /// <summary>One racer (kart_race.gd:752-761 _new_racer, the fields the rules read and write).</summary>
    public sealed class KartRacer
    {
        public int Pid;
        public string Name = "";
        public bool Cpu;
        public IKartBody? Kart;
        public int Laps, NextCp = 1, LastCp, Rank;
        public double S, Prog, FinT, LapT0, BestLap = -1.0;
        public bool Fin;
        /// <summary>The two weapons it carries (KartItems.cs), and the front one ("" = none).</summary>
        public readonly KartArm[] Slots = { new KartArm(), new KartArm() };
        public string Item => Slots[0].Id;
        /// <summary>Effects, seconds left: spinning, strapped to a rocket, behind a riot shield, on oil, slowed (to SlowK of its top
        /// speed), tires shot out.</summary>
        public double SpinT, JetT, ShieldT, SlickT, SlowT, SlowK = 1.0, ShredT;
        /// <summary>Just out of a wreck: it gets going faster (KartRace.KickTime).</summary>
        public double KickT;
        /// <summary>Seconds left as a tank; a zombie hangs on to it (KartRiot.cs).</summary>
        public double TankT, ClungT;
        /// <summary>Nothing an item does stops it: strapped to a rocket, or a tank.</summary>
        public bool Tough => JetT > 0.0 || TankT > 0.0;
        /// <summary>How far a gun has got with it (KartItemRules.cs).</summary>
        public double HeatT;
        /// <summary>Its own gun: seconds until the next press counts, firing until it's empty (behind?), the time toward the next
        /// round; the last item it got.</summary>
        public double GapT, FireT, FlameT;
        public bool Firing, FireBack;
        public string LastItem = "";
        /// <summary>Out of control (spinning or on oil): in all, now, and the longest without a break (the labs').</summary>
        public double OutT, OutRun, OutMax;
        public double Draft, GasT = -1.0, BotGas;
        public int Spun, Hits, Drifts, Items, Respawns, Shortcuts;
        public List<double> LapTimes = new List<double>();
        public KartBoostState C = new KartBoostState(KartRace.BaseSpeed);
        /// <summary>The human's last kart input (raw stick, buttons) and when it came (kin_last / kin_t).</summary>
        public Vector2 KinRaw;
        public int KinB;
        public double KinT = -9.0;
        public bool Rocket;
        // ---- the CPU driver (KartBot: kart_race.gd route, narrow, route_i, sc_take, lane, bot_t, prev_b, bot_hop_cd, _sk, inp)
        public List<Vector2> Route = new List<Vector2>();
        public List<bool> Narrow = new List<bool>();
        public List<bool> ScTake = new List<bool>();
        public int RouteI, PrevB;
        public double Lane, BotT = 2.0, BotSee, BotHopCd;
        public double? Sk;
        public KartBotInput Inp;
        /// <summary>kart_race.gd r["lab_sc"] (the track labs): null = not set; true = take every shortcut, false = none.</summary>
        public bool? LabSc;
        /// <summary>The off-track rescue (KartOffTrack.cs): the last off-track distance; seconds past the soft margin and
        /// past the hard limit; where round the lap it was last inside the margin (OnS, in checkpoint window OnCp; -1 =
        /// not yet); the cue's clock after a rescue; rescues so far.</summary>
        public double Off, OffT, HardT, OnS = -1.0, RescueT;
        public int OnCp = -1, Rescues;
        /// <summary>Mercy: seconds in which nothing can hit it, no item (KartItems.cs) and no timed hazard (KartHazards.cs).</summary>
        public double HazT;
        /// <summary>Thrown up by a jump pad: seconds in which no timed hazard on the road reaches it.</summary>
        public double OverT;
        /// <summary>A near miss: the hazard it's passing close by now, how long until another counts; how many so far.</summary>
        public KartHazard? By;
        public double NearCd;
        public int Near;
        /// <summary>kart_race.gd r["lab_mv"] (kart_items): null = not set; the direction to drive (zero = stop, no hops).</summary>
        public Vector2? LabMv;
    }

    /// <summary>What the race needs from the mode around it (the sounds, the announcements, the roster).</summary>
    public interface IKartRaceHost
    {
        void Announce(string text, bool big);
        /// <summary>kart_race.gd snd: a 3D one-shot heard by everyone.</summary>
        void Snd(string ev, Vector3 pos, double size, double pitch);
        /// <summary>snd_to: one player's 2D sound.</summary>
        void SndTo(int pid, string ev, double vol);
        /// <summary>snd_x: everyone but `skip` (who played it already).</summary>
        void SndX(string ev, Vector3 pos, double size, double pitch, int skip);
        void Fx(string kind, Vector3 pos, double size);
        void LogLine(string line);
        /// <summary>Net.is_bot: a --bot test client.</summary>
        bool IsBot(int pid);
        /// <summary>Net.players.has(pid): a person in the roster.</summary>
        bool InRoster(int pid);
        /// <summary>Net.lab ("" in a real game).</summary>
        string Lab { get; }
        /// <summary>game.players_by_peer.has(pid): a body in the game (labs count stand-in people by it).</summary>
        bool HasBody(int pid);
        /// <summary>Records.record_stats(game, mode): a cup race's records go in before the next race.</summary>
        void RecordStats();
        /// <summary>bot_brain.gd skill(pid) (Core Bots.Skill: the roster's "skill", else the hashed one).</summary>
        double BotSkill(int pid);
        /// <summary>From a to b past the course's walls: the share of the way that's clear (1 = all of it).</summary>
        double Ray(Vector3 a, Vector3 b) => 1.0;
    }

    /// <summary>
    /// P4-KART-06, the SMUCKODOME GRAND PRIX's race rules (scripts/modes/kart_race.gd, the rule parts): progress round the lap
    /// and the checkpoint gates (:1137-1163), laps, lap times and the finish (:1166-1201) with who wins the race,
    /// ranks (:1215-1224), the CPU rubber band (:1117-1132), stick-and-buttons to controls (:1326-1339), the snapshot
    /// flags (:1371-1385), boosts (:1433-1443), pads (:1447-1456), the slipstream (:1460-1480), soft bumps
    /// (:1486-1520), the grid start: rocket starts and floods (:1525-1572). Items, the cup and the results are the
    /// other partials. The engine side (karts, physics, sound) comes through <see cref="IKartRaceHost"/> and
    /// <see cref="IKartBody"/>.
    /// </summary>
    public partial class KartRace
    {
        public const int LapsDefault = 3;
        /// <summary>The speed the courses are made for: the top speed of the set everyone gets (KartTune.Fast; Godot's was 13.5).</summary>
        public const double BaseSpeed = 18.5;
        public const double FinishWindow = 30.0;
        public const int DriftBtn = 1 | 16;
        public const double Flood = 2.2;
        public static readonly double[] Rocket = { 0.15, 1.15 };

        public readonly IKartRaceHost H;
        public KartTrack T;
        public string TrackId = "";
        public long BoxSeed;
        public string Title = "SMUCKODOME GRAND PRIX";
        public int Laps = LapsDefault;
        public List<KartRacer> Racers = new List<KartRacer>();
        public GdDict<int, KartRacer> ByPid = new GdDict<int, KartRacer>();
        public string State = "race";
        public double RaceT, GridT, FirstFinT = -1.0, Clock, TimeLeft = 330.0, StandT;
        public bool AnyFin, TimedOut, Practicing;
        public int WinnerPid;
        public List<KartRacer> FinOrder = new List<KartRacer>();
        /// <summary>mode.gd lab_m: the labs' counters (pads, drafts, bumps, spinouts, rockets...).</summary>
        public GdDict<string, object?> LabM = new GdDict<string, object?>();
        public GdDict<string, long> SndLog = new GdDict<string, long>();
        public GdDict<string, double> BumpCd = new GdDict<string, double>();
        /// <summary>mode.gd awarded: [peer, title, kind].</summary>
        public List<Award> Awarded = new List<Award>();
        public GdDict<int, double> PlayTime = new GdDict<int, double>();

        public KartRace(IKartRaceHost host, KartTrack track, string trackId = "")
        {
            H = host;
            T = track;
            TrackId = trackId;
            BotWants = BotItemNow;
        }

        /// <summary>How the karts drive, for everyone in the race (<see cref="KartTune"/>).</summary>
        public KartTune Tune { get; private set; } = KartTune.Default;

        public void SetTune(KartTune t)
        {
            Tune = t;
            foreach (var r in Racers)
                Fit(r);
        }

        void Fit(KartRacer r)
        {
            r.C.Tune = Tune;
            r.C.Top = r.C.BaseTop = Tune.Top;
        }

        public KartRacer Add(KartRacer r)
        {
            Fit(r);
            Racers.Add(r);
            ByPid[r.Pid] = r;
            return r;
        }

        void Count(string k, long by = 1) => LabM[k] = (LabM.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L) + by;

        static Vector3 KartPos(KartRacer r) => r.Kart != null ? r.Kart.Position : Vector3.Zero;

        /// <summary>:1773-1774 _ai: a CPU, or a bot in a seat.</summary>
        public bool Ai(KartRacer r) => r.Cpu || H.IsBot(r.Pid);

        /// <summary>A CPU's share of the top speed, by its skill: slower than a person flat out, because it hardly wastes a corner.</summary>
        public static double CpuPace(double skill) => GdMath.Lerp(0.84, 0.935, skill);

        /// <summary>:1117-1132 _cpu_band: ahead of every human = ease off; behind every human = push.</summary>
        public double CpuBand(KartRacer r)
        {
            double bestH = -1e9, worstH = 1e9;
            foreach (var o in Racers)
                if (!Ai(o))
                {
                    bestH = Math.Max(bestH, o.Prog);
                    worstH = Math.Min(worstH, o.Prog);
                }
            if (bestH < -1e8)
                return 1.0;
            if (r.Prog > bestH + Tune.WaitFrom)   // (they drift every bend and miss few boosts: they wait for people more than they did)
                return GdMath.Lerp(1.0, Tune.Wait, GdMath.Clamp((r.Prog - bestH - Tune.WaitFrom) / Math.Max(Tune.WaitOver, 1e-9), 0.0, 1.0));
            if (r.Prog < worstH - 25.0)
                return 1.08;
            return 1.0;
        }

        /// <summary>:1135-1163 _progress: the arc length inside the window between the last and next checkpoint, and
        /// the next checkpoint's gate (within range, past its line).</summary>
        public void Progress(KartRacer r, Vector2 pos)
        {
            var wp = T.Wp;
            var cum = T.Cum;
            int n = wp.Count;
            int a = T.Cps[r.LastCp];
            int b = T.Cps[r.NextCp];
            double bd = 1e9;
            double bs = cum[a];
            int i = a;
            int guard = 0;
            while (i != b && guard < n)
            {
                var res = KartTrack.Seg(pos, wp[i], wp[(i + 1) % n]);
                if (res.D < bd)
                {
                    bd = res.D;
                    bs = cum[i] + (cum[i + 1] - cum[i]) * res.T;
                }
                i = (i + 1) % n;
                guard++;
            }
            r.S = bs;
            r.Prog = r.Laps * T.LapLen + bs;
            var c = wp[b];
            double gateR = T.W * 0.5 + 6.0;
            if (pos.DistanceTo(c) < gateR && (pos - c).Dot(T.DirAt(b)) > 0.0)
            {
                r.LastCp = r.NextCp;
                r.NextCp = (r.NextCp + 1) % T.Cps.Count;
                if (r.LastCp == 0)
                    LapDone(r);
            }
        }

        /// <summary>kart_race.gd track_lab(): a one-lap race on one track with 6 karts (kart_court / park / alley,
        /// kart_track_&lt;id&gt;). The mode sets it.</summary>
        public bool TrackLabOn;

        bool TrackLab() => TrackLabOn;

        /// <summary>:1166-1201 _lap_done: lap time and best lap; the chime; the finish, the first CPU / human home.</summary>
        public void LapDone(KartRacer r)
        {
            r.Laps++;
            double lt = RaceT - r.LapT0;
            r.LapT0 = RaceT;
            r.LapTimes.Add(GdMath.Snapped(lt, 0.1));
            if (r.BestLap < 0.0 || lt < r.BestLap)
                r.BestLap = lt;
            if (r.Fin)
                return;
            if (!r.Cpu && r.Laps < Laps)
                H.SndTo(r.Pid, r.Laps == Laps - 1 ? "kart_final" : "kart_lap", 0.9);
            if (r.Laps >= Laps)
            {
                if (H.Lab != "")
                    SndLog["kart_finish"] = SndLog.Get("kart_finish", 0L) + 1;
                H.Snd("kart_finish", KartPos(r), 1.5, 1.0);
                r.Fin = true;
                r.FinT = RaceT;
                Disarm(r);
                FinOrder.Add(r);
                ClearEffects(r);
                bool tl = H.Lab == "kart" || H.Lab == "kart_grid16" || H.Lab == "kart_cup" || TrackLab();
                if (r.Cpu)
                {
                    if (!AnyFin)
                        H.Announce(GdFormat.F("%s CROSSES FIRST", r.Name), true);
                    if (tl && FirstFinT < 0.0)
                        FirstFinT = RaceT;
                }
                else if (FinOrder.FindAll(x => !x.Cpu).Count == 1)   // the first human home
                {
                    if (FirstFinT < 0.0)
                        FirstFinT = RaceT;
                    bool solo = Humans().Count == 1;
                    if (r.Rank == 0 || !solo)
                        H.Announce(GdFormat.F("%s WINS!", r.Name), true);
                    else
                        H.Announce(GdFormat.F("%s: %s", r.Name, Ord(FinOrder.Count)), true);
                }
                AnyFin = true;
            }
        }

        public List<KartRacer> Humans() => Racers.FindAll(x => !x.Cpu);

        /// <summary>:1209-1213 _clear_effects: finished, out of the race's way.</summary>
        public static void ClearEffects(KartRacer r)
        {
            r.SpinT = 0.0;
            r.SlickT = 0.0;
            r.SlowT = 0.0;
            r.ShredT = 0.0;
            r.HeatT = 0.0;
            r.KickT = 0.0;
            r.OutRun = 0.0;
            r.JetT = 0.0;
            r.TankT = 0.0;
            r.ClungT = 0.0;
        }

        /// <summary>:1216-1224 _rank: finished first (by time), then by progress.</summary>
        public void Rank()
        {
            var order = new List<KartRacer>(Racers);
            GdSort.Custom(order, (x, y) =>
            {
                if (x.Fin != y.Fin)
                    return x.Fin;
                if (x.Fin)
                    return x.FinT < y.FinT;
                return x.Prog > y.Prog;
            });
            for (int i = 0; i < order.Count; i++)
                order[i].Rank = i;
        }

        /// <summary>:1326-1339 _ctl_from: stick + buttons -&gt; kart controls. The circle-clamped stick is stretched back
        /// to the square (gas + full lock is both), a touch of stick curve; RT / LMB gas, LT brake.</summary>
        public static (double Steer, double Thr, bool Drift, bool DriftP) CtlFrom(Vector2 raw, int b, int pressed, KartTune? tune = null)
        {
            double mx = Math.Max(Math.Abs(raw.X), Math.Abs(raw.Y));
            if (mx > 0.01)
                raw = Vector2.Clamp(raw * (float)(raw.LengthGd() / mx), -Vector2.One, Vector2.One);
            double sx = Math.Sign(raw.X) * Math.Pow(Math.Abs(raw.X), (tune ?? KartTune.Default).StickCurve);
            double thr = -(double)raw.Y;
            if ((b & 2) != 0)
                thr = Math.Max(thr, 1.0);
            if ((b & 32) != 0)
                thr = Math.Min(thr, -1.0);
            return (sx, thr, (b & DriftBtn) != 0, (pressed & DriftBtn) != 0);
        }

        /// <summary>:1371-1385 _flags: bits 1-3 drift (1 + tier), 16 drifting right, 32 boosting, 64 airborne, 128
        /// drafting, 256 grass, 512-2048 the trick it's doing (1-5), 4096-8192 boosts stacked (0-3), 16384-32768 how far the slipstream has built (0-3) (bit 0: a driver).</summary>
        public static int Flags(KartBoostState c, bool driven, bool drafting, double draft = 0.0)
        {
            int f = driven ? 1 : 0;
            if (c.Drift)
            {
                f |= (1 + c.Lvl) << 1;
                if (c.Dir > 0.0)
                    f |= 16;
            }
            if (c.BoostT > 0.0)
                f |= 32;
            if (!c.Gnd)
                f |= 64;
            if (drafting)
                f |= 128;
            if (c.Top < c.BaseTop * 0.9)
                f |= 256;
            f |= c.Trick << 9;
            f |= Math.Min(c.Stack, 3) << 12;
            f |= Math.Clamp((int)(draft * 4.0), 0, 3) << 14;
            return f;
        }

        /// <summary>A boost, on top of any that still runs (<see cref="KartBoostState.Give"/>).</summary>
        public static void GiveBoost(KartRacer r, double t, double pw) => r.C.Give(t, pw);

        /// <summary>:1439-1442 _boost: a boost with its sound.</summary>
        public void Boost(KartRacer r, double t, double size = 1.0, double pw = KartBoostState.BoostPowDefault)
        {
            GiveBoost(r, t, pw);
            H.Snd("kart_boost", KartPos(r), size, 1.0);
        }

        /// <summary>What a kart drove over this tick.</summary>
        public enum PadHit { None, Boost, Jump }

        /// <summary>The boost and jump pads, for one kart and one tick (the server, and a driver's own client for its own kart): each pushes
        /// once as it's driven over; the next one in a chain at once, the same one again after 0.6 s.</summary>
        public static PadHit TouchPads(KartTrack t, KartBoostState c, Vector2 pos, double y, double dt)
        {
            c.PadT = Math.Max(0.0, c.PadT - dt);
            int i = t.PadAt(pos, y);
            if (i < 0 || (c.PadT > 0.0 && i == c.Pad))
                return PadHit.None;
            c.Pad = i;
            c.PadT = 0.6;
            if (t.Pads[i].Jump)
            {
                c.JumpV = c.Tune.JumpV;
                c.Give(c.Tune.JumpT, c.Tune.JumpPow);
                return PadHit.Jump;
            }
            c.Give(c.Tune.PadT, c.Tune.PadPow);
            return PadHit.Boost;
        }

        /// <summary>The server's: the pads, counted and heard by everyone but whoever drove over it (their own client played it).</summary>
        public PadHit Pads(KartRacer r, Vector2 pos, double dt)
        {
            var hit = TouchPads(T, r.C, pos, KartPos(r).Y, dt);
            if (hit == PadHit.None)
                return hit;
            if (hit == PadHit.Jump)
                r.OverT = 0.95;
            Count(hit == PadHit.Jump ? "jumps" : "pads");
            int own = !r.Cpu && Clock - r.KinT < 0.5 ? r.Pid : 0;
            H.SndX("kart_boost", KartPos(r), 1.1, hit == PadHit.Jump ? 1.35 : 1.15, own);
            return hit;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0f, v.Z);

        /// <summary>How far r's slipstream has built (0..1), and what it adds to the top speed meanwhile: it pulls you in before it slings you past.</summary>
        public double DraftShare(KartRacer r) => GdMath.Clamp(r.Draft / Tune.DraftT, 0.0, 1.0);
        public double DraftPull(KartRacer r) => 1.0 + Tune.DraftPull * DraftShare(r);

        /// <summary>:1460-1480 _draft: tucked in close behind another kart at speed charges a draft; DRAFT_T of it
        /// is a boost.</summary>
        public void Draft(KartRacer r, double dt)
        {
            var v = r.Kart!;
            var c = r.C;
            var fw = Flat(-v.BasisZ).Normalized();
            var rt = new Vector3(-fw.Z, 0f, fw.X);
            bool behind = false;
            if (v.Velocity.Dot(fw) > c.BaseTop * 0.7 && c.Gnd)
                foreach (var o in Racers)
                {
                    if (o == r || o.Kart == null)
                        continue;
                    var d = Flat(o.Kart.Position - v.Position);
                    double along = d.Dot(fw);
                    if (along > 2.5 && along < c.Tune.DraftFar && Math.Abs(d.Dot(rt)) < 1.3 + along * 0.05 && (-o.Kart.BasisZ).Dot(fw) > 0.8)
                    {
                        behind = true;
                        break;
                    }
                }
            r.Draft = behind ? r.Draft + dt : Math.Max(0.0, r.Draft - dt * 2.0);
            if (r.Draft >= c.Tune.DraftT)
            {
                r.Draft = 0.0;
                GiveBoost(r, c.Tune.DraftBoostT, c.Tune.DraftPow);
                Count("drafts");
                H.Snd("kart_boost", v.Position, 0.7, 1.3);
            }
        }

        /// <summary>:1486-1520 _bumps: overlapping karts pushed apart, sharing the closing speed; a boosting kart (or
        /// the jetpack) is the heavier one; the bump sound at most every 0.4 s per pair.</summary>
        public void Bumps()
        {
            int n = Racers.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Racers[i];
                if (a.Kart == null)
                    continue;
                for (int j = i + 1; j < n; j++)
                {
                    var b = Racers[j];
                    if (b.Kart == null)
                        continue;
                    var d = b.Kart.Position - a.Kart.Position;
                    if (Math.Abs(d.Y) > 1.2)
                        continue;
                    d.Y = 0f;
                    double dist = d.LengthGd();
                    if (dist > 1.75 || dist < 0.01)
                        continue;
                    PassBomb(a, b);   // (KartHunters.cs: PASS IT ON)
                    ShakeOff(a);   // (KartRiot.cs: DEAD WEIGHT)
                    ShakeOff(b);
                    var nrm = d / (float)dist;
                    var va = a.Kart.Velocity;
                    var vb = b.Kart.Velocity;
                    double closing = (va - vb).Dot(nrm);
                    double imp = Math.Max(closing, 0.0) * Tune.BumpK + (1.75 - dist) * 5.0;
                    if (closing > 0.8)
                        imp = Math.Max(imp, 2.0);
                    imp = Math.Min(imp, Tune.BumpMax);   // (a knock, never a shove a predicting driver's screen has to fight)
                    double ha = a.TankT > 0.0 ? 0.15 : a.C.BoostT > 0.0 || a.JetT > 0.0 ? 0.35 : 1.0;
                    double hb = b.TankT > 0.0 ? 0.15 : b.C.BoostT > 0.0 || b.JetT > 0.0 ? 0.35 : 1.0;
                    double wa = hb / (ha + hb) * 2.0 * 0.5;
                    double wb = ha / (ha + hb) * 2.0 * 0.5;
                    a.Kart.Velocity = va - nrm * (float)imp * (float)wa;
                    b.Kart.Velocity = vb + nrm * (float)imp * (float)wb;
                    string key = GdFormat.F("%d-%d", (long)a.Pid, (long)b.Pid);
                    if (closing > 2.0 && Clock - BumpCd.Get(key, -9.0) > 0.4)
                    {
                        BumpCd[key] = Clock;
                        Count("bumps");
                        H.Snd("impact_light", a.Kart.Position + d * 0.5f, 0.6 + Math.Min(closing / 10.0, 0.6), 0.9);
                    }
                }
            }
        }

        /// <summary>:1525-1546 _grid_gas: when did you floor it? CPUs at their bot_gas; a human from the last input their
        /// client sent (a human with no recent input: the input the server read, `serverInput`).</summary>
        public void GridGas(KartRacer r, (Vector2 Raw, int B)? serverInput = null)
        {
            double thr;
            if (r.Cpu)
                thr = GridT < r.BotGas ? 1.0 : 0.0;
            else if (Clock - r.KinT < 0.5)
                thr = CtlFrom(r.KinRaw, r.KinB, 0).Thr;
            else
            {
                var si = serverInput ?? (Vector2.Zero, 0);
                thr = CtlFrom(si.Raw, si.B, 0).Thr;
            }
            if (thr > 0.5)
            {
                if (r.GasT < 0.0)
                    r.GasT = GridT;
            }
            else
                r.GasT = -1.0;
        }

        /// <summary>What flooring it so many seconds before green is worth: 1 a rocket start, -1 a flooded engine, 0 nothing. The server gives it at GO; a
        /// client gives it to its own kart at the same input.</summary>
        public static int StartOf(double gasT) => gasT > Rocket[0] && gasT <= Rocket[1] ? 1 : gasT > Flood ? -1 : 0;
        /// <summary>How long a flooded engine coughs (s).</summary>
        public const double Bogged = 0.8;

        /// <summary>:1549-1561 _start_boosts: at GO, a rocket start (gas pressed as the 1 showed, held) or a flooded engine.</summary>
        public void StartBoosts()
        {
            foreach (var r in Racers)
            {
                int start = StartOf(r.GasT);
                if (start > 0)
                {
                    Boost(r, Tune.StartT, 1.0, Tune.StartPow);
                    r.Rocket = true;
                    Count("rockets");
                }
                else if (start < 0)
                {
                    r.C.BogT = Bogged;
                    H.Fx("poof", KartPos(r) + (r.Kart != null ? r.Kart.BasisZ : Vector3.Zero) * 1.0f, 0.6);
                    Count("floods");
                }
                r.GasT = -1.0;
            }
        }
    }
}
