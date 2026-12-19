using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.App.Yard;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// "lobby", THE YARD (scripts/modes/lobby.gd): the hub every session starts in after the SERVER screen and comes
    /// back to after a match. The yard's scenery (<see cref="YardLayout"/>: fence and hard walls, house, trees, garage
    /// and kart track, hoop, bowling lane, throw games, toy rack, trampoline), its toys and games (<see cref="Courts"/>,
    /// <see cref="Throws"/>, <see cref="Toys"/> over the Core rules), the HUD rows and prompt line (Core
    /// <see cref="YardHud"/>), unstuck, and the VOTE, all of it in Core <see cref="YardVote"/> (lobby.gd:6-35, 660-938,
    /// golden yard_vote): cast, names and LENGTH / player-range tags, TOWER WARS types, filters and Random votes, Start
    /// now, the 20 s window and 5 s countdown, the winner. The list is Godot's GAMES plus every other mode this build
    /// registers (as add-on rows from its META), limited to what the build has (YardVote.Installed).
    /// The BOTS ON/OFF box is App/Yard/BotsBoard (P4-YARD-09); the vote menu is Game/UI/VoteMenu (P4-YARD-07).
    /// The Hall of Fame board (the party ledger's text, resent every 2 s), the chalkboards and the crown / dunce cap
    /// (App/Yard/Titles, P4-YARD-16) reach every client, late joiners too (YardBoardsNetTests).
    /// </summary>
    public sealed class LobbyMode : ModeBase
    {
        public const float Half = 40f;
        public const double VoteTime = YardVote.VoteTime;
        public const double VoteWindow = YardVote.VoteWindow;

        /// <summary>The vote (Core); made on first use (it needs the session's room and random).</summary>
        public YardVote Vote
        {
            get
            {
                var v = _vote ??= MakeVote();
                v.BotsOn = BotsOn;   // (the BOTS box's setting, Roster.BotsMode; clients have the server's copy)
                return v;
            }
        }

        /// <summary>BOTS ON / OFF (bots.gd on(): the server's setting).</summary>
        public bool BotsOn => !(Game.Roster is Roster ro) || ro.BotsMode != "off";

        /// <summary>P4-YARD-09: the BOTS box beside the spawn.</summary>
        public SmuckoDome.App.Yard.BotsBoard? Bots;
        YardVote? _vote;

        /// <summary>lobby.gd:42 last_played (static: survives the yard being rebuilt).</summary>
        public static string LastPlayed { get => YardVote.LastPlayed; set => YardVote.LastPlayed = value; }
        public GdDict<int, string> Votes => Vote.Votes;
        public double Countdown => Vote.Countdown;
        public double Window => Vote.Window;
        public int Voted => Vote.Voted;
        public int Total => Vote.Total;
        /// <summary>Labs: what the last closed vote picked and how (lobby.gd:872, the LAB line's fields).</summary>
        public GdDict<string, object?>? LastResult;

        /// <summary>lobby.gd:66-72 _init.</summary>
        public override void Configure()
        {
            Title = "THE YARD";
            CamDist = 8.0;
            CamPitch = -20.0;
            SpawnCenter = new Vec3(0, 1.3f, 4);
            CamOffset = new Vec3(0, 11, 11);
            NetZones = true;   // lobby.gd:72: snapshots by zone (the casino and the yard)
        }

        /// <summary>The yard's parts (lobby.gd:43-46 PARTS, without the casino, the labs and the BOTS box for now).</summary>
        public YardWorld World = null!;
        public Courts Courts = null!;
        public Throws Throws = null!;
        public Toys Toys = null!;
        /// <summary>P4-YARD-16: the crown and the dunce cap (titles.gd).</summary>
        public SmuckoDome.App.Yard.Titles Titles = null!;
        double _boardT;
        /// <summary>SMUCKO'S (P4-CAS-09): the cellar doors, the zones, and the casino while anyone is down there.</summary>
        public SmuckoDome.App.Lobby.CasinoArea Area = null!;
        public SmuckoDome.App.Lobby.Casino? Casino => Area?.Casino;
        /// <summary>SMUCKO'S is indoors: the camera keeps off its walls (CameraRig.SideClear).</summary>
        public override bool CamIndoors(System.Numerics.Vector3 focus) => Casino != null && SmuckoDome.Core.Casino.CasinoLayout.Inside(focus);
        YardPart[] _parts = Array.Empty<YardPart>();
        /// <summary>Seconds since the yard started (the balloons' wobble clock).</summary>
        public double Clock;

        /// <summary>lobby.gd:75-154 build_static.</summary>
        public override void BuildStatic()
        {
            Bots = new SmuckoDome.App.Yard.BotsBoard(Game, WorldBtns);
            Bots.Build(transform);
            YardLayout.Build(this);
            ShowCourtBoards();   // (courts.gd build: _show_boards)
            World = new YardWorld(this);
            Courts = new Courts(this, World);
            Throws = new Throws(this, World);
            Toys = new Toys(this, World);
            Titles = new SmuckoDome.App.Yard.Titles(this, World);
            _parts = new YardPart[] { Toys, Courts, Throws };   // (lobby.gd:241 tick order: toys, courts, throws)
            Titles.Build();
            foreach (var pt in _parts)
                pt.Build();
            new SmuckoDome.App.Yard.Mirror(WorldBtns).Build(transform);   // P4-YARD-17
            Area = new SmuckoDome.App.Lobby.CasinoArea(this);
            Area.Build();
        }

        /// <summary>lobby.gd:167-183 server_start: the parts' toys, then the loose junk (trash cans, two big balls, a
        /// stack of boxes, three dummies).</summary>
        public override void ServerStart()
        {
            if (Game is GameSession gs)
                gs.VoteIn += OnVoteMsg;
            foreach (var pt in _parts)
                pt.ServerStart();
            for (int i = 0; i < 3; i++)
                Game.Spawn("prop", new Vec3(-4 + i * 0.9f, 0.5f, 12), 0f, Data(new GdDict<string, object?> { ["name"] = "Trash Can",
                    ["parts"] = new List<object?> { Shape("cyl", 0.35, 0.9, 0.4, 0.45, 0.4) }, ["mass"] = 6.0, ["fragility"] = 0.0, ["model"] = "furniture/trashcan" }));
            Game.Spawn("prop", new Vec3(3, 1, 2), 0f, Data(new GdDict<string, object?> { ["parts"] = new List<object?> { Shape("sphere", 0.45, 0, 1, 0.3, 0.3) },
                ["mass"] = 1.0, ["bounce"] = 0.8, ["fragility"] = 0.0 }));
            Game.Spawn("prop", new Vec3(-3, 1, 2), 0f, Data(new GdDict<string, object?> { ["parts"] = new List<object?> { Shape("sphere", 0.45, 0, 0.3, 0.5, 1) },
                ["mass"] = 1.0, ["bounce"] = 0.8, ["fragility"] = 0.0 }));
            for (int i = 0; i < 6; i++)
                Game.Spawn("prop", new Vec3(16 + (i % 3) * 0.6f, 0.3f + (i / 3) * 0.55f, 4), 0f, Data(new GdDict<string, object?> {
                    ["size"] = new List<object?> { 0.5, 0.5, 0.5 }, ["color"] = new List<object?> { 0.7, 0.55, 0.35 }, ["mass"] = 5.0, ["fragility"] = 0.0,
                    ["model"] = "furniture/cardboardBoxClosed" }));
            for (int i = 0; i < 3; i++)
            {
                var body = Shape("cyl", 0.18, 0.5, 0.2, 0.4, 0.9);
                var head = Shape("sphere", 0.16, 0, 1, 0.85, 0.7);
                head["offset"] = new List<object?> { 0.0, 0.35, 0.0 };
                var hat = Shape("cyl", 0.02, 0.35, 0.9, 0.1, 0.1);
                hat["offset"] = new List<object?> { 0.0, 0.6, 0.0 };
                hat["nocol"] = true;
                Game.Spawn("prop", new Vec3(-8 + i * 1.5f, 0.4f, 15), 0f, Data(new GdDict<string, object?> {
                    ["parts"] = new List<object?> { body, head, hat }, ["mass"] = 3.0, ["fragility"] = 0.0 }));
            }
            Bots?.ServerStart();
            Area?.ServerStart();
        }

        static SpawnData Data(GdDict<string, object?> d) => new SpawnData { Values = d };

        static GdDict<string, object?> Shape(string shape, double r, double h, double cr, double cg, double cb)
            => new GdDict<string, object?> { ["shape"] = shape, ["radius"] = r, ["height"] = h, ["color"] = new List<object?> { cr, cg, cb } };

        void OnDestroy()
        {
            foreach (var pt in _parts)
                pt.Dispose();
            Titles?.Dispose();
            Area?.Shutdown();   // (casino.gd _exit_tree: every bet paid back before the yard goes)
            if (Game is GameSession gs)
                gs.VoteIn -= OnVoteMsg;
        }

        void OnVoteMsg(int pid, VoteMsg m)
        {
            if (m.Start)
                StartNowBy(pid, m.Id);
            else
                Cast(pid, m.Id);
        }

        public override bool IsOver() => false;

        public override InputFrame? BotInput(int pid, double t) => BotRules.Wander(pid, t);

        /// <summary>lobby.gd:197-245 server_tick (the vote, then the parts).</summary>
        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            Clock += dt;
            Bots?.Tick(dt);
            Tally(dt);
            foreach (var pt in _parts)
                pt.Tick(dt);
            Area?.Tick(dt);   // (then the casino, while it exists: lobby.gd:239-242)
            Titles?.Tick(dt);   // (then the titles)
            _boardT -= dt;
            if (_boardT <= 0.0 && Game.Roster is Roster ro)
            {
                _boardT = 2.0;   // lobby.gd:199-202: resend now and then so late joiners see it
                Game.SetBoard(ro.Party.BoardText());
            }
        }

        /// <summary>casino_area.gd zone_of_entity / zone_of_peer through lobby.gd:1024-1034.</summary>
        /// <summary>lobby.gd tab_card: down in SMUCKO'S, the rules of the table here (casino.gd tab_card, CAS-24).</summary>
        public override SmuckoDome.Game.Modes.TabCardData? TabCard() => Casino?.TabCard();

        /// <summary>lobby.gd:978-981 voice_fx: the casino bar's drunk voices, else the default (none).</summary>
        /// <summary>lobby.gd:979-981 voice_fx: the casino's (the bar's drinks), else mode.gd's (eliminated = ghost).</summary>
        public override string VoiceFx(int pid) => Casino?.VoiceFx(pid) is string f && f != "" ? f : base.VoiceFx(pid);

        public override string NetZone(IEntity e) => Area != null ? Area.ZoneOfEntity(e) : "";
        public override string PeerZone(int pid) => Area != null ? Area.ZoneOfPeer(pid) : "";

        /// <summary>Every peer that draws, every frame: the paint balls in flight.</summary>
        public override void ClientFrame(double dt)
        {
            Toys?.DrawTick(dt);
            Titles?.Frame();
            Area?.ClientFrame(dt);   // (casino_area.gd _process: the client's casino, the fade, the marquee)
        }

        // ------------------------------------------------------------------ HUD, prompt, boards (Core YardHud)

        /// <summary>courts.gd _c_boards: BEST STREAK by the hoop, LAST ROLL by the lane, on both faces of the two
        /// chalkboards where this peer draws them (courts.gd _show_boards).</summary>
        public string HoopBoard = "BEST STREAK\n-", LaneBoard = "LAST ROLL\n-";
        public void SetCourtBoards(string hoop, string lane)
        {
            HoopBoard = hoop;
            LaneBoard = lane;
            ShowCourtBoards();
        }

        void ShowCourtBoards()
        {
            foreach (var (name, text) in new[] { ("HoopBoard", HoopBoard), ("LaneBoard", LaneBoard) })
            {
                var b = transform.Find(name);
                if (b == null)
                    continue;
                foreach (var w in b.GetComponentsInChildren<SmuckoDome.Game.World.WorldText>(true))
                    w.Text = text;
            }
        }

        /// <summary>game.gd:1137-1144 _c_board: the Hall of Fame board's text, as big as fits the 6.5 x 6 m board.</summary>
        public override void ShowBoard(string text) => SetHallBoard(text);

        /// <summary>The Hall of Fame text this peer shows (labs; the label holds it where something draws).</summary>
        public string HallText = "";

        public void SetHallBoard(string text)
        {
            HallText = text;
            var b = transform.Find("Board");
            if (SmuckoDome.Game.World.WorldText.Of(b != null ? b.gameObject : null) is SmuckoDome.Game.World.WorldText w)
            {
                w.Text = text;
                w.Size = SmuckoDome.Game.World.Build.FitFont(text, new System.Numerics.Vector2(5.9f, 5.4f), w.PixelSize, 18, 64);
            }
        }

        /// <summary>The parts' _c_me values per player ("throws": {"pts"}), sent with the HUD rows as "me".</summary>
        readonly GdDict<int, GdDict<string, object?>> _me = new GdDict<int, GdDict<string, object?>>();
        public void SetMe(int pid, string part, IReadOnlyList<KeyValuePair<string, object>> d)
        {
            if (!_me.TryGetValue(pid, out var m))
                _me[pid] = m = new GdDict<string, object?>();
            foreach (var kv in d)
                m[kv.Key] = kv.Value;
        }

        /// <summary>lobby.gd:993-1016 hud (Core YardHud.Hud), plus "me" (the toys' and throws' _c_me per player:
        /// balloons, paint, the cornhole tally) for each client's own prompt line.</summary>
        public override HudData Hud()
        {
            var h = YardHud.Hud(Vote, HostName(), PNameOf);
            var me = new GdDict<string, object?>();
            foreach (var kv in Game.PlayersByPeer)
            {
                int pid = kv.Key;
                var d = _me.TryGetValue(pid, out var m) ? m.Duplicate() : new GdDict<string, object?>();
                if (Toys != null)
                {
                    d["bal"] = (long)Toys.R.BalloonsOf(pid);
                    var g = kv.Value?.GrabTarget;
                    if (g != null && g.Meta.TryGetValue("slot", out var sv) && Toys.R.Ammo.TryGetValue((int)GdVar.Int(sv), out var am))
                        d["ammo"] = (long)am;
                }
                me[pid.ToString(System.Globalization.CultureInfo.InvariantCulture)] = d;
            }
            var votes = new GdDict<string, object?>();
            foreach (var kv in h.Votes)
                votes[kv.Key] = new List<object?>(kv.Value);
            return new HudData
            {
                Title = h.Title, Timer = h.Timer, Lines = h.Lines, Center = h.Center,
                Extra = new GdDict<string, object?> { ["chips"] = h.Chips, ["host_tag"] = h.HostTag, ["voted"] = h.Voted, ["votes"] = votes, ["me"] = me },
            };
        }

        string HostName()
        {
            foreach (var kv in Game.Roster.Players)
                if (Game.Roster.IsHost(kv.Key))
                    return kv.Value.Name;
            return "";
        }

        /// <summary>lobby.gd:950-966 prompt_for (client): the toy in your hands (from your net flags, as part.gd
        /// held_by) and the "me" values from the HUD. The mirror-booth line is gone: the corner has a MIRROR button.</summary>
        public override string PromptFor(IPlayer p)
        {
            string held = "";
            int flags = p.NetFlags;
            if ((flags & 1) != 0 && Game.Entities.TryGetValue(flags >> 8, out var e) && e != null && e.Valid)
                held = e is PropBody pb && pb.Data.TryGetValue("toy", out var t) && t is string ts ? ts : "";
            GdDict<string, object?>? me = null;
            if (Game is GameSession gs && gs.LastHud != null && gs.LastHud.Extra.TryGetValue("me", out var mv) && mv is GdDict<string, object?> all
                && all.TryGetValue(p.PeerId.ToString(System.Globalization.CultureInfo.InvariantCulture), out var mine))
                me = mine as GdDict<string, object?>;
            if (Casino != null && SmuckoDome.Core.Casino.CasinoLayout.Inside(p.Position))
                return Casino.Prompt(p);   // (lobby.gd prompt_for: down in SMUCKO'S, the casino's line: CAS-24)
            if (Toys == null)
                return "";
            var pos = p.Position;
            return YardHud.PromptFor(new Vec3(float.NaN), Toys.Prompt(held, pos, me), Courts.Prompt(held, pos, me), Throws.Prompt(held, pos, me));
        }

        // ------------------------------------------------------------------ toy hooks (lobby.gd:968-990, no casino)

        /// <summary>lobby.gd:975-978 on_slap -&gt; toys.gd:339-341: a slap pops one of the victim's balloons.</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (b is IPlayer bp)
                OnSlapBalloons(a.PeerId, bp);
            Casino?.OnSlap(a, b);   // lobby.gd:972-974 (slapped off a casino seat; the bar's hijinks)
        }

        /// <summary>lobby.gd:971-972 on_tool -&gt; toys.</summary>
        public override void OnTool(IPlayer p, IEntity tool, double dt) => Toys?.OnTool(p, tool, dt);

        /// <summary>lobby.gd:986-987 on_splat -&gt; toys (rockets).</summary>
        public override void OnSplat(IProp prop, IEntity body) => Toys?.OnSplat(prop);

        public void OnSlapBalloons(int by, IPlayer victim)
        {
            if (Toys != null && Toys.R.BalloonsOf(victim.PeerId) > 0)
                Toys.R.Pop(World.Player(victim.PeerId)!, by);
        }

        // ------------------------------------------------------------------ unstuck (lobby.gd:1037-1063, yard half)

        /// <summary>casino/layout.gd:43 OUTSIDE: where you come out of the cellar (an unstuck candidate in the yard).</summary>
        public static readonly Vec3 CasinoOutside = new Vec3(9.6f, 1.0f, -15.6f);

        /// <summary>lobby.gd:1037-1049 unstuck_point. Inside SMUCKO'S: back to the foot of the cellar stairs (or a step to
        /// either side; no free exit for the 86'd). In the yard: the nearest yard spot that has floor and room.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (SmuckoDome.Core.Casino.CasinoLayout.Inside(p.Position))
            {
                var ar = SmuckoDome.App.Lobby.Casino.ArriveRoom;
                return SafeSpot(p, new List<Vec3> { SmuckoDome.Core.Casino.CasinoLayout.At(ar), SmuckoDome.Core.Casino.CasinoLayout.At(ar + new Vec3(1.5f, 0, 0)),
                    SmuckoDome.Core.Casino.CasinoLayout.At(ar + new Vec3(-1.5f, 0, 0)) });
            }
            var cands = new List<Vec3>();
            for (int i = 0; i < 8; i++)
                cands.Add(SpawnPoint(p.PeerId, i));
            cands.AddRange(new[] { CasinoOutside, new Vec3(20, 1.0f, 3), new Vec3(-8, 1.0f, 12), new Vec3(0, 1.0f, 16) });
            var here = p.Position;
            GdSort.Custom(cands, (a, b) => Vec3.Distance(a, here) < Vec3.Distance(b, here));
            return SafeSpot(p, cands);
        }

        /// <summary>lobby.gd:1052-1058 unstuck (P4-CAS-11): a casino seat pins your body every tick, so stand up first; then
        /// respawn there, and the machine you were at lets go of you (its camera too: the stairs are next to roulette).</summary>
        public override void Unstuck(IPlayer p, Vec3 at)
        {
            var c = Casino;
            if (c != null && c.Seats.ContainsKey(p.PeerId))
                c.Stand(p, true);
            Respawn(p, at);
            c?.LetGo(p.PeerId);
        }

        // ------------------------------------------------------------------ the vote (Core YardVote)

        IModeRegistry Reg => ((GameSession)Game).Modes;

        YardVote MakeVote()
        {
            var addOns = new List<YardGame>();
            foreach (var id in Reg.Ids)
            {
                if (id == "lobby" || id == "template")   // (the template is a worked example, not a game)
                    continue;
                bool builtIn = false;
                foreach (var g in YardVote.Games)
                    builtIn |= g[0] == id;
                if (builtIn)
                    continue;   // (GAMES has its own name, type, length and range: lobby.gd:6-27)
                var m = Reg.MetaOf(id);
                addOns.Add(new YardGame
                {
                    Id = id, Name = m != null && m.Name != "" ? m.Name : id.ToUpperInvariant(), Type = m?.Type ?? "Free-for-all",
                    Length = m != null && m.Length != "" ? m.Length : null,
                    Players = m != null ? new[] { m.MinPlayers, m.MaxPlayers } : null, Quick = m?.Quick ?? false,
                });
            }
            return new YardVote(new Room(this), Game.Rng, addOns) { BotsOn = BotsOn, Installed = Reg.Has };
        }

        /// <summary>The yard as the vote sees it: bodies, roster, host, announce / log / load.</summary>
        sealed class Room : IYardRoom
        {
            readonly LobbyMode _m;
            public Room(LobbyMode m) { _m = m; }
            public IReadOnlyList<int> Bodies => _m.Game.PlayersByPeer.Keys();
            public bool InRoster(int pid) => _m.Game.Roster.Players.ContainsKey(pid);
            public string RosterName(int pid) => _m.Game.Roster.Players[pid].Name;
            public string BodyName(int pid) => _m.Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null ? p.PName : "";
            public bool IsHost(int pid) => _m.Game.Roster.IsHost(pid);
            public void Announce(string text) => _m.Game.Announce(text);
            public void Log(string line) => _m.Game.Roster.LogLine(line);
            public void RequestMode(string id)
            {
                _m.LastResult = _m.Vote.LastHow;
                _m.Game.Roster.LogLine("Vote: " + GdJson.Stringify(_m.LastResult));
                _m.Game.RequestMode(id);
            }
        }

        /// <summary>all_games() ids, in vote-list order.</summary>
        public List<string> AllGames()
        {
            var o = new List<string>();
            foreach (var g in Vote.AllGames())
                o.Add(g[0]);
            return o;
        }

        public bool Fits(string id, int n) => Vote.Fits(id, n);

        /// <summary>lobby.gd:670-686 cast.</summary>
        public void Cast(int pid, string id) => Vote.Cast(pid, id);

        /// <summary>lobby.gd:825-840 start_now_by.</summary>
        public void StartNowBy(int pid, string pick = "") => Vote.StartNowBy(pid, pick);

        void Tally(double dt) => Vote.Tally(dt);
    }
}
