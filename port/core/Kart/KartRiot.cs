using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// The three big ones (2026-12-21; in the race since 2026-12-22): BIGGER PROBLEM (the kart is a small tank for six seconds), SNITCH (a police car up the
    /// track, through everyone in its lane), BALL AND CHAIN. Never more than one of them in a race at a time, and a rest after each: the owner
    /// once found a track had far too much going on. The rules on being hit are the same as ever.
    /// (Zombies that hung on and a truck full of weapons were here too; the owner dropped both. In git: before "Kart: zombies and the arms truck are out".)
    /// </summary>
    public partial class KartRace
    {
        public const double TankTime = 6.0, TankTop = 1.2, TankSteer = 0.8, TankL = 1.95, TankW = 1.8;
        /// <summary>How big it's drawn, of the 3.1 m its shape is made at (TankL and TankW go with it).</summary>
        public const float TankSize = 0.67f;
        public const double PoliceV = 33.0, PoliceFrom = 62.0, PoliceLife = 9.0, PoliceArm = 1.5, PoliceR = 1.7, PoliceRound = 3.8;
        public const double BallT = 5.0, BallAt = 2.8, BallTurn = 0.9, BallR = 1.6;
        /// <summary>None of the three before this (s into the race), nor for this long after the last one was seen or held.</summary>
        public const double BigFrom = 20.0, BigRest = 18.0;

        double _bigSeen = -99.0;

        /// <summary>One of the three is at it now.</summary>
        public bool BigOut => Things.Exists(t => t.Kind == "police" || t.Kind == "ball") || Racers.Exists(o => o.TankT > 0.0);

        /// <summary>Somebody holds one, or one lies in the road.</summary>
        bool BigHeld => Racers.Exists(o => Array.Exists(o.Slots, a => a.Id != "" && Items[a.Id].Big)) || Things.Exists(t => t.Kind == "loose" && Items[t.Item].Big);

        /// <summary>May a hook give one now?</summary>
        public bool BigOk() => RaceT > BigFrom && RaceT - _bigSeen > BigRest && !BigOut && !BigHeld;

        /// <summary>No wall between two spots on the road (knee high).</summary>
        bool Open(Vector3 a, Vector3 b) => H.Ray(a + Vector3.UnitY * 0.6f, b + Vector3.UnitY * 0.6f) > 0.99;

        // ------------------------------------------------------------------ BIGGER PROBLEM

        /// <summary>May someone turn into a tank now?</summary>
        public bool TankCan(KartRacer r) => r.TankT > 0.0 || !LilithOnTrack && !BigOut;

        /// <summary>The first press makes the tank; the next three are its shells.</summary>
        void TankUse(KartRacer r, bool back)
        {
            if (r.TankT <= 0.0)
            {
                r.TankT = TankTime;
                r.SlowT = r.ShredT = r.HeatT = r.SlickT = 0.0;
                Count("tanks");
                H.Snd("truck_start", KartPos(r), 1.1, 0.9);
                return;
            }
            var f = Fwd(r) * (back ? -1f : 1f);
            Put("rocket", r, KartPos(r) + new Vector3(f.X, 0.3f, f.Y) * 1.7f, t =>
            {
                t.Vel = new Vector3(f.X, 0f, f.Y) * (float)RocketV;
                t.Item = "tank";
            });
        }

        /// <summary>Is p under the tank, or up against it? A box the way it points: what's drawn (2.1 m long, 1.4 wide), and half a kart round it.</summary>
        public static bool UnderTank(KartRacer tank, Vector3 p)
        {
            var f = Fwd(tank);
            var d = p - KartPos(tank);
            return Math.Abs(d.X * f.X + d.Z * f.Y) < TankL && Math.Abs(d.Z * f.X - d.X * f.Y) < TankW && Math.Abs(d.Y) < 1.6f;
        }

        /// <summary>It flattens whoever and whatever it drives over; its time up, what's left of its shells goes with it.</summary>
        void TankTick(KartRacer r, double dt)
        {
            if (r.TankT <= 0.0)
                return;
            r.TankT = Math.Max(0.0, r.TankT - dt);
            foreach (var o in Racers)
                if (o != r && o.Kart != null && UnderTank(r, KartPos(o)) && Open(KartPos(r), KartPos(o)))
                    Hit(o, 1.0, r, "tank");
            foreach (var t in Things.ToArray())
                if (!t.Gone && t.Kind == "safe" && UnderTank(r, t.Pos))
                    ThingTable[t.Kind].Blasted?.Invoke(this, t);
            if (r.TankT <= 0.0 && r.Slots[0].Id == "tank" && r.Slots[0].Ammo < Items["tank"].Ammo[0])
                Shift(r);
        }

        // ------------------------------------------------------------------ SNITCH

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
                if (!x.Gone && (x.Kind == "mine" || x.Kind == "decoy") && x.Fuse <= 0.0 && x.Xz.DistanceTo(at) < BallR)
                    x.Fuse = 0.05;
        }

        // ------------------------------------------------------------------ all of it, a tick

        void RiotTick(double dt)
        {
            foreach (var r in Racers)
                TankTick(r, dt);
            if (BigOut || BigHeld)
                _bigSeen = RaceT;
        }

        static IEnumerable<KartThingDef> RiotRows()
        {
            yield return new KartThingDef
            {
                Kind = "police", R = PoliceR, Life = PoliceLife, OwnerSafe = 99.0, Arm = PoliceArm, Junk = false, Danger = false, Steers = true,
                Tick = (g, t, dt) =>
                {
                    g.DriveThing(t, PoliceV, g.PoliceLane(t), dt);
                    foreach (var x in g.Things)
                        if (!x.Gone && ThingTable[x.Kind].Stops && x.Target == 0 && Flat(x.Pos - t.Pos).LengthGd() < 2.0 && Math.Abs(x.Pos.Y - t.Pos.Y) < 1.5f)
                        {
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
        }
    }
}
