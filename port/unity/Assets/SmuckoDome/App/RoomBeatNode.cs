using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;

namespace SmuckoDome.App
{
    /// <summary>
    /// The engine side of P4-S-RM-01 (net.gd:155-194, :590-600): a dedicated room started by the room manager with
    /// --room / --pass / --idle-exit / --dir-port sends a heartbeat every 2 s to 127.0.0.1:dir-port (Core RoomBeat makes
    /// the JSON), forwards its log lines, reads the manager's replies ({"op":"close"} = "Close lobby" on the status page)
    /// and quits when the manager closes it or when it has been empty for --idle-exit seconds. AppEntry ticks it from
    /// Update on a dedicated server only (net.gd:164 `if not dedicated: return`).
    /// </summary>
    public sealed class RoomBeatNode : IDisposable
    {
        readonly RoomBeat _beat;
        readonly Roster _roster;
        readonly Func<string> _modeTitle;
        readonly Action<string> _quit;
        readonly int _port;
        readonly string _version;
        UdpClient? _udp;
        bool _done;

        /// <summary>Beats sent so far (tests).</summary>
        public int Sent { get; private set; }

        /// <param name="port">this room's game port (the manager's key for it).</param>
        /// <param name="modeTitle">the loaded mode's title ("" = none: "THE YARD").</param>
        /// <param name="quit">called once with the reason line (already logged) when the room must close.</param>
        public RoomBeatNode(LaunchArgs args, int port, Roster roster, string version, Func<string> modeTitle, Action<string> quit)
        {
            _beat = new RoomBeat(args.IdleExit, args.DirPort);
            _roster = roster;
            _modeTitle = modeTitle;
            _quit = quit;
            _port = port;
            _version = version;
            if (_beat.DirPort > 0)
            {
                _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                _udp.Connect(IPAddress.Loopback, _beat.DirPort);
                _roster.Logged += ForwardLog;
            }
        }

        public bool Active => !_done && (_beat.IdleExit > 0 || _beat.DirPort > 0);

        /// <summary>net.gd:593: every log line also goes to the manager's log (without the "[HH:MM:SS] " stamp).</summary>
        void ForwardLog(string stamped)
        {
            string s = stamped.Length > 11 && stamped[0] == '[' && stamped[9] == ']' ? stamped.Substring(11) : stamped;
            Send(RoomBeat.LogBody(_port, s));
        }

        void Send(string json)
        {
            if (_udp == null)
                return;
            try
            {
                var b = Encoding.UTF8.GetBytes(json);
                _udp.Send(b, b.Length);
            }
            catch (SocketException) { }   // (manager not there right now: Godot's put_packet failed silently too)
            catch (ObjectDisposedException) { }
        }

        public void Tick(double dt)
        {
            if (_done)
                return;
            int players = _roster.Players.Count;
            switch (_beat.Tick(dt, players))
            {
                case RoomBeat.Step.Quit:
                    Finish(RoomBeat.IdleLine(_beat.IdleExit, _roster.RoomName));
                    return;
                case RoomBeat.Step.Beat:
                {
                    var names = new List<string>();
                    foreach (var kv in _roster.Players)
                        names.Add(kv.Value.Name);
                    Send(RoomBeat.Body(_port, _roster.RoomName, names, _modeTitle(), _roster.RoomPass != "", _version));
                    Sent++;
                    break;
                }
            }
            while (_udp != null && !_done)
            {
                byte[] got;
                try
                {
                    if (_udp.Available <= 0)
                        break;
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    got = _udp.Receive(ref from);
                }
                catch (SocketException) { break; }   // (ICMP port unreachable from an earlier send: ignore)
                catch (ObjectDisposedException) { break; }
                if (RoomBeat.IsClose(Encoding.UTF8.GetString(got)))
                    Finish(RoomBeat.ClosedLine);
            }
        }

        void Finish(string line)
        {
            _done = true;
            _roster.LogLine(line);
            _quit(line);
        }

        public void Dispose()
        {
            _roster.Logged -= ForwardLog;
            _udp?.Dispose();
            _udp = null;
        }
    }
}
