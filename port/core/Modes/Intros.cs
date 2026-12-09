using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>
    /// A how-to-play card (scripts/intros.gd:20-231 CARDS rows, and an add-on's META.card). The GDScript Dictionary
    /// only has the keys a card wrote: an absent key is null here ("" is a present, empty text).
    /// Controls rows are [key token, text] pairs, e.g. ("{grab}", "Hold the rope").
    /// </summary>
    public sealed record IntroCard
    {
        public string? Goal { get; init; }
        public IReadOnlyList<string>? How { get; init; }
        public string? Tip { get; init; }
        public string? Team { get; init; }
        public string? Score { get; init; }
        public IReadOnlyList<(string Key, string Text)>? Controls { get; init; }
        public IReadOnlyList<(string Key, string Text)>? ControlsPad { get; init; }

        /// <summary>The empty Dictionary <c>{}</c> (no card).</summary>
        public static readonly IntroCard Empty = new IntroCard();

        /// <summary>Godot <c>is_empty()</c> on the card Dictionary: no key at all.</summary>
        public bool IsEmpty => Goal == null && How == null && Tip == null && Team == null && Score == null
            && Controls == null && ControlsPad == null;
    }

    /// <summary>
    /// scripts/intros.gd: how-to-play cards shown before each round. Built-in cards are the CARDS table; add-on games
    /// bring theirs in META.card, which the caller passes in (Core does not see the mode registry). Card L1-34.
    /// </summary>
    public static class Intros
    {
        /// <summary>
        /// intros.gd:20-231 CARDS: built-in id -&gt; card, in the GDScript order (lobby, moving, elevator, bombs, derby,
        /// hottub, bridge, fire, tug, siege, lunch, tltw, ltw, kart, paintball). Every string exactly as written.
        /// </summary>
        public static GdDict<string, IntroCard> Cards => throw new NotImplementedException();

        /// <summary>
        /// intros.gd:9-13 card(id): the built-in card if CARDS has the id, else the add-on's META.card
        /// (metaCard(id); null = the registry has no such id or its META has no "card"), else IntroCard.Empty.
        /// </summary>
        public static IntroCard Card(string id, Func<string, IntroCard?> metaCard) => throw new NotImplementedException();

        /// <summary>intros.gd:16-17 has_card: not card(id).is_empty().</summary>
        public static bool HasCard(string id, Func<string, IntroCard?> metaCard) => throw new NotImplementedException();
    }
}
