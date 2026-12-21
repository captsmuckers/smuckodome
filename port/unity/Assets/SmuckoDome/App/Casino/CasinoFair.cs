using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/fair.gd:1-176, the server half (P4-CAS-21, S-GUARD). FAIR PLAY, the owner's rule (2026-12-03):
    /// "Nothing in the casino should be open to be messed with by others. I want them to actually be able to gamble fairly
    /// here. We'll find a way to add hijinks on the side like the bar or something."
    /// - GUARD: everyone playing a game (in a place: <see cref="CasinoButtons.Inside"/>, or in a table's seat) is out of
    ///   everyone else's hands: meta "touch_only" = their own id (PlayerBody.MayTouch: nobody can slap, grab or carry them;
    ///   someone already carrying them drops them), and collision exceptions with every other player and loose casino prop
    ///   near them (PhysX: Physics.IgnoreCollision for every collider pair), so nobody can push them off their machine,
    ///   body-block them, or throw a person or a mug into them. They walk away (or press {jump}) and are touchable again.
    /// - The side spots stay open: Earl's bar and the lounge (<see cref="OpenTables"/>) never guard you; that's where the
    ///   hijinks are.
    /// - DICE: a table's props that only the house may touch (<see cref="CasinoTable.HouseProps"/>, the craps dice when
    ///   CAS-29 lands) are touch_only -1 (nobody) and pass through every player and every other prop.
    /// The client's veil (fair.gd:178-273) is CAS-22.
    /// </summary>
    public sealed class CasinoFair
    {
        /// <summary>fair.gd:20 OPEN_TABLES: sitting or standing at these doesn't guard you (the hijinks corner).</summary>
        public static readonly string[] OpenTables = { "bar", "lounge" };
        /// <summary>fair.gd:22 NEAR: exceptions with bodies this close to a protected one (checked 10 times a second).</summary>
        public const float Near = 4.5f;

        readonly Casino _c;
        /// <summary>pid -&gt; true: guarded right now (touch_only set by us).</summary>
        public readonly GdDict<int, bool> Guarded = new GdDict<int, bool>();
        /// <summary>protected body -&gt; the bodies we made exceptions with.</summary>
        readonly Dictionary<EntityBase, HashSet<EntityBase>> _rec = new Dictionary<EntityBase, HashSet<EntityBase>>();
        double _t;
        public int Released, Exceptions;

        public CasinoFair(Casino c) { _c = c; }

        static bool Open(string tid) => System.Array.IndexOf(OpenTables, tid) >= 0;

        /// <summary>fair.gd:44-62 tick (server).</summary>
        public void Tick(double dt)
        {
            var now = new GdDict<int, bool>();
            foreach (var kv in _c.Btn.Inside)
                if (!Open(kv.Value.Tid))
                    now[kv.Key] = true;
            foreach (var kv in _c.Seats)
                if (!Open(kv.Value.Tid))
                    now[kv.Key] = true;
            foreach (var pid in Guarded.Keys())
                if (!now.ContainsKey(pid))
                    Unguard(pid);
            foreach (var pid in now.Keys())
                Guard(pid);
            _t -= dt;
            if (_t <= 0.0)
            {
                _t = 0.1;
                DoExceptions();
            }
        }

        public bool IsGuarded(int pid) => Guarded.ContainsKey(pid);

        /// <summary>fair.gd:69-81 _guard.</summary>
        void Guard(int pid)
        {
            var p = _c.PlayerOf(pid);
            if (p == null)
            {
                Guarded.Remove(pid);
                return;
            }
            Guarded[pid] = true;
            if (!(p.Meta.TryGetValue("touch_only", out var t) && GdVar.Int(t) == pid))
                p.Meta["touch_only"] = (long)pid;
            foreach (var q in _c.Mode.Players())
                if (q != p && q is PlayerBody qb && ReferenceEquals(qb.GrabTarget, p))
                {
                    qb.Release();   // (carrying them in: they're out of your hands)
                    Released++;
                }
        }

        /// <summary>fair.gd:84-91 _unguard.</summary>
        void Unguard(int pid)
        {
            Guarded.Remove(pid);
            var p = _c.PlayerOf(pid);
            if (p == null)
                return;
            if (p.Meta.TryGetValue("touch_only", out var t) && GdVar.Int(t) == pid)
                p.Meta.Remove("touch_only");
            if (p is EntityBase e)
                DropExceptions(e);
        }

        /// <summary>fair.gd:95-107 _protected: guarded players and the house's props.</summary>
        List<EntityBase> Protected()
        {
            var o = new List<EntityBase>();
            foreach (var pid in Guarded.Keys())
                if (_c.PlayerOf(pid) is EntityBase e)
                    o.Add(e);
            foreach (var t in _c.Tables.Values())
                foreach (var d in t.HouseProps())
                {
                    if (!(d is EntityBase de) || !de.Valid)
                        continue;
                    if (!(de.Meta.TryGetValue("touch_only", out var v) && GdVar.Int(v) == -1))
                        de.Meta["touch_only"] = -1L;
                    o.Add(de);
                }
            return o;
        }

        /// <summary>fair.gd:111-119 _loose: everything loose in the casino that could hit them (players inside, the casino's
        /// own props: mugs, scratchers, dice).</summary>
        List<EntityBase> Loose()
        {
            var o = new List<EntityBase>();
            foreach (var p in _c.Mode.Players())
                if (CasinoRoom.InCasino(p.Position) && p is EntityBase e)
                    o.Add(e);
            foreach (var kv in _c.Game.Entities)
                if (kv.Value is EntityBase e && e.Valid && !(e is PlayerBody) && e.Meta.TryGetValue("zone", out var z) && z as string == "casino")
                    o.Add(e);
            return o;
        }

        static string Toy(EntityBase e) => e.Meta.TryGetValue("toy", out var t) && t is string s ? s : "";

        /// <summary>fair.gd:122-146 _exceptions: a pair is kept apart while one side is protected and the other is within
        /// NEAR. (Once per pair. PhysX keeps one flag per collider pair, not a list as Jolt does, so the kept pairs are set
        /// again each pass: a holder's own exception timing out (PlayerBody's NOCOLLIDE_AFTER) can't undo ours.)</summary>
        void DoExceptions()
        {
            var prot = Protected();
            var loose = Loose();
            var keep = new HashSet<EntityBase>();
            foreach (var a in prot)
            {
                keep.Add(a);
                if (!_rec.TryGetValue(a, out var r))
                    _rec[a] = r = new HashSet<EntityBase>();
                foreach (var b in loose)
                {
                    if (b == a || (Toy(a) == "die" && Toy(b) == "die") || Vec3.Distance(b.Position, a.Position) > Near)
                        continue;
                    if (r.Contains(b) || (_rec.TryGetValue(b, out var rb) && rb.Contains(a)))
                    {
                        Collide(a, b, false);
                        continue;
                    }
                    Collide(a, b, false);
                    r.Add(b);
                    Exceptions++;
                }
            }
            foreach (var a in new List<EntityBase>(_rec.Keys))
                if (!keep.Contains(a))
                {
                    if (a != null && a.Valid)
                        DropExceptions(a);
                    else
                        _rec.Remove(a!);
                }
        }

        /// <summary>fair.gd:149-160 _drop_exceptions: only ours (a holder's own exception with the thing held stays).</summary>
        void DropExceptions(EntityBase a)
        {
            if (!_rec.TryGetValue(a, out var r))
                return;
            _rec.Remove(a);
            foreach (var b in r)
            {
                if (b == null || !b.Valid || !a.Valid)
                    continue;
                if (_rec.TryGetValue(b, out var rb))
                {
                    rb.Add(a);   // (still protected itself: the pair is its now)
                    continue;
                }
                if ((a is PlayerBody pa && pa.OwnsException(b)) || (b is PlayerBody pb && pb.OwnsException(a)))
                    continue;   // (player.gd's own, for a thing held)
                Collide(a, b, true);
            }
        }

        static void Collide(EntityBase a, EntityBase b, bool on)
        {
            var ca = a.GetComponentsInChildren<Collider>();
            var cb = b.GetComponentsInChildren<Collider>();
            foreach (var x in ca)
                foreach (var y in cb)
                    Physics.IgnoreCollision(x, y, !on);
        }

        /// <summary>fair.gd:168-170 apart (labs): are these two kept apart right now?</summary>
        public static bool Apart(EntityBase a, EntityBase b)
        {
            foreach (var x in a.GetComponentsInChildren<Collider>())
                foreach (var y in b.GetComponentsInChildren<Collider>())
                    if (Physics.GetIgnoreCollision(x, y))
                        return true;
            return false;
        }

        /// <summary>Labs: the bodies we keep this one apart from.</summary>
        public int RecOf(EntityBase a) => _rec.TryGetValue(a, out var r) ? r.Count : -1;

        /// <summary>fair.gd:163-171 teardown.</summary>
        public void Teardown()
        {
            foreach (var pid in Guarded.Keys())
                Unguard(pid);
            foreach (var a in new List<EntityBase>(_rec.Keys))
                if (a != null && a.Valid)
                    DropExceptions(a);
            _rec.Clear();
        }
    }
}
