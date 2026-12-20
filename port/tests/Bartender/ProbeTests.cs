using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class ProbeTests
    {
        [Test]
        public void NvidiaSmi()
        {
            var g = ProbeParse.NvidiaSmi("0, NVIDIA GeForce RTX 2060, 6144, 5871\n1, Quadro M6000, 12288, 12100\nbad line\n");
            Assert.AreEqual(2, g.Count);
            Assert.AreEqual("NVIDIA GeForce RTX 2060", g[0].Name);
            Assert.AreEqual(6144, g[0].TotalMb);
            Assert.AreEqual(5871, g[0].FreeMb);
            Assert.AreEqual(GpuVendor.Nvidia, g[1].Vendor);
            Assert.AreEqual("", g[0].Device);
        }

        [Test]
        public void LlamaListDevices()
        {
            var g = ProbeParse.LlamaDevices("ggml_vulkan: Found 2 Vulkan devices:\nAvailable devices:\n  Vulkan0: AMD Radeon RX 7600 (RADV NAVI33) (8176 MiB, 7900 MiB free)\n  Vulkan1: AMD Radeon Graphics (RADV RAPHAEL_MENDOCINO) (16000 MiB, 15000 MiB free)\n  CPU: AMD Ryzen 9 (64000 MiB, 30000 MiB free)\n");
            Assert.AreEqual(2, g.Count);
            Assert.AreEqual("Vulkan0", g[0].Device);
            Assert.AreEqual("AMD Radeon RX 7600 (RADV NAVI33)", g[0].Name);
            Assert.AreEqual(7900, g[0].FreeMb);
            Assert.IsFalse(g[0].Integrated);
            Assert.IsTrue(g[1].Integrated, "an APU's 'Radeon Graphics' shares system RAM");
            var host = new HostFacts { Gpus = g };
            Assert.AreEqual("Vulkan0", host.BestGpu()!.Device);
            Assert.AreEqual(0, ProbeParse.LlamaDevices("Available devices:\n  (none)\n").Count);
            var cuda = ProbeParse.LlamaDevices("  CUDA0: NVIDIA GeForce RTX 2060 (6143 MiB, 5200 MiB free)");
            Assert.AreEqual("CUDA0", cuda[0].Device);
            Assert.AreEqual(GpuVendor.Nvidia, cuda[0].Vendor);
        }

        [Test]
        public void ApuNamedAfterTheCpuIsNeverPickedOverTheCard()
        {
            // a Ryzen 9950X3D + RTX 5080 (llama.cpp b13002 Vulkan): the iGPU reports more "free" memory (system RAM)
            var g = ProbeParse.LlamaDevices("Available devices:\n  Vulkan0: NVIDIA GeForce RTX 5080 (16303 MiB, 14362 MiB free)\n  Vulkan1: AMD Ryzen 9 9950X3D 16-Core Processor (RADV RAPHAEL_MENDOCINO) (24113 MiB, 24079 MiB free)\n");
            Assert.AreEqual(2, g.Count);
            Assert.IsFalse(g[0].Integrated);
            Assert.IsTrue(g[1].Integrated);
            var host = new HostFacts { Gpus = g };
            Assert.AreEqual("Vulkan0", host.BestGpu()!.Device);
            Assert.AreEqual("Vulkan0", host.BestGpu(allowIntegrated: true)!.Device, "a forced tier still prefers the discrete card");
            Assert.AreEqual("Vulkan1", new HostFacts { Gpus = new List<GpuInfo> { g[1] } }.BestGpu(allowIntegrated: true)!.Device);
            Assert.IsNull(new HostFacts { Gpus = new List<GpuInfo> { g[1] } }.BestGpu());
            Assert.IsTrue(ProbeParse.LooksIntegrated("AMD Radeon 780M (RADV PHOENIX)"));
            Assert.IsTrue(ProbeParse.LooksIntegrated("AMD Radeon 890M Graphics (RADV STRIX_POINT)"));
            Assert.IsFalse(ProbeParse.LooksIntegrated("AMD Radeon RX 7900M (RADV NAVI31)"));
            Assert.IsFalse(ProbeParse.LooksIntegrated("AMD Radeon RX 7600 (RADV NAVI33)"));
            Assert.IsFalse(ProbeParse.LooksIntegrated("NVIDIA GeForce RTX 4060 Laptop GPU"));
            var plan = new TierPlanner(Repo.Manifest()).Plan(host, TierRequest.Full, false);
            Assert.AreEqual("Vulkan0", plan.Device);
        }

        [Test]
        public void VulkanSummary()
        {
            string vm = "Devices:\n========\nGPU0:\n\tapiVersion = 1.4.363\n\tvendorID = 0x10005\n\tdeviceType = PHYSICAL_DEVICE_TYPE_CPU\n\tdeviceName = llvmpipe (LLVM 23.1.5, 256 bits)\n";
            Assert.AreEqual(0, ProbeParse.VulkanSummary(vm).Count, "software rasteriser is not a GPU");
            string two = "GPU0:\n\tvendorID = 0x10de\n\tdeviceType = PHYSICAL_DEVICE_TYPE_DISCRETE_GPU\n\tdeviceName = NVIDIA GeForce RTX 2060\n"
                + "GPU1:\n\tvendorID = 0x8086\n\tdeviceType = PHYSICAL_DEVICE_TYPE_INTEGRATED_GPU\n\tdeviceName = Intel(R) UHD Graphics 630\n";
            var g = ProbeParse.VulkanSummary(two);
            Assert.AreEqual(2, g.Count);
            Assert.AreEqual(GpuVendor.Nvidia, g[0].Vendor);
            Assert.AreEqual(-1, g[0].FreeMb);
            Assert.IsTrue(g[1].Integrated);
            Assert.AreEqual(GpuVendor.Intel, g[1].Vendor);
        }

        [Test]
        public void MemInfo()
        {
            var (t, a) = ProbeParse.MemInfo("MemTotal:       23000000 kB\nMemFree:  1 kB\nMemAvailable:   17000000 kB\n");
            Assert.AreEqual(22460, t);
            Assert.AreEqual(16601, a);
        }

        [Test]
        public void ProbeUsesWhatExists()
        {
            var run = new FakeRunner();
            run.Results["nvidia-smi"] = new ProcResult(0, "0, NVIDIA GeForce RTX 2060, 6144, 5000\n", "");
            run.Results["vulkaninfo"] = new ProcResult(0, "GPU0:\n\tvendorID = 0x10de\n\tdeviceType = PHYSICAL_DEVICE_TYPE_DISCRETE_GPU\n\tdeviceName = NVIDIA GeForce RTX 2060\n", "");
            var h = HardwareProbe.Probe(run, "linux", 12, "", p => p == "/proc/meminfo" ? "MemTotal: 16777216 kB\nMemAvailable: 8388608 kB\n" : null);
            Assert.AreEqual(1, h.Gpus.Count, "the NVIDIA card is not listed twice");
            Assert.AreEqual(5000, h.Gpus[0].FreeMb);
            Assert.AreEqual(16384, h.RamTotalMb);
            // once llama.cpp is installed, its device list wins (it names the device for -dev)
            run.Results["llama-server"] = new ProcResult(0, "Available devices:\n  Vulkan0: NVIDIA GeForce RTX 2060 (6144 MiB, 4900 MiB free)\n", "");
            h = HardwareProbe.Probe(run, "linux", 12, "/x/llama-server", p => null);
            Assert.AreEqual("Vulkan0", h.Gpus[0].Device);
            Assert.AreEqual(4900, h.Gpus[0].FreeMb);
            // nothing at all: no GPU, notes say why
            h = HardwareProbe.Probe(new FakeRunner(), "linux", 4, "", p => null);
            Assert.AreEqual(0, h.Gpus.Count);
            Assert.GreaterOrEqual(h.Notes.Count, 2);
        }

        [Test]
        public void MergePrefersLlama()
        {
            var ll = new List<GpuInfo> { new GpuInfo { Name = "a", Source = "llama" } };
            var nv = new List<GpuInfo> { new GpuInfo { Name = "b", Vendor = GpuVendor.Nvidia } };
            var vk = new List<GpuInfo> { new GpuInfo { Name = "c", Vendor = GpuVendor.Amd } };
            Assert.AreEqual("a", ProbeParse.Merge(ll, nv, vk)[0].Name);
            Assert.AreEqual(2, ProbeParse.Merge(new List<GpuInfo>(), nv, vk).Count);
        }
    }
}
