// Shared fakes and repo files for the bartender tests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Bartender
{
    static class Repo
    {
        public static string Root => Path.GetFullPath(Path.Combine(Golden.Dir, "..", ".."));
        public static string File(string rel) => System.IO.File.ReadAllText(Path.Combine(Root, rel));
        public static Manifest Manifest() => Core.Bartender.Manifest.Parse(File("tools/bartender/manifest.tsv"));
        public static Persona Persona() => Core.Bartender.Persona.FromJson(File("tools/bartender/persona.json"));
    }

    /// <summary>Scripted LLM: answers the action call from <see cref="Action"/> and each line call from the queue
    /// (the last entry repeats). Records every body.</summary>
    sealed class FakeLlm : ILlm
    {
        public string Action = "pour";
        public readonly Queue<string> Lines = new Queue<string>();
        public string LastLine = "{\"say\":\"Fine.\",\"mood\":\"bored\"}";
        public readonly List<string> Bodies = new List<string>();
        public Exception? Throw;
        public int DelayMs;

        public async Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct)
        {
            Bodies.Add(bodyJson);
            if (DelayMs > 0)
                await Task.Delay(DelayMs, ct);
            if (Throw != null)
                throw Throw;
            if (!stream)
                return new LlmResult("{\"action\":\"" + Action + "\"}", 0.1, 0.1);
            if (Lines.Count > 0)
                LastLine = Lines.Dequeue();
            return new LlmResult(LastLine, 0.2, 0.5);
        }
    }

    sealed class FakeTts : ITts
    {
        public bool Fail;
        public int Calls;
        public Task<TtsResult> SynthAsync(string text, CancellationToken ct)
        {
            Calls++;
            if (Fail)
                throw new InvalidOperationException("tts down");
            return Task.FromResult(new TtsResult(new byte[48000], 24000, 0.2, 0.8));
        }
    }

    sealed class FakeStt : IStt
    {
        public string Text = "whiskey sour please";
        public Task<string> TranscribeAsync(byte[] wav, CancellationToken ct) => Task.FromResult(Text);
    }

    sealed class FakeLips : ILipsync
    {
        public List<MouthCue> Cues(string wavPath, string? dialogText) => new List<MouthCue> { new MouthCue(0, 0.5, "B") };
    }

    sealed class FakeRunner : IProcessRunner
    {
        public readonly Dictionary<string, ProcResult> Results = new Dictionary<string, ProcResult>();
        public ProcResult Run(string exe, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct = default) =>
            Results.TryGetValue(Path.GetFileName(exe), out var r) ? r : new ProcResult(-1, "", "not found");
    }

    sealed class TempDir : IDisposable
    {
        public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sd-bartender-" + Guid.NewGuid().ToString("N"));
        public TempDir() { Directory.CreateDirectory(Path); }
        public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
    }
}
