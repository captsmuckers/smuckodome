using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// Probes the machine with the tools that exist on it: nvidia-smi (NVIDIA free VRAM), llama-server --list-devices
    /// (any backend's free VRAM, once llama.cpp is installed), vulkaninfo --summary (is there a GPU at all, before
    /// install). RAM from /proc/meminfo (Linux) or CIM (Windows). Every source is optional; failures become notes.
    /// </summary>
    public static class HardwareProbe
    {
        public const int ToolTimeoutMs = 15000;

        /// <param name="readFile">reads /proc/meminfo on Linux (null when missing).</param>
        public static HostFacts Probe(IProcessRunner run, string os, int cpuCores, string llamaServer, Func<string, string?> readFile)
        {
            var notes = new List<string>();
            var nv = new List<GpuInfo>();
            var r = run.Run("nvidia-smi", new[] { "--query-gpu=index,name,memory.total,memory.free", "--format=csv,noheader,nounits" }, ToolTimeoutMs);
            if (r.ExitCode == 0) nv = ProbeParse.NvidiaSmi(r.Stdout);
            else notes.Add("nvidia-smi: " + (r.ExitCode == -1 ? "not found" : "exit " + r.ExitCode));

            var ll = new List<GpuInfo>();
            if (llamaServer != "")
            {
                r = run.Run(llamaServer, new[] { "--list-devices" }, ToolTimeoutMs);
                if (r.ExitCode == 0) ll = ProbeParse.LlamaDevices(r.Stdout + "\n" + r.Stderr);
                else notes.Add("llama-server --list-devices: exit " + r.ExitCode + " " + r.Stderr.Trim());
            }

            var vk = new List<GpuInfo>();
            if (ll.Count == 0)
            {
                r = run.Run("vulkaninfo", new[] { "--summary" }, ToolTimeoutMs);
                if (r.ExitCode == 0) vk = ProbeParse.VulkanSummary(r.Stdout);
                else notes.Add("vulkaninfo: " + (r.ExitCode == -1 ? "not found" : "exit " + r.ExitCode));
            }

            long total = 0, free = 0;
            if (os == "windows")
            {
                r = run.Run("powershell", new[] { "-NoProfile", "-Command", "$o=Get-CimInstance Win32_OperatingSystem; \"$($o.TotalVisibleMemorySize) $($o.FreePhysicalMemory)\"" }, ToolTimeoutMs);
                var parts = r.Stdout.Trim().Split(' ');
                if (r.ExitCode == 0 && parts.Length == 2
                    && long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long t)
                    && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long f))
                {
                    total = t / 1024;
                    free = f / 1024;
                }
                else notes.Add("RAM: CIM query failed");
            }
            else
            {
                string? mi = readFile("/proc/meminfo");
                if (mi != null) (total, free) = ProbeParse.MemInfo(mi);
                else notes.Add("RAM: no /proc/meminfo");
            }

            return new HostFacts
            {
                Os = os, CpuCores = cpuCores, RamTotalMb = total, RamFreeMb = free,
                Gpus = ProbeParse.Merge(ll, nv, vk), Notes = notes,
            };
        }

        /// <summary>A fake host for tests and --fake-gpu: "RTX 2060:6144:4200" = name, total MiB, free MiB (NVIDIA
        /// names get CUDA0, others Vulkan0); "" = no GPU.</summary>
        public static HostFacts Fake(string spec, int cpuCores = 8, long ramMb = 16384, string os = "linux")
        {
            var gpus = new List<GpuInfo>();
            if (spec != "")
            {
                var p = spec.Split(':');
                if (p.Length != 3)
                    throw new FormatException("fake GPU spec is NAME:TOTAL_MB:FREE_MB");
                var vendor = ProbeParse.VendorFromName(p[0]);
                gpus.Add(new GpuInfo
                {
                    Name = p[0], Vendor = vendor, Source = "fake",
                    TotalMb = long.Parse(p[1], CultureInfo.InvariantCulture), FreeMb = long.Parse(p[2], CultureInfo.InvariantCulture),
                    Device = vendor == GpuVendor.Nvidia && os == "windows" ? "CUDA0" : "Vulkan0",
                });
            }
            return new HostFacts { Os = os, CpuCores = cpuCores, RamTotalMb = ramMb, RamFreeMb = ramMb / 2, Gpus = gpus };
        }
    }
}
