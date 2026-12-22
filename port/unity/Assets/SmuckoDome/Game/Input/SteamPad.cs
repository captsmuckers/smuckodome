using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// The Steam Controller (2026) on Linux, without Steam and without waking it (2026-12-21, the owner: "I want controllers to work
    /// seamlessly"). Its Linux driver leaves it a mouse and keyboard until its menu button is held. As Steam and SDL do, this reads the
    /// controller itself: its raw reports (/dev/hidraw*, open to whoever sits at the PC by Steam's own udev rule), and every 3 s the setting
    /// that it isn't a mouse. While that's open the driver takes its own gamepad away; closed (the game ends), everything is as it was. The
    /// game gets an ordinary Gamepad. Nothing here on other systems, without the udev rule, or when Steam started the game (it brings its own).
    /// </summary>
    public sealed class SteamPad : IDisposable
    {
        public const string Product = "Steam Controller (direct)";
        const int ORdwr = 2, ONonblock = 0x800, PollIn = 1, EAgain = 11, EIntr = 4;

        [StructLayout(LayoutKind.Sequential)]
        struct PollFd { public int Fd; public short Events, Revents; }

        [DllImport("libc", SetLastError = true)] static extern int open(string path, int flags);
        [DllImport("libc", SetLastError = true)] static extern int close(int fd);
        [DllImport("libc", SetLastError = true)] static extern IntPtr read(int fd, byte[] buf, IntPtr n);
        [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, UIntPtr req, byte[] arg);
        [DllImport("libc", SetLastError = true)] static extern int poll([In, Out] PollFd[] fds, UIntPtr n, int ms);

        /// <summary>One controller (a slot of its puck, or its cable).</summary>
        sealed class Slot
        {
            public string Path = "";
            public int Fd;
            public bool Here, Fresh;
            public GamepadState State;
            public long Told;
            // (main thread)
            public Gamepad? Pad;
        }

        readonly object _lock = new object();
        readonly List<Slot> _slots = new List<Slot>();
        readonly Thread? _thread;
        volatile bool _stop;

        /// <summary>It may read controllers here: a Linux player at a screen, not started by Steam.</summary>
        static bool Wanted => Application.platform == RuntimePlatform.LinuxPlayer && !Application.isBatchMode
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamGameId")) && Array.IndexOf(Environment.GetCommandLineArgs(), "--no-steam-pad") < 0;

        static SteamPad? _one;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Wanted || _one != null)
                return;
            _one = new SteamPad();
            InputSystem.onBeforeUpdate += _one.Pump;
            Application.quitting += _one.Dispose;
        }

        SteamPad()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "steam pad" };
            _thread.Start();
        }

        public void Dispose()
        {
            if (_stop)
                return;
            _stop = true;
            _thread?.Join(500);
        }

        /// <summary>The controllers' raw devices: Valve's cable (1302) and pucks (1304, 1305); of a puck the four that are controllers.</summary>
        static IEnumerable<string> Find()
        {
            string[] all;
            try { all = Directory.GetDirectories("/sys/class/hidraw"); }
            catch (Exception) { yield break; }
            foreach (var d in all)
            {
                string u;
                try { u = File.ReadAllText(d + "/device/uevent"); }
                catch (Exception) { continue; }
                if (IsController(u))
                    yield return "/dev/" + Path.GetFileName(d);
            }
        }

        /// <summary>From a device's uevent text.</summary>
        public static bool IsController(string uevent)
        {
            string id = "", phys = "";
            foreach (var l in uevent.Split('\n'))
            {
                if (l.StartsWith("HID_ID=", StringComparison.Ordinal)) id = l.Substring(7).ToUpperInvariant();
                if (l.StartsWith("HID_PHYS=", StringComparison.Ordinal)) phys = l.Trim();
            }
            if (id.IndexOf(":000028DE:", StringComparison.Ordinal) < 0)
                return false;
            if (id.EndsWith(":00001302", StringComparison.Ordinal))
                return true;
            if (!id.EndsWith(":00001304", StringComparison.Ordinal) && !id.EndsWith(":00001305", StringComparison.Ordinal))
                return false;
            char n = phys.Length > 0 ? phys[phys.Length - 1] : ' ';
            return n >= '2' && n <= '5' && phys.EndsWith("/input" + n, StringComparison.Ordinal);
        }

        /// <summary>A report as the game's gamepad; false: it isn't a controller state. (Bits and places: Linux hid-steam, SDL's driver.)</summary>
        public static bool Parse(byte[] d, int n, out GamepadState s)
        {
            s = default;
            if (n < 18 || d[0] != 0x42 && d[0] != 0x45)
                return false;
            uint b = BitConverter.ToUInt32(d, 2);
            void On(uint bit, GamepadButton g, ref GamepadState st)
            {
                if ((b & bit) != 0)
                    st = st.WithButton(g);
            }
            On(0x1, GamepadButton.South, ref s);
            On(0x2, GamepadButton.East, ref s);
            On(0x4, GamepadButton.West, ref s);
            On(0x8, GamepadButton.North, ref s);
            On(0x20, GamepadButton.RightStick, ref s);
            On(0x40, GamepadButton.Start, ref s);
            On(0x200, GamepadButton.RightShoulder, ref s);
            On(0x400, GamepadButton.DpadDown, ref s);
            On(0x800, GamepadButton.DpadRight, ref s);
            On(0x1000, GamepadButton.DpadLeft, ref s);
            On(0x2000, GamepadButton.DpadUp, ref s);
            On(0x4000, GamepadButton.Select, ref s);
            On(0x8000, GamepadButton.LeftStick, ref s);
            On(0x80000, GamepadButton.LeftShoulder, ref s);
            float A(int at) => Mathf.Clamp(BitConverter.ToInt16(d, at) / 32767f, -1f, 1f);
            s.leftTrigger = Mathf.Clamp01(BitConverter.ToInt16(d, 6) / 32767f);
            s.rightTrigger = Mathf.Clamp01(BitConverter.ToInt16(d, 8) / 32767f);
            s.leftStick = new Vector2(A(10), A(12));
            s.rightStick = new Vector2(A(14), A(16));
            return true;
        }

        /// <summary>"You're not a mouse": setting 9 (lizard mode) off, as a feature report.</summary>
        static bool Tell(int fd)
        {
            var m = new byte[64];
            m[0] = 1;
            m[1] = 0x87;
            m[2] = 3;
            m[3] = 9;
            return ioctl(fd, (UIntPtr)((3u << 30) | (64u << 16) | (0x48u << 8) | 6u), m) >= 0;
        }

        void Run()
        {
            var buf = new byte[128];
            long look = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var gone = new List<Slot>();
            try
            {
                while (!_stop)
                {
                    long now = clock.ElapsedMilliseconds;
                    if (now >= look)
                    {
                        look = now + 2000;
                        foreach (var p in Find())
                        {
                            bool have;
                            lock (_lock) have = _slots.Exists(x => x.Path == p && x.Fd >= 0);
                            if (have)
                                continue;
                            int fd = open(p, ORdwr | ONonblock);
                            if (fd >= 0)
                                lock (_lock) _slots.Add(new Slot { Path = p, Fd = fd, Told = -100000 });
                        }
                    }
                    Slot[] on;
                    lock (_lock) on = _slots.FindAll(x => x.Fd >= 0).ToArray();
                    if (on.Length == 0)
                    {
                        Thread.Sleep(200);
                        continue;
                    }
                    var f = new PollFd[on.Length];
                    for (int i = 0; i < on.Length; i++)
                        f[i] = new PollFd { Fd = on[i].Fd, Events = PollIn };
                    if (poll(f, (UIntPtr)f.Length, 200) < 0 && Marshal.GetLastWin32Error() != EIntr)
                        Thread.Sleep(50);
                    for (int i = 0; i < on.Length; i++)
                    {
                        var s = on[i];
                        if (f[i].Revents == 0)
                            continue;
                        while (true)
                        {
                            int n = (int)read(s.Fd, buf, (IntPtr)buf.Length);
                            if (n <= 0)
                            {
                                if (n < 0 && Marshal.GetLastWin32Error() is EAgain or EIntr)
                                    break;
                                gone.Add(s);   // (unplugged)
                                break;
                            }
                            if (Parse(buf, n, out var st))
                                lock (_lock)
                                {
                                    s.State = st;
                                    s.Here = s.Fresh = true;
                                }
                            else if (buf[0] == 0x79 && n > 1 && buf[1] == 1)   // (switched off, or out of reach)
                                lock (_lock) s.Here = false;
                        }
                        if (s.Here && now - s.Told > 3000)
                        {
                            s.Told = now;
                            Tell(s.Fd);
                        }
                    }
                    foreach (var s in gone)
                    {
                        close(s.Fd);
                        lock (_lock)
                        {
                            s.Fd = -1;
                            s.Here = false;
                        }
                    }
                    gone.Clear();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Controller: reading the Steam Controller stopped: " + e.Message);
            }
            lock (_lock)
                foreach (var s in _slots)
                    if (s.Fd >= 0)
                    {
                        close(s.Fd);
                        s.Fd = -1;
                        s.Here = false;
                    }
        }

        /// <summary>Main thread, before each input update: what they say now.</summary>
        void Pump()
        {
            lock (_lock)
                for (int i = _slots.Count - 1; i >= 0; i--)
                {
                    var s = _slots[i];
                    if (s.Here && s.Pad == null)
                        s.Pad = (Gamepad)InputSystem.AddDevice(new InputDeviceDescription { interfaceName = "SDL", deviceClass = "Gamepad", manufacturer = "Valve Software", product = Product });
                    if (s.Pad != null && s.Here && s.Fresh)
                    {
                        s.Fresh = false;
                        InputSystem.QueueStateEvent(s.Pad, s.State);
                    }
                    if (s.Pad != null && !s.Here)
                    {
                        InputSystem.RemoveDevice(s.Pad);
                        s.Pad = null;
                    }
                    if (s.Fd < 0 && s.Pad == null)
                        _slots.RemoveAt(i);
                }
        }
    }
}
