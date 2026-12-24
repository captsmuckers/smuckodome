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

        // kinematic.gd:13-15, :61-65 _tint: bit 0 of net_flags tints every drawn part towards yellow.
        readonly System.Collections.Generic.List<(Renderer R, Color Base)> _meshes = new System.Collections.Generic.List<(Renderer, Color)>();
        float _shown;   // (how far the tint is on)
        SmuckoDome.Game.World.CalmLamp _calm;   // (Reduce flashing: it fades over half a second, and a bit that blinks is one steady tint)
        /// <summary>What it was spawned with (a mode's own looks read more than "parts" from it).</summary>
        public GdDict<string, object?> Data { get; private set; } = new GdDict<string, object?>();

        public override void Step(double dt)
        {
            base.Step(dt);
            Tint((float)dt);
        }

        /// <summary>kinematic.gd:61-65 _tint (drawing peers only; runs every tick, cheap when unchanged).</summary>
        public void Tint(float dt = 1f)
        {
            if (_meshes.Count == 0)
                return;
            float soft = _calm.Step((NetFlags & 1) != 0, dt), f = SmuckoDome.Game.Feel.Flashing.Reduced ? soft : NetFlags & 1;
            if (f == _shown)
                return;
            _shown = f;
            foreach (var (r, c) in _meshes)
                if (r != null)
                    r.material.color = Color.Lerp(c, new Color(1.0f, 0.85f, 0.2f), 0.65f * _shown);
        }

        public override void Setup(GdDict<string, object?> d)
        {
            Data = d;
            Rb.isKinematic = true;
            if (!(Game is GameSession on) || !on.Roster.Dedicated)
                WalkDraw.For(this);   // (drawn between ticks)
            Rb.interpolation = RigidbodyInterpolation.None;
            if (!d.TryGetValue("parts", out var pv) || !(pv is IList parts))
                return;
            // kinematic.gd setup: an optional physics material ("friction", "bounce"; Godot's defaults 1.0 / 0.0)
            PhysicsMaterial? mat = null;
            if (d.ContainsKey("friction") || d.ContainsKey("bounce"))
            {
                float fr = (float)GdVar.Float(d.TryGetValue("friction", out var fv) ? fv : 1.0);
                mat = new PhysicsMaterial("kinematic")
                {
                    dynamicFriction = fr, staticFriction = fr,
                    bounciness = (float)GdVar.Float(d.TryGetValue("bounce", out var bv) ? bv : 0.0),
                    frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average,
                };
            }
            Material = mat;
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
                var go = SmuckoDome.Game.World.Mats.Prim(prim);
                go.name = "part_" + shape;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = off.ToUnity();
                // Godot euler degrees (YXZ) -> a Godot quaternion -> Unity
                var q = System.Numerics.Quaternion.CreateFromYawPitchRoll(rot.Y * Mathf.Deg2Rad, rot.X * Mathf.Deg2Rad, rot.Z * Mathf.Deg2Rad);
                go.transform.localRotation = q.ToUnity();
                go.transform.localScale = shape == "cyl" ? new Vector3(r * 2f, h * 0.5f, r * 2f)
                    : shape == "sphere" ? Vector3.one * r * 2f : new Vector3(size.X, size.Y, size.Z);
                var col = go.GetComponent<Collider>();
                if (nocol)   // (solid parts keep their collider on a headless server too)
                    DestroyImmediate(col);   // (now: a nocol part never collides, not even this frame)
                else
                {
                    if (shape == "cyl")   // (Unity's cylinder primitive collides as a capsule: Godot's is a flat cylinder)
                    {
                        DestroyImmediate(col);
                        var mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                        mc.convex = true;
                        col = mc;
                    }
                    if (mat != null)
                        col.sharedMaterial = mat;
                }
                if (draw && !nocol)
                {
                    // (what's drawn of a solid part is a thing of its own: it's moved between ticks, the solid part isn't: WalkDraw)
                    var look = new GameObject("look_" + shape);
                    look.transform.SetParent(transform, false);
                    look.transform.SetLocalPositionAndRotation(go.transform.localPosition, go.transform.localRotation);
                    look.transform.localScale = go.transform.localScale;
                    look.AddComponent<MeshFilter>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                    look.AddComponent<MeshRenderer>().sharedMaterial = go.GetComponent<Renderer>().sharedMaterial;
                    DestroyImmediate(go.GetComponent<Renderer>());
                    go = look;
                }
                if (!draw)
                    Destroy(go.GetComponent<Renderer>());
                else if (part.TryGetValue("color", out var cv) && cv is IList cl && cl.Count >= 3)
                {
                    var rr = go.GetComponent<Renderer>();
                    rr.material.color = new Color((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2]));
                    _meshes.Add((rr, rr.material.color));
                }
            }
        }

        /// <summary>The physics material of the solid parts (null = Unity's default); a mode may change its bounce.</summary>
        public PhysicsMaterial? Material { get; private set; }

        /// <summary>kinematic.gd set_slippery (elevator grease): players standing on it lose their footing, as on level
        /// geometry with World.SlipperyGround (SessionPhysics' RayHit.Slippery).</summary>
        public bool Slippery;

        /// <summary>Server: move to a pose through the physics step (MovePosition / MoveRotation), so bodies resting on it
        /// are carried and pushed instead of being tunnelled through (a teleport: Position / Rotation).</summary>
        public void MoveTo(Vec3 pos, System.Numerics.Quaternion rot)
        {
            Rb.MovePosition(pos.ToUnity());
            Rb.MoveRotation(rot.ToUnity());
        }

        static Vec3 V(GdDict<string, object?> d, string k, Vec3 dflt)
        {
            if (!d.TryGetValue(k, out var v) || !(v is IList l) || l.Count < 3)
                return dflt;
            return new Vec3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]));
        }
    }
}
