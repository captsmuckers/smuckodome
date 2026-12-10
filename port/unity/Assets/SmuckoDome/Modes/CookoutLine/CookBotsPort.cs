using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>The rest of a cookout bot's brain (game.gd:1589 _bm[pid] beyond Core <see cref="CookBotBrain"/>): goal,
    /// tries, prev (buttons last call), want, sig / sig_t (progress signature), hold_t, spot_t, near_t, yaw (null = the
    /// key is absent, as `bm.get(k, default)` reads it).</summary>
    public sealed class CookBotMind
    {
        public int Goal = -1;
        public int Tries;
        public int Prev;
        public string Want = "";
        public string Sig = "";
        public double SigT;
        public double HoldT;
        public double? SpotT;
        public double? NearT;
        public double? Yaw;
    }

    /// <summary>What _bot_think reads off the bot's body (p.global_position, linear_velocity, aim_flat, grab_target,
    /// grab_lock, knocked).</summary>
    public struct CookBotView
    {
        public int Pid;
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AimFlat;
        /// <summary>grab_target's eid, 0 = empty hands.</summary>
        public int GrabEnt;
        /// <summary>grab_target is a tray (bot_input's carry turn).</summary>
        public bool HoldsTray;
        public bool GrabLock;
        public double Knocked;
    }

    /// <summary>The engine calls _bot_think makes: _top_point(tray) (the tray's basis), p._grab(e) + grab_mode = 2.</summary>
    public sealed class CookBotCtx
    {
        public Func<int, Vector3> TopPoint = _ => Vector3.Zero;
        /// <summary>(pid, eid): the bot grabs that entity now.</summary>
        public Action<int, int> Grab = (_, _) => { };
        public GodotGlobalRandom G = null!;
        /// <summary>game.gd:1444 bot_resets per team.</summary>
        public int[] Resets = { 0, 0 };
    }

    /// <summary>
    /// ENGINE-SIDE STAND-IN for Core <see cref="CookBots"/> (P4-CL-05, still NotImplementedException stubs in port/core)
    /// plus the parts no card covers yet (_fetch, bot_input: P4-CL-05 "still to card"; _bot_think: P4-CL-06). The
    /// CL-05 methods keep Core's signatures exactly, so when Core's bodies land the mode swaps one alias
    /// (CookoutLineMode: `using Bots = ...`) and these copies go. game.gd:1454-1932, ported line by line.
    /// </summary>
    public static class CookBotsPort
    {
        public const double BotTurn = CookBots.BotTurn;

        static CkEnt? Ent(CkState s, int id) => id >= 0 && s.Ents.TryGetValue(id, out var e) ? e : null;
        static Vector2 Flat(Vector3 v) => new Vector2(v.X, v.Z);

        /// <summary>game.gd:1483-1519 _nav.</summary>
        public static Vector3 Nav(Vector3 a, Vector3 b)
        {
            var a2 = new Vector2(a.X, a.Z);
            var b2 = new Vector2(b.X, b.Z);
            double bestD = 1e9;
            var best = b;
            foreach (var (c, h) in CookBots.Obst)
            {
                if (R.Inside(b2, c, h + new Vector2(0.3f, 0.3f)) || R.Inside(a2, c, h + new Vector2(0.2f, 0.2f)))
                    continue;
                if (!R.SegHits(a2, b2, c, h + new Vector2(0.3f, 0.3f)))
                    continue;
                double d = a2.DistanceTo(c);
                if (d >= bestD)
                    continue;
                bool have = false;
                var pick = Vector2.Zero;
                double pl = 1e9;
                var e = h + new Vector2(0.85f, 0.85f);
                double here = a2.DistanceTo(b2);
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (float sx in new[] { -1f, 1f })
                        foreach (float sz in new[] { -1f, 1f })
                        {
                            var k = c + new Vector2(e.X * sx, e.Y * sz);
                            if (a2.DistanceTo(k) < 0.4 || R.SegHits(a2, k, c, h + new Vector2(0.3f, 0.3f)))
                                continue;
                            if (pass == 0 && k.DistanceTo(b2) >= here)
                                continue;   // first try corners that get us closer
                            double l = a2.DistanceTo(k) + k.DistanceTo(b2);
                            if (l < pl)
                            {
                                pl = l;
                                pick = k;
                                have = true;
                            }
                        }
                    if (have)
                        break;
                }
                if (have)
                {
                    bestD = d;
                    best = new Vector3(pick.X, b.Y, pick.Y);
                }
            }
            return best;
        }

        static InputFrame Frame(Vector2 m, Vector3 a, int b) =>
            new InputFrame { Move = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        /// <summary>game.gd:1891-1897 _aim_at.</summary>
        public static InputFrame AimAt(Vector3 bodyPos, Vector3 at, int b)
        {
            var to = at - (bodyPos + GdVec.Up * 0.4f);
            var f = Flat(to);
            var a = new Vector3(f.X, 0, f.Y).Normalized();
            if ((b & 4) != 0)
                a = new Vector3(f.X, (float)GdMath.Clamp(to.Y * 0.1, -0.2, 0.3), f.Y).Normalized();
            return Frame(Vector2.Zero, a, b);
        }

        /// <summary>game.gd:1900-1929 _walk.</summary>
        public static InputFrame Walk(Vector3 bodyPos, Vector3 aimFlat, bool holding, CookBotBrain bm, double t, Vector3 to, double stop,
            Vector3 face, GodotGlobalRandom g)
        {
            var pos = bodyPos;
            var way = Nav(pos, to);
            var d = Flat(way - pos);
            var m = Vector2.Zero;
            if (d.LengthGd() > stop || way != to)
                m = d.Normalized() * (float)Math.Min(1.0, Math.Max(d.LengthGd() * 1.5, 0.35));
            // Bumped into something for a while: sidestep.
            if (t - bm.PosT > 1.0)
            {
                double moved = Flat(pos - bm.Pos).LengthGd();
                bm.Pos = pos;
                bm.PosT = t;
                if (moved < 0.25 && m.LengthGd() > 0.3)
                {
                    bm.SideT = t + 0.6;
                    bm.SideDir = g.Randf() < 0.5 ? 1.0 : -1.0;
                }
            }
            if (t < bm.SideT)
                m = (m.Rotated(Math.PI * 0.5 * bm.SideDir) + m * 0.3f).LimitLength(1.0);
            var a = m.LengthGd() > 0.05 ? new Vector3(m.X, 0, m.Y).Normalized() : aimFlat;
            if (face != Vector3.Zero)
                a = face.Normalized();
            int b = 0;
            if (!holding && d.LengthGd() > 4.0)
                b |= 16;
            return Frame(m, a, b);
        }

        /// <summary>game.gd:1821-1833 _grill_spot.</summary>
        public static Vector3 GrillSpot(CkState s, int team)
        {
            double sd = R.Side(team);
            foreach (double z in new[] { -0.38, 0.0, 0.38 })
            {
                bool free = true;
                foreach (int id in s.Ings.Keys())
                {
                    var e = Ent(s, id);
                    if (e != null && e.Kind == "patty" && R.OnGrill(e) && new Vector2((float)(e.Pos.X - sd * 1.25), (float)(e.Pos.Z - z)).LengthGd() < 0.4)
                    {
                        free = false;
                        break;
                    }
                }
                if (free)
                    return new Vector3((float)(sd * 2.0), 1, (float)z);
            }
            return new Vector3((float)(sd * 2.0), 1, 0.38f);
        }

        /// <summary>game.gd:1522-1530 _bot_tray.</summary>
        public static CkEnt? BotTray(CkState s, CkRoster r, int pid)
        {
            int t = R.TeamOf(r, pid);
            var ids = R.TeamIds(r, t);
            ids.Sort();
            int k = Math.Max(0, ids.IndexOf(pid));
            if (s.Trays[t].Count == 0)
                return null;
            return Ent(s, s.Trays[t][k % s.Trays[t].Count]);
        }

        /// <summary>game.gd:1534-1540 _crew.</summary>
        public static List<int> Crew(CkState s, CkRoster r, int pid, CkEnt? tray)
        {
            var crew = new List<int>();
            int t = R.TeamOf(r, pid);
            foreach (var kv in r.Bodies)
                if (r.Teams.Get(kv.Key, -1) == t && s.Bm.Has(kv.Key) && ReferenceEquals(BotTray(s, r, kv.Key), tray))
                    crew.Add(kv.Key);
            crew.Sort();
            return crew;
        }

        /// <summary>game.gd:1543-1547 _crew_any.</summary>
        public static int CrewAny(CkState s, CkRoster r, CkEnt? tray)
        {
            foreach (int pid in s.Bm.Keys())
                if (ReferenceEquals(BotTray(s, r, pid), tray))
                    return pid;
            return 0;
        }

        /// <summary>game.gd:1550 _crew_role.</summary>
        public static int CrewRole(CkState s, CkRoster r, int pid, CkEnt? tray) => Crew(s, r, pid, tray).IndexOf(pid);

        /// <summary>game.gd:1554 _crew_size.</summary>
        public static int CrewSize(CkState s, CkRoster r, int pid, CkEnt? tray) => Crew(s, r, pid, tray).Count;

        static bool Same(List<string> a, List<string> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        /// <summary>game.gd:1558-1581 _fit_order with a bot.</summary>
        public static List<string> FitOrderBot(CkState s, CkRoster r, List<string> tower, int pid)
        {
            var best = new List<string>();
            double bs = 1e9;
            int team = R.TeamOf(r, pid);
            R.UseBoard(s, team);
            foreach (var o in s.Board)
            {
                if (!o.HasName)
                    continue;
                var full = R.FullOf(o);
                if (tower.Count > full.Count || !Same(full.GetRange(0, tower.Count), tower))
                    continue;
                double sc = o.Born;
                foreach (int id in s.Trays[team])
                    if (s.TrayOrder.Get(id, "") == o.Name && Ent(s, id) != null && !ReferenceEquals(BotTray(s, r, pid), Ent(s, id)))
                        sc += 100.0;   // a team-mate's tray is already on it
                if (tower.Count < full.Count)
                {
                    string nk = full[tower.Count];
                    var body = r.Bodies.Get(pid, null!);
                    if (nk != "patty" && NearestIng(s, r, pid, body != null ? body.Pos : Vector3.Zero, nk, -1, s.Bm.Get(pid, null!) ?? new CookBotBrain()) == null)
                        sc += 1000.0;
                }
                if (sc < bs)
                {
                    bs = sc;
                    best = full;
                }
            }
            return best;
        }

        /// <summary>game.gd:1836-1866 _nearest_ing.</summary>
        public static CkEnt? NearestIng(CkState s, CkRoster r, int pid, Vector3 bodyPos, string kind, int stage, CookBotBrain bm,
            bool ownBelt = false, int mine = 0)
        {
            CkEnt? best = null;
            double bd = 1e9;
            int team = R.TeamOf(r, pid);
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e == null || e.OnTray || e.Grabbers > 0 || e.Kind != kind)
                    continue;
                if (stage >= 0 && (e.State & 3) != stage)
                    continue;
                if (bm.Ban.Get(id, -1.0) > s.Clock)
                    continue;
                var pos = e.Pos;
                if (pos.Y < -0.5 || Math.Abs(pos.X) > 14.6 || Math.Abs(pos.Z) > 9.6)
                    continue;
                if (stage == 0 && R.OverGrill(e))
                    continue;   // already cooking (or dropping onto the grate)
                if (ownBelt && e.From != team)
                    continue;
                if (mine != 0 && (e.PlacedBy != 0 ? e.PlacedBy : e.LastToucher) != mine)
                    continue;
                double d = pos.DistanceTo(bodyPos);
                bool onBelt = pos.Y > 0.8 && Math.Abs(Math.Abs(pos.X) - R.BeltX) < 0.6 && pos.Z < -2.8;
                if (onBelt && (pos.Z < -4.2 || pos.X * R.Side(team) < 0.0))
                    continue;   // wait for it at the end of your own line
                if (pos.X * R.Side(team) < 0.0 && d > 4.0)
                    continue;   // loose on the other team's side: only when it's right there
                if (d < bd)
                {
                    bd = d;
                    best = e;
                }
            }
            return best;
        }

        // ================================================================== not carded in Core yet (CL-05 rest, CL-06)

        /// <summary>game.gd:1869-1888 _fetch.</summary>
        public static InputFrame Fetch(CkState s, CookBotView p, CookBotBrain bm, CookBotMind mind, double t, CkEnt e, CookBotCtx ctx)
        {
            if (mind.Goal != e.Eid)
            {
                mind.Goal = e.Eid;
                mind.Tries = 0;
            }
            var to = Flat(e.Pos - p.Pos);
            bool slow = Flat(p.Vel).LengthGd() < 0.4;
            if (to.LengthGd() < 0.8 || (to.LengthGd() < 1.3 && slow && t - (mind.NearT ?? t) > 0.4))
            {
                var r = AimAt(p.Pos, e.Pos, 2);
                // Bots aim as precisely as a player with a camera: take exactly the item they're reaching for.
                if (p.GrabEnt == 0 && !p.GrabLock && p.Knocked <= 0.0 && e.Pos.DistanceTo(p.Pos) < 1.6)
                    ctx.Grab(p.Pid, e.Eid);
                mind.Tries += 1;
                if (mind.Tries > 90)
                {
                    bm.Ban[e.Eid] = s.Clock + 6.0;
                    mind.Tries = 0;
                }
                return r;
            }
            if (to.LengthGd() >= 1.3)
                mind.NearT = t;
            return Walk(p.Pos, p.AimFlat, p.GrabEnt != 0, bm, t, e.Pos, 0.0, Vector3.Zero, ctx.G);
        }

        /// <summary>game.gd:1584-1606 bot_input (the caller returns {} outside the play phase).</summary>
        public static InputFrame BotInput(CkState s, CkRoster r, CookBotView p, double t, GdDict<int, CookBotMind> minds, CookBotCtx ctx)
        {
            if (!s.Bm.Has(p.Pid))
            {
                s.Bm[p.Pid] = new CookBotBrain { Pos = p.Pos, PosT = t, SideT = 0.0 };
                minds[p.Pid] = new CookBotMind { SigT = t, HoldT = t };
            }
            var bm = s.Bm[p.Pid];
            if (!minds.TryGetValue(p.Pid, out var mind))
                minds[p.Pid] = mind = new CookBotMind { SigT = t, HoldT = t };
            var rf = BotThink(s, r, p, bm, mind, t, ctx);
            // Carrying a tower: swing the aim round at a human pace instead of snapping it.
            if (p.HoldsTray && rf.Aim != Vector3.Zero)
            {
                var want = rf.Aim;
                double yaw = mind.Yaw ?? Math.Atan2(p.AimFlat.X, p.AimFlat.Z);
                yaw += GdMath.Clamp(GdMath.Wrapf(Math.Atan2(want.X, want.Z) - yaw, -Math.PI, Math.PI), -BotTurn / 60.0, BotTurn / 60.0);
                mind.Yaw = yaw;
                rf.Aim = new Vector3((float)Math.Sin(yaw), want.Y, (float)Math.Cos(yaw)).Normalized();
            }
            else
                mind.Yaw = null;
            // Edge buttons ({slap}, {use}) only for one call at a time.
            int b = (int)rf.Held;
            b &= ~(mind.Prev & 12);
            mind.Prev = b;
            rf.Held = (Buttons)b;
            return rf;
        }

        static InputFrame Still() => Frame(Vector2.Zero, Vector3.Zero, 0);
        static InputFrame Or(InputFrame f, int bits) { f.Held = (Buttons)((int)f.Held | bits); return f; }

        static int Count(List<string> l, string k)
        {
            int n = 0;
            foreach (var x in l)
                if (x == k)
                    n++;
            return n;
        }

        /// <summary>game.gd:1609-1814 _bot_think.</summary>
        public static InputFrame BotThink(CkState s, CkRoster r, CookBotView p, CookBotBrain bm, CookBotMind mind, double t, CookBotCtx ctx)
        {
            int pid = p.Pid;
            int team = R.TeamOf(r, pid);
            double sd = R.Side(team);
            R.UseBoard(s, team);
            CkEnt? held = p.GrabEnt != 0 ? (Ent(s, p.GrabEnt) ?? new CkEnt { Eid = p.GrabEnt }) : null;
            var tray = BotTray(s, r, pid);
            var g = ctx.G;
            // Stuck: no progress for 8 s -> drop everything and start over.
            string sig = (held != null ? held.Eid.ToString() : "-") + "|" + (tray != null ? tray.Eid.ToString() : "-") + "|"
                + (tray != null && s.Stacks.TryGetValue(tray.Eid, out var sl) ? sl.Count : 0);
            if (sig != mind.Sig)
            {
                mind.Sig = sig;
                mind.SigT = t;
            }
            if (t - mind.SigT > 8.0 && mind.Want != "wait")
            {
                mind.SigT = t;
                mind.Goal = -1;
                mind.Tries = 0;
                ctx.Resets[team] += 1;
                return Still();
            }
            // A bit of sabotage: one bot in four goes to slap the other team's tower now and then.
            if (held == null && CrewRole(s, r, pid, tray) >= 2 && GdMath.FMod(t + pid, 25.0) < 5.0)
            {
                CkEnt? et = null;
                double ed = 1e9;
                foreach (int id in s.Trays[1 - team])
                {
                    var e = Ent(s, id);
                    if (e != null && s.Stacks[e.Eid].Count > 0)
                    {
                        double d = e.Pos.DistanceTo(p.Pos);
                        if (d < ed)
                        {
                            ed = d;
                            et = e;
                        }
                    }
                }
                if (et != null)
                {
                    mind.Want = "sabotage";
                    var to = et.Pos - p.Pos;
                    if (new Vector2(to.X, to.Z).LengthGd() < 1.1)
                        return AimAt(p.Pos, et.Pos, 4);
                    return Walk(p.Pos, p.AimFlat, held != null, bm, t, et.Pos, 0.9, Vector3.Zero, g);
                }
            }
            if (tray == null)
            {
                mind.Want = "wait";
                return Walk(p.Pos, p.AimFlat, held != null, bm, t, new Vector3((float)(sd * R.TableX), 1, (float)(R.TableZ + 1.2)), 0.3, Vector3.Zero, g);
            }
            var tower = new List<string>();
            foreach (int id in s.Stacks.Get(tray.Eid, new List<int>()))
            {
                var e = Ent(s, id);
                if (e != null)
                    tower.Add(R.JKind(e));
            }
            // The crew on a tray sticks to one order while it's open and the tower still fits it.
            var order = new List<string>();
            string committed = s.TrayOrder.Get(tray.Eid, "");
            // Starved (the next layer hasn't been gettable for a while): let the crew pick again.
            if (s.TrayStarve.Get(tray.Eid, 0.0) > 6.0)
            {
                s.TrayStarve[tray.Eid] = 0.0;
                committed = "";
            }
            foreach (var o in s.Board)
            {
                if (o.HasName && o.Name == committed)
                {
                    var full = R.FullOf(o);
                    if (tower.Count <= full.Count && Same(full.GetRange(0, tower.Count), tower))
                        order = full;
                }
            }
            if (order.Count == 0)
            {
                order = FitOrderBot(s, r, tower, pid);
                R.UseBoard(s, team);
                s.TrayOrder[tray.Eid] = "";
                foreach (var o in s.Board)
                    if (o.HasName && Same(R.FullOf(o), order))
                        s.TrayOrder[tray.Eid] = o.Name!;
            }
            // Work the tray from whichever side of the table you're on (the back faces the belt).
            var trayFront = tray.Pos + new Vector3(0, 0, p.Pos.Z > tray.Pos.Z - 0.2f ? 1.0f : -1.0f);
            if (tray.Pos.DistanceTo(R.SlotPos(team, tray.Slot, s.Trays[team].Count)) > 1.5 && tray.Grabbers == 0)
                trayFront = tray.Pos + (p.Pos - tray.Pos).Normalized() * 1.0f;
            // Wrong layer on top: knock it off.
            if (order.Count == 0 && tower.Count > 0)
            {
                mind.Want = "swipe";
                if (held != null)
                    return Still();
                var d = Flat(tray.Pos - p.Pos);
                if (d.LengthGd() < 1.15)
                    return AimAt(p.Pos, tray.Pos, 8);
                return Walk(p.Pos, p.AimFlat, false, bm, t, trayFront, 0.15, Vector3.Zero, g);
            }
            bool complete = order.Count > 0 && tower.Count == order.Count;
            var remaining = order.GetRange(Math.Min(tower.Count, order.Count), order.Count - Math.Min(tower.Count, order.Count));
            // Roles on a tray (bots only): 0 = chef, 1 = griller, more = extra hands. A lone bot does both jobs.
            int role = CrewRole(s, r, pid, tray);
            bool solo = CrewSize(s, r, pid, tray) < 2;
            string next = !complete && tower.Count < order.Count ? order[tower.Count] : "";
            // ---- holding something
            if (held != null)
            {
                string hk = held.Kind == "" ? "" : R.JKind(held);
                if (held.Eid == tray.Eid)
                {
                    if (!complete)
                        return Still();
                    mind.Want = "serve";
                    var win = new Vector3((float)(sd * (R.WinX - 1.05)), 1, (float)R.WinZ);
                    return Or(Walk(p.Pos, p.AimFlat, true, bm, t, win, 0.0, new Vector3((float)sd, 0.05f, 0), g), 2);
                }
                if (hk == "raw")
                {
                    mind.Want = "patty";
                    var spot = GrillSpot(s, team);
                    var ph = held.Pos;
                    bool atSpot = Flat(p.Pos - spot).LengthGd() < 0.6;
                    if (!atSpot)
                        mind.SpotT = t;
                    if (atSpot && (R.InBox(ph, R.GrateLo + new Vector3(0.12f, -1, 0.1f), R.GrateHi + new Vector3(-0.12f, 1, -0.1f)) || t - (mind.SpotT ?? t) > 1.5))
                        return Frame(Vector2.Zero, new Vector3((float)-sd, 0, 0), 0);
                    return Or(Walk(p.Pos, p.AimFlat, true, bm, t, spot, 0.1, new Vector3((float)-sd, 0, 0), g), 2);
                }
                if (hk == "burnt")
                {
                    mind.Want = "throw";
                    CkBody? tgt = null;
                    double td = 6.0;
                    foreach (var q in r.Bodies.Values())
                    {
                        if (R.TeamOf(r, q.Pid) != team)
                        {
                            double d = q.Pos.DistanceTo(p.Pos);
                            if (d < td)
                            {
                                td = d;
                                tgt = q;
                            }
                        }
                    }
                    if (tgt != null)
                        return Or(AimAt(p.Pos, tgt.Pos + GdVec.Up * 0.5f, 4), 2);
                    return Still();
                }
                if (hk == next)
                {
                    mind.Want = hk;
                    var top = ctx.TopPoint(tray.Eid);
                    var ph = held.Pos;
                    if (Flat(ph - top).LengthGd() < R.SnapR - 0.05 && ph.Y - top.Y > R.SnapLo && ph.Y - top.Y < R.SnapHi)
                        return AimAt(p.Pos, tray.Pos, 8 | 2);
                    var fc = tray.Pos - p.Pos;
                    return Or(Walk(p.Pos, p.AimFlat, true, bm, t, trayFront, 0.1, new Vector3(fc.X, 0, fc.Z), g), 2);
                }
                if (remaining.Contains(hk) && t - mind.HoldT < 14.0)
                {
                    mind.Want = hk;   // a layer for later: hold it by the tray until it's its turn
                    var outv = (trayFront - tray.Pos).Normalized();
                    return Or(Walk(p.Pos, p.AimFlat, true, bm, t, trayFront + outv * 1.4f, 0.3, -outv, g), 2);
                }
                // Grabbed the wrong thing: toss it away from the tray.
                mind.Tries += 30;
                var away = Flat(p.Pos - tray.Pos);
                if (away.LengthGd() < 0.1)
                    away = new Vector2((float)-sd, 0);
                away = away.Normalized();
                return Frame(Vector2.Zero, new Vector3(away.X, 0.2f, away.Y).Normalized(), 2 | 4);
            }
            mind.HoldT = t;
            // ---- empty hands
            if (complete)
            {
                mind.Want = "serve";
                // Pick it up from the window side, so the carry doesn't sweep the tower across the table.
                var front = tray.Pos + new Vector3(0, 0, 1.0f);
                var d = Flat(tray.Pos - p.Pos);
                if (d.LengthGd() < 1.15 && p.Pos.Z > tray.Pos.Z + 0.3)
                    return AimAt(p.Pos, tray.Pos, 2);
                return Walk(p.Pos, p.AimFlat, false, bm, t, front, 0.1, Vector3.Zero, g);
            }
            // Patties this bot put on the grill (cooking) or has ready (cooked, loose): its own first.
            int cooking = 0, ready = 0;
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e == null || e.Kind != "patty" || e.OnTray || (e.PlacedBy != 0 ? e.PlacedBy : e.LastToucher) != pid)
                    continue;
                if ((e.State & 3) == 0 && R.OverGrill(e))
                    cooking += 1;
                else if ((e.State & 3) == 1)
                    ready += 1;
            }
            // Griller: a cooked patty is needed (now or later) -> take one off the grill; keep enough cooking.
            if (role == 1 || (solo && next == "patty"))
            {
                if (remaining.Contains("patty"))
                {
                    var cp = NearestIng(s, r, pid, p.Pos, "patty", 1, bm, false, pid) ?? NearestIng(s, r, pid, p.Pos, "patty", 1, bm);
                    if (cp != null)
                    {
                        mind.Want = "patty";
                        return Fetch(s, p, bm, mind, t, cp, ctx);
                    }
                }
                if (cooking + ready < Count(remaining, "patty") + (role == 1 ? 1 : 0))
                {
                    var rp = NearestIng(s, r, pid, p.Pos, "patty", 0, bm, true);
                    if (rp != null)
                    {
                        mind.Want = "raw";
                        return Fetch(s, p, bm, mind, t, rp, ctx);
                    }
                }
                if (role == 1 || next == "patty")
                {
                    mind.Want = "wait";
                    return Walk(p.Pos, p.AimFlat, false, bm, t, GrillSpot(s, team), 0.4, new Vector3((float)-sd, 0, 0), g);
                }
            }
            // Chef (and extra hands): the next layer. While the griller brings the patty, get the layer after it.
            if (next == "patty" && !solo)
            {
                for (int i = 1; i < remaining.Count; i++)
                {
                    string k = remaining[i];
                    if (k == "patty")
                        break;
                    var later = NearestIng(s, r, pid, p.Pos, k, -1, bm);
                    if (later != null)
                    {
                        mind.Want = k;
                        return Fetch(s, p, bm, mind, t, later, ctx);
                    }
                    break;
                }
            }
            if (next == "" || (next == "patty" && !solo))
            {
                mind.Want = "wait";
                var outv = (trayFront - tray.Pos).Normalized();
                return Walk(p.Pos, p.AimFlat, false, bm, t, trayFront + outv * 0.6f + new Vector3((float)(-sd * (role % 2 == 0 ? 1.4 : -1.4)), 0, 0), 0.4, Vector3.Zero, g);
            }
            var tg = NearestIng(s, r, pid, p.Pos, next, next == "patty" ? 1 : -1, bm);
            s.TrayStarve[tray.Eid] = tg != null ? 0.0 : s.TrayStarve.Get(tray.Eid, 0.0) + 1.0 / 60.0;
            if (tg != null)
            {
                mind.Want = next;
                return Fetch(s, p, bm, mind, t, tg, ctx);
            }
            mind.Want = "wait";
            return Walk(p.Pos, p.AimFlat, false, bm, t, new Vector3((float)(sd * R.BeltX + (role >= 2 ? 0.6 : 0.0) * -sd), 1, -2.4f), 0.3, new Vector3(0, 0, -1), g);
        }
    }
}
