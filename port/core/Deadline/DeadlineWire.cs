using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>One box on the wire (game.gd:_box_state 4588-4591): [spot, state, item, owner, t].</summary>
    public sealed record DlBoxWire(int Spot, string State, string Item, int Owner, double T);

    /// <summary>
    /// The 4 Hz state packet (game.gd:_broadcast 4454-4482 + _extra_state 4562-4584), as the "st" dictionary the
    /// clients get (_c_state). Keys: s r t q b d p, then pw bx [sx] cp tr dr wet el se egg fx. Sx is null when there is
    /// no BUDGET SURPLUS (the key is left out).
    /// </summary>
    public sealed class DlStateMsg
    {
        public string S = "";
        public int R;
        public double T;
        public int Q;
        public byte[] B = Array.Empty<byte>();
        public int[] D = Array.Empty<int>();
        public int[] P = Array.Empty<int>();
        public bool Pw;
        public DlBoxWire Bx = new DlBoxWire(0, "idle", "", 0, 0.0);
        public List<DlBoxWire>? Sx;
        /// <summary>[state, owner, t, slaps, weapon name ("" = none)].</summary>
        public (string State, int Owner, double T, int Slaps, string W) Cp;
        public List<(string State, double T)> Tr = new List<(string, double)>();
        /// <summary>[kind, x, z, fading (t &lt; 6 s: 1)].</summary>
        public List<(int K, double X, double Z, int Fading)> Dr = new List<(int, double, double, int)>();
        public bool Wet;
        public double El;
        public int Se;
        public (int Cards, bool Safe, double Upload, bool Done) Egg;
        public (double DoubleT, double PinkT, double SurplusT) Fx;
    }

    /// <summary>
    /// Card P4-DL-07: the state packet's payload and codes, game.gd:4454-4626 (the send stays engine side: the mode
    /// hands <see cref="BuildState"/>'s result to every client and sends <see cref="TakeEarns"/> pops: to pid 1 locally
    /// unless dedicated, else to connected peers). Golden: deadline_wire/codes, pack, state, clbox
    /// (tools/port_export/deadline_wire.gd); gate: DeadlineWireTests.
    /// </summary>
    public static class DeadlineWire
    {
        /// <summary>game.gd:4491-4492 a weapon as one int: its index in WKEYS (unknown: 0), +100 for a COPY.</summary>
        public static int WCode(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:4495-4498 a code back to its display name ("" for code &lt; 0).</summary>
        public static string WDecode(int code) => throw new NotImplementedException();

        /// <summary>game.gd:4620-4623 the display name (a COPY: its AUGMENTOR name, or "name +").</summary>
        public static string WName(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:4503-4512 5 ints per player (rows of 13 or 14 ints, in insertion order).</summary>
        public static int[] PackPlayers(GdDict<int, int[]> ps) => throw new NotImplementedException();

        /// <summary>game.gd:4515-4526 back to 14 ints per player.</summary>
        public static GdDict<int, int[]> UnpackPlayers(int[] buf) => throw new NotImplementedException();

        /// <summary>game.gd:4531-4540 [money, hp, max, state, bleed, perks, weapon name, mag, revive 0..1, other, third,
        /// reserve, reloading, [codes], toner] per player (rows shorter than 13 pass through unchanged).</summary>
        public static GdDict<int, List<object>> DecodePlayers(GdDict<int, int[]> ps) => throw new NotImplementedException();

        /// <summary>game.gd:4555-4560 perks as bits in PERK_INFO order.</summary>
        public static int PerkBits(IEnumerable<string> pks) => throw new NotImplementedException();

        /// <summary>game.gd:4563-4571</summary>
        public static List<string> PerkList(int bits) => throw new NotImplementedException();

        /// <summary>game.gd:4588-4591 the item shows only while it is on offer or spinning.</summary>
        public static DlBoxWire BoxState(DlBox bx) => throw new NotImplementedException();

        /// <summary>game.gd:4456-4471 + 4562-4584: the packet (snappedf as written, crowd alive from the crowd).</summary>
        public static DlStateMsg BuildState(DeadlineRules r) => throw new NotImplementedException();

        /// <summary>game.gd:4474-4482 every player's non-zero earn, zeroed, in pl order.</summary>
        public static List<(int Pid, int N)> TakeEarns(DeadlineRules r) => throw new NotImplementedException();

        /// <summary>game.gd:4595-4603 client: the box at a spot in the mirrored packet (the real one unless moving, else a
        /// surplus one), or null.</summary>
        public static DlBoxWire? ClBox(DlStateMsg cl, int spot) => throw new NotImplementedException();

        /// <summary>game.gd:4606-4610</summary>
        public static List<int> ClBoxSpots(DlStateMsg cl) => throw new NotImplementedException();
    }
}
