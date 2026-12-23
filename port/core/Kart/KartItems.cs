using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>What kind of weapon hangs on a hook: its lamp (red, orange, green, blue) and its shape (a gun, a rocket, an oil
    /// drum, a gas bottle). Which one of the kind you get depends on your place.</summary>
    public enum KartClass { Guns, Boom, Dirty, Go }

    /// <summary>One of a kart's two weapon slots. The front one (0) fires; when it's spent the back one slides up.</summary>
    public sealed class KartArm
    {
        public string Id = "";
        public int Ammo;
        /// <summary>The cylinder is still turning: seconds until <see cref="Id"/> is rolled out of <see cref="Class"/>.</summary>
        public double RollT;
        public KartClass Class;
        public bool Empty => Id == "" && RollT <= 0.0;
        public bool Ready => Id != "";
        public void Clear() { Id = ""; Ammo = 0; RollT = 0.0; }
        public void Take(KartArm o) { Id = o.Id; Ammo = o.Ammo; RollT = o.RollT; Class = o.Class; o.Clear(); }
    }

    /// <summary>One item: a row of <see cref="KartRace.ItemTable"/>. A new item is a row plus its own rule (and a model: Unity's
    /// KartWeaponArt); nothing else asks for an item by name.</summary>
    public sealed class KartItemDef
    {
        public string Id = "", Name = "";
        public KartClass Class;
        /// <summary>How often its class gives it to the front, middle and back third (0 = never).</summary>
        public int[] Weight = { 0, 0, 0 };
        /// <summary>Rounds, by the same thirds.</summary>
        public int[] Ammo = { 1, 1, 1 };
        /// <summary>Seconds between two presses.</summary>
        public double Gap = 0.35;
        /// <summary>Rounds a second once it's pressed, until it's empty (0 = one round a press).</summary>
        public double Rate;
        /// <summary>The shooter's top speed while it fires.</summary>
        public double Drag = 1.0;
        /// <summary>Useless without a kart ahead: the leader rolls again once.</summary>
        public bool NeedsAhead;
        /// <summary>It only ever works behind.</summary>
        public bool Behind;
        /// <summary>May r use it now? (null: always) If not, a press brings the other weapon to the front instead, and nobody rolls it
        /// while <see cref="Rolls"/> says no.</summary>
        public Func<KartRace, KartRacer, bool>? Can;
        public Func<KartRace, bool>? Rolls;
        /// <summary>One of the three big ones: at most one of them at a time (<see cref="KartRace.BigOk"/>).</summary>
        public bool Big;
        /// <summary>A press (r, fired behind?).</summary>
        public Action<KartRace, KartRacer, bool>? Use;
        /// <summary>Every tick while it fires (<see cref="Rate"/> &gt; 0).</summary>
        public Action<KartRace, KartRacer, double>? Firing;
        /// <summary>The CPUs: 1 = use it now ahead, -1 = behind, 0 = wait.</summary>
        public Func<KartRace, KartRacer, int>? Bot;
        /// <summary>The way a CPU that's tired of waiting fires it (traps: behind).</summary>
        public int BotDefault = 1;
        /// <summary>Its sound when used (a gun that keeps firing: each burst), and how high.</summary>
        public string Sound = "";
        public double Pitch = 1.0;
    }

    /// <summary>
    /// The kart items' rules (2026-12-21, the redesign; they replace kart_race.gd's yard sale). A hook gives a class
    /// (KartHooks.cs), the cylinder rolls an item of it by place, a kart carries two. Every hit goes through
    /// <see cref="Hit"/> / <see cref="Slip"/> / <see cref="Slow"/>: at most <see cref="SpinCap"/> s out of control, then
    /// <see cref="Mercy"/> s in which nothing can touch you (the same clock as the track hazards'), and never a shove (a
    /// predicting driver would see it late). What lies or flies in the world: KartThings.cs. The rows: KartItemRules.cs.
    /// </summary>
    public partial class KartRace
    {
        public const int SlotN = 2;
        public const double RollTime = 0.9, SpinCap = 1.2, Mercy = 2.0, PopGrace = 0.5;
        /// <summary>Out of a wreck a kart gets going fast (KickAccel x the engine's pull, KickTop x its top speed, for KickTime s): more
        /// weapons about shouldn't mean slow laps. No boost: no flames, no push for one who isn't on the gas.</summary>
        public const double KickTime = 2.5, KickAccel = 2.4, KickTop = 1.25;

        public static readonly GdDict<string, KartItemDef> Items = MakeItems();
        /// <summary>The rows in table order (their index is the item's number on the wire).</summary>
        public static readonly List<KartItemDef> ItemTable = new List<KartItemDef>(Items.Values());

        static GdDict<string, KartItemDef> MakeItems()
        {
            var d = new GdDict<string, KartItemDef>();
            foreach (var i in ItemRows())
                if (Array.IndexOf(InTheRace, i.Id) >= 0)
                    d[i.Id] = i;
            return d;
        }

        public static KartItemDef? ItemOf(string id) => Items.TryGetValue(id, out var d) ? d : null;
        public static int ItemIndex(string id) => ItemTable.FindIndex(d => d.Id == id);

        /// <summary>An item was used (its looks and sound): the racer, the item, fired behind?</summary>
        public Action<KartRacer, KartItemDef, bool>? Used;
        /// <summary>A kart started to slide on oil (the engine adds the fishtail).</summary>
        public Action<KartRacer>? Slipped;

        // ------------------------------------------------------------------ the roll

        /// <summary>Which third of the field: 0 front, 1 middle, 2 back. With four karts or fewer the front is first place only.</summary>
        public int Third(KartRacer r)
        {
            int n = Racers.Count;
            if (n <= 1)
                return 1;
            if (n <= 4 && r.Rank > 0)
                return r.Rank == n - 1 ? 2 : 1;
            double f = (double)r.Rank / (n - 1);
            return f < 0.34 ? 0 : f < 0.67 ? 1 : 2;
        }

        /// <summary>An item of class c for r's place. Once over if it's the one r had last, or if r leads and it needs a kart
        /// ahead. Draws the global random.</summary>
        public string RollItem(KartRacer r, KartClass c, GodotGlobalRandom g)
        {
            if (PhoneRoll(r, g))   // (last place, once in a while: KartLilith.cs)
                return Phone;
            int third = Third(r);
            string id = Draw(c, third, g);
            if (id == r.LastItem || (r.Rank == 0 && Items[id].NeedsAhead))
                id = Draw(c, third, g);
            return id;
        }

        /// <summary>Do hooks give it at all now?</summary>
        public bool MayRoll(KartItemDef d) => (d.Rolls == null || d.Rolls(this));

        string Draw(KartClass c, int third, GodotGlobalRandom g)
        {
            long total = 0;
            foreach (var d in ItemTable)
                if (d.Class == c && MayRoll(d))
                    total += d.Weight[third];
            long roll = g.Randi() % Math.Max(total, 1);
            KartItemDef? last = null;
            foreach (var d in ItemTable)
            {
                if (d.Class != c || d.Weight[third] <= 0 || !MayRoll(d))
                    continue;
                last = d;
                roll -= d.Weight[third];
                if (roll < 0)
                    break;
            }
            return last!.Id;
        }

        // ------------------------------------------------------------------ the two slots

        /// <summary>The first empty slot, or null (both full: hooks and loose weapons are left alone).</summary>
        public static KartArm? FreeSlot(KartRacer r)
        {
            foreach (var s in r.Slots)
                if (s.Empty)
                    return s;
            return null;
        }

        /// <summary>A weapon of class c drops into the cylinder: it rolls out in <see cref="RollTime"/> s. False: both slots are full.</summary>
        public bool Load(KartRacer r, KartClass c)
        {
            var s = FreeSlot(r);
            if (s == null)
                return false;
            s.Class = c;
            s.RollT = RollTime;
            return true;
        }

        /// <summary>This very item, now (a loose one picked up, the labs). ammo &lt; 0: what r's place gets.</summary>
        public bool Give(KartRacer r, string id, int ammo = -1)
        {
            var s = FreeSlot(r);
            var d = ItemOf(id);
            if (s == null || d == null)
                return false;
            s.Id = id;
            s.Class = d.Class;
            s.Ammo = ammo >= 0 ? ammo : d.Ammo[Third(r)];
            r.LastItem = id;
            r.BotT = 0.0;   // (a CPU starts its patience anew)
            return true;
        }

        /// <summary>Nothing in hand (finished, the labs).</summary>
        public static void Disarm(KartRacer r)
        {
            foreach (var s in r.Slots)
                s.Clear();
            r.Firing = false;
        }

        /// <summary>The front slot is empty: the back one slides up.</summary>
        static void Shift(KartRacer r)
        {
            r.Firing = false;
            r.BotT = 0.0;
            r.Slots[0].Clear();
            r.Slots[0].Take(r.Slots[1]);
        }

        /// <summary>The front weapon can't be used now: the other one comes to the front (a click if there's none).</summary>
        void Swap(KartRacer r)
        {
            r.GapT = 0.3;
            r.BotT = 0.0;
            if (!r.Cpu)
                H.SndTo(r.Pid, "dl_dryfire", 0.8);
            var (a, b) = (r.Slots[0], r.Slots[1]);
            if (!b.Ready)
                return;
            (a.Id, b.Id) = (b.Id, a.Id);
            (a.Ammo, b.Ammo) = (b.Ammo, a.Ammo);
            (a.Class, b.Class) = (b.Class, a.Class);
        }

        /// <summary>The button: r uses its front item, ahead or behind. False: nothing ready.</summary>
        public bool UseFront(KartRacer r, bool back)
        {
            var s = r.Slots[0];
            if (State != "race" || r.Fin || r.Kart == null || r.SpinT > 0.0 || r.GapT > 0.0 || r.Firing || !s.Ready)
                return false;
            var d = Items[s.Id];
            if (d.Can != null && !d.Can(this, r))
            {
                Swap(r);
                return false;
            }
            back |= d.Behind;
            r.FireBack = back;
            r.Items += 1;
            Count("items_used");
            Count("used_" + d.Id);
            r.GapT = d.Gap;
            if (d.Rate > 0.0)
            {
                r.Firing = true;
                r.FireT = 0.0;
                r.FlameT = 0.0;
                Used?.Invoke(r, d, back);
                return true;
            }
            s.Ammo -= 1;
            if (s.Ammo <= 0)
                Shift(r);
            Used?.Invoke(r, d, back);
            d.Use?.Invoke(this, r, back);
            return true;
        }

        /// <summary>A racer's items, one tick: the cylinder, the gap between shots, a gun that's firing.</summary>
        void SlotTick(KartRacer r, double dt, GodotGlobalRandom g)
        {
            r.GapT = Math.Max(0.0, r.GapT - dt);
            foreach (var s in r.Slots)
            {
                if (s.RollT <= 0.0)
                    continue;
                s.RollT -= dt;
                if (s.RollT > 0.0 || r.Fin)
                    continue;
                s.RollT = 0.0;
                s.Id = RollItem(r, s.Class, g);
                s.Ammo = Items[s.Id].Ammo[Third(r)];
                r.LastItem = s.Id;
                r.BotT = 0.0;
                Count("got_" + s.Id);
                H.Snd("load_thunk", KartPos(r), 0.9, 1.1);
            }
            if (!r.Firing)
                return;
            var d = Items[r.Slots[0].Id];
            d.Firing?.Invoke(this, r, dt);
            r.FireT += dt;
            while (r.FireT >= 1.0 / d.Rate && r.Slots[0].Ammo > 0)
            {
                r.FireT -= 1.0 / d.Rate;
                r.Slots[0].Ammo -= 1;
            }
            if (r.Slots[0].Ammo <= 0)
            {
                Shift(r);
                r.GapT = d.Gap;
            }
        }

        // ------------------------------------------------------------------ being hit

        /// <summary>Nothing can touch it now: spinning, just spun, or home.</summary>
        public static bool Safe(KartRacer o) => o.Fin || o.SpinT > 0.0 || o.HazT > 0.0;

        /// <summary>The riot shield takes the hit instead (and flies off). True if it did.</summary>
        public bool ShieldPop(KartRacer o)
        {
            if (o.ShieldT <= 0.0)
                return false;
            o.ShieldT = 0.0;
            o.HeatT = 0.0;
            o.HazT = Math.Max(o.HazT, PopGrace);   // (the same blast's fire doesn't get you after all)
            if (o.Kart != null)
            {
                H.Fx("poof", o.Kart.Position + Vector3.UnitY * 0.4f, 1.4);
                H.Snd("veh_crash_metal", o.Kart.Position, 1.2, 1.0);
            }
            Count("shield_pops");
            return true;
        }

        /// <summary>Spin someone out: half their speed, no boost, and their front weapon falls on the road. At most
        /// <see cref="SpinCap"/> s, then <see cref="Mercy"/> s of peace. False if they can't be touched now or their shield took
        /// it. `by` (the one who did it) gets the hit.</summary>
        public bool Spin(KartRacer o, double t, KartRacer? by, string how)
        {
            if (Safe(o) || o.TankT > 0.0)
                return false;
            if (ShieldPop(o))
                return false;
            t = Math.Min(t, SpinCap);
            o.SpinT = t;
            o.HazT = t + Mercy;
            o.SlowT = 0.0;
            o.ShredT = 0.0;
            o.HeatT = 0.0;
            o.Spun++;
            DropFront(o);
            if (o.Kart != null)
                o.Kart.Velocity *= 0.5f;
            o.C.BoostT = 0.0;
            o.JetT = 0.0;
            Count("spinouts");
            var at = o.Kart != null ? o.Kart.Position : Vector3.Zero;
            H.Snd("kart_spin", at, 1.0, 1.0);
            H.Snd("kart_hit", at, 1.0, 1.0);
            if (by != null && by.Pid != o.Pid)
                by.Hits++;
            return true;
        }

        /// <summary>An item's hit: as <see cref="Spin"/>, but nothing stops a kart strapped to a rocket, or a tank.</summary>
        public bool Hit(KartRacer o, double t, KartRacer? by, string how)
        {
            if (o.Tough || !Spin(o, t, by, how))
                return false;
            Count("hit_" + how);
            return true;
        }

        /// <summary>No grip for t s (oil). It counts as out of control: the same cap and the same peace after it.</summary>
        public bool Slip(KartRacer o, double t)
        {
            if (Safe(o) || ShieldPop(o))
                return false;
            t = Math.Min(t, SpinCap);
            o.SlickT = t;
            o.HazT = t + Mercy;
            o.C.Drift = false;
            o.C.Charge = 0.0;
            o.C.Lvl = 0;
            Count("slips");   // (a slip: not a spin-out, not a hit for the awards)
            H.Snd("splash", KartPos(o), 0.7, 1.4);
            Slipped?.Invoke(o);
            return true;
        }

        /// <summary>Top speed x k for t s; of several, the strongest wins. A shield takes it.</summary>
        public bool Slow(KartRacer o, double t, double k)
        {
            if (Safe(o) || o.Tough || ShieldPop(o))
                return false;
            o.SlowK = o.SlowT > 0.0 ? Math.Min(o.SlowK, k) : k;
            o.SlowT = Math.Max(o.SlowT, t);
            return true;
        }

        /// <summary>A racer's effects, one tick: what they do to its handling (top speed, grip, steering), and how long it has been
        /// out of control (the labs').</summary>
        public (double Speed, double Grip, double Steer) EffectTick(KartRacer r, double dt)
        {
            r.SlowT = Math.Max(0.0, r.SlowT - dt);
            r.ShredT = Math.Max(0.0, r.ShredT - dt);
            r.HeatT = Math.Max(0.0, r.HeatT - dt * MinigunFull);   // (it cools in a second)
            bool lost = r.SpinT > 0.0 || r.SlickT > 0.0;
            r.KickT = !lost && r.OutRun > 0.0 ? KickTime : Math.Max(0.0, r.KickT - dt);
            r.OutRun = lost ? r.OutRun + dt : 0.0;
            r.OutMax = Math.Max(r.OutMax, r.OutRun);
            if (lost)
                r.OutT += dt;
            double v = r.SlowT > 0.0 ? r.SlowK : r.KickT > 0.0 ? KickTop : 1.0;
            if (r.Firing)
                v *= Items[r.Slots[0].Id].Drag;
            double grip = r.ShredT > 0.0 ? ShredGrip : 1.0, steer = 1.0;
            if (r.TankT > 0.0)
            {
                v = TankTop;
                steer = TankSteer;
            }
            if (r.SlickT > 0.0)
            {
                grip = 0.08;
                steer = 0.35;
            }
            return (v, grip, steer);
        }

        /// <summary>Everything the items do in one tick of the race (server; after the karts' own tick).</summary>
        public void ItemsTick(double dt, GodotGlobalRandom g)
        {
            HooksTick(dt);
            _sinceShip += dt;
            RiotTick(dt);
            LilithTick(dt);
            foreach (var r in Racers.ToArray())
                SlotTick(r, dt, g);
            foreach (var r in Racers)
                if (r.JetT > 0.0 && r.Kart != null)
                    JetTouch(r);
            ThingsTick(dt);
        }
    }
}
