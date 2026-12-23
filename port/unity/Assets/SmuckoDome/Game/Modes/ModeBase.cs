using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Records;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Modes
{
    /// <summary>
    /// The base of every mode: scripts/modes/mode.gd (a Node3D in Godot; here a MonoBehaviour on the "Mode" GameObject
    /// that GameSession creates per match; the level is built under its transform and entities are its children).
    ///
    /// The split is the same as in Godot (mode.gd:2-3): <see cref="BuildStatic"/> runs on EVERY peer and must be
    /// deterministic (same seed, same level); everything else runs on the server only. Client-side drawing goes in
    /// <see cref="ClientFrame"/> (Godot _process on a client) and reads state the server sent.
    ///
    /// Port rule: a GDScript mode becomes a subclass; each GDScript override becomes an override of the method with the
    /// same name in PascalCase. Defaults below are the GDScript defaults: a body that only returns a value is copied
    /// here; a body with logic forwards to <see cref="Scoring"/> (Core) or is marked NotImplemented for the phase-3 card.
    /// All positions are Godot space (System.Numerics.Vector3), see CONVENTIONS "Coordinates".
    /// </summary>
    public abstract class ModeBase : MonoBehaviour, IButtonHandler
    {
        // ------------------------------------------------------------------ colours (mode.gd:6-16)
        public static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f);
        public static readonly Rgba Asphalt = new Rgba(0.22f, 0.22f, 0.24f);
        public static readonly Rgba Wall = new Rgba(0.93f, 0.88f, 0.78f);
        public static readonly Rgba WallSee = new Rgba(0.93f, 0.88f, 0.78f, 0.45f);
        public static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f);
        public static readonly Rgba DarkWood = new Rgba(0.32f, 0.2f, 0.12f);
        public static readonly Rgba White = new Rgba(0.95f, 0.95f, 0.95f);
        public static readonly Rgba Black = new Rgba(0.08f, 0.08f, 0.08f);
        public static readonly Rgba Water = new Rgba(0.3f, 0.6f, 1.0f, 0.6f);

        // ------------------------------------------------------------------ config (mode.gd:18-60); set in the subclass constructor-equivalent Configure()
        public IGame Game = null!;
        public string Title = "MODE";
        public string Blurb = "";
        public double KillY = -12.0;
        public Vec3 CamOffset = new Vec3(0, 11, 10);
        public bool CamFixed;
        /// <summary>mode.gd cursor_mode: the mouse stays free while playing (you aim with it; artillery).</summary>
        public bool CursorMode;
        public double CamDist = 7.5;
        /// <summary>mode.gd cam_dist_max (camera_rig.gd:110): how far the wheel may zoom out.</summary>
        public double CamDistMax = 16.0;
        public double CamPitch = -22.0;
        public double CamYaw;
        /// <summary>"party" | "shooter" | "platformer" (scripts/feel/profiles.gd).</summary>
        public string MoveProfile = "party";
        public Vec3 CamFocus;
        public Vec3 SpawnCenter = new Vec3(0, 1.5f, 0);
        /// <summary>mode.gd:33: -1 = no clock; the base ServerTick counts it down; IsOver when it hits 0.</summary>
        public double TimeLeft = -1.0;
        public bool AllowTape;
        public bool AllowPlace = true;
        /// <summary>mode.gd:51 feel_off: "jump", "upright", "shadow".</summary>
        public List<string> FeelOff = new List<string>();
        public double TapeFlexDeg;
        public double TapeSnapLoad;
        public double TapeSnapTime = 0.4;
        /// <summary>mode.gd:55 teams: peer -&gt; 0/1.</summary>
        public GdDict<int, int> Teams = new GdDict<int, int>();
        /// <summary>mode.gd:619 team_plan (scripts/teams.gd), set before ServerStart.</summary>
        public GdDict<int, int> TeamPlan = new GdDict<int, int>();
        public bool Practicing;
        /// <summary>mode.gd:60 net_zones: interest areas for snapshots (the yard / casino only).</summary>
        public bool NetZones;
        /// <summary>mode.gd:224 play_areas: hard-wall boxes (wall audit).</summary>
        public List<Aabb> PlayAreas = new List<Aabb>();
        /// <summary>mode.gd:498 results_format ("" = META type).</summary>
        public string ResultsFormat = "";
        /// <summary>NEW, transitional: the mode runs game.gd _check_falls itself, so GameSession's check skips it (no
        /// double OnPlayerFell / OnPropFell). False everywhere once the mode-local copies are gone.</summary>
        public bool HandlesOwnFalls;
        /// <summary>NEW, transitional: props pass player-only barriers (Build.Barrier, WallIn), as Godot's props do (their
        /// collision_mask 1 leaves out the barriers' layer 2). Off by default until every mode's labs are checked with it
        /// (Bumper's bumper_stages changes); Fire Wars sets it (molotovs fly over the street's fence).</summary>
        public bool PropsPassBarriers;
        /// <summary>NEW: own-player movement prediction for this mode (feel guide tier 2; off until a mode is tuned for it).</summary>
        public bool PredictMovement;

        /// <summary>Awards, scores, lives, MVP and match pay (mode.gd:302-557 without the engine parts).</summary>
        public ModeScoring Scoring = null!;

        /// <summary>Called once right after the component is created, before BuildStatic (the GDScript _init).
        /// Set the config fields here.</summary>
        public virtual void Configure() { }

        /// <summary>Another mode is about to be built (every peer): give back what this one changed for everybody, the scene's light above
        /// all. Its OnDestroy comes only after the next one stands, which would then have saved this one's light as the usual one.</summary>
        public virtual void Leaving() { }

        // ------------------------------------------------------------------ lifecycle (mode.gd:75-93)
        /// <summary>Every peer: build the level (deterministic).</summary>
        public virtual void BuildStatic() { }
        /// <summary>Server: the match starts.</summary>
        public virtual void ServerStart() { }
        /// <summary>Server: one physics tick (60 Hz). Base: counts TimeLeft down (mode.gd:83-85).</summary>
        public virtual void ServerTick(double dt) { if (TimeLeft > 0.0) TimeLeft = Math.Max(0.0, TimeLeft - dt); }
        /// <summary>The host of a live game: its pictures are made once a picture, in <see cref="ClientFrame"/>, as a client's are (made at the ticks they stood
        /// still every other picture at 120 a second). Where the ticks are run by hand (tests, films) they go with those.</summary>
        protected bool HostFrames => Game is GameSession g && g.TickClock != null && !Game.Roster.Dedicated;
        /// <summary>Every client frame (Godot _process on the mode, client side): draw from received state.</summary>
        public virtual void ClientFrame(double dt) { }
        /// <summary>game.gd:1138-1144 _c_board: the server's board text for a "Board" label (the yard's Hall of Fame).</summary>
        public virtual void ShowBoard(string text) { }
        public virtual bool IsOver() => TimeLeft == 0.0;
        public virtual string ResultsText() => "";

        // ------------------------------------------------------------------ pre-match (mode.gd:96-129)
        public virtual double PracticeTime() => 300.0;
        /// <summary>mode.gd:107-111 setting(id): the settled value on the server, the schema default elsewhere.</summary>
        /// <summary>mode.gd:107-111 setting(id): the pre-match value on the server, else the schema default.
        /// TODO-L2 (step 10): the pre-match store; until then null = the caller's default.</summary>
        public object? Setting(string id)
        {
            if (SettingOverride != null && SettingOverride.TryGetValue(id, out var v))
                return v;
            // mode.gd:107-111: the server reads what the group settled on when the store is open for this mode
            if (Game != null && Game.IsServer && Game.Prematch != null && Game is GameSession gsm && Game.Prematch.StoreModeId == gsm.ModeId)
                return Game.Prematch.Value(id);
            return null;
        }
        /// <summary>Labs / the pre-match (step 10): setting values for this mode load.</summary>
        public GdDict<string, object?>? SettingOverride;
        /// <summary>mode.gd:116-117.</summary>
        public bool IsAway(int pid) => Game.Prematch != null && Game.Prematch.IsAway(pid);
        public virtual string LevelKey() => "";
        public virtual List<Vec3> FlyoverPath() => new List<Vec3>();

        // ------------------------------------------------------------------ HUD, spawning, events (mode.gd:132-202)
        public virtual HudData Hud() => new HudData { Title = Title, Timer = TimeLeft };
        /// <summary>The mode draws its own top bar (pb_ui.gd _hide_defaults): the shared HUD (Game.UI.ModeHudView) leaves out
        /// the title, clock, lines and bars.</summary>
        public virtual bool OwnTopBar => false;
        /// <summary>The mode shows its own start (Kart's start lights): no GO! text when the pre-match lets go.</summary>
        public virtual bool StartsItself => false;
        static readonly SmuckoDome.Game.UI.ModeHudPanel[] NoPanels = new SmuckoDome.Game.UI.ModeHudPanel[0];
        /// <summary>The mode's own HUD panels (client side; Game.UI.ModePanels in UiRoot mounts them while this mode is
        /// active and unmounts them on a mode change). Called once per mount.</summary>
        public virtual IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels() => NoPanels;
        /// <summary>Something of the mode's own over the whole picture and its HUD, under the menus and cards (null: nothing).</summary>
        public virtual UnityEngine.UIElements.VisualElement? Cover => null;
        /// <summary>How far (reference px) the bottom prompt sits up, over the mode's own bottom panels.</summary>
        public virtual float PromptLift => 0f;
        public virtual Vec3 SpawnPoint(int pid, int idx) => SpawnCenter + new Vec3((idx % 4) * 1.3f - 1.95f, 0, (idx / 4) * 1.3f);
        public virtual void OnPlayerSpawned(IPlayer p) { }
        public virtual void OnPlayerLeft(int pid) { }
        public virtual void OnPlayerFell(IPlayer p) => Respawn(p);
        public virtual void OnPropFell(IProp prop) => Game.Despawn(prop.Eid);
        public virtual void OnPropDamaged(IProp prop, double dollars, int who)
        {
            if (who != 0) Scoring.DamageBy[who] = Scoring.DamageBy.Get(who, 0.0) + dollars;
        }
        public virtual void OnPropJolt(IProp prop, double dv) { }
        public virtual void OnSlap(IPlayer a, IEntity b) { }
        public virtual void OnTape(IEntity a, IEntity b, int by) { }
        public virtual void OnUntape(IEntity a, int by) { }
        public virtual void OnTapeSnap(IEntity a, IEntity b) { }
        public virtual void OnTool(IPlayer p, IEntity tool, double dt) { }
        public virtual void OnShove(IPlayer a, IPlayer b) { }
        public virtual void OnPaddle(IPlayer p, IVehicle v, int synced) { }
        /// <summary>vehicle.gd:430: a mode drives a vehicle itself (games/bumper's yoga balls); true = handled, the preset
        /// drive is skipped.</summary>
        public virtual bool VehicleStep(VehicleBody v, double dt) => false;
        /// <summary>camera_rig.gd:166-169 chase_cam: run the camera for my body seated in v this frame (true: done; false: the
        /// rig's default drift behind the vehicle). S-CAM-VEH, P4-KART-28.</summary>
        public virtual bool ChaseCam(SmuckoDome.Game.Camera.IChaseRig rig, IVehicle v, double dt) => false;
        public virtual void OnSplat(IProp prop, IEntity body) { }
        public virtual SpawnData SpawnData(int pid) => new SpawnData();
        /// <summary>CLAUDE.md "prompt_for(player)": the key-chip prompt shown at the crosshair ("" = none).</summary>
        public virtual string PromptFor(IPlayer p) => "";
        /// <summary>camera_rig.gd:177-187 (opt-in) cam_bounds(focus): the room the orbit view belongs in (size zero = none):
        /// the pivot stays inside it and the arm never leaves it (Floor Is Lava's closed rooms).</summary>
        public virtual SmuckoDome.Core.Gd.Aabb CamRoom(Vec3 focus) => default;
        /// <summary>How far the orbit camera may be from its pivot along dir (unit), at most len: something that's in its way and has no
        /// collider (the yard's garage roof).</summary>
        public virtual float CamArm(Vec3 from, Vec3 dir, float len) => len;
        /// <summary>The camera is indoors here (a cam room, or a mode's own rooms such as the casino): it keeps
        /// CameraRig.SideClear off the walls beside it.</summary>
        public virtual bool CamIndoors(Vec3 focus) => CamRoom(focus).Size != Vec3.Zero;
        /// <summary>mode.gd tab_card(): this mode's own how-to-play card for Tab (null: the META card, TabCardData.For).
        /// Client side; built from what the client knows (a seeded level's name, the table you're at).</summary>
        public virtual TabCardData? TabCard() => null;

        // Carry hooks (mode.gd:39-46). PlacePlan: null = use the ghost; empty = no placing; else the mode's own spot.
        public virtual PlacePlan? PlacePlanFor(IPlayer p, IEntity t) => null;
        public virtual void OnPlaced(IPlayer p, IEntity t) { }
        public virtual void OnCatch(IPlayer p, IEntity t) { }
        public virtual void OnGrab(IPlayer p, IEntity t) { }
        public virtual void OnRelease(IPlayer p, IEntity t, bool thrown) { }
        /// <summary>true = handled; false = the free "place + tape" (only with AllowTape).</summary>
        public virtual bool OnUseHeld(IPlayer p, IEntity t) => false;
        /// <summary>A mode may remap controller buttons before the input is sent (game.gd:665-666).</summary>
        public virtual Buttons LocalInputBits(Buttons b) => b;
        /// <summary>A mode with controls of its own reads them here (Kart): the stick (x right, y back) and the buttons it sends.</summary>
        public virtual void LocalDrive(SmuckoDome.Game.Input.GameControls.Driving d, ref System.Numerics.Vector2 raw, ref int bits) { }
        /// <summary>Bots: what a bot presses (round_mode.gd:13, bots.gd:128-141). null = this mode has no bot AI (wander).</summary>
        public virtual InputFrame? BotInput(int pid, double t) => null;

        // ------------------------------------------------------------------ interest zones (mode.gd:57-68)
        public virtual string NetZone(IEntity e) => "";
        public virtual string PeerZone(int pid) => "";

        // ------------------------------------------------------------------ helpers (mode.gd:207-299)
        /// <summary>Respawn into the ground is lifted out under the soft depenetration cap (EntityBase.SoftSettleIfBuried):
        /// Jolt corrects that overlap by position, PhysX's default 10 m/s lift flings the body (port/PHASE2.md, Neighbor
        /// Siege depenetration). Per mode, where Godot respawns into the ground on purpose: as a default it moves the
        /// chaotic labs (critter_balance: big critters respawned at y 1.0 are lifted differently).</summary>
        protected bool SoftRespawns;
        /// <summary>mode.gd:207-215 respawn: leave the vehicle, teleport to `where` (default a random spawn point + 0.5 up),
        /// zero velocities. The random index uses the global generator (randi() % 4).</summary>
        /// <summary>mode.gd:207-215 respawn (vehicles: phase 3).</summary>
        public void Respawn(IPlayer p, Vec3? where = null)
        {
            if (p is PlayerBody seated && seated.SeatedIn is VehicleBody sv && sv.Valid)
                sv.Remove(seated, false);   // mode.gd:208-209: out of the vehicle first
            var pos = where ?? SpawnPoint(p.PeerId, (int)(Game.Rng.Randi() % 4)) + new Vec3(0, 0.5f, 0);
            p.Position = pos;
            p.Rotation = System.Numerics.Quaternion.Identity;
            p.Velocity = Vec3.Zero;
            p.AngularVelocity = Vec3.Zero;
            if (p is PlayerBody pb)
            {
                pb.PlacedQuietly();   // (put there: a respawn a step away sounded as a crash)
                pb.ResetMotion(pos);
                if (SoftRespawns)
                    pb.SoftSettleIfBuried();   // (a spot in the ground: lifted out, not flung)
            }
        }
        /// <summary>mode.gd:227-244 wall_in: invisible player walls round lo..hi (call from BuildStatic).</summary>
        public void WallIn(Vec3 lo, Vec3 hi, double height = 45.0, bool floor = false, bool solid = false)
        {
            float th = 1f;
            var c = (lo + hi) * 0.5f;
            float sx = hi.X - lo.X, sz = hi.Z - lo.Z;
            float y = lo.Y + (float)height * 0.5f;
            for (int k = 0; k < 4; k++)
            {
                bool alongX = k < 2;
                float s = k % 2 == 0 ? -1f : 1f;
                var size = alongX ? new Vec3(sx + 2f * th, (float)height, th) : new Vec3(th, (float)height, sz + 2f * th);
                var pos = alongX ? new Vec3(c.X, y, c.Z + s * (sz * 0.5f + th * 0.5f)) : new Vec3(c.X + s * (sx * 0.5f + th * 0.5f), y, c.Z);
                if (solid) World.Build.Collider(transform, size, pos);
                else World.Build.Barrier(transform, size, pos);
            }
            if (floor)
                World.Build.Collider(transform, new Vec3(sx, 1f, sz), new Vec3(c.X, lo.Y - 0.5f, c.Z));
            PlayAreas.Add(new Aabb(lo, new Vec3(sx, (float)height, sz)));
        }
        /// <summary>mode.gd:248-250.</summary>
        public void WallInLevel(double margin = 1.0, bool floor = false) => throw new NotImplementedException();
        /// <summary>mode.gd:255-273 level_box: the box round every static collider built so far.</summary>
        public Aabb LevelBox() => throw new NotImplementedException();
        /// <summary>mode.gd:276-280 reset_prop: teleport upright, zero velocities.</summary>
        public void ResetProp(IProp prop, Vec3 pos)
        {
            prop.Position = pos;
            prop.Rotation = System.Numerics.Quaternion.Identity;
            prop.Velocity = Vec3.Zero;
            prop.AngularVelocity = Vec3.Zero;
        }
        /// <summary>mode.gd:283-287 pname_of.</summary>
        /// <summary>mode.gd:283-288 pname_of: the roster name, else the body's (a filler bot), else "someone".</summary>
        public string PNameOf(int pid)
        {
            if (Game.Roster.Players.TryGetValue(pid, out var e))
                return e.Name;
            if (Game.PlayersByPeer.TryGetValue(pid, out var b) && b != null && b.PName != "")
                return b.PName;
            return "someone";
        }
        /// <summary>mode.gd:290-295 players(): live bodies.</summary>
        /// <summary>mode.gd:290-295 players(): every body, in players_by_peer order.</summary>
        public List<IPlayer> Players()
        {
            var o = new List<IPlayer>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null)
                    o.Add(kv.Value);
            return o;
        }
        public static bool InBox(Vec3 p, Vec3 lo, Vec3 hi)
            => p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y && p.Z >= lo.Z && p.Z <= hi.Z;
        /// <summary>mode.gd:347-349 furniture: spawn a valuable prop.</summary>
        public IProp Furniture(string pname, SpawnData d, Vec3 pos, double yawDeg = 0.0) => throw new NotImplementedException();
        /// <summary>mode.gd:513-517 everyone (peer ids with a body). RoundModeBase narrows it to the round.</summary>
        public virtual List<int> Everyone() => throw new NotImplementedException();
        /// <summary>mode.gd:520-525 team_ids.</summary>
        public List<int> TeamIds(int t)
        {
            var o = new List<int>();
            foreach (var kv in Teams)
                if (kv.Value == t && Game.PlayersByPeer.ContainsKey(kv.Key))
                    o.Add(kv.Key);
            return o;
        }
        /// <summary>mode.gd:651-656 team_players.</summary>
        public List<IPlayer> TeamPlayers(int t)
        {
            var o = new List<IPlayer>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && Teams.Get(kv.Key, -1) == t)
                    o.Add(kv.Value);
            return o;
        }
        public void AddScore(int pid, double n) => ModeScoring.Bump(Scoring.Scores, pid, n);
        /// <summary>mode.gd:561-564 give_vehicle.</summary>
        public IVehicle GiveVehicle(IPlayer p, string kind, Vec3 pos, double yaw = 0.0) => throw new NotImplementedException();

        // ------------------------------------------------------------------ awards and results (mode.gd:352-525)
        public int Award(List<string> lines, GdDict<int, double> d, string fmt, string kind = AwardKind.Fame) => Scoring.AwardTop(lines, d, fmt, kind);
        public void Note(int pid, string title, string kind = AwardKind.Fame) => Scoring.Note(pid, title, kind);
        public void NoteAll(IEnumerable<int> pids, string title) => Scoring.NoteAll(pids, title);
        public bool IsBotId(int pid) => Scoring.IsBotId(pid);
        public virtual double MvpScore(int pid) => Scoring.DefaultMvpScore(pid, MvpTiebreak());
        public virtual GdDict<int, double> MvpTiebreak() => !Scoring.Scores.IsEmpty ? Scoring.Scores : Scoring.CreditBy;
        public List<string> MatchPay() => Scoring.MatchPay(MvpScore, Teams, TeamName);
        public virtual GdDict<string, RecordStat> RecordsStats() => new GdDict<string, RecordStat>();
        public virtual GdDict<int, double> ResultsRank() => !Scoring.Scores.IsEmpty ? Scoring.Scores : Scoring.CreditBy;
        /// <summary>The order they came in, for the results card (a race); empty = by wins and scores.</summary>
        public virtual GdDict<int, int> ResultsPlaces() => new GdDict<int, int>();
        public virtual string ResultsUnit() => !Scoring.Scores.IsEmpty ? "PTS" : (!Scoring.CreditBy.IsEmpty ? "$" : "");
        public virtual List<int> TeamScore() => new List<int>();

        // ------------------------------------------------------------------ teams (mode.gd:615-656)
        public int TeamOf(int pid) => TeamRules.TeamOf(Teams, TeamPlan, pid);
        /// <summary>Client: the YOU ARE &lt;TEAM&gt; camera turn (Vector3.Zero = don't turn).</summary>
        public virtual Vec3 HomeDir(int team, Vec3 from) => Vec3.Zero;
        public virtual string TeamName(int t) => TeamRules.DefaultTeamName(t);
        /// <summary>mode.gd:646-648 team_spawn_data: {"team": t, "hat": TEAM_COLORS[t]}.</summary>
        public SpawnData TeamSpawnData(int pid)
        {
            int t = TeamOf(pid);
            var c = Core.Teams.TeamPlanner.TeamColors[Math.Clamp(t, 0, 1)];
            var d = new SpawnData();
            d.Values["team"] = (long)t;
            d.Values["hat"] = new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
            return d;
        }

        // ------------------------------------------------------------------ voice (mode.gd:567-612)
        /// <summary>Polled 5x a second: the speaker's effect ("" = normal; default ghost when eliminated / out of lives).</summary>
        /// <summary>mode.gd:570-574 voice_fx: eliminated = ghost (the modes add their own; round modes: out of the round).</summary>
        public virtual string VoiceFx(int pid) =>
            Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid && p.Eliminated ? "ghost" : "";

        /// <summary>mode.gd:578-581 voice_effect: this speaker sounds like fxName until cleared or the mode ends.</summary>
        public void VoiceEffect(int pid, string fxName) => Game.Voice.SetEffect(pid, fxName);

        public void ClearVoiceEffect(int pid) => Game.Voice.SetEffect(pid, "");

        /// <summary>mode.gd:590-592 voice_level: RMS 0..1 (0 silent; the test tone ~0.3, speech ~0.03-0.2). Bots: 0.</summary>
        public double VoiceLevel(int pid) => Game.Voice.Level(pid);

        /// <summary>mode.gd:596-599 voice_range_boost: megaphones (0 = normal again).</summary>
        public void VoiceRangeBoost(int pid, double metres) => Game.Voice.SetRangeBoost(pid, metres);

        /// <summary>mode.gd:603-604 echo_zone: a box (Godot space) where positional voices get a room echo.</summary>
        public void EchoZone(Vec3 center, Vec3 size, double amount = 0.6) =>
            Game.Voice.EchoZones.Add((this, SmuckoDome.Game.Space.GdSpace.ToUnity(center), SmuckoDome.Game.Space.GdSpace.ToUnitySize(size), amount));

        // ------------------------------------------------------------------ unstuck (mode.gd:732-798)
        /// <summary>mode.gd:739-744 unstuck_point: the first of 8 spawn points (from your place in the player list)
        /// with floor under it and room for you.</summary>
        public virtual Vec3 UnstuckPoint(IPlayer p) => SafeSpot(p, UnstuckCands(p, SpawnPoint));

        /// <summary>The 8 candidates from your index in the roster ((idx + i) % 12).</summary>
        protected List<Vec3> UnstuckCands(IPlayer p, Func<int, int, Vec3> at)
        {
            int idx = Math.Max(0, Game.Roster.Players.Keys().IndexOf(p.PeerId));
            var c = new List<Vec3>();
            for (int i = 0; i < 8; i++)
                c.Add(at(p.PeerId, (idx + i) % 12));
            return c;
        }
        /// <summary>"" = allowed, else the reason shown.</summary>
        public virtual string UnstuckAllowed(IPlayer p) => "";
        public virtual void Unstuck(IPlayer p, Vec3 at) => Respawn(p, at);
        public virtual string DebugSummary(IPlayer p) => "";
        /// <summary>mode.gd:762-768 safe_spot: the first candidate with solid floor under it (above kill_y) and room for a
        /// body, lifted to stand on that floor. None fits: the first one, unchanged.</summary>
        public Vec3 SafeSpot(IPlayer p, List<Vec3> cands)
        {
            foreach (var c in cands)
            {
                var at = StandingSpot(p, c);
                if (at != null)
                    return at.Value;
            }
            return cands.Count > 0 ? cands[0] : SpawnCenter;
        }

        /// <summary>mode.gd:773-797 standing_spot: c moved onto the floor below it (from 1.5 m above down to 8 m below),
        /// or null if there is no floor or a body (capsule r 0.36, h 1.6) wouldn't fit there. Loose props don't count.</summary>
        public Vec3? StandingSpot(IPlayer p, Vec3 c)
        {
            var ex = new List<int>();
            foreach (var o in Players())
                ex.Add(o.Eid);
            var hit = Game.Physics.Ray(c + Vec3.UnitY * 1.5f, c - Vec3.UnitY * 8.0f, 1, ex);
            if (hit == null || hit.Value.Position.Y < KillY + 1.0 || hit.Value.Normal.Y < 0.6f)
                return null;
            var at = hit.Value.Position + Vec3.UnitY * 1.0f;
            foreach (var h in Game.Physics.Capsule(at + Vec3.UnitY * 0.05f, 0.36f, 1.6f, 1, ex, 8))
                if (!h.IsRigid)
                    return null;   // inside a wall / static thing (loose props get pushed aside, that's fine)
            return at;
        }

        // ------------------------------------------------------------------ world buttons (mode.gd:801-844)
        /// <summary>The mode's world buttons (made on first use; create them in BuildStatic so every peer has them).</summary>
        /// <summary>This mode load's world buttons (GameSession makes one before BuildStatic, every peer).</summary>
        public IWorldButtons WorldBtns => Btns ?? throw new InvalidOperationException("no world buttons before the mode loads");
        public IWorldButtons? Btns;
        public bool ButtonHover(int pid) => throw new NotImplementedException();
        string IButtonHandler.HandlerId => "m";
        public virtual void OnButton(int pid, string bid) { }
        public virtual bool ButtonEnabled(int pid, string bid) => true;
        public virtual void ButtonRefused(int pid, string bid, string why) { }
        public virtual void OnHold(int pid, string bid, double dt) { }
        public virtual bool ButtonLit(string bid) => true;
        public virtual string ButtonLabel(string bid) => "";
        public virtual string ButtonChip(string bid, bool lit) => "";
        public virtual LedText? LedTextFor(string lid) => null;
        /// <summary>The actions that press a button now (default grab and use).</summary>
        public virtual Buttons ButtonActions() => Buttons.Grab | Buttons.Use;
        /// <summary>The local camera a world-button pick uses (world_buttons.gd _pick_now: the viewport camera); a mode's
        /// lab can put its own here.</summary>
        public virtual (Vec3 O, Vec3 Dir)? LocalCam() => Game?.Rig is ICameraRig r ? (r.CamPosition, r.Aim()) : ((Vec3, Vec3)?)null;
    }

    /// <summary>mode.gd:40-41 place_plan result {"xf", "box", "ok", "why"}; Empty = no placing.</summary>
    public sealed class PlacePlan
    {
        public bool Empty;
        public Vec3 Position;
        public float Yaw;
        public Vec3 BoxSize;
        public bool Ok;
        /// <summary>The word shown on red, e.g. "Blocked".</summary>
        public string Why = "";
    }
}
