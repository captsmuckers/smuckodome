using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// The minimap's picture (ltw_hud.gd MiniMap; line_tower_wars.gd / team_line_tower_wars.gd _map_data): the world
    /// bounds (x, z, w, h), rectangles (fill, optional border), the towers (centre, colour, size), dots (centre, colour,
    /// radius px), and you. World x / z in Godot metres as 32-bit floats (Rect2 / Vector2).
    /// </summary>
    public sealed class TwMap
    {
        public float X, Z, W, H;
        public readonly List<(float X, float Z, float W, float H, Rgba Fill, Rgba? Border)> Rects = new List<(float, float, float, float, Rgba, Rgba?)>();
        public readonly List<(float X, float Z, Rgba C, double S)> Towers = new List<(float, float, Rgba, double)>();
        public readonly List<(float X, float Z, Rgba C, double R)> Dots = new List<(float, float, Rgba, double)>();
        public (float X, float Z)? Me;

        /// <summary>MiniMap._draw's fit: the scale and offset that put the bounds in a w x h box (centred).</summary>
        public (float S, float Ox, float Oy) Fit(float w, float h)
        {
            float s = System.Math.Min(w / W, h / H);
            return (s, (w - W * s) * 0.5f - X * s, (h - H * s) * 0.5f - Z * s);
        }
    }
}
