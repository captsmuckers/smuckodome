using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part C (card L1-24c): game flow. new_game, serving, events and messages, scoring, the per-tick
    /// timers, the plunger launch, nudges/tilt, lane change, mission progress, drains, end of ball. Needs parts A, B.
    /// GDScript private names lose the underscore (_ev is AddEv: Ev is the event list).
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:370-381 new_game. levels empty/null = keep the current Prizes. rng = (seed &amp; 0x7fffffff) | 1.
        /// Resets every STATE field to a fresh sim's value first (from_array of a new sim's to_array).</summary>
        public void NewGame(long seedV, long[]? levels = null)
        {
            var keep = Prizes;
            FromArray(new PinballSim().ToArray());
            Prizes = levels != null && levels.Length > 0 ? (long[])levels.Clone() : keep;
            Rng = (seedV & 0x7fffffff) | 1;
            Phase = P_PLAY;
            BallN = 1;
            Tick = 0;
            Stats = new GdDict<string, long>();
            AddEv(E_START, 0);
            Serve(0.6, false);
            SaveArmed = BallSave;
        }

        /// <summary>:384-386 _serve.</summary>
        public void Serve(double after, bool auto)
        {
            ServeT = after;
            AutoLaunch = auto;
        }

        /// <summary>:389-401 _put_ball: the first free slot, or -1.</summary>
        public int PutBall(double x, double y, double vx0, double vy0, int st = 1)
        {
            for (int i = 0; i < MaxBalls; i++)
            {
                if (Bst[i] == 0)
                {
                    Bx[i] = x;
                    By[i] = y;
                    Vx[i] = vx0;
                    Vy[i] = vy0;
                    Bst[i] = st;
                    Bt[i] = 0.0;
                    Bsen[i] = 0;
                    Bstill[i] = 0.0;
                    return i;
                }
            }
            return -1;
        }

        /// <summary>:416-418 _ev: append (k, a) to Ev unless Quiet.</summary>
        public void AddEv(int k, int a)
        {
            if (!Quiet)
                Ev.Add((k, a));
        }

        /// <summary>:421-424 _say.</summary>
        public void Say(int m, int arg = 0, double secs = 2.0)
        {
            Msg = m;
            MsgArg = arg;
            MsgT = secs;
        }

        /// <summary>:427-434 add (prizes: the knocker when you pass a paytable level).</summary>
        public void Add(long points)
        {
            if (Tilted || Phase != P_PLAY)
                return;
            Score += points;
            while (PrizeGot < Prizes.Length && Score >= Prizes[PrizeGot])
            {
                PrizeGot += 1;
                AddEv(E_PRIZE, PrizeGot);
                Say(M_PRIZE, PrizeGot, 2.5);
            }
        }

        /// <summary>:437-438 _stat: Stats[k] += 1.</summary>
        public void Stat(string k) => Stats[k] = Stats.Get(k, 0) + 1;

        /// <summary>:508-511 _lower_flippers.</summary>
        public void LowerFlippers()
        {
            for (int s = 0; s < 2; s++)
            {
                Fa[s] = Math.Max(FlRest, Fa[s] - FlWDown * DT);
                Fw[s] = 0.0;
            }
        }

        /// <summary>:514-560 _timers.</summary>
        public void Timers()
        {
            MsgT = Math.Max(0.0, MsgT - DT);
            if (MsgT == 0.0)
                Msg = M_NONE;
            if (SaveT > 0.0 && !AnyInLane())
                SaveT = Math.Max(0.0, SaveT - DT);
            SkillT = Math.Max(0.0, SkillT - DT);
            KickT = Math.Max(0.0, KickT - DT);
            for (int k = 0; k < Flash.Length; k++)
                Flash[k] = Math.Max(0.0, Flash[k] - DT);
            if (DropReset > 0.0)
            {
                DropReset -= DT;
                if (DropReset <= 0.0)
                    DropsBits = 0;
            }
            if (ServeT > 0.0)
            {
                ServeT -= DT;
                if (ServeT <= 0.0)
                {
                    ServeT = -1.0;
                    int i = PutBall(LaneCx, PlungerY + R + 0.0005, 0.0, 0.0);
                    if (Mission < 0 && !AutoLaunch)
                    {
                        Mission = MissionSel;
                        MissionN = 0;
                        AddEv(E_MISSION, Mission);
                        Say(M_MISSION, Mission, 2.5);
                    }
                    if (AutoLaunch)
                        Launch(0.62 + 0.1 * (double)RandI(3));
                    else
                    {
                        SkillLane = RandI(3);
                        SkillT = 0.0;
                    }
                    if (i < 0)
                        ServeT = -1.0;
                }
            }
            if (Ejects > 0 && ServeT <= 0.0)
            {
                EjectT -= DT;
                if (EjectT <= 0.0)
                {
                    Ejects -= 1;
                    EjectT = 0.7;
                    int j = PutBall(Saucer.X, Saucer.Y, 0.0, 0.0, 2);
                    if (j >= 0)
                        Bt[j] = SaucerHold - 0.25;
                }
            }
            if (Phase == P_BONUS)
            {
                BonusT -= DT;
                long total = Bonus * BonusX;
                if (Tick % 5 == 0 && BonusShown < total)
                {
                    BonusShown = Math.Min(total, BonusShown + Math.Max(1, total / 20));
                    AddEv(E_BONUS_TICK, 0);
                }
                if (BonusT <= 0.0)
                    NextBall();
            }
        }

        /// <summary>:570-580 _launch.</summary>
        public void Launch(double power)
        {
            for (int i = 0; i < MaxBalls; i++)
            {
                if (InLane(i) && By[i] < PlungerY + R + 0.03)
                {
                    Vy[i] = LaunchMin + GdMath.Clamp(power, 0.0, 1.0) * (LaunchMax - LaunchMin);
                    Vx[i] = 0.0;
                    if (SaveArmed > 0.0)
                    {
                        SaveT = Math.Max(SaveT, SaveArmed);
                        SaveArmed = 0.0;
                    }
                    SkillT = SkillLane >= 0 ? 3.0 : 0.0;
                    AddEv(E_LAUNCH, (int)(power * 100.0));
                    return;
                }
            }
        }

        /// <summary>:583-602 _nudge.</summary>
        public void Nudge()
        {
            if (Tilted)
                return;
            double t = (double)Tick * DT;
            AddEv(E_NUDGE, 0);
            for (int i = 0; i < MaxBalls; i++)
            {
                if (Bst[i] == 1 && !InLane(i))
                {
                    Vy[i] += 0.32;
                    Vx[i] += Bx[i] < 0.238 ? 0.12 : -0.12;
                }
            }
            if (t - LastNudge < 1.6)
            {
                TiltWarn += 1;
                if (TiltWarn >= 2)
                {
                    Tilted = true;
                    Say(M_TILT, 0, 4.0);
                    AddEv(E_TILT, 0);
                    Stat("tilts");
                }
                else
                {
                    Say(M_DANGER, TiltWarn, 1.5);
                    AddEv(E_DANGER, TiltWarn);
                }
            }
            LastNudge = t;
        }

        /// <summary>:605-611 _lane_change.</summary>
        public void LaneChange(int s)
        {
            if (LanesBits == 0 || LanesBits == 7)
                return;
            if (s == 0)
                LanesBits = ((LanesBits >> 1) | ((LanesBits & 1) << 2)) & 7;
            else
                LanesBits = ((LanesBits << 1) | (LanesBits >> 2)) & 7;
        }

        /// <summary>:1077-1091 _progress.</summary>
        public void Progress(int m)
        {
            if (Mission != m || Tilted)
                return;
            MissionN += 1;
            if (MissionN >= Missions[m].Count)
            {
                MissionsDone += 1;
                Rank = Math.Min(Ranks.Length - 1, Rank + 1);
                Add(25000 * (long)Rank);
                Bonus += 10000;
                Mission = -1;
                MissionN = 0;
                MissionSel = (m + 1 + RandI(Missions.Length - 1)) % Missions.Length;
                Say(M_MISSION_DONE, Rank, 3.0);
                AddEv(E_MISSION_DONE, Rank);
                Stat("missions");
            }
        }

        /// <summary>:1094-1106 _drain.</summary>
        public void Drain(int i)
        {
            Bst[i] = 0;
            Bsen[i] = 0;
            if (Tilted)
            {
                AddEv(E_DRAIN, 0);
                return;
            }
            if (SaveT > 0.0)
            {
                AddEv(E_SAVE, 0);
                Say(M_SAVED, 0, 2.0);
                Serve(0.5, true);
                Stat("saves");
                return;
            }
            AddEv(E_DRAIN, 0);
        }

        /// <summary>:1109-1123 _end_check.</summary>
        public void EndCheck()
        {
            if (Phase != P_PLAY)
                return;
            int n = BallsLive();
            if (Multiball && n <= 1)
            {
                Multiball = false;
                Say(M_NONE);
            }
            if (n > 0)
                return;
            Phase = P_BONUS;
            BonusT = !Tilted && Bonus > 0 ? 2.2 : 0.8;
            BonusShown = 0;
            if (!Tilted)
                Say(M_BONUS, (int)Bonus, BonusT);
        }

        /// <summary>:1126-1157 _next_ball.</summary>
        public void NextBall()
        {
            if (!Tilted)
            {
                Score += Bonus * BonusX;
                Phase = P_PLAY;
                Add(0);
            }
            Tilted = false;
            TiltWarn = 0;
            Bonus = 0;
            BonusX = 1;
            Multiball = false;
            LanesBits = 0;
            Ejects = 0;
            if (ShootAgain > 0)
            {
                ShootAgain -= 1;
                Phase = P_PLAY;
                Say(M_SHOOT_AGAIN, 0, 2.0);
                AddEv(E_SHOOT_AGAIN, 0);
                Serve(1.0, false);
                SaveArmed = BallSave;
                return;
            }
            BallN += 1;
            if (BallN > BallsPer)
            {
                Phase = P_OVER;
                BallN = BallsPer;
                Say(M_GAME_OVER, 0, 999.0);
                AddEv(E_GAME_OVER, 0);
                return;
            }
            Phase = P_PLAY;
            Serve(1.0, false);
            SaveArmed = BallSave;
        }
    }
}
