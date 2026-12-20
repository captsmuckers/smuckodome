using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>One chat completion: the text, time to first token and total time (seconds).</summary>
    public sealed record LlmResult(string Text, double TtftS, double TotalS);

    /// <summary>The LLM endpoint (llama-server's OpenAI API in the game; a fake in tests).</summary>
    public interface ILlm
    {
        Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct);
    }

    /// <summary>Her answer: the line, the mood overlay and the body action. Timings in seconds, by stage.</summary>
    public sealed record BrainReply
    {
        public string Say { get; init; } = "";
        public string Mood { get; init; } = "bored";
        public string Action { get; init; } = "none";
        /// <summary>The menu drink the action call named (a BarRules drink id), "" none (2026-12-20: ordering by talking).</summary>
        public string Drink { get; init; } = "";
        public int Retries { get; init; }
        /// <summary>"" for an LLM line; otherwise why a scripted line was used ("llm timeout", "prerender tier"...).</summary>
        public string Fallback { get; init; } = "";
        public Dictionary<string, double> Timings { get; init; } = new Dictionary<string, double>();
    }

    /// <summary>
    /// The conversation brain (brain.py Brain): call 1 picks the action with no persona (temperature 0.3, JSON enum);
    /// call 2 writes her line and mood with the persona (temperature 1.0), told what her body is doing. Two liked
    /// lines are rotated in per conversation (fixed per player so llama.cpp's prompt cache keeps the prefix), the line
    /// is regenerated with fresh examples when it repeats a liked line or one of her own recent lines, and history is
    /// kept as {heard, action}. One instance serves every player; calls must not overlap (the service serialises them).
    /// </summary>
    public sealed class BartenderBrain
    {
        public const int MaxTries = 3;
        const int OwnLinesChecked = 6;

        readonly ILlm _llm;
        readonly Persona _p;
        readonly GodotRng _rng;
        readonly Dictionary<string, List<HistoryEntry>> _history = new Dictionary<string, List<HistoryEntry>>();
        readonly Dictionary<string, List<string>> _examples = new Dictionary<string, List<string>>();

        public BartenderBrain(ILlm llm, Persona persona, GodotRng rng)
        {
            _llm = llm;
            _p = persona;
            _rng = rng;
        }

        public Persona Persona => _p;

        public IReadOnlyList<HistoryEntry> History(string player) =>
            _history.TryGetValue(player, out var h) ? h : (IReadOnlyList<HistoryEntry>)Array.Empty<HistoryEntry>();

        /// <summary>The rotated liked lines for a player (picked once per conversation).</summary>
        public List<string> Examples(string player)
        {
            if (!_examples.TryGetValue(player, out var ex))
                _examples[player] = ex = Sample(_p.LikedLines, _p.ExamplesPerPrompt);
            return ex;
        }

        /// <summary>Forget a player (they left the bar) so the next visit gets fresh examples.</summary>
        public void Forget(string player)
        {
            _history.Remove(player);
            _examples.Remove(player);
        }

        List<string> Sample(List<string> from, int n)
        {
            var pool = new List<string>(from);
            var pick = new List<string>();
            while (pick.Count < n && pool.Count > 0)
            {
                int i = _rng.RandiRange(0, pool.Count - 1);
                pick.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return pick;
        }

        /// <summary>The words she must not repeat: every liked line plus her last few lines to this player.</summary>
        public List<string> RepeatPool(string player)
        {
            var pool = new List<string>(_p.LikedLines);
            var h = History(player);
            for (int i = Math.Max(0, h.Count - OwnLinesChecked); i < h.Count; i++)
                if (h[i].Said != "")
                    pool.Add(h[i].Said);
            return pool;
        }

        /// <summary>Call 1 only: the action (also usable alone so the body can start moving before the line is ready).</summary>
        public async Task<(string action, double seconds)> PickActionAsync(string player, string text, BarState state, CancellationToken ct)
        {
            var (a, _, s) = await PickActionAndDrinkAsync(player, text, state, ct).ConfigureAwait(false);
            return (a, s);
        }

        /// <summary>Call 1 with the drink: the action, and the menu drink they asked for (a drink id, "" none or not on the
        /// menu). The game server orders it (Core Casino.BarMenu.Resolve).</summary>
        public async Task<(string action, string drink, double seconds)> PickActionAndDrinkAsync(string player, string text, BarState state, CancellationToken ct)
        {
            string body = Prompts.ChatBody(Prompts.ActionSystem, Prompts.ActionUser(player, state, History(player), _p.HistoryTurns, text),
                Prompts.ActionSchema(_p), _p.ActionTemperature, 32, false, 0);   // (32: room for the drink too)
            var r = await _llm.ChatAsync(body, false, ct).ConfigureAwait(false);
            var j = LineText.SafeJson(r.Text);
            string a = j.Get("action", null) as string ?? "";
            string d = j.Get("drink", null) as string ?? "";
            if (SmuckoDome.Core.Casino.BarMenu.ById(d) < 0)
                d = "";
            return (_p.Actions.Contains(a) ? a : "none", d, r.TotalS);
        }

        public async Task<BrainReply> RespondAsync(string player, string text, BarState state, CancellationToken ct)
        {
            var timings = new Dictionary<string, double>();
            var (action, drink, aS) = await PickActionAndDrinkAsync(player, text, state, ct).ConfigureAwait(false);
            timings["llm_action_s"] = Math.Round(aS, 3);
            action = GuardAction(action, text, state, drink);
            if (action != "pour" && action != "slide_drink")
                drink = "";
            string does = _p.Describe(action);
            int di = SmuckoDome.Core.Casino.BarMenu.ById(drink);
            if (di >= 0)
                does += " The drink: " + SmuckoDome.Core.Casino.BarRules.Drinks[di].Name + ".";
            string user = Prompts.LineUser(player, state, History(player), _p.HistoryTurns, text, does);
            var pool = RepeatPool(player);
            // (an echo of the customer is a repeat too: their line now and their last few)
            pool.Add(text);
            foreach (var h in History(player))
                if (h.Heard != "")
                    pool.Add(h.Heard);
            GdDict<string, object?> outJson = new GdDict<string, object?>();
            double ttft = 0, lineS = 0;
            int retries = 0;
            for (int attempt = 0; attempt < MaxTries; attempt++)
            {
                string body = Prompts.ChatBody(Prompts.PersonaSystem(_p, Examples(player)), user, Prompts.LineSchema(_p),
                    _p.SayTemperature, _p.MaxSayTokens, true, 1);
                var r = await _llm.ChatAsync(body, true, ct).ConfigureAwait(false);
                if (attempt == 0)
                    ttft = r.TtftS;
                lineS += r.TotalS;
                outJson = LineText.SafeJson(r.Text);
                string candidate = outJson.Get("say", null) as string ?? "";
                if (candidate != "" && !LineText.Repeats(candidate, pool, _p.RepeatSimilarity) && !LineText.BadOpener(candidate, player))
                    break;
                if (attempt == MaxTries - 1)
                    break; // all tries repeated: keep the last one (a liked line said again is still in character)
                retries = attempt + 1;
                _examples.Remove(player); // fresh examples, new prompt
            }
            string say = LineText.Clean(LineText.StripName(outJson.Get("say", null) as string ?? "", player), _p.MaxWords);
            if (say == "")
                say = "Mm.";
            string mood = outJson.Get("mood", null) as string ?? "";
            if (!_p.Moods.Contains(mood))
                mood = _p.Moods.Contains("bored") ? "bored" : _p.Moods[0];
            mood = MoodFor(mood, action, text, _p.Moods);
            timings["llm_say_ttft_s"] = Math.Round(ttft, 3);
            timings["llm_say_total_s"] = Math.Round(lineS, 3);
            timings["llm_total_s"] = Math.Round(lineS + aS, 3);
            Remember(player, text, action, say);
            return new BrainReply { Say = say, Mood = mood, Action = action, Drink = drink, Retries = retries, Timings = timings };
        }

        /// <summary>The action call's refuse needs a reason (2026-12-20 PC live test: "That dealer is cheating, I swear." was
        /// refused 4/4): with chips, no credit asked, no drink asked for, it is small talk (wipe_glass).</summary>
        public static string GuardAction(string action, string text, BarState state, string drink)
        {
            if (action == "refuse" && state.Chips != 0 && drink == "" && !ScriptedBartender.AsksCredit(text)
                && !ScriptedBartender.AsksForDrink(text) && SmuckoDome.Core.Casino.BarMenu.Match(text) < 0)
                return "wipe_glass";
            return action;
        }

        /// <summary>The mood, snapped where the line model stays sweet (2026-12-20 PC live test: 75 replies were only
        /// sultry, amused or bored): insulted -> annoyed, a refusal -> annoyed, a goodbye (their words) -> eyeroll (when she has those moods).</summary>
        public static string MoodFor(string mood, string action, string text, IReadOnlyList<string> moods)
        {
            string want = mood;
            if (ScriptedBartender.Insults(text) || action == "refuse")
                want = mood == "annoyed" || mood == "eyeroll" ? mood : "annoyed";
            else if (ScriptedBartender.SaysBye(text) && (mood == "sultry" || mood == "bored" || mood == "amused"))
                want = "eyeroll";
            else if (action == "ask_menu" && mood == "sultry")
                want = "eyeroll";
            foreach (var m in moods)
                if (m == want)
                    return want;
            return mood;
        }

        /// <summary>Adds an exchange to the player's history (also used for scripted replies, so the LLM sees them later).</summary>
        public void Remember(string player, string heard, string action, string said)
        {
            if (!_history.TryGetValue(player, out var h))
                _history[player] = h = new List<HistoryEntry>();
            h.Add(new HistoryEntry(heard, action, said));
            if (h.Count > 20)
                h.RemoveAt(0);
        }
    }
}
