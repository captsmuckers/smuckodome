using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// Wave 3 of the items (2026-12-21): the ridiculous ones. BIGGER PROBLEM (the kart is a tank for six seconds), DEAD WEIGHT (four
    /// zombies that hang on), SNITCH (a police car up the track, through everyone in its lane), BALL AND CHAIN; and once a race the
    /// arms truck, which spills a weapon every time it's rammed or shot. The rules on being hit are the same as ever.
    /// </summary>
    public partial class KartRace
    {
        public const double TankTime = 6.0, TankTop = 1.2, TankSteer = 0.8, TankReach = 2.6;
        public const int TankMax = 2, ZombieMax = 8;
        public const double ZombieWalk = 1.0, ZombieLife = 15.0, ClingT = 3.0, ClingK = 0.75;
        public const double PoliceV = 33.0, PoliceFrom = 62.0, PoliceLife = 9.0, PoliceArm = 1.5, PoliceR = 1.7, PoliceRound = 3.8;
        public const double BallT = 5.0, BallAt = 2.8, BallTurn = 0.9, BallR = 1.6;
        public const double TruckV = 15.0, TruckWaits = 9.0, TruckLife = 30.0, TruckLead = 36.0, TruckGap = 0.5, TruckR = 2.4, TruckHalfL = 3.7, TruckHalfW = 1.8;
        public const int TruckLoad = 8;

        /// <summary>Wave 3 (the tank, the zombies, the police car, the ball and chain, the arms truck) is held back since 2026-12-22: a new player found
        /// there was far too much going on already. --kart-wave3 (Unity's KartRaceMode) brings all of it back.</summary>
        public bool Riot;

        bool _truckCame;
        readonly HashSet<int> _drifting = new HashSet<int>();

        /// <summary>No wall between two spots on the road (knee high).</summary>
        bool Open(Vector3 a, Vector3 b) => H.Ray(a + Vector3.UnitY * 0.6f, b + Vector3.UnitY * 0.6f) > 0.99;

        // ------------------------------------------------------------------ BIGGER PROBLEM

        /// <summary>May someone turn into a tank now? Two at most, and not at the start.</summary>
        public bool TankOk() => !LilithOnTrack && RaceT > ShipFrom && Racers.FindAll(o => o.TankT > 0.0).Count < TankMax;

        /// <summary>The first press makes the tank; the next three are its shells.</summary>
        void TankUse(KartRacer r, bool back)
        {
            if (r.TankT <= 0.0)
            {
                r.TankT = TankTime;
                r.SlowT = r.ShredT = r.HeatT = r.SlickT = 0.0;
                H.Snd("truck_start", KartPos(r), 1.1, 0.9);
                return;
            }
            var f = Fwd(r) * (back ? -1f : 1f);
            Put("rocket", r, KartPos(r) + new Vector3(f.X, 0.25f, f.Y) * 2.4f, t =>
            {
                t.Vel = new Vector3(f.X, 0f, f.Y) * (float)RocketV;
                t.Item = "tank";
            });
        }

        /// <summary>It flattens whoever and whatever it drives over; its time up, what's left of its shells goes with it.</summary>
        void TankTick(KartRacer r, double dt)
        {
            if (r.TankT <= 0.0)
                return;
            r.TankT = Math.Max(0.0, r.TankT - dt);
            foreach (var o in Racers)
                if (o != r && o.Kart != null && KartPos(o).DistanceTo(KartPos(r)) < TankReach && Open(KartPos(r), KartPos(o)))
                    Hit(o, 1.0, r, "tank");
            foreach (var t in Things.ToArray())
                if (!t.Gone && (t.Kind == "zombie" || t.Kind == "safe" || t.Kind == "truck") && Flat(t.Pos - KartPos(r)).LengthGd() < TankReach && Math.Abs(t.Pos.Y - KartPos(r).Y) < 2f)
                    Struck(t, r);
            if (r.TankT <= 0.0 && r.Slots[0].Id == "tank" && r.Slots[0].Ammo < Items["tank"].Ammo[0])
                Shift(r);
        }

        // ------------------------------------------------------------------ DEAD WEIGHT

        void ZombiesUse(KartRacer r)
        {
            var all = Things.FindAll(t => t.Kind == "zombie");
            for (int k = 0; k < all.Count + 4 - ZombieMax; k++)
                Remove(all[k], "fade");
            for (int k = 0; k < 4; k++)
            {
                var p = AlongRoad(r, -2.6 - k * 1.7);
                var f = Fwd(r);
                double lat = (k % 2 == 0 ? -1.0 : 1.0) * (0.9 + 0.5 * k);
                if (!Open(KartPos(r), p))   // (in a tight shortcut: right behind it, never in the wall)
                    p = GroundBy(r, -1.2);
                var q = new Vector2(p.X, p.Z) + new Vector2(-f.Y, f.X) * (float)lat;
                if (T.RoadDist(q).D > T.W * 0.5 - 0.6 || !Open(p, T.S3(q, 0.02)))
                    q = new Vector2(p.X, p.Z);
                Put("zombie", r, T.S3(q, 0.02), t => t.S = k);
            }
        }

        /// <summary>It shuffles after the nearest kart; it hangs on to the one it has.</summary>
        void ZombieTick(KartThing t, double dt)
        {
            if (t.Target != 0)
            {
                var o = RacerOf(t.Target);
                if (o == null || o.Kart == null || o.Fin || o.Tough || t.Age - t.Since > ClingT)
                {
                    Off(t);
                    return;
                }
                t.Pos = KartPos(o);
                t.Vel = o.Kart.Velocity;
                o.ClungT = 0.12;
                return;
            }
            KartRacer? near = null;
            double nd = 14.0;
            foreach (var o in Racers)
                if (o.Kart != null && !o.Fin && !Safe(o) && (o.Pid != t.Owner || t.Age > 3.0) && Flat(KartPos(o) - t.Pos).LengthGd() is var d && d < nd)
                {
                    nd = d;
                    near = o;
                }
            var dir = near != null ? Flat(KartPos(near) - t.Pos) : Vector3.Zero;
            t.Vel = nd < 14.0 && nd > 0.2 ? Vector3.Normalize(dir) * (float)ZombieWalk : Vector3.Zero;
            var to = t.Pos + t.Vel * (float)dt;
            if (t.Vel != Vector3.Zero && (!Open(t.Pos, t.Pos + t.Vel * 0.6f) || Math.Abs(T.SurfaceH(new Vector2(to.X, to.Z)) - T.SurfaceH(t.Xz)) > 0.4))   // (it stops at a wall, or a step)
            {
                t.Vel = Vector3.Zero;
                return;
            }
            t.Pos = T.S3(new Vector2(to.X, to.Z), 0.02);
        }

        void Grab(KartThing t, KartRacer o)
        {
            if (t.Target != 0 || Safe(o) || o.ClungT > 0.0)
                return;
            if (o.Tough || ShieldPop(o))
            {
                Remove(t, "splat");
                return;
            }
            t.Target = o.Pid;
            t.Since = t.Age;
            t.Life = t.Age + ClingT + 1.0;
            o.ClungT = 0.12;
            Count("grabbed");
            H.Snd("dl_groan", KartPos(o), 1.1, 1.0);
            ThingTurned?.Invoke(t);
        }

        /// <summary>It lets go: it flies off (the looks) and is gone.</summary>
        void Off(KartThing t)
        {
            if (RacerOf(t.Target) is { } o)
                o.ClungT = 0.0;
            Remove(t, "off");
        }

        /// <summary>A bump, or a hop into a drift, throws it off.</summary>
        void ShakeOff(KartRacer r)
        {
            if (r.ClungT <= 0.0)
                return;
            var t = Things.Find(x => x.Kind == "zombie" && x.Target == r.Pid);
            if (t == null || t.Age - t.Since < 0.4)
                return;
            Off(t);
            Count("shaken");
        }

        // ------------------------------------------------------------------ things that drive

        /// <summary>One step along the road at v m/s, lat m right of its middle, whatever the bends do.</summary>
        void DriveThing(KartThing t, double v, double lat, double dt)
        {
            for (int k = 0; k < 40 && Flat(RoadAt(t.S, lat) - t.Pos).LengthGd() < 6.0; k++)
                t.S += 1.0;
            var c = RoadAt(t.S, lat);
            var d = new Vector2(c.X - t.Pos.X, c.Z - t.Pos.Z).Normalized();
            var p = t.Xz + d * (float)(v * dt);
            double g = T.SurfaceH(p), y = t.Pos.Y + (t.Rise - 11.0 * dt) * dt;
            t.Rise = y > g ? t.Rise - 22.0 * dt : GdMath.Clamp((g - t.Pos.Y) / dt, -6.0, 5.0);
            y = Math.Max(y, g);
            t.Vel = new Vector3(d.X * (float)v, (float)((y - t.Pos.Y) / dt), d.Y * (float)v);
            t.Pos = new Vector3(p.X, (float)y, p.Y);
        }

        /// <summary>The lane a police car would take: the nearest kart ahead's, else the middle.</summary>
        void PoliceUse(KartRacer r)
        {
            KartRacer? o = null;
            foreach (var x in Racers)
                if (x != r && !x.Fin && x.Kart != null && x.Prog > r.Prog && (o == null || x.Prog < o.Prog))
                    o = x;
            double lane = GdMath.Clamp(o != null ? LatAt(new Vector2(KartPos(o).X, KartPos(o).Z)) : 0.0, -T.W * 0.5 + 1.6, T.W * 0.5 - 1.6);
            double s = T.LapOf(new Vector2(KartPos(r).X, KartPos(r).Z)) - PoliceFrom;
            Put("police", r, RoadAt(s, lane), t =>
            {
                t.S = s;
                t.Wait = lane;
                t.Since = lane;
            });
        }

        /// <summary>Its lane, but round whoever called it: they're the one it doesn't hit, so it mustn't drive through them either. On the side with more road.</summary>
        double PoliceLane(KartThing t)
        {
            if (RacerOf(t.Owner) is not { } r || r.Kart == null)
                return t.Wait;
            var d = Flat(KartPos(r) - t.Pos);
            double along = d.Dot(Vector3.Normalize(Flat(t.Vel) + new Vector3(0, 0, 1e-4f))), at = LatAt(new Vector2(KartPos(r).X, KartPos(r).Z)), max = T.W * 0.5 - 1.6;
            if (along < -3.0 || along > 22.0 || Math.Abs(at - t.Wait) > 2.7)
                return t.Wait;
            double side = at > 0.4 ? -1.0 : at < -0.4 ? 1.0 : t.Wait >= at ? 1.0 : -1.0;
            return GdMath.Clamp(at + side * PoliceRound, -max, max);
        }

        /// <summary>The police car bearing down on r in its lane, within reach m behind it, or null.</summary>
        KartThing? PoliceBehind(KartRacer r, double reach)
        {
            foreach (var t in Things)
                if (t.Kind == "police" && t.Owner != r.Pid)
                {
                    var d = Flat(KartPos(r) - t.Pos);
                    double along = d.Dot(Vector3.Normalize(Flat(t.Vel) + new Vector3(0, 0, 1e-4f)));
                    if (along > -1.0 && along < reach && Math.Abs(LatAt(new Vector2(KartPos(r).X, KartPos(r).Z)) - t.Wait) < PoliceR + 1.2)
                        return t;
                }
            return null;
        }

        // ------------------------------------------------------------------ BALL AND CHAIN

        /// <summary>Where the ball is, seen from its kart, age s in: round and round (every screen works it out).</summary>
        public static Vector2 BallOff(double age)
        {
            double a = age / BallTurn * Math.PI * 2.0;
            return new Vector2((float)(Math.Cos(a) * BallAt), (float)(Math.Sin(a) * BallAt));
        }

        void BallTick(KartThing t)
        {
            var o = RacerOf(t.Target);
            if (o == null || o.Kart == null || o.Fin || o.SpinT > 0.0)
            {
                Remove(t, "off");
                return;
            }
            t.Pos = KartPos(o);
            var at = t.Xz + BallOff(t.Age);
            foreach (var x in Racers)
                if (x != o && x.Kart != null && Math.Abs(KartPos(x).Y - t.Pos.Y) < 1.6f && new Vector2(KartPos(x).X, KartPos(x).Z).DistanceTo(at) < BallR && Open(t.Pos, KartPos(x)))
                    Hit(x, 0.9, o, "ball");
            foreach (var x in Things.ToArray())
                if (!x.Gone && (x.Kind == "zombie" || x.Kind == "mine" || x.Kind == "decoy" || x.Kind == "truck") && x.Target != o.Pid && x.Xz.DistanceTo(at) < BallR)
                {
                    if (x.Kind == "zombie" || x.Kind == "truck")
                        Struck(x, o);
                    else if (x.Fuse <= 0.0)
                        x.Fuse = 0.05;
                }
        }

        // ------------------------------------------------------------------ the arms truck

        void TruckTick(double dt)
        {
            if (!Riot || _truckCame || Laps < 2 || Hooks.Count == 0)
                return;
            KartRacer? first = null;
            foreach (var r in Racers)
                if (!r.Fin && r.Kart != null && (first == null || r.Prog > first.Prog))
                    first = r;
            if (first == null || first.Prog < (Laps - 1.5) * T.LapLen)
                return;
            _truckCame = true;
            double s = T.LapOf(new Vector2(KartPos(first).X, KartPos(first).Z)) + TruckLead;
            Put("truck", null, RoadAt(s, 0.0), t =>
            {
                t.S = s;
                t.Uses = TruckLoad;
                t.Since = -9.0;
            });
            Count("truck");
            H.Snd("veh_rattle", RoadAt(s, 0.0), 1.6, 0.8);
        }

        /// <summary>It's iron: a kart bumps off it (as off another kart, KartRace.Bumps), it doesn't drive in at the back and out at the front. A box, a kart's own size added.</summary>
        void TruckSolid(KartThing t)
        {
            var f = Vector3.Normalize(Flat(t.Vel) + new Vector3(0, 0, 1e-4f));
            var side = new Vector3(-f.Z, 0, f.X);
            foreach (var o in Racers)
            {
                if (o.Kart == null || o.Fin)
                    continue;
                var d = KartPos(o) - t.Pos;
                double al = d.Dot(f), la = d.Dot(side), inA = TruckHalfL - Math.Abs(al), inL = TruckHalfW - Math.Abs(la);
                if (inA <= 0.0 || inL <= 0.0 || d.Y > 2.0f || d.Y < -1.0f)
                    continue;
                var n = inA < inL * 1.5 ? f * Math.Sign(al) : side * (la < 0.0 ? -1f : 1f);
                double closing = -(o.Kart.Velocity - t.Vel).Dot(n);
                double imp = Math.Min(Math.Max(closing, 0.0) * 1.1 + Math.Min(inA, inL) * 3.0, Tune.BumpMax);
                o.Kart.Velocity += n * (float)imp;
                if (closing > 1.0 && t.Age - t.Since >= TruckGap)
                    ThingTable["truck"].Touch!(this, t, o);
            }
        }

        /// <summary>Rammed or shot: a weapon falls out of the back (one every half second, eight in all).</summary>
        void Spill(KartThing t)
        {
            if (t.Uses <= 0 || t.Age - t.Since < TruckGap)
                return;
            t.Since = t.Age;
            t.Uses -= 1;
            // (which: each kind in turn, then any of that kind; no draw of the race's random numbers)
            var c = (KartClass)(t.Uses % 4);
            var of = ItemTable.FindAll(d => d.Class == c && d.Rolls == null);
            var it = of[(int)(Luck(t.Id * 31 + t.Uses, (int)(RaceT * 60.0)) * 0.999 * of.Count)];
            var f = Vector3.Normalize(Flat(t.Vel) + new Vector3(0, 0, 1e-4f));
            var side = new Vector3(-f.Z, 0, f.X) * (t.Uses % 3 - 1) * 1.6f;
            var p = t.Pos - f * 3.2f + side;
            Put("loose", null, T.S3(new Vector2(p.X, p.Z), 0.02), l =>
            {
                l.Item = it.Id;
                l.Ammo = it.Ammo[1];
                l.Class = c;
                l.Life = 9.0;
            });
            Count("spilled");
            H.Snd("veh_crash_metal", t.Pos, 1.0, 0.8);
            if (t.Uses <= 0)
                t.Life = Math.Min(t.Life, t.Age + 2.5);   // (empty: it's off)
        }

        /// <summary>Something hit t by hand (a tank's tracks, a ball, a bullet): what it does about it.</summary>
        void Struck(KartThing t, KartRacer? by)
        {
            if (t.Kind == "truck")
                Spill(t);
            else if (t.Kind == "zombie")
            {
                Remove(t, "splat");
                Count("zombies_killed");
            }
            else
                ThingTable[t.Kind].Blasted?.Invoke(this, t);
        }

        // ------------------------------------------------------------------ all of it, a tick

        void RiotTick(double dt)
        {
            foreach (var r in Racers)
            {
                TankTick(r, dt);
                r.ClungT = Math.Max(0.0, r.ClungT - dt);
                if (r.C.Drift)
                {
                    if (_drifting.Add(r.Pid))
                        ShakeOff(r);
                }
                else
                    _drifting.Remove(r.Pid);
            }
            TruckTick(dt);
        }

        static IEnumerable<KartThingDef> RiotRows()
        {
            yield return new KartThingDef
            {
                Kind = "zombie", R = 1.3, Life = ZombieLife, OwnerSafe = 3.0, Arm = 0.3, Shootable = true, Stops = true, Capped = false, Steers = true,
                Tick = (g, t, dt) => g.ZombieTick(t, dt), Touch = (g, t, o) => g.Grab(t, o),
                Blasted = (g, t) => g.Struck(t, null), Blow = (g, t) => g.Struck(t, null),
            };
            yield return new KartThingDef
            {
                Kind = "police", R = PoliceR, Life = PoliceLife, OwnerSafe = 99.0, Arm = PoliceArm, Junk = false, Danger = false, Steers = true,
                Tick = (g, t, dt) =>
                {
                    g.DriveThing(t, PoliceV, g.PoliceLane(t), dt);
                    foreach (var x in g.Things)
                        if (!x.Gone && ThingTable[x.Kind].Stops && x.Target == 0 && Flat(x.Pos - t.Pos).LengthGd() < 2.0 && Math.Abs(x.Pos.Y - t.Pos.Y) < 1.5f)
                        {
                            if (x.Kind == "zombie")
                            {
                                g.Struck(x, g.RacerOf(t.Owner));
                                return;
                            }
                            g.Count("police_wrecked");   // (a mine, a safe: the end of the pursuit)
                            g.Bang(t, 3.0, 1.1, "police");
                            return;
                        }
                },
                Touch = (g, t, o) => g.Hit(o, 1.1, g.RacerOf(t.Owner), "police"),
            };
            // (she can't be shot, stopped or run into; LilithTick drives her)
            yield return new KartThingDef { Kind = "lilith", R = 0.0, Life = 90.0, OwnerSafe = 99.0, Arm = 99.0, Junk = false, Danger = false, Capped = false, Steers = true };
            yield return new KartThingDef { Kind = "ball", R = 0.5, Life = BallT, Danger = false, Capped = false, Tick = (g, t, dt) => g.BallTick(t) };
            yield return new KartThingDef
            {
                Kind = "truck", R = TruckR, Life = TruckLife, Junk = false, Danger = false, Shootable = true, Stops = true, Steers = true, High = 2.2,
                // (it slows for whoever's after it: with the leader wrecked behind it, it was gone before anyone came)
                Tick = (g, t, dt) =>
                {
                    g.DriveThing(t, g.Racers.Exists(o => o.Kart != null && !o.Fin && Flat(KartPos(o) - t.Pos).LengthGd() < 25.0) ? TruckV : TruckWaits, 0.0, dt);
                    g.TruckSolid(t);
                },
                Touch = (g, t, o) =>
                {
                    if (t.Age - t.Since >= TruckGap)
                        g.Slow(o, 0.5, 0.8);
                    g.Spill(t);
                },
                Blasted = (g, t) => g.Spill(t),
                Blow = (g, t) => g.Spill(t),
            };
        }
    }
}
