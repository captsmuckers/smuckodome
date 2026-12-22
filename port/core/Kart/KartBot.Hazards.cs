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
        public const double BotHazLook = 38.0, BotHazMinSpd = 6.0, BotHazRoom = 2.1;

        /// <summary>Where p is by the main road: metres round the lap, metres right of its centre line, which way right is.</summary>
        (double S, double Lat, Vector2 Right) OnRoad(Vector2 p)
        {
            int i = T.RoadDist(p).I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % T.Wp.Count];
            var d = (b - a).Normalized();
            var right = new Vector2(-d.Y, d.X);
            return (GdMath.Lerp(T.Cum[i], T.Cum[i + 1], KartTrack.Seg(p, a, b).T), (p - a).Dot(right), right);
        }

        /// <summary>The aim point moved to the open side of any main-road hazard that will be on when the kart gets to it (by the
        /// road, not as the crow flies: most of them are in a bend).</summary>
        public Vector2 BotHazardAim(KartRacer r, Vector2 pos, double spd, Vector2 aim)
        {
            double sp = Math.Max(spd, BotHazMinSpd);
            KartHazard? near = null;
            double nearD = BotHazLook, nearT = 0.0;
            var at = Vector2.Zero;
            var me = OnRoad(pos);
            foreach (var h in T.Hazards)
            {
                // (a door: as if right across, whatever moment of its swing the kart meets)
                var door = h.A + h.Turned(1.0) * (float)h.HalfL;
                var c = h.Swing != 0.0 ? door : h.Pos(RaceT);
                if (h.Shortcut >= 0 || pos.DistanceTo(c) > BotHazLook + 14.0)
                    continue;
                // where it will be when the kart gets there (a rolling one: reckoned from where it is now)
                double long_ = Math.Max(h.R, h.HalfL), d = Ahead(OnRoad(c).S);
                double t = RaceT + Math.Max(d, 0.0) / sp;
                if (h.Swing == 0.0 && h.A != h.B)
                {
                    c = h.Pos(t);
                    d = Ahead(OnRoad(c).S);
                    t = RaceT + Math.Max(d, 0.0) / sp;
                }
                double reach = (long_ + 1.0) / sp;
                if (d < -long_ || d >= nearD || !h.ActiveDuring(t - reach - 0.25, t + reach + 0.35))
                    continue;
                near = h;
                nearD = d;
                nearT = t;
                at = h.Swing != 0.0 ? door : h.Pos(t);
            }
            if (near == null)
                return aim;
            double Ahead(double s)
            {
                double d = GdMath.FPosMod(s - me.S, T.LapLen);
                return d > T.LapLen * 0.5 ? d - T.LapLen : d;
            }
            // across the road: how far right of the centre line the hazard and the aim are
            var hz = OnRoad(at);
            var to = OnRoad(aim);
            // (a door: its whole leaf, right across; a box may lie askew to the road: how far it reaches across it)
            double half = near.R > 0.0 ? near.R : near.Swing != 0.0 ? near.HalfL
                : Math.Abs(near.Dir.Dot(hz.Right)) * near.HalfL + Math.Abs(new Vector2(-near.Dir.Y, near.Dir.X).Dot(hz.Right)) * near.HalfW;
            double need = half + HazGrow + BotHazRoom;
            double lim = T.W * 0.5 - 0.8;
            // whichever side is wider as the kart goes by (a crossing one moves on meanwhile), the nearer one if there's little in it
            double want = 0.0, best = -1e9;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double w = GdMath.Clamp(hz.Lat + side * need, -lim, lim), room = 99.0;
                foreach (double dt in new[] { -0.3, 0.0, 0.3 })
                {
                    double lat = near.Swing != 0.0 ? hz.Lat : (near.Pos(nearT + dt) - at).Dot(hz.Right) + hz.Lat;
                    room = Math.Min(room, (w - lat) * side - half);
                }
                double score = Math.Min(room, HazGrow + BotHazRoom) - Math.Abs(w - me.Lat) * 0.12;
                if (score <= best)
                    continue;
                best = score;
                want = w;
            }
            if (Math.Abs(to.Lat - hz.Lat) >= need && Math.Abs(me.Lat - hz.Lat) >= need - 0.5 && (to.Lat - hz.Lat) * (want - hz.Lat) > 0.0 && (me.Lat - hz.Lat) * (want - hz.Lat) > 0.0)
                return aim;   // (already clear of it)
            return aim + to.Right * (float)(want - to.Lat);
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
