using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Rng;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>What answers a player talking to Lilith (the game server): her sidecar, scripted lines, or the demo set.</summary>
    public interface IBarBrain
    {
        /// <summary>"full", "compact", "prerender", "off" (scripted text), "demo".</summary>
        string Tier { get; }
        Task<TalkReply> TalkAsync(TalkRequest req, CancellationToken ct);
        /// <summary>Her line when an order she took fails after all ("chips", "cheat", "queued"; BarTable.Order): a
        /// scripted refusal, so no refusal is silent (2026-12-20 PC take 2).</summary>
        TalkReply Refused(string reason, string heard);
        /// <summary>Her line on a game event (persona "events": "passed_out", ...): one of its lines with its pre-rendered
        /// voice when the live service has it, else the scripted text; null = she says nothing (the default: labs, the demo).
        /// Called on the server's main thread while a TalkAsync may be running (Core locks the scripted decks).</summary>
        TalkReply? Bark(string eventId) => null;
        /// <summary>Her line to a press of the talk key with only silence in it (persona "cant_hear"); null = nothing.</summary>
        TalkReply? CantHear() => null;
    }

    /// <summary>
    /// Core <see cref="BartenderHost"/> on the game server (its Unity call site): one per process, started when the casino
    /// first opens on a server, at the tier the probe picks (<c>--bartender=auto|full|compact|prerender|off</c>; default
    /// auto, but off in tests and headless runs unless the flag asks). Until the sidecar is up (or with none installed,
    /// tools/bartender/install.sh) she answers with scripted lines (text only, or their pre-rendered voice); every reply
    /// goes through BartenderService's own fallbacks. The shipped files (manifest.tsv, persona.json) come from
    /// StreamingAssets/bartender (BuildScripts copies tools/bartender there) or, in the editor and a dev build, the repo's
    /// tools/bartender. Stopped (only the processes it started) when the game quits.
    /// </summary>
    public sealed class HostBrain : IBarBrain
    {
        static HostBrain? _one;
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };

        readonly BartenderService _scripted;
        BartenderHost? _host;
        public TierRequest Request { get; private set; }
        public string Tier => _host?.Plan.Tier.ToString().ToLowerInvariant() ?? "off";

        /// <summary>The process's brain (made on first use).</summary>
        public static HostBrain For(bool dedicated) => _one ??= new HostBrain(dedicated);

        /// <summary>tools/bartender as shipped (StreamingAssets) or in the repo; "" when neither is there.</summary>
        public static string ShippedDir()
        {
            var sa = Path.Combine(Application.streamingAssetsPath, "bartender");
            if (File.Exists(Path.Combine(sa, "persona.json")))
                return sa;
            var d = new DirectoryInfo(Application.dataPath);
            for (int i = 0; i < 7 && d != null; i++, d = d.Parent)
            {
                var t = Path.Combine(d.FullName, "tools", "bartender");
                if (File.Exists(Path.Combine(t, "persona.json")))
                    return t;
            }
            return "";
        }

        static string Os => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsServer ? "windows" : "linux";

        static string? Read(string p)
        {
            try { return File.Exists(p) ? File.ReadAllText(p) : null; }
            catch (IOException) { return null; }
        }

        /// <summary>The tier asked for: --bartender=..., default auto; off in a batch / no-graphics run (tests, headless)
        /// unless the flag is given.</summary>
        public static TierRequest RequestFrom(string[] args, bool headless)
        {
            bool given = Array.Exists(args, a => a.StartsWith("--bartender=", StringComparison.Ordinal));
            var req = TierPlanner.ParseFlag(args);
            return !given && headless ? TierRequest.Off : req;
        }

        /// <summary>Event lines of hers that came with the game (StreamingAssets/lilith_events, not in git: &lt;line key&gt;.wav and .cues.json).</summary>
        public static string ShippedLines = Path.Combine(Application.streamingAssetsPath, "lilith_events");

        HostBrain(bool dedicated)
        {
            string dir = ShippedDir();
            Func<string, string?> env = Environment.GetEnvironmentVariable;
            var personaPaths = new List<string> { BartenderPaths.PersonaOverride(Os, env) };
            if (dir != "")
                personaPaths.Add(Path.Combine(dir, "persona.json"));
            var (persona, src) = PersonaLoader.Load(Read, personaPaths, w => Debug.LogWarning("bartender: " + w));
            long seed = DateTime.UtcNow.Ticks;
            var offPlan = new BartenderPlan { Tier = SmuckoDome.Core.Bartender.Tier.Off, Rung = Rung.Off, Reason = "scripted" };
            _scripted = new BartenderService(offPlan, null, new ScriptedBartender(persona, new GodotRng(seed)), null, null, null, PrerenderCache.OnlyShipped(ShippedLines),
                Path.Combine(Application.temporaryCachePath, "bartender"));
            bool headless = Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            Request = RequestFrom(Environment.GetCommandLineArgs(), headless);
            Debug.Log("bartender: persona " + (src == "" ? "(built in)" : src) + ", request " + Request.ToString().ToLowerInvariant());
            if (Request == TierRequest.Off || dir == "")
                return;
            var o = new BartenderOptions
            {
                Request = Request, Dedicated = dedicated, Cache = BartenderPaths.DefaultCache(Os, env), ShippedLines = ShippedLines, Os = Os, Seed = seed,
                ManifestText = Read(Path.Combine(dir, "manifest.tsv")) ?? "", PersonaPaths = personaPaths,
            };
            _host = new BartenderHost(o, new SystemProcessRunner(), new SystemProcessHost(Path.Combine(o.Cache, "logs")), Http, s => Debug.Log(s));
            var host = _host;
            Task.Run(async () =>
            {
                try
                {
                    await host.StartAsync().ConfigureAwait(false);
                    if (!host.Stopping)
                        await host.PrerenderMissingAsync().ConfigureAwait(false);
                }
                catch (Exception e) when (host.Stopping)
                {
                    // (quitting mid-start or mid-pre-render is Core's clean cancel: it has logged "start cancelled" / "pre-render
                    // cancelled" already, nothing failed)
                    _ = e;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("bartender: start failed: " + e.Message + " (scripted lines)");
                }
            });
            Application.quitting += Stop;
        }

        public async Task<TalkReply> TalkAsync(TalkRequest req, CancellationToken ct)
        {
            var svc = _host?.Service ?? _scripted;
            var r = await svc.TalkAsync(req, ct).ConfigureAwait(false);
            if (_host?.Service != null)
                _ = _host.MaybeStepDownAsync(ct);
            return r;
        }

        public TalkReply Refused(string reason, string heard) => (_host?.Service ?? _scripted).Refused(reason, heard);

        public TalkReply? CantHear() => (_host?.Service ?? _scripted).CantHear();

        /// <summary>(No player: the brain's history isn't locked against a reply running on a worker; Core BartenderService.Bark.)</summary>
        public TalkReply? Bark(string eventId) => (_host?.Service ?? _scripted).Bark(eventId);

        /// <summary>Ends the sidecar processes this game started (never others).</summary>
        public static void Stop()
        {
            _one?._host?.Stop();
        }
    }
}
