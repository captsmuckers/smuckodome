using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;
using static SmuckoDome.Modes.Sentai.Look.SentaiLook;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Sentai.Look
{
    /// <summary>What pose_robot reads (look.gd:350-354 its dictionary d).</summary>
    public sealed class RobotPose
    {
        public double T, Walk, Lean, Fwd, FinT, Assemble = 1.0, Sup = -1.0, Bust = -1.0, Gauge;
        /// <summary>slot -> seconds since its last action (9 = long ago).</summary>
        public Dictionary<string, double> Pt = new Dictionary<string, double>();
        /// <summary>arm_l / arm_r -> 0..1 guard.</summary>
        public Dictionary<string, double> Block = new Dictionary<string, double>();
        public double PtOf(string slot) => Pt.TryGetValue(slot, out var v) ? v : 9.0;
        public double BlockOf(string slot) => Block.TryGetValue(slot, out var v) ? v : 0.0;
    }

    /// <summary>
    /// games/sentai/look.gd:228-480 (card P4-SEN-19): DAI-YARDOH, the combined robot (12 m, feet at y 0, facing -Z). Body
    /// (bobs) holds the legs (hip pivots, each with a Shin at the knee) and the hips; Torso (the waist pivot: twists into
    /// punches, leans) holds the chest, the emblem (and its BUSTER glow), the arms (shoulder pivots, each with a Fore at the
    /// elbow; the right fist grows the HEDGE-CLIPPER SABER), the head, the cannon and GOLD's SUPER pack. Every limb pivot
    /// hangs down its own -Y: a POSITIVE X rotation swings it FORWARD. The punch curve (wind, snap, follow-through, back),
    /// the guard, the EMBLEM BUSTER, the FINAL ATTACK slash, docking and the assembly fly-in are pose_robot's.
    /// </summary>
    public static class RobotRig
    {
        public static readonly string[] Slots = { "head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon" };
        public const double PunchWind = 0.42, PunchSnap = 0.09, PunchHold = 0.16, PunchBack = 0.4;
        public const double GuardUp = 0.35, GuardFore = 1.25;
        public const double FinSlash = 2.0, FinFreeze = 2.6, SuperLock = 0.7;
        public const double LimbStagger = 0.1, LimbFlight = 0.5;
        static readonly Rgba White = new Rgba(0.93f, 0.93f, 0.95f), Steel = new Rgba(0.55f, 0.58f, 0.64f), Gold = new Rgba(1.0f, 0.85f, 0.2f);

        static Rgba Col(Dictionary<string, Rgba> cols, string k, Rgba d) => cols.TryGetValue(k, out var c) ? c : d;

        /// <summary>look.gd:234-308 robot (cols: slot -> colour).</summary>
        public static Transform Build(Transform parent, Dictionary<string, Rgba> cols)
        {
            var root = Pivot(parent, Vec3.Zero, "Robot");
            var body = Pivot(root, Vec3.Zero, "Body");
            foreach (int side in new[] { -1, 1 })
            {
                var c = Col(cols, side < 0 ? "leg_l" : "leg_r", White);
                var leg = Pivot(body, new Vec3(1.1f * side, 5.2f, 0), side < 0 ? "LegL" : "LegR");
                Box(leg, new Vec3(1.5f, 2.6f, 1.6f), new Vec3(0, -1.3f, 0), c);
                Box(leg, new Vec3(1.0f, 0.8f, 0.12f), new Vec3(0, -1.3f, -0.82f), White);
                var shin = Pivot(leg, new Vec3(0, -2.65f, 0), "Shin");
                Box(shin, new Vec3(1.3f, 0.6f, 1.3f), Vec3.Zero, Steel);
                Box(shin, new Vec3(1.0f, 0.5f, 0.2f), new Vec3(0, 0.05f, -0.7f), White);
                Box(shin, new Vec3(1.6f, 2.2f, 1.7f), new Vec3(0, -1.25f, 0), c);
                Box(shin, new Vec3(1.9f, 0.7f, 2.6f), new Vec3(0, -2.2f, -0.35f), White, name: "Foot");
            }
            Box(body, new Vec3(3.6f, 1.2f, 2.0f), new Vec3(0, 5.6f, 0), Steel, name: "Hips");
            var torso = Pivot(body, new Vec3(0, 5.6f, 0), "Torso");
            Box(torso, new Vec3(4.2f, 3.0f, 2.4f), new Vec3(0, 2.1f, 0), White, name: "Chest");
            Box(torso, new Vec3(3.0f, 1.6f, 0.3f), new Vec3(0, 2.3f, -1.25f), new Rgba(0.85f, 0.15f, 0.12f));
            Sph(torso, 0.55, new Vec3(0, 2.3f, -1.45f), Gold, new Vec3(1, 1, 0.4f), default, 1.2, "Emblem");
            Sph(torso, 0.5, new Vec3(0, 2.3f, -1.5f), new Rgba(1.0f, 0.95f, 0.6f), new Vec3(1, 1, 0.4f), default, 5.0, "EmblemGlow").gameObject.SetActive(false);
            var stripes = new[] { new Rgba(0.9f, 0.1f, 0.1f), new Rgba(0.1f, 0.35f, 0.95f), new Rgba(1.0f, 0.85f, 0.1f), new Rgba(0.1f, 0.75f, 0.25f), new Rgba(1.0f, 0.45f, 0.75f) };
            for (int i = 0; i < 5; i++)
                Box(torso, new Vec3(0.62f, 0.45f, 0.12f), new Vec3(-1.3f + 0.65f * i, 0.65f, -1.26f), stripes[i]);
            foreach (int side in new[] { -1, 1 })
            {
                var c = Col(cols, side < 0 ? "arm_l" : "arm_r", White);
                var arm = Pivot(torso, new Vec3(2.75f * side, 3.0f, 0), side < 0 ? "ArmL" : "ArmR");
                Box(arm, new Vec3(1.6f, 1.4f, 1.8f), new Vec3(0.1f * side, 0.2f, 0), c);
                Box(arm, new Vec3(1.1f, 2.0f, 1.1f), new Vec3(0, -1.4f, 0), c);
                var fore = Pivot(arm, new Vec3(0, -2.5f, 0), "Fore");
                Box(fore, new Vec3(0.9f, 0.9f, 0.9f), Vec3.Zero, Steel);
                Box(fore, new Vec3(1.2f, 1.8f, 1.2f), new Vec3(0, -0.8f, 0), White);
                Box(fore, new Vec3(1.3f, 1.0f, 1.3f), new Vec3(0, -2.1f, 0), Dark(c, 0.2f), name: "Fist");
                Box(fore, new Vec3(1.32f, 0.25f, 0.5f), new Vec3(0, -2.1f, -0.45f), Gold);
            }
            var head = Pivot(torso, new Vec3(0, 3.7f, 0), "Head");
            Box(head, new Vec3(1.5f, 1.4f, 1.5f), new Vec3(0, 0.75f, 0), Col(cols, "head", new Rgba(0.9f, 0.1f, 0.1f)));
            Box(head, new Vec3(1.2f, 0.4f, 0.1f), new Vec3(0, 0.85f, -0.78f), new Rgba(0.1f, 0.1f, 0.12f), name: "Visor");
            Box(head, new Vec3(1.0f, 0.12f, 0.08f), new Vec3(0, 0.85f, -0.84f), new Rgba(0.3f, 0.9f, 1.0f), null, default, 2.0);
            foreach (int side in new[] { -1, 1 })
                Box(head, new Vec3(0.15f, 1.0f, 0.15f), new Vec3(0.3f * side, 1.65f, -0.6f), Gold, null, new Vec3(0, 0, -35 * side));
            var can = Pivot(torso, new Vec3(1.6f, 3.8f, 0.6f), "Cannon");
            var cc = Col(cols, "cannon", Steel);
            Box(can, new Vec3(0.8f, 0.8f, 1.2f), Vec3.Zero, cc);
            Cyl(can, 0.25, 0.3, 2.2, new Vec3(0, 0.15f, -1.2f), Dark(cc, 0.2f), null, new Vec3(90, 0, 0), 0.0, "Barrel");
            var saber = Pivot(torso.Find("ArmR/Fore"), new Vec3(0, -2.2f, 0), "Saber");
            Box(saber, new Vec3(0.45f, 10.0f, 0.9f), new Vec3(0, -5.3f, 0), new Rgba(0.55f, 1.0f, 0.7f), null, default, 3.0, "Blade");
            for (int k = 0; k < 6; k++)
                Box(saber, new Vec3(0.3f, 0.4f, 0.5f), new Vec3(0, -1.7f - k * 1.5f, -0.6f), new Rgba(0.85f, 0.9f, 0.95f), null, new Vec3(45, 0, 0));
            Box(saber, new Vec3(0.6f, 0.6f, 0.6f), Vec3.Zero, Gold);
            saber.gameObject.SetActive(false);
            var sup = Pivot(torso, new Vec3(0, 3.0f, 1.4f), "Super");
            var gold = new Rgba(1.0f, 0.78f, 0.22f);
            Box(sup, new Vec3(3.2f, 1.6f, 1.4f), Vec3.Zero, gold);
            foreach (int side in new[] { -1, 1 })
            {
                Cyl(sup, 0.42, 0.5, 4.6, new Vec3(1.2f * side, 1.3f, -1.4f), Dark(gold, 0.25f), null, new Vec3(70, 0, 0));
                Sph(sup, 0.32, new Vec3(1.2f * side, 2.1f, -3.5f), new Rgba(1.0f, 0.95f, 0.6f), null, default, 2.5);
                Box(sup, new Vec3(2.8f, 0.18f, 1.4f), new Vec3(2.4f * side, 0.4f, 0.4f), gold, null, new Vec3(0, 20 * side, 25 * side));
            }
            Sph(sup, 0.5, new Vec3(0, 0.3f, 0.75f), new Rgba(1.0f, 0.3f, 0.2f), new Vec3(1, 1, 0.5f), default, 2.0);
            sup.gameObject.SetActive(false);
            return root;
        }

        static double Smooth(double a, double b, double x)
        {
            if (b == a) return x < a ? 0.0 : 1.0;
            double t = GdMath.Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>look.gd:321-338 _punch_curve: [upper arm X, forearm X, torso twist share, forward lean] at t since the
        /// press, or null when idle.</summary>
        public static double[]? PunchCurve(double t)
        {
            if (t < 0.0 || t > PunchWind + PunchSnap + PunchHold + PunchBack)
                return null;
            if (t < PunchWind)
            {
                double u = Smooth(0.0, PunchWind, t);
                return new[] { Lerp(GuardUp, -0.6, u), Lerp(GuardFore, 1.8, u), -0.32 * u, 0.06 * u };
            }
            t -= PunchWind;
            if (t < PunchSnap)
            {
                double u = 1.0 - Math.Pow(1.0 - t / PunchSnap, 3.0);
                return new[] { Lerp(-0.6, 1.6, u), Lerp(1.8, 0.0, u), Lerp(-0.32, 0.38, u), Lerp(0.06, -0.16, u) };
            }
            t -= PunchSnap;
            if (t < PunchHold)
                return new[] { 1.6, 0.0, 0.38, -0.16 };
            t -= PunchHold;
            double v = Smooth(0.0, PunchBack, t);
            return new[] { Lerp(1.6, GuardUp, v), Lerp(0.0, GuardFore, v), Lerp(0.38, 0.0, v), Lerp(-0.16, 0.0, v) };
        }

        /// <summary>look.gd:350-458 pose_robot.</summary>
        public static void Pose(Transform r, RobotPose d)
        {
            double t = d.T, walk = d.Walk, finT = d.FinT, bust = d.Bust;
            var body = r.Find("Body");
            var torso = body.Find("Torso");
            double ph = t * 3.2;
            foreach (var side in new[] { "L", "R" })
            {
                double p = ph + (side == "L" ? 0.0 : Math.PI);
                var leg = body.Find("Leg" + side);
                double thigh = Math.Sin(p) * 0.42 * walk;
                double knee = -Math.Max(0.0, Math.Cos(p)) * 0.75 * walk;
                double st = d.PtOf("leg_" + side.ToLowerInvariant());
                if (st < 0.6)
                {
                    double u = Math.Sin(GdMath.Clamp(st / 0.5, 0.0, 1.0) * Math.PI);
                    thigh += 0.85 * u;
                    knee -= 1.1 * u;
                }
                SetRot(leg, thigh, 0, 0);
                SetRot(leg.Find("Shin"), knee, 0, 0);
            }
            SetPos(body, new Vec3(0, (float)((0.18 - Math.Abs(Math.Sin(ph)) * 0.36) * walk), 0));
            SetRot(body, 0, 0, d.Lean + Math.Sin(ph) * 0.04 * walk + Math.Sin(t * 1.7) * 0.02);
            double twist = 0.0;
            double leanF = -0.1 * d.Fwd;
            foreach (var side in new[] { "L", "R" })
            {
                double sg = side == "L" ? -1.0 : 1.0;
                var arm = torso.Find("Arm" + side);
                var fore = arm.Find("Fore");
                double up = GuardUp - sg * Math.Sin(ph) * 0.25 * walk;
                double fx = GuardFore;
                double spread = 0.0;
                var c = PunchCurve(d.PtOf("arm_" + side.ToLowerInvariant()));
                if (c != null)
                {
                    up = c[0];
                    fx = c[1];
                    twist += c[2] * sg;
                    leanF += c[3];
                }
                double b = d.BlockOf("arm_" + side.ToLowerInvariant());
                if (b > 0.0 && c == null)
                {
                    up = Lerp(up, 1.05, b);
                    fx = Lerp(fx, 1.95, b);
                    spread = -0.45 * b;
                }
                if (bust >= 0.0)
                {
                    double u = Smooth(0.0, 0.35, bust);
                    up = Lerp(up, 0.25, u);
                    fx = Lerp(fx, 0.35, u);
                    spread = 1.25 * u;
                }
                SetRot(arm, up, 0, spread * sg);
                SetRot(fore, fx, 0, 0);
            }
            if (bust >= 0.0)
            {
                double bu = Smooth(0.0, 0.5, bust);
                leanF += bust < 0.9 ? 0.16 * bu : -0.12;
            }
            var armR = torso.Find("ArmR");
            var saber = armR.Find("Fore/Saber");
            saber.gameObject.SetActive(finT > 0.0);
            if (finT > 0.0)
            {
                double up = Smooth(0.15, 1.5, finT);
                double down = Smooth(FinSlash - 0.4, FinFreeze, finT);
                SetRot(armR, 3.3 * up - 2.3 * down, 0, 0);
                SetRot(armR.Find("Fore"), 0, 0, 0);
                saber.localScale = new Vector3(1, (float)GdMath.Clamp(finT / 0.5, 0.05, 1.0), 1);
                twist = -0.35 * up + 0.8 * down;
                leanF = 0.1 * up - 0.3 * down;
            }
            SetRot(torso, GdMath.Clamp(leanF, -0.4, 0.3), GdMath.Clamp(twist, -0.6, 0.8), 0);
            double g = d.Gauge;
            var glow = torso.Find("EmblemGlow");
            glow.gameObject.SetActive(g >= 1.0 || bust >= 0.0);
            if (glow.gameObject.activeSelf)
            {
                double pulse = 1.0 + 0.15 * Math.Sin(t * 9.0);
                float k = (float)(bust >= 0.0 ? pulse * (1.0 + 1.6 * Smooth(0.0, 0.9, bust)) : pulse);
                glow.localScale = new Vector3(k, k, 0.4f * k);
            }
            float e = (float)(1.0 + 0.4 * g);
            torso.Find("Emblem").localScale = new Vector3(e, e, 0.4f * e);
            var sp = torso.Find("Super");
            sp.gameObject.SetActive(d.Sup >= 0.0);
            if (d.Sup >= 0.0)
            {
                double away = 1.0 - Smooth(0.0, SuperLock, d.Sup);
                SetPos(sp, new Vec3(0, 3.0f, 1.4f) + new Vec3(0, 34, 14) * (float)(away * away));
                SetRot(sp, 0, away * 3.0, 0);
            }
            double ct = d.PtOf("cannon");
            SetRot(torso.Find("Cannon"), ct < 0.35 ? 0.35 * (1.0 - Smooth(0.0, 0.35, ct)) : 0.0, 0, 0);
            double ht = d.PtOf("head");
            var head = torso.Find("Head");
            SetRot(head, ht < 0.3 ? 0.12 * (1.0 - Smooth(0.0, 0.3, ht)) : 0.0, Math.Sin(t * 0.9) * 0.08 - twist * 0.6, 0);
            double a = d.Assemble;
            SetPos(body.Find("LegL"), new Vec3(-1.1f, 5.2f, 0) + new Vec3(-14, -2, 6) * (float)LimbAway(a, 0));
            SetPos(body.Find("LegR"), new Vec3(1.1f, 5.2f, 0) + new Vec3(14, -2, 6) * (float)LimbAway(a, 1));
            SetPos(torso.Find("ArmL"), new Vec3(-2.75f, 3.0f, 0) + new Vec3(-16, 8, 0) * (float)LimbAway(a, 2));
            SetPos(armR, new Vec3(2.75f, 3.0f, 0) + new Vec3(16, 8, 0) * (float)LimbAway(a, 3));
            SetPos(head, new Vec3(0, 3.7f, 0) + new Vec3(0, 18, 0) * (float)LimbAway(a, 4));
            SetPos(torso.Find("Cannon"), new Vec3(1.6f, 3.8f, 0.6f) + new Vec3(6, 14, 8) * (float)LimbAway(a, 5));
        }

        /// <summary>look.gd:462-476 buster_beam: a gold core in two glows, out of the chest along -Z, length r.</summary>
        public static Transform BusterBeam(Transform parent, double r)
        {
            var n = Pivot(parent, Vec3.Zero, "BusterBeam");
            var w = new[] { 1.4f, 3.0f, 4.6f };
            var c = new[] { new Rgba(1.0f, 1.0f, 0.92f, 0.95f), new Rgba(1.0f, 0.85f, 0.3f, 0.55f), new Rgba(1.0f, 0.55f, 0.15f, 0.25f) };
            for (int k = 0; k < 3; k++)
                Box(n, new Vec3(w[k], w[k], (float)r), new Vec3(0, 0, (float)(-r * 0.5)), c[k], name: "Beam" + k);
            return n;
        }

        /// <summary>look.gd:466-480 _limb_away / limb_fly_at / limb_lock_at.</summary>
        public static double LimbAway(double assemble, int i) => 1.0 - GdMath.Clamp((assemble - i * LimbStagger) / LimbFlight, 0.0, 1.0);
        public static double LimbFlyAt(int i) => i * LimbStagger;
        public static double LimbLockAt(int i) => i * LimbStagger + LimbFlight;
    }
}
