using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>A bot's next errand (line_tower_wars.gd br.act: {"do", "cell", "kind", "b", "at"}).</summary>
    public sealed class LtwBotAct
    {
        public string Do = "";      // "build" / "up" / "res" / "send"
        public int Cell = -1;
        public int Kind = -1;
        public int B = -1;          // "b" (-1 = no such key; a.get("b", 0) reads it as 0)
        public Vector2 At;          // lane-local (x, z) it walks to first
    }

    /// <summary>One yard's bot memory (line_tower_wars.gd L.brain).</summary>
    public sealed class LtwBrain
    {
        public double Think;
        public List<(int Cell, int Kind)> Plan = new List<(int Cell, int Kind)>();
        public int Pi;
        public double Skill;
        public LtwBotAct? Act;      // null = {} (nothing to do)
        public double Walk;
        public List<int>? Fav;      // "fav": a favourite branch per kind (null = no key yet)
    }

    /// <summary>
    /// Line Tower Wars' bots (scripts/modes/line_tower_wars.gd:1596-1902): they walk to the tile (or the send board) and
    /// then act through LtwRules. They follow a serpentine maze plan, keep their gadget value in line with what has been
    /// sent at them, and spend the rest on sends. Global randf / randi draws come from m.Rand in the GDScript's order.
    /// Wire: <c>new LtwBots(m, body).Attach()</c> sets m.BotsTick (LtwRules.Sim calls it). Card P4-TW-11.
    /// </summary>
    public sealed class LtwBots
    {
        public const double DriveX = LtwGrid.HalfW + 2.5;                               // :32 DRIVE_X: the send board (lane-local x)
        public static readonly double[] SendZ = { -8.5, -5.2, -1.9, 1.4, 4.7, 8.0 };   // :33 SEND_Z
        public const int TSprinkler = 1, TLauncher = 2, TBbq = 3, TPool = 4, TTramp = 5;   // :102-106 T_*
        public const int Tiers = 3;                                                     // :134 TIERS

        public readonly LtwMatch M;
        /// <summary>The bodies (null = none: every walk arrives at once, the GDScript's p == null).</summary>
        public ITwBotBody? Body;
        /// <summary>_bots_on (bots.gd on(), read at the start): OFF = bot yards get no AI.</summary>
        public bool BotsOn = true;
        /// <summary>L.brain per yard index ({} = no entry).</summary>
        public readonly GdDict<int, LtwBrain> Brains = new GdDict<int, LtwBrain>();

        public LtwBots(LtwMatch m, ITwBotBody? body = null, bool botsOn = true)
        {
            M = m;
            Body = body;
            BotsOn = botsOn;
        }

        /// <summary>Sets m.BotsTick to this brain's Tick. Returns this.</summary>
        public LtwBots Attach()
        {
            M.BotsTick = Tick;
            return this;
        }

        /// <summary>L.brain = {} (a human took the yard over, or a bot took a human's: _take_lane :809, _lanes_tick :835).</summary>
        public void Forget(int lane) => Brains.Remove(lane);

        bool Instant => Body != null && Body.Instant;

        /// <summary>line_tower_wars.gd:1606-1625 _bot_plan: the classic WC3 serpentine maze, in yard i's race's kinds.
        /// Draws one randf (the flip).</summary>
        public static List<(int Cell, int Kind)> BotPlan(LtwMatch m, int i)
        {
            bool flip = m.Rand.Randf() < 0.5;
            int race = Math.Max(0, m.Lanes[i].Race);
            int[] rows = { 8, 10, 6, 12, 4, 14, 2, 16 };
            int Mid(int r)
            {
                switch (r)
                {
                    case 2: return TLauncher;
                    case 4: return TBbq;
                    case 6: return TLauncher;
                    case 8: return TPool;
                    case 10: return TBbq;
                    case 12: return TLauncher;
                    case 14: return TTramp;
                    default: return TBbq;   // 16
                }
            }
            int[]? Thirds(int r)
            {
                switch (r)
                {
                    case 6: return new[] { TBbq, TLauncher };
                    case 8: return new[] { TLauncher, TBbq };
                    case 10: return new[] { TPool, TLauncher };
                    case 12: return new[] { TBbq, TTramp };
                    default: return null;
                }
            }
            const int cols = LtwGrid.Cols;
            var plan = new List<(int Cell, int Kind)>();
            foreach (int r in rows)
            {
                int gap = ((r / 2) % 2 == 0) != flip ? 0 : cols - 1;
                plan.Add((r * cols + 5, LtwRules.KindFor(race, Mid(r) - 1)));
                var th = Thirds(r);
                for (int d = 1; d < cols; d++)
                {
                    foreach (int col in new[] { 5 - d, 5 + d })
                    {
                        if (col < 0 || col >= cols || col == gap)
                            continue;
                        int k = TSprinkler;
                        if (th != null && (col == 2 || col == 8))
                            k = th[col == 2 ? 0 : 1];
                        plan.Add((r * cols + col, LtwRules.KindFor(race, k - 1)));
                    }
                }
            }
            return plan;
        }

        /// <summary>line_tower_wars.gd:1628-1631 _bots_tick: every live yard a bot drives (bot yards with BOTS on, the host's
        /// yard on autopilot, --bot clients).</summary>
        public void Tick(double dt)
        {
            foreach (var l in M.Lanes)
            {
                if (l.Alive && ((l.Bot && BotsOn) || (M.Autopilot && l.Pid == 1) || M.IsBot(l.Pid)))
                    Bot(l, dt);
            }
        }

        /// <summary>line_tower_wars.gd:1634-1663 _bot: walk to the errand, do it; else think now and then.</summary>
        public void Bot(LtwLane l, double dt)
        {
            if (!Brains.Has(l.I))
            {
                // br.merge({...}): the values are evaluated in this order (think, plan, pi, skill).
                var nb = new LtwBrain();
                nb.Think = M.Rand.RandfRange(1.0, 3.0);
                nb.Plan = BotPlan(M, l.I);
                nb.Pi = 0;
                nb.Skill = M.Rand.RandfRange(0.8, 1.2);
                nb.Act = null;
                nb.Walk = 0.0;
                Brains[l.I] = nb;
            }
            var br = Brains[l.I];
            Vector3? p = Body?.PosOf(l.Pid);
            var act = br.Act;
            if (act != null)
            {
                br.Walk += dt;
                Vector3 goal = LtwSetup.W(M, l.I, act.At, 0.0);
                bool arrived = Instant || p == null || new Vector2(p.Value.X - goal.X, p.Value.Z - goal.Z).LengthGd() < 0.55 || br.Walk > 7.0;
                if (!arrived)
                {
                    Vector3 to = goal - p!.Value;
                    Vector2 mv = new Vector2(to.X, to.Z).Normalized() * 0.85f;
                    Body!.Steer(l.Pid, mv);
                    return;
                }
                if (p != null && l.Pid < 0)
                    Body!.Steer(l.Pid, Vector2.Zero);
                BotDo(l, act);
                br.Act = null;
                br.Think = M.Rand.RandfRange(0.6, 1.4) / br.Skill;
                return;
            }
            br.Think -= dt;
            if (br.Think > 0.0)
                return;
            br.Think = M.Rand.RandfRange(1.2, 2.2) / br.Skill;
            var a = BotDecide(l);
            if (a != null)
            {
                br.Act = a;
                br.Walk = 0.0;
            }
        }

        /// <summary>line_tower_wars.gd:1666-1702 _bot_decide: launchers vs drones, economy gadgets, defence, else a send.</summary>
        public LtwBotAct? BotDecide(LtwLane l)
        {
            var br = Brains[l.I];
            bool danger = M.Clock - l.LostAt < 25.0;
            // Keep about half of everything spent in gadgets, more if a lot has been sent at us.
            double wantDef = Math.Max(0.5 * br.Skill * (l.Worth + M.SentGold.Get(l.Pid, 0)), l.Threat * 0.5) + 40.0;
            if (danger)
                wantDef *= 1.3;
            // Drones coming? Make sure there are launchers.
            int drones = 0;
            foreach (var e in l.Queue)
            {
                if (LtwTables.Creeps[e.K].Fly)
                    drones += 1;
            }
            foreach (var kv in M.Creeps)
            {
                if (kv.Value.Lane == l.I && LtwTables.Creeps[kv.Value.K].Fly)
                    drones += 1;
            }
            int launchers = 0;
            foreach (var kv in l.Towers)
            {
                int tk = kv.Value.K;
                if (LtwRules.SlotOf(tk) == 1 || (LtwRules.SlotOf(tk) != 4 && kv.Value.L == 4 && (bool)LtwRules.Stat(tk, l.Lvls[kv.Key])["air"]!))
                    launchers += kv.Value.L;
            }
            if ((drones > 0 || M.Clock > 300.0) && launchers < 2 + (int)(M.Clock / 200.0))
            {
                var a = BotLauncher(l);
                if (a != null)
                    return a;
            }
            var eco = BotEcon(l);
            if (eco != null)
                return eco;
            if (l.Worth < wantDef || danger && l.Gold > 80)
            {
                var d = BotDefend(l);
                // Nothing left to buy (maze full and maxed) or saving up: send instead once there's plenty.
                if (d != null || l.Gold < 150.0)
                    return d;
            }
            return BotSend(l);
        }

        static long Cost(int k, int lvl) => ((long[])LtwTables.Towers[k]["cost"]!)[lvl];

        static LtwBotAct Act(string what, int cell, int kind, Vector2 at, int b = -1)
            => new LtwBotAct { Do = what, Cell = cell, Kind = kind, At = at, B = b };

        /// <summary>line_tower_wars.gd:1705-1719 _bot_launcher: upgrade the weakest launcher, else build the plan's next one.</summary>
        public LtwBotAct? BotLauncher(LtwLane l)
        {
            int air = LtwRules.KindFor(l.Race, 1);
            int best = -1;
            foreach (var kv in l.Towers)
            {
                var tw = kv.Value;
                if (tw.K == air && tw.L < 3 && !LtwRules.BusyOf(l, kv.Key) && (best < 0 || tw.L < l.Towers[best].L))
                    best = kv.Key;
            }
            if (best >= 0 && l.Gold >= Cost(air, l.Towers[best].L))
                return Act("up", best, -1, LtwGrid.CellCenter(best));
            foreach (var e in Brains[l.I].Plan)
            {
                if (e.Kind == air && l.Kinds[e.Cell] == 0 && LtwRules.BuildProblem(M, l.I, e.Cell) == "")
                {
                    if (l.Gold >= Cost(air, 0))
                        return Act("build", e.Cell, air, LtwGrid.CellCenter(e.Cell));
                    return null;
                }
            }
            return null;
        }

        /// <summary>line_tower_wars.gd:1724-1741 _bot_econ: races with an economy gadget build a few, early, into the maze
        /// walls in place of wall pieces.</summary>
        public LtwBotAct? BotEcon(LtwLane l)
        {
            int sk = LtwRules.KindFor(l.Race, 4);
            if ((long)LtwTables.Num(LtwRules.Stat(sk, 1).Get("gold", 0L)) <= 0 || M.Clock < 180.0 || M.Clock > 720.0 || l.Towers.Count < 16
                || M.Clock - l.LostAt < 40.0)
                return null;
            int have = 0;
            foreach (var kv in l.Towers)
            {
                if (kv.Value.K == sk)
                    have += 1;
            }
            if (have >= Math.Min(4, 1 + (int)((M.Clock - 180.0) / 150.0)) || l.Gold < Cost(sk, 0) + 40)
                return null;
            int wall = LtwRules.KindFor(l.Race, 0);
            var br = Brains[l.I];
            var plan = br.Plan;
            for (int j = br.Pi; j < plan.Count; j++)
            {
                var e = plan[j];
                if (e.Kind == wall && l.Kinds[e.Cell] == 0 && LtwRules.BuildProblem(M, l.I, e.Cell) == "")
                    return Act("build", e.Cell, sk, LtwGrid.CellCenter(e.Cell));
            }
            return null;
        }

        /// <summary>line_tower_wars.gd:1744-1779 _bot_defend: the maze plan first, then upgrade the cheapest gadget, then tech.</summary>
        public LtwBotAct? BotDefend(LtwLane l)
        {
            var br = Brains[l.I];
            var plan = br.Plan;
            int built = l.Towers.Count;
            // Mostly build the maze first (its first four walls); then alternate with upgrades.
            bool preferUp = built >= 40 && M.Rand.Randf() < 0.5;
            if (!preferUp)
            {
                while (br.Pi < plan.Count)
                {
                    var e = plan[br.Pi];
                    if (l.Kinds[e.Cell] != 0)
                    {
                        br.Pi += 1;
                        continue;
                    }
                    if (LtwRules.BuildProblem(M, l.I, e.Cell) != "")
                    {
                        if (LtwRules.CreepNearCell(M, l.I, e.Cell))
                            break;   // try again later
                        br.Pi += 1;
                        continue;
                    }
                    if (l.Gold >= Cost(e.Kind, 0))
                        return Act("build", e.Cell, e.Kind, LtwGrid.CellCenter(e.Cell));
                    return null;
                }
            }
            // Upgrade the cheapest thing (specials first on ties).
            int best = -1;
            long bc = 99999;
            foreach (var kv in l.Towers)
            {
                var tw = kv.Value;
                if (tw.L >= 3 || LtwRules.BusyOf(l, kv.Key))
                    continue;
                long cost = Cost(tw.K, tw.L) - (LtwRules.SlotOf(tw.K) != 0 ? 5 : 0);
                if (cost < bc)
                {
                    bc = cost;
                    best = kv.Key;
                }
            }
            if (best >= 0)
            {
                if (l.Gold >= Cost(l.Towers[best].K, l.Towers[best].L))
                    return Act("up", best, -1, LtwGrid.CellCenter(best));
                return null;
            }
            return BotTech(l);
        }

        /// <summary>line_tower_wars.gd:1784-1811 _bot_tech: research what we have most of at level 3, then branches (a
        /// favourite per kind).</summary>
        public LtwBotAct? BotTech(LtwLane l)
        {
            var br = Brains[l.I];
            if (br.Fav == null)
            {
                br.Fav = new List<int>();
                for (int k = 0; k < LtwTables.Towers.Count; k++)
                    br.Fav.Add((int)(M.Rand.Randi() % 2));
            }
            var n3 = new GdDict<int, int>();
            foreach (var kv in l.Towers)
            {
                if (kv.Value.L == 3)
                    n3[kv.Value.K] = n3.Get(kv.Value.K, 0) + 1;
            }
            int bk = -1;
            foreach (var kv in n3)
            {
                int k = kv.Key;
                if (l.Res[k] == 0 && (bk < 0 || n3[k] > n3[bk]))
                    bk = k;
            }
            int researching = 0;
            foreach (long r in l.Res)
            {
                if (r == 1)
                    researching += 1;
            }
            if (bk >= 0 && researching == 0)
            {
                if (l.Gold >= LtwTables.ResearchCost[bk])
                    return Act("res", -1, bk, new Vector2((float)DriveX, 0.0f));
                return null;
            }
            int best = -1;
            foreach (var kv in l.Towers)
            {
                var tw = kv.Value;
                if (tw.L == 3 && l.Res[tw.K] == 2 && !LtwRules.BusyOf(l, kv.Key) && (best < 0 || LtwRules.SlotOf(tw.K) != 0))
                    best = kv.Key;
            }
            if (best < 0)
                return null;
            int b = br.Fav[l.Towers[best].K];
            if (l.Gold >= (long)LtwTables.Branch[l.Towers[best].K][b]["cost"]!)
                return Act("up", best, -1, LtwGrid.CellCenter(best), b);
            return null;
        }

        /// <summary>line_tower_wars.gd:1814-1856 _bot_send: a weighted pick among the top open tiers, favouring income early,
        /// drones against few launchers, bosses, and armour the target's maze is weak against.</summary>
        public LtwBotAct? BotSend(LtwLane l)
        {
            int t = LtwRules.TargetOf(M, l.I);
            if (t < 0)
                return null;
            var tl = M.Lanes[t];
            int air = 0;
            foreach (var kv in tl.Towers)
            {
                var tw = kv.Value;
                if ((bool)LtwRules.Stat(tw.K, tl.Lvls[kv.Key])["air"]!)
                    air += Math.Min(tw.L, 3);
            }
            var armMult = DefenceVs(tl);
            bool early = !LtwRules.Unlocked(M, LtwTables.TierN);
            var opts = new List<(int K, double W)>();
            double wsum = 0.0;
            // Only the top two open tiers: late, tier-I pests just clog the gate (one pest in every SPAWN_GAP).
            int top = 0;
            for (int ti = 0; ti < Tiers; ti++)
            {
                if (LtwRules.Unlocked(M, ti * LtwTables.TierN))
                    top = ti;
            }
            // Once a new tier is open, often save up for it rather than spend on the one below (WC3 players do).
            int lo = top - 1;
            if (top >= 1 && M.Rand.Randf() < 0.55)
                lo = top;
            for (int k = 0; k < LtwTables.Creeps.Length; k++)
            {
                var cd = LtwTables.Creeps[k];
                if (k / LtwTables.TierN < lo || !LtwRules.Unlocked(M, k) || l.Gold < cd.Cost || l.Stock[k] <= 0)
                    continue;
                double w = 1.0 + cd.Cost / 20.0;
                if (early)
                    w *= 0.5 + 6.0 * (double)cd.Inc / (double)cd.Cost;   // tier I: send for income (WC3 openings)
                if (cd.Fly && air < 3 + 2 * (k / LtwTables.TierN))
                    w *= 3.0;
                if (cd.Boss)
                    w *= 2.0;
                // Send what their maze is weak against (their damage types vs its armour).
                double mm = armMult.Get(cd.Arm, 1.0);
                w /= Math.Max(0.4, mm * mm);
                opts.Add((k, w));
                wsum += w;
            }
            if (opts.Count == 0)
                return null;
            double roll = M.Rand.Randf() * wsum;
            int pick = opts[0].K;
            foreach (var o in opts)
            {
                roll -= o.W;
                if (roll <= 0.0)
                {
                    pick = o.K;
                    break;
                }
            }
            return Act("send", -1, pick, new Vector2((float)DriveX, (float)SendZ[pick % LtwTables.TierN]));
        }

        /// <summary>line_tower_wars.gd:1860-1877 _defence_vs: what yard tl's gadgets do to each armour on average
        /// (damage-weighted MULT); empty with no gadgets.</summary>
        public static GdDict<string, double> DefenceVs(LtwLane tl)
        {
            var byDt = new GdDict<string, double>();
            double tot = 0.0;
            foreach (var kv in tl.Towers)
            {
                var s = LtwRules.Stat(kv.Value.K, tl.Lvls[kv.Key]);
                double dps = LtwTables.Num(s["dmg"]) / Math.Max(0.2, LtwTables.Num(s["cd"]));
                string dt = (string)s["dt"]!;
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

        /// <summary>line_tower_wars.gd:1880-1902 _bot_do: build / upgrade / research, or stand at the board and send a few.</summary>
        public void BotDo(LtwLane l, LtwBotAct a)
        {
            switch (a.Do)
            {
                case "build":
                    LtwRules.Build(M, l.I, a.Cell, a.Kind);
                    break;
                case "up":
                    LtwRules.Upgrade(M, l.I, a.Cell, a.B < 0 ? 0 : a.B);
                    break;
                case "res":
                    LtwRules.Research(M, l.I, a.Kind);
                    break;
                case "send":
                    // Standing at the pad: send a few while it's affordable (keeps a little for defence). If the
                    // target is already leaking or low, push harder (WC3: pile on a yard that's going under).
                    int t = LtwRules.TargetOf(M, l.I);
                    bool weak = t >= 0 && (M.Lanes[t].Lives <= 8 || M.Clock - M.Lanes[t].LostAt < 15.0);
                    int n = 0;
                    while (n < (weak ? 9 : 4) && l.Gold - LtwTables.Creeps[a.Kind].Cost >= 0.0)
                    {
                        if (LtwRules.Send(M, l.I, a.Kind) != "")
                            break;
                        n += 1;
                        if (l.Worth < l.Threat * 0.4 + 40.0)
                            break;
                    }
                    break;
            }
        }
    }
}
