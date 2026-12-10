using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>One records row of records_stats (game.gd:6885-6896): label, fmt, prefix / suffix ("" = none), by pid.</summary>
    public sealed class DlRecordRow
    {
        public string Label = "";
        public string Fmt = "int";
        public string? Prefix;
        public string? Suffix;
        public GdDict<int, int> By = new GdDict<int, int>();
    }

    /// <summary>
    /// Card P4-DL-20: coworker deaths and the per-player voice / records: crowd_died 4262-4281, _ceo_down 4284-4294,
    /// voice_fx 6842-6858, records_stats 6885-6896 (_mark / _send_marks 4228-4252 are DeadlineRules.Hits.cs and the
    /// engine; results_text / extra_results 6862-6931 need the round machine's award(): engine mode, P4-DL-32).
    /// _reply_all (card 19) and _maybe_drop (card 25) are called through <see cref="DlSeams"/>-style hooks below.
    /// Golden: deadline_deaths/deaths, voice, records (tools/port_export/deadline_deaths.gd, card P4-DL-11); gate:
    /// DeadlineDeathsTests.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:4262-4281 (one randf_range for the sound's pitch; a MANAGER rolls randf for a keycard).</summary>
        public void CrowdDied(DlZed d, int by, string how, Vector2 push)
        {
            S.StatKills += 1;
            double sc = CrowdTables.Kinds[d.K].Scale;
            Host.Sound("dl_zdeath", new Vector3((float)d.X, 1.0f, (float)d.Z), 0.6 + 0.4 * sc,
                GdMath.Clamp(1.25 - 0.3 * sc, 0.6, 1.2) * Rand.RandfRange(0.92, 1.08));
            S.LastKill = new Vector2((float)d.X, (float)d.Z);
            if (d.K == (int)ZKind.Ceo)
                CeoDown(by);
            if (d.K == (int)ZKind.Reply)
                Seams.ReplyAll(d, by);
            if (d.Grab != 0 && S.Pl.Has(d.Grab))
                S.Pl[d.Grab].GrabbedBy = 0;
            if (how != "drop" && how != "lab")
                Seams.MaybeDrop(d);
            if (d.K == (int)ZKind.Manager && S.Egg.Dropped < 3 && (Rand.Randf() < 0.34 || Host.Lab == "deadline_egg")
                && Floor.RoomAt(d.X, d.Z) >= 0)
            {
                S.Egg.Dropped = S.Egg.Dropped + 1;
                S.Drops.Add(new DlDrop { K = DeadlineTables.Drops.Length, Pos = new Vector2((float)d.X, (float)d.Z), T = 60.0 });
            }
            if (by > 0 && S.Pl.Has(by))
            {
                S.Pl[by].Kills = S.Pl[by].Kills + 1;
                Earn(by, DeadlineTables.KillPay.Get(how, 60));
                Mark(by, how == "head" ? 3 : 2);
            }
        }

        /// <summary>game.gd:4284-4294</summary>
        public void CeoDown(int by)
        {
            foreach (var kv in S.Pl)
            {
                if (kv.Value.St == DlSt.Up)
                    Earn(kv.Key, 1000);
                if (kv.Value.St != DlSt.Out)
                    kv.Value.FreeSpin = kv.Value.FreeSpin + 1;
            }
            S.StatCeo = S.StatCeo + 1;
            Host.Announce("PATIENT ZERO IS DOWN!", true);
            double x = Crowd.Z.TryGetValue(S.CeoId, out var ceo) ? ceo.X : 0.0;
            Host.Boom(0, new Vector3((float)x, 1.5f, 0f), "paper");
        }

        /// <summary>game.gd:6842-6858 "", "radio", "panic" or "muffled".</summary>
        public string VoiceFx(int pid)
        {
            if (!S.Pl.TryGetValue(pid, out var s))
                return "";
            if (S.Now < s.PaT)
                return "radio";
            if (S.Now - s.SpeakT < 0.4)
                return "radio";
            switch (s.St)
            {
                case DlSt.Down:
                    return "panic";
                case DlSt.Bench:
                case DlSt.Hire:
                    return "muffled";
                case DlSt.Out:
                    return "radio";
            }
            return "";
        }

        /// <summary>game.gd:6885-6896 {"round": ..., "kills": ...}.</summary>
        public GdDict<string, DlRecordRow> RecordsStats()
        {
            var rnd = new GdDict<int, int>();
            var kills = new GdDict<int, int>();
            foreach (var kv in S.Pl)
            {
                int best = kv.Value.Best;
                if (kv.Value.St == DlSt.Up || kv.Value.St == DlSt.Down)
                    best = Math.Max(best, S.RoundNo);
                if (best > 0)
                    rnd[kv.Key] = best;
                kills[kv.Key] = kv.Value.Kills;
            }
            var o = new GdDict<string, DlRecordRow>();
            o["round"] = new DlRecordRow { Label = "Highest round", Fmt = "int", Prefix = "ROUND ", By = rnd };
            o["kills"] = new DlRecordRow { Label = "Most kills in a shift", Fmt = "int", Suffix = " kills", By = kills };
            return o;
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:4047 _reply_all(d, by) (card P4-DL-19).</summary>
        public virtual void ReplyAll(DlZed d, int by) => R.ReplyAll(d, by);
        /// <summary>game.gd _maybe_drop(d) (card P4-DL-25).</summary>
        public virtual void MaybeDrop(DlZed d) => R.MaybeDrop(d);
    }
}
