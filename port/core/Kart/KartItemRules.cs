using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// The items themselves (wave 1: twelve; wave 2, the hunters: seven, in KartHunters.cs; wave 3, the big ones: three, in
    /// KartRiot.cs): the table's rows, then what each does and when a CPU uses it. A later item is one
    /// more row here with its rule, and a kind of thing (KartThings.cs) if it leaves one in the world.
    /// </summary>
    public partial class KartRace
    {
        public const double HufferT = 1.4, HufferPow = 1.45, StrapOnT = 3.0, ShieldTime = 12.0;
        public const double MinigunRange = 28.0, MinigunCone = 8.0, MinigunFull = 0.9;
        public const double ShotgunRange = 10.0, ShotgunCone = 22.0;
        public const double UzisSide = 6.0, UzisLong = 3.2, UzisFull = 0.3, ShredT = 1.8, ShredGrip = 0.5;
        public const double BottleAhead = 14.0, BottleBehind = 5.0, SpeakerR = 8.0;

        /// <summary>Which weapons are in the race: take one off this list and it's out, whatever has a row below. (There's no switch besides.)</summary>
        public static string[] InTheRace => new[]
        {
            "minigun", "shotgun", "uzis", "revolver", "flamer", "tank",   // guns
            "rpg", "molotov", "clingy", "gunship", "safe", "sticky", "police",   // boom
            "crude", "mines", "shield", "speaker", "decoy", "smoke", "ball",   // dirty
            "huffer", "strapon", "phone",   // go (the phone: last place only, Lilith)
        };

        static KartItemDef[] ItemRows() => new[]
        {
            // ---- red: guns
            new KartItemDef
            {
                Id = "minigun", Name = "MEAT GRINDER", Class = KartClass.Guns, Weight = new[] { 1, 3, 4 }, Ammo = new[] { 25, 25, 25 }, Rate = 10.0, Drag = 0.92,
                NeedsAhead = true, Sound = "dl_minigun", Firing = (g, r, dt) => g.MinigunTick(r, dt),
                Bot = (g, r) => g.InSights(r, 1, 24.0, MinigunCone) != null && g.StraightAhead(r, 0.35) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "shotgun", Name = "BAD MANNERS", Class = KartClass.Guns, Weight = new[] { 4, 2, 1 }, Ammo = new[] { 2, 2, 2 }, Gap = 0.6,
                Sound = "dl_shotgun", Use = (g, r, back) => g.ShotgunUse(r, back),
                Bot = (g, r) => g.InSights(r, 1, 8.5, ShotgunCone) != null ? 1 : g.InSights(r, -1, 8.5, ShotgunCone) != null ? -1 : 0,
            },
            new KartItemDef
            {
                Id = "uzis", Name = "DRIVE-BY", Class = KartClass.Guns, Weight = new[] { 4, 2, 1 }, Ammo = new[] { 30, 30, 30 }, Rate = 10.0,
                Sound = "dl_smg", Firing = (g, r, dt) => g.UzisTick(r, dt), Bot = (g, r) => g.Beside(r, 5.0) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "revolver", Name = "STICK-UP", Class = KartClass.Guns, Weight = new[] { 0, 3, 2 }, Ammo = new[] { 3, 3, 3 }, Gap = 0.5, NeedsAhead = true,
                Sound = "dl_magnum", Use = (g, r, back) => g.RevolverUse(r, back),
                Bot = (g, r) => g.InSights(r, 1, 20.0, RevolverCone) is { } o && !Safe(o) && o.Slots[0].Ready ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "flamer", Name = "HEARTBURN", Class = KartClass.Guns, Weight = new[] { 4, 1, 1 }, Ammo = new[] { 20, 20, 20 }, Rate = 10.0, Behind = true, BotDefault = -1,
                Sound = "kart_pilot", Firing = (g, r, dt) => g.FlameTick(r, dt),
                Bot = (g, r) => g.InSights(r, -1, FlameRange, 20.0) is { } o && !Safe(o) ? -1 : 0,
            },
            new KartItemDef
            {
                Big = true, Id = "tank", Name = "BIGGER PROBLEM", Class = KartClass.Guns, Weight = new[] { 0, 0, 3 }, Ammo = new[] { 4, 4, 4 }, Gap = 0.6, Sound = "st_cannon", Pitch = 1.25,
                Rolls = g => g.BigOk() && !g.LilithOnTrack, Can = (g, r) => g.TankCan(r), Use = (g, r, back) => g.TankUse(r, back),
                Bot = (g, r) => r.TankT <= 0.0 ? g.StraightAhead(r, 0.6) && g.Near(r, 25.0) ? 1 : 0 : g.InSights(r, 1, 30.0, 4.0) != null ? 1 : g.InSights(r, -1, 15.0, 4.0) != null ? -1 : 0,
            },
            // ---- orange: boom
            new KartItemDef
            {
                Id = "rpg", Name = "BLUNT MESSAGE", Class = KartClass.Boom, Weight = new[] { 2, 3, 2 }, Sound = "dl_rocket",
                Use = (g, r, back) =>
                {
                    var f = Fwd(r) * (back ? -1f : 1f);
                    g.Put("rocket", r, KartPos(r) + new Vector3(f.X, 0.2f, f.Y) * 1.6f, t => t.Vel = new Vector3(f.X, 0f, f.Y) * (float)RocketV);
                },
                Bot = (g, r) => g.InSights(r, 1, 30.0, 3.0) != null ? 1 : g.InSights(r, -1, 20.0, 3.0) != null ? -1 : 0,
            },
            new KartItemDef
            {
                Id = "molotov", Name = "LAST CALL", Class = KartClass.Boom, Weight = new[] { 5, 2, 1 }, Ammo = new[] { 2, 2, 2 }, Gap = 0.7, BotDefault = -1,
                Sound = "lw_toss", Use = (g, r, back) => g.BottleUse(r, back),
                Bot = (g, r) => g.InSights(r, -1, 9.0, 40.0) != null ? -1 : g.Ahead(r, 14.0, 24.0) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "clingy", Name = "CLINGY", Class = KartClass.Boom, Weight = new[] { 0, 3, 4 }, NeedsAhead = true, Sound = "dl_launcher", Pitch = 0.8,
                Use = (g, r, back) => g.ClingyUse(r),
                Bot = (g, r) => g.NextAhead(r) is { } o && o.Prog - r.Prog < 60.0 && !o.Tough && g.MissileOn(o).M == null ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "gunship", Name = "TOP DOG TAX", Class = KartClass.Boom, Weight = new[] { 0, 1, 3 }, Sound = "kart_radio",
                Rolls = g => g.ShipOk(), Can = (g, r) => g.ShipOk(r.Pid), Use = (g, r, back) => g.ShipUse(r), Bot = (g, r) => r.Rank > 0 && g.ShipOk(r.Pid) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "safe", Name = "HEAVY SAVINGS", Class = KartClass.Boom, Weight = new[] { 0, 2, 3 }, Sound = "kart_whistle", Can = (g, r) => g.SafeCan(r),
                Use = (g, r, back) => g.SafeUse(r), Bot = (g, r) => g.SafeTarget(r) is { } o && o.Prog - r.Prog < 40.0 && !Safe(o) && g.SafeCan(r) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "sticky", Name = "PASS IT ON", Class = KartClass.Boom, Weight = new[] { 1, 3, 2 }, NeedsAhead = true, Sound = "lw_toss",
                Use = (g, r, back) => g.StickyUse(r, back), Bot = (g, r) => g.StickyTarget(r) != null ? 1 : 0,
            },
            new KartItemDef
            {
                Big = true, Id = "police", Name = "SNITCH", Class = KartClass.Boom, Weight = new[] { 0, 2, 4 }, Sound = "kart_radio", Pitch = 0.85, NeedsAhead = true,
                Rolls = g => g.BigOk(), Can = (g, r) => !g.BigOut, Use = (g, r, back) => g.PoliceUse(r), Bot = (g, r) => g.Ahead(r, 3.0, 45.0) ? 1 : 0,
            },
            // ---- green: dirty
            new KartItemDef
            {
                Id = "crude", Name = "CRUDE BEHAVIOR", Class = KartClass.Dirty, Weight = new[] { 3, 1, 0 }, Ammo = new[] { 3, 3, 3 }, Gap = 0.5, BotDefault = -1,
                Sound = "glug", Use = (g, r, back) => g.Put("oil", r, g.GroundBy(r, -2.8), t => t.Uses = 3), Bot = (g, r) => g.TrapNow(r),
            },
            new KartItemDef
            {
                Id = "mines", Name = "WATCH YOUR STEP", Class = KartClass.Dirty, Weight = new[] { 3, 1, 1 }, Ammo = new[] { 3, 3, 3 }, Gap = 0.5, BotDefault = -1,
                Sound = "clunk", Use = (g, r, back) => g.Put("mine", r, g.GroundBy(r, -2.4)), Bot = (g, r) => g.TrapNow(r),
            },
            new KartItemDef
            {
                Id = "shield", Name = "NOT TODAY", Class = KartClass.Dirty, Weight = new[] { 3, 2, 1 }, Sound = "veh_crash_metal",
                Use = (g, r, back) => r.ShieldT = ShieldTime,
                Bot = (g, r) => r.ShieldT <= 0.0 && (r.Rank == 0 || r.HeatT > 0.2 || g.RocketAt(r) != null || g.MissileOn(r).M != null || g.BombOn(r) is { } b && b.Life - b.Age < 1.5) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "speaker", Name = "PERSONAL SPACE", Class = KartClass.Dirty, Weight = new[] { 0, 3, 3 }, Sound = "kart_thump",
                Use = (g, r, back) => g.SpeakerUse(r), Bot = (g, r) => g.Near(r, 6.0) || g.RocketAt(r) != null || g.MissileOn(r).T < 0.6 || g.BombOn(r) != null ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "decoy", Name = "TOO GOOD TO BE TRUE", Class = KartClass.Dirty, Weight = new[] { 2, 1, 0 }, BotDefault = -1, Sound = "clink",
                Use = (g, r, back) =>
                {
                    // (its lamp is one of the kinds, by its number: never one that says "dirty trick")
                    g.Put("decoy", r, g.GroundBy(r, -3.0), t => t.Class = new[] { KartClass.Go, KartClass.Boom, KartClass.Guns }[t.Id % 3]);
                },
                Bot = (g, r) => g.TrapNow(r),
            },
            new KartItemDef
            {
                Id = "smoke", Name = "SMOKE SHOW", Class = KartClass.Dirty, Weight = new[] { 2, 2, 0 }, Ammo = new[] { 2, 2, 2 }, Gap = 0.5, BotDefault = -1, Sound = "poof", Pitch = 0.7,
                Use = (g, r, back) => g.SmokeUse(r), Bot = (g, r) => g.MissileOn(r).T < 1.6 || g.Robbed(r) || g.InSights(r, -1, 12.0, 25.0) != null ? -1 : 0,
            },
            new KartItemDef
            {
                Big = true, Id = "ball", Name = "BALL AND CHAIN", Class = KartClass.Dirty, Weight = new[] { 0, 1, 2 }, Sound = "ltw_chain", Pitch = 0.7,
                Rolls = g => g.BigOk(), Can = (g, r) => !g.BigOut, Use = (g, r, back) => g.Put("ball", r, KartPos(r), t => t.Target = r.Pid), Bot = (g, r) => g.Near(r, 5.0) ? 1 : 0,
            },
            // ---- blue: go
            new KartItemDef
            {
                Id = "huffer", Name = "HUFFER", Class = KartClass.Go, Weight = new[] { 1, 5, 4 }, Ammo = new[] { 1, 2, 3 }, Gap = 0.6, Sound = "kart_boost",
                Use = (g, r, back) => GiveBoost(r, HufferT, HufferPow), Bot = (g, r) => r.C.BoostT <= 0.0 && g.StraightAhead(r, 0.3) ? 1 : 0,
            },
            new KartItemDef
            {
                Id = "strapon", Name = "STRAP-ON ROCKET", Class = KartClass.Go, Weight = new[] { 0, 1, 4 }, Sound = "dl_launcher",
                Use = (g, r, back) => r.JetT = StrapOnT, Bot = (g, r) => r.C.BoostT <= 0.0 && g.StraightAhead(r, 0.3, 34.0) ? 1 : 0,
            },
            // (no hook rolls it by weight, nothing spills it: last place gets it, KartRace.RollItem)
            new KartItemDef
            {
                Id = Phone, Name = "THE BAT PHONE", Class = KartClass.Go, Gap = 1.0, Sound = "bat_phone", Rolls = g => false, Can = (g, r) => g.PhoneCan(r),
                Use = (g, r, back) => g.PhoneUse(r), Bot = (g, r) => g.PhoneCan(r) ? 1 : 0,
            },
        };

        // ------------------------------------------------------------------ who's where

        /// <summary>o as r sees it: metres ahead (behind: less than 0) and to the right.</summary>
        static (double Along, double Lat) Rel(KartRacer r, Vector3 p)
        {
            var f = Fwd(r);
            var d = new Vector2(p.X - r.Kart!.Position.X, p.Z - r.Kart.Position.Z);
            return (d.Dot(f), d.Dot(new Vector2(-f.Y, f.X)));
        }

        /// <summary>Within range and half-angle ahead (dir 1) or behind (-1), and near enough in height. Close by, a kart's own width
        /// always counts.</summary>
        static bool InCone(KartRacer r, Vector3 p, int dir, double range, double halfDeg)
        {
            var (along, lat) = Rel(r, p);
            along *= dir;
            return along > 0.3 && along < range && Math.Abs(lat) < Math.Max(along * Math.Tan(GdMath.DegToRad(halfDeg)), 1.0) && Math.Abs(p.Y - r.Kart!.Position.Y) < 3.0f;
        }

        /// <summary>Nothing between: no wall, no smoke.</summary>
        bool Clear(KartRacer r, Vector3 p) => !Smoked(r.Kart!.Position, p) && H.Ray(r.Kart!.Position + Vector3.UnitY * 0.5f, p + Vector3.UnitY * 0.5f) >= 1.0;

        /// <summary>The nearest kart in the cone that can be hit and isn't behind a wall.</summary>
        public KartRacer? InSights(KartRacer r, int dir, double range, double halfDeg)
        {
            KartRacer? best = null;
            double bd = range;
            foreach (var o in Racers)
            {
                if (o == r || o.Kart == null || o.Fin || !InCone(r, o.Kart.Position, dir, range, halfDeg))
                    continue;
                double d = Flat(o.Kart.Position - r.Kart!.Position).LengthGd();
                if (d < bd && Clear(r, o.Kart.Position))
                {
                    bd = d;
                    best = o;
                }
            }
            return best;
        }

        bool Ahead(KartRacer r, double from, double to)
        {
            foreach (var o in Racers)
                if (o != r && o.Kart != null && !o.Fin && o.Prog - r.Prog > from && o.Prog - r.Prog < to)
                    return true;
            return false;
        }

        bool Beside(KartRacer r, double reach)
        {
            foreach (var o in Racers)
                if (o != r && o.Kart != null && !Safe(o))
                {
                    var (along, lat) = Rel(r, o.Kart.Position);
                    if (Math.Abs(along) < 2.0 && Math.Abs(lat) < reach)
                        return true;
                }
            return false;
        }

        bool Near(KartRacer r, double reach)
        {
            foreach (var o in Racers)
                if (o != r && o.Kart != null && !Safe(o) && Flat(o.Kart.Position - r.Kart!.Position).LengthGd() < reach)
                    return true;
            return false;
        }

        bool StraightAhead(KartRacer r, double rad, double dist = 18.0)
            => r.Route.Count > 1 && r.RouteI >= 0 && Math.Abs(RouteTurn(r.Route, r.RouteI, new Vector2(KartPos(r).X, KartPos(r).Z), 0.0, dist)) < rad;

        /// <summary>Traps: someone's on your tail, on the road.</summary>
        int TrapNow(KartRacer r) => InSights(r, -1, 14.0, 35.0) != null || MissileOn(r).T < 1.5 ? -1 : 0;

        /// <summary>The rocket about to hit r (within 0.9 s), or null.</summary>
        public KartThing? RocketAt(KartRacer r)
        {
            foreach (var t in Things)
            {
                if (t.Kind != "rocket" || t.Owner == r.Pid)
                    continue;
                var d = Flat(KartPos(r) - t.Pos);
                var dir = Flat(t.Vel).Normalized();
                double along = d.Dot(dir);
                if (along > 0.0 && along < RocketV * 0.9 && (d - dir * (float)along).LengthGd() < 2.4)
                    return t;
            }
            return null;
        }

        // ------------------------------------------------------------------ the rules

        /// <summary>A gun's bullets set off a mine or a fake hook in the way.</summary>
        void ShootThings(KartRacer r, Func<Vector3, bool> hits)
        {
            foreach (var t in Things)
                if (!t.Gone && t.Fuse <= 0.0 && t.Age > 0.3 && ThingTable[t.Kind].Shootable && hits(t.Pos) && Clear(r, t.Pos))
                    t.Fuse = 0.05;
        }

        /// <summary>MEAT GRINDER: the nearest kart in the sights heats up; half full it's slowed, full it spins.</summary>
        void MinigunTick(KartRacer r, double dt)
        {
            int dir = r.FireBack ? -1 : 1;
            ShootThings(r, p => InCone(r, p, dir, 20.0, 3.0));
            var o = InSights(r, dir, MinigunRange, MinigunCone);
            if (o == null || Safe(o) || o.Tough)
                return;
            o.HeatT += dt * (1.0 + MinigunFull);   // (EffectTick cools it by MinigunFull a second)
            if (o.HeatT >= MinigunFull)
            {
                o.HeatT = 0.0;
                Hit(o, 0.8, r, "minigun");
            }
            else if (o.HeatT >= MinigunFull * 0.5)
                Slow(o, 0.25, 0.85);
        }

        /// <summary>BAD MANNERS: everyone close in a wide cone. Fired behind, the kick shoves you on.</summary>
        void ShotgunUse(KartRacer r, bool back)
        {
            int dir = back ? -1 : 1;
            ShootThings(r, p => InCone(r, p, dir, ShotgunRange, ShotgunCone));
            foreach (var o in Racers)
                if (o != r && o.Kart != null && InCone(r, o.Kart.Position, dir, ShotgunRange, ShotgunCone) && Clear(r, o.Kart.Position))
                    Hit(o, 1.0, r, "shotgun");
            if (back)
                GiveBoost(r, 0.5, 1.25);
        }

        /// <summary>DRIVE-BY: whoever stays alongside a moment gets their tires shot out: slow and fishtailing.</summary>
        void UzisTick(KartRacer r, double dt)
        {
            bool Side(Vector3 p)
            {
                var (along, lat) = Rel(r, p);
                return Math.Abs(along) < UzisLong && Math.Abs(lat) < UzisSide + 0.6 && Math.Abs(p.Y - r.Kart!.Position.Y) < 2.0f;
            }
            ShootThings(r, Side);
            foreach (var o in Racers)
            {
                if (o == r || o.Kart == null || Safe(o) || o.ShredT > 0.0 || o.Tough || !Side(o.Kart.Position) || !Clear(r, o.Kart.Position))
                    continue;
                o.HeatT += dt * (1.0 + MinigunFull);
                if (o.HeatT < UzisFull)
                    continue;
                o.HeatT = 0.0;
                if (!Slow(o, ShredT, 0.75))
                    continue;
                o.ShredT = ShredT;
                r.Hits++;
                Count("hit_uzis");
                H.Snd("kart_pop", KartPos(o), 1.1, 0.7);
                Slipped?.Invoke(o);
            }
        }

        /// <summary>LAST CALL: a bottle down the road (past where you'll be when it lands), or right behind you.</summary>
        void BottleUse(KartRacer r, bool back)
        {
            double v = Math.Max(Flat(r.Kart!.Velocity).LengthGd(), 0.0);
            var to = AlongRoad(r, back ? -BottleBehind : BottleAhead + v * BottleT);
            var from = KartPos(r) + Vector3.UnitY * 0.8f;
            double hit = H.Ray(from, to + Vector3.UnitY * 0.8f);
            if (hit < 1.0)
                to = T.S3(new Vector2(from.X, from.Z).Lerp(new Vector2(to.X, to.Z), Math.Max(hit - 0.05, 0.0)), 0.02);   // (it breaks on the wall)
            Put("bottle", r, from, t => t.To = to);
        }

        /// <summary>PERSONAL SPACE: the blast spins everyone near and blows away everything lying or flying there.</summary>
        void SpeakerUse(KartRacer r)
        {
            foreach (var o in Racers)
                if (o != r && o.Kart != null && Flat(o.Kart.Position - r.Kart!.Position).LengthGd() < SpeakerR)
                    Hit(o, 0.8, r, "speaker");
            Count("blown", ClearJunk(KartPos(r), SpeakerR));
        }
    }
}
