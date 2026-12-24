using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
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
        /// <summary>prop.gd data: the spawn data as given (every peer; modes read their own keys, e.g. Tape Bridge's
        /// "span" / "sock", and tape's _attach_point reads "size").</summary>
        public GdDict<string, object?> Data = new GdDict<string, object?>();
        double _life = -1.0;
        double _fragility = 1.0;
        /// <summary>prop.gd:135-138 data "splat": splats on what it hits once thrown (P4-S-PROP-02, the splat half).</summary>
        bool _splat;
        bool _armed;
        bool _wasHeld;
        bool _spawnedFlying;

        /// <summary>prop.gd:109-133 setup (physics part).</summary>
        public override void Setup(GdDict<string, object?> d)
        {
            Data = d;
            if (!(Game is GameSession on) || !on.Roster.Dedicated)
                WalkDraw.For(this);   // (drawn between ticks)
            PName = d.TryGetValue("name", out var n) && n is string s ? s : "";
            Value = GdVar.Int(d.TryGetValue("value", out var v) ? v : 0L);
            _fragility = GdVar.Float(d.TryGetValue("fragility", out var f) ? f : 1.0);
            _life = GdVar.Float(d.TryGetValue("life", out var l) ? l : -1.0);
            Rb.mass = (float)GdVar.Float(d.TryGetValue("mass", out var m) ? m : 10.0);
            // RigidBody3D's default collision_mask 1 (prop.gd sets no mask): player-only barriers (Godot layer 2, Build.Barrier,
            // wall_in) don't stop props: pies, molotovs and balls fly over / through them. Per mode for now
            // (ModeBase.PropsPassBarriers): turning it on everywhere moves Bumper's bumper_stages.
            if (Game is GameSession gs && gs.Mode != null && gs.Mode.PropsPassBarriers)
                Rb.excludeLayers = 1 << PhysicsLayers.Barrier;
            double grav = GdVar.Float(d.TryGetValue("gravity", out var g) ? g : 1.0);
            Rb.useGravity = grav != 0.0;   // TUNE: Godot gravity_scale (only 0 / 1 are used by the slice)
            // Godot: linear_damp COMBINEs with the project default 0.1 (prop.gd:118; aim.gd drag_of = 0.1 + linear_damp)
            Rb.linearDamping = 0.1f + (float)GdVar.Float(d.TryGetValue("damp", out var ld) ? ld : 0.05);    // TUNE: Jolt value
            Rb.angularDamping = (float)GdVar.Float(d.TryGetValue("adamp", out var ad) ? ad : 0.4);   // TUNE: Jolt value
            _splat = d.TryGetValue("splat", out var spv) && spv is bool spb && spb;
            _spawnedFlying = d.ContainsKey("vel");
            if (d.TryGetValue("vel", out var vv) && vv is System.Collections.IList vl && vl.Count >= 3)   // prop.gd:148-149
                Velocity = new System.Numerics.Vector3((float)GdVar.Float(vl[0]), (float)GdVar.Float(vl[1]), (float)GdVar.Float(vl[2]));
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
            // prop.gd:121-124: friction 0.7, bounce 0.05; Godot takes the lower friction of two surfaces and adds the
            // bounces (capped at 1): against the level (bounce 0) that is the prop's own. Port-only data
            // "bounce_max": combine as Maximum, which gives that (the yard's basketball: Average halved its bounce and it
            // died on the rim, lab yard_hoop). Not global yet: five other mode labs are tuned on Average.
            float fr = (float)GdVar.Float(d.TryGetValue("friction", out var fv) ? fv : 0.7);
            var mat = new PhysicsMaterial("prop")
            {
                dynamicFriction = fr,
                staticFriction = fr,
                bounciness = (float)GdVar.Float(d.TryGetValue("bounce", out var bv) ? bv : 0.05),
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = d.TryGetValue("bounce_max", out var bm) && bm is bool bmb && bmb ? PhysicsMaterialCombine.Maximum : PhysicsMaterialCombine.Average,
            };
            // prop.gd lock_tilt: stays upright (a puck); continuous_cd for fast ones
            if (d.TryGetValue("lock_tilt", out var lt) && lt is bool ltb && ltb)
                Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            if (d.TryGetValue("ccd", out var cc) && cc is bool ccb && ccb)
                Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (d.TryGetValue("parts", out var pv) && pv is System.Collections.IList parts && parts.Count > 0)
            {
                Radius = BuildParts(transform, parts, mat);
                LowerCentre(d);
                Dress(d);
                if (DrawnBy != null)
                {
                    var plain = GetComponentsInChildren<Renderer>();
                    if (DrawnBy(this, d))
                        foreach (var r in plain)
                            r.enabled = false;   // (the shapes stay for their colliders)
                }
                return;
            }
            var box = gameObject.AddComponent<BoxCollider>();
            box.size = size;
            var pc = d.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3
                ? new Rgba((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2])) : new Rgba(0.6f, 0.45f, 0.3f);
            if (DrawnBy == null || !DrawnBy(this, d))
                Looks.Part(transform, PrimitiveType.Cube, Vector3.zero, size, pc);
            Radius = System.Math.Max(0.2, size.magnitude * 0.5);
            box.sharedMaterial = mat;
            if (d.TryGetValue("model", out var bmv) && bmv is string bmn && Made.ContainsKey(bmn))
                Dress(d);
        }

        /// <summary>A mode that draws its things itself (by its own spawn data); false: the plain shapes. The mode takes it back when it goes.</summary>
        public static System.Func<PropBody, GdDict<string, object?>, bool>? DrawnBy;

        /// <summary>Models put together in code, by the name data "model" asks for: drawn while no art model of that name is installed (as
        /// VehicleLook.Made). Each builds under the given root, in the body's own space; no colliders. (The yard's games: App/Yard/YardGamesLook.)</summary>
        public static readonly System.Collections.Generic.Dictionary<string, System.Action<Transform>> Made = new System.Collections.Generic.Dictionary<string, System.Action<Transform>>();

        /// <summary>Port-only data "com_y": the centre of mass this far up the body's own axis (m; negative: below its
        /// origin), set after the colliders so Unity doesn't recompute it. A low one keeps a tall glass standing when it's
        /// bumped (2026-12-20 PC take 3: a served cocktail hit the flute still on the counter and ended upside down).</summary>
        void LowerCentre(GdDict<string, object?> d)
        {
            if (d.TryGetValue("com_y", out var cy))
                Rb.centerOfMass = new Vector3(0f, (float)GdVar.Float(cy), 0f);
        }

        /// <summary>Tilt locked (prop.gd lock_tilt, at runtime): it can slide and spin about the vertical but never tip. The
        /// bar's served drinks stand locked until a player first picks one up (BarTable).</summary>
        public bool TiltLocked
        {
            get => (Rb.constraints & (RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ)) != 0;
            set
            {
                var c = Rb.constraints & ~(RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ);
                Rb.constraints = value ? c | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ : c;
            }
        }

        /// <summary>Port-only data "model": an art model (World/Models: Assets/ThirdParty, git-ignored) drawn in place of the
        /// parts' shapes, fitted into their bounds (bottom-centre on their bottom). Physics stays the parts'; without the
        /// model, or where nothing draws, the parts draw as before.</summary>
        void Dress(GdDict<string, object?> d)
        {
            if (!(d.TryGetValue("model", out var mv) && mv is string mn) || !SmuckoDome.Game.World.Build.Draws)
                return;
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return;
            if (Made.TryGetValue(mn, out var made) && SmuckoDome.Game.World.Models.Load(mn) == null)
            {
                var root = new GameObject(mn.Substring(mn.LastIndexOf('/') + 1)).transform;
                root.SetParent(transform, false);
                made(root);
                foreach (var r in rs)
                    r.enabled = false;
                return;
            }
            var pos = transform.position;
            var rot = transform.rotation;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            // "model_stretch": the model fills the parts' bounds exactly (cover whose silhouette must stay the colliders': Paintball's
            // hedges), turned 90 degrees when that lines its long side up with theirs; else fitted by height
            bool stretch = d.TryGetValue("model_stretch", out var sv) && sv is bool sb && sb;
            var turn = Quaternion.identity;
            var fit = new Vector3(0f, b.size.y, 0f);
            // ("model_h": the model's own height, standing on the parts' bottom)
            if (!stretch && d.TryGetValue("model_h", out var mhv))
            {
                fit = new Vector3(0f, (float)GdVar.Float(mhv), 0f);
                b.center = new Vector3(0f, b.center.y, 0f);   // (on the body's own axis: a mug's handle isn't its middle)
            }
            if (stretch)
            {
                var ms = SmuckoDome.Game.World.Models.SizeOf(mn);
                bool t90 = ms != Vector3.zero && (ms.x >= ms.z) != (b.size.x >= b.size.z);
                turn = t90 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                fit = t90 ? new Vector3(b.size.z, b.size.y, b.size.x) : b.size;
            }
            var m = SmuckoDome.Game.World.Models.Place(transform, mn, new Vector3(b.center.x, b.min.y, b.center.z), turn, fit, stretch);
            transform.SetPositionAndRotation(pos, rot);
            if (m == null)
                return;
            SmuckoDome.Game.World.DrinkFill.Into(m, mn, d.TryGetValue("fill", out var fv) ? fv as string : null);   // (a drink served in an empty glass)
            foreach (var r in rs)
                r.enabled = false;
        }

        static Mesh? _cylMesh;

        /// <summary>Build.add_parts for a prop (build.gd): {"shape": "cyl"|"box", "radius", "height", "size", "offset",
        /// "color", "nocol"} in the body's space (Godot; vectors as lists). Cylinders collide as a convex hull of
        /// Unity's cylinder mesh (Godot: CylinderShape3D). Returns parts_radius (build.gd:688-701).</summary>
        public static double BuildParts(Transform transform, System.Collections.IList parts, PhysicsMaterial mat)
        {
            double rad = 0.2;
            foreach (var o in parts)
            {
                if (!(o is GdDict<string, object?> part))
                    continue;
                string shape = part.TryGetValue("shape", out var sv) && sv is string ss ? ss : "box";
                bool nocol = part.TryGetValue("nocol", out var nv) && nv is bool nb && nb;
                float r = (float)GdVar.Float(part.TryGetValue("radius", out var rv) ? rv : 0.5);
                float h = (float)GdVar.Float(part.TryGetValue("height", out var hv) ? hv : 1.0);
                var size = Vec(part, "size", Vector3.one);
                var off = Vec(part, "offset", Vector3.zero);
                var offU = new System.Numerics.Vector3(off.x, off.y, off.z).ToUnity();
                var col = part.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3
                    ? new Rgba((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2])) : new Rgba(0.6f, 0.45f, 0.3f);
                bool cyl = shape == "cyl", sph = shape == "sphere";
                var scale = cyl ? new Vector3(r * 2f, h, r * 2f) : size;
                var rot = Vec(part, "rot", Vector3.zero);
                var rotU = GdSpace.EulerDegToUnity(new System.Numerics.Vector3(rot.x, rot.y, rot.z));
                var look = Looks.Part(transform, cyl ? PrimitiveType.Cylinder : sph ? PrimitiveType.Sphere : PrimitiveType.Cube, offU,
                    cyl ? new Vector3(r * 2f, h * 0.5f, r * 2f) : sph ? Vector3.one * r * 2f : size, col);
                if (look != null)
                    look.transform.localRotation = rotU;
                rad = System.Math.Max(rad, off.magnitude + (cyl ? System.Math.Sqrt(r * r + h * h * 0.25) : sph ? r : size.magnitude * 0.5));
                if (nocol)
                    continue;
                var holder = new GameObject("col_" + shape);
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = offU;
                holder.transform.localRotation = rotU;
                if (sph)
                {
                    var sc = holder.AddComponent<SphereCollider>();
                    sc.radius = r;
                    sc.sharedMaterial = mat;
                }
                else if (cyl)
                {
                    if (_cylMesh == null)
                    {
                        var tmp = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
                        _cylMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                        Destroy(tmp);
                    }
                    holder.transform.localScale = new Vector3(r * 2f, h * 0.5f, r * 2f);   // (the mesh is 2 m tall, 1 m across)
                    var mc = holder.AddComponent<MeshCollider>();
                    mc.sharedMesh = _cylMesh;
                    mc.convex = true;
                    mc.sharedMaterial = mat;
                }
                else
                {
                    var bc = holder.AddComponent<BoxCollider>();
                    bc.size = scale;
                    bc.sharedMaterial = mat;
                }
            }
            return rad;
        }

        static Vector3 Vec(GdDict<string, object?> d, string k, Vector3 dflt)
        {
            if (!d.TryGetValue(k, out var v) || !(v is System.Collections.IList l) || l.Count < 3)
                return dflt;
            return new Vector3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]));
        }

        /// <summary>prop.gd:258-273 _on_splat: a thrown splat prop hitting anything at 3 m/s or more knocks a player
        /// (impulse + knock 0.7), tells the mode (OnSplat; body null = level geometry) and despawns.</summary>
        /// <summary>body_entered with contact_monitor on (a mode's own contact handler, e.g. neighbor_siege.gd _ammo_contact):
        /// the other body's entity, or null for level geometry. Raised before the splat handling.</summary>
        public event Action<PropBody, EntityBase?>? Contact;

        void OnCollisionEnter(Collision c)
        {
            if (Contact != null && !Dead)
                Contact(this, c.collider != null ? c.collider.GetComponentInParent<EntityBase>() : null);
            if (!_splat || Puppet || Dead || !_armed)
                return;
            var v = LastV;
            if (v.Length() < 3f)
                return;
            var body = c.collider != null ? c.collider.GetComponentInParent<EntityBase>() : null;
            if (body is PlayerBody pb && pb.Vehicle == null)
            {
                pb.ApplyCentralImpulse((System.Numerics.Vector3.Normalize(v) * 3f + new System.Numerics.Vector3(0, 1.5f, 0)) * pb.Mass);
                pb.Knock(0.7);
            }
            else if (body is VehicleBody vb)   // prop.gd:268-269: a vehicle (a yoga ball) is shoved too
                vb.ApplyCentralImpulse(System.Numerics.Vector3.Normalize(v) * 2.5f * vb.Mass);
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnSplat(this, body!);
            Dead = true;
            Game.Fx("splat", Position, 0.8);
            Game.Despawn(Eid);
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
            if (_splat)
            {
                // prop.gd:227-233: splat only after being thrown (held, then let go) or when spawned already flying.
                if (Meta.TryGetValue("grabbers", out var gv) && GdVar.Int(gv) > 0)
                {
                    _armed = false;
                    _wasHeld = true;
                }
                else if (_wasHeld || _spawnedFlying)
                    _armed = true;
            }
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
