using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.TugOfWar;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.TugOfWar.TugRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TugOfWar
{
    /// <summary>
    /// scripts/modes/tug_of_war.gd on ModeBase (the first plain mode.gd team mode of the port; wave 3). The rules are
    /// Core TugRules (cards 84/85: the beat, heaves, crews, yanks, tapes, the round clock and scoring); this class
    /// builds the mud pit, spawns the stumps, the drum and mallet, the rope (Game.World.Rope, S-ROPE), the balloon
    /// piles and the two win lines, feeds the rules the bodies and the rope and applies their calls (respawns, the
    /// freeze, a new rope, impulses, tapes), runs _leash (legs-to-rope springs), the balloons' splash (on_splat), the
    /// results card, the bots (TugOfWarMode.Bots.cs) and the labs (TugOfWarMode.Labs.cs; Lab = Net.lab).
    /// TODO-L2 (TUG-06): the client's beat bar and _track_beat (the drum's beat is visible from the synced mallet), the
    /// banners (Build.Banner), models (the stump), fx and sounds, the music.
    /// </summary>
    public sealed partial class TugOfWarMode : ModeBase, IRosterView
    {
        /// <summary>lobby.gd:9,21,26 (name, type, length, players), intros.gd:116-128 (the card), settings() 125-131.</summary>
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "tug",
            Name = "TUG OF WAR",
            Type = MatchFormat.Teams,
            Length = "MEDIUM",
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "RED vs BLUE: pull the flag past your line.",
                How = new[]
                {
                    "Hold {grab} on the rope and walk away from the middle: your legs do the pulling.",
                    "{slap} = HEAVE. Hit it on the drum's BOOM, all together, for a huge yank.",
                    "Each round has a clock; in its last 15 s the lines slide in, and at 0 the flag's side takes it.",
                },
                Tip = "Water balloons by your stump soak their pullers off the rope. {use} by your stump tapes the rope down.",
                Team = "Teams",
            },
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "rounds", ["applies"] = "level" },
                new GdDict<string, object?>
                {
                    ["id"] = "round_time", ["label"] = "ROUND TIME", ["default"] = 50L, ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { 50L, "50 S" }, new List<object?> { 90L, "90 S" } },
                    ["help"] = "Each round's clock. In its last 15 s the lines slide in; at 0 the flag's side takes it.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "tug", "tug_even", "tug_8v8", "tug_clock", "tug_2v3", "tug_1v1", "tug_balloon", "tug_tape", "tug_bots", "tug_settings" },
        };

        static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        static readonly Rgba RopeCol = new Rgba(0.85f, 0.75f, 0.5f);

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>The rules' state (points, the beat, crews, tapes, the round clock).</summary>
        public readonly TgState S = new TgState();
        /// <summary>The rope (S-ROPE).</summary>
        public readonly Rope Rope = new Rope();
        public readonly List<PropBody> Stumps = new List<PropBody>();
        public PropBody? Mallet;
        public readonly List<KinematicBody> WinLines = new List<KinematicBody>();
        readonly List<int>[] _balloons = { new List<int>(), new List<int>() };
        readonly HashSet<int> _balloonIds = new HashSet<int>();
        readonly GdDict<int, double> _onRopeT = new GdDict<int, double>();
        public readonly GdDict<int, long> Soaks = new GdDict<int, long>();
        public readonly GdDict<int, long> Tapes = new GdDict<int, long>();
        int _drumBeat = -1;
        /// <summary>_clock as Godot has it during the tick (incremented before the mallet, the labs and the bots).</summary>
        double _clock;
        readonly List<TgBody> _bodies = new List<TgBody>();
        readonly TgRope _ropeView = new TgRope();

        public double Clock => _clock;
        /// <summary>TUNE: PhysX value. How far past SEG_LEN two segment centres may drift before Rope.Project pulls them
        /// back (Godot's Jolt rope reached 1.22 m centre to centre in tug and tug_8v8).</summary>
        public static double RopeStretch = 0.05;
        public int WinsNeeded => S.WinsNeeded;
        public double RoundTimeSetting => S.RoundTimeSetting;

        public override void Configure()
        {
            CamDist = 11.0;
            CamPitch = -28.0;
            Title = R.Title;
            Blurb = "Pull the flag past your line.";
            TimeLeft = -1.0;
            AllowTape = false;   // the rope's tape is handled here (Use next to a stump)
            CamFocus = Vec3.Zero;
            Scoring = new ModeScoring(this);
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Game.Roster.Lab != "" || LabOverride != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        // ------------------------------------------------------------------ level (every peer, :98-121)

        public override void BuildStatic()
        {
            WallIn(new Vec3(-20, -5, -10), new Vec3(20, 0, 10), 50.0);
            Build.Box(transform, new Vec3(40, 1, 20), new Vec3(0, -0.5f, 0), Grass);
            var mud = Build.Box(transform, new Vec3((float)R.MudHalf * 2f, 0.06f, 20), new Vec3(0, 0.02f, 0), new Rgba(0.36f, 0.25f, 0.14f));
            mud.name = "mud";
            mud.AddComponent<SlipperyGround>();
            mud.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial("mud")
            {
                dynamicFriction = 0.05f,   // TUNE: Jolt value (physics_material_override.friction 0.05)
                staticFriction = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            // Wet puddles in the mud (visual only)
            for (int i = 0; i < 7; i++)
            {
                float z = -8f + i * 2.6f;
                float x = (float)Math.Sin(i * 2.3) * 1.6f;
                var c = Build.Cyl(transform, 0.6 + GdMath.FMod(i * 0.37, 0.5), 0.02, new Vec3(x, 0.06f, z), new Rgba(0.3f, 0.24f, 0.17f), default, false);
                c.transform.localScale = Vector3.Scale(c.transform.localScale, new Vector3(1.6f, 1, 1));
            }
            for (int t = 0; t < 2; t++)
            {
                float side = (float)R.Side(t);
                Build.Box(transform, new Vec3(0.12f, 0.03f, 20), new Vec3(side * (float)R.SdWinX, 0.025f, 0), TeamCol[t].Darkened(0.45), default, false);
                Build.Banner(transform, TeamRules.TeamNames[t], new Vec3(side * 12, 0, -9.4f), TeamCol[t], 0.0, 110);   // (tug_of_war.gd:115)
            }
            Build.Box(transform, new Vec3(0.1f, 0.1f, 0.1f), R.Drum + new Vec3(0, 0.05f, 0), DarkWood, default, false);
            Build.FenceWall(transform, new Vec3(40, 1.0f, 0.2f), new Vec3(0, 0.5f, -10));
            Build.FenceWall(transform, new Vec3(40, 1.0f, 0.2f), new Vec3(0, 0.5f, 10));
            Build.Surround(transform, Vec3.Zero, new System.Numerics.Vector2(20, 10), 16, "nwe");
        }

        // ------------------------------------------------------------------ the match (server)

        GameSession Gs => (GameSession)Game;

        public override SpawnData SpawnData(int pid) => TeamSpawnData(pid);

        /// <summary>:89-94 spawn_point: pairs along the rope (Core SpawnPoint draws the jitter).</summary>
        public override Vec3 SpawnPoint(int pid, int idx) => R.SpawnPoint(TeamOf(pid), idx, Game.Rng);

        public override void ServerStart()
        {
            S.RoundTimeSetting = GdVar.Float(Setting("round_time") ?? 50L);
            S.RoundLeft = S.RoundTimeSetting;
            S.WinsNeeded = (int)((GdVar.Int(Setting("rounds") ?? 3L) + 1) / 2);
            for (int t = 0; t < 2; t++)
                Stumps.Add((PropBody)Gs.SpawnAt("prop", R.Stumps[t], Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?> { new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.6, ["height"] = 1.0, ["color"] = C(DarkWood) } },
                    ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 500.0,
                    ["name"] = TeamRules.TeamNames[t] + " stump",
                }));
            MakeDrum();
            MakeRope();
            for (int t = 0; t < 2; t++)
            {
                StockBalloons(t);
                WinLines.Add((KinematicBody)Gs.SpawnAt("kinematic", new Vec3((float)(R.Side(t) * R.WinX0), 0.03f, 0), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?> { new GdDict<string, object?> { ["size"] = L(0.3, 0.05, 20), ["color"] = C(TeamCol[t]), ["nocol"] = true } },
                }));
            }
            string lab = Lab;
            if (lab.StartsWith("tug", StringComparison.Ordinal) && lab != "tug_clock")
                S.Countdown = 0.0;   // (the older labs start pulling at once)
            if (lab == "tug_clock")
            {
                S.RoundTimeSetting = 18.0;
                S.RoundLeft = 18.0;
            }
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);

        /// <summary>:171-183 _make_drum: the drum and the mallet (its origin is the pivot; swung every tick).</summary>
        void MakeDrum()
        {
            var gold = L(0.9, 0.75, 0.2);
            Gs.SpawnAt("prop", R.Drum + new Vec3(0, 0.45f, 0), Quat.Identity, new GdDict<string, object?>
            {
                ["parts"] = new List<object?>
                {
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.8, ["height"] = 0.9, ["color"] = L(0.8, 0.15, 0.12) },
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.78, ["height"] = 0.04, ["offset"] = L(0, 0.46, 0), ["color"] = L(0.96, 0.92, 0.8), ["nocol"] = true },
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.83, ["height"] = 0.08, ["offset"] = L(0, 0.4, 0), ["color"] = gold, ["nocol"] = true },
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.83, ["height"] = 0.08, ["offset"] = L(0, -0.4, 0), ["color"] = gold, ["nocol"] = true },
                },
                ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 200.0, ["name"] = "drum",
            });
            Mallet = (PropBody)Gs.SpawnAt("prop", R.Drum + new Vec3(1.3f, 1.1f, 0), Quat.Identity, new GdDict<string, object?>
            {
                ["parts"] = new List<object?>
                {
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.05, ["height"] = 1.2, ["offset"] = L(-0.6, 0, 0), ["rot"] = L(0, 0, 90), ["color"] = C(Wood) },
                    new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.2, ["offset"] = L(-1.2, 0, 0), ["color"] = C(White) },
                },
                ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 5.0, ["name"] = "", ["tug"] = "mallet",
            });
        }

        /// <summary>:193-201 _swing_mallet: the pose for the beat phase, and the drum's BOOM fx on each beat.</summary>
        void SwingMallet()
        {
            if (Mallet == null || !Mallet.Valid)
                return;
            double ph = GdMath.FMod(_clock, R.Beat) / R.Beat;
            Mallet.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitZ, (float)-R.MalletAngle(ph));
            Mallet.Position = R.Drum + new Vec3(1.3f, 1.1f, 0);
            int k = (int)Math.Floor(_clock / R.Beat);
            if (k != _drumBeat)
            {
                _drumBeat = k;
                Game.Fx("impact_heavy", R.Drum + new Vec3(0, 1.0f, 0), 0.8);
            }
        }

        /// <summary>:204-233 _make_rope: SEGS segments across the pit (the flag on the middle one) pinned together.</summary>
        void MakeRope()
        {
            float x0 = -(R.Segs - 1) * (float)R.SegLen * 0.5f;
            Rope.Build(Gs, new Vec3(x0, 0.15f, 0), Vec3.UnitX, R.Segs, R.SegLen, i =>
            {
                var parts = new List<object?> { new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.11, ["height"] = R.SegLen, ["rot"] = L(0, 0, 90), ["color"] = C(RopeCol) } };
                if (i == R.FlagIdx)
                {
                    parts.Add(new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.03, ["height"] = 1.2, ["offset"] = L(0, 0.6, 0), ["color"] = C(White), ["nocol"] = true });
                    parts.Add(new GdDict<string, object?> { ["size"] = L(0.6, 0.4, 0.03), ["offset"] = L(0.3, 1.0, 0), ["color"] = L(1, 0.9, 0.1), ["nocol"] = true });
                }
                // "tool" routes Slap/Throw (and Use) to this mode instead of throwing the rope; "rope" lets clients spot it.
                return new GdDict<string, object?>
                {
                    ["parts"] = parts, ["mass"] = 4.0, ["fragility"] = 0.0, ["damp"] = 0.3, ["adamp"] = 2.0, ["friction"] = 0.6,
                    ["tool"] = "rope", ["rope"] = (long)i, ["name"] = "the rope",
                };
            });
        }

        /// <summary>:163-168 _freeze_round.</summary>
        void FreezeRound(bool on)
        {
            foreach (var p in Players())
                p.Frozen = on;
            Rope.Freeze(on);
        }

        /// <summary>:242-263 _stock_balloons: keep BALLOONS lying on each pile.</summary>
        void StockBalloons(int t)
        {
            var live = new List<int>();
            foreach (int id in _balloons[t])
                if (Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid && Grabbers(eb) == 0
                    && Vec3.Distance(eb.Position, R.PileSpot(t, 1)) < 1.8f)
                    live.Add(id);
            _balloons[t].Clear();
            _balloons[t].AddRange(live);
            var colors = new[] { new Rgba(0.3f, 0.75f, 1.0f), new Rgba(1.0f, 0.45f, 0.75f), new Rgba(0.5f, 1.0f, 0.5f) };
            for (int n = 0; n < R.Balloons; n++)
            {
                if (_balloons[t].Count >= R.Balloons)
                    break;
                bool taken = false;
                foreach (int id in _balloons[t])
                    if (Vec3.Distance(Game.Entities[id].Position, R.PileSpot(t, n)) < 0.35f)
                        taken = true;
                if (taken)
                    continue;
                var col = colors[n % 3];
                var b = Gs.SpawnAt("prop", R.PileSpot(t, n), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.22, ["color"] = C(col) },
                        new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.05, ["offset"] = L(0, 0.22, 0), ["color"] = C(col.Darkened(0.3)), ["nocol"] = true },
                    },
                    ["mass"] = 1.0, ["fragility"] = 0.0, ["splat"] = true, ["name"] = "water balloon", ["bounce"] = 0.0, ["balloon"] = true,
                });
                _balloons[t].Add(b.Eid);
                _balloonIds.Add(b.Eid);
            }
        }

        static int Grabbers(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;

        public IReadOnlyList<int> BalloonsOf(int t) => _balloons[t];
        public bool IsBalloon(IEntity? e) => e != null && _balloonIds.Contains(e.Eid);

        // ------------------------------------------------------------------ the rules' view

        /// <summary>:281-285 _held_rope: the segment a player holds (null = none).</summary>
        public PropBody? HeldRope(IPlayer? p)
        {
            if (!(p is PlayerBody pb))
                return null;
            int i = Rope.HeldBy(pb);
            return i >= 0 ? Rope.Segs[i] : null;
        }

        List<TgBody> Bodies()
        {
            _bodies.Clear();
            foreach (var p in Players())
            {
                var pb = p as PlayerBody;
                _bodies.Add(new TgBody
                {
                    Pid = p.PeerId,
                    Team = pb != null ? pb.Team : Teams.Get(p.PeerId, -1),
                    Pos = p.Position,
                    Mass = p.Mass,
                    HeldSeg = pb != null ? Rope.HeldBy(pb) : -1,
                });
            }
            return _bodies;
        }

        TgRope RopeView()
        {
            _ropeView.Pos.Clear();
            _ropeView.Mass.Clear();
            foreach (var s in Rope.Segs)
            {
                if (s == null || !s.Valid)
                    continue;
                _ropeView.Pos.Add(s.Position);
                _ropeView.Mass.Add(s.Mass);
            }
            return _ropeView;
        }

        /// <summary>game.inputs[pid].b, plus a human's press this tick from the press counters (a tap between two
        /// packets still heaves: PHASE4 TUG risk note).</summary>
        int ButtonsOf(int pid)
        {
            var inp = Game.Inputs.TryGetValue(pid, out var f) ? f : default;
            int b = (int)inp.Held;
            if (inp.Human && Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb)
                b |= pb.LastPressed & (int)(Buttons.Slap | Buttons.Use);
            return b;
        }

        // ------------------------------------------------------------------ the tick (:462-527)

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            Rope.Project(R.SegLen + RopeStretch, dt);   // TUNE: PhysX (see Rope.Project)
            _clock = S.Clock + dt;   // (TugRules.ServerTick adds dt itself; the mallet, labs and bots see the new clock)
            SwingMallet();
            DriveBots();
            LabTick(dt);
            bool live = S.Winner < 0 && S.Pause <= 0.0 && S.Countdown <= 0.0;
            R.ServerTick(S, dt, Bodies(), ButtonsOf, RopeView(), Stumps.Count, Game.Rng);
            if (live)
            {
                for (int t = 0; t < WinLines.Count; t++)
                    if (WinLines[t] != null && WinLines[t].Valid)
                        WinLines[t].Position = new Vec3((float)(R.Side(t) * R.WinX(S.RoundLeft)), 0.03f, 0);
            }
            if (live)
                Leash();
            ApplyLog();
            if (live && (int)(_clock * 2.0) % 4 == 0)
                for (int t = 0; t < 2; t++)
                    StockBalloons(t);
        }

        /// <summary>Do what the rules asked, in order.</summary>
        void ApplyLog()
        {
            foreach (var c in S.Log)
            {
                switch (c.Kind)
                {
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "respawn":
                        if (Game.PlayersByPeer.TryGetValue(c.A, out var rp) && rp != null)
                            Respawn(rp, c.V);
                        break;
                    case "freeze":
                        FreezeRound(c.Big);
                        break;
                    case "rope":
                        MakeRope();
                        break;
                    case "imp":
                        if (c.B == 0)
                        {
                            if (Rope.Valid(c.A))
                                Rope.Segs[c.A].ApplyCentralImpulse(new Vec3((float)c.X, 0, 0));
                        }
                        else if (Game.PlayersByPeer.TryGetValue(c.A, out var ip) && ip != null)
                            ip.ApplyCentralImpulse(new Vec3((float)c.X, 0, 0));
                        break;
                    case "tape":
                        if (c.B >= 0 && c.B < Stumps.Count && Rope.Tape(c.A, Stumps[c.B]))
                        {
                            Game.Sfx("tape", Rope.Segs[c.A].Position);
                            OnTape(Rope.Segs[c.A], Stumps[c.B], c.C);
                        }
                        break;
                    case "untape":
                        if (Rope.Untape(c.A))
                        {
                            Game.Fx("poof", Rope.Valid(c.A) ? Rope.Segs[c.A].Position : Vec3.Zero, 0.5);
                            if (c.C != 0 && Rope.Valid(c.A))
                                OnUntape(Rope.Segs[c.A], c.C);
                        }
                        break;
                }
            }
            S.Log.Clear();
        }

        /// <summary>:386-406 _leash: your legs pull the rope; a smaller team pulls harder per head (up to BIG_CREW).</summary>
        void Leash()
        {
            int s0 = TeamPlayers(0).Count, s1 = TeamPlayers(1).Count;
            int big = Math.Max(s0, s1);
            foreach (var p in Players())
            {
                if (!(p is PlayerBody pb))
                    continue;
                var seg = HeldRope(pb);
                if (seg == null)
                    continue;
                _onRopeT[pb.PeerId] = _clock;
                var f = Rope.Leash(pb, seg, R.LeashSlack, R.LeashK, R.Grip);   // TUNE: Jolt values LEASH_K 5000, GRIP 4000
                if (f == Vec3.Zero)
                    continue;
                pb.ApplyCentralForce(f);
                int size = pb.Team == 0 ? s0 : pb.Team == 1 ? s1 : 0;
                double mine = pb.Team >= 0 && size > 0 ? size : 1.0;
                seg.ApplyCentralForce(-f * (float)(Math.Min(big, R.BigCrew) / mine));
            }
        }

        // ------------------------------------------------------------------ hooks (:530-565)

        int SlotOf(IPlayer p)
        {
            var mates = TeamPlayers(p is PlayerBody pb ? pb.Team : TeamOf(p.PeerId));
            return Math.Max(0, mates.IndexOf(p)) * 2;
        }

        public override void OnPlayerFell(IPlayer p) => Respawn(p, SpawnPoint(p.PeerId, SlotOf(p)));

        public override void OnPropFell(IProp prop)
        {
            if (Rope.IndexOf(prop) >= 0)
            {
                S.Pause = 0.1;   // rope got yeeted, re-rack it
                return;
            }
            base.OnPropFell(prop);
        }

        /// <summary>:546-559 on_splat: a balloon soaks every enemy within SPLASH (and whoever it hit) off the rope.</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            if (!_balloonIds.Contains(prop.Eid))
                return;
            int who = prop.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            Game.PlayersByPeer.TryGetValue(who, out var thrower);
            var tpb = thrower as PlayerBody;
            Game.Fx("splash", prop.Position, 1.0);
            foreach (var p in Players())
            {
                if (Vec3.Distance(p.Position, prop.Position) > R.Splash && !ReferenceEquals(p, body))
                    continue;
                var pb = p as PlayerBody;
                if (pb == null)
                    continue;
                if (tpb != null && pb.Team == tpb.Team)
                    continue;   // enemies only
                bool wasOn = _clock - _onRopeT.Get(pb.PeerId, -9.0) < 0.1;
                pb.Knock(0.9);   // soaked: lets go of everything
                if (wasOn && who != 0 && (tpb == null || tpb.Team != pb.Team))
                    Soaks[who] = Soaks.Get(who, 0) + 1;
            }
        }

        public override void OnTape(IEntity a, IEntity b, int by)
        {
            if (by != 0)
                Tapes[by] = Tapes.Get(by, 0) + 1;
        }

        public override void OnUntape(IEntity a, int by) => S.Rips[by] = S.Rips.Get(by, 0) + 1;

        public override bool IsOver()
        {
            if (S.Winner >= 0 && Lab == "tug_bots")
                TugBotsEnd();
            return S.Winner >= 0;
        }

        public override HudData Hud()
        {
            var (center, timer, chips) = R.Hud(S);
            var h = new HudData { Title = Title, Timer = timer, Center = center };
            h.Extra["chips"] = chips;
            return h;
        }

        static GdDict<int, double> D(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>:597-619 results_text.</summary>
        public override string ResultsText()
        {
            var lines = new List<string> { R.Title, "" };
            int w = S.Winner;
            if (w < 0)
                w = S.Points[0] > S.Points[1] ? 0 : (S.Points[1] > S.Points[0] ? 1 : -1);
            if (w >= 0)
            {
                var names = new List<string>();
                foreach (var kv in Teams)
                    if (kv.Value == w && Game.PlayersByPeer.ContainsKey(kv.Key))
                        names.Add(PNameOf(kv.Key));
                lines.Add(GdFormat.F("%s WINS %d-%d%s", TeamRules.TeamNames[w], (long)S.Points[w], (long)S.Points[1 - w], ""));
                NoteAll(TeamIds(w), "Won tug of war");
                lines.Add(string.Join(", ", names));
            }
            else
                lines.Add("A DRAW. Everyone is covered in mud for nothing.");
            lines.Add("");
            Award(lines, D(S.Beats), "Drum major: %s (%d heaves on the beat)");
            Award(lines, D(S.Crews), "Heave captain: %s (%d full-crew heaves)");
            Award(lines, D(Soaks), "Water bomber: %s (soaked %d off the rope)");
            Award(lines, D(Tapes), "Rules lawyer: %s (taped the rope %d times)", AwardKind.Shame);
            Award(lines, D(S.Rips), "Tape ripper: %s (%d)");
            return string.Join("\n", lines);
        }

        public override List<int> TeamScore() => new List<int> { S.Points[0], S.Points[1] };

        // ------------------------------------------------------------------ client: the prompt (:625-660)

        /// <summary>:625-642 _held_kind, from what a client knows: the grip bit and the held entity's id in the synced
        /// flags (net_flags bit 0, eid &lt;&lt; 8) and that entity's name ("the rope" / "water balloon").</summary>
        string HeldKind(IPlayer p)
        {
            if (!(p is EntityBase pe) || (pe.NetFlags & 1) == 0)
                return "";
            int eid = pe.NetFlags >> 8;
            if (!Game.Entities.TryGetValue(eid, out var e) || !(e is PropBody pr))
                return "";
            return pr.PName == "the rope" ? "rope" : pr.PName == "water balloon" ? "balloon" : "";
        }

        /// <summary>:645-660 prompt_for.</summary>
        public override string PromptFor(IPlayer p)
        {
            string kind = HeldKind(p);
            if (kind == "rope")
            {
                var parts = new List<string> { "{slap} HEAVE on BOOM" };
                int t = p is PlayerBody pb ? pb.Team : -1;
                if (t >= 0)
                {
                    if (Vec3.Distance(p.Position, R.Stumps[1 - t]) < R.TapeReach + 0.5)
                        parts.Add("{use} rip tape");
                    else if (Vec3.Distance(p.Position, R.Stumps[t]) < R.TapeReach + 0.5)
                        parts.Add("{use} tape rope");
                }
                parts.Add("{grab} let go: drop");
                return "=" + string.Join("    ", parts);
            }
            if (kind == "balloon")
                return "={slap} throw    {grab} let go: drop";
            return "";
        }

        /// <summary>:1140-1141 unstuck_point: your side, your slot (SafeSpot is not ported: the slot itself).</summary>
        public override Vec3 UnstuckPoint(IPlayer p) => SpawnPoint(p.PeerId, SlotOf(p));
    }
}
