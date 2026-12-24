using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class ServiceTests
    {
        static BartenderPlan Plan(Rung r) => new TierPlanner(Repo.Manifest()).Layout(r, HardwareProbe.Fake("RTX:8000:8000"), null, 0, false, "test");

        static BartenderService Make(Rung rung, FakeLlm llm, ITts? tts, string outDir, PrerenderCache? cache = null, StageLimits? limits = null, IStt? stt = null)
        {
            var p = Repo.Persona();
            var rng = new GodotRng(5);
            return new BartenderService(Plan(rung), new BartenderBrain(llm, p, rng), new ScriptedBartender(p, rng), tts, stt ?? new FakeStt(),
                new FakeLips(), cache, outDir, new StageGovernor(limits));
        }

        [Test]
        public void LiveReplyHasVoiceAndCues()
        {
            using var d = new TempDir();
            var llm = new FakeLlm();
            llm.Lines.Enqueue("{\"say\":\"Fine. No sours here, darling, read the board.\",\"mood\":\"smirk\"}");
            var s = Make(Rung.Full, llm, new FakeTts(), d.Path);
            var r = s.TalkAsync(new TalkRequest { Player = "V", Text = "sour please", State = new BarState { Chips = 5 } }).Result;
            Assert.AreEqual("Fine. No sours here, darling, read the board.", r.Say);
            Assert.AreEqual("", r.Fallback);
            Assert.IsTrue(File.Exists(r.WavPath));
            Assert.AreEqual(1, r.Cues.Count);
            Assert.AreEqual(1.0, r.Timings["audio_s"]);
            Assert.IsFalse(s.Governor.ShouldStepDown);
        }

        [Test]
        public void PushToTalkGoesThroughStt()
        {
            using var d = new TempDir();
            var llm = new FakeLlm();
            var s = Make(Rung.CompactGpu, llm, new FakeTts(), d.Path);
            var r = s.TalkAsync(new TalkRequest { Player = "V", Wav = Wav.Write(new byte[3200], 16000), Voice = false }).Result;
            Assert.AreEqual("whiskey sour please", r.Heard);
            Assert.IsTrue(r.Timings.ContainsKey("stt_s"));
            Assert.AreEqual("", r.WavPath);
        }

        [Test]
        public void LlmErrorFallsBackToScriptedAndCounts()
        {
            using var d = new TempDir();
            var llm = new FakeLlm { Throw = new HttpRequestException("connection refused") };
            var s = Make(Rung.Full, llm, new FakeTts(), d.Path);
            for (int i = 0; i < 3; i++)
            {
                var r = s.TalkAsync(new TalkRequest { Player = "V", Text = "put it on my tab", Voice = false }).Result;
                Assert.AreEqual("refuse", r.Action);
                StringAssert.StartsWith("llm error", r.Fallback);
                CollectionAssert.Contains(Repo.Persona().Scripted["refuse_credit"].Lines, r.Say);   // (the reason's own lines)
                Assert.AreEqual("credit", r.Refusal);
            }
            Assert.IsTrue(s.Governor.ShouldStepDown);
            Assert.AreEqual("llm", s.Governor.Tripped);
        }

        [Test]
        public void LlmTimeoutFallsBack()
        {
            using var d = new TempDir();
            var llm = new FakeLlm { DelayMs = 2000 };
            var s = Make(Rung.Full, llm, new FakeTts(), d.Path, limits: new StageLimits { Llm = 0.2 });
            var r = s.TalkAsync(new TalkRequest { Player = "V", Text = "hello there", Voice = false }).Result;
            Assert.AreEqual("llm timeout", r.Fallback);
            Assert.Less(r.Timings["total_s"], 1.5);
        }

        [Test]
        public void TtsFailureIsTextOnly()
        {
            using var d = new TempDir();
            var s = Make(Rung.Full, new FakeLlm(), new FakeTts { Fail = true }, d.Path);
            var r = s.TalkAsync(new TalkRequest { Player = "V", Text = "hi" }).Result;
            Assert.AreEqual("", r.WavPath);
            Assert.AreEqual(1, r.Timings["tts_failed"]);
            Assert.AreNotEqual("", r.Say);
        }

        [Test]
        public void PushToTalkWithoutSpeechToTextAsksToType()
        {
            // (2026-12-20: with no drink buttons, a voice-only player with the AI off gets told to type)
            var p = Repo.Persona();
            var rng = new GodotRng(4);
            var s = new BartenderService(new BartenderPlan { Tier = Tier.Off, Rung = Rung.Off }, null, new ScriptedBartender(p, rng), null, null, null, null, System.IO.Path.GetTempPath());
            var r = s.TalkAsync(new TalkRequest { Player = "V", Wav = Wav.Write(new byte[3200], 16000), State = new BarState { Chips = 19 } }).Result;
            Assert.AreEqual("cant_hear", r.Action);
            CollectionAssert.Contains(p.Scripted["cant_hear"].Lines, r.Say);
            Assert.AreEqual("", r.Drink);
        }

        [Test]
        public void PrerenderTierUsesScriptedLinesAndTheCache()
        {
            using var d = new TempDir();
            var p = Repo.Persona();
            var cache = new PrerenderCache(d.Path, PrerenderCache.VoiceKey("tts-0.6b-q8", new byte[] { 1, 2, 3 }));
            foreach (var line in p.Scripted["pour"].Lines)
            {
                cache.StoreWav(line, Wav.Write(new byte[100], 24000));
                cache.StoreCues(line, new List<MouthCue> { new MouthCue(0, 0.1, "X") });
            }
            var llm = new FakeLlm();
            var tts = new FakeTts();
            var s = Make(Rung.Prerender, llm, tts, d.Path, cache);
            var r = s.TalkAsync(new TalkRequest { Player = "V", Text = "a suds, please", State = new BarState { Chips = 19 } }).Result;
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("prerender tier", r.Fallback);
            Assert.IsTrue(File.Exists(r.WavPath));
            Assert.AreEqual("X", r.Cues[0].Value);
            Assert.AreEqual(0, llm.Bodies.Count, "no LLM in the prerender tier");
            Assert.AreEqual(0, tts.Calls, "no live TTS in the prerender tier");
            // an event line that is not cached yet is text only
            var bark = s.Bark("greet")!;
            Assert.AreEqual("", bark.WavPath);
            Assert.IsNull(s.Bark("unknown"));
        }

        /// <summary>The takes the owner chose come with the game: heard before the cache's own, never rendered again, and on a PC without a voice too.</summary>
        [Test]
        public void ShippedLinesComeFirst()
        {
            using var d = new TempDir();
            string ship = System.IO.Path.Combine(d.Path, "lilith_events");
            Assert.IsNull(PrerenderCache.OnlyShipped(ship), "nothing came with it");
            Assert.IsNull(PrerenderCache.OnlyShipped(""));
            var p = Repo.Persona();
            string line = p.Events["round_alone"].Lines[0], other = p.Events["round"].Lines[0];
            var cache = new PrerenderCache(d.Path, "voice", ship);
            void Put(string dir, string text)
            {
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, PrerenderCache.LineKey(text) + ".wav"), new byte[] { 1 });
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, PrerenderCache.LineKey(text) + ".cues.json"), "{\"mouthCues\":[{\"start\":0,\"end\":0.2,\"value\":\"B\"}]}");
            }
            Put(cache.Dir, line);
            Put(cache.Dir, other);
            StringAssert.StartsWith(cache.Dir, cache.Load(line)!.Value.wav);
            Put(ship, line);
            StringAssert.StartsWith(ship, cache.Load(line)!.Value.wav);
            Assert.AreEqual(1, cache.Load(line)!.Value.cues.Count);
            StringAssert.StartsWith(cache.Dir, cache.Load(other)!.Value.wav);
            CollectionAssert.AreEqual(new[] { "new" }, cache.Missing(new[] { line, other, "new" }));
            // her brain off: the bell still has her voice
            var s = new BartenderService(new BartenderPlan { Tier = Tier.Off, Rung = Rung.Off }, null, new ScriptedBartender(p, new GodotRng(1)), null, null, null,
                PrerenderCache.OnlyShipped(ship), d.Path);
            StringAssert.StartsWith(ship, s.Bark("round_alone")!.WavPath);
        }

        [Test]
        public void CacheKeys()
        {
            Assert.AreEqual("tts-0.6b-q8-default", PrerenderCache.VoiceKey("tts-0.6b-q8", null));
            Assert.AreEqual(16, PrerenderCache.LineKey("x").Length);
            Assert.AreNotEqual(PrerenderCache.LineKey("a"), PrerenderCache.LineKey("b"));
            Assert.AreNotEqual(PrerenderCache.VoiceKey("t", new byte[] { 1 }), PrerenderCache.VoiceKey("t", new byte[] { 2 }));
        }
    }

    public class SidecarTests
    {
        static InstallInfo Inst() => InstallInfo.FromJson(Json.Write(new GdDict<string, object?>
        {
            ["os"] = "linux", ["backend"] = "vulkan", ["cache"] = "/c",
            ["tiers"] = new List<object?> { "prerender", "compact", "full" },
            ["bin"] = new GdDict<string, object?> { ["llama_server"] = "/b/llama-server", ["whisper_server"] = "/b/whisper-server", ["tts_server"] = "/b/tts-server", ["rhubarb"] = "/b/rhubarb" },
            ["models"] = new GdDict<string, object?> { ["llm"] = "/m/llm.gguf", ["tts-1.7b-q8"] = "/m/t17.gguf", ["tts-0.6b-q8"] = "/m/t06.gguf", ["codec"] = "/m/codec.gguf", ["stt-base"] = "/m/base.bin" },
            ["voices"] = new GdDict<string, object?> { ["tts-0.6b-q8"] = new GdDict<string, object?> { ["spk"] = "/v/a.spk", ["rvq"] = "/v/a.rvq" } },
        }));

        static BartenderPlan Plan(Rung r, string spec = "NVIDIA GeForce RTX 2060:6144:5900", bool dedicated = false)
        {
            var host = HardwareProbe.Fake(spec);
            var planner = new TierPlanner(Repo.Manifest());
            return planner.Layout(r, host, host.BestGpu(), planner.Budget(host.BestGpu(), dedicated), false, "t");
        }

        static string Args(ProcSpec p) => string.Join(" ", p.Args);

        [Test]
        public void InstallInfoParses()
        {
            var i = Inst();
            CollectionAssert.AreEqual(new[] { Tier.Prerender, Tier.Compact, Tier.Full }, i.Tiers);
            Assert.AreEqual("/v/a.spk", i.Voices["tts-0.6b-q8"].spk);
            Assert.AreEqual(0, i.Missing(Plan(Rung.CompactGpu), _ => true).Count);
            CollectionAssert.Contains(i.Missing(Plan(Rung.Full), p => p != "/m/t17.gguf"), "tts-1.7b-q8");
            Assert.AreEqual(0, i.Missing(Plan(Rung.Off), _ => false).Count);
            var pre = i.Missing(Plan(Rung.Prerender), p => !p.Contains("llm"));
            Assert.AreEqual(0, pre.Count, "prerender needs no LLM");
        }

        [Test]
        public void FullRunsEverythingOnOneGpu()
        {
            var specs = SidecarCommands.Build(Plan(Rung.Full), Inst(), 12);
            CollectionAssert.AreEqual(new[] { "llm", "stt", "tts" }, specs.Select(s => s.Name).ToList());
            StringAssert.Contains("-ngl 99 -dev Vulkan0", Args(specs[0]));
            StringAssert.Contains("--port 7866", Args(specs[0]));
            StringAssert.Contains("-np 2", Args(specs[0]));
            StringAssert.Contains("-ng", Args(specs[1]));
            StringAssert.Contains("--port 7867", Args(specs[1]));
            StringAssert.Contains("--model /m/t17.gguf", Args(specs[2]));
            StringAssert.EndsWith("--device Vulkan0", Args(specs[2]));
            Assert.AreEqual("/v1/models", specs[2].HealthPath);
            foreach (var s in specs)
                Assert.That(s.Port, Is.InRange(7865, 7869));
        }

        [Test]
        public void CompactLayouts()
        {
            var cpuTts = SidecarCommands.Build(Plan(Rung.CompactCpuTts), Inst(), 12);
            StringAssert.Contains("--model /m/t06.gguf", Args(cpuTts[2]));
            StringAssert.EndsWith("--device CPU", Args(cpuTts[2]));
            var partial = SidecarCommands.Build(Plan(Rung.CompactPartial, "RTX 2060:6144:4200"), Inst(), 12);
            StringAssert.Contains("-ngl 20 -dev Vulkan0", Args(partial[0]));   // (vram_llm 4300 re-measured 2026-12-20 PC take 2: fewer layers fit)
            var cpu = SidecarCommands.Build(Plan(Rung.CpuLive), Inst(), 12);
            StringAssert.Contains("-ngl 0 -dev none -t 6", Args(cpu[0]));
            StringAssert.EndsWith("--device CPU", Args(cpu[2]));
        }

        [Test]
        public void UnknownDeviceNameStaysOnOneGpu()
        {
            var plan = Plan(Rung.Full) with { Device = "" };
            var s = SidecarCommands.Build(plan, Inst(), 12);
            StringAssert.Contains("-ngl 99 -sm none", Args(s[0]));
            StringAssert.DoesNotContain("--device", Args(s[2]));
        }

        [Test]
        public void PrerenderRunsOnlyTtsOnTheCpu()
        {
            var specs = SidecarCommands.Build(Plan(Rung.Prerender), Inst(), 12);
            Assert.AreEqual(1, specs.Count);
            Assert.AreEqual("tts", specs[0].Name);
            StringAssert.EndsWith("--device CPU", Args(specs[0]));
            Assert.AreEqual(0, SidecarCommands.Build(Plan(Rung.Off), Inst(), 12).Count);
        }

        [Test]
        public void ArgumentQuoting()
        {
            var args = new List<string> { "-m", "/a b/c d.gguf", "x", "", "q\"t", "e\\ f", "d ir\\" };
            Assert.AreEqual("-m \"/a b/c d.gguf\" x \"\" \"q\\\"t\" \"e\\ f\" \"d ir\\\\\"", SystemProcessHost.JoinArgs(args));
        }
    }

    public class PersonaTests
    {
        [Test]
        public void ShippedPersonaIsLilith()
        {
            var p = Repo.Persona();
            Assert.AreEqual("Lilith", p.Name);
            Assert.GreaterOrEqual(p.LikedLines.Count, 10);
            CollectionAssert.AreEquivalent(new[] { "none", "pour", "slide_drink", "wipe_glass", "lean_in", "refuse", "ask_menu" }, p.Actions);
            foreach (var a in p.Actions)
                Assert.IsTrue(p.Scripted.Has(a), "scripted lines for " + a);
            foreach (var l in p.LikedLines)
                StringAssert.DoesNotContain("!", l);
        }

        [Test]
        public void OverrideWinsAndBrokenOverrideIsSkipped()
        {
            string shipped = Repo.File("tools/bartender/persona.json");
            string mine = shipped.Replace("\"name\": \"Lilith\"", "\"name\": \"Lil\"");
            var files = new Dictionary<string, string> { ["/cfg/persona.json"] = mine, ["/game/persona.json"] = shipped };
            var (p, src) = PersonaLoader.Load(f => files.TryGetValue(f, out var t) ? t : null, new[] { "/cfg/persona.json", "/game/persona.json" });
            Assert.AreEqual("Lil", p.Name);
            Assert.AreEqual("/cfg/persona.json", src);
            files["/cfg/persona.json"] = "{ not json";
            var warnings = new List<string>();
            (p, src) = PersonaLoader.Load(f => files.TryGetValue(f, out var t) ? t : null, new[] { "/cfg/persona.json", "/game/persona.json" }, warnings.Add);
            Assert.AreEqual("Lilith", p.Name);
            Assert.AreEqual(1, warnings.Count);
            files.Remove("/cfg/persona.json");
            (_, src) = PersonaLoader.Load(f => files.TryGetValue(f, out var t) ? t : null, new[] { "/cfg/persona.json", "/game/persona.json" });
            Assert.AreEqual("/game/persona.json", src);
            Assert.Throws<InvalidOperationException>(() => PersonaLoader.Load(_ => null, new[] { "/x" }));
        }

        [Test]
        public void Paths()
        {
            var env = new Dictionary<string, string> { ["HOME"] = "/home/u", ["LOCALAPPDATA"] = "C:/L", ["APPDATA"] = "C:/R" };
            string? E(string k) => env.TryGetValue(k, out var v) ? v : null;
            Assert.AreEqual(Path.Combine("/home/u", ".cache", "smuckodome-bartender"), BartenderPaths.DefaultCache("linux", E));
            Assert.AreEqual(Path.Combine("C:/L", "SmuckoDome", "bartender"), BartenderPaths.DefaultCache("windows", E));
            Assert.AreEqual(Path.Combine("/home/u", ".config", "smuckodome-bartender", "persona.json"), BartenderPaths.PersonaOverride("linux", E));
            env["SMUCKODOME_BARTENDER_PERSONA"] = "/x.json";
            Assert.AreEqual("/x.json", BartenderPaths.PersonaOverride("windows", E));
        }
    }

    public class WavTests
    {
        [Test]
        public void RoundTripAndResample()
        {
            var pcm = new byte[48000 * 2 * 2]; // 1 s stereo at 48 kHz
            for (int i = 0; i < pcm.Length; i += 2) { pcm[i] = 0x10; pcm[i + 1] = 0x01; }
            var (back, rate, ch) = Wav.Read(Wav.Write(pcm, 48000, 2));
            Assert.AreEqual(48000, rate);
            Assert.AreEqual(2, ch);
            Assert.AreEqual(pcm.Length, back.Length);
            var m = Wav.ToMono16k(back, rate, ch);
            Assert.AreEqual(16000 * 2, m.Length);
            Assert.AreEqual(0x0110, BitConverter.ToInt16(m, 1000));
            Assert.Throws<FormatException>(() => Wav.Read(new byte[20]));
        }

        [Test]
        public void RhubarbCues()
        {
            var cues = Rhubarb.ParseCues("{\"metadata\":{},\"mouthCues\":[{\"start\":0.00,\"end\":0.12,\"value\":\"X\"},{\"start\":0.12,\"end\":0.3,\"value\":\"B\"}]}");
            Assert.AreEqual(2, cues.Count);
            Assert.AreEqual(0.12, cues[1].Start);
            Assert.AreEqual("B", Rhubarb.ParseCues(Rhubarb.CuesJson(cues))[1].Value);
            CollectionAssert.AreEqual(new[] { "-q", "-f", "json", "--extendedShapes", "GHX", "-r", "phonetic", "a.wav" }, Rhubarb.Args("a.wav", null));
            CollectionAssert.AreEqual(new[] { "-q", "-f", "json", "--extendedShapes", "GHX", "-d", "a.txt", "a.wav" }, Rhubarb.Args("a.wav", "a.txt"));
        }

        [Test]
        public void TtsFrameCap()
        {
            Assert.AreEqual(70, QwenTtsHttp.MaxFrames("Vinny. Another?"));
            Assert.Greater(QwenTtsHttp.MaxFrames(string.Join(" ", Enumerable.Repeat("w", 30))), 12.5 * 2 * 0.4 * 30);
        }

        [Test]
        public void VoiceRegistrationNeverSendsRefText()
        {
            string body = QwenTtsHttp.VoiceBody(new byte[] { 1, 2, 3, 4 }, new byte[] { 5 });
            StringAssert.DoesNotContain("ref_text", body);
            StringAssert.Contains("\"spk_b64\":\"AQIDBA==\"", body);
            StringAssert.Contains("\"name\":\"lilith\"", body);
        }
    }

    /// <summary>The launcher against fake processes and a fake HTTP stack: start-up failures step down.</summary>
    public class HostTests
    {
        sealed class FakeHttp : HttpMessageHandler
        {
            public readonly HashSet<int> Up = new HashSet<int>();
            public readonly List<string> Posts = new List<string>();
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
            {
                int port = req.RequestUri!.Port;
                if (req.Method == HttpMethod.Post) Posts.Add(req.RequestUri.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(Up.Contains(port) ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
            }
        }

        sealed class FakeProcs : IProcessHost
        {
            public readonly FakeHttp Http;
            public readonly HashSet<string> Broken = new HashSet<string>();
            public readonly List<string> Started = new List<string>();
            public int Stopped;
            /// <summary>Something that happens while that process is being started, or being ended.</summary>
            public Action<string> WhileStarting = _ => { }, WhileStopping = _ => { };
            public FakeProcs(FakeHttp h) { Http = h; }
            sealed class P : IRunningProcess
            {
                public string Name { get; init; } = "";
                public bool HasExited { get; init; }
                public Action OnStop = () => { };
                public void Stop() => OnStop();
            }
            public IRunningProcess Start(ProcSpec spec)
            {
                Started.Add(spec.Name + ":" + string.Join(" ", spec.Args));
                bool broken = Broken.Contains(spec.Name);
                if (!broken) Http.Up.Add(spec.Port);
                WhileStarting(spec.Name);
                return new P { Name = spec.Name, HasExited = broken, OnStop = () => { WhileStopping(spec.Name); Stopped++; Http.Up.Remove(spec.Port); } };
            }
        }

        static (BartenderHost host, FakeProcs procs, List<string> log) Make(TempDir d, string fakeGpu, TierRequest req = TierRequest.Auto, bool withInstall = true)
        {
            if (withInstall)
            {
                var models = new GdDict<string, object?>();
                foreach (var id in new[] { "llm", "tts-1.7b-q8", "tts-0.6b-q8", "codec", "stt-base" })
                {
                    string f = Path.Combine(d.Path, id);
                    File.WriteAllText(f, "x");
                    models[id] = f;
                }
                var bins = new GdDict<string, object?>();
                foreach (var b in new[] { "llama_server", "whisper_server", "tts_server", "rhubarb" })
                {
                    string f = Path.Combine(d.Path, b);
                    File.WriteAllText(f, "x");
                    bins[b] = f;
                }
                File.WriteAllText(Path.Combine(d.Path, "install.json"), Json.Write(new GdDict<string, object?>
                {
                    ["os"] = "linux", ["backend"] = "vulkan", ["cache"] = d.Path, ["tiers"] = new List<object?> { "prerender", "compact", "full" },
                    ["bin"] = bins, ["models"] = models,
                }));
            }
            var http = new FakeHttp();
            var procs = new FakeProcs(http);
            var log = new List<string>();
            var o = new BartenderOptions
            {
                Request = req, Cache = d.Path, ManifestText = Repo.File("tools/bartender/manifest.tsv"),
                PersonaPaths = new List<string> { Path.Combine(d.Path, "nope.json"), Path.Combine(Repo.Root, "tools/bartender/persona.json") },
                FakeHost = HardwareProbe.Fake(fakeGpu, 12), CpuCores = 12,
            };
            return (new BartenderHost(o, new FakeRunner(), procs, new HttpClient(http), log.Add), procs, log);
        }

        [Test]
        public void StartsTheFullTier()
        {
            using var d = new TempDir();
            var (h, procs, _) = Make(d, "RTX 4080:16376:12000");
            h.StartAsync().Wait();
            Assert.AreEqual(Rung.Full, h.Plan.Rung);
            Assert.AreEqual(3, procs.Started.Count);
            Assert.IsNotNull(h.Service);
            StringAssert.EndsWith("persona.json", h.PersonaSource);
            h.Stop();
            Assert.AreEqual(3, procs.Stopped);
        }

        /// <summary>The game quits while her helpers are being started, at the first, second or third: whatever was started is ended, nothing stays on the PC.</summary>
        [Test]
        public void QuittingWhileTheyStartLeavesNoneRunning([Values(1, 2, 3)] int at)
        {
            using var d = new TempDir();
            var (h, procs, _) = Make(d, "RTX 4080:16376:12000");
            procs.WhileStarting = _ => { if (procs.Started.Count == at) h.Stop(); };
            try { h.StartAsync().Wait(); }
            catch (AggregateException e) when (e.InnerException is OperationCanceledException) { }   // (a clean cancel)
            Assert.AreEqual(at, procs.Started.Count, "nothing new is started");
            Assert.AreEqual(at, procs.Stopped, "and all of them are ended");
        }

        /// <summary>One can't be ended, and meanwhile somebody else stops them too: the others are ended all the same.</summary>
        [Test]
        public void OneThatWontEndDoesNotKeepTheOthersRunning()
        {
            using var d = new TempDir();
            var (h, procs, log) = Make(d, "RTX 4080:16376:12000");
            h.StartAsync().Wait();
            int n = 0;
            procs.WhileStopping = _ => { if (n++ == 0) { h.Stop(); throw new InvalidOperationException("it won't"); } };
            h.Stop();
            Assert.AreEqual(2, procs.Stopped);
            Assert.IsTrue(log.Any(l => l.Contains("could not be ended")), string.Join("\n", log));
        }

        [Test]
        public void FailedStartStepsDown()
        {
            using var d = new TempDir();
            var (h, procs, log) = Make(d, "RTX 4080:16376:12000");
            procs.Broken.Add("llm");
            h.StartAsync().Wait();
            // every live rung needs the LLM, so it lands on prerender (TTS only)
            Assert.AreEqual(Rung.Prerender, h.Plan.Rung);
            Assert.IsTrue(log.Any(l => l.Contains("llm did not start")));
            Assert.IsTrue(procs.Started.Last().StartsWith("tts:"));
        }

        [Test]
        public void NoInstallIsOff()
        {
            using var d = new TempDir();
            var (h, procs, log) = Make(d, "RTX 4080:16376:12000", withInstall: false);
            h.StartAsync().Wait();
            Assert.AreEqual(Rung.Off, h.Plan.Rung);
            Assert.AreEqual(0, procs.Started.Count);
            var r = h.Service!.TalkAsync(new TalkRequest { Player = "V", Text = "a beer please", State = new BarState { Chips = 30 } }).Result;
            Assert.AreEqual("pour", r.Action, "scripted text still works with nothing installed");
        }

        [Test]
        public void GovernorTripStepsDownAtRuntime()
        {
            using var d = new TempDir();
            var (h, procs, _) = Make(d, "RTX 4080:16376:12000");
            h.StartAsync().Wait();
            Assert.IsFalse(h.MaybeStepDownAsync().Result);
            for (int i = 0; i < StageGovernor.ConsecutiveLimit; i++)
                h.Service!.Governor.Report("tts", false);
            Assert.IsTrue(h.MaybeStepDownAsync().Result);
            Assert.AreEqual(Rung.CompactGpu, h.Plan.Rung);
            Assert.IsFalse(h.Service!.Governor.ShouldStepDown, "a new service starts with a clean governor");
            StringAssert.Contains("--model " + Path.Combine(d.Path, "tts-0.6b-q8"), procs.Started.Last());
        }
    }
}
