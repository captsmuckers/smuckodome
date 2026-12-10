using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PatioPanic
{
    /// <summary>
    /// games/patio_panic/game.gd, the pure parts (cards 82 and 83): the deck grid, the colour calls (pick, squeeze,
    /// the calm / warn / drop / rise cycle), the position judgement, board states, splash-outs, the lounge, the round
    /// end, overtime, the light bump and the bots.
    /// Engine side (phase 4, on RoundModeBase): META, build_static / _scenery / _flag_spots, board and flag entities
    /// (_board_parts, _shape_parts, _set_flags: a "flags" call; _reskin: a "reskin" call), board transforms while they
    /// shake / fall / rise (from TState / TT and the server clock), _flag's tint (Lit), splash fx, server_tick wiring
    /// (bot inputs, then the round machine, then TilesTick, BumpTick, PendingTick), voice_fx's base case, labs,
    /// extra_results (award lines over ShovesIn / Survived / FirstIn), prompt_for. Global randomness comes in as a
    /// GodotGlobalRandom; every draw the GDScript makes is kept (the creak's pitch too).
    /// </summary>
    public static class PatioRules
    {
        /// <summary>game.gd:60 board size.</summary>
        public const double T = 2.0;
        /// <summary>game.gd:61</summary>
        public const double BoardH = 0.25;
        /// <summary>game.gd:62 half size of the pool.</summary>
        public const double PoolH = 9.6;
        /// <summary>game.gd:63</summary>
        public const double WaterY = -1.3;
        /// <summary>game.gd:64</summary>
        public const double FloorY = -3.2;
        /// <summary>game.gd:65 where dropped boards wait (under the water).</summary>
        public const double DownY = -3.8;
        /// <summary>game.gd:66 player centre below this = in the water.</summary>
        public const double OutY = -0.4;
        /// <summary>game.gd:67 how long the dropped boards stay down.</summary>
        public const double DownHold = 1.8;
        /// <summary>game.gd:68</summary>
        public const double Rise = 1.1;
        /// <summary>game.gd:69 boards fall faster than people, so you drop off them.</summary>
        public const double FallG = 16.0;
        /// <summary>game.gd:70 splash, then you're sent to the lounge.</summary>
        public const double OutDelay = 1.0;
        /// <summary>game.gd:71</summary>
        public static readonly Vector3 Lounge = new Vector3(0f, 0.0f, (float)(PoolH + 4.0));
        /// <summary>game.gd:72-75 the colour names (the colours themselves are engine side).</summary>
        public static readonly string[] ColNames = { "RED", "BLUE", "GREEN", "PURPLE", "PINK", "WHITE" };
        /// <summary>game.gd:76 the stock slap: facing * 6 + up * 2.5 (m/s).</summary>
        public const double SlapV = 6.0;
        /// <summary>game.gd:77</summary>
        public const double SlapUp = 2.5;
        /// <summary>game.gd:78 the light bump's glide starts at this speed (m/s) ...</summary>
        public const double BumpV = 5.5;
        /// <summary>game.gd:79 ... and eases to nothing over this long.</summary>
        public const double BumpT = 0.7;
        /// <summary>game.gd:80 a little hop (m/s).</summary>
        public const double BumpUp = 1.0;
        /// <summary>game.gd:81 a bump never carries you closer than this to the deck edge.</summary>
        public const double EdgeKeep = 0.5;
        /// <summary>game.gd:83 this long after the drop, anyone not over a called board that's up is out.</summary>
        public const double JudgeT = 0.5;
        /// <summary>game.gd:84 from here every call leaves only SQUEEZE_SAFE boards of the colour.</summary>
        public const double SqueezeAt = 40.0;
        /// <summary>game.gd:85</summary>
        public const int SqueezeSafe = 2;
        /// <summary>game.gd:86 overtime: one safe board a call, and quick calls.</summary>
        public const double OtWarn = 1.2;
        /// <summary>game.gd:87</summary>
        public const double OtCalm = 0.6;
        /// <summary>game.gd:89 a shape per colour.</summary>
        public static readonly string[] Shapes = { "circle", "square", "plus", "diamond", "ring", "bars" };
        /// <summary>game.gd:90-91</summary>
        public static readonly string[] BotNames = { "Noodle", "Floatie", "Cannonball", "Chlorine", "Lifeguard", "Belly Flop",
            "Sunscreen", "Goggles", "Splash", "Towel", "Deep End", "Inflatable", "Snorkel", "Dive", "Ripple" };
        /// <summary>game.gd:133 _init round_time.</summary>
        public const double RoundTime = 60.0;
        /// <summary>game.gd:137 _init kill_y.</summary>
        public const double KillY = -8.0;

        const double Tau = Math.PI * 2.0;

        // ------------------------------------------------------------------ card 82 (A)

        /// <summary>game.gd:224-232 _grid_for: boards per side for n players.</summary>
        public static int GridFor(int n)
        {
            if (n <= 3)
                return 5;
            if (n <= 6)
                return 6;
            if (n <= 9)
                return 7;
            return 8;
        }

        /// <summary>game.gd:235-238 _headcount: players about to play. <paramref name="netPlayers"/> = Net.players.size().</summary>
        public static int Headcount(bool suddenDeath, int roundN, int everyoneCount, int netPlayers)
        {
            if (suddenDeath || roundN > 1)
                return Math.Max(everyoneCount, 1);
            return Math.Max(everyoneCount, netPlayers);
        }

        /// <summary>game.gd:241-245 _tile_pos: the centre of board i (top at y = 0).</summary>
        public static Vector3 TilePos(int grid, int i)
        {
            int gx = i % grid;
            int gz = i / grid;
            double o = (grid - 1) * 0.5;
            return new Vector3((float)((gx - o) * T), (float)(-BoardH * 0.5), (float)((gz - o) * T));
        }

        /// <summary>game.gd:248-254 _tile_at: the board under p, -1 off the deck.</summary>
        public static int TileAt(int grid, Vector3 p)
        {
            double o = grid * T * 0.5;
            int gx = (int)Math.Floor((p.X + o) / T);
            int gz = (int)Math.Floor((p.Z + o) / T);
            if (gx < 0 || gz < 0 || gx >= grid || gz >= grid)
                return -1;
            return gz * grid + gx;
        }

        /// <summary>game.gd:307-312 round_spawn: a ring on the deck. <paramref name="everyoneCount"/> = everyone().size(),
        /// <paramref name="headcount"/> = _headcount().</summary>
        public static Vector3 RoundSpawn(int i, int everyoneCount, int headcount)
        {
            int n = Math.Max(everyoneCount, 1);
            int g = GridFor(headcount);
            double r = (g - 1) * T * 0.32;
            double a = Tau * i / n + 0.4;
            return new Vector3((float)(Math.Cos(a) * r), 1.0f, (float)(Math.Sin(a) * r));
        }

        /// <summary>game.gd:393-394 colours_now: 4 colours, a new one every 3 calls, up to 6.</summary>
        public static int ColoursNow(int k) => Math.Min(4 + k / 3, ColNames.Length);

        /// <summary>game.gd:397-398 warn_time</summary>
        public static double WarnTime(int k) => Math.Max(1.35, 3.0 - 0.2 * k);

        /// <summary>game.gd:401-402 calm_time</summary>
        public static double CalmTime(int k) => Math.Max(0.7, 2.2 - 0.18 * k);

        /// <summary>game.gd:825-826 _hash01</summary>
        public static double Hash01(double a) => GdMath.FMod(Math.Abs(Math.Sin(a) * 43758.5453), 1.0);

        /// <summary>game.gd:728-729 overtime_center: the last safe board of an overtime squeeze, else the middle.</summary>
        public static Vector3 OvertimeCenter(PpState s) => s.OtBoard >= 0 ? TilePos(s.Grid, s.OtBoard) : Vector3.Zero;

        /// <summary>game.gd:705-711 voice_fx: "muffled" while in the water (true here); otherwise the base voice_fx.</summary>
        public static bool InWater(Vector3 pos) => pos.Y < OutY && Math.Abs(pos.X) < PoolH && Math.Abs(pos.Z) < PoolH;

        /// <summary>game.gd:741-742 bench_spot (and _to_lounge's spot): somewhere in the lounge. Two draws, x then z.</summary>
        public static Vector3 LoungeSpot(GodotGlobalRandom g)
        {
            float x = (float)g.RandfRange(-5.0, 5.0);
            float z = (float)g.RandfRange(-0.4, 1.0);
            return Lounge + new Vector3(x, 1.4f, z);
        }

        /// <summary>game.gd:405-423 _pick_call: a colour in play that's on the deck and not the last call (later calls:
        /// one of the two scarcest); one randi() for the pick (none when there is no option).</summary>
        public static int PickCall(PpState s, GodotGlobalRandom g)
        {
            int cols = ColoursNow(s.Calls);
            var count = new List<int>();
            for (int c = 0; c < cols; c++)
                count.Add(0);
            for (int i = 0; i < s.TCol.Count; i++)
                if (s.TCol[i] < cols)
                    count[s.TCol[i]] += 1;
            var opts = new List<int>();
            for (int c = 0; c < cols; c++)
                if (count[c] >= 1 && c != s.PrevCall)
                    opts.Add(c);
            if (opts.Count == 0)
                return s.TCol[0];
            if (s.Calls >= 2)
            {
                // later calls: one of the two scarcest colours
                GdSort.Custom(opts, (a, b) => count[a] < count[b]);
                opts = opts.GetRange(0, Math.Min(2, opts.Count));
            }
            return opts[(int)(g.Randi() % (uint)opts.Count)];
        }

        /// <summary>game.gd:536-558 _squeeze: leave only <paramref name="keep"/> boards of the called colour up (nearest
        /// the middle); the rest are reskinned another colour (one randi() each). No such board: the up board nearest
        /// the middle takes the colour first.</summary>
        public static void Squeeze(PpState s, int keep, GodotGlobalRandom g)
        {
            var mine = new List<int>();
            for (int i = 0; i < s.TCol.Count; i++)
                if (s.TCol[i] == s.CallCol && s.TState[i] == 0)
                    mine.Add(i);
            if (mine.Count == 0)
            {
                int best = -1;
                for (int i = 0; i < s.TCol.Count; i++)
                    if (s.TState[i] == 0 && (best < 0 || TilePos(s.Grid, i).LengthGd() < TilePos(s.Grid, best).LengthGd()))
                        best = i;
                if (best < 0)
                    return;
                Reskin(s, best, s.CallCol, TilePos(s.Grid, best));
                mine = new List<int> { best };
            }
            GdSort.Custom(mine, (a, b) => TilePos(s.Grid, a).LengthGd() < TilePos(s.Grid, b).LengthGd());
            int cols = ColoursNow(s.Calls);
            for (int j = keep; j < mine.Count; j++)
            {
                int i = mine[j];
                int ci = (s.CallCol + 1 + (int)(g.Randi() % (uint)Math.Max(cols - 1, 1))) % Math.Max(cols, 2);
                Reskin(s, i, ci, TilePos(s.Grid, i));
            }
            s.SqueezeMax = Math.Max(s.SqueezeMax, Math.Min(keep, mine.Count));
            s.OtBoard = mine[0];
        }

        /// <summary>game.gd:637-641 _reskin: board i becomes colour ci (a new entity at pos: a "reskin" call; its Lit is 0).</summary>
        public static void Reskin(PpState s, int i, int ci, Vector3 pos)
        {
            s.TCol[i] = ci;
            s.Lit[i] = 0;
            s.Log.Add(new PpCall("reskin", i, ci, pos));
        }

        /// <summary>game.gd:832-891 bot_input: head for the nearest safe board once the call is in (after a reaction
        /// time while it warns; sometimes the second nearest), sprint when far, shove a neighbour while boards are
        /// down. <paramref name="skill"/> = BotBrain.skill(pid). Null = no body.</summary>
        public static InputFrame? BotInput(PpState s, int pid, double t, string phase, PpRoster roster, double skill)
        {
            if (!roster.Bodies.TryGetValue(pid, out var p))
                return null;
            if (s.Out.Has(pid) || phase != "play" || s.TCol.Count == 0)
            {
                Vector2 idle = phase != "play"
                    ? new Vector2((float)Math.Sin(t * 0.5 + pid), (float)Math.Cos(t * 0.4 + pid)) * 0.2f
                    : Vector2.Zero;
                return new InputFrame { Move = idle, Aim = GdVec.Forward };
            }
            Vector3 pos = p.Pos;
            double half = s.Grid * T * 0.5 - 0.8;
            Vector3 target = new Vector3((float)(Math.Sin(t * 0.3 + pid) * half * 0.5), 0f,
                (float)(Math.Cos(t * 0.27 + pid * 1.3) * half * 0.5));
            double react = (0.3 + 0.6 * Hash01(pid * 1.7 + s.Calls * 3.1)) * GdMath.Lerp(1.3, 0.6, skill);
            int onTile = TileAt(s.Grid, pos);
            if (s.CallCol >= 0 && (s.Cyc != "warn" || WarnTime(s.Calls) - s.CycT > react))
            {
                if (onTile >= 0 && s.TCol[onTile] == s.CallCol && s.TState[onTile] == 0)
                {
                    target = TilePos(s.Grid, onTile);
                }
                else
                {
                    // head for the nearest safe board (sometimes, in a panic, the second nearest)
                    int best = -1;
                    int second = -1;
                    double bd = double.PositiveInfinity;
                    double sd = double.PositiveInfinity;
                    for (int i = 0; i < s.TCol.Count; i++)
                    {
                        if (s.TCol[i] != s.CallCol || s.TState[i] != 0)
                            continue;
                        Vector3 tp = TilePos(s.Grid, i);
                        float d = new Vector3(pos.X, tp.Y, pos.Z).DistanceTo(tp);
                        if (d < bd)
                        {
                            second = best;
                            sd = bd;
                            best = i;
                            bd = d;
                        }
                        else if (d < sd)
                        {
                            second = i;
                            sd = d;
                        }
                    }
                    int pick = best;
                    if (second >= 0 && Hash01(pid * 0.37 + s.Calls * 0.618) < 0.3 * (1.0 - skill) + 0.05)
                        pick = second;
                    if (pick >= 0)
                        target = TilePos(s.Grid, pick);
                }
            }
            Vector3 to = new Vector3(target.X - pos.X, 0f, target.Z - pos.Z);
            float toLen = to.LengthGd();
            Vector3 mv = toLen > 0.15 ? to.Normalized() * (float)GdMath.Clamp(toLen * 1.4, 0.0, 1.0) : Vector3.Zero;
            int b = 0;
            if (toLen > 3.0)
                b |= 16;
            Vector3 aim = mv;
            // shove a neighbour while the boards are shaking or gone
            if (s.CallCol >= 0 && p.SlapCd <= 0.0 && Hash01(Math.Floor(t * 2.0) + pid * 1.1) < 0.35)
            {
                foreach (var kv in roster.Bodies)
                {
                    var o = kv.Value;
                    if (o == p || s.Out.Has(o.Pid))
                        continue;
                    Vector3 d = o.Pos - pos;
                    d.Y = 0f;
                    if (d.LengthGd() < 1.3)
                    {
                        aim = d.Normalized();
                        mv = aim * 0.6f;
                        b |= 4;
                        break;
                    }
                }
            }
            Vector2 m = new Vector2(mv.X, mv.Z).LimitLength(1.0);
            return new InputFrame { Move = m, Aim = aim.LengthGd() > 0.01 ? aim : GdVec.Forward, Held = (Buttons)b };
        }

        /// <summary>game.gd:757-763 on_slap: remember the shove, then the light bump.</summary>
        public static void OnSlap(PpState s, PpBody a, PpBody b)
        {
            s.LastShove[b.Pid] = (a.Pid, s.Clock);
            LightBump(s, a, b);
        }

        /// <summary>game.gd:766-775 _light_bump: take the stock slap's impulse back, a little hop, stand them up, start
        /// the glide. Two "imp" calls (per unit mass).</summary>
        public static void LightBump(PpState s, PpBody a, PpBody b)
        {
            Vector3 dir = a.Facing;
            dir.Y = 0f;
            if (dir.LengthGd() < 0.01)
                return;
            dir = dir.Normalized();
            s.Log.Add(new PpCall("imp", b.Pid, 0, -(dir * (float)SlapV + GdVec.Up * (float)SlapUp)));
            s.Log.Add(new PpCall("imp", b.Pid, 0, GdVec.Up * (float)BumpUp));
            b.Knocked = 0.0;
            s.Bumps[b.Pid] = (dir, 0.0);
        }

        /// <summary>game.gd:778-800 _bump_tick: the glide, easing off over BUMP_T, never out past the deck edge.</summary>
        public static void BumpTick(PpState s, double dt, PpRoster roster)
        {
            double lim = s.Grid * T * 0.5 - EdgeKeep;
            foreach (int pid in s.Bumps.Keys())
            {
                bool has = roster.Bodies.TryGetValue(pid, out var p);
                double bt = s.Bumps[pid].T + dt;
                if (!has || bt >= BumpT || s.Out.Has(pid))
                {
                    s.Bumps.Remove(pid);
                    continue;
                }
                Vector3 dir = s.Bumps[pid].Dir;
                s.Bumps[pid] = (dir, bt);
                Vector3 pos = p.Pos;
                Vector3 v = p.Vel;
                double want = BumpV * (1.0 - bt / BumpT);
                // x, z: glide along, but never out past the deck edge
                {
                    double posAx = pos.X, dirAx = dir.X, vAx = v.X;
                    if (Math.Abs(posAx) > lim - 0.05 && GdMath.Sign(dirAx) == GdMath.Sign(posAx))
                    {
                        if (GdMath.Sign(vAx) == GdMath.Sign(posAx))
                            v.X = 0f;
                    }
                    else
                    {
                        double w = dirAx * want;
                        if (Math.Abs(w) > Math.Abs(vAx) || GdMath.Sign(w) != GdMath.Sign(vAx))
                            v.X = (float)w;
                    }
                }
                {
                    double posAx = pos.Z, dirAx = dir.Z, vAx = v.Z;
                    if (Math.Abs(posAx) > lim - 0.05 && GdMath.Sign(dirAx) == GdMath.Sign(posAx))
                    {
                        if (GdMath.Sign(vAx) == GdMath.Sign(posAx))
                            v.Z = 0f;
                    }
                    else
                    {
                        double w = dirAx * want;
                        if (Math.Abs(w) > Math.Abs(vAx) || GdMath.Sign(w) != GdMath.Sign(vAx))
                            v.Z = (float)w;
                    }
                }
                p.Vel = v;
            }
        }

        // ------------------------------------------------------------------ card 83 (B)

        /// <summary>game.gd:315-374 setup_round without the labs and entities: the grid for the headcount, the deal
        /// (a bag of i % colours, Array.shuffle on the global generator), boards up, flags idle (a "flags" -1 call),
        /// the cycle reset, everyone's eliminated flag cleared. <paramref name="netPlayers"/> = Net.players.size().</summary>
        public static void SetupRound(PpState s, PpRoster roster, int roundN, bool suddenDeath, int netPlayers, GodotGlobalRandom g)
        {
            // (the lab bot spawns and the entity despawns are engine side; Net.lab is left out)
            s.Grid = GridFor(Headcount(suddenDeath, roundN, roster.Everyone.Count, netPlayers));
            int cols = ColoursNow(0);
            var bag = new List<int>();
            for (int i = 0; i < s.Grid * s.Grid; i++)
                bag.Add(i % cols);
            g.Shuffle(bag);
            s.TCol = bag;
            s.TState = new List<int>();
            s.TT = new List<double>();
            s.Lit = new List<int>();
            for (int i = 0; i < s.Grid * s.Grid; i++)
            {
                s.TState.Add(0);
                s.TT.Add(0.0);
                s.Lit.Add(0);
            }
            s.Log.Add(new PpCall("flags", -1));   // _set_flags(-1): the flags go idle
            s.CallCol = -1;
            s.Cyc = "calm";
            s.CycT = 1.5;
            s.Calls = 0;
            s.Clock = 0.0;
            s.Out.Clear();
            s.Pending.Clear();
            s.LastShove.Clear();
            s.Bumps.Clear();
            s.PrevCall = -1;
            s.JudgeT = -1.0;
            s.OtBoard = -1;
            foreach (int pid in roster.Everyone)
                if (roster.Bodies.TryGetValue(pid, out var pl))
                    pl.Eliminated = false;
        }

        /// <summary>game.gd:452-473 round_tick without the labs: the clock, the call cycle, the judgement, splash-outs,
        /// then the round end ("end" call) when one or nobody is dry (several in together: OvertimePick).</summary>
        public static void RoundTick(PpState s, double dt, bool overtime, PpRoster roster, GodotGlobalRandom g)
        {
            s.Clock += dt;
            s.FellNow.Clear();
            CycleTick(s, dt, overtime, roster, g);
            JudgeTick(s, dt, roster);
            OutTick(s, roster);
            // (the lab ticks return here in the GDScript; Net.lab is left out)
            List<int> alive = AliveIds(s, roster);
            int n = roster.Everyone.Count;
            if (n >= 2 && alive.Count <= 1)
            {
                // The last ones all went in together: whoever was nearest a safe board (or the middle) takes it.
                List<int> winners;
                if (alive.Count > 0)
                    winners = alive;
                else if (s.FellNow.Count > 1)
                    winners = OvertimePick(s, roster, s.FellNow);
                else
                    winners = new List<int>(s.FellNow);
                s.Log.Add(new PpCall("end", W: winners));
            }
            else if (n == 1 && alive.Count == 0)
            {
                s.Log.Add(new PpCall("end", W: new List<int>()));
            }
        }

        /// <summary>game.gd:476-533 _cycle_tick: calm -&gt; (call: the other boards shake, the flags, "RED!", a creak
        /// with a random pitch) warn -&gt; (they fall, the judgement clock starts) drop -&gt; (they rise) rise -&gt; (the
        /// dry survive a call) calm.</summary>
        public static void CycleTick(PpState s, double dt, bool overtime, PpRoster roster, GodotGlobalRandom g)
        {
            s.CycT -= dt;
            if (s.CycT > 0.0)
                return;
            switch (s.Cyc)
            {
                case "calm":
                    s.CallCol = PickCall(s, g);
                    // (the lab's forced call is left out)
                    if (s.CallCol == s.PrevCall)
                        s.Repeats += 1;
                    s.PrevCall = s.CallCol;
                    if (overtime)
                        Squeeze(s, 1, g);
                    else if (s.Clock >= SqueezeAt)
                        Squeeze(s, SqueezeSafe, g);
                    for (int i = 0; i < s.TCol.Count; i++)
                        if (s.TState[i] == 0 && s.TCol[i] != s.CallCol)
                        {
                            s.TState[i] = 1;
                            s.TT[i] = 0.0;
                        }
                    s.Log.Add(new PpCall("flags", s.CallCol));   // _set_flags(call_col)
                    s.Log.Add(new PpCall("say", Text: GdFormat.F("%s!", ColNames[s.CallCol]), Big: true));
                    s.Cyc = "warn";
                    s.CycT = overtime ? OtWarn : WarnTime(s.Calls);
                    s.CallsTotal += 1;
                    // the other boards start shaking: the creak, with its random pitch (the draw stays)
                    s.Log.Add(new PpCall("sfx", X: g.RandfRange(0.85, 1.15)));
                    break;
                case "warn":
                    int k = 0;
                    for (int i = 0; i < s.TCol.Count; i++)
                        if (s.TState[i] == 1)
                        {
                            s.TState[i] = 2;
                            s.TT[i] = 0.0;
                            Flag(s, i, false);
                            k += 1;
                            // k % 4 == 1: game.fx("splash", ...) -- engine side, dropped
                        }
                    s.Cyc = "drop";
                    s.CycT = DownHold + 0.5;
                    s.JudgeT = JudgeT;
                    break;
                case "drop":
                    for (int i = 0; i < s.TCol.Count; i++)
                        if (s.TState[i] == 3)
                        {
                            s.TState[i] = 4;
                            s.TT[i] = 0.0;
                        }
                    s.Cyc = "rise";
                    s.CycT = Rise + 0.1;
                    break;
                case "rise":
                    foreach (int pid in AliveIds(s, roster))
                        s.Survived[pid] = s.Survived.Get(pid, 0L) + 1;
                    s.Calls += 1;
                    s.CallCol = -1;
                    s.Log.Add(new PpCall("flags", -1));   // _set_flags(-1)
                    s.Cyc = "calm";
                    s.CycT = overtime ? OtCalm : CalmTime(s.Calls);
                    if (s.Calls == 6)
                        s.Log.Add(new PpCall("say", Text: "FASTER!", Big: false));
                    break;
            }
        }

        /// <summary>game.gd:561-575 _judge_tick: JUDGE_T after the drop, everyone dry not over a called board that's up
        /// splashes out.</summary>
        public static void JudgeTick(PpState s, double dt, PpRoster roster)
        {
            if (s.JudgeT < 0.0)
                return;
            s.JudgeT -= dt;
            if (s.JudgeT > 0.0)
                return;
            s.JudgeT = -1.0;
            foreach (int pid in AliveIds(s, roster))
            {
                if (!roster.Bodies.TryGetValue(pid, out var p))
                    continue;
                int i = TileAt(s.Grid, p.Pos);
                if (i < 0 || s.TCol[i] != s.CallCol || s.TState[i] != 0)
                {
                    s.Judged += 1;
                    SplashOut(s, p, roster);
                }
            }
        }

        /// <summary>game.gd:578-609 _tiles_tick, the state part (transforms are engine side): shaking boards blink
        /// (Lit), falling ones reach DOWN_Y and are reskinned (one randi() % colours_now(calls + 1)) and wait, rising
        /// ones come up after RISE. Off "play" mid-call: ResetBoards.</summary>
        public static void TilesTick(PpState s, double dt, string phase, GodotGlobalRandom g)
        {
            for (int i = 0; i < s.TCol.Count; i++)
            {
                Vector3 basePos = TilePos(s.Grid, i);
                switch (s.TState[i])
                {
                    case 1:
                        s.TT[i] += dt;
                        double k = GdMath.Clamp(s.TT[i] / WarnTime(s.Calls), 0.0, 1.0);
                        // (the shake transform is engine side) short blinks: the true colour stays readable
                        Flag(s, i, GdMath.FMod(s.TT[i] * (2.5 + 5.0 * k) + i * 0.37, 1.0) < 0.22);
                        break;
                    case 2:
                        s.TT[i] += dt;
                        double y = basePos.Y - 0.08 - 0.5 * FallG * s.TT[i] * s.TT[i];
                        if (y <= DownY)
                        {
                            Reskin(s, i, (int)(g.Randi() % (uint)ColoursNow(s.Calls + 1)),
                                new Vector3(basePos.X, (float)DownY, basePos.Z));
                            s.TState[i] = 3;
                        }
                        // (else the fall transform is engine side)
                        break;
                    case 4:
                        s.TT[i] += dt;
                        // (the rise transform is engine side)
                        if (s.TT[i] >= Rise)
                            s.TState[i] = 0;
                        break;
                }
            }
            if (phase != "play" && s.Cyc != "calm")
                ResetBoards(s);
        }

        /// <summary>game.gd:612-623 _reset_boards: shaking boards back up, sunk ones rise, the cycle back to calm,
        /// flags idle.</summary>
        public static void ResetBoards(PpState s)
        {
            for (int i = 0; i < s.TCol.Count; i++)
            {
                if (s.TState[i] == 1)
                {
                    s.TState[i] = 0;
                    Flag(s, i, false);
                    // (the board transform back to base is engine side)
                }
                else if (s.TState[i] == 3)
                {
                    s.TState[i] = 4;
                    s.TT[i] = 0.0;
                }
            }
            s.Cyc = "calm";
            s.CallCol = -1;
            s.Log.Add(new PpCall("flags", -1));   // _set_flags(-1)
        }

        /// <summary>game.gd:626-634 _flag: the board's net_flags (Lit) = on ? 1 : 0.</summary>
        public static void Flag(PpState s, int i, bool on)
        {
            // (the entity's net_flags and the tint are engine side; only the state is ported)
            s.Lit[i] = on ? 1 : 0;
        }

        /// <summary>game.gd:644-651 _pending_tick: the splashed go to the lounge after OUT_DELAY.</summary>
        public static void PendingTick(PpState s, double dt, PpRoster roster, GodotGlobalRandom g)
        {
            foreach (int pid in s.Pending.Keys())
            {
                s.Pending[pid] -= dt;
                if (s.Pending[pid] <= 0.0)
                {
                    s.Pending.Remove(pid);
                    if (roster.Bodies.TryGetValue(pid, out var p))
                        ToLounge(s, p, g);
                }
            }
        }

        /// <summary>game.gd:654-656 _to_lounge: respawn in the lounge, eliminated.</summary>
        public static void ToLounge(PpState s, PpBody p, GodotGlobalRandom g)
        {
            s.Log.Add(new PpCall("respawn", p.Pid, V: LoungeSpot(g)));
            p.Eliminated = true;
        }

        /// <summary>game.gd:659-666 _out_tick: in the water or off the deck = splash.</summary>
        public static void OutTick(PpState s, PpRoster roster)
        {
            foreach (int pid in roster.Bodies.Keys())   // players(): the bodies, in order
            {
                var p = roster.Bodies[pid];
                if (s.Out.Has(pid))
                    continue;
                Vector3 pos = p.Pos;
                if (pos.Y < OutY || Math.Abs(pos.X) > PoolH + 0.6 || Math.Abs(pos.Z) > PoolH + 0.6)
                    SplashOut(s, p, roster);
            }
        }

        /// <summary>game.gd:669-684 _splash_out: out, pending for the lounge, first-in and shoved-in credits, the call.</summary>
        public static void SplashOut(PpState s, PpBody p, PpRoster roster)
        {
            int pid = p.Pid;
            s.Out[pid] = true;
            s.FellNow.Add(pid);
            s.OutsTotal += 1;
            s.Pending[pid] = OutDelay;
            // game.fx("splash", ...) -- engine side, dropped
            if (s.Out.Count == 1 && roster.Everyone.Count >= 3)
                ModeScoring.Bump(s.FirstIn, pid);
            var sh = s.LastShove.Get(pid, (0, -100.0));
            if (s.Clock - sh.Clock < 2.5 && sh.Shover != pid && sh.Shover != 0)
                ModeScoring.Bump(s.ShovesIn, sh.Shover);
            int left = AliveIds(s, roster).Count;
            string tail = left > 1 ? GdFormat.F("  ·  %d LEFT", left) : "";
            s.Log.Add(new PpCall("say", Text: GdFormat.F("%s: SPLASH%s", PNameOf(roster, pid).ToUpperInvariant(), tail),
                Big: left <= 2));
        }

        /// <summary>game.gd:687-693 pname_of: the roster name, else the body's name if not empty, else "someone".</summary>
        public static string PNameOf(PpRoster roster, int pid)
        {
            if (roster.Names.TryGetValue(pid, out var nm))
                return nm;
            if (roster.Bodies.TryGetValue(pid, out var p) && p.PName != "")
                return p.PName;
            return "someone";
        }

        /// <summary>game.gd:696-701 alive_ids: everyone not out who has a body. (timeout_winners :714-716 is the same.)</summary>
        public static List<int> AliveIds(PpState s, PpRoster roster)
        {
            var ids = new List<int>();
            foreach (int pid in roster.Everyone)
                if (!s.Out.Has(pid) && roster.Bodies.Has(pid))
                    ids.Add(pid);
            return ids;
        }

        /// <summary>game.gd:721-725 overtime_begin: count it; a calm wait shortens to 0.3 s. Always true.</summary>
        public static bool OvertimeBegin(PpState s)
        {
            s.OtRounds += 1;
            if (s.Cyc == "calm")
                s.CycT = Math.Min(s.CycT, 0.3);
            return true;
        }

        /// <summary>round_mode.gd:153-165 overtime_pick: of the tied, the one nearest OvertimeCenter (flat), else none.</summary>
        public static List<int> OvertimePick(PpState s, PpRoster roster, List<int> tied)
        {
            int best = 0;
            float bd = float.PositiveInfinity;
            Vector3 c = OvertimeCenter(s);
            foreach (int pid in tied)
            {
                if (!roster.Bodies.TryGetValue(pid, out var p))
                    continue;
                float d = new Vector2(p.Pos.X - c.X, p.Pos.Z - c.Z).LengthGd();
                if (d < bd)
                {
                    bd = d;
                    best = pid;
                }
            }
            return best != 0 ? new List<int> { best } : new List<int>();
        }

        /// <summary>game.gd:745-748 on_player_fell: out (while playing) and to the lounge.</summary>
        public static void OnPlayerFell(PpState s, PpBody p, string phase, GodotGlobalRandom g)
        {
            if (phase == "play" && !s.Out.Has(p.Pid))
                s.Out[p.Pid] = true;
            ToLounge(s, p, g);
        }

        /// <summary>game.gd:751-754 on_player_spawned: joined mid-round = out, watches from the lounge.</summary>
        public static void OnPlayerSpawned(PpState s, PpBody p, int roundN, string phase, GodotGlobalRandom g)
        {
            if (roundN > 0 && phase == "play")
            {
                s.Out[p.Pid] = true;
                ToLounge(s, p, g);   // joined mid-round: watch this one
            }
        }
    }
}
