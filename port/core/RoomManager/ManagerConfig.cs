using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// The room manager's command line (directory.gd:3-11, :83-136 setup; server/windows/start-server.bat:33). Same flag
    /// names and defaults as the Godot `--directory`; what changed for Unity is noted per flag.
    /// </summary>
    public sealed class ManagerConfig
    {
        /// <summary>--port: the UDP port friends' games talk to (directory.gd:32, :95).</summary>
        public int Port = 9960;
        /// <summary>--rooms=A-B (or a single port): the room ports (directory.gd:96-99).</summary>
        public int PortLo = 9961;
        public int PortHi = 9979;
        /// <summary>--max-rooms, clamped to the number of room ports (directory.gd:100).</summary>
        public int MaxRooms = 19;
        /// <summary>--idle-exit: passed to every room (it quits after that many seconds empty; directory.gd:101, :293).</summary>
        public long IdleExit = 300;
        /// <summary>--log-file / --bug-file (directory.gd:87-94).</summary>
        public string LogFile = "";
        public string BugFile = "";
        /// <summary>--content: Godot: the content.pck rooms run and friends download. Unity: the dedicated server build the
        /// rooms run, as the release zip (SmuckoDomeServer-&lt;os&gt;.zip) or an unpacked folder. Nothing is downloaded by
        /// clients from here any more (clients update from GitHub Releases).</summary>
        public string Content = "";
        public bool HasContent;
        /// <summary>--content-url: reported to clients as content.url (directory.gd:128). Unity clients may use it as the
        /// place to fetch the client build instead of GitHub.</summary>
        public string ContentUrl = "";
        /// <summary>--http-port: Godot served content.pck and /version here (only with --content). Unity: /version plus the
        /// status and bug report pages that replace the server window.</summary>
        public int HttpPort = 9980;
        public bool HttpOn;
        /// <summary>--watch=FILE: exit with code 3 when FILE changes (the start script relaunches the manager on it).</summary>
        public string Watch = "";
        /// <summary>--update-from=OWNER/REPO: check that repo's latest GitHub release at launch and every 10 min.</summary>
        public string UpdateFrom = "";
        /// <summary>NEW --update-asset=NAME: the release asset to install (default <see cref="DefaultAsset"/> for this OS).
        /// Godot always took "content.pck".</summary>
        public string UpdateAsset = "";
        /// <summary>NEW --room-exe=PATH: the Unity dedicated server executable rooms run. Relative paths are looked up in
        /// the build folder of --content when there is one. Godot started rooms with its own executable.</summary>
        public string RoomExe = "";
        /// <summary>NEW --room-logs=DIR: each room writes its Unity log to DIR/room-PORT.log ("" = Unity's default place).</summary>
        public string RoomLogs = "";
        /// <summary>NEW --status=lan|local|off: who may open the status and bug pages on --http-port (default lan:
        /// loopback and private addresses, never through a reverse proxy).</summary>
        public string Status = "lan";

        /// <summary>The release asset name for a host OS ("windows" or "linux").</summary>
        public static string DefaultAsset(bool windows) => windows ? "SmuckoDomeServer-windows-x64.zip" : "SmuckoDomeServer-linux-x64.zip";

        /// <summary>The executable name inside a Unity dedicated server build (BuildScripts.LinuxServer / WindowsServer).</summary>
        public static string DefaultExe(bool windows) => windows ? "SmuckoDomeServer.exe" : "SmuckoDomeServer.x86_64";

        /// <summary>directory.gd:83-101 + :106-107 + :117-128, minus the side effects (sockets, files): those are in
        /// <see cref="RoomManager.Setup"/>. <paramref name="absPath"/> resolves relative paths (Boot.abs_path).</summary>
        public static ManagerConfig FromArgs(LaunchArgs a, bool windows, Func<string, string> absPath)
        {
            var c = new ManagerConfig();
            if (a.Has("log-file"))
                c.LogFile = absPath(a.Str("log-file"));
            c.BugFile = a.Has("bug-file") ? absPath(a.Str("bug-file")) : "";
            c.Port = (int)(a.Has("port") ? GdVar.Int(a.Str("port")) : c.Port);
            if (a.Has("rooms"))
            {
                var r = a.Str("rooms").Split('-');
                c.PortLo = (int)GdVar.Int(r[0]);
                c.PortHi = r.Length > 1 ? (int)GdVar.Int(r[1]) : c.PortLo;
            }
            c.MaxRooms = (int)Math.Min(a.Has("max-rooms") ? GdVar.Int(a.Str("max-rooms")) : c.MaxRooms, c.PortHi - c.PortLo + 1);
            c.IdleExit = a.Has("idle-exit") ? GdVar.Int(a.Str("idle-exit")) : c.IdleExit;
            c.Watch = a.Has("watch") ? absPath(a.Str("watch")) : "";
            c.UpdateFrom = a.Str("update-from");
            c.UpdateAsset = a.Has("update-asset") ? a.Str("update-asset") : DefaultAsset(windows);
            c.HasContent = a.Has("content");
            if (c.HasContent)
                c.Content = absPath(a.Str("content"));
            c.ContentUrl = a.Str("content-url");
            c.HttpPort = (int)(a.Has("http-port") ? GdVar.Int(a.Str("http-port")) : 9980);
            c.HttpOn = (c.HasContent || a.Has("http-port")) && c.HttpPort > 0;
            c.RoomExe = a.Str("room-exe");
            c.RoomLogs = a.Has("room-logs") ? absPath(a.Str("room-logs")) : "";
            c.Status = a.Has("status") ? a.Str("status") : "lan";
            return c;
        }
    }
}
