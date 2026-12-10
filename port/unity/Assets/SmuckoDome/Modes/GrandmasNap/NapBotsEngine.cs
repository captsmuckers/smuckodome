using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.GrandmasNap;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using R = SmuckoDome.Core.Modes.GrandmasNap.NapRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/game.gd:1510-1717, the bots, engine side until Core's P4-GN-06 (NapBots.BotInput) lands: the same
    /// signature as that stub (everything it reads is NapState / NapRoster), so swapping is one line in GrandmasNapMode.
    /// Raider kids follow a route to the jar and back, queue at the counter, freeze when an awake Grandma's wedge covers
    /// them (after their reaction time, with lapses), sprint out of earshot and sidestep when stuck; bot Grandmas face the
    /// kids' ways past them, turn to pings, snort / open their eyes and swing the cane. The old lab bots (gn_* but not
    /// gn_bots) keep their simpler rules.
    /// </summary>
    public static class NapBotsEngine
    {
        static Vec2 Flat(Vec3 v) => new Vec2(v.X, v.Z);
        static Vec2 N2(Vec2 v) => v.LengthSquared() > 1e-12f ? Vec2.Normalize(v) : Vec2.Zero;
        static Vec3 N3(Vec3 v) => v.LengthSquared() > 1e-12f ? Vec3.Normalize(v) : Vec3.Zero;
        static Vec2 Limit(Vec2 v) => v.Length() > 1f ? Vec2.Normalize(v) : v;
        static double AngleDeg(Vec2 a, Vec2 b) => GdMath.RadToDeg(Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y));   // Vector2.angle_to
        static InputFrame F(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Raw = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        /// <summary>game.gd:1510-1516 bot_input: null when the pid has no body (GDScript {}).</summary>
        public static InputFrame? BotInput(NapState s, NapRoster r, int pid, double t, Func<int, double> skill, Func<int, double> reaction, GodotGlobalRandom g)
        {
            if (!r.Bodies.TryGetValue(pid, out var p))
                return null;
            if (s.It.ContainsKey(pid))
                return BotIt(s, r, pid, t, reaction, g);
            return BotRaider(s, r, pid, p, t, skill, reaction, g);
        }

        static bool AnyAwake(NapState s)
        {
            foreach (var it in s.It.Values())
                if (it.St == "stir" || it.St == "look" || it.St == "snort")
                    return true;
            return false;
        }

        /// <summary>game.gd:1653-1655 _old_bot_lab</summary>
        static bool OldBotLab(NapState s) => s.Lab.StartsWith("gn_", StringComparison.Ordinal) && s.Lab != "gn_bots";

        static InputFrame? BotRaider(NapState s, NapRoster r, int pid, NapBody p, double t, Func<int, double> skill, Func<int, double> reaction, GodotGlobalRandom g)
        {
            if (s.Phase != "play" || p.Knocked > 0.0)
                return null;
            if (!s.Bs.TryGetValue(pid, out var bs) || !bs.HasRoute)
            {
                bs = new NapBotBrain { HasRoute = true, Route = pid % 2, I = 0, Dir = 1, Last = p.Pos, StkT = 0.0 };
                s.Bs[pid] = bs;
            }
            var route = s.Routes[bs.Route];
            var holding = R.HeldCookie(s, p);
            int b = 0;
            var pos = p.Pos;
            if (bs.Dir == -1 && holding == null)
            {
                bs.Dir = 1;   // dropped it (or delivered): back to the jar
                if (bs.I <= 0)
                    bs.I = 1;
            }
            int i = Math.Clamp(bs.I, 0, route.Length - 1);
            var tgt = route[i];
            if (i == route.Length - 1)   // each bot its own spot at the counter (by the silent column)
                tgt = new Vec3((float)(R.KitchenX + 2.0 + (pid % 3) * 0.45 + (s.KitchenSafe - 1) * (2.5 / 3.0)), 0, -6.35f);
            var m = Vec2.Zero;
            var to = Flat(tgt - pos);
            bs.DetourT -= 1.0 / 60.0;
            bool atJar = Flat(R.Jar - pos).Length() < R.JarR - 0.1;
            var raiders = R.Raiders(s, r);
            if (bs.Dir == 1 && i == route.Length - 1 && atJar)
            {
                bool crowded = false;
                foreach (var q in raiders)
                {
                    var d = q.Pos - pos;
                    if (q.Pid != pid && d.Length() < 1.2f && Vec2.Dot(N2(Flat(d)), N2(Flat(R.Jar - pos))) > 0.3f)
                        crowded = true;   // someone between me and the jar
                }
                foreach (int id in s.Cookies)
                    if (s.CookieEnts.TryGetValue(id, out var ck) && ck.Grabbers > 0 && Vec3.Distance(ck.Pos, pos) < 1.8f)
                        crowded = true;   // a cousin's cookie within reach: grabbing now would steal it
                if (!crowded)
                    b |= 2;   // at the jar: hold grab
                if (holding != null)
                {
                    bs.Dir = -1;
                    bs.I = route.Length - 2;
                }
            }
            else if (to.Length() < 0.45f && !(bs.Dir == 1 && i == route.Length - 1))
                bs.I = Math.Clamp(i + bs.Dir, 0, route.Length - 1);
            else if (bs.DetourT > 0.0)
                m = Limit(Flat(bs.Detour - pos));   // sidestepping something we got stuck on
            else
            {
                m = N2(to);
                if (bs.Dir == 1 && tgt.X > 11.2f && pos.X < 11.2f)
                {
                    int inside = 0;
                    foreach (var q in raiders)
                        if (q.Pid != pid && R.RoomOf(q.Pos) == "Kitchen")
                            inside++;
                    if (inside >= 2)
                        m = Vec2.Zero;   // the kitchen is full: wait outside so the cookie carriers can get out
                }
                if (bs.Dir == 1 && i == route.Length - 1 && Flat(R.Jar - pos).Length() < 3.6f)
                    foreach (var q in raiders)
                        if (q.Pid != pid && Flat(R.Jar - q.Pos).Length() < 2.0f)
                        {
                            m = Vec2.Zero;   // someone's at the jar: queue here
                            break;
                        }
            }
            if (holding != null)
                b |= 2;   // keep holding it
            if (OldBotLab(s))
            {
                bool reckless = pid % 4 == 2;   // one bot in four doesn't freeze reliably, so tests see busts
                if (AnyAwake(s) && !(reckless && GdMath.FMod(t, 4.0) < 2.0))
                    m = Vec2.Zero;
                else if (holding == null && !AnyAwake(s) && m != Vec2.Zero)
                    b |= 16;
            }
            else
            {
                double sk = skill(pid);
                bool watched = Watched(s, pos, sk >= 0.6);
                if (!watched)
                    bs.SeenT = -1.0;
                else if (bs.SeenT < 0.0)
                {
                    bs.SeenT = s.Now;
                    double busy = s.It.Count < 2 ? 0.15 + 0.04 * Math.Max(0, raiders.Count - 2) : 0.0;
                    bs.Lapse = g.Randf() < busy + (1.0 - sk) * (s.It.Count < 2 ? 0.5 : 0.2) ? 1.2 : 0.0;
                }
                if (watched && s.Now - bs.SeenT >= reaction(pid) + bs.Lapse)
                    m = Vec2.Zero;
                else if (holding == null && m != Vec2.Zero && !watched && (sk < 0.5 || FarFromIts(s, pos, R.HearCreak + 1.0)))
                    b |= 16;
            }
            var tj = Flat(R.Jar - pos);
            var a = m != Vec2.Zero ? new Vec3(m.X, 0, m.Y) : N3(new Vec3(tj.X, 0, tj.Y));
            if (g.Randf() < 0.05 / 60.0 && Flat(R.Jar - pos).Length() > 2.5f)
                foreach (var q in raiders)
                    if (q.Pid != pid && Vec3.Distance(q.Pos, pos) < 1.2f)
                    {
                        b |= 4;
                        a = N3(q.Pos - pos);
                        break;
                    }
            bs.StkT += 1.0 / 60.0;
            if (bs.StkT >= 2.0)
            {
                bs.StkT = 0.0;
                if (m != Vec2.Zero && Vec3.Distance(pos, bs.Last) < 0.3f)
                {
                    b |= 1;
                    if (bs.I == route.Length - 1)
                        bs.I = route.Length - 2;   // jammed at the jar: back off and try again
                    else
                    {
                        // stuck on furniture (the grandfather clock loves this): sidestep for a moment
                        var side = N2(new Vec2(-to.Y, to.X)) * (g.Randf() < 0.5 ? 1f : -1f);
                        var back = -N2(to) * 0.5f;
                        bs.Detour = pos + new Vec3(side.X + back.X, 0, side.Y + back.Y) * 1.2f;
                        bs.DetourT = 0.8;
                    }
                }
                bs.Last = pos;
            }
            return F(m, a, b);
        }

        /// <summary>game.gd:1661-1672 _bot_watched: could an awake (or stirring) Grandma see this spot? careful: anywhere in
        /// her range counts; else only her wedge (a little margin, no line of sight: kids play it safe).</summary>
        static bool Watched(NapState s, Vec3 pos, bool careful)
        {
            foreach (var it in s.It.Values())
            {
                if (!(it.St == "stir" || it.St == "look" || it.St == "snort"))
                    continue;
                var fl = Flat(pos - it.Seat);
                if (fl.Length() > R.SightRange + 1.0)
                    continue;
                var fwd = R.Fwd(it.Yaw);
                if (careful || fl.Length() < 1.5f || Math.Abs(AngleDeg(Flat(fwd), fl)) < R.ConeHalf + 5.0)
                    return true;
            }
            return false;
        }

        static bool FarFromIts(NapState s, Vec3 pos, double rr)
        {
            foreach (var it in s.It.Values())
                if (Flat(pos - it.Seat).Length() < rr)
                    return false;
            return true;
        }

        /// <summary>game.gd:1682-1717 _bot_it</summary>
        static InputFrame BotIt(NapState s, NapRoster r, int pid, double t, Func<int, double> reaction, GodotGlobalRandom g)
        {
            var it = s.It[pid];
            if (!s.Bs.TryGetValue(pid, out var bs) || !bs.HasNext)
            {
                bs = new NapBotBrain { HasNext = true, Next = t + g.RandfRange(2.0, 4.0) };
                s.Bs[pid] = bs;
            }
            var aim = R.Fwd(t * 0.5 + pid);
            if (!OldBotLab(s))
            {
                // no sound to go on: face where kids must pass (her room's doors / the hallway), a new one every few s
                int k = s.Its.IndexOf(pid);
                var pts = NapBots.Watch[k >= 0 ? Math.Min(k, NapBots.Watch.Length - 1) : 0];
                if (t >= bs.WatchT)
                {
                    bs.WatchT = t + g.RandfRange(2.5, 4.5);
                    bs.WatchI = (int)(g.Randi() % (uint)pts.Length);
                }
                var tw = pts[bs.WatchI] - it.Seat;
                tw.Y = 0;
                if (tw.Length() > 0.1f)
                    aim = Vec3.Normalize(tw);
            }
            NapHeard? ping = null;
            if (it.Heard.Count > 0 && s.Now - it.Heard[it.Heard.Count - 1].T < 3.0)
            {
                ping = it.Heard[it.Heard.Count - 1];
                var to = ping.Pos - it.Seat;
                to.Y = 0;
                if (to.Length() > 0.1f)
                    aim = Vec3.Normalize(to);
            }
            int b = 0;
            if (s.Phase == "play")
            {
                var f = Flat(R.Fwd(it.Yaw));
                switch (it.St)
                {
                    case "nap":
                    {
                        bool aligned = ping != null && s.Now - ping.T < 2.0 && Math.Abs(AngleDeg(f, Flat(aim))) < 30.0;
                        if (aligned && (OldBotLab(s) || s.Now - ping!.T >= reaction(pid) * 0.7))
                            b |= 8;
                        else if (t >= bs.Next)
                        {
                            bs.Next = t + (OldBotLab(s) ? g.RandfRange(4.0, 6.0) : g.RandfRange(2.5, 4.5));
                            b |= g.Randf() < 0.15 ? 1 : 8;
                        }
                        break;
                    }
                    case "look":
                        if (it.LookT >= 1.5)
                            b |= 8;
                        break;
                }
                if (it.Cane <= 0.0)
                    foreach (var q in R.Raiders(s, r))
                    {
                        var to = q.Pos - it.Seat;
                        if (Flat(to).Length() < 2.4f && Math.Abs(AngleDeg(f, Flat(to))) < R.CaneArc)
                        {
                            b |= 4;
                            break;
                        }
                    }
            }
            return F(Vec2.Zero, aim, b);
        }
    }
}
