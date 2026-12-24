using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>How the game server wants the bartender run.</summary>
    public sealed record BartenderOptions
    {
        public TierRequest Request { get; init; } = TierRequest.Auto;
        /// <summary>A headless dedicated server (keeps less VRAM headroom than a host that also plays).</summary>
        public bool Dedicated { get; init; }
        /// <summary>The per-user cache install.* filled (see BartenderPaths.DefaultCache).</summary>
        public string Cache { get; init; } = "";
        /// <summary>The folder of recordings that came with the game (PrerenderCache.Shipped).</summary>
        public string ShippedLines = "";
        /// <summary>tools/bartender/manifest.tsv as text (shipped next to the server).</summary>
        public string ManifestText { get; init; } = "";
        /// <summary>Persona files to try in order: the local override first, the shipped persona.json last.</summary>
        public List<string> PersonaPaths { get; init; } = new List<string>();
        public string Os { get; init; } = "linux";
        public int CpuCores { get; init; } = Environment.ProcessorCount;
        /// <summary>Skip the probe and use these facts (tests, --fake-gpu).</summary>
        public HostFacts? FakeHost { get; init; }
        /// <summary>A new one each start unless given (2026-12-21 PC take 8: it was always 1, so every session drew the same
        /// examples and scripted lines in the same order; three takes got the same replies).</summary>
        public long Seed { get; init; } = SmuckoDome.Core.Procgen.LevelSeed.RandomSeed();
    }

    /// <summary>Default per-user locations (never the repo or the game zip).</summary>
    public static class BartenderPaths
    {
        /// <summary>Linux: $XDG_CACHE_HOME/smuckodome-bartender (~/.cache/...); Windows: %LOCALAPPDATA%\SmuckoDome\bartender.</summary>
        public static string DefaultCache(string os, Func<string, string?> env)
        {
            if (os == "windows")
                return Path.Combine(env("LOCALAPPDATA") ?? "", "SmuckoDome", "bartender");
            string? xdg = env("XDG_CACHE_HOME");
            return Path.Combine(string.IsNullOrEmpty(xdg) ? Path.Combine(env("HOME") ?? "", ".cache") : xdg!, "smuckodome-bartender");
        }

        /// <summary>The local persona override: Linux $XDG_CONFIG_HOME/smuckodome-bartender/persona.json;
        /// Windows %APPDATA%\SmuckoDome\bartender\persona.json. SMUCKODOME_BARTENDER_PERSONA wins over both.</summary>
        public static string PersonaOverride(string os, Func<string, string?> env)
        {
            string? e = env("SMUCKODOME_BARTENDER_PERSONA");
            if (!string.IsNullOrEmpty(e))
                return e!;
            if (os == "windows")
                return Path.Combine(env("APPDATA") ?? "", "SmuckoDome", "bartender", "persona.json");
            string? xdg = env("XDG_CONFIG_HOME");
            return Path.Combine(string.IsNullOrEmpty(xdg) ? Path.Combine(env("HOME") ?? "", ".config") : xdg!, "smuckodome-bartender", "persona.json");
        }
    }

    /// <summary>
    /// The Core-side launcher the game server calls: probe, plan, start the native sidecar (llama-server,
    /// whisper-server, qwentts tts-server; Rhubarb per line), register the clone voice, fill the pre-render cache, and
    /// step down a rung when the governor asks. Stop() ends only the processes it started.
    /// Unity call site (branch unity-first-open): App/Casino/BarBrain.cs HostBrain starts it when the casino first opens on
    /// a server (--bartender=..., default auto; off in tests and headless runs unless asked), with the files shipped in
    /// StreamingAssets/bartender; App/Casino/BarTalk.cs routes casino chat at the counter and push-to-talk near it
    /// (Core TalkRouter) to Service.TalkAsync and sends say/mood/action/cues (MouthMap.Pack) + the audio (LineAudio) to
    /// clients in range. MaybeStepDownAsync runs after each reply; Stop() on quit.
    /// </summary>
    public sealed class BartenderHost : IDisposable
    {
        readonly BartenderOptions _o;
        readonly IProcessRunner _run;
        readonly IProcessHost _procs;
        readonly HttpClient _http;
        readonly Action<string> _log;
        readonly List<IRunningProcess> _running = new List<IRunningProcess>();
        Manifest _manifest = new Manifest();
        InstallInfo _install = new InstallInfo();
        HostFacts _host = new HostFacts();
        Persona _persona = new Persona();
        GodotRng _rng = new GodotRng(1);
        readonly CancellationTokenSource _stop = new CancellationTokenSource();

        /// <summary>Stop() was called (the game is quitting): start and pre-render end quietly, nothing new is started.</summary>
        public bool Stopping => _stop.IsCancellationRequested;
        /// <summary>The last PrerenderMissingAsync was cut short by Stop() (or its token); the lines it didn't finish render
        /// on the next start (PrerenderCache.Missing).</summary>
        public bool PrerenderCancelled { get; private set; }

        public BartenderPlan Plan { get; private set; } = new BartenderPlan();
        public BartenderService? Service { get; private set; }
        public HostFacts Host => _host;
        public string PersonaSource { get; private set; } = "";
        public PrerenderCache? Cache { get; private set; }

        public BartenderHost(BartenderOptions options, IProcessRunner run, IProcessHost procs, HttpClient http, Action<string> log)
        {
            _o = options;
            _run = run;
            _procs = procs;
            _http = http;
            _log = log;
        }

        static string? ReadOrNull(string p)
        {
            try { return File.Exists(p) ? File.ReadAllText(p) : null; }
            catch (IOException) { return null; }
        }

        /// <summary>Probe, plan and start. Never throws for a missing install or a failed start: it steps down,
        /// ending at Off (scripted text only) if nothing runs.</summary>
        public async Task StartAsync(CancellationToken ct = default)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
            try
            {
                await StartCore(linked.Token).ConfigureAwait(false);
            }
            catch (Exception) when (Stopping)
            {
                // (2026-12-20 PC take 4: a client that quit while she was starting logged "start failed": quitting is a
                // clean cancel, the processes are already stopped)
                _log("bartender: start cancelled (quitting)");
                StopProcesses();
            }
        }

        async Task StartCore(CancellationToken ct)
        {
            _manifest = Manifest.Parse(_o.ManifestText);
            _rng = new GodotRng(_o.Seed);
            (_persona, PersonaSource) = PersonaLoader.Load(ReadOrNull, _o.PersonaPaths, _log);
            string ij = Path.Combine(_o.Cache, "install.json");
            string? ijText = ReadOrNull(ij);
            if (ijText != null) _install = InstallInfo.FromJson(ijText);
            else _log("bartender: no " + ij + " (run tools/bartender/install.sh or install.ps1); scripted text only");
            _host = _o.FakeHost ?? HardwareProbe.Probe(_run, _o.Os, _o.CpuCores, _install.BinOrEmpty("llama_server"), ReadOrNull);
            var planner = new TierPlanner(_manifest);
            var plan = planner.Plan(_host, _o.Request, _o.Dedicated, _install.Tiers);
            _log("bartender: plan " + plan.Rung + " (" + plan.Reason + ")");
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var miss = _install.Missing(plan, File.Exists);
                if (miss.Count == 0 && await TryStart(plan, ct).ConfigureAwait(false))
                    break;
                if (miss.Count > 0)
                    _log("bartender: " + plan.Rung + " not installed (missing " + string.Join(", ", miss) + ")");
                var next = plan.Rung == Rung.Off ? plan : planner.StepDown(plan, _host, _o.Dedicated, _install.Tiers);
                if (next.Rung == plan.Rung)
                {
                    plan = planner.Layout(Rung.Off, _host, null, 0, false, "nothing could start");
                    StopProcesses();
                    break;
                }
                plan = next;
                _log("bartender: " + plan.Reason);
            }
            Plan = plan;
            BuildService();
        }

        async Task<bool> TryStart(BartenderPlan plan, CancellationToken ct)
        {
            StopProcesses();
            if (plan.Tier == Tier.Off)
                return true;
            if (plan.Tier == Tier.Prerender && CacheFor(plan).Missing(ScriptedBartender.AllLines(_persona)).Count == 0)
            {
                _log("bartender: pre-render cache complete; no sidecar needed");
                return true;
            }
            foreach (var spec in SidecarCommands.Build(plan, _install, _host.CpuCores))
            {
                if (await Healthy(spec, ct).ConfigureAwait(false))
                {
                    _log("bartender: port " + spec.Port + " already answers (another server's sidecar?); not starting " + plan.Rung);
                    return false;
                }
                var p = _procs.Start(spec);
                if (!Keep(p))
                    return false;
                var sw = Stopwatch.StartNew();
                while (!await Healthy(spec, ct).ConfigureAwait(false))
                {
                    if (p.HasExited || sw.Elapsed.TotalSeconds > spec.StartTimeoutS)
                    {
                        _log("bartender: " + spec.Name + " did not start (" + (p.HasExited ? "exited" : "timeout") + "; see " + Path.Combine(_o.Cache, "logs", spec.Name + ".log") + ")");
                        StopProcesses();
                        return false;
                    }
                    await Task.Delay(500, ct).ConfigureAwait(false);
                }
                _log("bartender: " + spec.Name + " up in " + Math.Round(sw.Elapsed.TotalSeconds, 1) + " s");
            }
            try
            {
                if (_install.Voices.TryGetValue(plan.TtsModel, out var v) && File.Exists(v.spk) && File.Exists(v.rvq))
                    await new QwenTtsHttp(_http, "http://127.0.0.1:" + SidecarPorts.Tts).RegisterAsync(File.ReadAllBytes(v.spk), File.ReadAllBytes(v.rvq), ct).ConfigureAwait(false);
                else
                    _log("bartender: no clone voice for " + plan.TtsModel + "; using the model's default voice");
            }
            catch (Exception e)
            {
                _log("bartender: voice registration failed: " + e.Message);
                StopProcesses();
                return false;
            }
            return true;
        }

        async Task<bool> Healthy(ProcSpec spec, CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(2000);
                using var r = await _http.GetAsync(spec.Url + spec.HealthPath, cts.Token).ConfigureAwait(false);
                return r.IsSuccessStatusCode;
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                return false;
            }
        }

        PrerenderCache CacheFor(BartenderPlan plan)
        {
            byte[]? spk = null;
            if (_install.Voices.TryGetValue(plan.TtsModel, out var v) && File.Exists(v.spk))
                spk = File.ReadAllBytes(v.spk);
            return new PrerenderCache(_o.Cache, PrerenderCache.VoiceKey(plan.TtsModel, spk), _o.ShippedLines);
        }

        void BuildService()
        {
            var scripted = new ScriptedBartender(_persona, _rng);
            Cache = PrerenderCache.OnlyShipped(_o.ShippedLines);
            if (Plan.TtsModel != "")
                Cache = CacheFor(Plan);
            string url(int port) => "http://127.0.0.1:" + port;
            bool ttsUp = Plan.Tier != Tier.Off;
            string voice = _install.Voices.ContainsKey(Plan.TtsModel) ? QwenTtsHttp.VoiceName : "";
            Service = new BartenderService(Plan,
                Plan.LiveChat ? new BartenderBrain(new LlamaHttp(_http, url(SidecarPorts.Llm)), _persona, _rng) : null,
                scripted,
                ttsUp ? new QwenVoice(new QwenTtsHttp(_http, url(SidecarPorts.Tts)), voice) : null,
                Plan.LiveChat ? new WhisperStt(new WhisperHttp(_http, url(SidecarPorts.Stt))) : null,
                _install.BinOrEmpty("rhubarb") != "" ? new RhubarbLipsync(new Rhubarb(_run, _install.BinOrEmpty("rhubarb"))) : null,
                Cache, Path.Combine(_o.Cache, "out"), log: _log);
        }

        /// <summary>Renders every scripted and event line that is not cached yet (dialog-text lip sync). Run once after
        /// start, in the background. In the prerender tier the TTS server is stopped afterwards (frees RAM and CPU).
        /// Returns per-line (text, synth seconds, audio seconds, lipsync seconds).
        /// Stop() (or <paramref name="ct"/>) during it is a clean cancel, not an error: it logs how many lines are left for the
        /// next start and returns what it rendered (<see cref="PrerenderCancelled"/>). Each line is stored whole (wav, then
        /// cues last), so a line cut off half way is simply missing next time.</summary>
        public async Task<List<(string text, double synthS, double audioS, double lipsS)>> PrerenderMissingAsync(CancellationToken ct = default)
        {
            var done = new List<(string, double, double, double)>();
            PrerenderCancelled = false;
            if (Cache == null || Plan.Tier == Tier.Off || Stopping)
                return done;
            var todo = Cache.Missing(ScriptedBartender.AllLines(_persona));
            if (todo.Count > 0)
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
                var token = linked.Token;
                string voice = _install.Voices.ContainsKey(Plan.TtsModel) ? QwenTtsHttp.VoiceName : "";
                var tts = new QwenTtsHttp(_http, "http://127.0.0.1:" + SidecarPorts.Tts);
                var lips = new Rhubarb(_run, _install.BinOrEmpty("rhubarb"));
                _log("bartender: pre-rendering " + todo.Count + " lines");
                try
                {
                    foreach (var line in todo)
                    {
                        token.ThrowIfCancellationRequested();
                        var r = await tts.SynthAsync(line, voice, token, seed: 7).ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                        string wav = Cache.StoreWav(line, Wav.Write(r.Pcm16, r.SampleRate));
                        var sw = Stopwatch.StartNew();
                        bool stored = false;
                        try
                        {
                            // (2026-12-20 PC take 5: the token reaches rhubarb, which is killed on a quit)
                            Cache.StoreCues(line, lips.Cues(wav, line, 60000, token));
                            stored = true;
                        }
                        finally
                        {
                            // (a wav without its cues is half a line: removed, it renders whole on the next start)
                            if (!stored)
                                try { File.Delete(wav); } catch (IOException) { }
                        }
                        done.Add((line, r.TotalS, r.AudioS, sw.Elapsed.TotalSeconds));
                    }
                }
                catch (Exception) when (token.IsCancellationRequested)
                {
                    // (2026-12-20 PC take 4: the client quit 7 lines into 10 and logged "start failed: The server returned
                    // an invalid or unrecognized response": the TTS was stopped under the request. A quit is a cancel.)
                    PrerenderCancelled = true;
                    _log("bartender: pre-render cancelled (" + done.Count + " of " + todo.Count + " lines done; the other "
                        + (todo.Count - done.Count) + " render on the next start)");
                    return done;
                }
            }
            if (Plan.Tier == Tier.Prerender)
            {
                StopProcesses();
                _log("bartender: pre-render cache complete; TTS stopped (prerender tier)");
            }
            return done;
        }

        /// <summary>Call after each reply: when the governor tripped, re-probe and move one rung down.</summary>
        public async Task<bool> MaybeStepDownAsync(CancellationToken ct = default)
        {
            if (Service == null || !Service.Governor.ShouldStepDown)
                return false;
            string stage = Service.Governor.Tripped;
            if (_o.FakeHost == null)
                _host = HardwareProbe.Probe(_run, _o.Os, _o.CpuCores, _install.BinOrEmpty("llama_server"), ReadOrNull);
            var planner = new TierPlanner(_manifest);
            var plan = planner.StepDown(Plan, _host, _o.Dedicated, _install.Tiers);
            _log("bartender: stage '" + stage + "' keeps timing out; " + plan.Reason);
            while (plan.Rung != Rung.Off && (_install.Missing(plan, File.Exists).Count > 0 || !await TryStart(plan, ct).ConfigureAwait(false)))
                plan = planner.StepDown(plan, _host, _o.Dedicated, _install.Tiers);
            if (plan.Rung == Rung.Off)
                StopProcesses();
            Plan = plan;
            BuildService();
            return true;
        }

        /// <summary>It's ours now, and is ended with us. False: we're being stopped already (the start runs beside the game, Stop comes from its main
        /// thread), and then it is ended here, or it would stay on the player's PC with the graphics memory it holds.</summary>
        bool Keep(IRunningProcess p)
        {
            lock (_running)
                if (!Stopping)
                {
                    _running.Add(p);
                    return true;
                }
            p.Stop();
            return false;
        }

        /// <summary>Ends all of them, also when a start is still adding some (until 2026-12-23 that broke off with "Collection was modified" and the rest ran
        /// on), and also when one can't be ended.</summary>
        void StopProcesses()
        {
            IRunningProcess[] all;
            lock (_running)
            {
                all = _running.ToArray();
                _running.Clear();
            }
            foreach (var p in all)
                try { p.Stop(); }
                catch (Exception e) { _log("bartender: " + p.Name + " could not be ended: " + e.Message); }
        }

        /// <summary>Ends the processes it started and cancels a start or pre-render in progress (a clean cancel).</summary>
        public void Stop()
        {
            try { _stop.Cancel(); }
            catch (ObjectDisposedException) { }
            StopProcesses();
        }

        public void Dispose() => Stop();
    }
}
