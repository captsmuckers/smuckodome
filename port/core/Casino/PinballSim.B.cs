using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part B (card L1-24b): small queries on the state, the display text and the playfield lamps.
    /// Needs part A (fields, Fmt).
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:1219 LAMP_COLS.</summary>
        public static readonly Rgba[] LampCols = { new Rgba(1.0f, 0.25f, 0.2f), new Rgba(1.0f, 0.75f, 0.15f), new Rgba(0.3f, 0.9f, 1.0f),
            new Rgba(0.45f, 1.0f, 0.35f), new Rgba(1.0f, 0.45f, 0.95f), new Rgba(1, 1, 1) };

        /// <summary>:1220-1233 LAMPS rows [name, x, y, colour index]. b0-b2 and grill take their x/y from the Vector2
        /// constants (float32 values widened to double, exactly as GDScript stores them).</summary>
        public static readonly (string Name, double X, double Y, int Col)[] Lamps =
        {
            ("lane0", 0.15, 0.965, 1), ("lane1", 0.238, 0.965, 1), ("lane2", 0.326, 0.965, 1),
            ("drop0", 0.2, 0.47, 0), ("drop1", 0.238, 0.47, 0), ("drop2", 0.276, 0.47, 0),
            ("kick", 0.0275, 0.15, 3), ("inl", 0.0625, 0.24, 2), ("inr", 0.4135, 0.24, 2), ("outl", 0.0275, 0.2, 0), ("outr", 0.4485, 0.2, 0),
            ("lock", 0.135, 0.565, 2), ("extra", 0.15, 0.6, 1), ("mission", 0.123, 0.535, 4),
            ("ramp", 0.395, 0.62, 3), ("jackpot", 0.395, 0.585, 0), ("orbit", 0.0425, 0.5, 3),
            ("x2", 0.19, 0.39, 1), ("x3", 0.214, 0.405, 1), ("x4", 0.262, 0.405, 1), ("x5", 0.286, 0.39, 1),
            ("m0", 0.17, 0.33, 4), ("m1", 0.204, 0.355, 4), ("m2", 0.238, 0.363, 4), ("m3", 0.272, 0.355, 4), ("m4", 0.306, 0.33, 4),
            ("r0", 0.193, 0.26, 2), ("r1", 0.208, 0.278, 2), ("r2", 0.223, 0.29, 2), ("r3", 0.238, 0.294, 2), ("r4", 0.253, 0.29, 2), ("r5", 0.268, 0.278, 2),
            ("again", 0.238, 0.085, 0), ("save", 0.238, 0.115, 3),
            ("b0", Bumpers[0].X, Bumpers[0].Y, 0), ("b1", Bumpers[1].X, Bumpers[1].Y, 0), ("b2", Bumpers[2].X, Bumpers[2].Y, 0),
            ("sl", 0.105, 0.255, 5), ("sr", 0.371, 0.255, 5), ("grill", Saucer.X, Saucer.Y, 1),
            ("arrow_c", 0.238, 0.56, 1), ("arrow_l", 0.06, 0.44, 3), ("arrow_r", 0.395, 0.53, 3),
        };

        /// <summary>:404-409 balls_live.</summary>
        public int BallsLive()
        {
            int n = 0;
            for (int i = 0; i < MaxBalls; i++)
                if (Bst[i] != 0)
                    n += 1;
            return n + Ejects + (ServeT > 0.0 ? 1 : 0);
        }

        /// <summary>:412-413 in_lane.</summary>
        public bool InLane(int i) => Bst[i] == 1 && Bx[i] > LaneX0 && By[i] < 0.8;

        /// <summary>:563-567 _any_in_lane.</summary>
        public bool AnyInLane()
        {
            for (int i = 0; i < MaxBalls; i++)
                if (InLane(i))
                    return true;
            return false;
        }

        /// <summary>:1160-1174 display_text (the score display: two lines joined by "\n").</summary>
        public string DisplayText()
        {
            string sc = Fmt(Score);
            if (Phase == P_IDLE)
                return "MOONSHINE\nRUN";
            if (Phase == P_OVER)
                return GdFormat.F("GAME OVER\n%s", sc);
            if (Msg != M_NONE)
            {
                string t = MsgLine();
                if (t != "")
                    return t;
            }
            if (Phase == P_BONUS)
                return GdFormat.F("BONUS %s\nX%d", Fmt(BonusShown), (long)BonusX);
            if (Mission >= 0)
                return GdFormat.F("%s\n%s %d/%d", sc, Missions[Mission].What, (long)MissionN, (long)Missions[Mission].Count);
            return GdFormat.F("%s\nBALL %d", sc, (long)BallN);
        }

        /// <summary>:1177-1201 msg_line.</summary>
        public string MsgLine()
        {
            switch (Msg)
            {
                case M_SKILL: return "SKILL SHOT\n50,000";
                case M_JACKPOT: return GdFormat.F("JACKPOT!\n%s", Fmt(100000 + 50000 * (long)(MsgArg - 1)));
                case M_MULTIBALL: return "MULTIBALL!\nSHOOT THE RAMP";
                case M_SAVED: return "BALL SAVED\nDON'T MOVE";
                case M_EXTRA: return "EXTRA BALL!\nSHOOT AGAIN";
                case M_EXTRA_LIT: return "EXTRA BALL\nIS LIT";
                case M_BBQ: return GdFormat.F("R-Y-E!\nBONUS X%d", (long)MsgArg);
                case M_KICK_LIT: return "KICKBACK\nIS LIT";
                case M_KICKBACK: return "KICKBACK!";
                case M_LOCK_LIT: return "LOCK IS LIT\nSHOOT THE STILL";
                case M_LOCKED: return GdFormat.F("BALL %d\nLOCKED", (long)MsgArg);
                case M_MISSION: return GdFormat.F("MISSION\n%s", Missions[MsgArg].Name);
                case M_MISSION_DONE: return GdFormat.F("MISSION DONE!\n%s", Ranks[MsgArg]);
                case M_DANGER: return "DANGER\n" + new string('!', Math.Max(0, MsgArg));
                case M_TILT: return "TILT";
                case M_PRIZE: return MsgArg == 1 ? "REPLAY!" : GdFormat.F("PRIZE %d!", (long)MsgArg);
                case M_RAMP: return GdFormat.F("RIDGE RAMP\n%d", (long)MsgArg);
                case M_ORBIT: return GdFormat.F("ORBIT\n%d", (long)MsgArg);
                case M_SHOOT_AGAIN: return "SHOOT AGAIN";
                case M_BONUS: return GdFormat.F("BONUS %s\nX%d", Fmt(BonusShown), (long)BonusX);
                case M_GAME_OVER: return GdFormat.F("GAME OVER\n%s", Fmt(Score));
                case M_BUNS: return GdFormat.F("TRUCK LOADED\nX%d", (long)MsgArg);
            }
            return "";
        }

        /// <summary>:1236-1301 lamp_on(i): lit this tick (chases and flashes from the tick count).</summary>
        public bool LampOn(int i)
        {
            string nm = Lamps[i].Name;
            bool blink = (Tick / 8) % 2 == 0;
            bool fast = (Tick / 4) % 2 == 0;
            if (Phase == P_IDLE || Phase == P_OVER)
            {
                double y = Lamps[i].Y;
                long wave = (long)(y * 20.0);
                return (Tick / 3 + 60 - wave) % 12 < 4;
            }
            if (Tilted)
                return false;
            switch (nm)
            {
                case "lane0": case "lane1": case "lane2":
                {
                    int k = int.Parse(nm.Substring(4));
                    if (SkillLane == k && (SkillT > 0.0 || AnyInLane()))
                        return fast;
                    return (LanesBits & (1 << k)) != 0;
                }
                case "drop0": case "drop1": case "drop2":
                    return (DropsBits & (1 << int.Parse(nm.Substring(4)))) != 0 || (DropReset > 0.0 && fast);
                case "kick":
                    return KickLit || (KickT > 0.0 && fast);
                case "inl": case "inr":
                    return blink && Multiball;
                case "outl":
                    return KickLit;
                case "outr":
                    return false;
                case "lock":
                    return LockLit && blink || Locked > 0 && !LockLit;
                case "extra":
                    return ExtraLit && fast;
                case "mission":
                    return Mission < 0 && !Multiball && blink;
                case "ramp":
                    return (Multiball && fast) || Flash[5] > 0.0 || (Mission == 3 && blink);
                case "jackpot":
                    return Multiball && blink || Flash[7] > 0.0 && fast;
                case "orbit":
                    return Flash[6] > 0.0 && fast || (Mission == 2 && blink);
                case "x2": case "x3": case "x4": case "x5":
                    return BonusX >= int.Parse(nm.Substring(1));
                case "m0": case "m1": case "m2": case "m3": case "m4":
                {
                    int k = int.Parse(nm.Substring(1));
                    if (Mission == k)
                        return blink;
                    return Mission < 0 && MissionSel == k;
                }
                case "r0": case "r1": case "r2": case "r3": case "r4": case "r5":
                    return Rank > int.Parse(nm.Substring(1));
                case "again":
                    return ShootAgain > 0;
                case "save":
                    return (SaveT > 0.0 || SaveArmed > 0.0 && AnyInLane()) && blink;
                case "b0": case "b1": case "b2":
                    return Flash[int.Parse(nm.Substring(1))] > 0.0 || (Mission == 0 && blink);
                case "sl": case "sr":
                    return Flash[3] > 0.0;
                case "grill":
                    return Flash[4] > 0.0 && fast || ((LockLit || ExtraLit || Mission < 0 && !Multiball) && blink);
                case "arrow_c":
                    return (LockLit || ExtraLit) && fast;
                case "arrow_l":
                    return Mission == 2 && fast;
                case "arrow_r":
                    return (Multiball || Mission == 3) && fast;
            }
            return false;
        }

        /// <summary>:1304-1310 lamp_bits: every lamp as bits, (LAMPS.size() + 7) / 8 bytes.</summary>
        public byte[] LampBits()
        {
            var output = new byte[(Lamps.Length + 7) / 8];
            for (int i = 0; i < Lamps.Length; i++)
                if (LampOn(i))
                    output[i / 8] |= (byte)(1 << (i % 8));
            return output;
        }
    }
}
