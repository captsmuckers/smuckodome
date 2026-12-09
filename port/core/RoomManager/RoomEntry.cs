using System.Collections.Generic;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>One room the manager knows about (directory.gd:39, :191-192, :300-301): the Dictionary
    /// {name, pid, locked, players, max, mode, last_beat, started, ready, nonce, names, version, closing}.</summary>
    public sealed class RoomEntry
    {
        public string Name = "";
        /// <summary>-1 for a room adopted after a manager restart (never killed: this process did not start it).</summary>
        public int Pid;
        public bool Locked;
        public long Players;
        public long Max = 12;
        public string Mode = "";
        public double LastBeat;
        public double Started;
        public bool Ready;
        public string Nonce = "";
        /// <summary>The heartbeat's "names" as sent (directory.gd:203 keeps the raw value; normally a list of strings).</summary>
        public object? Names = new List<object?>();
        /// <summary><c>r.get("version", "")</c>: set by the first heartbeat.</summary>
        public string Version = "";
        /// <summary><c>r.get("closing", false)</c>: close_room asked it to quit (the request rides on the heartbeat reply).</summary>
        public bool Closing;
    }

    /// <summary>One line of the manager's log (directory.gd:56 logs: [time, source, line]).</summary>
    public sealed class LogEntry
    {
        public readonly string Time;
        public readonly string Source;
        public readonly string Line;

        public LogEntry(string time, string source, string line)
        {
            Time = time;
            Source = source;
            Line = line;
        }
    }
}
