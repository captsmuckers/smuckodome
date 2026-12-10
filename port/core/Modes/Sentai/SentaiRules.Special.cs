using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B3 (port/PHASE4.md P4-SEN-10): the colour specials and the squad helpers (colour, target, the
    /// kaiju tiring, people's share and weight, presence, sync, the final form out) and the heroes' voice lines.</summary>
    public static partial class SentaiRules
    {
        /// <summary>_people_share(sq): the share of people among the squad's present heroes.</summary>
        public static double PeopleShare(SentaiState s, int sq)
        {
            if (sq < 0 || sq >= s.SQ.Count)
                return 0.0;
            var ids = Present(s, s.SQ[sq].Ids);
            if (ids.Count == 0)
                return 0.0;
            return (double)ids.Count(q => Person(s, q)) / ids.Count;
        }

        /// <summary>_squad_w(sq): the squad's weight for the kaiju's HP: bots 1, people PERSON_W, the mean.</summary>
        public static double SquadW(SentaiState s, int sq)
        {
            if (sq < 0 || sq >= s.SQ.Count)
                return 1.0;
            var ids = Present(s, s.SQ[sq].Ids);
            if (ids.Count == 0)
                return 1.0;
            double w = 0.0;
            foreach (int pid in ids)
                w += Person(s, pid) ? PersonW : 1.0;
            return w / ids.Count;
        }

        /// <summary>_person(pid): a person plays this hero (not a filler, a --bot client or the lab host the bots drive).</summary>
        public static bool Person(SentaiState s, int pid)
        {
            if (s.LabPeople.Has(pid))
                return true;
            if (s.Fill.Contains(pid) || (s.NetPlayers.TryGetValue(pid, out var np) && np.Bot) || (s.LabHostBot && pid == 1))
                return false;
            return s.NetPlayers.Has(pid);
        }

        /// <summary>_present(ids): the ones with a body.</summary>
        public static List<int> Present(SentaiState s, IEnumerable<int> ids) => ids.Where(q => Pl(s, q) != null).ToList();

        /// <summary>_hero_color(pid): the hero's colour (white for anyone else).</summary>
        public static Rgba HeroColor(SentaiState s, int pid)
            => s.HR.TryGetValue(pid, out var h) ? Pal[h.Sq % 2][h.Ci] : Rgba.White;

        public static void Special(SentaiState s, int pid) => throw new NotImplementedException("P4-SEN-10");

        public static int TargetOf(SentaiState s, int k) => throw new NotImplementedException("P4-SEN-10");

        /// <summary>tire(k): the kaiju's damage multiplier: 1 until TIRE's time into the phase, then up 1 per ramp,
        /// times the share of people in its squad.</summary>
        public static double TireOf(SentaiState s, SentaiKaiju k)
        {
            var tr = Tire[KPhase(k) - 1];
            return 1.0 + Math.Max(0.0, k.Pt - tr[0]) / tr[1] * PeopleShare(s, k.Sq);
        }

        public static bool SyncOk(SentaiState s, SentaiSquad q, List<int> ids, double win) => throw new NotImplementedException("P4-SEN-10");

        public static bool FinalOut(SentaiState s) => throw new NotImplementedException("P4-SEN-10");

        /// <summary>_hero_vo(pid, line, delay) (game.gd:2699-2715): a hero's own line in their colour's voice, from
        /// where they stand: "call" (roll call), "sp" (the special's name), "kiai", "yatta", "nani". The second squad's
        /// voices sit a touch lower.</summary>
        public static void HeroVo(SentaiState s, int pid, string line, double delay = 0.0)
        {
            var p = Pl(s, pid);
            if (p == null || !s.HR.TryGetValue(pid, out var h))
                return;
            int sq = h.Sq % 2;
            int ci = h.Ci;
            string ev;
            switch (line)
            {
                case "call": ev = "st_vo_call_" + ColorNames[sq][ci].ToLowerInvariant(); break;
                case "sp": ev = "st_vo_sp_" + ColorNames[sq][ci].ToLowerInvariant(); break;
                default: ev = "st_vo_" + Voice[ci] + "_" + line; break;
            }
            SndLater(s, delay, ev, p.Pos + Up * 1.4f, 1.0, sq == 1 && ci != 5 ? 0.96 : 1.0);
        }
    }
}
