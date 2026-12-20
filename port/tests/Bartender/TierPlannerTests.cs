using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class TierPlannerTests
    {
        static TierPlanner P() => new TierPlanner(Repo.Manifest());
        static HostFacts Gpu(string spec, int cores = 12, long ram = 16384) => HardwareProbe.Fake(spec, cores, ram);

        [Test]
        public void NoGpuIsPrerender()
        {
            var plan = P().Plan(Gpu(""), TierRequest.Auto, false);
            Assert.AreEqual(Rung.Prerender, plan.Rung);
            Assert.AreEqual(Tier.Prerender, plan.Tier);
            Assert.IsFalse(plan.LiveChat);
            Assert.AreEqual("cpu", plan.Backend);
            Assert.AreEqual(TierPlanner.TtsCompactId, plan.TtsModel);
            Assert.AreEqual("", plan.LlmModel);
        }

        [Test]
        public void LowRamIsOff()
        {
            Assert.AreEqual(Rung.Off, P().Plan(Gpu("", 4, 4096), TierRequest.Auto, false).Rung);
        }

        [Test]
        public void BigGpuIsFull()
        {
            var plan = P().Plan(Gpu("NVIDIA GeForce RTX 4080:16376:12000"), TierRequest.Auto, false);
            Assert.AreEqual(Rung.Full, plan.Rung);
            Assert.AreEqual(99, plan.LlmGpuLayers);
            Assert.IsTrue(plan.TtsOnGpu);
            Assert.AreEqual(TierPlanner.TtsFullId, plan.TtsModel);
            Assert.AreEqual(12000 - 1536, plan.BudgetMb);
            Assert.LessOrEqual(plan.PlannedVramMb, plan.BudgetMb);
        }

        [Test]
        public void TenGbFreeIsFullWhenPlaying()
        {
            // (limits re-measured 2026-12-20 PC take 2: full plans 4300 + 3800 MiB, so it needs ~9.6 GB free beside the game)
            Assert.AreEqual(Rung.Full, P().Plan(Gpu("RTX 3080:12288:9700"), TierRequest.Auto, false).Rung);
            // an 8 GB card beside the game: the small voice
            Assert.AreEqual(Rung.CompactGpu, P().Plan(Gpu("Radeon RX 7600:8176:8100"), TierRequest.Auto, false).Rung);
            // a little less and only the LLM fits on the GPU
            Assert.AreEqual(Rung.CompactCpuTts, P().Plan(Gpu("Radeon RX 7600:8176:7100"), TierRequest.Auto, false).Rung);
        }

        [Test]
        public void Rtx2060WhilePlayingIsPartialCompact()
        {
            // 6 GB card with the game running (~4.2 GB free): budget 2664 MiB, the LLM does not fully fit
            var plan = P().Plan(Gpu("NVIDIA GeForce RTX 2060:6144:4200"), TierRequest.Auto, false);
            Assert.AreEqual(Rung.CompactPartial, plan.Rung);
            Assert.AreEqual(Tier.Compact, plan.Tier);
            Assert.IsFalse(plan.TtsOnGpu);
            Assert.Greater(plan.LlmGpuLayers, 18);
            Assert.Less(plan.LlmGpuLayers, 36);
            Assert.LessOrEqual(plan.PlannedVramMb, plan.BudgetMb);
            Assert.AreEqual("vulkan", plan.Backend);
        }

        [Test]
        public void Rtx2060DedicatedRunsTheLlmOnTheGpu()
        {
            var plan = P().Plan(Gpu("NVIDIA GeForce RTX 2060:6144:6050"), TierRequest.Auto, true);
            Assert.AreEqual(Rung.CompactCpuTts, plan.Rung);
            Assert.AreEqual(6050 - 512, plan.BudgetMb);
            Assert.AreEqual(Rung.CompactGpu, P().Plan(Gpu("Radeon RX 7600:8176:8100"), TierRequest.Auto, true).Rung);
        }

        [Test]
        public void FewCoresSkipTheCpuTtsRungs()
        {
            // budget for the LLM alone, but too few cores to run TTS on the CPU beside it
            Assert.AreEqual(Rung.CompactCpuTts, P().Plan(Gpu("RTX 3060:12288:6000", 8), TierRequest.Auto, false).Rung);
            Assert.AreEqual(Rung.Prerender, P().Plan(Gpu("RTX 3060:12288:6000", 4), TierRequest.Auto, false).Rung);
        }

        [Test]
        public void TinyGpuIsPrerender()
        {
            Assert.AreEqual(Rung.Prerender, P().Plan(Gpu("GTX 1050:2048:1900"), TierRequest.Auto, false).Rung);
        }

        [Test]
        public void IntegratedGpuIsIgnoredInAuto()
        {
            var host = new HostFacts
            {
                CpuCores = 8, RamTotalMb = 16384,
                Gpus = new List<GpuInfo> { new GpuInfo { Name = "AMD Radeon Graphics", FreeMb = 12000, TotalMb = 16000, Integrated = true, Device = "Vulkan0" } },
            };
            Assert.AreEqual(Rung.Prerender, P().Plan(host, TierRequest.Auto, false).Rung);
            Assert.AreEqual(Rung.Full, P().Plan(host, TierRequest.Full, false).Rung);
        }

        [Test]
        public void ForcedTiers()
        {
            var p = P();
            Assert.AreEqual(Rung.Off, p.Plan(Gpu("RTX 4090:24564:22000"), TierRequest.Off, false).Rung);
            Assert.AreEqual(Rung.Prerender, p.Plan(Gpu("RTX 4090:24564:22000"), TierRequest.Prerender, false).Rung);
            Assert.AreEqual(Rung.CompactGpu, p.Plan(Gpu("RTX 4090:24564:22000"), TierRequest.Compact, false).Rung);
            // forced live tier with no GPU: everything on the CPU
            var cpu = p.Plan(Gpu(""), TierRequest.Compact, false);
            Assert.AreEqual(Rung.CpuLive, cpu.Rung);
            Assert.IsTrue(cpu.LiveChat);
            Assert.AreEqual(0, cpu.LlmGpuLayers);
            Assert.AreEqual(Rung.CpuLive, p.Plan(Gpu(""), TierRequest.Full, false).Rung);
            // forced full that does not fit still runs full, and says so
            var tight = p.Plan(Gpu("RTX 2060:6144:4200"), TierRequest.Full, false);
            Assert.AreEqual(Rung.Full, tight.Rung);
            StringAssert.Contains("does not fit", tight.Reason);
            Assert.IsTrue(tight.Forced);
        }

        [Test]
        public void AutoOnlyPicksInstalledTiers()
        {
            var installed = new List<Tier> { Tier.Prerender };
            Assert.AreEqual(Rung.Prerender, P().Plan(Gpu("RTX 4090:24564:22000"), TierRequest.Auto, false, installed).Rung);
            installed.Add(Tier.Compact);
            Assert.AreEqual(Rung.CompactGpu, P().Plan(Gpu("RTX 4090:24564:22000"), TierRequest.Auto, false, installed).Rung);
        }

        [Test]
        public void StepDownWalksTheLadder()
        {
            var p = P();
            var host = Gpu("RTX 4090:24564:22000");
            var plan = p.Plan(host, TierRequest.Auto, false);
            var seen = new List<Rung> { plan.Rung };
            while (plan.Rung != Rung.Off)
            {
                plan = p.StepDown(plan, host, false);
                seen.Add(plan.Rung);
            }
            CollectionAssert.AreEqual(new[] { Rung.Full, Rung.CompactGpu, Rung.CompactCpuTts, Rung.CompactPartial, Rung.Prerender, Rung.Off }, seen);
            Assert.AreEqual(Rung.Prerender, p.StepDown(p.Plan(Gpu(""), TierRequest.Compact, false), host, false).Rung);
        }

        [Test]
        public void StepDownSkipsRungsThatDoNotFit()
        {
            var p = P();
            var plan = p.StepDown(p.Plan(Gpu("RTX 2060:6144:4200"), TierRequest.Full, false), Gpu("RTX 2060:6144:4200"), false);
            Assert.AreEqual(Rung.CompactPartial, plan.Rung);
            StringAssert.StartsWith("step-down from Full", plan.Reason);
        }

        [Test]
        public void ParseFlag()
        {
            Assert.AreEqual(TierRequest.Auto, TierPlanner.ParseFlag(new string[0]));
            Assert.AreEqual(TierRequest.Full, TierPlanner.ParseFlag(new[] { "--port=7777", "--bartender=full" }));
            Assert.AreEqual(TierRequest.Off, TierPlanner.ParseFlag(new[] { "--bartender=full", "--bartender=OFF" }));
            Assert.AreEqual(TierRequest.Auto, TierPlanner.ParseFlag(new[] { "--bartender=huge" }));
            Assert.AreEqual(TierRequest.Prerender, TierPlanner.ParseFlag(new[] { "--bartender=prerender" }));
            Assert.AreEqual(TierRequest.Compact, TierPlanner.ParseFlag(new[] { "--bartender=compact" }));
        }

        [Test]
        public void WindowsNvidiaUsesCuda()
        {
            var plan = P().Plan(HardwareProbe.Fake("NVIDIA GeForce RTX 2060:6144:5900", 12, 16384, "windows"), TierRequest.Auto, true);
            Assert.AreEqual("cuda", plan.Backend);
            Assert.AreEqual("CUDA0", plan.Device);
        }

        /// <summary>install.sh / install.ps1 pick a tier with the same limit rows: free VRAM >= headroom + needs.</summary>
        [Test]
        public void InstallerThresholdsMatchThePlanner()
        {
            var m = Repo.Manifest();
            long fullFree = m.Limit("headroom_playing") + m.Limit("vram_llm") + m.Limit("vram_tts_full");
            long compactFree = m.Limit("headroom_playing") + m.Limit("vram_llm_min");
            Assert.AreEqual(Tier.Full, P().Plan(Gpu("RTX:16000:" + fullFree), TierRequest.Auto, false).Tier);
            Assert.AreEqual(Tier.Compact, P().Plan(Gpu("RTX:16000:" + (fullFree - 1)), TierRequest.Auto, false).Tier);
            Assert.AreEqual(Tier.Compact, P().Plan(Gpu("RTX:16000:" + compactFree), TierRequest.Auto, false).Tier);
            Assert.AreEqual(Tier.Prerender, P().Plan(Gpu("RTX:16000:" + (compactFree - 1)), TierRequest.Auto, false).Tier);
            foreach (var script in new[] { "tools/bartender/install.sh", "tools/bartender/install.ps1" })
            {
                string s = Repo.File(script);
                StringAssert.Contains("headroom_playing", s, script);
                StringAssert.Contains("vram_tts_full", s, script);
                StringAssert.Contains("vram_llm_min", s, script);
            }
        }
    }

    public class ManifestTests
    {
        [Test]
        public void EveryDownloadIsPinned()
        {
            var m = Repo.Manifest();
            Assert.Greater(m.Rows.Count, 15);
            foreach (var r in m.Rows)
            {
                StringAssert.StartsWith("https://", r.Url, r.Id);
                if (r.Kind == "src")
                {
                    Assert.IsTrue(Regex.IsMatch(r.Sha256, "^[0-9a-f]{40}$"), r.Id + " needs a full git commit");
                    continue;
                }
                Assert.IsTrue(Regex.IsMatch(r.Sha256, "^[0-9a-f]{64}$"), r.Id + " sha256");
                Assert.Greater(r.Bytes, 0, r.Id);
                if (r.Url.Contains("huggingface.co"))
                    Assert.IsTrue(Regex.IsMatch(r.Url, "/resolve/[0-9a-f]{40}/"), r.File + ": pin the Hugging Face commit");
                else
                    StringAssert.Contains("/releases/download/", r.Url, r.File);
                StringAssert.EndsWith(r.File, r.Url);
            }
        }

        [Test]
        public void EveryTierHasItsModels()
        {
            var m = Repo.Manifest();
            var planner = new TierPlanner(m);
            foreach (var rung in new[] { Rung.Full, Rung.CompactGpu, Rung.CompactPartial, Rung.Prerender, Rung.CpuLive })
            {
                var plan = planner.Layout(rung, HardwareProbe.Fake("RTX:8000:8000"), null, 0, false, "");
                foreach (var id in new[] { plan.LlmModel, plan.TtsModel, plan.SttModel })
                {
                    if (id == "")
                        continue;
                    var row = m.Model(id);
                    Assert.IsNotNull(row, id);
                    Assert.IsTrue(row!.NeededBy(plan.Tier), id + " must be downloaded for " + plan.Tier);
                }
                Assert.IsTrue(m.Model("codec")!.NeededBy(plan.Tier));
            }
            Assert.AreEqual(0, m.ModelsFor(Tier.Off).Count);
        }

        [Test]
        public void BinariesForBothOperatingSystems()
        {
            var m = Repo.Manifest();
            foreach (var os in new[] { "linux", "windows" })
            {
                foreach (var be in new[] { "cpu", "vulkan", "cuda" })
                    Assert.IsNotNull(m.Bin("llama", os, be), "llama " + os + " " + be);
                Assert.IsNotNull(m.Bin("whisper", os, "cpu"), "whisper " + os);
                Assert.IsNotNull(m.Bin("rhubarb", os, "cpu"), "rhubarb " + os);
                Assert.IsNotNull(m.Bin("llama-cudart", os, "cuda"), "cudart " + os);
            }
        }

        [Test]
        public void ParseRejectsShortRows()
        {
            Assert.Throws<System.FormatException>(() => Manifest.Parse("model\tx\tany"));
            var m = Manifest.Parse("# c\n\nlimit\ta\t5\r\n");
            Assert.AreEqual(5, m.Limit("a"));
            Assert.Throws<KeyNotFoundException>(() => m.Limit("b"));
        }
    }
}
