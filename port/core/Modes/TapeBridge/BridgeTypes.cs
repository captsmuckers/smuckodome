using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.TapeBridge
{
    /// <summary>A prop as the bridge rules see it (game.entities[eid]): its sockets (stakes and posts: data "sock",
    /// offsets from Pos, not rotated) or its span (junk: data "span"), position, basis (columns X, Y, Z: Godot
    /// global_basis.x/.y/.z), state (junk: 0 loose, 1 + team taped down), the "taped" meta (joints holding it),
    /// velocity and mass. Bbq = a grill or cooler.</summary>
    public sealed class TbEnt
    {
        public int Eid;
        public List<Vector3>? Sock;
        public Vector3? Span;
        public bool Bbq;
        public Vector3 Pos;
        public Vector3 BX = new Vector3(1, 0, 0);
        public Vector3 BY = new Vector3(0, 1, 0);
        public Vector3 BZ = new Vector3(0, 0, 1);
        public int State;
        public int Taped;
        public Vector3 Vel;
        public double Mass = 1.0;

        /// <summary>e.to_global(v): basis * v + origin (float).</summary>
        public Vector3 ToGlobal(Vector3 v) => BX * v.X + BY * v.Y + BZ * v.Z + Pos;
    }

    /// <summary>A snap point (sockets()): where, on which prop, and whether that prop is taped junk.</summary>
    public sealed record TbSocket(Vector3 P, TbEnt B, bool Junk);

    /// <summary>plan()'s answer: the near support A, the far one B (null = it sticks out from A), the piece's basis
    /// (columns) and centre, and solid = spans two supports.</summary>
    public sealed record TbPlan(TbSocket A, TbSocket? B, Vector3 X, Vector3 Y, Vector3 Z, Vector3 Origin, bool Solid);

    /// <summary>A player: team (p.team), position, the eid of what they hold (0 = nothing).</summary>
    public sealed class TbBody
    {
        public int Pid;
        public string PName = "";
        public int Team;
        public Vector3 Pos;
        public int Grab;
    }

    /// <summary>One engine call, in order. Kind: "say" (Text, Big), "respawn" (A = pid, V), "release" (A = pid),
    /// "untape" (A = eid, B = by), "despawn" (A = eid), "spawn" (A = eid, Text = name, V: a junk plank thrown over the
    /// fence: span (3.4, 0.12, 0.5), 14 kg, velocity (0, 0, -1)), "reset" (A = eid, V: reset_prop), "prop_fell" (A = eid:
    /// mode.gd's on_prop_fell).</summary>
    public sealed record TbCall(string Kind, int A = 0, int B = 0, Vector3 V = default, string Text = "", bool Big = false);

    /// <summary>The mode's server state (tape_bridge.gd:37-66; entities, client ghost and labs left out). Ents =
    /// game.entities (the junk, grills and coolers at least), in insertion order. WallY = the wall entity's y.</summary>
    public sealed class TbState
    {
        public double WaterY = BridgeRules.WaterStart;
        public int[] Grills = { -1, -1 };
        public int[] Coolers = { -1, -1 };
        public List<int> Junk = new List<int>();
        public GdDict<int, TbEnt> Ents = new GdDict<int, TbEnt>();
        public GdDict<int, long> PlacedBy = new GdDict<int, long>();
        public GdDict<int, long> Rips = new GdDict<int, long>();
        public GdDict<int, long> Dunks = new GdDict<int, long>();
        public int Lost;
        public int[] Across = { 0, 0 };
        public int Winner = -1;
        public double JunkT = 35.0;
        public double T;
        public GdDict<int, double> Sog = new GdDict<int, double>();
        public GdDict<int, double> Wet = new GdDict<int, double>();
        public bool FloodSaid;
        public float WallY;
        public bool WallOpen;
        public double WallT;
        public bool WallWarned;
        public int WallOpens;
        public GdDict<int, long> SentHome = new GdDict<int, long>();
        /// <summary>The engine calls made, in order (the caller applies and clears them).</summary>
        public List<TbCall> Log = new List<TbCall>();
    }
}
