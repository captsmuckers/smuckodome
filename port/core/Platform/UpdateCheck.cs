using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Platform
{
    /// <summary>A newer client release to install.</summary>
    public sealed class ReleaseOffer
    {
        /// <summary>The release's version ("Content version `X`" in its notes, else the tag without "v").</summary>
        public string Version = "";
        public string Tag = "";
        public string Asset = "";
        public string Url = "";
        /// <summary>GitHub's sha256 digest of the asset, lowercase hex ("" when the release has none).</summary>
        public string Sha256 = "";
    }

    /// <summary>
    /// The game's own update check (owner answer 2, port/PHASE2.md "Owner answers"; P4-S-RM-04), engine-free: at start
    /// the client reads the latest GitHub release, the same way the room manager does (RoomManager.Update.cs,
    /// directory.gd:397-434); if its build is older it shows a symbol and plays a sound (no text), and on a click
    /// downloads the client zip for its OS, checks the digest, unpacks it beside the game and replaces itself on
    /// restart through a small script (<see cref="RestartScript"/>). A "dev" build (the editor, a hand-made build)
    /// never updates. The engine side (HTTP, files, the symbol) is SmuckoDome.App.Updater.
    /// </summary>
    public static class UpdateCheck
    {
        public const string DefaultRepo = "captsmuckers/smuckodome";
        public static readonly string[] Headers = { "User-Agent: SmuckoDome-client", "Accept: application/vnd.github+json" };
        static readonly Regex ContentVersionRx = new Regex("Content version `([^`]+)`", RegexOptions.CultureInvariant);

        public static string LatestUrl(string repo) => "https://api.github.com/repos/" + repo + "/releases/latest";

        /// <summary>The client zip of a release (BuildScripts writes these; the room manager's are SmuckoDomeServer-*).</summary>
        public static string ClientAsset(bool windows) => windows ? "SmuckoDome-windows-x64.zip" : "SmuckoDome-linux-x64.zip";

        /// <summary>The result of reading one release: an offer, or why there is none (<see cref="Reason"/>).</summary>
        public sealed class Decision
        {
            public ReleaseOffer? Offer;
            public string Reason = "";
        }

        /// <summary>The release JSON (api.github.com .../releases/latest) against this build's version.</summary>
        public static Decision Decide(string releaseJson, string mine, string asset)
        {
            var d = new Decision();
            if (Versions.Key(mine)[0] == 0 && Versions.Key(mine)[1] == 0 && Versions.Key(mine)[2] == 0)
            {
                d.Reason = GdFormat.F("this build is '%s': no updates", mine);
                return d;
            }
            if (!(GdJson.Parse(releaseJson) is GdDict<string, object?> rel))
            {
                d.Reason = "unreadable reply from GitHub";
                return d;
            }
            string tag = GdVar.Str(rel.Get("tag_name", ""));
            var m = ContentVersionRx.Match(GdVar.Str(rel.Get("body", "")));
            string remote = m.Success ? m.Groups[1].Value : GdStrings.TrimPrefix(tag, "v");
            if (!Versions.IsNewer(remote, mine))
            {
                d.Reason = remote == mine ? GdFormat.F("up to date (%s)", mine) : GdFormat.F("GitHub has %s, this is %s; keeping it", remote, mine);
                return d;
            }
            if (rel.Get("assets", null) is List<object?> assets)
                foreach (var a in assets)
                    if (a is GdDict<string, object?> ad && GdVar.Str(ad.Get("name", "")) == asset)
                    {
                        d.Offer = new ReleaseOffer
                        {
                            Version = remote, Tag = tag, Asset = asset, Url = GdVar.Str(ad.Get("browser_download_url", "")),
                            Sha256 = GdStrings.TrimPrefix(GdVar.Str(ad.Get("digest", "")), "sha256:").ToLowerInvariant(),
                        };
                        if (d.Offer.Url == "")
                        {
                            d.Offer = null;
                            break;
                        }
                        return d;
                    }
            d.Reason = GdFormat.F("release %s has no %s", tag == "" ? remote : tag, asset);
            return d;
        }

        /// <summary>Where the new build sits inside an unpacked zip: the zip's root, or its only top-level folder
        /// (BuildInstaller.SingleFolder's rule). <paramref name="topEntries"/> = the names directly at the zip root.</summary>
        public static string Root(string unpacked, IReadOnlyList<string> topEntries, bool onlyEntryIsFolder) =>
            topEntries.Count == 1 && onlyEntryIsFolder ? unpacked.TrimEnd('/', '\\') + "/" + topEntries[0] : unpacked;

        static string Sh(string s) => "'" + s.Replace("'", "'\\''") + "'";

        /// <summary>
        /// The restart script (written beside the game, run when the player clicks the symbol again, after which the game
        /// quits): wait for process <paramref name="pid"/> to end, copy the new build over the install folder, remove the
        /// unpacked copy, start the game again. Linux: sh; Windows: a .bat.
        /// </summary>
        public static string RestartScript(bool windows, int pid, string newBuild, string installDir, string exe)
        {
            var sb = new StringBuilder();
            if (windows)
            {
                string src = newBuild.Replace('/', '\\'), dst = installDir.Replace('/', '\\');
                sb.Append("@echo off\r\n");
                sb.Append("rem SmuckoDome update: wait for the game to close, copy the new files over it, start it again.\r\n");
                sb.Append(":wait\r\n");
                sb.Append(GdFormat.F("tasklist /FI \"PID eq %d\" 2>NUL | find \"%d\" >NUL && (timeout /t 1 /nobreak >NUL & goto wait)\r\n", (long)pid, (long)pid));
                sb.Append(GdFormat.F("xcopy /E /Y /Q /I \"%s\\*\" \"%s\\\" >NUL\r\n", src, dst));
                sb.Append(GdFormat.F("rmdir /S /Q \"%s\"\r\n", src));
                sb.Append(GdFormat.F("start \"\" /D \"%s\" \"%s\\%s\"\r\n", dst, dst, exe));
                return sb.ToString();
            }
            sb.Append("#!/bin/sh\n");
            sb.Append("# SmuckoDome update: wait for the game to close, copy the new files over it, start it again.\n");
            sb.Append(GdFormat.F("PID=%d\nSRC=%s\nDST=%s\nEXE=%s\n", (long)pid, Sh(newBuild), Sh(installDir), Sh(exe)));
            sb.Append("while kill -0 \"$PID\" 2>/dev/null; do sleep 0.2; done\n");
            sb.Append("cp -Rf \"$SRC\"/. \"$DST\"/ || exit 1\n");
            sb.Append("chmod +x \"$DST/$EXE\"\n");
            sb.Append("rm -rf \"$SRC\"\n");
            sb.Append("cd \"$DST\" && exec \"./$EXE\" \"$@\"\n");
            return sb.ToString();
        }
    }
}
