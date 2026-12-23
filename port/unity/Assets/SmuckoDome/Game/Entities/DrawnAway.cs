using System.Collections.Generic;

namespace SmuckoDome.Game.Entities
{
    /// <summary>Something that moves parts of the world for the picture (<see cref="WalkDraw"/>, <see cref="TickDraw"/>, a race's KartLook) and can put them back.</summary>
    public interface IDrawnAway
    {
        void PutBack();
    }

    /// <summary>
    /// The one rule for everything that's drawn somewhere else than it is: before each tick all of it is back in its place, so a tick sees the same
    /// world whatever the pictures do. (The ticks run first in a frame, before any script puts anything back.) Whoever moves something for the
    /// picture says so here each time.
    /// </summary>
    public static class DrawnAway
    {
        static readonly List<IDrawnAway> Away = new List<IDrawnAway>();
        static readonly HashSet<IDrawnAway> In = new HashSet<IDrawnAway>();

        public static void Say(IDrawnAway who)
        {
            if (In.Add(who))
                Away.Add(who);
        }

        /// <summary>GameSession, before each tick.</summary>
        internal static void BeforeTick()
        {
            foreach (var w in Away)
                if (!(w is UnityEngine.Object o) || o != null)
                    w.PutBack();
            Away.Clear();
            In.Clear();
        }
    }
}
