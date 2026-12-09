using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Sentai
{
    /// <summary>A city block (games/sentai/procgen.gd:57 "blocks"): {b: Vector2i, t: "plaza" | "park" | "tower" |
    /// "cluster" | "long" | "office" | "parking", lot: bool (only parking blocks have the key; read as get("lot", false))}.</summary>
    public sealed class SentaiBlock
    {
        public Vector2I B;
        public string T = "";
        public bool Lot;
    }

    /// <summary>A building (procgen.gd:57 "bld"): {at: Vector3, s: Vector3 size, tint: Color, kind: "b" | "tower" |
    /// "booth", blk: block index, hp: int, big: bool (only long / office buildings have the key)}.</summary>
    public sealed class SentaiBuilding
    {
        public Vector3 At;
        public Vector3 S;
        public Rgba Tint;
        public string Kind = "";
        public int Blk;
        public int Hp;
        public bool Big;

        public SentaiBuilding Clone() => (SentaiBuilding)MemberwiseClone();
    }

    /// <summary>procgen.gd:56-58 a layout: seed, attempt, fallback, rot, spawn, spread, blocks, bld, total, near, hits,
    /// fails {reason: n}, trim (only _gen layouts have it: null for classic), hash.</summary>
    public sealed class SentaiLayout
    {
        public long Seed;
        public int Attempt;
        public bool Fallback;
        public int Rot;
        public Vector3 Spawn;
        public double Spread;
        public List<SentaiBlock> Blocks = new List<SentaiBlock>();
        public List<SentaiBuilding> Bld = new List<SentaiBuilding>();
        public double Total;
        public double Near;
        public int Hits;
        public GdDict<string, int> Fails = new GdDict<string, int>();
        public double? Trim;
        public string Hash = "";
    }
}
