using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>What the bartender can do on this machine. Ordered: a higher value is a richer tier.</summary>
    public enum Tier { Off = 0, Prerender = 1, Compact = 2, Full = 3 }

    /// <summary>The --bartender= flag.</summary>
    public enum TierRequest { Auto, Full, Compact, Prerender, Off }

    /// <summary>
    /// The planner's ladder, top to bottom. Step-down at runtime moves one rung down. Each rung is one layout of the
    /// same pieces on ONE GPU (never split across GPUs; speech-to-text always on the CPU).
    /// </summary>
    public enum Rung
    {
        Off = 0,
        /// <summary>No live chat: cached voice lines rendered once on the CPU, scripted text replies.</summary>
        Prerender = 1,
        /// <summary>LLM partly on the GPU (as many layers as fit), small TTS on the CPU.</summary>
        CompactPartial = 2,
        /// <summary>LLM on the GPU, small TTS on the CPU.</summary>
        CompactCpuTts = 3,
        /// <summary>LLM and the small TTS (0.6B) on the GPU.</summary>
        CompactGpu = 4,
        /// <summary>LLM and the 1.7B TTS clone on the GPU.</summary>
        Full = 5,
        /// <summary>Forced live tier with no usable GPU: everything on the CPU (dedicated servers, tests). Never auto-picked.</summary>
        CpuLive = 6,
    }

    /// <summary>The planner's answer: which tier, where each piece runs, and why.</summary>
    public sealed record BartenderPlan
    {
        public Tier Tier { get; init; }
        public Rung Rung { get; init; }
        /// <summary>"cuda", "vulkan" or "cpu": which llama.cpp / qwentts build to run.</summary>
        public string Backend { get; init; } = "cpu";
        /// <summary>The single ggml device for every GPU stage ("" = CPU only).</summary>
        public string Device { get; init; } = "";
        public string GpuName { get; init; } = "";
        /// <summary>llama-server -ngl: 0 = CPU, 99 = every layer.</summary>
        public int LlmGpuLayers { get; init; }
        public bool TtsOnGpu { get; init; }
        /// <summary>Manifest model ids ("" = not used in this tier).</summary>
        public string LlmModel { get; init; } = "";
        public string TtsModel { get; init; } = "";
        public string SttModel { get; init; } = "";
        public bool LiveChat { get; init; }
        /// <summary>The VRAM the plan may use: free VRAM minus the headroom left for the game.</summary>
        public long BudgetMb { get; init; }
        /// <summary>The VRAM this plan expects to use (estimate from the manifest's limit rows).</summary>
        public long PlannedVramMb { get; init; }
        public bool Forced { get; init; }
        public string Reason { get; init; } = "";
    }

    /// <summary>
    /// Picks the bartender tier from a hardware probe (tools/bartender/README.md "Tiers"). Pure: the probe and the
    /// install state come in, a plan goes out. Thresholds come from manifest.tsv "limit" rows.
    /// </summary>
    public sealed class TierPlanner
    {
        public const string LlmId = "llm";
        public const string TtsFullId = "tts-1.7b-q8";
        public const string TtsCompactId = "tts-0.6b-q8";
        public const string SttDefaultId = "stt-base";

        readonly Manifest _m;

        public TierPlanner(Manifest manifest) { _m = manifest; }

        public static string Name(Tier t) => t switch
        {
            Tier.Full => "full", Tier.Compact => "compact", Tier.Prerender => "prerender", _ => "off",
        };

        public static Tier TierOf(Rung r) => r switch
        {
            Rung.Full => Tier.Full,
            Rung.CompactGpu => Tier.Compact, Rung.CompactCpuTts => Tier.Compact, Rung.CompactPartial => Tier.Compact,
            Rung.CpuLive => Tier.Compact,
            Rung.Prerender => Tier.Prerender,
            _ => Tier.Off,
        };

        /// <summary>Reads --bartender=auto|full|compact|prerender|off from user args (last one wins; default auto).
        /// An unknown value is treated as auto.</summary>
        public static TierRequest ParseFlag(IEnumerable<string> args)
        {
            var req = TierRequest.Auto;
            foreach (var a in args)
            {
                if (!a.StartsWith("--bartender=", StringComparison.Ordinal))
                    continue;
                req = a.Substring("--bartender=".Length).ToLowerInvariant() switch
                {
                    "full" => TierRequest.Full, "compact" => TierRequest.Compact, "prerender" => TierRequest.Prerender,
                    "off" => TierRequest.Off, _ => TierRequest.Auto,
                };
            }
            return req;
        }

        /// <summary>VRAM the plan may use. A host that also plays keeps headroom_playing (1.5 GB) for the game; a
        /// dedicated headless server keeps only headroom_dedicated.</summary>
        public long Budget(GpuInfo? gpu, bool dedicated)
        {
            if (gpu == null || gpu.FreeMb < 0)
                return 0;
            return Math.Max(0, gpu.FreeMb - _m.Limit(dedicated ? "headroom_dedicated" : "headroom_playing"));
        }

        static string BackendFor(GpuInfo gpu, string os)
        {
            if (gpu.Device.StartsWith("CUDA", StringComparison.Ordinal))
                return "cuda";
            if (gpu.Device.StartsWith("Vulkan", StringComparison.Ordinal))
                return "vulkan";
            // Windows + NVIDIA: the CUDA build; everything else uses Vulkan (one small prebuilt for every vendor).
            return gpu.Vendor == GpuVendor.Nvidia && os == "windows" ? "cuda" : "vulkan";
        }

        /// <summary>The plan for one rung on this machine (whether or not it fits the budget).</summary>
        public BartenderPlan Layout(Rung rung, HostFacts host, GpuInfo? gpu, long budget, bool forced, string reason)
        {
            long llm = _m.Limit("vram_llm"), ttsFull = _m.Limit("vram_tts_full"), ttsSmall = _m.Limit("vram_tts_compact");
            var p = new BartenderPlan
            {
                Rung = rung, Tier = TierOf(rung), BudgetMb = budget, Forced = forced, Reason = reason,
                Backend = gpu == null ? "cpu" : BackendFor(gpu, host.Os), Device = gpu?.Device ?? "", GpuName = gpu?.Name ?? "",
            };
            switch (rung)
            {
                case Rung.Full:
                    return p with { LlmGpuLayers = 99, TtsOnGpu = true, LlmModel = LlmId, TtsModel = TtsFullId, SttModel = SttDefaultId, LiveChat = true, PlannedVramMb = llm + ttsFull };
                case Rung.CompactGpu:
                    return p with { LlmGpuLayers = 99, TtsOnGpu = true, LlmModel = LlmId, TtsModel = TtsCompactId, SttModel = SttDefaultId, LiveChat = true, PlannedVramMb = llm + ttsSmall };
                case Rung.CompactCpuTts:
                    return p with { LlmGpuLayers = 99, LlmModel = LlmId, TtsModel = TtsCompactId, SttModel = SttDefaultId, LiveChat = true, PlannedVramMb = llm };
                case Rung.CompactPartial:
                {
                    int layers = PartialLayers(budget);
                    long per = PerLayerMb();
                    return p with { LlmGpuLayers = layers, LlmModel = LlmId, TtsModel = TtsCompactId, SttModel = SttDefaultId, LiveChat = true, PlannedVramMb = layers >= _m.Limit("llm_layers") ? llm : 600 + layers * per };   // (as PartialLayers counts: within the budget)
                }
                case Rung.CpuLive:
                    return p with { Backend = "cpu", Device = "", GpuName = "", LlmGpuLayers = 0, LlmModel = LlmId, TtsModel = TtsCompactId, SttModel = SttDefaultId, LiveChat = true, PlannedVramMb = 0 };
                case Rung.Prerender:
                    return p with { Backend = "cpu", Device = "", TtsModel = TtsCompactId, PlannedVramMb = 0 };
                default:
                    return p with { Backend = "cpu", Device = "", PlannedVramMb = 0 };
            }
        }

        long PerLayerMb() => (_m.Limit("vram_llm") - 600) / _m.Limit("llm_layers"); // ~600 MiB is KV + buffers + context, the rest is per layer

        /// <summary>llama layers that fit a budget too small for the whole LLM (the 600 MiB fixed part included).</summary>
        public int PartialLayers(long budget)
        {
            long layers = (budget - 600) / Math.Max(1, PerLayerMb());
            return (int)Math.Max(0, Math.Min(_m.Limit("llm_layers"), layers));
        }

        bool Fits(Rung r, HostFacts host, long budget)
        {
            long llm = _m.Limit("vram_llm");
            switch (r)
            {
                case Rung.Full: return budget >= llm + _m.Limit("vram_tts_full");
                case Rung.CompactGpu: return budget >= llm + _m.Limit("vram_tts_compact");
                case Rung.CompactCpuTts: return budget >= llm && host.CpuCores >= _m.Limit("cpu_tts_min_cores");
                case Rung.CompactPartial: return budget >= _m.Limit("vram_llm_min") && host.CpuCores >= _m.Limit("cpu_tts_min_cores");
                case Rung.Prerender: return host.RamTotalMb <= 0 || host.RamTotalMb >= _m.Limit("ram_min");
                case Rung.Off: return true;
                default: return false;
            }
        }

        static readonly Rung[] Ladder = { Rung.Full, Rung.CompactGpu, Rung.CompactCpuTts, Rung.CompactPartial, Rung.Prerender, Rung.Off };

        /// <summary>
        /// The plan. Auto takes the highest rung that fits the VRAM budget. A forced tier takes the best rung of that
        /// tier that fits, or (when none fits) the tier's top rung anyway, or CpuLive when a live tier is forced with no
        /// GPU at all. <paramref name="installed"/> limits auto to tiers whose files are installed (null = no limit);
        /// <paramref name="cap"/> is the highest rung allowed (runtime step-down).
        /// </summary>
        public BartenderPlan Plan(HostFacts host, TierRequest req, bool dedicated, ICollection<Tier>? installed = null, Rung cap = Rung.Full)
        {
            var gpu = host.BestGpu(allowIntegrated: req == TierRequest.Full || req == TierRequest.Compact);
            long budget = Budget(gpu, dedicated);
            string where = gpu == null ? "no usable GPU" : GdFormat.F("%s, %d MiB free, budget %d MiB (%s)", gpu.Name, gpu.FreeMb, budget, dedicated ? "dedicated" : "host also plays");
            if (req == TierRequest.Off)
                return Layout(Rung.Off, host, null, 0, true, "--bartender=off");
            if (req == TierRequest.Prerender)
                return Layout(Rung.Prerender, host, null, 0, true, "--bartender=prerender");
            if (req == TierRequest.Full || req == TierRequest.Compact)
            {
                var tier = req == TierRequest.Full ? Tier.Full : Tier.Compact;
                if (gpu == null)
                    return Layout(Rung.CpuLive, host, null, 0, true, "forced " + Name(tier) + " with " + where + ": everything on the CPU (slow)");
                foreach (var r in Ladder)
                    if (TierOf(r) == tier && r <= cap && Fits(r, host, budget))
                        return Layout(r, host, gpu, budget, true, "forced " + Name(tier) + ": " + where);
                return Layout(tier == Tier.Full ? Rung.Full : Rung.CompactPartial, host, gpu, budget, true,
                    "forced " + Name(tier) + " although it does not fit: " + where);
            }
            foreach (var r in Ladder)
            {
                if (r > cap || !Fits(r, host, budget))
                    continue;
                if (gpu == null && r != Rung.Prerender && r != Rung.Off)
                    continue;
                var t = TierOf(r);
                if (installed != null && t != Tier.Off && !installed.Contains(t))
                    continue;
                return Layout(r, host, r >= Rung.CompactPartial ? gpu : null, budget, false, "auto: " + where);
            }
            return Layout(Rung.Off, host, null, 0, false, "auto: nothing fits (" + where + ", " + GdFormat.Str(host.RamTotalMb) + " MiB RAM)");
        }

        /// <summary>Runtime step-down: the next rung below <paramref name="current"/> that fits this machine (re-probed).</summary>
        public BartenderPlan StepDown(BartenderPlan current, HostFacts host, bool dedicated, ICollection<Tier>? installed = null)
        {
            if (current.Rung == Rung.CpuLive)
                return Layout(Rung.Prerender, host, null, 0, false, "step-down from cpu-live");
            if (current.Rung <= Rung.Off)
                return current;
            var next = Plan(host, TierRequest.Auto, dedicated, installed, (Rung)((int)current.Rung - 1));
            return next with { Reason = "step-down from " + current.Rung + ": " + next.Reason };
        }
    }
}
