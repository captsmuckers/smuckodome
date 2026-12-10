using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-08 (group B2, PHASE4 "BrRick.Attacks.cs"): the base and MAIN COURSE attacks: swat, burp, stomp, grab
    // (its hit). (_start_laugh and _tell_more are in RickRules.Ai.cs: the brain needs them.)
    public static partial class RickRules
    {
        /// <summary>game.gd:940-980 _hit.</summary>
        public static void Hit(RickWorld w, string id)
        {
            var s = w.S;
            SetState(s, "recover");
            switch (id)
            {
                case "swat":
                {
                    SetPose(s, "swat");
                    Sound(w.Ev, "impact_heavy", s.RickPos + RickRig.Forward(s) * 4.0f + GdVec.Up, 1.2, 0.8);
                    foreach (var p in w.R.Bodies.Values())
                    {
                        if (!Hittable(s, w.R, p.Pid))
                            continue;
                        if (InWedge(p.Pos, s.RickPos, s.Atk.Yaw!.Value, SwatR + 0.4, SwatHalf) && p.Pos.Y < 5.0 && !GrillCover(s, p.Pos))
                        {
                            Vector2 o = Flat(p.Pos - s.RickPos).Normalized();
                            Knock(p, 2.0, w.Ev);
                            p.Vel = new Vector3(o.X, 0, o.Y) * 9.0f + GdVec.Up * 5.0f;
                            HitPlayer(w, p, "swat");
                        }
                    }
                    break;
                }
                case "burp":
                {
                    SetPose(s, "burp");
                    s.Atk.Rec = 0.6;
                    Sound(w.Ev, "steam", RickRig.Head(s), 2.0, 0.35);
                    PlayVoice(s, w.G, w.Ev, "burp");
                    Gfx(w.Ev, "steam", MouthPos(s), 2.0);
                    BurpPush(w);
                    break;
                }
                default:
                    HitMore(w, id);
                    break;
            }
        }

        /// <summary>game.gd:965-980 (and 3660-3678): the burp's push on players in the cone and the food flying in it
        /// coming straight back.</summary>
        static void BurpPush(RickWorld w)
        {
            var s = w.S;
            double yaw = s.Atk.Yaw!.Value;
            foreach (var p in w.R.Bodies.Values())
            {
                if (!Hittable(s, w.R, p.Pid))
                    continue;
                if (InWedge(p.Pos, s.RickPos, yaw, BurpR, BurpHalf))
                {
                    Vector2 o = Flat(p.Pos - s.RickPos).Normalized();
                    Knock(p, 0.35, w.Ev);
                    p.Vel = new Vector3(o.X, 0, o.Y) * 10.0f + GdVec.Up * 2.0f;
                    HitPlayer(w, p, "burp");
                }
            }
            // Food flying in the cone comes straight back at you.
            foreach (var kv in s.Food)
            {
                var st = kv.Value;
                var e = s.Ents.Get(kv.Key, null!);
                if (e == null || !st.Fly || st.Flip)
                    continue;
                if (InWedge(e.Pos, s.RickPos, yaw, BurpR + 2.0, BurpHalf + 10.0))
                {
                    e.Vel = -e.Vel * 0.9f + GdVec.Up * 3.0f;
                    e.LastV = e.Vel;
                    st.Flip = true;
                    s.Burped[st.By] = s.Burped.Get(st.By, 0) + 1;
                }
            }
        }

        /// <summary>game.gd:998-1010 _grill_cover: the grill is between you and him (and you're not up high).</summary>
        public static bool GrillCover(RickState s, Vector3 pos)
        {
            if (pos.Y > 2.2)
                return false;
            Vector2 a = Flat(s.RickPos);
            Vector2 b = Flat(pos);
            Vector2 lo = Flat(Grill) - new Vector2(GrillSize.X, GrillSize.Z) * 0.5f - new Vector2(0.2f, 0.2f);
            Vector2 hi = Flat(Grill) + new Vector2(GrillSize.X, GrillSize.Z) * 0.5f + new Vector2(0.2f, 0.2f);
            for (int k = 0; k < 13; k++)
            {
                Vector2 q = a.Lerp(b, 0.3 + 0.7 * k / 12.0);
                if (q.X > lo.X && q.X < hi.X && q.Y > lo.Y && q.Y < hi.Y)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:1013-1016 _hit_player (LabTellHit: the boss_tells lab).</summary>
        public static void HitPlayer(RickWorld w, RickBody p, string how)
        {
            w.S.LabTellHit?.Invoke(p.Pid, how);
            MaybeLaugh(w.S);
        }

        /// <summary>game.gd:2747-2770 _start_more: stomp, grab, chug.</summary>
        public static void StartMore(RickWorld w, string id, RickBody? tp, double tt)
        {
            var s = w.S;
            switch (id)
            {
                case "stomp":
                case "grab":
                {
                    bool stomp = id == "stomp";
                    Face(s, tp!.Pos);
                    Vector3 c = Flat3(tp.Pos);
                    s.Atk.C = c;
                    SetState(s, "tell", stomp ? "stomp_tell" : "grab_tell", true);
                    AddDecal(s, stomp ? "circle" : "hand", c, 0.0, stomp ? StompR : GrabR, 0.0, tt, w.Ev);
                    PlayVoice(s, w.G, w.Ev, stomp ? "stomp" : "grab");
                    break;
                }
                case "chug":
                    SetState(s, "chug_walk", "walk");
                    s.Atk.Keg = NearestKeg(s);
                    if (!s.Seen.Has("chug"))
                    {
                        s.Seen["chug"] = true;
                        Say(w.Ev, Callout["chug"]);
                    }
                    break;
                default:
                    StartM4(w, id, tp, tt);
                    break;
            }
        }

        /// <summary>game.gd:2785-2806 _hit_more.</summary>
        public static void HitMore(RickWorld w, string id)
        {
            var s = w.S;
            switch (id)
            {
                case "stomp":
                    StompAt(w, s.Atk.C!.Value);
                    break;
                case "grab":
                {
                    Vector3 c = s.Atk.C!.Value;
                    RickBody? best = null;
                    double bd = GrabR + 0.5;
                    foreach (var p in w.R.Bodies.Values())
                    {
                        if (!Hittable(s, w.R, p.Pid) || s.Down.Has(p.Pid) || p.Pos.Y > 2.6)
                            continue;
                        double d = Flat(p.Pos - c).LengthGd();
                        if (d < bd)
                        {
                            bd = d;
                            best = p;
                        }
                    }
                    if (best != null)
                        GrabPlayer(w, best);
                    else
                    {
                        SetState(s, "recover", "idle");
                        s.Atk.Rec = 0.5;
                    }
                    break;
                }
                default:
                    HitM4(w, id);
                    break;
            }
        }

        /// <summary>game.gd:2809-2826 _stomp_at.</summary>
        public static void StompAt(RickWorld w, Vector3 c)
        {
            var s = w.S;
            SetPose(s, "stomp");
            PlayVoice(s, w.G, w.Ev, "thud", c + GdVec.Up * 0.5f);
            Shake(w.Ev, 0.35, c);
            Gfx(w.Ev, "poof", c + GdVec.Up * 0.3f, 1.5);
            foreach (var p in w.R.Bodies.Values())
            {
                if (!Hittable(s, w.R, p.Pid))
                    continue;
                Vector2 off = Flat(p.Pos - c);
                double d = off.LengthGd();
                if (d < StompR + 0.3 && p.Pos.Y < c.Y + 2.0)
                    DownPlayer(s, w.R, p, w.Ev, "stomp");
                else if (d < 5.0 && p.Pos.Y < c.Y + 2.0)
                {
                    Vector2 dir = d > 0.05 ? off.Normalized() : new Vector2(1, 0);
                    Knock(p, 0.3, w.Ev);
                    p.Vel = new Vector3(dir.X, 0, dir.Y) * 4.0f + GdVec.Up * 1.5f;
                }
            }
        }
    }
}
