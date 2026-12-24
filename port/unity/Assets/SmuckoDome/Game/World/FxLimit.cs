using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>How an effect is shown: as it is, as a dim ring, or not at all.</summary>
    public enum FxShow { Nothing, Soft, Full }

    /// <summary>Where an effect is for the one who looks.</summary>
    public enum FxView { Near, Far, Unseen }

    /// <summary>
    /// How many effects of a kind may be bright within two seconds (the owner's safety rule: single soft ones close together add
    /// up to a flicker). Only what is near and in sight counts, so a fight at the other end of the map or behind my back never
    /// takes away the explosion at my feet; and what is near and over the limit still shows something soft. Never nothing.
    /// </summary>
    public sealed class FxLimit
    {
        /// <summary>Metres: near enough to be bright; near enough to be seen wherever I look.</summary>
        public const float NearD = 40f, FeetD = 6f;
        /// <summary>Seconds an effect that is playing at the same spot stands for the next one too.</summary>
        public const float Fresh = 1.5f;
        readonly CalmBudget _bright;

        public FxLimit(int most) => _bright = new CalmBudget(most);

        public static FxView View(Vector3 pos, Vector3 eye, Vector3 look)
        {
            var to = pos - eye;
            float d = to.magnitude;
            if (d > FeetD && Vector3.Dot(to / d, look) < 0.35f)   // (70 degrees to either side: more than any picture shows)
                return FxView.Unseen;
            return d <= NearD ? FxView.Near : FxView.Far;
        }

        /// <summary>One more: here = the same is playing at the same spot; room = there may be another one at all.</summary>
        public FxShow Next(FxView view, bool here, bool room, float now)
        {
            if (view == FxView.Unseen || here)
                return FxShow.Nothing;
            if (view == FxView.Far)
                return FxShow.Soft;
            return room && _bright.Take(now) ? FxShow.Full : FxShow.Soft;
        }
    }
}
