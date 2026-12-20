using System.Collections.Generic;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>Per-stage time limits (seconds). A stage over its limit counts as a timeout.</summary>
    public sealed record StageLimits
    {
        public double Stt { get; init; } = 6;
        /// <summary>Both LLM calls together, retries included.</summary>
        public double Llm { get; init; } = 12;
        /// <summary>Time to the first streamed audio chunk.</summary>
        public double TtsFirstAudio { get; init; } = 4;
        /// <summary>Whole line synthesis, as a multiple of the audio length (1.0 = real time) plus a fixed allowance.</summary>
        public double TtsRealTime { get; init; } = 1.25;
        public double TtsAllowance { get; init; } = 2;
        public double Lipsync { get; init; } = 5;
    }

    /// <summary>
    /// Watches stage outcomes and says when to step down a rung (TierPlanner.StepDown): when one stage fails or times
    /// out <see cref="ConsecutiveLimit"/> times in a row, or in <see cref="WindowBad"/> of its last <see cref="Window"/>
    /// runs. A step-down resets the counters. Engine-free; the service reports, the launcher acts.
    /// </summary>
    public sealed class StageGovernor
    {
        public const int ConsecutiveLimit = 3;
        public const int Window = 6;
        public const int WindowBad = 4;

        public readonly StageLimits Limits;
        readonly Dictionary<string, int> _streak = new Dictionary<string, int>();
        readonly Dictionary<string, Queue<bool>> _recent = new Dictionary<string, Queue<bool>>();

        public StageGovernor(StageLimits? limits = null) { Limits = limits ?? new StageLimits(); }

        /// <summary>The stage that tripped, or "" when all is well.</summary>
        public string Tripped { get; private set; } = "";

        public bool ShouldStepDown => Tripped != "";

        /// <summary>Records one run of a stage ("stt", "llm", "tts", "lipsync"). Returns true if it was within limits.</summary>
        public bool Report(string stage, bool ok)
        {
            _streak[stage] = ok ? 0 : (_streak.TryGetValue(stage, out int s) ? s : 0) + 1;
            if (!_recent.TryGetValue(stage, out var q))
                _recent[stage] = q = new Queue<bool>();
            q.Enqueue(!ok);
            while (q.Count > Window)
                q.Dequeue();
            int bad = 0;
            foreach (var b in q)
                if (b) bad++;
            if (Tripped == "" && (_streak[stage] >= ConsecutiveLimit || bad >= WindowBad))
                Tripped = stage;
            return ok;
        }

        public bool ReportTime(string stage, double seconds, double limit) => Report(stage, seconds <= limit);

        public bool TtsOk(double firstAudioS, double totalS, double audioS) =>
            firstAudioS <= Limits.TtsFirstAudio && totalS <= audioS * Limits.TtsRealTime + Limits.TtsAllowance;

        public void Reset()
        {
            _streak.Clear();
            _recent.Clear();
            Tripped = "";
        }
    }
}
