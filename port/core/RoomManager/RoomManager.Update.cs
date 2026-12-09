using System.Text;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// Self-update from GitHub releases (directory.gd:339-466). At launch and every 10 minutes the manager reads
    /// api.github.com/repos/OWNER/REPO/releases/latest; when the release notes say "Content version `X`" and X is newer
    /// than the running build, it downloads the release asset for this OS (Godot: content.pck; Unity: the dedicated
    /// server build zip, <see cref="UpdateAsset"/>), checks it against GitHub's sha256 digest, saves it over --watch, and
    /// the file watch restarts the manager on it. Running lobbies keep going on the old build.
    /// </summary>
    public sealed partial class RoomManager
    {
        static readonly string[] CheckHeaders = { "User-Agent: SmuckoDome-server", "Accept: application/vnd.github+json" };
        static readonly string[] DownloadHeaders = { "User-Agent: SmuckoDome-server" };
        static readonly Regex ContentVersionRx = new Regex("Content version `([^`]+)`", RegexOptions.CultureInvariant);

        IHttpJob? _upd;
        bool _updIsPack;
        string _updRemote = "";
        string _updSha = "";

        /// <summary>True while a release check or download is in flight.</summary>
        public bool UpdateBusy => _upd != null;

        /// <summary>directory.gd:372-378 _check_update.</summary>
        void CheckUpdate()
        {
            if (_http == null)
            {
                UpdateDone("couldn't start the update check (no HTTP client)");
                return;
            }
            _updIsPack = false;
            _upd = _http.Get(GdFormat.F("https://api.github.com/repos/%s/releases/latest", UpdateRepo), CheckHeaders, 30.0);
        }

        /// <summary>directory.gd:381-384: the "Check for updates" button (now on the status page).</summary>
        public void CheckUpdateNow()
        {
            if (UpdateRepo != "" && _upd == null)
                CheckUpdate();
        }

        /// <summary>directory.gd:387-394 _update_done.</summary>
        void UpdateDone(string msg)
        {
            UpdateStatus = msg != "" ? msg : GdFormat.F("up to date (%s)", ContentVersion);
            EmitChanged();
            if (msg != "")
                Log("Update check: " + msg);
            _upd = null;
        }

        void PollUpdate()
        {
            if (_upd == null || !_upd.Done)
                return;
            var job = _upd;
            if (_updIsPack)
                OnPack(job.Result, job.Code, job.Body);
            else
                OnReleaseInfo(job.Result, job.Code, job.Body);
        }

        static string Why(int result, int code) => result == 0 ? GdFormat.F("HTTP %d", code) : GdFormat.F("network error %d", result);

        /// <summary>directory.gd:397-434 _on_release_info.</summary>
        void OnReleaseInfo(int result, int code, byte[] body)
        {
            if (result != 0 || code != 200)
            {
                UpdateDone(GdFormat.F("GitHub didn't answer (%s)", Why(result, code)));
                return;
            }
            if (!(GdJson.Parse(Encoding.UTF8.GetString(body)) is GdDict<string, object?> rel))
            {
                UpdateDone("unreadable reply from GitHub");
                return;
            }
            string tag = GdVar.Str(rel.Get("tag_name", "?"));
            var m = ContentVersionRx.Match(GdVar.Str(rel.Get("body", "")));
            if (!m.Success)
            {
                UpdateDone(GdFormat.F("latest release %s doesn't say its content version; skipping", tag));
                return;
            }
            string remote = m.Groups[1].Value;
            string mine = ContentVersion;
            if (!RoomText.IsNewer(remote, mine))
            {
                UpdateDone(remote == mine ? "" : GdFormat.F("GitHub has %s, running newer %s; keeping it", remote, mine));
                return;
            }
            string url = "";
            string sha = "";
            if (rel.Get("assets", null) is System.Collections.Generic.List<object?> assets)
            {
                foreach (var a in assets)
                {
                    if (a is GdDict<string, object?> ad && GdVar.Str(ad.Get("name", "")) == UpdateAsset)
                    {
                        url = GdVar.Str(ad.Get("browser_download_url", ""));
                        sha = GdStrings.TrimPrefix(GdVar.Str(ad.Get("digest", "")), "sha256:");
                    }
                }
            }
            if (url == "")
            {
                UpdateDone(GdFormat.F("release %s has no %s", tag, UpdateAsset));
                return;
            }
            Log(GdFormat.F("Update check: downloading server build %s (running %s)", remote, mine));
            // The build is big: no 30 s limit (that's for the release check), and stream it to disk, not RAM.
            _updIsPack = true;
            _updRemote = remote;
            _updSha = sha;
            _upd = _http!.Download(url, DownloadHeaders, WatchPath + ".download");
        }

        /// <summary>directory.gd:437-466 _on_pack.</summary>
        void OnPack(int result, int code, byte[] body)
        {
            string tmp = WatchPath + ".download";
            long size = body.Length;
            if (_files.Exists(tmp))
                size = _files.Length(tmp);
            if (result != 0 || code != 200 || size < 1024)
            {
                _files.Delete(tmp);
                UpdateDone(GdFormat.F("download failed (%s)", Why(result, code)));
                return;
            }
            if (!_files.Exists(tmp))   // (no download file: the body came in memory)
            {
                // (Godot stored the buffer; IHttpFetch.Download always writes the file, so this is only a safety net)
                UpdateDone(GdFormat.F("can't write %s", tmp));
                return;
            }
            if (_updSha != "" && _files.Sha256(tmp) != _updSha)
            {
                _files.Delete(tmp);
                UpdateDone("downloaded file doesn't match GitHub's checksum; not installing");
                return;
            }
            if (!_files.Rename(tmp, WatchPath))
            {
                _files.Delete(WatchPath);
                if (!_files.Rename(tmp, WatchPath))
                {
                    UpdateDone(GdFormat.F("can't replace %s", WatchPath));
                    return;
                }
            }
            UpdateDone(GdFormat.F("installed server build %s; restarting on it", _updRemote));
            _watchT = 0.0;   // let the file watch pick it up right away
        }
    }
}
