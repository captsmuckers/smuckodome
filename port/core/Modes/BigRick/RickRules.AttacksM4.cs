using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-09 (group B3, PHASE4 "BrRick.AttacksM4.cs"): DESSERT's attacks: belly flop, double stomp, the cannonball
    // and its wave; the burp's blast (shared with the finale).
    public static partial class RickRules
    {
        /// <summary>game.gd:3428-3464 _start_m4.</summary>
        public static void StartM4(RickWorld w, string id, RickBody? tp, double tt)
        {
            var s = w.S;
            switch (id)
            {
                case "flop":
                {
                    Face(s, tp!.Pos);
                    s.Atk.Yaw = s.Yaw;
                    Vector3 f = RickRig.Forward(s);
                    Vector3 c = s.RickPos + f * (float)(FlopL * 0.5 + 0.8);
                    s.Atk.C = c;
                    SetState(s, "tell", "flop_tell", true);
                    AddDecal(s, "rect", c, s.Yaw, FlopW, FlopL, tt, w.Ev);
                    PlayVoice(s, w.G, w.Ev, "whoa");
                    break;
                }
                case "double":
                {
                    Face(s, tp!.Pos);
                    Vector3 c1 = Flat3(tp.Pos);
                    Vector3 c2 = c1;
                    double bd = 1e9;
                    foreach (var p in w.R.Bodies.Values())
                    {
                        if (p == tp || !Hittable(s, w.R, p.Pid) || s.Down.Has(p.Pid))
                            continue;
                        double dd = Flat(p.Pos - tp.Pos).LengthGd();
                        if (dd > 3.0 && dd < bd)
                        {
                            bd = dd;
                            c2 = Flat3(p.Pos);
                        }
                    }
                    s.Atk.C = c1;
                    s.Atk.C2 = c2;
                    SetState(s, "tell", "stomp_tell", true);
                    AddDecal(s, "circle", c1, 0.0, StompR, 0.0, tt, w.Ev);
                    if (c2 != c1)
                        AddDecal(s, "circle", c2, 0.0, StompR, 0.0, tt, w.Ev);
                    PlayVoice(s, w.G, w.Ev, "stomp");
                    break;
                }
                case "cannon":
                    s.CannonDone = true;
                    SetState(s, "cannon_run", "run");
                    PlayVoice(s, w.G, w.Ev, "cannon");
                    Say(w.Ev, Callout["cannon"], true);
                    s.Seen["cannon"] = true;
                    break;
                default:
                    ToIdle(w);
                    break;
            }
        }

        /// <summary>game.gd:3467-3480 _hit_m4.</summary>
        public static void HitM4(RickWorld w, string id)
        {
            var s = w.S;
            switch (id)
            {
                case "flop":
                {
                    Vector3 c = s.Atk.C!.Value;
                    SetState(s, "flop_lie", "flop_lie", true);
                    Sound(w.Ev, "impact_heavy", c, 2.5, 0.45);
                    Sound(w.Ev, "boom", c, 1.0, 0.5);
                    Shake(w.Ev, 0.6, c);
                    var rect = new RickDecal { K = "rect", P = c, Yaw = s.Atk.Yaw!.Value, A = FlopW - 0.8, B = FlopL - 0.8 };
                    foreach (var p in w.R.Bodies.Values())
                        if (Hittable(s, w.R, p.Pid) && p.Pos.Y < 2.2 && RickAim.InDecal(p.Pos, rect))
                            DownPlayer(s, w.R, p, w.Ev, "flop");
                    break;
                }
                case "double":
                    StompAt(w, s.Atk.C!.Value);
                    if (s.Atk.C2!.Value != s.Atk.C!.Value)
                        StompAt(w, s.Atk.C2!.Value);
                    break;
            }
        }

        /// <summary>game.gd:3483-3515 _tick_state_m4.</summary>
        public static void TickStateM4(RickWorld w, double dt)
        {
            var s = w.S;
            switch (s.St)
            {
                case "flop_lie":
                    if (s.StT >= FlopLie)
                    {
                        SetState(s, "recover", "idle");
                        s.Atk = new RickAtk { Rec = 1.2 };
                    }
                    break;
                case "cannon_run":
                {
                    Vector3 edge = Pool + Flat3(s.RickPos - Pool).Normalized() * (float)(PoolR + 3.0);
                    Face(s, Pool);
                    WalkFree(s, edge, 6.0 * dt);
                    if (Flat(s.RickPos - edge).LengthGd() < 0.4 || s.StT > 6.0)
                    {
                        s.Atk = new RickAtk { From = s.RickPos };
                        SetState(s, "cannon_air", "cannon_air", true);
                        AddDecal(s, "circle", Pool, 0.0, PoolR + 0.5, 0.0, CannonAir, w.Ev);
                    }
                    break;
                }
                case "cannon_air":
                {
                    double k = GdMath.Clamp(s.StT / CannonAir, 0.0, 1.0);
                    Vector3 from = s.Atk.From!.Value;
                    Vector3 p = from.Lerp(Pool, k);
                    p.Y = (float)(7.0 * 4.0 * k * (1.0 - k));
                    s.RickPos = p;
                    if (k >= 1.0)
                    {
                        s.RickPos = Pool;
                        Splashdown(w);
                    }
                    break;
                }
                case "pool_sit":
                    WaveTick(w);
                    if (s.StT >= PoolSit)
                    {
                        s.RickPos = Pool + new Vector3(0, 0, (float)-(PoolR + 2.5));
                        ToIdle(w);
                    }
                    break;
                case "finale":
                    TickFinale(w, dt);
                    break;
                default:
                    ToIdle(w);
                    break;
            }
        }

        /// <summary>game.gd:3518-3522 _walk_free.</summary>
        public static void WalkFree(RickState s, Vector3 goal, double step)
        {
            Vector3 to = Flat3(goal - s.RickPos);
            Vector3 np = s.RickPos + to.LimitLength(step);
            np.Y = 0f;
            s.RickPos = np;
        }

        /// <summary>game.gd:3525-3533 _splashdown.</summary>
        public static void Splashdown(RickWorld w)
        {
            var s = w.S;
            SetState(s, "pool_sit", "pool_sit", true);
            Gfx(w.Ev, "splash", Pool + GdVec.Up, 4.0);
            Sound(w.Ev, "splash", Pool, 2.5, 0.6);
            Sound(w.Ev, "boom", Pool, 1.5, 0.7);
            Shake(w.Ev, 0.5, Pool);
            s.Wave = new RickWave { R = PoolR };
            AddDecal(s, "ring", Pool, 0.0, PoolR, WaveSpeed, WaveMax / WaveSpeed, w.Ev);
        }

        /// <summary>game.gd:3536-3557 _wave_tick.</summary>
        public static void WaveTick(RickWorld w)
        {
            var s = w.S;
            if (s.Wave == null)
                return;
            double r0 = s.Wave.R;
            s.Wave.R = PoolR + WaveSpeed * s.StT;
            double r = s.Wave.R;
            if (r > WaveMax)
            {
                s.Wave = null;
                return;
            }
            foreach (var p in w.R.Bodies.Values())
            {
                if (!Hittable(s, w.R, p.Pid) || s.Wave.Hit.Has(p.Pid))
                    continue;
                double d = Flat(p.Pos - Pool).LengthGd();
                if (d > r0 && d <= r)   // the crest passes you this tick
                {
                    s.Wave.Hit[p.Pid] = true;
                    if (p.Pos.Y < WaveH + 0.45 && !s.Down.Has(p.Pid))
                    {
                        DownPlayer(s, w.R, p, w.Ev, "wave");
                        p.Vel = Flat3(p.Pos - Pool).Normalized() * 5.0f + GdVec.Up * 2.0f;
                    }
                }
            }
        }

        /// <summary>game.gd:3655-3678 _burp_blast.</summary>
        public static void BurpBlast(RickWorld w)
        {
            var s = w.S;
            Sound(w.Ev, "steam", RickRig.Head(s), 2.0, 0.35);
            PlayVoice(s, w.G, w.Ev, "burp");
            Gfx(w.Ev, "steam", MouthPos(s), 2.0);
            BurpPush(w);
        }
    }
}
