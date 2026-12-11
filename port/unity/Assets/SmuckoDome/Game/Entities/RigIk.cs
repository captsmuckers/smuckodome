using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Rig part (c): climb_pose.gd's bone half (_ik, _turn, _spin and the body spins of _process_modification:330-387) on the
    /// Kenney rig's real bones, after the animation, blended by the pose's influence like Godot's SkeletonModifier3D.
    /// Skeleton space is Godot's (+x the character's left, +y up from the feet, +z forward, model units). Unity's model
    /// space is the same mirrored on x (glTFast flips x on import), so a skeleton point is Model.TransformPoint(-x, y, z):
    /// that carries the fit scale and the look's build (Godot's sx does too). The mirror flips rotation senses: a spin of
    /// a about a skeleton axis is a spin of -a about its mapped axis.
    /// </summary>
    public static class RigIk
    {
        public static readonly string[] Bones = { "Hips", "UpperChest", "Neck", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToes", "RightUpLeg", "RightLeg", "RightFoot", "RightToes" };
        static readonly string[,] Limbs = { { "LeftArm", "LeftForeArm", "LeftHand" }, { "RightArm", "RightForeArm", "RightHand" },
            { "LeftUpLeg", "LeftLeg", "LeftFoot" }, { "RightUpLeg", "RightLeg", "RightFoot" } };

        static Vector3 Flip(Vec3 s) => new Vector3(-s.X, s.Y, s.Z);

        /// <summary>A skeleton-space point in Unity world space.</summary>
        public static Vector3 ToWorld(CharacterRig rig, Vec3 s) => rig.Model.TransformPoint(Flip(s));
        /// <summary>A Unity world point in skeleton space.</summary>
        public static Vec3 ToSkel(CharacterRig rig, Vector3 w)
        {
            var l = rig.Model.InverseTransformPoint(w);
            return new Vec3(-l.x, l.y, l.z);
        }
        /// <summary>A skeleton-space direction in Unity world space (normalized).</summary>
        public static Vector3 Dir(CharacterRig rig, Vec3 s)
        {
            var d = rig.Model.TransformDirection(Flip(s));
            return d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up;
        }

        /// <summary>climb_pose.gd _turn: rotate the bone so its `cur` direction points along `want` (world).</summary>
        public static void Turn(Transform bone, Vector3 cur, Vector3 want)
        {
            if (cur.sqrMagnitude < 1e-12f || want.sqrMagnitude < 1e-12f)
                return;
            bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
        }

        /// <summary>climb_pose.gd _spin with Quaternion(axis, angle) in skeleton space (the mirror negates the angle).</summary>
        public static void Spin(CharacterRig rig, Transform bone, Vec3 axisSkel, double angle) =>
            bone.rotation = Quaternion.AngleAxis((float)(-angle * 180.0 / Math.PI), Dir(rig, axisSkel)) * bone.rotation;

        /// <summary>climb_pose.gd:362-388 _ik: the end bone reaches the target (skeleton space), the middle joint bends toward
        /// the pole (a skeleton-space direction). The reach is clamped to [|l1 - l2| + 0.02, 0.995 (l1 + l2)] skeleton units.</summary>
        public static void Ik(CharacterRig rig, Transform a, Transform b, Transform c, Vec3 targetSkel, Vec3 poleSkel)
        {
            float l1 = (b.position - a.position).magnitude, l2 = (c.position - b.position).magnitude;
            float unit = rig.Model.lossyScale.y;   // (metres per skeleton unit)
            IkWorld(a, b, c, ToWorld(rig, targetSkel), Dir(rig, poleSkel), Mathf.Abs(l1 - l2) + 0.02f * unit, 0.995f, rig.Model.right);
        }

        /// <summary>Two-bone IK in world space: the end bone's origin reaches the target (its distance clamped to [minD,
        /// maxF (l1 + l2)]), the middle joint bends toward the pole (a world direction). climb_pose.gd _ik, pb_grip.gd _ik.</summary>
        public static void IkWorld(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float minD, float maxF, Vector3? side = null)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float l1 = (pb - pa).magnitude, l2 = (pc - pb).magnitude;
            if (l1 < 1e-5f || l2 < 1e-5f)
                return;
            var to = target - pa;
            float d = Mathf.Clamp(to.magnitude, minD, (l1 + l2) * maxF);
            var u = to.magnitude > 1e-5f ? to.normalized : Vector3.down;
            float ca = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sa = Mathf.Sqrt(1f - ca * ca);
            pole = pole.sqrMagnitude > 1e-12f ? pole.normalized : Vector3.down;
            var v = pole - u * Vector3.Dot(pole, u);
            var sd = side ?? Vector3.right;
            if (v.sqrMagnitude < 1e-10f)
                v = Vector3.Cross(u, Mathf.Abs(Vector3.Dot(u, sd)) < 0.9f ? sd : Vector3.up);
            v = v.normalized;
            var b2 = pa + (u * ca + v * sa) * l1;
            var c2 = pa + u * d;
            Turn(a, pb - pa, b2 - pa);
            Turn(b, c.position - b.position, c2 - b.position);
        }

        /// <summary>The pose on the rig this frame: the body spins, the four limbs, the feet (climb_pose.gd:335-387), then the
        /// influence blend against the animation's pose. targets: [left hand, right hand, left foot, right foot] in skeleton
        /// space.</summary>
        public static void Apply(CharacterRig rig, Vec3[] targets, int kind, double phase, double t, double speed, double ledgeY, double posY, double influence)
        {
            var bones = new Transform?[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
                bones[i] = rig.Bone(Bones[i]);
            foreach (var x in bones)
                if (x == null)
                    return;
            Transform B(string n) => bones[Array.IndexOf(Bones, n)]!;
            var anim = new Quaternion[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
                anim[i] = bones[i]!.localRotation;
            double p = phase * 2.0 * Math.PI;
            if (kind == ClimbPoseSolver.Wall || kind == ClimbPoseSolver.Rope)
            {
                double sway = Math.Sin(p) * 0.09 * GdMath.Clamp(speed, 0.0, 1.0) + Math.Sin(t * 1.7) * 0.04;
                Spin(rig, B("Hips"), new Vec3(0, 0, 1), sway);
                Spin(rig, B("UpperChest"), new Vec3(1, 0, 0), 0.12);   // chest in toward the wall / rope
                Spin(rig, B("Neck"), new Vec3(1, 0, 0), -0.45);        // look up
            }
            else
            {
                double over = SmoothStep(1.2, 0.6, ledgeY - (posY - 0.85));
                Spin(rig, B("UpperChest"), new Vec3(1, 0, 0), GdMath.Lerp(-0.3, 0.3, over));
                Spin(rig, B("Neck"), new Vec3(1, 0, 0), GdMath.Lerp(-0.4, 0.0, over));
            }
            Vec3 epL = new Vec3(1.0f, -0.8f, -0.4f), epR = new Vec3(-1.0f, -0.8f, -0.4f);
            if (kind == ClimbPoseSolver.Rope)
            {
                epL = new Vec3(1.0f, -0.2f, -0.2f);
                epR = new Vec3(-1.0f, -0.2f, -0.2f);
            }
            else if (kind == ClimbPoseSolver.Mantle)
            {
                epL = new Vec3(0.6f, 0.2f, -1.0f);
                epR = new Vec3(-0.6f, 0.2f, -1.0f);
            }
            Vec3 kpL = new Vec3(1.0f, 0.1f, 0.5f), kpR = new Vec3(-1.0f, 0.1f, 0.5f);
            if (kind == ClimbPoseSolver.Rope || kind == ClimbPoseSolver.Mantle)
            {
                kpL = new Vec3(0.35f, 0.2f, 1.0f);
                kpR = new Vec3(-0.35f, 0.2f, 1.0f);
            }
            var poles = new[] { epL, epR, kpL, kpR };
            for (int i = 0; i < 4; i++)
                Ik(rig, B(Limbs[i, 0]), B(Limbs[i, 1]), B(Limbs[i, 2]), targets[i], poles[i]);
            var toe = kind != ClimbPoseSolver.Mantle ? new Vec3(0, -0.35f, 1.0f) : new Vec3(0, -0.6f, 1.0f);
            foreach (var s in new[] { "Left", "Right" })
            {
                var f = B(s + "Foot");
                Turn(f, B(s + "Toes").position - f.position, Dir(rig, toe));
            }
            // the modifier's influence: between the animation's pose and this one
            if (influence < 1.0)
                for (int i = 0; i < Bones.Length; i++)
                    bones[i]!.localRotation = Quaternion.Slerp(anim[i], bones[i]!.localRotation, (float)GdMath.Clamp(influence, 0.0, 1.0));
        }

        static double SmoothStep(double a, double b, double x)
        {
            if (a == b) return x < a ? 0.0 : 1.0;
            double q = GdMath.Clamp((x - a) / (b - a), 0.0, 1.0);
            return q * q * (3.0 - 2.0 * q);
        }
    }
}
