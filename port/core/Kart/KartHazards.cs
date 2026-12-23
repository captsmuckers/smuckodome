using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    public enum KartHazardState { Idle, Warn, Active }

    /// <summary>
    /// A timed hazard on a track (port-only, 2026-12-21, Mount Kaboom's rework). Where it is and whether it's on are pure
    /// functions of the race clock (<see cref="KartRace.RaceT"/>), so the server's rule, the CPU drivers and every
    /// screen agree without any message. From <see cref="Phase"/> on it repeats every <see cref="Period"/> s: Warn
    /// seconds of warning, On seconds active, idle for the rest. Before Phase it's idle. It isn't solid: a kart touching it
    /// while it's active gets its <see cref="Effect"/> (<see cref="KartRace.HazardTick"/>).
    /// </summary>
    public sealed class KartHazard
    {
        /// <summary>What it is ("geyser", "fall", "boulder"...): the looks, the sound, the lab's count ("haz_" + Id).</summary>
        public string Id = "";
        /// <summary>Where: it goes from A to B over its active time (A = B: it stays).</summary>
        public Vector2 A, B;
        /// <summary>Spots it takes in turn, one per cycle (null = always A / B).</summary>
        public Vector2[]? Spots;
        /// <summary>A disc of radius R; or, with R = 0, a box: HalfL along Dir, HalfW across it.</summary>
        public double R, HalfL, HalfW;
        public Vector2 Dir = new Vector2(0f, -1f);
        /// <summary>Not 0: a door leaf (a box) hinged at A. It stands along Dir from the hinge, and over its active time swings
        /// Swing degrees round (+ = clockwise from above) and back again.</summary>
        public double Swing;
        /// <summary>It hangs and swings: over its active time from A to B and back to A, slow at the ends.</summary>
        public bool Sway;
        /// <summary>A snake's strike: over its active time it shoots from A to B (the first <see cref="StrikeOut"/> of it), stays there until
        /// <see cref="StrikeHold"/>, and draws back to A. Any of its shapes.</summary>
        public bool Strike;
        /// <summary>Not 0: it goes round <see cref="Hub"/> (a sweeper's arm): over its active time from A right round by Turn degrees (+ = clockwise
        /// from above), its long side turning with it. 360 with nothing idle but the warning = it hardly ever stops.</summary>
        public double Turn;
        public Vector2 Hub;
        public const double StrikeOut = 0.15, StrikeHold = 0.45;
        public double Period = 10.0, Phase, Warn = 1.0, On = 1.0;
        /// <summary>"spin" (spun out for EffT), "slick" (no grip) or "slow" (x0.7).</summary>
        public string Effect = "spin";
        public double EffT = 1.0;
        /// <summary>The shortcut it shuts while it's on, -1 = none (it's on the main road).</summary>
        public int Shortcut = -1;
        /// <summary>How high off the ground it still catches a kart (metres its middle is up; it sits at 0.42): a puddle is hopped over, a
        /// jet of steam isn't.</summary>
        public double High { get => _high > 0.0 ? _high : Effect == "slick" || Effect == "slow" ? 0.55 : 1.5; set => _high = value; }
        double _high;

        /// <summary>Its state at race time t and how far through that state it is (0..1; 0 when idle).</summary>
        public (KartHazardState S, double U) At(double t)
        {
            if (t < Phase)
                return (KartHazardState.Idle, 0.0);
            double u = GdMath.FPosMod(t - Phase, Period);
            if (u < Warn)
                return (KartHazardState.Warn, u / Warn);
            return u < Warn + On ? (KartHazardState.Active, (u - Warn) / On) : (KartHazardState.Idle, 0.0);
        }

        /// <summary>Which cycle race time t is in (0 = the first; 0 before Phase too).</summary>
        public int Cycle(double t) => t < Phase ? 0 : (int)Math.Floor((t - Phase) / Period);

        /// <summary>Where it is at race time t: Spots in turn by cycle, or from A to B evenly over the active time (at A
        /// when idle or warning).</summary>
        public Vector2 Pos(double t)
        {
            if (Spots != null)
                return Spots[Cycle(t) % Spots.Length];
            var (st, u) = At(t);
            if (Turn != 0.0)
                return Hub + Rot(A - Hub, st == KartHazardState.Active ? Turn * u : 0.0);
            if (Swing != 0.0)
                return A + DirAt(t) * (float)HalfL;
            if (Sway)
                u = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * u);
            if (Strike)
                u = u < StrikeOut ? u / StrikeOut : u < StrikeHold ? 1.0 : (1.0 - u) / (1.0 - StrikeHold);
            return st == KartHazardState.Active ? A.Lerp(B, u) : A;
        }

        /// <summary>Which way its long side points at race time t: Dir, unless it swings.</summary>
        public Vector2 DirAt(double t)
        {
            var (st, u) = At(t);
            if (Turn != 0.0)
                return Rot(Dir, st == KartHazardState.Active ? Turn * u : 0.0);
            return Swing != 0.0 && st == KartHazardState.Active ? Turned(Math.Sin(Math.PI * u)) : Dir;
        }

        /// <summary>A swinging one's direction k of the way round (1 = right across).</summary>
        public Vector2 Turned(double k) => Rot(Dir, Swing * k);

        /// <summary>v turned deg degrees, clockwise from above.</summary>
        static Vector2 Rot(Vector2 v, double deg)
        {
            double a = deg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            return new Vector2((float)(v.X * c - v.Y * s), (float)(v.X * s + v.Y * c));
        }

        /// <summary>Does it reach p, grown by grow metres, wherever it is at t? (whatever its state)</summary>
        public bool Reaches(Vector2 p, double t, double grow)
        {
            var rel = p - Pos(t);
            if (R > 0.0)
                return rel.LengthGd() <= R + grow;
            var d = DirAt(t);
            return Math.Abs(rel.Dot(d)) <= HalfL + grow && Math.Abs(rel.Dot(new Vector2(-d.Y, d.X))) <= HalfW + grow;
        }

        /// <summary>Would it hit a kart at p at race time t? Active, and reaches p grown by <see cref="KartRace.HazGrow"/>.</summary>
        public bool Hits(Vector2 p, double t) => At(t).S == KartHazardState.Active && Reaches(p, t, KartRace.HazGrow);

        /// <summary>Is it active at any moment of t0..t1 (both included)?</summary>
        public bool ActiveDuring(double t0, double t1)
        {
            // the first active stretch that ends after t0 (its end isn't in it)
            double first = Phase + Warn;
            int k = Math.Max(0, (int)Math.Floor((t0 - first - On) / Period) + 1);
            return first + k * Period <= t1;
        }
    }

    public partial class KartRace
    {
        /// <summary>A kart's own size against a hazard; how long after a hit (past its effect) nothing hits it again; the
        /// same after a respawn.</summary>
        public const double HazGrow = 0.6, HazAfter = Mercy, HazRespawn = 2.0;

        /// <summary>One tick for one kart (server, racing karts, after <see cref="Progress"/>): the first active hazard over it does its
        /// effect. True = it was hit now. up: how high its middle is over the ground (in the air over them, they miss). (It runs down
        /// everyone's mercy, items' too: call it every tick.)</summary>
        public bool HazardTick(KartRacer r, Vector2 pos, double dt, double up = 0.42)
        {
            r.HazT = Math.Max(0.0, r.HazT - dt);
            r.OverT = Math.Max(0.0, r.OverT - dt);
            if (r.Fin || r.HazT > 0.0)
            {
                r.By = null;
                return false;
            }
            NearMiss(r, pos, dt);
            if (r.OverT > 0.0)
                return false;   // (right over it)
            foreach (var h in T.Hazards)
            {
                if (up >= h.High || !h.Hits(pos, RaceT))
                    continue;
                bool shield = r.ShieldT > 0.0;
                bool hit = !shield;
                if (shield)
                    ShieldPop(r);   // (the riot shield takes any hazard, and flies off)
                else if (h.Effect == "slick")
                    hit = Slip(r, h.EffT);
                else if (h.Effect == "slow")
                    hit = Slow(r, h.EffT, 0.7);
                else
                    hit = Spin(r, h.EffT, null, h.Id);
                if (!hit && !shield)
                    continue;   // (it can't be)
                r.HazT = h.EffT + HazAfter;
                if (hit)
                    Count("haz_" + h.Id);
                return hit;
            }
            return false;
        }

        /// <summary>A hazard that's on, passed at speed with hardly a hand's breadth between, and it didn't get you: a boost, as it's behind you.
        /// The great events' standing water and crowds don't count, nor waiting beside one.</summary>
        void NearMiss(KartRacer r, Vector2 pos, double dt)
        {
            if (r.Kart == null || !NearMissed(T, r, pos, Flat(r.Kart.Velocity).LengthGd(), RaceT, dt, Tune))
                return;
            r.Near++;
            Count("near_misses");
            GiveBoost(r, Tune.NearT, Tune.NearPow);
            H.Snd("whoosh", KartPos(r), 1.0, 1.5);
        }

        /// <summary>That rule for one kart and one tick (its By and NearCd; HazT and OverT its mercy): true as the boost is due. The server; and a joined
        /// driver's own machine for its own kart: the hazards go by the race clock, so it needn't wait to be told.</summary>
        public static bool NearMissed(KartTrack t, KartRacer r, Vector2 pos, double speed, double raceT, double dt, KartTune tune)
        {
            r.NearCd = Math.Max(0.0, r.NearCd - dt);
            if (r.By != null)
            {
                if (r.By.At(raceT).S == KartHazardState.Active && r.By.Reaches(pos, raceT, HazGrow + tune.NearM))
                    return false;
                r.By = null;
                r.NearCd = 4.0;
                return true;
            }
            if (r.NearCd > 0.0 || r.OverT > 0.0 || speed < tune.Top * 0.7)
                return false;
            foreach (var h in t.Hazards)
                if (h.Shortcut < 0 && h.On < 5.0 && h.At(raceT).S == KartHazardState.Active && h.Reaches(pos, raceT, HazGrow + tune.NearM))
                {
                    r.By = h;
                    break;
                }
            return false;
        }

        /// <summary>The engine put the kart back on the road: no hazard hits it for a moment.</summary>
        public void HazardGrace(KartRacer r) => r.HazT = Math.Max(r.HazT, HazRespawn);

        /// <summary>Is shortcut k shut by a hazard at any moment of t0..t1?</summary>
        public bool ShortcutShut(int k, double t0, double t1)
        {
            foreach (var h in T.Hazards)
                if (h.Shortcut == k && h.ActiveDuring(t0, t1))
                    return true;
            return false;
        }
    }
}
