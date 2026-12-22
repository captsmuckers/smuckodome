using System;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// How the karts drive: every number of the handling, the boosts and the camera, in one table. Three complete sets (Quick, Fast,
    /// Wild); the server's choice holds for everyone (<see cref="KartRace.SetTune"/>), and the game started with --kart-tune
    /// changes it in a race with F6 / F7 / F8. To tune: change <see cref="Fast"/>'s numbers (the defaults below); Quick and Wild
    /// say only where they differ.
    /// <para>Units: metres, seconds, radians a second; a "x" is a share of the top speed.</para>
    /// </summary>
    public sealed class KartTune
    {
        public string Name = "FAST";

        // ---- speed
        /// <summary>Flat out, no boost (m/s; 18.5 = 67 km/h).</summary>
        public double Top = KartRace.BaseSpeed;
        /// <summary>How hard it pulls: Accel x top at a standstill, less as it nears the top.</summary>
        public double Accel = 1.55;
        public double Brake = 32.0, Coast = 4.5, Reverse = 7.5;
        /// <summary>Back down to the top speed after a boost; rolling onto the grass (m/s each second).</summary>
        public double OverDecay = 7.0, GrassDecay = 16.0;
        /// <summary>How hard a boost pushes, and the shove the moment it fires (m/s).</summary>
        public double BoostAccel = 48.0, BoostKick = 2.0;

        // ---- steering
        /// <summary>Turning at full lock: round 6 m/s, and at the top speed.</summary>
        public double TurnLow = 3.0, TurnTop = 1.85;
        /// <summary>From straight to full lock with a key, and back (full locks a second).</summary>
        public double SteerIn = 11.0, SteerOut = 15.0;
        /// <summary>The stick's curve: 1 = straight; more = finer in the middle.</summary>
        public double StickCurve = 1.35;
        /// <summary>How fast the sideways slide dies away (less = looser), and the share of it kept as speed.</summary>
        public double Grip = 9.5, Keep = 0.95;
        /// <summary>Speed lost holding full lock without drifting (share of the top speed).</summary>
        public double Scrub = 0.07;

        // ---- the drift
        /// <summary>The least speed for one (m/s); under DriftEnd it's over.</summary>
        public double DriftMin = 5.0, DriftEnd = 3.5;
        /// <summary>The stick this far over starts it (0..1).</summary>
        public double DriftStick = 0.15;
        /// <summary>How fast the drift goes round: steering out of it, not steering, steering into it.</summary>
        public double DriftWide = 0.0, DriftMid = 1.2, DriftTight = 2.6;
        /// <summary>How far the kart's body turns across the way it's going (degrees): steering out, not steering, in.</summary>
        public double SlipWide = 35.0, SlipMid = 41.0, SlipTight = 48.0;
        /// <summary>How fast the body swings out (share a second).</summary>
        public double SlipRate = 10.0;
        /// <summary>The speed a drift holds (share of the top speed).</summary>
        public double DriftSpeed = 0.97;
        /// <summary>Stick held hard over the other way: the kart runs straight on, and after this long it flicks over to that side, sparks and all.</summary>
        public double FlickT = 0.7;
        /// <summary>Seconds of drift for the blue, orange and purple sparks (steering in: a quarter faster; out: a quarter slower).</summary>
        public double[] Tier = { 0.55, 1.1, 1.9 };
        /// <summary>The boost each gives: seconds, x top speed (none, blue, orange, purple).</summary>
        public double[] TierT = { 0.0, 0.7, 1.15, 1.8 }, TierPow = { 1.0, 1.28, 1.33, 1.4 };
        /// <summary>Letting go: for RecT the nose swings back toward the way it's going (RecNose) and that toward the nose (RecGrip).</summary>
        public double RecT = 0.35, RecNose = 8.0, RecGrip = 4.5;

        // ---- hops, jumps, tricks
        /// <summary>Arcade gravity (x 9.8), the hop (m/s up).</summary>
        public double Gravity = 2.0, HopV = 3.4;
        /// <summary>In the air: how fast the nose turns, how fast the flight itself bends.</summary>
        public double AirTurn = 2.2, AirSteer = 0.7;
        /// <summary>A trick needs this long in the air; from then on the button does one. The landing's boost: seconds, x top speed;
        /// after BigAir seconds it's worth BigAirT more.</summary>
        public double TrickAir = 0.3, TrickT = 0.75, TrickPow = 1.3, BigAir = 0.75, BigAirT = 0.4;
        /// <summary>A jump pad's push up (m/s), and its boost.</summary>
        public double JumpV = 6.6, JumpT = 0.5, JumpPow = 1.25;

        // ---- boosts from the road and the others
        public double PadT = 1.0, PadPow = 1.36;
        /// <summary>The slipstream: seconds tucked in behind, then the slingshot; how far back it still works (m); how much faster it makes
        /// you as it builds (share of the top speed).</summary>
        public double DraftT = 1.5, DraftBoostT = 1.0, DraftPow = 1.3, DraftFar = 15.0, DraftPull = 0.06;
        /// <summary>A near miss with a hazard that's on: within NearM of being hit.</summary>
        public double NearM = 1.3, NearT = 0.6, NearPow = 1.25;
        /// <summary>Every third drift in a row that ends in a boost, none starting later than ChainGap after the last, no wall touched.</summary>
        public double ChainGap = 2.5, ChainT = 0.7, ChainPow = 1.3;
        public double StartT = 1.2, StartPow = 1.35;
        /// <summary>A boost while another still runs: this much stronger each time, up to StackMax x top speed and StackCap seconds; and
        /// the share of the old one's time added to the new one's.</summary>
        public double StackPow = 0.05, StackMax = 1.55, StackCap = 2.6, StackKeep = 0.4;

        // ---- bumps
        /// <summary>The most two karts knock each other sideways (m/s), and how much of the closing speed they share.</summary>
        public double BumpMax = 4.5, BumpK = 0.68;

        // ---- the CPUs
        /// <summary>This far ahead of every person (m) a CPU starts to wait, down to Wait x its speed WaitOver metres further on.</summary>
        public double WaitFrom = 10.0, WaitOver = 40.0, Wait = 0.85;

        // ---- the camera (metres, degrees)
        /// <summary>How far behind (it trails another metre at the top speed by itself), how far it looks down, how much lower than usual;
        /// further back in a boost; how much wider the view gets at the top speed and in a boost.</summary>
        public double CamDist = 4.6, CamPitch = -9.5, CamDown = 0.35, CamBoostBack = 0.9, FovTop = 11.0, FovBoost = 10.0;

        /// <summary>The hop's time off the ground.</summary>
        public double HopT => 2.0 * HopV / (Gravity * KartHandling.G);
        /// <summary>The strongest the engine ever pushes the kart along without stacking (x top speed).</summary>
        public double PadTop => Top * PadPow;

        // ------------------------------------------------------------------ the sets

        /// <summary>A bit quicker than it was, tidy: gentler drifts, smaller jumps.</summary>
        public static readonly KartTune Quick = new KartTune
        {
            Name = "QUICK", Top = 16.9, Accel = 1.45, TurnTop = 1.8, Grip = 11.0, DriftMid = 1.15, DriftTight = 2.4, SlipWide = 30.0, SlipMid = 36.0, SlipTight = 42.0,
            Gravity = 1.75, HopV = 3.0, JumpV = 5.9, StackPow = 0.04, StackMax = 1.5, FovTop = 9.0, FovBoost = 9.0, CamDist = 5.0,
        };

        /// <summary>The one everyone gets.</summary>
        public static readonly KartTune Fast = new KartTune();

        /// <summary>Faster, looser, bigger drifts and jumps.</summary>
        public static readonly KartTune Wild = new KartTune
        {
            Name = "WILD", Top = 20.5, Accel = 1.6, BoostAccel = 55.0, BoostKick = 2.6, TurnTop = 1.95, Grip = 7.5, DriftMid = 1.3, DriftTight = 2.95, SlipWide = 38.0, SlipMid = 46.0,
            SlipTight = 55.0, Tier = new[] { 0.5, 1.0, 1.7 }, Gravity = 2.4, HopV = 4.2, AirTurn = 2.6, AirSteer = 0.9, JumpV = 8.0, StackPow = 0.07, StackMax = 1.65, StackCap = 3.0,
            FovTop = 13.0, FovBoost = 12.0, CamDist = 4.5,
        };

        public static readonly KartTune[] Sets = { Quick, Fast, Wild };

        /// <summary>The Godot game's race rules (only the golden tests use it: boosts, pads, slipstream and bumps as they were).</summary>
        public static readonly KartTune Old = new KartTune
        {
            Name = "OLD", Top = 13.5, PadT = 1.0, PadPow = 1.38, DraftT = 1.6, DraftBoostT = 0.9, DraftPow = 1.25, DraftFar = 12.0, DraftPull = 0.0, StartT = 1.1, StartPow = 1.35,
            BoostKick = 0.0, StackPow = 0.0, StackMax = 99.0, StackCap = 99.0, StackKeep = 0.0, BumpMax = 1e9, WaitFrom = 25.0, WaitOver = 0.0, Wait = 0.9, StickCurve = 1.2,
        };

        public static KartTune Of(int i) => Sets[Math.Clamp(i, 0, Sets.Length - 1)];
        public int Index => Math.Max(0, Array.IndexOf(Sets, this));
    }
}
