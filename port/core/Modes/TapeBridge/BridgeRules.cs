using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.TapeBridge
{
    /// <summary>
    /// scripts/modes/tape_bridge.gd, the pure parts (cards 92 and 93): spawns and homes, the snap planner (sockets,
    /// plan: the ghost and where Use puts a piece), the wall cycle, the flood, the neighbour's junk, soggy and
    /// swept-away junk, falls, who's across, the winner, the timeout points and the HUD.
    /// Engine side (phase 4, on ModeBase): build_static, server_start (stakes, posts, junk piles, grills, coolers,
    /// water, the wall entity), place() (a physics shape query finds what to tape) and on_use_held around Plan,
    /// _mode_rules (raycasts: no jumping the drain, no standing on the post, no throwing the BBQ, grill mass by
    /// GrillKg), _over_deck, the wall entity's position (WallY) and net_flags, the client ghost, prompts, sounds,
    /// settings(), results_text (award lines), bots, labs.
    /// </summary>
    public static class BridgeRules
    {
        /// <summary>tape_bridge.gd:20 canal spans z in [-CANAL, CANAL].</summary>
        public const double Canal = 3.0;
        /// <summary>tape_bridge.gd:21 lane centre x per team.</summary>
        public static readonly double[] Lanes = { -6.0, 6.0 };
        /// <summary>tape_bridge.gd:22 stakes per bank, per lane.</summary>
        public static readonly double[] StakeDx = { -1.2, 0.0, 1.2 };
        /// <summary>tape_bridge.gd:23</summary>
        public const double PierDepth = 0.3;
        /// <summary>tape_bridge.gd:24</summary>
        public const double Round = 240.0;
        /// <summary>tape_bridge.gd:25 the flash flood starts here.</summary>
        public const double FloodAt = 150.0;
        /// <summary>tape_bridge.gd:26 m/s: the most horizontal speed you keep in the air over open water.</summary>
        public const double OpenMaxV = 3.5;
        /// <summary>tape_bridge.gd:28 grill kg for a team of 3+.</summary>
        public const double GrillBig = 55.0;
        /// <summary>tape_bridge.gd:29 ...and for a team of 1-2.</summary>
        public const double GrillSmall = 30.0;
        /// <summary>tape_bridge.gd:30</summary>
        public const double WaterStart = -1.6;
        /// <summary>tape_bridge.gd:31</summary>
        public static readonly Vector3 ZoneHalf = new Vector3(2.6f, 3.0f, 2.0f);
        /// <summary>tape_bridge.gd:33</summary>
        public const double WallClosed = 30.0;
        /// <summary>tape_bridge.gd:34</summary>
        public const double WallOpenT = 15.0;
        /// <summary>tape_bridge.gd:35 warnings + countdown ticks this long before it opens / closes.</summary>
        public const double WallWarn = 5.0;
        /// <summary>tape_bridge.gd:36</summary>
        public const double WallH = 5.0;
        /// <summary>tape_bridge.gd:37</summary>
        public const double WallThick = 0.4;
        /// <summary>tape_bridge.gd:38 entity y when it's sunk into the ground.</summary>
        public const double WallDownY = -(WallH + 0.05);
        /// <summary>tape_bridge.gd:39 people this close to the wall line get nudged off it before it rises.</summary>
        public const double WallClear = 0.75;
        /// <summary>mode.gd:71</summary>
        static readonly string[] TeamNames = { "RED", "BLUE" };

        // ------------------------------------------------------------------ card 92 (A)

        /// <summary>tape_bridge.gd:102-104 spawn_point: rows of three by your lane.</summary>
        public static Vector3 SpawnPoint(int team, int idx) => new Vector3((float)(Lanes[team] + ((idx / 2) % 3 - 1) * 1.3), 1.3f, (float)(6.0 + (idx / 6) * 1.3));

        /// <summary>tape_bridge.gd:107-108 _home: back by your lane (one randf_range draw).</summary>
        public static Vector3 Home(int t, GodotGlobalRandom g) => new Vector3((float)(Lanes[t] + g.RandfRange(-1.5, 1.5)), 1.3f, (float)(Canal + 3.0));

        /// <summary>tape_bridge.gd:111-112 _zone: the team's BBQ across the drain.</summary>
        public static Vector3 Zone(int t) => new Vector3((float)Lanes[t], 0.0f, (float)(-Canal - 5.0));

        /// <summary>tape_bridge.gd:116-117 _pile_x</summary>
        public static double PileX(int t) => GdMath.Sign(Lanes[t]) * 2.3;

        /// <summary>tape_bridge.gd:121-122 side_of: 0 = RED (x &lt; 0), 1 = BLUE.</summary>
        public static int SideOf(Vector3 pos) => pos.X < 0.0 ? 0 : 1;

        /// <summary>tape_bridge.gd:340-341 _bbq_home</summary>
        public static Vector3 BbqHome(int t, bool cooler) => new Vector3((float)(Lanes[t] + GdMath.Sign(Lanes[t]) * 2.7), cooler ? 0.3f : 0.6f, (float)(Canal + (cooler ? 7.8 : 5.5)));

        /// <summary>tape_bridge.gd:345-346 grill_kg</summary>
        public static double GrillKg(int n) => n <= 2 ? GrillSmall : GrillBig;

        /// <summary>tape_bridge.gd:457-461 _taken: a taped piece already sits there.</summary>
        public static bool Taken(IReadOnlyList<Vector3> taken, Vector3 c)
        {
            foreach (var t in taken)
                if (new Vector2(t.X - c.X, t.Z - c.Z).LengthGd() < 0.45 && Math.Abs(t.Y - c.Y) < 0.5)
                    return true;
            return false;
        }

        /// <summary>tape_bridge.gd:373-385 sockets: every snap point (stake and post sockets; both ends of taped junk),
        /// in entity order, skipping <paramref name="skip"/>.</summary>
        public static List<TbSocket> Sockets(IEnumerable<TbEnt> ents, TbEnt? skip)
        {
            var o = new List<TbSocket>();
            foreach (var e in ents)
            {
                if (e == skip)
                    continue;
                if (e.Sock != null)
                {
                    foreach (var off in e.Sock)
                        o.Add(new TbSocket(e.Pos + off, e, false));
                }
                else if (e.Span != null && e.State > 0)
                {
                    Vector3 sp = e.Span.Value;
                    foreach (double sx in new[] { -1.0, 1.0 })
                        o.Add(new TbSocket(e.ToGlobal(new Vector3((float)(sx * (sp.X * 0.5 - 0.2)), (float)(sp.Y * 0.5), 0f)), e, true));
                }
            }
            return o;
        }

        /// <summary>tape_bridge.gd:392-454 plan: where the held piece would go (null = nowhere): the support nearest the
        /// spot in front of you, and a far support in range and roughly in the aim (then it spans both).</summary>
        public static TbPlan? Plan(Vector3 pos, Vector3 aim, TbEnt? piece, IReadOnlyList<TbEnt> ents)
        {
            if (piece == null || piece.Span == null)
                return null;
            Vector3 sp = piece.Span.Value;
            double L = sp.X;
            var af = new Vector3(aim.X, 0f, aim.Z);
            if (af.LengthGd() < 0.1)
                return null;
            af = af.Normalized();
            Vector3 reach = pos + af * 1.4f;
            double feet = pos.Y - 0.85;
            var socks = Sockets(ents, piece);
            var taken = new List<Vector3>();
            foreach (var e in ents)
                if (e != piece && e.Span != null && e.State > 0)
                    taken.Add(e.Pos);
            TbSocket? bestA = null;
            TbSocket? bestB = null;
            double bestS = 1e9;
            foreach (var a in socks)
            {
                double da = new Vector2(a.P.X - reach.X, a.P.Z - reach.Z).LengthGd() + (a.Junk ? 0.3 : 0.0);
                if (da > 2.0 || Math.Abs(a.P.Y - feet) > 1.5)
                    continue;
                TbSocket? b = null;
                double bs = 1e9;
                foreach (var s in socks)
                {
                    if (s.B == a.B)
                        continue;
                    Vector3 v = s.P - a.P;
                    double h = new Vector2(v.X, v.Z).LengthGd();
                    if (h < 0.45 * L || h > L - 0.25 || Math.Abs(v.Y) > 0.7)
                        continue;
                    float hf = (float)h;
                    double ang = af.AngleTo(new Vector3(v.X / hf, 0f, v.Z / hf));
                    if (ang > GdMath.DegToRad(35.0))
                        continue;
                    if (Taken(taken, (a.P + s.P) * 0.5f))
                        continue;
                    double sc = ang + Math.Abs(h - (L - 0.5)) * 0.15 + Math.Abs(v.X) / h * 0.4 + (s.Junk ? 0.2 : 0.0);
                    if (sc < bs)
                    {
                        bs = sc;
                        b = s;
                    }
                }
                if (b == null && Taken(taken, a.P + af * (float)(L * 0.5 - 0.25)))
                    continue;
                double total = da + (b != null ? bs * 0.5 : 1.2);
                if (total < bestS)
                {
                    bestS = total;
                    bestA = a;
                    bestB = b;
                }
            }
            if (bestA == null)
                return null;
            Vector3 dir = af;
            Vector3 center = bestA.P + af * (float)(L * 0.5 - 0.25);
            if (bestB != null)
            {
                dir = (bestB.P - bestA.P).Normalized();
                center = (bestA.P + bestB.P) * 0.5f;
            }
            Vector3 z = dir.Cross(GdVec.Up).Normalized();
            Vector3 y = z.Cross(dir);
            center += y * (float)(sp.Y * 0.5 + 0.015);
            return new TbPlan(bestA, bestB, dir, y, z, center, bestB != null);
        }

        // ------------------------------------------------------------------ card 93 (B)

        /// <summary>tape_bridge.gd:134-135 wall_left: seconds until the wall changes.</summary>
        public static double WallLeft(TbState s) => Math.Max(0.0, (s.WallOpen ? WallOpenT : WallClosed) - s.WallT);

        /// <summary>tape_bridge.gd:138-156 _wall_tick: the cycle, the 5 s warning (closing only), the wall sliding
        /// (WallY: down at 4 m/s, up at 9 m/s).</summary>
        public static void WallTick(TbState s, IReadOnlyList<TbBody> players, double dt, GodotGlobalRandom g)
        {
            s.WallT += dt;
            double left = WallLeft(s);
            if (left <= WallWarn && !s.WallWarned)
            {
                s.WallWarned = true;
                if (s.WallOpen)
                    s.Log.Add(new TbCall("say", Text: "WALL CLOSES IN 5", Big: true));
            }
            if (left <= 0.0)
            {
                if (s.WallOpen)
                    CloseWall(s, players, g);
                else
                    OpenWall(s);
            }
            double want = s.WallOpen ? WallDownY : 0.0;
            double y = s.WallY;
            y = GdMath.MoveToward(y, want, dt * (s.WallOpen ? 4.0 : 9.0));
            s.WallY = (float)y;
        }

        /// <summary>tape_bridge.gd:159-167 _open_wall</summary>
        public static void OpenWall(TbState s)
        {
            s.WallOpen = true;
            s.WallT = 0.0;
            s.WallWarned = false;
            s.WallOpens += 1;
            s.Log.Add(new TbCall("say", Text: "WALL DOWN", Big: true));
        }

        /// <summary>tape_bridge.gd:170-219 _close_wall: anyone on the wrong half goes home (letting go), anyone on the
        /// line steps off it; loose junk across the line is pushed off it; a BBQ prop on the wrong half goes home.</summary>
        public static void CloseWall(TbState s, IReadOnlyList<TbBody> players, GodotGlobalRandom g)
        {
            s.WallOpen = false;
            s.WallT = 0.0;
            s.WallWarned = false;
            foreach (var p in players)
            {
                int t = p.Team;
                if (t < 0)
                    continue;
                double sg = GdMath.Sign(Lanes[t]);
                double x = p.Pos.X * sg;
                if (x < 0.0)
                {
                    s.SentHome[p.Pid] = s.SentHome.Get(p.Pid, 0) + 1;
                    if (p.Grab != 0)
                    {
                        s.Log.Add(new TbCall("release", p.Pid));
                        p.Grab = 0;
                    }
                    s.Log.Add(new TbCall("respawn", p.Pid, V: Home(t, g)));
                }
                else if (x < WallClear)
                {
                    Vector3 gp = p.Pos;
                    s.Log.Add(new TbCall("respawn", p.Pid, V: gp.Y > -0.5 ? new Vector3((float)(sg * WallClear), (float)Math.Max(gp.Y, 1.0), gp.Z) : Home(t, g)));
                }
            }
            foreach (int id in s.Junk)
            {
                if (!s.Ents.TryGetValue(id, out var e) || e.State > 0)
                    continue;
                Vector3 span = e.Span!.Value;
                double reach = Math.Abs(e.BX.X) * span.X * 0.5 + Math.Abs(e.BZ.X) * span.Z * 0.5 + WallThick * 0.5 + 0.05;
                double ex = e.Pos.X;
                if (Math.Abs(ex) < reach && e.Pos.Y > -1.0)
                {
                    double sx = Math.Abs(ex) > 0.01 ? GdMath.Sign(ex) : (g.Randf() < 0.5 ? 1.0 : -1.0);
                    e.Pos = new Vector3((float)(sx * (reach + 0.05)), (float)(e.Pos.Y + 0.1), e.Pos.Z);
                    e.Vel = Vector3.Zero;
                }
            }
            for (int t = 0; t < 2; t++)
            {
                foreach (int id in new[] { s.Grills[t], s.Coolers[t] })
                {
                    if (!s.Ents.TryGetValue(id, out var e))
                        continue;
                    if (e.Pos.X * GdMath.Sign(Lanes[t]) < 0.0)
                    {
                        foreach (var q in players)
                        {
                            if (q.Grab == id)
                            {
                                s.Log.Add(new TbCall("release", q.Pid));
                                q.Grab = 0;
                            }
                        }
                        Reset(s, e, BbqHome(t, id == s.Coolers[t]));
                    }
                    else if (Math.Abs(e.Pos.X) < 0.8)
                        e.Pos.X = (float)(GdMath.Sign(Math.Abs(e.Pos.X) > 0.01 ? e.Pos.X : 1.0) * 0.85);
                }
            }
            s.Log.Add(new TbCall("say", Text: "WALL UP", Big: true));
        }

        static void Reset(TbState s, TbEnt e, Vector3 at)
        {
            s.Log.Add(new TbCall("reset", e.Eid, V: at));
            e.Pos = at;
            e.Vel = Vector3.Zero;
        }

        static List<TbBody> TeamPlayers(IReadOnlyList<TbBody> players, int t)
        {
            var o = new List<TbBody>();
            foreach (var p in players)
                if (p.Team == t)
                    o.Add(p);
            return o;
        }

        /// <summary>tape_bridge.gd:651-718 server_tick without the round clock, labs and _mode_rules: the wall, the
        /// flood (WaterY; "FLASH FLOOD"), the neighbour's plank every 35 s (a randf() for its colour, then a
        /// randf_range for its x), swept-away and soggy junk, falls into the water, BBQ props in the water, who's
        /// across and the winner.</summary>
        public static void ServerTick(TbState s, IReadOnlyList<TbBody> players, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            s.T += dt;
            WallTick(s, players, dt, g);
            double k = GdMath.Clamp(s.T / Round, 0.0, 1.0);
            double kf = FloodAt / Round;
            s.WaterY = k < kf ? GdMath.Lerp(WaterStart, -0.25, k / kf) : GdMath.Lerp(-0.25, 0.14, (k - kf) / (1.0 - kf));
            if (!s.FloodSaid && k >= kf)
            {
                s.FloodSaid = true;
                s.Log.Add(new TbCall("say", Text: "FLASH FLOOD", Big: true));
            }
            s.JunkT -= dt;
            if (s.JunkT <= 0.0)
            {
                s.JunkT = 35.0;
                for (int t = 0; t < 2; t++)
                {
                    g.Randf();
                    var at = new Vector3((float)(PileX(t) + g.RandfRange(-0.4, 0.4)), 3.0f, (float)(Canal + 6.0));
                    var j = new TbEnt { Eid = spawnEid(), Span = new Vector3(3.4f, 0.12f, 0.5f), Pos = at, Mass = 14.0, Vel = new Vector3(0, 0, -1) };
                    s.Ents[j.Eid] = j;
                    s.Junk.Add(j.Eid);
                    s.Log.Add(new TbCall("spawn", j.Eid, V: at, Text: "Plank"));
                }
            }
            foreach (int id in new List<int>(s.Junk))
            {
                if (!s.Ents.TryGetValue(id, out var e))
                {
                    s.Junk.Remove(id);
                    continue;
                }
                if (e.State > 0 && e.Taped == 0)
                    e.State = 0;
                bool inCanal = Math.Abs(e.Pos.Z) < Canal - 0.1;
                if (e.State == 0 && inCanal && e.Pos.Y < s.WaterY + 0.05)
                {
                    s.Wet[id] = s.Wet.Get(id, 0.0) + dt;
                    if (s.Wet[id] > 1.0)
                    {
                        s.Lost += 1;
                        s.Junk.Remove(id);
                        s.Log.Add(new TbCall("untape", id, 0));
                        s.Log.Add(new TbCall("despawn", id));
                        s.Ents.Remove(id);
                    }
                    continue;
                }
                s.Wet.Remove(id);
                if (e.State > 0 && e.Pos.Y < s.WaterY + 0.03)
                {
                    s.Sog[id] = s.Sog.Get(id, 0.0) + dt;
                    if (s.Sog[id] > 2.5)
                    {
                        s.Sog.Remove(id);
                        s.Log.Add(new TbCall("untape", id, 0));
                        e.State = 0;
                    }
                }
                else
                    s.Sog.Remove(id);
            }
            foreach (var p in players)
                if (Math.Abs(p.Pos.Z) < Canal - 0.2 && p.Pos.Y < s.WaterY + 0.4)
                    OnPlayerFell(s, p, g);
            for (int t = 0; t < 2; t++)
            {
                foreach (int id in new[] { s.Grills[t], s.Coolers[t] })
                {
                    if (s.Ents.TryGetValue(id, out var e) && Math.Abs(e.Pos.Z) < Canal - 0.2 && e.Pos.Y < s.WaterY + 0.15)
                        OnPropFell(s, players, e, g);
                }
            }
            for (int t = 0; t < 2; t++)
            {
                s.Across[t] = 0;
                var team = TeamPlayers(players, t);
                foreach (var p in team)
                    if (IsAcross(p))
                        s.Across[t] += 1;
                if (s.Winner < 0 && team.Count > 0 && s.Across[t] == team.Count && InZone(s, s.Grills[t], t) && InZone(s, s.Coolers[t], t))
                {
                    s.Winner = t;
                    s.Log.Add(new TbCall("say", Text: GdFormat.F("%s TEAM IS EATING!", TeamNames[t]), Big: true));
                }
            }
        }

        /// <summary>tape_bridge.gd:721-722 _is_across</summary>
        public static bool IsAcross(TbBody p) => p.Pos.Z < -Canal - 0.3 && p.Pos.Y > -0.5;

        /// <summary>tape_bridge.gd:725-730 _in_zone: the prop is at team t's BBQ.</summary>
        public static bool InZone(TbState s, int id, int t)
        {
            if (!s.Ents.TryGetValue(id, out var e))
                return false;
            Vector3 d = e.Pos - Zone(t);
            return Math.Abs(d.X) < ZoneHalf.X && Math.Abs(d.Z) < ZoneHalf.Z && e.Pos.Y > -0.5;
        }

        /// <summary>tape_bridge.gd:735-738 _points: the timeout score (share across + 0.5 per BBQ prop home).</summary>
        public static double Points(TbState s, IReadOnlyList<TbBody> players, int t)
        {
            int n = TeamPlayers(players, t).Count;
            double share = n > 0 ? (double)s.Across[t] / n : 0.0;
            return share + (InZone(s, s.Grills[t], t) ? 0.5 : 0.0) + (InZone(s, s.Coolers[t], t) ? 0.5 : 0.0);
        }

        /// <summary>tape_bridge.gd:813-816 on_player_fell: a dunk, back home.</summary>
        public static void OnPlayerFell(TbState s, TbBody p, GodotGlobalRandom g)
        {
            s.Dunks[p.Pid] = s.Dunks.Get(p.Pid, 0) + 1;
            s.Log.Add(new TbCall("respawn", p.Pid, V: Home(Math.Max(0, p.Team), g)));
        }

        /// <summary>tape_bridge.gd:819-833 on_prop_fell: a grill or cooler goes back by its lane (untaped, let go;
        /// randf_range for x); junk is lost; then mode.gd's on_prop_fell ("prop_fell") for anything but the BBQ.</summary>
        public static void OnPropFell(TbState s, IReadOnlyList<TbBody> players, TbEnt prop, GodotGlobalRandom g)
        {
            for (int t = 0; t < 2; t++)
            {
                if (prop.Eid == s.Grills[t] || prop.Eid == s.Coolers[t])
                {
                    s.Log.Add(new TbCall("untape", prop.Eid, 0));
                    foreach (var q in players)
                    {
                        if (q.Grab == prop.Eid)
                        {
                            s.Log.Add(new TbCall("release", q.Pid));
                            q.Grab = 0;
                        }
                    }
                    Reset(s, prop, new Vector3((float)(Lanes[t] + g.RandfRange(-1, 1)), 0.8f, (float)(Canal + 6.0)));
                    return;
                }
            }
            if (s.Junk.Contains(prop.Eid))
            {
                s.Lost += 1;
                s.Junk.Remove(prop.Eid);
                s.Log.Add(new TbCall("untape", prop.Eid, 0));
            }
            s.Log.Add(new TbCall("prop_fell", prop.Eid));
        }

        /// <summary>tape_bridge.gd:836-842 on_untape: ripping the other team's tape counts (no golden case).</summary>
        public static void OnUntape(TbState s, int state, int by, IReadOnlyList<TbBody> players)
        {
            if (state <= 0)
                return;
            foreach (var p in players)
                if (p.Pid == by && p.Team != state - 1)
                    s.Rips[by] = s.Rips.Get(by, 0) + 1;
        }

        /// <summary>tape_bridge.gd:856-865 hud: the centre countdown in the wall's last 5 s, and the chips line
        /// ("WALL UP 12  ·  RED 1/2 +½  ·  BLUE 0/2").</summary>
        public static (string Center, string Chips) Hud(TbState s, IReadOnlyList<TbBody> players)
        {
            double left = WallLeft(s);
            string center = "";
            if (left <= WallWarn)
                center = GdFormat.F(s.WallOpen ? "WALL UP IN %d" : "WALL DOWN IN %d", GdMath.CeilI(left));
            var chips = new List<string> { GdFormat.F(s.WallOpen ? "WALL DOWN %d" : "WALL UP %d", GdMath.CeilI(left)) };
            for (int t = 0; t < 2; t++)
            {
                int bbq = (InZone(s, s.Grills[t], t) ? 1 : 0) + (InZone(s, s.Coolers[t], t) ? 1 : 0);
                chips.Add(GdFormat.F("%s %d/%d%s", TeamNames[t], s.Across[t], TeamPlayers(players, t).Count,
                    bbq == 2 ? " +BBQ" : (bbq == 1 ? " +½" : "")));
            }
            return (center, string.Join("  ·  ", chips));
        }
    }
}
