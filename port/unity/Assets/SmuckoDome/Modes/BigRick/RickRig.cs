using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/rick.gd (card P4-BR-15): BIG RICK's body, built the same on every peer. Godot dresses a Kenney
    /// character on a skeleton and the server reads the mouth / head / hand off the bones; here the body is primitives (a
    /// stretched capsule body, a big sphere head, belly, cap, nose, cheeks, mouth, spatula) and those points come from the
    /// pose table recorded once from the real rig (<see cref="RickPoseTable"/>, games/big_rick/rick.gd via
    /// record_rick_poses.gd: each pose's settled mean offset). Between poses the offset follows the new pose's with the
    /// same smoothing rick.gd uses for the bend (1 - e^(-6 dt)), so a pose change still takes ~0.5 s to land; the hiccup
    /// hop lifts it. Positions are in Godot space (the mode's); the GameObject follows.
    /// The only collider: the fat capsule (r 1.45, h 5, centre (0, 2.5, 0.2)) on the tilt pivot, kinematic.
    /// TODO-L2: the Kenney model and its clips (rick.gd LOOPS / clip speeds / held windups), the KISS THE COOK apron text.
    /// </summary>
    public sealed class RickRig : MonoBehaviour
    {
        public const double H = 8.4;
        public static readonly Rgba Shirt = new Rgba(0.96f, 0.92f, 0.84f);

        /// <summary>The pose name (rick.gd POSES) and the restart counter (bumped to replay a clip).</summary>
        public string Pose = "idle";
        public int Restart;
        public double Bend = 10.0, Pitch, Drop, Mouth, Swell, Cheeks, Hop, Jig;
        double _jigV, _t;
        int _restartSeen;
        /// <summary>Where Rick stands and faces (Godot space; yaw like rotation.y).</summary>
        public Vec3 Position;
        public double Yaw;
        /// <summary>Clients: the synced entity (the invisible "rent" prop) this body follows.</summary>
        public EntityBase? Follow;
        /// <summary>The smoothed pose offsets (Rick's frame: root at the origin, yaw 0, forward +Z).</summary>
        public Vec3 MouthOff, HeadOff, HandOff, LapOff;

        Transform _tilt = null!;
        public CapsuleCollider Body = null!;
        Transform? _mouth, _glow, _belly, _head, _hand;
        readonly Transform[] _cheeks = new Transform[2];
        public bool Visual { get; private set; }

        /// <summary>rick.gd:90-128 build.</summary>
        public static RickRig Create(Transform parent, bool visual, Vec3 at)
        {
            var go = new GameObject("Rick");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<RickRig>();
            r.Position = at;
            r.Build(visual);
            return r;
        }

        void Build(bool visual)
        {
            Visual = visual;
            var tilt = new GameObject("Tilt");
            tilt.transform.SetParent(transform, false);
            _tilt = tilt.transform;
            var body = new GameObject("Body");
            body.transform.SetParent(_tilt, false);
            var rb = body.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            Body = body.AddComponent<CapsuleCollider>();
            Body.radius = 1.45f;
            Body.height = 5.0f;   // (both engines: the total height, caps included)
            Body.direction = 1;
            Body.center = new Vec3(0, 2.5f, 0.2f).ToUnity();
            var p = RickPoseTable.Get(Pose);
            MouthOff = p.Mouth; HeadOff = p.Head; HandOff = p.Hand; LapOff = p.Lap;
            if (visual)
                Dress();
            Place();
        }

        Transform Part(Transform parent, PrimitiveType shape, Vec3 pos, Vec3 scale, Rgba c, string name)
        {
            var g = Looks.Part(parent, shape, pos.ToUnity(), new Vector3(scale.X, scale.Y, scale.Z), c);
            if (g == null)
            {
                g = new GameObject(name);
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pos.ToUnity();
                g.transform.localScale = new Vector3(scale.X, scale.Y, scale.Z);
            }
            g.name = name;
            return g.transform;
        }

        /// <summary>rick.gd:154-200 _dress, as primitives sized like the model (8.4 m, stretched 1.5 wide, 1.35 deep).</summary>
        void Dress()
        {
            var skin = new Rgba(0.93f, 0.72f, 0.58f);
            var red = new Rgba(0.86f, 0.16f, 0.14f);
            Part(_tilt, PrimitiveType.Capsule, new Vec3(0, 1.3f, 0), new Vec3(2.4f, 1.3f, 2.0f), new Rgba(0.3f, 0.35f, 0.55f), "legs");
            Part(_tilt, PrimitiveType.Capsule, new Vec3(0, 3.6f, 0.1f), new Vec3(3.2f, 1.7f, 2.7f), Shirt, "torso");
            _belly = Part(_tilt, PrimitiveType.Sphere, new Vec3(0, 3.3f, 0.9f), new Vec3(3.0f, 2.8f, 2.6f), Shirt, "belly");
            _head = new GameObject("head").transform;
            _head.SetParent(_tilt, false);
            Part(_head, PrimitiveType.Sphere, Vec3.Zero, new Vec3(2.6f, 2.4f, 2.4f), skin, "skull");
            Part(_head, PrimitiveType.Cylinder, new Vec3(0, 1.15f, 0), new Vec3(2.7f, 0.18f, 2.7f), red, "cap");
            Part(_head, PrimitiveType.Cube, new Vec3(0, 1.05f, -1.4f), new Vec3(1.6f, 0.1f, 1.0f), red, "brim");
            Part(_head, PrimitiveType.Sphere, new Vec3(0, 0.0f, 1.2f), new Vec3(0.55f, 0.55f, 0.55f), new Rgba(0.92f, 0.2f, 0.18f), "nose");
            for (int i = 0; i < 2; i++)
                _cheeks[i] = Part(_head, PrimitiveType.Sphere, new Vec3(i == 0 ? -0.75f : 0.75f, -0.25f, 1.0f), new Vec3(0.6f, 0.48f, 0.36f), new Rgba(1.0f, 0.45f, 0.42f), "cheek");
            _mouth = Part(_tilt, PrimitiveType.Sphere, Vec3.Zero, new Vec3(1.3f, 0.55f, 0.45f), new Rgba(0.25f, 0.04f, 0.05f), "mouth");
            _glow = Part(_tilt, PrimitiveType.Sphere, Vec3.Zero, new Vec3(1.0f, 0.65f, 0.4f), new Rgba(1.0f, 0.85f, 0.3f), "glow");
            _glow.gameObject.SetActive(false);
            _hand = new GameObject("hand").transform;
            _hand.SetParent(_tilt, false);
            Part(_hand, PrimitiveType.Cube, new Vec3(0, 0.9f, 0), new Vec3(0.2f, 1.8f, 0.2f), new Rgba(0.45f, 0.3f, 0.18f), "handle");
            Part(_hand, PrimitiveType.Cube, new Vec3(0, 2.2f, 0), new Vec3(1.1f, 1.2f, 0.1f), new Rgba(0.75f, 0.77f, 0.8f), "spatula");
        }

        /// <summary>rick.gd:205-217 pose_id / pose_name / pose_mouth.</summary>
        public static int PoseId(string n) => Math.Max(0, Array.IndexOf(RickPoseTable.PoseNames, n));
        public static string PoseName(int i) => i >= 0 && i < RickPoseTable.PoseNames.Length ? RickPoseTable.PoseNames[i] : "idle";
        public static double PoseMouth(string n) => RickPoseTable.Get(n).MouthOpen;

        /// <summary>The rent prop's state bits (game.gd:1128): pose id | restart &lt;&lt; 5.</summary>
        public static int State(string pose, int restart) => PoseId(pose) | ((restart & 7) << 5);

        /// <summary>Clients: copy the pose from the followed entity's state bits (game.gd:1671-1674).</summary>
        public void FollowState(int st)
        {
            Pose = PoseName(st & 31);
            Restart = (st >> 5) & 7;
        }

        static double MoveToward(double a, double b, double d) => Math.Abs(b - a) <= d ? b : a + Math.Sign(b - a) * d;
        static Vec3 Lerp(Vec3 a, Vec3 b, double k) => a + (b - a) * (float)k;

        /// <summary>rick.gd:221-268 step: advance the pose (every frame on every peer).</summary>
        public void Step(double dt)
        {
            _t += dt;
            if (Follow != null && Follow.Valid)
            {
                var at = Follow.DrawnPose;   // (between ticks)
                Position = at.position.ToGd();
                var z = Vec3.Transform(Vec3.UnitZ, at.rotation.ToGd());
                Yaw = Math.Atan2(z.X, z.Z);
            }
            var P = RickPoseTable.Get(Pose);
            double k = 1.0 - Math.Exp(-6.0 * dt);
            Bend = GdMath.Lerp(Bend, P.Bend, k);
            Drop = GdMath.Lerp(Drop, P.Drop, k);
            Pitch = GdMath.Lerp(Pitch, P.Pitch, 1.0 - Math.Exp(-4.0 * dt));
            Mouth = MoveToward(Mouth, P.MouthOpen, dt * 4.0);
            Swell = MoveToward(Swell, P.Swell, dt * (P.Swell > Swell ? 1.0 : 4.0));
            Cheeks = MoveToward(Cheeks, P.Cheeks, dt * 3.0);
            Hop = MoveToward(Hop, 0.0, dt * 2.5);
            for (double left = dt; left > 1e-9; left -= 1.0 / 60.0)   // (a tick's length at a time: after a long frame the spring flew off)
            {
                double h = Math.Min(left, 1.0 / 60.0);
                _jigV += (-Jig * 90.0 - _jigV * 7.0) * h;
                Jig += _jigV * h;
            }
            if (Restart != _restartSeen)
                _restartSeen = Restart;   // (the clip replays: TODO-L2 clips)
            MouthOff = Lerp(MouthOff, P.Mouth, k);
            HeadOff = Lerp(HeadOff, P.Head, k);
            HandOff = Lerp(HandOff, P.Hand, k);
            LapOff = Lerp(LapOff, P.Lap, k);
            Place();
        }

        public void KickJiggle(double amount) => _jigV += amount * 6.0;

        /// <summary>The body on the pose (the tilt pivot at the feet: pitch and drop + hop) and the parts on the offsets.</summary>
        void Place()
        {
            transform.localPosition = Position.ToUnity();
            transform.localRotation = GdSpace.YawToUnity(Yaw);
            _tilt.localPosition = new Vec3(0, (float)(-Drop + Hop), 0).ToUnity();
            _tilt.localRotation = Quaternion.AngleAxis(-(float)Pitch, Vector3.right);
            if (!Visual)
                return;
            // The parts sit where the table says (Rick's frame); the tilt already carries pitch / drop, so undo it here.
            var inv = Quaternion.Inverse(_tilt.localRotation);
            Vector3 Local(Vec3 off) => inv * (off.ToUnity() - _tilt.localPosition);
            _head!.localPosition = Local(HeadOff);
            _head.localRotation = inv * Quaternion.AngleAxis((float)Bend * 0.5f, Vector3.right);
            _mouth!.localPosition = Local(MouthOff);
            double o = GdMath.Clamp(Mouth, 0.0, 1.0);
            _mouth.localScale = new Vector3((float)(1.3 + o * 0.5), (float)(0.55 + o * 1.5 + Math.Abs(Math.Sin(_t * 9.0)) * 0.15 * Cheeks), 0.45f);
            _glow!.localPosition = Local(MouthOff + new Vec3(0, 0, 0.05f));
            _glow.gameObject.SetActive(o > 0.5);
            _hand!.localPosition = Local(HandOff);
            double kk = 1.0 + Swell * 0.35 + Jig * 0.12;
            _belly!.localScale = new Vector3(3.0f * (float)kk, 2.8f * (float)(1.0 + Swell * 0.25 - Jig * 0.08), 2.6f * (float)kk);
            foreach (var c in _cheeks)
                c.localScale = new Vector3(0.6f, 0.48f, 0.36f) * (float)(1.0 + Cheeks * (0.8 + 0.2 * Math.Sin(_t * 14.0)));
        }

        /// <summary>A point in Rick's frame to the world (Godot: global_transform * off; yaw only, like rick.gd's root).</summary>
        public Vec3 World(Vec3 off)
        {
            double c = Math.Cos(Yaw), s = Math.Sin(Yaw);
            return Position + new Vec3((float)(off.X * c + off.Z * s), off.Y, (float)(-off.X * s + off.Z * c));
        }

        /// <summary>rick.gd:281-301 mouth_world / head_world / hand_world / lap_world.</summary>
        public Vec3 MouthWorld() => World(MouthOff + new Vec3(0, (float)Hop, 0));
        public Vec3 HeadWorld() => World(HeadOff + new Vec3(0, (float)Hop, 0));
        public Vec3 HandWorld() => World(HandOff + new Vec3(0, (float)Hop, 0));
        public Vec3 LapWorld() { var l = World(LapOff); return new Vec3(l.X, 0, l.Z); }

        /// <summary>rick.gd:303-307 forward.</summary>
        public Vec3 Forward() => new Vec3((float)Math.Sin(Yaw), 0, (float)Math.Cos(Yaw));
    }
}
