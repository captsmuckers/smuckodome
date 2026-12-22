using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What stops a kart in Pirate Cove, on every peer (plain boxes; the looks stand on the same spots): the buildings, the fort,
    /// the cliffs, the cave, the galleon, the causeway's chains, the warship's sides, the harbour wall. All of it stands outside the road's 3 m of
    /// runoff, and at the item rows outside the rails' posts.</summary>
    public sealed partial class HarbourView
    {
        /// <summary>A building's plot: its middle, which way its front looks, how wide (along its front) and deep it is, its floor's height.</summary>
        sealed class Lot
        {
            public string Kind = "";
            public Vec2 C, Face;
            public double Wide, Deep, Y, High;
            public int Seed;
            public Vec2 Right => new Vec2(-Face.Y, Face.X);   // (its own +x: Frame's)
        }

        readonly List<Lot> _lots = new List<Lot>();

        static bool Overlap(Lot a, Lot b)
        {
            foreach (var ax in new[] { a.Face, a.Right, b.Face, b.Right })
            {
                double Half(Lot l) => Math.Abs(Vec2.Dot(l.Face, ax)) * l.Deep * 0.5 + Math.Abs(Vec2.Dot(l.Right, ax)) * l.Wide * 0.5;
                if (Math.Abs(Vec2.Dot(a.C - b.C, ax)) >= Half(a) + Half(b))
                    return false;
            }
            return true;
        }

        bool Fits(Lot l, double off = 8.75, bool wet = false)
        {
            for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 4; j++)
                {
                    var p = l.C + l.Right * (float)((i / 8.0 - 0.5) * l.Wide) + l.Face * (float)((j / 4.0 - 0.5) * l.Deep);
                    if (Near(p).D < off || p.Y > 40 && ShortcutDist(p) < 6.5 || !wet && (T.IsWater(p) || Lie(p) < -0.1))
                        return false;
                }
            foreach (var q in _lots)
                if (Overlap(l, q))
                    return false;
            foreach (var q in base.Solids)
                if (Vec2.Distance(l.C, q.P) < q.R + Math.Min(l.Wide, l.Deep) * 0.5)
                    return false;
            return true;
        }

        /// <summary>Is anything built within grow metres of p?</summary>
        bool Taken(Vec2 p, double grow)
        {
            foreach (var l in _lots)
                if (Math.Abs(Vec2.Dot(p - l.C, l.Face)) < l.Deep * 0.5 + grow && Math.Abs(Vec2.Dot(p - l.C, l.Right)) < l.Wide * 0.5 + grow)
                    return true;
            foreach (var q in base.Solids)
                if (Vec2.Distance(p, q.P) < q.R + grow)
                    return true;
            return false;
        }

        Lot Build_(Lot l, bool solid = true)
        {
            l.Face = Vec2.Normalize(l.Face);
            // (its floor where its front stands, its walls down to the lowest of the ground under it)
            l.Y = Lie(l.C + l.Face * (float)(l.Deep * 0.5));
            _lots.Add(l);
            if (solid)
                Collider(V3(l.Wide, l.High + 6.0, l.Deep), W3(l.C, l.Y + l.High * 0.5 - 3.0), YawDeg(l.Face));
            return l;
        }

        /// <summary>Buildings side by side along the lap from s0 to s1, their fronts lat metres to one side.</summary>
        void Row(string kind, double s0, double s1, double side, double front, double w0, double w1, double deep, double gap, int seed)
        {
            double s = s0;
            int k = 0;
            while (s < s1)
            {
                double w = GdMath.Lerp(w0, w1, Hs(k, seed, 9701)), dp = deep * (0.85 + 0.3 * Hs(k, seed, 9702));
                bool put = false;
                foreach (double back in new[] { 0.0, 0.5, 1.2 })
                {
                    double at = s + w * 0.5;
                    var d = Going(at % T.LapLen, 5.0);
                    var l = new Lot { Kind = kind, Seed = seed * 100 + k, Wide = w, Deep = dp, High = kind == "house" ? 7.0 + 3.0 * Hs(k, seed, 9703) : 8.0 + 1.5 * Hs(k, seed, 9703), Face = new Vec2(-d.Y, d.X) * (float)-side,
                        C = Q(at, side * (front + back + dp * 0.5), 5.0) };
                    if (!Fits(l))
                        continue;
                    Build_(l);
                    put = true;
                    break;
                }
                k++;
                s += put ? w + gap : 1.0;
            }
        }

        /// <summary>A wall's worth of boxes along the lap: at lat, `thick` through, from under the ground to `high` over it.</summary>
        void Along_(double s0, double s1, double lat, double thick, double high, double step = 3.0, Func<Vec2, bool>? ok = null)
        {
            for (double s = s0; s < s1 - 0.05; s += step)
            {
                double e = Math.Min(s1, s + step);
                Vec2 a = Q(s, lat, 2.0), b = Q(e, lat, 2.0), m = (a + b) * 0.5f;
                if (Vec2.Distance(a, b) < 0.2f || RoadDist(m) < Math.Abs(lat) - 0.3 || ok != null && !ok(m))   // (on the inside of a bend they'd fold over each other)
                    continue;
                double g = Math.Max(Lie(Q((s + e) * 0.5, Math.Sign(lat) * 7.0, 2.0)), Lie(m));
                Collider(V3(thick, high + 2.5, Vec2.Distance(a, b) + 0.3), W3(m, g + high * 0.5 - 1.25), YawDeg(b - a));
                Claim(m, 1.4);
            }
        }

        void Post(Vec2 p, double w, double high, double claim = -1.0)
        {
            Collider(V3(w, high + 1.0, w), W3(p, Lie(p) + high * 0.5 - 0.5));
            Claim(p, claim < 0.0 ? w : claim);
        }

        // where the big things stand
        Vec2 _craneP, _gunP, _gunD;
        Lot _tavern = null!;
        Vec2 _bucketP;
        Lot? _bucketHouse;

        void Walls_()
        {
            ShellSolid();
            WarshipSolid();
            // the fort: its front wall, two corner towers, the gun's own bastion
            var y = HarbourTrack.FortYard;
            double fz = y.End.Y;
            for (int k = 0; k < 4; k++)
                Collider(V3(11.2, 22, 3.0), V3(y.Position.X + 5.5 + 11.0 * k, 14.0, fz - 1.5));
            foreach (float x in new[] { y.Position.X, y.End.X })
            {
                Collider(V3(9, 26, 9), V3(x, 16.0, fz - 2.5));
                Collider(V3(3, 22, 30), V3(x, 14.0, fz - 18));
            }
            Claim(V(-101, -166), 13.0);
            Claim(V(-81, -166), 13.0);
            foreach (float x in new[] { y.Position.X, y.End.X })
                Claim(V(x, fz - 2.5), 7.0);
            var gun = T.Hazards.Find(h => h.Id == "fort_gun")!;
            _gunD = -Vec2.Normalize(new Vec2(-gun.Dir.Y, gun.Dir.X));   // (how it points: across the road from its right)
            _gunP = gun.A - _gunD * (float)(9.3 - 2.9 + 1.6);
            Collider(V3(7.0, 9.0, 3.6), W3(_gunP - _gunD * 0.4f, GroundH(_gunP) - 3.2 + 1.0), YawDeg(_gunD));
            Claim(_gunP, 4.5);
            // the low wall round the clifftop, and on down the gallows road
            Along_(Sm(8, 0.35), Sm(12, 0.62), -9.2, 0.9, 1.25);
            // the cutting: rock on the right all the way down to the cave
            Along_(Sm(11, 0.55), Shell("cave").S0 + 0.5, 10.6, 3.0, 9.0);
            Along_(Sm(10, 0.5), Sm(11, 0.55), 15.2, 2.0, 5.0, 3.0, p => !HarbourTrack.FortYard.Grow(5f).HasPoint(p));   // (the bluff's foot)
            Along_(Sm(12, 0.62), Shell("cave").S0 + 0.5, -10.4, 2.4, 6.0);
            Post(HarbourTrack.Gallows, 1.0, 12.0, 5.0);
            // the quay: the crane, the tavern on its rock over the bay
            var net = T.Hazards.Find(h => h.Id == "cargo_net")!;
            var across = Vec2.Normalize(net.A - net.B);
            _craneP = (net.A + net.B) * 0.5f + across * 13.0f;
            Collider(V3(5.0, 8.0, 5.0), W3(_craneP, 3.8), YawDeg(across));
            Claim(_craneP, 4.0);
            _tavern = Build_(new Lot { Kind = "tavern", Wide = 27, Deep = 13, High = 11, C = HarbourTrack.Tavern.GetCenter(), Face = V(0, -1), Seed = 7 });
            // the house with the bucket: its upstairs window right over the slops
            var slops = T.Hazards.Find(h => h.Id == "slops")!;
            var sd = Going(Sm(7, 0.5), 4.0);
            var sr = new Vec2(-sd.Y, sd.X);
            _bucketHouse = Build_(new Lot { Kind = "house", Wide = 9.5, Deep = 7.5, High = 9.0, C = T.AtLap(Sm(7, 0.5)) - sr * (float)(8.9 + 3.75), Face = sr, Seed = 42 });
            _bucketP = T.AtLap(Sm(7, 0.5)) - sr * 8.3f;
            // the street, both sides
            Row("house", Sm(4, 0.05), Sm(8, 0.6), 1.0, 8.9, 7.0, 10.5, 8.0, 0.5, 1);
            Row("house", Sm(5, 0.7), Sm(8, 0.32), -1.0, 8.9, 6.5, 9.0, 7.0, 0.4, 2);
            Row("house", Sm(3, 0.35), Sm(4, 0.4), -1.0, 8.9, 6.0, 8.0, 6.0, 0.6, 3);
            // the warehouses down the quay, and the fish market by the harbour wall
            Row("warehouse", T.LapLen - 48.0, T.LapLen + 24.0, 1.0, 13.5, 12.0, 15.0, 13.0, 1.6, 4);
            Row("warehouse", Sm(1, 0.0), Sm(4, 0.0), 1.0, 12.5, 11.0, 14.0, 12.0, 1.4, 5);
            // the harbour wall, on the outside of the last bends
            Along_(Sm(22, 0.35), Sm(24, 0.1), 9.6, 1.6, 3.6, 3.0, p => Vec2.Distance(p, HarbourTrack.Lighthouse) > 5.0);
            Collider(V3(8, 30, 8), W3(HarbourTrack.Lighthouse, 13.0));
            Claim(HarbourTrack.Lighthouse, 9.0);
            // stalls and stacks along the quay
            foreach (var (s, lat, kind) in Stalls())
            {
                var p = Q(s, lat, 3.0);
                if (Taken(p, 1.4))
                    continue;
                var d = Going(s % T.LapLen, 3.0);
                bool stall = kind < 3;
                Collider(V3(stall ? 3.6 : 2.6, 2.6, 2.4), W3(p, Lie(p) + 1.2), YawDeg(new Vec2(-d.Y, d.X)));
                Claim(p, 2.1);
                _stalls.Add((p, new Vec2(-d.Y, d.X) * -Math.Sign(lat), kind));
            }
            // the causeway's posts and chains, and the harbour's own bollards
            Chains();
        }

        readonly List<(Vec2 P, Vec2 Face, int Kind)> _stalls = new List<(Vec2, Vec2, int)>();

        /// <summary>(kind 0..2 a market stall, 3 crates, 4 barrels, 5 boats up on blocks)</summary>
        IEnumerable<(double S, double Lat, int Kind)> Stalls()
        {
            for (int k = 0; k < 6; k++)
                yield return (Sm(24, 0.28) + 6.2 * k, 11.0, k % 3);
            for (int k = 0; k < 9; k++)
                yield return (T.LapLen - 40.0 + 9.5 * k, 11.3, 3 + k % 2);
            yield return (Sm(1, 0.12), 10.9, 4);
            yield return (Sm(2, 0.25), 10.6, 3);
            yield return (Sm(3, 0.2), 10.6, 4);
            yield return (Sm(15, 0.75), 10.8, 3);
        }

        readonly List<(Vec2 A, Vec2 B)> _chains = new List<(Vec2, Vec2)>();

        void Chains()
        {
            foreach (double side in new[] { -1.0, 1.0 })
            {
                const double Step = 3.4;
                for (double s = Sm(17, 0.1); s < Sm(23, 0.9); s += Step)
                {
                    Vec2 a = Q(s, side * 8.95, 3.0), b = Q(s + Step, side * 8.95, 3.0), m = (a + b) * 0.5f;
                    if (ShortcutDist(m) < 5.6 || ShortcutDist(a) < 4.6 || ShortcutDist(b) < 4.6 || !T.IsWater(Q(s + Step * 0.5, side * 13.0, 3.0)) || Math.Min(RoadDist(a), RoadDist(b)) < 8.4 || Vec2.Distance(a, b) < 1f || Vec2.Distance(a, b) > 6f)
                        continue;
                    if (Taken(m, 0.0))
                        continue;
                    _chains.Add((a, b));
                    Collider(V3(0.3, 1.5, Vec2.Distance(a, b) + 0.1), W3(m, Lie(Q(s, side * 7.0)) + 0.3), YawDeg(b - a));
                }
            }
        }

        // ------------------------------------------------------------------ the cave and the galleon

        const float DeckHigh = 15f, Bay = 8f;

        /// <summary>The galleon's guns below decks: metres from her bow end (S0), which side; none where the loose one rolls or anything has to be seen.</summary>
        readonly List<(double Z, float Side)> _hullGuns = new List<(double, float)>();

        void ShellSolid()
        {
            foreach (var sh in T.Shells)
            {
                bool ship = sh.Id == "galleon";
                var (left, right) = T.ShellWalls(sh);
                foreach (var (wall, side) in new[] { (left, -1f), (right, 1f) })
                    for (int i = 0; i < wall.Count - 1; i++)
                    {
                        Vec2 a = wall[i], b = wall[i + 1], w = Vec2.Normalize(b - a), o = new Vec2(-w.Y, w.X) * side;
                        int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(a, b) / 7.0));
                        for (int k = 0; k < n; k++)
                        {
                            Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (k + 1f) / n), m = (p + q) * 0.5f;
                            double lo = -6.0, hi = Math.Max(Core(p, sh), Core(q, sh)) + sh.High + 2.2;
                            Collider(V3(2.0, hi - lo, Vec2.Distance(p, q) + 0.6), W3(m + o * 1.0f, (lo + hi) * 0.5), YawDeg(q - p));
                        }
                    }
                for (double s = sh.S0; s < sh.S1; s += 5.0)
                {
                    double e = Math.Min(sh.S1, s + 5.0);
                    Vec2 p = T.AtLap(s), q = T.AtLap(e);
                    Collider(V3(sh.HalfW * 2.0 + 3.0, 1.2, Vec2.Distance(p, q) + 2.5), W3((p + q) * 0.5f, Math.Max(GroundH(p), GroundH(q)) + sh.High + 1.5), YawDeg(q - p));
                }
                for (double s = sh.S0; s <= sh.S1; s += 4.0)
                    Claim(T.AtLap(s), sh.HalfW + (ship ? 3.5 : 10.0));
                if (!ship)
                    continue;
                // her guns down both sides, the posts between them
                var loose = T.Hazards.Find(h => h.Id == "loose_cannon")!;
                double len = sh.S1 - sh.S0;
                for (double z = 11.0; z < len - 6.0; z += Bay)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var p = Q(sh.S0 + z, side * 10.6, 4.0);
                        if (Vec2.Distance(p, loose.A) < 5.5f)
                            continue;
                        _hullGuns.Add((z, side));
                        Collider(V3(3.0, 2.0, 2.4), W3(p, GroundH(T.AtLap(sh.S0 + z)) + 0.9), YawDeg(Going(sh.S0 + z)));
                    }
                for (double z = 7.0; z < len - 3.0; z += Bay)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var p = Q(sh.S0 + z, side * 9.15, 4.0);
                        Collider(V3(0.6, sh.High + 1.0, 0.6), W3(p, GroundH(T.AtLap(sh.S0 + z)) + sh.High * 0.5 - 0.5), YawDeg(Going(sh.S0 + z)));
                    }
                // the cheeks of her bow, either side of the hole
                foreach (float side in new[] { -1f, 1f })
                    Collider(V3(2.4, 24.0, 10.0), W3(Q(sh.S0 - 5.0, side * 11.2, 2.0), 8.0), YawDeg(Going(sh.S0 - 5.0)) + side * 14.0);
                Claim(Q(sh.S0 - 8.0, 0.0), 13.0);
            }
        }

        /// <summary>The road's height where it's nearest p, inside a shell.</summary>
        double Core(Vec2 p, KartShell sh)
        {
            double best = 1e9, y = 0.0;
            for (double s = sh.S0; s <= sh.S1; s += 1.0)
            {
                double d = Vec2.Distance(T.AtLap(s), p);
                if (d < best)
                    (best, y) = (d, GroundH(T.AtLap(s)));
            }
            return y;
        }

        // ------------------------------------------------------------------ the warship

        const float SideIn = 3.3f, SideTop = 3.2f, RailTop = 4.5f;

        /// <summary>The warship's own frame: z from her stern (0) to her bow, x to her starboard, y from the quay's level.</summary>
        static (Vec2 C, Vec2 D, float Len) Hull(bool enemy)
        {
            Vec2 a = enemy ? HarbourTrack.EnemyA : HarbourTrack.ShipA, b = enemy ? HarbourTrack.EnemyB : HarbourTrack.ShipB;
            return (a, Vec2.Normalize(b - a), Vec2.Distance(a, b));
        }

        void WarshipSolid()
        {
            var (a, d, len) = Hull(false);
            var r = new Vec2(-d.Y, d.X);
            double yaw = YawDeg(d);
            // her sides, the gangways along the waist on top of them; the cabin over the lane at her stern, the arch at her bow
            for (int k = 0; k < 9; k++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float z = len * (k + 0.5f) / 9f, half = Beam(z / len, 7.0f);
                    Collider(V3(half - SideIn + 0.1, SideTop + 3.0, len / 9f + 0.05), W3(a + d * z + r * (side * (SideIn + half) * 0.5f), 0.2 + SideTop * 0.5 - 1.5), yaw);
                    Collider(V3(0.4, 6.4, len / 9f + 0.05), W3(a + d * z + r * (side * (half + 0.1f)), 0.2 + RailTop - 3.2), yaw);
                }
            foreach (float side in new[] { -1f, 1f })
                Collider(V3(3.6, 13.0, 13.0), W3(a + d * 7.0f + r * (side * 5.1f), 5.5), yaw);
            Collider(V3(13.4, 6.0, 13.0), W3(a + d * 7.0f, 0.2 + 6.9 + 3.0), yaw);
            for (int k = 0; k <= 14; k++)
                Claim(a + d * (len * k / 14f), 9.0);
            foreach (var pt in T.Shortcuts[0].Pts)
                Claim(pt, 4.0);
        }

        /// <summary>A ship's half width at f (0 her stern .. 1 her bow), `full` at her fattest: a warship you may drive out of keeps a gate at her bow.</summary>
        static float Beam(float f, float full, float gate = 4.3f)
        {
            float w = full * (f < 0.3f ? Mathf.Lerp(0.86f, 1f, Mathf.Sin(f / 0.3f * Mathf.PI * 0.5f)) : 1f);
            if (f > 0.68f)
            {
                float u = (f - 0.68f) / 0.32f;
                w = Mathf.Lerp(gate, full, Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(u, 2.1f))));
            }
            return w;
        }
    }
}
