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
        readonly ModeRegistry _modes = new ModeRegistry();
        double _quitAt = -1;
        bool _quitting;

        void Awake()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Application.runInBackground = true;
            Args = LaunchArgs.Parse(LaunchArgs.UserArgs(Environment.GetCommandLineArgs()));
            double qa = Args.Float("quit-after", 0);
            if (qa > 0)
                _quitAt = Time.realtimeSinceStartupAsDouble + qa;
            bool headless = Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (headless)
                Application.targetFrameRate = 60;   // (a headless player would spin; FishNet ticks at 60 Hz anyway)
            if (Args.Server || Args.Host)
                StartServer(dedicated: Args.Server);
            else if (Args.Join)
                StartClient();
            else if (headless)
            {
                Debug.Log("SmuckoDome: nothing to do headless (give --server, --host or --join=ADDR); quitting");
                Quit(0);
            }
            else
                Debug.Log("SmuckoDome: no --server / --host / --join (the menu is TODO-L2)");
        }

        static void RegisterAll(INetFacade f)
        {
            Roster.RegisterMessages(f);
            GameSession.RegisterMessages(f);
        }

        void StartServer(bool dedicated)
        {
            ushort port = (ushort)Args.Port;
            var node = NetNode.Server("srv", port, dedicated);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = Args.Name };
            r.StartServer(dedicated, src => node.Facade.AudienceSource = src);
            var s = MakeSession(node, r);
            if (!node.StartServer(port))
            {
                Debug.LogError("SmuckoDome: could not listen on port " + port);
                Quit(1);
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
        }

        void StartClient()
        {
            string addr = Args.JoinAddress;
            int port = Args.Port;
            int colon = addr.LastIndexOf(':');
            if (colon > 0 && int.TryParse(addr.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p2))
            {
                port = p2;
                addr = addr.Substring(0, colon);
            }
            if (addr == "" || addr == "true")
                addr = "127.0.0.1";
            var node = NetNode.Client("cl");
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = Args.Name };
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
            node.Facade.PeerDisconnected += _ =>
            {
                r.LogLine("disconnected from the server");
                if (Application.isBatchMode)
                    Quit(0);
            };
        }

        GameSession MakeSession(NetNode node, Roster r)
        {
            var s = new GameSession(node.Root.name, node.Facade, r, _modes);
            s.PrematchOn = !Args.Short && !Args.Has("no-intro");   // (prematch.gd:122-127 wanted)
            r.LocalBot = Args.Has("bot");
            if (Args.Has("bot"))
                s.LocalBot = (pid, t) => s.Mode?.BotInput(pid, t) ?? BotRules.Wander(pid, t);
            node.OnTick += s.Tick;
            if (!node.Facade.IsServer)
            {
                // (client logs the slice checks read: what loaded, the results card)
                s.ModeLoaded += id => r.LogLine("Mode loaded: " + id);
                s.CardShown += c => r.LogLine("Results card: " + c.Line());
            }
            _botVote = Args.Str("bot-vote", Args.Has("bot") ? "random" : "none");
            Node = node;
            Roster = r;
            Session = s;
            return s;
        }

        double _statusAt = 10;
        // watch.gd:87-113 BotVoter: a --bot client votes in every fresh lobby after 3-8 s (--bot-vote=ID|random|none)
        string _botVote = "none";
        object? _votedIn;
        double _voteAt = -1;

        void Update()
        {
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
                    string id = _botVote != "random" && !_modes.Has(_botVote) ? "random" : _botVote;
                    Session.Net.ToServer(new VoteMsg { Id = id }, Delivery.Reliable);
                    Roster?.LogLine("bot votes " + id);
                }
            }
            if (_quitAt > 0 && Time.realtimeSinceStartupAsDouble >= _quitAt)
            {
                _quitAt = -1;
                Roster?.LogLine("quit-after: quitting");
                Quit(0);
            }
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
        };

        public bool Has(string id) => Modes.ContainsKey(id);
        public ModeBase Create(string id, GameObject host) => (ModeBase)host.AddComponent(Modes[id]);
        public ModeMeta? MetaOf(string id) => id switch
        {
            "sprinkler_jump" => SmuckoDome.Modes.SprinklerJump.SprinklerJumpMode.MetaTable,
            _ => null,   // TODO-L2: each ported mode's META
        };
        public IReadOnlyList<string> Ids => new List<string>(Modes.Keys);
    }
}
