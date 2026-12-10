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
        public void CrowdDied(DlZed d, int by, string how, Vector2 push) => throw new NotImplementedException();

        /// <summary>game.gd:4284-4294</summary>
        public void CeoDown(int by) => throw new NotImplementedException();

        /// <summary>game.gd:6842-6858 "", "radio", "panic" or "muffled".</summary>
        public string VoiceFx(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:6885-6896 {"round": ..., "kills": ...}.</summary>
        public GdDict<string, DlRecordRow> RecordsStats() => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:4047 _reply_all(d, by) (card P4-DL-19).</summary>
        public virtual void ReplyAll(DlZed d, int by) => throw new NotImplementedException();
        /// <summary>game.gd _maybe_drop(d) (card P4-DL-25).</summary>
        public virtual void MaybeDrop(DlZed d) => throw new NotImplementedException();
    }
}
