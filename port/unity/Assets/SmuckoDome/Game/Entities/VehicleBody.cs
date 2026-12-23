using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// scripts/entities/vehicle.gd (P4-S-VEH-02/03): a rideable body for every preset (cart, kart, mower, chair, tub, hottub,
    /// movingtruck, ball, towtruck: <see cref="VehiclePresets"/>). Spawn kind "vehicle" with data {"kind", "color",
    /// "mass_mult", "no_drive", "no_exit", "plain"}. A driver seat and passenger seats; riders are posed on their seat every
    /// tick (kinematic, no collisions: PlayerBody.SeatIn). The drive per preset (vehicle.gd:419-522): self-righting torque,
    /// steering toward the stick (bots) or car-style with the raw stick (people), throttle to top speed, side grip, the
    /// boost on {jump}, crash ejections. A mode can drive a vehicle itself (ModeBase.VehicleStep: Bumper's yoga balls);
    /// "true" skips the preset drive. Clients get a puppet that follows snapshots (net_flags 1 = has a driver).
    /// Data "model" (vehicle.gd:190-217 _use_model): an art model over the shapes when it is installed (World/Models,
    /// Assets/ThirdParty; the kart's go-kart), its wheels turning and its riders on its seat (<see cref="VehicleLook"/>). Not yet (P4-S-VEH-05): the
    /// Kenney default looks and tyres, crash sounds and the engine loop.
    /// </summary>
    public sealed class VehicleBody : EntityBase, IVehicle
    {
        public override string Kind => "vehicle";
        public string VehicleKind { get; private set; } = "cart";
        public GdDict<string, object?> Data { get; private set; } = new GdDict<string, object?>();
        public bool Locked;
        public PlayerBody? Driver;
        public double TopSpeed = 9.0, Accel = 6.0, TurnRate = 3.4, Grip = 5.0, RideH = 0.55, PaddleK = 1.0, Radius = 1.0;
        public bool Coast;
        public Vec3 Seat;
        public readonly List<Vec3> Seats = new List<Vec3>();
        public readonly List<PlayerBody?> Passengers = new List<PlayerBody?>();
        public double BoostT, BoostCd, ActionCd;
        public int PrevButtons;
        readonly Dictionary<int, double> _paddleT = new Dictionary<int, double>();
        double _shoveCd, _clock;

        /// <summary>vehicle.gd kart: the kart mode's handling state for this body (Modes/Kart KartDriveState), null otherwise.</summary>
        public object? Kart => KartState;
        public object? KartState;
        /// <summary>The mode's VehicleStep poses the riders and sets NetFlags itself (kart_race.gd vehicle_step: vehicle.gd
        /// returns straight after a handled vehicle_step).</summary>
        public bool ModeOwnsStep;
        /// <summary>linear_damp as Godot sets it (the project default 0.1 is added on top, as for props).</summary>
        public double LinearDampSet { get => Rb.linearDamping - 0.1; set => Rb.linearDamping = 0.1f + (float)value; }
        /// <summary>angular_damp.</summary>
        public double AngularDampSet { get => Rb.angularDamping; set => Rb.angularDamping = (float)value; }
        public IReadOnlyList<IPlayer> Riders => Crew();

        static Vec3 V(object? o, Vec3 dflt) => o is System.Collections.IList l && l.Count >= 3
            ? new Vec3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2])) : dflt;

        /// <summary>vehicle.gd:233-275 setup.</summary>
        public override void Setup(GdDict<string, object?> d)
        {
            Data = d;
            if (!(Game is GameSession on) || !on.Roster.Dedicated)
                WalkDraw.For(this);   // (drawn between ticks; a race's kart by its own look instead: KartLook)
            VehicleKind = d.TryGetValue("kind", out var k) && k is string ks ? ks : "cart";
            var p = VehiclePresets.Of(VehicleKind);
            Rb.mass = (float)(GdVar.Float(p["mass"]) * GdVar.Float(d.TryGetValue("mass_mult", out var mm) ? mm : 1.0));
            TopSpeed = GdVar.Float(p["speed"]);
            Accel = GdVar.Float(p["accel"]);
            TurnRate = GdVar.Float(p["turn"]);
            Grip = GdVar.Float(p["grip"]);
            RideH = GdVar.Float(p["ride_h"]);
            Seat = V(p["seat"], Vec3.Zero);
            if (p.TryGetValue("seats", out var ss) && ss is System.Collections.IList sl)
                foreach (var s in sl)
                    Seats.Add(V(s, Vec3.Zero));
            Coast = p.TryGetValue("coast", out var co) && co is bool cb && cb;
            PaddleK = GdVar.Float(p.TryGetValue("paddle", out var pk) ? pk : 1.0);
            // Godot: linear_damp combines with the project default 0.1 (as PropBody)
            Rb.linearDamping = 0.1f + (float)GdVar.Float(p.TryGetValue("damp", out var dm) ? dm : 0.0);
            Rb.angularDamping = 1.5f;
            for (int i = 0; i < Seats.Count; i++)
                Passengers.Add(null);
            var mat = new PhysicsMaterial("vehicle")
            {
                dynamicFriction = (float)GdVar.Float(p.TryGetValue("friction", out var fr) ? fr : 0.35),
                staticFriction = (float)GdVar.Float(p.TryGetValue("friction", out var fr2) ? fr2 : 0.35),
                bounciness = (float)GdVar.Float(p.TryGetValue("bounce", out var bo) ? bo : 0.1),
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
            var parts = new List<object?>();
            foreach (var o in (System.Collections.IList)p["parts"]!)
                parts.Add(((GdDict<string, object?>)o!).Duplicate());
            if (d.TryGetValue("color", out var col) && col != null && parts.Count > 0)
                ((GdDict<string, object?>)parts[0]!)["color"] = col;
            Radius = PropBody.BuildParts(transform, parts, mat);
            if (!(d.TryGetValue("plain", out var pl) && pl is bool plb && plb))
                UseModel(d);
            // vehicle.gd:266-267: "deco" parts (drawing peers only, no collision; mower flags and decks)
            if (d.TryGetValue("deco", out var deco) && deco is System.Collections.IList dl && !Application.isBatchMode)
                PropBody.BuildParts(transform, dl, null);
            Meta["is_vehicle"] = true;
        }

        /// <summary>vehicle.gd:190-217 _use_model, for data "model" (the kart mode's "car/gokart"): the model fitted over the
        /// parts' shapes (bottom-centre on their bottom); "model_len" keeps its proportions at that length, "model_yaw" turns
        /// it. The shapes stop drawing (they still collide). Prefab conventions (Assets/ThirdParty/README.md): renderers named
        /// "tint*" take the vehicle's colour; children "wheel_fl / fr / rl / rr" (pivots at the wheel centres) spin, the
        /// front ones steer; a child "seat" is where a seated rider's centre is drawn (VehicleLook). Nothing happens without the model, or where nothing draws.</summary>
        void UseModel(GdDict<string, object?> d)
        {
            if (!(d.TryGetValue("model", out var mv) && mv is string mn) || !SmuckoDome.Game.World.Build.Draws)
                return;
            System.Action<Transform>? made = null;
            if (SmuckoDome.Game.World.Models.Load(mn) == null && !VehicleLook.Made.TryGetValue(mn, out made))
                return;
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return;
            var pos = transform.position;
            var rot = transform.rotation;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            transform.SetPositionAndRotation(pos, rot);
            double yaw = 0.0;
            var fit = b.size;
            bool uniform = GdVar.Float(d.TryGetValue("model_len", out var ml) ? ml : 0.0) > 0.0;
            if (d.TryGetValue("model_yaw", out var my) && my != null)
                yaw = GdVar.Float(my);
            if (uniform)
            {
                var sz = SmuckoDome.Game.World.Models.SizeOf(mn);
                float len = (float)GdVar.Float(ml);
                fit = sz.x >= sz.z ? new Vector3(len, 0, 0) : new Vector3(0, 0, len);
            }
            else if (System.Math.Abs(yaw % 180.0) > 45.0)
                fit = new Vector3(fit.z, fit.y, fit.x);
            GameObject? m;
            if (made != null)
            {
                m = new GameObject(mn.Substring(mn.LastIndexOf('/') + 1));
                m.transform.SetParent(transform, false);
                made(m.transform);
            }
            else
                m = SmuckoDome.Game.World.Models.Place(transform, mn, new Vector3(b.center.x, b.min.y, b.center.z),
                SmuckoDome.Game.World.Build.EulerDeg(new Vec3(0, (float)yaw, 0)), fit, !uniform);
            if (m == null)
                return;
            foreach (var r in rs)
                r.enabled = false;
            if (d.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3)
            {
                var col = new Color((float)GdVar.Float(cl[0]), (float)GdVar.Float(cl[1]), (float)GdVar.Float(cl[2]));
                var mpb = new MaterialPropertyBlock();
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("tint", System.StringComparison.Ordinal))
                    {
                        r.GetPropertyBlock(mpb);
                        mpb.SetColor("_BaseColor", col);
                        mpb.SetColor("_Color", col);
                        r.SetPropertyBlock(mpb);
                    }
            }
            VehicleLook.Attach(m, this);
            _look = m.GetComponent<VehicleLook>();
            if (VehicleLook.Extra.TryGetValue(mn, out var more))
            {
                var x = new GameObject("extra").transform;
                x.SetParent(transform, false);
                more(x);
            }
        }

        VehicleLook? _look;

        // ------------------------------------------------------------------ riders (vehicle.gd:292-368)

        /// <summary>vehicle.gd:292-303 enter: the driver's seat if free (and drivable), else a passenger seat.</summary>
        public bool Enter(PlayerBody p)
        {
            if (Driver == null && !(Data.TryGetValue("no_drive", out var nd) && nd is bool ndb && ndb))
            {
                Driver = p;
                p.SeatIn(this);
                PrevButtons = Game.Inputs.TryGetValue(p.PeerId, out var f) ? (int)f.Held : 0;
                return true;
            }
            int i = FreeSeat();
            if (i < 0)
                return false;
            Passengers[i] = p;
            p.SeatIn(this);
            return true;
        }

        void IVehicle.Enter(IPlayer p)
        {
            if (p is PlayerBody pb)
                Enter(pb);
        }

        public int FreeSeat()
        {
            for (int i = 0; i < Passengers.Count; i++)
                if (Passengers[i] == null || !Passengers[i]!.Valid)
                    return i;
            return -1;
        }

        public List<IPlayer> Crew()
        {
            var o = new List<IPlayer>();
            if (Driver != null && Driver.Valid)
                o.Add(Driver);
            foreach (var q in Passengers)
                if (q != null && q.Valid)
                    o.Add(q);
            return o;
        }

        /// <summary>vehicle.gd:324-334 remove: one rider out (driver or passenger).</summary>
        public void Remove(PlayerBody p, bool fling)
        {
            if (p == Driver)
                Driver = null;
            else
            {
                int i = Passengers.IndexOf(p);
                if (i < 0)
                    return;
                Passengers[i] = null;
            }
            if (p.Valid)
                p.Unseat(fling);
        }

        void IVehicle.Remove(IPlayer p, bool launch)
        {
            if (p is PlayerBody pb)
                Remove(pb, launch);
        }

        /// <summary>vehicle.gd:337-342 forget: drop a rider without moving them (despawned / respawned).</summary>
        public void Forget(PlayerBody p)
        {
            if (p == Driver)
                Driver = null;
            int i = Passengers.IndexOf(p);
            if (i >= 0)
                Passengers[i] = null;
        }

        public void Eject(bool fling)
        {
            if (Driver != null)
                Remove(Driver, fling);
        }

        public void EjectAll(bool fling)
        {
            foreach (var q in Crew())
                Remove((PlayerBody)q, fling);
        }

        public Vec3 SeatOf(PlayerBody p)
        {
            if (p == Driver)
                return Seat;
            int i = Passengers.IndexOf(p);
            return i >= 0 ? Seats[i] : Seat;
        }

        Vec3 ToGlobal(Vec3 local) => Position + Vec3.Transform(local, Rotation);

        /// <summary>vehicle.gd:363-367 exit_point: beside their own seat.</summary>
        public Vec3 ExitPoint(PlayerBody p)
        {
            var s0 = SeatOf(p);
            var side = new Vec3(Math.Abs(s0.X) > 0.05f ? Math.Sign(s0.X) : 1f, 0, 0);
            return ToGlobal(new Vec3(s0.X, 0, s0.Z) + side * (float)(Radius * 0.6 + 0.4) + Vec3.UnitY * 0.8f);
        }

        /// <summary>vehicle.gd:370-389 shove: a passenger's slap pushes the nearest crewmate overboard.</summary>
        public void Shove(PlayerBody p)
        {
            if (_shoveCd > 0.0)
                return;
            var me = ToGlobal(SeatOf(p));
            PlayerBody? best = null;
            double bd = 1e9;
            foreach (var q in Crew())
            {
                if (q == p)
                    continue;
                double d = Vec3.Distance(me, ToGlobal(SeatOf((PlayerBody)q)));
                if (d < bd)
                {
                    bd = d;
                    best = (PlayerBody)q;
                }
            }
            if (best == null)
                return;
            _shoveCd = 0.5;
            Remove(best, true);
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnShove(p, best);
        }

        /// <summary>vehicle.gd:392-407 paddle: a passenger's jump; crewmates in sync push harder.</summary>
        public void Paddle(PlayerBody p)
        {
            double last = _paddleT.TryGetValue(p.PeerId, out var lt) ? lt : -10.0;
            if (_clock - last < 0.35)
                return;
            _paddleT[p.PeerId] = _clock;
            int synced = 0;
            foreach (var q in Crew())
                if (q != p && _clock - (_paddleT.TryGetValue(q.PeerId, out var qt) ? qt : -10.0) < 0.3)
                    synced += 1;
            var fwd = Vec3.Transform(-Vec3.UnitZ, Rotation);
            fwd.Y = 0;
            double k = PaddleK * (1.0 + synced * 0.8);
            if (fwd.LengthGd() > 0.01f)
                ApplyCentralImpulse(Vec3.Normalize(fwd) * (float)(k * Mass));
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnPaddle(p, this, synced);
        }

        /// <summary>vehicle.gd:410-416 action: the driver's slap: a ramming lunge.</summary>
        public void Action()
        {
            if (ActionCd > 0.0)
                return;
            ActionCd = 1.2;
            var fwd = Vec3.Transform(-Vec3.UnitZ, Rotation);
            ApplyCentralImpulse(fwd * 5.0f * Mass + Vec3.UnitY * 1.0f * Mass);
        }

        // ------------------------------------------------------------------ the drive (vehicle.gd:419-522)

        public override void Step(double dt)
        {
            if (Puppet)
            {
                base.Step(dt);
                return;
            }
            if (Driver != null && !Driver.Valid)
                Driver = null;
            for (int i = 0; i < Passengers.Count; i++)
                if (Passengers[i] != null && !Passengers[i]!.Valid)
                    Passengers[i] = null;
            _clock += dt;
            // A mode can drive a vehicle itself (yoga balls in games/bumper); true = handled.
            if (Game is GameSession gs && gs.Mode != null && gs.Mode.VehicleStep(this, dt))
            {
                if (ModeOwnsStep)
                    return;
                PoseRiders();
                NetFlags = Driver != null ? 1 : 0;
                return;
            }
            _shoveCd = Math.Max(_shoveCd - dt, 0.0);
            double dv = (Velocity - LastV).Length();
            LastV = Velocity;
            if (dv > 11.0 && !(Data.TryGetValue("no_exit", out var ne) && ne is bool neb && neb))
            {
                Eject(true);   // crash!
                foreach (var q in new List<PlayerBody?>(Passengers))
                    if (q != null && Game.Rng.Randf() < 0.6)
                        Remove(q, true);
            }
            BoostT = Math.Max(BoostT - dt, 0.0);
            BoostCd = Math.Max(BoostCd - dt, 0.0);
            ActionCd = Math.Max(ActionCd - dt, 0.0);
            var av = AngularVelocity;
            var up = Vec3.Transform(Vec3.UnitY, Rotation);
            // Mostly self-righting, so you only flip on big hits.
            ApplyTorque(Vec3.Cross(up, Vec3.UnitY) * Mass * 30.0f - new Vec3(av.X, 0, av.Z) * Mass * 5.0f);
            var m = Vec2.Zero;
            Vec2? raw = null;   // people send the raw stick: car-style driving
            int b = 0;
            if (Driver != null && Game.Inputs.TryGetValue(Driver.PeerId, out var inp))
            {
                m = inp.Move;
                if (inp.Human)
                    raw = inp.Raw;
                b = (int)inp.Held;
            }
            int pressed = b & ~PrevButtons;
            PrevButtons = b;
            if (OnGround())
            {
                var fwd = Vec3.Transform(-Vec3.UnitZ, Rotation);
                fwd.Y = 0;
                fwd = fwd.LengthGd() > 1e-4f ? Vec3.Normalize(fwd) : -Vec3.UnitZ;
                var right = new Vec3(-fwd.Z, 0, fwd.X);
                var mv = new Vec3(m.X, 0, m.Y);
                double throttle = 0.0, wantYaw = 0.0;
                if (Locked)
                {
                    raw = null;
                    mv = Vec3.Zero;
                    b &= ~1;
                    pressed &= ~1;
                }
                if (raw is Vec2 r)
                {
                    // W/S = gas / brake + reverse, A/D = steer (reversed when backing up, like a car)
                    throttle = -r.Y;
                    if ((b & 2) != 0) throttle = Math.Max(throttle, 1.0);    // RT / left click = gas
                    if ((b & 32) != 0) throttle = Math.Min(throttle, -1.0);  // LT = brake / reverse
                    if (throttle < 0.0) throttle *= 0.5;
                    double steer = -r.X * (throttle >= -0.05 ? 1.0 : -1.0);
                    double spd = Math.Abs(Vec3.Dot(Velocity, fwd));
                    wantYaw = steer * TurnRate * GdMath.Clamp(0.35 + spd / 4.0, 0.35, 1.0);
                }
                else if (mv.Length() > 0.15f)
                {
                    // (bots and test autopilots: steer toward a direction)
                    var desired = Vec3.Normalize(mv);
                    double err = fwd.SignedAngleTo(desired, Vec3.UnitY);
                    wantYaw = GdMath.Clamp(err * 4.0, -TurnRate, TurnRate);
                    throttle = mv.Length() * GdMath.Clamp(Math.Cos(err), 0.25, 1.0);
                }
                AngularVelocity = new Vec3(av.X, (float)GdMath.Lerp(av.Y, wantYaw, 0.2), av.Z);
                double vf = Vec3.Dot(Velocity, fwd), vr = Vec3.Dot(Velocity, right);
                double target = throttle * TopSpeed * (BoostT > 0.0 ? 1.7 : 1.0);
                double push = (target - vf) * Accel * Mass;
                if (Coast)
                {
                    if (throttle < -0.05)
                        push = -vf * 1.2 * Mass;   // brake
                    else
                        push = throttle > 0.0 ? Math.Max(push, 0.0) : 0.0;
                }
                ApplyCentralForce(fwd * (float)push);
                ApplyCentralForce(-right * (float)(vr * Grip * Mass));
                if ((pressed & 1) != 0 && BoostCd <= 0.0 && Driver != null)
                {
                    BoostT = 0.7;
                    BoostCd = 2.5;
                }
            }
            PoseRiders();
            NetFlags = Driver != null ? 1 : 0;
        }

        /// <summary>Riders sit on their seat, turned with the vehicle (vehicle.gd:516-520).</summary>
        public void PoseRiders()
        {
            if (Driver != null)
                Driver.PoseSeated(ToGlobal(Seat), Rotation);
            for (int i = 0; i < Passengers.Count; i++)
                if (Passengers[i] != null)
                    Passengers[i]!.PoseSeated(ToGlobal(Seats[i]), Rotation);
        }

        readonly List<PlayerBody> _seated = new List<PlayerBody>();
        List<PlayerBody> _were = new List<PlayerBody>();

        /// <summary>GameSession, after each tick: whoever sits in it is drawn in the seat of the drawn vehicle (their own body is put there before the physics
        /// step, so it's a tick behind it). A client knows only that somebody sits: at which seat, their place says. Not on a ball, whose
        /// rider stays upright (its mode says how), nor in a race's kart (KartLook).</summary>
        internal void SeatRiders()
        {
            if (!Walks || VehicleKind == "ball")
                return;
            _were.Clear();
            _were.AddRange(_seated);
            _seated.Clear();
            if (Puppet)
            {
                foreach (var e in ((GameSession)Game).PlayersByPeer.Values())
                    if (e is PlayerBody p && p.Valid && (p.NetFlags & 16) != 0)
                    {
                        bool was = p.DrawnOn == this;
                        if (p.DrawnOn != null && p.DrawnOn.Valid && !was)
                            continue;
                        var seat = Seat;
                        float best = Vec3.Distance(p.Position, ToGlobal(Seat));
                        foreach (var s in Seats)
                            if (Vec3.Distance(p.Position, ToGlobal(s)) is float d && d < best)
                                (seat, best) = (s, d);
                        if (was ? best < 2f : best < 0.6f)
                            Draw(p, was ? null : seat);
                    }
            }
            else
            {
                if (Driver != null && Driver.Valid)
                    Draw(Driver, Seat);
                for (int i = 0; i < Passengers.Count; i++)
                    if (Passengers[i] is PlayerBody q && q.Valid)
                        Draw(q, Seats[i]);
            }
            foreach (var p in _were)
                if (p != null && p.DrawnOn == this && !_seated.Contains(p))
                    p.DrawnOn = null;
        }

        /// <summary>Somebody else draws it from now on, and says who's drawn in it.</summary>
        internal void LeaveSeats()
        {
            foreach (var p in _seated)
                if (p != null && p.DrawnOn == this)
                    p.DrawnOn = null;
            _seated.Clear();
        }

        void Draw(PlayerBody p, Vec3? seat)
        {
            _seated.Add(p);
            p.DrawnOn = this;
            if (seat is Vec3 s)
                p.DrawnSeat = s.ToUnity() + (_look != null ? _look.RiderBy : Vector3.zero);   // (on the model's own seat)
        }

        /// <summary>vehicle.gd:576-579 _on_ground: a ray down the body's own up, ride height + 0.35, past itself.</summary>
        public bool OnGround()
        {
            var down = -Vec3.Transform(Vec3.UnitY, Rotation);
            float len = (float)(RideH + 0.35);
            var scene = ((GameSession)Game).PhysicsScene;
            var hits = new RaycastHit[8];
            int n = scene.Raycast(Position.ToUnity(), down.ToUnity(), hits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var e = hits[i].collider.GetComponentInParent<EntityBase>();
                if (e != this && !(e is PlayerBody pb && pb.Vehicle == this))
                    return true;
            }
            return false;
        }
    }
}
