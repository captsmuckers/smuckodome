using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// Wave 2 of the items (2026-12-21): what hunts you or falls on you. Clingy's missile, the gunship and the bombs it drops, the
    /// falling safe, the sticky bomb; the thief's revolver, the rear flamethrower, the smoke. Each gives warning in the world
    /// long enough to do something about it: a missile never hits before <see cref="MissileArm"/> s, a circle on the road shows
    /// <see cref="ShipWarn"/> s or more before anything lands in it and never lies on a kart, the bomb ticks for
    /// <see cref="StickyFuse"/> s. Under a roof (<see cref="Roofed"/>) nothing falls on you.
    /// </summary>
    public partial class KartRace
    {
        public const double MissileV = 30.0, MissileTurn = 150.0, MissileHome = 12.0, MissileCommit = 7.0, MissileLast = 80.0, MissileArm = 1.5, MissileLife = 8.0, MissileY = 1.25;
        public const double ShipFlyIn = 3.0, ShipGap = 1.6, ShipWarn = 1.2, ShipR = 2.2, ShipWaits = 22.0, ShipHides = 3.0, ShipCooldown = 25.0, ShipFrom = 20.0, ShipLastM = 60.0, ShipUp = 10.0;
        public const int ShipBombs = 3, SmokeMax = 6;
        public const double SafeWarn = 1.3, SafeR = 1.8, SafeLife = 8.0, SafeReach = 80.0, SafeOpenR = 5.0;
        public const double StickyFuse = 6.0, StickyReach = 25.0, StickyLock = 0.7;
        public const double RevolverRange = 22.0, RevolverCone = 5.0;
        public const double FlameRange = 7.0, FlameCone = 16.0, FlameWarm = 0.25, FlameDrop = 0.4;
        public const double SmokeR = 3.4, SmokeLife = 6.0;

        double _sinceShip = 1e9;

        /// <summary>Someone took someone's weapon (thief, victim, the item): the looks.</summary>
        public Action<KartRacer, KartRacer, string>? Stole;

        // ------------------------------------------------------------------ roofs

        /// <summary>Is there something over the road at p? By the track's own data, or anything solid overhead.</summary>
        public bool Roofed(Vector3 p)
            => T.RoofOver(new Vector2(p.X, p.Z)) || H.Ray(p + Vector3.UnitY * 1.5f, p + Vector3.UnitY * 24f) < 1.0;

        // ------------------------------------------------------------------ who

        /// <summary>The kart one place ahead of r that's still racing, or null.</summary>
        public KartRacer? NextAhead(KartRacer r)
        {
            KartRacer? best = null;
            foreach (var o in Racers)
                if (o != r && !o.Fin && o.Kart != null && o.Rank < r.Rank && (best == null || o.Rank > best.Rank))
                    best = o;
            return best;
        }

        /// <summary>Whom the gunship hunts: first place, whoever that is now (its caller is spared: then second).</summary>
        public KartRacer? TopDog(int caller)
        {
            KartRacer? best = null;
            foreach (var o in Racers)
                if (o.Pid != caller && !o.Fin && o.Kart != null && (best == null || o.Rank < best.Rank))
                    best = o;
            return best;
        }

        /// <summary>May a gunship come now? One at a time, a while between two, not at the start, not in the last metres.</summary>
        public bool ShipOk(int caller = 0)
        {
            if (LilithOnTrack || RaceT < ShipFrom || _sinceShip < ShipCooldown || Things.Exists(t => t.Kind == "gunship"))
                return false;
            return TopDog(caller) is { } o && !NearlyHome(o);
        }

        bool NearlyHome(KartRacer o) => o.Prog > Laps * T.LapLen - ShipLastM;

        /// <summary>The missile that's after r, or null; and how long it has (s) at this rate.</summary>
        public (KartThing? M, double T) MissileOn(KartRacer r)
        {
            foreach (var t in Things)
                if (t.Kind == "missile" && t.Target == r.Pid && !t.Lost)
                {
                    double close = Math.Max(4.0, MissileV - Flat(r.Kart!.Velocity).LengthGd());
                    return (t, Math.Max(MissileArm - t.Age, Flat(t.Pos - KartPos(r)).LengthGd() / close));
                }
            return (null, 99.0);
        }

        /// <summary>The bomb stuck on r, or null.</summary>
        public KartThing? BombOn(KartRacer r) => Things.Find(t => t.Kind == "sticky" && t.Target == r.Pid);

        /// <summary>Is the way from a to b through smoke? (nobody aims through it)</summary>
        bool Smoked(Vector3 a, Vector3 b)
        {
            foreach (var t in Things)
                if (t.Kind == "smoke" && t.Age > 0.3 && Math.Abs(t.Pos.Y - a.Y) < 4f
                    && KartTrack.Seg(t.Xz, new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)).D < t.R * 0.7)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------ using them

        /// <summary>CLINGY: off after the kart one place ahead. (First place has nobody to send it after: it just follows the road.)</summary>
        void ClingyUse(KartRacer r)
        {
            var o = NextAhead(r);
            var f = Fwd(r);
            Put("missile", r, KartPos(r) + new Vector3(f.X, 0f, f.Y) * 1.4f + Vector3.UnitY * 0.9f, t =>
            {
                t.Target = o?.Pid ?? 0;
                t.Lost = o == null;
                t.Vel = new Vector3(f.X, 0f, f.Y) * (float)MissileV;
                t.S = T.LapOf(new Vector2(KartPos(r).X, KartPos(r).Z)) + 6.0;
            });
        }

        void ShipUse(KartRacer r)
        {
            var o = TopDog(r.Pid);
            if (o == null)
                return;
            var from = RoadAt(T.LapOf(new Vector2(KartPos(o).X, KartPos(o).Z)) - 70.0, 0.0);
            Put("gunship", r, from + Vector3.UnitY * 20f, t =>
            {
                t.Target = o.Pid;
                t.Uses = ShipBombs;
                t.Since = ShipFlyIn;
            });
        }

        /// <summary>Where o will be in t s if it carries on along the road: at least 5 m off, so a circle never lies on a kart.</summary>
        Vector3 Lead(KartRacer o, double t)
            => AlongRoad(o, Math.Max(5.0, Flat(o.Kart!.Velocity).LengthGd() * t));

        KartRacer? SafeTarget(KartRacer r)
            => NextAhead(r) is { } o && o.Prog - r.Prog < SafeReach ? o : null;

        /// <summary>HEAVY SAVINGS: over the next kart ahead; with nobody in reach it lands right behind you instead.</summary>
        void SafeUse(KartRacer r)
        {
            var at = SafeTarget(r) is { } o ? Lead(o, SafeWarn) : AlongRoad(r, -7.0);
            Put("safedrop", r, at);
        }

        bool SafeCan(KartRacer r) => !Roofed(SafeTarget(r) is { } o ? Lead(o, SafeWarn) : AlongRoad(r, -7.0));

        KartRacer? StickyTarget(KartRacer r)
        {
            KartRacer? best = null;
            double bd = StickyReach;
            foreach (var o in Racers)
            {
                if (o == r || o.Fin || o.Kart == null || BombOn(o) != null || !InCone(r, KartPos(o), 1, StickyReach, 50.0))
                    continue;
                double d = Flat(KartPos(o) - KartPos(r)).LengthGd();
                if (d < bd && Clear(r, KartPos(o)))
                {
                    bd = d;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>PASS IT ON: onto the nearest kart ahead; with none there it's a mine behind you.</summary>
        void StickyUse(KartRacer r, bool back)
        {
            var o = back ? null : StickyTarget(r);
            if (o == null)
            {
                Put("mine", r, GroundBy(r, -2.4), t => t.Item = "sticky");
                return;
            }
            Put("sticky", r, KartPos(o), t =>
            {
                t.Target = o.Pid;
                t.From = KartPos(r) + Vector3.UnitY;
            });
            Count("stuck");
        }

        /// <summary>Two karts touched: the bomb goes over (0.7 s before it can go again; never onto one already home or with its own).</summary>
        void PassBomb(KartRacer a, KartRacer b)
        {
            if (Things.Count == 0 || State != "race")
                return;
            var t = BombOn(a);
            var (from, to) = (a, b);
            if (t == null)
                (t, from, to) = (BombOn(b), b, a);
            if (t == null || to.Fin || BombOn(to) != null || t.Age - t.Since < StickyLock)
                return;
            t.Target = to.Pid;
            t.Owner = from.Pid;   // (whoever got rid of it did it)
            t.Since = t.Age;
            t.Pos = KartPos(to);
            Count("passed");
            H.Snd("clink", t.Pos, 1.2, 0.8);
            ThingTurned?.Invoke(t);
        }

        /// <summary>STICK-UP: the nearest kart in the sights hands over its front weapon; with nothing in hand it's slowed.</summary>
        void RevolverUse(KartRacer r, bool back)
        {
            int dir = back ? -1 : 1;
            ShootThings(r, p => InCone(r, p, dir, RevolverRange, 3.0));
            var o = InSights(r, dir, RevolverRange, RevolverCone);
            if (o == null || Safe(o) || o.Tough || ShieldPop(o))
                return;
            r.Hits++;
            var s = o.Slots[0];
            if (!s.Ready || s.Ammo <= 0)
            {
                Slow(o, 1.0, 0.8);
                Count("hit_revolver");
                return;
            }
            var (id, ammo, c) = (s.Id, s.Ammo, s.Class);
            Shift(o);
            Count("stolen");
            H.Snd("steal", KartPos(o), 1.1, 1.0);
            Stole?.Invoke(r, o, id);
            if (!Give(r, id, ammo))   // (hands full: it lies there)
                Put("loose", o, T.S3(new Vector2(KartPos(o).X, KartPos(o).Z), 0.02), t => { t.Item = id; t.Ammo = ammo; t.Class = c; });
        }

        /// <summary>HEARTBURN: the pilot light, then flame out the back: whoever's in it spins, and the road burns where it was.</summary>
        void FlameTick(KartRacer r, double dt)
        {
            double was = r.FlameT;
            r.FlameT += dt;
            if (r.FlameT < FlameWarm)
                return;
            ShootThings(r, p => InCone(r, p, -1, FlameRange, FlameCone));
            foreach (var o in Racers)
                if (o != r && o.Kart != null && InCone(r, KartPos(o), -1, FlameRange, FlameCone) && Clear(r, KartPos(o)))
                    Hit(o, 0.7, r, "flamer");
            foreach (var t in Things)
                if (t.Kind == "oil" && t.Fuse <= 0.0 && InCone(r, t.Pos, -1, FlameRange, FlameCone))
                    t.Fuse = ChainT;
            if ((int)((was - FlameWarm) / FlameDrop + 1.0) != (int)((r.FlameT - FlameWarm) / FlameDrop + 1.0))
                Put("fire", r, GroundBy(r, -3.4), t => { t.R = 1.2; t.Life = 2.0; });
        }

        void SmokeUse(KartRacer r)
        {
            var all = Things.FindAll(t => t.Kind == "smoke");
            if (all.Count >= SmokeMax)
                Remove(all[0], "fade");
            Put("smoke", r, AlongRoad(r, -4.0));
        }

        // ------------------------------------------------------------------ the CPUs

        /// <summary>A kart behind r has its revolver on it: use it or lose it.</summary>
        bool Robbed(KartRacer r)
        {
            foreach (var o in Racers)
                if (o != r && o.Item == "revolver" && o.Kart != null && InCone(r, KartPos(o), -1, RevolverRange, 12.0))
                    return true;
            return false;
        }

        /// <summary>The flames of the kart ahead of r, if it's about to drive into them: that kart.</summary>
        KartRacer? FlamesAhead(KartRacer r)
        {
            foreach (var o in Racers)
                if (o != r && o.Firing && o.Item == "flamer" && o.Kart != null && InCone(r, KartPos(o), 1, FlameRange + 5.0, 20.0))
                    return o;
            return null;
        }

        // ------------------------------------------------------------------ what they leave in the world

        /// <summary>The missile: round the course after a carrot, then at its target. It flies over everyone else.</summary>
        void MissileTick(KartThing t, double dt)
        {
            var o = t.Lost ? null : RacerOf(t.Target);
            if (!t.Lost && (o == null || o.Kart == null || o.Fin || o.Tough && t.Age > 4.0))
                Lose(t);
            foreach (var s in Things)
                if (!t.Lost && s.Kind == "smoke" && s.Age > 0.3 && Flat(s.Pos - t.Pos).LengthGd() < s.R + 0.5 && Math.Abs(s.Pos.Y - t.Pos.Y) < 4f)
                {
                    Lose(t);
                    Count("smoked");
                }
            if (t.Lost)
                o = null;
            var from = t.Pos;
            var p = t.Xz;
            var v = new Vector2(t.Vel.X, t.Vel.Z);
            var dir = v.LengthGd() > 0.1 ? v.Normalized() : new Vector2(0, -1);
            double turn = 260.0, y = T.SurfaceH(p) + MissileY, speed = MissileV;
            Vector2 aim;
            var to = o != null ? new Vector2(KartPos(o).X, KartPos(o).Z) - p : Vector2.Zero;
            double d = to.LengthGd();
            bool see = o != null && Math.Abs(KartPos(o).Y - t.Pos.Y) < 4f && H.Ray(t.Pos, KartPos(o) + Vector3.UnitY * 0.5f) >= 1.0;
            // (off the main road, on a shortcut: straight at it as soon as it's in the open)
            bool home = see && (d < MissileHome || (d < 40.0 && T.RoadDist(new Vector2(KartPos(o!).X, KartPos(o!).Z)).D > T.W * 0.5 + 1.0));
            if (home)
            {
                aim = to;
                turn = d < MissileCommit && t.Age > MissileArm ? MissileLast : MissileTurn;   // (at the very end it can hardly turn: that is when to swerve)
                if (t.Wait <= 0.0)
                    t.Wait = t.Age;   // (when it started)
                y = KartPos(o!).Y + 0.35;
                if (t.Age < MissileArm)
                    speed = Math.Min(speed, d < 8.0 ? Flat(o!.Kart!.Velocity).LengthGd() : MissileV);   // (it hangs there: time to do something)
                else if (dir.Dot(to) < 0.0 && d > 2.0)
                {
                    Lose(t);   // (it swerved: past it, and gone)
                    Count("dodged");
                }
            }
            else
            {
                for (int k = 0; k < 40 && Flat(RoadAt(t.S, 0.0) - from).LengthGd() < 7.0; k++)
                    t.S += 1.0;
                var c = RoadAt(t.S, 0.0);
                aim = new Vector2(c.X, c.Z) - p;
            }
            double a = GdMath.Clamp(dir.AngleTo(aim.Normalized()), -GdMath.DegToRad(turn) * dt, GdMath.DegToRad(turn) * dt);
            if (t.Lost && t.Wait > 0.0)
                a = 0.0;
            var nd = new Vector2((float)(dir.X * Math.Cos(a) - dir.Y * Math.Sin(a)), (float)(dir.X * Math.Sin(a) + dir.Y * Math.Cos(a)));
            double vy = GdMath.Clamp((y - t.Pos.Y) * 8.0, -9.0, 9.0);
            t.Vel = new Vector3(nd.X * (float)speed, (float)vy, nd.Y * (float)speed);
            t.Pos += t.Vel * (float)dt;
            if (home || t.Lost)
            {
                double hit = H.Ray(from, t.Pos);
                if (hit < 1.0)
                {
                    t.Pos = Vector3.Lerp(from, t.Pos, (float)hit);
                    MissileBang(t);
                    return;
                }
            }
            foreach (var s in Things)
                if (!s.Gone && ThingTable[s.Kind].Stops && t.Age > 0.4 && Flat(s.Pos - t.Pos).LengthGd() < 1.5 && Math.Abs(s.Pos.Y - t.Pos.Y) < 2.5f)
                {
                    Count("missile_trapped");
                    MissileBang(t);
                    return;
                }
            if (o != null && t.Age >= MissileArm && Flat(KartPos(o) - t.Pos).LengthGd() < t.R && Math.Abs(KartPos(o).Y - t.Pos.Y) < 1.8f)
                MissileBang(t);
        }

        /// <summary>It doesn't know where they went: straight on (or down the road), and it burns out.</summary>
        void Lose(KartThing t)
        {
            t.Lost = true;
            t.Life = Math.Min(t.Life, t.Age + 1.4);
            ThingTurned?.Invoke(t);
        }

        void MissileBang(KartThing t)
        {
            Remove(t, "blast");
            Blast(t.Pos - Vector3.UnitY * 0.5f, 2.6, 1.1, t.Owner, "clingy", t.Owner);
        }

        /// <summary>The gunship: over the leader (whoever that is by now); a bomb on the road in front of them every so often, when there's
        /// open sky over the spot.</summary>
        /// <summary>The one it's after already if they're still in the open, else the best placed who is; never its caller.</summary>
        KartRacer? InTheOpen(KartThing t)
        {
            KartRacer? best = null;
            foreach (var x in Racers)
            {
                if (x.Pid == t.Owner || x.Fin || x.Kart == null || NearlyHome(x) || Roofed(KartPos(x)) || Roofed(Lead(x, ShipWarn)))
                    continue;
                if (x.Pid == t.Target)
                    return x;
                if (best == null || x.Prog > best.Prog)
                    best = x;
            }
            return best;
        }

        void ShipTick(KartThing t, double dt)
        {
            var o = TopDog(t.Owner);
            t.Hid = o != null && (Roofed(KartPos(o)) || Roofed(Lead(o, ShipWarn))) ? t.Hid + dt : 0.0;
            if (t.Hid > ShipHides)   // (first place went to ground: whoever's best placed in the open pays for it)
                o = InTheOpen(t) ?? o;
            if (o != null && o.Pid != t.Target && t.Uses > 0)
            {
                t.Target = o.Pid;
                ThingTurned?.Invoke(t);
            }
            bool leaving = o == null || t.Uses <= 0;
            var f = o != null ? Fwd(o) : new Vector2(0, -1);
            var want = leaving ? t.Pos + new Vector3(f.X * 20f, 14f, f.Y * 20f) : KartPos(o!) + new Vector3(f.X, 0f, f.Y) * 3.5f + Vector3.UnitY * (float)ShipUp;
            if (!leaving && Roofed(KartPos(o!)))
                want.Y += 14f;   // (over the roof)
            var v = (want - t.Pos) * 2.2f;
            if (o != null && !leaving)
                v += Flat(o.Kart!.Velocity);
            double most = t.Age < ShipFlyIn ? 63.0 : 47.0;
            if (v.Length() > most)
                v = Vector3.Normalize(v) * (float)most;
            t.Vel = Vector3.Lerp(t.Vel, v, (float)Math.Min(1.0, dt * 5.0));
            t.Pos += t.Vel * (float)dt;
            if (leaving)
            {
                if (t.Wait >= 0.0)
                {
                    t.Wait = -1.0;
                    t.Life = t.Age + 2.5;
                }
                return;
            }
            if (t.Age < t.Since)
                return;
            var at = Lead(o!, ShipWarn);
            if (NearlyHome(o!) || Roofed(at) || Roofed(KartPos(o!)))
            {
                t.Wait += dt;
                if (t.Wait > ShipWaits)
                    t.Uses = 0;
                return;
            }
            t.Since = t.Age + ShipGap;
            t.Uses -= 1;
            Put("strike", RacerOf(t.Owner), at);
            Count("strikes");
        }

        static IEnumerable<KartThingDef> HunterRows()
        {
            yield return new KartThingDef
            {
                Kind = "missile", R = 1.6, Life = MissileLife, Danger = false, Capped = false, Steers = true,
                Tick = (g, t, dt) => g.MissileTick(t, dt), End = (g, t) => g.MissileBang(t),
            };
            yield return new KartThingDef { Kind = "gunship", Life = 50.0, Junk = false, Danger = false, Steers = true, Tick = (g, t, dt) => g.ShipTick(t, dt),
                End = (g, t) => { g._sinceShip = 0.0; g.Remove(t, "fade"); } };
            // a circle on the road, and what lands in it
            yield return new KartThingDef
            {
                Kind = "strike", R = ShipR, Life = ShipWarn, Junk = false,
                End = (g, t) =>
                {
                    g.Remove(t, "blast");
                    g.Blast(t.Pos, t.R, 1.2, t.Owner, "gunship", t.Owner);
                },
            };
            yield return new KartThingDef
            {
                Kind = "safedrop", R = SafeR, Life = SafeWarn, Junk = false,
                End = (g, t) =>
                {
                    g.Remove(t, "land");
                    g.H.Snd("impact_heavy", t.Pos, 1.6, 0.6);
                    g.H.Snd("veh_crash_metal", t.Pos, 1.4, 0.6);
                    g.H.Fx("poof", t.Pos + Vector3.UnitY * 0.3f, 1.6);
                    foreach (var o in g.Racers)
                        if (o.Kart != null && Flat(KartPos(o) - t.Pos).LengthGd() < t.R && Math.Abs(KartPos(o).Y - t.Pos.Y) < 2.5f)
                            g.Hit(o, 1.2, g.RacerOf(t.Owner), "safe");
                    foreach (var o in g.Things.ToArray())   // (it squashes whatever lay there)
                        if (!o.Gone && ThingTable[o.Kind].Stops && Flat(o.Pos - t.Pos).LengthGd() < t.R)
                            ThingTable[o.Kind].Blasted?.Invoke(g, o);
                    g.Put("safe", g.RacerOf(t.Owner), t.Pos);
                },
            };
            yield return new KartThingDef
            {
                Kind = "safe", R = 1.7, Life = SafeLife, Junk = false, Stops = true, Arm = 0.2,
                Touch = (g, t, o) => g.Hit(o, 0.9, g.RacerOf(t.Owner), "safe"),
                Blasted = (g, t) =>
                {
                    if (t.Fuse <= 0.0)
                        t.Fuse = 0.05;
                },
                Blow = (g, t) =>
                {
                    g.Remove(t, "open");
                    g.Count("safe_open");
                    g.H.Snd("slot_coins", t.Pos, 1.4, 1.0);
                    foreach (var o in g.Racers)
                        if (o.Kart != null && !o.Fin && o.SpinT <= 0.0 && Flat(KartPos(o) - t.Pos).LengthGd() < SafeOpenR)
                            g.Boost(o, 1.0, 1.0, 1.3);
                },
            };
            yield return new KartThingDef
            {
                Kind = "sticky", R = 1.0, Life = StickyFuse, Danger = false, Capped = false,
                Tick = (g, t, dt) =>
                {
                    var o = g.RacerOf(t.Target);
                    if (o == null || o.Kart == null || o.Fin)
                        g.Remove(t, "fade");
                    else
                        t.Pos = KartPos(o);
                },
                End = (g, t) =>
                {
                    g.Remove(t, "blast");
                    g.Blast(t.Pos, BlastR, 1.2, t.Owner, "sticky");
                },
            };
            yield return new KartThingDef { Kind = "smoke", R = SmokeR, Life = SmokeLife, Danger = false, Capped = false };
        }
    }
}
