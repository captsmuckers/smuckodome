using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// THE BAT PHONE (the owner, 2026-12-21): rare, and only ever for the kart in last place. It rings once and Lilith comes out from the side of
    /// the road behind the caller in a kart of her own, faster than anyone, on her way to first place. Whoever is close enough as she
    /// goes by gets shot and insulted (never the caller; the rules on being hit are the same as ever: a shield or keeping away from her saves you). She draws
    /// level with first place, shoots them, stays beside them for her last word, all of it, and only then is gone in a cloud of bats. She
    /// shoots everyone in reach. What she says for all to hear never runs into itself; a person she hits gets a line of their own at once, whatever she's saying
    /// to the others. One of her at a time, about one a race; while she's out no gunship is called and nobody turns into a tank: it's her moment.
    /// All of it is the server's: she follows the road's line, so tunnels, ramps and roofs are nothing to her, and nobody can crash into her.
    /// </summary>
    public partial class KartRace
    {
        public const string Phone = "phone";
        /// <summary>How likely a hook gives last place the phone instead (%), and once it has been out this race.</summary>
        public const int PhonePercent = 25, PhoneAgain = 5;
        /// <summary>Not before the field has spread (s), nor when the leader has less than this left to drive (laps).</summary>
        public const double PhoneFrom = 25.0, PhoneLeft = 1.1;
        public const double PhoneRings = 1.3;
        /// <summary>Her speed, x the karts' own: at least, at most; how long she means to take (s).</summary>
        public const double LilithMin = 1.7, LilithBend = 1.65, LilithMax = 2.7, LilithTakes = 10.0;
        public const double LilithReach = 8.5, LilithAim = 0.18, LilithSpin = 1.0;
        /// <summary>Between two shots; a breath after each line; how near first place she starts no more lines but theirs (m);
        /// how long she waits beside one who can't be touched.</summary>
        public const double LilithGap = 0.2, LilithBreath = 0.25, LilithSaves = 28.0, LilithWaits = 2.5;

        /// <summary>What she's up to (the server's own).</summary>
        sealed class LilithRun
        {
            public int Caller;
            /// <summary>Talk: seconds left of what she's saying; Beside: how long she's been level with first place with nothing else to say; Out: until the bats.</summary>
            public double Rings, V, Lat, VertV, Gap, Talk, Beside, Out = -1.0;
            /// <summary>Whom she was last level with; whom she has said her last word to (0 = nobody yet).</summary>
            public int Level, Word;
            public KartThing? Car;
            public List<Vector2> In = new List<Vector2>();
            public int InI;
            public readonly HashSet<int> Shot = new HashSet<int>();
            public readonly Dictionary<int, double> Aim = new Dictionary<int, double>();
        }

        LilithRun? _lilith;
        int _phones;
        long _batSeed;
        readonly Dictionary<string, List<int>> _decks = new Dictionary<string, List<int>>();
        int _shuffles;

        /// <summary>She's been called and isn't gone yet.</summary>
        public bool LilithOnTrack => _lilith != null;
        /// <summary>Her kart, or null.</summary>
        public KartThing? LilithCar => _lilith?.Car;
        /// <summary>She says line `n` of a group ("answer", "hit", "first": KartLilithLines) to this racer; for everyone to hear, or in their ear alone.</summary>
        public Action<string, int, KartRacer, bool>? LilithSays;
        /// <summary>She fires at this racer (did it get them?).</summary>
        public Action<KartRacer, bool>? LilithFires;

        // ------------------------------------------------------------------ who gets the phone

        KartRacer? Leading(int not = 0)
        {
            KartRacer? f = null;
            foreach (var o in Racers)
                if (!o.Fin && o.Kart != null && o.Pid != not && (f == null || o.Prog > f.Prog))
                    f = o;
            return f;
        }

        bool IsLast(KartRacer r)
        {
            int behind = 0, out_ = 0;
            foreach (var o in Racers)
            {
                if (o.Fin || o.Kart == null)
                    continue;
                out_++;
                if (o != r && (o.Prog < r.Prog || (o.Prog == r.Prog && o.Rank > r.Rank)))
                    behind++;
            }
            return out_ > 1 && behind == 0 && !r.Fin;
        }

        /// <summary>May r's hook be the phone? Last place only; nobody holds it, she isn't out; the leader has a way to go yet.</summary>
        public bool PhoneOk(KartRacer r)
        {
            if (State != "race" || RaceT < PhoneFrom || _lilith != null || !IsLast(r))
                return false;
            foreach (var o in Racers)
                foreach (var s in o.Slots)
                    if (s.Id == Phone)
                        return false;
            var first = Leading(r.Pid);
            return first != null && first.Prog < (Laps - PhoneLeft) * T.LapLen;
        }

        /// <summary>The playtest's key: the phone in r's hand now, whatever their place (both hands full: instead of the second weapon). False: no
        /// race, she's out already, or they hold it.</summary>
        public bool PhoneNow(KartRacer r, long seed)
        {
            if (State != "race" || r.Fin || r.Kart == null || _lilith != null || Array.Exists(r.Slots, s => s.Id == Phone))
                return false;
            if (FreeSlot(r) == null)
                r.Slots[SlotN - 1].Clear();
            _batSeed = seed;
            return Give(r, Phone);
        }

        bool PhoneRoll(KartRacer r, GodotGlobalRandom g)
        {
            if (!PhoneOk(r) || g.Randi() % 100 >= (_phones == 0 ? PhonePercent : PhoneAgain))
                return false;
            _phones++;
            _batSeed = g.Randi();
            return true;
        }

        /// <summary>A weapon that waits for Lilith to be done (it's kept: a press only brings the other one forward meanwhile).</summary>
        public bool Waits(string id, KartRacer? r = null) => LilithOnTrack && (id == "gunship" || id == "tank") || id != "" && Items[id].Big && BigOut && !(r?.TankT > 0.0);

        /// <summary>The phone works while there's someone ahead for her to go after, and she's free.</summary>
        public bool PhoneCan(KartRacer r) => _lilith == null && Leading(r.Pid) is { } f && f.Prog > r.Prog;

        void PhoneUse(KartRacer r)
        {
            _lilith = new LilithRun { Caller = r.Pid, Rings = PhoneRings };
            Count("lilith");
        }

        /// <summary>A shuffled deck a group: every line as likely as the others, none twice until they've all been said.</summary>
        int NextLine(string group, int of)
        {
            if (!_decks.TryGetValue(group, out var d))
                _decks[group] = d = new List<int>();
            if (d.Count == 0)
            {
                var rng = new GodotRng(_batSeed * 1000003L + group.Length * 7919L + ++_shuffles);
                for (int i = 0; i < of; i++)
                    d.Insert((int)(rng.Randi() % (uint)(d.Count + 1)), i);
            }
            int n = d[d.Count - 1];
            d.RemoveAt(d.Count - 1);
            return n;
        }

        /// <summary>(tests) the next line of a group.</summary>
        public int LabLine(string group, int of) => NextLine(group, of);

        void Say(LilithRun l, string group, double[] secs, KartRacer to)
        {
            bool open = l.Talk <= 0.0;
            int n = NextLine(group, secs.Length);
            if (open)
                l.Talk = secs[n] + LilithBreath;
            Count(open ? "lilith_lines" : "lilith_whispers");
            LilithSays?.Invoke(group, n, to, open);
        }

        // ------------------------------------------------------------------ where she comes from

        /// <summary>The way in nearest behind s (metres round the lap): one of the track's doors (<see cref="KartTrack.LilithDoors"/>), or, with
        /// none in the last stretch, out of a swarm of bats at the road's edge.</summary>
        List<Vector2> WayIn(double s)
        {
            KartDoor? best = null;
            double bd = 180.0;
            foreach (var d in T.LilithDoors())
            {
                double behind = GdMath.FPosMod(s - T.LapOf(d.Pts[d.Pts.Count - 1]), T.LapLen);
                if (behind > 18.0 && behind < bd)
                {
                    bd = behind;
                    best = d;
                }
            }
            if (best != null)
                return best.Pts;
            Vector2 At(double back, double lat) { var p = RoadAt(s - back, lat); return new Vector2(p.X, p.Z); }
            // from beside the road, where there's room
            for (double back = 44.0; back < 110.0; back += 6.0)
                foreach (double k in new[] { 1.0, -1.0 })
                {
                    Vector2 a = At(back, k * (T.W * 0.5 + 8.0)), b = At(back - 11.0, k * (T.W * 0.5 - 1.5));
                    if (T.RoadDist(a).D > T.W * 0.5 + 4.0 && WayClear(a, b))
                        return new List<Vector2> { a, b };
                }
            double side = T.W * 0.5 - 1.2;
            return new List<Vector2> { At(42.0, side), At(34.0, side * 0.6) };
        }

        /// <summary>Open ground from a to b, a kart wide: no wall, no water, no step.</summary>
        bool WayClear(Vector2 a, Vector2 b)
        {
            var d = (b - a).Normalized();
            var side = new Vector3(-d.Y, 0f, d.X);
            double was = T.SurfaceH(a);
            for (double u = 0.0; u <= 1.0; u += 0.1)
            {
                var p = a.Lerp(b, u);
                double g = T.SurfaceH(p);
                if (T.IsWater(p) || Math.Abs(g - was) > 0.7 || T.Obstacles().Exists(o => o.C.DistanceTo(p) < o.R + 1.4))
                    return false;
                was = g;
            }
            foreach (float s in new[] { -1.1f, 0f, 1.1f })
                foreach (float y in new[] { 0.7f, 1.7f })
                    if (H.Ray(T.S3(a) + side * s + Vector3.UnitY * y, T.S3(b) + side * s + Vector3.UnitY * y) < 0.999)
                        return false;
            // (nor inside something: out of a solid box a ray sees nothing)
            return H.Ray(T.S3(b) + Vector3.UnitY, T.S3(a) + Vector3.UnitY) > 0.999 && H.Ray(T.S3(a) + Vector3.UnitY * 6f, T.S3(a) + Vector3.UnitY * 0.8f) > 0.999;
        }

        // ------------------------------------------------------------------ her drive

        void LilithTick(double dt)
        {
            var l = _lilith;
            if (l == null)
                return;
            var caller = RacerOf(l.Caller);
            if (l.Car == null)
            {
                l.Rings -= dt;
                if (l.Rings > 0.0)
                    return;
                if (caller?.Kart == null || State != "race" || Leading(l.Caller) == null)
                {
                    _lilith = null;   // (nobody left to go after: she stays at the bar)
                    return;
                }
                Say(l, "answer", KartLilithLines.AnswerS, caller);
                l.In = WayIn(T.LapOf(new Vector2(KartPos(caller).X, KartPos(caller).Z)));
                l.V = BaseSpeed;
                l.InI = 1;
                var d = (l.In[1] - l.In[0]).Normalized() * (float)l.V;
                l.Car = Put("lilith", caller, T.S3(l.In[0], 0.02), t => t.Vel = new Vector3(d.X, 0f, d.Y));
                return;
            }
            var c = l.Car;
            if (c.Gone)
            {
                _lilith = null;
                return;
            }
            l.Gap -= dt;
            l.Talk = Math.Max(0.0, l.Talk - dt);
            if (l.Out >= 0.0)
            {
                l.Out -= dt;
                if (l.Out < 0.0)
                {
                    Remove(c, "bats");
                    _lilith = null;
                    return;
                }
            }
            var first = l.Word != 0 ? RacerOf(l.Word) : Leading(l.Caller);
            if (l.Out < 0.0 && l.Level != 0 && RacerOf(l.Level) is { Fin: true } home)
            {
                // (over the line as she drew level: she says it all the same)
                if (l.Talk <= 0.0)
                    LastWord(l, home);
                first = home;
            }
            else if (l.Out < 0.0 && (first == null || State != "race" || c.Age > 60.0))
                l.Out = l.Talk + 0.4;   // (they're all home: she leaves as she came)
            if (l.InI < l.In.Count)
            {
                LilithEnter(l, c, dt);
                return;
            }
            LilithDrive(l, c, first, dt);
            foreach (var o in Racers)
                if (o != first && o.Pid != l.Caller && l.Out < 0.0)
                    LilithShoot(l, c, o, first, dt);
            if (first != null && l.Out < 0.0 && !first.Fin)
                LilithFinale(l, c, first, dt);
        }

        void LilithEnter(LilithRun l, KartThing c, double dt)
        {
            l.V = Math.Min(l.V + 28.0 * dt, BaseSpeed * LilithMin);
            var to = l.In[l.InI] - c.Xz;
            double step = l.V * dt;
            if (to.LengthGd() <= step + 0.3)
            {
                l.InI++;
                if (l.InI >= l.In.Count)
                {
                    c.S = T.LapOf(c.Xz) + 4.0;
                    l.Lat = LatAt(c.Xz);
                }
                return;
            }
            Roll(l, c, c.Xz + to.Normalized() * (float)step, dt);
        }

        /// <summary>To p, on the ground there; over an edge she flies a little, she doesn't drop like a stone.</summary>
        void Roll(LilithRun l, KartThing c, Vector2 p, double dt)
        {
            double g = T.SurfaceH(p) + 0.02, y = c.Pos.Y + (l.VertV - 11.0 * dt) * dt;
            l.VertV = y > g ? l.VertV - 22.0 * dt : GdMath.Clamp((g - c.Pos.Y) / dt, -6.0, 5.0);
            y = Math.Max(y, g);
            c.Vel = new Vector3((float)((p.X - c.Pos.X) / dt), (float)((y - c.Pos.Y) / dt), (float)((p.Y - c.Pos.Z) / dt));
            c.Pos = new Vector3(p.X, (float)y, p.Y);
        }

        /// <summary>How far ahead of her a kart is round the lap; one she has just passed: less than 0.</summary>
        double AheadOf(KartThing c, KartRacer o)
        {
            double d = GdMath.FPosMod(T.LapOf(new Vector2(KartPos(o).X, KartPos(o).Z)) - T.LapOf(c.Xz), T.LapLen);
            return d > T.LapLen - 25.0 ? d - T.LapLen : d;
        }

        void LilithDrive(LilithRun l, KartThing c, KartRacer? first, double dt)
        {
            double want = BaseSpeed * LilithMin;
            if (first?.Kart != null && (l.Out < 0.0 || l.Word != 0))
            {
                double fv = Flat(first.Kart!.Velocity).LengthGd(), gap = AheadOf(c, first);
                want = GdMath.Clamp(fv + gap / Math.Max(4.0, LilithTakes - c.Age), Math.Max(BaseSpeed, fv) * LilithMin, BaseSpeed * LilithMax);
                if (gap < 14.0)   // (she draws level, and stays there until she's had her word)
                    want = Math.Max(3.0, Math.Min(want, fv + (gap - 0.5) * 2.2));
            }
            // (time to aim: she doesn't tear through people she has yet to shoot)
            if (l.Word == 0)
                foreach (var o in Racers)
                    if (o != first && o.Pid != l.Caller && o.Kart != null && !o.Fin && !Safe(o) && !l.Shot.Contains(o.Pid) && AheadOf(c, o) is var a && a > -4.0 && a < 16.0)
                        want = Math.Min(want, Flat(o.Kart.Velocity).LengthGd() + 11.0);
            // no faster into a bend than something on wheels could look
            Vector2 Way(double from) { var d = RoadAt(c.S + from + 3.0, 0.0) - RoadAt(c.S + from, 0.0); return new Vector2(d.X, d.Z).Normalized(); }
            for (double x = 0.0; x < 45.0; x += 7.5)
            {
                double bend = Math.Abs(Way(x).AngleTo(Way(x + 12.0))), most = Math.Max(BaseSpeed * LilithBend, Math.Sqrt(70.0 * 12.0 / Math.Max(bend, 0.05)));
                want = Math.Min(want, Math.Sqrt(most * most + 2.0 * 32.0 * x));   // (what she can still brake from)
            }
            l.V = GdMath.MoveToward(l.V, want, (want < l.V ? 45.0 : 26.0) * dt);
            // the lane with nobody in it
            double? near = first?.Kart != null && (l.Out < 0.0 || l.Word != 0) && Math.Abs(AheadOf(c, first)) < 16.0 ? LatAt(new Vector2(KartPos(first).X, KartPos(first).Z)) : (double?)null;
            double half = T.W * 0.5 - 1.1, best = 1e9, lane = l.Lat;
            for (double x = -half; x <= half + 0.01; x += half / 4.0)
            {
                double cost = Math.Abs(x - l.Lat) * 0.35 + Math.Abs(x) * 0.12;
                if (near is double fl)   // (up close to first place: close enough to be heard)
                    cost += Math.Max(0.0, Math.Abs(x - fl) - 3.4) * 4.0;
                foreach (var o in Racers)
                {
                    if (o.Kart == null)
                        continue;
                    double a = AheadOf(c, o);
                    if (a < -3.0 || a > 5.0 + l.V * 0.7)
                        continue;
                    double side = Math.Abs(LatAt(new Vector2(KartPos(o).X, KartPos(o).Z)) - x);
                    if (side < 2.6)
                        cost += (2.6 - side) * 8.0 * (1.0 - Math.Max(0.0, a) / (8.0 + l.V));
                }
                if (cost < best - 1e-6)
                {
                    best = cost;
                    lane = x;
                }
            }
            l.Lat = GdMath.MoveToward(l.Lat, lane, 7.0 * dt);
            for (int k = 0; k < 40 && Flat(RoadAt(c.S, l.Lat) - c.Pos).LengthGd() < 4.0 + l.V * 0.05; k++)
                c.S += 0.5;
            var to = RoadAt(c.S, l.Lat);
            var d = new Vector2(to.X - c.Pos.X, to.Z - c.Pos.Z).Normalized();
            Roll(l, c, c.Xz + d * (float)(l.V * dt), dt);
        }

        // ------------------------------------------------------------------ her gun

        /// <summary>Has she had o in her sights long enough? (within reach, not far behind her, nothing in between)</summary>
        bool LilithSees(LilithRun l, KartThing c, KartRacer o, double dt, float behind = 3f)
        {
            bool on = false;
            if (o.Kart != null && !o.Fin && !Safe(o))
            {
                var d = KartPos(o) - c.Pos;
                on = Math.Abs(d.Y) < 3f && Flat(d).LengthGd() < LilithReach && Flat(d).Dot(Vector3.Normalize(Flat(c.Vel) + new Vector3(0, 0, 1e-4f))) > -behind
                    && H.Ray(c.Pos + Vector3.UnitY * 1.2f, KartPos(o) + Vector3.UnitY * 0.5f) > 0.98;
            }
            double a = on ? (l.Aim.TryGetValue(o.Pid, out var x) ? x : 0.0) + dt : 0.0;
            l.Aim[o.Pid] = a;
            return a >= LilithAim && l.Gap <= 0.0;
        }

        bool LilithFire(LilithRun l, KartThing c, KartRacer o)
        {
            l.Shot.Add(o.Pid);
            bool hit = Hit(o, LilithSpin, RacerOf(l.Caller), "lilith");
            l.Gap = LilithGap;
            Count("lilith_shots");
            LilithFires?.Invoke(o, hit);
            return hit;
        }

        void LilithShoot(LilithRun l, KartThing c, KartRacer o, KartRacer? first, double dt)
        {
            if (l.Shot.Contains(o.Pid) || !LilithSees(l, c, o, dt))
                return;
            if (!LilithFire(l, c, o))
                return;
            // a person: their own line, now. A CPU: one for the others to hear, if she isn't saying anything (nor about to have her last word)
            bool saves = first?.Kart != null && AheadOf(c, first) is var g && g < LilithSaves && g > -10.0;
            if (!o.Cpu || (l.Talk <= 0.0 && !saves))
                Say(l, "hit", KartLilithLines.HitS, o);
        }

        /// <summary>Level with first place: she stays there till she has finished what she was saying, then a shot and the last word. (Out of the last
        /// wreck and nothing can touch them yet: she waits a moment, then has her word all the same.)</summary>
        void LilithFinale(LilithRun l, KartThing c, KartRacer first, double dt)
        {
            double gap = AheadOf(c, first);
            if (gap > 6.0 || Flat(KartPos(first) - c.Pos).LengthGd() > LilithReach + 4.0)
            {
                if (gap > 30.0)
                    l.Level = 0;   // (they got away)
                return;
            }
            l.Level = first.Pid;
            if (l.Talk > 0.0)
                return;
            l.Beside += dt;
            if (LilithSees(l, c, first, dt, 8f))   // (over her shoulder, if need be)
                LilithFire(l, c, first);
            else if (l.Beside < LilithWaits)
                return;
            LastWord(l, first);
        }

        void LastWord(LilithRun l, KartRacer to)
        {
            Count("lilith_first");
            l.Word = to.Pid;
            Say(l, "first", KartLilithLines.FirstS, to);
            l.Out = l.Talk;
        }
    }

    /// <summary>A way onto the road from beside it: the last point is on the road.</summary>
    public sealed class KartDoor
    {
        public string Name = "";
        public List<Vector2> Pts = new List<Vector2>();
    }

    public partial class KartTrack
    {
        /// <summary>Doors of its own for Lilith (besides the ends of its shortcuts, which every track gives her): set in Define. Nothing solid may
        /// stand in the way (Unity's KartLilithTests looks).</summary>
        public List<KartDoor> Doors = new List<KartDoor>();
        List<KartDoor>? _doors;

        /// <summary>Every way in she has: the track's own, and out of each shortcut's far end (its last 16 m).</summary>
        public List<KartDoor> LilithDoors()
        {
            if (_doors != null)
                return _doors;
            _doors = new List<KartDoor>(Doors);
            foreach (var sc in Shortcuts)
            {
                if (sc.Flat == false)
                    continue;   // (a jump)
                var pts = new List<Vector2> { Wp[sc.To % Wp.Count] };
                double left = 16.0;
                for (int i = sc.Pts.Count - 1; i >= 0 && left > 0.0; i--)
                {
                    var p = sc.Pts[i];
                    double d = pts[0].DistanceTo(p);
                    if (RoadDist(p).D > W * 0.5)
                    {
                        if (d > left && RoadDist(pts[0]).D > W * 0.5)
                            p = pts[0].Lerp(p, left / d);
                        left -= d;
                    }
                    pts.Insert(0, p);
                }
                _doors.Add(new KartDoor { Name = sc.Name, Pts = pts });
            }
            return _doors;
        }
    }
}
