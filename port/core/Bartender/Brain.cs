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
        /// <summary>Why each rejected try was retried, in order (the host logs it: 2026-12-20 PC take 4, latency).</summary>
        public List<string> RetryWhy { get; init; } = new List<string>();
        /// <summary>Why she refuses ("chips", "cut", "cheat", "queued", "credit"; "" none): the server's scripted refusal set.</summary>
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
        /// <summary>Earlier turns the line call sees (the action call sees persona history_turns): customer words and actions
        /// only. Fewer, and without her own last line, so old context doesn't leak into the answer (take 4: a goodbye about
        /// the water she'd poured, "Moon Milk" in an answer to "make me something sad") and the prompt is shorter.</summary>
        public const int LineHistoryTurns = 2;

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
            // the order is decided before her line is written, and her line is told it (2026-12-20 PC take 2)
            var plan = Plan(text, GuardAction(action0, text, state, brainDrink), brainDrink, state);
            string action = plan.Action;
            bool pours = action == "pour" || action == "slide_drink";
            int drink = pours ? plan.Drink : -1;
            bool tab = TabRelevant(text, plan);
            bool insult = ScriptedBartender.Insults(text);
            string intent = IntentOf(text, plan);
            string user = Prompts.LineUser(player, state, History(player), LineHistoryTurns, text, Does(plan, state, text), tab, AnswerHint(intent));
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
            bool tabLately = false;
            for (int i = Math.Max(0, own.Count - TabCooldown); i < own.Count; i++)
                tabLately |= LineText.MentionsTab(own[i]);
            double ttft = 0, ttftMax = 0, lineS = 0;
            int retries = 0, calls = 0;
            var retryWhy = new List<string>();
            string say = "", mood = "", note = "", keep = "", keepMood = "";
            bool ok = false;
            for (int attempt = 0; attempt < MaxTries; attempt++)
            {
                string body = Prompts.ChatBody(Prompts.PersonaSystem(_p, Examples(player)), user + note, Prompts.LineSchema(_p),
                    _p.SayTemperature, _p.MaxSayTokens, true, 1);
                var r = await _llm.ChatAsync(body, true, ct).ConfigureAwait(false);
                calls++;
                if (attempt == 0)
                    ttft = r.TtftS;
                ttftMax = Math.Max(ttftMax, r.TtftS);
                lineS += r.TotalS;
                var j = LineText.SafeJson(r.Text);
                // (slips fixed in place, no retry: a pet name used lately, an interjection opener said lately; take 4)
                string candidate = Polish(LineText.StripMoodLabel(j.Get("say", null) as string ?? "", _p.Moods), own);
                string m = j.Get("mood", null) as string ?? "";
                string? why = Reject(candidate, player, pool, own, drink, tab || !tabLately, text, action, older);
                if (why == null)
                {
                    say = candidate;
                    mood = m;
                    ok = true;
                    break;
                }
                if (candidate != "" && Keepable(why) && KeepableLine(candidate, own, text, drink))
                {
                    keep = candidate;   // (the best fallback: fixable, not a copy of herself)
                    keepMood = m;
                }
                if (attempt == MaxTries - 1 || lineS >= RetryBudgetS)
                    break;
                retries = attempt + 1;
                retryWhy.Add(why);
                // fresh examples only when she copied a liked line: any other change to the system prompt throws away
                // llama-server's cached prefix and the retry pays for the whole prompt again (take 4 latency)
                if (why == RepeatWhy)
                    _examples.Remove(player);
                note = "\nNot that (" + why + "): " + Prompts.Repr(candidate) + ". Say something new.";
            }
            string fallback = "";
            if (!ok)
            {
                if (keep != "")
                {
                    say = keep;   // (a liked line said again or a fixable slip is still in character)
                    mood = keepMood;
                }
                else
                {
                    // every try copied her own recent lines: a scripted line for the action instead
                    var set = ScriptedSet(plan.Action, plan.Refusal, insult);
                    say = PickScripted(set, own);
                    mood = _p.Scripted.TryGetValue(set, out var ls) ? ls.Mood : "";
                    fallback = "repeats";
                }
            }
            if (drink >= 0 && fallback == "")
                say = LineText.FixDrink(say, drink);
            say = LineText.Clean(LineText.StripName(say, player), _p.MaxWords);
            if (fallback == "")
            {
                // (the last try's fixable slips: a scripted line stays as written, its voice is pre-rendered)
                if (action == "ask_menu")
                    say = LineText.FixBoard(say);
                if (LineText.StalePet(say, own) is string pet)
                    say = LineText.StripPet(say, pet);
            }
            if (say == "")
                say = "Mm.";
            if (!_p.Moods.Contains(mood))
                mood = _p.Moods.Contains("sultry") ? "sultry" : _p.Moods[0];
            bool comic = false;
            if ((mood == "annoyed" || mood == "eyeroll") && !Provoked(text) && action != "refuse" && History(player).Count >= 2 && !SnappedLately(player))
                comic = _rng.Randf() < ComicTurn;
            mood = MoodFor(mood, action, text, _p.Moods, comic);
            timings["llm_say_ttft_s"] = Math.Round(ttft, 3);
            timings["llm_say_ttft_max_s"] = Math.Round(ttftMax, 3);
            timings["llm_say_total_s"] = Math.Round(lineS, 3);
            timings["llm_say_calls"] = calls;
            timings["llm_retries"] = retries;
            timings["llm_total_s"] = Math.Round(lineS + aS, 3);
            Remember(player, text, action, say, mood);
            return new BrainReply
            {
                Say = say, Mood = mood, Action = action, Drink = drink >= 0 ? SmuckoDome.Core.Casino.BarRules.Drinks[drink].Id : "",
                Refusal = plan.Refusal, Retries = retries, RetryWhy = retryWhy, Fallback = fallback, Timings = timings,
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
            List<string>? older = null)
        {
            if (say.Trim() == "")
                return "empty";
            if (LineText.TooShort(say))
                return TooShortWhy;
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
                return "a tired opener";
            if (LineText.NamesMood(say, _p.Moods))
                return "never say a mood word";
            if (heard != "" && LineText.NotAReply(say, heard))
                return NotAReplyWhy;
            if (drink < 0 && ScriptedBartender.Insults(heard) && LineText.OffersDrink(say))
                return InsultWhy;
            if (drink >= 0)
            {
                var named = SmuckoDome.Core.Casino.BarMenu.NamedIn(say);
                foreach (int d in named)
                    if (d != drink)
                        return "you pour " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink) + ", not " + SmuckoDome.Core.Casino.BarMenu.Spoken(d);
                string off = SmuckoDome.Core.Casino.BarMenu.OffMenuIn(say);
                if (off != "")
                    return "you pour " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink) + ", not " + off;
                if (!named.Contains(drink))
                    return "name the " + SmuckoDome.Core.Casino.BarMenu.Spoken(drink);
            }
            if (action == "ask_menu" && !LineText.PointsAtBoard(say))
                return "point them at the board behind you";
            if (!tabAllowed && LineText.MentionsTab(say))
                return "leave the tab out of it";
            if (LineText.StalePet(say, own) is string pet)
                return "you called them " + pet + " lately: no pet name this time";
            return null;
        }

        public const string TooShortWhy = "too short: answer them in a full sentence";
        public const string CopyWhy = "you said that already";
        public const string RepeatWhy = "a repeat";
        public const string ConcedeWhy = "never agree with an insult: come back at them";
        public const string SameOpenerWhy = "you opened a recent line the same way";
        public const string SamePatternWhy = "the same pattern as your last lines";
        public const string NotAReplyWhy = "that doesn't answer what they said";
        public const string InsultWhy = "answer the insult itself, don't offer a drink";

        /// <summary>A rejected try still worth keeping as the last resort (its slip is fixed after: a liked line said again, a
        /// drink, the board, the tab, a pet name): not a copy of herself, a template echo, a fragment, a non-answer, or a drink
        /// offered for an insult.</summary>
        public static bool KeepableLine(string say, List<string> own, string heard, int drink) =>
            LineText.CopiesOwn(say, own) == null && LineText.EchoesShape(say, own) == null && !LineText.TooShort(say)
            && LineText.SameOpener(say, own) == null
            && !LineText.NotAReply(say, heard) && !(drink < 0 && ScriptedBartender.Insults(heard) && (LineText.OffersDrink(say) || LineText.Concedes(say, heard)));

        /// <summary>(The first reason found; <see cref="KeepableLine"/> checks the line for every unkeepable one.)</summary>
        public static bool Keepable(string why) =>
            why != CopyWhy && why != SamePatternWhy && why != TooShortWhy && why != NotAReplyWhy && why != InsultWhy && why != ConcedeWhy
            && why != SameOpenerWhy && why != "empty";

        /// <summary>The slips fixed in place instead of retried (2026-12-20 PC take 4: retries cost ~0.2 s each): a pet name
        /// she's used too lately is cut, and a leading interjection ("Mm.", "Oh.") she opened a recent line with too.</summary>
        public static string Polish(string say, IReadOnlyList<string> own)
        {
            if (LineText.StalePet(say, own) is string pet)
                say = LineText.StripPet(say, pet);
            if (LineText.SameOpener(say, own) != null)
            {
                string bare = LineText.StripInterjection(say);
                if (bare != say)
                    say = bare;
            }
            return say;
        }

        /// <summary>The comeback shapes the insult hint shows (also in the repeat pool, so she says her own, not these).</summary>
        public static readonly string[] ComebackShapes =
        {
            "Says the man who tips in loose change.",
            "You said that last week too, right before you begged me for a smile.",
            "Keep talking. I collect men like you, and I never dust them.",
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
                    return "They just insulted you: answer the insult itself, in character, with a cutting comeback, or gaslight them"
                        + " (they misremember, they're the problem), or turn it back on them. Never agree with it or apologise."
                        + " Shapes, not lines to copy: \"" + string.Join("\" / \"", ComebackShapes) + "\". Don't offer them a drink.";
                case "goodbye":
                    return "They're leaving: say goodbye, a sultry send-off (see them out, call them back) and nothing else.";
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
        public string ScriptedSet(string action, string refusal, bool insult = false)
        {
            if (action == "refuse" && refusal != "" && _p.Scripted.ContainsKey("refuse_" + refusal))
                return "refuse_" + refusal;
            if (insult && action != "pour" && action != "slide_drink" && action != "refuse" && _p.Scripted.ContainsKey("insult"))
                return "insult";
            return _p.Scripted.ContainsKey(action) ? action : "wipe_glass";
        }

        string PickScripted(string set, List<string> own)
        {
            if (!_p.Scripted.TryGetValue(set, out var ls) || ls.Lines.Count == 0)
                return "Mm.";
            var fresh = ls.Lines.FindAll(l => !own.Contains(l));
            var from = fresh.Count > 0 ? fresh : ls.Lines;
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
        /// when the action pours) and why she refuses ("chips", "cut", "cheat", "queued", "credit"; "" none).</summary>
        /// <param name="Asked">How they asked for a drink they didn't name ("something sad"; "" when they named it or no
        /// drink), so her line answers their words, not the menu (2026-12-20 PC take 4: "make me something sad" got "You
        /// can't afford Moon Milk.", as if he'd ordered Moon Milk again).</param>
        public sealed record OrderPlan(string Action, int Drink, string Refusal, string Asked = "");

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
            if (a == "pour" || a == "slide_drink")
            {
                string why = SmuckoDome.Core.Casino.BarRules.Refusal(d, s.Chips, s.CutOff, s.Cheat, s.Waiting);
                return why == "" ? new OrderPlan(a, d, "", asked) : new OrderPlan("refuse", d, why, asked);
            }
            if (a == "refuse")
            {
                // (begging for credit is refused as that, whatever they can pay: 2026-12-20 PC take 3, "put this one on my tab"
                // was refused for chips, and her line mixed the price, the tab and debts: "Chips don't owe debts")
                string why = ScriptedBartender.AsksCredit(text) ? "credit"
                    : d >= 0 ? SmuckoDome.Core.Casino.BarRules.Refusal(d, s.Chips, s.CutOff, s.Cheat, s.Waiting) : "";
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
            if (plan.Asked != "" && name != "" && (plan.Action == "pour" || plan.Action == "slide_drink" || plan.Action == "refuse"))
                does += " They didn't name a drink: they asked for \"" + plan.Asked + "\", and " + name + " is your pick for that.";
            return does;
        }

        string Body(OrderPlan plan, BarState s, string text, string name, int price)
        {
            bool polite = !Provoked(text);
            switch (plan.Action)
            {
                case "pour":
                    return "you pour them " + name + (price == 0 ? " (it's free)" : "") + ". Say its name, " + name
                        + ", and no other drink, with a remark of your own (not its price).";
                case "slide_drink":
                    return "you slide them another " + name + ". Say its name, " + name + ", and no other drink.";
                case "refuse":
                    string tone = polite ? " They asked nicely: turn them down teasing and sultry, never cross." : "";
                    switch (plan.Refusal)
                    {
                        case "chips":
                            return (name != "" && s.Chips >= 0
                                ? "you refuse: they can't afford " + name + " (" + price + " chips; they have " + s.Chips + ")."
                                : "you refuse: they have no chips.") + tone;
                        case "cut": return "you refuse: you've cut them off the booze for now. Water is free." + tone;
                        case "cheat": return "you refuse: no Grandma for cheats.";
                        case "queued": return "you tell them to wait: their last order is still coming, and you take one waiting order"
                            + " each on top of the one you're making." + tone;
                        case "credit": return "you refuse: no credit and no tab, ever; chips on the bar first.";
                    }
                    return _p.Describe("refuse") + tone;
                case "ask_menu":
                    string off = SmuckoDome.Core.Casino.BarMenu.OffMenuDrink(text);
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
            return action;
        }

        /// <summary>
        /// The server's mood rule (2026-12-20 PC take 2: she was annoyed 7, amused 5, eyeroll 3 and never sultry, and snapped
        /// at a polite first order). Sultry is her default. She snaps (annoyed) only when provoked: insults or begging for
        /// credit -> annoyed; haggling or pushing -> eyeroll at least. Unprovoked, an annoyed / eyeroll line becomes sultry,
        /// unless <paramref name="comicTurn"/> keeps it (the brain rolls that now and then); an off-menu ask or a goodbye
        /// gets at most an eye roll; a bored order or flirt is sultry.
        /// </summary>
        public static string MoodFor(string mood, string action, string text, IReadOnlyList<string> moods, bool comicTurn = false)
        {
            bool snap = mood == "annoyed" || mood == "eyeroll";
            string want = mood;
            if (ScriptedBartender.Insults(text) || ScriptedBartender.AsksCredit(text))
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
        public void Remember(string player, string heard, string action, string said, string mood = "")
        {
            if (!_history.TryGetValue(player, out var h))
                _history[player] = h = new List<HistoryEntry>();
            h.Add(new HistoryEntry(heard, action, said, mood));
            if (h.Count > 20)
                h.RemoveAt(0);
        }
    }
}
