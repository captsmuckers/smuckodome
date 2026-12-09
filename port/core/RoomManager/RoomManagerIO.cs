using System.Collections.Generic;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// Room processes (directory.gd:296 OS.create_process, :473 OS.is_process_running, :481 OS.kill). The console program
    /// implements it with System.Diagnostics.Process; tests with a fake. Only pids this object started may be killed
    /// (adopted rooms have pid -1 and are never killed, as in Godot).
    /// </summary>
    public interface IRoomProcesses
    {
        /// <summary>Starts <paramref name="exe"/> with these arguments (no shell, no quoting needed). Returns the pid,
        /// or &lt;= 0 when it could not start (directory.gd:296-299).</summary>
        int Start(string exe, IReadOnlyList<string> args);

        bool IsRunning(int pid);

        /// <summary>Hard kill (Godot OS.kill: SIGKILL / TerminateProcess).</summary>
        void Kill(int pid);
    }

    /// <summary>The sender of one UDP packet (Godot PacketPeerUDP from UDPServer.take_connection): its address, and a
    /// way to answer it from the manager's port (directory.gd:175-177).</summary>
    public interface IUdpPeer
    {
        /// <summary>get_packet_ip(): "127.0.0.1", "::1", "::ffff:127.0.0.1", "10.0.0.5", ...</summary>
        string Ip { get; }

        void Send(string json);
    }

    /// <summary>The files the manager reads and writes (log, bug reports, the watched build archive, update downloads).
    /// <see cref="DiskFiles"/> is the real one.</summary>
    public interface IManagerFiles
    {
        bool Exists(string path);
        long Length(string path);
        /// <summary>FileAccess.get_modified_time: unix seconds, 0 when the file is missing.</summary>
        long ModifiedTime(string path);
        /// <summary>Appends one line + "\n" (creates the file). False when it can't be written.</summary>
        bool AppendLine(string path, string line);
        /// <summary>bug_log.gd count_lines: lines that are not blank.</summary>
        int CountLines(string path);
        /// <summary>All non-blank lines (oldest first); empty when missing.</summary>
        List<string> ReadLines(string path);
        string? ReadText(string path);
        bool WriteText(string path, string text);
        /// <summary>Rename, replacing the target (DirAccess.rename_absolute). False on failure.</summary>
        bool Rename(string from, string to);
        void Delete(string path);
        /// <summary>FileAccess.get_sha256: lowercase hex, "" when unreadable.</summary>
        string Sha256(string path);
    }

    /// <summary>One HTTP request in flight (Godot HTTPRequest). Polled from the manager's tick, like Godot delivers
    /// request_completed during the frame.</summary>
    public interface IHttpJob
    {
        bool Done { get; }
        /// <summary>0 = HTTPRequest.RESULT_SUCCESS; anything else is a network error number.</summary>
        int Result { get; }
        /// <summary>HTTP status code (0 when there was no answer).</summary>
        int Code { get; }
        /// <summary>The body for a plain GET; empty for a download to a file.</summary>
        byte[] Body { get; }
        void Cancel();
    }

    /// <summary>Starts HTTP requests (directory.gd:364-370 _new_req: 30 s timeout and 8 redirects for the release
    /// check; the download has no timeout and streams to a file).</summary>
    public interface IHttpFetch
    {
        IHttpJob Get(string url, IReadOnlyList<string> headers, double timeoutSec);
        IHttpJob Download(string url, IReadOnlyList<string> headers, string toFile);
    }

    /// <summary>Wall clock and console for the manager (Time.get_time_string_from_system, Time.get_unix_time_from_system,
    /// print / push_warning / push_error).</summary>
    public interface IManagerHost
    {
        /// <summary>"HH:MM:SS", local time.</summary>
        string TimeOfDay();
        double UnixTime();
        /// <summary>stdout (Net.log_line prints "[HH:MM:SS] line").</summary>
        void Print(string line);
        /// <summary>stderr (push_warning / push_error).</summary>
        void PrintError(string line);
    }
}
