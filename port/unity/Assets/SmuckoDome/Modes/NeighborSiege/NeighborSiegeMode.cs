using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// scripts/modes/neighbor_siege.gd (NEIGHBOR SIEGE, teams, base mode.gd), card P4-NS-06: META (lobby.gd rows, intros.gd
    /// card), _init (121-135), the pre-match settings (240: ROUND TIME, bots) and the hooks into Core
    /// <see cref="SiegeRules"/> / <see cref="SiegeFlags"/> / <see cref="SiegeBots"/>. Two back yards, one tall fence, a brick
    /// TOWER each with 100 HP; the catapult, fort, flight and client halves are the partials (NS-07..12).
    /// </summary>
    public sealed partial class NeighborSiegeMode : ModeBase, IRosterView
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "siege",
            Name = "NEIGHBOR SIEGE",
            Type = MatchFormat.Teams,
            Length = "MEDIUM",
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "RED vs BLUE: knock their TOWER down to 0 HP.",
                How = new[]
                {
                    "First 20 s (the catapults are locked): carry boxes, doors and planks to your tower, {use} snaps them into a hut.",
                    "GUNNER: aim at MAN IT on the post and {grab}. {aim} slides the ring onto their tower, {slap} FIRES. Heavy, fast junk hurts more.",
                    "Defend: {grab} as junk arrives, facing it, to catch it (specials burst in your hands). The SHOP and UPGRADES counters and the BRACE plunger are buttons too.",
                    "At the bell the tower with more HP wins; equal HP is a draw.",
                },
                Tip = "Nobody crosses the fence: get over somehow and you're sent home. A trash-can lid bats incoming junk away.",
                Team = "Teams",
            },
            Settings = new[]
            {
                new GdDict<string, object?>
                {
                    ["id"] = "round_time", ["label"] = "ROUND TIME", ["default"] = 180L, ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { 120L, "2:00" }, new List<object?> { 180L, "3:00" }, new List<object?> { 300L, "5:00" } },
                    ["help"] = "When the bell rings. The tower with more HP wins then.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "siege", "siege_solo", "siege_aim", "siege_ride", "siege_load", "siege_toilet", "siege_fort", "siege_hut", "siege_catch",
                "siege_robot", "siege_tower", "siege_home", "siege_upgrade", "siege_buttons", "siege_1v1", "siege_3v3", "siege_bots", "siege_settings" },
        };

        public static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        public static readonly string[] TeamNames = { "RED", "BLUE" };
        public static readonly Rgba Brick = new Rgba(0.66f, 0.3f, 0.26f);

        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>The rules' state (neighbor_siege.gd:90-118).</summary>
        public readonly SgState S = new SgState();
        GameSession Gs => (GameSession)Game;

        /// <summary>neighbor_siege.gd:121-131 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            CamDist = 11.0;
            CamPitch = -30.0;
            Title = "NEIGHBOR SIEGE";
            SoftRespawns = true;   // (siege_fort respawns the host 0.3 m into the ground beside its tower, as Godot does)
            Blurb = "Knock their tower down.";
            TimeLeft = R.RoundTime;
            KillY = -6.0;
            AllowTape = true;   // (so Use-while-holding reaches on_use_held: snapping and loading; no free taping)
            CamFocus = Vec3.Zero;
            CamOffset = new Vec3(0, 24, 19);
            PropsPassBarriers = true;   // (Godot's props pass the player-only wall over the fence: every shot flies over it)
            Scoring = new ModeScoring(this);   // (awards and notes for the results card; ResultsText needs it)
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Lab != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        // ------------------------------------------------------------------ geometry hooks (Core NS-02)

        public override SpawnData SpawnData(int pid) => TeamSpawnData(pid);
        public override Vec3 SpawnPoint(int pid, int idx) => R.SpawnPoint(TeamOf(pid), idx);
        public override Vec3 HomeDir(int team, Vec3 from) => R.HomeDir(team, from);
    }
}
