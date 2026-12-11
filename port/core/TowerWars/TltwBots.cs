using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>A Team LTW bot's errand (team_line_tower_wars.gd br.act: {"type": "build", "L", "ci", "k", "t", "up", "b"}).</summary>
    public sealed class TltwBotAct
    {
        public int L;
        public int Ci;
        public int K;
        public double T;        // how long it has been walking to it
        public bool Up;         // act.get("up", false): upgrade (or branch) the tower there
        public int B = -1;      // "b" (-1 = no such key; act.get("b", 0) reads it as 0)
    }

    /// <summary>One slot's bot memory (team_line_tower_wars.gd s.brain; "leak_t" stays on the slot: TltwSlot.LeakT).</summary>
    public sealed class TltwBrain
    {
        public double Think;
        public TltwBotAct? Act;     // null = {}
        public Vector3 Goal;
        public int Pb;              // last tick's buttons
        public double Stuck;
        public List<int>? Fav;      // "fav" (null = no key yet)
    }

    /// <summary>
    /// Team Line Tower Wars' bots (scripts/modes/team_line_tower_wars.gd:1845-2124): they walk their yard to each maze
    /// piece (around the towers), send across the street, buy HOA items when rich, and slap pests walking past. Unlike
    /// LTW, a bot without a body does nothing (p == null). Global randf / randi draws come from m.Rand in the GDScript's
    /// order. Wire: <c>new TltwBots(m, body).Attach()</c> sets m.BotsTick (TltwRules.Step calls it). Card P4-TW-21.
    /// </summary>
    public sealed class TltwBots
    {
        public readonly TltwMatch M;
        /// <summary>The bodies: positions, velocity, knocked, facing, and the input it presses.</summary>
        public ITltwBotBody? Body;
        /// <summary>_bots_on (bots.gd on(), read at the start).</summary>
        public bool BotsOn = true;
        /// <summary>s.brain per yard index L.</summary>
        public readonly GdDict<int, TltwBrain> Brains = new GdDict<int, TltwBrain>();

        public TltwBots(TltwMatch m, ITltwBotBody? body, bool botsOn = true)
        {
            M = m;
            Body = body;
            BotsOn = botsOn;
        }

        /// <summary>Sets m.BotsTick to this brain's Tick. Returns this.</summary>
        public TltwBots Attach()
        {
            M.BotsTick = Tick;
            return this;
        }

        /// <summary>s.brain = {} (a human took the slot, or a bot took a human's: _take_bot_slot :782, _slots_tick :835).</summary>
        public void Forget(int L)
        {
            Brains.Remove(L);
            var s = M.Slots[L];
            if (s != null)
                s.LeakT = null;
        }

        /// <summary>team_line_tower_wars.gd:1867-1870 _bots_tick.</summary>
        public void Tick(double dt)
        {
            foreach (var s in M.Slots)
            {
                if (s != null && ((s.Bot && BotsOn) || (s.Pid == 1 && M.Autopilot) || M.IsBot(s.Pid)))
                    Bot(s, dt);
            }
        }

        static Vector3 CellPos(int L, int ci)
        {
            Vector2 v = TltwGrid.CellXz(L, ci);
            return new Vector3(v.X, 0f, v.Y);
        }

        static bool Near2(Vector3 a, Vector3 b, double r)
        {
            return new Vector2(a.X - b.X, a.Z - b.Z).LengthSquared() < r * r;
        }

        /// <summary>team_line_tower_wars.gd:314-315 _pad_pos.</summary>
        public static Vector3 PadPos(int L, int k)
        {
            return new Vector3((float)(TltwGrid.LaneX(L) + TltwSetup.PadX[k % TltwSetup.PadX.Length]), 0f, (float)TltwSetup.PatioZ);
        }

        /// <summary>team_line_tower_wars.gd:1873-1927 _bot: think now and then, walk to the errand and do it, get unstuck,
        /// slap a pest walking past, and press the input.</summary>
        public void Bot(TltwSlot s, double dt)
        {
            Vector3? pp = Body?.PosOf(s.Pid);
            if (pp == null)
                return;
            var body = Body!;
            if (!Brains.Has(s.L))
            {
                Brains[s.L] = new TltwBrain
                {
                    Think = M.Rand.RandfRange(0.5, 2.0),
                    Act = null,
                    Goal = new Vector3((float)TltwGrid.LaneX(s.L), 0f, (float)(TltwSetup.PatioZ + 1.0)),
                    Pb = 0,
                    Stuck = 0.0,
                };
                if (s.LeakT == null)
                    s.LeakT = -99.0;   // (merge keeps a leak_t that's already there)
            }
            var br = Brains[s.L];
            br.Think -= dt;
            if (br.Think <= 0.0)
            {
                br.Think = M.Rand.RandfRange(1.0, 2.2) / Math.Sqrt(M.Pace);
                BotPlan(s, br);
            }
            var act = br.Act;
            if (act != null)
            {
                int L = act.L;
                int ci = act.Ci;
                Vector3 cp = CellPos(L, ci);
                act.T += dt;
                if (Near2(pp.Value, cp, 3.2) || act.T > 8.0 / Math.Sqrt(M.Pace))
                {
                    if (M.Grid[L][ci] == 0)
                        TltwRules.Build(M, s, L, ci, act.K);
                    else if (M.Towers.Has(L * TltwGrid.N + ci) && act.Up)
                        TltwRules.Upgrade(M, s, L * TltwGrid.N + ci, act.B < 0 ? 0 : act.B);
                    br.Act = null;
                }
                else
                {
                    br.Goal = WalkNext(L, pp.Value, ci);
                }
            }
            Vector3 pos = pp.Value;
            var to = new Vector3(br.Goal.X - pos.X, 0f, br.Goal.Z - pos.Z);
            Vector2 mv = Vector2.Zero;
            if (to.LengthGd() > 0.4)
                mv = new Vector2(to.X, to.Z).Normalized() * 0.85f;
            int b = 0;
            Vector3 vel = body.VelocityOf(s.Pid);
            float hv = new Vector2(vel.X, vel.Z).LengthGd();
            if (mv.LengthGd() > 0.3 && hv < 0.4 && body.KnockedOf(s.Pid) <= 0.0)
                br.Stuck += dt;
            else
                br.Stuck = Math.Max(0.0, br.Stuck - dt);
            if (br.Stuck > 1.0)
            {
                br.Stuck = 0.0;
                if ((br.Pb & 1) == 0)
                    b |= 1;
                mv = new Vector2(-mv.Y, mv.X);
            }
            // Slap a pest that walks right past.
            if (M.Rand.Randf() < 0.05)
            {
                // [UNSURE] teams.get(s.pid, -1): the mode's team of the pid; a slot's player is on its yard's team.
                int team = s.L / TltwGrid.MaxLanes;
                foreach (var kv in M.Creeps)
                {
                    var cr = kv.Value;
                    if (cr.L / TltwGrid.MaxLanes == team && !cr.Air && new Vector2((float)(cr.X - pos.X), (float)(cr.Z - pos.Z)).LengthGd() < 1.4)
                    {
                        if ((br.Pb & 4) == 0)
                            b |= 4;
                        mv = new Vector2((float)(cr.X - pos.X), (float)(cr.Z - pos.Z)).Normalized() * 0.3f;
                        break;
                    }
                }
            }
            br.Pb = b;
            Vector3 aim = mv.LengthGd() > 0.1 ? new Vector3(mv.X, 0f, mv.Y).Normalized() : body.FacingOf(s.Pid);
            body.Press(s.Pid, mv, aim, b);
        }

        /// <summary>team_line_tower_wars.gd:1930-2029 _bot_plan: HOA buys when rich, sends (the top two open tiers, what the
        /// yard across is weak against), else the next maze piece, the cheapest upgrade, research, branches.</summary>
        public void BotPlan(TltwSlot s, TltwBrain br)
        {
            if (br.Act != null)
                return;
            int L = s.L;
            int t = L / TltwGrid.MaxLanes;
            bool leaking = M.Clock - (s.LeakT ?? -99.0) < 20.0 / M.Pace;
            double spentB = s.SpentB;
            double spentS = M.SentGold.Get(s.Pid, 0);
            double share = leaking ? 0.15 : (TowersIn(M, L) >= 16 ? 0.5 : 0.35);
            bool opening = TowersIn(M, L) < 6;
            // Team buys when rich.
            if (s.Gold > 260 && M.Rand.Randf() < 0.35)
            {
                int k = new[] { 0, 2, 1 }[M.Rand.Randi() % 3];
                if (k == 1 && M.Tlives[t] > M.MaxLives[t] * 0.6)
                    k = 0;
                if (TltwRules.Hoa(M, s, t, k) == "")
                    return;
            }
            if (M.Tlives[t] < M.MaxLives[t] * 0.35 && s.Gold > 60 && M.FlamingosBought[t] < TltwTables.FlamingoMax && M.Rand.Randf() < 0.3)
                TltwRules.Hoa(M, s, t, 1);
            // Send?
            bool rich = s.Gold > 250.0 && !leaking;
            if ((!opening && spentS < (spentS + spentB) * share + 1.0) || rich)
            {
                TltwRules.StockInit(s);
                // The top two open send tiers (late, tier I just clogs the gate); often save for the newest one.
                int top = 0;
                for (int ti = 0; ti < TltwSetup.Tiers; ti++)
                {
                    if (M.Clock >= TltwRules.UnlockAt(M, ti * TltwTables.TierN))
                        top = ti;
                }
                int lo = M.Rand.Randf() < 0.45 ? top - 1 : top;
                // Send what the yard across is weak against (its towers' damage types vs the pest's armour; WC3).
                var vs = DefenceVs(M, L);
                for (int n = 0; n < (rich ? 3 : 1); n++)
                {
                    int best = -1;
                    double bw = 0.0;
                    for (int k = 0; k < TltwTables.Creeps.Length; k++)
                    {
                        var u = TltwTables.Creeps[k];
                        if (k / TltwTables.TierN >= lo && M.Clock >= TltwRules.UnlockAt(M, k) && u.Cost <= s.Gold * 0.8 && s.Stock![k] > 0)
                        {
                            double mm = vs.Get(u.Arm, 1.0);
                            double w = (1.0 + u.Cost / 30.0) / Math.Max(0.4, mm * mm) * M.Rand.RandfRange(0.7, 1.3);
                            if (w > bw)
                            {
                                bw = w;
                                best = k;
                            }
                        }
                    }
                    if (best < 0)
                        break;
                    if (TltwRules.Send(M, s, L, best) == "")
                        br.Goal = PadPos(L, best) + new Vector3(0f, 0f, 0.3f);
                }
                return;
            }
            // Build the next maze piece (or upgrade).
            int race = s.Race;
            foreach (var item in s.Plan)
            {
                int ci = item.Row * TltwGrid.Cols + item.Col;
                if (M.Grid[L][ci] != 0)
                    continue;
                int bk0 = TltwRules.RoleKind(race, item.Role);
                long cost = ((long[])TltwTables.Towers[bk0]["cost"]!)[0];
                if (s.Gold < cost)
                    return;
                if (TltwRules.BuildProblem(M, L, ci) != "")
                    continue;
                s.SpentB = spentB + cost;
                br.Act = new TltwBotAct { L = L, Ci = ci, K = bk0, T = 0.0 };
                return;
            }
            double candPri = 0.0;
            int candKey = -1;
            foreach (var kv in M.Towers)
            {
                var tw = kv.Value;
                if (tw.L != L || tw.Lvl >= 3 || TltwRules.IsBusy(tw))
                    continue;
                int tsl = TltwRules.SlotOf(tw.K);
                int trc = TltwRules.RaceOfKind(tw.K);
                double pri = tw.Lvl * 10.0 - (tsl == 2 || (trc > 0 && tsl == 1) ? 6.0 : ((trc == 0 && tsl == 1) || (trc > 0 && tsl == 3) ? 3.0 : 0.0));
                if (candKey < 0 || pri < candPri)
                {
                    candPri = pri;
                    candKey = kv.Key;
                }
            }
            if (candKey >= 0)
            {
                var tw = M.Towers[candKey];
                long cost = ((long[])TltwTables.Towers[tw.K]["cost"]!)[tw.Lvl];
                if (s.Gold >= cost)
                {
                    s.SpentB = spentB + cost;
                    br.Act = new TltwBotAct { L = L, Ci = tw.Ci, K = tw.K, Up = true, T = 0.0 };
                }
                return;
            }
            // Everything in the yard is level 3: research what we have most of, then branch (a favourite per tower).
            TltwRules.ResInit(s);
            if (br.Fav == null)
            {
                br.Fav = new List<int>();
                for (int k = 0; k < TltwTables.Towers.Count; k++)
                    br.Fav.Add((int)(M.Rand.Randi() % 2));
            }
            var n3 = new int[TltwTables.Towers.Count];
            foreach (var kv in M.Towers)
            {
                if (kv.Value.L == L && kv.Value.Lvl == 3)
                    n3[kv.Value.K] += 1;
            }
            int bk = -1;
            for (int k = 0; k < TltwTables.Towers.Count; k++)
            {
                if (n3[k] > 0 && s.Res![k] == 0 && TltwRules.RaceOfKind(k) == race && (bk < 0 || n3[k] > n3[bk]))
                    bk = k;
            }
            if (bk >= 0)
            {
                int researching = 0;
                foreach (long r in s.Res!)
                {
                    if (r == 1)
                        researching += 1;
                }
                if (researching == 0 && s.Gold >= TltwTables.ResearchCost[bk])
                {
                    TltwRules.Research(M, s, bk);
                    s.SpentB = spentB + TltwTables.ResearchCost[bk];
                }
                return;
            }
            foreach (var kv in M.Towers)
            {
                var tw = kv.Value;
                if (tw.L == L && tw.Lvl == 3 && s.Res![tw.K] == 2 && !TltwRules.IsBusy(tw))
                {
                    int b = br.Fav[tw.K];
                    long bc = (long)TltwTables.Branch[tw.K][b]["cost"]!;
                    if (s.Gold >= bc)
                    {
                        s.SpentB = spentB + bc;
                        br.Act = new TltwBotAct { L = L, Ci = tw.Ci, K = tw.K, Up = true, B = b, T = 0.0 };
                    }
                    return;
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:2033-2052 _defence_vs: what the towers of the yard a send from yard `from` lands
        /// in do to each armour (damage-weighted MULT); empty with no towers.</summary>
        public static GdDict<string, double> DefenceVs(TltwMatch m, int from)
        {
            int to = (from + TltwGrid.MaxLanes) % (2 * TltwGrid.MaxLanes);
            var byDt = new GdDict<string, double>();
            double tot = 0.0;
            foreach (var kv in m.Towers)
            {
                var tw = kv.Value;
                if (tw.L != to)
                    continue;
                var u = TltwRules.Ts(tw.K, tw.Lvl);
                double dps = TltwTables.Num(u["dmg"]) / Math.Max(0.2, TltwTables.Num(u["rate"]));
                string dt = (string)u["dt"]!;
                byDt[dt] = byDt.Get(dt, 0.0) + dps;
                tot += dps;
            }
            var out_ = new GdDict<string, double>();
            if (tot <= 0.0)
                return out_;
            foreach (string arm in new[] { "plain", "ceramic", "fur", "metal" })
            {
                double mm = 0.0;
                foreach (var kv in byDt)
                    mm += kv.Value / tot * Races.Mult[kv.Key][arm];
                out_[arm] = mm;
            }
            return out_;
        }

        /// <summary>team_line_tower_wars.gd:2055-2060 towers_in: towers in yard L.</summary>
        public static int TowersIn(TltwMatch m, int L)
        {
            int n = 0;
            foreach (var kv in m.Towers)
            {
                if (kv.Value.L == L)
                    n += 1;
            }
            return n;
        }

        static readonly Vector2I[] Dirs4 = { new Vector2I(0, 1), new Vector2I(0, -1), new Vector2I(1, 0), new Vector2I(-1, 0) };

        /// <summary>team_line_tower_wars.gd:2064-2122 _walk_next: where a bot body should walk next to reach a cell next to
        /// `goal` (4-way over free cells; the patio is row ROWS).</summary>
        public Vector3 WalkNext(int L, Vector3 pos, int goal)
        {
            const int cols = TltwGrid.Cols, rows = TltwGrid.Rows;
            byte[] g = M.Grid[L];
            int W = cols * (rows + 1);
            var d = new int[W];
            for (int i = 0; i < W; i++)
                d[i] = -1;
            var q = new List<int>();
            int gc = goal % cols;
            int gr = goal / cols;
            foreach (var dv in Dirs4)
            {
                int nc = gc + dv.X;
                int nr = gr + dv.Y;
                if (nc < 0 || nc >= cols || nr < 0 || nr > rows)
                    continue;
                int ni = nr * cols + nc;
                if (nr == rows || g[ni] == 0)
                {
                    d[ni] = 0;
                    q.Add(ni);
                }
            }
            int h = 0;
            while (h < q.Count)
            {
                int ci = q[h];
                h += 1;
                int c = ci % cols;
                int r = ci / cols;
                foreach (var dv in Dirs4)
                {
                    int nc = c + dv.X;
                    int nr = r + dv.Y;
                    if (nc < 0 || nc >= cols || nr < 0 || nr > rows)
                        continue;
                    int ni = nr * cols + nc;
                    if (d[ni] < 0 && (nr == rows || g[ni] == 0))
                    {
                        d[ni] = d[ci] + 1;
                        q.Add(ni);
                    }
                }
            }
            double lx = TltwGrid.LaneX(L);
            int mc = Math.Clamp((int)Math.Floor((pos.X - lx) / TltwGrid.Cell + 3.5), 0, cols - 1);
            int mr = Math.Clamp((int)Math.Floor((pos.Z - TltwGrid.GridTop) / TltwGrid.Cell), 0, rows);
            int me = mr * cols + mc;
            Vector3 CellPt(int ci)
            {
                int cc = ci % cols;
                int rr = ci / cols;
                return new Vector3((float)(lx + (cc - 3) * TltwGrid.Cell), 0f,
                    (float)(rr < rows ? TltwGrid.GridTop + (rr + 0.5) * TltwGrid.Cell : TltwGrid.GridBot + 1.0));
            }
            if (d[me] <= 0)
                return d[me] == 0 ? CellPt(me) : new Vector3((float)lx, 0f, (float)(TltwGrid.GridBot + 1.5));
            int best = me;
            foreach (var dv in Dirs4)
            {
                int nc = mc + dv.X;
                int nr = mr + dv.Y;
                if (nc < 0 || nc >= cols || nr < 0 || nr > rows)
                    continue;
                int ni = nr * cols + nc;
                if (d[ni] >= 0 && d[ni] < d[best])
                    best = ni;
            }
            return CellPt(best);
        }
    }
}
