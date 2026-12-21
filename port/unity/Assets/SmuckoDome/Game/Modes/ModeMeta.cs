using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Game.Modes
{
    /// <summary>
    /// A game's META table (games/_template/game.gd:7-30; read by scripts/registry.gd, the vote menu, the pre-match
    /// screen and the how-to-play card). Plain data: write it as a static readonly field in the mode class.
    /// </summary>
    public sealed record ModeMeta
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        /// <summary>"Free-for-all", "Teams", "1 vs All", "Co-op", "Crews".</summary>
        public string Type { get; init; } = "Free-for-all";
        public bool Quick { get; init; }
        /// <summary>"QUICK" | "MEDIUM" | "LONG" (lobby.gd:18-22; "" = from Quick).</summary>
        public string Length { get; init; } = "";
        /// <summary>Background music set: party, racing, tense, sporty, sneaky, casino ("" = default).</summary>
        public string Music { get; init; } = "";
        public int MinPlayers { get; init; } = 2;
        public int MaxPlayers { get; init; } = 12;
        public string Author { get; init; } = "";
        public ModeCard Card { get; init; } = new ModeCard();
        /// <summary>"x,y,z,tx,ty,tz" for the vote-menu picture.</summary>
        public string ShotCam { get; init; } = "";
        /// <summary>Lab names (become test names in the port).</summary>
        public IReadOnlyList<string> Labs { get; init; } = Array.Empty<string>();
        /// <summary>META "settings" rows in the GDScript shape (prematch_settings.gd:8-21); null = default rows.</summary>
        public IReadOnlyList<GdDict<string, object?>>? Settings { get; init; }
    }

    /// <summary>The how-to-play card (META "card"): goal, how lines ({grab} style key tokens), tip, team label.</summary>
    public sealed record ModeCard
    {
        public string Goal { get; init; } = "";
        public IReadOnlyList<string> How { get; init; } = Array.Empty<string>();
        public string Tip { get; init; } = "";
        public string Team { get; init; } = "";
    }

    /// <summary>
    /// Mode id -&gt; how to create it (scripts/game.gd:29-46 MODES + scripts/registry.gd add-on discovery). Godot found
    /// add-ons by scanning games/; Unity can't load assemblies by folder, so SmuckoDome.App lists every mode once.
    /// </summary>
    public interface IModeRegistry
    {
        bool Has(string id);
        /// <summary>Adds the mode component for `id` to `host` and returns it (not yet configured).</summary>
        ModeBase Create(string id, UnityEngine.GameObject host);
        ModeMeta? MetaOf(string id);
        IReadOnlyList<string> Ids { get; }
    }

    /// <summary>
    /// The how-to-play card shown while Tab is held (hud.gd:696-704 _show_mode_card): a mode can build its own
    /// (mode.gd tab_card() -> {"id", "title", "goal", "how", "tip", "team"}: the casino per table, a seeded mode with
    /// its level's name in the team chip), else its META card.
    /// </summary>
    public sealed class TabCardData
    {
        public string Id = "";
        public string Title = "";
        public string Goal = "";
        public IReadOnlyList<string> How = Array.Empty<string>();
        public string Tip = "";
        public string Team = "";

        /// <summary>A card from a META card (Id "mode:" + the mode id, as hud.gd keys it).</summary>
        public static TabCardData FromMeta(string modeId, string title, ModeCard c) =>
            new TabCardData { Id = modeId, Title = title, Goal = c.Goal, How = c.How, Tip = c.Tip, Team = c.Team };

        /// <summary>hud.gd:698-704: the mode's own tab_card() if it isn't empty, else its META card (null: none).</summary>
        public static TabCardData? For(ModeBase? mode, IModeRegistry? reg, string modeId)
        {
            var own = mode?.TabCard();
            if (own != null)
                return own;
            var meta = reg?.MetaOf(modeId);
            if (meta == null)
                return null;
            string title = mode != null && mode.Title != "" && mode.Title != "MODE" ? mode.Title : meta.Name;
            return FromMeta(modeId, title, meta.Card);
        }
    }
}
