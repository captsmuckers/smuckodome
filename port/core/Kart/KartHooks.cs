using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Kart
{
    /// <summary>One hook on a rail over the road, a weapon of its class on it (or not: <see cref="T"/> s until the next).</summary>
    public sealed class KartHook
    {
        public Vector3 Pos;
        public int Row, Lane;
        public KartClass Class;
        public double T;
        public bool Up => T <= 0.0;
        /// <summary>Near the start line: empty and dark until the field has got away (<see cref="KartRace.OpenAt"/>).</summary>
        public bool Shut;
    }

    /// <summary>
    /// The hooks (2026-12-21; they replace the yard-sale boxes): the same rows and lanes as before (KartTrack.RowSpots,
    /// BoxRows.cs and its validator), but each hangs a kind of weapon you can see from afar. The first ones come from the
    /// box seed, so every peer knows them; a snatched one is refilled in <see cref="Refill"/> s, with another kind.
    /// </summary>
    public partial class KartRace
    {
        public const double HookR = 1.9, HookRefill = 2.5, HookRefillFull = 1.2;
        /// <summary>How fast a rail feeds the next weapon along: a pack of sixteen goes under a row in two or three seconds, and with
        /// 2.5 s a hook most of it stayed unarmed.</summary>
        public double Refill => GdMath.Lerp(HookRefill, HookRefillFull, GdMath.Clamp((Racers.Count - 6) / 10.0, 0.0, 1.0));
        /// <summary>The opening run (the owner: nobody armed or wrecked within seconds of GO). A row less than OpenRow m past the
        /// line hangs empty until the race clock passes OpenAt s; and no kart takes a weapon off any hook before it has
        /// driven OpenDrive m.</summary>
        public const double OpenRow = 120.0, OpenAt = 15.0, OpenDrive = 100.0;
        public readonly List<KartHook> Hooks = new List<KartHook>();
        /// <summary>Goes up whenever a hook changes (the mode sends them).</summary>
        public int HooksRev;
        /// <summary>The leader is on the last lap: every hook holds two (the owner: more chaos).</summary>
        public bool DoubleHooks;
        /// <summary>It just became so (the alarm, the lamps).</summary>
        public Action? LastLapOn;
        /// <summary>A kart drove through a hook and took its weapon.</summary>
        public Action<KartRacer, KartHook>? Snatched;

        /// <summary>Every row's hooks with their first classes: no two alike in a row.</summary>
        public static List<KartHook> MakeHooks(KartTrack t, long boxSeed)
        {
            var o = new List<KartHook>();
            for (int k = 0; k < t.HookRows.Count; k++)
            {
                var order = new Seeded(boxSeed, new object[] { "kart_hooks", t.Id, k }).Shuffled(new[] { KartClass.Guns, KartClass.Boom, KartClass.Dirty, KartClass.Go });
                var at = t.RowSpots(t.HookRows[k]);
                for (int i = 0; i < at.Count; i++)
                    o.Add(new KartHook { Pos = at[i], Row = k, Lane = i, Class = order[i % 4] });
            }
            return o;
        }

        /// <summary>Hang them all for a new race (opening = false: every row open at once, for tests).</summary>
        public void SetHooks(bool opening = true)
        {
            Hooks.Clear();
            Hooks.AddRange(MakeHooks(T, BoxSeed));
            foreach (var h in Hooks)
                if (opening && T.RowS(T.HookRows[h.Row]) < OpenRow)
                {
                    h.Shut = true;
                    h.T = OpenAt;
                }
            DoubleHooks = false;
            _truckCame = false;
            HooksRev++;
        }

        /// <summary>What comes after h's weapon: the next kind the row isn't showing, never the same again, and never a second gas
        /// bottle in one row (the back would take nothing else).</summary>
        public KartClass NextClass(KartHook h)
        {
            var showing = new HashSet<KartClass>();
            foreach (var o in Hooks)
                if (o != h && o.Row == h.Row)
                    showing.Add(o.Class);
            for (int k = 1; k < 4; k++)
            {
                var c = (KartClass)(((int)h.Class + k) % 4);
                if (!showing.Contains(c))
                    return c;
            }
            var n = (KartClass)(((int)h.Class + 1) % 4);
            return n == KartClass.Go ? KartClass.Guns : n;
        }

        void HooksTick(double dt)
        {
            if (!DoubleHooks && Laps > 1 && Hooks.Count > 0 && Racers.Exists(r => r.Laps >= Laps - 1))
            {
                DoubleHooks = true;
                HooksRev++;
                LastLapOn?.Invoke();
            }
            foreach (var h in Hooks)
            {
                if (h.Shut)
                {
                    if (RaceT < OpenAt)
                        continue;
                    h.Shut = false;
                    h.T = 0.0;
                    HooksRev++;
                }
                if (h.T > 0.0)
                {
                    h.T -= dt;
                    if (h.T > 0.0)
                        continue;
                    h.T = 0.0;
                    h.Class = NextClass(h);
                    HooksRev++;
                    continue;
                }
                KartRacer? near = null;
                double nd = HookR;
                foreach (var r in Racers)
                {
                    if (r.Fin || r.Kart == null || FreeSlot(r) == null || (r.Laps == 0 && r.Prog < OpenDrive))
                        continue;
                    var d = r.Kart.Position - h.Pos;
                    double fl = new Vector2(d.X, d.Z).LengthGd();
                    if (fl < nd && Math.Abs(d.Y) < 2.2f)
                    {
                        nd = fl;
                        near = r;
                    }
                }
                if (near == null)
                    continue;
                h.T = Refill;
                HooksRev++;
                Load(near, h.Class);
                if (DoubleHooks && Load(near, h.Class))
                    Count("doubles");
                Count("items_got");
                Count("hook_" + h.Class);
                H.Snd("veh_crash_cart", h.Pos, 0.8, 1.3);
                Snatched?.Invoke(near, h);
            }
        }
    }
}
