using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SmuckoDome.Core.Bartender
{
    public interface ITts { Task<TtsResult> SynthAsync(string text, CancellationToken ct); }
    public interface IStt { Task<string> TranscribeAsync(byte[] wav, CancellationToken ct); }
    public interface ILipsync { List<MouthCue> Cues(string wavPath, string? dialogText); }

    /// <summary>The clone voice on a tts-server ("" = the model's default voice).</summary>
    public sealed class QwenVoice : ITts
    {
        readonly QwenTtsHttp _tts;
        readonly string _voice;
        public QwenVoice(QwenTtsHttp tts, string voice) { _tts = tts; _voice = voice; }
        public Task<TtsResult> SynthAsync(string text, CancellationToken ct) => _tts.SynthAsync(text, _voice, ct);
    }

    public sealed class WhisperStt : IStt
    {
        readonly WhisperHttp _w;
        public WhisperStt(WhisperHttp w) { _w = w; }
        public Task<string> TranscribeAsync(byte[] wav, CancellationToken ct) => _w.TranscribeAsync(wav, ct);
    }

    public sealed class RhubarbLipsync : ILipsync
    {
        readonly Rhubarb _r;
        readonly int _timeoutMs;
        public RhubarbLipsync(Rhubarb r, int timeoutMs = 20000) { _r = r; _timeoutMs = timeoutMs; }
        public List<MouthCue> Cues(string wavPath, string? dialogText) => _r.Cues(wavPath, dialogText, _timeoutMs);
    }

    /// <summary>A player talking to her: typed text, or push-to-talk audio (16-bit WAV, any rate).</summary>
    public sealed record TalkRequest
    {
        public string Player { get; init; } = "stranger";
        public string Text { get; init; } = "";
        public byte[]? Wav { get; init; }
        public BarState State { get; init; } = new BarState();
        public bool Voice { get; init; } = true;
    }

    /// <summary>What the game plays: the line (always), the wav + mouth cues when there is audio, the mood overlay and
    /// the bar action. Timings per stage in seconds.</summary>
    public sealed record TalkReply
    {
        public string Say { get; init; } = "";
        public string Mood { get; init; } = "bored";
        public string Action { get; init; } = "none";
        /// <summary>The menu drink her brain named (a BarRules drink id; "" none). The server orders from it and the words
        /// (Core Casino.BarMenu.Resolve).</summary>
        public string Drink { get; init; } = "";
        /// <summary>The second drink of the same order ("a beer and a shot"; "" none): ordered right behind the first.</summary>
        public string Also { get; init; } = "";
        /// <summary>Why she refused ("chips", "cheat", "queued", "credit"; "" none).</summary>
        public string Refusal { get; init; } = "";
        public string Heard { get; init; } = "";
        /// <summary>"" = an LLM line; else why a scripted line was used.</summary>
        public string Fallback { get; init; } = "";
        public string WavPath { get; init; } = "";
        public List<MouthCue> Cues { get; init; } = new List<MouthCue>();
        public Dictionary<string, double> Timings { get; init; } = new Dictionary<string, double>();
    }

    /// <summary>Her line retries over a session (2026-12-20 PC take 4: latency rose with retries nobody could count). Each
    /// retry costs about one LLM call.</summary>
    public sealed class RetryStats
    {
        public int Turns { get; private set; }
        public int Retries { get; private set; }
        public int Max { get; private set; }
        /// <summary>Turns that needed any retry.</summary>
        public int Retried { get; private set; }
        public readonly Dictionary<string, int> ByReason = new Dictionary<string, int>();
        /// <summary>Turns whose line had a slip fixed in place, no LLM call (2026-12-20 PC take 6: only each turn's own line
        /// said it, so the session total had to be added up by hand).</summary>
        public int FixedTurns { get; private set; }

        public void Add(int retries, IEnumerable<string> why, int fixedInPlace = 0)
        {
            Turns++;
            if (fixedInPlace > 0)
                FixedTurns++;
            Retries += retries;
            Max = Math.Max(Max, retries);
            if (retries > 0)
                Retried++;
            foreach (var w in why)
                ByReason[w] = ByReason.TryGetValue(w, out int n) ? n + 1 : 1;
        }

        public double Mean => Turns == 0 ? 0 : (double)Retries / Turns;

        /// <summary>"turns 20, retries 9 (0.45 a turn, max 2, 7 turns retried), fixed in place 5; top: a repeat 4, ...".</summary>
        public string Summary()
        {
            var top = new List<KeyValuePair<string, int>>(ByReason);
            top.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            var bits = new List<string>();
            for (int i = 0; i < top.Count && i < 3; i++)
                bits.Add(top[i].Key + " " + top[i].Value);
            return "turns " + Turns + ", retries " + Retries + " (" + Mean.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " a turn, max " + Max + ", " + Retried + " turns retried), fixed in place " + FixedTurns + (bits.Count > 0 ? "; top: " + string.Join(", ", bits) : "");
        }
    }

    /// <summary>
    /// The bartender pipeline (app.py talk()): STT (CPU) -> brain (two LLM calls) -> TTS -> Rhubarb. Every stage has a
    /// time limit; a stage that fails or times out falls back (scripted reply with its pre-rendered voice, or text only)
    /// and is reported to the StageGovernor, which asks for a step-down when a stage keeps failing. Requests are served
    /// one at a time (every stage already uses the cores or the GPU it has).
    /// </summary>
    public sealed class BartenderService
    {
        readonly BartenderBrain? _brain;
        readonly ScriptedBartender _scripted;
        readonly ITts? _tts;
        readonly IStt? _stt;
        readonly ILipsync? _lips;
        readonly PrerenderCache? _cache;
        readonly string _outDir;
        readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);
        public readonly StageGovernor Governor;
        public readonly BartenderPlan Plan;
        public readonly RetryStats Retries = new RetryStats();
        readonly Action<string>? _log;
        public const int KeepReplies = 40;

        public BartenderService(BartenderPlan plan, BartenderBrain? brain, ScriptedBartender scripted, ITts? tts, IStt? stt,
            ILipsync? lipsync, PrerenderCache? cache, string outDir, StageGovernor? governor = null, Action<string>? log = null)
        {
            _log = log;
            Plan = plan;
            _brain = plan.LiveChat ? brain : null;
            _scripted = scripted;
            _tts = tts;
            _stt = stt;
            _lips = lipsync;
            _cache = cache;
            _outDir = outDir;
            Governor = governor ?? new StageGovernor();
        }

        static CancellationTokenSource Limit(double seconds, CancellationToken outer)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(outer);
            cts.CancelAfter(TimeSpan.FromSeconds(seconds));
            return cts;
        }

        public async Task<TalkReply> TalkAsync(TalkRequest req, CancellationToken ct = default)
        {
            await _one.WaitAsync(ct).ConfigureAwait(false);
            try { return await TalkLocked(req, ct).ConfigureAwait(false); }
            finally { _one.Release(); }
        }

        async Task<TalkReply> TalkLocked(TalkRequest req, CancellationToken ct)
        {
            var total = Stopwatch.StartNew();
            var timings = new Dictionary<string, double>();
            string text = req.Text;
            if (text == "" && req.Wav != null && _stt != null)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    using var cts = Limit(Governor.Limits.Stt, ct);
                    text = await _stt.TranscribeAsync(req.Wav, cts.Token).ConfigureAwait(false);
                    Governor.ReportTime("stt", sw.Elapsed.TotalSeconds, Governor.Limits.Stt);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    Governor.Report("stt", false);
                }
                timings["stt_s"] = Math.Round(sw.Elapsed.TotalSeconds, 3);
            }

            BrainReply reply;
            if (text.Trim() == "" && req.Wav != null && _stt == null)
                reply = _scripted.ForAction("cant_hear", "no speech-to-text");   // (push-to-talk with the AI off: ask them to type)
            else if (text.Trim() == "")
                reply = _scripted.ForAction("wipe_glass", "heard nothing");
            else if (_brain == null)
                reply = _scripted.Reply(text, req.State, Plan.Tier == Tier.Prerender ? "prerender tier" : "no llm");
            else
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    using var cts = Limit(Governor.Limits.Llm, ct);
                    reply = await _brain.RespondAsync(req.Player, text, req.State, cts.Token).ConfigureAwait(false);
                    Governor.ReportTime("llm", sw.Elapsed.TotalSeconds, Governor.Limits.Llm);
                    Retries.Add(reply.Retries, reply.RetryWhy, reply.Fixed.Count);
                    _log?.Invoke("bartender: line retries " + reply.Retries + (reply.RetryWhy.Count > 0 ? " (" + string.Join("; ", reply.RetryWhy) + ")" : "")
                        + ", llm " + Math.Round(sw.Elapsed.TotalSeconds, 2).ToString(System.Globalization.CultureInfo.InvariantCulture) + " s"
                        + (reply.Fixed.Count > 0 ? ", fixed in place (" + string.Join("; ", reply.Fixed) + ")" : "")
                        + (reply.Fallback != "" ? ", fallback " + reply.Fallback : "") + "; session " + Retries.Summary());
                    for (int i = 0; i < reply.Rejected.Count && i < reply.RetryWhy.Count; i++)
                        _log?.Invoke("bartender: rejected (" + reply.RetryWhy[i] + "): " + Prompts.Repr(reply.Rejected[i]));
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    Governor.Report("llm", false);
                    reply = _scripted.Reply(text, req.State, e is OperationCanceledException ? "llm timeout" : "llm error: " + e.Message, _brain.History(req.Player));
                    _brain.Remember(req.Player, text, reply.Action, reply.Say, reply.Mood,
                        reply.Drink != "" ? SmuckoDome.Core.Casino.BarMenu.ById(reply.Drink) : -1, reply.Refusal,
                        SmuckoDome.Core.Casino.BarMenu.ById(reply.Also));
                }
                timings["llm_s"] = Math.Round(sw.Elapsed.TotalSeconds, 3);
            }
            foreach (var kv in reply.Timings)
                timings[kv.Key] = kv.Value;

            string wavPath = "";
            var cues = new List<MouthCue>();
            if (req.Voice)
            {
                var cached = _cache?.Load(reply.Say);
                if (cached != null)
                {
                    wavPath = cached.Value.wav;
                    cues = cached.Value.cues;
                    timings["tts_cached"] = 1;
                }
                else if (_tts != null && Plan.LiveChat)
                    (wavPath, cues) = await LiveVoice(reply.Say, timings, ct).ConfigureAwait(false);
            }
            timings["total_s"] = Math.Round(total.Elapsed.TotalSeconds, 3);
            return new TalkReply
            {
                Say = reply.Say, Mood = reply.Mood, Action = reply.Action, Drink = reply.Drink, Also = reply.Also, Refusal = reply.Refusal, Heard = text, Fallback = reply.Fallback,
                WavPath = wavPath, Cues = cues, Timings = timings,
            };
        }

        /// <summary>Expected seconds of speech for a line (~0.4 s a word), for the TTS time limit.</summary>
        public static double ExpectedAudioS(string say) => 1 + 0.4 * say.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;

        async Task<(string, List<MouthCue>)> LiveVoice(string say, Dictionary<string, double> timings, CancellationToken ct)
        {
            var lim = Governor.Limits;
            try
            {
                using var cts = Limit(ExpectedAudioS(say) * lim.TtsRealTime + lim.TtsAllowance + lim.TtsFirstAudio, ct);
                var r = await _tts!.SynthAsync(say, cts.Token).ConfigureAwait(false);
                timings["tts_first_audio_s"] = Math.Round(r.FirstAudioS, 3);
                timings["tts_total_s"] = Math.Round(r.TotalS, 3);
                timings["audio_s"] = Math.Round(r.AudioS, 3);
                Governor.Report("tts", Governor.TtsOk(r.FirstAudioS, r.TotalS, r.AudioS));
                Directory.CreateDirectory(_outDir);
                string path = Path.Combine(_outDir, DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav");
                File.WriteAllBytes(path, Wav.Write(r.Pcm16, r.SampleRate));
                Prune();
                var cues = new List<MouthCue>();
                if (_lips != null)
                {
                    var sw = Stopwatch.StartNew();
                    try { cues = _lips.Cues(path, null); }
                    catch (Exception) { Governor.Report("lipsync", false); }
                    timings["lipsync_s"] = Math.Round(sw.Elapsed.TotalSeconds, 3);
                }
                return (path, cues);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                Governor.Report("tts", false);
                timings["tts_failed"] = 1;
                return ("", new List<MouthCue>());
            }
        }

        void Prune()
        {
            var files = new List<string>(Directory.GetFiles(_outDir, "*.wav"));
            files.Sort(StringComparer.Ordinal);
            for (int i = 0; i < files.Count - KeepReplies; i++)
            {
                try { File.Delete(files[i]); } catch (IOException) { }
            }
        }

        /// <summary>A scripted refusal (persona "refuse_&lt;reason&gt;", else "refuse") with its cached voice: what the server
        /// says when an order she took fails after all ("chips", "cheat", "queued"), so no refusal is silent
        /// (2026-12-20 PC take 2: two orders were refused with no line from her).</summary>
        public TalkReply Refused(string reason, string heard = "")
        {
            var b = _scripted.ForRefusal(reason, "order failed: " + reason, heard);
            var cached = _cache?.Load(b.Say);
            return new TalkReply
            {
                Say = b.Say, Mood = b.Mood, Action = "refuse", Refusal = reason, Heard = heard, Fallback = b.Fallback,
                WavPath = cached?.wav ?? "", Cues = cached?.cues ?? new List<MouthCue>(),
            };
        }

        /// <summary>A push-to-talk press with nothing in it (a wrong or muted microphone): she says she can't hear, and to type it.</summary>
        public TalkReply CantHear()
        {
            var b = _scripted.ForAction("cant_hear", "silence");
            var cached = _cache?.Load(b.Say);
            return new TalkReply
            {
                Say = b.Say, Mood = b.Mood, Action = b.Action, Fallback = b.Fallback,
                WavPath = cached?.wav ?? "", Cues = cached?.cues ?? new List<MouthCue>(),
            };
        }

        /// <summary>A game-event bark: the text, plus the cached voice line when it has been rendered.</summary>
        /// <param name="player">Who it's for, when known: tonight's facts about them (take 6: "Back again." only after a goodbye).
        /// Leave it "" to bark from another thread while a <see cref="TalkAsync"/> may be running (the scripted decks are locked,
        /// the brain's history is not).</param>
        public TalkReply? Bark(string eventId, string player = "")
        {
            TonightFacts? facts = null;
            if (_brain != null && player != "")
                facts = BartenderBrain.FactsOf(_brain.History(player), "", new BartenderBrain.OrderPlan("none", -1, ""));
            var b = _scripted.Bark(eventId, facts);
            if (b == null)
                return null;
            var cached = _cache?.Load(b.Say);
            return new TalkReply
            {
                Say = b.Say, Mood = b.Mood, Action = b.Action, Fallback = "event",
                WavPath = cached?.wav ?? "", Cues = cached?.cues ?? new List<MouthCue>(),
            };
        }
    }
}
