using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// scripts/modes/lunch_wars.gd (LUNCH WARS, the MOBA) on Core <see cref="LunchRules"/> (P4-LW-28 / 29 / 30 / 40):
    /// META, _init, build_static (the two lanes, hedges, fences, the playground, each team's yard: clubhouse floor,
    /// pedestal, bell, picnic blanket, nap tent, TOY CHESTS with 7 SEND buttons + LEDs, HERO LOCKERS, SNACK SHACK), the
    /// server start / tick / falls / HUD / results / unstuck forwarding to Core, and the buttons. The engine side the rules
    /// call (ILunchEngine: spawns, bodies, buttons, fx relays, inputs) is LunchWarsMode.Engine.cs; the bodies are
    /// LunchWarsMode.Entities.cs; the labs LunchWarsMode.Labs.cs.
    /// NOT YET (PC-ok cards): the 18 messages and the toy stream (LW-31; toys ride the generic snapshot for now and the
    /// client state is the host's only), lunch_feel (LW-32/33), lunch_ui (LW-34..38: the HUD, shop panel, scoreboard,
    /// minimap, hero card), the sounds (LW-39).
    /// </summary>
    public sealed partial class LunchWarsMode : ModeBase, IRosterView
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "lunch",
            Name = "LUNCH WARS",
            Type = MatchFormat.Teams,
            Quick = false,
            Length = "LONG",
            Music = "sporty",
            MinPlayers = 1,
            MaxPlayers = 12,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Red vs Blue MOBA: take a lane's 2 towers, break their clubhouse walls, steal their LUNCH BOX and carry it to your PICNIC BLANKET.",
                How = new[]
                {
                    "First 45 s: aim at a HERO LOCKER behind your clubhouse and {grab} PICK (RANDOM = +$50). Toy waves leave your TOY CHESTS every 30 s, down the MAIN ROAD and the BACK ALLEY.",
                    "{slap} (hold) attacks. {rotate} {use} [R] abilities, [F] ultimate. A level gives a skill point: Ctrl + the key learns it (the signature from level 3, the ultimate at 6 / 11 / 15).",
                    "Gold: allowance, toys broken near you (+25% for the last hit), KOs and assists, towers. SNACK SHACK (home only, [P]): items with recipes, actives on [1-6].",
                    "TOY CHEST buttons = SENDS: toys join that lane's next wave and your allowance grows for good. [B] = go home (3 s); napping, [B] = wake up now ($).",
                    "Towers shoot toys first, but switch to you if you hit a kid under them. Inner towers after the outer; walls and the roof sprinkler after a lane is BROKEN.",
                },
                Tip = "The corner by your NAP TENT heals you fast. [G] or middle click pings the spot under your crosshair for your team (bots come). No steal by the bell: more walls, then more towers, then more KOs.",
                Team = "Teams",
            },
            ShotCam = "0,34,30,0,0,-3",
            Settings = LunchRules.Settings(),
            Labs = new[] { "lunch", "lunch_bots", "lunch_6v6", "lunch_pick", "lunch_heist", "lunch_repair", "lunch_siege", "lunch_tower", "lunch_pot",
                "lunch_combat", "lunch_steal", "lunch_sends", "lunch_lane", "lunch_jungle", "lunch_endgame", "lunch_ping", "lunch_walkie", "lunch_settings" },
        };


        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        /// <summary>Labs: the team size before the start (lunch_wars.gd --team-size= / next_team_size).</summary>
        public static int TeamSizeOverride;

        public LunchRules R = null!;
        /// <summary>The combat feel (LunchFeel; null on a dedicated server).</summary>
        public LunchFeel? Feel;
        /// <summary>Shots, ground zones and coin pops (LunchWorldFx; null on a dedicated server).</summary>
        public LunchWorldFx? WorldFx;
        /// <summary>LW-34..37: the HUD panels' model, keys and views (lunch_ui.gd), on a window that draws.</summary>
        public LunchHud? HudView;

        /// <summary>The Lunch Wars HUD on the mode panel API (UiRoot mounts them while this mode is active).</summary>
        public override IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels() => HudView != null ? HudView.Panels() : base.HudPanels();
        /// <summary>lunch_ui.gd 296: the prompt pill stacks up from the bottom group (-176).</summary>
        public override float PromptLift => 176f;

        /// <summary>The toys this window knows (the host's own; a client's streamed ones).</summary>
        public IEnumerable<int> ToyIds() => Game.IsServer ? R.Toys.Keys() : ToyHp.Keys();
        static readonly Rgba Hedge = new Rgba(0.2f, 0.45f, 0.18f);
        static readonly Rgba Gravel = new Rgba(0.5f, 0.47f, 0.42f);
        static readonly Rgba[] SendColors =
        {
            new Rgba(1, 0.6f, 0.82f), new Rgba(0.98f, 0.78f, 0.2f), new Rgba(0.62f, 0.78f, 1.0f), new Rgba(0.5f, 0.75f, 1.0f), new Rgba(1, 0.5f, 0.7f),
            new Rgba(0.4f, 0.9f, 0.62f), new Rgba(0.85f, 0.35f, 0.95f),
        };

        /// <summary>lunch_wars.gd 226-240 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            Title = "LUNCH WARS";
            Blurb = "Pick a kid hero, push two lanes with your toy waves, take their towers,\nthen steal their LUNCH and carry it to your PICNIC BLANKET.";
            TimeLeft = LunchRules.MATCH_TIME;
            KillY = -6.0;
            CamDist = 12.0;
            CamPitch = -34.0;
            CamOffset = new Vec3(0, 30, 24);
            R = new LunchRules(this, Game.Rng);
            Teams = R.Teams;   // (one table: mode.gd teams is the rules' own, so world buttons' team checks and TeamIds read it)
            if (TeamSizeOverride > 0)
                R.TeamSize = Math.Clamp(TeamSizeOverride, 1, 6);
            if (Lab == "lunch_6v6")
                R.TeamSize = 6;
            R.TimeLeft = TimeLeft;
            Scoring = new ModeScoring(this);
            NetSetup();   // (LW-27: the client state's two channels, LunchWarsMode.Net.cs)
            if (!Game.Roster.Dedicated)
            {
                Feel = LunchFeel.Attach(this);   // (LW-32 / 33: the combat feel, every window)
                WorldFx = LunchWorldFx.Attach(this);   // (LW-38: shots, zones, coins)
                HudView = LunchHud.Attach(this);   // (LW-34..37: the HUD panels, mounted through HudPanels)
            }
        }

        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Lab != "";
        string IRosterView.NameOf(int pid) => R != null ? R.PnameOf(pid) : PNameOf(pid);

        static Vec3 At(int t, Vec2 v, double y = 0.0) => LunchRules.At(t, v, y);
        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
        static Vec2 V2(double x, double z) => new Vec2((float)x, (float)z);
        GameObject Box(Vec3 size, Vec3 pos, Rgba c, bool collide = true, Vec3 rot = default) => Build.Box(transform, size, pos, c, rot, collide);
        GameObject Cyl(double r, double h, Vec3 pos, Rgba c, bool collide = true) => Build.Cyl(transform, r, h, pos, c, Vec3.Zero, collide);

        // ================================================================== the level (every peer, lunch_wars.gd 317-470)

        public override void BuildStatic()
        {
            if (Game.IsServer)
            {
                TimeLeft = GdVar.Float(Setting("match_time") ?? (long)LunchRules.MATCH_TIME);
                R.TimeLeft = TimeLeft;
            }
            Box(V(112, 1, 38), V(0, -0.5, -3), Grass);
            Box(V(62, 0.02, LunchRules.ROAD_Z * 2), V(0, 0.01, 0), Asphalt, false);
            Box(V(62, 0.02, 4.5), V(0, 0.01, LunchRules.ALLEY_Z), Gravel, false);
            for (int i = 0; i < 15; i++)
                Box(V(1.6, 0.03, 0.15), V(-28 + i * 4.0, 0.02, 0), new Rgba(0.95f, 0.85f, 0.3f), false);
            double hh = 1.7;
            Box(V(60, hh, 0.6), V(0, hh * 0.5, LunchRules.ROAD_Z + 1.0), Hedge);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Box(V(13, hh, 0.6), V(s * 12.5, hh * 0.5, -LunchRules.ROAD_Z - 1.0), Hedge);
                Box(V(9, hh, 0.6), V(s * 25.5, hh * 0.5, -LunchRules.ROAD_Z - 1.0), Hedge);
                Box(V(0.6, hh, 7.0), V(s * 6.0, hh * 0.5, -10.5), Hedge);
                Box(V(7.5, hh, 0.6), V(s * 5.25, hh * 0.5, -14.0), Hedge);
                Box(V(19, hh, 0.6), V(s * 20.5, hh * 0.5, -14.0), Hedge);
                Box(V(0.6, hh, 7.0), V(s * 30.0, hh * 0.5, -10.5), Hedge);
                Box(V(0.6, hh, 8.0), V(s * 30.0, hh * 0.5, 11.0), Hedge);
                Box(V(0.6, hh, 2.5), V(s * 30.0, hh * 0.5, -19.75), Hedge);
            }
            Build.FenceWall(transform, V(60, 1.4, 0.2), V(0, 0.7, LunchRules.ALLEY_Z - 2.25), new Rgba(0.6f, 0.5f, 0.4f));
            Build.FenceWall(transform, V(110, 1.4, 0.2), V(0, 0.7, 15.0));
            Build.FenceWall(transform, V(110, 1.4, 0.2), V(0, 0.7, -21.0));
            Build.FenceWall(transform, V(0.2, 1.4, 36), V(-55, 0.7, -3));
            Build.FenceWall(transform, V(0.2, 1.4, 36), V(55, 0.7, -3));
            foreach (double s in new[] { -1.0, 1.0 })
                for (int i = 0; i < 3; i++)
                {
                    Build.Model(transform, "nature/tree_oak", V(s * (11.0 + i * 7.0), 0, 11.0), V(0, 5, 0), i * 70.0);
                    Build.Model(transform, "nature/tree_default", V(s * (13.5 + i * 6.0), 0, -11.8 + (i % 2) * 2.6), V(0, 4, 0), i * 50.0);
                }
            Box(V(LunchRules.SANDBOX.X * 2, 0.04, LunchRules.SANDBOX.Y * 2), V(0, 0.02, 0), new Rgba(0.93f, 0.83f, 0.55f), false);
            Cyl(LunchRules.POOL_R, 0.3, V(LunchRules.POOL.X, 0.15, LunchRules.POOL.Y), new Rgba(0.3f, 0.65f, 0.95f), false);
            Build.Paint(transform, "MAIN ROAD", V(-15, 0.02, 0), 120, new Rgba(1, 1, 1, 0.7f), -90.0);
            Build.Paint(transform, "MAIN ROAD", V(15, 0.02, 0), 120, new Rgba(1, 1, 1, 0.7f), 90.0);
            Build.Paint(transform, "BACK ALLEY", V(-12, 0.02, LunchRules.ALLEY_Z), 90, new Rgba(0.95f, 0.9f, 0.75f, 0.8f), -90.0);
            Build.Paint(transform, "BACK ALLEY", V(12, 0.02, LunchRules.ALLEY_Z), 90, new Rgba(0.95f, 0.9f, 0.75f, 0.8f), 90.0);
            var home = LunchRules.HOME;
            double club = LunchRules.CLUB;
            for (int t = 0; t < 2; t++)
            {
                var col = LunchRules.TEAM_COLORS[t];
                string tn = LunchRules.TEAM_NAMES[t];
                Box(V(24, 0.02, 34), At(t, V2(43, -3), 0.012), col.Lerp(Grass, 0.82), false);
                Build.Banner(transform, tn + " CLUBHOUSE", At(t, home + V2(-club - 1.2, -club - 1.8)), col, t == 0 ? 90.0 : -90.0, 64);
                Box(V(club * 2, 0.04, club * 2), At(t, home, 0.02), Wood.Lightened(0.2), false);
                Cyl(0.45, 0.8, At(t, home, 0.4), White);
                Box(V(0.12, 0.9, 0.12), At(t, home + V2(-club - 0.25, club + 0.25), 2.65), Wood, false);
                Cyl(0.22, 0.28, At(t, home + V2(-club - 0.25, club + 0.25), 3.15), new Rgba(0.95f, 0.78f, 0.25f), false);
                var tp = At(t, LunchRules.TABLE);
                for (int ix = 0; ix < 4; ix++)
                    for (int iz = 0; iz < 4; iz++)
                        Box(V(0.9, 0.03, 0.9), tp + V(-1.35 + ix * 0.9, 0.02, -1.35 + iz * 0.9), (ix + iz) % 2 == 0 ? col : White, false);
                Build.Model(transform, "food/pie", tp + V(0.9, 0.03, 0.9), V(0.5, 0, 0));
                Build.Model(transform, "food/soda-can", tp + V(-1.0, 0.03, 1.0), V(0, 0.25, 0));
                var nt = At(t, LunchRules.NAP_TENT);
                Box(V(4.2, 0.03, 3.6), nt + V(0, 0.015, 0), col.Darkened(0.5), false);
                foreach (double sx in new[] { -1.0, 1.0 })
                    Box(V(0.1, 1.6, 0.1), nt + V(sx * 2.0, 0.8, 1.7), Wood, false);
                Box(V(4.2, 0.06, 0.4), nt + V(0, 1.6, 1.7), col.Lightened(0.2), false);
                BuildChests(t);
                BuildLockers(t);
                BuildShop(t);
            }
            Build.Surround(transform, V(0, 0, -3), V2(55, 18), 23);
            WallIn(V(-56, -3, -22), V(56, 0, 16));
        }

        /// <summary>lunch_wars.gd 399-427 _build_chests: a toy box, a slanted console of 7 SEND buttons with a price LED
        /// under each, and a status LED on a sign above.</summary>
        void BuildChests(int t)
        {
            double cw = LunchRules.CHEST_W;
            for (int lane = 0; lane < 2; lane++)
            {
                var c = At(t, LunchRules.CHEST[lane]);
                var col = LunchRules.TEAM_COLORS[t];
                Box(V(cw, 0.85, 1.0), c + V(0, 0.425, 0), new Rgba(0.55f, 0.36f, 0.2f));
                Box(V(cw + 0.1, 0.12, 1.1), c + V(0, 0.9, 0), col.Darkened(0.15), false);
                Box(V(cw + 0.12, 0.1, 0.08), c + V(0, 0.5, -0.51), col.Lightened(0.2), false);
                var n = Vec3.Normalize(V(0, 0.82, -0.57));
                var up = Vec3.Normalize(V(0, 0.57, 0.82));
                var con = c + V(0, 0.98, -0.18);
                Box(V(cw - 0.1, 0.05, 0.42), con, new Rgba(0.16f, 0.15f, 0.17f), false, V(-35, 0, 0));
                int ns = LunchRules.SENDS.Length;
                double gap = (cw - 0.3) / ns;
                for (int i = 0; i < ns; i++)
                {
                    double x = -(cw - 0.3) * 0.5 + gap * (i + 0.5);
                    double sx = -x;
                    string bid = GdFormat.F("send.%d.%d.%d", t, lane, i);
                    WorldBtns.Add(this, bid, transform, WorldButtonPose.Face(con + V(sx, 0.03, 0) + n * 0.02f, n, up), new ButtonOptions
                    {
                        Label = LunchRules.SENDS[i].Name, Glyph = (i + 1).ToString(), Color = SendColors[i], Size = V(0.3, 0.07, 0.24), Team = t, LedId = bid,
                    });
                    WorldBtns.Led(this, bid, transform, WorldButtonPose.Face(c + V(sx, 0.55, -0.505), V(0, 0, -1), Vec3.UnitY), new LedOptions
                    {
                        Size = V2(gap - 0.06, 0.2), Text = "$" + LunchRules.SENDS[i].Cost,
                    });
                }
                Box(V(0.08, 0.7, 0.08), c + V(-cw * 0.5 + 0.1, 1.25, 0.3), Wood, false);
                Box(V(0.08, 0.7, 0.08), c + V(cw * 0.5 - 0.1, 1.25, 0.3), Wood, false);
                Box(V(cw, 0.42, 0.06), c + V(0, 1.72, 0.3), col.Darkened(0.45), false);
                WorldBtns.Led(this, GdFormat.F("chest.%d.%d", t, lane), transform, WorldButtonPose.Face(c + V(0, 1.72, 0.265), V(0, 0, -1), Vec3.UnitY), new LedOptions
                {
                    Size = V2(cw - 0.2, 0.32), Text = LunchRules.LANES[lane],
                });
            }
        }

        /// <summary>lunch_wars.gd 430-450 _build_lockers: one per playable hero and a RANDOM one, doors facing the middle.</summary>
        void BuildLockers(int t)
        {
            var ids = LunchHeroes.PlayableIdx();
            var n = V(LunchRules.F(t), 0, 0);
            for (int i = 0; i < ids.Count + 1; i++)
            {
                var at = LunchRules.LockerPos(t, i);
                bool rnd = i == ids.Count;
                var h = rnd ? null : LunchHeroes.HEROES[ids[i]];
                var c = rnd ? new Rgba(0.7f, 0.7f, 0.75f) : h!.C;
                Box(V(0.6, 2.0, 1.5), at + V(0, 1.0, 0), new Rgba(0.42f, 0.48f, 0.55f));
                Box(V(0.05, 1.8, 1.32), at + V(n.X * 0.31, 1.0, 0), c.Darkened(0.25), false);
                for (int k = 0; k < 3; k++)
                    Box(V(0.02, 0.04, 0.7), at + V(n.X * 0.34, 1.62 - k * 0.09, 0), c.Darkened(0.6), false);
                string bid = rnd ? GdFormat.F("random.%d", t) : GdFormat.F("pick.%d.%d", t, ids[i]);
                WorldBtns.Add(this, bid, transform, WorldButtonPose.Face(at + V(n.X * 0.34, 1.05, 0), n, Vec3.UnitY), new ButtonOptions
                {
                    Label = rnd ? "RANDOM HERO" : h!.Name, Glyph = rnd ? "?" : "PICK", Color = c, Size = V(0.4, 0.08, 0.3), Team = t, LedId = bid, GlyphH = 0.08,
                });
                WorldBtns.Led(this, bid, transform, WorldButtonPose.Face(at + V(n.X * 0.34, 1.52, 0), n, Vec3.UnitY), new LedOptions
                {
                    Size = V2(1.25, 0.34), Text = rnd ? "RANDOM\n+$" + (long)LunchRules.RANDOM_BONUS : h!.Name + "\n" + h.Role,
                });
                if (!rnd)
                {
                    Box(V(0.3, 0.36, 0.22), at + V(0, 2.2, 0), c, false);
                    Cyl(0.12, 0.2, at + V(0, 2.48, 0), new Rgba(0.95f, 0.8f, 0.65f), false);
                }
            }
        }

        /// <summary>lunch_wars.gd 453-469 _build_shop: the SNACK SHACK counter, awning and one SHOP button.</summary>
        void BuildShop(int t)
        {
            var c = At(t, LunchRules.SHOP);
            var col = new Rgba(1.0f, 0.45f, 0.55f);
            Box(V(2.6, 1.0, 0.8), c + V(0, 0.5, 0), Wood);
            Box(V(2.7, 0.06, 0.9), c + V(0, 1.03, 0), col.Darkened(0.2), false);
            foreach (double sx in new[] { -1.25, 1.25 })
                Box(V(0.08, 1.4, 0.08), c + V(sx, 1.7, 0.3), Wood, false);
            for (int k = 0; k < 6; k++)
                Box(V(0.46, 0.06, 1.0), c + V(-1.15 + k * 0.46, 2.42, 0.0), k % 2 == 0 ? col : White, false, V(-12, 0, 0));
            Build.Model(transform, "food/soda-can", c + V(-0.8, 1.06, 0.1), V(0, 0.25, 0));
            Build.Model(transform, "food/pie", c + V(0.85, 1.06, 0.1), V(0.4, 0, 0));
            string bid = GdFormat.F("shop.%d", t);
            WorldBtns.Add(this, bid, transform, WorldButtonPose.Face(c + V(0, 0.62, -0.41), V(0, 0, -1), Vec3.UnitY), new ButtonOptions
            {
                Label = "SNACK SHACK", Glyph = "SHOP", Color = col, Size = V(0.6, 0.08, 0.3), Team = t, GlyphH = 0.1,
            });
            WorldBtns.Led(this, bid, transform, WorldButtonPose.Face(c + V(0, 1.85, 0.36), V(0, 0, -1), Vec3.UnitY), new LedOptions
            {
                Size = V2(2.2, 0.36), Text = "SNACK SHACK", Ink = new Rgba(1, 0.85f, 0.5f),
            });
        }

        // ================================================================== the server (lunch_wars.gd 477-495, 3926-4125)

        public override void ServerStart()
        {
            R.UseSelfAsHost();
            R.LabTick = LabTick;
            R.ServerStart();
            TimeLeft = R.TimeLeft;
            LabStart();
        }

        public override void ServerTick(double dt)
        {
            R.ServerTick(dt);
            TimeLeft = R.TimeLeft;
            ToyTick(dt);   // (LW-31: the toy stream, lunch_wars.gd 4118-4121)
            if (R.CsDue)
            {
                R.CsDue = false;
                NetSend();   // (LW-27: to the remote peers; the host's LEDs read R.Cs directly)
            }
            if (Debugging && R.Clock % 10.0 < dt)
                DebugLine();
        }

        static readonly bool Debugging = Environment.GetEnvironmentVariable("LW_DEBUG") != null;

        /// <summary>LW_DEBUG (lunch_wars.gd's DBG lines): every 10 s each slot's job, spot and hero, the toys and KOs.</summary>
        void DebugLine()
        {
            var parts = new List<string>();
            for (int t = 0; t < 2; t++)
                foreach (var s in R.Slots[t])
                {
                    var p = Game.PlayersByPeer.TryGetValue(s.Pid, out var q) && q != null ? q.Position : new Vec3(float.NaN);
                    parts.Add(GdFormat.F("%d:%d %s h%d @%.0f,%.0f", t, s.Pid, s.Brain.Do ?? "-", R.HeroOfPid(s.Pid), p.X, p.Z));
                }
            Debug.Log(GdFormat.F("LW DBG t=%d toys=%d/%d broken=%d/%d kos=%d/%d towers=%d/%d | %s", (long)R.Clock, R.Supply[0], R.Supply[1], R.ToysBroken[0],
                R.ToysBroken[1], R.TeamKos[0], R.TeamKos[1], R.TowersUp(0), R.TowersUp(1), string.Join(" | ", parts)));
        }

        public override bool IsOver() => R.IsOver();

        public override SpawnData SpawnData(int pid)
        {
            var (t, hat) = R.SpawnData(pid);
            var d = new SpawnData();
            d.Values["team"] = (long)t;
            d.Values["hat"] = Col(hat);
            return d;
        }

        public override Vec3 SpawnPoint(int pid, int idx) => R.SpawnPoint(pid, idx);
        public override void OnPlayerSpawned(IPlayer p) => R.OnPlayerSpawned(Body(p));
        public override void OnPlayerFell(IPlayer p) => R.OnPlayerFell(Body(p));

        public override void OnPropFell(IProp prop)
        {
            if (!R.OnPropFell(prop.Eid))
                base.OnPropFell(prop);
        }

        public override string TeamName(int t) => LunchRules.TEAM_NAMES[Math.Clamp(t, 0, 1)];
        public override Vec3 HomeDir(int team, Vec3 from) => V(LunchRules.F(team), 0, 0);

        /// <summary>lunch_wars.gd 4243-4256 hud(): the title, the clock, a centre alert and each team's clubhouse bar.</summary>
        public override HudData Hud()
        {
            var h = base.Hud();
            h.Center = R.HudCenter();
            var bars = new List<object?>();
            foreach (var (text, v, c) in R.HudBars())
                bars.Add(new GdDict<string, object?> { ["text"] = text, ["v"] = v, ["c"] = Col(c) });
            h.Extra["bars"] = bars;
            return h;
        }

        /// <summary>lunch_wars.gd 4636-4648 prompt_for: the owner's rule cuts the instruction lines ("carry to a GAP",
        /// "=RUN HOME!"): the lunch box's own label says it is stolen.</summary>
        public override string PromptFor(IPlayer p) => "";

        // ------------------------------------------------------------------ results (lunch_wars.gd 4679-4719)

        public override string ResultsText()
        {
            var (lines, w) = R.ResultsHead();
            if (w >= 0)
            {
                var ids = new List<int>();
                foreach (int pid in TeamIds(w))
                    if (pid > 0)
                        ids.Add(pid);
                NoteAll(ids, "Lunch Wars win");
            }
            lines.Add(R.ResultsTeamLine());
            lines.Add("");
            if (R.ThiefPid > 0)
            {
                lines.Add("Lunch thief: " + R.PnameOf(R.ThiefPid));
                Note(R.ThiefPid, "Lunch thief", AwardKind.Fame);
            }
            var kos = new GdDict<int, double>();
            var deaths = new GdDict<int, double>();
            if (R.Heroes != null)
                foreach (var kv in R.Heroes.K)
                    if (kv.Key > 0)
                    {
                        kos[kv.Key] = kv.Value.Kills;
                        deaths[kv.Key] = kv.Value.Deaths;
                    }
            Award(lines, kos, "Top kid: %s (%d KOs)");
            Award(lines, LunchRules.Humans(R.Returns), "Recess monitor: %s (%d lunch returns)");
            Award(lines, LunchRules.Humans(R.SentN), "Toy tycoon: %s (%d sends)");
            Award(lines, LunchRules.Humans(R.Repairs), "Contractor: %s (%d walls taped back on)");
            Award(lines, LunchRules.Humans(R.ToyKills), "Toy breaker: %s (%d toys)");
            Award(lines, LunchRules.Humans(R.Drops), "Dropped the lunch: %s (%d times)", AwardKind.Shame);
            Award(lines, deaths, "Nap champion: %s (%d naps)", AwardKind.Shame);
            return string.Join("\n", lines);
        }

        /// <summary>The results card's team score: towers taken (the first pair in ResultsTeamLine). Godot has no
        /// team_score() here (its card shows no pair); wall pieces still up read as "RED WINS / 0 - 11" after a heist.</summary>
        public override List<int> TeamScore() => new List<int> { R.TowersDown[0], R.TowersDown[1] };

        // ------------------------------------------------------------------ unstuck (lunch_wars.gd 4722-4732)

        public override Vec3 UnstuckPoint(IPlayer p) => SafeSpot(p, R.UnstuckSpots(p.PeerId));
        public override string UnstuckAllowed(IPlayer p) => R.UnstuckAllowed(p.PeerId);

        // ------------------------------------------------------------------ world buttons (lunch_wars.gd 704-824)

        public override void OnButton(int pid, string bid) => R.OnButton(pid, bid);
        public override bool ButtonEnabled(int pid, string bid) => R.ButtonEnabled(pid, bid);
        public override void ButtonRefused(int pid, string bid, string why) => R.ButtonRefused(pid, bid, why);
        public override bool ButtonLit(string bid) => R.ButtonLit(bid);

        public override LedText? LedTextFor(string lid)
        {
            var l = R.LedText(lid);
            return l == null ? null : new LedText { Text = l.Text, Color = l.Color };
        }
    }
}
