using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>The CPU driver and the timed hazards (port-only): it looks ahead to when it gets there, steers to the open
    /// side of the road, and changes its mind about a shortcut that will be shut.</summary>
    public partial class KartRace
    {
        /// <summary>How far ahead a CPU looks for hazards (m), the least speed it reckons with, the room it leaves (m).</summary>
        public const double BotHazLook = 26.0, BotHazMinSpd = 6.0, BotHazRoom = 1.8;

        /// <summary>The aim point moved to the open side of any main-road hazard that will be on when the kart gets to it.</summary>
        public Vector2 BotHazardAim(Vector2 pos, Vector2 fw, double spd, Vector2 aim)
        {
            double sp = Math.Max(spd, BotHazMinSpd);
            KartHazard? near = null;
            double nearD = BotHazLook;
            var at = Vector2.Zero;
            foreach (var h in T.Hazards)
            {
                if (h.Shortcut >= 0)
                    continue;
                // where it will be when the kart gets there (a rolling one: reckoned from where it is now)
                // (a door: as if right across, whatever moment of its swing the kart meets)
                var door = h.A + h.Turned(1.0) * (float)h.HalfL;
                double d = ((h.Swing != 0.0 ? door : h.Pos(RaceT)) - pos).Dot(fw);
                double t = RaceT + Math.Max(d, 0.0) / sp;
                double reach = (Math.Max(h.R, h.HalfL) + 1.0) / sp;
                var c = h.Swing != 0.0 ? door : h.Pos(t);
                d = (c - pos).Dot(fw);
                if (d < -Math.Max(h.R, h.HalfL) || d >= nearD || pos.DistanceTo(c) > BotHazLook + 6.0 || !h.ActiveDuring(t - reach - 0.2, t + reach + 0.3))
                    continue;
                near = h;
                nearD = d;
                at = c;
            }
            if (near == null)
                return aim;
            // across the road there: how far right of the centre line the hazard and the aim are
            int i = T.RoadDist(at).I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % T.Wp.Count];
            var dir = (b - a).Normalized();
            var right = new Vector2(-dir.Y, dir.X);
            double hl = (at - a).Dot(right);
            double al = (aim - a).Dot(right);
            // (a door: its whole leaf, right across; a box may lie askew to the road: how far it reaches across it)
            double half = near.R > 0.0 ? near.R : near.Swing != 0.0 ? near.HalfL
                : Math.Abs(near.Dir.Dot(right)) * near.HalfL + Math.Abs(new Vector2(-near.Dir.Y, near.Dir.X).Dot(right)) * near.HalfW;
            double need = half + HazGrow + BotHazRoom;
            if (Math.Abs(al - hl) >= need && Math.Abs((pos - a).Dot(right) - hl) >= need)
                return aim;   // (already clear of it)
            // the side it leaves open; a rolling one: behind it, where it has been
            double side = hl > 0.0 ? -1.0 : 1.0;
            var roll = near.B - near.A;
            if (roll.LengthGd() > 1.0 && !near.Sway && !near.Strike)   // (a swinging one, a snake: whichever side is wider when it gets there)
                side = roll.Dot(right) > 0.0 ? -1.0 : 1.0;
            double lim = T.W * 0.5 - 1.0;
            double want = GdMath.Clamp(hl + side * need, -lim, lim);
            return aim + right * (float)(want - al);
        }

        /// <summary>About to turn into a shortcut it chose, and that will be shut while it's on it: the main road for the
        /// rest of this lap.</summary>
        public void BotRethink(KartRacer r, Vector2 pos, double spd, GodotGlobalRandom g)
        {
            for (int k = 0; k < r.ScTake.Count; k++)
            {
                if (!r.ScTake[k])
                    continue;
                var sc = T.Shortcuts[k];
                double d = pos.DistanceTo(sc.Pts[0]);
                if (d > BotHazLook)
                    continue;
                // (still on the way in: nearer the waypoint it turns off at than the shortcut's second point)
                if (pos.DistanceTo(T.Wp[sc.From]) > pos.DistanceTo(sc.Pts[1]))
                    continue;
                double len = d;
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                    len += sc.Pts[i].DistanceTo(sc.Pts[i + 1]);
                double sp = Math.Max(spd, BotHazMinSpd);
                if (!ShortcutShut(k, RaceT + d / sp, RaceT + len / sp + 1.0))
                    continue;
                Reroll(r, g, true);
                r.RouteI = NearestSeg(r.Route, pos);
                Count("sc_shut");
                return;
            }
        }
    }
}
