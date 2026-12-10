using System.Collections;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// scripts/entities/kinematic.gd, slice subset (step 9): a body the server moves by hand (the Sprinkler Jump arm),
    /// synced by snapshots like a prop. Spawn data "parts": a list of {"shape": "cyl"|"sphere"|"box", "radius",
    /// "height", "size": [x,y,z], "offset": [x,y,z], "rot": [deg x,y,z], "color": [r,g,b(,a)], "nocol": bool} in the
    /// body's space (Godot), as Build.add_parts takes them (vectors as lists: NetWriter.Var has no Vector3).
    /// Visuals only when something draws; parts without "nocol" get colliders.
    /// TODO-L2: Build.AddParts / Build.Model for the real looks, moving-platform carry (kinematic.gd velocity).
    /// </summary>
    public sealed class KinematicBody : EntityBase
    {
        public override string Kind => "kinematic";

        public override void Setup(GdDict<string, object?> d)
        {
            Rb.isKinematic = true;
            Rb.interpolation = RigidbodyInterpolation.None;
            if (!d.TryGetValue("parts", out var pv) || !(pv is IList parts))
                return;
            bool draw = !Application.isBatchMode;
            foreach (var o in parts)
            {
                if (!(o is GdDict<string, object?> part))
                    continue;
                string shape = part.TryGetValue("shape", out var sv) && sv is string ss ? ss : "box";
                bool nocol = part.TryGetValue("nocol", out var nv) && nv is bool nb && nb;
                if (!draw && nocol)
                    continue;
                float r = (float)GdVar.Float(part.TryGetValue("radius", out var rv) ? rv : 0.5);
                float h = (float)GdVar.Float(part.TryGetValue("height", out var hv) ? hv : 1.0);
                var size = V(part, "size", new Vec3(1, 1, 1));
                var off = V(part, "offset", Vec3.Zero);
                var rot = V(part, "rot", Vec3.Zero);
                var prim = shape == "cyl" ? PrimitiveType.Cylinder : shape == "sphere" ? PrimitiveType.Sphere : PrimitiveType.Cube;
                var go = GameObject.CreatePrimitive(prim);
                go.name = "part_" + shape;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = off.ToUnity();
                // Godot euler degrees (YXZ) -> a Godot quaternion -> Unity
                var q = System.Numerics.Quaternion.CreateFromYawPitchRoll(rot.Y * Mathf.Deg2Rad, rot.X * Mathf.Deg2Rad, rot.Z * Mathf.Deg2Rad);
                go.transform.localRotation = q.ToUnity();
                go.transform.localScale = shape == "cyl" ? new Vector3(r * 2f, h * 0.5f, r * 2f)
                    : shape == "sphere" ? Vector3.one * r * 2f : new Vector3(size.X, size.Y, size.Z);
                var col = go.GetComponent<Collider>();
                if (nocol || !draw)
                    Destroy(col);
                if (!draw)
                    Destroy(go.GetComponent<Renderer>());
                else if (part.TryGetValue("color", out var cv) && cv is IList cl && cl.Count >= 3)
                    go.GetComponent<Renderer>().material.color = new Color((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2]));
            }
        }

        static Vec3 V(GdDict<string, object?> d, string k, Vec3 dflt)
        {
            if (!d.TryGetValue(k, out var v) || !(v is IList l) || l.Count < 3)
                return dflt;
            return new Vec3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]));
        }
    }
}
