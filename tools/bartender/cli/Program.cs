// bartender-cli: drives port/core/Bartender exactly as the game server will (BartenderHost), for testing and measuring.
//   dotnet run --project tools/bartender/cli -- probe [--dedicated] [--fake-gpu=NAME:TOTAL:FREE]
//   dotnet run --project tools/bartender/cli -- run [--bartender=auto|full|compact|prerender|off] [--dedicated]
//        [--fake-gpu=...] [--prerender] [--say="line"]... [--wav=file.wav]... [--script=lines.txt] [--player=Vinny]
//        [--chips=420] [--events] [--repeat=N]
//   dotnet run --project tools/bartender/cli -- talks --llm=http://127.0.0.1:PORT [--file=talks.txt] [--out=talks.tsv] [--seed=1]
//        [--only=mirror] [--time-scale=0.06] [--persona=file] [--calls=file]    scripted conversations against a running llama-server, text only (Talks.cs)
// Ports 7866-7868 (LAB range). Stops every process it started on exit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using SmuckoDome.Core.Bartender;

namespace SmuckoDome.BartenderCli
{
    static class Program
    {
        static string Repo => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));

        static string Opt(string[] a, string name, string fallback = "") =>
            a.LastOrDefault(x => x.StartsWith("--" + name + "=", StringComparison.Ordinal))?.Substring(name.Length + 3) ?? fallback;

        static List<string> Opts(string[] a, string name) =>
            a.Where(x => x.StartsWith("--" + name + "=", StringComparison.Ordinal)).Select(x => x.Substring(name.Length + 3)).ToList();

        static string F(double x) => x.ToString("0.00", CultureInfo.InvariantCulture);

        static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            string cmd = args.Length > 0 ? args[0] : "probe";
            if (cmd == "talks")
                return Talks.Run(Repo, n => Opt(args, n));
            string os = OperatingSystem.IsWindows() ? "windows" : "linux";
            Func<string, string?> env = Environment.GetEnvironmentVariable;
            string fake = Opt(args, "fake-gpu", "-");
            var opts = new BartenderOptions
            {
                Request = TierPlanner.ParseFlag(args),
                Dedicated = args.Contains("--dedicated"),
                Cache = Opt(args, "cache", BartenderPaths.DefaultCache(os, env)),
                ManifestText = File.ReadAllText(Path.Combine(Repo, "tools/bartender/manifest.tsv")),
                PersonaPaths = new List<string> { BartenderPaths.PersonaOverride(os, env), Path.Combine(Repo, "tools/bartender/persona.json") },
                Os = os,
                FakeHost = fake == "-" ? null : HardwareProbe.Fake(fake, Environment.ProcessorCount, 16384, os),
                Seed = long.Parse(Opt(args, "seed", "1"), CultureInfo.InvariantCulture),
            };
            void Log(string s) => Console.Error.WriteLine(DateTime.Now.ToString("HH:mm:ss ") + s);
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var host = new BartenderHost(opts, new SystemProcessRunner(), new SystemProcessHost(Path.Combine(opts.Cache, "logs")), http, Log);
            Console.CancelKeyPress += (_, e) => { host.Stop(); };

            if (cmd == "probe")
            {
                var run = new SystemProcessRunner();
                string ij = Path.Combine(opts.Cache, "install.json");
                var inst = File.Exists(ij) ? InstallInfo.FromJson(File.ReadAllText(ij)) : new InstallInfo();
                var facts = opts.FakeHost ?? HardwareProbe.Probe(run, os, Environment.ProcessorCount, inst.BinOrEmpty("llama_server"), p => File.Exists(p) ? File.ReadAllText(p) : null);
                Console.WriteLine("cpu cores " + facts.CpuCores + ", RAM " + facts.RamTotalMb + " MiB (" + facts.RamFreeMb + " available)");
                foreach (var g in facts.Gpus)
                    Console.WriteLine("gpu " + (g.Device == "" ? "?" : g.Device) + " " + g.Name + " vendor " + g.Vendor + " total " + g.TotalMb + " free " + g.FreeMb + (g.Integrated ? " integrated" : "") + " [" + g.Source + "]");
                foreach (var n in facts.Notes) Console.WriteLine("note: " + n);
                var planner = new TierPlanner(Manifest.Parse(opts.ManifestText));
                var plan = planner.Plan(facts, opts.Request, opts.Dedicated, inst.Tiers.Count > 0 ? inst.Tiers : null);
                Console.WriteLine("plan: " + plan.Rung + " (tier " + TierPlanner.Name(plan.Tier) + "), backend " + plan.Backend + ", device '" + plan.Device + "', llm -ngl " + plan.LlmGpuLayers
                    + ", tts " + plan.TtsModel + (plan.TtsOnGpu ? " on GPU" : " on CPU") + ", VRAM " + plan.PlannedVramMb + "/" + plan.BudgetMb + " MiB; " + plan.Reason);
                foreach (var s in SidecarCommands.Build(plan, inst, facts.CpuCores))
                    Console.WriteLine("  " + s.Name + ": " + Path.GetFileName(s.Exe) + " " + SystemProcessHost.JoinArgs(s.Args));
                return 0;
            }
            if (cmd != "run")
            {
                Console.Error.WriteLine("usage: probe | run (see the top of Program.cs)");
                return 2;
            }

            host.StartAsync().Wait();
            Console.WriteLine("plan: " + host.Plan.Rung + " (" + host.Plan.Reason + "); persona " + host.PersonaSource);
            if (args.Contains("--prerender"))
            {
                var t0 = DateTime.UtcNow;
                var done = host.PrerenderMissingAsync().Result;
                foreach (var d in done)
                    Console.WriteLine("prerender synth " + F(d.synthS) + " s, audio " + F(d.audioS) + " s, RTF " + F(d.synthS / Math.Max(0.01, d.audioS)) + ", lipsync " + F(d.lipsS) + " s: " + d.text);
                if (done.Count > 0)
                    Console.WriteLine("PRERENDER " + done.Count + " lines in " + F((DateTime.UtcNow - t0).TotalSeconds) + " s; synth median " + F(Median(done.Select(d => d.synthS)))
                        + " s, RTF median " + F(Median(done.Select(d => d.synthS / Math.Max(0.01, d.audioS)))) + ", lipsync median " + F(Median(done.Select(d => d.lipsS))) + " s");
            }
            var svc = host.Service!;
            if (args.Contains("--events"))
                foreach (var ev in new[] { "greet", "won_big", "lost_big", "broke", "order_ready", "idle" })
                {
                    var b = svc.Bark(ev);
                    Console.WriteLine("bark " + ev + ": [" + b?.Mood + "] " + b?.Say + (b?.WavPath != "" ? "  (" + b?.WavPath + ", " + b?.Cues.Count + " cues)" : "  (no audio)"));
                }
            var lines = Opts(args, "say");
            string script = Opt(args, "script");
            if (script != "") lines.AddRange(File.ReadAllLines(script).Where(l => l.Trim() != "" && !l.StartsWith("#")));
            var wavs = Opts(args, "wav");
            string player = Opt(args, "player", "Vinny");
            long chips = long.Parse(Opt(args, "chips", "420"), CultureInfo.InvariantCulture);
            int repeat = int.Parse(Opt(args, "repeat", "1"), CultureInfo.InvariantCulture);
            var all = new List<Dictionary<string, double>>();
            for (int rep = 0; rep < repeat; rep++)
            {
                var reqs = lines.Select(l => new TalkRequest { Player = player, Text = l, State = new BarState { Chips = chips } })
                    .Concat(wavs.Select(w => new TalkRequest { Player = player, Wav = File.ReadAllBytes(w), State = new BarState { Chips = chips } }));
                foreach (var req in reqs)
                {
                    var r = svc.TalkAsync(req).Result;
                    all.Add(r.Timings);
                    Console.WriteLine("> " + r.Heard);
                    Console.WriteLine("  [" + r.Action + "/" + r.Mood + "] " + r.Say + (r.Fallback != "" ? "  (scripted: " + r.Fallback + ")" : ""));
                    Console.WriteLine("  " + string.Join(" ", r.Timings.Select(kv => kv.Key + "=" + F(kv.Value))) + (r.WavPath != "" ? " wav=" + r.WavPath + " cues=" + r.Cues.Count : ""));
                    if (host.MaybeStepDownAsync().Result)
                    {
                        Console.WriteLine("STEP-DOWN -> " + host.Plan.Rung + ": " + host.Plan.Reason);
                        svc = host.Service!;
                    }
                }
            }
            if (all.Count > 0)
                foreach (var key in all.SelectMany(t => t.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
                {
                    var v = all.Where(t => t.ContainsKey(key)).Select(t => t[key]).ToList();
                    Console.WriteLine("SUMMARY " + key + " median " + F(Median(v)) + " max " + F(v.Max()) + " n " + v.Count);
                }
            host.Stop();
            return 0;
        }

        static double Median(IEnumerable<double> xs)
        {
            var s = xs.OrderBy(x => x).ToList();
            if (s.Count == 0) return 0;
            return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
        }
    }
}
