using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Firefighters;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>
    /// scripts/modes/firefighters.gd (FIRE WARS, id "fire") on ModeBase. The pure fire rules are Core FireRules (cards
    /// 98/99: geometry, ignite / extinguish, the fires tick, molotov splats, torches, ground fires, callouts, the
    /// neighbour, the winner, the HUD bars); this class builds the street and the two houses with their MOLOTOVS crate
    /// buttons (FF-02), spawns the rooms (frozen fx props whose health = fire, state = soot), the hoses and molotovs and
    /// applies the rules' call list (FF-03), runs the tools tick (ammo, throws, the crate's click and hold, FF-04), the
    /// hoses (take / drop / place / tether, the spray: raycast arc, push, soak, knock, smashed bottles; FF-05,
    /// FirefightersMode.Hoses.cs), the cats and the neighbour (FF-06), the client side (FfStateMsg, prompt, bottles in
    /// hand, the landing reticle; FF-07, FirefightersMode.Client.cs), the bots (FF-08, FirefightersMode.Bots.cs) and the
    /// labs (FirefightersMode.Labs.cs). TODO-L2: models (cat lady, firetruck hull, crate, bushes), Build.Paint, Build
    /// FenceLine, fx/sfx (stubs: the mode keeps its own sound tally for the molotov lab), music, particles.
    /// </summary>
    public sealed partial class FirefightersMode : ModeBase, IRosterView
    {
        /// <summary>lobby.gd:8,21,26, intros.gd:102-115, settings() 153-158.</summary>
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "fire",
            Name = "FIRE WARS",
            Type = MatchFormat.Teams,
            Length = "MEDIUM",
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "RED vs BLUE across the fence: burn their house, save yours.",
                How = new[]
                {
                    "Aim at your MOLOTOVS crate and {grab} for bottles (hold: up to 3). {slap} lobs one where you look; look up = further.",
                    "{use} by your hose takes it, hold {slap} to spray (look up for upstairs). Water knocks their throwers flat.",
                    "Cats jump out of burning windows: get one into the cat lady's basket for +3%.",
                    "Most house left when the clock runs out wins. A house at 0% loses on the spot.",
                },
                Tip = "Fires grow and spread: a room left burning eats the house. Hitting your own house is an OWN GOAL.",
                Team = "Teams",
            },
            Settings = new[]
            {
                new GdDict<string, object?>
                {
                    ["id"] = "round_time", ["label"] = "ROUND TIME", ["default"] = 90L, ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { 60L, "1:00" }, new List<object?> { 90L, "1:30" }, new List<object?> { 120L, "2:00" } },
                    ["help"] = "How long the houses burn. Most house left at the end wins.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "hose", "hose_up", "molotov", "fire_wall", "fire_cat", "fire_1v1", "fire_3v3", "fire_8v8", "fire_bots", "fire_settings" },
        };

        // ------------------------------------------------------------------ consts (firefighters.gd:15-49; the rest in FireRules)
        public const double Tether = 15.0;
        public static readonly Vec3 Basket = new Vec3(-17.0f, 1.25f, 0.0f);
        public const double BasketR = 0.75;
        public const double CatLadyX = -17.0;
        public const double CatRepair = 3.0;
        public const double SoakEnemy = 0.8;
        public const double SoakMate = 0.9;
        public const int AmmoMax = 3;
        public const double RefillT = 0.45;
        public const double ThrowCdT = 0.5;
        public const double FenceH = 2.6;
        static readonly Rgba[] HouseColors = { new Rgba(0.86f, 0.32f, 0.27f), new Rgba(0.33f, 0.52f, 0.9f) };
        static readonly Rgba[] RoofColors = { new Rgba(0.42f, 0.12f, 0.1f), new Rgba(0.12f, 0.18f, 0.4f) };
        static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        static readonly Rgba BottleGreen = new Rgba(0.3f, 0.6f, 0.32f, 0.9f);
        static string TeamNameOf(int t) => TeamRules.TeamNames[t];

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>The fire side of the state (Core FireRules).</summary>
        public readonly FfState S = new FfState();
        readonly FfRoster _ro = new FfRoster();
        /// <summary>[team][room] the room props (server).</summary>
        public readonly PropBody?[][] Rooms = { new PropBody?[6], new PropBody?[6] };
        public readonly List<PropBody> Hoses = new List<PropBody>();
        /// <summary>Cats: eid -&gt; info (server).</summary>
        public readonly Dictionary<int, CatInfo> Cats = new Dictionary<int, CatInfo>();
        // tools (server)
        public readonly GdDict<int, long> Ammo = new GdDict<int, long>();
        readonly GdDict<int, double> _refill = new GdDict<int, double>();
        readonly GdDict<int, double> _throwCd = new GdDict<int, double>();
        readonly GdDict<int, int> _prevB = new GdDict<int, int>();
        public readonly GdDict<int, PropBody> HeldHose = new GdDict<int, PropBody>();
        double _stT;
        // awards
        public readonly GdDict<int, long> Hosed = new GdDict<int, long>();
        public readonly GdDict<int, long> HosedMates = new GdDict<int, long>();
        public readonly GdDict<int, long> Caught = new GdDict<int, long>();
        public readonly GdDict<int, long> RescuedBy = new GdDict<int, long>();
        public readonly GdDict<int, long> Thrown = new GdDict<int, long>();
        public readonly GdDict<int, long> Smashed = new GdDict<int, long>();
        public readonly GdDict<int, long> Stocked = new GdDict<int, long>();
        /// <summary>Sounds asked for this match (Godot's Audio.tally for the molotov lab; the sound system is a stub).</summary>
        public readonly GdDict<string, long> SfxTally = new GdDict<string, long>();
        double _catT = 20.0;

        GameSession Gs => (GameSession)Game;

        public sealed class CatInfo
        {
            public double T;
            public int Team;
            public bool Jumped, Landed, Hop;
            public double AiT;
        }

        public override void Configure()
        {
            CamDist = 8.0;
            CamPitch = -16.0;
            Title = "FIRE WARS";
            Blurb = "Burn their house, save yours.";
            TimeLeft = R.RoundTime;
            CamFocus = new Vec3(0, 1.5f, 0);
            CamOffset = new Vec3(0, 14, 16);
            PropsPassBarriers = true;   // (molotovs fly over the fence: Build.Barrier is player-only)
            Scoring = new ModeScoring(this);
            ConfigureNet();
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Game.Roster.Lab != "" || LabOverride != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        static float F(int t) => (float)R.F(t);

        /// <summary>:135-139 spawn_data: the team hat, and the body in the team colour.</summary>
        public override SpawnData SpawnData(int pid)
        {
            var d = TeamSpawnData(pid);
            d.Values["color"] = PlayerBody.ColorData(TeamCol[(int)GdVar.Int(d.Values["team"])]);
            return d;
        }

        public override Vec3 HomeDir(int team, Vec3 from) => R.HomeDir(team, from);

        public override Vec3 SpawnPoint(int pid, int idx) => R.SpawnPoint(TeamOf(pid), idx);

        /// <summary>:122-123 hoses_of.</summary>
        public List<PropBody> HosesOf(int t)
        {
            var o = new List<PropBody>();
            foreach (var h in Hoses)
                if (h != null && h.Valid && TeamOfHose(h) == t)
                    o.Add(h);
            return o;
        }

        static int TeamOfHose(PropBody h) => h.Meta.TryGetValue("team", out var v) ? (int)GdVar.Int(v) : -1;

        // ------------------------------------------------------------------ level (every peer, :163-291)

        public override void BuildStatic()
        {
            if (Game != null && Game.IsServer)
                TimeLeft = GdVar.Float(Setting("round_time") ?? 90L);   // (here, before game.gd's short-rounds cut)
            WallIn(new Vec3(-24, -3, -26), new Vec3(24, 0, 26));
            Build.Box(transform, new Vec3(48, 1, 52), new Vec3(0, -0.5f, 0), Grass);
            Build.Box(transform, new Vec3(48, 0.02f, 8), new Vec3(0, 0.01f, 0), Asphalt, default, false);
            for (int t = 0; t < 2; t++)
            {
                var tc = TeamCol[t];
                float s = -F(t);
                Build.Box(transform, new Vec3(48, 0.12f, 0.8f), new Vec3(0, 0.06f, s * 4.4f), tc.Darkened(0.15f), default, false);
                Build.Box(transform, new Vec3(48, 0.03f, 0.9f), new Vec3(0, 0.025f, s * 0.6f), tc, default, false);
                // (:175-176: readable from your own side; here from either side: the other team saw it upside down)
                foreach (float x in new[] { -13f, 0f, 13f })
                    if (WorldText.Of(Build.Paint(transform, TeamNameOf(t) + " SIDE", new Vec3(x, 0.035f, s * 2.3f), 220, tc.Lightened(0.15), t == 0 ? 180.0 : 0.0)) is WorldText side)
                        side.FaceViewer = true;
                BuildHouse(t);
            }
            BuildFence();
            // The cat lady's basket out over the fence (:181-190), with an LED per side for what it's worth.
            var bk = Basket;
            Build.Cyl(transform, 0.06, bk.Y - 0.15, new Vec3(bk.X, (bk.Y - 0.15f) * 0.5f, bk.Z), new Rgba(0.45f, 0.32f, 0.2f), default, false);
            Build.Cyl(transform, 0.55, 0.06, bk + new Vec3(0, -0.15f, 0), new Rgba(0.62f, 0.45f, 0.25f), default, false);
            for (int k = 0; k < 12; k++)
            {
                double a = Math.PI * 2.0 * k / 12.0;
                Build.Box(transform, new Vec3(0.3f, 0.42f, 0.05f), bk + new Vec3((float)Math.Cos(a) * 0.55f, 0.06f, (float)Math.Sin(a) * 0.55f),
                    new Rgba(0.7f, 0.52f, 0.3f), new Vec3(0, (float)(-a * 180.0 / Math.PI + 90.0), 0), false);
            }
            Build.Cyl(transform, 0.5, 0.03, bk + new Vec3(0, -0.1f, 0), new Rgba(1.0f, 0.6f, 0.8f), default, false);
            for (int t = 0; t < 2; t++)
                WorldBtns.Led(this, "cat" + t, transform, WorldButtonPose.Face(new Vec3(bk.X, 0.55f, bk.Z - F(t) * 0.07f), new Vec3(0, 0, -F(t)), Vec3.UnitY),
                    new LedOptions { Size = new Vec2(0.5f, 0.2f), Text = GdFormat.F("+%d%%", (long)CatRepair), Ink = new Rgba(1.0f, 0.6f, 0.85f) });
            // The cat lady (model character-female-b, :191-194): a placeholder capsule-ish box + her collider.
            Build.Box(transform, new Vec3(0.5f, 1.7f, 0.4f), new Vec3((float)CatLadyX - 1.0f, 0.85f, 0), new Rgba(0.8f, 0.55f, 0.65f), default, false);
            Build.Collider(transform, new Vec3(0.6f, 1.7f, 0.6f), new Vec3((float)CatLadyX - 1.0f, 0.85f, 0));
            // The fire truck parked on the fence line (:198-199): the model's old fitted box, 7 x 3 x 2.6.
            Build.Box(transform, new Vec3(7, 3, 2.6f), new Vec3(18.5f, 1.5f, 0), new Rgba(0.8f, 0.12f, 0.1f));
            Build.Surround(transform, Vec3.Zero, new Vec2(24, 21), 21, "nswe");
        }

        /// <summary>:211-222 _build_fence: player-only (Build.Barrier): molotovs fly over, water goes through, cats squeeze through.</summary>
        void BuildFence()
        {
            Build.Barrier(transform, new Vec3(48, 14, 0.5f), new Vec3(0, 7, 0));
            float fh = (float)FenceH;
            Build.Box(transform, new Vec3(48, fh, 0.03f), new Vec3(0, fh * 0.5f, 0), new Rgba(0.75f, 0.78f, 0.82f, 0.28f), default, false);
            Build.Box(transform, new Vec3(48, 0.1f, 0.1f), new Vec3(0, fh, 0), new Rgba(0.6f, 0.62f, 0.66f), default, false);
            for (int i = 0; i < 17; i++)
                Build.Box(transform, new Vec3(0.12f, fh + 0.1f, 0.12f), new Vec3(-24.0f + i * 3.0f, (fh + 0.1f) * 0.5f, 0), new Rgba(0.55f, 0.57f, 0.6f), default, false);
            for (int i = 0; i < 16; i++)
                for (int t = 0; t < 2; t++)
                    Build.Box(transform, new Vec3(0.9f, 0.5f, 0.03f), new Vec3(-22.5f + i * 3.0f, fh - 0.35f, -F(t) * 0.04f), TeamCol[t], default, false);
        }

        /// <summary>:225-291 _build_house.</summary>
        void BuildHouse(int t)
        {
            float f = F(t);
            float fz = (float)R.FrontZ(t);
            float depth = (float)R.Depth, width = (float)R.Width, wallH = (float)R.WallH;
            float zc = fz - f * depth * 0.5f;
            var wall = HouseColors[t];
            var trim = White;
            var teamC = TeamCol[t];
            Build.Box(transform, new Vec3(width, wallH, depth), new Vec3(0, wallH * 0.5f, zc), wall);
            float rise = depth * 0.5f * (float)Math.Tan(30.0 * Math.PI / 180.0);
            float slabL = depth * 0.5f / (float)Math.Cos(30.0 * Math.PI / 180.0) + 0.7f;
            foreach (float s in new[] { -1f, 1f })
                Build.Box(transform, new Vec3(width + 1.0f, 0.25f, slabL), new Vec3(0, wallH + rise * 0.5f + 0.1f, zc + s * depth * 0.25f), RoofColors[t], new Vec3(s * 30.0f, 0, 0));
            Build.Box(transform, new Vec3(width - 0.3f, rise * 0.55f, depth * 0.45f), new Vec3(0, wallH + rise * 0.27f, zc), wall.Darkened(0.1f));
            Build.Box(transform, new Vec3(0.9f, 2.2f, 0.9f), new Vec3(4.5f, wallH + rise + 0.4f, zc + f * 1.0f), new Rgba(0.55f, 0.3f, 0.25f));
            float outZ = fz + f * 0.06f;
            Build.Box(transform, new Vec3(width + 0.1f, 0.2f, 0.14f), new Vec3(0, 3.2f, outZ), trim, default, false);
            Build.Box(transform, new Vec3(width + 0.1f, 0.2f, 0.14f), new Vec3(0, wallH - 0.1f, outZ), trim, default, false);
            foreach (float x in new[] { -width * 0.5f, width * 0.5f })
                Build.Box(transform, new Vec3(0.25f, wallH, 0.14f), new Vec3(x, wallH * 0.5f, outZ), trim, default, false);
            for (int i = 0; i < 6; i++)
            {
                var sl = R.Slot(t, i);
                float y = sl.Y, x = sl.X;
                Build.Box(transform, new Vec3(1.7f, 1.3f, 0.04f), new Vec3(x, y, fz + f * 0.02f), new Rgba(0.16f, 0.2f, 0.28f), default, false);
                Build.Box(transform, new Vec3(1.9f, 0.12f, 0.12f), new Vec3(x, y + 0.7f, outZ), trim, default, false);
                Build.Box(transform, new Vec3(2.1f, 0.12f, 0.35f), new Vec3(x, y - 0.72f, fz + f * 0.15f), trim);
                Build.Box(transform, new Vec3(0.1f, 1.4f, 0.12f), new Vec3(x - 0.9f, y, outZ), trim, default, false);
                Build.Box(transform, new Vec3(0.1f, 1.4f, 0.12f), new Vec3(x + 0.9f, y, outZ), trim, default, false);
                Build.Box(transform, new Vec3(0.06f, 1.3f, 0.08f), new Vec3(x, y, outZ), trim, default, false);
                foreach (float sx in new[] { -1.25f, 1.25f })
                    Build.Box(transform, new Vec3(0.5f, 1.45f, 0.08f), new Vec3(x + sx, y, outZ), trim, default, false);
            }
            Build.Box(transform, new Vec3(1.2f, 2.3f, 0.08f), new Vec3(-2.25f, 1.15f, outZ), DarkWood, default, false);
            Build.Box(transform, new Vec3(2.0f, 0.25f, 1.2f), new Vec3(-2.25f, 0.12f, fz + f * 0.6f), new Rgba(0.6f, 0.6f, 0.58f));
            Build.Box(transform, new Vec3(2.2f, 0.12f, 1.3f), new Vec3(-2.25f, 2.6f, fz + f * 0.62f), trim, new Vec3(-f * 12.0f, 0, 0), false);
            float pathLen = (float)R.FrontZ0 - 4.8f;
            Build.Box(transform, new Vec3(1.4f, 0.03f, pathLen), new Vec3(-2.25f, 0.02f, -f * (4.8f + pathLen * 0.5f)), teamC.Darkened(0.25f), default, false);
            foreach (double hx in R.HydrantX)
            {
                var h = new Vec3((float)hx, 0, -f * (float)R.HydrantZ);
                Build.Cyl(transform, 0.25, 0.8, h + new Vec3(0, 0.4f, 0), new Rgba(0.9f, 0.15f, 0.1f));
                Build.Cyl(transform, 0.3, 0.12, h + new Vec3(0, 0.85f, 0), new Rgba(0.9f, 0.15f, 0.1f));
                Build.Cyl(transform, 0.12, 0.3, h + new Vec3(0, 0.5f, 0), new Rgba(0.85f, 0.7f, 0.3f), new Vec3(90, 0, 0), false);
            }
            var c = R.CratePos(t);
            // the crate (model survival/box-large, :272-274): its box + collider
            Build.Box(transform, new Vec3(1.4f, 0.5f, 1.1f), c + new Vec3(0, 0.25f, 0), Wood, default, false);
            Build.Collider(transform, new Vec3(1.4f, 0.5f, 1.1f), c + new Vec3(0, 0.25f, 0));
            for (int k = 0; k < 5; k++)
                Build.Cyl(transform, 0.09, 0.3, c + new Vec3(-0.5f + k * 0.25f, 0.65f, 0.1f * (k % 2)), BottleGreen, default, false);
            // The crate is the button (no pads): aim at the bottles and click for one, hold to keep filling.
            WorldBtns.Add(this, "crate" + t, transform, WorldButtonPose.Face(c + new Vec3(0, 0.6f, 0), Vec3.UnitY, new Vec3(0, 0, f)),
                new ButtonOptions { Label = "MOLOTOVS", Visual = false, Sphere = true, Size = new Vec3(1.3f, 0.3f, 1.3f), Team = t, Hold = true, LedId = "crate" + t });
            WorldBtns.Led(this, "crate" + t, transform, WorldButtonPose.Face(c + new Vec3(0, 0.26f, f * 0.56f), new Vec3(0, 0, f), Vec3.UnitY),
                new LedOptions { Size = new Vec2(1.0f, 0.24f), Text = "MOLOTOVS", Ink = teamC.Lightened(0.35f) });
            // side fences (Build.fence_line, :283-284): TODO-L2 (FenceLine is not ported); bushes (:285-286): placeholders
            foreach (float bx in new[] { -6.2f, 6.2f })
                Build.Box(transform, new Vec3(1.6f, 1.0f, 1.0f), new Vec3(bx, 0.5f, fz + f * 0.8f), new Rgba(0.25f, 0.5f, 0.22f), default, false);
        }

        // ------------------------------------------------------------------ setup (:296-350)

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> L(Vec3 v) => L(v.X, v.Y, v.Z);
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B, c.A);

        static GdDict<string, object?> Invisible() => new GdDict<string, object?>
        {
            ["parts"] = new List<object?> { new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.05, ["color"] = C(new Rgba(0, 0, 0, 0)), ["nocol"] = true } },
            ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
        };

        public override void ServerStart()
        {
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < 6; i++)
                {
                    var d = Invisible();
                    d["fx"] = "window";
                    var r = (PropBody)Gs.SpawnAt("prop", R.Slot(t, i), Quat.CreateFromAxisAngle(Vec3.UnitY, t == 0 ? 0f : MathF.PI), d);
                    r.Health = 0.0;
                    Rooms[t][i] = r;
                }
                for (int hi = 0; hi < R.HoseCount(TeamSizeAtStart(t)); hi++)
                {
                    var h = new Vec3((float)R.HydrantX[hi], 0, -F(t) * (float)R.HydrantZ);
                    var n = (PropBody)Gs.SpawnAt("prop", R.HoseHome(h, t), Quat.CreateFromAxisAngle(Vec3.UnitY, t == 1 ? 0f : MathF.PI), new GdDict<string, object?>
                    {
                        ["parts"] = new List<object?>
                        {
                            new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.12, ["height"] = 0.8, ["rot"] = L(90, 0, 0), ["color"] = C(new Rgba(0.75f, 0.2f, 0.15f)) },
                            new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.08, ["height"] = 0.25, ["rot"] = L(90, 0, 0), ["offset"] = L(0, 0, -0.5), ["color"] = C(new Rgba(0.85f, 0.7f, 0.3f)) },
                        },
                        ["mass"] = 6.0, ["fragility"] = 0.0, ["tool"] = "hose", ["anchor"] = L(h + new Vec3(0, 0.8f, 0)), ["label_h"] = 0.5, ["nograb"] = true,
                        ["name"] = "Hose", ["status"] = new List<object?> { TeamNameOf(t) + " HOSE", "" },
                    });
                    n.Meta["team"] = (long)t;
                    Hoses.Add(n);
                }
            }
            if (Lab != "")
                _catT = !Lab.StartsWith("fire_", StringComparison.Ordinal) ? 1e9 : _catT;
        }

        /// <summary>:322-332 _team_size_at_start: the team plan's count, at least half the players; labs say.</summary>
        int TeamSizeAtStart(int t)
        {
            switch (Lab)
            {
                case "fire_3v3": case "fire_demo": case "fire_bots": return 3;
                case "fire_8v8": return 8;
            }
            int n = 0;
            foreach (var kv in TeamPlan)
                if (kv.Value == t)
                    n += 1;
            return Math.Max(n, (int)Math.Ceiling(Game.Roster.Players.Count / 2.0));
        }

        /// <summary>:339-350 _molotov.</summary>
        PropBody Molotov(int t, Vec3 pos, Vec3 vel, int by = 0, int eid = -1)
        {
            var d = new GdDict<string, object?>
            {
                ["name"] = "Molotov",
                ["parts"] = new List<object?>
                {
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.09, ["height"] = 0.3, ["color"] = C(BottleGreen) },
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.04, ["height"] = 0.12, ["offset"] = L(0, 0.21, 0), ["color"] = C(BottleGreen), ["nocol"] = true },
                    new GdDict<string, object?> { ["size"] = L(0.07, 0.12, 0.07), ["offset"] = L(0, 0.3, 0), ["color"] = C(new Rgba(0.95f, 0.85f, 0.6f)), ["nocol"] = true },
                },
                ["mass"] = 1.2, ["fragility"] = 0.0, ["splat"] = true, ["splat_fx"] = "molotov", ["fx"] = "wick", ["fx_at"] = L(0, 0.38, 0),
                ["life"] = 12.0, ["adamp"] = 1.0, ["nograb"] = true, ["vel"] = L(vel),
            };
            var m = (PropBody)(eid >= 0 ? Gs.SpawnAs(eid, "prop", pos, Quat.Identity, d) : Gs.SpawnAt("prop", pos, Quat.Identity, d));
            m.Meta["molotov"] = (long)t;
            if (by != 0)
                m.Meta["last_toucher"] = (long)by;
            return m;
        }

        // ------------------------------------------------------------------ the rules' view

        /// <summary>The rules' roster: mode.teams and the bodies in players() order.</summary>
        FfRoster Ro()
        {
            _ro.Teams = Teams;
            _ro.Bodies.Clear();
            foreach (var p in Players())
                if (p is PlayerBody pb && pb.Valid)
                    _ro.Bodies[p.PeerId] = new FfBody { Pid = p.PeerId, Team = pb.Team, Pos = pb.Position, Mass = pb.Mass };
            return _ro;
        }

        /// <summary>Do the rules' engine calls, in order.</summary>
        void ApplyLog()
        {
            foreach (var c in S.Log)
            {
                switch (c.Kind)
                {
                    case "say":
                        Say(c.Text, c.Big);
                        break;
                    case "spawn":
                        if (c.Text == "Molotov")
                            Molotov(c.B, c.V, c.V2, 0, c.A);
                        else
                        {
                            var g = Gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, WithFx(Invisible(), "ground"));
                            if (S.GroundFires.TryGetValue(c.A, out var gf))
                                gf.Pos = g.Position;
                        }
                        break;
                    case "despawn":
                        Game.Despawn(c.A);
                        break;
                    case "imp":
                        if (Game.PlayersByPeer.TryGetValue(c.A, out var ip) && ip is PlayerBody ipb)
                            ipb.ApplyCentralImpulse(c.V);
                        break;
                    case "knock":
                        if (Game.PlayersByPeer.TryGetValue(c.A, out var kp) && kp is PlayerBody kpb)
                        {
                            kpb.Knock(c.X);
                            Game.Fx("fire", kpb.Position, 0.7);
                        }
                        break;
                }
            }
            S.Log.Clear();
        }

        static GdDict<string, object?> WithFx(GdDict<string, object?> d, string fx)
        {
            d["fx"] = fx;
            return d;
        }

        void Say(string text, bool big = false) => Game.Announce(text, big);

        void Sfx(string evt, Vec3 pos, double size = 1.0, double pitch = 1.0)
        {
            SfxTally[evt] = SfxTally.Get(evt, 0) + 1;
            Game.Sfx(evt, pos, size, pitch);
        }

        // ------------------------------------------------------------------ fire (:368-511)

        /// <summary>:368-376 _ignite (+ the fx).</summary>
        public void Ignite(int t, int i, double amount, int by)
        {
            R.Ignite(S, t, i, amount, by);
            Game.Fx("fire", R.Slot(t, i), 1.3);
        }

        /// <summary>:379-383 _extinguish (+ the steam).</summary>
        void Extinguish(int t, int i, int by)
        {
            R.Extinguish(S, t, i, by);
            Game.Fx("steam", R.Slot(t, i) + new Vec3(0, 0.4f, 0), 1.3);
        }

        /// <summary>:386-422 _fires_tick (Core) + the rooms' health (intensity) and state (soot %).</summary>
        void FiresTick(double dt)
        {
            R.FiresTick(S, Ro(), dt, Game.Rng);
            ApplyLog();
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 6; i++)
                {
                    var r = Rooms[t][i];
                    if (r != null && r.Valid)
                    {
                        r.Health = S.Fire[t][i];
                        r.State = (int)(S.Soot[t][i] * 100.0);
                    }
                }
        }

        public int Burning(int t) => R.Burning(S, t);

        /// <summary>:434-479 on_splat: a molotov lights whatever it hit (Core OnSplat).</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            if (!(prop is PropBody pb) || !pb.Meta.ContainsKey("molotov"))
                return;
            var pos = prop.Position;
            int by = pb.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            Sfx("molotov", pos, 0.8);   // (prop.gd:272 game.fx(data.splat_fx): the molotov's breaking glass + whoomph)
            Game.Fx("fire", pos, 1.0);
            int bodyPid = body is PlayerBody bp ? bp.PeerId : 0;
            var fireBefore = new double[2][];
            for (int t = 0; t < 2; t++)
                fireBefore[t] = (double[])S.Fire[t].Clone();
            R.OnSplat(S, Ro(), pos, by, bodyPid, Gs.ReserveEid);
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 6; i++)
                    if (S.Fire[t][i] != fireBefore[t][i])
                        Game.Fx("fire", R.Slot(t, i), 1.3);
            ApplyLog();
        }

        /// <summary>:495-511 _ground_fires_tick (Core) with the puddles' entities: gone = Alive false; health = life / 3.</summary>
        void GroundFiresTick(double dt)
        {
            foreach (var kv in S.GroundFires)
            {
                bool alive = Game.Entities.TryGetValue(kv.Key, out var e) && e is EntityBase eb && eb.Valid;
                kv.Value.Alive = alive;
                if (alive)
                    kv.Value.Pos = e!.Position;
            }
            R.GroundFiresTick(S, Ro(), dt);
            ApplyLog();
            foreach (var kv in S.GroundFires)
                if (Game.Entities.TryGetValue(kv.Key, out var e) && e is PropBody g)
                    g.Health = GdMath.Clamp(kv.Value.T / 3.0, 0.15, 1.0);
        }

        // ------------------------------------------------------------------ tick (:514-535)

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            S.T += dt;
            S.TimeLeft = TimeLeft;
            DriveBots();
            LabTick(dt);   // labs/bots write this tick's inputs before the tools read them
            R.Callouts(S);
            ApplyLog();
            ToolsTick(dt);
            FiresTick(dt);
            GroundFiresTick(dt);
            HosesTick(dt);
            CatTick(dt);
            NeighborTick(dt);
            foreach (int pid in S.Soak.Keys())
                S.Soak[pid] = Math.Max(0.0, S.Soak[pid] - dt * 0.5);
            LabWarEnd();
            _stT -= dt;
            if (_stT <= 0.0)
            {
                _stT = 0.1;
                SendState();
            }
        }

        // ------------------------------------------------------------------ tools (:550-643)

        static int Bits(GdDict<int, InputFrame> inputs, int pid) => inputs.TryGetValue(pid, out var f) ? (int)f.Held : 0;

        /// <summary>:552-589 _tools_tick: ammo, throws, taking / dropping the hose; the throw button is the tool's.</summary>
        void ToolsTick(double dt)
        {
            foreach (var ip in Players())
            {
                if (!(ip is PlayerBody p) || !p.Valid)
                    continue;
                int pid = p.PeerId;
                int b = Bits(Game.Inputs, pid);
                int pressed = b & ~_prevB.Get(pid, 0);
                _prevB[pid] = b;
                _throwCd[pid] = Math.Max(0.0, _throwCd.Get(pid, 0.0) - dt);
                if (!Ammo.Has(pid))
                    Ammo[pid] = AmmoMax;   // everyone starts with a full hand
                long n = Ammo[pid];
                var h = HeldHose.TryGetValue(pid, out var hh) ? hh : null;
                if (h != null && !h.Valid)
                {
                    HeldHose.Remove(pid);
                    h = null;
                }
                if (!WorldBtns.Hovering(pid))
                    _refill[pid] = 0.0;
                // Somebody on the wrong side of the fence (launched over it somehow)? Back home.
                if (p.Team >= 0 && p.Position.Z * F(p.Team) > 0.4f)
                {
                    DropHose(pid);
                    Respawn(p);
                    continue;
                }
                bool busy = p.Knocked > 0.0 || p.Vehicle != null || p.GrabTarget != null;
                if (h != null && (busy || (pressed & 8) != 0))
                {
                    DropHose(pid);
                    continue;
                }
                if (busy)
                    continue;
                if (h == null && (pressed & 8) != 0)
                {
                    var near = FreeHoseNear(p);
                    if (near != null)
                    {
                        TakeHose(p, near);
                        continue;
                    }
                }
                if (h == null && n > 0 && (pressed & 4) != 0 && _throwCd[pid] <= 0.0)
                    Throw(p);
                // Armed or hosing: the throw button is yours, so no accidental slaps.
                if (h != null || Ammo.Get(pid, 0) > 0)
                    p.SlapCooldown = Math.Max(p.SlapCooldown, 0.15);
            }
        }

        /// <summary>:593-596 button_enabled: your crate works while you have room for a bottle and no hose.</summary>
        public override bool ButtonEnabled(int pid, string bid)
        {
            if (bid.StartsWith("crate", StringComparison.Ordinal))
                return Ammo.Get(pid, AmmoMax) < AmmoMax && !HeldHose.Has(pid);
            return true;
        }

        public override void ButtonRefused(int pid, string bid, string why)
        {
            if (why == "disabled" && Ammo.Get(pid, 0) >= AmmoMax)
                WorldBtns.Flash(pid, "m", bid, GdFormat.F("FULL %d/%d", (long)AmmoMax, (long)AmmoMax), 1.0, new Rgba(0.5f, 1, 0.5f));
        }

        /// <summary>:605-617: a click takes a bottle at once; holding keeps filling, one every REFILL_T.</summary>
        public override void OnButton(int pid, string bid)
        {
            if (bid.StartsWith("crate", StringComparison.Ordinal))
            {
                GiveBottle(pid);
                _refill[pid] = 0.0;
            }
        }

        public override void OnHold(int pid, string bid, double dt)
        {
            if (!bid.StartsWith("crate", StringComparison.Ordinal) || Ammo.Get(pid, 0) >= AmmoMax)
                return;
            _refill[pid] = _refill.Get(pid, 0.0) + dt;
            if (_refill[pid] >= RefillT)
            {
                _refill[pid] = 0.0;
                GiveBottle(pid);
            }
        }

        void GiveBottle(int pid)
        {
            long n = Ammo.Get(pid, 0);
            if (n >= AmmoMax)
                return;
            Ammo[pid] = n + 1;
            Stocked[pid] = Stocked.Get(pid, 0) + 1;
        }

        static double FlatDist(Vec3 a, Vec3 b) => new Vec2(a.X - b.X, a.Z - b.Z).Length();

        /// <summary>:635-643 _throw: a molotov from the hand along the camera (+30% of your own speed).</summary>
        void Throw(PlayerBody p)
        {
            int pid = p.PeerId;
            Ammo[pid] = Ammo.Get(pid, 0) - 1;
            _throwCd[pid] = ThrowCdT;
            var aim = p.Aim;
            if (new Vec2(aim.X, aim.Z).Length() > 0.01f)
                p.Facing = Vec3.Normalize(new Vec3(aim.X, 0, aim.Z));
            Molotov(p.Team, R.HandPos(p.Position, aim), R.ThrowVel(aim) + p.Velocity * 0.3f, pid);
            Sfx("whoosh", R.HandPos(p.Position, aim), 0.7, 1.15);
            Thrown[pid] = Thrown.Get(pid, 0) + 1;
        }

        // ------------------------------------------------------------------ cats (:802-866)

        void CatTick(double dt)
        {
            _catT -= dt;
            if (_catT <= 0.0)
            {
                _catT = Game.Rng.RandfRange(14.0, 20.0);
                var cands = new List<(int T, int I)>();
                for (int t = 0; t < 2; t++)
                    for (int i = 0; i < 6; i++)
                        if (S.Fire[t][i] > 0.3)
                            cands.Add((t, i));
                if (cands.Count > 0)
                {
                    var c = cands[(int)(Game.Rng.Randi() % (uint)cands.Count)];
                    var cat = (PropBody)Gs.SpawnAt("prop", R.Slot(c.T, c.I) + new Vec3(0, -0.5f, F(c.T) * 0.1f), Quat.Identity, new GdDict<string, object?>
                    {
                        ["parts"] = new List<object?>
                        {
                            new GdDict<string, object?> { ["size"] = L(0.45, 0.28, 0.25), ["color"] = C(new Rgba(1.0f, 0.6f, 0.2f)) },
                            new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.16, ["offset"] = L(0, 0.15, 0.2), ["color"] = C(new Rgba(1.0f, 0.65f, 0.25f)) },
                            new GdDict<string, object?> { ["size"] = L(0.05, 0.05, 0.35), ["offset"] = L(0, 0.12, -0.25), ["rot"] = L(-40, 0, 0), ["color"] = C(new Rgba(1.0f, 0.6f, 0.2f)), ["nocol"] = true },
                        },
                        ["mass"] = 4.0, ["fragility"] = 0.0, ["frozen"] = true, ["label_h"] = 0.6, ["status"] = new List<object?> { "MEOW!!", "*zoomies*" }, ["name"] = "Cat",
                    });
                    Cats[cat.Eid] = new CatInfo { T = 0.0, Team = c.T };
                    Say("CAT!", true);
                }
            }
            foreach (int id in new List<int>(Cats.Keys))
            {
                if (!Game.Entities.TryGetValue(id, out var ce) || !(ce is PropBody c) || !c.Valid)
                {
                    Cats.Remove(id);
                    continue;
                }
                var info = Cats[id];
                info.T += dt;
                if (!info.Jumped && info.T > 4.0)
                {
                    info.Jumped = true;
                    c.Freeze = false;
                    c.ApplyCentralImpulse(new Vec3((float)Game.Rng.RandfRange(-1.5, 1.5), 2.0f, F(info.Team) * 3.0f) * c.Mass);
                }
                else if (info.Jumped && !info.Landed)
                {
                    if (Grabbers(c) > 0)
                    {
                        info.Landed = true;
                        int who = LastToucher(c);
                        Caught[who] = Caught.Get(who, 0) + 1;
                    }
                    else if (c.Position.Y < 0.5f && c.Velocity.Y > -0.5f)
                    {
                        info.Landed = true;
                        info.Hop = true;   // c.ai = "hop" (prop.gd:319-323: run here, the prop AI is not ported)
                        c.State = 1;
                    }
                }
                if (info.Hop && Grabbers(c) == 0)
                    HopStep(c, info, dt);
                // In the basket (carried in or thrown in): rescued, for the team of whoever touched it last.
                var cp = c.Position;
                if (FlatDist(cp, Basket) < BasketR && cp.Y > Basket.Y - 0.45f && cp.Y < Basket.Y + 0.8f)
                {
                    int who = LastToucher(c);
                    int t = Teams.Get(who, cp.Z < 0.0f ? 0 : 1);
                    S.Hp[t] = Math.Min(R.HpMax, S.Hp[t] + CatRepair);
                    if (who != 0)
                        RescuedBy[who] = RescuedBy.Get(who, 0) + 1;
                    Say(GdFormat.F("CAT SAVED +%d%% %s", (long)CatRepair, TeamNameOf(t)), true);
                    Game.Fx("poof", c.Position, 1.0);
                    Cats.Remove(id);
                    Game.Despawn(id);
                }
                else if (info.T > 50.0)
                {
                    Cats.Remove(id);
                    Game.Despawn(id);
                }
            }
        }

        /// <summary>prop.gd:319-323 ai "hop": a random hop every 0.6-1.4 s (the torque spin is left out).</summary>
        void HopStep(PropBody c, CatInfo info, double dt)
        {
            info.AiT -= dt;
            if (info.AiT > 0.0)
                return;
            info.AiT = Game.Rng.RandfRange(0.6, 1.4);
            c.ApplyCentralImpulse(new Vec3((float)Game.Rng.RandfRange(-3, 3), 5.5f, (float)Game.Rng.RandfRange(-3, 3)) * c.Mass);
        }

        static int Grabbers(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
        static int LastToucher(EntityBase e) => e.Meta.TryGetValue("last_toucher", out var g) ? (int)GdVar.Int(g) : 0;

        /// <summary>:858-866 on_prop_fell: a hose goes home (let go first); a cat is forgotten; the rest despawn.</summary>
        public override void OnPropFell(IProp prop)
        {
            if (prop is PropBody hb && Hoses.Contains(hb))
            {
                int h = hb.Meta.TryGetValue("holder", out var hv) ? (int)GdVar.Int(hv) : 0;
                if (h != 0)
                    DropHose(h);
                ResetProp(prop, R.HoseHome(Anchor(hb) - new Vec3(0, 0.8f, 0), Math.Max(0, TeamOfHose(hb))));
                return;
            }
            Cats.Remove(prop.Eid);
            base.OnPropFell(prop);
        }

        /// <summary>:870-892 _neighbor_tick: nobody on one side (solo practice)? Their neighbour throws for them.</summary>
        void NeighborTick(double dt)
        {
            string lab = Lab;
            if (lab != "" && !lab.StartsWith("fire_", StringComparison.Ordinal))
                return;
            if (lab == "fire_wall")
                return;
            R.NeighborTick(S, Ro(), dt, Game.Rng, Gs.ReserveEid);
            ApplyLog();
        }

        // ------------------------------------------------------------------ round (:1055-1105)

        public override bool IsOver() => TimeLeft == 0.0 || S.Burned >= 0;

        public int Winner() => R.Winner(S);

        public long HpPct(int t) => R.HpPct(S, t);

        public override HudData Hud()
        {
            var h = new HudData { Title = Title, Timer = TimeLeft };
            var bars = new List<object?>();
            var hb = R.HudBars(S);
            for (int t = 0; t < 2; t++)
            {
                var c = TeamCol[t];
                bars.Add(new GdDict<string, object?> { ["text"] = hb[t].Text, ["v"] = hb[t].V, ["c"] = C(c) });
            }
            h.Extra["bars"] = bars;
            return h;
        }

        static GdDict<int, double> D(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        string NameOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null ? p.PName : PNameOf(pid);

        /// <summary>:1081-1105 results_text (FF-01's lines, on the engine side like Tape Bridge's).</summary>
        public override string ResultsText()
        {
            var lines = new List<string> { "FIRE WARS", "" };
            int w = Winner();
            if (S.Burned == 2)
                lines.Add("BOTH HOUSES BURNED DOWN AT ONCE.");
            else if (S.Burned >= 0)
                lines.Add(GdFormat.F("THE %s HOUSE BURNED DOWN.", TeamNameOf(S.Burned)));
            if (w >= 0)
            {
                var names = new List<string>();
                foreach (int pid in TeamIds(w))
                    names.Add(NameOf(pid));
                lines.Add(GdFormat.F("%s WINS  (%d%% of the house left vs %d%%)", TeamNameOf(w), HpPct(w), HpPct(1 - w)));
                lines.Add(string.Join(", ", names));
                NoteAll(TeamIds(w), "Won Fire Wars");
            }
            else
                lines.Add(GdFormat.F("A DRAW (%d%% vs %d%%). Two houses, equally crispy.", HpPct(0), HpPct(1)));
            lines.Add("");
            Award(lines, S.Arson, "Arsonist: %s (burned %d%% of their house)");
            Award(lines, D(S.PutOut), "Fire chief: %s (%d fires out)");
            Award(lines, D(Hosed), "Water cannon: %s (hosed %d enemies flat)");
            Award(lines, D(S.Torched), "Human torch maker: %s (%d)");
            Award(lines, D(RescuedBy), "Cat rescuer: %s (%d)");
            Award(lines, D(S.OwnGoals), "OWN GOAL: %s (set their own house on fire %d times)", AwardKind.Shame);
            Award(lines, D(HosedMates), "Friendly fire hose: %s (%d teammates)", AwardKind.Shame);
            return string.Join("\n", lines);
        }

        public override List<int> TeamScore() => new List<int> { (int)HpPct(0), (int)HpPct(1) };

        /// <summary>:1692-1695 unstuck: the hose stays behind (it's tethered to your house).</summary>
        public override void Unstuck(IPlayer p, Vec3 at)
        {
            if (HeldHose.Has(p.PeerId))
                DropHose(p.PeerId);
            Respawn(p, at);
        }

        public override Vec3 UnstuckPoint(IPlayer p) => SpawnPoint(p.PeerId, 0);
    }
}
