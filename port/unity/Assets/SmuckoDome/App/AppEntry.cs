using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Net;
using UnityEngine;

namespace SmuckoDome.App
{
    /// <summary>
    /// The process entry (scripts/main.gd + scripts/boot.gd): reads the command line (Core LaunchArgs: --server /
    /// --host / --join=ADDR[:PORT] / --port= / --mode= / --name= / --bot / --short / --fake-lag=a,b,c /
    /// --quit-after=S), sets the invariant culture, creates the FishNet NetworkManager (NetNode), the Roster and the
    /// GameSession, and starts hosting or joining. A dedicated server build (Unity Dedicated Server platform) or
    /// -batchmode runs without a window. Lives on a GameObject in Assets/SmuckoDome/Scenes/Boot.unity (the only scene;
    /// everything else is built in code). Phase 2 step 6.
    /// TODO-L2: the menu / first screen (a client with no --join), the local camera + InputSampler for a human client,
    /// --lab, --room / --directory (phase 3).
    /// </summary>
    public sealed class AppEntry : MonoBehaviour
    {
        public LaunchArgs Args { get; private set; } = new LaunchArgs();
        public NetNode? Node { get; private set; }
        public Roster? Roster { get; private set; }
        public GameSession? Session { get; private set; }
        UdpFakeLagProxy? _lag;
        RoomBeatNode? _room;
        readonly ModeRegistry _modes = new ModeRegistry();
        double _quitAt = -1;
        bool _quitting;

        void Awake()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Application.runInBackground = true;
            SmuckoDome.Core.Kart.KartRace.Hidden = SmuckoDome.Core.Kart.KartRace.NotReady;   // (tracks still being built: not offered)
            SmuckoDome.Game.Bugs.BugLog.Install();   // (net.gd _ready: BugLog.install, the last lines for bug reports)
            Args = LaunchArgs.Parse(LaunchArgs.UserArgs(Environment.GetCommandLineArgs()));
            double qa = Args.Float("quit-after", 0);
            if (qa > 0)
                _quitAt = Time.realtimeSinceStartupAsDouble + qa;
            bool headless = Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (headless)
                Application.targetFrameRate = 60;   // (a headless player would spin; FishNet ticks at 60 Hz anyway)
            if (Windowed)
                SmuckoDome.Game.UI.UserSettings.UsePlayerPrefs();   // (settings.cfg: the player's bindings, video, camera; before any input map)
            if (_left)
                ShowServerScreen();   // (main.gd leave: the scene again, at the server list, whatever the command line said)
            else if (Args.Server || Args.Host)
                StartServer(dedicated: Args.Server);
            else if (Args.Join)
                StartClient();
            else if (headless)
            {
                Debug.Log("SmuckoDome: nothing to do headless (give --server, --host or --join=ADDR); quitting");
                Quit(0);
            }
            else
                ShowServerScreen();
        }

        /// <summary>P4-S-RM-03: a windowed game with nothing to do opens the Server screen (menu.gd).</summary>
        public SmuckoDome.Game.UI.ServerScreen? Menu { get; private set; }

        public SmuckoDome.Game.UI.ServerScreen ShowServerScreen(bool saveSettings = true)
        {
            var scr = gameObject.AddComponent<SmuckoDome.Game.UI.ServerScreen>();
            scr.Version = BuildInfo.Version;
            scr.SaveSettings = saveSettings;
            if (saveSettings)
                scr.LoadSettings(Args.Name);
            if (Args.Has("address"))
                scr.AddressBox = Args.Str("address");   // (--address=HOST[:PORT] pre-fills the Server box)
            if (_lastError != "")
            {
                scr.SetStatus(_lastError);   // (menu.gd: Net.last_error under the buttons)
                _lastError = "";
            }
            scr.JoinRequested += (ip, port, name, pass) =>
            {
                Destroy(scr);
                Menu = null;
                StartClient(ip, port, name, pass);
            };
            scr.HostRequested += (name, port) =>
            {
                Destroy(scr);
                Menu = null;
                StartServer(dedicated: false, port: port, name: name);
            };
            Menu = scr;
            if (!Args.Has("no-update"))
                StartUpdater().Attach(scr);
            return scr;
        }

        /// <summary>P4-S-RM-04: the client's update check (--update-url=URL / --update-from=OWNER/REPO; --no-update = off).</summary>
        public Updater? Updates { get; private set; }

        Updater StartUpdater()
        {
            if (Updates != null)
                return Updates;
            var u = gameObject.AddComponent<Updater>();
            u.Mine = BuildInfo.Version;
            u.InstallDir = BuildInfo.InstallDir;
            u.ExeName = u.Windows ? "SmuckoDome.exe" : "SmuckoDome.x86_64";
            if (Args.Has("update-url"))
                u.LatestUrl = Args.Str("update-url");
            else if (Args.Has("update-from"))
                u.LatestUrl = SmuckoDome.Core.Platform.UpdateCheck.LatestUrl(Args.Str("update-from"));
            u.QuitGame = QuitNow;
            u.Check();
            Updates = u;
            return u;
        }

        static void RegisterAll(INetFacade f)
        {
            Roster.RegisterMessages(f);
            GameSession.RegisterMessages(f);
        }

        /// <summary>(tests) other peers live in this process.</summary>
        public bool AllowMultiple;
        public const string PortTaken = "Another game is already running on this PC, so friends can't join this one. Close it and host again.";

        void StartServer(bool dedicated, int port = 0, string? name = null)
        {
            if (port <= 0)
                port = Args.Port;
            var node = NetNode.Server("srv", (ushort)port, dedicated, AllowMultiple);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name ?? Args.Name, Version = BuildInfo.Version, RoomName = Args.Room, RoomPass = Args.Pass, LocalLook = MyLook(),
                AllowBots = Args.Has("bots-join") || Args.Has("quit-after") || Args.Has("lab") || Args.Has("casino-smoke") };   // (--bot clients: every tool that starts them gives the server one of these)
            r.StartServer(dedicated, src => node.Facade.AudienceSource = src);
            var s = MakeSession(node, r);
            s.Bugs.ServerPort = port;
            if (dedicated && Args.DirPort > 0)
                s.Bugs.ForwardPort = Args.DirPort;   // (bugs.gd:449: a room the manager started forwards its reports there)
            if (!node.StartServer((ushort)port))
            {
                Debug.LogError("SmuckoDome: could not listen on port " + port);
                if (dedicated)
                    Quit(1);
                else
                    _dropped = PortTaken;   // (back to the Server screen with it: nobody could join, and the host wouldn't know)
                return;
            }
            string mode = Args.StartMode;
            if (!_modes.Has(mode))
            {
                r.LogLine("no mode \"" + mode + "\" in this build yet; starting the lobby");
                mode = "lobby";
            }
            s.RequestMode(mode);
            r.LogLine(GdFormat.F("Server listening on port %d%s", (long)port, Args.Short ? " (short rounds)" : ""));
            if (dedicated)
            {
                // P4-S-RM-01: heartbeats to the room manager (--dir-port) and the idle exit (--idle-exit)
                _room = new RoomBeatNode(Args, port, r, BuildInfo.Version, () => s.Mode != null ? s.Mode.Title : "", _ => Quit(0));
                if (_room.Active)
                    r.LogLine(GdFormat.F("Room '%s' (version %s): manager on UDP %d, idle exit %d s", Args.Room, BuildInfo.Version,
                        (long)Args.DirPort, (long)Args.IdleExit));
            }
        }

        void StartClient() => StartClient(Args.JoinAddress, Args.Port, Args.Name, Args.Pass);

        void StartClient(string addr, int port, string name, string pass)
        {
            int colon = addr.LastIndexOf(':');
            if (colon > 0 && addr.IndexOf(':') == colon && int.TryParse(addr.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p2))
            {
                port = p2;
                addr = addr.Substring(0, colon);
            }
            if (addr == "" || addr == "true")
                addr = "127.0.0.1";
            var node = NetNode.Client("cl");
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name, Version = BuildInfo.Version, LocalPass = pass, LocalLook = MyLook() };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            MakeSession(node, r);
            int target = port;
            if (Args.FakeLag != "")
            {
                // net.gd:104-114: a UDP relay on 127.0.0.1 in front of the real server; we join the relay.
                var spec = FakeLagSpec.Parse(Args.FakeLag, new GodotRng(DateTime.Now.Ticks));
                if (spec != null)
                {
                    _lag = new UdpFakeLagProxy(spec);
                    target = _lag.Start(addr, port);
                    addr = "127.0.0.1";
                    r.LogLine("Fake lag: " + HostInputLag.LogLine(spec));
                }
            }
            if (!node.StartClient(addr, (ushort)target))
            {
                Debug.LogError("SmuckoDome: could not start the client");
                Quit(1);
                return;
            }
            bool joined = false;
            node.Facade.Ready += () => joined = true;
            node.Facade.PeerDisconnected += _ =>
            {
                r.LogLine(joined ? "disconnected from the server" : "could not connect to the server");
                if (Application.isBatchMode)
                    Quit(0);
                else if (!_leaving && !_quitting && ReferenceEquals(Node, node))
                    _dropped = r.Rejected != "" ? r.Rejected : joined ? "Disconnected from the server." : "Could not connect to the server.";   // (net.gd:62-63: the reason the server gave first, e.g. a kick)
            };
        }

        /// <summary>Something draws (a window): a human client or host gets a camera, input and screens.</summary>
        public static bool Windowed => !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>The local player's camera, input sampler and placeholder screens (not on a dedicated server).</summary>
        void MakeHumanClient(GameSession s)
        {
            if (!Windowed || Args.Server)
                return;
            SmuckoDome.Game.UI.UserSettings.UsePlayerPrefs();
            if (!Args.Has("bot"))
                s.Sampler = new SmuckoDome.Game.Input.InputSampler();
            s.RigImpl = SmuckoDome.Game.Camera.CameraRig.Create(s, s.Sampler?.Controls);
            // voice.gd _ready / can_capture: --voice-test-tone sends a tone, --voice-mode= picks the mode; a real mic
            // only on a human client (never --bot, --mute, a lab or a screenshot run) and not with input "off"
            s.Voice.TestTone = Args.Has("voice-test-tone");
            if (Args.Str("voice-mode", "") != "")
                s.Voice.TestMode = SmuckoDome.Core.Net.VoiceRules.ModeIndex(Args.Str("voice-mode", ""));
            if (!Args.Has("bot") && !Args.Has("mute") && !Args.Has("lab") && !Args.Has("screenshot") && SmuckoDome.Game.Voice.VoiceNet.Pref("input") != "off")
                s.Voice.Capture = new SmuckoDome.Game.Voice.MicCapture();
            s.Voice.ApplyPrefs();
            s.ModeLoaded += _ => { if (s.Mode != null) s.RigImpl.ResetFor(s.Mode); };
            if (FindFirstObjectByType<Light>() == null)
            {
                var lg = new GameObject("Sun");
                var l = lg.AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.2f;
                lg.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
            s.RigImpl.Cam.clearFlags = CameraClearFlags.SolidColor;
            s.RigImpl.Cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            // the look (C "Chunky" by default; --art=0 = the old flat look) and --shot-cam (no-op without it)
            SmuckoDome.Game.World.ArtLook.Setup(s.RigImpl.Cam);
            SmuckoDome.Game.Entities.AvatarSkin.Off = Args.Has("no-avatar");   // (keep the default character over an installed avatar pack)
            s.ModeLoaded += SmuckoDome.Game.World.ArtLook.OnMode;   // (per-mode exposure)
            s.ModeLoaded += id => { if (id != "kart" && id != "lobby") SmuckoDome.Modes.Kart.Tracks.Pics.Drop(); };   // (another game: the tracks' pictures go)
            SmuckoDome.Game.World.ShotCam.Attach(s.RigImpl.Cam);
            if (SmuckoDome.App.Lobby.LilithDemo.On)
            {
                // --lilith-demo: the host's own player is the scene's customer (scripted input) and the camera is the director's
                SmuckoDome.App.Lobby.LilithDemoCam.Attach(s.RigImpl.Cam);
            }
            SmuckoDome.Game.Audio.AudioSystem.Ensure(transform);   // (S-AUD: the one sound player, on a peer that draws)
            var ui = gameObject.AddComponent<ClientUi>();
            ui.Session = s;
            ui.Entry = this;
            ui.Hook();
            if (Args.Has("chat-demo"))
                ui.ChatDemoAt = 1.5f;   // (chat.gd --chat-demo: screenshots with a few lines and the box open)
            SmuckoDome.Game.UI.UserSettings.ApplyVideo();   // (video.gd apply: VSync on, no frame cap unless the player chose; the rest once chosen)
            SmuckoDome.Game.UI.UserSettings.ApplyCamera(s.RigImpl);   // (settings.gd [controls] mouse_sens / pad_sens / invert_y)
        }

        /// <summary>main.gd:67 --look=, else menu.gd:228 the saved [net] look ("" = from the name).</summary>
        string MyLook()
        {
            string l = Args.Str("look", "");
            if (SmuckoDome.Core.Players.Looks.Valid(l))
                return l;
            return Windowed ? SmuckoDome.Game.UI.UserSettings.Look : "";
        }

        static bool _left;
        /// <summary>main.gd:343-349 _fail: the window lost its server (or never reached it). Update() acts on it: a --join
        /// game quits, a game joined from the Server screen goes back to it with the message.</summary>
        string? _dropped;
        bool _leaving;
        static string _lastError = "";

        /// <summary>main.gd:364-367 leave (the pause menu's Leave server): close the connection and the session, then the boot
        /// scene again, which shows the server list.</summary>
        public void Leave()
        {
            _leaving = true;
            _left = true;
            var ui = GetComponent<ClientUi>();
            if (ui != null)
                Destroy(ui);
            if (Session?.RigImpl != null)
                Destroy(Session.RigImpl.gameObject);
            Session?.Dispose();
            Node?.Dispose();
            Session = null;
            Node = null;
            SmuckoDome.Modes.Kart.Tracks.Pics.Drop();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitNow() => Quit(0);

        /// <summary>The window as a PNG, UI included (ImageConversion.EncodeToPNG).</summary>
        double _demoShotAt;

        System.Collections.IEnumerator Shot(string path)
        {
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
            Destroy(tex);
        }

        GameSession MakeSession(NetNode node, Roster r)
        {
            var s = new GameSession(node.Root.name, node.Facade, r, _modes);
            s.Bugs.Version = BuildInfo.Version;
            s.PrematchOn = !Args.Short && !Args.Has("no-intro");   // (prematch.gd:122-127 wanted)
            s.PracticeAllowed = !Args.Has("no-practice");   // (prematch.gd:115-118)
            r.LocalBot = Args.Has("bot");
            if (Args.Has("bot"))
                s.LocalBot = (pid, t) => s.Mode?.BotInput(pid, t) ?? BotRules.Wander(pid, t);
            if (KartFilm.On)
                KartFilm.Attach(gameObject, s);   // (--kart-film: it steps the game itself, a picture at a time)
            else if (SmuckoDome.App.Yard.YardFilm.On && node.Facade.IsServer && !SmuckoDome.App.Yard.YardFilm.Live)
                SmuckoDome.App.Yard.YardFilm.Attach(gameObject, s);   // (--yard-film: pictures of the yard, by a script)
            else if (SmuckoDome.App.Lobby.LoungeFilm.On && !SmuckoDome.App.Lobby.LoungeFilm.Live)
                SmuckoDome.App.Lobby.LoungeFilm.Attach(gameObject, s);   // (--lounge-film: the same, the host's own player by a script)
            else
            {
                node.OnTick += s.Tick;
                s.TickClock = () => node.TickPercent;   // (what's drawn between two ticks)
                if (SmuckoDome.App.Lobby.LoungeFilm.On)
                    SmuckoDome.App.Lobby.LoungeFilm.Attach(gameObject, s);   // (--lounge-live: only the player's hands)
                if (SmuckoDome.App.Yard.YardFilm.On)
                    SmuckoDome.App.Yard.YardFilm.Attach(gameObject, s);   // (--yard-film on a joined player: the game at its own pace)
            }
            if (SmuckoDome.App.Lobby.LilithDemo.On)
                s.LocalBot = SmuckoDome.App.Lobby.LilithDemo.Input;   // (--lilith-demo: the host's own player is the scene's customer; wins over the sampler)
            MakeHumanClient(s);
            if (!node.Facade.IsServer)
            {
                // (client logs the slice checks read: what loaded, the results card)
                s.ModeLoaded += id => r.LogLine("Mode loaded: " + id);
                s.CardShown += c => r.LogLine("Results card: " + c.Line());
            }
            s.ModeLoaded += _ => _unloadAt = Time.frameCount + 2;
            _botVote = Args.Str("bot-vote", Args.Has("bot") ? "random" : "none");
            Node = node;
            Roster = r;
            Session = s;
            return s;
        }

        double _statusAt = 10;
        List<(double, string)>? _shots;
        string _showSettings = "";
        // watch.gd:87-113 BotVoter: a --bot client votes in every fresh lobby after 3-8 s (--bot-vote=ID|random|none).
        // A comma list (--bot-vote=a,b,c; port-only, tools/unity_playtest.sh) votes its items in order, one per fresh
        // yard, then stops voting.
        string _botVote = "none";
        object? _votedIn;
        double _voteAt = -1;
        int _voteN;
        // --perf-log (port-only, tools/unity_playtest.sh): every 10 s a "perf:" line (frame ms, heap, object counts)
        double _perfAt = 10, _perfMax;
        int _perfFrames;
        float _perfStart = -1;

        // Godot frees a level's materials and meshes with its nodes (refcounted); Unity doesn't free the materials and
        // meshes the code made (renderer.material copies, new Mesh) when their objects go. Two frames after each mode
        // loads (the old mode's Destroy has happened), unload the ones nothing uses any more. Without it a drawing
        // client gained ~1,200 materials and ~140 MB a mode (playtest 2026-12-17, 5 modes: 280 MB -> 1 GB).
        int _unloadAt = -1;

        void Update()
        {
            if (_unloadAt > 0 && Time.frameCount >= _unloadAt)
            {
                _unloadAt = -1;
                Resources.UnloadUnusedAssets();
            }
            _room?.Tick(Time.unscaledDeltaTime);
            if (_dropped != null)
            {
                string why = _dropped;
                _dropped = null;
                if (Args.Join || Application.isBatchMode)
                {
                    Quit(1);   // (main.gd:345-347: a --join / --host game quits)
                    return;
                }
                _lastError = why;
                Leave();
                return;
            }
            if (Session != null && Session.IsServer && Time.realtimeSinceStartupAsDouble >= _statusAt)
            {
                // (the smoke's proof that bodies move: players, how many are moving, the farthest from the middle)
                _statusAt = Time.realtimeSinceStartupAsDouble + 10;
                int n = 0, moving = 0;
                double far = 0;
                foreach (var kv in Session.PlayersByPeer)
                {
                    n++;
                    var v = kv.Value.Velocity;
                    if (Math.Sqrt(v.X * v.X + v.Z * v.Z) > 0.5)
                        moving++;
                    var p = kv.Value.Position;
                    far = Math.Max(far, Math.Sqrt(p.X * p.X + p.Z * p.Z));
                }
                Roster?.LogLine(GdFormat.F("status: %d player(s), %d moving, farthest %.1f m from the middle", (long)n, (long)moving, far));
            }
            if (Session != null && !Session.IsServer && _botVote != "none")
            {
                if (Session.ModeId != "lobby" || Session.Mode == null)
                    _votedIn = null;
                else if (!ReferenceEquals(_votedIn, Session.Mode))
                {
                    _votedIn = Session.Mode;
                    _voteAt = Time.realtimeSinceStartupAsDouble + 3.0 + UnityEngine.Random.value * 5.0;
                }
                else if (_voteAt > 0 && Time.realtimeSinceStartupAsDouble >= _voteAt)
                {
                    _voteAt = -1;
                    var seq = _botVote.Split(',');
                    string want = seq.Length > 1 ? (_voteN < seq.Length ? seq[_voteN] : "none") : _botVote;
                    _voteN++;
                    if (want != "none" && want != "lobby")
                    {
                        string id = want != "random" && !_modes.Has(want) ? "random" : want;
                        Session.Net.ToServer(new VoteMsg { Id = id }, Delivery.Reliable);
                        Roster?.LogLine("bot votes " + id);
                    }
                }
            }
            if (Args.Has("perf-log"))
                PerfLog();
            if (Args.Has("mesh-check"))
                SmuckoDome.Game.World.MeshCheck.Frame();
            if (_showSettings != "" && Session != null && Session.Mode != null && GetComponent<ClientUi>() is ClientUi cui && cui.Ui != null)
            {
                cui.Ui.Settings.Open();
                cui.Ui.Settings.Show(_showSettings);
                _showSettings = "";
            }
            // --shot=PATH[,PATH2...] --shot-at=S[,S2...]: screenshots of this window (playtest notes, labs)
            if (_shots == null)
            {
                if (Args.Has("show-settings"))   // (--show-settings=Controls: that page open, for a picture of it)
                    _showSettings = Args.Str("show-settings");
                _shots = new List<(double, string)>();
                var ps = Args.Str("shot").Split(',');
                var ts = Args.Str("shot-at", "10").Split(',');
                for (int i = 0; i < ps.Length; i++)
                    if (ps[i] != "" && Args.Has("shot"))
                        _shots.Add((double.Parse(ts[Math.Min(i, ts.Length - 1)], CultureInfo.InvariantCulture), ps[i]));
            }
            for (int i = _shots.Count - 1; i >= 0; i--)
                if (Time.realtimeSinceStartupAsDouble >= _shots[i].Item1)
                {
                    StartCoroutine(Shot(_shots[i].Item2));
                    Roster?.LogLine("screenshot " + _shots[i].Item2 + " (" + (Session != null ? Session.ModeId + "/" + Session.State : "") + ")");
                    _shots.RemoveAt(i);
                }
            // --lilith-demo-shots=DIR [--lilith-demo-every=S]: frames on the demo's own clock (a slow machine renders the scene far
            // slower than real time; these land at the same moments of the scene anyway): DIR/d_<tenths of a second>.png
            if (SmuckoDome.App.Lobby.LilithDemo.On && Args.Has("lilith-demo-shots"))
            {
                double dc = SmuckoDome.App.Lobby.LilithDemo.Clock;
                double every = double.Parse(Args.Str("lilith-demo-every", "1.5"), CultureInfo.InvariantCulture);
                if (dc >= 0.0 && dc >= _demoShotAt)
                {
                    string p = System.IO.Path.Combine(Args.Str("lilith-demo-shots"), "d_" + ((int)Math.Round(dc * 10.0)).ToString("D4", CultureInfo.InvariantCulture) + ".png");
                    StartCoroutine(Shot(p));
                    Roster?.LogLine("demo shot " + p + " (" + SmuckoDome.App.Lobby.LilithDemo.Phase + ", shot " + SmuckoDome.App.Lobby.LilithDemo.Shot
                        + (SmuckoDome.Game.Entities.Lilith.Current is SmuckoDome.Game.Entities.Lilith her ? ", her: " + (her.Walking ? "walking " : "") + (her.Acting != "" ? her.Acting + " " : "") + "R=" + her.HeldRight + " L=" + her.HeldLeft : "") + ")");
                    _demoShotAt = dc + every;
                }
            }
            if (_quitAt > 0 && Time.realtimeSinceStartupAsDouble >= _quitAt)
            {
                _quitAt = -1;
                Roster?.LogLine("quit-after: quitting");
                Quit(0);
            }
        }

        void PerfLog()
        {
            _perfFrames++;
            _perfMax = Math.Max(_perfMax, Time.unscaledDeltaTime);
            if (_perfStart < 0)
                _perfStart = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartupAsDouble < _perfAt)
                return;
            _perfAt = Time.realtimeSinceStartupAsDouble + 10;
            double avg = (Time.realtimeSinceStartup - _perfStart) * 1000.0 / Math.Max(_perfFrames, 1);
            int gos = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int mats = Resources.FindObjectsOfTypeAll<Material>().Length, meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            int texs = Resources.FindObjectsOfTypeAll<Texture>().Length;
            GC.Collect();
            int alive = 0, ves = 0;
            foreach (var w in ModeRegistry.Made)
                if (w.Target != null)
                    alive++;
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                if (doc.rootVisualElement != null)
                    ves += CountVe(doc.rootVisualElement);
            Roster?.LogLine(string.Format(CultureInfo.InvariantCulture,
                "perf: {0} frame {1:0.0} ms avg {2:0.0} max, heap {3:0} MB, native {4:0} MB, objects {5}, materials {6}, meshes {7}, textures {8}, modes alive {9}/{10}, ui elements {11}",
                Session != null ? Session.ModeId : "-", avg, _perfMax * 1000.0, GC.GetTotalMemory(false) / 1048576.0,
                UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, gos, mats, meshes, texs, alive, ModeRegistry.Made.Count, ves));
            _perfFrames = 0;
            _perfMax = 0;
            _perfStart = Time.realtimeSinceStartup;
        }

        static int CountVe(UnityEngine.UIElements.VisualElement e)
        {
            int n = 1;
            foreach (var c in e.Children())
                n += CountVe(c);
            return n;
        }

        void Quit(int code)
        {
            if (_quitting)
                return;
            _quitting = true;
            Shutdown();
            Application.Quit(code);
        }

        void Shutdown()
        {
            Session?.Dispose();
            Session = null;
            Roster?.Stop();
            Node?.Dispose();
            Node = null;
            _lag?.Dispose();
            _lag = null;
            _room?.Dispose();
            _room = null;
        }

        void OnApplicationQuit() => Shutdown();
    }

    /// <summary>
    /// Every mode, listed once (scripts/game.gd:29-46 MODES + scripts/registry.gd for games/&lt;id&gt;). Add a line here
    /// when a mode is ported; the parked modes (moving, hottub, hose_down, ready_or_not, duck_duck_goose) are never added.
    /// </summary>
    public sealed class ModeRegistry : IModeRegistry
    {
        /// <summary>id -&gt; component type. Example entry: { "template", typeof(SmuckoDome.Modes.Template.TemplateMode) }.</summary>
        static readonly Dictionary<string, Type> Modes = new Dictionary<string, Type>
        {
            { "template", typeof(SmuckoDome.Modes.Template.TemplateMode) },
            { "lobby", typeof(LobbyMode) },   // the yard, slice subset (step 8)
            { "sprinkler_jump", typeof(SmuckoDome.Modes.SprinklerJump.SprinklerJumpMode) },
            { "patio_panic", typeof(SmuckoDome.Modes.PatioPanic.PatioPanicMode) },
            { "driveway_hockey", typeof(SmuckoDome.Modes.DrivewayHockey.DrivewayHockeyMode) },
            { "bucket_brigade", typeof(SmuckoDome.Modes.BucketBrigade.BucketBrigadeMode) },
            { "driveway_avalanche", typeof(SmuckoDome.Modes.DrivewayAvalanche.DrivewayAvalancheMode) },
            { "yard_sale", typeof(SmuckoDome.Modes.YardSale.YardSaleMode) },
            { "fuse_box", typeof(SmuckoDome.Modes.FuseBox.FuseBoxMode) },
            { "lawn_chairs", typeof(SmuckoDome.Modes.LawnChairs.LawnChairsMode) },
            { "tug", typeof(SmuckoDome.Modes.TugOfWar.TugOfWarMode) },
            { "bridge", typeof(SmuckoDome.Modes.TapeBridge.TapeBridgeMode) },
            { "bumper", typeof(SmuckoDome.Modes.Bumper.BumperMode) },
            { "elevator", typeof(SmuckoDome.Modes.Elevator.ElevatorMode) },
            { "artillery", typeof(SmuckoDome.Modes.Artillery.ArtilleryMode) },
            { "fire", typeof(SmuckoDome.Modes.Firefighters.FirefightersMode) },
            { "mow_your_stripes", typeof(SmuckoDome.Modes.MowYourStripes.MowYourStripesMode) },
            { "grandmas_nap", typeof(SmuckoDome.Modes.GrandmasNap.GrandmasNapMode) },
            { "prop_hunt", typeof(SmuckoDome.Modes.PropHunt.PropHuntMode) },
            { "cookout_line", typeof(SmuckoDome.Modes.CookoutLine.CookoutLineMode) },
            { "big_rick", typeof(SmuckoDome.Modes.BigRick.BigRickMode) },
            { "siege", typeof(SmuckoDome.Modes.NeighborSiege.NeighborSiegeMode) },
            { "paintball", typeof(SmuckoDome.Modes.Paintball.PaintballMode) },
            { "sentai", typeof(SmuckoDome.Modes.Sentai.SentaiMode) },
            { "critter_court", typeof(SmuckoDome.Modes.CritterCourt.CritterCourtMode) },
            { "floor_is_lava", typeof(SmuckoDome.Modes.FloorIsLava.FloorIsLavaMode) },
            { "deadline", typeof(SmuckoDome.Modes.Deadline.DeadlineMode) },
            { "kart", typeof(SmuckoDome.Modes.Kart.KartRaceMode) },
            { "lunch", typeof(SmuckoDome.Modes.LunchWars.LunchWarsMode) },
            { "ltw", typeof(SmuckoDome.Modes.TowerWars.LtwMode) },
            { "tltw", typeof(SmuckoDome.Modes.TowerWars.TltwMode) },
        };

        public bool Has(string id) => Modes.ContainsKey(id);
        public ModeBase Create(string id, GameObject host)
        {
            var m = (ModeBase)host.AddComponent(Modes[id]);
            Made.Add(new WeakReference(m));
            return m;
        }

        /// <summary>Every mode made (weakly held): AppEntry's --perf-log counts the C# objects still alive after a full GC
        /// (a mode kept alive by a leftover event handler or a static list).</summary>
        public static readonly List<WeakReference> Made = new List<WeakReference>();
        public ModeMeta? MetaOf(string id) => id switch
        {
            "sprinkler_jump" => SmuckoDome.Modes.SprinklerJump.SprinklerJumpMode.MetaTable,
            "patio_panic" => SmuckoDome.Modes.PatioPanic.PatioPanicMode.MetaTable,
            "driveway_hockey" => SmuckoDome.Modes.DrivewayHockey.DrivewayHockeyMode.MetaTable,
            "bucket_brigade" => SmuckoDome.Modes.BucketBrigade.BucketBrigadeMode.MetaTable,
            "driveway_avalanche" => SmuckoDome.Modes.DrivewayAvalanche.DrivewayAvalancheMode.MetaTable,
            "yard_sale" => SmuckoDome.Modes.YardSale.YardSaleMode.MetaTable,
            "fuse_box" => SmuckoDome.Modes.FuseBox.FuseBoxMode.MetaTable,
            "lawn_chairs" => SmuckoDome.Modes.LawnChairs.LawnChairsMode.MetaTable,
            "tug" => SmuckoDome.Modes.TugOfWar.TugOfWarMode.MetaTable,
            "bridge" => SmuckoDome.Modes.TapeBridge.TapeBridgeMode.MetaTable,
            "bumper" => SmuckoDome.Modes.Bumper.BumperMode.MetaTable,
            "elevator" => SmuckoDome.Modes.Elevator.ElevatorMode.MetaTable,
            "artillery" => SmuckoDome.Modes.Artillery.ArtilleryMode.MetaTable,
            "fire" => SmuckoDome.Modes.Firefighters.FirefightersMode.MetaTable,
            "mow_your_stripes" => SmuckoDome.Modes.MowYourStripes.MowYourStripesMode.MetaTable,
            "grandmas_nap" => SmuckoDome.Modes.GrandmasNap.GrandmasNapMode.MetaTable,
            "prop_hunt" => SmuckoDome.Modes.PropHunt.PropHuntMode.MetaTable,
            "cookout_line" => SmuckoDome.Modes.CookoutLine.CookoutLineMode.MetaTable,
            "big_rick" => SmuckoDome.Modes.BigRick.BigRickMode.MetaTable,
            "siege" => SmuckoDome.Modes.NeighborSiege.NeighborSiegeMode.MetaTable,
            "paintball" => SmuckoDome.Modes.Paintball.PaintballMode.MetaTable,
            "sentai" => SmuckoDome.Modes.Sentai.SentaiMode.MetaTable,
            "critter_court" => SmuckoDome.Modes.CritterCourt.CritterCourtMode.MetaTable,
            "floor_is_lava" => SmuckoDome.Modes.FloorIsLava.FloorIsLavaMode.MetaTable,
            "deadline" => SmuckoDome.Modes.Deadline.DeadlineMode.MetaTable,
            "kart" => SmuckoDome.Modes.Kart.KartRaceMode.MetaTable,
            "lunch" => SmuckoDome.Modes.LunchWars.LunchWarsMode.MetaTable,
            "ltw" => SmuckoDome.Modes.TowerWars.LtwMode.MetaTable,
            "tltw" => SmuckoDome.Modes.TowerWars.TltwMode.MetaTable,
            _ => null,   // TODO-L2: each ported mode's META
        };
        public IReadOnlyList<string> Ids => new List<string>(Modes.Keys);
    }
}
