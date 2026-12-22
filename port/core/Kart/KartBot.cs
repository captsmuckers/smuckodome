using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>What the CPU driver decided this tick (kart_race.gd r.inp: steer, thr, drift, drift_p).</summary>
    public struct KartBotInput
    {
        public double Steer, Thr;
        public bool Drift, DriftP;
    }

    /// <summary>
    /// P4-KART-08, the CPU driver (kart_race.gd:1773-2032): which shortcuts to take this lap and the route (_reroll),
    /// following it with a look-ahead point, the lane, steering round obstacles, the drift (into any corner that
    /// turns hard, the stick bending it along the line, let go on the way out), a trick off every ramp, lifting when knocked sideways, stopping
    /// while spinning or held (closed garage doors); the items are KartBot.Items.cs's. Skill (bot_brain.gd) shows
    /// in live races: sharp drivers know the shortcuts, and drift more. 2026-12-21: made for the new handling (KartHandling), no longer Godot's. Physics, the kart and the item itself are Unity's.
    /// </summary>
    public partial class KartRace
    {
        public const int ItemBtn = 4 | 8;
        /// <summary>--kart-bot-skill: skill shows in labs too (_bot_vary).</summary>
        public bool BotSkillArg;
        /// <summary>Other solid things on the road (their XZ and size), for the CPUs to steer round.</summary>
        public List<(Vector2 C, double R)> Avoid = new List<(Vector2, double)>();

        /// <summary>:1778-1779 _bot_vary: skill shows in live races; labs keep the tuned CPUs unless --kart-bot-skill.</summary>
        public bool BotVary() => H.Lab == "" || BotSkillArg;

        /// <summary>:1782-1785 _bot_sk (cached per racer).</summary>
        public double BotSk(KartRacer r)
        {
            if (r.Sk == null)
                r.Sk = BotVary() ? H.BotSkill(r.Pid) : 0.75;
            return r.Sk.Value;
        }

        /// <summary>:1796-1829 _reroll: decide again (each lap) which shortcuts to take, and build the route.</summary>
        public void Reroll(KartRacer r, GodotGlobalRandom g, bool mainOnly = false)
        {
            var take = new List<bool>();
            for (int k = 0; k < T.Shortcuts.Count; k++)
            {
                double pr = T.Shortcuts[k].Bot;
                if (r.LabSc != null)
                    pr = r.LabSc.Value && pr > 0.0 ? 1.0 : 0.0;
                if (mainOnly)
                    pr = 0.0;
                else if (r.LabSc == null && BotVary())
                    pr = Math.Min(1.0, pr * GdMath.Lerp(0.4, 1.4, BotSk(r)));   // sharp drivers know the shortcuts
                take.Add(g.Randf() < pr);
            }
            r.ScTake = take;
            var o = new List<Vector2>();
            var narrow = new List<bool>();
            int i = 0;
            int n = T.Wp.Count;
            while (i < n)
            {
                o.Add(T.Wp[i]);
                narrow.Add(false);
                bool took = false;
                for (int k = 0; k < T.Shortcuts.Count; k++)
                {
                    var sc = T.Shortcuts[k];
                    if (take[k] && sc.From == i)
                    {
                        foreach (var q in sc.Pts)
                        {
                            o.Add(q);
                            narrow.Add(true);
                        }
                        i = sc.To;
                        took = true;
                        break;
                    }
                }
                if (!took)
                    i++;
            }
            r.Route = o;
            r.Narrow = narrow;
        }

        /// <summary>:1833-1938 _bot_drive: one tick of a CPU's driving (r.Inp); uses its item through <see cref="UseItem"/>.</summary>
        public void BotDrive(KartRacer r, double dt, GodotGlobalRandom g)
        {
            var v = r.Kart!;
            var pos = new Vector2(v.Position.X, v.Position.Z);
            if (T.Hazards.Count > 0)
                BotRethink(r, pos, v.Velocity.LengthGd(), g);   // (port: a taken shortcut that will be shut: the main road instead)
            var route = r.Route;
            int n = route.Count;
            int i = r.RouteI;
            if (i < 0 || KartTrack.Seg(pos, route[i % n], route[(i + 1) % n]).D > 16.0)
                i = NearestSeg(route, pos);
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = route[i], b2 = route[(i + 1) % n];
                if (KartTrack.Seg(pos, a, b2).T >= 0.999 || pos.DistanceTo(b2) < 2.5)
                {
                    i = (i + 1) % n;
                    if (i == 0)
                    {
                        Reroll(r, g);
                        route = r.Route;
                        n = route.Count;
                    }
                }
                else
                    break;
            }
            r.RouteI = i;
            double spd = v.Velocity.LengthGd();
            double look = GdMath.Clamp(4.0 + spd * 0.45, 5.0, T.W * 0.85 + 2.0);
            Vector2 a0 = route[i], b0 = route[(i + 1) % n];
            var cur = a0.Lerp(b0, KartTrack.Seg(pos, a0, b0).T);
            double rem = look;
            int j = i;
            int guard = 0;
            while (rem > 0.0 && guard < n)
            {
                var nb = route[(j + 1) % n];
                double d = cur.DistanceTo(nb);
                if (d >= rem)
                {
                    cur += (nb - cur).Normalized() * (float)rem;
                    break;
                }
                rem -= d;
                cur = nb;
                j = (j + 1) % n;
                guard++;
            }
            var sdir = (b0 - a0).Normalized();
            var aim = cur;
            if (!r.Narrow[i] && !r.Narrow[(i + 1) % n])
                aim += new Vector2(-sdir.Y, sdir.X) * (float)r.Lane * (float)GdMath.Clamp((T.W - 6.0) / 10.0, 0.0, 0.4);
            if (T.Belts.Count > 0)
                aim = BotBeltAim(aim);   // (port: the belt that runs its way)
            var fw = new Vector2(-v.BasisZ.X, -v.BasisZ.Z).Normalized();
            // (the way it's going: in a drift the nose points well inside it)
            var go = new Vector2(v.Velocity.X, v.Velocity.Z);
            var way = go.LengthGd() > 3.0f && go.Dot(fw) > 0f ? go.Normalized() : fw;
            var rt = new Vector2(-way.Y, way.X);
            var obs = T.LiveObstacles != null ? T.LiveObstacles() : T.Obstacles();
            obs.AddRange(Avoid);
            foreach (var (oc, orad) in obs)
            {
                var rel = oc - pos;
                double along = rel.Dot(way);
                double lat = rel.Dot(rt);
                if (along > 0.0 && along < 22.0 && Math.Abs(lat) < orad + 1.6)
                    aim += rt * (float)(Math.Abs(lat) > 0.2 ? -Math.Sign(lat) : 1.0) * (float)(orad + 2.2);
            }
            bool narrowHere = r.Narrow[i] || r.Narrow[(i + 1) % n];
            if (Hooks.Count > 0 && !narrowHere && !r.Fin)
                aim = BotHookAim(r, pos, way, aim);   // (port: for a weapon, if it has room)
            if (!r.Fin)
                aim = BotThingAim(r, pos, way, aim, narrowHere);
            aim = BotPadAim(r, pos, aim, narrowHere);
            bool dodge = false;
            if (T.Hazards.Count > 0 && !narrowHere)
            {
                var round = BotHazardAim(r, pos, spd, aim);   // (port: round the timed hazards; no drifting while it does)
                dodge = round != aim;
                aim = round;
            }
            var to = aim - pos;
            int b = 0;
            var c = r.C;
            r.BotT -= dt;
            var (wants, back) = BotWants(r, g);   // (KartBot.Items.cs)
            if (wants)
                b = 4;
            if (r.LabMv != null)
                to = r.LabMv.Value;
            var c0 = r.C.Tune;
            bool sure = to.LengthGd() > 0.1;
            double err = sure ? fw.AngleTo(to.Normalized()) : 0.0;
            double errGo = sure ? way.AngleTo(to.Normalized()) : err;
            double turning = -c.YawW;   // (+ = turning right)
            double steer = GdMath.Clamp(err * 2.6 - turning * 0.18, -1.0, 1.0);
            if (BotVary())
                steer = GdMath.Clamp(steer + Math.Sin(Clock * 1.7 + r.Pid) * (1.0 - BotSk(r)) * 0.14, -1.0, 1.0);   // a less tidy line
            double thr = 1.0;
            if (Math.Abs(err) > 1.1 && spd > 7.0 && !c.Drift)
                thr = 0.3;   // way off line (knocked sideways): lift and turn
            if (!c.Drift && c.BoostT > 0.0 && Math.Abs(errGo) > 0.45)
                thr = -1.0;   // (a boost the wrong way: the brakes burn it off)
            if (Things.Count > 0 && BotYields(r))
                thr = 0.0;   // (KartBot.Items.cs)
            bool narrow = r.Narrow[i] || r.Narrow[(i + 1) % n];
            double ahead = RouteTurn(route, i, pos, 0.0, GdMath.Clamp(8.0 + spd, 14.0, 28.0));   // the corner coming up
            double soon = RouteTurn(route, i, pos, 0.0, GdMath.Clamp(spd * 0.6, 8.0, 14.0));     // still turning here?
            // (a corner tighter than it can grip round at this speed: off the gas, before it)
            double need = Math.Max(Math.Abs(RouteTurn(route, i, pos, 0.0, 14.0)), spd > c.BaseTop * 1.1 ? Math.Abs(RouteTurn(route, i, pos, spd * 0.3, spd * 0.3 + 14.0)) : 0.0) / 14.0 * spd;
            if (!c.Drift && need > KartHandling.GripRate(c0, spd, c.BaseTop) * (narrow ? 0.95 : 1.35) && spd > c.BaseTop * 0.6)
                thr = Math.Min(thr, spd > c.BaseTop ? -0.4 : 0.0);
            bool driftBtn = false, hop = false;
            bool canHop = !narrow && spd > c0.DriftMin + 3.0 && c.Gnd && r.SpinT <= 0.0 && r.LabMv == null && (!dodge || Math.Abs(soon) > 0.7);
            if (c.Drift)
            {
                double dir = c.Dir;
                double into = errGo * dir;   // (+ = the line is further into the turn than it's going)
                bool corner = soon * dir > 0.12 || into > 0.1;
                bool almost = c.Lvl < 3 && c.Charge > c0.Tier[c.Lvl] - 0.18 && into > -0.3;   // (a moment more for the next color)
                bool keep = (corner || almost) && into > -0.45 && r.SpinT <= 0.0;
                if (keep)
                {
                    driftBtn = true;
                    // the stick that bends its way round to the line
                    steer = dir * KartHandling.DriftStickFor(c0, into * 4.2 + soon * dir * 0.5);
                    if (steer * dir < -0.75)
                        steer = -0.75 * dir;   // (never held over: that would flick it round)
                }
                else
                    steer = GdMath.Clamp(errGo * 2.0, -1.0, 1.0);
            }
            else if (canHop && Math.Abs(ahead) > 0.6 && soon * Math.Sign(ahead) > 0.3 && errGo * Math.Sign(ahead) > 0.1 && r.BotHopCd <= 0.0 && BotVary() && g.Randf() > 0.25 + 0.75 * BotSk(r))
                r.BotHopCd = 1.5;   // (a sloppy driver just takes the corner, no drift)
            else if (canHop && Math.Abs(ahead) > 0.6 && soon * Math.Sign(ahead) > 0.3 && errGo * Math.Sign(ahead) > 0.1 && r.BotHopCd <= 0.0)
            {
                hop = true;
                driftBtn = true;
                steer = Math.Sign(ahead);
                r.BotHopCd = 0.4;
            }
            else if (!c.Gnd && !c.Hop && c.Trick == 0 && c.AirT > 0.1 && r.SpinT <= 0.0 && r.LabMv == null && (!BotVary() || (r.Pid * 7 + (int)(Clock * 2.0)) % 10 < 3 + 7 * BotSk(r)))
                hop = driftBtn = true;   // off a ramp or a crest: a trick
            r.BotHopCd = Math.Max(0.0, r.BotHopCd - dt);
            if (r.SpinT > 0.0 || T.BotHold(pos) || (r.LabMv != null && r.LabMv.Value == Vector2.Zero))
            {
                double fwdV = v.Velocity.Dot(-v.BasisZ);
                thr = fwdV > 1.0 && r.SpinT <= 0.0 ? -1.0 : 0.0;   // (brake to a stop; never reverse)
                steer = 0.0;
                driftBtn = false;
                hop = false;
            }
            r.Inp = new KartBotInput { Steer = steer, Thr = thr, Drift = driftBtn, DriftP = hop };
            int pressed = b & ~r.PrevB;
            r.PrevB = b;
            if ((pressed & ItemBtn) != 0 && !r.Fin)
                UseFront(r, back);
        }

        /// <summary>A pad coming up: over it (a sloppy driver misses some).</summary>
        Vector2 BotPadAim(KartRacer r, Vector2 pos, Vector2 aim, bool narrow)
        {
            if (narrow || r.Fin || (BotVary() && (r.Pid * 5 + r.Laps * 3) % 10 >= 4 + 6 * BotSk(r)))
                return aim;
            foreach (var pd in T.Pads)
            {
                var d = pd.C - pos;
                double along = d.Dot(pd.D), lat = d.Dot(new Vector2(-pd.D.Y, pd.D.X));
                if (along < 2.0 || along > 26.0 || Math.Abs(lat) > 1.0 + along * 0.25)
                    continue;
                return along > 7.0 && aim.DistanceTo(pos) < along ? pos + (pd.C - pos).Normalized() * aim.DistanceTo(pos) : aim;
            }
            return aim;
        }

        /// <summary>:1942-1945 _route_turn: how much the route turns (radians, + = right) between `from` and `to` m ahead.</summary>
        public static double RouteTurn(List<Vector2> route, int i, Vector2 pos, double from, double to)
            => RouteDir(route, i, pos, from).AngleTo(RouteDir(route, i, pos, to));

        static Vector2 RouteDir(List<Vector2> route, int i, Vector2 pos, double dist)
        {
            int n = route.Count;
            Vector2 a0 = route[i], b0 = route[(i + 1) % n];
            var cur = a0.Lerp(b0, KartTrack.Seg(pos, a0, b0).T);
            double rem = dist;
            int j = i;
            for (int guard = 0; guard < n; guard++)
            {
                var nb = route[(j + 1) % n];
                double d = cur.DistanceTo(nb);
                if (d >= rem)
                    break;
                rem -= d;
                cur = nb;
                j = (j + 1) % n;
            }
            return (route[(j + 1) % n] - route[j]).Normalized();
        }

        public static int NearestSeg(List<Vector2> route, Vector2 pos)
        {
            double bd = 1e9;
            int bi = 0;
            for (int k = 0; k < route.Count; k++)
            {
                double d = KartTrack.Seg(pos, route[k], route[(k + 1) % route.Count]).D;
                if (d < bd)
                {
                    bd = d;
                    bi = k;
                }
            }
            return bi;
        }
    }
}
