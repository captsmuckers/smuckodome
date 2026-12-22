using SmuckoDome.Game.Space;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// NEON CITY's pictures (2026-12-21, the owner: no more words on the buildings): the sign kit's (Game/World/Signs/SignKit.cs), built
    /// into the fronts (.City), over the casino's door and on the arcade machine.
    /// </summary>
    public sealed partial class NeonView
    {
        SignKit? _kit;
        static readonly string[] Pictures = { "flame", "eye", "cherries", "crown", "heart", "cat", "tooth", "moon", "fish", "pizza", "shades", "tiki", "rocket", "bottle", "mic", "pin", "skull", "dice", "bowl", "note", "bat", "bubbles", "bolt" };

        static Vector3 Dir(Vec2 v) => new Vector3(v.X, 0f, -v.Y);
    }
}
