using System.Numerics;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// The engine side of a Tower Wars bot: its body in the world (Godot space). The bots' brains (LtwBots, TltwBots) are
    /// Core; walking is the engine's. Unity implements this over game.players_by_peer / game.inputs.
    /// </summary>
    public interface ITwBotBody
    {
        /// <summary>line_tower_wars.gd _instant (labs): every walk arrives at once.</summary>
        bool Instant { get; }

        /// <summary>The body's global_position (game.players_by_peer.get(pid), checked with is_instance_valid), or null:
        /// no body.</summary>
        Vector3? PosOf(long pid);

        /// <summary>LTW: game.inputs[pid] = {"m": move, "r": move, "a": Vector3(move.x, 0, move.y), "b": 0}. Vector2.Zero
        /// = stand still, which the GDScript sends with "a": Vector3.FORWARD (line_tower_wars.gd:1653).</summary>
        void Steer(long pid, Vector2 move);
    }

    /// <summary>
    /// What a Team Line Tower Wars bot also reads from its body and how it presses buttons (team_line_tower_wars.gd:1874-1927).
    /// </summary>
    public interface ITltwBotBody : ITwBotBody
    {
        /// <summary>p.linear_velocity (Godot space).</summary>
        Vector3 VelocityOf(long pid);

        /// <summary>p.knocked (seconds left knocked over; &lt;= 0 = standing).</summary>
        double KnockedOf(long pid);

        /// <summary>p.facing (the aim it keeps when it stands still).</summary>
        Vector3 FacingOf(long pid);

        /// <summary>game.inputs[pid] = {"m": move, "r": move, "a": aim, "b": buttons} (1 jump, 4 slap).</summary>
        void Press(long pid, Vector2 move, Vector3 aim, int buttons);
    }
}
