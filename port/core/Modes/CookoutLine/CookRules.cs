using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CookoutLine
{
    /// <summary>
    /// games/cookout_line/game.gd, the orders, judging and serving rules: the station layout, team spawns, order
    /// boards (draw, fill, deal the belt deck), judging a tower, serving at a window (points, awards, the tray goes;
    /// a rejection topples it), toppling, the round setup (boards, belts, tray slots), the winner on the clock.
    /// Engine side (phase 4, on RoundModeBase): META, build_static, ingredient / tray / board entities (_ing_data,
    /// spawn_ing, spawn_tray's entity, _update_board_prop), and, not ported yet: belts (_tick_belts,
    /// _clear_stale_belt), the grill (_tick_grill, _swap_patty, _flare_up), the towers (snap, on_use_held,
    /// on_placed, _reseat, _tick_towers, leans, jolts, steady hands), swipes and slaps, _tick_trays,
    /// _tick_windows (the hatch box test: <see cref="Hatch"/>), cleanup, bots (_fit_order with a bot is partly
    /// here), prompts, labs. Global randomness comes in as a GodotGlobalRandom.
    /// </summary>
    public static class CookRules
    {
        /// <summary>game.gd:55 s on the grill: raw -&gt; cooked.</summary>
        public const double CookT = 5.0;
        /// <summary>game.gd:56 more s: cooked -&gt; burnt.</summary>
        public const double BurnT = 7.0;
        /// <summary>game.gd:57 belt speed (m/s).</summary>
        public const double BeltV = 1.3;
        /// <summary>game.gd:58 dv (m/s) of a stacked layer that topples from it.</summary>
        public const double JoltTopple = 4.0;
        /// <summary>game.gd:59 dv of the tray that topples everything.</summary>
        public const double TrayJolt = 4.5;
        /// <summary>game.gd:60 m off the tray's axis (+0.02 per layer)...</summary>
        public const double LeanMax = 0.22;
        /// <summary>game.gd:61 ...for this long topples from that layer.</summary>
        public const double LeanTime = 0.3;
        /// <summary>game.gd:62 a tray tipped this far for LEAN_TIME dumps its tower.</summary>
        public const double TipMaxDeg = 55.0;
        /// <summary>game.gd:63 held piece within this of the tower top (horizontally)...</summary>
        public const double SnapR = 0.75;
        /// <summary>game.gd:64 ...and this far below...</summary>
        public const double SnapLo = -0.4;
        /// <summary>game.gd:65 ...to this far above it.</summary>
        public const double SnapHi = 1.0;
        /// <summary>game.gd:66</summary>
        public const int MaxLayers = 8;
        /// <summary>game.gd:67</summary>
        public const double SwipeR = 1.2;
        /// <summary>game.gd:68</summary>
        public const double SwipeCd = 0.5;
        /// <summary>game.gd:69</summary>
        public const double LooseLife = 25.0;
        /// <summary>game.gd:70 a full belt drops its oldest item after it sat this long.</summary>
        public const double BeltStale = 12.0;
        /// <summary>game.gd:71</summary>
        public const int MaxIng = 90;
        /// <summary>game.gd:72</summary>
        public const int PtsPerfect = 2;
        /// <summary>game.gd:73</summary>
        public const int PtsSloppy = 1;
        /// <summary>game.gd:74</summary>
        public const double LastCall = 15.0;
        /// <summary>game.gd:75 a burnt patty left on the grill this long turns to ash (review 3.27 S1).</summary>
        public const double BurntLife = 4.0;
        /// <summary>game.gd:76</summary>
        public const double RefillT = 1.5;
        /// <summary>game.gd:77</summary>
        public const double TrayRespawn = 1.0;
        /// <summary>game.gd:78 an empty tray (or one on the grass) left away from its table goes home after this.</summary>
        public const double TrayHomeT = 6.0;
        /// <summary>game.gd:79</summary>
        public const double FlexDeg = 4.0;
        /// <summary>game.gd:80</summary>
        public const double TrayMass = 2.0;
        /// <summary>game.gd:81 carry assist: pull a held tray to the hands (1/s^2)...</summary>
        public const double SteadyP = 60.0;
        /// <summary>game.gd:82 ...with this damping (1/s).</summary>
        public const double SteadyV = 10.0;
        /// <summary>game.gd:83 s after a pickup when jolts don't count.</summary>
        public const double GrabGrace = 0.4;
        /// <summary>game.gd:84 ...and after a layer snaps on (the tape settles).</summary>
        public const double SnapGrace = 0.3;
        /// <summary>game.gd:85 ...and after letting go (a throw yanks the tower).</summary>
        public const double ReleaseGrace = 0.25;
        /// <summary>game.gd:86 a thrown tower flies at this share of a lone tray's throw.</summary>
        public const double ThrowK = 0.8;
        /// <summary>game.gd:87 tray dv that spills a tower someone is carrying (walking into a wall).</summary>
        public const double TrayJoltHeld = 9.0;
        /// <summary>game.gd:88 levelling spring on a held tray (1/s^2)...</summary>
        public const double SteadyK = 140.0;
        /// <summary>game.gd:89 ...and its damping (1/s).</summary>
        public const double SteadyD = 16.0;
        /// <summary>game.gd:92</summary>
        public const double BeltX = 11.0;
        /// <summary>game.gd:93</summary>
        public const double TableX = 9.5;
        /// <summary>game.gd:94</summary>
        public const double TableZ = 0.5;
        /// <summary>game.gd:95</summary>
        public const double WinX = 14.9;
        /// <summary>game.gd:96</summary>
        public const double WinZ = 5.0;
        /// <summary>game.gd:97</summary>
        public static readonly Vector3 GrateLo = new Vector3(-1.6f, 0.95f, -0.8f);
        /// <summary>game.gd:98</summary>
        public static readonly Vector3 GrateHi = new Vector3(1.6f, 1.30f, 0.8f);
        /// <summary>game.gd:101 each team's order board is centred this far to its side of x = 0.</summary>
        public const double BoardDx = 2.2;
        /// <summary>game.gd:104-112 ingredients: name, physics height, mass.</summary>
        public static readonly GdDict<string, CkIng> Ing = new GdDict<string, CkIng>
        {
            ["bun_b"] = new CkIng("Bottom bun", 0.10, 0.4),
            ["bun_t"] = new CkIng("Top bun", 0.10, 0.4),
            ["patty"] = new CkIng("Patty", 0.09, 0.6),
            ["cheese"] = new CkIng("Cheese", 0.05, 0.2),
            ["lettuce"] = new CkIng("Lettuce", 0.05, 0.15),
            ["tomato"] = new CkIng("Tomato", 0.05, 0.2),
            ["pickle"] = new CkIng("Pickles", 0.05, 0.15),
        };
        /// <summary>game.gd:114</summary>
        public static readonly string[] PattyName = { "Raw patty", "Patty", "BURNT patty" };
        /// <summary>game.gd:115 the board's word per kind.</summary>
        public static readonly GdDict<string, string> Short = new GdDict<string, string>
        {
            ["bun_b"] = "bun", ["bun_t"] = "bun", ["patty"] = "patty", ["cheese"] = "cheese", ["lettuce"] = "lettuce",
            ["tomato"] = "tomato", ["pickle"] = "pickles",
        };

        /// <summary>An order: name and the middle of the burger (between the buns), bottom first.</summary>
        public sealed record Order(string Name, string[] Mid);

        /// <summary>game.gd:117-121 orders per round (tier 1, 2, 3).</summary>
        public static readonly Order[][] Tiers =
        {
            new[] { new Order("PLAIN", new[] { "patty" }), new Order("CHEESY", new[] { "patty", "cheese" }),
                new Order("GREEN ONE", new[] { "lettuce", "patty" }), new Order("RED ONE", new[] { "patty", "tomato" }) },
            new[] { new Order("CLASSIC", new[] { "lettuce", "tomato", "patty" }), new Order("BACKYARD", new[] { "patty", "cheese", "pickle" }),
                new Order("SALAD DAYS", new[] { "patty", "lettuce", "tomato" }), new Order("PICKLE PARTY", new[] { "pickle", "patty", "pickle" }) },
            new[] { new Order("DOUBLE TROUBLE", new[] { "patty", "cheese", "patty" }), new Order("THE HOA", new[] { "patty", "cheese", "lettuce", "tomato" }),
                new Order("BLOCK PARTY", new[] { "lettuce", "patty", "cheese", "pickle" }) },
        };

        /// <summary>mode.gd:71 TEAM_NAMES.</summary>
        public static readonly string[] TeamNames = { "RED", "BLUE" };

        /// <summary>game.gd:160-170 _init: round time, camera, tape settings.</summary>
        public const double RoundTime = 70.0;
        /// <summary>game.gd:163</summary>
        public const double CamDist = 12.0;
        /// <summary>game.gd:164</summary>
        public const double CamPitch = -38.0;
        /// <summary>game.gd:165</summary>
        public static readonly Vector3 SpawnCenter = new Vector3(0, 1, 6);
        /// <summary>game.gd:166 so {use} while holding reaches on_use_held.</summary>
        public const bool AllowTape = true;
        /// <summary>game.gd:167</summary>
        public const double TapeFlexDeg = FlexDeg;
        /// <summary>game.gd:168</summary>
        public const double TapeSnapLoad = 0.0;

        // ------------------------------------------------------------ layout

        /// <summary>game.gd:171 side: RED = -x, BLUE = +x.</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>game.gd:285 bench_spot: behind the front fence.</summary>
        public static readonly Vector3 BenchSpot = new Vector3(0.0f, 1.0f, 11.0f);

        /// <summary>game.gd:350 _slot_pos: tray slot on the team's table.</summary>
        public static Vector3 SlotPos(int t, int slot, int n) =>
            new Vector3((float)(Side(t) * TableX + (slot - (n - 1) * 0.5) * 0.95), 0.96f, (float)TableZ);

        /// <summary>game.gd:862-864 _hatch: window w's box [lo, hi].</summary>
        public static Vector3[] Hatch(int w)
        {
            double s = Side(w);
            return new[] { new Vector3((float)Math.Min(s * 14.0, s * 15.4), 0.95f, 4.1f), new Vector3((float)Math.Max(s * 14.0, s * 15.4), 2.1f, 5.9f) };
        }

        /// <summary>game.gd:997-999 _belt_box: belt t's box [lo, hi].</summary>
        public static Vector3[] BeltBox(int t)
        {
            double x = Side(t) * BeltX;
            return new[] { new Vector3((float)(x - 0.5), 0.85f, -9.1f), new Vector3((float)(x + 0.5), 1.7f, -2.85f) };
        }

        /// <summary>game.gd:1454-1475 _seg_hits: segment a-b against the box centred c with half size h.</summary>
        public static bool SegHits(Vector2 a, Vector2 b, Vector2 c, Vector2 h)
        {
            Vector2 lo = c - h;
            Vector2 hi = c + h;
            double t0 = 0.0;
            double t1 = 1.0;
            Vector2 d = b - a;
            for (int ax = 0; ax < 2; ax++)
            {
                double da = ax == 0 ? d.X : d.Y, aa = ax == 0 ? a.X : a.Y, la = ax == 0 ? lo.X : lo.Y, ha = ax == 0 ? hi.X : hi.Y;
                if (Math.Abs(da) < 1e-6)
                {
                    if (aa < la || aa > ha)
                        return false;
                }
                else
                {
                    double ta = (la - aa) / da;
                    double tb = (ha - aa) / da;
                    if (ta > tb)
                    {
                        double tmp = ta;
                        ta = tb;
                        tb = tmp;
                    }
                    t0 = Math.Max(t0, ta);
                    t1 = Math.Min(t1, tb);
                    if (t0 > t1)
                        return false;
                }
            }
            return true;
        }

        /// <summary>game.gd:1478 _inside.</summary>
        public static bool Inside(Vector2 p, Vector2 c, Vector2 h) => Math.Abs(p.X - c.X) <= h.X && Math.Abs(p.Y - c.Y) <= h.Y;

        // ------------------------------------------------------------ teams

        /// <summary>mode.gd:623-631 team_of: the team, or a balanced one for a newcomer (assigned on the spot).</summary>
        public static int TeamOf(CkRoster r, int pid)
        {
            if (!r.Teams.Has(pid) && r.TeamPlan.TryGetValue(pid, out int plan))
                r.Teams[pid] = plan;
            if (!r.Teams.Has(pid))
            {
                int n0 = 0, n1 = 0;
                foreach (var kv in r.Teams)
                {
                    if (kv.Value == 0)
                        n0++;
                    else
                        n1++;
                }
                r.Teams[pid] = n0 <= n1 ? 0 : 1;
            }
            return r.Teams[pid];
        }

        /// <summary>mode.gd:520-525 team_ids: the team's peers that have a body.</summary>
        public static List<int> TeamIds(CkRoster r, int t)
        {
            var o = new List<int>();
            foreach (var kv in r.Teams)
                if (kv.Value == t && r.Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>mode.gd:651-656 team_players.</summary>
        public static int TeamPlayersCount(CkRoster r, int t)
        {
            int n = 0;
            foreach (var kv in r.Bodies)
                if (r.Teams.Get(kv.Key, -1) == t)
                    n++;
            return n;
        }

        /// <summary>mode.gd:283 pname_of.</summary>
        public static string PNameOf(CkRoster r, int pid)
        {
            if (r.Names.TryGetValue(pid, out var n))
                return n;
            var b = r.Bodies.Get(pid, null!);
            return b != null && b.PName != "" ? b.PName : "someone";
        }

        /// <summary>game.gd:262-267 round_spawn: two columns by the team's table.</summary>
        public static Vector3 RoundSpawn(CkRoster r, int pid, int i)
        {
            int t = TeamOf(r, pid);
            int k = TeamIds(r, t).IndexOf(pid);
            if (k < 0)
                k = i;
            return new Vector3((float)(Side(t) * (8.0 + (k % 2) * 0.8)), 1, (float)(2.0 + (k / 2) * 0.9));
        }

        /// <summary>game.gd:276 home_dir: the camera starts turned toward your own belt.</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => new Vector3((float)(Side(team) * BeltX), 0, -6.0f) - from;

        // ------------------------------------------------------------ orders

        /// <summary>game.gd:794 _use_board.</summary>
        public static List<CkSlot> UseBoard(CkState s, int t)
        {
            s.Board = s.Boards[t];
            return s.Board;
        }

        /// <summary>game.gd:770-791 _draw_order: a random order of round n's tier not already on the board (round 3:
        /// a third of the time a tier-2 one; nothing left: tier 1).</summary>
        public static Order DrawOrder(CkState s, int n, GodotGlobalRandom g)
        {
            var pool = new List<Order>();
            var tier = Tiers[(int)GdMath.ClampI(n, 1, 3) - 1];
            var open = new HashSet<string>();
            foreach (var o in s.Board)
                if (o.HasName)
                    open.Add(o.Name!);
            foreach (var o in tier)
                if (!open.Contains(o.Name))
                    pool.Add(o);
            if (n >= 3 && g.Randf() < 1.0 / 3.0)
            {
                var extra = new List<Order>();
                foreach (var o in Tiers[1])
                    if (!open.Contains(o.Name))
                        extra.Add(o);
                if (extra.Count > 0)
                    pool = extra;
            }
            if (pool.Count == 0)
            {
                foreach (var o in Tiers[0])
                    if (!open.Contains(o.Name))
                        pool.Add(o);
            }
            return pool[(int)(g.Randi() % (uint)pool.Count)];
        }

        /// <summary>game.gd:799-803 _fill_slot.</summary>
        public static void FillSlot(CkState s, int t, int i, GodotGlobalRandom g)
        {
            UseBoard(s, t);
            var o = DrawOrder(s, s.RoundN, g);
            s.Board[i] = new CkSlot { Name = o.Name, Mid = new List<string>(o.Mid), Born = s.Clock + i * 0.001 };
            s.BoardDirty = true;
        }

        /// <summary>game.gd:809 full_of: bottom bun, the middle, top bun.</summary>
        public static List<string> FullOf(CkSlot o)
        {
            var l = new List<string> { "bun_b" };
            l.AddRange(o.Mid!);
            l.Add("bun_t");
            return l;
        }

        static List<string> Sorted(IEnumerable<string> a)
        {
            var b = new List<string>(a);
            GdSort.Natural(b);
            return b;
        }

        static bool Same(List<string> a, List<string> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        /// <summary>game.gd:821-844 judge_kinds: a tower (bottom first, judge kinds: raw / patty / burnt) against the
        /// current board: exact 2, right stuff in the wrong order 1; ties go to the oldest order.</summary>
        public static CkJudge JudgeKinds(CkState s, List<string> kinds)
        {
            if (kinds.Count == 0)
                return new CkJudge("empty", 0, -1);
            if (kinds.Contains("raw"))
                return new CkJudge("poison", 0, -1);
            if (kinds.Contains("burnt"))
                return new CkJudge("burnt", 0, -1);
            var best = new CkJudge("none", 0, -1);
            double born = 1e9;
            for (int i = 0; i < s.Board.Count; i++)
            {
                var o = s.Board[i];
                if (!o.HasName)
                    continue;
                var full = FullOf(o);
                int pts = 0;
                if (Same(kinds, full))
                    pts = PtsPerfect;
                else if (kinds.Count == full.Count && kinds[0] == "bun_b" && kinds[kinds.Count - 1] == "bun_t"
                    && Same(Sorted(kinds.GetRange(1, kinds.Count - 2)), Sorted(o.Mid!)))
                    pts = PtsSloppy;
                if (pts > best.Pts || (pts > 0 && pts == best.Pts && o.Born < born))
                {
                    best = new CkJudge(pts == PtsPerfect ? "perfect" : "sloppy", pts, i);
                    born = o.Born;
                }
            }
            return best;
        }

        /// <summary>game.gd:1020-1042 _refill_deck: one burger at a time from the open orders (patties first), in a
        /// random order of orders, plus one spare topping; dealt from the end.</summary>
        public static void RefillDeck(CkState s, int t, GodotGlobalRandom g)
        {
            UseBoard(s, t);
            var groups = new List<List<string>>();
            foreach (var o in s.Board)
            {
                if (!o.HasName)
                    continue;
                var gr = new List<string>();
                foreach (var k in o.Mid!)
                    if (k == "patty")
                        gr.Add(k);
                gr.Add("bun_b");
                foreach (var k in o.Mid!)
                    if (k != "patty")
                        gr.Add(k);
                gr.Add("bun_t");
                groups.Add(gr);
            }
            g.Shuffle(groups);
            var d = new List<string>();
            foreach (var gr in groups)
                d.AddRange(gr);
            var spares = new List<string> { "cheese", "lettuce", "tomato" };
            if (s.RoundN >= 2)
                spares.Add("pickle");
            int at = (int)(g.Randi() % (uint)(d.Count + 1));
            string sp = spares[(int)(g.Randi() % (uint)spares.Count)];
            d.Insert(at, sp);
            d.Reverse();   // dealt with pop_back()
            s.Decks[t] = d;
        }

        /// <summary>game.gd:1318-1331 _board_text: team t's board ("A  CLASSIC:  bun lettuce tomato patty bun").</summary>
        public static string BoardText(CkState s, int t)
        {
            UseBoard(s, t);
            var lines = new List<string>();
            for (int i = 0; i < s.Board.Count; i++)
            {
                var o = s.Board[i];
                string tag = "ABCD".Substring(i, 1);
                if (!o.HasName)
                {
                    lines.Add(GdFormat.F("%s  ...", tag));
                    continue;
                }
                var parts = new List<string>();
                foreach (var k in FullOf(o))
                    parts.Add(Short[k]);
                lines.Add(GdFormat.F("%s  %s:  %s", tag, o.Name!, string.Join(" ", parts)));
            }
            return string.Join("\n", lines);
        }

        /// <summary>game.gd:1558-1581 _fit_order without a bot (p = null): the oldest open order the tower is a start
        /// of, as its full kinds; empty if none.</summary>
        public static List<string> FitOrder(CkState s, List<string> tower)
        {
            var best = new List<string>();
            double bs = 1e9;
            foreach (var o in s.Board)
            {
                if (!o.HasName)
                    continue;
                var full = FullOf(o);
                if (tower.Count > full.Count || !Same(full.GetRange(0, tower.Count), tower))
                    continue;
                double sc = o.Born;
                if (sc < bs)
                {
                    bs = sc;
                    best = full;
                }
            }
            return best;
        }

        // ------------------------------------------------------------ the round

        /// <summary>game.gd:1238-1284 setup_round (state; the entities go: <see cref="CkCallKind.Despawn"/>).
        /// <paramref name="connected"/> = Net.players.size() + _bots.size(); <paramref name="newEid"/> = the engine
        /// spawns a tray and returns its eid.</summary>
        public static void SetupRound(CkState s, CkRoster r, int connected, Func<int> newEid, GodotGlobalRandom g, CkEvents ev)
        {
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e != null)
                {
                    Unjoin(e, ev);
                    Despawn(s, id, ev);
                }
            }
            for (int t = 0; t < 2; t++)
                foreach (int id in s.Trays[t])
                    if (Ent(s, id) != null)
                        Despawn(s, id, ev);
            s.Ings.Clear();
            s.Stacks.Clear();
            s.Cook.Clear();
            s.SteamT.Clear();
            s.Lean.Clear();
            s.TrayQueue.Clear();
            s.Decks = new[] { new List<string>(), new List<string>() };
            s.TeamPts = new[] { 0, 0 };
            s.Burgers = new[] { 0, 0 };
            s.PerfectN = new[] { 0, 0 };
            s.TReached = new[] { 0.0, 0.0 };
            s.LastCall = false;
            s.Clock = 0.0;
            s.FlareT = g.RandfRange(10.0, 14.0);
            int np = Math.Max(r.Bodies.Count, connected);
            // Both teams start on the same orders; each team's served slot then refills on its own board.
            s.Boards = new[] { new List<CkSlot>(), new List<CkSlot>() };
            for (int i = 0; i < (np >= 9 ? 4 : 3); i++)
                s.Boards[0].Add(new CkSlot());
            for (int i = 0; i < s.Boards[0].Count; i++)
                FillSlot(s, 0, i, g);
            foreach (var o in s.Boards[0])
                s.Boards[1].Add(o.Copy());
            UseBoard(s, 0);
            int[] caps = { 8, 8, 9, 10, 12, 14, 14 };
            for (int t = 0; t < 2; t++)
            {
                int nt = Math.Max(1, Math.Max(TeamPlayersCount(r, t), (np + 1 - t) / 2));
                s.BeltDt[t] = GdMath.Clamp(2.15 - 0.25 * nt, 1.0, 1.9);
                s.BeltCap[t] = caps[Math.Min(nt, 6)];
                s.BeltT[t] = 0.5;
                int ntTrays = (int)GdMath.ClampI(GdMath.CeilI(nt / 2.0), 1, 3);
                s.Trays[t] = new List<int>();
                for (int k = 0; k < ntTrays; k++)
                    s.Trays[t].Add(-1);
                for (int k = 0; k < ntTrays; k++)
                    SpawnTray(s, t, k, newEid(), ev);
            }
        }

        /// <summary>game.gd:334-347 spawn_tray, the rules' part: tray <paramref name="eid"/> (spawned by the engine at
        /// <see cref="SlotPos"/>) is team t's slot, with an empty stack.</summary>
        public static CkEnt SpawnTray(CkState s, int t, int slot, int eid, CkEvents ev)
        {
            var e = new CkEnt { Eid = eid, Kind = "tray", Team = t, Slot = slot, Pos = SlotPos(t, slot, s.Trays[t].Count) };
            s.Ents[eid] = e;
            s.Stacks[eid] = new List<int>();
            s.Trays[t][slot] = eid;
            ev.Calls.Add(new CkCall(CkCallKind.Tray, 0, eid, t, slot, 0));
            return e;
        }

        /// <summary>game.gd:1345-1355 timeout_winners: more points, then more perfect burgers, then who got there
        /// first; a full tie: nobody.</summary>
        public static List<int> TimeoutWinners(CkState s, CkRoster r)
        {
            int w = -1;
            if (s.TeamPts[0] != s.TeamPts[1])
                w = s.TeamPts[0] > s.TeamPts[1] ? 0 : 1;
            else if (s.TeamPts[0] > 0)
            {
                if (s.PerfectN[0] != s.PerfectN[1])
                    w = s.PerfectN[0] > s.PerfectN[1] ? 0 : 1;
                else if (s.TReached[0] != s.TReached[1])
                    w = s.TReached[0] < s.TReached[1] ? 0 : 1;
            }
            return w < 0 ? new List<int>() : TeamIds(r, w);
        }

        /// <summary>game.gd:1367-1369 round_lines: the score.</summary>
        public static List<string> RoundLines(CkState s) => new List<string> { GdFormat.F("RED %d  -  %d BLUE", s.TeamPts[0], s.TeamPts[1]) };

        // ------------------------------------------------------------ towers and serving

        static CkEnt? Ent(CkState s, int id) => s.Ents.Get(id, null!);

        /// <summary>game.gd:368-372 _jkind: kind as the judge sees it (patties: raw / patty / burnt).</summary>
        public static string JKind(CkEnt e)
        {
            if (e.Kind == "patty")
                return new[] { "raw", "patty", "burnt" }[e.State & 3];
            return e.Kind;
        }

        /// <summary>game.gd:847-859 tower_kinds: the judge kinds of the layers still over the tray.</summary>
        public static List<string> TowerKinds(CkState s, CkEnt tray)
        {
            var o = new List<string>();
            if (!s.Stacks.TryGetValue(tray.Eid, out var list))
                return o;
            foreach (int id in list)
            {
                var e = Ent(s, id);
                if (e == null)
                    continue;
                Vector3 rel = e.Pos - tray.Pos;
                if (new Vector2(rel.X, rel.Z).LengthGd() > 0.6)
                    continue;
                o.Add(JKind(e));
            }
            return o;
        }

        static void Unjoin(CkEnt e, CkEvents ev)
        {
            ev.Calls.Add(new CkCall(CkCallKind.Unjoin, 0, e.Eid, 0, 0, 0));
            e.Taped = 0;
        }

        /// <summary>game.gd:495-502 _free_layer.</summary>
        static void FreeLayer(CkState s, CkEnt e, CkEvents ev)
        {
            Unjoin(e, ev);
            e.OnTray = false;
            e.NoGrab = false;
            e.State = e.State & 3;
            s.Lean.Remove(e.Eid);
            s.Ings[e.Eid] = s.Clock;
        }

        /// <summary>game.gd:505-531 topple: the tower on the tray from layer k upward goes over. by = who (0 =
        /// physics).</summary>
        public static void Topple(CkState s, CkRoster r, CkEnt tray, int k, int by, GodotGlobalRandom g, CkEvents ev)
        {
            if (!s.Stacks.TryGetValue(tray.Eid, out var list))
                list = new List<int>();
            if (k >= list.Count)
                return;
            int n = list.Count - k;
            for (int j = list.Count - 1; j > k - 1; j--)
            {
                var e = Ent(s, list[j]);
                if (e == null)
                    continue;
                FreeLayer(s, e, ev);
                double a = g.Randf() * GdMath.TAU;
                e.Vel += new Vector3((float)(Math.Cos(a) * 1.8), 2.2f, (float)(Math.Sin(a) * 1.8));
                float ax = (float)g.RandfRange(-6, 6);
                float ay = (float)g.RandfRange(-3, 3);
                float az = (float)g.RandfRange(-6, 6);
                e.AngVel = new Vector3(ax, ay, az);
            }
            list.RemoveRange(k, list.Count - k);
            tray.State = list.Count;
            int team = tray.Team;
            s.Topples[team] += 1;
            if (n >= 3)
                ev.Said.Add((GdFormat.F("%s's tower went over!%s", TeamNames[team], by != 0 ? GdFormat.F(" (%s)", PNameOf(r, by)) : ""), false));
            if (by != 0 && r.Teams.Has(by))
            {
                if (TeamOf(r, by) != team)
                    s.Wrecks[by] = s.Wrecks.Get(by, 0) + 1;
                else
                    s.Drops[by] = s.Drops.Get(by, 0) + 1;
            }
        }

        /// <summary>game.gd:880-939 serve: a tray at window w is judged on that team's own board. Points: the burger
        /// is scored (and credited to who touched it last, if on that team), the slot waits to refill, the tray goes.
        /// No points: rejected, the tower topples back out of the window.</summary>
        public static CkJudge Serve(CkState s, CkRoster r, CkEnt tray, int w, GodotGlobalRandom g, CkEvents ev)
        {
            var kinds = TowerKinds(s, tray);
            UseBoard(s, w);   // judged against the window team's own board
            var res = JudgeKinds(s, kinds);
            if (res.Res == "empty")
                return res;
            bool heldNow = tray.Grabbers > 0;
            foreach (var q in r.Bodies.Values())
            {
                if (q.GrabEnt == tray.Eid)
                {
                    q.GrabEnt = 0;
                    ev.Calls.Add(new CkCall(CkCallKind.Release, q.Pid, 0, 0, 0, 0));
                }
            }
            int who = tray.LastToucher;
            int home = tray.Team;
            if (res.Pts > 0)
            {
                var o = s.Board[res.Slot];
                s.TeamPts[w] += res.Pts;
                s.Burgers[w] += 1;
                if (res.Res == "perfect")
                    s.PerfectN[w] += 1;
                s.TReached[w] = s.Clock;
                bool credit = who != 0 && r.Teams.Has(who) && TeamOf(r, who) == w;
                if (credit)
                {
                    ev.Calls.Add(new CkCall(CkCallKind.Points, who, 0, 0, 0, res.Pts));
                    s.Served[who] = s.Served.Get(who, 0) + 1;
                    if (home != w)
                        s.Thefts[who] = s.Thefts.Get(who, 0) + 1;
                    if (!heldNow && new Vector2(tray.Vel.X, tray.Vel.Z).LengthGd() > 3.0)
                        s.Alleyoops[who] = s.Alleyoops.Get(who, 0) + 1;
                }
                s.Board[res.Slot] = new CkSlot { Wait = s.Clock + RefillT };
                s.BoardDirty = true;
                string txt = GdFormat.F("%s: %s, %s! (+%d)", TeamNames[w], o.Name!, res.Res, res.Pts);
                if (credit)
                    txt += "  " + PNameOf(r, who);
                if (home != w)
                    txt += GdFormat.F("  STOLEN from %s!", TeamNames[home]);
                ev.Said.Add((txt, res.Res == "perfect"));
                DespawnTray(s, tray, ev);
            }
            else
            {
                s.Rejects[w] += 1;
                string why = res.Res == "poison" ? "FOOD POISONING!" : res.Res == "burnt" ? "BURNT!" : "Nobody ordered that.";
                if (res.Res == "poison" && who != 0)
                    s.Poisoned[who] = s.Poisoned.Get(who, 0) + 1;
                ev.Said.Add((GdFormat.F("%s window: REJECTED, %s", TeamNames[w], why), false));
                var into = new Vector3((float)-Side(w), 0, 0);
                var list = new List<int>(s.Stacks[tray.Eid]);
                Topple(s, r, tray, 0, 0, g, ev);
                s.Topples[home] -= 1;   // a rejection isn't a topple
                foreach (int id in list)
                {
                    var e = Ent(s, id);
                    if (e != null)
                    {
                        float k = (float)g.RandfRange(3.0, 5.0);
                        float z = (float)g.RandfRange(-1.5, 1.5);
                        e.Vel = into * k + new Vector3(0, 3.0f, z);
                    }
                }
                tray.Vel = into * 4.0f + GdVec.Up * 3.0f;
                tray.NoJudge = s.Clock + 1.0;
            }
            return res;
        }

        /// <summary>game.gd:942-955 _despawn_tray: the tray and its layers go; the slot respawns TRAY_RESPAWN later.</summary>
        public static void DespawnTray(CkState s, CkEnt tray, CkEvents ev)
        {
            if (s.Stacks.TryGetValue(tray.Eid, out var list))
            {
                foreach (int id in list)
                {
                    var e = Ent(s, id);
                    if (e != null)
                    {
                        Unjoin(e, ev);
                        s.Ings.Remove(e.Eid);
                        s.Cook.Remove(e.Eid);
                        Despawn(s, e.Eid, ev);
                    }
                }
            }
            s.Stacks.Remove(tray.Eid);
            s.TrayQueue.Add((s.Clock + TrayRespawn, tray.Team, tray.Slot));
            s.Trays[tray.Team][tray.Slot] = -1;
            Despawn(s, tray.Eid, ev);
        }

        static void Despawn(CkState s, int eid, CkEvents ev)
        {
            s.Ents.Remove(eid);
            ev.Calls.Add(new CkCall(CkCallKind.Despawn, 0, eid, 0, 0, 0));
        }

        // ------------------------------------------------------------ belts, grill, cleanup

        /// <summary>mode.gd:298 in_box.</summary>
        public static bool InBox(Vector3 p, Vector3 lo, Vector3 hi) =>
            p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y && p.Z >= lo.Z && p.Z <= hi.Z;

        /// <summary>game.gd:325-331 spawn_ing, the rules' part: ingredient <paramref name="eid"/> (spawned by the
        /// engine at <paramref name="pos"/>, turned by <paramref name="yaw"/>; null = the transform of
        /// <paramref name="keepOf"/>) is busy now, born now, came from belt <paramref name="from"/>.</summary>
        public static CkEnt SpawnIng(CkState s, string kind, Vector3 pos, double? yaw, int keepOf, int stage, int from, int eid, CkEvents ev)
        {
            var e = new CkEnt { Eid = eid, Kind = kind, State = stage, Pos = pos, From = from, Born = s.Clock };
            s.Ents[eid] = e;
            s.Ings[eid] = s.Clock;
            ev.Calls.Add(new CkCall(CkCallKind.SpawnIng, keepOf, eid, 0, stage, yaw ?? 0.0, kind, pos, yaw == null));
            return e;
        }

        /// <summary>game.gd:1045-1074 _tick_belts: belts pull their loose items to the middle line, and deal the next
        /// item of the deck every belt_dt (twice as fast at last call), unless the belt is full (the oldest stale one
        /// goes) or the kitchen is.</summary>
        public static void TickBelts(CkState s, double dt, Func<int> newEid, GodotGlobalRandom g, CkEvents ev)
        {
            for (int t = 0; t < 2; t++)
            {
                var bb = BeltBox(t);
                int on = 0;
                foreach (int id in s.Ings.Keys())
                {
                    var e = Ent(s, id);
                    if (e == null || e.OnTray)
                        continue;
                    if (InBox(e.Pos, bb[0], bb[1]))
                    {
                        on += 1;
                        s.Ings[id] = s.Clock;
                        if (e.Grabbers == 0)
                        {
                            Vector3 v = e.Vel;
                            v.X = (float)GdMath.MoveToward(v.X, (Side(t) * BeltX - e.Pos.X) * 2.0, 4.0 * dt);
                            e.Vel = v;
                        }
                    }
                }
                s.BeltT[t] -= dt;
                if (s.BeltT[t] <= 0.0)
                {
                    s.BeltT[t] = s.BeltDt[t] * (s.LastCall ? 0.5 : 1.0);
                    if (on >= s.BeltCap[t])
                    {
                        ClearStaleBelt(s, t, ev);   // a full belt nobody takes from: the kitchen takes back the oldest
                        continue;
                    }
                    if (s.Ings.Count >= MaxIng)
                        continue;
                    if (s.Decks[t].Count == 0)
                        RefillDeck(s, t, g);
                    string k = s.Decks[t][s.Decks[t].Count - 1];
                    s.Decks[t].RemoveAt(s.Decks[t].Count - 1);
                    double yaw = g.Randf() * GdMath.TAU;
                    SpawnIng(s, k, new Vector3((float)(Side(t) * BeltX), 1.2f, -8.6f), yaw, 0, 0, t, newEid(), ev);
                }
            }
        }

        /// <summary>game.gd:1002-1016 _clear_stale_belt: the oldest loose item on the belt goes if it sat BELT_STALE.</summary>
        public static void ClearStaleBelt(CkState s, int t, CkEvents ev)
        {
            var bb = BeltBox(t);
            int oldest = -1;
            double ot = 1e9;
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e == null || e.OnTray || e.Grabbers > 0 || !InBox(e.Pos, bb[0], bb[1]))
                    continue;
                if (e.Born < ot)
                {
                    ot = e.Born;
                    oldest = id;
                }
            }
            if (oldest >= 0 && s.Clock - ot > BeltStale)
                PoofIng(s, oldest, ev);
        }

        /// <summary>game.gd:1077 _on_grill.</summary>
        public static bool OnGrill(CkEnt e) => InBox(e.Pos, GrateLo, GrateHi);

        /// <summary>game.gd:1081-1083 _over_grill.</summary>
        public static bool OverGrill(CkEnt e) =>
            e.Pos.Y < 2.6 && InBox(e.Pos, new Vector3(GrateLo.X, 0.5f, GrateLo.Z), new Vector3(GrateHi.X, 2.6f, GrateHi.Z));

        /// <summary>game.gd:1086-1121 _tick_grill: a patty let go at the edge slides on; patties on the grate cook,
        /// then burn, then turn to ash.</summary>
        public static void TickGrill(CkState s, double dt, Func<int> newEid, CkEvents ev)
        {
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e == null || e.Kind != "patty" || e.OnTray)
                    continue;
                // Let go of a patty at the grill's edge (you can't reach the middle): it slides onto the grate.
                if (e.Grabbers > 0)
                {
                    e.HeldNow = true;
                }
                else if (e.HeldNow)
                {
                    e.HeldNow = false;
                    Vector3 ep = e.Pos;
                    if (ep.Y > 0.9 && ep.Y < 2.6 && Math.Abs(ep.X) < GrateHi.X + 0.7 && Math.Abs(ep.Z) < GrateHi.Z + 0.7 && !OnGrill(e))
                    {
                        Vector3 to = new Vector3((float)GdMath.Clamp(ep.X, -1.1, 1.1), ep.Y, (float)GdMath.Clamp(ep.Z, -0.45, 0.45)) - ep;
                        e.Vel = new Vector3(to.X, 0, to.Z) * 3.0f + GdVec.Up * 1.5f;
                    }
                }
                if (!OnGrill(e))
                    continue;
                s.Ings[id] = s.Clock;
                if (e.Grabbers > 0)
                    continue;
                int who = e.LastToucher;
                if (who != 0)
                    e.PlacedBy = who;
                int st = e.State & 3;
                s.Cook[id] = s.Cook.Get(id, 0.0) + dt;
                if (st >= 2)
                {
                    if (s.Cook[id] >= CookT + BurnT + BurntLife)
                    {
                        ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, id, 0, 0, 0.6, "steam", e.Pos));
                        PoofIng(s, id, ev);
                    }
                    continue;
                }
                s.SteamT[id] = s.SteamT.Get(id, 0.0) - dt;
                if (s.SteamT[id] <= 0.0)
                {
                    s.SteamT[id] = 1.2;
                    ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, id, 0, 0, 0.35, "steam", e.Pos + GdVec.Up * 0.1f));
                }
                int want = s.Cook[id] >= CookT + BurnT ? 2 : (s.Cook[id] >= CookT ? 1 : 0);
                if (want != st)
                    SwapPatty(s, e, want, newEid, ev);
            }
        }

        /// <summary>game.gd:1124-1146 _swap_patty: the patty is replaced by one of the next stage (same place, heat,
        /// belt and cook); cooked / burnt count for whoever put it on.</summary>
        public static CkEnt SwapPatty(CkState s, CkEnt e, int stage, Func<int> newEid, CkEvents ev)
        {
            double heat = s.Cook.Get(e.Eid, 0.0);
            int from = e.From;
            int by = e.PlacedBy != 0 ? e.PlacedBy : e.LastToucher;
            s.Ings.Remove(e.Eid);
            s.Cook.Remove(e.Eid);
            s.SteamT.Remove(e.Eid);
            Despawn(s, e.Eid, ev);
            var n = SpawnIng(s, "patty", e.Pos, null, e.Eid, stage, from, newEid(), ev);
            s.Cook[n.Eid] = heat;
            if (by != 0)
            {
                n.PlacedBy = by;
                n.LastToucher = by;
            }
            if (stage == 1)
            {
                ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, n.Eid, 0, 0, 0.25, "click", e.Pos));
                if (by != 0)
                    s.Cooked[by] = s.Cooked.Get(by, 0) + 1;
            }
            else if (stage == 2)
            {
                ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, n.Eid, 0, 0, 0.4, "fire", e.Pos));
                if (by != 0)
                    s.Burnt[by] = s.Burnt.Get(by, 0) + 1;
            }
            return n;
        }

        /// <summary>game.gd:1149-1157 _flare_up: every loose patty on the grate jumps.</summary>
        public static void FlareUp(CkState s, GodotGlobalRandom g, CkEvents ev)
        {
            ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, 0, 0, 0, 1.2, "fire", new Vector3(0, 1, 0)));
            ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, 0, 0, 0, 0.5, "boom", new Vector3(0, 1, 0)));
            ev.Said.Add(("FLARE-UP!", true));
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e != null && e.Kind == "patty" && !e.OnTray && OnGrill(e) && e.Grabbers == 0)
                {
                    double a = g.Randf() * GdMath.TAU;
                    e.Vel = new Vector3((float)(Math.Cos(a) * 2.5), 5.0f, (float)(Math.Sin(a) * 2.5));
                }
            }
        }

        /// <summary>game.gd:1165-1190 _tick_cleanup (every 0.25 s): loose things nobody touched for LOOSE_LIFE go,
        /// and the oldest loose ones while there are more than MAX_ING.</summary>
        public static void TickCleanup(CkState s, double dt, CkEvents ev)
        {
            s.CleanT -= dt;
            if (s.CleanT > 0.0)
                return;
            s.CleanT = 0.25;
            var loose = new List<int>();
            foreach (int id in s.Ings.Keys())
            {
                var e = Ent(s, id);
                if (e == null)
                {
                    s.Ings.Remove(id);
                    s.Cook.Remove(id);
                    continue;
                }
                if (e.OnTray || e.Grabbers > 0)
                {
                    s.Ings[id] = s.Clock;
                    continue;
                }
                loose.Add(id);
            }
            foreach (int id in loose.ToArray())
            {
                if (s.Clock - s.Ings[id] > LooseLife)
                {
                    PoofIng(s, id, ev);
                    loose.Remove(id);
                }
            }
            if (s.Ings.Count > MaxIng)
            {
                GdSort.Custom(loose, (a, b) => s.Ings[a] < s.Ings[b]);
                foreach (int id in loose)
                {
                    if (s.Ings.Count <= MaxIng)
                        break;
                    PoofIng(s, id, ev);
                }
            }
        }

        /// <summary>game.gd:1193-1199 _poof_ing.</summary>
        public static void PoofIng(CkState s, int id, CkEvents ev)
        {
            var e = Ent(s, id);
            s.Ings.Remove(id);
            s.Cook.Remove(id);
            if (e != null)
            {
                ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, id, 0, 0, 0.3, "poof", e.Pos));
                Despawn(s, id, ev);
            }
        }

        /// <summary>game.gd:958-994 _tick_trays: a tray that's gone respawns TRAY_RESPAWN later; an empty tray (or one
        /// on the grass) left away from its table goes home after TRAY_HOME_T (its layers fall off first).
        /// <paramref name="newEid"/> = the engine spawns a tray and returns its eid.</summary>
        public static void TickTrays(CkState s, CkRoster r, Func<int> newEid, GodotGlobalRandom g, CkEvents ev)
        {
            for (int t = 0; t < 2; t++)
            {
                for (int slot = 0; slot < s.Trays[t].Count; slot++)
                {
                    int id = s.Trays[t][slot];
                    if (id >= 0 && Ent(s, id) == null)
                    {
                        s.Stacks.Remove(id);
                        s.Trays[t][slot] = -1;
                        s.TrayQueue.Add((s.Clock + TrayRespawn, t, slot));
                    }
                }
            }
            for (int t = 0; t < 2; t++)
            {
                for (int slot = 0; slot < s.Trays[t].Count; slot++)
                {
                    var tr = Ent(s, s.Trays[t][slot]);
                    if (tr == null)
                        continue;
                    Vector3 home = SlotPos(t, slot, s.Trays[t].Count);
                    bool onGround = tr.Pos.Y < 0.7;
                    if ((s.Stacks[tr.Eid].Count == 0 || onGround) && tr.Grabbers == 0 && tr.Pos.DistanceTo(home) > 1.5)
                    {
                        tr.AwayT = tr.AwayT + 1.0 / 60.0;
                        if (tr.AwayT > TrayHomeT)
                        {
                            if (s.Stacks[tr.Eid].Count > 0)
                            {
                                Topple(s, r, tr, 0, 0, g, ev);
                                s.Topples[t] -= 1;   // not a real topple, just tidying up
                            }
                            ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, tr.Eid, 0, 0, 0.5, "poof", tr.Pos));
                            tr.Pos = home;
                            tr.Vel = Vector3.Zero;
                            ev.Calls.Add(new CkCall(CkCallKind.ResetProp, 0, tr.Eid, t, slot, 0, "", home));
                            tr.AwayT = 0.0;
                            ev.Calls.Add(new CkCall(CkCallKind.Fx, 0, tr.Eid, 0, 0, 0.5, "poof", home));
                        }
                    }
                    else
                    {
                        tr.AwayT = 0.0;
                    }
                }
            }
            foreach (var q in s.TrayQueue.ToArray())
            {
                if (s.Clock >= q.T)
                {
                    s.TrayQueue.Remove(q);
                    if (s.Trays[q.Team][q.Slot] < 0)
                        SpawnTray(s, q.Team, q.Slot, newEid(), ev);
                }
            }
        }

        /// <summary>game.gd:867-877 _tick_windows: a tray in either window's hatch is served there.</summary>
        public static void TickWindows(CkState s, CkRoster r, GodotGlobalRandom g, CkEvents ev)
        {
            for (int t = 0; t < 2; t++)
            {
                for (int k = 0; k < s.Trays[t].Count; k++)
                {
                    var tray = Ent(s, s.Trays[t][k]);
                    if (tray == null || s.Clock < tray.NoJudge)
                        continue;
                    for (int w = 0; w < 2; w++)
                    {
                        var hb = Hatch(w);
                        if (InBox(tray.Pos, hb[0], hb[1]))
                        {
                            Serve(s, r, tray, w, g, ev);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>game.gd:1202-1204 on_prop_fell.</summary>
        public static void OnPropFell(CkState s, int eid, CkEvents ev)
        {
            s.Ings.Remove(eid);
            Despawn(s, eid, ev);
        }
    }
}
