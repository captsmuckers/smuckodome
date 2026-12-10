using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/game.gd:1510-1717, the bots (card P4-GN-06): raider kids follow a route to the jar and back,
    /// queue at the counter, freeze when an awake Grandma's wedge covers them (after their reaction time, with lapses),
    /// sprint out of earshot and sidestep when stuck; bot Grandmas face the kids' ways past them, turn to pings,
    /// snort / open their eyes and swing the cane. The old lab bots (Net.lab gn_* but not gn_bots) keep their simpler
    /// rules. Brains live in <see cref="NapState.Bs"/>; skill / reaction are BotBrain.skill(pid) / reaction(pid).
    /// The gate is `Modes.GrandmasNap.NapBotsTests` (golden grandmas_nap_rules/bots).
    /// </summary>
    public static class NapBots
    {
        /// <summary>game.gd:1637-1638 where a bot Grandma (k = 0) and Grandpa (k = 1) look when nothing pings.</summary>
        public static readonly Vector3[][] Watch =
        {
            new[] { new Vector3(-4.5f, 0, -4.25f), new Vector3(4.5f, 0, -4.25f), new Vector3(0, 0, -6.5f), new Vector3(-3.0f, 0, 2.5f) },
            new[] { new Vector3(6.0f, 0, 2.5f), new Vector3(11.0f, 0, 2.5f), new Vector3(13.6f, 0, -1.5f) },
        };

        /// <summary>game.gd:1510-1516 bot_input: null when the pid has no body (GDScript {}).</summary>
        public static InputFrame? BotInput(NapState s, NapRoster r, int pid, double t, Func<int, double> skill, Func<int, double> reaction,
            GodotGlobalRandom g)
        {
            var p = r.Bodies.Has(pid) ? r.Bodies[pid] : null;
            if (p == null)
                return null;
            if (s.It.Has(pid))
                return BotIt(s, r, pid, t, reaction, g);
            return BotRaider(s, r, pid, p, t, skill, reaction, g);
        }

        /// <summary>game.gd:1519-1523 _any_awake: any Grandma stirring / looking / snoring.</summary>
        static bool AnyAwake(NapState s)
        {
            foreach (var kv in s.It)
                if (kv.Value.St == "stir" || kv.Value.St == "look" || kv.Value.St == "snort")
                    return true;
            return false;
        }

        /// <summary>game.gd:1642-1643 _old_bot_lab: the gn_* labs were tuned on the old pid-based bots.</summary>
        static bool OldBotLab(NapState s) => s.Lab.StartsWith("gn_", StringComparison.Ordinal) && s.Lab != "gn_bots";

        /// <summary>game.gd:1649-1660 _bot_watched: could an awake (or stirring) Grandma see this spot? Her wedge on the
        /// floor shows where she looks, so a kid knows (a little margin, no line-of-sight test: kids play it safe).
        /// careful: anywhere in her range counts (she swivels fast toward a noise); else only her wedge.</summary>
        static bool BotWatched(NapState s, Vector3 pos, bool careful)
        {
            foreach (var kv in s.It)
            {
                var it = kv.Value;
                if (!(it.St == "stir" || it.St == "look" || it.St == "snort"))
                    continue;
                var fl = NapRules.Flat(pos - it.Seat);
                if (fl.LengthGd() > NapRules.SightRange + 1.0)
                    continue;
                var fwd = NapRules.Fwd(it.Yaw);
                if (careful || fl.LengthGd() < 1.5 || Math.Abs(GdMath.RadToDeg(new Vector2(fwd.X, fwd.Z).AngleTo(fl))) < NapRules.ConeHalf + 5.0)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:1663-1667 _bot_far_from_its: no Grandma's chair within r of pos.</summary>
        static bool BotFarFromIts(NapState s, Vector3 pos, double r)
        {
            foreach (var kv in s.It)
                if (NapRules.Flat(pos - kv.Value.Seat).LengthGd() < r)
                    return false;
            return true;
        }

        /// <summary>game.gd:1526-1633 _bot_raider: null when not playing or knocked (GDScript {}).</summary>
        static InputFrame? BotRaider(NapState s, NapRoster r, int pid, NapBody p, double t, Func<int, double> skill, Func<int, double> reaction,
            GodotGlobalRandom g)
        {
            if (s.Phase != "play" || p.Knocked > 0.0)
                return null;
            if (!s.Bs.Has(pid) || !s.Bs[pid].HasRoute)
                s.Bs[pid] = new NapBotBrain { HasRoute = true, Route = pid % 2, I = 0, Dir = 1, Last = p.Pos, StkT = 0.0 };
            var bs = s.Bs[pid];
            var route = s.Routes[bs.Route];
            var holding = NapRules.HeldCookie(s, p);
            int b = 0;
            Vector3 pos = p.Pos;
            if (bs.Dir == -1 && holding == null)
            {
                bs.Dir = 1;   // dropped it (or delivered): back to the jar
                if (bs.I <= 0)
                    bs.I = 1;
            }
            int i = (int)GdMath.ClampI(bs.I, 0, route.Length - 1);
            Vector3 tgt = route[i];
            if (i == route.Length - 1)
                tgt = new Vector3((float)(NapRules.KitchenX + 2.0 + (pid % 3) * 0.45 + (s.KitchenSafe - 1) * (2.5 / 3.0)), 0, -6.35f);   // each bot its own spot at the counter (by the silent column)
            Vector2 m = Vector2.Zero;
            var to = NapRules.Flat(tgt - pos);
            bs.DetourT = bs.DetourT - 1.0 / 60.0;
            bool atJar = NapRules.Flat(NapRules.Jar - pos).LengthGd() < NapRules.JarR - 0.1;
            if (bs.Dir == 1 && i == route.Length - 1 && atJar)
            {
                bool crowded = false;
                foreach (var rd in NapRules.Raiders(s, r))
                {
                    Vector3 d = rd.Pos - pos;
                    if (rd != p && d.LengthGd() < 1.2 && NapRules.Flat(d).Normalized().Dot(NapRules.Flat(NapRules.Jar - pos).Normalized()) > 0.3)
                        crowded = true;   // someone between me and the jar
                }
                foreach (int id in s.Cookies)
                {
                    var ck = s.CookieEnts.Get(id, null!);
                    if (ck != null && ck.Grabbers > 0 && ck.Pos.DistanceTo(pos) < 1.8)
                        crowded = true;   // a cousin's cookie within reach: grabbing now would steal it
                }
                if (!crowded)
                    b |= 2;   // at the jar: hold grab (polite bots wait so they don't grab a cousin instead)

                if (holding != null)
                {
                    bs.Dir = -1;
                    bs.I = route.Length - 2;
                }
            }
            else if (to.LengthGd() < 0.45 && !(bs.Dir == 1 && i == route.Length - 1))
            {
                bs.I = (int)GdMath.ClampI(i + bs.Dir, 0, route.Length - 1);
            }
            else if (bs.DetourT > 0.0)
            {
                m = NapRules.Flat(bs.Detour - pos).LimitLength(1.0);   // sidestepping something we got stuck on
            }
            else
            {
                m = to.Normalized();
                if (bs.Dir == 1 && tgt.X > 11.2 && pos.X < 11.2)
                {
                    int inside = 0;
                    foreach (var rd in NapRules.Raiders(s, r))
                        if (rd != p && NapRules.RoomOf(rd.Pos) == "Kitchen")
                            inside += 1;
                    if (inside >= 2)
                        m = Vector2.Zero;   // the kitchen is full: wait outside so the cookie carriers can get out
                }
                if (bs.Dir == 1 && i == route.Length - 1 && NapRules.Flat(NapRules.Jar - pos).LengthGd() < 3.6)
                {
                    foreach (var rd in NapRules.Raiders(s, r))
                    {
                        if (rd != p && NapRules.Flat(NapRules.Jar - rd.Pos).LengthGd() < 2.0)
                        {
                            m = Vector2.Zero;   // someone's at the jar: queue here (the counter is a tight spot)
                            break;
                        }
                    }
                }
            }
            if (holding != null)
                b |= 2;   // keep holding it
            if (OldBotLab(s))
            {
                bool reckless = pid % 4 == 2;   // one bot in four doesn't freeze reliably, so tests see busts
                if (AnyAwake(s) && !(reckless && t % 4.0 < 2.0))
                    m = Vector2.Zero;
                else if (holding == null && !AnyAwake(s) && m != Vector2.Zero)
                    b |= 16;
            }
            else
            {
                // Freeze when an awake (or stirring) Grandma's wedge covers me, after my reaction time; otherwise keep
                // going (freezing for every stir anywhere in the house stalled 12-player rounds at 2 cookies).
                // Sprint only out of her earshot (sharp kids) or anywhere (sloppy ones).
                double sk = skill(pid);
                bool watched = BotWatched(s, pos, sk >= 0.6);
                if (!watched)
                    bs.SeenT = -1.0;
                else if (bs.SeenT < 0.0)
                {
                    bs.SeenT = s.Now;
                    // Not watching her this time (looking at the cookie, a cousin, the cat): a sloppy kid notices late.
                    // (a busier house, more cousins in the way: more lapses; two of them in it: kids keep a closer eye out)
                    double busy = s.It.Count < 2 ? 0.15 + 0.04 * Math.Max(0, NapRules.Raiders(s, r).Count - 2) : 0.0;
                    bs.Lapse = g.Randf() < busy + (1.0 - sk) * (s.It.Count < 2 ? 0.5 : 0.2) ? 1.2 : 0.0;
                }
                if (watched && s.Now - bs.SeenT >= reaction(pid) + bs.Lapse)
                    m = Vector2.Zero;
                else if (holding == null && m != Vector2.Zero && !watched && (sk < 0.5 || BotFarFromIts(s, pos, NapRules.HearCreak + 1.0)))
                    b |= 16;
            }
            var tj = NapRules.Flat(NapRules.Jar - pos);
            Vector3 a = m != Vector2.Zero ? new Vector3(m.X, 0, m.Y) : new Vector3(tj.X, 0, tj.Y).Normalized();
            if (g.Randf() < 0.05 / 60.0 && NapRules.Flat(NapRules.Jar - pos).LengthGd() > 2.5)
            {
                foreach (var rd in NapRules.Raiders(s, r))
                {
                    if (rd != p && rd.Pos.DistanceTo(pos) < 1.2)
                    {
                        b |= 4;
                        a = (rd.Pos - pos).Normalized();
                        break;
                    }
                }
            }
            bs.StkT = bs.StkT + 1.0 / 60.0;
            if (bs.StkT >= 2.0)
            {
                bs.StkT = 0.0;
                if (m != Vector2.Zero && pos.DistanceTo(bs.Last) < 0.3)
                {
                    b |= 1;
                    if (bs.I == route.Length - 1)
                        bs.I = route.Length - 2;   // jammed at the jar: back off and try again
                    else
                    {
                        // Stuck on furniture (the grandfather clock loves this): sidestep for a moment.
                        var side = new Vector2(-to.Y, to.X).Normalized() * (g.Randf() < 0.5 ? 1f : -1f);
                        var back = -to.Normalized() * 0.5f;
                        bs.Detour = pos + new Vector3(side.X + back.X, 0, side.Y + back.Y) * 1.2f;
                        bs.DetourT = 0.8;
                    }
                }
                bs.Last = pos;
            }
            return new InputFrame { Move = m, Raw = m, Aim = a, Held = (Buttons)b };
        }

        /// <summary>game.gd:1670-1713 _bot_it: a bot Grandma. Faces the kids' ways past her (or a fresh ping), wakes
        /// (snort / eyes) on a timer or when a kid lines up with her gaze, and swings the cane when it is ready.</summary>
        static InputFrame BotIt(NapState s, NapRoster r, int pid, double t, Func<int, double> reaction, GodotGlobalRandom g)
        {
            var it = s.It[pid];
            if (!s.Bs.Has(pid) || !s.Bs[pid].HasNext)
                s.Bs[pid] = new NapBotBrain { HasNext = true, Next = t + g.RandfRange(2.0, 4.0) };
            var bs = s.Bs[pid];
            var heard = it.Heard;
            Vector3 aim = NapRules.Fwd(t * 0.5 + pid);
            if (!OldBotLab(s))
            {
                // No sound to go on: face where kids must pass (her room's doors / the hallway), a new one every few s.
                int idx = s.Its.IndexOf(pid);
                Vector3[] pts = idx >= 0 ? Watch[Math.Min(idx, Watch.Length - 1)] : Watch[0];
                if (t >= bs.WatchT)
                {
                    bs.WatchT = t + g.RandfRange(2.5, 4.5);
                    bs.WatchI = (int)(g.Randi() % (uint)pts.Length);
                }
                Vector3 tw = pts[bs.WatchI] - it.Seat;
                tw.Y = 0;
                if (tw.LengthGd() > 0.1)
                    aim = tw.Normalized();
            }
            NapHeard? ping = null;
            if (heard.Count > 0 && s.Now - heard[heard.Count - 1].T < 3.0)
            {
                ping = heard[heard.Count - 1];
                Vector3 to = ping.Pos - it.Seat;
                to.Y = 0;
                if (to.LengthGd() > 0.1)
                    aim = to.Normalized();
            }
            int b = 0;
            if (s.Phase == "play")
            {
                var fwd = NapRules.Fwd(it.Yaw);
                switch (it.St)
                {
                    case "nap":
                        bool aligned = ping != null && s.Now - ping.T < 2.0 &&
                            Math.Abs(GdMath.RadToDeg(new Vector2(fwd.X, fwd.Z).AngleTo(new Vector2(aim.X, aim.Z)))) < 30.0;
                        if (aligned && (OldBotLab(s) || s.Now - ping!.T >= reaction(pid) * 0.7))
                            b |= 8;
                        else if (t >= bs.Next)
                        {
                            bs.Next = t + (OldBotLab(s) ? g.RandfRange(4.0, 6.0) : g.RandfRange(2.5, 4.5));
                            b |= g.Randf() < 0.15 ? 1 : 8;
                        }
                        break;
                    case "look":
                        if (it.LookT >= 1.5)
                            b |= 8;
                        break;
                }
                if (it.Cane <= 0.0)
                {
                    foreach (var rd in NapRules.Raiders(s, r))
                    {
                        Vector3 to = rd.Pos - it.Seat;
                        if (NapRules.Flat(to).LengthGd() < 2.4 &&
                            Math.Abs(GdMath.RadToDeg(new Vector2(fwd.X, fwd.Z).AngleTo(NapRules.Flat(to)))) < NapRules.CaneArc)
                        {
                            b |= 4;
                            break;
                        }
                    }
                }
            }
            return new InputFrame { Move = Vector2.Zero, Raw = Vector2.Zero, Aim = aim, Held = (Buttons)b };
        }
    }
}