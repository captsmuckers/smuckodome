using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// A dedicated room's side of the room manager protocol (scripts/net.gd:165-194 + :590-600), engine-free. Every
    /// frame the room calls <see cref="Tick"/> with its player count; it says when to send a heartbeat to
    /// 127.0.0.1:--dir-port (every 2 s, the first one right away), and when the room has been empty longer than
    /// --idle-exit (then the room quits). Replies from the manager go to <see cref="Reply"/>: {"op":"close"} (the status
    /// page's "Close lobby") quits the room too. The wire text is <see cref="Body"/> / <see cref="LogBody"/>, the same JSON
    /// Godot sent (JSON.stringify: sorted keys), so the manager (port/core/RoomManager) can't tell the two apart.
    /// The engine side (sockets, the quit) is SmuckoDome.App.RoomBeatNode.
    /// </summary>
    public sealed class RoomBeat
    {
        /// <summary>net.gd:177 _beat_t = 2.0.</summary>
        public const double Every = 2.0;
        /// <summary>net.gd:23 MAX_PLAYERS.</summary>
        public const int MaxPlayers = 12;
        /// <summary>net.gd:179: the title sent while no mode is loaded.</summary>
        public const string NoModeTitle = "THE YARD";

        /// <summary>--idle-exit (seconds; 0 = never).</summary>
        public readonly double IdleExit;
        /// <summary>--dir-port (0 = no manager: no heartbeats).</summary>
        public readonly int DirPort;
        double _idle;
        double _beatT;

        public RoomBeat(double idleExit, int dirPort)
        {
            IdleExit = idleExit;
            DirPort = dirPort;
        }

        /// <summary>Seconds the room has been empty (net.gd:167 _idle).</summary>
        public double Idle => _idle;

        /// <summary>What one frame asks of the room.</summary>
        public enum Step { None, Beat, Quit }

        /// <summary>net.gd:166-178: idle exit first (a room that quits sends no more beats), then the beat timer.</summary>
        public Step Tick(double dt, int players)
        {
            if (IdleExit > 0.0)
            {
                _idle = players == 0 ? _idle + dt : 0.0;
                if (_idle > IdleExit)
                    return Step.Quit;
            }
            if (DirPort > 0)
            {
                _beatT -= dt;
                if (_beatT <= 0.0)
                {
                    _beatT = Every;
                    return Step.Beat;
                }
            }
            return Step.None;
        }

        /// <summary>net.gd:170 log line when the idle exit fires.</summary>
        public static string IdleLine(double idleExit, string roomName) =>
            GdFormat.F("Nobody here for %d s. Closing room '%s'.", (long)idleExit, roomName);

        /// <summary>net.gd:191 log line when the manager closes the room.</summary>
        public const string ClosedLine = "Closed by the server admin.";

        /// <summary>net.gd:186-187: the heartbeat JSON. <paramref name="mode"/> "" = no mode loaded ("THE YARD").</summary>
        public static string Body(int port, string name, IReadOnlyList<string> names, string mode, bool locked, string version,
            int max = MaxPlayers)
        {
            var list = new List<object?>(names.Count);
            foreach (var n in names)
                list.Add(n);
            return GdJson.Stringify(new GdDict<string, object?>
            {
                ["op"] = "beat", ["port"] = (long)port, ["name"] = name, ["players"] = (long)names.Count, ["names"] = list,
                ["max"] = (long)max, ["mode"] = mode == "" ? NoModeTitle : mode, ["locked"] = locked, ["version"] = version,
            });
        }

        /// <summary>net.gd:593: a log line for the manager's log (shown on its status page under the room's name).</summary>
        public static string LogBody(int port, string line) =>
            GdJson.Stringify(new GdDict<string, object?> { ["op"] = "log", ["port"] = (long)port, ["line"] = line });

        /// <summary>net.gd:189-193: true when this reply from the manager asks the room to close. Anything that isn't a
        /// JSON object with "op":"close" is ignored.</summary>
        public static bool IsClose(string reply) =>
            GdJson.Parse(reply) is GdDict<string, object?> d && d.TryGetValue("op", out var op) && op is string s && s == "close";

        /// <summary>The heartbeat's fields read back (for tests and tools).</summary>
        public static bool TryParse(string body, out int port, out string name, out List<string> names, out string mode, out bool locked,
            out string version, out int max)
        {
            port = 0; name = ""; names = new List<string>(); mode = ""; locked = false; version = ""; max = 0;
            if (!(GdJson.Parse(body) is GdDict<string, object?> d) || GdVar.Str(d.Get("op", "")) != "beat")
                return false;
            port = (int)GdVar.Int(d.Get("port", 0L));
            name = GdVar.Str(d.Get("name", ""));
            if (d.Get("names", null) is List<object?> l)
                foreach (var n in l)
                    names.Add(GdVar.Str(n));
            mode = GdVar.Str(d.Get("mode", ""));
            locked = d.Get("locked", false) is bool b && b;
            version = GdVar.Str(d.Get("version", ""));
            max = (int)GdVar.Int(d.Get("max", 0L));
            return true;
        }
    }
}
