using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// P4-S-CLIMB-04, the pose maths of scripts/entities/climb_pose.gd with no engine in it: where each hand and foot goes
    /// while climbing a wall (ladders, holds, pipes: hand over hand, the opposite foot stepping with the reaching hand),
    /// a rope (hand over hand on its axis, legs wrapped round it) or mantling a ledge (hands planted on the top, the body
    /// rising past them, the left knee up onto it), the stroke cycle run off how far the drawn body moved (no sliding
    /// hands), the switch blend, the body spins (hip sway, chest in, look up), and two-bone IK. Skeleton space of the
    /// Kenney character rig (+x its left, +y up from the feet, +z forward), in its units (<see cref="Su"/> metres each:
    /// the rig is fitted to the 1.7 m body). The rig's numbers are what Godot read from character-female-a.glb's rest pose.
    /// </summary>
    public sealed class ClimbPoseSolver
    {
        public const int None = 0, Wall = 1, Rope = 2, Mantle = 3;
        public const double BlendT = 0.15, Stroke = 0.95, FootStroke = 0.6, Slip = 1.5;
        /// <summary>The rig's rest (climb_pose.gd _setup _dims; Godot 4 on character-female-a.glb).</summary>
        public const double Sh = 2.35888266563416, Hip = 1.30068457126617, Arm = 0.998003095388412, Leg = 1.13498622179031,
            Ax = 0.335763067007065, Lx = 0.201770350337029, Ankle = 0.193204760551453, UpperArm = 0.470774918794632, UpperLeg = 0.526174247264862;
        /// <summary>Metres per skeleton unit: Models.place fits the 3.7647-unit model to BODY_H 1.7.</summary>
        public const double Su = 1.7 / 3.764686;

        public int Kind;
        public double Phase, T, Speed, VyEst, Sw = 1.0, Influence;
        public double WallD = 0.42;
        public Vec3 N, RopePt, Edge, Fwd = new Vec3(0, 0, -1);
        public double LedgeY;
        public Vec3[] Hands = { Vec3.Zero, Vec3.Zero };
        public Vec3[] Prev = new Vec3[0];
        Vec3[] _snap = new Vec3[0];

        public void SetKind(int k)
        {
            if (k == Kind)
                return;
            if (Kind != None && Prev.Length == 4)
            {
                _snap = (Vec3[])Prev.Clone();
                Sw = 0.0;
            }
            Kind = k;
        }

        static double SmoothStep(double a, double b, double x)
        {
            if (a == b) return x < a ? 0.0 : 1.0;
            double t = GdMath.Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);

        /// <summary>climb_pose.gd:261-268 _stroke: (height 0..1 of the stroke, lift 0..1 off the wall).</summary>
        public static (double H, double Lift) StrokeAt(double ph)
        {
            double q = ph - Math.Floor(ph);
            if (q < 0.5)
                return (1.0 - q * 2.0, 0.0);
            double u = (q - 0.5) * 2.0;
            return (SmoothStep(0.0, 1.0, u), Math.Sin(u * Math.PI));
        }

        /// <summary>climb_pose.gd:271-287 _wall_targets: [left hand, right hand, left foot, right foot].</summary>
        public Vec3[] WallTargets()
        {
            double wz = WallD / Su;
            double hz = GdMath.Clamp(wz - 0.1, 0.35, 1.2), fz = GdMath.Clamp(wz - 0.3, 0.2, 1.0);
            double idle = Math.Sin(T * 2.0) * 0.025 * (1.0 - GdMath.Clamp(Speed, 0.0, 1.0));
            var o = new Vec3[4];
            int k = 0;
            foreach (double s in new[] { 1.0, -1.0 })
            {
                var a = StrokeAt(Phase + (s > 0.0 ? 0.0 : 0.5));
                double y = GdMath.Lerp(Sh - 0.12, Sh + Stroke - 0.12, a.H) + idle * s;
                o[k++] = V(s * (0.48 + 0.3 * a.H + 0.08 * a.Lift), y, hz - 0.28 * a.Lift);
            }
            foreach (double s in new[] { 1.0, -1.0 })
            {
                var a = StrokeAt(Phase + (s > 0.0 ? 0.5 : 0.0));
                double y = GdMath.Lerp(Hip - Leg * 0.93, Hip - Leg * 0.93 + FootStroke, a.H);
                o[k++] = V(s * (0.38 + 0.06 * a.Lift), y + 0.12 * a.Lift, fz - 0.3 * a.Lift);
            }
            return o;
        }

        /// <summary>climb_pose.gd:290-309 _rope_targets (r: the rope's axis at your height, skeleton space).</summary>
        public Vec3[] RopeTargets(Vec3 r)
        {
            double rx = GdMath.Clamp(r.X, -0.3, 0.3), rz = GdMath.Clamp(r.Z, 0.3, 1.0);
            double still = 1.0 - GdMath.Clamp(Speed, 0.0, 1.0);
            double swing = Math.Sin(T * 2.3) * 0.14 * still;
            var o = new Vec3[4];
            int k = 0;
            foreach (double s in new[] { 1.0, -1.0 })
            {
                var a = StrokeAt(Phase + (s > 0.0 ? 0.0 : 0.5));
                double y = GdMath.Lerp(Sh - 0.15, Sh + Stroke - 0.15, a.H);
                o[k++] = V(rx + s * 0.05, y, rz - 0.06 - 0.2 * a.Lift);
            }
            double kk = 0.5 + 0.5 * Math.Sin(Phase * Math.PI * 2.0 * 2.0);
            foreach (double s in new[] { 1.0, -1.0 })
            {
                double y = GdMath.Lerp(Hip - Leg * 0.95, Hip - Leg * 0.55, kk);
                o[k++] = V(rx - s * 0.04, y, rz - 0.12 - 0.04 * s + swing);
            }
            return o;
        }

        /// <summary>climb_pose.gd:312-341 _mantle_targets (toSkel: world -&gt; skeleton space; pos: the drawn body).</summary>
        public Vec3[] MantleTargets(Func<Vec3, Vec3> toSkel, Vec3 pos)
        {
            var o = new Vec3[4];
            double feet = pos.Y - 0.85;
            double rise = LedgeY - feet;
            double past = Vec3.Dot(new Vec3(pos.X, 0, pos.Z) - new Vec3(Edge.X, 0, Edge.Z), Fwd);
            double letGo = SmoothStep(0.0, 0.45, past);
            for (int i = 0; i < 2; i++)
            {
                double s = i == 0 ? 1.0 : -1.0;
                var h = toSkel(Hands[i]);
                var down = V(s * (Ax + 0.12), Sh - 0.95, 0.05);
                o[i] = Vec3.Lerp(h, down, (float)letGo);
            }
            double knee = SmoothStep(1.15, 0.55, rise);
            double stand = SmoothStep(0.2, -0.05, rise) * SmoothStep(-0.1, 0.35, past);
            double kick = Math.Sin(T * (SmuckoDome.Game.Feel.Flashing.Reduced ? 5.0 : 15.0));
            var right = Vec3.Normalize(Vec3.Cross(Fwd, Vec3.UnitY));
            var topL = toSkel(Edge + Fwd * 0.12f + right * -0.12f + Vec3.UnitY * 0.1f);
            for (int i = 0; i < 2; i++)
            {
                double s = i == 0 ? 1.0 : -1.0;
                var hang = V(s * Lx, Hip - Leg * 0.9 + 0.06 * kick * s, 0.12 + 0.18 * kick * s);
                var f = i == 0 ? Vec3.Lerp(hang, topL, (float)knee) : Vec3.Lerp(hang, V(-Lx, Hip - Leg * 0.85, -0.15), (float)knee);
                f = Vec3.Lerp(f, V(s * Lx, Ankle, 0.03), (float)stand);
                o[2 + i] = f;
            }
            return o;
        }

        /// <summary>
        /// climb_pose.gd:182-258 _process_modification's maths for one frame: the cycle from the drawn body's travel,
        /// then the targets (blended from the last kind's over BLEND_T) and the body spins (hip sway, chest, neck: radians).
        /// want: climbing or mantling now.
        /// </summary>
        public (Vec3[] Targets, double Sway, double Chest, double Neck)? Frame(double dt, bool want, Vec3 pos, Func<Vec3, Vec3> toSkel, ref Vec3? last)
        {
            Influence = GdMath.MoveToward(Influence, want ? 1.0 : 0.0, dt / BlendT);
            if (Influence <= 0.0 && !want)
            {
                last = null;
                return null;
            }
            if (Kind == None)
                return null;
            T += dt;
            Sw = Math.Min(Sw + dt / BlendT, 1.0);
            var lp = last ?? pos;
            double dy = pos.Y - lp.Y;
            double side = new System.Numerics.Vector2(pos.X - lp.X, pos.Z - lp.Z).Length();
            last = pos;
            if (Math.Abs(dy) > 1.0 || side > 1.0)
            {
                dy = 0.0;   // (a teleport)
                side = 0.0;
            }
            if (dt > 0.0)
            {
                VyEst = GdMath.Lerp(VyEst, dy / dt, 0.35);
                Speed = GdMath.Lerp(Speed, (Math.Abs(dy) + side) / dt, 0.25);
            }
            double travel = dy + (Kind == Wall ? side : 0.0) * (dy >= 0.0 ? 1.0 : -1.0);
            if (Kind == Wall || Kind == Rope)
            {
                Phase += travel / (2.0 * Stroke * Su * Slip);
                if (Speed < 0.3)   // hanging still: settle with both hands on (phase 0 or 0.5)
                    Phase = GdMath.MoveToward(Phase, Math.Round(Phase * 2.0, MidpointRounding.AwayFromZero) * 0.5, dt * 0.8);
            }
            var tg = Kind == Wall ? WallTargets() : Kind == Rope ? RopeTargets(toSkel(new Vec3(RopePt.X, pos.Y, RopePt.Z))) : MantleTargets(toSkel, pos);
            if (Sw < 1.0 && _snap.Length == 4)
            {
                double w = SmoothStep(0.0, 1.0, Sw);
                for (int i = 0; i < 4; i++)
                    tg[i] = Vec3.Lerp(_snap[i], tg[i], (float)w);
            }
            Prev = (Vec3[])tg.Clone();
            double p = Phase * Math.PI * 2.0;
            if (Kind == Wall || Kind == Rope)
                return (tg, Math.Sin(p) * 0.09 * GdMath.Clamp(Speed, 0.0, 1.0) + Math.Sin(T * 1.7) * 0.04, 0.12, -0.45);
            double over = SmoothStep(1.2, 0.6, LedgeY - (pos.Y - 0.85));
            return (tg, 0.0, GdMath.Lerp(-0.3, 0.3, over), GdMath.Lerp(-0.4, 0.0, over));
        }

        /// <summary>climb_pose.gd:262-264 the poles (elbows / knees bend toward): wall, rope, mantle.</summary>
        public Vec3 Pole(int limb)
        {
            bool left = limb % 2 == 0;
            if (limb < 2)
                return Kind == Rope ? V(left ? 1.0 : -1.0, -0.2, -0.2) : Kind == Mantle ? V(left ? 0.6 : -0.6, 0.2, -1.0) : V(left ? 1.0 : -1.0, -0.8, -0.4);
            return Kind == Rope || Kind == Mantle ? V(left ? 0.35 : -0.35, 0.2, 1.0) : V(left ? 1.0 : -1.0, 0.1, 0.5);
        }

        /// <summary>climb_pose.gd:344-370 _ik, the maths: the joint and end for a two-bone chain from a (lengths l1, l2)
        /// reaching for target, bending toward pole.</summary>
        public static (Vec3 Joint, Vec3 End) Ik(Vec3 a, double l1, double l2, Vec3 target, Vec3 pole)
        {
            var to = target - a;
            double d = GdMath.Clamp(to.Length(), Math.Abs(l1 - l2) + 0.02, (l1 + l2) * 0.995);
            var u = to.Length() > 0.0001f ? Vec3.Normalize(to) : new Vec3(0, -1, 0);
            double ca = GdMath.Clamp((l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d), -1.0, 1.0);
            double sa = Math.Sqrt(1.0 - ca * ca);
            var v = pole - u * Vec3.Dot(pole, u);
            if (v.Length() < 0.0001f)
                v = Vec3.Cross(u, Math.Abs(u.X) < 0.9f ? Vec3.UnitX : Vec3.UnitY);
            v = Vec3.Normalize(v);
            return (a + (u * (float)ca + v * (float)sa) * (float)l1, a + u * (float)d);
        }

        /// <summary>World (Godot) -&gt; skeleton space: the rig sits at the feet turned 180 degrees (Models.place), so its +z is
        /// the body's forward (-Z) and its +x the body's left.</summary>
        public static Vec3 ToSkel(Vec3 w, Vec3 feet, System.Numerics.Quaternion rot)
        {
            var l = Vec3.Transform(w - feet, System.Numerics.Quaternion.Inverse(rot));
            return new Vec3(-l.X, l.Y, -l.Z) / (float)Su;
        }

        public static Vec3 FromSkel(Vec3 s, Vec3 feet, System.Numerics.Quaternion rot)
            => feet + Vec3.Transform(new Vec3(-s.X, s.Y, -s.Z) * (float)Su, rot);

        public static readonly Vec3[] Roots = { V(Ax, Sh, 0), V(-Ax, Sh, 0), V(Lx, Hip, 0), V(-Lx, Hip, 0) };
        public static double L1(int limb) => limb < 2 ? UpperArm : UpperLeg;
        public static double L2(int limb) => limb < 2 ? Arm - UpperArm : Leg - UpperLeg;
    }

    /// <summary>
    /// P4-S-CLIMB-04 on a body: climb_pose.gd's tick (what you're on, from the static level: the climb volume under you,
    /// the wall's distance, a mantle's ledge from two rays) and the per-frame pose, after the animation (LateUpdate). With
    /// the character rig (rig part c) the targets go onto its real bones (<see cref="RigIk"/>: two-bone IK, the body spins,
    /// the feet; skeleton space through the rig's own transform, its build included) and the placeholder limbs are gone;
    /// with no rig (nothing draws: labs, a dedicated server) the same maths runs on the rest skeleton's numbers so the
    /// labs can read <see cref="Ends"/>, and four placeholder limbs show only if something draws. Every peer works it out
    /// from what it has (the body's climb / mantle flags, the drawn body, the level).
    /// </summary>
    public sealed class ClimbPose : MonoBehaviour
    {
        public PlayerBody Body = null!;
        public readonly ClimbPoseSolver S = new ClimbPoseSolver();
        public bool Want;
        bool _was;
        Vec3? _last;
        readonly Transform?[,] _seg = new Transform?[4, 2];
        Transform? _root;
        /// <summary>(tests) the last frame's targets in skeleton space, and the limbs' ends in world space (Godot).</summary>
        public Vec3[] Targets = new Vec3[0];
        public Vec3[] Ends = new Vec3[0];
        static readonly Collider[] _hits = new Collider[4];

        public static ClimbPose Attach(PlayerBody b)
        {
            var c = b.gameObject.AddComponent<ClimbPose>();
            c.Body = b;
            return c;
        }

        /// <summary>The body's frame at the feet (skeleton origin), facing its forward.</summary>
        System.Numerics.Quaternion Rot => Body.Rotation;
        Vec3 Feet => Body.DrawnPosition + new Vec3(0, -0.85f, 0);

        CharacterRig? Rig => Body != null && Body.Rig != null && Body.Rig.Model != null ? Body.Rig : null;
        public Vec3 ToSkel(Vec3 w) => Rig is CharacterRig r ? RigIk.ToSkel(r, w.ToUnity()) : ClimbPoseSolver.ToSkel(w, Feet, Rot);
        public Vec3 FromSkel(Vec3 s) => Rig is CharacterRig r ? RigIk.ToWorld(r, s).ToGd() : ClimbPoseSolver.FromSkel(s, Feet, Rot);

        static bool Flags(PlayerBody b) => (b.NetFlags & ((1 << 30) | (1 << 29))) != 0;

        /// <summary>climb_pose.gd:66-105 tick: what you're on (the climb volume under you, or a mantle's ledge).</summary>
        public void Tick()
        {
            Want = Body != null && Body.Valid && Flags(Body) && Body.Knocked <= 0.0 && Body.RidingIn == null && !Body.Meta.ContainsKey("anim_override");
            bool rise = Want && !_was;
            _was = Want;
            if (!Want)
                return;
            if (S.Kind == ClimbPoseSolver.Mantle && rise)
                S.SetKind(ClimbPoseSolver.None);
            var pos = Body.Position;
            var f = Vec3.Transform(new Vec3(0, 0, -1), Rot);
            f.Y = 0;
            f = f.Length() > 0.01f ? Vec3.Normalize(f) : new Vec3(0, 0, -1);
            if (S.Kind == ClimbPoseSolver.Mantle)
                return;
            var c = ClimbVol(pos);
            if (c == null || (S.VyEst > 3.6 && pos.Y + 0.6 >= c.Top))
            {
                StartMantle(pos, f);
                return;
            }
            S.SetKind(c.N == Vec3.Zero ? ClimbPoseSolver.Rope : ClimbPoseSolver.Wall);
            if (S.Kind == ClimbPoseSolver.Rope)
                S.RopePt = c.Center;
            else
            {
                S.N = c.N;
                var from = pos + Vec3.UnitY * 0.3f;
                double d = 0.42;
                if (Body.Game.Physics.Ray(from, from - c.N * 1.2f, 1u, new[] { Body.Eid }) is RayHit h)
                    d = GdMath.Clamp(Vec3.Dot(pos - h.Position, c.N), 0.3, 0.9);
                S.WallD = S.WallD <= 0.0 ? d : GdMath.Lerp(S.WallD, d, 0.3);
            }
        }

        ClimbVolume? ClimbVol(Vec3 pos)
        {
            if (!(Body.Game is GameSession gs))
                return null;
            int n = gs.PhysicsScene.OverlapSphere((pos + Vec3.UnitY * 0.25f).ToUnity(), 0.45f, _hits, 1 << ClimbVolume.Layer, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
                if (_hits[i].GetComponentInParent<ClimbVolume>() is ClimbVolume cv)
                    return cv;
            return null;
        }

        /// <summary>climb_pose.gd:139-158 _start_mantle: the ledge's top under a ray just ahead, its face at that height.</summary>
        void StartMantle(Vec3 pos, Vec3 f)
        {
            S.SetKind(ClimbPoseSolver.Mantle);
            S.Fwd = f;
            var r = Vec3.Normalize(Vec3.Cross(f, Vec3.UnitY));
            var ex = new[] { Body.Eid };
            var a = pos + f * 0.62f + Vec3.UnitY * 1.4f;
            if (Body.Game.Physics.Ray(a, a + Vec3.UnitY * -2.6f, 1u, ex) is RayHit h && h.Normal.Y > 0.6f)
            {
                S.LedgeY = h.Position.Y;
                var b = new Vec3(pos.X, (float)S.LedgeY - 0.08f, pos.Z);
                double ahead = Body.Game.Physics.Ray(b, b + f, 1u, ex) is RayHit h2 ? Vec3.Dot(h2.Position - b, f) : 0.45;
                S.Edge = new Vec3(pos.X, (float)S.LedgeY, pos.Z) + f * (float)ahead;
            }
            else
            {
                S.LedgeY = pos.Y + 0.9;
                S.Edge = new Vec3(pos.X, (float)S.LedgeY, pos.Z) + f * 0.45f;
            }
            S.Hands = new[] { S.Edge + f * 0.1f - r * 0.2f + Vec3.UnitY * 0.04f, S.Edge + f * 0.1f + r * 0.2f + Vec3.UnitY * 0.04f };
        }


        /// <summary>One frame: the solver, then the limbs (two-bone IK in skeleton space, drawn in world space).</summary>
        public void Pose(double dt)
        {
            if (Body == null || !Body.Valid)
                return;
            var r = S.Frame(dt, Want, Body.DrawnPosition, ToSkel, ref _last);
            bool show = r != null && S.Influence > 0.0;
            if (r == null)
            {
                Show(false);
                return;
            }
            Targets = r.Value.Targets;
            Ends = new Vec3[4];
            if (Rig is CharacterRig rig)
            {
                // rig part (c): onto the real bones, after the animation, by the influence
                Show(false);
                RigIk.Apply(rig, Targets, S.Kind, S.Phase, S.T, S.Speed, S.LedgeY, Body.DrawnPosition.Y, S.Influence);
                string[] ends = { "LeftHand", "RightHand", "LeftFoot", "RightFoot" };
                for (int i = 0; i < 4; i++)
                    Ends[i] = rig.Bone(ends[i]) is Transform tb ? tb.position.ToGd() : FromSkel(Targets[i]);
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                var root = ClimbPoseSolver.Roots[i];
                var (j, e) = ClimbPoseSolver.Ik(root, ClimbPoseSolver.L1(i), ClimbPoseSolver.L2(i), Targets[i], S.Pole(i));
                Ends[i] = FromSkel(e);
                if (Build.Draws)
                {
                    Limb(i, 0, FromSkel(root), FromSkel(j));
                    Limb(i, 1, FromSkel(j), FromSkel(e));
                }
            }
            Show(show && Build.Draws);
        }

        void LateUpdate()
        {
            if (Body == null)
                return;
            Tick();   // (Godot runs it on the physics tick; sessions step their own physics scene, so once a frame here)
            Pose(Time.deltaTime);   // (after the Animation component's pose: a skeleton modifier)
        }

        void Limb(int i, int k, Vec3 a, Vec3 b)
        {
            if (_root == null)
            {
                _root = new GameObject("climb_limbs").transform;
                _root.SetParent(transform, false);
            }
            var t = _seg[i, k];
            if (t == null)
            {
                var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
                UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(_root, false);
                g.GetComponent<Renderer>().material.color = new Color(0.95f, 0.8f, 0.65f);
                _seg[i, k] = t = g.transform;
            }
            var ua = a.ToUnity();
            var ub = b.ToUnity();
            t.position = (ua + ub) * 0.5f;
            var dir = ub - ua;
            t.rotation = dir.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, dir) : Quaternion.identity;
            float w = i < 2 ? 0.12f : 0.15f;
            t.localScale = new Vector3(w, dir.magnitude * 0.5f, w);
        }

        void Show(bool on)
        {
            if (_root != null && _root.gameObject.activeSelf != on)
                _root.gameObject.SetActive(on);
        }
    }
}
