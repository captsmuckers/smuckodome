using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Kart ground pass (2026-12-20): the kit tracks' ground surface (set in a view's Define; "" = the flat colour as
    /// before) and where their dressing may go (TrackView.Ground.cs).</summary>
    public abstract partial class KitView
    {
        /// <summary>The surface the ground boxes take (<c>surface/&lt;name&gt;</c>), its tile in metres, a tint over it.</summary>
        protected string GroundSurface = "";
        protected float GroundTile = 5f;
        protected Color? GroundTint;
        /// <summary>Or a material made in code (laid with <see cref="TrackView.Lay"/>).</summary>
        protected Material? GroundMaterial;

        /// <summary>Left out of <see cref="KitView.BuildGround"/>'s slabs: the view makes its own ground there (Ghoul Manor's open
        /// grave). Fill it before BuildGround.</summary>
        protected readonly System.Collections.Generic.List<SmuckoDome.Core.Gd.Rect2> GroundCuts = new System.Collections.Generic.List<SmuckoDome.Core.Gd.Rect2>();

        /// <summary>A themed lamp post model name (<see cref="KitView.Lamp"/> draws it over its pole); "" = the pole.</summary>
        protected virtual string LampKit => "";

        /// <summary>Stop drawing a piece (its collider, if any, stays).</summary>
        protected static void Hide(GameObject? g)
        {
            if (g != null)
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                    r.enabled = false;
        }

        /// <summary>May a visual piece of radius rad stand at p? Past the road's runoff (CLEAR) by rad, off every solid piece
        /// and the water, the no-scenery areas, the gate and the grandstands.</summary>
        protected bool DressOk(Vec2 p, double rad)
        {
            if (RoadDist(p) < W * 0.5 + Clear + rad || ShortcutDist(p) < 3.0 + rad || K.IsWater(p))
                return false;
            foreach (var r in Water)
                if (r.Grow((float)(rad + 1.0)).HasPoint(p))
                    return false;
            foreach (var q in _solid)
                if (Vec2.Distance(p, q.P) < q.R + rad + 0.3)
                    return false;
            return DressOk(p);
        }

        /// <summary>May visual dressing go at p? Off everything solid placed so far (by its radius plus half a metre), out of
        /// the no-scenery areas, the gate posts and the grandstands.</summary>
        protected bool DressOk(Vec2 p)
        {
            foreach (var r in NoScenery)
                if (r.HasPoint(p))
                    return false;
            if (System.Math.Abs(p.X) < W * 0.5 + 4.0 && p.Y > -3.0f && p.Y < 3.0f)
                return false;   // (the gate's posts)
            if (System.Math.Abs(p.X) > W * 0.5 + 8.0 && System.Math.Abs(p.X) < W * 0.5 + 23.0 && p.Y > 10.0f && p.Y < 38.0f)
                return false;   // (the grandstands)
            foreach (var q in _solid)
                if (Vec2.Distance(p, q.P) < q.R + 0.5)
                    return false;
            return true;
        }
    }
}
