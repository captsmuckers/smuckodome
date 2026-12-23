using System;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// scripts/modes/paintball/pb_grip.gd (rig part c): how a character holds the marker (clients only, visual). A
    /// two-handed shouldered hold: the gun sits off the right shoulder along the aim (body yaw + the synced aim pitch,
    /// clamped to 55 degrees), the right hand on the grip and the left on the foregrip (two-bone IK per arm, after the
    /// animation: the legs, hips and head keep animating). Also BIG HEAD (paintball.gd:2819-2836 _scale_head): the
    /// head bone eases to 2.6x while your team has big heads. PaintballMode.TickGuns sets Gun / Kind / Pitch / Active /
    /// HeadWant on every body with a character rig.
    /// </summary>
    public sealed class PbGrip : MonoBehaviour
    {
        /// <summary>pb_grip.gd HOLD: per weapon (gun-local, -Z the barrel): the grip and the foregrip.</summary>
        public static readonly (Vec3 Grip, Vec3 Fore) Marker = (new Vec3(0, -0.11f, 0.12f), new Vec3(0, -0.08f, -0.2f)),
            Slugger = (new Vec3(0, -0.12f, 0.15f), new Vec3(0, -0.09f, -0.24f)), Splatter = (new Vec3(0, -0.12f, 0.12f), new Vec3(0, -0.1f, -0.17f));
        /// <summary>pb_grip.gd SEAT: where the gun sits from the right shoulder (body frame: right, up, along the aim).</summary>
        public static readonly Vec3 Seat = new Vec3(-0.02f, -0.1f, 0.3f);
        public const double MaxPitch = 55.0, BigHead = 2.6;

        public PlayerBody Body = null!;
        public Transform? Gun;
        public string Kind = "marker";
        public double Pitch;
        public bool Active;
        public double HeadWant = 1.0, Head = 1.0;

        public static (Vec3 Grip, Vec3 Fore) HoldOf(string kind) => kind == "slugger" ? Slugger : kind == "splatter" ? Splatter : Marker;

        void LateUpdate()
        {
            var rig = Body != null ? Body.Rig : null;
            if (rig == null)
                return;
            if (Active && Gun != null)
            {
                var f = (Body.DrawnPose.rotation * Vector3.forward).ToGd();   // (as it's drawn: the body's own turn goes a tick at a time)
                Apply(rig, Gun, f, Pitch, Kind);
            }
            ScaleHead(rig, Time.deltaTime);
        }

        /// <summary>pb_grip.gd _process_modification: the gun off the right shoulder along the aim; the hands on it. bodyFwd:
        /// the body's facing (Godot space). Returns the gun's spot and the two hand targets (Godot space, labs).</summary>
        public static (Vec3 At, Vec3 Grip, Vec3 Fore)? Apply(CharacterRig rig, Transform gun, Vec3 bodyFwd, double pitch, string kind)
        {
            var ra = rig.Bone("RightArm");
            var rf = rig.Bone("RightForeArm");
            var rh = rig.Bone("RightHand");
            var la = rig.Bone("LeftArm");
            var lf = rig.Bone("LeftForeArm");
            var lh = rig.Bone("LeftHand");
            if (ra == null || rf == null || rh == null || la == null || lf == null || lh == null)
                return null;
            var up = Vec3.UnitY;
            var fwd = new Vec3(bodyFwd.X, 0, bodyFwd.Z);
            fwd = fwd.Length() > 0.01f ? Vec3.Normalize(fwd) : new Vec3(0, 0, -1);
            var right = Vec3.Normalize(Vec3.Cross(fwd, up));
            double p = Math.Clamp(pitch, -MaxPitch * Math.PI / 180.0, MaxPitch * Math.PI / 180.0);
            var dir = Vec3.Normalize(fwd * (float)Math.Cos(p) + up * (float)Math.Sin(p));
            var sh = ra.position.ToGd();
            var at = sh + right * Seat.X + up * Seat.Y + dir * Seat.Z;
            // Basis.looking_at(dir, up): z = -dir, x = up x z, y = z x x
            var z = -dir;
            var x = Vec3.Normalize(Vec3.Cross(up, z));
            var y = Vec3.Cross(z, x);
            gun.SetPositionAndRotation(at.ToUnity(), Quaternion.LookRotation(dir.ToUnity(), y.ToUnity()));
            var hold = HoldOf(kind);
            Vec3 G(Vec3 l) => at + x * l.X + y * l.Y + z * l.Z;
            var grip = G(hold.Grip);
            var fore = G(hold.Fore);
            float unit = rig.Model.lossyScale.y;
            RigIk.IkWorld(ra, rf, rh, grip.ToUnity(), (-up + right * 0.7f - fwd * 0.25f).ToUnity(), 0.01f * unit, 0.999f);
            RigIk.IkWorld(la, lf, lh, fore.ToUnity(), (-up - right * 0.35f).ToUnity(), 0.01f * unit, 0.999f);
            return (at, grip, fore);
        }

        /// <summary>paintball.gd:2819-2836 _scale_head: the head bone toward HeadWant at 4 a second.</summary>
        public void ScaleHead(CharacterRig rig, double dt)
        {
            if (Math.Abs(Head - HeadWant) < 1e-9 && Math.Abs(HeadWant - 1.0) < 1e-9)
                return;
            Head = Head < HeadWant ? Math.Min(HeadWant, Head + dt * 4.0) : Math.Max(HeadWant, Head - dt * 4.0);
            var hd = rig.Bone("Head") ?? rig.Bone("head");
            if (hd != null)
                hd.localScale = Vector3.one * (float)Head;
        }
    }
}
