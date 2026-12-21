using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>Placeholder looks for a human client (TODO-L2: the real models, outfits, KO pose, hands). Nothing is
    /// drawn headless or in -batchmode.</summary>
    public static class Looks
    {
        public static bool Draws => !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        public static GameObject? Part(Transform parent, PrimitiveType shape, Vector3 localPos, Vector3 scale, Rgba col)
        {
            if (!Draws)
                return null;
            var g = SmuckoDome.Game.World.Mats.Prim(shape);
            Object.DestroyImmediate(g.GetComponent<Collider>());   // (now: a visual part never collides, not even this frame)
            g.name = "look_" + shape;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = SmuckoDome.Game.World.Mats.Shared(new Color(col.R, col.G, col.B, 1f));
            return g;
        }

        /// <summary>Is this child of a player's body its look (Godot player._visual): a placeholder part ("look_...") or the
        /// character model (CharacterRig's "character_..." holder, with the worn items on it)? Modes that hide the body
        /// (a disguise, a giant's pilot) switch these off.</summary>
        public static bool IsBodyLook(Transform ch)
            => ch.name.StartsWith("look_", System.StringComparison.Ordinal) || ch.name.StartsWith("character_", System.StringComparison.Ordinal);

        /// <summary>A player: a capsule in its colour and a dark nose on the face (Godot -Z = Unity +Z).</summary>
        public static void Player(Transform t, Rgba col, double bodyH)
        {
            Part(t, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.76f, (float)bodyH * 0.5f, 0.76f), col);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.45f, 0.36f), new Vector3(0.3f, 0.12f, 0.12f), new Rgba(0.1f, 0.1f, 0.12f));
        }
    }
}
