using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group A4 (port/PHASE4.md P4-SEN-06): wind-ups landing, a giant's area attack, flings and knocks, the city
    /// taking damage (hits, crushes, flattening), the kaiju taking damage, hit effects.</summary>
    public static partial class SentaiRules
    {
        static Vector3 FwdOf(double yaw) => new Vector3((float)-Math.Sin(yaw), 0, (float)-Math.Cos(yaw));

        /// <summary>_land(id, what) (game.gd:1190-1240): a kaiju's wind-up lands: the tail sweep (human size), the claw,
        /// sneeze, body slam, or the final form's breath beam starting (giant).</summary>
        public static void Land(SentaiState s, int id, string what)
        {
            if (!s.K.TryGetValue(id, out var k))
                return;
            var p = Pl(s, id);
            if (p == null)
                return;
            if (what == "sweep")
            {
                if (k.St != 0)
                    return;
                var at = p.Pos;
                Fx(s, "boom", at + new Vector3(0, -0.6f, 0), at, new Rgba(1.0f, 0.6f, 0.2f), 1.3);
                Snd(s, "st_tail_stomp", at, 1.4);
                Hit(s, at, 0.9, "sweep", id, 0, new Rgba(1.0f, 0.7f, 0.3f));
                for (int i = 0; i < s.City.Count; i++)
                    if (s.City[i].Up && Bdist(s, i, at) < 3.2)
                        HitBuilding(s, i, 1, id);
                foreach (int h in SmallHeroes(s))
                {
                    var hp = Pl(s, h)!;
                    if (hp.Pos.DistanceTo(at) < 3.9)
                        Fling(s, hp, hp.Pos - at, 13.0, id, 1.1);
                }
                return;
            }
            if (k.St != 2)
                return;
            bool fin = k.Form >= 2;
            double sc = fin ? FinalScale / GiantScale : 1.0;
            double pw = fin ? FinalPow : 1.0;
            var pos = k.Pos;
            var fwd = FwdOf(k.Yaw);
            switch (what)
            {
                case "claw":
                    Snd(s, "st_claw", pos + Mul(Mul(fwd, 5.0), sc) + Up * 6.0f, 2.0, fin ? 0.9 : 1.0);
                    Area(s, id, pos, fwd, 7.5 * sc, 70.0, ClawDmg * pw, 7.0, 1, 1);
                    Fx(s, "dust", pos + Mul(Mul(fwd, 5.0), sc), Vector3.Zero, new Rgba(0.85f, 0.78f, 0.6f), 1.2 * sc);
                    break;
                case "sneeze":
                    Fx(s, "beam", pos + Up * 10.5f + fwd * 2.0f, pos + fwd * 18.0f + Up * 1.0f, new Rgba(0.6f, 1.0f, 0.5f), 1.6);
                    Area(s, id, pos, fwd, 18.0, 20.0, SneezeDmg, 0.0, 2, 1);
                    Hit(s, pos + fwd * 9.0f + Up * 5.0f, 1.4, "sneeze", id, 0, new Rgba(0.6f, 1.0f, 0.5f));
                    break;
                case "slam":
                    Fx(s, "boom", pos + Up * 0.5f, pos, new Rgba(1.0f, 0.55f, 0.15f), 4.0 * sc);
                    Fx(s, "dust", pos, Vector3.Zero, new Rgba(0.85f, 0.78f, 0.6f), 2.4 * sc);
                    Snd(s, "st_slam", pos + Up * 1.0f, 2.0 * sc, fin ? 0.85 : 1.0);
                    Hit(s, pos + Up * 2.0f, 2.0 * pw, "slam", id, 0, new Rgba(1.0f, 0.6f, 0.2f));
                    Area(s, id, pos, fwd, 7.5 * sc, 180.0, SlamDmg * pw, 10.0 * sc, 2, 1);
                    break;
                case "beam":
                    s.LabCount?.Invoke("sweeps");
                    k.BeamT = BeamSweepT;
                    k.BeamN = 0;
                    k.Wind = 4;
                    Snd(s, "st_visor_beam", pos + Up * 12.0f, 2.5, 0.5);
                    break;
            }
        }

        /// <summary>_area (game.gd:1302-1328): a giant's attack: in a cone (half-angle deg) out to r, the `most` nearest
        /// standing buildings take bdmg, robots take dmg, small heroes within knock_r are flung.</summary>
        public static void Area(SentaiState s, int pid, Vector3 pos, Vector3 fwd, double r, double half, double dmg, double knockR,
            int most = 3, int bdmg = 2)
        {
            double c = Math.Cos(GdMath.DegToRad(half));
            var f2 = new Vector2(fwd.X, fwd.Z);
            var hit = new List<(float D, int I)>();
            for (int i = 0; i < s.City.Count; i++)
            {
                if (!s.City[i].Up)
                    continue;
                var to = s.City[i].P - pos;
                var t2 = new Vector2(to.X, to.Z);
                float d = t2.LengthGd();
                if (Bdist(s, i, pos) < r && (half >= 180.0 || d < 1.0 || t2.Normalized().Dot(f2) > c))
                    hit.Add((d, i));
            }
            GdSort.Custom(hit, (a, b) => a.D < b.D);
            for (int e = 0; e < hit.Count && e < most; e++)
                HitBuilding(s, hit[e].I, bdmg, pid);
            for (int k = 0; k < s.SQ.Count; k++)
            {
                var q = s.SQ[k];
                if (q.St != 2)
                    continue;
                var to = q.Pos - pos;
                var t2 = new Vector2(to.X, to.Z);
                float d = t2.LengthGd();
                if (d < r + 1.5 && (half >= 180.0 || d < 1.0 || t2.Normalized().Dot(f2) > c))
                    RobotHit(s, k, dmg, to.Normalized(), pid);
            }
            if (knockR > 0.0)
            {
                foreach (int h in SmallHeroes(s))
                {
                    var hp = Pl(s, h)!;
                    var to = hp.Pos - pos;
                    if (new Vector2(to.X, to.Z).LengthGd() < knockR)
                        Fling(s, hp, to, 13.0, pid, 0.8);
                }
            }
        }

        /// <summary>_clamp_city(p, margin)</summary>
        public static Vector3 ClampCity(Vector3 p, double margin)
        {
            double lim = FloorHalf - margin;
            return new Vector3((float)GdMath.Clamp(p.X, -lim, lim), p.Y, (float)GdMath.Clamp(p.Z, -lim, lim));
        }

        /// <summary>_front(from, f, at, min_dot): `at` is in front of `from` facing f (or right on top of it).</summary>
        public static bool Front(Vector3 from, Vector3 f, Vector3 at, double minDot)
        {
            var d = new Vector2((float)((double)at.X - from.X), (float)((double)at.Z - from.Z));
            if (d.LengthGd() < 0.6)
                return true;
            return d.Normalized().Dot(new Vector2(f.X, f.Z).Normalized()) > minDot;
        }

        /// <summary>_knock (game.gd:1343-1359): a body knocked down and thrown (not a parked body, not an invulnerable
        /// hero); a hero says "ow" at most every 0.8 s (one global randf_range for its pitch).</summary>
        public static void Knock(SentaiState s, SentaiBody? p, Vector3 dir, double speed, double t)
        {
            if (p == null || p.Freeze || Invuln(s, p.Pid))
                return;
            var d = new Vector3(dir.X, 0, dir.Z);
            d = d.LengthGd() > 0.05 ? d.Normalized() : new Vector3(1, 0, 0);
            if (s.HR.TryGetValue(p.Pid, out var ho) && s.Now - ho.OwT > 0.8)
            {
                ho.OwT = s.Now;
                Snd(s, "st_hero_hit", p.Pos + Up, 1.0, s.Rng.RandfRange(0.9, 1.15));
            }
            KnockBody(s, p, t);
            p.Vel = Mul(d, speed) + Mul(Mul(Up, speed), 0.45);
            p.LastV = p.Vel;
            if (s.HR.TryGetValue(p.Pid, out var h))
            {
                h.Flung = true;
                h.Hold = -1.0;
                h.RollT = 0.0;
                h.DiveT = 0.0;
            }
        }

        /// <summary>_invuln(pid): a hero rolling, teching or just back up from a fling can't be flung.</summary>
        public static bool Invuln(SentaiState s, int pid)
            => s.HR.TryGetValue(pid, out var h) && (h.Inv > 0.0 || h.RollT > 0.0);

        /// <summary>_fling (game.gd:1369-1384): the kaiju flings a hero across the street (a fresh fling: a hit and
        /// sparks, and the flinger's stat).</summary>
        public static void Fling(SentaiState s, SentaiBody? p, Vector3 dir, double speed, int by, double strength)
        {
            if (p == null || p.Freeze)
                return;
            if (Invuln(s, p.Pid))
            {
                s.LabCount?.Invoke("dodged");
                return;
            }
            bool fresh = p.Knocked <= 0.2;
            Knock(s, p, dir, speed, 0.55 + 0.3 * strength);
            p.Vel += Mul(Mul(Up, speed), 0.2);
            p.LastV = p.Vel;
            if (fresh)
            {
                Hit(s, p.Pos + Up * 0.9f, strength, "fling", by, p.Pid, new Rgba(1.0f, 0.85f, 0.3f));
                Fx(s, "spark", p.Pos + Up * 0.9f, new Vector3(dir.X, 0, dir.Z).Normalized(), new Rgba(1.0f, 0.85f, 0.3f), 1.0 + strength);
                if (by != 0)
                    Bump(s.Flung, by);
            }
        }

        /// <summary>_small_heroes(): heroes on foot with a body.</summary>
        public static List<int> SmallHeroes(SentaiState s)
        {
            var out_ = new List<int>();
            foreach (var kv in s.HR)
                if (PilotSq(s, kv.Key) < 0 && Pl(s, kv.Key) != null)
                    out_.Add(kv.Key);
            return out_;
        }

        /// <summary>_hit_building(i, dmg, by)</summary>
        public static void HitBuilding(SentaiState s, int i, int dmg, int by)
        {
            s.City[i].Hp -= dmg;
            if (s.City[i].Hp <= 0)
            {
                Flatten(s, i, by);
            }
            else
            {
                Fx(s, "poof", s.City[i].P + Up * 1.0f, Vector3.Zero, Rgba.White, 0.8);
                Snd(s, "st_bhit", s.City[i].P + Up * 1.0f, 1.0);
            }
        }

        /// <summary>_crush(i, by): CRUSH damage, at most once a second per building. True when it landed.</summary>
        public static bool CrushBuilding(SentaiState s, int i, int by)
        {
            if (!s.City[i].Up || s.Now - (s.City[i].CrushT ?? -9.0) < 1.0)
                return false;
            s.City[i].CrushT = s.Now;
            HitBuilding(s, i, Crush, by);
            return true;
        }

        /// <summary>_flatten(i, by): the building comes down; the kaiju's grow meter fills with the city's share;
        /// a hero's foot counts as collateral; the whole list goes out.</summary>
        public static void Flatten(SentaiState s, int i, int by)
        {
            if (!s.City[i].Up)
                return;
            ShowBuilding(s, i, false, true);
            s.Flat += s.City[i].V;
            s.FlatList.Add(i);
            s.LabCount?.Invoke(s.K.Has(by) ? "flat_kaiju" + KPhase(s.K[by]) : (by == 0 ? "flat_fire" : "flat_robot"));
            if (s.K.TryGetValue(by, out var k))
            {
                Bump(s.Smashed, by);
                if (k.St == 0)
                    k.Grow = Math.Min(1.0, k.Grow + s.City[i].V / s.CityTotal * GrowPerCity);
            }
            else if (by > 0)
            {
                Bump(s.Collateral, by);
            }
            FlatAll(s, new List<int>(s.FlatList));
        }

        /// <summary>_damage_kaiju(pid, dmg, by) (human size or giant only): times its tiring and the lab's scale; the
        /// robot's EMBLEM gauge fills with what a giant takes.</summary>
        public static void DamageKaiju(SentaiState s, int pid, double dmg, int by)
        {
            if (!s.K.TryGetValue(pid, out var k))
                return;
            if (k.St != 0 && k.St != 2)
                return;
            dmg *= TireOf(s, k) * s.LabDmg;
            k.Hp = Math.Max(0.0, k.Hp - dmg);
            if (by != 0)
                Bump(s.Dealt, by, dmg);
            int sq = k.Sq;
            if (k.St == 2 && sq < s.SQ.Count && s.SQ[sq].St == 2 && s.SQ[sq].BustT < 0.0)
                s.SQ[sq].Gauge = Math.Min(1.0, s.SQ[sq].Gauge + dmg * GaugePerDmg);
        }

        /// <summary>_hit: a "hit" effect for the screens (hit-stop, flash, shake; by / victim feel it most).</summary>
        public static void Hit(SentaiState s, Vector3 at, double strength, string kind, int by, int victim, Rgba c)
            => Fx(s, "hit", at, new Vector3(by, victim, 0), c, strength, kind);
    }
}
