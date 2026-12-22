using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// The CPU drivers and the items (2026-12-21): which hook they steer for, when they use what they have (each item's own rule,
    /// <see cref="KartItemDef.Bot"/>), and how they get round what lies on the road or comes at them. Skill shows: a sharp driver
    /// picks the kind of weapon that suits its place, waits for a shot and sees traps in time.
    /// </summary>
    public partial class KartRace
    {
        public const double BotHookLook = 30.0, BotThingLook = 20.0;

        /// <summary>Does this CPU press its button now, and which way? (A field, so the old Godot drives can be replayed.)</summary>
        public Func<KartRacer, GodotGlobalRandom, (bool Use, bool Back)> BotWants;

        /// <summary>What <see cref="BotWants"/> is.</summary>
        public (bool Use, bool Back) BotItemNow(KartRacer r, GodotGlobalRandom g)
        {
            if (!r.Slots[0].Ready || r.GapT > 0.0 || r.Firing || r.SpinT > 0.0)
                return (false, false);
            var d = Items[r.Slots[0].Id];
            if (r.BotT <= 0.0)   // it just got it: how long it'll wait for a shot (a sloppy one fires it off, a sharp one waits)
            {
                double u = g.RandfRange(0.0, 1.0);
                r.BotT = BotReact + GdMath.Lerp(3.5, 7.5, u) * GdMath.Lerp(0.7, 1.9, BotSk(r));
                r.BotSee = r.BotT - BotReact - u * 1.6;   // (and it shows it off a moment: a field with weapons in hand)
                return (false, false);
            }
            if (r.BotT > r.BotSee)
                return (false, false);   // (a moment to take it in)
            int dir = d.Bot?.Invoke(this, r) ?? 0;
            if (dir == 0 && d.Id != "smoke" && Robbed(r) && Luck(r.Pid, r.Items) < BotSk(r) * 0.8)
                dir = d.BotDefault;   // (a revolver at its back: better fired off than taken)
            if (d.Can != null && !d.Can(this, r))
                return (r.Slots[1].Ready && r.BotT < 0.1, false);   // (not now: a press brings the other one up)
            if (dir == 0 && r.BotT < 0.1)
                dir = d.BotDefault;
            if (dir == 0)
                return (false, false);
            r.BotT = Math.Max(r.BotT, 1.0 + BotReact);
            r.BotSee = r.BotT - BotReact;   // (and before the next round)
            return (true, dir < 0);
        }

        const double BotReact = 0.4;

        /// <summary>A number 0..1 that stays the same for this racer and this thing: does it notice, which side it takes.</summary>
        static double Luck(int a, int b) => (uint)((a * 73856093) ^ (b * 19349663) ^ 0x5bd1e995) % 1000u / 1000.0;

        /// <summary>The aim point moved across the road to hl (metres right of the middle there).</summary>
        Vector2 ShiftAim(Vector2 aim, Vector2 at, Func<double, double> to)
        {
            int i = T.RoadDist(at).I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % T.Wp.Count];
            var dir = (b - a).Normalized();
            var right = new Vector2(-dir.Y, dir.X);
            double al = (aim - a).Dot(right);
            return aim + right * (float)(to(al) - al);
        }

        static readonly double[][] BotTaste =
        {
            // guns, boom, dirty, go: the front wants cover, the middle a fight, the back speed and firepower
            new[] { 0.5, 0.4, 1.0, 0.2 }, new[] { 1.0, 1.0, 0.5, 0.6 }, new[] { 0.8, 0.9, 0.2, 1.0 },
        };

        /// <summary>With a free slot: the aim moved to a hook of the next row (or a loose weapon) ahead.</summary>
        Vector2 BotHookAim(KartRacer r, Vector2 pos, Vector2 fw, Vector2 aim)
        {
            var here = T.RoadDist(pos);
            if (FreeSlot(r) == null || here.D > T.W * 0.5 + 1.0)
                return aim;
            var rt = new Vector2(-fw.Y, fw.X);
            KartThing? loose = null;
            double ld = 16.0;
            foreach (var t in Things)
            {
                if (t.Kind != "loose" || (t.Owner == r.Pid && t.Age < LooseLock))
                    continue;
                var d = t.Xz - pos;
                double along = d.Dot(fw);
                if (along > 1.0 && along < ld && Math.Abs(d.Dot(rt)) < 1.5 + along * 0.25 && T.RoadDist(t.Xz).D < T.W * 0.5 - 0.3)
                {
                    ld = along;
                    loose = t;
                }
            }
            if (loose != null)
                return loose.Xz;
            foreach (var t in Things)   // the arms truck: ram it
                if (t.Kind == "truck" && t.Uses > 0 && (t.Xz - pos) is var td && td.Dot(fw) > 0.5 && td.LengthGd() < 26.0 && Math.Abs(td.Dot(rt)) < 6.0)
                    return t.Xz;
            int row = -1;
            double near = BotHookLook;
            foreach (var h in Hooks)
            {
                if (h.Shut)
                    continue;
                var d = new Vector2(h.Pos.X, h.Pos.Z) - pos;
                double along = d.Dot(fw);
                if (along > 1.5 && along < near && Math.Abs(d.Dot(rt)) < T.W && Math.Abs(h.Pos.Y - KartPos(r).Y) < 3.0f && SameStretch(here.I, h.Row))
                {
                    near = along;
                    row = h.Row;
                }
            }
            if (row < 0)
                return aim;
            double sk = BotSk(r);
            KartHook? best = null;
            double bs = -1e9;
            foreach (var h in Hooks)
            {
                if (h.Row != row)
                    continue;
                var d = new Vector2(h.Pos.X, h.Pos.Z) - pos;
                double along = d.Dot(fw);
                if (along < 1.5)
                    continue;
                // how far it must turn for it; how it likes it (sharp drivers choose, sloppy ones take what's near)
                double s = -Math.Abs(d.Dot(rt)) / Math.Max(along, 6.0) * 3.0 + BotTaste[Third(r)][(int)h.Class] * sk * 1.4 + Luck(r.Pid, h.Row * 8 + h.Lane) * 0.3;
                if (!h.Up)
                    s -= h.T * 14.0 > along ? 3.0 : 0.3;
                if (s > bs)
                {
                    bs = s;
                    best = h;
                }
            }
            if (best == null)
                return aim;
            var at = new Vector2(best.Pos.X, best.Pos.Z);
            var to = at - pos;
            if (to.LengthGd() < 9.0)
                return at + to.Normalized() * 2.0f;
            return ShiftAim(aim, at, _ => LatAt(at));
        }

        /// <summary>Is this row on the road's stretch i, or on one hardly bent from it? (round a corner, the way to it is across the
        /// infield)</summary>
        bool SameStretch(int i, int row)
        {
            var b = T.HookRows[row];
            Vector2 d = (T.Wp[(i + 1) % T.Wp.Count] - T.Wp[i]).Normalized(), e = (T.Wp[b.B] - T.Wp[b.A]).Normalized();
            return d.Dot(e) > 0.94;
        }

        double LatAt(Vector2 p)
        {
            int i = T.RoadDist(p).I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % T.Wp.Count];
            var dir = (b - a).Normalized();
            return (p - a).Dot(new Vector2(-dir.Y, dir.X));
        }

        /// <summary>The aim moved round what lies on the road ahead (puddles, fire, mines, fake hooks), if this driver sees it; out
        /// of the way of a rocket or a gun.</summary>
        Vector2 BotThingAim(KartRacer r, Vector2 pos, Vector2 fw, Vector2 aim, bool narrow)
        {
            double sk = BotSk(r);
            var rt = new Vector2(-fw.Y, fw.X);
            KartThing? worst = null;
            double near = BotThingLook;
            foreach (var t in Things)
            {
                if (!ThingTable[t.Kind].Danger)
                    continue;
                var d = t.Xz - pos;
                double along = d.Dot(fw);
                if (along < -0.5 || along > near || Math.Abs(d.Dot(rt)) > t.R + 1.4 + along * 0.15)
                    continue;
                double sees = t.Kind == "decoy" ? 0.25 + 0.55 * sk : 0.45 + 0.5 * sk;
                if (Luck(r.Pid, t.Id) > sees)
                    continue;
                near = along;
                worst = t;
            }
            if (worst != null && !narrow)
            {
                var w = worst;
                double hl = LatAt(w.Xz), need = w.R + 1.5, lim = T.W * 0.5 - 0.9;
                aim = ShiftAim(aim, w.Xz, al =>
                {
                    if (Math.Abs(al - hl) >= need)
                        return al;
                    double side = al >= hl ? 1.0 : -1.0;
                    if (Math.Abs(hl + side * need) > lim && Math.Abs(hl - side * need) <= lim)
                        side = -side;
                    return GdMath.Clamp(hl + side * need, -lim, lim);
                });
            }
            // a rocket coming, or bullets: jink to one side
            if ((RocketAt(r) is { } rk && Luck(r.Pid, rk.Id) < 0.15 + 0.5 * sk) || (r.HeatT > 0.35 && Luck(r.Pid, r.Spun) < 0.3 + 0.5 * sk))
            {
                double side = Luck(r.Pid, (int)(Clock * 0.8)) < 0.5 ? -1.0 : 1.0;
                double lat = LatAt(pos);
                if (Math.Abs(lat) > T.W * 0.3)
                    side = -Math.Sign(lat);
                aim += rt * (float)(side * 3.0);
            }
            // a missile about to land: hard over at the last beep; flames from the kart ahead; someone with a bomb who'd like to share it
            var (ms, mt) = MissileOn(r);
            if (ms != null && mt < 0.5 && Luck(r.Pid, ms.Id) < 0.15 + 0.6 * sk)
                Side(ms.Id, 4.5);
            if (FlamesAhead(r) is { } hot && Luck(r.Pid, hot.Items) < 0.3 + 0.6 * sk)
                Side(hot.Pid, 3.5);
            if (!r.Tough && PoliceBehind(r, 26.0) is { } cop && Luck(r.Pid, cop.Id) < 0.35 + 0.55 * sk)
                aim = ShiftAim(aim, pos, _ => GdMath.Clamp(cop.Wait + (cop.Wait > 0.0 ? -4.4 : 4.4), -T.W * 0.5 + 0.9, T.W * 0.5 - 0.9));   // (out of its lane)
            if (BombOn(r) != null)
            {
                // it's on me: at the nearest kart I can still catch
                KartRacer? near1 = null;
                double nd = 16.0;
                foreach (var o in Racers)
                {
                    if (o == r || o.Fin || o.Kart == null || BombOn(o) != null)
                        continue;
                    var d = new Vector2(KartPos(o).X, KartPos(o).Z) - pos;
                    if (d.Dot(fw) > -1.0 && d.LengthGd() < nd && Math.Abs(KartPos(o).Y - KartPos(r).Y) < 2f)
                    {
                        nd = d.LengthGd();
                        near1 = o;
                    }
                }
                if (near1 != null && !narrow)
                    return new Vector2(KartPos(near1).X, KartPos(near1).Z) + Fwd(near1) * (float)(nd * 0.35);
            }
            else
                foreach (var t in Things)
                    if (t.Kind == "sticky" && RacerOf(t.Target) is { } b && b.Kart != null && Luck(r.Pid, t.Id) < 0.3 + 0.6 * sk)
                    {
                        var d = new Vector2(KartPos(b).X, KartPos(b).Z) - pos;
                        if (d.LengthGd() < 6.0)
                            aim -= rt * (float)((d.Dot(rt) >= 0.0 ? 1.0 : -1.0) * 2.5);
                    }
            return aim;

            void Side(int key, double m)
            {
                double side = Luck(r.Pid, key + 7) < 0.5 ? -1.0 : 1.0, lat = LatAt(pos);
                if (Math.Abs(lat) > T.W * 0.22)
                    side = -Math.Sign(lat);
                aim += rt * (float)(side * m);
            }
        }

        /// <summary>First place under the searchlight: one driver in five lifts and lets second have it.</summary>
        bool BotYields(KartRacer r)
        {
            foreach (var t in Things)
                if (t.Kind == "gunship" && t.Target == r.Pid && t.Age > 2.0 && t.Uses > 0 && Luck(r.Pid, t.Id) < 0.2)
                    foreach (var o in Racers)
                        if (o.Rank == r.Rank + 1 && r.Prog - o.Prog < 15.0)
                            return true;
            return false;
        }
    }
}
