// `bartender-cli talks`: plays scripted conversations (talks.txt) to her brain on a running llama-server and counts how often
// a reply names a subject the player has left ("stuck") and how often one leaves a subject the player is still on ("lost").
// Text only. The server's bar is imitated: chips, the last order, what they've spent.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.BartenderCli
{
    static class Talks
    {
        /// <summary>Times reported as if on a GPU (x scale), so a CPU run retries as often as the game does
        /// (BartenderBrain.RetryBudgetS).</summary>
        sealed class Scaled : ILlm, ITokens
        {
            readonly ILlm _llm;
            readonly double _k;
            public int Calls;
            public long Chars;
            /// <summary>Seconds in the model, all calls (unscaled).</summary>
            public double Seconds;
            /// <summary>Every line call as "body TAB answer" (--calls=file), to replay a prompt with a change.</summary>
            readonly TextWriter? _dump;
            public Scaled(ILlm llm, double k, TextWriter? dump) { _llm = llm; _k = k; _dump = dump; }
            public Task<HashSet<string>> SingleAsync(IReadOnlyList<string> texts, CancellationToken ct) => ((ITokens)_llm).SingleAsync(texts, ct);

            public async Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct)
            {
                Calls++;
                if (stream)
                {
                    int bias = bodyJson.IndexOf("\"logit_bias\"", StringComparison.Ordinal);   // (not read by the model)
                    Chars += bias < 0 ? bodyJson.Length : bias;
                }
                var r = await _llm.ChatAsync(bodyJson, stream, ct).ConfigureAwait(false);
                Seconds += r.TotalS;
                if (stream)
                    _dump?.WriteLine(bodyJson.Replace("\n", " ") + "\t" + r.Text.Replace("\n", " "));
                return new LlmResult(r.Text, r.TtftS * _k, r.TotalS * _k);
            }
        }

        public static int Run(string repo, Func<string, string> opt)
        {
            string Or(string n, string d) => opt(n) == "" ? d : opt(n);
            string file = Or("file", Path.Combine(repo, "tools/bartender/cli/talks.txt")), only = opt("only"), outPath = opt("out");
            long seed = long.Parse(Or("seed", "1"), CultureInfo.InvariantCulture);
            var persona = Persona.FromJson(File.ReadAllText(Or("persona", Path.Combine(repo, "tools/bartender/persona.json"))));
            using var dump = opt("calls") == "" ? null : new StreamWriter(opt("calls")) { AutoFlush = true };
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            var llm = new Scaled(new LlamaHttp(http, Or("llm", "http://127.0.0.1:7866")), double.Parse(Or("time-scale", "0.06"), CultureInfo.InvariantCulture), dump);
            using var tsv = outPath == "" ? null : new StreamWriter(outPath) { AutoFlush = true };

            BartenderBrain? brain = null;
            string name = "", last = "", who = "Vinny";
            long chips = 0, tab = 0;
            int n = 0, moved = 0, stuck = 0, on = 0, lost = 0, retries = 0, turns = 0, fallbacks = 0;
            var subjects = new List<Regex>();
            foreach (var raw in File.ReadAllLines(file))
            {
                string l = raw.Trim();
                if (l == "" || l[0] == '#')
                    continue;
                if (l.StartsWith("== ", StringComparison.Ordinal) || l.StartsWith("=+ ", StringComparison.Ordinal))
                {
                    name = l.Substring(3);
                    n++;
                    if (l[1] == '=' || brain == null)
                        brain = new BartenderBrain(llm, persona, new GodotRng(seed * 1000 + n));
                    who = l[1] == '+' ? name : "Vinny";
                    subjects.Clear();
                    (last, chips, tab) = ("", 400, 0);
                    if (only == "" || name.Contains(only))
                        Console.WriteLine("\n== " + name);
                    continue;
                }
                if (only != "" && !name.Contains(only))
                    continue;
                string text = l.Substring(2);
                if (l[0] == '@')
                {
                    subjects.Add(new Regex(@"\b(?:" + text + @")\b", RegexOptions.IgnoreCase));
                    continue;
                }
                var r = brain!.RespondAsync(who, text, new BarState { Chips = chips, LastOrder = last, Tab = tab }, CancellationToken.None).Result;
                string drinks = "";
                foreach (int d in Ordered(r, text, last))
                {
                    chips -= BarRules.Drinks[d].Price;
                    tab += BarRules.Drinks[d].Price;
                    last = BarRules.Drinks[d].Name.ToLowerInvariant();   // (as BarTable.Order keeps it)
                    drinks += (drinks == "" ? "" : "+") + BarRules.Drinks[d].Id;
                }
                turns++;
                retries += r.Retries;
                fallbacks += r.Fallback != "" ? 1 : 0;
                string verdict = "";
                if (l[0] == '-' && subjects.Count > 0)
                {
                    moved++;
                    if (subjects.Exists(s => s.IsMatch(r.Say) && !s.IsMatch(text)))
                    {
                        stuck++;
                        verdict = "STUCK";
                    }
                }
                else if (l[0] == '+' || l[0] == '?')
                {
                    on++;
                    if (!subjects[subjects.Count - 1].IsMatch(r.Say))
                    {
                        lost++;
                        verdict = "lost?";   // (by its words only: read these)
                    }
                }
                Console.WriteLine(l[0] + " " + text + "\n    [" + r.Action + "/" + r.Mood + (drinks != "" ? " " + drinks : "") + "] " + r.Say + (verdict != "" ? "   <" + verdict + ">" : "")
                    + (r.Fallback != "" ? "   (scripted)" : ""));
                tsv?.WriteLine(string.Join("\t", name, l[0], text, r.Action, r.Mood, drinks, r.Say, verdict, r.Retries, string.Join("; ", r.RetryWhy), r.Fallback, string.Join(" | ", r.Rejected)));
            }
            Console.WriteLine("\nTALKS " + n + ", turns " + turns + "; moved on " + moved + ", stuck " + stuck + " (" + Pct(stuck, moved) + "); still on it " + on + ", no word of it " + lost
                + " (" + Pct(lost, on) + "); retries " + retries + ", scripted " + fallbacks + "; LLM calls " + llm.Calls + ", line prompt " + llm.Chars / Math.Max(1, llm.Calls - turns) + " chars, " + (llm.Seconds / Math.Max(1, turns)).ToString("0.00", CultureInfo.InvariantCulture) + " s a reply");
            return 0;
        }

        /// <summary>What the server would ring up for this reply (Unity BarTalk.TakeOrder).</summary>
        static List<int> Ordered(BrainReply r, string text, string last)
        {
            int d = BarMenu.Resolve(text, r.Action, r.Drink, last);
            var l = new List<int>();
            if (d >= 0)
                l.Add(d);
            if (d >= 0 && BarMenu.ById(r.Also) is int also && also >= 0)
                l.Add(also);
            return l;
        }

        static string Pct(int a, int b) => (b == 0 ? 0.0 : 100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }
}
