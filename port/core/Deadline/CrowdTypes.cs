using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>crowd.gd:20 <c>enum { INTERN, REPLY, ITGUY, MANAGER, TEMP, CEO }</c>: a coworker's kind (d.k).</summary>
    public enum ZKind
    {
        Intern = 0, Reply = 1, ItGuy = 2, Manager = 3, Temp = 4, Ceo = 5,
    }

    /// <summary>crowd.gd:22-29 KINDS row: hp multiplier, body radius, visual scale (the old look columns left out).</summary>
    public sealed record ZKindRow(double Hp, double R, double Scale);

    /// <summary>
    /// SERVER: one coworker, crowd.gd's dictionary in <c>z</c> (spawn 64-86). Only the keys the rules read so far;
    /// card P4-DL-11 adds the rest of crowd.gd's keys when it ports the sim. Keys read with <c>d.get(key, default)</c>
    /// are nullable where their absence matters (yaw: 0.0, legs: true; spawn always sets both).
    /// </summary>
    public sealed class DlZed
    {
        public int Id;
        public int K;
        public double X;
        public double Y;
        public double Z;
        public double R;
        public double? Yaw;
        public bool? Legs;
        // ---- the rest of crowd.gd spawn's keys (64-71), used by CrowdSim (cards P4-DL-12/13)
        public double Vx;
        public double Vz;
        public double Hp;
        public double Max;
        /// <summary>"st": crowd.gd:31 S_OUT .. S_SWIPE (<see cref="CrowdSim"/>'s S* consts).</summary>
        public int St;
        public double T;
        public double Spd;
        /// <summary>"e": the entry it came in by.</summary>
        public DlEntry E = new DlEntry();
        public double Cd;
        public double Stun;
        public int Tgt;
        public double Stuck;
        public double Sx;
        public double Sz;
        public double Far;
        public bool Chair;
        public Vector2 Dir;
        /// <summary>"hit": pid -&gt; true (who a CHARGER's run already hit).</summary>
        public GdDict<int, bool> Hit = new GdDict<int, bool>();
        public double Life;
        public double Eat;
        public double DmgGrab;
        /// <summary>"grab": the pid a DRAGGER holds (0 / missing = none; set by game.gd crowd_grab_start).</summary>
        public int Grab;
        /// <summary>"drag_to": where a DRAGGER hauls his catch (null = never grabbed).</summary>
        public Vector2? DragTo;
        /// <summary>"drag_field": the walk-grid distances to DragTo.</summary>
        public int[]? DragField;
        /// <summary>"drag_t": seconds into the drag (null = never grabbed).</summary>
        public double? DragT;
        /// <summary>"boss": PATIENT ZERO's state, owned by game.gd's crowd_boss (free-form).</summary>
        public GdDict<string, object?> Boss = new GdDict<string, object?>();

        public DlZed Duplicate() => (DlZed)MemberwiseClone();
    }

    /// <summary>crowd.gd's tuning that game.gd reads (crowd.gd:21-41).</summary>
    public static class CrowdTables
    {
        /// <summary>crowd.gd:21</summary>
        public static readonly string[] KindNames = { "INFECTED", "BLOATER", "CHARGER", "DRAGGER", "TEST SUBJECT", "PATIENT ZERO" };
        /// <summary>crowd.gd:23-30</summary>
        public static readonly ZKindRow[] Kinds =
        {
            new ZKindRow(1.0, 0.42, 0.95), new ZKindRow(1.5, 0.55, 1.12), new ZKindRow(1.2, 0.45, 1.0),
            new ZKindRow(4.0, 0.5, 1.25), new ZKindRow(0.5, 0.4, 0.9), new ZKindRow(1.0, 1.1, 2.5),
        };
        /// <summary>crowd.gd:32</summary>
        public const double SwipeR = 2.4;
        /// <summary>crowd.gd:33</summary>
        public const double Walk = 1.3;
        /// <summary>crowd.gd:34</summary>
        public const double Jog = 2.6;
        /// <summary>crowd.gd:35</summary>
        public const double Sprint = 4.3;
        /// <summary>crowd.gd:36</summary>
        public const double SendHz = 10.0;
        /// <summary>crowd.gd:37</summary>
        public const double FlowHz = 4.0;
        /// <summary>crowd.gd:38</summary>
        public const double TearT = 1.4;
        /// <summary>crowd.gd:39</summary>
        public const double CrawlHp = 0.6;
        /// <summary>crowd.gd:40</summary>
        public const double CrawlChance = 0.5;
        /// <summary>crowd.gd:41</summary>
        public const double CrawlSpd = 0.8;
    }

    /// <summary>The crowd as the mode's rules see it (game.gd calls crowd.z / alive / damage / kill). The sim
    /// (P4-DL-12/13, CrowdSim) implements it; the rule tests use a scripted fake (port/tests/Deadline/DeadlineFakes.cs).</summary>
    public interface IDeadlineCrowd
    {
        /// <summary>crowd.z: id -&gt; coworker (iterated: GdDict).</summary>
        GdDict<int, DlZed> Z { get; }
        /// <summary>crowd.alive().</summary>
        int Alive();
        /// <summary>crowd._walk_cell(p): p's walk-grid cell or an open neighbour, -1 (crowd.gd:122).</summary>
        int WalkCell(Vector2 p);
        /// <summary>crowd.spawn(k, entry, hp, spd): the new id (crowd.gd:64).</summary>
        int Spawn(int k, DlEntry entry, double hp, double spd);
        /// <summary>crowd.damage(id, dmg, push, by, how, stun): 0 = nothing, 1 = hit, 2 = killed (crowd.gd:411-440).</summary>
        int Damage(int id, double dmg, Vector2 push, int by, string how, double stun = 0.0);
        /// <summary>crowd.blast(p, r, dmg, push, by, how, stun): the ids it touched (crowd.gd:468).</summary>
        System.Collections.Generic.List<int> Blast(Vector2 p, double r, double dmg, double push, int by, string how, double stun = 0.6);
        /// <summary>crowd.kill(id, push, by, how, quiet) (crowd.gd:443).</summary>
        void Kill(int id, Vector2 push, int by, string how, bool quiet = false);
    }
}
