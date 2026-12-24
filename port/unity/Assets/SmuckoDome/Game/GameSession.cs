using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Snapshots;
using SmuckoDome.Game.WorldButtons;
using SmuckoDome.Game.Space;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game
{
    /// <summary>
    /// The match runner, scripts/game.gd (phase 2 step 3 part): modes (request / server_load_mode / _c_load_mode,
    /// game.gd:170-236), entities and the spawn log (game.gd:240-309), late join (game.gd:327-345), the tick order of
    /// game.gd:355-400 and the snapshots (through <see cref="SnapshotSystem"/>).
    /// <para>Ticking: <see cref="Tick"/> runs once per FishNet tick (60 Hz; the caller subscribes it to NetNode.OnTick),
    /// never from Update (PHASE2 R2). Order, as in Godot (the game node's _physics_process, then its entities', then the
    /// physics step): client snapshot jumps/ramps; a pending mode load; the mode's server tick; the 30 Hz snapshot;
    /// every entity's Step; the physics step.</para>
    /// <para>Physics: every session owns a Unity scene with its own PhysicsScene (LocalPhysicsMode.Physics3D) and
    /// steps it itself, so a server and its clients can share one process (PlayMode labs) without their bodies
    /// touching. In a real build there is one session per process; the result is the same.</para>
    /// <para>Not yet: input over the network (InputSampler sends it; the server queue is step 7), HUD, results,
    /// pre-match, fx/sfx/announce messages, tape, vehicles. Those members throw NotImplementedException until their step.</para>
    /// </summary>
    public sealed class GameSession : IGame, IDisposable
    {
        public const double Dt = 1.0 / 60.0;

        readonly INetFacade _net;
        readonly Roster _roster;
        readonly IModeRegistry _modes;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly Scene _scene;
        readonly PhysicsScene _phys;
        readonly Dictionary<string, Func<GameObject, EntityBase>> _kinds = new Dictionary<string, Func<GameObject, EntityBase>>();
        readonly List<EntityBase> _stepList = new List<EntityBase>();
        GameObject? _modeGo;
        string _pendingMode = "";
        int _nextId = 1;

        /// <summary>game.gd:55 spawn_log (server): eid -&gt; what to replay to a late joiner.</summary>
        public readonly GdDict<int, SpawnMsg> SpawnLog = new GdDict<int, SpawnMsg>();
        public SnapshotSystem Snaps { get; }
        public ModeBase? Mode { get; private set; }
        /// <summary>The mode's GameObject: the level and the entities live under it, in this session's physics scene.</summary>
        public GameObject? ModeRoot => _modeGo;
        public string ModeId { get; private set; } = "";
        /// <summary>game.gd:65 _state ("play" until the round/results steps land).</summary>
        public string State { get; private set; } = "play";
        public void SetState(string st) => State = st;
        /// <summary>The local player's pre-match request ("ready", "start", "hold"...): prematch.gd:373 ask.</summary>
        public void AskPrematch(string what)
        {
            if (_net.IsServer)
                PrematchN?.Ask(1, what);
            else
                _net.ToServer(new PrematchAskMsg { What = what }, Delivery.Reliable);
        }
        /// <summary>Pre-match screens on (AppEntry: unless --short / --no-intro; labs: the prematch tests).</summary>
        public bool PrematchOn;
        /// <summary>prematch.gd:76 allowed: practice at all (--no-practice).</summary>
        public bool PracticeAllowed = true;
        public PrematchNode? PrematchN { get; private set; }
        /// <summary>Client: the newest pre-match state from the server.</summary>
        public PrematchHudMsg? LastPrematch { get; private set; }
        /// <summary>The pre-match message this peer draws from: the host's own copy (PrematchNode.HostView) or a client's.</summary>
        public PrematchHudMsg? PrematchView => _net.IsServer ? PrematchN?.HostView : LastPrematch;

        /// <summary>Client: a LoadMode arrived and the mode is built (labs, tests).</summary>
        public event Action<string>? ModeLoaded;

        public GameSession(string name, INetFacade net, Roster roster, IModeRegistry modes, long rngSeed = 0)
        {
            _net = net;
            _roster = roster;
            _modes = modes;
            Rng = new GodotGlobalRandom(rngSeed);
            _scene = SceneManager.CreateScene(name + "_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _phys = _scene.GetPhysicsScene();
            _kinds["prop"] = go => go.AddComponent<PropBody>();
            _kinds["player"] = go => go.AddComponent<PlayerBody>();
            _kinds["kinematic"] = go => go.AddComponent<KinematicBody>();
            _kinds["vehicle"] = go => go.AddComponent<VehicleBody>();
            Physics = new SessionPhysics(_phys);
            Wallets = new Economy.WalletNet(net, roster, name);
            Bugs = new SmuckoDome.Game.Bugs.BugsNet(this, net, roster, name);
            Chat = new SmuckoDome.Game.Chat.ChatNet(this, net, roster);
            Kick = new SmuckoDome.Game.Kick.KickNet(this, net, roster);
            Voice = new SmuckoDome.Game.Voice.VoiceNet(this, net, roster);
            TapeSys = new World.TapeSystem(this);
            Snaps = new SnapshotSystem(net, CollectSnap, () => Mode != null && Mode.NetZones,
                pid => Mode != null ? Mode.PeerZone(pid) : "", IsConnected, eid => Entities.TryGetValue(eid, out var e) ? e as IPuppet : null);
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<InputMsg>(OnInputMsg));
                _subs.Add(net.OnServer<ButtonMsg>(OnButtonMsg));
                _subs.Add(net.OnServer<PrematchAskMsg>((pid, m) => PrematchN?.Ask(pid, m.What)));
                _subs.Add(net.OnServer<EndAskMsg>((pid, m) => EndRequest(pid)));
                _subs.Add(net.OnServer<VoteMsg>((pid, m) => VoteIn?.Invoke(pid, m)));
                if (net is FishNetFacade fn)
                    fn.Lost += OnLost;
                _roster.PlayerJoined += OnPlayerJoined;
                _roster.PlayerLeft += OnPlayerLeft;
                _roster.LookChanged += OnLookChanged;
                Wallets.Dressed += OnLookChanged;   // (net.gd _dress: look_changed)
            }
            else
            {
                _subs.Add(net.OnClient<LoadModeMsg>(m => ClientLoadMode(m.Id)));
                _subs.Add(net.OnClient<SpawnMsg>(OnSpawnMsg));
                _subs.Add(net.OnClient<DespawnMsg>(m => ClientDespawn(m.Eid)));
                _subs.Add(net.OnClient<OwnStateMsg>(OnOwnState));
                _subs.Add(net.OnClient<PrematchHudMsg>(m => { LastPrematch = m; State = m.State; }));
                _subs.Add(net.OnClient<AnnounceMsg>(m => Announced?.Invoke(m.Text, m.Big)));
                _subs.Add(net.OnClient<BoardMsg>(m => ShowBoard(m.Text)));
                _subs.Add(net.OnClient<ModeHudMsg>(m => { LastHud = m.H; HudGot++; }));
                _subs.Add(net.OnClient<HandMsg>(m => OnHand(m.Copy())));   // (player.gd _c_hand: my own body's hands; the facade reuses m)
                _subs.Add(net.OnClient<FxMsg>(m => World.FxTable.Play(m.Kind, m.Pos, m.Size, ModeId)));
                _subs.Add(net.OnClient<SfxMsg>(m => { if (m.Ui) Audio.AudioSystem.Ui(m.Ev, m.Size); else Audio.AudioSystem.At(m.Ev, m.Pos, m.Size, m.Pitch); }));
                _subs.Add(net.OnClient<TeamsMsg>(m => { foreach (var (p, t) in m.T) ClTeams[p] = t; ApplyClTeams(); }));
                _subs.Add(net.OnClient<CardMsg>(m => { LastCard = m; State = "results"; CardShown?.Invoke(m); }));
                _subs.Add(net.OnClient<ButtonPressedMsg>(m => Buttons?.ClientPressed(m.Key, m.Pid)));
                _subs.Add(net.OnClient<ButtonNopeMsg>(m => Buttons?.ClientNope(m.Key, m.Why)));
                _subs.Add(net.OnClient<ButtonLedsMsg>(m =>
                {
                    if (Buttons == null) return;
                    foreach (var (k, t) in m.Leds) Buttons.ClientLed(k, t);
                }));
                _subs.Add(net.OnClient<LedMsg>(m =>
                {
                    if (Buttons == null) return;
                    if (m.Secs > 0) Buttons.ClientFlash(m.Key, m.Text, m.Secs);
                    else Buttons.ClientLed(m.Key, m.Text);
                }));
            }
        }

        /// <summary>The session's messages (every process, before connecting, with Roster.RegisterMessages).</summary>
        public static void RegisterMessages(INetFacade net)
        {
            net.Register<LoadModeMsg>(MessageIds.LoadMode);
            net.Register<SpawnMsg>(MessageIds.Spawn);
            net.Register<DespawnMsg>(MessageIds.Despawn);
            net.Register<SnapshotMsg>(MessageIds.Snapshot);
            net.Register<InputMsg>(MessageIds.Input);
            net.Register<OwnStateMsg>(MessageIds.OwnState);
            net.Register<ButtonMsg>(MessageIds.ButtonPress);
            net.Register<LedMsg>(MessageIds.ButtonLed);
            net.Register<ButtonPressedMsg>(MessageIds.ButtonPressed);
            net.Register<ButtonNopeMsg>(MessageIds.ButtonNope);
            net.Register<ButtonLedsMsg>(MessageIds.ButtonLeds);
            net.Register<VoteMsg>(MessageIds.Lobby);
            net.Register<PrematchAskMsg>(MessageIds.PregameAsk);
            net.Register<PrematchHudMsg>(MessageIds.Hud);
            net.Register<CardMsg>(MessageIds.Card);
            net.Register<AnnounceMsg>(MessageIds.Announce);
            net.Register<BoardMsg>(MessageIds.Board);
            net.Register<EndAskMsg>(MessageIds.AskEndMatch);
            net.Register<ModeHudMsg>(MessageIds.ModeHud);
            net.Register<TeamsMsg>(MessageIds.Teams);
            Economy.WalletNet.RegisterMessages(net);
            SmuckoDome.Game.Bugs.BugsNet.RegisterMessages(net);
            SmuckoDome.Game.Chat.ChatNet.RegisterMessages(net);
            SmuckoDome.Game.Kick.KickNet.RegisterMessages(net);
            SmuckoDome.Game.Voice.VoiceNet.RegisterMessages(net);
            net.Register<FxMsg>(MessageIds.Fx);
            net.Register<SfxMsg>(MessageIds.Sfx);
            net.Register<HandMsg>(MessageIds.Hand);
        }

        /// <summary>player.gd _c_hand on this client: my own body's hands (P4-S-AIM-03).</summary>
        void OnHand(HandMsg m)
        {
            if (PlayersByPeer.TryGetValue(_net.MyId, out var p) && p is PlayerBody pb && pb.Valid)
                pb.ShowHand(m);
        }

        /// <summary>Add an entity kind (game.gd:19-24 KINDS). "prop" is built in; "player" arrives with PlayerBody.</summary>
        public void RegisterKind(string kind, Func<GameObject, EntityBase> make) => _kinds[kind] = make;

        /// <summary>P4-YARD-17b: Smuckbucks and the shop (net.gd:602-730).</summary>
        public readonly Economy.WalletNet Wallets;
        /// <summary>scripts/bugs.gd: bug reports + unstuck.</summary>
        public readonly SmuckoDome.Game.Bugs.BugsNet Bugs;
        /// <summary>scripts/chat.gd: text chat.</summary>
        public readonly SmuckoDome.Game.Chat.ChatNet Chat;
        /// <summary>scripts/kick.gd: host kick, vote kick, the rejoin ban.</summary>
        public readonly SmuckoDome.Game.Kick.KickNet Kick;
        /// <summary>scripts/voice.gd: voice chat (the dedicated server only relays).</summary>
        public SmuckoDome.Game.Voice.VoiceNet Voice { get; }

        public void Dispose()
        {
            Wallets.Dispose();
            Chat.Dispose();
            Kick.Dispose();
            Bugs.Dispose();
            Voice.Dispose();
            for (int i = 0; i < _subs.Count; i++)
                _subs[i].Dispose();
            _subs.Clear();
            if (_net is FishNetFacade fn)
                fn.Lost -= OnLost;
            _roster.PlayerJoined -= OnPlayerJoined;
            _roster.PlayerLeft -= OnPlayerLeft;
            _roster.LookChanged -= OnLookChanged;
            Wallets.Dressed -= OnLookChanged;
            Snaps.Dispose();
            if (_scene.IsValid() && _scene.isLoaded)
                SceneManager.UnloadSceneAsync(_scene);
        }

        bool IsConnected(int pid) => _net is FishNetFacade f ? f.IsConnected(pid) : pid != 1;

        // ------------------------------------------------------------------ the tick (game.gd:355-400)

        /// <summary>Runs first in every tick (a lab's input lands before the bodies step: profile_lab.gd:39
        /// process_physics_priority = -1000).</summary>
        public event Action? PreTick;

        public void Tick()
        {
            double dt = Dt;
            DrawnAway.BeforeTick();
            PreTick?.Invoke();
            if (_net.IsServer)
            {
                Bugs.Tick();   // (the room manager's answers to forwarded reports)
                Voice.ServerTick(dt);   // (the effects table, 5 times a second)
            }
            if (!_net.IsServer)
                Snaps.ClientTick(dt);   // game.gd:356-359 _apply_jumps, _apply_ramps
            Buttons?.ClientTick(dt);
            if (!_net.IsServer && Buttons != null && Buttons.HelloDue(PlayersByPeer.ContainsKey(_net.MyId)))
                _net.ToServer(new ButtonMsg { Kind = 2 }, Delivery.Reliable);   // (world_buttons.gd:715-717 s_hello)
            if (_net.IsServer)
            {
                _roster.ServerTick(dt);
                Kick.ServerTick(dt);   // (kick.gd _process: the vote's clock)
                if (_pendingMode != "")
                {
                    string m = _pendingMode;
                    _pendingMode = "";
                    ServerLoadMode(m);
                    return;   // game.gd:360-364
                }
                SendLocalInput();   // game.gd:365 (the host's own input)
                if (Mode != null)
                {
                    TakeInputs();
                    Buttons?.Filter(Inputs);   // (mode.gd:826-844 wb_pre)
                    Buttons?.Tick(dt);
                    bool practicing = false;
                    if (State == "play")
                    {
                        DriveNetBots(dt);   // game.gd:377 Spectator.drive_net_bots: --bot clients play with mode.BotInput
                        Mode.ServerTick(dt);
                        if (Mode != null)   // game.gd:382 _check_tape (S-TAPE: a no-op unless the mode sets TapeSnapLoad)
                            CheckTape(dt);
                        if (Mode != null && Mode.Scoring != null)   // game.gd:381 mode.count_play_time (match-length pay, the card's rows)
                            Mode.Scoring.CountPlayTime(PlayersByPeer.Keys(), dt);
                        CheckFalls();   // game.gd:383 _check_falls (after the tape)
                        practicing = PrematchN != null && PrematchN.PracticeTick(dt);   // game.gd:384-385
                    }
                    else if (State == "intro")
                    {
                        PrematchN?.Tick(dt);   // (game.gd:373-375: the screen's clock; the mode waits)
                        CheckFalls();
                    }
                    if (practicing) { }   // practice never ends on the mode's win (no results, no pay); the pre-match ends it
                    else if (State == "play" && ModeId != "lobby" && Mode != null && Mode.IsOver())
                        FinishMatch();   // game.gd:386-387 finish_match
                    else if (State == "results")
                    {
                        CheckFalls();   // game.gd:389
                        _resultsT -= dt;   // game.gd:388-392
                        if (_resultsT <= 0)
                            RequestMode("lobby");
                    }
                    Buttons?.Filter(Inputs);   // (wb_post: inputs a lab or bot wrote in the mode's tick)
                    if (Mode != null && State == "play")
                        EndVoteTick(dt);   // game.gd:370
                    if (Mode != null)
                    {
                        ServerHudTick(dt);
                        ServerTeamsTick();
                    }
                    Snaps.ServerTick(dt);      // game.gd:393-396
                    // (HUD every 0.2 s, game.gd:397-422: a later step)
                }
            }
            else
            {
                SendLocalInput();
                if (ClTeams.Count > 0)
                    ApplyClTeams();
            }
            StepEntities(dt);
            _phys.Simulate((float)dt);
            for (int i = 0; i < _stepList.Count; i++)
                if (_stepList[i].Valid)
                    _stepList[i].Ticked();   // (what's drawn between two ticks: EntityBase.Between)
            for (int i = 0; i < _stepList.Count; i++)
                if (_stepList[i] is VehicleBody v && v.Valid)
                    v.SeatRiders();
            TickDraw.AfterTick(this);
        }

        /// <summary>How far this frame is from the last tick to the next (0..1): the network clock's (NetNode), 1 when the ticks are run by
        /// hand (tests, films: drawn where they are).</summary>
        public Func<double>? TickClock;
        public float TickFrac => TickClock != null ? Mathf.Clamp01((float)TickClock()) : 1f;

        /// <summary>Godot's _process on the mode node, once per rendered frame (SessionFrame on the mode's GameObject):
        /// the mode's client side (<see cref="ModeBase.ClientFrame"/>: ghosts, water levels, reticles) on every peer that
        /// draws, i.e. clients and the host, never a dedicated server.</summary>
        public void Frame(double dt)
        {
            if (Mode == null || _roster.Dedicated)
                return;
            Mode.ClientFrame(dt);
        }

        // ------------------------------------------------------------------ input (game.gd:620-705)

        /// <summary>This peer's own input frame of the current tick (sampled or a --bot's), null before the first: a mode
        /// that predicts a body of its own reads it in the tick (kart_race.gd _local_kin).</summary>
        public InputFrame? LastLocal { get; private set; }

        /// <summary>The local player's sampler (null on a dedicated server and in labs).</summary>
        public InputSampler? Sampler;
        /// <summary>--bot: the local player's input comes from this instead of the sampler (pid, seconds since the
        /// first bot frame). AppEntry sets it to the mode's BotInput, else Core Bots.Wander.</summary>
        public Func<int, double, InputFrame>? LocalBot;
        double _botT;
        /// <summary>The local camera rig (null on a dedicated server).</summary>
        public CameraRig? RigImpl;
        readonly Dictionary<int, ServerInputQueue> _queues = new Dictionary<int, ServerInputQueue>();
        readonly InputMsg _inOut = new InputMsg();
        readonly InputFrame[] _sent = new InputFrame[ServerInputQueue.Redundancy];
        int _sentN;

        /// <summary>game.gd:620-688 _send_local_input: the host writes inputs[1]; a client sends its newest frame and
        /// the two before it (Core InputMsg; unreliable, the server's queue drops stale and duplicate frames).</summary>
        void SendLocalInput()
        {
            if ((Sampler == null && LocalBot == null) || !_net.HasLocalPlayer || Mode == null)
                return;
            InputFrame f;
            if (LocalBot != null)
            {
                f = LocalBot(_net.MyId, _botT);   // (main.gd --bot: this process plays itself, Bots.Wander or the mode's BotInput)
                _botT += Dt;
                f.Seq = _net.Tick;
            }
            else
                f = Sampler!.Sample(RigImpl, Mode, UiBlocking?.Invoke() ?? false, false, _net.Tick);
            ButtonsLocal(f);
            LastLocal = f;
            if (_net.IsServer)
            {
                Inputs[1] = f;
                return;
            }
            FindPredBody();
            if (Pred != null && PredBody != null)
            {
                Pred.LocalInput(f, f.Seq, (float)Dt);
                Pred.Frame(Dt);
                PredBody.ShowPredicted(Pred.DrawOffset);
                Predicted?.Invoke(f);
            }
            for (int i = Math.Min(_sentN, _sent.Length - 1); i > 0; i--)
                _sent[i] = _sent[i - 1];
            _sent[0] = f;
            _sentN = Math.Min(_sentN + 1, _sent.Length);
            _inOut.Count = _sentN;
            for (int i = 0; i < _sentN; i++)
                _inOut.Frames[i] = _sent[i];
            _net.ToServer(_inOut, Delivery.Unreliable);
        }

        /// <summary>game.gd:697-705 _s_input_ex: a registered player's frames, sanitized, into its queue (Latest:
        /// only the newest counts, Godot's rule; PHASE2 1.7).</summary>
        void OnInputMsg(int pid, InputMsg m)
        {
            if (!_roster.Players.ContainsKey(pid))
                return;
            if (!_queues.TryGetValue(pid, out var q))
                _queues[pid] = q = new ServerInputQueue(false);
            // (asked again with every message: they came in through the yard, and the mode that predicts is a later one)
            bool ordered = Mode != null && Mode.PredictMovement;
            if (q.Ordered != ordered)
            {
                q.Switch(ordered);
                _catchUp.Remove(pid);   // (what was still to be stepped was the last mode's)
            }
            for (int i = 0; i < m.Count; i++)
            {
                // A late burst (inputs held up on the way, then delivered together) must not overflow the queue: every
                // input the owner predicted is applied once, in order (PHASE2 1.7). Move the oldest queued ones to the
                // catch-up list (stepped first next tick) instead of letting MaxQueue drop them. Only a client that keeps
                // running ahead past CatchUpMax loses inputs (counted in CatchUpDropped).
                if (q.Ordered)
                    while (q.Count >= ServerInputQueue.MaxQueue && q.Next(out var old))
                    {
                        if (!_catchUp.TryGetValue(pid, out var cu))
                            _catchUp[pid] = cu = new List<InputFrame>();
                        cu.Add(old);
                        CatchUpMoved++;
                        if (cu.Count > CatchUpMax)
                        {
                            cu.RemoveAt(0);
                            CatchUpDropped++;
                        }
                    }
                q.Receive(InputSanitize.FromWire(m.Frames[i]));
            }
        }

        /// <summary>Inputs pulled out of a full queue by a late burst, stepped first on the next tick (oldest first).</summary>
        readonly Dictionary<int, List<InputFrame>> _catchUp = new Dictionary<int, List<InputFrame>>();
        /// <summary>The catch-up list's bound: 0.4 s of inputs (a client that keeps running ahead, not a late burst).</summary>
        public const int CatchUpMax = 24;
        /// <summary>Inputs a late burst moved to the catch-up list (they would have been dropped before).</summary>
        public int CatchUpMoved { get; private set; }
        /// <summary>Inputs lost because the catch-up list was full.</summary>
        public int CatchUpDropped { get; private set; }

        /// <summary>How many inputs of each player's are stepped over time: more inputs a second are no faster walk (Core StepBudget).</summary>
        readonly Dictionary<int, StepBudget> _steps = new Dictionary<int, StepBudget>();
        /// <summary>Ticks an input had to wait because its player had used up their steps (labs: an honest one's never do).</summary>
        public int StepsHeld { get; private set; }
        static readonly System.Diagnostics.Stopwatch StepClock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Each tick before the mode's: inputs[pid] = the queue's frame for this tick.</summary>
        void TakeInputs()
        {
            double now = StepClock.Elapsed.TotalSeconds;
            foreach (var kv in _queues)
            {
                var q = kv.Value;
                if (!FreshInputs.TryGetValue(kv.Key, out var fresh))
                    FreshInputs[kv.Key] = fresh = new List<InputFrame>();
                fresh.Clear();
                if (!_steps.TryGetValue(kv.Key, out var steps))
                    _steps[kv.Key] = steps = new StepBudget();
                steps.Tick(now);
                if (_catchUp.TryGetValue(kv.Key, out var cu) && cu.Count > 0)
                {
                    int n = 0;
                    while (n < cu.Count && steps.Take())
                        fresh.Add(cu[n++]);   // (a late burst's oldest inputs, already counted applied by the queue)
                    if (n > 0)
                        Inputs[kv.Key] = cu[n - 1];
                    cu.RemoveRange(0, n);
                    if (cu.Count > 0)
                    {
                        StepsHeld++;
                        continue;   // (more than time has passed for: these come first, next tick)
                    }
                }
                if (q.Ordered && q.Count > 0 && !steps.Take())
                {
                    StepsHeld++;
                    continue;
                }
                uint before = q.LastApplied;
                if (q.Next(out var f))
                {
                    Inputs[kv.Key] = f;
                    if (q.Ordered && f.Seq != before)
                    {
                        fresh.Add(f);
                        // (a backlog after a late burst: apply one extra input this tick so the queue drains back to
                        // ~2 instead of overflowing; the predicted owner stepped them all already)
                        if (q.Count > 2 && steps.Take() && q.Next(out var f2))
                        {
                            fresh.Add(f2);
                            Inputs[kv.Key] = f2;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ falls (game.gd:598-607)

        /// <summary>game.gd:598-607 _check_falls (server; intro, play and results ticks): every player body below the
        /// mode's kill_y -> mode.OnPlayerFell, in players_by_peer order; then every other entity more than 10 m below
        /// kill_y -> mode.OnPropFell, in spawn order. A handler that moves the body back up (respawn) or despawns it
        /// keeps it from firing again; one that leaves it down there gets called again next tick, as in Godot.
        /// Only props reach OnPropFell (its IProp signature): a vehicle or kinematic body that low is despawned, which is
        /// what Godot's default on_prop_fell does with it. A mode that still runs its own fall check sets
        /// <see cref="ModeBase.HandlesOwnFalls"/> and this skips it.</summary>
        void CheckFalls()
        {
            var mode = Mode;
            if (mode == null || mode.HandlesOwnFalls)
                return;
            double killY = mode.KillY;
            foreach (int pid in PlayersByPeer.Keys())
            {
                if (!ReferenceEquals(Mode, mode))
                    return;   // (a handler loaded another mode)
                if (PlayersByPeer.TryGetValue(pid, out var p) && p is EntityBase pe && pe.Valid && p.Position.Y < killY)
                    mode.OnPlayerFell(p);
            }
            foreach (int eid in Entities.Keys())
            {
                if (!ReferenceEquals(Mode, mode))
                    return;
                if (!Entities.TryGetValue(eid, out var n) || !(n is EntityBase e) || !e.Valid || n is IPlayer || n.Position.Y >= killY - 10.0)
                    continue;
                if (n is IProp pr)
                    mode.OnPropFell(pr);
                else
                    Despawn(eid);
            }
        }

        // ------------------------------------------------------------------ --bot clients (spectator.gd:224-234)

        ModeBase? _botMode;
        double _netBotT;

        /// <summary>spectator.gd:224-234 drive_net_bots: the server writes every --bot peer's input from the mode's
        /// BotInput (their own clients' input is overridden), on a clock that restarts with each mode.</summary>
        void DriveNetBots(double dt)
        {
            if (Mode == null)
                return;
            if (!ReferenceEquals(_botMode, Mode))
            {
                _botMode = Mode;
                _netBotT = 0.0;
            }
            _netBotT += dt;
            foreach (var kv in _roster.Players)
                if (kv.Value.Bot && PlayersByPeer.ContainsKey(kv.Key))
                {
                    var f = Mode.BotInput(kv.Key, _netBotT) ?? new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = Core.Gd.GdVec.Inf };
                    if (FreshInputs.TryGetValue(kv.Key, out var fresh))
                    {
                        // A predicted (kinematic) body steps with the frames its owner sent this tick, not Inputs: the bot's
                        // frame takes their place, one step a tick, keeping the newest sequence number the owner acks.
                        f.Seq = fresh.Count > 0 ? fresh[fresh.Count - 1].Seq : Inputs.TryGetValue(kv.Key, out var was) ? was.Seq : f.Seq;
                        fresh.Clear();
                        fresh.Add(f);
                    }
                    Inputs[kv.Key] = f;
                }
        }

        // ------------------------------------------------------------------ results (step 11)

        double _resultsT;
        /// <summary>Server: the last card sent (game.gd:1168 last_card); client: the last card received.</summary>
        public CardMsg? LastCard { get; private set; }
        public event Action<CardMsg>? CardShown;

        /// <summary>game.gd:1161-1165 show_card: results state, the card to everyone, the yard after `secs`.</summary>
        /// <summary>game.gd:386-387 finish_match. A mode whose results throw would throw again every tick: the match never
        /// ends and the clients time out (Siege, playtest 2026-12-17). Log it once and go back to the yard instead.</summary>
        void FinishMatch()
        {
            Core.Modes.ResultsCard card;
            try
            {
                card = ResultsFlow.Finish(this);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _roster.LogLine("Results failed (" + e.GetType().Name + "): back to the yard");
                State = "results";
                _resultsT = 0.0;
                return;
            }
            ShowCard(card, ResultsFlow.ResultsTime);
        }

        void ShowCard(Core.Modes.ResultsCard card, double secs)
        {
            State = "results";
            _resultsT = secs;
            LastCard = CardMsg.From(card);
            _roster.LogLine("Results card: " + LastCard.Line());
            Bcast(LastCard, Delivery.Reliable);
            CardShown?.Invoke(LastCard);
        }

        /// <summary>game.gd:465-470 end_request: the host ends the match for everyone (the end-match vote for anyone
        /// else: TODO-L2). A client asks with <see cref="AskEndMatch"/>.</summary>
        public void EndRequest(int pid)
        {
            if (!_net.IsServer || Mode == null || ModeId == "lobby" || State == "results" || !_roster.Players.ContainsKey(pid))
                return;
            if (_roster.IsHost(pid))
            {
                EndEarly(GdFormat.F("%s (the host) called everyone back to the yard", _roster.Players[pid].Name));
                return;
            }
            // game.gd:471-477: anyone else starts (or joins) a vote
            if (EndVoteT < 0.0)
            {
                EndVote.Clear();
                EndVoteT = EndVoteTime;
                Announce(GdFormat.F("%s wants to go BACK TO THE YARD: %s to agree. %d s", _roster.Players[pid].Name, EndVoteHow(), (long)EndVoteTime), true);
            }
            EndVote.Add(pid);
            EndVoteCheck();
        }

        // ------------------------------------------------------------------ the end-match vote (game.gd:440-528)

        /// <summary>game.gd:444 ENDVOTE_TIME: more than half of the players agree within 30 s.</summary>
        public const double EndVoteTime = 30.0;
        /// <summary>game.gd:446-447 _endvote / _endvote_t (-1 = no vote).</summary>
        public readonly HashSet<int> EndVote = new HashSet<int>();
        public double EndVoteT = -1.0;

        /// <summary>game.gd:481-482 _endvote_how: Vote in a match; in practice V / Y is READY, so the pause menu.</summary>
        public string EndVoteHow() => PrematchN != null && PrematchN.Clock.Practicing ? "Esc > Back to the yard" : "press Vote (V / Y)";
        public int EndVoteVoters() => _roster.Players.Count;
        public int EndVoteYes()
        {
            int n = 0;
            foreach (int pid in EndVote)
                if (_roster.Players.ContainsKey(pid)) n++;
            return n;
        }

        void EndVoteCheck()
        {
            int n = EndVoteVoters();
            if (n > 0 && EndVoteYes() * 2 > n)
                EndEarly(GdFormat.F("The vote passed (%d of %d)", (long)EndVoteYes(), (long)n));
        }

        /// <summary>game.gd:503-511 _endvote_tick.</summary>
        void EndVoteTick(double dt)
        {
            if (EndVoteT < 0.0)
                return;
            EndVoteT -= dt;
            EndVoteCheck();   // someone may have left
            if (EndVoteT <= 0.0 && State != "results")
            {
                EndVoteT = -1.0;
                EndVote.Clear();
                Announce("Not enough votes to go back to the yard. Playing on!");
            }
        }

        /// <summary>game.gd:514-528 _end_early: back to the yard, no results paid out.</summary>
        void EndEarly(string why)
        {
            EndVoteT = -1.0;
            EndVote.Clear();
            bool wasPractice = PrematchN != null && PrematchN.Clock.Practicing;   // game.gd:517-520
            if (wasPractice)
                PrematchN!.AbortPractice();   // back to the yard from practice: practice is over, no real match
            var card = ResultsFlow.Early(this, why, wasPractice);
            if (wasPractice)
                card.Head = "PRACTICE ENDED";
            ShowCard(card, ResultsFlow.EarlyTime);
        }

        public void AskEndMatch()
        {
            if (_net.IsServer)
                EndRequest(1);
            else
                _net.ToServer(new EndAskMsg(), Delivery.Reliable);
        }

        // ------------------------------------------------------------------ world buttons + vote messages (step 8)

        /// <summary>world_buttons.gd _process for the local player (a human's sampler only: bots press on the server).</summary>
        void ButtonsLocal(InputFrame f)
        {
            if (Buttons == null || Mode == null || Sampler == null || !PlayersByPeer.TryGetValue(_net.MyId, out var ip) || !(ip is PlayerBody me))
                return;
            var cam = Mode.LocalCam();
            var c = Sampler.Controls;
            Buttons.LocalTick(_net.MyId, cam?.O, cam?.Dir, me.Position, me.Team, c.Grab.IsPressed(), c.Use.IsPressed(), Mode.ButtonActions(),
                m =>
                {
                    if (m.Kind == 0)
                        LocalButtonPress?.Invoke(m.A, m.B);
                    _net.ToServer(m, Delivery.Reliable);
                });
        }

        /// <summary>My own press of a world button (tid, bid), as it goes to the server: a button that opens something
        /// on my screen only (the yard's MIRROR) listens here.</summary>
        public event Action<string, string>? LocalButtonPress;

        /// <summary>This mode load's world buttons (every peer).</summary>
        public WorldButtonsNode? Buttons { get; private set; }
        /// <summary>Server: a client's vote / Start now (the lobby listens).</summary>
        public event Action<int, VoteMsg>? VoteIn;

        void OnButtonMsg(int pid, ButtonMsg m)
        {
            if (Buttons == null || !_roster.Players.ContainsKey(pid))
                return;
            if (m.Kind == 2)
            {
                var leds = Buttons.ServerLeds();   // world_buttons.gd:606-608 s_hello
                if (leds.Count > 0)
                {
                    var o = new ButtonLedsMsg();
                    o.Leds.AddRange(leds);
                    _net.ToPeer(pid, o, Delivery.Reliable);
                }
            }
            else if (m.Kind == 0)
            {
                Buttons.AimAt(pid, WorldButtonsNode.Key(m.A, m.B));   // (the press says what you aim at)
                Buttons.Press(pid, m.A, m.B);
            }
            else
                Buttons.AimAt(pid, m.A);
        }

        // ------------------------------------------------------------------ prediction (PHASE2 1.7, step 7)

        /// <summary>Server, predicting modes: the inputs taken this tick per pid, in order (0 = starved: the
        /// kinematic body holds still, 2 = catching up). A kinematic PlayerBody steps its mover once per entry.</summary>
        public readonly Dictionary<int, List<InputFrame>> FreshInputs = new Dictionary<int, List<InputFrame>>();
        readonly OwnStateMsg _own = new OwnStateMsg();
        readonly NetWriter _ownW = new NetWriter();

        /// <summary>Server: pid's input queue (null before its first input); labs read Overflowed / Starved.</summary>
        public ServerInputQueue? InputQueueOf(int pid) => _queues.TryGetValue(pid, out var q) ? q : null;

        /// <summary>The last input the server applied for pid (OwnStateMsg.LastSeq).</summary>
        public uint LastApplied(int pid) =>
            _catchUp.TryGetValue(pid, out var cu) && cu.Count > 0 ? cu[0].Seq - 1   // (inputs still held back: taken out of the queue, not stepped yet)
            : _queues.TryGetValue(pid, out var q) ? q.LastApplied : 0;

        /// <summary>Server: a kinematic body's state after this tick, to its owner only (unreliable).</summary>
        public void SendOwnState(int pid, in PlayerMoveState st, bool suspended)
        {
            if (pid == 1 || !_queues.ContainsKey(pid))
                return;
            _ownW.Reset();
            st.Write(_ownW);
            var seg = _ownW.ToSegment();
            if (_own.State.Length < seg.Count)
                _own.State = new byte[seg.Count];
            Array.Copy(seg.Array!, seg.Offset, _own.State, 0, seg.Count);
            _own.StateLen = seg.Count;
            _own.LastSeq = LastApplied(pid);
            _own.Suspended = suspended;
            _net.ToPeer(pid, _own, Delivery.Unreliable);
        }

        /// <summary>Client: own-player prediction (null until our kinematic body exists in a predicting mode).</summary>
        public PredictionClient<PlayerMoveState>? Pred { get; private set; }
        public PlayerBody? PredBody { get; private set; }
        /// <summary>Labs: runs on the client after each predicted local tick (the input it stepped).</summary>
        public event Action<InputFrame>? Predicted;

        void OnOwnState(OwnStateMsg m)
        {
            if (Pred == null)
                return;
            var st = new PlayerMoveState();
            try { st.Read(new NetReader(new ArraySegment<byte>(m.State, 0, m.StateLen))); }
            catch (Exception) { return; }
            Pred.Suspend(m.Suspended);
            Pred.ServerState(m.LastSeq, st, (float)Dt);
        }

        /// <summary>Client, each tick: find our kinematic body (a predicting mode spawned it with body = kin).</summary>
        void FindPredBody()
        {
            if (PredBody != null && PredBody && PredBody.Mover != null)
                return;
            Pred = null;
            PredBody = null;
            if (Mode == null || !Mode.PredictMovement || !PlayersByPeer.TryGetValue(_net.MyId, out var ip))
                return;
            if (ip is PlayerBody pb && pb.Kin)
            {
                pb.MakePredicted(() => _phys, Profiles.MoveOf(Mode.MoveProfile));
                PredBody = pb;
                Pred = new PredictionClient<PlayerMoveState>(pb.Mover!);
            }
        }

        /// <summary>Each entity's _physics_process (after the game node's, in tree = spawn order).</summary>
        void StepEntities(double dt)
        {
            _stepList.Clear();
            foreach (var kv in Entities)
                if (kv.Value is EntityBase e)
                    _stepList.Add(e);
            for (int i = 0; i < _stepList.Count; i++)
                if (_stepList[i].Valid)
                {
                    _stepList[i].SettleTick(dt);
                    _stepList[i].Step(dt);
                }
        }

        void CollectSnap(List<SnapEntity> into)
        {
            bool zoned = Mode != null && Mode.NetZones;
            foreach (var kv in Entities)
            {
                if (!(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                into.Add(new SnapEntity(e.Eid, e.NetSync, e.Position, e.Rotation, e.NetFlags, zoned ? Mode!.NetZone(e) : ""));
            }
        }

        // ------------------------------------------------------------------ modes (game.gd:170-236)

        public void RequestMode(string id) => _pendingMode = id;

        /// <summary>game.gd:181-200 server_load_mode (the slice part: no pre-match, teams, records or bots yet).</summary>
        public void ServerLoadMode(string id)
        {
            PrematchN ??= new PrematchNode(this);
            State = "play";
            // game.gd:183-184: practice in and out, a practice restart, the AWAY / level switch: the same teams
            GdDict<int, int>? keepPlan = Mode != null && PrematchN.KeepsPlan && id == ModeId ? Mode.TeamPlan.Duplicate() : null;
            PrematchN.BeforeLoad(id);   // prematch.gd before_load: the settings for this load (mode.setting() reads them)
            if (Mode != null && ModeId != "lobby" && keepPlan == null)
                TeamsPlanner.RememberTeams(Mode.Teams, RosterNames());   // game.gd:187-188: the next team game mixes people up
            Bcast(new LoadModeMsg { Id = id }, Delivery.Reliable);
            _teamSent.Clear();
            LastHud = null;
            EndVoteT = -1.0;
            EndVote.Clear();
            _hudT = 0.0;
            ClientLoadMode(id);
            // game.gd:193-202: fresh teams that avoid recent teammates; spawning in plan order (RED, BLUE, RED...)
            var order = _roster.Players.Keys();
            ReplayLevel = "";   // (read by the mode's BuildStatic: the practice round's level again)
            if (id != "lobby")
            {
                Mode!.TeamPlan = keepPlan ?? TeamsPlanner.PlanPeers(RosterNames(), Rng);
                order = Core.Teams.TeamPlanner.SpawnOrder(Mode.TeamPlan);
                foreach (int pid in _roster.Players.Keys())   // (a kept plan misses people who joined during the screen / practice)
                    if (!order.Contains(pid))
                        order.Add(pid);
            }
            Mode!.ServerStart();
            for (int i = 0; i < order.Count; i++)
                SpawnPlayer(order[i]);
            UnityEngine.Physics.SyncTransforms();   // (what ServerStart spawned and placed: see ClientLoadMode)
            _roster.LogLine(GdFormat.F("Mode: %s", Mode.Title));
            // prematch.gd:122-127 wanted(): not the yard, a mode with a card, screens on
            if (PrematchOn && id != "lobby" && _modes.MetaOf(id) != null)
            {
                PrematchN ??= new PrematchNode(this);
                PrematchN.Begin();
            }
        }

        /// <summary>game.gd:213-236 _c_load_mode (both sides; the client gets it as a message).</summary>
        public void ClientLoadMode(string id)
        {
            ClTeams.Clear();
            if (!_net.IsServer)
            {
                LastHud = null;
                State = "play";   // (as ServerLoadMode does for the host: the results page, and its music, stayed up over the yard for whoever had joined)
            }
            if (_modeGo != null)
            {
                if (Mode != null)
                    Mode.Leaving();
                foreach (var kv in Entities)
                    if (kv.Value is EntityBase e)
                        e.Remove();
                UnityEngine.Object.Destroy(_modeGo);
            }
            Entities.Clear();
            PlayersByPeer.Clear();
            TapeSys.Clear();
            Voice.EchoZones.Clear();   // (the old mode's echo zones went with it; holding them kept every old yard alive)
            if (_net.IsServer)
                SpawnLog.Clear();
            Snaps.Reset();
            ModeId = id;
            _modeGo = new GameObject("Mode_" + id);
            SceneManager.MoveGameObjectToScene(_modeGo, _scene);
            Mode = _modes.Create(id, _modeGo);
            Mode.Game = this;
            var mode = Mode;
            Buttons = new WorldButtonsNode(this, () => _phys, pid => mode.TeamOf(pid))
            {
                SendLed = (key, text) => Bcast(new LedMsg { Key = key, Text = text }, Delivery.Reliable),
                SendFlash = (pid, key, text, secs) => { if (pid != 1) _net.ToPeer(pid, new LedMsg { Key = key, Text = text, Secs = secs }, Delivery.Reliable); },
                SendPressed = (key, pid) => Bcast(new ButtonPressedMsg { Key = key, Pid = pid }, Delivery.Reliable),
                SendNope = (pid, key, why) => { if (pid != 1) _net.ToPeer(pid, new ButtonNopeMsg { Key = key, Why = why }, Delivery.Reliable); },
            };
            Mode.Btns = Buttons;
            _modeGo.AddComponent<SessionFrame>().Session = this;   // (Godot _process on the mode: Frame)
            Mode.Configure();
            Mode.BuildStatic();
            World.Sets.GameSets.Dress(id, _modeGo.transform);   // (what the game's place looks like: nothing solid)
            // Godot places a body before it enters the tree, so a query on the first tick already sees the level. Unity
            // (auto sync off) moves a new collider into place only at the next Simulate: without this the first tick's
            // queries see new colliders at a stale pose (paintball's waypoint links, cached on the first bot think,
            // went straight through the house walls and bots looped at a door).
            UnityEngine.Physics.SyncTransforms();
            RigImpl?.ResetFor(Mode);
            ModeLoaded?.Invoke(id);
        }

        // ------------------------------------------------------------------ entities (game.gd:240-309)

        public GdDict<int, IEntity> Entities { get; } = new GdDict<int, IEntity>();
        public GdDict<int, IPlayer> PlayersByPeer { get; } = new GdDict<int, IPlayer>();
        public GdDict<int, InputFrame> Inputs { get; } = new GdDict<int, InputFrame>();

        /// <summary>game.gd:240-247 spawn, with an upright yaw (the IGame signature).</summary>
        public IEntity Spawn(string kind, Vec3 pos, float yaw, SpawnData data)
            => SpawnAt(kind, pos, Quat.CreateFromAxisAngle(Vec3.UnitY, yaw), data.Values);

        /// <summary>game.gd:240-247 spawn(kind, xform, data).</summary>
        public IEntity SpawnAt(string kind, Vec3 pos, Quat rot, GdDict<string, object?> data)
        {
            int id = _nextId;
            _nextId += 1;
            return SpawnAs(id, kind, pos, rot, data);
        }

        /// <summary>An entity id handed out now and spawned later with <see cref="SpawnAs"/> (rules that name their
        /// entities before the engine makes them: Core AvalancheRules.Roll).</summary>
        public int ReserveEid() => _nextId++;

        /// <summary>spawn() with a reserved id.</summary>
        public IEntity SpawnAs(int id, string kind, Vec3 pos, Quat rot, GdDict<string, object?> data)
        {
            var msg = new SpawnMsg { Eid = id, Kind = kind, Pos = pos, Rot = rot, Data = data };
            SpawnLog[id] = msg;
            var n = Make(id, kind, pos, rot, data);
            Bcast(msg, Delivery.Reliable);
            return n;
        }

        void OnSpawnMsg(SpawnMsg m)
        {
            if (Mode != null)   // game.gd:250-253
                Make(m.Eid, m.Kind, m.Pos, m.Rot, m.Data);
        }

        /// <summary>game.gd:256-273 _make.</summary>
        EntityBase Make(int id, string kind, Vec3 pos, Quat rot, GdDict<string, object?> data)
        {
            if (!_kinds.TryGetValue(kind, out var make))
                throw new ArgumentException("no entity kind '" + kind + "' registered");
            var go = new GameObject("E" + id);
            go.SetActive(false);
            go.transform.SetParent(_modeGo!.transform, false);
            go.AddComponent<Rigidbody>();
            var n = make(go);
            go.SetActive(true);   // (Awake now: the Rigidbody is found)
            n.Eid = id;
            n.Game = this;
            n.Setup(data);
            n.Position = pos;   // placed before it is stepped: never at the origin for a step (game.gd:264-267)
            n.Rotation = rot;
            n.ResetInterpolation();
            Entities[id] = n;
            if (n is IPlayer p && data.TryGetValue("peer", out var peer))
                PlayersByPeer[(int)GdVar.Int(peer)] = p;
            if (!_net.IsServer)
                n.MakePuppet();
            return n;
        }

        /// <summary>game.gd:276-286 despawn.</summary>
        public void Despawn(int eid)
        {
            if (!Entities.ContainsKey(eid))
                return;
            SpawnLog.Remove(eid);
            if (Entities[eid] is EntityBase te)
                TapeSys.Forget(te);   // (game.gd: its joints go at the next _check_tape)
            ClientDespawn(eid);
            Bcast(new DespawnMsg { Eid = eid }, Delivery.Reliable);
        }

        /// <summary>game.gd:289-298 _c_despawn.</summary>
        public void ClientDespawn(int eid)
        {
            Entities.TryGetValue(eid, out var n);
            Entities.Remove(eid);
            Snaps.Forget(eid);
            if (n == null)
                return;
            foreach (var pid in PlayersByPeer.Keys())
                if (ReferenceEquals(PlayersByPeer[pid], n))
                    PlayersByPeer.Remove(pid);
            if (n is EntityBase e)
                e.Remove();
        }

        /// <summary>game.gd:301-309 spawn_player.</summary>
        public void SpawnPlayer(int pid)
        {
            if (!_roster.Players.ContainsKey(pid) || PlayersByPeer.ContainsKey(pid) || Mode == null)
                return;
            if (!_kinds.ContainsKey("player"))
                return;   // PlayerBody is phase 2 step 4
            var info = _roster.Players[pid];
            int idx = _roster.Players.Keys().IndexOf(pid);
            var d = PlayerData(pid, info);
            var p = SpawnAt("player", Mode.SpawnPoint(pid, idx), Quat.Identity, d);
            if (p is IPlayer ip)
                Mode.OnPlayerSpawned(ip);
        }

        /// <summary>game.gd:306 / 320 the player's spawn data: peer, name, colour, look, outfit, then the mode's.</summary>
        GdDict<string, object?> PlayerData(int pid, RosterEntry info)
        {
            var outfit = new GdDict<string, object?>();
            foreach (var kv in info.Outfit)
                outfit[kv.Key] = kv.Value;
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = info.Name, ["color"] = PlayerBody.ColorData(info.Color), ["look"] = info.Look, ["outfit"] = outfit };
            foreach (var kv in Mode!.SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            return d;
        }

        /// <summary>game.gd:313-324 _on_look_changed (server, the yard only): a new look or outfit: the body is respawned
        /// where it stands with it. Everywhere else it waits for the next spawn.</summary>
        void OnLookChanged(int pid)
        {
            if (!_net.IsServer || ModeId != "lobby" || Mode == null || !PlayersByPeer.TryGetValue(pid, out var old) || old == null || !_roster.Players.ContainsKey(pid))
                return;
            var f = Vec3.Transform(new Vec3(0, 0, -1), old.Rotation);
            float yaw = (float)Math.Atan2(-f.X, -f.Z);
            var at = old.Position + Vec3.UnitY * 0.1f;
            Despawn(old.Eid);
            var p = SpawnAt("player", at, Quat.CreateFromAxisAngle(Vec3.UnitY, yaw), PlayerData(pid, _roster.Players[pid]));
            if (p is IPlayer ip)
                Mode.OnPlayerSpawned(ip);
            Redressed++;   // (no cloud any more: at the prize cage it filled the buyer's whole screen, and the owner wants no smoke in the house)
        }

        /// <summary>(labs) bodies respawned for a new look or outfit.</summary>
        public int Redressed;

        /// <summary>game.gd:327-335 _on_player_joined: the mode, the spawn log, the body (the announce comes with the
        /// HUD messages).</summary>
        void OnPlayerJoined(int pid)
        {
            if (pid == 1 || Mode == null)
                return;
            _net.ToPeer(pid, new LoadModeMsg { Id = ModeId }, Delivery.Reliable);
            foreach (var kv in SpawnLog)
                _net.ToPeer(pid, kv.Value, Delivery.Reliable);
            SpawnPlayer(pid);
            SendTeamsTo(pid);
            if (LastHud != null)
                _net.ToPeer(pid, new ModeHudMsg { H = LastHud }, Delivery.Reliable);
        }

        /// <summary>When each player was last told that something they asked for came to nothing.</summary>
        readonly Dictionary<int, double> _lostTold = new Dictionary<int, double>();

        /// <summary>Server: what a player asked for came to nothing (FishNetFacade.Lost): their own game can't know, so they're told, once in ten seconds.</summary>
        void OnLost(int pid, FishNetFacade.Loss why)
        {
            double now = StepClock.Elapsed.TotalSeconds;
            if (_lostTold.TryGetValue(pid, out double t) && now - t < 10.0)
                return;
            _lostTold[pid] = now;
            AnnounceTo(pid, why == FishNetFacade.Loss.TooLong ? "That was too much to send in one go, so the host didn't get it."
                : why == FishNetFacade.Loss.TooMany ? "That was too fast for the host. Wait a moment, then try again."
                : "Something went wrong on the host's side and your last action didn't count. Please try again.", false);
        }

        /// <summary>game.gd:342-349 _on_player_left.</summary>
        void OnPlayerLeft(int pid)
        {
            if (PlayersByPeer.TryGetValue(pid, out var p))
                Despawn(p.Eid);
            Inputs.Remove(pid);
            _queues.Remove(pid);
            _catchUp.Remove(pid);
            _steps.Remove(pid);
            _lostTold.Remove(pid);
            FreshInputs.Remove(pid);
            if (Mode != null && State != "results")
                Mode.OnPlayerLeft(pid);
        }

        // ------------------------------------------------------------------ the HUD and teams to the clients

        /// <summary>The mode's last hud() (game.gd hud.last_hud): the host's own copy, a client's from ModeHudMsg.</summary>
        public HudData? LastHud { get; private set; }
        /// <summary>(tests) HUD packets a client got.</summary>
        public int HudGot;
        double _hudT;
        public const double HudInterval = 0.2;   // game.gd:48 HUD_INTERVAL

        /// <summary>game.gd:397-421: every HUD_INTERVAL the mode's hud() (the pre-match screen blanks the clock and lines;
        /// the results card the clock and center) to the host's HUD and every client.</summary>
        void ServerHudTick(double dt)
        {
            _hudT += dt;
            if (_hudT < HudInterval)
                return;
            _hudT = 0.0;
            var h = Mode!.Hud();
            if (State == "intro")
            {
                h.Title = Mode.Title;
                h.Timer = -1.0;
                h.Lines = new List<string>();
                h.Center = "";
                h.Extra.Remove("bars");
            }
            if (State == "results")
            {
                h.Timer = -1.0;
                h.Center = "";
            }
            if (EndVoteT > 0.0 && State != "results")   // game.gd:416-419
            {
                int n = EndVoteVoters();
                h.Lines = new List<string>(h.Lines)
                {
                    GdFormat.F("BACK TO THE YARD?  %d/%d agree (need %d)  ·  %d s  ·  %s to agree", (long)EndVoteYes(), (long)n, (long)(n / 2 + 1), (long)Math.Ceiling(EndVoteT), EndVoteHow()),
                };
                h.Extra["endvote"] = true;
            }
            LastHud = h;
            Bcast(new ModeHudMsg { H = h }, Delivery.Unreliable);
        }

        readonly Dictionary<int, int> _teamSent = new Dictionary<int, int>();
        /// <summary>A client's view of every player's team (from TeamsMsg), applied to the bodies it has.</summary>
        public readonly Dictionary<int, int> ClTeams = new Dictionary<int, int>();

        /// <summary>Player teams that changed since the last send go to every client (Godot synced player.team).</summary>
        void ServerTeamsTick()
        {
            List<(int, int)>? ch = null;
            foreach (var kv in PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid)
                    continue;
                if (_teamSent.TryGetValue(kv.Key, out var t) && t == p.Team)
                    continue;
                _teamSent[kv.Key] = p.Team;
                (ch ??= new List<(int, int)>()).Add((kv.Key, p.Team));
            }
            if (ch != null)
                Bcast(new TeamsMsg { T = ch }, Delivery.Reliable);
        }

        void SendTeamsTo(int pid)
        {
            var all = new List<(int, int)>();
            foreach (var kv in PlayersByPeer)
                if (kv.Value is PlayerBody p && p.Valid)
                    all.Add((kv.Key, p.Team));
            _net.ToPeer(pid, new TeamsMsg { T = all }, Delivery.Reliable);
        }

        /// <summary>A client: the server's teams onto the bodies (a body that spawns later gets it on the next tick).</summary>
        void ApplyClTeams()
        {
            foreach (var kv in ClTeams)
                if (PlayersByPeer.TryGetValue(kv.Key, out var ip) && ip is PlayerBody p && p.Valid && p.Team != kv.Value)
                    p.Team = kv.Value;
        }

        /// <summary>game.gd:1113-1117 _bcast: every registered, connected peer but 1.</summary>
        void Bcast<T>(T msg, Delivery d) where T : INetMessage
        {
            if (_net.IsServer)
                _net.ToSome(NotLocal, msg, d);
        }

        static readonly Func<int, bool> NotLocal = pid => pid != 1;

        // ------------------------------------------------------------------ IGame (the rest)

        public bool IsServer => _net.IsServer;
        public INetFacade Net => _net;
        public IRoster Roster => _roster;
        public GodotGlobalRandom Rng { get; }
        /// <summary>game.gd replay_level: the level a reload of the same mode builds ("" = the mode's own pick).</summary>
        public string ReplayLevel { get; set; } = "";
        /// <summary>scripts/teams.gd's static history: one planner per server.</summary>
        public readonly Core.Teams.TeamPlanner TeamsPlanner = new Core.Teams.TeamPlanner();

        /// <summary>Net.players as {peer: name} (teams.gd reads players[pid].name).</summary>
        public GdDict<int, string> RosterNames()
        {
            var d = new GdDict<int, string>();
            foreach (var kv in _roster.Players)
                d[kv.Key] = kv.Value.Name;
            return d;
        }
        public ICameraRig? Rig => RigImpl;
        public IHud? Hud => null;
        public IPrematch? Prematch => PrematchN;
        public IPhysicsQuery Physics { get; }
        /// <summary>The modes this build has (the lobby's vote lists them).</summary>
        public IModeRegistry Modes => _modes;
        /// <summary>The session's own PhysX scene (the kinematic mover casts against it).</summary>
        public PhysicsScene PhysicsScene => _phys;
        /// <summary>hud.gd:436-438 blocking(): a menu is open (the vote menu), so the game sends no movement.</summary>
        public Func<bool>? UiBlocking;
        public Bots.IBotDriver Bots => throw new NotImplementedException("bots: phase 2 step 9");
        /// <summary>game.gd:1120-1130 announce: everyone's screen (the host's own too) and the log.</summary>
        public void Announce(string text, bool big = false)
        {
            _roster.LogLine("(announce) " + text);
            if (_net.IsServer)
            {
                Bcast(new AnnounceMsg { Text = text, Big = big }, Delivery.Reliable);
                if (_net.HasLocalPlayer)
                    Announced?.Invoke(text, big);
            }
        }

        /// <summary>A line for this peer's screen (text, big).</summary>
        public event Action<string, bool>? Announced;

        /// <summary>Server: part.gd note / to_peer "_c_note": a banner on ONE player's screen (the host's own directly).</summary>
        public void AnnounceTo(int pid, string text, bool big)
        {
            if (!_net.IsServer)
                return;
            if (pid == _net.MyId)
            {
                if (_net.HasLocalPlayer)
                    Announced?.Invoke(text, big);
            }
            else if (_roster.Players.ContainsKey(pid))
                _net.ToPeer(pid, new AnnounceMsg { Text = text, Big = big }, Delivery.Reliable);
        }
        /// <summary>(labs) effects asked for here, by kind.</summary>
        public readonly GdDict<string, int> FxAsked = new GdDict<string, int>();

        /// <summary>game.gd:1073-1077 fx: a one-shot effect on every peer that draws (FxTable: the effect packs' particles
        /// when installed; without them nothing draws, as before). Visual only.</summary>
        public void Fx(string kind, Vec3 pos, double size = 1.0)
        {
            FxAsked[kind] = FxAsked.Get(kind, 0) + 1;
            if (!_net.IsServer)
            {
                World.FxTable.Play(kind, pos, size, ModeId);   // (a client's own view effect: here only)
                return;
            }
            if (!_roster.Dedicated)
                World.FxTable.Play(kind, pos, size, ModeId);
            Bcast(new FxMsg { Kind = kind, Pos = pos, Size = (float)size }, Delivery.Unreliable);
        }
        /// <summary>game.gd:1087-1101 sfx: a sound only, on every peer (Audio.at); toPid &gt; 0: only that player, 2D.</summary>
        public void Sfx(string evt, Vec3 pos, double size = 1.0, double pitch = 1.0, int toPid = 0)
        {
            if (toPid > 0)
            {
                if (toPid == 1 || toPid == _net.MyId)
                {
                    if (!_roster.Dedicated)
                        Audio.AudioSystem.Ui(evt, size);
                }
                else if (_net.IsServer)
                    _net.ToPeer(toPid, new SfxMsg { Ev = evt, Pos = pos, Size = (float)size, Pitch = (float)pitch, Ui = true }, Delivery.Unreliable);
                return;
            }
            if (!_roster.Dedicated)
                Audio.AudioSystem.At(evt, pos, size, pitch);
            Bcast(new SfxMsg { Ev = evt, Pos = pos, Size = (float)size, Pitch = (float)pitch }, Delivery.Unreliable);
        }
        /// <summary>game.gd:1132-1135 set_board: the lobby's Hall of Fame board on every peer (this one's too; the lobby
        /// resends it every 2 s for late joiners, lobby.gd:199-202).</summary>
        public void SetBoard(string text)
        {
            if (!_net.IsServer)
                return;
            ShowBoard(text);
            Bcast(new BoardMsg { Text = text }, Delivery.Reliable);
        }

        /// <summary>The board text this peer was last given ("" = none yet).</summary>
        public string BoardText { get; private set; } = "";

        /// <summary>game.gd:1138-1144 _c_board: the mode's board shows it (the yard's "Board" label).</summary>
        void ShowBoard(string text)
        {
            BoardText = text;
            Mode?.ShowBoard(text);
        }
        /// <summary>game.gd:913-918 vehicles: every vehicle entity.</summary>
        public IReadOnlyList<IVehicle> Vehicles()
        {
            var o = new List<IVehicle>();
            foreach (var kv in Entities)
                if (kv.Value is VehicleBody v && v.Valid)
                    o.Add(v);
            return o;
        }
        // ------------------------------------------------------------------ duct tape (game.gd:924-1066, S-TAPE-01)

        /// <summary>The tape joints (server).</summary>
        public World.TapeSystem TapeSys { get; }

        /// <summary>game.gd:924-948 tape: weld a to b (flex from the mode's TapeFlexDeg), the "tape" fx, mode.OnTape.</summary>
        public void Tape(IEntity a, IEntity b, int by = 0)
        {
            if (!(a is EntityBase ea) || !(b is EntityBase eb) || Mode == null)
                return;
            var j = TapeSys.Tape(ea, eb, Mode.TapeFlexDeg, by);
            if (j == null)
                return;
            Fx("tape", j.At, 1.0);
            Mode.OnTape(a, b, by);
        }

        /// <summary>game.gd:999-1010 untape: every joint on a goes; by = who ripped it (0 = snapped / cleaned up).</summary>
        public void Untape(IEntity a, int by = 0)
        {
            if (!(a is EntityBase ea))
                return;
            int n = TapeSys.Untape(ea);
            if (n > 0)
            {
                Fx("poof", a.Position, 0.5);
                if (by != 0 && Mode != null)
                    Mode.OnUntape(a, by);
            }
        }

        public bool TapedTogether(IEntity a, IEntity b) => a is EntityBase ea && b is EntityBase eb && TapeSys.TapedTogether(ea, eb);

        /// <summary>game.gd:1025-1065 _check_tape with its snap: poof, the announce, mode.OnTapeSnap.</summary>
        void CheckTape(double dt)
        {
            var mode = Mode!;
            TapeSys.Check(dt, mode.TapeSnapLoad, mode.TapeSnapTime, (a, b, at) =>
            {
                Fx("poof", at, 0.8);
                Announce("*RRRIP* The tape snapped! (tape both ends)");
                mode.OnTapeSnap(a, b);
            });
        }
    }
}
