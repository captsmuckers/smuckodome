using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The time a table's look adds to the table's own. A far table's client tick runs every fourth picture only (Casino.Throttle.cs):
    /// what moves by it alone goes in steps. The table says when it ticked (<see cref="Ticked"/>), the look asks every picture how long
    /// ago that was (<see cref="Since"/>) and draws its things that much further on.
    /// </summary>
    public sealed class LookClock
    {
        const float Most = 0.5f;   // (a table that stopped ticking: its things stop too)
        bool _ticked;
        float _since;

        static readonly System.Collections.Generic.Dictionary<Color, Material> _satin = new System.Collections.Generic.Dictionary<Color, Material>();

        /// <summary>Satin lacquer: for wide faces, where a hard shine would only show the lamps' glare over what stands on them.</summary>
        public static Material Satin(Color c, float smooth = 0.30f)
        {
            if (_satin.TryGetValue(c, out var m) && m != null)
                return m;
            m = SmuckoDome.Game.World.Mats.Lit(c, "satin lacquer");
            m.SetFloat("_Smoothness", smooth);
            return _satin[c] = m;
        }

        public void Ticked() => _ticked = true;

        /// <summary>Once a picture, in LateUpdate (the tables tick before it): seconds since the table's last tick.</summary>
        public float Since()
        {
            _since = _ticked ? 0f : Mathf.Min(Most, _since + Time.deltaTime);
            _ticked = false;
            return _since;
        }
    }
}
