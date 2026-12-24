using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>Something an item left in the world: a rocket, a bottle in the air, a puddle, a mine, a loose weapon. What it is and
    /// does is its <see cref="KartThingDef"/>; every peer draws it from these fields and its age (no snapshots).</summary>
    public sealed class KartThing
    {
        public int Id, Owner, Uses;
        /// <summary>Whom it hunts, or who carries it (a pid; 0 = nobody).</summary>
        public int Target;
        /// <summary>The server's own: how far round the lap it's making for, when it last changed hands or state, how long it's waited.</summary>
        public double S, Since, Wait;
        /// <summary>The gunship: how long first place has been under a roof.</summary>
        public double Hid;
        /// <summary>A car's own up and down (m/s): over a lip it flies, it doesn't drop through what it came off.</summary>
        public double Rise;
        /// <summary>A client: how long since the server last said where it is (s).</summary>
        public double Unheard;
        public bool Lost;
        public string Kind = "";
        public Vector3 Pos, Vel;
        /// <summary>A thrown one: where from and where to.</summary>
        public Vector3 From, To;
        public double Age, Life, R;
        /// <summary>&gt; 0: it goes off (or catches fire) in this many seconds.</summary>
        public double Fuse;
        /// <summary>A loose weapon: which, and what's left in it.</summary>
        public string Item = "";
        public int Ammo;
        public KartClass Class;
        public bool Gone;
        public Vector2 Xz => new Vector2(Pos.X, Pos.Z);
        public KartThing Copy() => (KartThing)MemberwiseClone();
    }

    /// <summary>One kind of thing: a row of <see cref="KartRace.ThingTable"/>.</summary>
    public sealed class KartThingDef
    {
        public string Kind = "";
        /// <summary>Its reach (m), how long it lasts, how long its owner is safe from it, how long until it works at all.</summary>
        public double R, Life, OwnerSafe, Arm;
        /// <summary>The speaker blows it away; it counts toward <see cref="KartRace.TrapMax"/>.</summary>
        public bool Junk = true;
        /// <summary>The CPUs steer round it.</summary>
        public bool Danger = true;
        /// <summary>Guns set it off from afar.</summary>
        public bool Shootable;
        /// <summary>A rocket or a missile bursts on it.</summary>
        public bool Stops;
        /// <summary>Makes room when there are too many.</summary>
        public bool Capped = true;
        /// <summary>It steers itself: the server sends where it is as it goes (the mode's KartThingMoveMsg).</summary>
        public bool Steers;
        /// <summary>Its touch reaches this far up and down.</summary>
        public double High = 1.6;
        public Action<KartRace, KartThing, KartRacer>? Touch;
        public Action<KartRace, KartThing, double>? Tick;
        /// <summary>A blast reached it.</summary>
        public Action<KartRace, KartThing>? Blasted;
        /// <summary>Its fuse ran out.</summary>
        public Action<KartRace, KartThing>? Blow;
        /// <summary>Its life ran out (null: it just goes).</summary>
        public Action<KartRace, KartThing>? End;
    }

    public partial class KartRace
    {
        public const int TrapMax = 40, LooseMax = 12;
        public const double RocketV = 46.5, RocketY = 0.6, BottleT = 0.6, BottleH = 2.6;
        public const double BlastR = 3.0, LooseLife = 6.0, LooseLock = 1.5;
        /// <summary>A blast's fire runs on after this long: a row of puddles or mines goes up one after the other.</summary>
        public const double ChainT = 0.14;

        public readonly List<KartThing> Things = new List<KartThing>();
        int _thingId;
        /// <summary>One was made / is gone (how: "fade", "taken", "blast", "burn", "blown").</summary>
        public Action<KartThing>? ThingNew;
        /// <summary>It has someone else now, or lost them: tell everyone (as if it were new).</summary>
        public Action<KartThing>? ThingTurned;
        public Action<KartThing, string>? ThingGone;

        public static readonly GdDict<string, KartThingDef> ThingTable = MakeThings();

        static GdDict<string, KartThingDef> MakeThings()
        {
            var d = new GdDict<string, KartThingDef>();
            foreach (var t in ThingRows())
                d[t.Kind] = t;
            foreach (var t in HunterRows())   // (KartHunters.cs)
                d[t.Kind] = t;
            foreach (var t in RiotRows())   // (KartRiot.cs)
                d[t.Kind] = t;
            return d;
        }

        /// <summary>A new thing of this kind; set anything else in with.</summary>
        public KartThing Put(string kind, KartRacer? owner, Vector3 pos, Action<KartThing>? with = null)
        {
            var def = ThingTable[kind];
            var t = new KartThing { Id = ++_thingId, Kind = kind, Owner = owner?.Pid ?? 0, Pos = pos, From = pos, To = pos, Life = def.Life, R = def.R };
            with?.Invoke(t);
            bool loose = kind == "loose";
            int n = 0;
            foreach (var o in Things)
                if (!o.Gone && (loose ? o.Kind == "loose" : ThingTable[o.Kind].Junk && ThingTable[o.Kind].Capped))
                    n++;
            if (n >= (loose ? LooseMax : TrapMax))   // (the oldest makes room)
                foreach (var o in Things)
                    if (!o.Gone && (loose ? o.Kind == "loose" : ThingTable[o.Kind].Junk && ThingTable[o.Kind].Capped))
                    {
                        Remove(o, "fade");
                        break;
                    }
            Things.Add(t);
            ThingNew?.Invoke(t);
            return t;
        }

        public void Remove(KartThing t, string how)
        {
            if (t.Gone)
                return;
            t.Gone = true;
            Things.Remove(t);
            ThingGone?.Invoke(t, how);
        }

        /// <summary>The race is over: nothing flies, burns or lies about any more, on nobody's screen. (The rules stand still from now on; a joined player's rockets flew on
        /// through the results while the host's hung in the air.)</summary>
        public void ClearThings()
        {
            foreach (var t in Things.ToArray())
                Remove(t, "fade");
        }

        /// <summary>The ground beside a kart, along m ahead of it (behind: less than 0).</summary>
        Vector3 GroundBy(KartRacer r, double along)
        {
            var p = new Vector2(KartPos(r).X, KartPos(r).Z) + Fwd(r) * (float)along;
            return T.S3(p, 0.02);
        }

        static Vector2 Fwd(KartRacer r) => new Vector2(-r.Kart!.BasisZ.X, -r.Kart.BasisZ.Z).Normalized();

        /// <summary>The spot dist m further round the course from r (or back), as far from the middle as r is now: a throw follows
        /// the road. Off the main road: straight ahead.</summary>
        public Vector3 AlongRoad(KartRacer r, double dist)
        {
            var p = new Vector2(KartPos(r).X, KartPos(r).Z);
            var rd = T.RoadDist(p);
            if (rd.D > T.W * 0.5 + 1.0)
                return GroundBy(r, dist);
            int n = T.Wp.Count, i = rd.I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % n];
            var d = (b - a).Normalized();
            double lat = GdMath.Clamp((p - a).Dot(new Vector2(-d.Y, d.X)), -T.W * 0.5 + 1.5, T.W * 0.5 - 1.5);
            double s = T.Cum[i] + a.DistanceTo(b) * KartTrack.Seg(p, a, b).T + dist;
            return RoadAt(s, lat);
        }

        /// <summary>A point of the main road: s m round the lap, lat m right of the middle.</summary>
        public Vector3 RoadAt(double s, double lat) => RoadOf(T, s, lat);

        static Vector3 RoadOf(KartTrack T, double s, double lat)
        {
            int n = T.Wp.Count, i = 0;
            s = GdMath.FPosMod(s, T.LapLen);
            while (i < n - 1 && T.Cum[i + 1] <= s)
                i++;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % n];
            var d = (b - a).Normalized();
            return T.S3(a.Lerp(b, (s - T.Cum[i]) / Math.Max(T.Cum[i + 1] - T.Cum[i], 0.001)) + new Vector2(-d.Y, d.X) * (float)lat, 0.02);
        }

        /// <summary>Where a moving thing goes in dt (every peer runs this).</summary>
        public static void MoveThing(KartTrack track, KartThing t, double dt)
        {
            if (t.Kind == "rocket")
            {
                var p = t.Pos + t.Vel * (float)dt;
                double y = track.SurfaceH(new Vector2(p.X, p.Z)) + RocketY;
                p.Y = (float)GdMath.MoveToward(t.Pos.Y, y, 8.0 * dt);
                t.Pos = p;
            }
            else if (ThingTable[t.Kind].Steers)
            {
                // (a client: on till the server says again, but not for ever: half a second without a word and it waits)
                double run = Math.Min(dt, Math.Max(0.0, 0.5 - t.Unheard));
                t.Unheard += dt;
                if (t.Kind == "lilith" || t.Kind == "police")
                    AlongTheRoad(track, t, run);
                else
                    t.Pos += t.Vel * (float)run;
            }
            else if (t.Kind == "bottle")
            {
                double u = Math.Min(t.Age / BottleT, 1.0);
                t.Pos = Vector3.Lerp(t.From, t.To, (float)u) + Vector3.UnitY * (float)(4.0 * BottleH * u * (1.0 - u));
            }
        }

        /// <summary>On at its speed the way the road goes, as far from its middle as now (straight on, off the road): at 45 m/s a straight line is
        /// metres out in a bend before the next word comes.</summary>
        static void AlongTheRoad(KartTrack track, KartThing t, double dt)
        {
            double v = Flat(t.Vel).LengthGd();
            var rd = track.RoadDist(t.Xz);
            if (v * dt < 0.01 || rd.D > track.W * 0.5)
            {
                t.Pos += t.Vel * (float)dt;
                return;
            }
            Vector2 a = track.Wp[rd.I], b = track.Wp[(rd.I + 1) % track.Wp.Count], d = (b - a).Normalized();
            double lat = (t.Xz - a).Dot(new Vector2(-d.Y, d.X)), s = track.LapOf(t.Xz);
            // (the step as she goes now, turned by as much as the road turns on the way)
            Vector3 p0 = RoadOf(track, s, lat), p1 = RoadOf(track, s + v * dt, lat);
            var step = new Vector2(p1.X - p0.X, p1.Z - p0.Z);
            if (step.LengthGd() > v * dt * 1.5 || step.LengthGd() < 0.01)
                step = new Vector2(t.Vel.X, t.Vel.Z) * (float)dt;
            var to = t.Xz + step.Normalized() * (float)(v * dt);
            // (up in the air, or over a lip: on as it flew; else on the road)
            double under = track.SurfaceH(to), y = t.Pos.Y + t.Vel.Y * dt;
            if (Math.Max(t.Pos.Y - track.SurfaceH(t.Xz), y - under) > 0.15)
                t.Vel.Y -= (float)(22.0 * dt);
            else
                y = under;
            t.Pos = new Vector3(to.X, (float)Math.Max(y, under), to.Y);
        }

        void ThingsTick(double dt)
        {
            foreach (var t in Things.ToArray())
            {
                if (t.Gone)
                    continue;
                var def = ThingTable[t.Kind];
                t.Age += dt;
                if (t.Fuse > 0.0)
                {
                    t.Fuse -= dt;
                    if (t.Fuse <= 0.0)
                    {
                        def.Blow?.Invoke(this, t);
                        continue;
                    }
                }
                if (t.Age >= t.Life)
                {
                    if (def.End != null)
                        def.End(this, t);
                    else
                        Remove(t, "fade");
                    continue;
                }
                def.Tick?.Invoke(this, t, dt);
                if (t.Gone || def.Touch == null || t.Age < def.Arm)
                    continue;
                foreach (var o in Racers)
                {
                    if (o.Fin || o.Kart == null || (o.Pid == t.Owner && t.Age < def.OwnerSafe))
                        continue;
                    var d = o.Kart.Position - t.Pos;
                    if (new Vector2(d.X, d.Z).LengthGd() >= t.R || Math.Abs(d.Y) > def.High)
                        continue;
                    def.Touch(this, t, o);
                    if (t.Gone)
                        break;
                }
            }
        }

        KartRacer? RacerOf(int pid) => ByPid.TryGetValue(pid, out var r) ? r : null;

        /// <summary>A bang: spins the karts within r, sets off mines, lights oil, ruins fakes. skip: a pid it spares.</summary>
        public void Blast(Vector3 at, double r, double spin, int by, string how, int skip = 0)
        {
            H.Fx("boom", at + Vector3.UnitY * 0.4f, r / BlastR);
            H.Snd("boom", at, 1.0 + r * 0.15, 1.0);
            foreach (var o in Racers)
            {
                if (o.Kart == null || o.Pid == skip)
                    continue;
                var d = o.Kart.Position - at;
                if (Flat(d).LengthGd() < r && Math.Abs(d.Y) < 2.5f)
                    Hit(o, spin, RacerOf(by), how);
            }
            foreach (var t in Things.ToArray())
                if (!t.Gone && Flat(t.Pos - at).LengthGd() < r + t.R * 0.5)
                    ThingTable[t.Kind].Blasted?.Invoke(this, t);
        }

        /// <summary>The speaker: everything lying or flying within r is gone (loose weapons stay).</summary>
        public int ClearJunk(Vector3 at, double r)
        {
            int n = 0;
            foreach (var t in Things.ToArray())
                if (!t.Gone && ThingTable[t.Kind].Junk && Flat(t.Pos - at).LengthGd() < r + t.R * 0.5)
                {
                    Remove(t, "blown");
                    n++;
                }
            return n;
        }

        /// <summary>Wrecked: the front weapon falls on the road where it happened, with what was left in it. One still turning in the
        /// cylinder stays.</summary>
        void DropFront(KartRacer o)
        {
            var s = o.Slots[0];
            if (!s.Ready || o.Kart == null || o.Fin || s.Id == Phone)   // (nobody else gets to pick her number up off the road)
                return;
            var (id, ammo, c) = (s.Id, s.Ammo, s.Class);
            Shift(o);
            if (ammo <= 0)
                return;
            Put("loose", o, T.S3(new Vector2(o.Kart.Position.X, o.Kart.Position.Z), 0.02), t => { t.Item = id; t.Ammo = ammo; t.Class = c; });
            Count("dropped");
            H.Snd("clunk", o.Kart.Position, 1.0, 0.9);
        }

        /// <summary>Fire everywhere this kart's rocket flame reaches; it flattens whoever it touches.</summary>
        void JetTouch(KartRacer r)
        {
            foreach (var o in Racers)
                if (o != r && o.Kart != null && o.Kart.Position.DistanceTo(r.Kart!.Position) < 2.3f)
                    Hit(o, 1.0, r, "strapon");
            foreach (var t in Things.ToArray())
                if (t.Kind == "oil" && t.Fuse <= 0.0 && Flat(t.Pos - r.Kart!.Position).LengthGd() < t.R)
                    ThingTable[t.Kind].Blasted?.Invoke(this, t);
                else if (t.Kind == "safe" && Flat(t.Pos - r.Kart!.Position).LengthGd() < 2.2)
                    ThingTable[t.Kind].Blasted?.Invoke(this, t);
        }

        // ------------------------------------------------------------------ the kinds

        static IEnumerable<KartThingDef> ThingRows()
        {
            // BLUNT MESSAGE's rocket: dead straight, over the road's rise and fall; a wall, a kart or a mine stops it
            yield return new KartThingDef
            {
                Kind = "rocket", R = 1.6, Life = 2.5, OwnerSafe = 9.0, Danger = false,
                Tick = (g, t, dt) =>
                {
                    var from = t.Pos;
                    MoveThing(g.T, t, dt);
                    double hit = g.H.Ray(from + Vector3.UnitY * 0.2f, t.Pos + Vector3.UnitY * 0.2f);
                    if (hit < 1.0)
                    {
                        t.Pos = Vector3.Lerp(from, t.Pos, (float)hit);
                        g.RocketBang(t);
                        return;
                    }
                    foreach (var o in g.Things)
                        if (!o.Gone && ThingTable[o.Kind].Stops && Flat(o.Pos - t.Pos).LengthGd() < 1.3)
                        {
                            g.RocketBang(t);
                            return;
                        }
                },
                Touch = (g, t, o) => g.RocketBang(t),
                End = (g, t) => g.RocketBang(t),
            };
            // LAST CALL's bottle in the air, then its fire
            yield return new KartThingDef
            {
                Kind = "bottle", Life = BottleT, Danger = false,
                Tick = (g, t, dt) => MoveThing(g.T, t, dt),
                End = (g, t) =>
                {
                    g.Remove(t, "burn");
                    foreach (var o in g.Racers)
                        if (o.Kart != null && o.Pid != t.Owner && Flat(o.Kart.Position - t.To).LengthGd() < 1.6 && Math.Abs(o.Kart.Position.Y - t.To.Y) < 2.0f)
                            g.Hit(o, 0.7, g.RacerOf(t.Owner), "molotov");
                    g.H.Snd("molotov", t.To, 1.0, 1.0);
                    g.Put("fire", g.RacerOf(t.Owner), t.To);
                },
            };
            yield return new KartThingDef
            {
                Kind = "fire", R = 2.4, Life = 4.0, OwnerSafe = 2.0,
                Tick = (g, t, dt) =>
                {
                    foreach (var o in g.Things)
                        if (!o.Gone && o.Kind == "oil" && o.Fuse <= 0.0 && Flat(o.Pos - t.Pos).LengthGd() < o.R + t.R)
                            o.Fuse = ChainT;
                },
                Touch = (g, t, o) =>
                {
                    if (o.SlowT <= 0.9 && g.Slow(o, 1.2, 0.7))
                        g.Count("burned");
                },
            };
            // CRUDE BEHAVIOR's puddle: three karts' worth, or a fire
            yield return new KartThingDef
            {
                Kind = "oil", High = 0.6, R = 2.1, Life = 20.0, OwnerSafe = 1.0,
                Touch = (g, t, o) =>
                {
                    if (!g.Slip(o, 1.2))
                        return;
                    t.Uses -= 1;
                    if (t.Uses <= 0)
                        g.Remove(t, "fade");
                },
                Blasted = (g, t) =>
                {
                    if (t.Fuse <= 0.0)
                        t.Fuse = ChainT;
                },
                Blow = (g, t) =>
                {
                    g.Remove(t, "burn");
                    g.Count("oil_lit");
                    g.Put("fire", g.RacerOf(t.Owner), t.Pos, f => { f.R = 2.2; f.Life = 3.0; });
                },
            };
            // WATCH YOUR STEP's mine
            yield return new KartThingDef
            {
                Kind = "mine", High = 0.66, R = 1.7, Life = 25.0, OwnerSafe = 1.5, Arm = 0.8, Shootable = true, Stops = true,
                Touch = (g, t, o) => g.Bang(t, 2.5, 1.1, "mines"),
                Blasted = (g, t) =>
                {
                    if (t.Fuse <= 0.0)
                        t.Fuse = ChainT;
                },
                Blow = (g, t) => g.Bang(t, 2.5, 1.1, "mines"),
            };
            // TOO GOOD TO BE TRUE: a hook that isn't one
            yield return new KartThingDef
            {
                Kind = "decoy", R = 1.7, Life = 30.0, OwnerSafe = 1.5, Arm = 0.5, Shootable = true, Stops = true,
                Touch = (g, t, o) => g.Bang(t, 2.2, 1.1, "decoy"),
                Blasted = (g, t) =>
                {
                    if (t.Fuse <= 0.0)
                        t.Fuse = ChainT;
                },
                Blow = (g, t) => g.Bang(t, 2.2, 1.1, "decoy"),
            };
            // a wrecked kart's weapon
            yield return new KartThingDef
            {
                Kind = "loose", R = 1.6, Life = LooseLife, OwnerSafe = LooseLock, Arm = 0.15, Junk = false, Danger = false,
                Touch = (g, t, o) =>
                {
                    if (o.SpinT > 0.0 || !g.Give(o, t.Item, t.Ammo))
                        return;
                    g.Remove(t, "taken");
                    g.Count("loose_taken");
                    g.H.Snd("grab", t.Pos, 1.0, 1.0);
                },
            };
        }

        void Bang(KartThing t, double r, double spin, string how)
        {
            Remove(t, "blast");
            Blast(t.Pos, r, spin, t.Owner, how);
        }

        void RocketBang(KartThing t)
        {
            Remove(t, "blast");
            Blast(t.Pos, BlastR, 1.1, t.Owner, t.Item == "tank" ? "shell" : "rpg", t.Owner);
        }
    }
}
