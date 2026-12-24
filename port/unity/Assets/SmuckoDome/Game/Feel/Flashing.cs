using System;
using SmuckoDome.Game.UI;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// Settings &gt; Video &gt; Reduce flashing (2026-12-23; off as a rule, each player's own, at once): the one place to ask. Off: the game's lively look.
    /// On: nothing blinks, flashes or trembles; bulbs and signs are steady, warnings a steady shape, effects slow and dim. Where the two differ, both values stand side by side
    /// in the code: <c>Flashing.Reduced ? calm : lively</c>. What both have in common (never more than two explosions within two seconds, FxLimit) doesn't ask.
    /// NoBlinkTests looks after the calm one. (Not named Calm: Modes/Kart has a Calm of its own, which can ask here.)
    /// </summary>
    public static class Flashing
    {
        static bool? _on;

        static Flashing() => UserSettings.Changed += () => _on = Read();

        /// <summary>The player wants less flashing. Cheap: ask every frame. (--reduce-flashing=1 or 0 on the command line wins: tests, films.)</summary>
        public static bool Reduced => Force ?? (_on ??= Read());

        /// <summary>Tests: on or off whatever the settings say; null: the settings.</summary>
        public static bool? Force;

        static bool Read()
        {
            string v = UserSettings.Video("reduce_flashing");
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--reduce-flashing=", StringComparison.Ordinal))
                    v = a.Substring(18);
            bool on = v == "1";
            UnityEngine.Shader.SetGlobalFloat("_SD_CalmLook", on ? 1f : 0f);   // (for shaders: Crowd)
            return on;
        }
    }
}
