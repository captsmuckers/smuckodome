using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.TapeBridge;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.TapeBridge.BridgeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TapeBridge
{
    /// <summary>
    /// scripts/modes/tape_bridge.gd (DUCT TAPE BRIDGE, id "bridge") on ModeBase, the heaviest S-TAPE user. The pure rules
    /// are Core BridgeRules (cards 92/93: spawns, the snap planner, the wall cycle, the flood, junk, falls, scoring,
    /// HUD); this class builds the yard (TB-02), spawns the stakes, posts, junk, grills, coolers, water and the wall
    /// (TB-03), places and tapes pieces through GameSession.Tape (TB-04, TapeBridgeMode.Place.cs), applies the wall's
    /// teleports and pushes (TB-05), runs _mode_rules (no jumping the drain, no standing on the post, no throwing the
    /// BBQ, grill mass) and the hooks (TB-06), the prompt and the snap ghost (TB-07, client), the bots (TB-08,
    /// TapeBridgeMode.Bots.cs) and the labs (TapeBridgeMode.Labs.cs; Lab = Net.lab).
    /// TODO-L2: Build.Model (table, burger, hot dog), Build.Paint ("RED SIDE"), fx/sfx (the wall's client sounds),
    /// music, unstuck's safe_spot (the plain spot is used).
    /// </summary>
    public sealed partial class TapeBridgeMode : ModeBase, IRosterView
    {
        /// <summary>lobby.gd:8,21,26 (name, type, length, players), intros.gd:88-101 (the card), settings() 225-226.</summary>
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "bridge",
            Name = "DUCT TAPE BRIDGE",
            Type = MatchFormat.Teams,
            Length = "MEDIUM",
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "RED (left) vs BLUE (right): bridge the storm drain, then get your whole team, grill and cooler to your BBQ first.",
                How = new[]
                {
                    "{grab} junk from your pile and carry it to your lane: the ghost shows where it goes (green = both ends). {use} tapes it.",
                    "The drain is too wide to jump and the post in the middle won't hold you: build. The grill and cooler can't be thrown, carry them.",
                    "The middle wall drops for 15 s every 30 s: raid their pile, {use} on their bridge rips it. Caught on their side when it rises: sent home.",
                    "At 4:00 the team with the bigger share across wins (grill and cooler: half a point each).",
                },
                Tip = "Water rises, then floods at 2:30: soggy tape lets go.",
                Team = "Teams",
            },
            Settings = new[] { new GdDict<string, object?> { ["use"] = "bots" } },
            Labs = new[] { "bridge", "bridge_cantilever", "bridge_idle", "bridge_place", "bridge_wall", "bridge_wall_open", "bridge_wall_home",
                "bridge_rules", "bridge_1v1", "bridge_3v3", "bridge_bots", "bridge_settings" },
        };

        static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        static string TeamNameOf(int t) => TeamRules.TeamNames[t];

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>The rules' state (Core BridgeRules).</summary>
        public readonly TbState S = new TbState();
        public KinematicBody? WallBody;
        public KinematicBody? WaterBody;
        /// <summary>The two mid-drain posts (server).</summary>
        public readonly List<PropBody> Posts = new List<PropBody>();
        public readonly GdDict<int, long> SelfRips = new GdDict<int, long>();
        public int Snaps;
        readonly HashSet<int> _heldBbq = new HashSet<int>();
        double _rulesT;
        readonly List<TbBody> _bodies = new List<TbBody>();
        readonly Dictionary<int, TbEnt> _views = new Dictionary<int, TbEnt>();

        GameSession Gs => (GameSession)Game;

        public override void Configure()
        {
            CamDist = 9.0;
            CamPitch = -28.0;
            Title = "DUCT TAPE BRIDGE";
            Blurb = "Bridge the drain, get your team and BBQ across first.";
            KillY = -3.0;
            TimeLeft = R.Round;
            AllowTape = true;
            TapeFlexDeg = 7.0;
            TapeSnapLoad = 900.0;
            TapeSnapTime = 0.5;
            SpawnCenter = new Vec3(0, 1.3f, 6.0f);
            CamOffset = new Vec3(0, 13, 11);
            Scoring = new ModeScoring(this);
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Game.Roster.Lab != "" || LabOverride != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        public override SpawnData SpawnData(int pid) => TeamSpawnData(pid);

        /// <summary>:96-98 home_dir: the camera starts turned toward your own BBQ.</summary>
        public override Vec3 HomeDir(int team, Vec3 from) => R.Zone(team) - from;

        public override Vec3 SpawnPoint(int pid, int idx) => R.SpawnPoint(TeamOf(pid), idx);

        Vec3 Home(int t) => R.Home(t, Game.Rng);

        // ------------------------------------------------------------------ the yard (every peer, :230-265)

        public override void BuildStatic()
        {
            float C = (float)R.Canal;
            WallIn(new Vec3(-15, -10, -13), new Vec3(15, 0, 13), 55.0);
            var dirt = new Rgba(0.45f, 0.35f, 0.25f);
            Build.Box(transform, new Vec3(30, 1, 10), new Vec3(0, -0.5f, C + 5), Grass);
            Build.Box(transform, new Vec3(30, 1, 10), new Vec3(0, -0.5f, -C - 5), Grass);
            for (int t = 0; t < 2; t++)
            {
                var g = Grass.Lerp(TeamCol[t], 0.2);
                float hx = Math.Sign(R.Lanes[t]) * 7.5f;
                foreach (float s in new[] { 1f, -1f })
                    Build.Box(transform, new Vec3(15, 0.01f, 10), new Vec3(hx, 0.004f, s * (C + 5)), g, default, false);
            }
            Build.Box(transform, new Vec3(30, 5, 0.4f), new Vec3(0, -2.5f, C - 0.2f), dirt);
            Build.Box(transform, new Vec3(30, 5, 0.4f), new Vec3(0, -2.5f, -C + 0.2f), dirt);
            Build.Box(transform, new Vec3(30, 0.3f, C * 2), new Vec3(0, -5, 0), dirt.Darkened(0.3f));
            foreach (float z in new[] { C + 10f, -C - 10f })
                Build.FenceWall(transform, new Vec3(30, 1.4f, 0.2f), new Vec3(0, 0.7f, z));
            foreach (float x in new[] { -15f, 15f })
                foreach (float s in new[] { 1f, -1f })
                    Build.FenceWall(transform, new Vec3(0.2f, 1.4f, 10), new Vec3(x, 0.7f, s * (C + 5)));
            foreach (float s in new[] { 1f, -1f })
                Build.Box(transform, new Vec3((float)R.WallThick + 0.3f, 0.02f, 10), new Vec3(0, 0.01f, s * (C + 5)), new Rgba(0.95f, 0.8f, 0.1f), default, false);
            for (int t = 0; t < 2; t++)
            {
                var c = TeamCol[t];
                var zc = R.Zone(t);
                Build.Box(transform, new Vec3((float)R.ZoneHalf.X * 2, 0.02f, (float)R.ZoneHalf.Z * 2), zc + new Vec3(0, 0.01f, 0), new Rgba(c.R, c.G, c.B, 0.45f), default, false);
                Build.Board(transform, TeamNameOf(t) + " BBQ", zc + new Vec3(0, 0, -2.3f), 0.0, 44, new Rgba(1, 1, 1));
                // Build.model table / burger / hot dog (:257-259): placeholder primitives (TODO-L2 models)
                Build.Box(transform, new Vec3(1.8f, 0.8f, 0.9f), zc + new Vec3(0, 0.4f, -1.4f), DarkWood, default, false);
                Build.Box(transform, new Vec3(0.3f, 0.2f, 0.3f), zc + new Vec3(-0.4f, 0.9f, -1.4f), new Rgba(0.6f, 0.35f, 0.15f), default, false);
                Build.Box(transform, new Vec3(0.3f, 0.15f, 0.3f), zc + new Vec3(0.4f, 0.875f, -1.4f), new Rgba(0.85f, 0.45f, 0.3f), default, false);
                // Build.paint "<TEAM> SIDE" (:260): TODO-L2 (Build.Paint is not ported)
            }
            Build.Surround(transform, Vec3.Zero, new Vec2(15, 13.5f), 15, "nwe");
            // (Godot sinks surround()'s big ground plane to -5.4 so it doesn't cover the drain: the Unity placeholder has none)
        }

        // ------------------------------------------------------------------ server entities (:268-362)

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> L(Vec3 v) => L(v.X, v.Y, v.Z);
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B, c.A);
        static GdDict<string, object?> Part(Vec3 size, Rgba col, Vec3 off = default, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["size"] = L(size), ["color"] = C(col) };
            if (off != Vec3.Zero) d["offset"] = L(off);
            if (nocol) d["nocol"] = true;
            return d;
        }

        public override void ServerStart()
        {
            float Cn = (float)R.Canal;
            for (int t = 0; t < 2; t++)
            {
                foreach (double dx in R.StakeDx)
                    foreach (float s in new[] { 1f, -1f })
                    {
                        var d = new GdDict<string, object?>
                        {
                            ["parts"] = new List<object?>
                            {
                                Part(new Vec3(0.6f, 0.3f, 0.6f), new Rgba(0.55f, 0.55f, 0.6f)),
                                new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.07, ["height"] = 0.7, ["offset"] = L(0.38, 0.4, 0), ["color"] = C(TeamCol[t]), ["nocol"] = true },
                            },
                            ["sock"] = new List<object?> { L(0, 0.15, -0.3 * s) },
                            ["team"] = (long)t,
                        };
                        Anchor(d, new Vec3((float)(R.Lanes[t] + dx), -0.1f, s * (Cn + 0.25f)));
                    }
                // A thin concrete post in the middle of the lane: holds the bridge, too thin to stand on.
                var socks = new List<object?>();
                foreach (double dx in R.StakeDx)
                    foreach (float s in new[] { 1f, -1f })
                        socks.Add(L(dx, 2.5, s * 0.42));
                var post = Anchor(new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        Part(new Vec3(3.8f, 5.0f, (float)R.PierDepth), new Rgba(0.62f, 0.62f, 0.65f)),
                        Part(new Vec3(3.8f, 0.04f, 0.12f), TeamCol[t], new Vec3(0, 2.51f, 0), true),
                    },
                    ["sock"] = socks,
                    ["team"] = (long)t,
                }, new Vec3((float)R.Lanes[t], -2.45f, 0));
                Posts.Add(post);
            }
            for (int t = 0; t < 2; t++)
            {
                float px = (float)R.PileX(t);
                float s = Math.Sign(R.Lanes[t]);
                for (int i = 0; i < 4; i++)
                    Junk("Plank", Plank, Wood.Darkened(i * 0.06f), 14.0, new Vec3(px, 0.08f, Cn + 3.6f + i * 0.62f));
                for (int i = 0; i < 2; i++)
                    Junk("Barn door", new Vec3(3.0f, 0.1f, 1.0f), new Rgba(0.62f, 0.22f, 0.18f).Lightened(i * 0.1f), 18.0, new Vec3(s * 1.25f, 0.07f + i * 0.12f, Cn + 8.0f), Math.PI * 0.5);
                Junk("Ladder", new Vec3(3.8f, 0.1f, 0.58f), new Rgba(0.75f, 0.75f, 0.78f), 9.0, new Vec3(s * 2.75f, 0.07f, Cn + 7.9f), Math.PI * 0.5);
            }
            bool solo = Game.Roster.Players.Count <= 2;
            for (int t = 0; t < 2; t++)
            {
                string tn = TeamNameOf(t).Substring(0, 1) + TeamNameOf(t).Substring(1).ToLowerInvariant();
                var g = Gs.SpawnAt("prop", R.BbqHome(t, false), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        Part(new Vec3(1.0f, 0.5f, 0.6f), Black, new Vec3(0, 0.45f, 0)),
                        Part(new Vec3(0.9f, 0.45f, 0.5f), new Rgba(0.25f, 0.25f, 0.25f), new Vec3(0, -0.05f, 0)),
                        new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.12, ["offset"] = L(0, 0.78, 0), ["color"] = C(TeamCol[t]), ["nocol"] = true },
                    },
                    ["mass"] = solo ? R.GrillSmall : R.GrillBig, ["value"] = 0L, ["fragility"] = 0.0, ["label_h"] = 1.4, ["name"] = tn + " grill", ["bbq"] = true,
                });
                S.Grills[t] = g.Eid;
                var c = Gs.SpawnAt("prop", R.BbqHome(t, true), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        Part(new Vec3(0.8f, 0.5f, 0.5f), TeamCol[t].Lerp(White, 0.3)),
                        Part(new Vec3(0.82f, 0.08f, 0.52f), White, new Vec3(0, 0.27f, 0), true),
                    },
                    ["mass"] = 20.0, ["value"] = 0L, ["fragility"] = 0.0, ["label_h"] = 0.9, ["name"] = tn + " cooler", ["bbq"] = true,
                });
                S.Coolers[t] = c.Eid;
            }
            WaterBody = (KinematicBody)Gs.SpawnAt("kinematic", new Vec3(0, (float)R.WaterStart, 0), Quat.Identity, new GdDict<string, object?>
            {
                ["parts"] = new List<object?> { Part(new Vec3(30, 0.06f, Cn * 2 - 0.1f), new Rgba(0.3f, 0.5f, 0.6f, 0.78f), default, true) },
            });
            // The wall: one tall slab the length of the yard, from the drain floor up to WALL_H; sinks when it opens.
            float span = (Cn + 10f) * 2f;
            float wh = (float)R.WallH, th = (float)R.WallThick;
            float hy = (wh + 5f) * 0.5f;
            var parts = new List<object?> { Part(new Vec3(th, wh + 5f, span), new Rgba(1.0f, 0.6f, 0.15f, 0.5f), new Vec3(0, hy - 5f, 0)) };
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                parts.Add(Part(new Vec3(0.02f, 0.5f, span), TeamCol[k], new Vec3(sx * (th * 0.5f + 0.01f), wh - 0.3f, 0), true));
                parts.Add(Part(new Vec3(0.02f, 0.3f, span), TeamCol[k], new Vec3(sx * (th * 0.5f + 0.01f), 0.15f, 0), true));
            }
            parts.Add(Part(new Vec3(th + 0.1f, 0.15f, span), new Rgba(0.95f, 0.8f, 0.1f), new Vec3(0, wh, 0), true));
            for (int i = 0; i < 13; i++)
                parts.Add(Part(new Vec3(th + 0.06f, wh - 0.6f, 0.18f), new Rgba(0.15f, 0.15f, 0.15f), new Vec3(0, (wh - 0.6f) * 0.5f + 0.3f, -span * 0.5f + 1.0f + i * (span - 2.0f) / 12.0f), true));
            WallBody = (KinematicBody)Gs.SpawnAt("kinematic", Vec3.Zero, Quat.Identity, new GdDict<string, object?> { ["parts"] = parts, ["friction"] = 0.1 });
            WallFlags();
        }

        public static readonly Vec3 Plank = new Vec3(3.4f, 0.12f, 0.5f);

        /// <summary>:330-336 _anchor: a frozen, ungrabbable 500 kg prop with sockets.</summary>
        PropBody Anchor(GdDict<string, object?> d, Vec3 pos)
        {
            d["frozen"] = true;
            d["nograb"] = true;
            d["fragility"] = 0.0;
            d["name"] = "";
            d["mass"] = 500.0;
            return (PropBody)Gs.SpawnAt("prop", pos, Quat.Identity, d);
        }

        /// <summary>:349-362 _junk: a plank / barn door / ladder (data "span", "junk").</summary>
        public PropBody Junk(string pname, Vec3 span, Rgba col, double mass, Vec3 pos, double yaw = 0.0, int eid = -1, Vec3? vel = null)
        {
            var d = new GdDict<string, object?> { ["name"] = pname, ["size"] = L(span), ["color"] = C(col), ["mass"] = mass, ["fragility"] = 0.0, ["span"] = L(span), ["junk"] = pname };
            if (pname == "Ladder")
            {
                d.Remove("size");
                var p = new List<object?>
                {
                    Part(new Vec3(span.X, 0.1f, 0.08f), col, new Vec3(0, 0, -0.25f)),
                    Part(new Vec3(span.X, 0.1f, 0.08f), col, new Vec3(0, 0, 0.25f)),
                    Part(new Vec3(span.X - 0.1f, 0.06f, 0.46f), new Rgba(col.R, col.G, col.B, 0.0f)),
                };
                for (int k = 0; k < 9; k++)
                    p.Add(Part(new Vec3(0.06f, 0.07f, 0.5f), col, new Vec3(-1.6f + k * 0.4f, 0.02f, 0), true));
                d["parts"] = p;
            }
            if (vel != null)
                d["vel"] = L(vel.Value);
            var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw);
            var j = (PropBody)(eid >= 0 ? Gs.SpawnAs(eid, "prop", pos, rot, d) : Gs.SpawnAt("prop", pos, rot, d));
            if (!S.Junk.Contains(j.Eid))
                S.Junk.Add(j.Eid);
            return j;
        }

        // ------------------------------------------------------------------ the rules' view

        /// <summary>:368-370 _st: junk 0 loose, 1 + team taped down (a client reads it from net_flags).</summary>
        public static int St(IEntity? e)
        {
            if (!(e is PropBody p))
                return 0;
            return p.IsPuppet ? p.NetFlags >> 8 : p.State;
        }

        static Vec3 V3(object? o) => o is System.Collections.IList l && l.Count >= 3 ? new Vec3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2])) : Vec3.Zero;

        /// <summary>Data "span" of a bridge piece (null = not one).</summary>
        public static Vec3? SpanOf(IEntity? e) => e is PropBody p && p.Data.TryGetValue("span", out var s) ? V3(s) : (Vec3?)null;

        /// <summary>The rules' view of a prop (fresh every call).</summary>
        TbEnt View(PropBody p)
        {
            if (!_views.TryGetValue(p.Eid, out var v))
            {
                v = new TbEnt { Eid = p.Eid };
                if (p.Data.TryGetValue("sock", out var so) && so is System.Collections.IList sl)
                {
                    v.Sock = new List<Vec3>();
                    foreach (var o in sl)
                        v.Sock.Add(V3(o));
                }
                v.Span = SpanOf(p);
                v.Bbq = p.Data.ContainsKey("bbq");
                _views[p.Eid] = v;
            }
            var q = p.Rotation;
            v.Pos = p.Position;
            v.BX = Vec3.Transform(Vec3.UnitX, q);
            v.BY = Vec3.Transform(Vec3.UnitY, q);
            v.BZ = Vec3.Transform(Vec3.UnitZ, q);
            v.State = St(p);
            v.Taped = p.Meta.TryGetValue("taped", out var tp) ? (int)GdVar.Int(tp) : 0;
            v.Vel = p.Velocity;
            v.Mass = p.Mass;
            return v;
        }

        /// <summary>Every stake, post and piece of junk (sockets()' input), in entity order.</summary>
        public List<TbEnt> BridgeEnts()
        {
            var o = new List<TbEnt>();
            foreach (var kv in Game.Entities)
                if (kv.Value is PropBody p && p.Valid && (p.Data.ContainsKey("sock") || p.Data.ContainsKey("span")))
                    o.Add(View(p));
            return o;
        }

        /// <summary>:392-454 plan (Core BridgeRules.Plan) for a piece.</summary>
        public TbPlan? PlanFor(Vec3 pos, Vec3 aim, PropBody? piece)
        {
            if (piece == null || !piece.Valid || SpanOf(piece) == null)
                return null;
            var ents = BridgeEnts();
            TbEnt? me = null;
            foreach (var e in ents)
                if (e.Eid == piece.Eid)
                    me = e;
            return R.Plan(pos, aim, me ?? View(piece), ents);
        }

        /// <summary>The plan's transform as a rotation (basis columns X, Y, Z).</summary>
        public static Quat PlanRot(TbPlan pl)
        {
            var m = new System.Numerics.Matrix4x4(pl.X.X, pl.X.Y, pl.X.Z, 0, pl.Y.X, pl.Y.Y, pl.Y.Z, 0, pl.Z.X, pl.Z.Y, pl.Z.Z, 0, 0, 0, 0, 1);
            return Quat.Normalize(Quat.CreateFromRotationMatrix(m));
        }

        List<TbBody> Bodies()
        {
            _bodies.Clear();
            foreach (var p in Players())
            {
                var pb = p as PlayerBody;
                _bodies.Add(new TbBody
                {
                    Pid = p.PeerId,
                    PName = p.PName,
                    Team = pb != null ? pb.Team : Teams.Get(p.PeerId, -1),
                    Pos = p.Position,
                    Grab = pb != null && pb.GrabTarget != null ? pb.GrabTarget.Eid : 0,
                });
            }
            return _bodies;
        }

        /// <summary>S.Ents = the junk, grills and coolers as they are now.</summary>
        void SyncEnts()
        {
            S.Ents.Clear();
            foreach (int id in S.Junk)
                if (Game.Entities.TryGetValue(id, out var e) && e is PropBody p && p.Valid)
                    S.Ents[id] = View(p);
            for (int t = 0; t < 2; t++)
                foreach (int id in new[] { S.Grills[t], S.Coolers[t] })
                    if (Game.Entities.TryGetValue(id, out var e) && e is PropBody p && p.Valid)
                        S.Ents[id] = View(p);
            S.WallY = WallBody != null && WallBody.Valid ? WallBody.Position.Y : 0f;
        }

        /// <summary>Do what the rules asked, in order; then write back what they moved by hand (the wall's junk and BBQ
        /// pushes) and the junk state.</summary>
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
                    case "release":
                        if (Game.PlayersByPeer.TryGetValue(c.A, out var rl) && rl is PlayerBody rlb && rlb.GrabTarget != null)
                            rlb.Release();
                        break;
                    case "untape":
                        if (Game.Entities.TryGetValue(c.A, out var ue))
                            Game.Untape(ue, c.B);
                        break;
                    case "despawn":
                        if (Game.Entities.TryGetValue(c.A, out var de))
                            Game.Fx("splash", new Vec3(de.Position.X, (float)S.WaterY, de.Position.Z), 0.8);
                        Game.Despawn(c.A);
                        _views.Remove(c.A);
                        break;
                    case "spawn":
                        Junk("Plank", Plank, Wood, 14.0, c.V, 0.0, c.A, new Vec3(0, 0, -1));   // (the rules listed it already)
                        break;
                    case "reset":
                        if (Game.Entities.TryGetValue(c.A, out var re) && re is IProp rpr)
                        {
                            ResetProp(rpr, c.V);
                            ((EntityBase)re).LastV = Vec3.Zero;
                        }
                        break;
                    case "prop_fell":
                        if (Game.Entities.TryGetValue(c.A, out var pe) && pe is IProp pp)
                            base.OnPropFell(pp);
                        break;
                }
            }
            S.Log.Clear();
            foreach (var kv in S.Ents)
            {
                if (!Game.Entities.TryGetValue(kv.Key, out var e) || !(e is PropBody p) || !p.Valid)
                    continue;
                var v = kv.Value;
                if (Vec3.DistanceSquared(v.Pos, p.Position) > 1e-8f)
                {
                    p.Position = v.Pos;
                    if (v.Vel == Vec3.Zero)
                        p.Velocity = Vec3.Zero;
                }
                if (!v.Bbq)
                    p.State = v.State;
            }
        }

        /// <summary>:127-131 _wall_flags: bit 1 = the wall, bit 2 = open, bits 8+ = whole seconds until it changes.</summary>
        void WallFlags()
        {
            if (WallBody == null || !WallBody.Valid)
                return;
            int left = (int)Math.Ceiling(R.WallLeft(S));
            WallBody.NetFlags = 2 | (S.WallOpen ? 4 : 0) | (left << 8);
        }

        // ------------------------------------------------------------------ the tick (:651-718)

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            DriveBots();
            SyncEnts();
            R.ServerTick(S, Bodies(), dt, Game.Rng, Gs.ReserveEid);
            ApplyLog();
            WallFlags();
            if (WallBody != null && WallBody.Valid)
                WallBody.MoveTo(new Vec3(0, S.WallY, 0), Quat.Identity);
            if (WaterBody != null && WaterBody.Valid)
                WaterBody.MoveTo(new Vec3(0, (float)S.WaterY, 0), Quat.Identity);
            LabTick(dt);
            ModeRules(dt);
            CheckFalls();
        }

        /// <summary>game.gd:599-607 _check_falls for this mode (GameSession has no fall check yet): kill_y -3 for people,
        /// kill_y - 10 for props.</summary>
        void CheckFalls()
        {
            foreach (var p in Players())
                if (p.Position.Y < KillY)
                    OnPlayerFell(p);
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
                if (kv.Value is PropBody pr && pr.Valid && pr.Position.Y < KillY - 10.0)
                    OnPropFell(pr);
        }

        /// <summary>:745-756 _over_deck: on or over a piece of junk somebody taped down (seams count).</summary>
        public bool OverDeck(Vec3 pos)
        {
            foreach (int id in S.Junk)
            {
                if (!Game.Entities.TryGetValue(id, out var e) || !(e is PropBody p) || !p.Valid || St(p) == 0)
                    continue;
                var l = PlayerBody.ToLocal(p, pos);
                var sp = SpanOf(p)!.Value;
                if (Math.Abs(l.X) < sp.X * 0.5f + 0.35f && Math.Abs(l.Z) < sp.Z * 0.5f + 0.35f && l.Y > -0.5f && l.Y < 2.2f)
                    return true;
            }
            return false;
        }

        static readonly List<int> _ex = new List<int> { 0 };

        /// <summary>:763-810 _mode_rules: no sailing over open water, no standing on the post, the BBQ only drops when let
        /// go, and the grill weighs what the team's size says.</summary>
        void ModeRules(double dt)
        {
            float Cn = (float)R.Canal;
            foreach (var ip in Players())
            {
                if (!(ip is PlayerBody p) || !p.Valid)
                    continue;
                var pp = p.Position;
                _ex[0] = p.Eid;
                if (Math.Abs(pp.Z) < Cn - 0.25f && pp.Y > -0.4f && p.Vehicle == null && p.GrabTarget == null && p.Ground() == null)
                {
                    var under = Game.Physics.Ray(pp, pp - Vec3.UnitY * 3.0f, 1u, _ex);
                    bool deck = OverDeck(pp) || (under != null && under.Value.Entity is PropBody);
                    if (!deck)
                    {
                        var v = p.Velocity;
                        var hv = new Vec3(v.X, 0, v.Z);
                        if (hv.Length() > R.OpenMaxV)
                        {
                            var keep = Vec3.Normalize(hv) * (float)R.OpenMaxV;
                            p.Velocity = new Vec3(keep.X, v.Y, keep.Z);
                        }
                        p.ApplyCentralForce(-Vec3.UnitY * 9.8f * p.Mass);   // (and it drops twice as fast)
                    }
                }
                if (Math.Abs(pp.Z) < 0.6f && pp.Y > -0.6f && pp.Y < 1.6f)
                {
                    var hit = Game.Physics.Ray(pp, pp - Vec3.UnitY * 1.4f, 1u, _ex);
                    if (hit != null && hit.Value.Entity is PropBody hp && Posts.Contains(hp) && !OverDeck(pp))
                    {
                        float side = Math.Abs(pp.Z) > 0.02f ? Math.Sign(pp.Z) : (Game.Rng.Randf() < 0.5 ? 1f : -1f);
                        p.ApplyCentralImpulse(new Vec3(0, -1.0f, side * 3.5f) * p.Mass);
                        p.Knock(0.6);
                    }
                }
            }
            for (int t = 0; t < 2; t++)
                foreach (int id in new[] { S.Grills[t], S.Coolers[t] })
                {
                    if (!Game.Entities.TryGetValue(id, out var e) || !(e is EntityBase eb) || !eb.Valid)
                        continue;
                    bool held = Grabbers(eb) > 0;
                    if (!held && _heldBbq.Contains(id))
                    {
                        var v = eb.Velocity;   // just let go: whatever speed a throw gave it, it only drops
                        eb.Velocity = new Vec3(0, Math.Min(v.Y, 0f), 0);
                    }
                    if (held)
                        _heldBbq.Add(id);
                    else
                        _heldBbq.Remove(id);
                }
            _rulesT -= dt;
            if (_rulesT <= 0.0)
            {
                _rulesT = 1.0;
                for (int t = 0; t < 2; t++)
                {
                    if (!Game.Entities.TryGetValue(S.Grills[t], out var g) || !(g is EntityBase gb) || !gb.Valid)
                        continue;
                    double kg = R.GrillKg(TeamPlayers(t).Count);
                    if (Math.Abs(gb.Mass - kg) > 0.1)
                        gb.Mass = (float)kg;
                }
            }
        }

        static int Grabbers(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;

        TbBody? BodyOf(IPlayer p)
        {
            foreach (var b in Bodies())
                if (b.Pid == p.PeerId)
                    return b;
            return null;
        }

        // ------------------------------------------------------------------ hooks (:813-866)

        public override void OnPlayerFell(IPlayer p)
        {
            var b = BodyOf(p);
            if (b == null)
                return;
            Game.Fx("splash", new Vec3(p.Position.X, (float)S.WaterY, p.Position.Z), 1.2);
            R.OnPlayerFell(S, b, Game.Rng);
            ApplyLog();
        }

        public override void OnPropFell(IProp prop)
        {
            if (!(prop is PropBody pb))
            {
                base.OnPropFell(prop);
                return;
            }
            SyncEnts();
            var v = S.Ents.TryGetValue(prop.Eid, out var tv) ? tv : View(pb);
            bool bbq = false;
            for (int t = 0; t < 2; t++)
                bbq |= prop.Eid == S.Grills[t] || prop.Eid == S.Coolers[t];
            R.OnPropFell(S, Bodies(), v, Game.Rng);
            if (bbq)
                Game.Fx("splash", new Vec3(prop.Position.X, (float)S.WaterY, prop.Position.Z), 0.8);
            ApplyLog();
        }

        public override void OnUntape(IEntity a, int by)
        {
            var bodies = Bodies();
            R.OnUntape(S, St(a), by, bodies);
        }

        public override void OnTapeSnap(IEntity a, IEntity b) => Snaps++;

        public override bool IsOver()
        {
            string lab = Lab;
            if (lab == "bridge_1v1" || lab == "bridge_3v3" || lab == "bridge_bots")
                LabSimEnd();
            return TimeLeft == 0.0 || S.Winner >= 0;
        }

        /// <summary>:856-865 hud.</summary>
        public override HudData Hud()
        {
            var (center, chips) = R.Hud(S, Bodies());
            var h = new HudData { Title = Title, Timer = TimeLeft, Center = center };
            h.Extra["chips"] = chips;
            return h;
        }

        public double PointsOf(int t) => R.Points(S, Bodies(), t);

        static GdDict<int, double> D(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>:868-890 results_text (P4-TB-01's lines, here on the engine side like Tug's).</summary>
        public override string ResultsText()
        {
            var lines = new List<string> { "DUCT TAPE BRIDGE", "" };
            int w = S.Winner;
            if (w < 0)
            {
                double p0 = PointsOf(0), p1 = PointsOf(1);
                w = p0 > p1 + 0.001 ? 0 : (p1 > p0 + 0.001 ? 1 : -1);
                lines.Add(GdFormat.F("Time! RED %.1f - %.1f BLUE (share of the team across + half a point each for the grill and cooler)", p0, p1));
            }
            else
                lines.Add(GdFormat.F("%s TEAM got everyone and the BBQ across with %ds to spare!", TeamNameOf(w), (long)TimeLeft));
            if (w >= 0)
            {
                lines.Add(GdFormat.F("%s WINS. The other team eats chips. Just chips.", TeamNameOf(w)));
                NoteAll(TeamIds(w), "Bridge winners");
            }
            else
                lines.Add("A draw. Everyone eats chips.");
            lines.Add(GdFormat.F("Tape snapped %d times, %d pieces of junk swept away. The wall dropped %d times.", (long)Snaps, (long)S.Lost, (long)S.WallOpens));
            lines.Add("");
            Award(lines, D(S.PlacedBy), "Master builder: %s (%d pieces taped)");
            Award(lines, D(S.Rips), "Saboteur: %s (ripped %d of theirs)");
            Award(lines, D(SelfRips), "Own goal: %s (ripped %d of their own team's)", AwardKind.Shame);
            Award(lines, D(S.Dunks), "Swimmer: %s (fell in %d times)", AwardKind.Shame);
            Award(lines, D(S.SentHome), "Left behind enemy lines: %s (sent home %d times)", AwardKind.Shame);
            return string.Join("\n", lines);
        }

        public override List<int> TeamScore() => new List<int> { S.Across[0], S.Across[1] };

        /// <summary>:1500-1506 unstuck_point: your bank; already across: the far bank by your lane (safe_spot is not
        /// ported: the first candidate).</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            int t = Math.Max(0, TeamOf(p.PeerId));
            var b = BodyOf(p);
            if (b != null && R.IsAcross(b))
                return new Vec3((float)R.Lanes[t], 1.3f, (float)(-R.Canal - 1.6));
            return Home(t);
        }
    }
}
