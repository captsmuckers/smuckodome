using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A climb volume (player.gd:110 CLIMB_LAYER; games/floor_is_lava/game.gd:943 _climb_vol): a trigger box on the
    /// Unity layer <see cref="Layer"/> that is never solid, with the metas climb_n (the outward normal of a ladder or a
    /// climbing wall; zero = a rope or pipe, whose normal points away from its axis) and climb_top (the height at which
    /// you top out). <see cref="Id"/> is the build order inside the mode (the same on every peer): the predicted mover's
    /// state names the volume it is on by it (card P4-S-CLIMB-03).
    /// </summary>
    public sealed class ClimbVolume : MonoBehaviour
    {
        /// <summary>Unity layer 8 "Climb" (Godot layer 24, 1 &lt;&lt; 23).</summary>
        public const int Layer = 8;
        public int Id;
        /// <summary>meta climb_n (Godot space); zero = rope.</summary>
        public Vec3 N;
        /// <summary>meta climb_top (INF = none).</summary>
        public double Top = double.PositiveInfinity;

        /// <summary>The volume's centre (global_position, Godot space).</summary>
        public Vec3 Center => transform.position.ToGd();

        /// <summary>Make one (Godot space centre and size; the box is axis aligned).</summary>
        public static ClimbVolume Make(Transform parent, int id, Vec3 center, Vec3 size, Vec3 n, double top)
        {
            var g = new GameObject("climb" + id);
            g.layer = Layer;
            g.transform.SetParent(parent, false);
            g.transform.position = center.ToUnity();
            var bc = g.AddComponent<BoxCollider>();
            bc.size = new Vector3(size.X, size.Y, size.Z);
            bc.isTrigger = true;
            var v = g.AddComponent<ClimbVolume>();
            v.Id = id;
            v.N = n;
            v.Top = top;
            return v;
        }
    }
}
