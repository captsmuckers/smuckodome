using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>Sidecar ports (LAB range 7865-7869). 7865 is kept for a future HTTP front (unused: the game server
    /// calls the orchestration in-process); 7869 is spare.</summary>
    public static class SidecarPorts
    {
        public const int Llm = 7866;
        public const int Stt = 7867;
        public const int Tts = 7868;
    }

    /// <summary>
    /// What install.sh / install.ps1 put in the per-user cache: &lt;cache&gt;/install.json. Paths are absolute.
    /// </summary>
    public sealed class InstallInfo
    {
        public string Os = "linux";
        public string Backend = "cpu";
        public string Cache = "";
        public List<Tier> Tiers = new List<Tier>();
        /// <summary>llama_server, whisper_server, tts_server, qwen_codec, rhubarb.</summary>
        public Dictionary<string, string> Bin = new Dictionary<string, string>();
        /// <summary>Manifest model id -> file.</summary>
        public Dictionary<string, string> Models = new Dictionary<string, string>();
        /// <summary>Talker model id -> (speaker embedding .spk, codes .rvq) built from the reference voice.</summary>
        public Dictionary<string, (string spk, string rvq)> Voices = new Dictionary<string, (string, string)>();

        public static InstallInfo FromJson(string json)
        {
            if (!(GdJson.Parse(json) is GdDict<string, object?> d))
                throw new FormatException("install.json is not a JSON object");
            var i = new InstallInfo
            {
                Os = d.Get("os", "linux") as string ?? "linux",
                Backend = d.Get("backend", "cpu") as string ?? "cpu",
                Cache = d.Get("cache", "") as string ?? "",
            };
            if (d.Get("tiers", null) is List<object?> tl)
                foreach (var t in tl)
                    switch (t as string)
                    {
                        case "full": i.Tiers.Add(Tier.Full); break;
                        case "compact": i.Tiers.Add(Tier.Compact); break;
                        case "prerender": i.Tiers.Add(Tier.Prerender); break;
                    }
            Strings(d.Get("bin", null), i.Bin);
            Strings(d.Get("models", null), i.Models);
            if (d.Get("voices", null) is GdDict<string, object?> vs)
                foreach (var kv in vs)
                    if (kv.Value is GdDict<string, object?> v)
                        i.Voices[kv.Key] = (v.Get("spk", "") as string ?? "", v.Get("rvq", "") as string ?? "");
            return i;
        }

        static void Strings(object? node, Dictionary<string, string> into)
        {
            if (node is GdDict<string, object?> d)
                foreach (var kv in d)
                    if (kv.Value is string s && s != "")
                        into[kv.Key] = s;
        }

        public string BinOrEmpty(string id) => Bin.TryGetValue(id, out var p) ? p : "";
        public string ModelOrEmpty(string id) => Models.TryGetValue(id, out var p) ? p : "";

        /// <summary>What is missing for a plan (empty = runnable).</summary>
        public List<string> Missing(BartenderPlan plan, Func<string, bool> exists)
        {
            var miss = new List<string>();
            void Need(string what, string path) { if (path == "" || !exists(path)) miss.Add(what); }
            if (plan.Tier == Tier.Off)
                return miss;
            Need("tts_server", BinOrEmpty("tts_server"));
            Need("rhubarb", BinOrEmpty("rhubarb"));
            Need(plan.TtsModel, ModelOrEmpty(plan.TtsModel));
            Need("codec", ModelOrEmpty("codec"));
            if (plan.LiveChat)
            {
                Need("llama_server", BinOrEmpty("llama_server"));
                Need("whisper_server", BinOrEmpty("whisper_server"));
                Need(plan.LlmModel, ModelOrEmpty(plan.LlmModel));
                Need(plan.SttModel, ModelOrEmpty(plan.SttModel));
            }
            return miss;
        }
    }

    /// <summary>One sidecar process to start.</summary>
    public sealed record ProcSpec
    {
        public string Name { get; init; } = "";
        public string Exe { get; init; } = "";
        public List<string> Args { get; init; } = new List<string>();
        public int Port { get; init; }
        /// <summary>GET this path until it answers 200.</summary>
        public string HealthPath { get; init; } = "/health";
        /// <summary>How long loading may take before the start counts as failed (seconds).</summary>
        public double StartTimeoutS { get; init; } = 120;
        public Dictionary<string, string> Env { get; init; } = new Dictionary<string, string>();

        public string Url => "http://127.0.0.1:" + GdFormat.Str(Port);
    }

    /// <summary>Command lines for the native sidecar (llama-server, whisper-server, qwentts tts-server). Pure, so tests
    /// check exactly what the launcher will run for each rung.</summary>
    public static class SidecarCommands
    {
        /// <summary>llama-server context: 2 slots (action, line) x 1024 tokens; the prompts are ~500 tokens.</summary>
        public const int LlmContext = 2048;

        public static List<ProcSpec> Build(BartenderPlan plan, InstallInfo inst, int cpuCores)
        {
            var list = new List<ProcSpec>();
            if (plan.Tier == Tier.Off)
                return list;
            int cpuThreads = Math.Max(1, Math.Min(8, cpuCores / 2));
            if (plan.LiveChat)
            {
                var a = new List<string>
                {
                    "-m", inst.ModelOrEmpty(plan.LlmModel), "--host", "127.0.0.1", "--port", GdFormat.Str(SidecarPorts.Llm),
                    "-c", GdFormat.Str(LlmContext), "-np", "2", "--jinja", "--no-webui",
                    "-ngl", GdFormat.Str(plan.LlmGpuLayers),
                    // one device only, never split across GPUs: the named device, "none" = CPU only, or (device name
                    // unknown) split-mode none = the first GPU alone
                    plan.LlmGpuLayers > 0 && plan.Device == "" ? "-sm" : "-dev",
                    plan.LlmGpuLayers > 0 ? (plan.Device != "" ? plan.Device : "none") : "none",
                    "-t", GdFormat.Str(plan.LlmGpuLayers >= 99 ? Math.Min(4, cpuThreads) : cpuThreads),
                };
                list.Add(new ProcSpec { Name = "llm", Exe = inst.BinOrEmpty("llama_server"), Args = a, Port = SidecarPorts.Llm, HealthPath = "/health", StartTimeoutS = 180 });
                list.Add(new ProcSpec
                {
                    Name = "stt", Exe = inst.BinOrEmpty("whisper_server"), Port = SidecarPorts.Stt, HealthPath = "/health", StartTimeoutS = 60,
                    Args = new List<string>
                    {
                        "-m", inst.ModelOrEmpty(plan.SttModel), "--host", "127.0.0.1", "--port", GdFormat.Str(SidecarPorts.Stt),
                        "-t", GdFormat.Str(Math.Max(2, Math.Min(8, cpuCores / 2))), "-ng", "-l", "en",
                    },
                });
            }
            var ttsArgs = new List<string>
            {
                "--model", inst.ModelOrEmpty(plan.TtsModel), "--codec", inst.ModelOrEmpty("codec"),
                "--host", "127.0.0.1", "--port", GdFormat.Str(SidecarPorts.Tts), "--lang", "English", "--alias", "lilith",
            };
            if (!plan.TtsOnGpu) { ttsArgs.Add("--device"); ttsArgs.Add("CPU"); }
            else if (plan.Device != "") { ttsArgs.Add("--device"); ttsArgs.Add(plan.Device); }
            list.Add(new ProcSpec
            {
                Name = "tts", Exe = inst.BinOrEmpty("tts_server"), Port = SidecarPorts.Tts, HealthPath = "/v1/models", StartTimeoutS = 120,
                Args = ttsArgs,
            });
            return list;
        }
    }
}
