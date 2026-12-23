using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>A set of lines for one action or game event, with the mood she says them in.</summary>
    public sealed record LineSet
    {
        public string Mood { get; init; } = "bored";
        public List<string> Lines { get; init; } = new List<string>();
    }

    /// <summary>
    /// The bartender's character (tools/bartender/persona.json; a local override can replace it, see PersonaLoader).
    /// Ported from the prototype's persona.json + brain.py ACTION_DESC.
    /// </summary>
    public sealed class Persona
    {
        public string Name = "Lilith";
        public string Venue = "SMUCKO'S casino bar";
        public string Brief = "";
        public string StyleRules = "";
        /// <summary>Which mood fits what (persona "mood_rules"): told to the line call so the snap to bitchy happens.</summary>
        public string MoodRules = "";
        public List<string> LikedLines = new List<string>();
        /// <summary>What people say to her and an approved line of hers that answers it (persona "tone"): how a joke of hers
        /// works. With them, no liked lines are drawn as examples.</summary>
        public List<(string Said, string Line)> Tone = new List<(string, string)>();
        /// <summary>How many of them each answer gets, dealt in turn (all of them in every prompt taught her a handful of templates: 2026-12-22).</summary>
        public int TonePerPrompt = 3;
        public int ExamplesPerPrompt = 2;
        public int HistoryTurns = 3;
        public double SayTemperature = 1.0;
        public double ActionTemperature = 0.3;
        public int MaxSayTokens = 80;
        public int MaxWords = 30;
        public double RepeatSimilarity = 0.6;
        public List<string> Moods = new List<string>();
        public List<string> Actions = new List<string>();
        public Dictionary<string, string> ActionDesc = new Dictionary<string, string>();
        /// <summary>Lines per action: the fallback replies (prerender tier, LLM timeouts).</summary>
        public GdDict<string, LineSet> Scripted = new GdDict<string, LineSet>();
        /// <summary>Lines per game event (greet, won_big, lost_big, broke, order_ready, idle): pre-rendered barks.</summary>
        public GdDict<string, LineSet> Events = new GdDict<string, LineSet>();

        public static Persona FromJson(string json)
        {
            if (!(GdJson.Parse(json) is GdDict<string, object?> d))
                throw new FormatException("persona.json is not a JSON object");
            var p = new Persona();
            p.Name = Str(d, "name", p.Name);
            p.Venue = Str(d, "venue", p.Venue);
            p.Brief = Str(d, "brief", "");
            p.StyleRules = Str(d, "style_rules", "");
            p.MoodRules = Str(d, "mood_rules", "");
            p.LikedLines = Strs(d.Get("liked_lines", null));
            if (d.Get("tone", null) is List<object?> tl)
                foreach (var t in tl)
                    if (t is List<object?> pair && pair.Count == 2 && pair[0] is string said && pair[1] is string answer)
                        p.Tone.Add((said, answer));
            p.TonePerPrompt = (int)GdVar.Int(d.Get("tone_per_prompt", 3.0));
            p.ExamplesPerPrompt = (int)GdVar.Int(d.Get("examples_per_prompt", 2.0));
            p.HistoryTurns = (int)GdVar.Int(d.Get("history_turns", 3.0));
            p.SayTemperature = GdVar.Float(d.Get("say_temperature", 1.0));
            p.ActionTemperature = GdVar.Float(d.Get("action_temperature", 0.3));
            p.MaxSayTokens = (int)GdVar.Int(d.Get("max_say_tokens", 80.0));
            p.MaxWords = (int)GdVar.Int(d.Get("max_words", 30.0));
            p.RepeatSimilarity = GdVar.Float(d.Get("repeat_similarity", 0.6));
            p.Moods = Strs(d.Get("moods", null));
            p.Actions = Strs(d.Get("actions", null));
            if (d.Get("action_desc", null) is GdDict<string, object?> ad)
                foreach (var kv in ad)
                    p.ActionDesc[kv.Key] = kv.Value as string ?? "";
            p.Scripted = Sets(d.Get("scripted", null));
            p.Events = Sets(d.Get("events", null));
            if (p.Moods.Count == 0 || p.Actions.Count == 0 || p.Brief == "")
                throw new FormatException("persona.json needs brief, moods and actions");
            if (!p.Actions.Contains("none"))
                throw new FormatException("persona actions must include \"none\"");
            return p;
        }

        static string Str(GdDict<string, object?> d, string k, string fallback) => d.Get(k, fallback) as string ?? fallback;

        static List<string> Strs(object? v)
        {
            var list = new List<string>();
            if (v is List<object?> l)
                foreach (var x in l)
                    if (x is string s)
                        list.Add(s);
            return list;
        }

        static GdDict<string, LineSet> Sets(object? v)
        {
            var sets = new GdDict<string, LineSet>();
            if (v is GdDict<string, object?> d)
                foreach (var kv in d)
                    if (kv.Value is GdDict<string, object?> s)
                        sets[kv.Key] = new LineSet { Mood = Str(s, "mood", "bored"), Lines = Strs(s.Get("lines", null)) };
            return sets;
        }

        /// <summary>What her body does, told to the line call (brain.py ACTION_DESC).</summary>
        public string Describe(string action) => ActionDesc.TryGetValue(action, out var s) ? s : "nothing in particular.";
    }

    /// <summary>
    /// Where the persona comes from: a local override file (the owner tweaks her without a commit), else the shipped
    /// tools/bartender/persona.json. A broken override is reported and the shipped one is used.
    /// </summary>
    public static class PersonaLoader
    {
        /// <summary>Returns the persona and the path it came from. <paramref name="read"/> returns null for a missing file.</summary>
        public static (Persona persona, string source) Load(Func<string, string?> read, IEnumerable<string> candidates, Action<string>? warn = null)
        {
            Exception? last = null;
            foreach (var path in candidates)
            {
                if (string.IsNullOrEmpty(path))
                    continue;
                string? text = read(path);
                if (text == null)
                    continue;
                try
                {
                    return (Persona.FromJson(text), path);
                }
                catch (Exception e)
                {
                    last = e;
                    warn?.Invoke("bartender: persona " + path + " ignored: " + e.Message);
                }
            }
            throw new InvalidOperationException("no usable bartender persona" + (last != null ? ": " + last.Message : ""));
        }
    }
}
