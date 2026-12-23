using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>llama-server's OpenAI-compatible chat endpoint (streamed SSE for the line call, so TTFT is measured).</summary>
    public sealed class LlamaHttp : ILlm, ITokens
    {
        readonly HttpClient _http;
        readonly string _url;

        public LlamaHttp(HttpClient http, string baseUrl)
        {
            _http = http;
            _url = baseUrl.TrimEnd('/') + "/v1/chat/completions";
            _tokenize = baseUrl.TrimEnd('/') + "/tokenize";
        }

        readonly string _tokenize;

        public async Task<HashSet<string>> SingleAsync(IReadOnlyList<string> texts, CancellationToken ct)
        {
            // (a line each: a word after a line break is cut as it is at the start of her answer)
            string body = Json.Write(new GdDict<string, object?> { ["content"] = string.Join("\n", texts), ["with_pieces"] = true });
            using var c = new StringContent(body, Encoding.UTF8, "application/json");
            using var res = await _http.PostAsync(_tokenize, c, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            var one = new HashSet<string>();
            if (Json.Path(GdJson.Parse(await res.Content.ReadAsStringAsync().ConfigureAwait(false)), "tokens") is List<object?> l)
                foreach (var t in l)
                    if (Json.Path(t, "piece") is string p)
                        one.Add(p);
            one.IntersectWith(texts);
            return one;
        }

        public async Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            using var req = new HttpRequestMessage(HttpMethod.Post, _url) { Content = new StringContent(bodyJson, Encoding.UTF8, "application/json") };
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            if (!stream)
            {
                string txt = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                string content = Json.Path(GdJson.Parse(txt), "choices", 0, "message", "content") as string ?? "";
                double t = sw.Elapsed.TotalSeconds;
                return new LlmResult(content, t, t);
            }
            double ttft = -1;
            var sb = new StringBuilder();
            using (var s = await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var r = new StreamReader(s, Encoding.UTF8))
            {
                string? line;
                while ((line = await r.ReadLineAsync().ConfigureAwait(false)) != null)
                {
                    ct.ThrowIfCancellationRequested();
                    if (!line.StartsWith("data: ", StringComparison.Ordinal))
                        continue;
                    string data = line.Substring(6);
                    if (data == "[DONE]")
                        break;
                    if (Json.Path(GdJson.Parse(data), "choices", 0, "delta", "content") is string delta && delta != "")
                    {
                        if (ttft < 0)
                            ttft = sw.Elapsed.TotalSeconds;
                        sb.Append(delta);
                    }
                }
            }
            double total = sw.Elapsed.TotalSeconds;
            return new LlmResult(sb.ToString(), ttft < 0 ? total : ttft, total);
        }
    }

    /// <summary>Synthesised audio: 16-bit mono PCM and how long it took.</summary>
    public sealed record TtsResult(byte[] Pcm16, int SampleRate, double FirstAudioS, double TotalS)
    {
        public double AudioS => Pcm16.Length / 2.0 / SampleRate;
    }

    /// <summary>qwentts.cpp tts-server. The clone voice is registered from the pre-built speaker embedding (.spk, plus
    /// the .rvq codes the endpoint requires) with NO ref_text: speaker embedding only; with a transcript the voice goes flat.</summary>
    public sealed class QwenTtsHttp
    {
        public const string VoiceName = "lilith";
        public const int SampleRate = 24000;
        readonly HttpClient _http;
        readonly string _base;

        public QwenTtsHttp(HttpClient http, string baseUrl)
        {
            _http = http;
            _base = baseUrl.TrimEnd('/');
        }

        /// <summary>The registration body (never carries ref_text).</summary>
        public static string VoiceBody(byte[] spk, byte[] rvq) => Json.Write(new GdDict<string, object?>
        {
            ["name"] = VoiceName, ["spk_b64"] = Convert.ToBase64String(spk), ["rvq_b64"] = Convert.ToBase64String(rvq),
        });

        public async Task RegisterAsync(byte[] spk, byte[] rvq, CancellationToken ct)
        {
            using var c = new StringContent(VoiceBody(spk, rvq), Encoding.UTF8, "application/json");
            using var res = await _http.PostAsync(_base + "/v1/audio/voices", c, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
                throw new InvalidOperationException("tts voice registration failed: " + (int)res.StatusCode + " " + await res.Content.ReadAsStringAsync().ConfigureAwait(false));
        }

        /// <summary>Codec frames per second of audio (Qwen3-TTS-Tokenizer-12Hz: 12.5).</summary>
        public const double FramesPerSecond = 12.5;

        /// <summary>A frame cap for a line: twice its expected length (~0.4 s a word + 1 s) plus 2 s. Very short lines
        /// sometimes ramble on until the engine's 2048-frame default; the cap stops that.</summary>
        public static int MaxFrames(string text)
        {
            int words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return (int)Math.Ceiling(((1 + 0.4 * words) * 2 + 2) * FramesPerSecond);
        }

        /// <summary>Streams s16le PCM. <paramref name="voice"/> "" = the model's default voice (no clone installed).</summary>
        public async Task<TtsResult> SynthAsync(string text, string voice, CancellationToken ct, int seed = -1)
        {
            var body = new GdDict<string, object?>
            {
                ["input"] = text, ["response_format"] = "pcm", ["language"] = "English", ["max_new_tokens"] = (long)MaxFrames(text),
            };
            if (voice != "") body["voice"] = voice;
            if (seed >= 0) body["seed"] = (long)seed;
            var sw = Stopwatch.StartNew();
            using var req = new HttpRequestMessage(HttpMethod.Post, _base + "/v1/audio/speech") { Content = new StringContent(Json.Write(body), Encoding.UTF8, "application/json") };
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            double first = -1;
            var ms = new MemoryStream();
            using (var s = await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
            {
                var buf = new byte[4800];
                int n;
                while ((n = await s.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
                {
                    if (first < 0)
                        first = sw.Elapsed.TotalSeconds;
                    ms.Write(buf, 0, n);
                }
            }
            byte[] pcm = ms.ToArray();
            if (pcm.Length % 2 == 1)
                Array.Resize(ref pcm, pcm.Length - 1);
            double total = sw.Elapsed.TotalSeconds;
            return new TtsResult(pcm, SampleRate, first < 0 ? total : first, total);
        }
    }

    /// <summary>whisper.cpp whisper-server /inference (CPU). Input: any 16-bit mono/stereo WAV; it is resampled to
    /// 16 kHz mono here because the server only reads 16 kHz WAV without ffmpeg.</summary>
    public sealed class WhisperHttp
    {
        readonly HttpClient _http;
        readonly string _base;

        public WhisperHttp(HttpClient http, string baseUrl)
        {
            _http = http;
            _base = baseUrl.TrimEnd('/');
        }

        public async Task<string> TranscribeAsync(byte[] wav, CancellationToken ct)
        {
            var (pcm, rate, ch) = Wav.Read(wav);
            byte[] w16 = Wav.Write(Wav.ToMono16k(pcm, rate, ch), 16000);
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(w16);
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/wav");
            form.Add(file, "file", "in.wav");
            form.Add(new StringContent("json"), "response_format");
            form.Add(new StringContent("0.0"), "temperature");
            using var res = await _http.PostAsync(_base + "/inference", form, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            string txt = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            string text = Json.Path(GdJson.Parse(txt), "text") as string ?? "";
            return text.Replace("\n", " ").Trim();
        }
    }

    /// <summary>One Rhubarb mouth cue (shapes A-H, X; rhubarb_to_arkit.json maps them to blend shapes).</summary>
    public sealed record MouthCue(double Start, double End, string Value);

    /// <summary>Rhubarb Lip Sync (MIT; bundles PocketSphinx, BSD). Phonetic mode for live lines (~1.5 s), dialog-text
    /// mode (PocketSphinx with the line as a hint) for pre-rendered lines.</summary>
    public sealed class Rhubarb
    {
        readonly IProcessRunner _run;
        readonly string _exe;

        public Rhubarb(IProcessRunner run, string exe)
        {
            _run = run;
            _exe = exe;
        }

        public static List<string> Args(string wavPath, string? dialogPath)
        {
            var a = new List<string> { "-q", "-f", "json", "--extendedShapes", "GHX" };
            if (dialogPath != null) { a.Add("-d"); a.Add(dialogPath); }
            else { a.Add("-r"); a.Add("phonetic"); }
            a.Add(wavPath);
            return a;
        }

        /// <summary>The cues for a wav (<paramref name="text"/>: dialog-text mode). <paramref name="ct"/> kills rhubarb and throws
        /// OperationCanceledException; the dialog file (&lt;wav&gt;.txt) is always deleted (2026-12-20 PC take 5: a quit during
        /// the pre-render's lip sync hung the client and left a .wav.txt behind).</summary>
        public List<MouthCue> Cues(string wavPath, string? text, int timeoutMs, CancellationToken ct = default)
        {
            string? dlg = null;
            try
            {
                ct.ThrowIfCancellationRequested();
                if (text != null)
                {
                    dlg = wavPath + ".txt";
                    File.WriteAllText(dlg, text);
                }
                var r = _run.Run(_exe, Args(wavPath, dlg), timeoutMs, ct);
                ct.ThrowIfCancellationRequested();
                if (r.ExitCode != 0)
                    throw new InvalidOperationException("rhubarb failed (" + r.ExitCode + "): " + r.Stderr);
                return ParseCues(r.Stdout);
            }
            finally
            {
                try
                {
                    if (dlg != null && File.Exists(dlg))
                        File.Delete(dlg);
                }
                catch (IOException) { }
            }
        }

        public static List<MouthCue> ParseCues(string json)
        {
            var list = new List<MouthCue>();
            if (Json.Path(GdJson.Parse(json), "mouthCues") is List<object?> cues)
                foreach (var c in cues)
                    if (c is GdDict<string, object?> d)
                        list.Add(new MouthCue(GdVar.Float(d.Get("start", 0.0)), GdVar.Float(d.Get("end", 0.0)), d.Get("value", "X") as string ?? "X"));
            return list;
        }

        public static string CuesJson(List<MouthCue> cues)
        {
            var l = new List<object?>();
            foreach (var c in cues)
                l.Add(new GdDict<string, object?> { ["start"] = c.Start, ["end"] = c.End, ["value"] = c.Value });
            return Json.Write(new GdDict<string, object?> { ["mouthCues"] = l });
        }
    }
}
