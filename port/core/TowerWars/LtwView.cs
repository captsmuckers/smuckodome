using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>A hover tooltip (line_tower_wars.gd tower_tip / pest_tip: {"title", "c", "lines", "cost", "hint"?}); Hint null =
    /// no "hint" key.</summary>
    public sealed class LtwTip
    {
        public string Title = "";
        public Rgba C;
        public List<string> Lines = new List<string>();
        public string Cost = "";
        public string? Hint;
    }

    /// <summary>The base HUD's dictionary (line_tower_wars.gd hud(): {"title", "timer", "lines", "center"}).</summary>
    public sealed class LtwHudView
    {
        public string Title = "";
        public double Timer;
        public List<string> Lines = new List<string>();
        public string Center = "";
    }

    public static partial class LtwRules
    {
        public const string Title = "LINE TOWER WARS";   // :206 title
    }
}
