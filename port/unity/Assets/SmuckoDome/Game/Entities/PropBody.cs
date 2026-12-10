using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A loose physics prop (scripts/entities/prop.gd), the step-3 subset: setup's physics numbers (prop.gd:109-133),
    /// the puppet switch, life countdown and net_flags (prop.gd:250-253). Damage, shatter, splat, AI, models, labels
    /// and sounds come with the modes that need them (phase 2 step 5+); the collider is a box of data "size"
    /// (default 0.5 m) until ModelHull/parts are ported.
    /// </summary>
    public sealed class PropBody : EntityBase, IProp
    {
        public override string Kind => "prop";
        public string PName { get; private set; } = "";
        public double Health { get; set; } = 1.0;
        public double Value { get; private set; }
        public bool Dead { get; private set; }
        /// <summary>prop.gd:23 radius: rough size (Build.parts_radius, build.gd:688-701), used by grab and tape.</summary>
        public double Radius { get; private set; } = 0.5;
        /// <summary>prop.gd:19 state: mode-defined status, sent in the flags' second byte.</summary>
        public int State;
        double _life = -1.0;
        double _fragility = 1.0;

        /// <summary>prop.gd:109-133 setup (physics part).</summary>
        public override void Setup(GdDict<string, object?> d)
        {
            PName = d.TryGetValue("name", out var n) && n is string s ? s : "";
            Value = GdVar.Int(d.TryGetValue("value", out var v) ? v : 0L);
            _fragility = GdVar.Float(d.TryGetValue("fragility", out var f) ? f : 1.0);
            _life = GdVar.Float(d.TryGetValue("life", out var l) ? l : -1.0);
            Rb.mass = (float)GdVar.Float(d.TryGetValue("mass", out var m) ? m : 10.0);
            double grav = GdVar.Float(d.TryGetValue("gravity", out var g) ? g : 1.0);
            Rb.useGravity = grav != 0.0;   // TUNE: Godot gravity_scale (only 0 / 1 are used by the slice)
            // Godot: linear_damp COMBINEs with the project default 0.1 (prop.gd:118; aim.gd drag_of = 0.1 + linear_damp)
            Rb.linearDamping = 0.1f + (float)GdVar.Float(d.TryGetValue("damp", out var ld) ? ld : 0.05);    // TUNE: Jolt value
            Rb.angularDamping = (float)GdVar.Float(d.TryGetValue("adamp", out var ad) ? ad : 0.4);   // TUNE: Jolt value
            if (d.TryGetValue("nograb", out var ng) && ng is bool b && b)
                Meta["nograb"] = true;
            if (d.TryGetValue("frozen", out var fz) && fz is bool frozen && frozen)
                Freeze = true;
            // "size": a number (a cube) or [x, y, z] (Godot's Vector3 size), default 0.5
            var size = new Vector3(0.5f, 0.5f, 0.5f);
            if (d.TryGetValue("size", out var sz))
            {
                if (sz is System.Collections.IList sl && sl.Count >= 3)
                    size = new Vector3((float)GdVar.Float(sl[0]), (float)GdVar.Float(sl[1]), (float)GdVar.Float(sl[2]));
                else
                    size = Vector3.one * (float)GdVar.Float(sz);
            }
            var box = gameObject.AddComponent<BoxCollider>();
            box.size = size;
            var pc = d.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3
                ? new Rgba((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2])) : new Rgba(0.6f, 0.45f, 0.3f);
            Looks.Part(transform, PrimitiveType.Cube, Vector3.zero, size, pc);
            Radius = System.Math.Max(0.2, size.magnitude * 0.5);
            // prop.gd:121-124: friction 0.7, bounce 0.05; Godot takes the lower friction of two surfaces
            float fr = (float)GdVar.Float(d.TryGetValue("friction", out var fv) ? fv : 0.7);
            box.sharedMaterial = new PhysicsMaterial("prop")
            {
                dynamicFriction = fr,
                staticFriction = fr,
                bounciness = (float)GdVar.Float(d.TryGetValue("bounce", out var bv) ? bv : 0.05),
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
        }

        public override void Step(double dt)
        {
            if (Puppet)
            {
                base.Step(dt);
                return;
            }
            if (Dead)
                return;
            LastV = Velocity;
            if (_life > 0.0)
            {
                _life -= dt;
                if (_life <= 0.0)
                {
                    Dead = true;
                    Game.Despawn(Eid);
                    return;
                }
            }
            NetFlags = (int)GdMath.Round(Health * 100.0) | (State << 8);   // prop.gd:253
        }
    }
}
