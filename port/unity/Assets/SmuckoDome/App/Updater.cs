using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Platform;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SmuckoDome.App
{
    /// <summary>
    /// The client's self-update (owner answer 2; P4-S-RM-04 engine side over Core UpdateCheck): at start it reads the
    /// latest GitHub release (<see cref="LatestUrl"/>; AppEntry takes --update-url=URL or --update-from=OWNER/REPO, and
    /// --no-update turns it off). When the release is newer than this build, <see cref="Available"/> turns on: the
    /// Server screen shows a pulsing symbol and a short sound plays, no text. A click downloads the client zip for this
    /// OS (HttpClient, streamed to update/ASSET.part, checked against GitHub's sha256), unpacks it to
    /// update/VERSION/ beside the game and writes the restart script (update/apply-update.sh or .bat); the symbol turns
    /// into a restart arrow, and a click on that runs the script and quits: the script waits for this process to end,
    /// copies the new build over the install folder and starts it. HttpClient rather than UnityWebRequest: it reaches a
    /// plain-http fake release server in tests without loosening the project's "no insecure HTTP" setting.
    /// </summary>
    public sealed class Updater : MonoBehaviour
    {
        public enum State { Off, Checking, UpToDate, Available, Downloading, Ready, Failed }

        public string LatestUrl = UpdateCheck.LatestUrl(UpdateCheck.DefaultRepo);
        public string Mine = "dev";
        public bool Windows = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
        public string InstallDir = ".";
        public string ExeName = "SmuckoDome.x86_64";
        /// <summary>The process the restart script waits for (this one).</summary>
        public int Pid = Process.GetCurrentProcess().Id;
        /// <summary>Runs the restart script (default: sh / cmd). Tests replace it.</summary>
        public Action<string>? Launch;
        /// <summary>Called after the script is launched (default: Application.Quit).</summary>
        public Action? QuitGame;

        public State Now { get; private set; } = State.Off;
        public string Reason { get; private set; } = "";
        public ReleaseOffer? Offer { get; private set; }
        public string ScriptPath { get; private set; } = "";
        public string NewBuild { get; private set; } = "";
        /// <summary>Times the "update available" sound played.</summary>
        public int Chimes { get; private set; }

        volatile float _progress = -1f;
        Task<string>? _task;
        Func<string, State>? _then;
        AudioSource? _audio;
        static readonly HttpClient Http = MakeHttp();

        static HttpClient MakeHttp()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            foreach (var line in UpdateCheck.Headers)
            {
                int c = line.IndexOf(':');
                h.DefaultRequestHeaders.TryAddWithoutValidation(line.Substring(0, c), line.Substring(c + 1).Trim());
            }
            return h;
        }

        public string Asset => UpdateCheck.ClientAsset(Windows);

        /// <summary>The symbol shows while there is something to do (a newer build, its download, the restart).</summary>
        public bool Available => Now == State.Available || Now == State.Downloading || Now == State.Ready;

        /// <summary>0..1 while downloading, 1 when ready to restart, -1 otherwise.</summary>
        public float Progress => Now == State.Downloading ? Mathf.Clamp01(_progress) : Now == State.Ready ? 1f : -1f;

        /// <summary>Hook the symbol into the Server screen.</summary>
        public void Attach(SmuckoDome.Game.UI.ServerScreen s)
        {
            s.UpdateAvailable = () => Available;
            s.UpdateProgress = () => Progress;
            s.UpdateClicked = Click;
        }

        /// <summary>Start the release check (once; a "dev" build never updates).</summary>
        public void Check()
        {
            if (_task != null)
                return;
            var k = Versions.Key(Mine);
            if (k[0] == 0 && k[1] == 0 && k[2] == 0)
            {
                // (no network at all for the editor or a hand-made build)
                Reason = "this build is '" + Mine + "': no updates";
                Now = State.UpToDate;
                return;
            }
            Now = State.Checking;
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            _task = Task.Run(async () =>
            {
                var r = await Http.GetAsync(LatestUrl, cts.Token).ConfigureAwait(false);
                string body = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!r.IsSuccessStatusCode)
                    throw new IOException("GitHub didn't answer (HTTP " + (int)r.StatusCode + ")");
                return body;
            });
            _then = body =>
            {
                var d = UpdateCheck.Decide(body, Mine, Asset);
                Reason = d.Reason;
                Offer = d.Offer;
                if (Offer == null)
                    return State.UpToDate;
                Debug.Log("Update check: " + Offer.Version + " is out (this is " + Mine + ")");
                Chime();
                return State.Available;
            };
        }

        /// <summary>The symbol was clicked: download, or restart into the new build.</summary>
        public void Click()
        {
            if (Now == State.Available && Offer != null)
                Download();
            else if (Now == State.Ready)
                Restart();
        }

        string UpdateDir => Path.Combine(InstallDir, "update");

        void Download()
        {
            var offer = Offer!;
            Now = State.Downloading;
            _progress = 0f;
            string dir = UpdateDir;
            string part = Path.Combine(dir, offer.Asset + ".part");
            string dest = Path.Combine(dir, offer.Version);
            _task = Task.Run(async () =>
            {
                Directory.CreateDirectory(dir);
                using (var r = await Http.GetAsync(offer.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    if (!r.IsSuccessStatusCode)
                        throw new IOException("download failed (HTTP " + (int)r.StatusCode + ")");
                    long total = r.Content.Headers.ContentLength ?? -1;
                    using (var src = await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var f = File.Create(part))
                    {
                        var buf = new byte[81920];
                        long got = 0;
                        int n;
                        while ((n = await src.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                        {
                            f.Write(buf, 0, n);
                            got += n;
                            if (total > 0)
                                _progress = 0.95f * got / total;
                        }
                    }
                }
                if (offer.Sha256 != "" && Sha256(part) != offer.Sha256)
                {
                    File.Delete(part);
                    throw new IOException("the download doesn't match GitHub's checksum; not installing");
                }
                if (Directory.Exists(dest))
                    Directory.Delete(dest, true);
                using (var z = ZipFile.OpenRead(part))
                    z.ExtractToDirectory(dest);
                File.Delete(part);
                return BuildRoot(dest);
            });
            _then = root =>
            {
                NewBuild = root;
                ScriptPath = Path.Combine(UpdateDir, Windows ? "apply-update.bat" : "apply-update.sh");
                File.WriteAllText(ScriptPath, UpdateCheck.RestartScript(Windows, Pid, root, Path.GetFullPath(InstallDir), ExeName));
                Debug.Log("Update " + offer.Version + " is ready: " + ScriptPath);
                return State.Ready;
            };
        }

        /// <summary>The unpacked build: the folder itself, or its only top-level folder.</summary>
        static string BuildRoot(string dest)
        {
            var dirs = Directory.GetDirectories(dest);
            var files = Directory.GetFiles(dest);
            var top = new List<string>();
            foreach (var d in dirs) top.Add(Path.GetFileName(d));
            foreach (var f in files) top.Add(Path.GetFileName(f));
            return UpdateCheck.Root(dest, top, dirs.Length == 1 && files.Length == 0).Replace('\\', '/');
        }

        static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        void Restart()
        {
            Debug.Log("Restarting into the update: " + ScriptPath);
            (Launch ?? DefaultLaunch)(ScriptPath);
            (QuitGame ?? Application.Quit)();
        }

        void DefaultLaunch(string script)
        {
            var psi = Windows
                ? new ProcessStartInfo("cmd.exe", "/c start \"\" /min \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true }
                : new ProcessStartInfo("/bin/sh", "\"" + script + "\"") { UseShellExecute = false };
            Process.Start(psi);
        }

        /// <summary>The "something new" sound: two short rising tones, generated (no asset).</summary>
        void Chime()
        {
            Chimes++;
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 0f;
                _audio.volume = 0.5f;
                const int rate = 44100;
                var data = new float[rate * 3 / 10];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = (float)i / rate;
                    float f = t < 0.12f ? 660f : 990f;
                    float env = Mathf.Clamp01(1f - Mathf.Abs((t < 0.12f ? t : t - 0.15f) - 0.06f) / 0.07f);
                    data[i] = t > 0.12f && t < 0.15f ? 0f : Mathf.Sin(2f * Mathf.PI * f * t) * 0.4f * env;
                }
                var clip = AudioClip.Create("update_chime", data.Length, 1, rate, false);
                clip.SetData(data, 0);
                _audio.clip = clip;
            }
            _audio.Play();
        }

        void Update()
        {
            if (_task == null || !_task.IsCompleted)
                return;
            var t = _task;
            var then = _then;
            _task = null;
            _then = null;
            bool wasDownload = Now == State.Downloading;
            if (t.IsFaulted || t.IsCanceled)
            {
                var e = t.Exception?.GetBaseException();
                Reason = e != null ? e.Message : "cancelled";
                Debug.Log("Update: " + Reason);
                // a failed download keeps the symbol: another click tries again
                Now = wasDownload ? State.Available : State.Failed;
                return;
            }
            try
            {
                Now = then!(t.Result);
            }
            catch (Exception e)
            {
                Reason = e.Message;
                Now = wasDownload ? State.Available : State.Failed;
            }
        }
    }
}
