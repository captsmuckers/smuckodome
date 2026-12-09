using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part D (card L1-24d): what happens where the ball is: after-move checks, sensors, top lanes,
    /// bumpers, drop targets, the saucer, a held ball, the ramp. Needs parts A, B, C.
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:842-879 _after_move.</summary>
        public void AfterMove(int i)
        {
            double x = Bx[i];
            double y = By[i];
            int now = 0;
            foreach (var sd in Sensors)
            {
                double dx = x - sd[0];
                double dy = y - sd[1];
                double r = sd[2];
                if (dx * dx + dy * dy < r * r)
                    now |= 1 << (int)sd[3];
            }
            int entered = now & ~Bsen[i];
            Bsen[i] = now;
            if (entered != 0)
            {
                for (int sid = 0; sid < 12; sid++)
                {
                    if ((entered & (1 << sid)) != 0)
                    {
                        Sensor(i, sid);
                        if (Bst[i] != 1)
                            return;
                    }
                }
            }
            // a ball left on the plunger for 15 s launches itself
            if (InLane(i) && y < PlungerY + R + 0.01 && Math.Abs(Vy[i]) < 0.03 && Pull == 0.0)
            {
                Bstill[i] += DT;
                if (Bstill[i] > 15.0)
                {
                    Bstill[i] = 0.0;
                    Launch(0.7);
                }
                return;
            }
            // ball search: a ball that hasn't really moved for 4 s gets a kick
            if (!InLane(i) && Math.Abs(Vx[i]) + Math.Abs(Vy[i]) < 0.03)
            {
                Bstill[i] += DT;
                if (Bstill[i] > 4.0)
                {
                    Bstill[i] = 0.0;
                    Vx[i] = x < 0.238 ? 0.6 : -0.6;
                    Vy[i] = 0.9;
                    AddEv(E_EJECT, 1);
                }
            }
            else
                Bstill[i] = 0.0;
            if (y < -0.03 || x < -0.05 || x > W + 0.05 || y > H + 0.1)
                Drain(i);
        }

        /// <summary>:881-936 _sensor.</summary>
        public void Sensor(int i, int sid)
        {
            switch (sid)
            {
                case S_LANE0: case S_LANE1: case S_LANE2:
                    Lane(sid - S_LANE0);
                    break;
                case S_INL: case S_INR:
                    if (Vy[i] < 0.0)
                    {
                        Add(1000);
                        Bonus += 500;
                        AddEv(E_INLANE, sid - S_INL);
                    }
                    break;
                case S_OUTL: case S_OUTR:
                    if (Vy[i] < 0.0)
                    {
                        Add(5000);
                        Bonus += 500;
                        AddEv(E_OUTLANE, sid - S_OUTL);
                        Stat("outlanes");
                    }
                    break;
                case S_KICK:
                    if (KickLit && !Tilted)
                    {
                        KickLit = false;
                        KickT = 1.0;
                        Vy[i] = KickV;
                        Vx[i] = 0.05;
                        AddEv(E_KICKBACK, 0);
                        Say(M_KICKBACK, 0, 1.5);
                        Stat("kickbacks");
                    }
                    break;
                case S_ORBIT:
                    if (Vy[i] > 0.5)
                    {
                        Orbits += 1;
                        Flash[6] = 0.6;
                        Add(5000);
                        Bonus += 1000;
                        AddEv(E_ORBIT, 0);
                        Say(M_ORBIT, Orbits, 1.2);
                        Progress(2);
                        Stat("orbits");
                    }
                    break;
                case S_RAMP:
                    if (Vy[i] > RampV)
                    {
                        Bst[i] = 3;
                        Bt[i] = 0.0;
                        AddEv(E_RAMP_IN, 0);
                    }
                    else if (Vy[i] > 0.0)
                        AddEv(E_RAMP_FAIL, 0);
                    break;
                case S_SHOOT:
                    break;   // the ball is out of the shooter lane (nothing to do)
                case S_SAUCER:
                {
                    double sp = Math.Abs(Vx[i]) + Math.Abs(Vy[i]);
                    if (sp < 2.0)
                    {
                        Bst[i] = 2;
                        Bt[i] = 0.0;
                        Bx[i] = Saucer.X;
                        By[i] = Saucer.Y;
                        Vx[i] = 0.0;
                        Vy[i] = 0.0;
                        SaucerIn(i);
                    }
                    break;
                }
            }
        }

        /// <summary>:938-961 _lane.</summary>
        public void Lane(int k)
        {
            Add(2000);
            Bonus += 1000;
            AddEv(E_LANE, k);
            if (SkillT > 0.0 && k == SkillLane)
            {
                Add(50000);
                Say(M_SKILL, 0, 2.5);
                AddEv(E_SKILL, 0);
                Stat("skill");
            }
            SkillT = 0.0;
            SkillLane = -1;
            Progress(4);
            LanesBits |= 1 << k;
            if (LanesBits == 7)
            {
                LanesBits = 0;
                Add(10000);
                BonusX = Math.Min(5, BonusX + 1);
                AddEv(E_LANES, BonusX);
                Say(M_BBQ, BonusX, 2.0);
                if (!Multiball && !LockLit)
                {
                    LockLit = true;
                    Say(M_LOCK_LIT, 0, 2.0);
                }
                Stat("bbq");
            }
        }

        /// <summary>:963-971 _bumper.</summary>
        public void Bumper(int id)
        {
            Flash[id] = 0.12;
            Bumps += 1;
            Add(Mission != 0 ? 1000 : 2000);
            Bonus += 100;
            AddEv(E_BUMP, id);
            Progress(0);
            Stat("bumps");
        }

        /// <summary>:973-993 _drop.</summary>
        public void Drop(int j)
        {
            DropsBits |= 1 << j;
            Add(2500);
            Bonus += 500;
            AddEv(E_DROP, j);
            Progress(1);
            Stat("drops");
            if (DropsBits == 7)
            {
                Banks += 1;
                DropReset = 0.8;
                Add(10000 * (long)Banks);
                AddEv(E_DROP_BANK, Banks);
                if (!KickLit)
                {
                    KickLit = true;
                    Say(M_KICK_LIT, 0, 2.0);
                }
                else if (!ExtraGot && !ExtraLit && Banks >= 2)
                {
                    ExtraLit = true;
                    Say(M_EXTRA_LIT, 0, 2.0);
                }
                else
                    Say(M_BUNS, Banks, 1.5);
            }
        }

        /// <summary>:995-1033 _saucer (named SaucerIn: Saucer is the position constant).</summary>
        public void SaucerIn(int i)
        {
            Add(5000);
            Bonus += 1000;
            Flash[4] = 0.8;
            AddEv(E_SAUCER, 0);
            Stat("saucer");
            if (ExtraLit)
            {
                ExtraLit = false;
                ExtraGot = true;
                ShootAgain += 1;
                AddEv(E_EXTRA, 0);
                Say(M_EXTRA, 0, 2.5);
                Stat("extra");
            }
            if (Mission < 0 && !Multiball)
            {
                Mission = MissionSel;
                MissionN = 0;
                AddEv(E_MISSION, Mission);
                Say(M_MISSION, Mission, 2.5);
            }
            if (LockLit && !Multiball)
            {
                LockLit = false;
                Locked += 1;
                AddEv(E_LOCK, Locked);
                if (Locked >= 2)
                {
                    Locked = 0;
                    Multiball = true;
                    Jackpots = 0;
                    Ejects = 2;
                    EjectT = 1.2;
                    SaveT = MbSave;
                    Say(M_MULTIBALL, 0, 3.0);
                    AddEv(E_MULTIBALL, 0);
                    Stat("multiball");
                }
                else
                {
                    // the ball stays locked in the grill: a new one comes to the plunger
                    Bst[i] = 0;
                    Say(M_LOCKED, Locked, 2.0);
                    Serve(0.8, false);
                    SaveArmed = BallSave;
                }
            }
        }

        /// <summary>:1035-1045 _held.</summary>
        public void Held(int i)
        {
            Bt[i] += DT;
            if (Bt[i] >= SaucerHold)
            {
                Bst[i] = 1;
                Bx[i] = Saucer.X + 0.012;
                By[i] = Saucer.Y - 0.012;
                Vx[i] = 0.95 + 0.02 * (double)RandI(5);
                Vy[i] = -0.55;
                Bsen[i] = 1 << S_SAUCER;
                AddEv(E_EJECT, 0);
            }
        }

        /// <summary>:1047-1075 _on_ramp.</summary>
        public void OnRamp(int i)
        {
            Bt[i] += DT / RampT;
            if (Bt[i] >= 1.0)
            {
                Bst[i] = 1;
                Bx[i] = RampOut.X;
                By[i] = RampOut.Y;
                Vx[i] = 0.0;
                Vy[i] = -0.6;
                Bsen[i] = 0;
                Ramps += 1;
                Flash[5] = 0.8;
                Add(10000);
                Bonus += 2000;
                AddEv(E_RAMP_OUT, 0);
                Progress(3);
                Stat("ramps");
                if (Multiball)
                {
                    Jackpots += 1;
                    Add(100000 + 50000 * (long)(Jackpots - 1));
                    Flash[7] = 1.5;
                    Say(M_JACKPOT, Jackpots, 2.5);
                    AddEv(E_JACKPOT, Jackpots);
                    Stat("jackpots");
                }
                else if (!LockLit)
                {
                    LockLit = true;
                    Say(M_LOCK_LIT, 0, 2.0);
                }
                else
                    Say(M_RAMP, Ramps, 1.2);
            }
        }
    }
}
