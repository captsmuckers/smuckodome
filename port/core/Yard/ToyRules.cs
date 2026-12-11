using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's toys, server side (scripts/lobby/toys.gd): the garage vehicles and rack toys that go home by
    /// themselves (slots: flipped, abandoned, idle), helium balloons (lift by count, a ceiling, a gentle fall, let go,
    /// pop), paint refill at the rack, the kiddie pool wash, the foam rocket blast, the leaf blower cone and the
    /// trampoline. Aim, paint shots and rocket flight stay in the engine (they cast rays).
    /// </summary>
    public sealed class ToyRules
    {
        readonly IYardWorld _w;
        readonly GodotGlobalRandom _rng;

        /// <summary>A toy slot: {kind "veh"/"toy", data (toy or vehicle kind), home, id, idle, flip, wait}.</summary>
        public sealed class SlotRow
        {
            public string Kind = "";
            /// <summary>data.toy for "toy" slots, data.kind for "veh".</summary>
            public string Toy = "";
            public Vector3 Home;
            /// <summary>The home basis: a yaw in degrees.</summary>
            public double Yaw;
            public int Id;
            public double Idle;
            public double Flip;
            public double Wait = -1.0;
        }

        public readonly List<SlotRow> Slots = new List<SlotRow>();
        /// <summary>pid -&gt; balloon eids, bottom first.</summary>
        public readonly GdDict<int, List<int>> Floats = new GdDict<int, List<int>>();
        /// <summary>_fall: pid -&gt; true while coming down gently.</summary>
        public readonly GdDict<int, bool> Fall = new GdDict<int, bool>();
        /// <summary>paint slot -&gt; paint left.</summary>
        public readonly GdDict<int, double> Ammo = new GdDict<int, double>();
        public readonly GdDict<int, double> GustT = new GdDict<int, double>();
        /// <summary>_painted: eid -&gt; true (has paint on it).</summary>
        public readonly GdDict<int, bool> Painted = new GdDict<int, bool>();
        public double WashT;
        /// <summary>labs shorten these.</summary>
        public double AbandonV = YardGames.VehAbandon;
        public double RackIdleV = YardGames.RackIdle;
        public int Returns, Pops, LetGos, Blasts;

        public ToyRules(IYardWorld w, GodotGlobalRandom rng) { _w = w; _rng = rng; }

        /// <summary>toys.gd:106-107 _slot.</summary>
        public void Slot(string kind, string toy, Vector3 pos, double yaw) => throw new NotImplementedException();

        /// <summary>toys.gd:110-119 _spawn_slot.</summary>
        public void SpawnSlot(int i) => throw new NotImplementedException();

        /// <summary>toys.gd:164-194 _tick_slots.</summary>
        public void TickSlots(double dt) => throw new NotImplementedException();

        /// <summary>toys.gd:197-211 _return.</summary>
        public void Return(SlotRow s, YardBody e) => throw new NotImplementedException();

        /// <summary>toys.gd:216-217 balloons_of.</summary>
        public int BalloonsOf(int pid) => throw new NotImplementedException();

        /// <summary>toys.gd:220-274 _tick_floats. now: the wobble clock (Time.get_ticks_msec() * 0.001).</summary>
        public void TickFloats(double dt, double now) => throw new NotImplementedException();

        /// <summary>toys.gd:277-292 _attach.</summary>
        public void Attach(YardBody p, YardBody b) => throw new NotImplementedException();

        /// <summary>toys.gd:295-303 let_go (the top balloon).</summary>
        public void LetGo(YardBody p) => throw new NotImplementedException();

        /// <summary>toys.gd:306-316 pop. by = who did it.</summary>
        public void Pop(YardBody p, int by, YardBody? which = null) => throw new NotImplementedException();

        /// <summary>toys.gd:319-336 _detach.</summary>
        public void Detach(int pid, YardBody b, bool popped) => throw new NotImplementedException();

        /// <summary>toys.gd:447-451 _tick_refill.</summary>
        public void TickRefill(double dt) => throw new NotImplementedException();

        /// <summary>toys.gd:454-464 _tick_wash.</summary>
        public void TickWash(double dt) => throw new NotImplementedException();

        /// <summary>toys.gd:512-540 _blast.</summary>
        public void Blast(Vector3 pos, int by) => throw new NotImplementedException();

        /// <summary>toys.gd:543-565 _blow (p holds the blower t).</summary>
        public void Blow(YardBody p, YardBody t, double dt) => throw new NotImplementedException();

        /// <summary>toys.gd:568-579 _tick_tramp.</summary>
        public void TickTramp() => throw new NotImplementedException();

        /// <summary>toys.gd:611-628 prompt, from the last _c_me {bal, ammo, rcd} (null = key missing).</summary>
        public static string Prompt(string heldToy, long? bal, long? ammo, double? rcd) => throw new NotImplementedException();
    }
}
