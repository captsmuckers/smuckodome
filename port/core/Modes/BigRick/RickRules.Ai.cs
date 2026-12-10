using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-07 (group B1, PHASE4 "BrRick.Ai.cs"): Rick's brain: idle, walking, facing, the attack pick and its tell.
    public static partial class RickRules
    {
        static readonly double[] CoolLo = { 3.2, 2.4, 1.6 };
        static readonly double[] CoolHi = { 4.8, 3.6, 2.6 };

        /// <summary>game.gd:767-781 _tick_idle: between courses and after the match (out cold: snores; lost: off to
        /// the party).</summary>
        public static void TickIdle(RickWorld w, double dt)
        {
            var s = w.S;
            if (s.Phase == "done" || (s.Phase == "post" && MatchDecided(s)))
            {
                if (s.Won)
                {
                    SetPose(s, "out");
                    s.SnoreT -= dt;
                    if (s.SnoreT <= 0.0)
                    {
                        s.SnoreT = 2.6;
                        PlayVoice(s, w.G, w.Ev, "snore");
                    }
                }
                else
                {
                    SetPose(s, "party");
                    Vector3 to = new Vector3((float)(Half.X + 8.0), 0, 6.0f) - s.RickPos;
                    s.RickPos += to.LimitLength(2.5 * dt);
                    s.Yaw = Math.Atan2(to.X, to.Z);
                }
                return;
            }
            SetPose(s, "idle");
        }

        /// <summary>game.gd:792-811 _tick_rick: one state at a time; every attack is tell -&gt; hit -&gt; recover.</summary>
        public static void TickRick(RickWorld w, double dt)
        {
            var s = w.S;
            s.LaughCd -= dt;
            s.StT += dt;
            PickTarget(s, w.R);
            if (s.Target != 0)
                s.MadS[s.Target] = s.MadS.Get(s.Target, 0.0) + dt;
            switch (s.St)
            {
                case "idle":
                    Idle(w, dt);
                    break;
                case "tell":
                    TellTick(w, dt);
                    break;
                case "recover":
                    if (s.StT >= (s.Atk.Rec ?? 0.7))
                        ToIdle(w);
                    break;
                case "laugh":
                    if (s.StT >= LaughT)
                        ToIdle(w);
                    break;
                default:
                    TickState(w, dt);
                    break;
            }
        }

        /// <summary>game.gd:814-827 _tick_state: the states added by MAIN COURSE and DESSERT.</summary>
        public static void TickState(RickWorld w, double dt)
        {
            switch (w.S.St)
            {
                case "lift": TickLift(w, dt); break;
                case "chew": TickChew(w, dt); break;
                case "tipped": TickTipped(w, dt); break;
                case "chug_walk":
                case "chug": TickChug(w, dt); break;
                case "finale_walk": TickFinaleWalk(w, dt); break;
                default: TickStateM4(w, dt); break;
            }
        }

        /// <summary>game.gd:830-842 _to_idle.</summary>
        public static void ToIdle(RickWorld w)
        {
            var s = w.S;
            s.Atk = new RickAtk();
            if (s.Finale)
            {
                s.St = "finale";
                s.StT = 0.0;
                SetPose(s, "finale");
                return;
            }
            s.St = "idle";
            s.StT = 0.0;
            int c = CourseI(s.RoundN);
            s.Cool = w.G.RandfRange(CoolLo[c], CoolHi[c]);
            if (s.LaughPending)
                StartLaugh(w);
        }

        /// <summary>game.gd:845-849 _set_state.</summary>
        public static void SetState(RickState s, string st, string pose = "", bool again = false)
        {
            s.St = st;
            s.StT = 0.0;
            if (pose != "")
                SetPose(s, pose, again);
        }

        /// <summary>game.gd:852-853 _face.</summary>
        public static void Face(RickState s, Vector3 pos) => s.Yaw = Math.Atan2((double)pos.X - s.RickPos.X, (double)pos.Z - s.RickPos.Z);

        /// <summary>game.gd:856-871 _idle.</summary>
        public static void Idle(RickWorld w, double dt)
        {
            var s = w.S;
            if (s.LaughPending)
            {
                StartLaugh(w);
                return;
            }
            var tp = w.Player(s.Target);
            bool moving = false;
            if (tp != null)
            {
                Vector3 to = tp.Pos - s.RickPos;
                s.Yaw = RotateToward(s.Yaw, Math.Atan2(to.X, to.Z), dt * (CourseI(s.RoundN) == 0 ? 0.9 : 1.5));
                moving = IdleMove(w, dt, tp);
            }
            SetPose(s, moving ? "walk" : "idle");
            if (!s.AttacksOn)
                return;
            s.Cool -= dt;
            if (s.Cool <= 0.0)
                ChooseAttack(w);
        }

        /// <summary>game.gd:874-892 _choose_attack, the real one (it runs _start).</summary>
        public static void ChooseAttack(RickWorld w)
        {
            string? pick = PickAttack(w.S, w.R, w.G, out var tp);
            if (pick != null)
                Start(w, pick, tp);
        }

        /// <summary>game.gd:911-931 _start: the voice line, the windup pose, the red decal.</summary>
        public static void Start(RickWorld w, string id, RickBody? tp)
        {
            var s = w.S;
            double tt = TellLen(id, s.RoundN);
            s.Atk = new RickAtk { Id = id, T = tt, Tgt = tp != null ? tp.Pid : 0, Rec = 0.8 };
            if (!s.Seen.Has(id))
            {
                s.Seen[id] = true;
                Say(w.Ev, Callout.Get(id, id.ToUpperInvariant()));
            }
            switch (id)
            {
                case "swat":
                    Face(s, tp!.Pos);
                    s.Atk.Yaw = s.Yaw;
                    SetState(s, "tell", "swat_tell", true);
                    AddDecal(s, "wedge", s.RickPos, s.Yaw, SwatR, SwatHalf, tt, w.Ev);
                    PlayVoice(s, w.G, w.Ev, "swat");
                    break;
                case "burp":
                    Face(s, tp!.Pos);
                    s.Atk.Yaw = s.Yaw;
                    SetState(s, "tell", "burp_tell", true);
                    AddDecal(s, "wedge", s.RickPos, s.Yaw, BurpR, BurpHalf, tt, w.Ev);
                    PlayVoice(s, w.G, w.Ev, "inhale");
                    break;
                default:
                    StartMore(w, id, tp, tt);
                    break;
            }
        }

        /// <summary>game.gd:934-937 _tell.</summary>
        public static void TellTick(RickWorld w, double dt)
        {
            var s = w.S;
            TellMore(w, s.Atk.Id!, dt);
            if (s.StT >= s.Atk.T!.Value)
                Hit(w, s.Atk.Id!);
        }

        /// <summary>game.gd:2701-2713 _idle_move: course 2+: stagger toward the target (hiccups). True while walking.</summary>
        public static bool IdleMove(RickWorld w, double dt, RickBody tp)
        {
            var s = w.S;
            int c = CourseI(s.RoundN);
            if (c == 0)
                return false;
            s.HicT -= dt;
            if (s.HicT <= 0.0)
            {
                s.HicT = w.G.RandfRange(5.0, 7.0);
                FxAll(w.Ev, "_c_hop", 0.7);
                PlayVoice(s, w.G, w.Ev, "hiccup");
            }
            Vector3 to = Flat3(tp.Pos - s.RickPos);
            if (to.LengthGd() < 4.5)
                return false;
            WalkTo(s, tp.Pos, WalkSpeed[c] * dt);
            return true;
        }

        /// <summary>game.gd:2716-2731 _walk_to: in the yard, off the deck, out of the grill.</summary>
        public static void WalkTo(RickState s, Vector3 goal, double step)
        {
            Vector3 to = Flat3(goal - s.RickPos);
            Vector3 np = s.RickPos + to.LimitLength(step);
            // Stay in the yard, off the deck, and out of the grill.
            np.X = (float)GdMath.Clamp(np.X, -Half.X + 3.0, Half.X - 3.0);
            np.Z = (float)GdMath.Clamp(np.Z, DeckHi.Y + 2.0, Half.Y - 3.0);
            Vector3 g = Grill;
            double hx = GrillSize.X * 0.5 + 1.6;
            double hz = GrillSize.Z * 0.5 + 1.6;
            if (Math.Abs((double)np.X - g.X) < hx && Math.Abs((double)np.Z - g.Z) < hz)
            {
                if (hx - Math.Abs((double)np.X - g.X) < hz - Math.Abs((double)np.Z - g.Z))
                    np.X = (float)(g.X + GdMath.Sign((double)np.X - g.X + 0.001) * hx);
                else
                    np.Z = (float)(g.Z + GdMath.Sign((double)np.Z - g.Z + 0.001) * hz);
            }
            np.Y = 0f;
            s.RickPos = np;
        }

        /// <summary>game.gd:1026-1030 _start_laugh (B2 in the split map; here because _idle needs it).</summary>
        public static void StartLaugh(RickWorld w)
        {
            var s = w.S;
            s.LaughPending = false;
            SetState(s, "laugh", "laugh", true);
            PlayVoice(s, w.G, w.Ev, "laugh");
            FxAll(w.Ev, "_c_jiggle", 1.0);
        }

        /// <summary>game.gd:2773-2782 _tell_more: the grab / stomp windups lean / walk in (B2 in the split map; here
        /// because _tell needs it).</summary>
        public static void TellMore(RickWorld w, string id, double dt)
        {
            var s = w.S;
            if (id == "grab")
            {
                // Lean in so the hand comes down on the shadow.
                Vector3 c = s.Atk.C!.Value;
                if (Flat(c - s.RickPos).LengthGd() > 3.5)
                    WalkTo(s, c, 3.0 * dt);
            }
            else if (id == "stomp")
            {
                Vector3 c = s.Atk.C!.Value;
                if (Flat(c - s.RickPos).LengthGd() > 3.0)
                    WalkTo(s, c, 2.5 * dt);
            }
        }

        /// <summary>@GlobalScope rotate_toward (Math::angle_difference: fmod).</summary>
        public static double RotateToward(double from, double to, double delta)
        {
            double difference = (to - from) % GdMath.TAU;
            difference = (2.0 * difference) % GdMath.TAU - difference;
            double abs = Math.Abs(difference);
            return from + GdMath.Clamp(delta, abs - Math.PI, abs) * (difference >= 0.0 ? 1.0 : -1.0);
        }
    }
}
