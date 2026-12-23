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

    /// <summary>An LLM endpoint that can say which words are one token (llama-server /tokenize). A bias on a word of several tokens lands
    /// on its pieces and garbles other words ("Bubbly" kept off as an opening came out as "B bubbled", 2026-12-22).</summary>
    public interface ITokens
    {
        /// <summary>The ones of <paramref name="texts"/> (" shadows", "So") that are a single token.</summary>
        Task<HashSet<string>> SingleAsync(IReadOnlyList<string> texts, CancellationToken ct);
    }

    /// <summary>Her answer: the line, the mood overlay and the body action. Timings in seconds, by stage.</summary>
    public sealed record BrainReply
    {
        public string Say { get; init; } = "";
        public string Mood { get; init; } = "bored";
        public string Action { get; init; } = "none";
        /// <summary>The menu drink the action call named (a BarRules drink id), "" none (2026-12-20: ordering by talking).</summary>
        public string Drink { get; init; } = "";
        /// <summary>The second drink of one order ("a beer and a shot"), a BarRules drink id, "" none (2026-12-22).</summary>
        public string Also { get; init; } = "";
        public int Retries { get; init; }
        /// <summary>Why each rejected try was retried, in order (the host logs it: 2026-12-20 PC take 4, latency).</summary>
        public List<string> RetryWhy { get; init; } = new List<string>();
        /// <summary>Each rejected try's text, in the order of <see cref="RetryWhy"/> (2026-12-20 PC take 7: 5 retries for "a
        /// repeat" and no way to see what repeated; the host logs them).</summary>
        public List<string> Rejected { get; init; } = new List<string>();
        /// <summary>Slips fixed in place in the kept line, no LLM call (a history claim or another drink cut out, a leaned-on word
        /// dropped, "Poor," mended; 2026-12-20 PC take 5).</summary>
        public List<string> Fixed { get; init; } = new List<string>();
        /// <summary>Why she refuses ("chips", "cheat", "queued", "credit"; "" none): the server's scripted refusal set.</summary>
        public string Refusal { get; init; } = "";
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
        /// <summary>Line calls per exchange at most: the first and 2 retries (each costs about one LLM call, ~0.2 s).</summary>
        public const int MaxTries = 3;
        /// <summary>No retry starts once her line calls have taken this long (seconds) in one exchange: the best kept try or a
        /// scripted line instead (2026-12-20 PC take 4: one slow first token made a 1.45 s exchange).</summary>
        public const double RetryBudgetS = 1.2;
        public const int OwnLinesChecked = 6;
        /// <summary>Her lines checked for a 5-word phrase said again (<see cref="LineText.LongPhraseWords"/>; take 4: "You're
        /// welcome for the memory of your last ..." came back 8 lines later).</summary>
        public const int PhraseLinesChecked = 12;
        /// <summary>Earlier turns the line call sees at most, and only when their words now are about them (<see cref="ShownTurns"/>;
        /// the action call sees persona history_turns). It used to be 2 every time: take 4's leaks (a goodbye about the water
        /// she'd poured, "Moon Milk" in an answer to "make me something sad"), and on 2026-12-22 the mirror for two more replies
        /// after the customer had gone on to order.</summary>
        public const int LineHistoryTurns = 2;
        /// <summary>The chance a line that goes back to a subject they've left is kept: a callback, now and then.</summary>
        public const double Callback = 0.1;
        /// <summary>The line call's temperature at most (persona say_temperature is 1.0): 2026-12-20 PC take 5, garbled lines
        /// ("So you that shot.").</summary>
        public const double LineTemperatureMax = 0.8;

        readonly ILlm _llm;
        readonly Persona _p;
        readonly GodotRng _rng;
        readonly Dictionary<string, List<HistoryEntry>> _history = new Dictionary<string, List<HistoryEntry>>();
        readonly Dictionary<string, List<string>> _examples = new Dictionary<string, List<string>>();
        /// <summary>The highest bar level each player's buzz was teased at (<see cref="TeaseBuzz"/>).</summary>
        readonly Dictionary<string, int> _buzzTeased = new Dictionary<string, int>();
        // (take 8: what she did on her last snaps, whoever it was with: kept when a customer leaves, so sessions differ too)
        readonly List<int> _snapWays = new List<int>();
        readonly List<string> _tabOpeners = new List<string>();
        int _sinceStock = StockWindow;
        readonly Freshness _fresh;

        public BartenderBrain(ILlm llm, Persona persona, GodotRng rng)
        {
            _llm = llm;
            _p = persona;
            _rng = rng;
            _fresh = new Freshness(rng);
            _fresh.StartNight();
        }

        public Persona Persona => _p;

        public IReadOnlyList<HistoryEntry> History(string player) =>
            _history.TryGetValue(player, out var h) ? h : (IReadOnlyList<HistoryEntry>)Array.Empty<HistoryEntry>();

        /// <summary>The rotated liked lines for a player (picked once per conversation).</summary>
        public List<string> Examples(string player)
        {
            if (!_examples.TryGetValue(player, out var ex))
                _examples[player] = ex = Sample(ExamplePool(), _p.ExamplesPerPrompt);
            return ex;
        }

        /// <summary>The liked lines shown as examples: not the ones that claim a past with the customer ("I also remember you
        /// tipping like a coward last time", "Back again?"): shown, they teach her to invent one (2026-12-20 PC take 5). They
        /// stay in the repeat pool. Nor the one about the mirror (2026-12-22): an example is in every prompt of the visit, and she
        /// brought the mirror up to people who never mentioned it.</summary>
        public List<string> ExamplePool()
        {
            var l = _p.LikedLines.FindAll(x => LineText.HistoryClaim(x, new TonightFacts()) == null && !LineText.MentionsMirror(x));
            return l.Count >= _p.ExamplesPerPrompt ? l : new List<string>(_p.LikedLines);
        }

        /// <summary>Forget a player (they left the bar) so the next visit gets fresh examples.</summary>
        public void Forget(string player)
        {
            _history.Remove(player);
            _examples.Remove(player);
            _buzzTeased.Remove(player);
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
            foreach (var t in _p.Tone)
                pool.Add(t.Line);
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

        /// <summary>Her recent lines to this player (newest last; the last <paramref name="n"/>, default
        /// <see cref="OwnLinesChecked"/>): what <see cref="LineText.CopiesOwn"/> checks.</summary>
        public List<string> OwnLines(string player, int n = OwnLinesChecked)
        {
            var l = new List<string>();
            var h = History(player);
            for (int i = Math.Max(0, h.Count - n); i < h.Count; i++)
                if (h[i].Said != "")
                    l.Add(h[i].Said);
            return l;
        }

        public async Task<BrainReply> RespondAsync(string player, string text, BarState state, CancellationToken ct)
        {
            var timings = new Dictionary<string, double>();
            var (action0, brainDrink, aS) = await PickActionAndDrinkAsync(player, text, state, ct).ConfigureAwait(false);
            timings["llm_action_s"] = Math.Round(aS, 3);
            // (2026-12-22: "What's your name?" got a Suds poured and rung up: a question about something else orders nothing, whatever the
            // action call says)
            if ((action0 == "pour" || action0 == "slide_drink" || brainDrink != "") && AsksSomethingElse(text))
            {
                brainDrink = "";
                if (action0 == "pour" || action0 == "slide_drink")
                    action0 = "wipe_glass";
            }
            if (LineText.ThanksOnly(text))
                brainDrink = "";   // (2026-12-22: "Cheers." over a drink named it again, and rang up another)
            // the order is decided before her line is written, and her line is told it (2026-12-20 PC take 2)
            var plan = Plan(text, GuardAction(action0, text, state, brainDrink), brainDrink, state);
            // (2026-12-22: asked what to drink, she read made-up cocktails off the board: she never saw the menu. One real drink to name)
            if (plan.Action == "ask_menu" && plan.Drink < 0 && SmuckoDome.Core.Casino.BarMenu.OffMenuDrink(text) == "" && AsksForPick.IsMatch(text))
                plan = plan with { Drink = _rng.RandiRange(0, SmuckoDome.Core.Casino.BarMenu.ById("grandma")) };
            string action = plan.Action;
            bool pours = action == "pour" || action == "slide_drink";
            int drink = pours ? plan.Drink : -1;
            bool tab = TabRelevant(text, plan);
            bool insult = ScriptedBartender.Insults(text);
            string intent = IntentOf(text, plan);
            var hist = History(player);
            var checks = ChecksFor(player, text, plan, intent, state);
            bool showLast = AsksAboutOrder(text) || (plan.Drink >= 0 && SmuckoDome.Core.Casino.BarMenu.ById(state.LastOrder) == plan.Drink);
            var masked = new List<HistoryEntry>();
            foreach (var h in hist)
                masked.Add(h with { Heard = LineText.MaskDrinks(h.Heard, checks.Allowed) });
            var recentOpeners = new List<string>();
            foreach (var l in OwnLines(player, LineText.OpenerWindow))
                recentOpeners.Add(LineText.OpenerOf(l));
            foreach (var l in checks.Comebacks)
                recentOpeners.Add(LineText.OpenerOf(l));
            var ties = checks.Ties;
            int shown = ShownTurns(ties, intent, text, hist);
            string hint = AnswerHint(intent, recentOpeners);
            if (checks.Facts.Snapping)
            {
                string snap = NextSnap(plan.Refusal == "credit" && !checks.Leaving, checks);
                hint = (hint == "" || snap == "" ? hint : hint + " ") + snap;
            }
            if (checks.Mirror)
                hint = (hint == "" ? "" : hint + " ") + MirrorHint;
            else if (AsksName.IsMatch(text))
                hint = "Your name is " + _p.Name + ", so say it. " + hint;
            else if (LineText.MentionsMirror(text))
                hint = (hint == "" ? "" : hint + " ") + MirrorFact;
            // (take 7: at buzz 59, just woken from passing out, "How do I look?" got a line with no hint he'd had a few)
            // (2026-12-20 owner: no cut-off; wasted, legless or just woken she mocks them, and insults a boozy order after a nap)
            bool tease = TeaseBuzz(player, state, plan);
            if (checks.WakeOrder)
                hint = (hint == "" ? "" : hint + " ") + WakeHint;
            else if (MockTurn(state))
                hint = (hint == "" ? "" : hint + " ") + MockHint(state);
            else if (tease)
                hint = (hint == "" ? "" : hint + " ") + BuzzHint(state.Buzz);
            // (not on a snap or a mocked drunk: those hints say how already)
            string angle = checks.Facts.Snapping || checks.Mirror || checks.WakeOrder || MockTurn(state) || plan.Action == "refuse" || plan.Action == "ask_menu" ? "" : _fresh.Angle(LineText.ThanksOnly(text) ? "thanks" : intent);
            if (angle != "")
                hint = (hint == "" || angle == "" ? hint + angle : hint + " " + angle);
            checks.Angle = angle;
            checks.PlainOnly = _fresh.Pictures(Freshness.PictureWindow) > 0;
            var free = new HashSet<string>(LineText.Normalize(text + " " + player).Split(' '));
            var never = new List<string> { "Another", "Ah" };
            if (player != "")
                never.Add(player);
            var bias = _fresh.Cooldown(free, never);
            if (_llm is ITokens tok)
                bias = await _fresh.WholeTokensAsync(bias, tok, ct).ConfigureAwait(false);
            string user = Prompts.ToneText(_fresh.Tones(_p.Tone, _p.TonePerPrompt, text)) + Prompts.LineUser(player, state, masked, shown, text, Does(plan, state, text), tab, hint,
                FactsText(checks.Facts, state, tab, intent, masked, checks.Allowed), showLast, ties == Ties.Back, tab || plan.Refusal != "" || MoneyTalk.IsMatch(text));
            var pool = RepeatPool(player);
            if (intent == "insult")
                pool.AddRange(ComebackShapes);   // (the hint's examples are shapes, not lines to say)
            // (an echo of the customer is a repeat too: their line now and their last few)
            pool.Add(text);
            foreach (var h in History(player))
                if (h.Heard != "")
                    pool.Add(h.Heard);
            var own = OwnLines(player);
            var older = OwnLines(player, PhraseLinesChecked);
            var saidBefore = new List<string>(_p.LikedLines);
            foreach (var t in _p.Tone)
                saidBefore.Add(t.Line);
            saidBefore.AddRange(_fresh.PhrasesSaid);
            bool tabLately = false;
            for (int i = Math.Max(0, own.Count - TabCooldown); i < own.Count; i++)
                tabLately |= LineText.MentionsTab(own[i]);
            double ttft = 0, ttftMax = 0, lineS = 0;
            int retries = 0, calls = 0;
            var retryWhy = new List<string>();
            var rejected = new List<string>();
            string say = "", mood = "", note = "", keep = "", keepMood = "";
            var fixedNow = new List<string>();
            var keepFixed = new List<string>();
            bool keepStale = false;
            bool ok = false;
            for (int attempt = 0; attempt < MaxTries; attempt++)
            {
                string body = Prompts.ChatBody(Prompts.PersonaSystem(_p, Examples(player)), user + note, Prompts.LineSchema(_p),
                    Math.Min(_p.SayTemperature, LineTemperatureMax), _p.MaxSayTokens, true, 1, bias);
                var r = await _llm.ChatAsync(body, true, ct).ConfigureAwait(false);
                calls++;
                if (attempt == 0)
                    ttft = r.TtftS;
                ttftMax = Math.Max(ttftMax, r.TtftS);
                lineS += r.TotalS;
                var j = LineText.SafeJson(r.Text);
                string m = j.Get("mood", null) as string ?? "";
                // (take 6: she may gaslight only when this line snaps: annoyed, on an insult, a credit ask or pushing)
                var c = checks.ForMood(m, action, text, _p.Moods);
                // (slips fixed in place, no retry: a pet name used lately, an interjection opener said lately; take 4)
                string raw = LineText.JoinEchoes(LineText.Punct(LineText.StripMoodLabel(j.Get("say", null) as string ?? "", _p.Moods)), player);
                string candidate = Polish(raw, own, older);
                // ("Mm. ..." opened 31 of 1280 on the PC: once in eight lines, to anyone)
                if (LineText.MmOpener(candidate) && _fresh.OpenedWith("mm", 8) > 0)
                    candidate = LineText.StripInterjection(candidate);
                var fixes = new List<string>();
                if (candidate != raw)
                    fixes.Add("pet name / opener");
                // (take 5: a history claim, another drink, a leaned-on word or "Poor," fixed in place, no retry; take 6: a
                // comeback's repeated opener, a goodbye's "Mm.", an uncommon word said lately)
                candidate = Mend(candidate, c, own, fixes);
                // (a phrase of an approved line, or of any line tonight: its sentence goes when the rest stands)
                if (LineText.DropSaid(candidate, saidBefore) is string unsaid && unsaid != candidate && (!c.Pours || (!LineText.BareOrder(unsaid, text) && SmuckoDome.Core.Casino.BarMenu.NamedIn(unsaid).Contains(drink) && (c.Also < 0 || SmuckoDome.Core.Casino.BarMenu.NamedIn(unsaid).Contains(c.Also)))))
                {
                    candidate = unsaid;
                    fixes.Add("said before");
                }
                // (take 8: checked as it will be said: "Candles? Velvet? You've ..." passed, then the clean-up cut her answer)
                candidate = LineText.CleanKeeping(candidate, _p.MaxWords,
                    c.Leaving ? LineText.Farewell : c.Facts.Refusal == "credit" ? LineText.RefusesTab : (Predicate<string>?)null);
                // (a template resting: its sentence goes, or one retry for it)
                string? resting = c.Facts.Snapping ? null : _fresh.Resting(candidate);
                if (resting != null && LineText.DropFrame(candidate, resting) is string other && _fresh.Resting(other) == null && (!c.Pours || (!LineText.BareOrder(other, text) && SmuckoDome.Core.Casino.BarMenu.NamedIn(other).Contains(drink))))
                {
                    candidate = other;
                    fixes.Add("template: " + resting);
                    resting = null;
                }
                string? why = LineText.SaidBefore(candidate, saidBefore) ? CopyWhy : Reject(candidate, player, pool, own, drink, tab || !tabLately, text, action, older, c);
                // (a word said lately is worth one retry, not two: the cooldown keeps most away already)
                if (why == RepeatedWordWhy && attempt > 0)
                    why = null;
                if (why == null && resting != null && attempt == 0)
                    why = TemplateWhy;
                if (why == null)
                {
                    say = candidate;
                    mood = m;
                    fixedNow = fixes;
                    ok = true;
                    break;
                }
                bool stale = LineText.StaleSubject(candidate, c.Stale) != null;
                if (candidate != "" && Keepable(why) && KeepableLine(candidate, own, text, drink, c) && (keep == "" || keepStale || !stale))
                {
                    keepStale = stale;
                    keep = candidate;   // (the best fallback: fixable, not a copy of herself)
                    keepMood = m;
                    keepFixed = fixes;
                }
                if (attempt == MaxTries - 1 || lineS >= RetryBudgetS)
                    break;
                retries = attempt + 1;
                retryWhy.Add(why);
                rejected.Add(candidate);
                // fresh examples only when she copied a liked line: any other change to the system prompt throws away
                // llama-server's cached prefix and the retry pays for the whole prompt again (take 4 latency)
                if (why == RepeatWhy)
                    _examples.Remove(player);
                note = RetryNote(why, text);
            }
            string fallback = "";
            if (!ok)
            {
                if (keep != "")
                {
                    say = keep;   // (a liked line said again or a fixable slip is still in character)
                    mood = keepMood;
                    fixedNow = keepFixed;
                }
                else
                {
                    // every try copied her own recent lines: a scripted line for the action instead
                    var set = ScriptedSet(plan.Action, plan.Refusal, insult, checks.Leaving, DrunkSet(plan, state), checks.Mirror);
                    mood = _p.Scripted.TryGetValue(set, out var ls) ? ls.Mood : "";
                    // (take 6: a scripted line that claims a past only on a snapping turn, like the LLM's)
                    say = PickScripted(set, own, checks.ForMood(mood, action, text, _p.Moods).Facts);
                    fallback = "repeats";
                }
            }
            if (drink >= 0 && fallback == "")
                say = LineText.FixDrink(say, drink, checks.Also, checks.Waits);
            if (fallback == "")   // (a scripted line stays word for word: approved, and its voice is pre-rendered)
                say = LineText.Clean(LineText.StripName(say, player), _p.MaxWords);
            if (fallback == "")
            {
                // (the last try's fixable slips: a scripted line stays as written, its voice is pre-rendered)
                if (action == "ask_menu")
                    say = LineText.FixBoard(say);
                if (LineText.StalePet(say, older) is string pet)
                    say = LineText.StripPet(say, pet);
            }
            // (2026-12-22: a repaired line is whole, or it's a scripted one: "The glass wasn't erased. It was just.")
            if (fallback == "" && (LineText.TooShort(say) || LineText.Garbled(say) != null || (drink >= 0 && LineText.BareOrder(say, text))))
            {
                var set = ScriptedSet(plan.Action, plan.Refusal, insult, checks.Leaving, DrunkSet(plan, state), checks.Mirror);
                mood = _p.Scripted.TryGetValue(set, out var ls) ? ls.Mood : "";
                say = PickScripted(set, own, checks.ForMood(mood, action, text, _p.Moods).Facts);
                fallback = "broken repair";
            }
            // (a scripted line names no drink: with two in the order, she still says both)
            if (fallback != "" && drink >= 0 && checks.Also >= 0)
                say = LineText.FixDrink(say, drink, checks.Also);
            if (say == "")
                say = "Mm.";
            _fresh.Said(say);
            if (checks.Facts.Snapping)
                NoteSnap(say, plan.Refusal == "credit");
            if (!_p.Moods.Contains(mood))
                mood = _p.Moods.Contains("sultry") ? "sultry" : _p.Moods[0];
            bool comic = false;
            if ((mood == "annoyed" || mood == "eyeroll") && !Provoked(text) && action != "refuse" && History(player).Count >= 2 && !SnappedLately(player))
                comic = _rng.Randf() < ComicTurn;
            mood = MoodFor(mood, action, text, _p.Moods, comic, checks.WakeOrder);
            timings["llm_say_ttft_s"] = Math.Round(ttft, 3);
            timings["llm_say_ttft_max_s"] = Math.Round(ttftMax, 3);
            timings["llm_say_total_s"] = Math.Round(lineS, 3);
            timings["llm_say_calls"] = calls;
            timings["llm_retries"] = retries;
            timings["llm_total_s"] = Math.Round(lineS + aS, 3);
            Remember(player, text, action, say, mood, plan.Drink, plan.Refusal, pours && plan.AlsoRefused == "" ? plan.Also : -1);
            return new BrainReply
            {
                Say = say, Mood = mood, Action = action, Drink = drink >= 0 ? SmuckoDome.Core.Casino.BarRules.Drinks[drink].Id : "",
                Also = drink >= 0 && plan.Also >= 0 && plan.AlsoRefused == "" ? SmuckoDome.Core.Casino.BarRules.Drinks[plan.Also].Id : "",
                Refusal = plan.Refusal, Retries = retries, RetryWhy = retryWhy, Rejected = rejected, Fixed = fixedNow, Fallback = fallback, Timings = timings,
            };
        }

        /// <summary>Her lines since the tab last came up are at least this many before she may bring it up unasked.</summary>
        public const int TabCooldown = 4;
        /// <summary>The chance an unprovoked snap (annoyed / eyeroll) is kept as a comic turn: never in the first two exchanges
        /// with a customer, never with a snap in her last 3 lines.</summary>
        public const double ComicTurn = 0.15;

        /// <summary>Why a candidate line is no good (the reason is told to the retry), or null when it is. <paramref name="heard"/>
        /// (what they said) and <paramref name="action"/> (what her body does) add the reply checks (2026-12-20 PC take 3).</summary>
        public string? Reject(string say, string player, List<string> pool, List<string> own, int drink, bool tabAllowed, string heard = "", string action = "",
            List<string>? older = null, LineChecks? checks = null)
        {
            if (say.Trim() == "")
                return "empty";
            if (LineText.TooShort(say))
                return TooShortWhy;
            if (LineText.Garbled(say) != null)
                return GarbledWhy;
            if (checks != null)
            {
                if (LineText.HistoryClaim(say, checks.Facts) != null)
                    return HistoryWhy;
                if (!checks.Pours && LineText.OtherDrink(say, checks.Allowed) != null)
                    return OtherDrinkWhy;
                if (checks.Leaving && !LineText.Farewell(say))
                    return FarewellWhy;
                if (checks.MustRefuseTab && !LineText.RefusesTab(say))
                    return NoTabWhy;
                if (checks.Mirror && LineText.DeniesMirror(say))
                    return MirrorWhy;
                if (checks.Leaving && LineText.MmOpener(say))
                    return FarewellMmWhy;
                if (checks.Intent == "insult" && checks.Comebacks.Exists(c => LineText.OpenerOf(c) == LineText.OpenerOf(say)))
                    return SameOpenerWhy;
            }
            // (before the repeat checks: two drinks' names alone came back as "a repeat" of the order, and the retry said them again)
            if (drink >= 0 && LineText.BareOrder(say, heard) && SmuckoDome.Core.Casino.BarMenu.NamedIn(say).Contains(drink))
                return BareOrderWhy;
            if (heard != "" && LineText.EchoOnly(say, heard))
                return EchoWhy;
            if (LineText.CopiesOwn(say, own) != null || (older != null && LineText.SharesPhrase(say, older, LineText.LongPhraseWords) != null))
                return CopyWhy;
            if (LineText.EchoesShape(say, own) != null)
                return SamePatternWhy;
            if (drink < 0 && ScriptedBartender.Insults(heard) && LineText.Concedes(say, heard))
                return ConcedeWhy;
            if (LineText.SameOpener(say, own) != null)
                return SameOpenerWhy;
            if (LineText.Repeats(say, pool, _p.RepeatSimilarity))
                return RepeatWhy;
            if (LineText.BadOpener(say, player))
                return TiredOpenerWhy;
            if (LineText.NamesMood(say, _p.Moods) && !LineText.NamesMood(heard, _p.Moods))
                return "never say a mood word";
            if (heard != "" && LineText.NotAReply(say, heard))
                return NotAReplyWhy;
            if (drink < 0 && ScriptedBartender.Insults(heard) && LineText.OffersDrink(say))
                return InsultWhy;
            if (drink >= 0)
            {
                var named = SmuckoDome.Core.Casino.BarMenu.NamedIn(say);
                int also = checks?.Also ?? -1;
                foreach (int d in named)
                    if (d != drink && d != also && d != (checks?.Waits ?? -1))
                        return "you pour " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink) + ", not " + SmuckoDome.Core.Casino.BarMenu.Spoken(d);
                string off = SmuckoDome.Core.Casino.BarMenu.OffMenuIn(say);
                if (off != "")
                    return "you pour " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink) + ", not " + off;
                if (also >= 0 && !(named.Contains(drink) && named.Contains(also)))
                    return "name both, " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink) + " and " + SmuckoDome.Core.Casino.BarMenu.Spoken(also);
                if (!named.Contains(drink))
                    return "name the " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink);
            }
            if (action == "ask_menu" && !LineText.PointsAtBoard(say))
                return "point them at the board behind you";
            if (!tabAllowed && LineText.MentionsTab(say))
                return "leave the tab out of it";
            if (LineText.StalePet(say, older ?? own) is string pet)
                return "you called them " + pet + " lately: no pet name this time";
            if (checks != null)
            {
                if (LineText.OverusedIn(say, own) != null)
                    return OverusedWhy;
                if (LineText.ReadsHint(say, checks.Angle) != null)
                    return HintWhy;
                if (!checks.GenderKnown && LineText.NamesAsHeOrShe(say, player))
                    return ToThemWhy;
                if (LineText.Narrates(say, _p.Name))
                    return NarratesWhy;
                if (LineText.BareWelcome(say, checks.Now))
                    return WelcomeWhy;
                if (LineText.ReadsBack(say, checks.Now) != null)
                    return ReadsBackWhy;
                if (!FreeOk(checks) && LineText.GivesAway(say) != null)
                    return FreeWhy;
                if (!checks.Facts.Snapping && LineText.InventedDrink(say, checks.AllHeard, player) != null)
                    return NoSuchDrinkWhy;
                if (LineText.StaleSubject(say, checks.Stale) != null)
                    return StaleWhy;
                if (checks.PlainOnly && LineText.Picture(say, checks.Now) != null)
                    return PlainWhy;
                if (LineText.RepeatedWord(say, own, checks.Heard != "" ? checks.Heard : heard, player) != null)
                    return RepeatedWordWhy;
                if (checks.Pours && OpensWithDrink(say) && checks.PourLines.Count >= 2 && checks.PourLines.TrueForAll(OpensWithDrink))
                    return PourOpenerWhy;
                if (!checks.StockOk && LineText.StockGaslight(say))
                    return StockWhy;
            }
            return null;
        }

        public const string TooShortWhy = "too short: answer them in a full sentence";
        public const string CopyWhy = "you said that already";
        public const string RepeatWhy = "a repeat";
        /// <summary>(Says what to do: the line isn't quoted back any more.)</summary>
        public const string TiredOpenerWhy = "a tired opener: not their name, not Another";
        public const string ConcedeWhy = "never agree with an insult: come back at them";
        public const string SameOpenerWhy = "you opened a recent line the same way";
        public const string SamePatternWhy = "the same pattern as your last lines";
        public const string NotAReplyWhy = "that doesn't answer what they said";
        public const string InsultWhy = "answer the insult itself, don't offer a drink";
        public const string GarbledWhy = "a broken sentence: say it properly";
        public const string HistoryWhy = "you don't know that about them: only tonight's facts";
        public const string OtherDrinkWhy = "don't name a drink they aren't ordering now";
        public const string FarewellWhy = "they're leaving: say goodnight";
        public const string OverusedWhy = "you lean on that word: say it another way";
        public const string PourOpenerWhy = "don't open with the drink's name this time: name it later in the line";
        public const string FarewellMmWhy = "don't open a goodbye with Mm: say goodnight";
        public const string NoTabWhy = "say no plainly: no tab, chips first";
        public const string MirrorWhy = "you have no reflection: the mirror is fine";
        public const string EchoWhy = "don't just echo their words: answer them";
        public const string StockWhy = "you open like that every time: another way";
        public const string RepeatedWordWhy = "you've made that remark: a new one";
        public const string TemplateWhy = "start the sentence another way";
        public const string HintWhy = "just make the joke";
        public const string ToThemWhy = "talk to them: you, not he or she";
        public const string NarratesWhy = "say it, don't describe yourself";
        public const string WelcomeWhy = "and a dig with it";
        public const string ReadsBackWhy = "don't read their words back";
        public const string FreeWhy = "nothing is free here";
        public const string NoSuchDrinkWhy = "no such drink: only the menu";
        public const string PlainWhy = "too poetic: one plain joke about them";
        public const string BareOrderWhy = "more than the drink's name: a remark of your own";
        public const string StaleWhy = "they've moved on from that";

        /// <summary>What the take-5 checks need about one exchange (BartenderBrain.Reject / Mend).</summary>
        public sealed class LineChecks
        {
            public TonightFacts Facts { get; init; } = new TonightFacts();
            /// <summary>The drinks her line may name: the one in the prompt, the ones in their words, their last order when they
            /// ask what they ordered.</summary>
            public ICollection<int> Allowed { get; init; } = new List<int>();
            public string Intent { get; init; } = "";
            /// <summary>They say goodbye (their words): her line must say farewell.</summary>
            public bool Leaving { get; init; }
            /// <summary>She pours or slides a drink this exchange (its own drink checks apply).</summary>
            public bool Pours { get; init; }
            /// <summary>Her last few insult replies (a comeback may not open like one of them: take 5, "You said..." twice).</summary>
            public List<string> Comebacks { get; init; } = new List<string>();
            /// <summary>Her last two pour lines (three pours in a row opening with the drink's name is a template).</summary>
            public List<string> PourLines { get; init; } = new List<string>();
            /// <summary>Whether their words now are about the last exchange.</summary>
            public Ties Ties { get; init; } = Ties.None;
            /// <summary>The words of the subjects they've left (<see cref="LineText.LeftBehind"/>): her line doesn't go back there.</summary>
            public ICollection<string> Stale { get; init; } = new List<string>();
            /// <summary>They've said what they are (<see cref="LineText.SaysGender"/>): else her line doesn't guess.</summary>
            public bool GenderKnown { get; init; }
            /// <summary>The hint for this line, which she may not read out, and whether a picture came lately (one in ten lines).</summary>
            public string Angle { get; set; } = "";
            public bool PlainOnly { get; set; }
            /// <summary>One of her last three lines to them began by asking their words back.</summary>
            public bool AskedBackLately { get; init; }
            /// <summary>Everything they've said tonight: a drink they named themselves she may name.</summary>
            public string AllHeard => string.Join(" . ", Facts.Heard) + " . " + Now;
            /// <summary>Their words now, alone (<see cref="Heard"/> may have the last exchange with them).</summary>
            public string Now { get; init; } = "";
            /// <summary>The second drink she pours in this order (-1 none), named too.</summary>
            public int Also { get; init; } = -1;
            /// <summary>The second drink they can't have now (-1 none): she may name it.</summary>
            public int Waits { get; init; } = -1;
            /// <summary>Their words now (with the last exchange when they're still on it: answering "Why not?" takes its words again)
            /// and the customer's name (the uncommon-word repeat check, take 6).</summary>
            public string Heard { get; init; } = "";
            public string Player { get; init; } = "";
            /// <summary>A boozy order just after passing out (<see cref="WakeOrder"/>): she insults them, annoyed or eye-rolling,
            /// and it counts as a snap (she may gaslight).</summary>
            public bool WakeOrder { get; init; }
            /// <summary>They ask why she isn't in the mirror (<see cref="LineText.AsksMirror"/>).</summary>
            public bool Mirror { get; init; }
            /// <summary>She may open with "That's not what you said last night" this time (take 8: every tab refusal did;
            /// <see cref="NextSnap"/> decides).</summary>
            public bool StockOk { get; set; } = true;
            /// <summary>How her last tab refusals opened, to anyone.</summary>
            public List<string> TabOpeners { get; set; } = new List<string>();
            /// <summary>A refused tab: the line must say no (<see cref="LineText.RefusesTab"/>). A goodbye comes first.</summary>
            public bool MustRefuseTab => Facts.Refusal == "credit" && !Leaving;

            /// <summary>These checks for a line in <paramref name="mood"/>: <see cref="TonightFacts.Snapping"/> stays only when the
            /// server's mood rule makes the line annoyed (2026-12-20 owner: gaslighting only when she snaps).</summary>
            public LineChecks ForMood(string mood, string action, string text, IReadOnlyList<string> moods)
            {
                bool snap = Facts.Snapping && (WakeOrder || MoodFor(mood, action, text, moods) == "annoyed");
                if (snap == Facts.Snapping)
                    return this;
                return new LineChecks
                {
                    Facts = Facts with { Snapping = snap }, Allowed = Allowed, Intent = Intent, Leaving = Leaving, Pours = Pours,
                    Comebacks = Comebacks, PourLines = PourLines, Heard = Heard, Player = Player, WakeOrder = WakeOrder,
                    GenderKnown = GenderKnown, Now = Now, Angle = Angle, PlainOnly = PlainOnly, AskedBackLately = AskedBackLately, Ties = Ties, Stale = Stale, Also = Also, Waits = Waits,
                    Mirror = Mirror, StockOk = StockOk, TabOpeners = TabOpeners,
                };
            }
        }

        /// <summary>The take-5 checks for one exchange (before it is remembered): tonight's facts, the drinks her line may name
        /// (only this exchange's: 2026-12-20 PC take 5), her last comebacks and pours.</summary>
        public LineChecks ChecksFor(string player, string text, OrderPlan plan, string intent, BarState? state = null)
        {
            var hist = History(player);
            var last = hist.Count > 0 ? hist[hist.Count - 1] : new HistoryEntry("", "", "");
            bool settled = intent == "order" || intent == "goodbye" || LineText.ThanksOnly(text);
            var ties = settled ? Ties.None : LineText.TiesTo(text, last.Heard, last.Said);
            // (an insult's comeback may use anything they said tonight)
            var stale = new HashSet<string>();
            string now = text + (ties != Ties.None ? " " + last.Heard + " " + last.Said : "");
            if (intent != "insult" && !SnapTurn(text))
            {
                var earlier = new List<string>();
                for (int i = Math.Max(0, hist.Count - StaleTurns); i < hist.Count; i++)
                    earlier.Add(hist[i].Heard);
                stale = LineText.LeftBehind(earlier, now, player);
                if (stale.Count > 0 && hist.Count >= 3 && _rng.Randf() < Callback)
                    stale.Clear();
            }
            bool mirror = LineText.AsksMirror(text) || (ties == Ties.Back && LineText.AsksMirror(last.Heard));
            return new LineChecks
            {
                AskedBackLately = SaidWhere(hist, e => true, 3).Exists(l => l.Split(new[] { '?' }, 2) is { Length: 2 } q && q[1].Trim() != "" && LineText.WordCount(q[0]) <= 6),
                Now = text, GenderKnown = LineText.SaysGender(text) || new List<HistoryEntry>(hist).Exists(h => LineText.SaysGender(h.Heard)),
                Ties = ties, Stale = stale, Also = plan.AlsoRefused == "" ? plan.Also : -1, Waits = plan.AlsoRefused != "" ? plan.Also : -1,
                Facts = FactsOf(hist, text, plan, state),
                Allowed = AllowedDrinks(plan, text, state ?? new BarState(), AsksAboutOrder(text)),
                Intent = intent,
                Pours = plan.Action == "pour" || plan.Action == "slide_drink",
                Leaving = ScriptedBartender.SaysBye(text),
                Comebacks = SaidWhere(hist, e => ScriptedBartender.Insults(e.Heard) && e.Action != "pour" && e.Action != "slide_drink", 3),
                PourLines = SaidWhere(hist, e => (e.Action == "pour" || e.Action == "slide_drink") && e.Refusal == "", 2),
                Heard = ties == Ties.Back ? now : text, Player = player, WakeOrder = WakeOrder(plan, state),
                Mirror = mirror && plan.Refusal == "" && !ScriptedBartender.SaysBye(text)
                    && (plan.Action == "wipe_glass" || plan.Action == "lean_in"),
            };
        }

        static readonly System.Text.RegularExpressions.Regex Wants = new System.Text.RegularExpressions.Regex(
            @"\b(?:drink|drinks|glass|round|thirsty|something|anything|whatever|same|more|another|again|refill|hit me|fill|top|pick|choose|usual|get|give|gimme|have|pour|make|take|want|bring|need|order|serve)\b");

        /// <summary>A question that asks for no drink: none named, no word of wanting one ("What's your name?", "Where are you from?").</summary>
        public static bool AsksSomethingElse(string text) =>
            IsQuestion(text) && SmuckoDome.Core.Casino.BarMenu.Match(text) < 0 && SmuckoDome.Core.Casino.BarMenu.OffMenuDrink(text) == ""
            && !Wants.IsMatch(SmuckoDome.Core.Casino.BarMenu.Normalize(text));

        static readonly System.Text.RegularExpressions.Regex AsksForPick = new System.Text.RegularExpressions.Regex(
            @"\b(?:recommend|suggest|what should i (?:drink|have|order|get|try)|what(?:'s| is|s) (?:good|on the (?:board|menu))|what(?:'s| is| do| would) you (?:order|have|got|serve|like to drink)|what have you got|what do you (?:have|serve|sell|pour))\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex MoneyTalk = new System.Text.RegularExpressions.Regex(
            @"\b(?:chips?|money|broke|afford|cost|price|pay|rich|poor|cash)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Earlier exchanges whose subjects count as left behind (<see cref="LineChecks.Stale"/>).</summary>
        public const int StaleTurns = 8;

        /// <summary>The earlier exchanges her line call is shown: the last two when they point back at them, the last one when it's
        /// unclear (or it was a drink and they say thanks), none when they've moved on.</summary>
        public static int ShownTurns(Ties ties, string intent, string text, IReadOnlyList<HistoryEntry> hist)
        {
            if (ties != Ties.None)
                return ties == Ties.Back ? LineHistoryTurns : 1;
            bool served = hist.Count > 0 && (hist[hist.Count - 1].Action == "pour" || hist[hist.Count - 1].Action == "slide_drink");
            return served && intent != "order" && intent != "goodbye" && LineText.ThanksOnly(text) ? 1 : 0;
        }

        /// <summary>
        /// What a retry is told: why, and their words again, never the rejected line. It used to be quoted back ("Not that (you used
        /// that word lately: pick another): 'The mirror doesn't care about your complaints.'"), which put the subject she had to
        /// leave last in the prompt (2026-12-22).
        /// </summary>
        public static string RetryNote(string why, string text) =>
            "\nNot that (" + why + "). Answer this instead, with a new line: " + Prompts.Repr(text);

        /// <summary>The line opens with a drink's name ("Pacifico. ...", "The Grandma. ...").</summary>
        public static bool OpensWithDrink(string say)
        {
            var w = LineText.Shape(say).Split(' ');
            return w.Length > 0 && w[0] == "drink";
        }

        /// <summary>
        /// The take-5 slips fixed in place, no LLM call (latency is the budget): "Poor," -> "Poor thing,"; a history claim the
        /// facts don't support cut out with its clause or sentence ("..., just like last time."); another drink's clause cut
        /// out (a pour keeps its own drink named); a word she leaned on lately dropped ("still"). Each only when the rest still
        /// stands (3+ words, not broken); otherwise the line is left for <see cref="Reject"/> (a retry).
        /// </summary>
        public static string Mend(string say, LineChecks c, IReadOnlyList<string> own, List<string>? fixes = null)
        {
            string s = say;
            if (!c.GenderKnown && LineText.Ungender(s, c.Now) is string anyone && anyone != s)
            {
                s = anyone;
                fixes?.Add("gender");
            }
            string m = LineText.MendAdjective(s);
            if (m != s.Replace('’', '\''))
            {
                s = m;
                fixes?.Add("adjective");
            }
            // (take 8: the stock gaslight's sentence goes, the rest of the snap stays)
            if (!c.StockOk && LineText.StockGaslight(s) && LineText.DropStockGaslight(s) is string unstocked)
            {
                s = unstocked;
                fixes?.Add("stock gaslight");
            }
            for (int k = 0; k < 3; k++)
            {
                var claim = LineText.HistoryClaim(s, c.Facts);
                if (claim == null)
                    break;
                var cut = LineText.StripAt(s, claim.Value.At);
                if (cut == null)
                    break;
                s = cut;
                fixes?.Add("history: " + claim.Value.Text);
            }
            // (a claim that can't be cut is retried: dropping its "still" would hide it, not fix it)
            if (LineText.HistoryClaim(s, c.Facts) != null)
                return s;
            // (take 7: "Another Grandma. You're ..." on a refusal: the tired opener's sentence dropped, not retried; a pour only
            // when the drink is still named after it)
            if (LineText.DropTiredOpener(s, c.Player) is string fresh0 && fresh0 != s
                && (!c.Pours || SmuckoDome.Core.Casino.BarMenu.NamedIn(fresh0).Exists(d => c.Allowed.Contains(d))))
            {
                s = fresh0;
                fixes?.Add("opener: tired");
            }
            // (a pour keeps its drink named, both of two)
            bool Stands(string cut)
            {
                // (a question keeps its answer: "From the shadows. You're not even from there." lost the first half)
                if (c.Intent == "question" && !LineText.KeepsFirst(s, cut))
                    return false;
                if (!c.Pours || c.Allowed.Count == 0)
                    return true;
                var left = SmuckoDome.Core.Casino.BarMenu.NamedIn(cut);
                return left.Exists(d => c.Allowed.Contains(d))
                    && (c.Also < 0 || !SmuckoDome.Core.Casino.BarMenu.NamedIn(s).Exists(d => c.Allowed.Contains(d) && !left.Contains(d)));
            }
            if (c.Pours && c.Also < 0 && c.Allowed.Count > 0)
                foreach (int d in c.Allowed)
                {
                    s = LineText.OrderToName(s, c.Now, d);
                    s = PleaseAfter.Replace(s, "$1$2");   // ("Suds, please. ...": their word, not hers)
                }
            // (her line hers: no hint or order read out, nothing free, no drink nobody pours, pictures rare)
            foreach (var (what, find) in new (string, Func<string, (int At, string Text)?>)[]
            {
                ("hint", x => LineText.ReadsHint(x, c.Angle)), ("their words", x => LineText.ReadsBack(x, c.Now)), ("free", x => FreeOk(c) ? null : LineText.GivesAway(x)),
                ("no such drink", x => c.Facts.Snapping ? null : LineText.InventedDrink(x, c.AllHeard, c.Player)), ("picture", x => c.PlainOnly ? LineText.Picture(x, c.Now) : null),
            })
                for (int k = 0; k < 2; k++)
                {
                    if (!(find(s) is (int, string) slip) || !(LineText.StripAt(s, slip.Item1) is string rest) || !Stands(rest) || LineText.Garbled(rest) != null)
                        break;
                    s = rest;
                    fixes?.Add(what + ": " + slip.Item2);
                }
            // ("Fancy? ...", "Advice? ...", "Bored? ...": one in four lines at most)
            if (c.AskedBackLately && LineText.AsksBack(s, c.Now) && LineText.DropAskBack(s) is string straight && Stands(straight))
            {
                s = straight;
                fixes?.Add("opener: their words");
            }
            // (2026-12-22: the sentence or clause that goes back to a subject they've left)
            for (int k = 0; k < 2; k++)
            {
                if (!(LineText.StaleSubject(s, c.Stale) is (int, string) old) || !(LineText.StripAt(s, old.Item1) is string cut) || !Stands(cut) || LineText.Garbled(cut) != null)
                    break;
                s = cut;
                fixes?.Add("left behind: " + old.Item2);
            }
            // (2026-12-22: "Another Hot Sauce Shot." was the most common retry on the PC: just the word goes)
            if (c.Pours && LineText.DropAnother(s) is string plainer && plainer != s && !LineText.BadOpener(plainer, c.Player))
            {
                s = plainer;
                fixes?.Add("opener: another");
            }
            for (int k = 0; k < 3; k++)
            {
                var other = LineText.OtherDrink(s, c.Allowed);
                if (other == null)
                    break;
                var cut = LineText.StripAt(s, other.Value.At);
                if (cut == null || !Stands(cut))
                    break;
                s = cut;
                fixes?.Add("drink: " + SmuckoDome.Core.Casino.BarMenu.Spoken(other.Value.Drink));
            }
            if (LineText.OverusedIn(s, own) is string w && LineText.StripWord(s, w) is string bare)
            {
                s = bare;
                fixes?.Add("word: " + w);
            }
            // (2026-12-22: "A shot? Oh, you're asking for fire.": named their way, twice retried, then a scripted line)
            int hot = SmuckoDome.Core.Casino.BarMenu.ById("hot");
            if (c.Pours && c.Allowed.Contains(hot) && !SmuckoDome.Core.Casino.BarMenu.NamedIn(s).Contains(hot) && BareShot.IsMatch(s))
            {
                s = BareShot.Replace(s, "Hot Sauce Shot", 1);
                fixes?.Add("drink: the shot's name");
            }
            // (the third pour in a row to open with the drink's name: its sentence goes last, no retry; it was the most common one here)
            if (c.Pours && c.PourLines.Count >= 2 && c.PourLines.TrueForAll(OpensWithDrink) && OpensWithDrink(s) && LineText.SwapSentences(s) is string turned && !OpensWithDrink(turned))
            {
                s = turned;
                fixes?.Add("opener: drink last");
            }
            // (take 6: a goodbye never opens "Mm.")
            if (c.Leaving && LineText.MmOpener(s))
            {
                string cut = LineText.StripInterjection(s);
                if (cut != s)
                {
                    s = cut;
                    fixes?.Add("goodbye: mm");
                }
            }
            // (take 6: an insult's comeback that opens like a recent line or comeback gets a fresh opener, not a retry: both
            // take-6 insult fallbacks came after 2 retries for it)
            if (c.Intent == "insult")
            {
                var taken = new HashSet<string>();
                for (int i = Math.Max(0, own.Count - LineText.OpenerWindow); i < own.Count; i++)
                    taken.Add(LineText.OpenerOf(own[i]));
                foreach (var cb in c.Comebacks)
                    taken.Add(LineText.OpenerOf(cb));
                taken.Remove("");
                if (LineText.FreshOpener(s, o => taken.Contains(o)) is string fresh && fresh != s)
                {
                    s = fresh;
                    fixes?.Add("opener");
                }
            }
            // (take 8: "No more tonight, handsome. Ask me again..." to a tab: a no, but to what? The price of a yes goes after it)
            if (c.MustRefuseTab && LineText.MendTabNo(s, c.TabOpeners.Count) is string plain)
            {
                s = plain;
                fixes?.Add("tab: chips");
            }
            // (take 8: a refused tab opens another way than her last ones, when the no survives it)
            if (c.MustRefuseTab && c.TabOpeners.Count > 0
                && LineText.FreshOpener(s, o => c.TabOpeners.Exists(t => t == o || (t.StartsWith("tab ", StringComparison.Ordinal) && o.StartsWith("tab ", StringComparison.Ordinal)))) is string reopened && reopened != s && LineText.RefusesTab(reopened))
            {
                s = reopened;
                fixes?.Add("opener");
            }
            // (take 6: an uncommon noun or adjective said in her last 5 lines: dropped or swapped)
            for (int k = 0; k < 2; k++)
            {
                if (!(LineText.RepeatedWord(s, own, c.Heard, c.Player) is string rw) || !(LineText.SwapWord(s, rw, own, c.Heard, c.Player) is string swapped))
                    break;
                s = swapped;
                fixes?.Add("word: " + rw);
            }
            return s;
        }

        /// <summary>Water costs nothing: she may say so when she pours it.</summary>
        static bool FreeOk(LineChecks c) => c.Pours && c.Allowed.Count > 0 && new List<int>(c.Allowed).TrueForAll(d => SmuckoDome.Core.Casino.BarRules.Drinks[d].Price == 0);

        static readonly System.Text.RegularExpressions.Regex AsksName = new System.Text.RegularExpressions.Regex(
            @"\b(?:your name|who are you|what do (?:they|people|i) call you)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex PleaseAfter = new System.Text.RegularExpressions.Regex(@"^([A-Z][\w' ]{2,20}), please([.?])");
        static readonly System.Text.RegularExpressions.Regex BareShot = new System.Text.RegularExpressions.Regex(
            @"(?<!\b(?:a|your|best|long|cheap|first|last|only) (?:good |long |cheap )?)\bshot\b|(?<=^(?:and )?(?:a|the|your|one) )shot\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static List<string> SaidWhere(IReadOnlyList<HistoryEntry> h, Predicate<HistoryEntry> which, int n)
        {
            var l = new List<string>();
            for (int i = h.Count - 1; i >= 0 && l.Count < n; i--)
                if (h[i].Said != "" && which(h[i]))
                    l.Insert(0, h[i].Said);
            return l;
        }

        static readonly System.Text.RegularExpressions.Regex OrderQuestion = new System.Text.RegularExpressions.Regex(
            @"\b(what (did )?i (ordered|order|had|have|was drinking|drink|drank|got)|my (last )?(order|usual|drink)|the usual|remember what|what was i)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>They ask what they ordered ("Do you even remember what I ordered?"): their last order may be named.</summary>
        public static bool AsksAboutOrder(string text) => OrderQuestion.IsMatch(text.Replace('’', '\''));

        static bool IsQuestion(string text) =>
            text.Contains("?") || System.Text.RegularExpressions.Regex.IsMatch(text, @"^\W*(what|which|whats|what's)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The plan's drink is named in the line prompt: when she pours it, when they named it, or when they asked a
        /// question it answers ("What's the strongest thing you pour?"). A refusal of a drink she'd have picked for them
        /// ("make me something sad" while broke) doesn't name it (2026-12-20 PC take 5: "Moon Milk, then." two turns after a
        /// Moon Milk refusal).</summary>
        public static bool ShowsDrink(OrderPlan plan, string text) =>
            plan.Drink >= 0 && (plan.Action == "pour" || plan.Action == "slide_drink" || plan.Asked == "" || IsQuestion(text));

        /// <summary>The drinks her line may name this exchange (<see cref="LineChecks.Allowed"/>).</summary>
        public static List<int> AllowedDrinks(OrderPlan plan, string text, BarState s, bool asksOrder)
        {
            var l = new List<int>();
            if (ShowsDrink(plan, text))
                l.Add(plan.Drink);
            if (plan.Also >= 0)
                l.Add(plan.Also);
            if (plan.Refusal == "cheat")
                l.Add(SmuckoDome.Core.Casino.BarMenu.ById("grandma"));
            foreach (int d in SmuckoDome.Core.Casino.BarMenu.NamedIn(text))
                if (!l.Contains(d))
                    l.Add(d);
            int last = SmuckoDome.Core.Casino.BarMenu.ById(s.LastOrder);
            if (asksOrder && last >= 0 && !l.Contains(last))
                l.Add(last);
            return l;
        }

        /// <summary>Tonight's facts from the history (before this exchange) and this exchange's plan.</summary>
        /// <param name="state">The bar state, when known: what the game told her just happened (<see cref="BarState.Recent"/>) and
        /// how drunk they are (take 7).</param>
        public static TonightFacts FactsOf(IReadOnlyList<HistoryEntry> h, string text, OrderPlan plan, BarState? state = null)
        {
            var heard = new List<string>();
            var asked = new List<int>();
            var refusals = new List<string>();
            var served = new List<int>();
            bool left = false;
            foreach (var e in h)
            {
                heard.Add(e.Heard);
                if (e.Drink >= 0 && (e.Action == "pour" || e.Action == "slide_drink") && e.Refusal == "")
                    served.Add(e.Drink);
                if (e.Also >= 0)
                    served.Add(e.Also);
                if (e.Drink >= 0 && (e.Action == "pour" || e.Action == "slide_drink" || e.Action == "refuse"))
                    asked.Add(e.Drink);
                if (e.Refusal != "")
                    refusals.Add(e.Refusal);
                left |= ScriptedBartender.SaysBye(e.Heard);
            }
            bool order = plan.Action == "pour" || plan.Action == "slide_drink" || plan.Action == "refuse";
            if (plan.Drink >= 0 && (plan.Action == "pour" || plan.Action == "slide_drink") && plan.Refusal == "")
                served.Add(plan.Drink);
            if (plan.Also >= 0 && plan.AlsoRefused == "")
                served.Add(plan.Also);
            return new TonightFacts
            {
                Turns = h.Count, Heard = heard, Now = text, Asked = asked, Refusals = refusals, LeftBefore = left, Served = served,
                Drink = order ? plan.Drink : -1, Refusal = plan.Refusal, Snapping = SnapTurn(text) || WakeOrder(plan, state),
                Recent = state?.Recent ?? "", Chips = state?.Chips ?? -1, Tab = state?.Tab ?? 0, Buzz = BuzzLevel(state?.Buzz ?? "") >= 1 ? state!.Buzz : "",
                KnockedOut = state?.KnockedOut ?? 0, JustWokeUp = state?.JustWokeUp ?? false,
            };
        }

        /// <summary>
        /// Tonight's facts as the line call is told them (2026-12-20 PC take 5: real material instead of an invented past): how
        /// many exchanges, drinks served and orders refused, what they've spent (when the tab isn't already in the state), this
        /// drink ordered before; on an insult also their other words tonight (drinks masked), the only things she
        /// may quote. (A compliment had them too until 2026-12-22: "I like your dress" brought the mirror question back.)
        /// </summary>
        public static string FactsText(TonightFacts f, BarState s, bool tab, string intent, IReadOnlyList<HistoryEntry> masked, ICollection<int>? allowed = null)
        {
            var bits = new List<string>();
            if (f.Turns == 0)
                bits.Add("this is the first thing they've said to you");
            else
            {
                int served = 0, refused = 0;
                foreach (var e in masked)
                {
                    if ((e.Action == "pour" || e.Action == "slide_drink") && e.Refusal == "" && e.Drink >= 0)
                        served += e.Also >= 0 ? 2 : 1;
                    if (e.Refusal != "")
                        refused++;
                }
                bits.Add(f.Turns + (f.Turns == 1 ? " exchange" : " exchanges") + ", " + served + " served" + (refused > 0 ? ", " + refused + " refused" : ""));
            }
            // (only when money comes up: told every time, she recited it; 2026-12-22)
            if (s.Tab > 0 && !tab && MoneyTalk.IsMatch(f.Now))
                bits.Add("spent " + s.Tab + " chips here, all paid");
            if (s.JustWokeUp || s.KnockedOut > 0)
                bits.Add(KnockoutFact(s));
            if (f.DrinkBefore && (allowed == null || allowed.Contains(f.Drink)))
                bits.Add("ordered " + SmuckoDome.Core.Casino.BarMenu.Spoken(f.Drink) + " earlier tonight too");
            string t = "Tonight: " + string.Join("; ", bits) + ".";
            if (intent == "insult")
            {
                var words = new List<string>();
                for (int i = masked.Count - 1 - LineHistoryTurns; i >= 0 && words.Count < 3; i--)
                {
                    var w = masked[i].Heard.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length > 0)
                        words.Insert(0, Prompts.Repr(string.Join(" ", w, 0, Math.Min(12, w.Length))));
                }
                if (words.Count > 0)
                    t += " Other things they said tonight: " + string.Join(" / ", words) + ".";
            }
            return t;
        }

        /// <summary>A rejected try still worth keeping as the last resort (its slip is fixed after: a liked line said again, a
        /// drink, the board, the tab, a pet name): not a copy of herself, a template echo, a fragment, a non-answer, or a drink
        /// offered for an insult.</summary>
        public static bool KeepableLine(string say, List<string> own, string heard, int drink, LineChecks? c = null) =>
            (c == null || (LineText.HistoryClaim(say, c.Facts) == null && (c.Pours || LineText.OtherDrink(say, c.Allowed) == null)
                && (!c.Leaving || (LineText.Farewell(say) && !LineText.MmOpener(say)))
                && (!c.MustRefuseTab || LineText.RefusesTab(say)) && !(c.Mirror && LineText.DeniesMirror(say))))
            && (c == null || (!LineText.Narrates(say, "Lilith") && LineText.ReadsHint(say, c.Angle) == null && (FreeOk(c) || LineText.GivesAway(say) == null) && (c.Pours || c.Facts.Snapping || LineText.InventedDrink(say, c.AllHeard, c.Player) == null)))
            && !LineText.EchoOnly(say, heard) && !(drink >= 0 && LineText.BareOrder(say, heard))
            && LineText.Garbled(say) == null
            && LineText.CopiesOwn(say, own) == null && LineText.EchoesShape(say, own) == null && !LineText.TooShort(say)
            && LineText.SameOpener(say, own) == null
            && !LineText.NotAReply(say, heard) && !(drink < 0 && ScriptedBartender.Insults(heard) && (LineText.OffersDrink(say) || LineText.Concedes(say, heard)));

        /// <summary>(The first reason found; <see cref="KeepableLine"/> checks the line for every unkeepable one.)</summary>
        public static bool Keepable(string why) =>
            why != CopyWhy && why != SamePatternWhy && why != TooShortWhy && why != NotAReplyWhy && why != InsultWhy && why != ConcedeWhy
            && why != SameOpenerWhy && why != "empty" && why != GarbledWhy && why != HistoryWhy && why != OtherDrinkWhy && why != FarewellWhy
            && why != FarewellMmWhy && why != NoTabWhy && why != MirrorWhy && why != EchoWhy && why != BareOrderWhy && why != HintWhy && why != FreeWhy;

        /// <summary>The slips fixed in place instead of retried (2026-12-20 PC take 4: retries cost ~0.2 s each): a pet name
        /// she's used too lately is cut, and a leading interjection ("Mm.", "Oh.") she opened a recent line with too.</summary>
        public static string Polish(string say, IReadOnlyList<string> own, IReadOnlyList<string>? older = null)
        {
            if (LineText.StalePet(say, older ?? own) is string pet)
                say = LineText.StripPet(say, pet);
            if (LineText.SameOpener(say, own) != null)
            {
                string bare = LineText.StripInterjection(say);
                if (bare != say)
                    say = bare;
            }
            return say;
        }

        /// <summary>A turn she may snap on (2026-12-20 owner): an insult, begging for credit, or pushing her around. Her line
        /// snaps when it is also annoyed (<see cref="LineChecks.ForMood"/>); only then may she gaslight.</summary>
        public static bool SnapTurn(string text) =>
            ScriptedBartender.Insults(text) || ScriptedBartender.AsksCredit(text) || ScriptedBartender.Pushy(text);

        /// <summary>The chance her line is told to tease their buzz when they've been drinking and the level hasn't gone up since
        /// she last did (take 7: "sometimes, not every line"). A level higher than the last one teased always gets it.</summary>
        public const double BuzzTease = 0.4;

        /// <summary>A bar level by name (BarRules.LevelNames: 0 "SOBER" ... 4 "LEGLESS"; 0 for "" or unknown).</summary>
        public static int BuzzLevel(string buzz) =>
            Math.Max(0, Array.IndexOf(SmuckoDome.Core.Casino.BarRules.LevelNames, (buzz ?? "").Trim().ToUpperInvariant()));

        /// <summary>
        /// Her line teases their state this time (2026-12-20 PC take 7: at buzz 59, "How do I look right now? Be honest." got "You
        /// look like a man who's just won a bet he didn't know he was in."): only when BarState.Buzz is TIPSY or worse; always when
        /// the level is higher than the last one teased (just got tipsy, just woke from passing out), else now and then
        /// (<see cref="BuzzTease"/>). Never when sober (sobering up resets it). Wasted, legless or just woken, <see cref="MockHint"/>
        /// takes its place.
        /// </summary>
        public bool TeaseBuzz(string player, BarState s, OrderPlan plan)
        {
            int lv = BuzzLevel(s.Buzz);
            if (lv < 1)
            {
                _buzzTeased.Remove(player);
                return false;
            }
            _buzzTeased.TryGetValue(player, out int last);
            if (lv > last)
            {
                _buzzTeased[player] = lv;
                return true;
            }
            if (lv < last)
                _buzzTeased[player] = lv;   // (sobering: the next level up is news again)
            return _rng.Randf() < BuzzTease;
        }

        /// <summary>The buzz hint for the line call (take 7).</summary>
        public static string BuzzHint(string buzz) =>
            "They've been drinking (" + buzz.Trim().ToLowerInvariant() + "): let your line tease them about the state they're in, lightly"
            + " and in passing, as part of your answer.";

        // ------------------------------------------------------------------ no cut-off: mockery (the owner 2026-12-20)
        // She keeps serving however drunk they get. Wasted or legless (or just woken from passing out) her line mocks them for
        // it; a boozy order after the nap gets an insult (a snap: annoyed or an eye roll, gaslighting allowed). The knockout is
        // tonight's fact (BarState.KnockedOut / JustWokeUp), so she may bring it up on any turn.

        /// <summary>Wasted or legless (BarRules level 3+), or just woken from passing out: her line mocks how drunk they got.</summary>
        public static bool MockTurn(BarState? s) => s != null && (BuzzLevel(s.Buzz) >= 3 || s.JustWokeUp);

        /// <summary>A boozy drink served to them after they passed out tonight, while they're still drinking (just woken, or
        /// tipsy or worse): she pours it and insults them for it. Water, coffee and pickle juice don't count.</summary>
        public static bool WakeOrder(OrderPlan plan, BarState? s)
        {
            if (s == null || (s.KnockedOut <= 0 && !s.JustWokeUp))
                return false;
            if (!(s.JustWokeUp || BuzzLevel(s.Buzz) >= 1))
                return false;
            bool pours = (plan.Action == "pour" || plan.Action == "slide_drink") && plan.Refusal == "";
            return pours && plan.Drink >= 0 && SmuckoDome.Core.Casino.BarRules.Drinks[plan.Drink].Buzz != 0.0;
        }

        /// <summary>The scripted set for a mocked pour, or "": "pour_woke" (a <see cref="WakeOrder"/>), "pour_drunk" (a
        /// <see cref="MockTurn"/>). <see cref="ScriptedSet"/> uses it only when the persona has the set.</summary>
        public static string DrunkSet(OrderPlan plan, BarState? s)
        {
            if (WakeOrder(plan, s))
                return "pour_woke";
            bool pours = (plan.Action == "pour" || plan.Action == "slide_drink") && plan.Refusal == "";
            return pours && MockTurn(s) ? "pour_drunk" : "";
        }

        /// <summary>The knockout as the line call's facts say it.</summary>
        public static string KnockoutFact(BarState s)
        {
            int n = Math.Max(1, s.KnockedOut);
            string times = n == 1 ? "once" : n == 2 ? "twice" : n + " times";
            return "passed out face down on your bar " + times + " tonight" + (s.JustWokeUp ? ", and just woke up" : "");
        }

        /// <summary>The mockery hint (wasted, legless or just woken), in place of the buzz hint.</summary>
        public static string MockHint(BarState s)
        {
            string state = s.JustWokeUp ? "just woke up after passing out on your bar"
                : BuzzLevel(s.Buzz) >= 4 ? "legless, about to pass out" : "wasted";
            return "They're " + state + ": tease or insult them for how drunk they got, as part of your answer."
                + " You still serve them: you never cut anyone off.";
        }

        /// <summary>A boozy order right after passing out (<see cref="WakeOrder"/>): pour it, with an insult.</summary>
        public const string WakeHint =
            "They passed out on your bar and now want more booze: pour it, but insult them for it, cold and cutting."
            + " Their nap is a real fact tonight: use it.";

        /// <summary>Told to the line call on a snapping turn: the one place she may invent a past (owner, 2026-12-20).</summary>
        public static readonly string SnapHint =
            "They provoked you, so here you may gaslight them: claim a past with them that plainly never happened, the obvious kind,"
            + " in new words.";

        // ------------------------------------------------------------------ how she snaps (take 8)
        // 2026-12-21: all three takes refused the tab with "That's not what you said last night" and no "no". The phrase was in the
        // system prompt, in the snap hint and in no repeat check, and gaslighting was the only thing the hint offered. Now a
        // refused tab says no, in one of these ways; gaslighting is one of them.

        /// <summary>The ways to refuse a tab; the last is the gaslight (<see cref="SnapHint"/>).</summary>
        static readonly string[] TabWays =
        {
            "mock what their promises are worth.",
            "laugh at the very idea, low and warm.",
            "be brief and icy.",
            "purr it, as if turning them down were a kiss.",
            "",
        };

        static int Gaslight => TabWays.Length - 1;
        /// <summary>Snaps between two stock gaslights, at least, and the chance she gets one after that.</summary>
        public const int StockWindow = 6;
        public const double StockChance = 0.3;

        /// <summary>The hint for a snapping turn, a way she didn't use in her last two snaps. For anything but a tab it's the
        /// gaslight or, when she just gaslit, nothing extra (the insult hint has its comeback shapes).</summary>
        string NextSnap(bool tab, LineChecks checks)
        {
            int way = Gaslight;
            if (tab)
            {
                var free = new List<int>();
                for (int i = 0; i < TabWays.Length; i++)
                    if (!_snapWays.Contains(i))
                        free.Add(i);
                way = free[_rng.RandiRange(0, free.Count - 1)];
            }
            else if (!checks.WakeOrder && _snapWays.Count > 0 && _snapWays[_snapWays.Count - 1] == Gaslight)
                way = -1;
            _snapWays.Add(way);
            if (_snapWays.Count > 2)
                _snapWays.RemoveAt(0);
            checks.StockOk = way == Gaslight && _sinceStock >= StockWindow && _rng.Randf() < StockChance;
            checks.TabOpeners = new List<string>(_tabOpeners);
            return !tab ? (way == Gaslight ? SnapHint : "") : way == Gaslight ? "Say no to the tab out loud. " + SnapHint : "Say no out loud, and " + TabWays[way];
        }

        void NoteSnap(string say, bool tab)
        {
            _sinceStock = LineText.StockGaslight(say) ? 0 : _sinceStock + 1;
            if (!tab)
                return;
            _tabOpeners.Add(LineText.OpenerOf(say));
            if (_tabOpeners.Count > 3)
                _tabOpeners.RemoveAt(0);
        }

        /// <summary>Told to the line call when they ask why she isn't in the mirror: it's true (the lounge's mirror doesn't
        /// render her), and she's smug about it.</summary>
        public const string MirrorHint =
            "They noticed the mirror doesn't show you. It's true: you're a vampire, you have no reflection. Be smug about it.";

        /// <summary>Told when they mention a mirror any other way ("Nice mirror."). It was in the persona's brief, so in every
        /// prompt, until 2026-12-22.</summary>
        public const string MirrorFact = "You're a vampire: no mirror shows you.";

        /// <summary><see cref="AnswerHint(string)"/> without the comeback shapes that open like one of <paramref name="openers"/>
        /// (2026-12-20 PC take 6: "Says the man who..." in the hint after her "Says the man who..." comeback).</summary>
        public static string AnswerHint(string intent, ICollection<string> openers)
        {
            if (intent != "insult")
                return AnswerHint(intent);
            var shapes = new List<string>();
            foreach (var sh in ComebackShapes)
                if (!openers.Contains(LineText.OpenerOf(sh)))
                    shapes.Add(sh);
            if (shapes.Count == 0)
                shapes.Add(ComebackShapes[ComebackShapes.Length - 1]);
            return InsultHint(shapes);
        }

        static string InsultHint(IList<string> shapes) =>
            "They just insulted you: answer the insult itself, in character, with a cutting comeback built on what they"
            + " really said or did tonight, or turn it back on them (they're the problem). Never agree with it or apologise."
            + " Shapes, not lines to copy: \"" + string.Join("\" / \"", shapes) + "\". Don't offer them a drink.";

        /// <summary>The comeback shapes the insult hint shows (also in the repeat pool, so she says her own, not these).</summary>
        public static readonly string[] ComebackShapes =
        {
            "Says the one who tips in loose change.",
            "Careful. I've outlived better critics than you.",
            "Keep talking. I collect people like you, and I never dust them.",
        };

        /// <summary>What they just said, as the line call is told to answer it: "insult", "goodbye", "compliment", "order"
        /// (she pours, refuses or points at the board), "question" or "talk".</summary>
        public static string IntentOf(string text, OrderPlan plan)
        {
            bool pours = plan.Action == "pour" || plan.Action == "slide_drink";
            if (plan.Action == "none" || ScriptedBartender.SaysBye(text))
                return "goodbye";
            if (ScriptedBartender.Insults(text) && !pours)
                return "insult";
            if (pours || plan.Action == "refuse" || plan.Action == "ask_menu")
                return "order";
            if (plan.Action == "lean_in" || ScriptedBartender.Compliments(text))
                return "compliment";
            if (text.Contains("?"))
                return "question";
            return "talk";
        }

        /// <summary>The per-intent instruction after their words (2026-12-20 PC take 4: a compliment got "The hot sauce shot was
        /// never a drink.", a goodbye got "the water never gets cold enough to save you", two insults got "You're right.").</summary>
        public static string AnswerHint(string intent)
        {
            switch (intent)
            {
                case "insult":
                    return InsultHint(ComebackShapes);
                case "goodbye":
                    return "They're leaving: say goodnight, a sultry send-off that lets them go (don't ask them to stay) and nothing else.";
                case "compliment":
                    return "They paid you a compliment: take it, sultry and a little smug, as if you knew; tease them back if you like."
                        + " Don't argue with it, correct it or change the subject.";
                case "question":
                    return "Answer their question.";
                case "talk":
                    return "Answer what they said, about that.";
            }
            return "";
        }

        /// <summary>The scripted set for an action: "refuse_chips" etc. when the persona has one, "insult" for an insult that
        /// pours nothing, else the action's.</summary>
        public string ScriptedSet(string action, string refusal, bool insult = false, bool goodbye = false, string drunk = "", bool mirror = false)
        {
            if (goodbye && _p.Scripted.ContainsKey("none"))
                return "none";   // (take 5: the scripted goodbye is the last resort for a goodbye)
            if (drunk != "" && _p.Scripted.ContainsKey(drunk))
                return drunk;   // (no cut-off: a pour while wasted, legless or just woken gets mocked)
            if (action == "refuse" && refusal != "" && _p.Scripted.ContainsKey("refuse_" + refusal))
                return "refuse_" + refusal;
            if (insult && action != "pour" && action != "slide_drink" && action != "refuse" && _p.Scripted.ContainsKey("insult"))
                return "insult";
            if (mirror && _p.Scripted.ContainsKey("mirror"))
                return "mirror";
            return _p.Scripted.ContainsKey(action) ? action : "wipe_glass";
        }

        string PickScripted(string set, List<string> own, TonightFacts? facts = null)
        {
            if (!_p.Scripted.TryGetValue(set, out var ls) || ls.Lines.Count == 0)
                return "Mm.";
            // (take 6: a scripted line that claims a past tonight doesn't show, only when she snaps; persona.json lines keep their
            // wording, their voice is pre-rendered)
            var lines = facts == null ? ls.Lines : ls.Lines.FindAll(l => LineText.HistoryClaim(l, facts) == null);
            if (lines.Count == 0)
                lines = ls.Lines;
            // (not one she said tonight, to anybody: "Tell it to the glass." came 13 times in the PC's batch)
            var heardTonight = new List<string>(_fresh.PhrasesSaid);
            var fresh = lines.FindAll(l => !own.Contains(l) && !heardTonight.Contains(l));
            if (fresh.Count == 0)
                fresh = lines.FindAll(l => !own.Contains(l));
            var from = fresh.Count > 0 ? fresh : lines;
            return from[_rng.RandiRange(0, from.Count - 1)];
        }

        bool SnappedLately(string player)
        {
            var h = History(player);
            for (int i = Math.Max(0, h.Count - 3); i < h.Count; i++)
                if (h[i].Mood == "annoyed" || h[i].Mood == "eyeroll")
                    return true;
            return false;
        }

        /// <summary>What one exchange does, decided before her line: the action, the drink (named in her line; ordered only
        /// when the action pours) and why she refuses ("chips", "cheat", "queued", "credit"; "" none).</summary>
        /// <param name="Asked">How they asked for a drink they didn't name ("something sad"; "" when they named it or no
        /// drink), so her line answers their words, not the menu (2026-12-20 PC take 4: "make me something sad" got "You
        /// can't afford Moon Milk.", as if he'd ordered Moon Milk again).</param>
        /// <param name="Also">The second drink of the order ("a beer and a shot"), poured too (-1 none).</param>
        /// <param name="AlsoRefused">Why the second one isn't served ("chips", "cheat"; "" it is).</param>
        public sealed record OrderPlan(string Action, int Drink, string Refusal, string Asked = "", int Also = -1, string AlsoRefused = "");

        /// <summary>The phrase that left drink <paramref name="d"/> to her ("something sad", "surprise me"), or "" when their
        /// words name it (or nothing at all).</summary>
        public static string AskedFor(string text, int d)
        {
            if (d < 0 || d >= SmuckoDome.Core.Casino.BarMenu.Aliases.Length)
                return "";
            string n = SmuckoDome.Core.Casino.BarMenu.Normalize(text);
            string choice = "";
            foreach (var a in SmuckoDome.Core.Casino.BarMenu.Aliases[d])
                if (n.Contains(" " + a + " "))
                {
                    if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) < 0)
                        return "";
                    if (a.Length > choice.Length)
                        choice = a;
                }
            return choice;
        }

        /// <summary>The order for an exchange (Core BarMenu.Decide: their words, then her brain's drink, then "another"; an
        /// off-menu ask orders nothing), refused up front when it can't be served (BarRules.Refusal: the same checks the
        /// server's order makes), so her line says what happens (2026-12-20 PC take 2: two orders were refused for chips
        /// after she'd said she was pouring, and her line named another drink than the one rung up).</summary>
        public static OrderPlan Plan(string text, string action, string brainDrink, BarState s)
        {
            var (d, a) = SmuckoDome.Core.Casino.BarMenu.Decide(text, action, brainDrink, s.LastOrder);
            string asked = AskedFor(text, d);
            // (2026-12-22: "And a shot." after a beer slid them "another" shot)
            if (a == "slide_drink" && d >= 0 && d != SmuckoDome.Core.Casino.BarMenu.ById(s.LastOrder))
                a = "pour";
            if (a == "pour" || a == "slide_drink")
            {
                string why = SmuckoDome.Core.Casino.BarRules.Refusal(d, s.Chips, s.Cheat, s.Waiting);
                if (why != "")
                    return new OrderPlan("refuse", d, why, asked);
                int also = SmuckoDome.Core.Casino.BarMenu.MatchSecond(text);
                string whyAlso = also < 0 ? "" : SmuckoDome.Core.Casino.BarRules.Refusal(also, s.Chips < 0 ? -1 : s.Chips - SmuckoDome.Core.Casino.BarRules.Drinks[d].Price, s.Cheat, false);
                return new OrderPlan(a, d, "", asked, also, whyAlso);
            }
            if (a == "refuse")
            {
                // (begging for credit is refused as that, whatever they can pay: 2026-12-20 PC take 3, "put this one on my tab"
                // was refused for chips, and her line mixed the price, the tab and debts: "Chips don't owe debts")
                string why = ScriptedBartender.AsksCredit(text) ? "credit"
                    : d >= 0 ? SmuckoDome.Core.Casino.BarRules.Refusal(d, s.Chips, s.Cheat, s.Waiting) : "";
                if (why == "" && s.Chips == 0)
                    why = "chips";
                return new OrderPlan(a, d, why, asked);
            }
            return new OrderPlan(a, d, "");
        }

        /// <summary>The tab is hers to bring up only when it matters: they ask for credit, or can't pay.</summary>
        public static bool TabRelevant(string text, OrderPlan plan) =>
            ScriptedBartender.AsksCredit(text) || plan.Refusal == "chips" || plan.Refusal == "credit";

        /// <summary>What her body does, told to the line call: the action, the drink by name, why she refuses.</summary>
        public string Does(OrderPlan plan, BarState s, string text)
        {
            string name = SmuckoDome.Core.Casino.BarMenu.Spoken(plan.Drink);
            int price = plan.Drink >= 0 ? SmuckoDome.Core.Casino.BarRules.Drinks[plan.Drink].Price : 0;
            // (2026-12-20 PC take 3: told the price, she said "Pacifico. Ten chips." and "Suds. Ten chips.", and turned "(50
            // chips)" into "the one that's already lost you 50 chips": a pour names the drink, not its price)
            string does = Body(plan, s, text, name, price);
            // (2026-12-22: "Can I get a beer?" got "Suds, darling. You're not getting a beer.": she didn't know they're the same)
            if ((plan.Action == "pour" || plan.Action == "slide_drink") && plan.Asked == "")
            {
                does += OtherName(text, plan.Drink);
                if (plan.AlsoRefused == "")
                    does += OtherName(text, plan.Also);
            }
            if (plan.Asked != "" && name != "" && ShowsDrink(plan, text) && (plan.Action == "pour" || plan.Action == "slide_drink" || plan.Action == "refuse"))
                does += " They didn't name a drink: they asked for \"" + plan.Asked + "\", and " + name + " is your pick for that.";
            return does;
        }

        /// <summary>" Suds is this bar's beer." when their word for drink <paramref name="d"/> isn't its name, else "".</summary>
        static string OtherName(string text, int d)
        {
            if (d < 0)
                return "";
            string n = SmuckoDome.Core.Casino.BarMenu.Normalize(text), said = "";
            string name = SmuckoDome.Core.Casino.BarMenu.Normalize(SmuckoDome.Core.Casino.BarRules.Drinks[d].Name);
            foreach (var a in SmuckoDome.Core.Casino.BarMenu.Aliases[d])
                if (n.Contains(" " + a + " ") && a.Length > said.Length && Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) < 0)
                    said = a;
            return said == "" || name.Contains(" " + said + " ") || n.Contains(name) ? "" : " " + SmuckoDome.Core.Casino.BarMenu.Spoken(d) + " is this bar's " + said + ".";
        }

        static readonly System.Text.RegularExpressions.Regex Ordering = new System.Text.RegularExpressions.Regex(
            @"\b(?:get|have|give|gimme|pour|take|want|bring|grab|please|make me)\b|^(?:(?:uh|um|ok|okay|and|then|just|yeah|so) )*(?:a|an|one|the)\b");
        static readonly System.Text.RegularExpressions.Regex AsksAboutMenu = new System.Text.RegularExpressions.Regex(
            @"\b(?:how much|whats|what|which|do you|have you got|is there|are there|any)\b");

        string Body(OrderPlan plan, BarState s, string text, string name, int price)
        {
            bool polite = !Provoked(text);
            string also = SmuckoDome.Core.Casino.BarMenu.Spoken(plan.Also);
            if (also != "" && plan.AlsoRefused == "" && (plan.Action == "pour" || plan.Action == "slide_drink"))
                return "you pour them both drinks they ordered, " + name + " and " + also + ". Say both names, " + name + " and " + also
                    + ", and no other drink, with a remark of your own (not the price).";
            if (also != "" && (plan.Action == "pour" || plan.Action == "slide_drink"))
                return "you pour them " + name + ", but not " + also + ": " + (plan.AlsoRefused == "cheat" ? "no Grandma for cheats" : "they can't pay for both")
                    + ". Say its name, " + name + ", and that " + also + " has to wait.";
            switch (plan.Action)
            {
                case "pour":
                    return "you pour them " + name + (price == 0 ? " (it's free)" : "") + ". Say its name, " + name
                        + ", anywhere in the line, and no other drink, with a remark of your own (not its price).";
                case "slide_drink":
                    return "you slide them another " + name + ". Say its name, " + name + ", anywhere in the line, and no other drink.";
                case "refuse":
                    string tone = polite ? " They asked nicely: turn them down teasing and sultry, never cross." : "";
                    switch (plan.Refusal)
                    {
                        case "chips":
                            if (!ShowsDrink(plan, text) && plan.Asked != "")
                                return "you refuse: they asked for \"" + plan.Asked + "\", and they can't afford anything like that"
                                    + (s.Chips >= 0 ? " (they have " + s.Chips + " chips)." : ".") + tone;
                            return (name != "" && s.Chips >= 0
                                ? "you refuse: they can't afford " + name + " (" + price + " chips; they have " + s.Chips + ")."
                                : "you refuse: they have no chips.") + tone;
                        case "cheat": return "you refuse: no Grandma for cheats.";
                        case "queued": return "you tell them to wait: their last order is still coming, and you take one waiting order"
                            + " each on top of the one you're making." + tone;
                        case "credit": return "you refuse: no credit and no tab, ever; chips on the bar first.";
                    }
                    return _p.Describe("refuse") + tone;
                case "ask_menu":
                    string off = SmuckoDome.Core.Casino.BarMenu.OffMenuDrink(text);
                    if (off == "" && name != "" && AsksForPick.IsMatch(text))
                        return "you point them at the chalk board behind you, where the menu is, and recommend " + name + " from it. Name it and the board, and no other drink.";
                    return (off != "" ? "you don't pour " + off + " here" : "you don't pour that here")
                        + ": you point them at the chalk board behind you, where the menu is. Say it's on the board.";
            }
            return _p.Describe(plan.Action);
        }

        /// <summary>Provoked: insults, haggling, begging for credit, pushing her around, refusing to pay.</summary>
        public static bool Provoked(string text) =>
            ScriptedBartender.Insults(text) || ScriptedBartender.AsksCredit(text) || ScriptedBartender.Haggles(text) || ScriptedBartender.Pushy(text);

        /// <summary>The action call's refuse needs a reason (2026-12-20 PC live test: "That dealer is cheating, I swear." was
        /// refused 4/4): with chips, no credit asked, no drink asked for, it is small talk (wipe_glass).</summary>
        public static string GuardAction(string action, string text, BarState state, string drink)
        {
            if (action == "refuse" && state.Chips != 0 && drink == "" && !ScriptedBartender.AsksCredit(text)
                && !ScriptedBartender.AsksForDrink(text) && SmuckoDome.Core.Casino.BarMenu.Match(text) < 0)
                return "wipe_glass";
            // (2026-12-22: "uh yeah let me get a beer" was pointed at the board: a drink on the menu, asked for, is poured)
            if (action == "ask_menu" && SmuckoDome.Core.Casino.BarMenu.Match(text) >= 0 && SmuckoDome.Core.Casino.BarMenu.OffMenuDrink(text) == "")
            {
                string said = SmuckoDome.Core.Casino.BarMenu.Normalize(text).Trim();
                if (Ordering.IsMatch(said) && !AsksAboutMenu.IsMatch(said))
                    return "pour";
            }
            // (take 8: "I'm going to put a better song on. Goodnight, gorgeous." picked lean_in, so her line was told she leans in,
            // amused by their attempt, and to say goodnight)
            if ((action == "lean_in" || action == "wipe_glass") && ScriptedBartender.SaysBye(text) && !ScriptedBartender.Insults(text))
                return "none";
            // (2026-12-22: "Thanks." picked none too, so she said goodnight to somebody still drinking)
            if (action == "wipe_glass" && AsksForPick.IsMatch(text) && SmuckoDome.Core.Casino.BarMenu.Match(text) < 0 && drink == "")
                return "ask_menu";
            if (action == "none" && LineText.AsksMirror(text) && !ScriptedBartender.SaysBye(text))
                return "wipe_glass";
            if (action != "lean_in" && LineText.ThanksOnly(text) && !ScriptedBartender.SaysBye(text))
                return "wipe_glass";
            return action;
        }

        /// <summary>
        /// The server's mood rule (2026-12-20 PC take 2: she was annoyed 7, amused 5, eyeroll 3 and never sultry, and snapped
        /// at a polite first order). Sultry is her default. She snaps (annoyed) only when provoked: insults or begging for
        /// credit -> annoyed; haggling or pushing -> eyeroll at least. Unprovoked, an annoyed / eyeroll line becomes sultry,
        /// unless <paramref name="comicTurn"/> keeps it (the brain rolls that now and then); an off-menu ask or a goodbye
        /// gets at most an eye roll; a bored order or flirt is sultry. A <paramref name="wakeOrder"/> (more booze right after
        /// passing out) is annoyed or an eye roll, whatever the line said.
        /// </summary>
        public static string MoodFor(string mood, string action, string text, IReadOnlyList<string> moods, bool comicTurn = false, bool wakeOrder = false)
        {
            bool snap = mood == "annoyed" || mood == "eyeroll";
            string want = mood;
            if (wakeOrder)
                // (the owner 2026-12-20: more booze straight after passing out gets an insult, annoyed or an eye roll)
                want = snap ? mood : "eyeroll";
            else if (ScriptedBartender.Insults(text) || ScriptedBartender.AsksCredit(text))
                want = snap ? mood : "annoyed";
            else if (ScriptedBartender.Haggles(text) || ScriptedBartender.Pushy(text))
                want = snap ? mood : "eyeroll";
            else if (action == "refuse")
                // (2026-12-20 PC take 3: she snapped at a polite "Moon Milk, please." she couldn't serve: an unprovoked no is
                // teasing, sultry or a smirk, never cross)
                want = snap ? "sultry" : mood == "bored" || mood == "sultry" ? "smirk" : mood;
            else if (ScriptedBartender.SaysBye(text) || action == "ask_menu" || action == "none")
                want = mood == "annoyed" ? "eyeroll" : mood == "bored" ? "sultry" : mood;
            else if (snap)
                want = comicTurn ? mood : "sultry";
            else if (mood == "bored" && (action == "pour" || action == "slide_drink" || action == "lean_in"))
                want = "sultry";
            foreach (var m in moods)
                if (m == want)
                    return want;
            return mood;
        }

        /// <summary>Adds an exchange to the player's history (also used for scripted replies, so the LLM sees them later).</summary>
        public void Remember(string player, string heard, string action, string said, string mood = "", int drink = -1, string refusal = "", int also = -1)
        {
            if (!_history.TryGetValue(player, out var h))
                _history[player] = h = new List<HistoryEntry>();
            h.Add(new HistoryEntry(heard, action, said, mood, drink, refusal, also));
            if (h.Count > 20)
                h.RemoveAt(0);
        }
    }
}
