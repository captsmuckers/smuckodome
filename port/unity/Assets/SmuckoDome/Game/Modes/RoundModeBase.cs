using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Modes
{
    /// <summary>
    /// scripts/modes/round_mode.gd: the base for best-of-N games (22 add-on games extend it). The machine itself is
    /// Core.Modes.RoundMachine (engine-free, golden/property tested); this class wires it to the game and exposes the
    /// overridable hooks of round_mode.gd:6-26 as virtual methods. A game overrides only these hooks and calls the
    /// helper methods (EndRound, AddPoints, Everyone, AliveIds, IsIt...).
    /// </summary>
    public abstract class RoundModeBase : ModeBase, IRoundGame, IRoundHost
    {
        /// <summary>The game's META table (games/&lt;id&gt;/game.gd const META). Every round game must return one.</summary>
        public abstract ModeMeta Meta { get; }

        /// <summary>The round machine (made in Configure from Meta.Type and Title).</summary>
        public RoundMachine Rounds = null!;

        // ---- config shortcuts (round_mode.gd:63-77)
        public double RoundTime { get => Rounds.RoundTime; set => Rounds.RoundTime = value; }
        public bool QuietGo { get => Rounds.QuietGo; set => Rounds.QuietGo = value; }
        public bool CountdownFreeze { get => Rounds.CountdownFreeze; set => Rounds.CountdownFreeze = value; }
        public bool TieRound { get => Rounds.TieRound; set => Rounds.TieRound = value; }
        public int RoundN => Rounds.RoundN;
        public double RoundLeft => Rounds.RoundLeft;
        static readonly System.Reflection.PropertyInfo RoundLeftProp = typeof(RoundMachine).GetProperty(nameof(RoundMachine.RoundLeft))!;
        /// <summary>round_mode.gd round_left is a plain var games write (driveway_hockey: the goal pause stops the clock,
        /// overtime adds 20 s). Core RoundMachine.RoundLeft has a private setter: written through reflection until Core
        /// gets a public one (TODO-CORE).</summary>
        static readonly System.Reflection.FieldInfo ItsField = typeof(RoundMachine).GetField("_its", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        /// <summary>round_mode.gd _its is a var games overwrite in their _pick_its (driveway_avalanche's labs pick the IT).
        /// Core RoundMachine has no pick_its hook: set through reflection until it does (TODO-CORE).</summary>
        public void SetIts(List<int> its) => ItsField.SetValue(Rounds, new List<int>(its));
        /// <summary>round_mode.gd _pick_its.</summary>
        public void PickIts() => Rounds.PickIts();
        /// <summary>Everyone to their round spawn (round_mode.gd _next_round's respawn loop).</summary>
        public void RespawnAllForRound() => ((IRoundHost)this).RespawnAllForRound();

        public double RoundLeftVar
        {
            get => Rounds.RoundLeft;
            set => RoundLeftProp.SetValue(Rounds, value);
        }
        public RoundPhase Phase => Rounds.Phase;
        public bool SuddenDeath => Rounds.SuddenDeath;
        public bool Overtime => Rounds.Overtime;
        public GdDict<int, double> RoundPoints => Rounds.RoundPoints;
        public GdDict<int, long> RoundWins => Rounds.RoundWins;
        /// <summary>round_mode.gd:102-103 format(): META type.</summary>
        public string Format() => Meta.Type;

        /// <summary>Sets Title from META (round_mode.gd:106-114) and creates the machine. Subclasses that override
        /// Configure must call base.Configure() FIRST, then set RoundTime etc.</summary>
        public override void Configure()
        {
            Title = Meta.Name != "" ? Meta.Name : Title;
            Scoring = new ModeScoring(this);
            Rounds = new RoundMachine(this, this, Scoring, Meta.Type, Title, Game.Rng);
        }

        // ---- hooks a game overrides (round_mode.gd:117-196)
        public virtual void SetupRound(int n) { }
        public virtual void RoundTick(double dt) { }
        public virtual List<int> TimeoutWinners() => Rounds.DefaultTimeoutWinners();
        public virtual bool OvertimeBegin(List<int> tied) => false;
        /// <summary>round_mode.gd:153-165: the tied player closest to OvertimeCenter() on the floor plane.</summary>
        public virtual List<int> OvertimePick(List<int> tied)
        {
            int best = 0;
            double bd = double.PositiveInfinity;
            var c = OvertimeCenter();
            foreach (int pid in tied)
            {
                if (!Game.PlayersByPeer.TryGetValue(pid, out var p) || p == null)
                    continue;
                double d = new System.Numerics.Vector2(p.Position.X - c.X, p.Position.Z - c.Z).Length();
                if (d < bd)
                {
                    bd = d;
                    best = pid;
                }
            }
            return best != 0 ? new List<int> { best } : new List<int>();
        }
        public virtual Vec3 OvertimeCenter() => SpawnCenter;
        /// <summary>null = stays where they are.</summary>
        public virtual Vec3? BenchSpot(IPlayer p) => null;
        public virtual bool FreezeInCountdown(int pid) => Rounds.CountdownFreeze;
        public virtual Vec3 RoundSpawn(int pid, int i) => SpawnPoint(pid, i);
        public virtual List<string> RoundLines() => new List<string>();
        public virtual string RoundBanner() => GdFormat.F("ROUND %d", (long)Rounds.RoundN);
        public virtual void PracticeReset() { }
        public virtual void RecomputeTarget() { }
        public virtual List<string> ExtraResults() => new List<string>();
        public virtual List<int> AliveIds() => Everyone();
        /// <summary>round_mode.gd:194-196 default bot_input (games override it with real bot AI).</summary>
        public override InputFrame? BotInput(int pid, double t) => BotRules.RoundDefault(pid, t);

        // ---- helpers for games (round_mode.gd:199-298)
        public void EndRound(List<int> winners) => Rounds.EndRound(winners);
        public void AddPoints(int pid, double n) => Rounds.AddPoints(pid, n);
        public void CreditHelper(int pid) => Rounds.CreditHelper(pid);
        public bool InRound(int pid) => Rounds.InRound(pid);
        public override List<int> Everyone() => Rounds.Everyone();
        public List<int> BenchedIds() => Rounds.BenchedIds();
        public List<int> ItIds() => Rounds.ItIds();
        public bool IsIt(int pid) => Rounds.IsIt(pid);
        public List<int> CrowdIds() => Rounds.CrowdIds();
        public int RoundCount() => Rounds.RoundCount();
        /// <summary>round_mode.gd:411-418 level_seed_for (LEVEL setting, LevelSeed.pick).</summary>
        public long LevelSeedFor(string prefix, GdDict<string, object?>? opts = null) => throw new NotImplementedException();

        // ---- ModeBase overrides that route to the machine (round_mode.gd:303-675)
        public override SpawnData SpawnData(int pid) => Format() == MatchFormat.Teams ? TeamSpawnData(pid) : new SpawnData();
        public override void ServerStart() => Rounds.Start();
        /// <summary>round_mode.gd:440-500 server_tick: (bots: the game drives its own; labs: the tests) then the machine.</summary>
        public override void ServerTick(double dt) => Rounds.Tick(dt);
        public override void OnPlayerLeft(int pid) => Rounds.OnPlayerLeft(pid);
        public override bool IsOver() => Rounds.IsOver;
        public override string ResultsText() => Rounds.ResultsText(ExtraResults());
        public override GdDict<int, double> MvpTiebreak() => !Rounds.MatchPoints.IsEmpty ? Rounds.MatchPoints : base.MvpTiebreak();
        public override GdDict<int, double> ResultsRank()
        {
            var o = new GdDict<int, double>();
            foreach (var kv in Rounds.ConnectedWins())
                o[kv.Key] = kv.Value;
            return o;
        }
        public override string ResultsUnit() => Rounds.ResultsUnit();
        public override List<int> TeamScore() => Rounds.TeamScore();
        public override HudData Hud() => Rounds.Hud(RoundLines());
        public override string VoiceFx(int pid) => Rounds.VoiceFx(pid) ?? base.VoiceFx(pid);
        public override Vec3 UnstuckPoint(IPlayer p) => throw new NotImplementedException();
        public override string DebugSummary(IPlayer p) => Rounds.DebugSummary(p.PeerId);

        // ---- IRoundHost (the machine's view of the game), implemented in phase 3
        List<int> IRoundHost.PeersWithBodies()
        {
            var o = new List<int>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null)
                    o.Add(kv.Key);
            return o;
        }
        object? IRoundHost.Setting(string id) => Setting(id);
        bool IRoundHost.IsAway(int pid) => IsAway(pid);
        void IRoundHost.Announce(string text, bool big) => Game.Announce(text, big);
        void IRoundHost.RespawnAllForRound()
        {
            int i = 0;
            foreach (var p in Game.PlayersByPeer.Values())
            {
                Respawn(p, RoundSpawn(p.PeerId, i) + new Vec3(0, 0.5f, 0));
                i++;
            }
        }
        void IRoundHost.SetFrozen(int pid, bool frozen)
        {
            if (Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null)
                p.Frozen = frozen;
        }
        void IRoundHost.SetBenched(int pid, bool benched)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var p) || p == null)
                return;
            p.Eliminated = benched;
            p.Benched = benched;
            if (benched && BenchSpot(p) is Vec3 at)
                Respawn(p, at);
        }
        bool IRoundHost.ShortRounds => Game.Roster.ShortRounds;
        string IRoundHost.Lab => Game.Roster.Lab;
        // IRoundHost.TeamOf / TeamIds: ModeBase.TeamOf(pid) and ModeBase.TeamIds(t) implement them.
        bool Core.Modes.IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool Core.Modes.IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool Core.Modes.IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool Core.Modes.IRosterView.InLab => Game.Roster.Lab != "";
        string Core.Modes.IRosterView.NameOf(int pid) => PNameOf(pid);
    }
}
