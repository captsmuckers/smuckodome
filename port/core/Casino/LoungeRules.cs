using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>lounge.gd:72 one seat's rule data: its kind ("stool", "club", "booth"), facing (yaw, degrees) and seat
    /// height. (Its position and stand-up offset are layout, left out.)</summary>
    public sealed record LoungeSeat(string Kind, double Yaw, double H);

    /// <summary>
    /// scripts/lobby/casino/lounge.gd: THE LOUNGE (card L1-39 lounge, ported). No gambling: the seats (who may sit
    /// where) and the jukebox's cooldown.
    /// Left out: the seat positions and stand-out offsets, seat_xf, stand_spot, facing_of, play_zone (geometry); the
    /// click/{jump} handling in tick and _sync (they need the buttons and the casino's seats); the look; networking.
    /// </summary>
    public static class LoungeRules
    {
        /// <summary>lounge.gd:10 the body's origin above the seat top while sitting.</summary>
        public const double SitUp = 0.32;
        /// <summary>lounge.gd:11 and this far back on the seat.</summary>
        public const double SitBack = 0.04;
        /// <summary>lounge.gd:12 standing up puts you this far in front of the seat.</summary>
        public const double StandOut = 0.95;
        /// <summary>lounge.gd:13 SEAT_H.</summary>
        public static double SeatH(string kind) => kind == "stool" ? 0.8 : (kind == "club" ? 0.45 : 0.48);
        /// <summary>lounge.gd:15 seconds between songs changed at the jukebox (anyone's).</summary>
        public const double JukeGap = 6.0;

        /// <summary>lounge.gd:40-42 _look: the yaw (degrees) that faces from -&gt; to (Godot -Z forward; float32 vectors).</summary>
        public static double Look(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return GdMath.RadToDeg(Math.Atan2(-d.X, -d.Z));
        }

        static List<LoungeSeat>? _seats;

        /// <summary>lounge.gd:48-77 seats(): the 19 seats in order (EARL'S rail stools, the counter return, THE SNUG's
        /// booth, the jukebox corner, then the back room's chairs facing the derby track and the craps pit).</summary>
        public static List<LoungeSeat> Seats()
        {
            if (_seats != null)
                return _seats;
            var s = new List<LoungeSeat>();
            for (int k = 0; k < 5; k++)
                s.Add(new LoungeSeat("stool", -90.0, SeatH("stool")));
            for (int k = 0; k < 3; k++)
                s.Add(new LoungeSeat("stool", 180.0, SeatH("stool")));
            for (int k = 0; k < 2; k++)
            {
                s.Add(new LoungeSeat("booth", 180.0, SeatH("booth")));
                s.Add(new LoungeSeat("booth", 0.0, SeatH("booth")));
            }
            s.Add(new LoungeSeat("club", 180.0, SeatH("club")));
            s.Add(new LoungeSeat("club", 0.0, SeatH("club")));
            s.Add(new LoungeSeat("club", -90.0, SeatH("club")));
            var race = new Vector3(-7.5f, 0, 26.2f);
            foreach (var o in new[] { new Vector3(-3.7f, 0, 28.7f), new Vector3(-5.1f, 0, 29.45f) })
                s.Add(new LoungeSeat("club", Look(o, race), SeatH("club")));
            var pit = new Vector3(-9.0f, 0, 17.2f);
            foreach (var o in new[] { new Vector3(-14.1f, 0, 13.25f), new Vector3(-14.15f, 0, 14.6f) })
                s.Add(new LoungeSeat("club", Look(o, pit), SeatH("club")));
            _seats = s;
            return s;
        }

        /// <summary>lounge.gd:97-98 seat_count.</summary>
        public static int SeatCount() => Seats().Count;

        /// <summary>lounge.gd:231 (tick) the jukebox cooldown runs down: maxf(0.0, cd - dt).</summary>
        public static double JukeTick(double cd, double dt) => Math.Max(0.0, cd - dt);

        /// <summary>lounge.gd:283-291 next_song: "" = the music moves on (the cooldown restarts at JUKE_GAP), "wait" = too soon.</summary>
        public static string NextSong(ref double cd)
        {
            if (cd > 0.0)
                return "wait";
            cd = JukeGap;
            return "";
        }

        /// <summary>lounge.gd:259-274 sit_down: "" = seated; else "seat" (no such seat), "seated" (sitting at another
        /// table, or this seat is someone's), "busy" (in a vehicle or knocked down), "taken" (casino.sit refused).
        /// <paramref name="seatedTid"/> = the table the player sits at ("" = none); <paramref name="seatTaken"/> = someone
        /// sits in seat i; <paramref name="sitOk"/> = what casino.sit answers. <paramref name="movedOver"/> = stood up
        /// from another lounge seat first; <paramref name="syncT"/> becomes 1.0 on a sit.</summary>
        public static string SitDown(int i, string seatedTid, bool seatTaken, bool busy, bool sitOk, out bool movedOver, ref double syncT)
        {
            movedOver = false;
            if (i < 0 || i >= SeatCount())
                return "seat";
            if (seatedTid != "")
            {
                if (seatedTid != "lounge" || seatTaken)
                    return "seated";
                movedOver = true;
            }
            if (busy)
                return "busy";
            if (!sitOk)
                return "taken";
            syncT = 1.0;
            return "";
        }
    }
}
