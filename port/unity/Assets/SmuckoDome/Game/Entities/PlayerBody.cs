using System;
using SmuckoDome.Core.Feel;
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
    /// The player body, scripts/entities/player.gd, as the DYNAMIC driver of port/PHASE2.md 2.2 (party profile; crisp
    /// rows without prediction use _crisp_push, ported in a later step). One Rigidbody: mass 60, capsule r 0.38 h 1.7,
    /// friction 0.8 combined as the MINIMUM of the two surfaces (Godot's rule), never sleeps (player.gd:242-266).
    /// The server step is player.gd:321-590 in the same order; everything is Godot space. Hands (grab, carry, throw,
    /// slap) are partial classes in PlayerBody.Hands.cs (step 5). Not yet: parkour/mantle/climb (phase 4), vehicles,
    /// mods lag/sway (_modded), the model and animation, the hand state message.
    /// </summary>
    public sealed partial class PlayerBody : EntityBase, IPlayer
    {
        // ------------------------------------------------------------------ constants (player.gd:18-121)
        public const double BodyH = 1.7;
        public const double Speed = 5.5;
        public const double Accel = 14.0;
        public const double AirAccel = 3.0;
        public const double Jump = 5.2;
        public const double KnockImmune = 1.0;
        public const double CoyoteT = 0.12;
        public const double JumpBufferT = 0.13;
        public const double JumpCd = 0.22;
        public const float FeetR = 0.26f;
        public const double PkAirAccel = 7.5;
        public const double PkAirDrag = 0.8;
        public const int AirNone = 0, AirJump = 1, AirFall = 2, AirLaunch = 3;
        /// <summary>player.gd:262 collision_mask = 3 (layers 1 and 2: the world and player-only barriers).</summary>
        public const uint CollisionMask = 3;
        /// <summary>player.gd:102 CLIMB_LAYER: ground rays ignore it.</summary>
        public const uint ClimbLayer = 1u << 23;

        public override string Kind => "player";

        // ------------------------------------------------------------------ state (player.gd:121-230)
        public int PeerId { get; private set; }
        public string PName { get; private set; } = "";
        public Rgba Color { get; private set; } = Rgba.White;
        public int Team { get; set; } = -1;
        public string Look = "";
        /// <summary>player.gd outfit / hat: what this body wears (rig part c4) and a mode's team hat colour (null: none).</summary>
        public GdDict<string, string> Outfit = new GdDict<string, string>();
        public Rgba? Hat;

        static Rgba? HatOf(object? v)
        {
            if (v is Rgba r)
                return r;
            if (v is System.Collections.IList l && l.Count >= 3)
                return new Rgba((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]), l.Count > 3 ? (float)GdVar.Float(l[3]) : 1f);
            return null;
        }
        public Vec3 Facing { get; set; } = new Vec3(0, 0, -1);
        public Vec3 Aim { get; set; } = new Vec3(0, 0, -1);   // (set: a mode's scripted throw, game.gd _bot_throw p.aim = ...)
        public Vec3 AimFlat { get; set; } = new Vec3(0, 0, -1);
        public double Knocked { get; set; }
        public double SlapCooldown { get; set; }
        /// <summary>player.gd:139 slap_immune.</summary>
        public double SlapImmune;
        bool _slapKo;
        public bool Frozen { get; set; }
        public bool Eliminated { get; set; }
        public bool Benched { get; set; }
        public double SlapAnim;
        /// <summary>player.gd:162 vehicle: the vehicle this player rides (null = on foot).</summary>
        public IVehicle? Vehicle => SeatedIn;
        public VehicleBody? SeatedIn { get; private set; }
        /// <summary>What I'm sitting in, driver or passenger, as this machine knows it: for everything a screen shows. <see cref="SeatedIn"/> and Vehicle are the server's; on a
        /// joined player's machine they're always empty, and there it's what I'm drawn in. (Until 2026-12-23 the camera asked Vehicle: a joined driver's view stayed where it was
        /// while the kart turned under it.) Rules ask Vehicle.</summary>
        public VehicleBody? RidingIn => SeatedIn != null ? SeatedIn : DrawnOn is VehicleBody v && v.Valid ? v : null;
        /// <summary>What they hold, on every peer (null: nothing, or it isn't here).</summary>
        public EntityBase? HeldNow => (NetFlags & 1) != 0 && Game.Entities.TryGetValue(NetFlags >> 8, out var e) ? e as EntityBase : null;
        /// <summary>Holding on to something that's drawn at the ticks: drawn with it (<see cref="WalkDraw"/>). Somebody in a vehicle is put on its seat every tick
        /// and is drawn between those, as the vehicle is.</summary>
        public override bool DrawnStill => (NetFlags & 1) != 0 && !(HeldNow is EntityBase h && h.Valid && h.Between);
        /// <summary>The Kenney character drawn on this body (rig part a; null headless / without the model).</summary>
        public CharacterRig? Rig;
        /// <summary>climb_pose.gd on this body (player.gd:2179).</summary>
        public ClimbPose? Pose;
        public object? Climbing => Mover != null && Mover.Climbing ? (object)Mover.S.Climb : null;
        public GdDict<string, double> Mods { get; } = new GdDict<string, double>();
        public int ButtonMask = -1;
        public bool FaceAim;
        public bool Parkour;
        int _prevButtons;
        double _airT;
        /// <summary>Seconds off the ground (player.gd air_t; Sentai reads it).</summary>
        public double AirT => _airT;
        double _jumpBuf;
        double _jumpCd;
        bool _airSlick;
        double _airCap;
        bool _pkRise;
        int _airKind = AirNone;
        long _jumpFrame = -10;
        double _ownAirT;
        bool _upOwn;
        Vec3 _crispDv;
        int _lastPc = -1;
        readonly int[] _pcPend = new int[5];
        long _frame;
        /// <summary>The body's own physics material (friction toggled by _set_slick).</summary>
        PhysicsMaterial _mat = null!;
        const float Friction = 0.8f;
        /// <summary>The lab hook: the last input this body read (server).</summary>
        public InputFrame LastInput;
        /// <summary>This tick's presses (from the press counters for a human: a tap between two packets still counts).
        /// Modes that read button edges themselves (tug's heave / use) OR it into the held bits.</summary>
        public int LastPressed;

        protected override void Awake()
        {
            base.Awake();
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.38f;
            cap.height = (float)BodyH;
            cap.direction = 1;
            _mat = new PhysicsMaterial("player")
            {
                dynamicFriction = Friction,
                staticFriction = Friction,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,   // Godot: the lower of the two (PHASE2 2.5)
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            cap.sharedMaterial = _mat;
        }

        /// <summary>player.gd:242-266 setup.</summary>
        public override void Setup(GdDict<string, object?> d)
        {
            PeerId = (int)GdVar.Int(d["peer"]);
            PName = d.TryGetValue("name", out var n) && n is string s ? s : "";
            if (d.TryGetValue("color", out var c) && c is System.Collections.IList l && l.Count >= 3)
                Color = new Rgba((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]), l.Count > 3 ? (float)GdVar.Float(l[3]) : 1f);
            Team = d.TryGetValue("team", out var t) ? (int)GdVar.Int(t) : -1;
            Look = d.TryGetValue("look", out var lk) && lk is string ls ? ls : "";
            Outfit = SmuckoDome.Core.Players.Cosmetics.Catalog.Clean(d.TryGetValue("outfit", out var of) ? of : null);   // (player.gd:249 outfit)
            Hat = d.TryGetValue("hat", out var ht) ? HatOf(ht) : null;   // (player.gd:247 hat: a mode's team hat colour)
            Rb.mass = 60f;
            Rb.sleepThreshold = 0f;            // can_sleep = false
            Rb.linearDamping = 0.1f;           // Godot default_linear_damp 0.1 (project default; the body adds none)
            Rb.angularDamping = 1.1f;          // TUNE: Jolt value (angular_damp 1.0 + the project default 0.1)
            Rb.maxAngularVelocity = 50f;
            Rb.interpolation = RigidbodyInterpolation.None;
            Rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            Meta["is_player"] = true;
            KinSetup(d);
            if (Looks.Draws && Rig == null)
                Rig = CharacterRig.Build(transform, SmuckoDome.Core.Players.Looks.Resolve(Look, PName), BodyH);   // rig part (a)
            if (Rig != null)
            {
                Rig.Attach(this);
                Rig.Dress(Outfit);   // (player.gd:2168 Cosmetics.dress; the team tint follows in the rig's frame)
                if (Rig.Skin != null && !Color.Equals(Rgba.White))
                    Rig.Skin.Recolour(Color);   // (the pack avatar: the player's colour on the top)
            }
            else
                Looks.Player(transform, Color, BodyH);   // (no model: the capsule people, as player.gd falls back)
            if (Pose == null)
                Pose = ClimbPose.Attach(this);   // S-CLIMB-04: limbs while climbing / mantling (every peer)
            WalkDraw.For(this);   // (drawn between ticks)
        }

        /// <summary>The colour as spawn data (a loose list, NetWriter.Var-able).</summary>
        public static System.Collections.Generic.List<object?> ColorData(Rgba c) => new System.Collections.Generic.List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };

        public override void MakePuppet()
        {
            base.MakePuppet();
            // (player.gd:275-277 _s_have_body: the HaveBody message comes with the input/hand step)
        }

        /// <summary>player.gd:296-298 knock(t).</summary>
        public void Knock(double t)
        {
            Knocked = Math.Max(Knocked, t);
            Release();
        }

        /// <summary>IPlayer.Knock: an impulse, then knocked for <paramref name="seconds"/>.</summary>
        public void Knock(Vec3 impulse, double seconds)
        {
            ApplyCentralImpulse(impulse);
            Knock(seconds);
        }

        /// <summary>player.gd:2119-2125 seat_in: let go, ride (kinematic, no collisions: the vehicle poses you).</summary>
        public void SeatIn(IVehicle v)
        {
            Release();
            PlacedQuietly();   // (2026-12-22: the yard's office chair, karts and tubs crashed as you sat down, and again as you got out)
            SeatedIn = (VehicleBody)v;
            Rb.isKinematic = true;
            Rb.detectCollisions = false;
            Rb.constraints = RigidbodyConstraints.None;
        }

        /// <summary>The press that stood you up from a seat isn't also a jump (take 8, 2026-12-21: {jump} off a bar stool shot you up
        /// in the sitting pose): forget it, and none for a moment, longer than a press is remembered.</summary>
        public void SwallowJump()
        {
            _jumpBuf = 0.0;
            _jumpCd = Math.Max(_jumpCd, JumpBufferT * 2.0);
            if (Mover != null)
            {
                Mover.S.JumpBuf = 0.0;
                Mover.S.JumpCd = Math.Max(Mover.S.JumpCd, KinematicMover.JumpBufferT * 2.0);
            }
        }

        public void Unseat() => Unseat(false);

        /// <summary>player.gd:2128-2142 unseat: back on foot beside the seat; a fling throws you up and knocks you.</summary>
        public void Unseat(bool fling)
        {
            var v = SeatedIn;
            SeatedIn = null;
            Rb.isKinematic = false;
            Rb.detectCollisions = true;
            if (v != null && v.Valid)
            {
                if (!fling)
                    PlacedQuietly();
                Teleport(v.ExitPoint(this));
                Velocity = v.Velocity * 0.8f;
                if (fling)
                {
                    var vv = v.Velocity.LengthSquared() > 1e-6f ? Vec3.Normalize(v.Velocity) : Vec3.Zero;
                    Velocity += Vec3.UnitY * 7.0f + vv * 3.0f;
                    Knock(1.5);
                }
            }
            AngularVelocity = Vec3.Zero;
            LastV = Velocity;
        }

        /// <summary>The vehicle poses a seated rider (vehicle.gd:516-520 global_transform * seat).</summary>
        public void PoseSeated(Vec3 pos, Quat rot)
        {
            Position = pos;
            Rotation = rot;
        }

        /// <summary>player.gd:360-381: seated, {use} gets out (unless no_exit), the driver's {slap} is the vehicle's action,
        /// a passenger's {slap} shoves a crewmate and {grab}/{jump} paddles.</summary>
        void SeatedStep(int pressed)
        {
            var v = SeatedIn!;
            if (!v.Valid)
                Unseat(false);
            else if ((pressed & 8) != 0 && !(v.Data.TryGetValue("no_exit", out var ne) && ne is bool neb && neb))
                v.Remove(this, false);
            else if (v.Driver == this)
            {
                if ((pressed & 4) != 0)
                    v.Action();
            }
            else
            {
                if ((pressed & 4) != 0)
                    v.Shove(this);
                if ((pressed & 3) != 0)
                    v.Paddle(this);
            }
        }

        /// <summary>player.gd:2095-2116 _try_enter_vehicle: the nearest free driver seat within 2.6 m, else a free passenger seat.</summary>
        void TryEnterVehicle()
        {
            VehicleBody? best = null;
            double bd = 2.6;
            foreach (var v in Game.Vehicles())
            {
                if (!(v is VehicleBody vb) || vb.Driver != null || (vb.Data.TryGetValue("no_drive", out var nd) && nd is bool ndb && ndb))
                    continue;
                double d = Vec3.Distance(vb.Position, Position);
                if (d < bd)
                {
                    bd = d;
                    best = vb;
                }
            }
            if (best != null)
            {
                best.Enter(this);
                return;
            }
            bd = 2.6;
            foreach (var v in Game.Vehicles())
            {
                if (!(v is VehicleBody vb))
                    continue;
                double d = Vec3.Distance(vb.Position, Position);
                if (d < bd && vb.FreeSeat() >= 0)
                {
                    bd = d;
                    best = vb;
                }
            }
            best?.Enter(this);
        }

        // ------------------------------------------------------------------ the tick (player.gd:303-320)

        public override void Step(double dt)
        {
            StepBody(dt);
            AnimTick(dt);
        }

        /// <summary>player.gd:318 _animate(dt), after the step on every peer that draws the body (none on a dedicated
        /// server: Godot's _visual is null there): the clip choice and the state sounds.</summary>
        public readonly PlayerAnim Anim = new PlayerAnim();
        int _sndFlags;
        /// <summary>Server: seconds more this body is being put somewhere (into a seat, out of one), not moving there itself.</summary>
        double _placedT;
        /// <summary>NetFlags bit: put somewhere (<see cref="PlacedQuietly"/>).</summary>
        const int PlacedFlag = 32;
        /// <summary>Every peer: seconds more the body's own movement sounds are off (a little past the flag: a puppet's drawn position
        /// trails its flags).</summary>
        double _hush;

        /// <summary>The mode put you in a seat or stood you up from one: no sound for it on any peer (2026-12-21, the owner: "old
        /// Godot-era sound effects sitting and getting up"). A step under 3 m isn't taken for a teleport (PlayerAnim.SoundTick), so
        /// the hop onto a bar stool sounded as a crash at 50 m/s and a jump.</summary>
        public void PlacedQuietly() => _placedT = 0.5;

        /// <summary>The flags the choice reads. Climb / mantle are bits 30 / 29 here (PlayerBody.Kin), Godot's 32.</summary>
        public PlayerAnim.Flags AnimFlags => new PlayerAnim.Flags
        {
            Grab = (NetFlags & 1) != 0, Ko = (NetFlags & 2) != 0, Slap = (NetFlags & 4) != 0, Out = (NetFlags & 8) != 0,
            Seated = (NetFlags & 16) != 0, Climb = (NetFlags & ((1 << 30) | (1 << 29))) != 0, Platformer = (NetFlags & 128) != 0,
        };

        void AnimTick(double dt)
        {
            if (Game == null || Game.Roster == null || Game.Roster.Dedicated || !Valid)
                return;
            var pos = Position;
            var dvel = Anim.Tick(dt, pos, AnimFlags, AirGround, Meta.TryGetValue("anim_override", out var ov) ? ov as string : null, out double impact);
            _hush = (NetFlags & PlacedFlag) != 0 ? 0.3 : Math.Max(0.0, _hush - dt);
            if (impact > 0.0 && _hush <= 0.0)
                Audio.AudioSystem.Impact(pos, impact, 60.0);
            // player.gd:2296-2309: sounds from state changes (net_flags is what gets synced, so the same on every peer)
            int rise = NetFlags & ~_sndFlags & 0xFF;
            _sndFlags = NetFlags & 0xFF;
            var at = pos + Vec3.UnitY * 0.6f;
            if ((rise & 4) != 0)
                Audio.AudioSystem.At("slap", at, 0.9);
            if ((rise & 1) != 0)
                Audio.AudioSystem.At("grab", at, 0.6);
            if ((rise & 2) != 0)
                Audio.AudioSystem.At("oof", at, 1.0);
            if (dvel.Y > 3.5f && Anim.SndV.Y > 3.0f && (NetFlags & 16) == 0 && _hush <= 0.0)
                Audio.AudioSystem.At("jump", pos, 0.55);
        }

        /// <summary>player.gd:2372-2374 _air_pose's ray: 1.05 m down from the drawn body on layers 1 | 2.</summary>
        bool AirGround()
        {
            var at = DrawnPosition;
            return Game.Physics.Ray(at, at - Vec3.UnitY * 1.05f, 1u | 2u, new[] { Eid }) != null;
        }

        void StepBody(double dt)
        {
            _frame++;
            _placedT = Math.Max(0.0, _placedT - dt);
            if (Puppet)
            {
                if (!PredictedLocally)
                    base.Step(dt);
                return;
            }
            if (Kin && Game is GameSession && SeatedIn == null)
            {
                KinServerStep();
                return;
            }
            ServerStep(dt);
            int nf = (GrabTarget != null ? 1 : 0) | (Knocked > 0 ? 2 : 0) | (SlapAnim > 0 ? 4 : 0) | (Eliminated ? 8 : 0) | (SeatedIn != null ? 16 : 0)
                | (Feel("shadow") ? 64 : 0) | (Feel("jump") ? 128 : 0) | (_placedT > 0.0 ? PlacedFlag : 0);
            var shown = GrabTarget ?? GrabCand;
            if (shown != null)
                nf |= shown.Eid << 8;
            NetFlags = nf;
        }

        /// <summary>The mode's movement profile row (player.gd:974-975).</summary>
        MoveProfile Prof() => Profiles.MoveOf(Game is GameSession gs && gs.Mode != null ? gs.Mode.MoveProfile : null);

        /// <summary>player.gd:895-902 feel(part).</summary>
        public bool Feel(string part)
        {
            if (Meta.TryGetValue("feel_off", out var fo) && fo is System.Collections.IList l && l.Contains(part))
                return false;
            return !(Game is GameSession gs && gs.Mode != null && gs.Mode.FeelOff.Contains(part));
        }

        double Mod(string k, double dflt = 1.0) => Mods.TryGetValue(k, out var v) ? v : dflt;

        /// <summary>player.gd:321-590 _server_step (the step 4 part; hands in Hands.cs).</summary>
        void ServerStep(double dt)
        {
            var inp = Game.Inputs.TryGetValue(PeerId, out var i0) ? i0 : default;
            bool hasInput = Game.Inputs.ContainsKey(PeerId);
            LastInput = inp;
            var m = inp.Move;
            int b = (int)inp.Held & ButtonMask;
            bool hasA = hasInput && inp.Aim.LengthSquared() > 0f;
            if (hasA)
            {
                Aim = inp.Aim;
                var af = new Vec3(Aim.X, 0, Aim.Z);
                if (af.Length() > 0.1f)
                    AimFlat = Vec3.Normalize(af);
            }
            else
            {
                Aim = Facing;
                AimFlat = Facing;
            }
            HandsInput(inp, hasInput);
            int pressed = Edges(inp, hasInput, b) & ButtonMask;
            LastPressed = pressed;
            _prevButtons = b;
            if (Frozen)
            {
                m = Vec2.Zero;
                b = 0;
                pressed = 0;
            }
            var mv = new Vec3(m.X, 0, m.Y);
            // (mods lag / sway: _modded, player.gd:592-610: a later step)
            Knocked = Math.Max(Knocked - dt, 0.0);
            SlapImmune = Math.Max(SlapImmune - dt, 0.0);
            if (_slapKo && Knocked <= 0.0)
            {
                _slapKo = false;
                SlapImmune = KnockImmune;
            }
            SlapCooldown = Math.Max(SlapCooldown - dt, 0.0);
            SlapAnim = Math.Max(SlapAnim - dt, 0.0);
            HandsTimers(dt);
            if (SeatedIn != null)
            {
                SeatedStep(pressed);   // (player.gd:360-381: seated, the vehicle poses you)
                SendHand();   // (player.gd:381)
                return;
            }

            // Getting hit hard knocks you over (player.gd:380-399).
            var vel = Velocity;
            var dvv = vel - LastV - _crispDv;
            _crispDv = Vec3.Zero;
            double riseDv = dvv.Y;
            _ownAirT = Math.Max(_ownAirT - dt, 0.0);
            if (dvv.Y > 0f)
                dvv.Y = 0f;   // (no mode in the port sets fall_knock yet)
            double dv = dvv.Length();
            LastV = vel;
            if (dv > 9.0 && Knocked <= 0.0)
                Knock(1.0);

            var ground = Ground();
            Upright();
            if (Knocked <= 0.0)
            {
                var pf = Prof();
                var av = AngularVelocity;
                // Self-righting spring on pitch/roll only (player.gd:404-407). TUNE: Jolt values 1400 / 140.
                var up = Up;
                ApplyTorque(Vec3.Cross(up, Vec3.UnitY) * (float)(1400.0 * Mod("upright")) - new Vec3(av.X, 0, av.Z) * 140f);
                var hauled = GrabTarget as EntityBase;
                if (hauled != null && hauled.Valid && hauled.Meta.ContainsKey("haul"))
                {
                    // Ropes (player.gd:408-413): keep facing the rope and walk backwards while you pull.
                    var to = ToGlobal(hauled, GrabLocal) - Position;
                    to.Y = 0f;
                    if (to.Length() > 0.1f)
                        Facing = Vec3.Normalize(to);
                }
                else if ((FaceAim || pf.Turn == "aim" || GrabTarget != null) && hasA)
                    Facing = AimFlat;
                else if (mv.LengthSquared() > 0.01f)
                    Facing = Vec3.Normalize(mv);
                var fwd = Forward;
                fwd.Y = 0f;
                if (fwd.LengthSquared() > 0.01f)
                {
                    double err = SignedAngleY(Vec3.Normalize(fwd), Facing);
                    double tm = pf.TurnMax;
                    float wy = (float)GdMath.Lerp(av.Y, GdMath.Clamp(err * pf.TurnGain, -tm, tm), 0.5 * Mod("turn"));
                    AngularVelocity = new Vec3(av.X, wy, av.Z);
                }
                double spd = pf.Walk * (GrabTarget != null ? CarrySpeed() : 1.0) * Mod("speed") * Mod("boost");
                if ((b & 16) != 0 && (GrabTarget == null || CarrySprint()) && ground != null)
                    spd *= pf.Sprint;
                if ((pf.Strafe < 1.0 || pf.Back < 1.0) && mv.LengthSquared() > 0.01f && hasA)
                {
                    double fa = Vec3.Dot(Vec3.Normalize(mv), AimFlat);
                    spd *= fa >= 0.0 ? GdMath.Lerp(pf.Strafe, 1.0, fa) : GdMath.Lerp(pf.Strafe, pf.Back, -fa);
                }
                var hv = new Vec3(vel.X, 0, vel.Z);
                if (ground is RayHit gh && gh.Entity is EntityBase gb && !(gb is PlayerBody) && !gb.Freeze)
                {
                    var bv = gb.Velocity + Vec3.Cross(gb.AngularVelocity, Position - gb.Position);
                    hv -= new Vec3(bv.X, 0, bv.Z);
                }
                double accel = pf.Accel * Mod("grip");
                bool crisp = pf.TFull > 0.0 && Mod("grip") >= 1.0;
                if (ground == null)
                    accel = Parkour ? PkAirAccel : AirAccel;
                else if (ground is RayHit sh && sh.Slippery)
                {
                    accel = 0.8;   // player.gd:445-447: slippery ground (a level collider with World.SlipperyGround)
                    crisp = false;
                }
                _jumpCd = Math.Max(_jumpCd - dt, 0.0);
                _jumpBuf = Math.Max(_jumpBuf - dt, 0.0);
                if ((pressed & 1) != 0)
                    _jumpBuf = JumpBufferT;
                _airT = (ground != null || FeetGround()) ? 0.0 : _airT + dt;
                bool slick = (ground == null && _airT > 0.05) || _jumpCd > 0.0 || (Parkour && vel.Y < -2f);
                if (crisp && ground != null && (mv.LengthSquared() > 0.01f || hv.Length() > 0.3f))
                    slick = true;
                SetSlick(slick);
                // (crisp rows: _crisp_push, CrispMove in core: the shooter/platformer step; parkour: phase 4)
                var push = (mv * (float)spd - hv) * (float)(accel * Rb.mass);
                bool pkGround = (ground != null || _airT <= 0.0) && !_pkRise;
                AirKindStep(pkGround, riseDv);
                if (Feel("jump") && _airKind != AirLaunch)
                {
                    bool takeoff = _jumpBuf > 0.0 && _jumpCd <= 0.0 && _airT <= CoyoteT;
                    if (pkGround)
                        _airCap = hv.Length();
                    if (!pkGround || takeoff)
                        push = PkAir(mv, hv, spd, dt);
                    else if (ground == null)
                        push = (mv * (float)spd - hv) * (float)(pf.Accel * Mod("grip") * Rb.mass);
                    PkVertical(Parkour || inp.Human ? b : (b | 1), pkGround, dt);
                }
                if (mv.LengthSquared() > 0.01f)
                    push = Unwall(push);
                ApplyCentralForce(push);
                if (_jumpBuf > 0.0 && _jumpCd <= 0.0 && _airT <= CoyoteT)
                    DoJump(ground == null);
            }
            else
            {
                SetSlick(false);
                _airKind = AirLaunch;
                _pkRise = false;
            }
            HandsStep(inp, hasInput, b, pressed, dt);
            SendHand();   // (player.gd:587: the holder's screen hears what the hands are doing)
        }

        /// <summary>player.gd:626-647 _edges: presses this tick from the press counters (or the plain edge).</summary>
        int Edges(InputFrame inp, bool hasInput, int b)
        {
            int raw = b & ~_prevButtons;
            bool hasPc = HasPc(inp, hasInput);
            if (!hasPc)
            {
                _lastPc = -1;
                return raw;
            }
            int pc = inp.PressCounters;
            if (_lastPc < 0)
            {
                _lastPc = pc;
                Array.Clear(_pcPend, 0, _pcPend.Length);
                return raw;
            }
            int[] bits = { 2, 4, 8, 1, 64 };
            int outb = raw & (16 | 32);
            for (int i = 0; i < bits.Length; i++)
            {
                int n = (((pc >> (i * 4)) - (_lastPc >> (i * 4))) & 15) + _pcPend[i];
                _pcPend[i] = 0;
                if (n > 0)
                {
                    outb |= bits[i];
                    _pcPend[i] = Math.Min(n - 1, 2);
                }
            }
            _lastPc = pc;
            return outb;
        }

        // ------------------------------------------------------------------ helpers (player.gd:819-1053)

        /// <summary>Godot -global_basis.z.</summary>
        public Vec3 Forward => transform.forward.ToGd();
        /// <summary>Godot global_basis.y.</summary>
        public Vec3 Up => transform.up.ToGd();

        /// <summary>Vector3.signed_angle_to(to, UP) for flat unit vectors (counter-clockwise from above = +).</summary>
        static double SignedAngleY(Vec3 a, Vec3 b)
        {
            double cross = a.Z * b.X - a.X * b.Z;   // (a x b) . +Y
            return Math.Atan2(cross, Vec3.Dot(a, b));
        }

        static readonly int[] Self = new int[1];

        /// <summary>player.gd:819-827 _ground: the centre ray 1.1 m down.</summary>
        public RayHit? Ground()
        {
            Self[0] = Eid;
            var p = Position;
            return Game.Physics.Ray(p, p + new Vec3(0, -1.1f, 0), ~ClimbLayer, Self);
        }

        /// <summary>player.gd:830-841 _feet_ground: four rays round the feet, normal.y &gt; 0.6.</summary>
        bool FeetGround()
        {
            Self[0] = Eid;
            var p = Position;
            for (int i = 0; i < 4; i++)
            {
                var o = i == 0 ? new Vec3(FeetR, 0, 0) : i == 1 ? new Vec3(-FeetR, 0, 0) : i == 2 ? new Vec3(0, 0, FeetR) : new Vec3(0, 0, -FeetR);
                var a = p + o;
                var h = Game.Physics.Ray(a, a + new Vec3(0, -1.1f, 0), ~ClimbLayer, Self);
                if (h != null && h.Value.Normal.Y > 0.6f)
                    return true;
            }
            return false;
        }

        /// <summary>player.gd:846-869 _unwall: drop the part of the walk force into a static wall.</summary>
        Vec3 Unwall(Vec3 f)
        {
            var fl = new Vec3(f.X, 0, f.Z);
            if (fl.LengthSquared() < 1f)
                return f;
            var dir = Vec3.Normalize(fl);
            Self[0] = Eid;
            var p = Position;
            for (int i = 0; i < 3; i++)
            {
                var a = p + new Vec3(0, -0.5f + 0.5f * i, 0);
                var hit = Game.Physics.Ray(a, a + dir * 0.55f, CollisionMask, Self);
                if (hit == null)
                    continue;
                var n = hit.Value.Normal;
                var c = hit.Value.Entity;
                if (Math.Abs(n.Y) > 0.4f || !(c == null || c.Freeze))
                    continue;
                n.Y = 0f;
                n = GdVec.Normalized(n);
                float d = Vec3.Dot(f, n);
                if (d < 0f)
                    f -= n * d;
                return f;
            }
            return f;
        }

        /// <summary>player.gd:872-892 _jump.</summary>
        void DoJump(bool coyote)
        {
            var v = Velocity;
            if (coyote && v.Y < 0f)
            {
                v.Y = 0f;
                Velocity = v;
            }
            double up = Jump;
            if (Feel("jump"))
            {
                var pf = Prof();
                double run = GdMath.Clamp((new Vec2(v.X, v.Z).Length() - pf.Walk) / (pf.Walk * (pf.Sprint - 1.0)), 0.0, 1.0);
                up = PlayerConsts.PkJump + PlayerConsts.PkJumpRun * run;
                _pkRise = true;
            }
            _airKind = AirJump;
            _jumpFrame = _frame;
            ApplyCentralImpulse(new Vec3(0, (float)(up * Rb.mass), 0));
            _jumpBuf = 0.0;
            _jumpCd = JumpCd;
            _airT = CoyoteT + 1.0;
            SetSlick(true);
        }

        /// <summary>player.gd:909-926 _air_kind_step.</summary>
        void AirKindStep(bool onGround, double riseDv)
        {
            if (onGround)
                _airKind = AirNone;
            else if (_airKind == AirNone)
                _airKind = Velocity.Y > 1f ? AirLaunch : AirFall;
            else if (_airKind != AirLaunch && riseDv > 0.05 && _frame - _jumpFrame > 2)
                _airKind = AirLaunch;
            if (_airKind == AirLaunch)
            {
                _pkRise = false;
                _ownAirT = 0.0;
            }
            else if (_airKind != AirNone)
                _ownAirT = 0.25;
        }

        /// <summary>player.gd:929-959 _upright: pitch and roll locked while you're up (Rigidbody rotation constraints).</summary>
        void Upright()
        {
            if (AxisLock)
            {
                _upOwn = false;
                return;   // (axis lock: Rb.constraints FreezeRotation, PlayerBody.Hull.cs)
            }
            if (Freeze)
            {
                _upOwn = false;
                return;
            }
            bool heldPerson = GrabTarget is PlayerBody;
            bool lockOn = Feel("upright") && Knocked <= 0.0 && Vehicle == null && !Eliminated && Mod("upright") >= 1.0
                && Grabbers == 0 && !heldPerson;
            if (!_upOwn)
            {
                if (!lockOn)
                    return;
                if (Math.Acos(GdMath.Clamp(Up.Y, -1.0, 1.0)) > 0.5)
                    return;   // still getting up: the spring does the first part
                _upOwn = true;
            }
            if (!lockOn)
            {
                _upOwn = false;
                Rb.constraints = RigidbodyConstraints.None;
                return;
            }
            double tilt = Math.Acos(GdMath.Clamp(Up.Y, -1.0, 1.0));
            if (tilt > 0.001)
            {
                var f = Forward;
                f.Y = 0f;
                if (f.LengthSquared() < 0.0001f)
                    f = Facing;
                f = Vec3.Normalize(f);
                Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-f.X, -f.Z));
                var av = AngularVelocity;
                AngularVelocity = new Vec3(0, av.Y, 0);
            }
            Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        /// <summary>player.gd:962-971 _pk_air.</summary>
        Vec3 PkAir(Vec3 mv, Vec3 hv, double walk, double dt)
        {
            var pf = Prof();
            double cap = GdMath.Clamp(_airCap, walk, walk * pf.Sprint);
            Vec3 want = mv.LengthSquared() > 0.01f
                ? GdVec.MoveToward(hv, mv * (float)cap, (float)(pf.AirSteer * dt))
                : GdVec.MoveToward(hv, Vec3.Zero, (float)(PkAirDrag * dt));
            return (want - hv) * (float)(Rb.mass / dt);
        }

        /// <summary>player.gd:1026-1053 _pk_vertical.</summary>
        void PkVertical(int b, bool onGround, double dt)
        {
            var v = Velocity;
            double vy = v.Y;
            if (_pkRise)
            {
                if (vy <= 0.0)
                    _pkRise = false;
                else if ((b & 1) == 0)
                {
                    _pkRise = false;
                    if (vy > PlayerConsts.PkJumpCut)
                    {
                        v.Y = (float)PlayerConsts.PkJumpCut;
                        Velocity = v;
                        vy = PlayerConsts.PkJumpCut;
                    }
                }
            }
            if (onGround && !_pkRise)
                return;
            double g = Rb.useGravity ? -Physics.gravity.y : 0.0;
            if (g <= 0.0)
                return;
            double k = PlayerConsts.PkGUp;
            if (Math.Abs(vy) < PlayerConsts.PkApexV && (b & 1) != 0)
                k = PlayerConsts.PkGApex;
            else if (vy < 0.0)
                k = PlayerConsts.PkGFall;
            double nvy = Math.Max(vy - g * k * dt, -PlayerConsts.PkFallMax);
            ApplyCentralForce(new Vec3(0, (float)(((nvy - vy) / dt + g) * Rb.mass), 0));
        }

        /// <summary>player.gd:1132-1142 _set_slick: friction off while airborne.</summary>
        void SetSlick(bool on)
        {
            if (on == _airSlick)
                return;
            _airSlick = on;
            _mat.dynamicFriction = on ? 0f : Friction;
            _mat.staticFriction = on ? 0f : Friction;
        }

        /// <summary>The lab's _place (profile_lab.gd:270-283): a transform looking along +x, everything reset.</summary>
        public void LabPlace(Vec3 at)
        {
            Position = at;
            Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(-Math.PI / 2));   // looking_at(+x)
            AngularVelocity = Vec3.Zero;
            Velocity = Vec3.Zero;
            LastV = Vec3.Zero;
            Knocked = 0.0;
            Eliminated = false;
            Frozen = false;
            Mods.Clear();
            Facing = new Vec3(1, 0, 0);
            AimFlat = Facing;
        }
    }
}
