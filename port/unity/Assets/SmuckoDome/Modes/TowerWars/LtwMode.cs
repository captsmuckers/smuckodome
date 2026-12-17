using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// scripts/modes/line_tower_wars.gd (LINE TOWER WARS, free-for-all, last yard standing) on Core <see cref="LtwRules"/>
    /// (P4-TW-31 / 32 / 33 / 34): META, _init, the yards (build_static / _setup_lanes / _build_yard), the server (lanes,
    /// race pick, the match step, requests, bots, results: LtwMode.Server.cs), the pests and gadgets in the world on every
    /// peer (LtwMode.Client.cs) and the labs (LtwMode.Labs.cs). Pests are not entities: the server simulates them as data
    /// and sends one packed buffer 10 times a second (LtwCreepsMsg); gadgets are a per-yard byte grid sent when it changes.
    /// Owner rules: unique builder races, no match clock, the sends are on the command card, adult theme (user-facing text).
    /// NOT here (the PC handoff): the RTS cursor / ghost / box select (S-RTS), tooltips (S-TIP), the HUD and command card
    /// (TW-25 / 26), the race card (TW-28), sfx (TW-29), the client request glue (TW-35).
    /// </summary>
    public sealed partial class LtwMode : TowerWarsModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "ltw",
            Name = "LINE TOWER WARS",
            Type = MatchFormat.FreeForAll,
            Quick = false,
            Length = "LONG",
            MinPlayers = 1,
            MaxPlayers = MaxLanes,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Everyone owns a lot. Pests walk in your GATE and try to get in your BACK DOOR. Last lot standing wins.",
                How = new[]
                {
                    "First pick a BUILDER RACE on the race card. Each race has its own five gadgets, damage types, specials and branches.",
                    "The mouse is free here, RTS style. Pick a gadget on the command card (keys 1-5): its ghost follows the cursor. Click your lot to build it (Shift keeps building, right click cancels).",
                    "Gadgets block the lot: build a MAZE so pests walk past more of them. The ghost turns red where a gadget would close the path.",
                    "Click a gadget to select it: upgrade it in place or sell it (75%). At level 3 it can become one of two level-4 gadgets once you RESEARCH it.",
                    "The bottom row SENDS pests (keys 7-=) to the NEXT lot: gold now, INCOME forever (every 12 s). A pest that gets in STEALS its lives for its sender.",
                    "Send TIERS II and III open at 7:00 and 10:00. No clock: RUSH HOUR from 13:00, and from 20:00 pests double their HP every 5 minutes.",
                },
                Tip = "If your attacker is knocked out and the next one is richer, you get the difference as gold.",
                Team = "Free-for-all",
            },
            Settings = new[]
            {
                new GdDict<string, object?>
                {
                    ["id"] = "gold", ["label"] = "STARTING GOLD", ["default"] = "normal", ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { "normal", "NORMAL" }, new List<object?> { "rich", "RICH (x2)" } },
                    ["help"] = "RICH: every lot starts with twice the gold, for a faster first maze.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "ltw_path", "ltw_kill", "ltw_send", "ltw_econ", "ltw_build", "ltw_branch", "ltw_races", "ltw_net", "ltw_load", "ltw_bots", "ltw_bots8" },
        };


        // line_tower_wars.gd:30-55, 149-153
        public const double Spacing = 21.0, DriveX = G.HalfW + 2.5, StartGold = 60.0, NetT = 0.1;
        public const int MaxLanes = 16, MinLanes = 4, StartLives = 20, ManyMax = 64;
        public const int ABuild = 16, AUpgrade = 32, ASell = 33, ASend = 48, AResearch = 64;   // ltw_hud.gd:75-78, :101
        public const int TSprinkler = 1, TLauncher = 2, TBbq = 3, TPool = 4, TTramp = 5;
        public static readonly Rgba[] LaneColors =
        {
            new Rgba(0.95f, 0.3f, 0.25f), new Rgba(0.25f, 0.55f, 1.0f), new Rgba(0.3f, 0.85f, 0.35f), new Rgba(1.0f, 0.8f, 0.2f),
            new Rgba(0.75f, 0.4f, 0.95f), new Rgba(1.0f, 0.55f, 0.15f), new Rgba(0.2f, 0.85f, 0.85f), new Rgba(1.0f, 0.45f, 0.7f),
            new Rgba(0.6f, 0.6f, 0.6f), new Rgba(0.55f, 0.35f, 0.2f), new Rgba(0.7f, 0.95f, 0.4f), new Rgba(0.3f, 0.3f, 0.75f),
            new Rgba(0.9f, 0.9f, 0.55f), new Rgba(0.45f, 0.75f, 0.6f), new Rgba(0.85f, 0.3f, 0.55f), new Rgba(0.4f, 0.6f, 0.9f),
        };
        public static readonly string[] BotNames = { "Doris", "Hank", "Marge", "Earl", "Bev", "Walt", "Phyllis", "Del", "Gladys", "Lou", "Norma", "Gus", "Irma", "Vern", "Opal", "Clem" };
        static readonly Rgba Grass = new Rgba(0.36f, 0.6f, 0.26f), Asphalt = new Rgba(0.22f, 0.22f, 0.24f), Wall = new Rgba(0.82f, 0.78f, 0.7f),
            Patio = new Rgba(0.75f, 0.7f, 0.62f);

        /// <summary>Every peer: the yard count (0 until the setup).</summary>
        public int NLanes;

        /// <summary>line_tower_wars.gd:205-215 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            Title = "LINE TOWER WARS";
            Blurb = "Everyone owns a lot. Maze it with gadgets, send pests next door, last lot standing wins.";
            KillY = -8.0;
            CamDist = 27.0;
            CamDistMax = 40.0;   // (line_tower_wars.gd:212 / team_line_tower_wars.gd:243 cam_dist_max)
            CamPitch = -58.0;
            CamOffset = new Vec3(0, 26, 22);
            NetSetup();
            CursorMode = true;   // (line_tower_wars.gd:156 cursor_mode: the mouse is free, the HUD runs the cursor)
            HudSetup();   // (P4-TW-25 / 26: the HUD, every window)
        }

        public static double LaneX(int i, int n) => (i - (n - 1) * 0.5) * Spacing;
        /// <summary>line_tower_wars.gd:222-223 _w: lane-local (x, z) to world.</summary>
        public Vec3 W(int i, Vec2 v, double y = 0.0) => new Vec3((float)(LaneX(i, NLanes) + v.X), (float)y, v.Y);
        /// <summary>line_tower_wars.gd:240-251 lane_of_pos / local_of.</summary>
        public int LaneOfPos(Vec3 pos)
        {
            if (NLanes <= 0)
                return -1;
            int i = (int)Math.Round(pos.X / Spacing + (NLanes - 1) * 0.5);
            return i < 0 || i >= NLanes ? -1 : i;
        }
        public Vec2 LocalOf(int i, Vec3 pos) => new Vec2((float)(pos.X - LaneX(i, NLanes)), pos.Z);

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);

        // ================================================================== the yards (every peer; line_tower_wars.gd:352-443)

        public override void BuildStatic()
        {
            Build.Box(transform, V(MaxLanes * Spacing + 40, 1, 60), V(0, -0.5, 0), Grass.Darkened(0.15));
            Build.Box(transform, V(MaxLanes * Spacing + 40, 0.02, 5.0), V(0, 0.01, -G.HalfL - 5.5), Asphalt, default, false);
        }

        /// <summary>line_tower_wars.gd:365-388 _setup_lanes: the yards, the shared fences, the gadget roots.</summary>
        public void SetupLanes(int n)
        {
            if (NLanes > 0)
                return;
            NLanes = n;
            for (int i = 0; i < n; i++)
            {
                VisKinds.Add(new byte[G.Cols * G.Rows]);
                VisLvls.Add(new byte[G.Cols * G.Rows]);
                VisBusy.Add(new byte[G.Cols * G.Rows]);
                BuildYard(i);
            }
            double w = n * Spacing;
            Build.FenceWall(transform, V(w + 4, 1.4, 0.2), V(0, 0.7, -G.HalfL - 8.3));
            Build.FenceWall(transform, V(w + 4, 1.4, 0.2), V(0, 0.7, G.HalfL + 9.5));
            Build.FenceWall(transform, V(0.2, 1.4, 2 * G.HalfL + 17.8), V(-w * 0.5 - 2, 0.7, 0.6));
            Build.FenceWall(transform, V(0.2, 1.4, 2 * G.HalfL + 17.8), V(w * 0.5 + 2, 0.7, 0.6));
            if (!Game.Roster.Dedicated)
                for (int i = 0; i < n; i++)
                {
                    var r = new GameObject("Gadgets" + i).transform;
                    r.SetParent(transform, false);
                    TRoots.Add(r);
                    TNodes.Add(new Dictionary<int, (GameObject Go, int K, int Lv)>());
                }
        }

        /// <summary>line_tower_wars.gd:391-443 _build_yard: the lawn (a checker of tiles), the border in the owner's colour,
        /// the patio and the driveway, the house (its solid body), the back door, the gate, the side fences.</summary>
        void BuildYard(int i)
        {
            var col = LaneColors[i % LaneColors.Length];
            double cx = LaneX(i, NLanes);
            if (!Game.Roster.Dedicated)
                for (int c = 0; c < G.Cols * G.Rows; c++)
                {
                    var cc = G.CellCenter(c);
                    int r = c / G.Cols, k = c % G.Cols;
                    var g = (r + k) % 2 == 0 ? new Rgba(0.42f, 0.68f, 0.3f) : new Rgba(0.36f, 0.6f, 0.26f);
                    if (c == G.Entry || c == G.Exit)
                        g = new Rgba(0.72f, 0.62f, 0.45f);
                    Build.Box(transform, V(G.Cell, 0.02, G.Cell), V(cx + cc.X, 0.035, cc.Y), g, default, false);
                }
            Build.Box(transform, V(G.Cols * G.Cell + 0.4, 0.02, G.Rows * G.Cell + 0.4), V(cx, 0.008, 0), col.Lerp(Grass, 0.5), default, false);
            Build.Box(transform, V(G.Cols * G.Cell, 0.03, 2.6), V(cx, 0.015, G.HalfL + 1.4), Patio, default, false);
            Build.Box(transform, V(4.2, 0.03, 2 * G.HalfL + 4), V(cx + DriveX, 0.015, 0.8), Asphalt.Lightened(0.15), default, false);
            double hz = G.HalfL + 6.0;
            Build.Box(transform, V(9.5, 4.0, 5.0), V(cx, 2.0, hz), Wall);   // (the house: a solid body)
            Build.Box(transform, V(1.4, 2.2, 0.3), V(cx, 1.1, T.DoorZ + 0.4), col.Darkened(0.3), default, false);
            Build.Box(transform, V(3.0, 1.2, 0.2), V(cx, 0.6, T.GateZ - 0.4), new Rgba(0.9f, 0.9f, 0.9f), default, false);
            Build.FenceWall(transform, V(0.2, 1.4, 2 * G.HalfL + 17.8), V(cx - G.HalfW - 0.6, 0.7, 0.6));
            Build.FenceWall(transform, V(0.2, 1.4, 2 * G.HalfL + 17.8), V(cx + DriveX + 2.4, 0.7, 0.6));
            // line_tower_wars.gd:436-443: the owner's sign up over the house (a constant small size on screen, so it never covers
            // your own yard) and the gate's "PESTS FROM ..." (ShowSigns fills them from the state)
            var owner = Build.LabelText(transform, "", V(cx, 9.5, G.HalfL + 9.0), 80, col.Lightened(0.25));
            if (owner != null)
            {
                owner.FixedSize = true;
                owner.PixelSize = 0.0006;
            }
            var gate = Build.LabelText(transform, "", V(cx, 3.3, T.GateZ - 0.6), 46, new Rgba(1, 0.85f, 0.6f));
            if (owner != null && gate != null)
                _yardSigns[i] = (owner, gate);
        }

        /// <summary>line_tower_wars.gd:431 _signs: per yard, the owner sign and the gate sign (drawn text).</summary>
        readonly Dictionary<int, (WorldText Owner, WorldText Gate)> _yardSigns = new Dictionary<int, (WorldText, WorldText)>();

        /// <summary>line_tower_wars.gd:2282-2292 (in _c_state): "BOB'S YARD / 20 lives   income 12" (OVERRUN when out) over
        /// every yard but mine (the HUD has mine), and "PESTS FROM ANN" at the gate of a live yard someone sends at.</summary>
        void ShowSigns()
        {
            int mine = LaneOfPidAny(Game.Net.MyId);
            foreach (var kv in _yardSigns)
            {
                int i = kv.Key;
                if (i >= Cl.Count)
                    continue;
                var me = Cl[i];
                int from = -1;
                for (int j = 0; j < Cl.Count; j++)
                    if (Cl[j].Target == i && Cl[j].Alive)
                        from = j;
                kv.Value.Owner.Text = me.Name.ToUpperInvariant() + "'S YARD\n" + (me.Alive ? GdFormat.F("%d lives   income %d", me.Lives, me.Income) : "OVERRUN");
                kv.Value.Owner.gameObject.SetActive(i != mine);
                kv.Value.Gate.Text = from >= 0 && me.Alive ? "PESTS FROM " + Cl[from].Name.ToUpperInvariant() : "";
            }
        }

        /// <summary>line_tower_wars.gd:446-451 spawn_point: on your patio (no yard: the street).</summary>
        public override Vec3 SpawnPoint(int pid, int idx)
        {
            int li = LaneOfPidAny(pid);
            if (li < 0 || NLanes <= 0)
                return V((idx % 6) * 1.5 - 3.75, 1.2, -G.HalfL - 5.5);
            return W(li, new Vec2((float)(-2.0 + (idx % 3) * 1.6), (float)(G.HalfL + 1.4)), 1.2);
        }

        /// <summary>line_tower_wars.gd:2004-2006 on_player_fell: back on your patio.</summary>
        public override void OnPlayerFell(IPlayer p)
        {
            int li = LaneOfPidAny(p.PeerId);
            Respawn(p, li >= 0 ? W(li, new Vec2(0, (float)(G.HalfL + 1.4)), 1.2) : V(0, 1.2, -G.HalfL - 5.5));
        }

        public override Vec3 UnstuckPoint(IPlayer p)
        {
            int li = LaneOfPidAny(p.PeerId);
            return li >= 0 ? W(li, new Vec2(0, (float)(G.HalfL + 1.4)), 1.2) : V(0, 1.2, -G.HalfL - 5.5);
        }

        /// <summary>line_tower_wars.gd:761-770 _lane_of_pid on either side (the server's lanes, else the client's rows).</summary>
        public int LaneOfPidAny(long pid)
        {
            if (Game != null && Game.IsServer && M != null)
                return LtwRules.LaneOfPid(M, pid);
            for (int i = 0; i < Cl.Count; i++)
                if (Cl[i].Pid == pid)
                    return i;
            return -1;
        }

        public override HudData Hud() => new HudData { Title = M != null && M.Picking ? "" : Title, Timer = -1.0 };
    }
}
