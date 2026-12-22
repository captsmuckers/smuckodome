using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>NEON CITY, the 2026-12-21 rework of neon.gd (the same wet black night of glowing lines, no longer a loop round a plaza): one long
    /// night out. The course is a Y, three arms with a big place at the end of each: up the boulevard and round a colossal roulette wheel
    /// inside the casino; east through the inside of an arcade machine and round the plaza (or through the velvet lounge, which the power surge
    /// shuts); back down the data tunnel under the middle of town, and round the dance floor of a nightclub in the middle of its set. No road
    /// crosses another (one height per spot). +Z is south, 0 = the street. Metres; every hazard runs off the race clock.</summary>
    public sealed class NeonTrack : KitTrack
    {
        /// <summary>The power surge: every SurgePeriod s, the lights first flicker at SurgePhase, SurgeWarn s of it, SurgeOn s of it.</summary>
        public const double SurgePeriod = 36.0, SurgePhase = 14.0, SurgeWarn = 3.0, SurgeOn = 9.0;
        /// <summary>The waypoints: into the casino and out, into the arcade machine and out of it (the lounge's way in), the lounge's way out (where the
        /// tunnel's ramp starts), the ramp's foot, the foot of the way up, its top, into the club and out.</summary>
        public const int CasinoIn = 1, CasinoOut = 9, ArcadeIn = 13, ArcadeOut = 14, TunnelTop = 23, TunnelBend = 24, TunnelUp = 27, ClubIn = 28, ClubOut = 36;
        /// <summary>The three round places: the roulette wheel, the plaza (its hologram fountain in the middle), the dance floor; the road's radius
        /// round each, and how big the thing in the middle is.</summary>
        public static readonly Vector2 Wheel = V(13.5, -104), RingC = V(122, -22.5), DanceFloor = V(13.5, 88);
        public const double RingR = 22.0, IslandR = 13.0;

        public override double GroundH(Vector2 p)
        {
            var (dip, s) = DipAt(p);
            return dip == null ? 0.0 : -dip.DepthAt(s);
        }

        /// <summary>Round a middle clockwise: the points at these angles from north.</summary>
        static IEnumerable<Vector2> Arc(Vector2 c, params double[] degs)
        {
            foreach (double d in degs)
                yield return V(c.X + RingR * Math.Sin(d * Math.PI / 180.0), c.Y - RingR * Math.Cos(d * Math.PI / 180.0));
        }

        protected override void Define()
        {
            Id = "neon";
            Title = "NEON CITY";
            Blurb = "Neon City: one long night out. Round the roulette wheel, through an arcade machine, down the data tunnel, across the dance floor. When the lights flicker, keep off the edges.";
            W = 12.0;
            Night = true;
            Wp = new List<Vector2> { V(0, 0), V(0, -74) };
            Wp.AddRange(Arc(Wheel, 250, 285, 320, 355, 30, 65, 100));
            Wp.AddRange(new[] { V(27, -76), V(27, -58), V(30, -47), V(40, -37), V(54, -36), V(94, -36) });
            Wp.AddRange(Arc(RingC, 320, 355, 30, 65, 100, 135, 170, 205));
            Wp.AddRange(new[] { V(94, -9), V(52, -9), V(38, -6), V(29, 4), V(27, 18), V(27, 62) });
            Wp.AddRange(Arc(DanceFloor, 70, 105, 140, 175, 210, 245, 280));
            Wp.AddRange(new[] { V(0, 62), V(0, 30) });
            Cps = new List<int> { 0, 4, 7, 10, ArcadeOut, TunnelTop, TunnelUp, 31, 34 };
            Shortcuts = new List<KartShortcut> { Sc("velvet lounge", 5.0, ArcadeOut, TunnelTop, 0.85, 0.4, -1, V(102, -33), V(106, -26), V(106, -18), V(102, -11)) };
            Rooms = new List<KartRoom>
            {
                new KartRoom { Id = "casino", High = 28.0, Floor = Rc(V(-20, -138), V(66, 60)) },
                new KartRoom { Id = "club", High = 24.0, Floor = Rc(V(-20, 60), V(66, 62)) },
            };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "casino_in", A = V(-13, -78), B = V(9, -78) }, new KartOpening { Id = "casino_out", A = V(18, -78), B = V(40, -78) },
                new KartOpening { Id = "club_in", A = V(17.5, 60), B = V(36.5, 60) }, new KartOpening { Id = "club_out", A = V(-10, 60), B = V(10, 60) },
            };
            Dips = new List<KartDip> { new KartDip { Id = "data_tunnel", HalfW = 9.5, S0 = LapAt(TunnelTop, 0.0) + 2.0, S1 = LapAt(ClubIn, 0.0) - 3.0 } };
            Shells = new List<KartShell> { new KartShell { Id = "arcade", S0 = LapAt(ArcadeIn, 0.04), S1 = LapAt(ArcadeIn, 0.92), HalfW = 10.0, High = 14.0 } };
            Pads = new List<KartPad> { PadAt(0, 0.3), PadS(31), PadAt(9, 0.55), PadS(712), PadAt(37, 0.4), JumpS(282) }   /* (over the second row of bats) */;
            BoxRows = new List<BoxRow> { R(12, 13, 0.5), R(20, 21, 0.5), R(25, 26, 0.5), R(36, 37, 0.2) };
            RowCands = new List<RowCand> { C(12, 13, 0.5, 0), C(20, 21, 0.5, 0), C(25, 26, 0.5, 0), C(36, 37, 0.2, 0), C(16, 17, 0.5, 0), C(1, 2, 0.4, 0),
                C(28, 29, 0.5, 0), C(8, 9, 0.6, 0), C(0, 1, 0.85, 0) };
            CurbProps = new List<CurbProp> { P(0, 0.55, 1.0), P(9, 0.2, -1.0), P(12, 0.5, 1.0) };
            NoScenery = new List<Rect2> { Rooms[0].Floor, Rooms[1].Floor };
            DefineHazards();
            DefineSlots();
        }

        /// <summary>It stays: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        void Hop(string id, double r, double period, double phase, double warn, double on, string effect, params Vector2[] spots)
            => Hazards.Add(new KartHazard { Id = id, A = spots[0], B = spots[0], Spots = spots, R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>A pixel bug: it marches from side to side of the arcade machine a step at a time, two steps off at each end, for ever.</summary>
        void Bug(double t, int start)
        {
            var lats = new[] { -8.0, -5.0, -2.6, 0.0, 2.6, 5.0, 8.0, 5.0, 2.6, 0.0, -2.6, -5.0 };
            var spots = new Vector2[lats.Length];
            for (int k = 0; k < lats.Length; k++)
                spots[k] = On(ArcadeIn, t, lats[(k + start) % lats.Length]);
            Hop("pixel_bug", 1.2, 0.9, 0.0, 0.4, 0.5, "spin", spots);
        }

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "power_surge", Period = SurgePeriod, Phase = SurgePhase, Warn = SurgeWarn, On = SurgeOn };
            // the boulevard: a hologram as tall as the towers puts a foot down here, then there (karts skid on the light)
            Hop("hologram", 2.3, 4.0, 1.0, 1.2, 2.2, "slick", On(0, 0.45, 3.0), On(0, 0.55, -3.0), On(0, 0.5, 3.0), On(0, 0.6, -3.0));
            // the casino: the ball goes round the wheel against the karts, on the outside, from the way out to the way in, and drops; coins all over
            // the way out
            var from = Wheel + V(Math.Sin(105.0 * Math.PI / 180.0), -Math.Cos(105.0 * Math.PI / 180.0)) * (float)(RingR + 3.5);
            Hazards.Add(new KartHazard { Id = "roulette_ball", A = from, B = from, Hub = Wheel, Turn = -210.0, R = 1.5, Period = 13.0, Phase = 0.0, Warn = 1.5, On = 10.0 });
            Slab("jackpot", 9, 0.75, 3.0, 6.0, 4.8, 8.0, 2.0, 1.4, 3.6, "slick");
            // the arcade machine: two rows of bugs
            Bug(0.25, 0);
            Bug(0.8, 5);
            // the plaza: the neon dragon comes low over the road from side to side, nose first (the rest of it is up in the air)
            Vector2 da = On(18, 0.5, -11.0), db = On(18, 0.5, 11.0);
            Hazards.Add(new KartHazard { Id = "neon_dragon", A = da, B = db, R = 1.4, Period = 8.0, Phase = 1.0, Warn = 1.6, On = 3.6 });
            // the data tunnel: packets of light down one side and then the other; a wall of fire over one half and then the other
            foreach (var (side, phase) in new[] { (1.0, 0.0), (-1.0, 3.0) })
            {
                Vector2 a = On(TunnelTop, 0.98, side * 2.7), b = On(TunnelTop, 0.12, side * 3.4);
                Hazards.Add(new KartHazard { Id = "packet", A = a, B = b, Dir = (b - a).Normalized(), HalfL = 2.4, HalfW = 0.9, Period = 6.0, Phase = phase, Warn = 1.5, On = 2.6 });
            }
            for (int k = 0; k < 2; k++)
                Slab("firewall", 26, 0.6, k == 0 ? -3.1 : 3.1, 1.6, 5.0, 6.0, 1.0 + 3.0 * k, 1.2, 1.7);
            // the club: the floor lights up under one half of the road and then the other, to the beat; somebody drops a tray
            for (int k = 0; k < 2; k++)
                Slab("dance_floor", 31, 0.5, k == 0 ? -3.1 : 3.1, 10.0, 5.0, 4.0, 2.0 * k, 0.9, 1.1);
            Hop("champagne", 2.0, 5.0, 1.0, 1.2, 3.0, "slick", On(33, 0.6, 3.0), On(34, 0.5, -3.0), On(33, 0.5, -3.0), On(34, 0.6, 3.0));
            // the surge: the lounge's shutters come down; the glowing lines along the road go live, one side at a time; signs blow off the walls
            var l = new List<Vector2>(Shortcuts[0].Pts);
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "shutters", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = SurgePeriod, Phase = SurgePhase, Warn = SurgeWarn, On = SurgeOn });
            foreach (var (seg, t, side, along, k) in new[] { (0, 0.18, 1.0, 14.0, 0.0), (10, 0.5, -1.0, 9.0, 0.6), (11, 0.6, 1.0, 9.0, 1.4), (24, 0.5, -1.0, 9.0, 1.0), (36, 0.6, -1.0, 12.0, 2.0) })
                Slab("live_line", seg, t, side * 4.0, along, 3.6, SurgePeriod, SurgePhase + k, SurgeWarn, SurgeOn - k);
            var fall = new[]
            {
                new[] { On(15, 0.6, -3.0), On(15, 0.6, 3.0), On(15, 0.5, -3.0) }, new[] { On(20, 0.5, 3.0), On(20, 0.5, -3.0), On(20, 0.6, 3.0) },
                new[] { On(37, 0.7, 3.0), On(37, 0.7, -3.0), On(37, 0.75, 3.0) }, new[] { On(0, 0.85, -3.0), On(0, 0.85, 3.0), On(0, 0.8, -3.0) },
            };
            for (int k = 0; k < fall.Length; k++)
                Hop("falling_sign", 2.1, SurgePeriod, SurgePhase + 1.6 + 1.3 * k, 1.6, 2.4, "spin", fall[k]);
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("neon_dragon", "neon_dragon", 1, 26.0, 2.4, 2.2, "a parade dragon made of light tubes; sleeps wound round the plaza's fountain, loops low over the road nose first and up into the video wall, its body arching high behind it"),
                new KartSlot("hologram_dancer", "hologram", 1, 6.0, 30.0, 6.0, "a see-through dancer as tall as the towers; one foot at a time comes down on the boulevard; blows a kiss between steps"),
                new KartSlot("pixel_bug", "pixel_bug", 2, 2.6, 2.6, 2.6, "chunky cubes, two frames of walking; one step every 0.9 s with a blip, faster music in the surge"),
                new KartSlot("croupier", "roulette_ball", 1, 0.6, 2.0, 0.6, "on a stand in the middle of the wheel with a rake twice his height; no more bets"),
                new KartSlot("gambler", "jackpot", 14, 0.5, 1.8, 0.6, "at the machines along the casino's walls; on hands and knees after the coins when it pays out"),
                new KartSlot("lilith", "", 1, 0.5, 1.8, 0.5, "on SMUCKO'S big screen over the casino's door, pouring something red; winks at the leader"),
                new KartSlot("dj", "dance_floor", 1, 0.6, 2.0, 0.6, "a cat-headed helmet, one hand in the air, in a booth over the middle of the floor"),
                new KartSlot("clubber", "dance_floor", 40, 0.5, 1.8, 0.6, "packed round the island and behind the rails, all on the beat; arms up for every kart"),
                new KartSlot("waiter", "champagne", 1, 0.5, 1.8, 0.6, "tray over his head, wrong place every time"),
                new KartSlot("bouncer", "", 4, 0.8, 2.1, 0.8, "two at each big door, arms folded, checking karts against a list"),
                new KartSlot("lounge_host", "shutters", 1, 0.5, 1.9, 0.6, "holds the velvet curtain open; slams the shutters in the surge"),
                new KartSlot("street_crowd", "", 24, 0.5, 1.8, 0.6, "under see-through umbrellas on the pavements, lit from below by their phones"),
                new KartSlot("police_drone", "", 3, 1.2, 0.5, 1.2, "over the leader with a searchlight and a fine to deliver; never lands"),
                new KartSlot("alley_cat", "", 5, 0.6, 0.4, 0.2, "on the signs and the bins; eyes light up in the headlights"),
            };
        }

        /// <summary>The hazards that are always about: every spot they take, and the ball all its way round.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
            {
                if (h.Turn != 0.0)
                    for (int i = CasinoIn + 1; i < CasinoOut - 1; i++)
                        o.Add((Wp[i], Wp[i + 1]));
                else if (h.Spots != null && h.Period < SurgePeriod)
                    foreach (var p in h.Spots)
                        o.Add((p, p));
                else if (h.Spots == null)
                    o.Add((h.A, h.B));
            }
            return o;
        }
    }
}
