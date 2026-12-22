namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// What Lilith says in the kart race (the BAT PHONE; the owner's list, 2026-12-21, final). Text only: her voice is rendered from
    /// it once by tools/bartender/kart_lines.py (the files' names are the group and the number: hit_07.wav), is not in git (as
    /// her bar lines aren't: the voice sample's licence is open) and travels in a build's StreamingAssets/lilith_kart. Every line of a group is as
    /// likely as the others, and none comes twice until its group has run out (<see cref="KartRace"/>'s decks).
    /// </summary>
    public static class KartLilithLines
    {
        /// <summary>How long each recording is (s, rounded up): the server times her by it. New recordings: new numbers (KartLilithTests.HerRecordings
        /// checks them).</summary>
        public static readonly double[] AnswerS = { 4.2, 3.1, 3.6, 3.3, 3.4, 4.6 };
        public static readonly double[] HitS = { 4.0, 3.9, 2.2, 2.8, 3.9, 4.3, 3.8, 3.5, 3.5, 4.7, 2.1, 3.2, 4.0, 2.9, 4.0, 3.6, 3.7, 4.3, 2.9, 3.2, 5.2, 3.8, 3.6, 3.2 };
        public static readonly double[] FirstS = { 1.6, 3.7, 3.6, 3.7, 3.5, 4.4, 4.4 };

        /// <summary>To whoever called, as they hang up.</summary>
        public static readonly string[] Answer =
        {
            "Last place? Mm. Say no more, darling.",
            "You rang. I can hear you losing from here.",
            "Stay on the line. I'm already on the road.",
            "Of course you need me. Look at you back there.",
            "Give me one lap. Try not to make it worse.",
            "Begging already? Mm. Louder.",
        };

        /// <summary>To whoever she just shot.</summary>
        public static readonly string[] Hit =
        {
            "You call that a racing line? I've seen straighter corkscrews.",
            "Mm. The brake is the other pedal, sweetheart.",
            "I've had coffins that cornered better.",
            "Don't get up. You weren't going anywhere.",
            "Lovely spin. Shame about everything before it.",
            "I was aiming for someone with talent. Then I settled.",
            "Centuries on the road, and you're the slowest thing I've passed.",
            "That hurt me more than you. No, it didn't.",
            "You were in my way, darling. You're in everyone's.",
            "Steer into it. Or keep screaming, that works too.",
            "I've seen hearses in more of a hurry.",
            "All that engine, and you just sit on it.",
            "I'd say good race, but I've told enough lies tonight.",
            "Look at you, all gas and no ideas.",
            "Somewhere, a driving school just lost its license.",
            "You looked so confident. I had to fix that.",
            "Keep the bullet, darling. It's the only thing you'll win.",
            "Pathetic. I've drained corpses with more fight in them.",
            "Your mother called. She's rooting for me.",
            "I'd suck you dry, but I don't do cheap wine.",
            "Aw, did that hurt? Good. I'll do it slower next time.",
            "Finished already? Story of your life, darling.",
            "That's all you've got under the hood? Oh, honey.",
            "I like it fast and rough. You're neither.",
        };

        /// <summary>To first place, as she takes it off them.</summary>
        public static readonly string[] First =
        {
            "I bet you thought you were good.",
            "First place. And you wore it so badly.",
            "There. Now you know how the others feel.",
            "You had one job, gorgeous. Staying ahead of me.",
            "Mm. Winning always looked better on me.",
            "Aw, you came first. You always do, don't you?",
            "On top for a whole lap, and I still felt nothing.",
        };
    }
}
