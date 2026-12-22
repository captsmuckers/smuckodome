using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>scripts/modes/kart/track.gd:28-31 a shortcut: {"name", "pts", "w", "from", "to", "speed", "bot",
    /// "respawn"} (park's also "flat").</summary>
    public sealed class KartShortcut
    {
        public string Name = "";
        public List<Vector2> Pts = new List<Vector2>();
        public double W;
        public int From, To;
        public double Speed, Bot;
        public int Respawn;
        /// <summary>park.gd: pressed into the ground (null = the track doesn't say).</summary>
        public bool? Flat;
    }

    /// <summary>track.gd:26 / :398-415 an item-box row: [waypoint a, waypoint b, t along a -&gt; b] (classic), plus
    /// [pattern, mouth side] for a seeded row (BoxRows).</summary>
    public sealed class BoxRow
    {
        public int A, B;
        public double T;
        /// <summary>"full" / "stagger" / "split" / "mouth"; null = a classic row (3 values).</summary>
        public string? Pat;
        public int Side;
        public BoxRow(int a, int b, double t, string? pat = null, int side = 0) { A = a; B = b; T = t; Pat = pat; Side = side; }
    }

    /// <summary>track.gd:410-411 a row candidate: [waypoint a, waypoint b, t, mouth side].</summary>
    public readonly struct RowCand
    {
        public readonly int A, B, Side;
        public readonly double T;
        public RowCand(int a, int b, double t, int side) { A = a; B = b; T = t; Side = side; }
    }

    /// <summary>track.gd:32 a trash can by the curb: [segment, t, side].</summary>
    public readonly struct CurbProp
    {
        public readonly int Seg;
        public readonly double T, Side;
        public CurbProp(int seg, double t, double side) { Seg = seg; T = t; Side = side; }
    }

    /// <summary>track.gd:36-38 a boost pad: [centre, direction].</summary>
    public readonly struct KartPad
    {
        public readonly Vector2 C, D;
        /// <summary>A jump pad (2026-12-21): it throws the kart up and on.</summary>
        public readonly bool Jump;
        public KartPad(Vector2 c, Vector2 d, bool jump = false) { C = c; D = d; Jump = jump; }
    }

    /// <summary>kit.gd:368-370 add_crosser: a frozen prop sliding part-way across the road and back (data only; it
    /// moves on the server: Unity).</summary>
    public sealed class KartCrosser
    {
        public Vector2 A, B;
        public double Yaw, Wait, Move, T;
        public Vector3 Size;
        public string Model = "", Snd = "";
        public Rgba Color;
    }

    /// <summary>track.gd:117 chevron_arms: one arm [centre, yaw degrees, chevron 0-2].</summary>
    public readonly struct ChevronArm
    {
        public readonly Vector2 C;
        public readonly double Yaw;
        public readonly int K;
        public ChevronArm(Vector2 c, double yaw, int k) { C = c; Yaw = yaw; K = k; }
    }
}
