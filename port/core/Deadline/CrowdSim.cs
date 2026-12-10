using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>What crowd.gd calls on the mode (game.gd's crowd callbacks, card P4-DL-19) and the window boards it reads.</summary>
    public interface ICrowdMode
    {
        /// <summary>mode.boards: per window, boards left.</summary>
        IList<int> Boards { get; }
        void TearBoard(int w, DlZed d);
        void CrowdLanded(DlZed d);
        void CrowdSwipe(DlZed d);
        void CrowdAttack(DlZed d);
        bool CrowdGrabTick(DlZed d, double dt);
        void CrowdChargeHits(DlZed d);
        void CrowdCrash(DlZed d);
        void CrowdPop(DlZed d, int tgt);
        bool CrowdGrabStart(DlZed d, int tgt);
        bool CrowdSees(DlZed d, int tgt);
        void CrowdChargeStart(DlZed d);
        void CrowdBoss(DlZed d, int tgt, double td, double dt);
        void CrowdLegless(DlZed d);
        void CrowdDied(DlZed d, int by, string how, Vector2 push);
    }

    /// <summary>
    /// The coworkers on the server: games/deadline/crowd.gd:21-526 (cards P4-DL-12 this file: state, spawn, tick, the
    /// state machine 21-263; P4-DL-13 CrowdSim.Move.cs: pursue, moves, separation, damage, kill, blast 264-482; P4-DL-14
    /// CrowdWire.cs: the 10 Hz packet 483-526). Global randomness (spawn's randf_range, damage's randf) from `Rand`.
    /// Golden: deadline_crowd/sessions (tools/port_export/deadline_crowd.gd, card P4-DL-11); gate: DeadlineCrowdTests.
    /// Each stub below is filled by its card; the fields are the plumbing (card P4-DL-11).
    /// </summary>
    public sealed partial class CrowdSim : IDeadlineCrowd
    {
        public const int SOut = 0, STear = 1, SClimb = 2, SWalk = 3, SAttack = 4, SStagger = 5, SGrab = 6, SCharge = 7, SDrop = 8,
            SEat = 9, SCrawl = 10, SSwipe = 11;

        public ICrowdMode Mode;
        public Grid Grid;
        public readonly GodotGlobalRandom Rand;
        public GdDict<int, DlZed> Z { get; } = new GdDict<int, DlZed>();
        /// <summary>[[pid, position], ...] standing players (set by the mode).</summary>
        public List<(int Pid, Vector2 Pos)> Targets = new List<(int, Vector2)>();
        public int[] Flow = Array.Empty<int>();
        /// <summary>[[pos, radius, time left, kind], ...] (cake, laser dot).</summary>
        public List<DlLure> Lures = new List<DlLure>();
        public int NextId = 1;
        public double SendT;
        public double FlowT;
        public List<byte> Deaths = new List<byte>();
        public int NDeaths;
        public double DanceT;
        public int LastPacket;
        public int Packets;
        public int Crawlers;

        public CrowdSim(ICrowdMode mode, Grid grid, GodotGlobalRandom rand)
        {
            Mode = mode;
            Grid = grid;
            Rand = rand;
        }

        /// <summary>crowd.gd:64-86 one randf_range draw for a window entry.</summary>
        public int Spawn(int k, DlEntry entry, double hp, double spd)
        {
            int id = NextId;
            NextId = (NextId % 60000) + 1;
            Vector2 p = entry.Pos;
            var d = new DlZed
            {
                Id = id, K = k, X = p.X, Z = p.Y, Y = 0.0, Vx = 0.0, Vz = 0.0, Yaw = 0.0, Hp = hp, Max = hp,
                St = SWalk, T = 0.0, Spd = spd, E = entry, Cd = 0.0, Stun = 0.0, Tgt = 0, Stuck = 0.0,
                Sx = p.X, Sz = p.Y, Far = 0.0, Chair = k == (int)ZKind.ItGuy, Dir = Vector2.Zero, Life = 0.0,
                R = CrowdTables.Kinds[k].R, Eat = 0.0, DmgGrab = 0.0, Legs = true,
            };
            switch (entry.Kind)
            {
                case "window":
                {
                    d.St = SOut;
                    var g = Floor.WindowGeo(entry.Win);
                    Vector2 o = g[0] + g[1] * 3.2f + g[2] * (float)Rand.RandfRange(-1.6, 1.6);
                    d.X = o.X;
                    d.Z = o.Y;
                    break;
                }
                case "vent":
                    d.St = SDrop;
                    d.Y = 2.6;
                    break;
            }
            Z[id] = d;
            return id;
        }

        /// <summary>crowd.gd:88-89</summary>
        public int Alive() => Z.Count;

        /// <summary>crowd.gd:92-118 flow field, lures, dance, steps, separation; send() at SEND_HZ. Returns the packet when
        /// one was built this tick (the engine sends it), else null.</summary>
        public byte[]? Tick(double dt)
        {
            FlowT -= dt;
            if (FlowT <= 0.0)
            {
                FlowT = 1.0 / CrowdTables.FlowHz;
                var src = new List<int>();
                foreach (var t in Targets)
                    src.Add(WalkCell(t.Pos));
                Flow = Grid.Bfs(src);
            }
            for (int i = Lures.Count - 1; i >= 0; i--)
            {
                Lures[i].T -= dt;
                if (Lures[i].T <= 0.0)
                    Lures.RemoveAt(i);
            }
            DanceT = Math.Max(0.0, DanceT - dt);
            var ids = Z.Keys();
            foreach (int id in ids)
            {
                if (!Z.ContainsKey(id))
                    continue;
                var d = Z[id];
                if (DanceT > 0.0 && (d.St == SWalk || d.St == SCrawl || d.St == SAttack || d.St == SEat))
                {
                    d.Yaw = (d.Yaw ?? 0.0) + dt * 5.0;
                    d.St = OnFeet(d);
                    continue;
                }
                Step(d, dt);
            }
            Separate(dt);
            SendT -= dt;
            if (SendT <= 0.0)
            {
                SendT = 1.0 / CrowdTables.SendHz;
                return Send();
            }
            return null;
        }

        static readonly Vector2[] WalkOffsets =
        {
            new Vector2(0.6f, 0f), new Vector2(-0.6f, 0f), new Vector2(0f, 0.6f), new Vector2(0f, -0.6f),
            new Vector2(0.6f, 0.6f), new Vector2(-0.6f, -0.6f), new Vector2(0.6f, -0.6f), new Vector2(-0.6f, 0.6f),
        };

        /// <summary>crowd.gd:122-130</summary>
        public int WalkCell(Vector2 p)
        {
            int c = Floor.CellAt(p.X, p.Y);
            if (Grid.Walkable(c))
                return c;
            foreach (var o in WalkOffsets)
            {
                int c2 = Floor.CellAt((double)p.X + o.X, (double)p.Y + o.Y);
                if (Grid.Walkable(c2))
                    return c2;
            }
            return -1;
        }

        /// <summary>crowd.gd:133-141 [the nearest target (null = none), its distance (sqrt(1e9) when none)].</summary>
        public ((int Pid, Vector2 Pos)? Target, double Dist) NearestTarget(double x, double zz)
        {
            (int Pid, Vector2 Pos)? best = null;
            double bd = 1e9;
            var q = new Vector2((float)x, (float)zz);
            foreach (var t in Targets)
            {
                float ex = t.Pos.X - q.X, ez = t.Pos.Y - q.Y;
                double d = ex * ex + ez * ez;
                if (d < bd)
                {
                    bd = d;
                    best = t;
                }
            }
            return (best, Math.Sqrt(bd));
        }

        /// <summary>crowd.gd:144-250 one coworker's state machine.</summary>
        public void Step(DlZed d, double dt)
        {
            d.T += dt;
            d.Life += dt;
            d.Cd = Math.Max(0.0, d.Cd - dt);
            bool inside = d.St != SOut && d.St != STear && d.St != SClimb && d.St != SSwipe;
            var kv = new Vector2((float)d.Vx, (float)d.Vz);
            if (kv.LengthSquared() > 0.0025)
            {
                Vector2 np = inside ? Grid.Slide(d.X, d.Z, kv.X * dt, kv.Y * dt, d.R * 0.7)
                    : new Vector2((float)(d.X + kv.X * dt), (float)(d.Z + kv.Y * dt));
                d.X = np.X;
                d.Z = np.Y;
                kv *= (float)Math.Exp(-5.0 * dt);
                d.Vx = kv.X;
                d.Vz = kv.Y;
            }
            switch (d.St)
            {
                case SOut:
                {
                    var g = Floor.WindowGeo(d.E.Win);
                    Vector2 to = g[0] + g[1] * 0.75f;
                    MoveFree(d, to, d.Spd * 0.8, dt);
                    if (new Vector2((float)d.X, (float)d.Z).DistanceTo(to) < 0.5)
                    {
                        d.St = STear;
                        d.T = 0.0;
                    }
                    break;
                }
                case STear:
                {
                    var g2 = Floor.WindowGeo(d.E.Win);
                    Face(d, -g2[1], dt);
                    var nt = NearestTarget(d.X, d.Z);
                    if (d.Cd <= 0.0 && nt.Target != null && nt.Dist < CrowdTables.SwipeR && d.K != (int)ZKind.Ceo)
                    {
                        d.Tgt = nt.Target.Value.Pid;
                        d.St = SSwipe;
                        d.T = 0.0;
                    }
                    else if (Mode.Boards[d.E.Win] <= 0)
                    {
                        d.St = SClimb;
                        d.T = 0.0;
                    }
                    else if (d.T >= CrowdTables.TearT)
                    {
                        d.T = 0.0;
                        Mode.TearBoard(d.E.Win, d);
                    }
                    break;
                }
                case SClimb:
                {
                    var g3 = Floor.WindowGeo(d.E.Win);
                    Vector2 a = g3[0] + g3[1] * 0.75f;
                    Vector2 b = g3[0] - g3[1] * 0.8f;
                    double f = GdMath.Clamp(d.T / 0.9, 0.0, 1.0);
                    Vector2 p = a.Lerp(b, f);
                    d.X = p.X;
                    d.Z = p.Y;
                    d.Y = Math.Sin(f * Math.PI) * 0.5;
                    Face(d, -g3[1], dt);
                    if (f >= 1.0)
                    {
                        d.Y = 0.0;
                        d.St = SWalk;
                        d.T = 0.0;
                    }
                    break;
                }
                case SDrop:
                    d.Y = Math.Max(0.0, 2.6 * (1.0 - d.T / 0.55));
                    if (d.T >= 0.55)
                    {
                        d.Y = 0.0;
                        d.St = SWalk;
                        Mode.CrowdLanded(d);
                    }
                    break;
                case SStagger:
                    if (d.T >= d.Stun)
                    {
                        d.St = OnFeet(d);
                        d.T = 0.0;
                    }
                    break;
                case SSwipe:
                    if (d.T >= 0.5)
                    {
                        Mode.CrowdSwipe(d);
                        d.St = STear;
                        d.Cd = 1.4;
                        d.T = 0.0;
                    }
                    break;
                case SAttack:
                    if (d.T >= (d.K != (int)ZKind.Ceo ? 0.5 : 0.9))
                    {
                        Mode.CrowdAttack(d);
                        d.St = OnFeet(d);
                        d.Cd = 1.4;
                        d.T = 0.0;
                    }
                    break;
                case SGrab:
                    if (!Mode.CrowdGrabTick(d, dt))
                    {
                        d.St = SStagger;
                        d.Stun = 1.0;
                        d.T = 0.0;
                        d.Cd = 4.0;
                    }
                    break;
                case SCharge:
                {
                    Vector2 dir = d.Dir;
                    Vector2 want = dir * 8.0f * (float)dt;
                    var before = new Vector2((float)d.X, (float)d.Z);
                    Vector2 np2 = Grid.Slide(d.X, d.Z, want.X, want.Y, d.R * 0.7);
                    d.X = np2.X;
                    d.Z = np2.Y;
                    Mode.CrowdChargeHits(d);
                    if (before.DistanceTo(np2) < want.LengthGd() * 0.4)
                    {
                        d.Chair = false;
                        d.St = SStagger;
                        d.Stun = 1.6;
                        d.T = 0.0;
                        d.Spd = 0.9;
                        Mode.CrowdCrash(d);
                    }
                    else if (d.T > 2.2)
                    {
                        d.St = SWalk;
                        d.Cd = 3.0;
                        d.T = 0.0;
                    }
                    break;
                }
                case SEat:
                    d.Eat -= dt;
                    if (d.Eat <= 0.0 || LureAt(new Vector2((float)d.X, (float)d.Z)) == null)
                    {
                        d.St = OnFeet(d);
                        d.T = 0.0;
                    }
                    break;
                default:
                    Pursue(d, dt);
                    break;
            }
        }

        /// <summary>crowd.gd:253-254</summary>
        public int OnFeet(DlZed d) => (!(d.Legs ?? true) || (d.K == (int)ZKind.ItGuy && !d.Chair)) ? SCrawl : SWalk;

        /// <summary>crowd.gd:257-261 the lure covering p, or null.</summary>
        public DlLure? LureAt(Vector2 p)
        {
            foreach (var l in Lures)
                if (l.Pos.DistanceTo(p) < l.R)
                    return l;
            return null;
        }
    }
}
