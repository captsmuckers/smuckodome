using System;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-18 (placeholder look until the art pass): games/floor_is_lava/decor.gd draws every procgen record's
    /// models; here a generated floor's "decor" op becomes one coloured box per dressing record ("prop": its w x h x d at
    /// x, y, z) and per model part of a "blk" record, never a collider (the colliders came from LavaBuild's ops, so
    /// built_hash and the physics are the same with or without looks). "room" (walls' paint, lamps) and "dress"
    /// (classic floors' clutter) draw nothing yet. Only when something draws (not a dedicated server, not -batchmode).
    /// </summary>
    public static class LavaDecor
    {
        public static int Drawn;

        public static Rgba ModelColor(string name)
        {
            uint h = 2166136261;
            foreach (char c in name)
                h = (h ^ c) * 16777619;
            double hue = (h % 360) / 360.0;
            return Rgba.FromHsv(hue, 0.35, 0.75);
        }

        public static void Op(Transform floorNode, LavaBuild b, LavaOp o)
        {
            if (!Build.Draws || o.Kind != "decor" || b.Layout == null || o.K < 0 || o.K >= b.Layout.Floors.Count)
                return;
            double bas = LavaBuild.B(o.K);
            foreach (var r in b.Layout.Floors[o.K].Recs)
            {
                if (r.F == "prop" && r.W.HasValue && r.H.HasValue && r.D.HasValue)
                {
                    float w = (float)r.W.Value, h = (float)r.H.Value, d = (float)r.D.Value;
                    double y = bas + (r.Y ?? 0.0);
                    Build.Box(floorNode, new Vec3(Math.Max(w, 0.05f), Math.Max(h, 0.05f), Math.Max(d, 0.05f)), new Vec3((float)r.X, (float)(y + h * 0.5), (float)r.Z),
                        r.Col ?? ModelColor(r.M ?? "prop"), new Vec3(0, (float)(r.Yaw ?? 0.0), 0), false);
                    Drawn++;
                }
                if (r.Parts == null)
                    continue;
                foreach (var p in r.Parts)
                {
                    if (p.W <= 0.0 || p.H <= 0.0 || p.D <= 0.0)
                        continue;
                    Build.Box(floorNode, new Vec3((float)p.W, (float)p.H, (float)p.D), new Vec3((float)p.X, (float)(bas + p.Y + p.H * 0.5), (float)p.Z),
                        p.Tint ?? ModelColor(p.M), new Vec3(0, (float)p.Yaw, 0), false);
                    Drawn++;
                }
            }
        }
    }
}
