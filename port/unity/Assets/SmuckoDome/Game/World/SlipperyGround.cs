using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>Godot meta "slippery" on a level collider (tug_of_war.gd:102 the mud): a player standing on it has
    /// almost no footing (player.gd:445-447 accel 0.8, no crisp control). SessionPhysics.Ray sets RayHit.Slippery.</summary>
    public sealed class SlipperyGround : MonoBehaviour
    {
    }
}
