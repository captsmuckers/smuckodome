using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Platform;
using UnityEngine;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// The first screen of a windowed game started without --server / --host / --join (scripts/ui/menu.gd, the Server
    /// screen; P4-S-RM-03): your name, the room manager's address ("host" or "host:port", default port 9960), a
    /// password, the manager's lobby list (refreshed every 5 s; JOIN / FULL per lobby, older versions greyed out),
    /// START A SERVER (asks the manager for a new lobby, then joins it), JOIN DIRECTLY (address:port is a game server)
    /// and HOST HERE (a listen server on this machine). IMGUI placeholder like ClientUi until the UI Toolkit theme
    /// (P4-S-UI-00) lands; the rules are Core ServerList, the protocol Core BrowserClient.
    /// AppEntry owns it: <see cref="JoinRequested"/> / <see cref="HostRequested"/> start the game and remove the screen.
    /// The update symbol (P4-S-RM-04) sits in the top-right corner: no text, a pulsing arrow and a sound.
    /// </summary>
    public sealed class ServerScreen : MonoBehaviour
    {
        /// <summary>(ip, port, name, password): join this game server.</summary>
        public event Action<string, int, string, string>? JoinRequested;
        /// <summary>(name, port): host a game here.</summary>
        public event Action<string, int>? HostRequested;

        public string PlayerName = "Player";
        public string AddressBox = "";
        public string PassBox = "";
        public string RoomBox = "";
        /// <summary>This game's version (BuildInfo.Version): lobbies on another version can't be joined.</summary>
        public string Version = "dev";
        /// <summary>Remember the name and address in PlayerPrefs (menu.gd:610-617 _save). Off in tests.</summary>
        public bool SaveSettings = true;

        public string Status { get; private set; } = "";
        public List<RoomInfo> Rooms { get; private set; } = new List<RoomInfo>();
        public bool Creating { get; private set; }
        public BrowserClient Browser { get; private set; } = null!;

        /// <summary>P4-S-RM-04: true while a newer client is out (the symbol shows); a click calls <see cref="UpdateClicked"/>.</summary>
        public Func<bool>? UpdateAvailable;
        /// <summary>0..1 while the new client downloads, -1 otherwise (the symbol fills up).</summary>
        public Func<float>? UpdateProgress;
        public Action? UpdateClicked;

        double _refreshT;
        Vector2 _scroll;
        GUIStyle? _big, _mid, _small, _box;

        sealed class RealClock : IClock
        {
            public double UnixNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            public long TicksMsec() => (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
            public int TimeZoneBiasMinutes() => (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes;
        }

        void Awake()
        {
            Browser = BrowserClient.Udp(new RealClock());
            Browser.RoomsListed += OnRooms;
            Browser.Created += OnCreated;
            Browser.Error += OnError;
        }

        /// <summary>Fill the boxes from PlayerPrefs (call once after AddComponent when <see cref="SaveSettings"/>).</summary>
        public void LoadSettings(string defaultName)
        {
            PlayerName = PlayerPrefs.GetString("net.name", defaultName);
            AddressBox = PlayerPrefs.GetString("net.address", "");
        }

        void Save()
        {
            if (!SaveSettings)
                return;
            PlayerPrefs.SetString("net.name", PlayerName);
            PlayerPrefs.SetString("net.address", AddressBox.Trim());
            PlayerPrefs.Save();
        }

        public void SetStatus(string s)
        {
            Status = s;
            if (s != "")
                Debug.Log("[menu] " + s);
        }

        void Update()
        {
            Browser.Tick(Time.unscaledDeltaTime);
            if (AddressBox.Trim() == "")
                return;
            _refreshT -= Time.unscaledDeltaTime;
            if (_refreshT <= 0.0 && !Browser.Busy)
                Refresh(true);
        }

        bool OpenBrowser()
        {
            string host = ServerList.HostText(AddressBox);
            int port = ServerList.PortNum(AddressBox);
            if (Browser.Address != host || Browser.Port != port || Browser.Ip == "")
                return Browser.Open(host, port);
            return true;
        }

        /// <summary>menu.gd:641-654 _refresh.</summary>
        public void Refresh(bool quiet = false)
        {
            _refreshT = ServerList.Refresh;
            if (Browser.Busy)
                return;
            if (AddressBox.Trim() == "")
            {
                SetStatus("Type the address first.");
                return;
            }
            Save();
            if (!OpenBrowser())
                return;
            if (!quiet)
                SetStatus(string.Format("Asking {0} for servers...", ServerList.HostText(AddressBox)));
            Browser.List();
        }

        /// <summary>menu.gd:657-690 _on_rooms (the content-pack update is gone: clients update from GitHub, RM-04).</summary>
        void OnRooms(List<RoomInfo> r)
        {
            Rooms = r;
            if (Status.StartsWith("Asking") || Status.StartsWith("No answer"))
                SetStatus(r.Count > 0 ? "" : "No servers yet. Start one!");
            Debug.Log(string.Format("[menu] {0} lobbies listed", r.Count));
        }

        /// <summary>menu.gd:764-772 _join_room.</summary>
        public void JoinRoom(RoomInfo room)
        {
            if (!ServerList.CanJoin(room, Version))
                return;
            string no = ServerList.JoinRefusal(room, PassBox);
            if (no != "")
            {
                SetStatus(no);
                return;
            }
            Save();
            SetStatus(string.Format("Joining {0}...", room.Name));
            JoinRequested?.Invoke(Browser.Ip, room.Port, PlayerName, PassBox);
        }

        /// <summary>menu.gd:775-790 _create.</summary>
        public void CreateRoom()
        {
            if (Browser.Busy && Browser.Pending == "create")
                return;
            if (AddressBox.Trim() == "")
            {
                SetStatus("Type the address first.");
                return;
            }
            Save();
            if (!OpenBrowser())
                return;
            string rn = ServerList.NewRoomName(RoomBox, PlayerName);
            Creating = true;
            SetStatus(string.Format("Starting server '{0}'...", rn));
            Browser.Create(rn, PassBox);
        }

        void OnCreated(int port, string name)
        {
            Creating = false;
            SetStatus(string.Format("Server '{0}' is ready. Joining...", name));
            JoinRequested?.Invoke(Browser.Ip, port, PlayerName, PassBox);
        }

        void OnError(string msg)
        {
            Creating = false;
            SetStatus(msg);
        }

        /// <summary>menu.gd:807-810 _direct: the address box names a game server, not a manager.</summary>
        public void JoinDirect()
        {
            Save();
            string ip = UdpBrowserSocket.Resolve(ServerList.HostText(AddressBox));
            if (ip == "")
            {
                SetStatus(string.Format("Can't find a server called '{0}'. Check the address (or wait a minute if it was just set up).", ServerList.HostText(AddressBox)));
                return;
            }
            JoinRequested?.Invoke(ip, ServerList.PortNum(AddressBox), PlayerName, PassBox);
        }

        /// <summary>menu.gd:813-815 _host.</summary>
        public void HostHere()
        {
            Save();
            HostRequested?.Invoke(PlayerName, ServerList.PortNum(AddressBox));
        }

        void OnDestroy() => Browser?.Dispose();

        // ------------------------------------------------------------------ drawing (IMGUI placeholder)

        void Styles()
        {
            if (_big != null)
                return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
            _big.normal.textColor = Color.white;
            _mid = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _mid.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            _small.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            _box = new GUIStyle(GUI.skin.box) { fontSize = 16 };
        }

        /// <summary>What the screen paints behind its panel (the boot scene has no camera: without it a game that was
        /// dropped back here left its last frame, HUD and all, frozen behind the panel; playtest check 2026-12-19).</summary>
        public static readonly Color Backdrop = new Color(0.12f, 0.12f, 0.12f, 1f);

        void OnGUI()
        {
            Styles();
            float w = Screen.width, h = Screen.height;
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, Backdrop, 0f, 0f);
            GUILayout.BeginArea(new Rect(w / 2 - 330, 30, 660, h - 60), _box);
            GUILayout.Label("SMUCKODOME", _big);
            Row("Name", ref PlayerName);
            Row("Server", ref AddressBox);
            Row("Password", ref PassBox);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label(ServerList.Heading(Rooms.Count), _mid);
            if (GUILayout.Button("Refresh", GUILayout.Width(100), GUILayout.Height(28)))
                Refresh();
            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(Mathf.Max(120, h - 470)));
            if (Rooms.Count == 0)
                GUILayout.Label(ServerList.Empty, _small);
            foreach (var r in Rooms)
            {
                GUILayout.BeginHorizontal(_box);
                GUILayout.BeginVertical();
                GUILayout.Label(r.Name + (r.Locked ? "   [PASSWORD]" : ""), _mid);
                GUILayout.Label(ServerList.SubLine(r, Version), _small);
                GUILayout.EndVertical();
                GUI.enabled = ServerList.CanJoin(r, Version);
                if (GUILayout.Button(ServerList.JoinLabel(r), GUILayout.Width(96), GUILayout.Height(44)))
                    JoinRoom(r);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Space(8);
            Row("New lobby", ref RoomBox);
            GUILayout.BeginHorizontal();
            GUI.enabled = !Creating;
            if (GUILayout.Button("START A SERVER", GUILayout.Height(40)))
                CreateRoom();
            GUI.enabled = true;
            if (GUILayout.Button("JOIN DIRECTLY", GUILayout.Height(40)))
                JoinDirect();
            if (GUILayout.Button("HOST HERE", GUILayout.Height(40)))
                HostHere();
            GUILayout.EndHorizontal();
            if (Status != "")
                GUILayout.Label(Status, _small);
            GUILayout.EndArea();
            UpdateSymbol(w);
        }

        void Row(string label, ref string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _small, GUILayout.Width(90));
            value = GUILayout.TextField(value, 64, GUILayout.Height(26));
            GUILayout.EndHorizontal();
        }

        /// <summary>P4-S-RM-04: a pulsing down-arrow in the corner (no words, owner answer 2); filling while downloading.</summary>
        void UpdateSymbol(float w)
        {
            if (UpdateAvailable == null || !UpdateAvailable())
                return;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            var rect = new Rect(w - 84, 14, 64, 64);
            var old = GUI.color;
            GUI.color = new Color(1f, 0.82f, 0.2f, pulse);
            float p = UpdateProgress != null ? UpdateProgress() : -1f;
            string glyph = p >= 0f ? (p >= 1f ? "↻" : "▼") : "⬇";   // ↻ ready to restart, ▼ downloading, ⬇ available
            var style = new GUIStyle(GUI.skin.button) { fontSize = 36 };
            if (GUI.Button(rect, glyph, style))
                UpdateClicked?.Invoke();
            if (p >= 0f && p < 1f)
                GUI.Box(new Rect(rect.x, rect.yMax + 2, rect.width * p, 6), GUIContent.none);
            GUI.color = old;
        }
    }
}
