using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CookoutLine
{
    /// <summary>A cookout bot's brain (game.gd:1588 _bm[pid]) as far as the helpers use it: where it was and when
    /// (pos, pos_t), the sidestep window and direction (side_t, side_dir: 1 until set), banned items (eid -&gt; until).
    /// The rest of the brain (goal, tries, prev, want, sig, sig_t, hold_t, spot_t, near_t, yaw) is card P4-CL-06.</summary>
    public sealed class CookBotBrain
    {
        public Vector3 Pos;
        public double PosT;
        public double SideT;
        public double SideDir = 1.0;
        public GdDict<int, double> Ban = new GdDict<int, double>();
    }

    /// <summary>
    /// games/cookout_line/game.gd bots, the pure helpers (card P4-CL-05): OBST, _nav (around one obstacle box
    /// at a time), _aim_at, _walk (with the stuck sidestep: one global randf), _grill_spot, _nearest_ing,
    /// _bot_tray, _crew / _crew_any / _crew_role / _crew_size, _fit_order with a bot.
    /// Not carded yet: _fetch, bot_input, _bot_think (P4-CL-06).
    /// The gate is `Modes.CookoutLine.CookBotsTests` (golden cookout_line/bots_nav, bots_crew).
    /// </summary>
    public static class CookBots
    {
        /// <summary>game.gd:1443 rad/s a bot turns while carrying a tower.</summary>
        public const double BotTurn = 3.0;

        /// <summary>game.gd:1445-1451 obstacle boxes (centre, half size): grill, prep tables, belts, window counters,
        /// order boards.</summary>
        public static readonly (Vector2 C, Vector2 H)[] Obst =
        {
            (new Vector2(0, 0), new Vector2(1.6f, 0.8f)),
            (new Vector2(-9.5f, 0.5f), new Vector2(1.4f, 0.6f)), (new Vector2(9.5f, 0.5f), new Vector2(1.4f, 0.6f)),
            (new Vector2(-11, -6), new Vector2(0.55f, 3.05f)), (new Vector2(11, -6), new Vector2(0.55f, 3.05f)),
            (new Vector2(-14.9f, 5), new Vector2(0.5f, 0.9f)), (new Vector2(14.9f, 5), new Vector2(0.5f, 0.9f)),
            (new Vector2(0, -5.1f), new Vector2(4.5f, 0.2f)),
        };

        /// <summary>game.gd:1483-1519 _nav: the next point to walk to from a toward b, around one box at a time.</summary>
        public static Vector3 Nav(Vector3 a, Vector3 b)
        {
            Vector2 a2 = new Vector2(a.X, a.Z);
            Vector2 b2 = new Vector2(b.X, b.Z);
            double bestD = 1e9;
            Vector3 best = b;
            foreach (var (c, h) in Obst)
            {
                if (CookRules.Inside(b2, c, h + new Vector2(0.3f, 0.3f)) || CookRules.Inside(a2, c, h + new Vector2(0.2f, 0.2f)))
                    continue;
                if (!CookRules.SegHits(a2, b2, c, h + new Vector2(0.3f, 0.3f)))
                    continue;
                float d = a2.DistanceTo(c);
                if (d >= bestD)
                    continue;
                bool picked = false;   // GDScript: pick != Vector2.INF (a pick was found)
                Vector2 pick = default;
                double pl = 1e9;
                Vector2 e = h + new Vector2(0.85f, 0.85f);
                float here = a2.DistanceTo(b2);
                for (int passN = 0; passN < 2; passN++)
                {
                    foreach (double sx in new[] { -1.0, 1.0 })
                    {
                        foreach (double sz in new[] { -1.0, 1.0 })
                        {
                            Vector2 k = c + new Vector2((float)(e.X * sx), (float)(e.Y * sz));
                            if (a2.DistanceTo(k) < 0.4 || CookRules.SegHits(a2, k, c, h + new Vector2(0.3f, 0.3f)))
                                continue;
                            if (passN == 0 && k.DistanceTo(b2) >= here)
                                continue;   // first try corners that get us closer
                            double l = (double)a2.DistanceTo(k) + (double)k.DistanceTo(b2);
                            if (l < pl)
                            {
                                pl = l;
                                pick = k;
                                picked = true;
                            }
                        }
                    }
                    if (picked)
                        break;
                }
                if (picked)
                {
                    bestD = d;
                    best = new Vector3(pick.X, b.Y, pick.Y);
                }
            }
            return best;
        }

        /// <summary>game.gd:1891-1897 _aim_at: stand still and aim at a point (from the body + 0.4 up), pressing b.</summary>
        public static InputFrame AimAt(Vector3 bodyPos, Vector3 at, int b)
        {
            Vector3 to = at - (bodyPos + GdVec.Up * 0.4f);
            Vector2 f = new Vector2(to.X, to.Z);
            Vector3 a = new Vector3(f.X, 0, f.Y).Normalized();
            if ((b & 4) != 0)
                a = new Vector3(f.X, (float)GdMath.Clamp(to.Y * 0.1, -0.2, 0.3), f.Y).Normalized();
            return new InputFrame { Move = Vector2.Zero, Aim = a, Held = (Buttons)b };
        }

        /// <summary>game.gd:1900-1929 _walk: toward `to` via _nav, sidestepping when stuck; sprint when far and empty-
        /// handed (<paramref name="holding"/> = p.grab_target != null).</summary>
        public static InputFrame Walk(Vector3 bodyPos, Vector3 aimFlat, bool holding, CookBotBrain bm, double t, Vector3 to, double stop,
            Vector3 face, GodotGlobalRandom g)
        {
            Vector3 pos = bodyPos;
            Vector3 way = Nav(pos, to);
            Vector2 d = (way - pos).Xz();
            Vector2 m = Vector2.Zero;
            if (d.LengthGd() > stop || way != to)
                m = d.Normalized() * (float)Math.Min(1.0, Math.Max(d.LengthGd() * 1.5, 0.35));
            // Bumped into something for a while: sidestep.
            if (t - bm.PosT > 1.0)
            {
                float moved = (pos - bm.Pos).Xz().LengthGd();
                bm.Pos = pos;
                bm.PosT = t;
                if (moved < 0.25 && m.LengthGd() > 0.3)
                {
                    bm.SideT = t + 0.6;
                    bm.SideDir = g.Randf() < 0.5 ? 1.0 : -1.0;
                }
            }
            if (t < bm.SideT)
                m = (m.Rotated(GdMath.PI * 0.5 * bm.SideDir) + m * 0.3f).LimitLength(1.0);
            Vector3 a = m.LengthGd() > 0.05 ? new Vector3(m.X, 0, m.Y).Normalized() : aimFlat;
            if (face != Vector3.Zero)
                a = face.Normalized();
            int b = !holding && d.LengthGd() > 4.0 ? 16 : 0;
            return new InputFrame { Move = m, Aim = a, Held = (Buttons)b };
        }

        /// <summary>game.gd:1821-1833 _grill_spot: where a team's bot stands to cook (a free row on its side).</summary>
        public static Vector3 GrillSpot(CkState s, int team)
        {
            double sd = CookRules.Side(team);
            foreach (double z in new[] { -0.38, 0.0, 0.38 })
            {
                bool free = true;
                foreach (int id in s.Ings.Keys())
                {
                    var e = s.Ents.Get(id, null!);
                    if (e != null && e.Kind == "patty" && CookRules.OnGrill(e)
                        && new Vector2((float)(e.Pos.X - sd * 1.25), (float)(e.Pos.Z - z)).LengthGd() < 0.4)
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

        /// <summary>game.gd:1522-1530 _bot_tray: the bot's tray (team members by pid, one tray each in turn), or null.</summary>
        public static CkEnt? BotTray(CkState s, CkRoster r, int pid)
        {
            int t = CookRules.TeamOf(r, pid);
            var ids = CookRules.TeamIds(r, t);
            GdSort.Natural(ids);
            int k = Math.Max(0, ids.IndexOf(pid));
            if (s.Trays[t].Count == 0)
                return null;
            return s.Ents.Get(s.Trays[t][k % s.Trays[t].Count], null!);
        }

        /// <summary>game.gd:1534-1540 _crew: the bots (pids in <see cref="CkState.Bm"/>) on this tray, sorted.</summary>
        public static List<int> Crew(CkState s, CkRoster r, int pid, CkEnt? tray)
        {
            int team = CookRules.TeamOf(r, pid);
            var crew = new List<int>();
            foreach (var q in r.Bodies.Values())
            {
                // team_players (mode.gd:651-656): teams.get(pid, -1) == team; no TeamOf for the others (it assigns).
                if (r.Teams.Get(q.Pid, -1) != team)
                    continue;
                if (s.Bm.Has(q.Pid) && ReferenceEquals(BotTray(s, r, q.Pid), tray))
                    crew.Add(q.Pid);
            }
            GdSort.Natural(crew);
            return crew;
        }

        /// <summary>game.gd:1543-1547 _crew_any: a bot on this tray, or 0.</summary>
        public static int CrewAny(CkState s, CkRoster r, CkEnt? tray)
        {
            foreach (int pid in s.Bm.Keys())
            {
                if (ReferenceEquals(BotTray(s, r, pid), tray))
                    return pid;
            }
            return 0;
        }

        /// <summary>game.gd:1550 _crew_role: this bot's place in its tray's crew (-1 when it is not on it).</summary>
        public static int CrewRole(CkState s, CkRoster r, int pid, CkEnt? tray) => Crew(s, r, pid, tray).IndexOf(pid);

        /// <summary>game.gd:1554 _crew_size: how many bots are on this tray.</summary>
        public static int CrewSize(CkState s, CkRoster r, int pid, CkEnt? tray) => Crew(s, r, pid, tray).Count;

        /// <summary>game.gd:1558-1581 _fit_order with a bot: like CookRules.FitOrder, but a team-mate's tray already
        /// on an order costs 100 and a next layer it can't get now costs 1000 (uses the bot's board, its
        /// <see cref="CkState.TrayOrder"/> and <see cref="NearestIng"/> with its brain, or an empty one).</summary>
        public static List<string> FitOrderBot(CkState s, CkRoster r, List<string> tower, int pid)
        {
            if (!r.Bodies.Has(pid))
                return CookRules.FitOrder(s, tower);   // p = null: the board as it stands
            int team = CookRules.TeamOf(r, pid);
            CookRules.UseBoard(s, team);
            var best = new List<string>();
            double bs = 1e9;
            foreach (var o in s.Board)
            {
                if (!o.HasName)
                    continue;
                var full = CookRules.FullOf(o);
                if (tower.Count > full.Count)
                    continue;
                bool fits = true;   // GDScript full.slice(0, tower.size()) != tower compares values
                for (int i = 0; i < tower.Count; i++)
                {
                    if (!string.Equals(full[i], tower[i], StringComparison.Ordinal))
                    {
                        fits = false;
                        break;
                    }
                }
                if (!fits)
                    continue;
                double sc = o.Born;
                foreach (int id in s.Trays[team])
                {
                    var e = s.Ents.Get(id, null!);
                    if (s.TrayOrder.Get(id, "") == o.Name && e != null && !ReferenceEquals(BotTray(s, r, pid), e))
                        sc += 100.0;   // a team-mate's tray is already on it
                }
                if (tower.Count < full.Count)
                {
                    string nk = full[tower.Count];
                    if (nk != "patty")
                    {
                        var bm = s.Bm.Has(pid) ? s.Bm[pid] : new CookBotBrain();
                        if (NearestIng(s, r, pid, r.Bodies[pid].Pos, nk, -1, bm) == null)
                            sc += 1000.0;
                    }
                }
                if (sc < bs)
                {
                    bs = sc;
                    best = full;
                }
            }
            return best;
        }

        /// <summary>game.gd:1836-1866 _nearest_ing: the nearest takeable ingredient of a kind (and stage), or null.</summary>
        public static CkEnt? NearestIng(CkState s, CkRoster r, int pid, Vector3 bodyPos, string kind, int stage, CookBotBrain bm,
            bool ownBelt = false, int mine = 0)
        {
            CkEnt? best = null;
            double bd = 1e9;
            int team = CookRules.TeamOf(r, pid);
            foreach (int id in s.Ings.Keys())
            {
                var e = s.Ents.Get(id, null!);
                if (e == null || e.OnTray || e.Grabbers > 0 || e.Kind != kind)
                    continue;
                if (stage >= 0 && (e.State & 3) != stage)
                    continue;
                if (bm.Ban.Get(id, -1.0) > s.Clock)
                    continue;
                Vector3 pos = e.Pos;
                if (pos.Y < -0.5 || Math.Abs(pos.X) > 14.6 || Math.Abs(pos.Z) > 9.6)
                    continue;
                if (stage == 0 && CookRules.OverGrill(e))
                    continue;   // already cooking (or dropping onto the grate)
                if (ownBelt && e.From != team)
                    continue;
                if (mine != 0 && (e.PlacedBy != 0 ? e.PlacedBy : e.LastToucher) != mine)
                    continue;
                float d = pos.DistanceTo(bodyPos);
                bool onBelt = pos.Y > 0.8 && Math.Abs(Math.Abs(pos.X) - CookRules.BeltX) < 0.6 && pos.Z < -2.8;
                if (onBelt && (pos.Z < -4.2 || pos.X * CookRules.Side(team) < 0.0))
                    continue;   // wait for it at the end of your own line
                if (pos.X * CookRules.Side(team) < 0.0 && d > 4.0)
                    continue;   // loose on the other team's side: only when it's right there
                if (d < bd)
                {
                    bd = d;
                    best = e;
                }
            }
            return best;
        }
    }
}
