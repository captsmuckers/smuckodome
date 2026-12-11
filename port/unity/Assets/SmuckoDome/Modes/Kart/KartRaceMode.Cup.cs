using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The cup flow on the server (kart_race.gd:866-994): a cup race just ended (Core <see cref="KartRace.CupRaceOver"/>:
    /// points by place, the standings), the board to everyone for STANDINGS_T, then the cup's next race loads (the same
    /// reload a practice round uses; the pre-match screen goes straight on), the grid in reverse order of the points. The
    /// standings board itself (standings_ui.gd) is card P4-KART-25 (PC): every peer keeps <see cref="LastStandings"/>.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>kart_race.gd:868-905 _cup_race_over + the board to everyone (:902-905).</summary>
        void CupRaceOverNow()
        {
            var R = Race!;
            if (CupState == null || CupState.Scored.Contains(CupState.Race))
                return;
            foreach (var kv in Scoring.PlayTime)
                R.PlayTime[kv.Key] = kv.Value;
            R.Practicing = Practicing;
            R.CupRaceOver();
            if (R.State == "standings" && R.LastStandings != null)
            {
                OnStandings(R.LastStandings);
                var m = new KartStandingsMsg { S = R.LastStandings };
                foreach (int pid in Game.Net.Audience)
                    if (pid != 1)
                        Game.Net.ToPeer(pid, m, Delivery.Reliable);
            }
        }

        /// <summary>kart_race.gd:946-952 _c_standings: every screen keeps the board's data (the board UI: KART-25, PC).</summary>
        void OnStandings(KartStandings s)
        {
            Bump("standings");
            LastStandings = s;
            BoardFrom(s);   // (P4-KART-25: the board's rows, mine highlighted)
        }

        /// <summary>kart_race.gd:932-943 _next_race: load the cup's next race ("&lt;cup&gt;@&lt;race&gt;"); the pre-match screen's
        /// `switching` starts it straight away, no second pre-match screen.</summary>
        void NextRace()
        {
            var R = Race!;
            R.State = "next";
            string key = GdFormat.F("%s@%d", CupState!.Id, (long)(CupState.Race + 1));
            Gs.ReplayLevel = key;
            if (Gs.PrematchOn && Gs.PrematchN != null)
            {
                Gs.PrematchN.Clock.Switching = true;
                Gs.PrematchN.Carry = 0;
            }
            Game.Roster.LogLine(GdFormat.F("Cup %s: next race %s", CupState.Id, key));
            Game.RequestMode(Gs.ModeId);
        }

        /// <summary>kart_race.gd:958-969 _cup_grid: races 2-4, the grid in reverse order of the standings (the leader
        /// starts at the back).</summary>
        void CupGrid()
        {
            if (CupState == null || CupState.Race == 0)
                return;
            var order = new List<Racer>(Racers);
            GdSort.Custom(order, (a, b) => CupState.Pts.Get(a.R.Pid.ToString(), 0L) < CupState.Pts.Get(b.R.Pid.ToString(), 0L));
            for (int i = 0; i < order.Count; i++)
            {
                var g = T!.GridPos(i);
                Place(order[i], new Vec2(g.X, g.Z));
                order[i].Kart.Position = T.G3(new Vec2(g.X, g.Z), 0.9);
                order[i].Kart.Rotation = Quat.Identity;
                order[i].R.Rank = i;
            }
        }

        /// <summary>kart_race.gd:3093-3097 _place: a kart put somewhere upright and still.</summary>
        void Place(Racer r, Vec2 at)
        {
            ResetBody(r.Kart, T!.G3(at, 0.9));
            r.Kart.Velocity = Vec3.Zero;
            r.StuckT = 0.0;
        }
    }
}
