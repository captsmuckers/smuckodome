using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    public enum GpuVendor { Unknown, Nvidia, Amd, Intel, Apple }

    /// <summary>One GPU as a probe saw it. FreeMb = -1 when the source cannot tell (vulkaninfo --summary).</summary>
    public sealed record GpuInfo
    {
        public GpuVendor Vendor { get; init; }
        public string Name { get; init; } = "";
        public long TotalMb { get; init; } = -1;
        public long FreeMb { get; init; } = -1;
        /// <summary>Integrated GPUs share system RAM: never planned for unless the tier is forced.</summary>
        public bool Integrated { get; init; }
        /// <summary>The ggml device name both llama-server (-dev) and tts-server (--device) take: "CUDA0", "Vulkan1".
        /// "" when only nvidia-smi / vulkaninfo saw it (the launcher maps it with --list-devices).</summary>
        public string Device { get; init; } = "";
        /// <summary>Which probe found it: "nvidia-smi", "llama", "vulkaninfo", "fake".</summary>
        public string Source { get; init; } = "";
    }

    /// <summary>What the planner needs to know about the machine.</summary>
    public sealed record HostFacts
    {
        /// <summary>"linux" or "windows".</summary>
        public string Os { get; init; } = "linux";
        public int CpuCores { get; init; } = 1;
        public long RamTotalMb { get; init; }
        public long RamFreeMb { get; init; }
        public List<GpuInfo> Gpus { get; init; } = new List<GpuInfo>();
        public List<string> Notes { get; init; } = new List<string>();

        /// <summary>The one GPU the bartender may use: the discrete one with the most free VRAM (never split across
        /// GPUs). Null when there is none, or only integrated ones and <paramref name="allowIntegrated"/> is false.</summary>
        /// An integrated GPU is only ever picked when there is no discrete one: its "free VRAM" is system RAM, so it
        /// usually reports more than the real card (a 9950X3D's iGPU: 24 GB "free" next to an RTX 5080's 14 GB).
        public GpuInfo? BestGpu(bool allowIntegrated = false)
        {
            GpuInfo? best = null;
            foreach (var g in Gpus)
                if (!g.Integrated && (best == null || g.FreeMb > best.FreeMb))
                    best = g;
            if (best != null || !allowIntegrated)
                return best;
            foreach (var g in Gpus)
                if (best == null || g.FreeMb > best.FreeMb)
                    best = g;
            return best;
        }
    }

    /// <summary>Parsers for the probe tools' text output (kept pure so tests feed recorded output).</summary>
    public static class ProbeParse
    {
        public static GpuVendor VendorFromName(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("nvidia") || n.Contains("geforce") || n.Contains("quadro") || n.Contains("rtx") || n.Contains("tesla"))
                return GpuVendor.Nvidia;
            if (n.Contains("amd") || n.Contains("radeon"))
                return GpuVendor.Amd;
            if (n.Contains("intel") || n.Contains("arc "))
                return GpuVendor.Intel;
            if (n.Contains("apple"))
                return GpuVendor.Apple;
            return GpuVendor.Unknown;
        }

        /// <summary><c>nvidia-smi --query-gpu=index,name,memory.total,memory.free --format=csv,noheader,nounits</c>.</summary>
        public static List<GpuInfo> NvidiaSmi(string stdout)
        {
            var list = new List<GpuInfo>();
            foreach (var line in stdout.Replace("\r", "").Split('\n'))
            {
                var c = line.Split(',');
                if (c.Length < 4)
                    continue;
                if (!long.TryParse(c[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long total)
                    || !long.TryParse(c[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long free))
                    continue;
                list.Add(new GpuInfo
                {
                    Vendor = GpuVendor.Nvidia, Name = c[1].Trim(), TotalMb = total, FreeMb = free, Source = "nvidia-smi",
                });
            }
            return list;
        }

        static readonly Regex LlamaDev = new Regex(@"^\s*(\w+?\d+): (.+) \((\d+) MiB, (\d+) MiB free\)\s*$");

        /// <summary><c>llama-server --list-devices</c>: "  Vulkan0: AMD Radeon RX 7600 (8176 MiB, 7900 MiB free)".
        /// The CPU is not listed. The best cross-vendor source of free VRAM (it asks the backend itself).</summary>
        public static List<GpuInfo> LlamaDevices(string stdout)
        {
            var list = new List<GpuInfo>();
            foreach (var line in stdout.Replace("\r", "").Split('\n'))
            {
                var m = LlamaDev.Match(line);
                if (!m.Success)
                    continue;
                string dev = m.Groups[1].Value, name = m.Groups[2].Value;
                if (dev.StartsWith("CPU", StringComparison.Ordinal) || dev.StartsWith("BLAS", StringComparison.Ordinal) || dev.StartsWith("RPC", StringComparison.Ordinal))
                    continue;
                list.Add(new GpuInfo
                {
                    Vendor = VendorFromName(name), Name = name, Device = dev, Source = "llama",
                    TotalMb = long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                    FreeMb = long.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                    Integrated = LooksIntegrated(name),
                });
            }
            return list;
        }

        static readonly Regex AmdApu = new Regex(@"\(radv (raven|raven2|picasso|renoir|cezanne|lucienne|barcelo|rembrandt|vangogh|mendocino|raphael|raphael_mendocino|phoenix|hawk_point|strix|strix_point|strix_halo|krackan|gfx11\d\d)\b|\bradeon \d{3}m\b");

        /// <summary>An integrated GPU by its device name (llama.cpp lists no device type). Mesa RADV names an APU after
        /// the CPU ("AMD Ryzen 9 9950X3D 16-Core Processor (RADV RAPHAEL_MENDOCINO)") or "AMD Radeon 780M (RADV PHOENIX)".</summary>
        public static bool LooksIntegrated(string name)
        {
            string low = name.ToLowerInvariant();
            return low.Contains("integrated") || low.Contains("uhd graphics") || low.Contains("iris") || low.Contains("llvmpipe")
                || (low.Contains("radeon") && low.Contains("graphics") && !low.Contains("rx"))
                || low.Contains("processor") || low.Contains("ryzen") || AmdApu.IsMatch(low);
        }

        /// <summary><c>vulkaninfo --summary</c>: one block per GPU with deviceType / deviceName / vendorID. No VRAM
        /// figure (FreeMb = -1); used to pick the backend before llama.cpp is installed. Software (CPU) devices are skipped.</summary>
        public static List<GpuInfo> VulkanSummary(string stdout)
        {
            var list = new List<GpuInfo>();
            string type = "", name = "", vendor = "";
            int index = -1;
            void Flush()
            {
                if (index < 0 || type.Contains("CPU") || name == "")
                    return;
                var v = vendor switch
                {
                    "0x10de" => GpuVendor.Nvidia, "0x1002" => GpuVendor.Amd, "0x8086" => GpuVendor.Intel, _ => VendorFromName(name),
                };
                list.Add(new GpuInfo
                {
                    Vendor = v, Name = name, Integrated = type.Contains("INTEGRATED"), Source = "vulkaninfo",
                    Device = "Vulkan" + list.Count.ToString(CultureInfo.InvariantCulture),
                });
            }
            foreach (var raw in stdout.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (Regex.IsMatch(line, @"^GPU\d+:$"))
                {
                    Flush();
                    index++;
                    type = name = vendor = "";
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                string k = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
                if (k == "deviceType") type = val;
                else if (k == "deviceName") name = val;
                else if (k == "vendorID") vendor = val.ToLowerInvariant();
            }
            Flush();
            return list;
        }

        /// <summary>/proc/meminfo: (MemTotal, MemAvailable) in MiB.</summary>
        public static (long totalMb, long availMb) MemInfo(string text)
        {
            long total = 0, avail = 0;
            foreach (var line in text.Split('\n'))
            {
                var m = Regex.Match(line, @"^(MemTotal|MemAvailable):\s+(\d+) kB");
                if (!m.Success)
                    continue;
                long mb = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) / 1024;
                if (m.Groups[1].Value == "MemTotal") total = mb; else avail = mb;
            }
            return (total, avail);
        }

        /// <summary>Merges probe results: llama's list (has device names and free VRAM) wins; nvidia-smi fills in
        /// when llama is not installed yet; vulkaninfo only says a GPU exists.</summary>
        public static List<GpuInfo> Merge(List<GpuInfo> llama, List<GpuInfo> nvidia, List<GpuInfo> vulkan)
        {
            if (llama.Count > 0)
                return llama;
            if (nvidia.Count > 0)
            {
                var list = new List<GpuInfo>(nvidia);
                foreach (var v in vulkan)
                    if (v.Vendor != GpuVendor.Nvidia)
                        list.Add(v);
                return list;
            }
            return vulkan;
        }
    }
}
