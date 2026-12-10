using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-04 (group A2, PHASE4 "BrRules.Food.cs"): thrown food: the mouth, boops, friendly fire, aim assist.
    public static partial class RickRules
    {
        /// <summary>game.gd:1122-1128 _push_rick: his body shows the server's yaw / pose / restart (the rent prop's
        /// transform and flags are engine side: yaw, pose id | (restart &amp; 7) &lt;&lt; 5).</summary>
        public static void PushRick(RickState s)
        {
            s.RigYaw = (float)s.Yaw;
            s.RigPose = s.Pose;
            s.RigRestart = s.Restart;
        }

        /// <summary>game.gd:1217-1265 _tick_food: every loose food: held, thrown (assist), in the mouth, a boop, a friend
        /// hit, landed.</summary>
        public static void TickFood(RickWorld w, double dt)
        {
            var s = w.S;
            s.FoodMax = Math.Max(s.FoodMax, s.Food.Count);
            Vector3 m = MouthPos(s);
            Vector3 head = RickRig.Head(s);
            double mr = MouthRadius(s);
            foreach (int id in s.Food.Keys())
            {
                var e = s.Ents.Get(id, null!);
                if (e == null)
                {
                    s.Food.Remove(id);
                    s.FoodOrder.Remove(id);
                    continue;
                }
                var st = s.Food[id];
                Vector3 pos = e.Pos;
                if (e.Grabbers > 0)
                {
                    st.Held = true;
                    st.Fly = false;
                    st.Flip = false;
                    st.By = e.LastToucher;
                    st.Prev = pos;
                    continue;
                }
                if (st.Held)
                {
                    st.Held = false;
                    if (e.Vel.LengthGd() > 3.0)
                    {
                        st.Fly = true;
                        st.Boop = false;
                        st.By = e.LastToucher;
                        st.P0 = pos;
                        st.T0 = s.Now;
                        st.Air = Airborne(w, st.By);
                        if (s.AssistOn)
                        {
                            var nv = AssistVel(e.Pos, e.Vel, m, AssistR);
                            if (nv != null)
                            {
                                e.Vel = nv.Value;
                                e.LastV = nv.Value;
                            }
                        }
                    }
                }
                if (st.Fly)
                {
                    Vector3 a = st.Prev;
                    if (st.Flip)
                        FlipBonk(w, a, pos);
                    else if (SegDist(a, pos, m) < mr)
                    {
                        Eat(w, e, st, m);
                        continue;
                    }
                    else if (!st.FF && HitsFriend(w, st.By, a, pos))
                    {
                        st.FF = true;
                        s.Friendly[st.By] = s.Friendly.Get(st.By, 0) + 1;
                    }
                    else if (!st.Boop && (SegDist(a, pos, head) < HeadR || NearBody(s, pos)))
                    {
                        st.Boop = true;
                        BoopHit(w, st.By, pos);
                    }
                    Vector3 lv = e.Vel;
                    if ((lv.LengthGd() < 2.0 && pos.Y < 1.5) || (pos.Y < 0.5 && lv.Y > -1.0) || s.Now - (st.T0 ?? s.Now) > 4.0)
                    {
                        st.Fly = false;
                        st.Flip = false;
                    }
                }
                st.Prev = pos;
            }
        }

        /// <summary>game.gd:1268-1274 _hits_friend.</summary>
        public static bool HitsFriend(RickWorld w, int by, Vector3 a, Vector3 b)
        {
            if (by == 0)
                return false;
            foreach (var p in w.R.Bodies.Values())
                if (p.Pid != by && SegDist(a, b, p.Pos + GdVec.Up * 0.2f) < 0.6)
                    return true;
            return false;
        }

        /// <summary>game.gd:1277-1279 _near_body: by his belly.</summary>
        public static bool NearBody(RickState s, Vector3 pos) => Flat(pos - s.RickPos).LengthGd() < 2.3 && pos.Y < 5.2;

        /// <summary>game.gd:1282-1284 _airborne: up in the air off the trampoline.</summary>
        public static bool Airborne(RickWorld w, int pid)
        {
            var p = w.Player(pid);
            return p != null && p.Pos.Y > 2.6 && w.S.Now - w.S.TrampT.Get(pid, -99.0) < 2.0;
        }

        /// <summary>game.gd:1288-1310 _assist: if a throw from p0 at v passes within radius of the mouth m, the velocity
        /// bent toward it (lerp ASSIST_K); null when it does not.</summary>
        public static Vector3? AssistVel(Vector3 p0, Vector3 v, Vector3 m, double radius)
        {
            double bestT = -1.0;
            double bestD = 1e9;
            double t = 0.0;
            Vector3 q = p0;
            Vector3 qv = v;
            while (t < 2.6)
            {
                t += 0.02;
                Step(ref q, ref qv);
                double d = q.DistanceTo(m);
                if (d < bestD)
                {
                    bestD = d;
                    bestT = t;
                }
            }
            if (bestT < 0.1 || bestD > radius)
                return null;
            float bt = (float)bestT;
            Vector3 want = (m - p0 - new Vector3(0, -4.9f, 0) * bt * bt) / bt;
            for (int it = 0; it < 3; it++)   // correct for air drag (it used to fall about a metre short at 8 m)
                want += (m - Fly(p0, want, bestT)) / bt;
            return v.Lerp(want, AssistK);
        }

        /// <summary>game.gd:1313-1320 _flip_bonk: grill food coming down on heads.</summary>
        public static void FlipBonk(RickWorld w, Vector3 a, Vector3 b)
        {
            if (b.Y > a.Y)
                return;
            foreach (var p in w.R.Bodies.Values())
            {
                Vector3 h = p.Pos + GdVec.Up * 0.8f;
                if (SegDist(a, b, h) < 0.55 && p.Knocked <= 0.0)
                {
                    Knock(p, 0.4, w.Ev);
                    Gfx(w.Ev, "poof", h, 0.4);
                }
            }
        }

        /// <summary>game.gd:1323-1344 _eat: in the mouth.</summary>
        public static void Eat(RickWorld w, RickEnt e, RickFoodState st, Vector3 m)
        {
            var s = w.S;
            string kind = st.K;
            int by = st.By;
            double dmg = Food[kind].Dmg * (Wide(s) ? 2.0 : 1.0);
            double dist = Flat(m - (st.P0 ?? m)).LengthGd();
            Damage(s, by, dmg, w.Ev);
            s.MouthHits[by] = s.MouthHits.Get(by, 0) + 1;
            if (dist > s.LongShot.Get(by, 0.0))
                s.LongShot[by] = dist;
            if (st.Air)
                s.Hero[by] = s.Hero.Get(by, 0) + 1;
            if (s.St == "lift")
            {
                s.Hold!.Hits = RescueHits;
                s.Rescuers[by] = true;
            }
            else if (s.St == "chug")
                EndChug(w, true);
            Gfx(w.Ev, "splat", m, 1.0);
            PlayVoice(s, w.G, w.Ev, "gulp", m);
            FxAll(w.Ev, "_c_jiggle", 0.6);
            s.LabMouthHit?.Invoke("mouth");
            DropFood(s, e.Eid, w.Ev);
        }

        /// <summary>game.gd:1347-1359 _boop: a hit on his head or belly.</summary>
        public static void BoopHit(RickWorld w, int by, Vector3 pos)
        {
            var s = w.S;
            Damage(s, by, Boop, w.Ev);
            AggroAdd(s, by, AggroBoop);
            bool face = pos.DistanceTo(RickRig.Head(s)) < HeadR + 0.5;   // a face hit, not his legs (he leans in now)
            if (s.St == "lift" && face)
            {
                s.Hold!.Hits = s.Hold.Hits + 1;
                s.Rescuers[by] = true;
            }
            else if (s.St == "chug" && face)
                EndChug(w, true);
            Gfx(w.Ev, "splat", pos, 0.6);
            Sound(w.Ev, "impact_light", pos, 1.0, 0.6);
            s.LabMouthHit?.Invoke("boop");
        }
    }
}
