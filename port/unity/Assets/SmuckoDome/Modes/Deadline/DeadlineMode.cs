using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Modes;
using Grid = SmuckoDome.Core.Deadline.Grid;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// games/deadline/game.gd (DEADLINE, co-op wave survival on Floor 13) on RoundModeBase over Core: the rules are
    /// <see cref="DeadlineRules"/> (cards P4-DL-01..31), the crowd <see cref="CrowdSim"/>, the floor <see cref="Floor"/> /
    /// <see cref="Grid"/>. It runs its own round machine (rounds are hours), so ServerStart / ServerTick / IsOver go to the
    /// rules, not the kit's machine. Files: this (META, the level, the seed, the server loop: card 32), .Host.cs (the
    /// IDeadlineHost: Core's engine calls), .Seams.cs (DlSeams: bots' presses, fill squad, the crowd's lures...),
    /// .Shoot.cs (the hitscan / melee / blast half of shooting on S-SHOOT: cards 39/40), .Buttons.cs (36), FloorBuild.cs
    /// (33/34), DeadlineMessages.cs + .Net.cs (43), .Client.cs (44-50: the state, the crowd's placeholder bodies, the HUD),
    /// .GunLocal.cs (41/42: my own shots on the frame of the press), .Labs.cs.
    /// </summary>
    public sealed partial class DeadlineMode : RoundModeBase, ILevelSeedReceiver
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "deadline",
            Name = "DEADLINE",
            Type = "Co-op",
            Quick = false,
            Length = "LONG",
            Music = "tense",
            MinPlayers = 1,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Floor 13, SmuckCorp Biodefense: the trial went wrong and the staff turned. Hold out hour by hour; the elevator out comes at 5 PM, then every 2nd hour.",
                How = new[]
                {
                    "{grab} fires, {slap|rotate} aims down sights, {reload} reloads, {rotate|vote} swaps guns, {grab|slap} melees up close, {vote|sprint} throws a frag, middle click swaps shoulders. Hits pay $10; headshot and melee kills pay most.",
                    "Aim at a button and press {use}: the chip under your crosshair says what it does and what it costs. Doors and debris open rooms (start in the Cubicle Farm, work outward); wall guns sell ammo too.",
                    "Perk machines sell drinks, pills and stims (4 max, lost when downed). The BLACK BUDGET crate rolls a random weapon. THE AUGMENTOR upgrades yours. They need the BREAKER (IT Closet), like the red trap buttons.",
                    "The infected climb in through windows: stand at one and hold {use} to board it up (+$10 a board; the missing boards glow). Hold {use} on a downed friend to revive, {crouch} drags. Downed, you fight on with a pistol; bled out, you watch a teammate ({grab} / {slap} switch) until the next hour.",
                    "At 5 PM the elevator arrives (the panel over its doors counts down): get in and press CLOCK OUT to cash out, or stay for overtime (more pay, more danger); it comes back every 2nd hour.",
                    "Early hours are slow walkers; runners and sprinters come later. Between hours you get about 20 s (the timer by the clock). Glowing drops are power-ups. Every 4th hour is a CONTAINMENT BREACH. Ends when everyone is down.",
                },
                Tip = "The elevator leaves at 5. Nobody said you had to wait for Kevin.",
                Team = "Co-op: everyone vs the infected",
            },
            ShotCam = "0,62,36,0,0,-8",
            Settings = new[]
            {
                new GdDict<string, object?>
                {
                    ["id"] = "perks", ["label"] = "PERKS", ["default"] = "shuffle", ["applies"] = "level",
                    ["help"] = "SHUFFLED: the perk machines swap spots every shift. CLASSIC: the same spots every time.",
                    ["choices"] = new List<object?> { new List<object?> { "shuffle", "SHUFFLED" }, new List<object?> { "fixed", "CLASSIC" } },
                },
                new GdDict<string, object?> { ["use"] = "level", ["help"] = "GENERATED: a new seed every shift (where the box starts, the perk spots). CLASSIC: the classic floor." },
                new GdDict<string, object?> { ["use"] = "bots", ["label"] = "FILL SQUAD", ["help"] = "Filler coworkers top the squad up to 4." },
            },
            Labs = new[] { "deadline_down", "deadline_scale", "deadline_path", "deadline_box", "deadline_trap", "deadline_shift", "deadline_egg", "deadline_buttons",
                "deadline_cod", "deadline_pad", "deadline_human", "deadline_human_lag", "deadline_spectate", "deadline_elevator", "deadline_box_start",
                "deadline_perk_shuffle", "deadline_perk_fixed", "deadline_minimap", "deadline_settings", "deadline_gunfeel" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        // ---- every peer
        public FloorBuild Fl = null!;
        public readonly DeadlineState S = new DeadlineState();
        public long LevelSeed = -1;
        public bool PerkShuffle;
        public readonly RttTracker Rtt = new RttTracker();
        readonly List<IDisposable> _subs = new List<IDisposable>();
        GameSession Gs => (GameSession)Game;

        // ---- server
        public DeadlineRules R = null!;
        public CrowdSim Crowd = null!;
        public Grid Grid = null!;
        public DlEngineSeams Seams = null!;
        /// <summary>game.gd _bots: the bodies the mode drives (filler and lab bots).</summary>
        public readonly List<int> Bots = new List<int>();
        double _botT;
        public double BotT => _botT;

        public override void Configure()
        {
            base.Configure();
            Title = "DEADLINE";
            MoveProfile = "shooter";   // crisp starts / stops, faces the aim, strafe / backpedal speeds (profiles.gd)
            CamDist = Profiles.Cam["shooter"].Dist;
            CamDistMax = 3.0;   // (game.gd:5936 cam_dist_max)
            CamPitch = Profiles.Cam["shooter"].Pitch;
            SpawnCenter = Floor.Start;
            KillY = -8.0;
            AllowPlace = true;
            S.Reset(Floor.Windows.Length, Floor.Doors.Length, Floor.Rooms.Length, Floor.BoardsPerWindow, (int)Room.Farm);
            NetSetup();
            Rtt.Attach(Game.Net);
            if (Game.IsServer)
                ServerConfigure();
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            Rtt.Dispose();
            ClientCleanup();
        }

        // ================================================================== the level (every peer, game.gd:264-367)

        public override void BuildStatic()
        {
            WallIn(new Vec3(Floor.Lo.X, -3, Floor.Lo.Y), new Vec3(Floor.Hi.X, 0, 30));   // hard walls: nobody leaves the map
            Fl = FloorBuild.Build(transform);
            if (S.Perks.Count == 0)
                S.Perks = Floor.ClassicPerks();
            BuildButtons();
            if (Game.IsServer)
            {
                bool shuffle = PerksShuffled();
                long sd = LevelSeedSync.Pick(Game, DeadlineTables.SeedPrefix, new GdDict<string, object?> { ["seeded_labs"] = new List<object?>(DeadlineTables.SeedLabs) }, Lab);
                if (Lab == "deadline_box_start" && SmuckoDome.Core.Procgen.LevelSeed.Forced(DeadlineTables.SeedPrefix, LevelSeedSync.ContextOf(Game, DeadlineTables.SeedPrefix, Lab)) < 0)
                    while (Floor.BoxStart(sd) == 0)
                        sd = sd % 999999 + 1;
                SetSeed(sd, shuffle);
                SendSeed(-1);
            }
            ClientBuild();
        }

        /// <summary>game.gd:299-305 _perks_shuffled: the pre-match PERKS row (labs and DEADLINE_PERKS decide through
        /// perk_shuffle_on).</summary>
        bool PerksShuffled()
        {
            if (Lab.StartsWith("deadline_perk", StringComparison.Ordinal) || (Environment.GetEnvironmentVariable("DEADLINE_PERKS") ?? "") != "")
                return PerkShuffleOn(Lab);
            return Setting("perks") as string != "fixed";
        }

        /// <summary>game.gd:311-325 perk_shuffle_on.</summary>
        public static bool PerkShuffleOn(string lab)
        {
            if (lab == "deadline_perk_fixed")
                return false;
            string v = "";
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--deadline-perks=", StringComparison.Ordinal))
                    v = a.Substring(17);
            if (v == "")
                v = Environment.GetEnvironmentVariable("DEADLINE_PERKS") ?? "";
            if (v == "fixed")
                return false;
            if (v == "shuffle")
                return true;
            return Floor.PerkShuffle;
        }

        /// <summary>game.gd:329-341 _set_seed (every peer, once): the seed's perk order on the machines and buttons.</summary>
        public void SetSeed(long s, bool shuffle)
        {
            if (LevelSeed >= 0)
                return;
            LevelSeed = s;
            S.LevelSeed = s;
            PerkShuffle = shuffle;
            S.PerkShuffle = shuffle;
            var (names, tries) = Floor.PerkOrder(s, shuffle);
            S.PerkTries = tries;
            S.Perks = names;
            StylePerks();
        }

        /// <summary>game.gd:345-350 _send_seed: the method says whether the perks are shuffled.</summary>
        public void SendSeed(int pid)
        {
            string how = PerkShuffle ? "_c_seed_shuffle" : LevelSeedSync.Rpc;
            if (pid < 0)
                LevelSeedSync.SendAll(Game, LevelSeed, how);
            else
                LevelSeedSync.Send(Game, pid, LevelSeed, how);
        }

        /// <summary>game.gd:353-359 _c_seed / _c_seed_shuffle.</summary>
        public void OnLevelSeed(string method, long seed) => SetSeed(seed, method == "_c_seed_shuffle");

        public override string LevelKey() => LevelSeedSync.LevelKey(DeadlineTables.SeedPrefix, LevelSeed);

        /// <summary>game.gd:370-371 spawn_point: the aisle between the cubicle islands.</summary>
        public override Vec3 SpawnPoint(int pid, int idx) => DeadlineRules.SpawnPoint(pid, idx);
        /// <summary>game.gd:9241-9247 unstuck_point: anyone not up (down, benched, out, hired) to the balcony's middle.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (S.Pl.TryGetValue(p.PeerId, out var s) && s.St != DlSt.Up)
                return SafeSpot(p, new List<Vec3> { new Vec3((Floor.BalconyLo.X + Floor.BalconyHi.X) * 0.5f, (float)(Floor.BalconyY + 1.0), (Floor.BalconyLo.Y + Floor.BalconyHi.Y) * 0.5f) });
            return base.UnstuckPoint(p);
        }

        /// <summary>game.gd:9250-9256 unstuck_allowed (DeadlineRules; the server's R).</summary>
        public override string UnstuckAllowed(IPlayer p) => R?.UnstuckAllowed(p.PeerId) ?? "";

        public override Vec3 RoundSpawn(int pid, int i) => SpawnPoint(pid, i);

        // ================================================================== server: start and the loop (game.gd:381-563)

        void ServerConfigure()
        {
            Grid = new Grid();
            Crowd = new CrowdSim(null!, Grid, Game.Rng);
            R = new DeadlineRules(S, new DlHost(this), Crowd, Game.Rng, Grid);
            Seams = new DlEngineSeams(this, R);
            R.Seams = Seams;
            Crowd.Mode = new DlCrowdHooks(this, R);
            R.Headless = !SmuckoDome.Game.World.Build.Draws || !Game.Net.HasLocalPlayer;
        }

        public override void ServerStart()
        {
            if (Lab == "smoke" || Game.Roster.ShortRounds)
                S.ShiftEnd = 2;
            BuildEntries();
            S.Box.Spot = Floor.BoxStart(LevelSeed);
            SpawnJunk();
            Seams.FillSquad(false);
            S.Box.Limit = (int)Game.Rng.RandiRange(6, 10);
            if (Game.Rng.Randf() < 0.3)
                S.WorkaholicBot = -1;
            LabStart();
        }

        /// <summary>game.gd:405-416 _build_entries.</summary>
        void BuildEntries()
        {
            S.Entries.Clear();
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                var g = Floor.WindowGeo(w);
                S.Entries.Add(new DlEntry { Kind = "window", Win = w, Room = Floor.Windows[w].Room, Pos = g[0] - g[1] * 0.8f });
            }
            foreach (var v in Floor.Vents)
                S.Entries.Add(new DlEntry { Kind = "vent", Room = v.Room, Pos = new Vec2((float)v.X, (float)v.Z) });
            S.Entries.Add(new DlEntry { Kind = "stairs", Room = Floor.Stairs.Room, Pos = new Vec2((float)Floor.Stairs.X, (float)Floor.Stairs.Z) });
        }

        /// <summary>game.gd:419-448 office junk to throw (refilled from the supply cabinets, _junk_tick).</summary>
        void SpawnJunk()
        {
            for (int i = 0; i < Floor.Junk.Length; i++)
                S.Junk.Add((i, JunkProp(i)));
        }

        int JunkProp(int i)
        {
            var j = Floor.Junk[i];
            var d = new DlPropSpec { Name = j.Name, Mass = j.Mass, Fragility = 0.0, Model = j.Model };
            if (j.Name == "Water-cooler jug")
                d.Parts.Add(new Dictionary<string, object> { ["shape"] = "cyl", ["radius"] = 0.18, ["height"] = 0.5, ["color"] = new Rgba(0.45f, 0.7f, 1.0f, 0.85f) });
            else if (j.Name == "Coffee pot")
                d.Parts.Add(new Dictionary<string, object> { ["shape"] = "cyl", ["radius"] = 0.1, ["height"] = 0.28, ["color"] = new Rgba(0.3f, 0.2f, 0.12f) });
            else
            {
                var col = j.Name switch
                {
                    "Stapler" => new Rgba(0.15f, 0.15f, 0.17f),
                    "Keyboard" => new Rgba(0.2f, 0.2f, 0.22f),
                    "Paper ream" => new Rgba(0.97f, 0.97f, 0.95f),
                    "Trophy" => new Rgba(0.95f, 0.78f, 0.2f),
                    "Plunger" => new Rgba(0.75f, 0.15f, 0.12f),
                    _ => new Rgba(0.85f, 0.85f, 0.8f),
                };
                d.Parts.Add(new Dictionary<string, object> { ["shape"] = "box", ["size"] = j.Size, ["color"] = col });
            }
            if (j.Name == "Desk chair")
                d.Friction = 0.15;
            return SpawnPropSpec(new Vec3((float)j.X, j.Size.Y * 0.5f + 0.05f, (float)j.Z), d);
        }

        /// <summary>game.gd:432-448 _junk_tick: the CEO's thrown desks go, one missing junk piece comes back every 15 s.</summary>
        void JunkTick(double dt)
        {
            for (int i = S.CeoProps.Count - 1; i >= 0; i--)
            {
                if (S.Now > S.CeoProps[i].Until)
                {
                    if (Game.Entities.ContainsKey(S.CeoProps[i].Eid))
                        Game.Despawn(S.CeoProps[i].Eid);
                    S.CeoProps.RemoveAt(i);
                }
            }
            S.JunkT -= dt;
            if (S.JunkT > 0.0)
                return;
            S.JunkT = 15.0;
            for (int i = 0; i < S.Junk.Count; i++)
            {
                if (!Game.Entities.ContainsKey(S.Junk[i].Eid))
                {
                    S.Junk[i] = (S.Junk[i].Junk, JunkProp(S.Junk[i].Junk));
                    return;
                }
            }
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (!Game.IsServer)
                return;
            RefreshBodies();
            R.OnPlayerSpawned(p.PeerId);
        }

        public override void OnPlayerFell(IPlayer p) => Respawn(p, Floor.Start + Vec3.UnitY);

        public override void OnPlayerLeft(int pid)
        {
            Rtt.Forget(pid);
        }

        /// <summary>game.gd:514-563 server_tick (its own machine: rounds are hours).</summary>
        public override void ServerTick(double dt)
        {
            S.Now += dt;
            Rtt.ServerTick();
            RefreshBodies();
            foreach (var b in _bodyList)
                if (!S.Pl.Has(b.Pid))
                    R.OnPlayerSpawned(b.Pid);   // lab / smoke bots are spawned directly
            LabTick(dt);   // (first: lab scripts set this tick's inputs)
            DriveBots(dt);
            RefreshBodies();   // (the bots' and labs' inputs into the bodies' view)
            R.ZHist.Push(S.Now, Crowd.Z);
            R.PlayersTick(dt);
            switch (S.Stage)
            {
                case "break":
                    S.StageT -= dt;
                    if (S.StageT > 3.0 && S.StageT < DeadlineTables.BreakT - DeadlineTables.BotReadyT && !R.HasUpPeople())
                        S.StageT = 3.0;
                    if (S.StageT <= 0.0)
                        R.StartRound();
                    break;
                case "wave":
                    R.WaveTick(dt);
                    break;
                case "elevator":
                    R.ElevatorTick(dt);
                    break;
                case "wait":
                    S.StageT -= dt;
                    if (S.StageT <= 0.0)
                        S.Stage = "over";
                    break;
            }
            JunkTick(dt);
            R.NadeTick(dt);
            R.GambleTick(dt);
            if (Lab != "deadline_path")
                R.SetTargets(Crowd.Targets);
            PlaceButtons();
            var pkt = Crowd.Tick(dt);
            if (pkt != null)
                SendCrowd(pkt);
            CrowdRulesTick(dt);
            R.CheckWipe();
            if (Lab == "deadline_down" && S.LaidOff)
                LabM["game_over"] = true;
            if (!S.MarksOut.IsEmpty)
                SendMarks();
            S.StT -= dt;
            if (S.StT <= 0.0)
            {
                S.StT = 0.25;
                Broadcast();
            }
            WriteBack();
        }

        public override bool IsOver() => R != null && R.IsOver();

        public override HudData Hud()
        {
            var h = new HudData { Title = "DEADLINE", Timer = -1.0 };
            if (S.Stage == "elevator")
                h.Timer = S.ElevatorT;
            return h;
        }


        /// <summary>game.gd:4301-4355 _crowd_rules (20 Hz): thrown junk hurts coworkers, coworkers shove furniture and
        /// lean on players (they are data, so players would walk through them otherwise).</summary>
        double _rulesT;
        readonly Dictionary<string, double> _propCd = new Dictionary<string, double>();
        void CrowdRulesTick(double dt)
        {
            _rulesT -= dt;
            if (_rulesT > 0.0)
                return;
            _rulesT = 0.05;
            if (Crowd.Z.IsEmpty)
                return;
            var list = new List<DlZed>(Crowd.Z.Values());
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is PropBody e) || !e.Valid || e.Freeze)
                    continue;
                var v = e.Velocity;
                double spd = v.Length();
                var ep = e.Position;
                if (ep.Y > 2.6f || ep.Y < -1.0f)
                    continue;
                foreach (var d in list)
                {
                    double dx = ep.X - d.X, dz = ep.Z - d.Z;
                    double rr = d.R + e.Radius * 0.6;
                    if (dx * dx + dz * dz > rr * rr)
                        continue;
                    if (spd > 4.0)
                    {
                        string key = e.Eid + ":" + d.Id;
                        if (S.Now < (_propCd.TryGetValue(key, out var cd) ? cd : 0.0))
                            continue;
                        _propCd[key] = S.Now + 0.6;
                        double dmg = e.Mass * spd * 1.6;
                        bool pie = e.Data.TryGetValue("splat", out var sp) && sp is bool sb && sb;
                        if (pie)
                            dmg = 25.0;
                        int by = e.Meta.TryGetValue("last_toucher", out var lt) && lt != null ? Convert.ToInt32(lt) : 0;
                        var push = new Vec2(v.X, v.Z) * (float)Math.Clamp(e.Mass / 15.0, 0.25, 1.4);
                        int r = Crowd.Damage(d.Id, dmg, push, by, "prop", pie ? 1.6 : 0.9);
                        if (r == 1 && by > 0)
                            R.Earn(by, DeadlineTables.HitPay);
                        Host.Sound("impact", ep, Math.Min(1.0, e.Mass / 10.0), 1.0);
                        e.Velocity = v * 0.6f;
                    }
                    else if (d.St == CrowdSim.SWalk && !(e.Meta.TryGetValue("grabbers", out var gr) && gr != null && Convert.ToInt32(gr) != 0))
                    {
                        var away = new Vec3((float)dx, 0, (float)dz).Normalized();
                        e.ApplyCentralImpulse(away * (float)(Math.Min(e.Mass, 30.0) * 0.35));
                    }
                }
            }
            if (_propCd.Count > 400)
                _propCd.Clear();
            foreach (var b in _bodyList)
            {
                var pb = PlayerOf(b.Pid);
                if (pb == null)
                    continue;
                var pp = pb.Position;
                foreach (var d in list)
                {
                    double dx2 = pp.X - d.X, dz2 = pp.Z - d.Z;
                    double rr2 = d.R + 0.4;
                    double d2 = dx2 * dx2 + dz2 * dz2;
                    if (d2 < rr2 * rr2 && d2 > 0.0001 && Math.Abs(pp.Y - 0.9 - d.Y) < 1.5)
                    {
                        double dd = Math.Sqrt(d2);
                        pb.ApplyCentralImpulse(new Vec3((float)(dx2 / dd), 0, (float)(dz2 / dd)) * (float)((rr2 - dd) * pb.Mass * 2.0));
                    }
                }
            }
        }

        /// <summary>game.gd:7690-7712 _drive_bots: the bots' inputs (Core bot_input + the engine's unwedge).</summary>
        void DriveBots(double dt)
        {
            _botT += dt;
            foreach (int pid in Bots)
            {
                RefreshBody(pid);
                var bi = R.BotInput(pid, _botT);
                Game.Inputs[pid] = Unwedge(pid, bi, dt);
            }
            if (Lab == "smoke")
            {
                var h = R.BotInput(1, _botT);
                Game.Inputs[1] = Unwedge(1, h, dt);
            }
        }

        /// <summary>game.gd:7621-7652 _unwedge: a bot that hasn't got 0.35 m anywhere in 1.2 s hops sideways for half a
        /// second, alternating sides.</summary>
        sealed class Wedge { public Vec3 At; public double T, Esc; public int K; }
        readonly Dictionary<int, Wedge> _wedge = new Dictionary<int, Wedge>();
        public int Unwedges;
        InputFrame Unwedge(int pid, DlBotInput? bi, double dt)
        {
            var f = InputFrame.Of(Vec2.Zero, SmuckoDome.Core.Net.Buttons.None);
            var p = PlayerOf(pid);
            if (bi == null || p == null)
                return f;
            var m = bi.M;
            int b = bi.B;
            if (!_wedge.TryGetValue(pid, out var w))
                _wedge[pid] = w = new Wedge { At = p.Position };
            if (w.Esc > 0.0)
            {
                w.Esc -= dt;
                double side = w.K % 2 == 0 ? 1.0 : -1.0;
                var mv = (m.Length() > 0.1f ? m.Normalized() : new Vec2(0, 1)).Rotated((float)(side * Math.PI * 0.5));
                m = mv * 0.8f - m.Normalized() * 0.4f;
                b |= w.Esc > 0.3 ? 1 : 0;
                w.At = p.Position;
            }
            else if (m.Length() < 0.3f || p.Knocked > 0.0 || p.GrabTarget != null)
            {
                w.T = 0.0;
                w.At = p.Position;
            }
            else if ((p.Position - w.At).Length() > 0.35f)
            {
                w.T = 0.0;
                w.At = p.Position;
            }
            else
            {
                w.T += dt;
                if (w.T > 1.2)
                {
                    w.T = 0.0;
                    w.Esc = 0.5;
                    w.K += 1;
                    Unwedges++;
                }
            }
            f.Move = m;
            f.Held = (SmuckoDome.Core.Net.Buttons)b;
            f.Aim = bi.A.LengthSquared() > 0.01f ? bi.A : new Vec3(0, 0, -1);
            return f;
        }

        /// <summary>game.gd:3174-3185 _place_buttons: bought doors' buttons and the box's buttons where it isn't go away.</summary>
        void PlaceButtons()
        {
            var spots = R.BoxSpots();
            for (int d = 0; d < Math.Min(S.DoorPaid.Count, _doorHolders.Count); d++)
                _doorHolders[d].SetActive(S.DoorPaid[d] >= 0);
            for (int i = 0; i < _boxHolders.Count; i++)
                _boxHolders[i].SetActive(spots.Contains(i));
        }

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;

        public IDeadlineHost Host => R.Host;
    }
}
