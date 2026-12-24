using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A vehicle's art model at work (VehicleBody.UseModel; visual only, on drawing peers). Prefab conventions
    /// (Assets/ThirdParty/README.md):
    /// <list type="bullet">
    /// <item>children "wheel_fl / fr / rl / rr" (pivots at the wheel centres) roll about the vehicle's sideways axis with
    /// the ground speed and the front ones turn with the steering, both read from how the vehicle actually moves each frame
    /// (snapshots, prediction or physics alike): steer = atan(wheelbase * yaw rate / speed), the bicycle model, eased and
    /// capped at 30 degrees;</item>
    /// <item>a child "seat" marks where a seated rider's centre goes: the riders' drawn characters are lowered (or raised)
    /// by the difference from the vehicle's seat, so they sit on the model's seat. Their bodies stay where the game puts
    /// them.</item>
    /// </list>
    /// </summary>
    public sealed class VehicleLook : MonoBehaviour
    {
        const float MaxSteer = 30f;
        /// <summary>Each wheel: its pivot, its rest rotation relative to the vehicle, front or not, its radius.</summary>
        readonly List<(Transform t, Quaternion rest, bool front, float r)> _wheels = new List<(Transform, Quaternion, bool, float)>();
        readonly HashSet<PlayerBody> _lowered = new HashSet<PlayerBody>();
        Transform _body = null!;
        VehicleBody? _vehicle;
        float _dist, _steer, _base = 1.2f;
        /// <summary>How far the riders' characters are drawn below their bodies' seat (metres; 0 = no "seat" marker).</summary>
        public float RiderDrop { get; private set; }
        float _back;
        /// <summary>From the game's seats to where riders are drawn, in the vehicle's space (vehicles drawn between ticks).</summary>
        public Vector3 RiderBy => new Vector3(0f, -RiderDrop, _back);
        Vector3 _lastPos, _lastFwd;
        bool _primed;

        /// <summary>The steering angle shown now (degrees about the vehicle's up, Unity sense: + = right).</summary>
        public float Steer => _steer;
        /// <summary>The front wheels' angle a mode sets instead (null: read from how the vehicle turns): a drifting kart counter-steers.</summary>
        public float? SteerNow;

        /// <summary>Models put together in code, by the name data "model" asks for: drawn while no art model of that name is installed (one that is
        /// takes its place: Models.Load goes first). Each builds under the given root, in the vehicle's own space, with the same children
        /// "wheel_.." and "seat". (The yard's: App/Yard/YardVehicles.)</summary>
        public static readonly Dictionary<string, System.Action<Transform>> Made = new Dictionary<string, System.Action<Transform>>();

        /// <summary>The same, on top of the art model of that name.</summary>
        public static readonly Dictionary<string, System.Action<Transform>> Extra = new Dictionary<string, System.Action<Transform>>();

        /// <summary>Adds the look to a model placed under a vehicle (no-op without wheels or a seat marker).</summary>
        public static void Attach(GameObject model, VehicleBody vehicle)
        {
            var body = vehicle.transform;
            VehicleLook? w = null;
            VehicleLook Get()
            {
                if (w == null)
                {
                    w = model.AddComponent<VehicleLook>();
                    w._body = body;
                    w._vehicle = vehicle;
                }
                return w;
            }
            float zf = 0f, zr = 0f;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "seat")
                {
                    float y = body.InverseTransformPoint(t.position).y;
                    Get().RiderDrop = vehicle.Seat.Y - y;
                    continue;
                }
                if (t.name == "seat_back")   // (all its riders so much further back than the game's seats: only where they're drawn)
                {
                    Get()._back = body.InverseTransformPoint(t.position).z;
                    continue;
                }
                if (!t.name.StartsWith("wheel_", System.StringComparison.Ordinal) || t.name.Length != 8)
                    continue;
                bool front = t.name[6] == 'f';
                var rs = t.GetComponentsInChildren<Renderer>();
                float r = rs.Length > 0 ? Mathf.Max(0.05f, rs[0].bounds.extents.y) : 0.2f;
                Get()._wheels.Add((t, Quaternion.Inverse(body.rotation) * t.rotation, front, r));
                float z = Vector3.Dot(t.position - body.position, body.forward);
                if (front)
                    zf = z;
                else
                    zr = z;
            }
            if (w != null && w._wheels.Count > 0)
                w._base = Mathf.Max(0.5f, Mathf.Abs(zf - zr));
        }

        void LateUpdate()
        {
            Riders();
            if (_wheels.Count == 0)
                return;
            // (a vehicle drawn between ticks: by where it's drawn, or the wheels would stand still every other picture at 120 a second)
            var at = _vehicle != null && _vehicle.Walks ? _vehicle.DrawnPose : new Pose(_body.position, _body.rotation);
            var pos = at.position;
            var fwd = at.rotation * Vector3.forward;   // (Unity +Z: the vehicle's forward, Godot -Z)
            float dt = Time.deltaTime;
            if (!_primed || dt <= 0f)
            {
                _primed = true;
                _lastPos = pos;
                _lastFwd = fwd;
                return;
            }
            var move = pos - _lastPos;
            float v = move.sqrMagnitude > 25f ? 0f : Vector3.Dot(move, fwd) / dt;   // (a respawn or teleport: no spin-up)
            var f0 = Vector3.ProjectOnPlane(_lastFwd, Vector3.up);
            var f1 = Vector3.ProjectOnPlane(fwd, Vector3.up);
            float yawRate = f0.sqrMagnitude > 1e-6f && f1.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(f0, f1, Vector3.up) * Mathf.Deg2Rad / dt : 0f;
            _lastPos = pos;
            _lastFwd = fwd;
            float want = Mathf.Abs(v) > 0.5f ? Mathf.Atan(_base * yawRate / Mathf.Abs(v)) * Mathf.Rad2Deg * Mathf.Sign(v) : 0f;
            _steer = Mathf.Lerp(_steer, SteerNow ?? Mathf.Clamp(want, -MaxSteer, MaxSteer), 1f - Mathf.Exp(-12f * dt));
            _dist += v * dt;
            var up = at.rotation * Vector3.up;
            var side = at.rotation * Vector3.right;
            foreach (var (t, rest, front, r) in _wheels)
            {
                float roll = Mathf.Repeat(_dist / r * Mathf.Rad2Deg, 360f);
                var turn = front ? Quaternion.AngleAxis(_steer, up) : Quaternion.identity;
                t.rotation = turn * Quaternion.AngleAxis(roll, side) * (at.rotation * rest);
            }
        }

        /// <summary>The riders' characters on the model's seat; anyone who got out is drawn where they stand again. A rider
        /// is a player flagged seated (net flag 16: clients know no more) whose body is at one of this vehicle's seats.</summary>
        void Riders()
        {
            if (RiderDrop == 0f || _vehicle == null || _vehicle.Game == null)
                return;
            if (_vehicle.Walks)   // (drawn between ticks: VehicleBody.SeatRiders puts them on the model's seat)
            {
                if (_lowered.Count > 0)
                    Restore(null);
                return;
            }
            var seats = new List<Vector3> { _body.TransformPoint(SmuckoDome.Game.Space.GdSpace.ToUnity(_vehicle.Seat)) };
            foreach (var s in _vehicle.Seats)
                seats.Add(_body.TransformPoint(SmuckoDome.Game.Space.GdSpace.ToUnity(s)));
            var crew = new List<PlayerBody>();
            foreach (var e in _vehicle.Game.Entities.Values())
            {
                if (!(e is PlayerBody p) || p.Rig == null || (p.NetFlags & 16) == 0)
                    continue;
                var at = p.transform.position;
                foreach (var s in seats)
                    if ((at - s).sqrMagnitude < 0.5f * 0.5f)
                    {
                        crew.Add(p);
                        p.Rig.Holder.localPosition = new Vector3(0, (float)(-PlayerBody.BodyH * 0.5) - RiderDrop, 0);
                        _lowered.Add(p);
                        break;
                    }
            }
            if (_lowered.Count > 0)
                Restore(crew);
        }

        void Restore(List<PlayerBody>? keep)
        {
            var gone = new List<PlayerBody>();
            foreach (var p in _lowered)
                if (keep == null || !keep.Contains(p))
                    gone.Add(p);
            foreach (var p in gone)
            {
                _lowered.Remove(p);
                if (p != null && p.Rig != null)
                    p.Rig.Holder.localPosition = new Vector3(0, (float)(-PlayerBody.BodyH * 0.5), 0);
            }
        }

        void OnDestroy() => Restore(null);
    }
}
