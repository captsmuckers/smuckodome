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
        public int Spawn(int k, DlEntry entry, double hp, double spd) => throw new NotImplementedException();

        /// <summary>crowd.gd:88-89</summary>
        public int Alive() => throw new NotImplementedException();

        /// <summary>crowd.gd:92-118 flow field, lures, dance, steps, separation; send() at SEND_HZ. Returns the packet when
        /// one was built this tick (the engine sends it), else null.</summary>
        public byte[]? Tick(double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:122-130</summary>
        public int WalkCell(Vector2 p) => throw new NotImplementedException();

        /// <summary>crowd.gd:133-141 [the nearest target (null = none), its distance (sqrt(1e9) when none)].</summary>
        public ((int Pid, Vector2 Pos)? Target, double Dist) NearestTarget(double x, double zz) => throw new NotImplementedException();

        /// <summary>crowd.gd:144-250 one coworker's state machine.</summary>
        public void Step(DlZed d, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:253-254</summary>
        public int OnFeet(DlZed d) => throw new NotImplementedException();

        /// <summary>crowd.gd:257-261 the lure covering p, or null.</summary>
        public DlLure? LureAt(Vector2 p) => throw new NotImplementedException();
    }
}
