using UnityEngine;

namespace SmuckoDome.Game
{
    /// <summary>
    /// The per-frame half of a mode (Godot's _process on the mode node): GameSession puts one on each mode's GameObject,
    /// and every rendered frame it calls <see cref="GameSession.Frame"/>, which runs the mode's ClientFrame on any peer
    /// with a screen (a client or the host; not a dedicated server). Ticks stay on FishNet's clock (GameSession.Tick).
    /// </summary>
    public sealed class SessionFrame : MonoBehaviour
    {
        public GameSession? Session;

        void Update() => Session?.Frame(Time.deltaTime);
    }
}
