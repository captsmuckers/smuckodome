using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// player.gd's hands on the dynamic body (port/PHASE2.md 2.4, step 5), server side, ported unchanged: the grab state
    /// machine of _server_step (player.gd:497-590), tap-to-keep and the place ghost (_kept_step, place_plan, set_down),
    /// the candidate pick (human, and the legacy one for bots/labs), the carry spring with the weight classes
    /// (_carry, :1550-1636), throws (throw, _throw_legacy, throw_landing), the slap, and the "you and what you hold
    /// stop colliding" exceptions. Not yet: the camera crosshair arc (scripts/aim.gd cam_point / launch_dir: a throw
    /// with a camera origin lobs along the aim like a camera-less one: TODO aim.gd), tape and use-held, tools and ropes
    /// (haul), vehicles, the hand state message (_send_hand) and the feedback message to the client (_c_feedback: the
    /// words are kept in FbLog). scripted = !InputFrame.Human (Core: InputSanitize.FromWire and InputSampler set it).
    /// </summary>
    public sealed partial class PlayerBody
    {
        // ------------------------------------------------------------------ hands tuning (player.gd:24-61)
        public const double Strength = 420.0;
        public const double PlayerGrabLimit = 3.5;
        public const double PlayerGrabImmune = 2.0;
        public const double Reach = 2.0;
        public const double Tap = 0.35;
        public const int TapTicks = 21;
        public const double HoldDrop = 0.4;
        public const int GhostOkFrames = 3;
        public const double PlaceGrip = 0.6;
        public const double CatchSpeed = 2.5;
        public const double CatchBonus = 1.0;
        public const double CatchTtc = 0.3;
        public const double CamOriginMax = 18.0;
        public const double NocollideAfter = 0.3;
        public const double HoldGap = 0.15;
        public const double HoldMin = 0.7;
        public const double HoldMax = 1.6;
        public const double LiftNeutral = -0.35;
        public const double LiftGain = 0.9;
        public const double LiftMin = -0.35;
        public const double LiftMax = 0.8;
        public const double CenterGripKg = 8.0;
        public const double CenterGripT = 0.15;
        public const double ChargeT = 0.6;
        public const double ThrowMin = 3.5;
        public const double ThrowMax = 15.0;
        public const double ThrowTdSlack = 0.1;
        public const double PlaceReach = 3.0;
        public const double RotStep = Math.PI / 4.0;
        /// <summary>player.gd:59 CARRY_CLASSES: [below kg, spring wn, move speed].</summary>
        public static readonly double[][] CarryClasses = { new[] { 8.0, 24.0, 1.0 }, new[] { 25.0, 16.0, 0.85 }, new[] { 1e9, 10.0, 0.6 } };
        public const double CarrySpeedOther = 0.7;
        public const double CarrySpeedOver = 0.4;
        public const double DragSupport = 0.8;
        public const double DragPull = 0.55;
        /// <summary>player.gd:121 party_strength: labs use the real multiplayer strength even alone.</summary>
        public static bool PartyStrength;

        // ------------------------------------------------------------------ state (player.gd:146-218)
        public IEntity? GrabTarget { get; private set; }
        public IEntity? GrabCand { get; private set; }
        public Vec3 GrabLocal;
        public double GrabTime;
        public double GrabYaw;
        public bool GrabLock;
        /// <summary>0 none, 1 just grabbed (button down), 2 holding (held past TAP), 3 kept in your hands.</summary>
        public int GrabMode;
        public double Charge = -1.0;
        public bool Scripted;
        public double GrabImmune;
        public Vec3 CamO;
        public bool HasCam;
        public readonly List<string> FbLog = new List<string>();
        public int FbN;
        double _gpress = -1.0;
        Plan? _plan;
        int _planOkRun;
        double _heldFrac = -1.0;
        long _heldTick = -10;
        readonly Dictionary<EntityBase, double> _nocol = new Dictionary<EntityBase, double>();
        readonly HashSet<EntityBase> _exc = new HashSet<EntityBase>();

        /// <summary>A place plan (place_plan's dictionary): xf = Pos + Rot.</summary>
        public sealed class Plan
        {
            public Vec3 Pos;
            public Quat Rot = Quat.Identity;
            public bool Ok;
            public string Why = "";
            /// <summary>The carried thing's box in its own frame (place_plan's "box": the ghost's size).</summary>
            public SmuckoDome.Core.Gd.Aabb Box;
        }

        public int Grabbers => GrabbersOf(this);
        static int GrabbersOf(EntityBase t) => t.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
        static int GrabbersOr1(EntityBase t) => t.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 1;

        /// <summary>inp.has("pc") / has("gd") / has("td"): a human frame carrying press counters (an old client or
        /// lab.gd's "real" timeline sends none: all zero).</summary>
        static bool HasPc(InputFrame inp, bool hasInput) => hasInput && inp.Human && (inp.PressCounters != 0 || inp.GrabFrames != 0 || inp.ThrowFrames != 0);

        /// <summary>player.gd:612-615 strength: solo players get double (not with PartyStrength), times mods "strength".</summary>
        public double StrengthNow() => Strength * (!PartyStrength && Game.Roster.Players.Count <= 1 ? 2.0 : 1.0) * Mod("strength");

        // ------------------------------------------------------------------ the step parts

        /// <summary>player.gd:332-338: the camera origin (input "o") when it is finite and near.</summary>
        void HandsInput(InputFrame inp, bool hasInput)
        {
            HasCam = false;
            var o = inp.CamOrigin;
            if (hasInput && float.IsFinite(o.X) && float.IsFinite(o.Y) && float.IsFinite(o.Z) && Vec3.Distance(o, Position) <= CamOriginMax)
            {
                CamO = o;
                HasCam = true;
            }
        }

        void HandsTimers(double dt)
        {
            GrabImmune = Math.Max(GrabImmune - dt, 0.0);
            TickNocol(dt);
            GrabCand = null;
        }

        /// <summary>player.gd:497-590, the hands part of _server_step.</summary>
        void HandsStep(InputFrame inp, bool hasInput, int b, int pressed, double dt)
        {
            // Someone has hold of you: mash jump to wriggle free sooner.
            if ((pressed & 1) != 0 && Grabbers > 0)
                foreach (var kv in Game.PlayersByPeer)
                    if (kv.Value is PlayerBody q && q.Valid && ReferenceEquals(q.GrabTarget, this))
                        q.GrabTime += 0.6;

            Scripted = !(hasInput && inp.Human);
            bool hasGd = HasPc(inp, hasInput);
            if (GrabTarget != null && !GrabTarget.Valid)
                GrabTarget = null;
            if (GrabTarget == null)
            {
                GrabMode = 0;
                Charge = -1.0;
                _gpress = -1.0;
            }
            if ((b & 2) == 0)
                GrabLock = false;
            if (GrabTarget != null && Knocked > 0.0)
                Release();
            else if (GrabTarget != null)
            {
                if (GrabMode != 3 && Charge >= 0.0 && !Scripted)
                {
                    // winding up a throw: it stays in your hands until you throw
                }
                else if (GrabMode == 1)
                {
                    if ((b & 2) == 0)
                    {
                        if (Scripted || HoldOnly(GrabTarget))
                            Release();
                        else
                            GrabMode = 3;
                    }
                    else if (Scripted || GrabTime > Tap)
                        GrabMode = 2;
                }
                else if (GrabMode == 2 && (b & 2) == 0)
                {
                    if (!Scripted && !HoldOnly(GrabTarget) && (hasGd ? inp.GrabFrames : 9999) <= TapTicks)
                        GrabMode = 3;   // the client timed it: it was a tap
                    else
                        Release();
                }
                else if (GrabMode == 3)
                {
                    if (Scripted)
                    {
                        if ((pressed & 2) != 0)
                            PutDown();
                    }
                    else
                        KeptStep(inp, hasGd, b, pressed, dt);
                }
            }
            else if (((b & 2) != 0 || (pressed & 2) != 0) && Knocked <= 0.0 && !GrabLock)
            {
                var c = GrabCandidate();
                if (c != null && ((b & 2) != 0 || !HoldOnly(c)))
                    DoGrab(c);
            }
            if (GrabTarget != null && Scripted)
                Carry(dt);   // bots/labs: the old order (carry, then act)
            if (GrabTarget != null && GrabTarget.Meta.ContainsKey("tool"))
            {
                // player.gd:551-554: a held tool (a hose, the tug rope) routes Slap/Throw to the mode every tick it is
                // held down; it is never thrown.
                if ((b & 4) != 0 && Game is GameSession gt && gt.Mode != null)
                    gt.Mode.OnTool(this, GrabTarget, dt);
                if (GrabTarget != null && !Scripted)
                    Carry(dt);
            }
            else if (GrabTarget != null)
            {
                if (Scripted)
                {
                    if ((pressed & 4) != 0)
                        ThrowLegacy();
                    else if ((pressed & 8) != 0)
                        UseHeld();   // player.gd:559-560 (_use_allowed: see UseHeld)
                }
                else
                {
                    if ((pressed & 4) != 0 && Charge < 0.0)
                        Charge = 0.0;
                    if (Charge >= 0.0)
                    {
                        if ((b & 4) != 0)
                            Charge += dt;
                        else
                        {
                            double ch = Charge;
                            if (hasGd)
                                ch = Math.Min(inp.ThrowFrames / 60.0, Charge + ThrowTdSlack);
                            Throw(GdMath.Clamp(ch / ChargeT, 0.0, 1.0));
                        }
                    }
                    if (GrabTarget != null && (pressed & (32 | 64)) != 0)
                        GrabYaw += RotStep;
                    if (GrabTarget != null && (pressed & 8) != 0)
                        UseHeld();   // player.gd:575-576
                    if (GrabTarget != null)
                        Carry(dt);   // after throwing/placing, so a thrown thing doesn't get this tick's carry force
                }
            }
            else
            {
                if (Knocked <= 0.0)
                    GrabCand = GrabCandidate();
                if ((pressed & 4) != 0 && SlapCooldown <= 0.0 && Knocked <= 0.0)
                    Slap();
                else if ((pressed & 8) != 0 && Knocked <= 0.0)
                    TryEnterVehicle();   // player.gd:585-586
            }
        }

        // ------------------------------------------------------------------ use held + tape (S-TAPE-02)

        /// <summary>player.gd:1971-1988 _use_held: a mode can take Use-while-holding over (Mode.OnUseHeld, e.g. Duct Tape
        /// Bridge); otherwise, with the mode's AllowTape: set it down at the ghost and tape it to what it lands on, or tape
        /// it where it is. (_use_allowed = allow_tape or the mode has on_use_held: every Unity mode has the virtual, whose
        /// default returns false, so the check is the same as doing nothing here.)</summary>
        void UseHeld()
        {
            var t = GrabTarget as EntityBase;
            if (t == null || !(Game is GameSession gs) || gs.Mode == null)
                return;
            if (gs.Mode.OnUseHeld(this, t))
                return;
            if (!gs.Mode.AllowTape || !t.Valid || !ReferenceEquals(t, GrabTarget) || t is PlayerBody)
                return;
            if (!Scripted)
            {
                var pl = PlacePlan(t);
                if (pl != null && pl.Ok)
                {
                    SetDown(t, pl.Pos, pl.Rot);
                    GrabLock = true;
                    TapeIt(t, false);
                    return;
                }
            }
            TapeIt(t, true);
        }

        /// <summary>player.gd:2019-2040 _tape: weld t to the nearest body touching it; nothing new to tape it to = rip
        /// the tape already on it (if rip).</summary>
        void TapeIt(EntityBase t, bool rip)
        {
            if (t is PlayerBody)
                return;
            double rad = t is PropBody pr ? pr.Radius : 0.6;
            EntityBase? best = null;
            double bd = 1e9;
            foreach (var c in Query(t.Position, (float)(rad + 0.3)))
            {
                if (ReferenceEquals(c, t) || c is PlayerBody || Game.TapedTogether(t, c))
                    continue;
                double d = Vec3.Distance(c.Position, t.Position);
                if (d < bd)
                {
                    bd = d;
                    best = c;
                }
            }
            if (best == null)
            {
                if (rip && t.Meta.TryGetValue("taped", out var tp) && GdVar.Int(tp) > 0)
                    Game.Untape(t, PeerId);
                else if (rip)
                    Game.Announce("Nothing to tape it to!");
                return;
            }
            Game.Tape(t, best, PeerId);
        }

        /// <summary>player.gd:650-675 _kept_step.</summary>
        void KeptStep(InputFrame inp, bool hasGd, int b, int pressed, double dt)
        {
            UpdatePlan();
            if ((pressed & 2) != 0)
            {
                if (Charge >= 0.0)
                {
                    Charge = -1.0;
                    _gpress = -2.0;
                }
                else if (_gpress == -1.0)
                    _gpress = 0.0;
            }
            if (_gpress == -2.0)
            {
                if ((b & 2) == 0)
                    _gpress = -1.0;
                return;
            }
            if (_gpress < 0.0)
                return;
            if ((b & 2) != 0)
                _gpress += dt;
            double held = hasGd ? inp.GrabFrames / 60.0 : _gpress;
            if ((b & 2) != 0)
            {
                if (held >= HoldDrop)
                    DropHere();
                return;
            }
            _gpress = -1.0;
            if (held >= HoldDrop)
                DropHere();
            else
                TapPlace();
        }

        /// <summary>player.gd:678-683 _update_plan.</summary>
        void UpdatePlan()
        {
            if (Charge >= 0.0)
                return;
            _plan = PlacePlan();
            _planOkRun = _plan != null && _plan.Ok ? _planOkRun + 1 : 0;
        }

        /// <summary>player.gd:686-687 ghost_ok.</summary>
        public bool GhostOk() => _plan != null && _plan.Ok && _planOkRun >= GhostOkFrames;
        public Plan? CurrentPlan => _plan;

        /// <summary>player.gd:690-703 _tap_place.</summary>
        void TapPlace()
        {
            var t = (EntityBase)GrabTarget!;
            if (GrabbersOr1(t) > 1 || _plan == null)
            {
                Release();
                if (GrabbersOf(t) == 0)
                    t.Velocity = Velocity * 0.5f;
                GrabLock = true;
                return;
            }
            if (GhostOk())
            {
                SetDown(t, _plan.Pos, _plan.Rot);
                GrabLock = true;
            }
            else
                Feedback(_plan.Why != "" ? _plan.Why : "No room");
        }

        /// <summary>player.gd:706-711 _drop_here.</summary>
        void DropHere()
        {
            var t = GrabTarget as EntityBase;
            Release();
            if (t != null && t.Valid && GrabbersOf(t) == 0)
                t.Velocity = Velocity * 0.5f;
            GrabLock = true;
        }

        /// <summary>player.gd:716-722 _hold_only: people, ropes, and what everyone holding it can't lift.</summary>
        bool HoldOnly(IEntity? t)
        {
            if (t == null || !t.Valid)
                return false;
            if (t is PlayerBody || t.Meta.ContainsKey("haul"))
                return true;
            return t.Mass * 9.8 > LiftCap(t);
        }

        /// <summary>player.gd:725-735 _lift_cap.</summary>
        double LiftCap(IEntity t)
        {
            double cap = 0.0;
            bool meIn = false;
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody q && q.Valid && ReferenceEquals(q.GrabTarget, t))
                {
                    cap += q.StrengthNow();
                    meIn |= ReferenceEquals(q, this);
                }
            if (!meIn)
                cap += StrengthNow();
            return cap;
        }

        /// <summary>player.gd:742-760 _tick_nocol: you and what you let go collide again NOCOLLIDE_AFTER later.</summary>
        void TickNocol(double dt)
        {
            if (_nocol.Count == 0)
                return;
            var keys = new List<EntityBase>(_nocol.Keys);
            foreach (var t in keys)
            {
                if (t == null || !t.Valid)
                {
                    _nocol.Remove(t!);
                    _exc.Remove(t!);
                    continue;
                }
                if (ReferenceEquals(t, GrabTarget))
                {
                    _nocol.Remove(t);
                    continue;
                }
                _nocol[t] -= dt;
                if (_nocol[t] <= 0.0)
                {
                    _nocol.Remove(t);
                    Collide(t, true);
                    _exc.Remove(t);
                }
            }
        }

        /// <summary>This body has its own collision exception with t (a thing held, or just let go of): the casino's fair-play
        /// guard (CasinoFair) leaves that pair alone when it drops its own.</summary>
        public bool OwnsException(EntityBase t) => _exc.Contains(t);

        /// <summary>Labs: who a grab would pick right now (player.gd _grab_candidate).</summary>
        public EntityBase? LabGrabCandidate() => GrabCandidate();

        /// <summary>add/remove_collision_exception_with both ways: Physics.IgnoreCollision for every collider pair.</summary>
        void Collide(EntityBase t, bool on)
        {
            var mine = GetComponentsInChildren<Collider>();
            var theirs = t.GetComponentsInChildren<Collider>();
            foreach (var a in mine)
                foreach (var c in theirs)
                    UnityEngine.Physics.IgnoreCollision(a, c, !on);
        }

        /// <summary>player.gd:763-767 _aim_eye: the camera ray where it passes `from`.</summary>
        Vec3 AimEye(Vec3 from)
        {
            if (!HasCam || Scripted)
                return from;
            return CamO + Aim * Math.Max(0f, Vec3.Dot(from - CamO, Aim));
        }

        /// <summary>player.gd:772-783 _hold_point.</summary>
        public Vec3 HoldPoint(EntityBase t, Vec3 gp)
        {
            if (Scripted || t.Meta.ContainsKey("haul"))
                return Position + Facing * 0.9f + Vec3.UnitY * 0.45f;
            var box = LocalBox(t);
            var bs = box.Size;
            var bx = Vec3.Transform(Vec3.UnitX, t.Rotation);
            var by = Vec3.Transform(Vec3.UnitY, t.Rotation);
            var bz = Vec3.Transform(Vec3.UnitZ, t.Rotation);
            double depth = (Math.Abs(Vec3.Dot(Facing, bx)) * bs.X + Math.Abs(Vec3.Dot(Facing, by)) * bs.Y + Math.Abs(Vec3.Dot(Facing, bz)) * bs.Z) * 0.5;
            double dist = GdMath.Clamp(0.45 + depth + HoldGap, HoldMin, HoldMax);
            double lift = GdMath.Clamp((Aim.Y - LiftNeutral) * LiftGain, LiftMin, LiftMax);
            var centre = ToGlobal(t, box.Position + box.Size * 0.5f);
            return Position + Facing * (float)(dist + Vec3.Dot(gp - centre, Facing)) + Vec3.UnitY * (float)(0.45 + lift);
        }

        public static Vec3 ToGlobal(EntityBase t, Vec3 local) => t.Position + Vec3.Transform(local, t.Rotation);
        public static Vec3 ToLocal(EntityBase t, Vec3 global) => Vec3.Transform(global - t.Position, Quat.Inverse(t.Rotation));

        /// <summary>player.gd:786-797 _feedback (the word on the owner's screen comes with the HUD; kept in FbLog).</summary>
        void Feedback(string word)
        {
            if (PeerId == Game.Net.MyId)
                Fx?.Flash();   // (player.gd:810: a bonk on red pulses the ghost; a remote client's needs the _c_feedback message)
            FbLog.Add(word);
            FbN += 1;
            if (FbLog.Count > 64)
                FbLog.RemoveAt(0);
        }

        // ------------------------------------------------------------------ candidates (player.gd:1410-1486)

        static double SizeOf(EntityBase c) => c is PlayerBody ? 0.4 : (c is PropBody p ? p.Radius : 0.5);

        /// <summary>player.gd:1419-1424 _flying_at_me.</summary>
        bool FlyingAtMe(EntityBase c)
        {
            var v = c.Velocity - Velocity;
            if (v.Length() <= CatchSpeed || c.Velocity.Length() <= CatchSpeed)
                return false;
            return Vec3.Dot(v, Position - c.Position) > 0f;
        }

        /// <summary>player.gd:1427-1431 _arriving.</summary>
        bool Arriving(EntityBase c)
        {
            if (!FlyingAtMe(c))
                return false;
            var v = c.Velocity - Velocity;
            return Vec3.Dot(v, Position - c.Position) / v.LengthSquared() < CatchTtc;
        }

        static double AngleTo(Vec3 a, Vec3 b)
        {
            double la = a.Length(), lb = b.Length();
            if (la < 1e-9 || lb < 1e-9)
                return 0.0;
            return Math.Acos(GdMath.Clamp(Vec3.Dot(a, b) / (la * lb), -1.0, 1.0));
        }

        bool NoGrab(EntityBase c) => c.Meta.TryGetValue("nograb", out var ng) && ng is bool nb && nb;

        /// <summary>player.gd:1436-1466 _grab_candidate.</summary>
        EntityBase? GrabCandidate()
        {
            if (Scripted)
                return GrabCandidateLegacy();
            var chest = Position + Vec3.UnitY * 0.3f;
            var eye = AimEye(chest);
            var look = Aim.Length() > 0.1f ? Aim : AimFlat;
            EntityBase? best = null;
            double bs = 1e9;
            foreach (var c in Query(chest + AimFlat * 1.0f, (float)(Reach + 0.9)))
            {
                bool grabFrozen = c.Meta.TryGetValue("grab_frozen", out var gf) && gf is bool gfb && gfb;
                if (NoGrab(c) || (c.Freeze && !grabFrozen) || (c is PlayerBody pv && pv.Vehicle != null))
                    continue;
                if (c is PlayerBody pi && pi.GrabImmune > 0.0)
                    continue;   // just wriggled free
                if (!MayTouch(c))
                    continue;
                var to = c.Position - chest;
                double d = Math.Max(0.0, to.Length() - SizeOf(c));
                bool flying = FlyingAtMe(c);
                if (d > Reach + (flying && Arriving(c) ? CatchBonus : 0.0))
                    continue;
                var flat = new Vec3(to.X, 0, to.Z);
                if (flat.Length() > 0.5f && AngleTo(AimFlat, flat) > 100.0 * Math.PI / 180.0)
                    continue;   // behind you
                var lv = c.Position - eye;
                double ang = lv.Length() < 0.05f ? 0.0 : AngleTo(look, lv);
                double score = d * 0.6 + ang * 1.2 - (flying ? 1.5 : 0.0);
                if (score < bs)
                {
                    bs = score;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>player.gd:1469-1485 _grab_candidate_legacy.</summary>
        EntityBase? GrabCandidateLegacy()
        {
            EntityBase? best = null;
            double bs = 1e9;
            foreach (var c in Query(Position + AimFlat * 0.6f - Vec3.UnitY * 0.1f, 1.0f))
            {
                if (NoGrab(c) || (c is PlayerBody pv && pv.Vehicle != null))
                    continue;
                if ((c is PlayerBody pi && pi.GrabImmune > 0.0) || !MayTouch(c))
                    continue;
                var to = c.Position - Position;
                to.Y = 0f;
                double d = to.Length();
                double ang = d < 0.05 ? 0.0 : AngleTo(AimFlat, to);
                double score = d + ang * 0.7;
                if (score < bs)
                {
                    bs = score;
                    best = c;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ grab / release (player.gd:1488-1547)

        static double YawOf(Vec3 dir) => Math.Atan2(-dir.X, -dir.Z);

        public bool Grab(IEntity target)
        {
            if (!(target is EntityBase e))
                return false;
            DoGrab(e);
            return true;
        }

        /// <summary>player.gd:1488-1526 _grab.</summary>
        public void DoGrab(EntityBase best)
        {
            var chest = Position + Vec3.UnitY * 0.3f;
            var gp = best.Position;
            var ex = new List<int> { Eid };
            var hit = Game.Physics.Ray(chest, best.Position, 0xFFFFFFFFu, ex);
            if (hit != null && ReferenceEquals(hit.Value.Entity, best))
                gp = hit.Value.Position;
            if (FlyingAtMe(best))
            {
                // Caught it: it stops dead in your hands.
                best.Velocity = Velocity;
                best.AngularVelocity *= 0.2f;
                best.LastV = best.Velocity;
                if (!NoPuff(best))
                    Game.Fx("poof", gp, 0.5);
                if (Game is GameSession gs1 && gs1.Mode != null)
                    gs1.Mode.OnCatch(this, best);
            }
            GrabTarget = best;
            GrabLocal = ToLocal(best, gp);
            GrabTime = 0.0;
            Charge = -1.0;
            GrabMode = (_prevButtons & 2) != 0 ? 1 : 3;
            GrabYaw = best.Yaw - YawOf(Facing);
            if (best.Meta.ContainsKey("tool") && !best.Meta.ContainsKey("haul"))
                GrabYaw = 0.0;
            best.Meta["grabbers"] = (long)(GrabbersOf(best) + 1);
            best.Meta["last_toucher"] = (long)PeerId;
            _gpress = -1.0;
            _plan = null;
            _planOkRun = 0;
            if (!Scripted)
            {
                // You and what you hold stop pushing each other (until NOCOLLIDE_AFTER after you let go).
                _nocol.Remove(best);
                Collide(best, false);
                _exc.Add(best);
            }
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnGrab(this, best);
        }

        public void Release() => DoRelease(false, true);

        /// <summary>player.gd:1534-1547 _release.</summary>
        public void DoRelease(bool thrown, bool notify)
        {
            var t = GrabTarget as EntityBase;
            if (t != null && t.Valid)
            {
                t.Meta["grabbers"] = (long)Math.Max(0, GrabbersOr1(t) - 1);
                if (_exc.Contains(t))
                    _nocol[t] = NocollideAfter;
            }
            GrabTarget = null;
            GrabMode = 0;
            Charge = -1.0;
            _gpress = -1.0;
            _plan = null;
            _planOkRun = 0;
            if (notify && t != null && t.Valid && Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnRelease(this, t, thrown);
        }

        // ------------------------------------------------------------------ carrying (player.gd:1550-1670)

        /// <summary>player.gd:1550-1636 _carry.</summary>
        void Carry(double dt)
        {
            GrabTime += dt;
            var t = (EntityBase)GrabTarget!;
            if (!Scripted && GrabMode == 3 && t.Mass < CenterGripKg && !(t is PlayerBody) && !t.Meta.ContainsKey("tool"))
            {
                // Kept in your hands: a light thing slides into the middle of your grip.
                var box = LocalBox(t);
                GrabLocal = Vec3.Lerp(GrabLocal, box.Position + box.Size * 0.5f, (float)(1.0 - Math.Exp(-dt * 3.0 / CenterGripT)));
            }
            var gp = ToGlobal(t, GrabLocal);
            var hold = HoldPoint(t, gp);
            double slack = t.Meta.ContainsKey("haul") ? 3.2 : (GrabTime < 0.6 ? Reach + 1.0 : 2.4);
            var gap = hold - gp;
            if (Classed(t) && CarryClassOf(t).Over)
                gap.Y = 0f;
            if (gap.Length() > slack)
            {
                Release();
                Feedback("Lost grip");
                return;
            }
            if (t is PlayerBody tp)
            {
                if (GrabTime > PlayerGrabLimit)
                {
                    Release();
                    tp.GrabImmune = PlayerGrabImmune;
                    return;
                }
                tp.Knocked = Math.Max(tp.Knocked, 0.25);
                double fr = GdMath.Clamp(GrabTime / PlayerGrabLimit, 0.0, 1.0);
                tp._heldFrac = tp._heldTick == _frame ? Math.Max(fr, tp._heldFrac) : fr;
                tp._heldTick = _frame;
            }
            double m = t.Mass;
            var r = gp - t.Position;
            var rel = t.Velocity + Vec3.Cross(t.AngularVelocity, r) - Velocity;
            int n = Math.Max(1, GrabbersOr1(t));
            Vec3 f;
            double str = StrengthNow();
            if (Classed(t))
            {
                var c = CarryClassOf(t);
                double wn = c.Wn;
                double support = Math.Min(m * 9.8, str * n) / n;
                double mAt = 1.0 / (1.0 / m + r.LengthSquared() * t.MaxInverseInertia);
                double km = m * Math.Min(1.0, mAt / (2.0 * wn * dt * m));
                var spring = ((hold - gp) * (float)(wn * wn * km) - rel * (float)(2.0 * wn * km)) / n;
                if (c.Over)
                {
                    // Too heavy to lift: drag it.
                    support = str * DragSupport;
                    spring.Y = 0f;
                    spring = Limit(spring, str * DragPull);
                }
                else
                    spring = Limit(spring, Math.Max(Math.Sqrt(Math.Max(str * str - support * support, 0.0)), str * 0.25));
                f = spring + Vec3.UnitY * (float)support;
            }
            else
            {
                f = (hold - gp) * (float)(120.0 * m) - rel * (float)(18.0 * m) + Vec3.UnitY * (float)(m * 9.8 / n);
                f = Limit(f, str);
            }
            t.ApplyForceAt(f, gp);
            ApplyCentralForce(-f * 0.5f);
            t.Meta["last_toucher"] = (long)PeerId;
            if (t is PlayerBody)
                return;
            // Keep the object level, and turning with you when you carry it alone.
            double yaw = (n == 1 || (t.Meta.ContainsKey("tool") && !t.Meta.ContainsKey("haul"))) ? YawOf(Facing) + GrabYaw : t.Yaw;
            var qErr = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw) * Quat.Inverse(t.Rotation);
            if (qErr.W < 0f)
                qErr = new Quat(-qErr.X, -qErr.Y, -qErr.Z, -qErr.W);
            var err = new Vec3(qErr.X, qErr.Y, qErr.Z) * 2f;
            double inertia = Math.Min(m * 0.35, 1.0 / (9.0 * dt * Math.Max(t.MaxInverseInertia, 1e-6)));
            var tq = (err * 40f - t.AngularVelocity * 9f) * (float)inertia;
            t.ApplyTorque(Limit(tq, str * 0.6 / n));
        }

        static Vec3 Limit(Vec3 v, double len)
        {
            float l = v.Length();
            return l > len && l > 0f ? v * (float)(len / l) : v;
        }

        /// <summary>player.gd:1639-1641 _classed: plain props carry by weight class.</summary>
        static bool Classed(IEntity? t) => t != null && t.Valid && !(t is PlayerBody) && !t.Meta.ContainsKey("haul") && !t.Meta.ContainsKey("tool");

        public struct CarryClass
        {
            public double Wn, Speed;
            public bool Over;
        }

        /// <summary>player.gd:1644-1654 carry_class.</summary>
        public CarryClass CarryClassOf(EntityBase t)
        {
            int n = Math.Max(1, GrabbersOr1(t));
            double m = t.Mass;
            if (m * 9.8 > StrengthNow() * n)
                return new CarryClass { Wn = 10.0, Speed = CarrySpeedOver, Over = true };
            double per = m / n;
            foreach (var c in CarryClasses)
                if (per < c[0])
                    return new CarryClass { Wn = c[1], Speed = c[2] };
            return new CarryClass { Wn = 10.0, Speed = 0.6 };
        }

        /// <summary>player.gd:1657-1661 carry_speed.</summary>
        public double CarrySpeed() => !Classed(GrabTarget) ? CarrySpeedOther : CarryClassOf((EntityBase)GrabTarget!).Speed;

        /// <summary>player.gd:1664-1670 carry_sprint: sprint only with light plain props.</summary>
        public bool CarrySprint()
        {
            if (!Classed(GrabTarget))
                return false;
            var c = CarryClassOf((EntityBase)GrabTarget!);
            return !c.Over && c.Speed >= CarryClasses[0][2];
        }

        // ------------------------------------------------------------------ throwing (player.gd:1677-1777)

        /// <summary>player.gd:1677-1697 throw_velocity: with a crosshair (a human client's camera origin), the arc
        /// to the point under the dot (Core Aim.LaunchDir, the held body's centre lifted off the surface by its own
        /// half size); without one, the plain lob along the aim.</summary>
        public Vec3 ThrowVelocity(double c, EntityBase? t = null)
        {
            t ??= GrabTarget as EntityBase;
            double m = t != null ? t.Mass : 5.0;
            double k = t is PlayerBody ? 0.75 : GdMath.Clamp(Math.Sqrt(10.0 / Math.Max(m, 0.1)), 0.35, 1.0);
            double speed = GdMath.Lerp(ThrowMin, ThrowMax, c) * k;
            var v = Velocity;
            var inherit = new Vec3(v.X, 0, v.Z) * 0.5f;
            var cp = Crosshair(t);
            if (cp.Valid)
            {
                var p0 = t != null && t.Valid ? t.Position : Position;
                double low = 0.15;
                if (t != null && t.Valid)
                {
                    if (t is PlayerBody)
                        low = 0.85;
                    else
                    {
                        var bs = LocalBox(t).Size;
                        low = Math.Min(bs.X, Math.Min(bs.Y, bs.Z)) * 0.5;
                    }
                }
                var to = cp.P + cp.N * (float)low;
                double g = 9.8;   // (aim.gd gravity_of: 9.8 x gravity_scale; no body here scales gravity)
                double kd = 0.1 + (t != null && t.Valid ? t.LinearDamp : 0.0);
                return SmuckoDome.Core.Physics.Aim.LaunchDir(p0, to, speed, g, kd, cp.Lob, AimFlat) * (float)speed + inherit;
            }
            double pitch = GdMath.Clamp(Math.Asin(GdMath.Clamp(Aim.Y, -1.0, 1.0)) + 0.35, -0.35, 1.15);
            var dir = AimFlat * (float)Math.Cos(pitch) + Vec3.UnitY * (float)Math.Sin(pitch);
            return dir * (float)speed + inherit;
        }

        long _xhFrame = -1;
        int _xhHeld;
        Vec3 _xhAim, _xhO;
        AimPoint.Xh _xh;

        /// <summary>player.gd:1701-1714 crosshair(held): where this player's crosshair points (Core aim.gd cam_point
        /// from the input's camera origin and aim), ignoring you and what you hold; Valid false without a camera
        /// (bots, labs, old clients) or for scripted input. Cached per tick. (Taped groups: phase 3.)</summary>
        public AimPoint.Xh Crosshair(EntityBase? held = null)
        {
            if (!HasCam || Scripted || !(Game is GameSession gs))
                return default;
            int hid = held != null && held.Valid ? held.Eid : 0;
            if (_xhFrame == _frame && _xhHeld == hid && _xhAim == Aim && _xhO == CamO)
                return _xh;
            var ex = new List<int> { Eid };
            if (hid != 0)
                ex.Add(hid);
            _xh = AimPoint.CamPoint(gs, CamO, Aim, ex);
            _xhFrame = _frame;
            _xhHeld = hid;
            _xhAim = Aim;
            _xhO = CamO;
            return _xh;
        }

        /// <summary>player.gd:1718-1747 throw_landing: where a throw from p0 at v0 comes down (20 Hz steps, 3 s).</summary>
        public Vec3 ThrowLanding(Vec3 p0, Vec3 v0, EntityBase? t = null)
        {
            var ex = new List<int> { Eid };
            if (t != null && t.Valid)
            {
                ex.Add(t.Eid);
                if (Game is GameSession gt)   // player.gd:1722-1723: things taped to it fly with it (a stacked tower)
                    foreach (var o in gt.TapeSys.TapedGroup(t))
                        ex.Add(o.Eid);
            }
            double low = 0.15;
            if (t != null && t.Valid && !(t is PlayerBody))
            {
                var bs = LocalBox(t).Size;
                low = Math.Min(bs.X, Math.Min(bs.Y, bs.Z)) * 0.5;
            }
            else if (t != null)
                low = 0.85;
            var p = p0 - Vec3.UnitY * (float)low;
            var v = v0;
            double drag = 1.0 - (0.1 + (t != null && t.Valid ? t.LinearDamp : 0.0)) * 0.05;
            for (int i = 0; i < 60; i++)
            {
                var nv = (v - Vec3.UnitY * (float)(9.8 * 0.05)) * (float)drag;
                var np = p + (v + nv) * 0.5f * 0.05f;
                var hit = Game.Physics.Ray(p, np, 1u, ex);
                if (hit != null)
                    return hit.Value.Position;
                p = np;
                v = nv;
            }
            return p;
        }

        /// <summary>player.gd:1750-1763 throw.</summary>
        public void Throw(double c)
        {
            var t = (EntityBase)GrabTarget!;
            var v = ThrowVelocity(c, t);
            DoRelease(true, false);
            GrabLock = true;
            t.Velocity = v;
            t.AngularVelocity *= 0.3f;
            if (!(t is PlayerBody))
                t.LastV = v;   // the throw itself isn't a bump
            if (t is PlayerBody tp)
                tp.Knock(1.5);
            SlapAnim = 0.25;
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnRelease(this, t, true);
        }

        /// <summary>player.gd:1766-1777 _throw_legacy (bots and lab scripts).</summary>
        public void ThrowLegacy()
        {
            var t = (EntityBase)GrabTarget!;
            DoRelease(true, false);
            GrabLock = true;
            double m = Math.Min(t.Mass, 35.0);
            double up = 3.5 + GdMath.Clamp(Aim.Y, -0.3, 0.8) * 8.0;
            t.ApplyCentralImpulse((AimFlat * 7f + Vec3.UnitY * (float)up) * (float)m);
            if (t is PlayerBody tp)
                tp.Knock(1.5);
            SlapAnim = 0.25;
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnRelease(this, t, true);
        }

        /// <summary>player.gd:1780-1802 throw_at: bots throw what they hold to land at `to` (the best of a grid of
        /// aims a camera can make and charges).</summary>
        public void ThrowAt(Vec3 to)
        {
            var t = GrabTarget as EntityBase;
            if (t == null)
                return;
            var flat = new Vec3(to.X - Position.X, 0, to.Z - Position.Z);
            if (flat.Length() > 0.05f)
                AimFlat = Vec3.Normalize(flat);
            double bestC = 1.0, bestE = 1e9;
            var aimAtBest = Aim;
            for (int pi = 0; pi < 6; pi++)
                for (int ci = 0; ci < 11; ci++)
                {
                    double ap = Math.Min(pi * 0.15, 40.0 * Math.PI / 180.0);
                    Aim = Vec3.Normalize(AimFlat * (float)Math.Cos(ap) + Vec3.UnitY * (float)Math.Sin(ap));
                    double c = ci / 10.0;
                    var land = ThrowLanding(t.Position, ThrowVelocity(c, t), t);
                    double e = Vec3.Distance(land, to);
                    if (e < bestE)
                    {
                        bestE = e;
                        bestC = c;
                        aimAtBest = Aim;
                    }
                }
            Aim = aimAtBest;
            Throw(bestC);
        }

        // ------------------------------------------------------------------ placing (player.gd:1809-1966)

        /// <summary>player.gd:1809-1838 local_box: the collision box in the body's own frame (Godot space).</summary>
        /// <remarks>real: a hull (every glass, bottle and barrel is one) by its own shape, where it sits in the body; else it counts as Godot's half-metre
        /// cube, which is how far off things are held.</remarks>
        public static Aabb LocalBox(EntityBase t, bool real = false)
        {
            bool first = true;
            var lo = Vec3.Zero;
            var hi = Vec3.Zero;
            foreach (var c in t.GetComponentsInChildren<Collider>())
            {
                Bounds b;
                switch (c)
                {
                    case BoxCollider bx: b = new Bounds(bx.center, bx.size); break;
                    case SphereCollider sp: b = new Bounds(sp.center, Vector3.one * sp.radius * 2f); break;
                    case CapsuleCollider cp: b = new Bounds(cp.center, new Vector3(cp.radius * 2f, cp.height, cp.radius * 2f)); break;
                    default: b = new Bounds(Vector3.zero, Vector3.one * 0.5f); break;
                }
                if (real && c is MeshCollider mc && mc.sharedMesh != null)
                {
                    var m = mc.sharedMesh.bounds;
                    for (int k = 0; k < 8; k++)
                    {
                        var at = c.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1)));
                        var q = ToLocal(t, at.ToGd());
                        lo = first ? q : Vec3.Min(lo, q);
                        hi = first ? q : Vec3.Max(hi, q);
                        first = false;
                    }
                    continue;
                }
                var mn = b.min.ToGd();
                var mx = b.max.ToGd();
                var a = Vec3.Min(mn, mx);
                var z = Vec3.Max(mn, mx);
                lo = first ? a : Vec3.Min(lo, a);
                hi = first ? z : Vec3.Max(hi, z);
                first = false;
            }
            if (first)
                return new Aabb(Vec3.One * -0.25f, Vec3.One * 0.5f);
            return new Aabb(lo, hi - lo);
        }

        /// <summary>player.gd:1841-1849 can_place.</summary>
        public bool CanPlace(EntityBase? t)
        {
            if (t == null || !t.Valid || t is PlayerBody || t.Meta.ContainsKey("tool") || t.Meta.ContainsKey("haul"))
                return false;
            var mode = (Game as GameSession)?.Mode;
            if (t.Meta.ContainsKey("noplace") || (t.Meta.TryGetValue("taped", out var tp) && GdVar.Int(tp) > 0) || (mode != null && !mode.AllowPlace))
                return false;
            if (GrabbersOf(t) > 1)
                return false;   // carried together: one player's tap must not pull it out of everyone's hands
            if (mode != null && mode.PlacePlanFor(this, t) is Modes.PlacePlan mp && mp.Empty)
                return false;   // mode.gd place_plan {} = no placing (Duct Tape Bridge's pieces snap with Use instead)
            return true;
        }

        /// <summary>player.gd:1856-1937 place_plan (a mode's own place_plan comes with the modes).</summary>
        public Plan? PlacePlan(EntityBase? t = null)
        {
            t ??= GrabTarget as EntityBase;
            if (t == null || !CanPlace(t))
                return null;
            var cube = LocalBox(t);
            var real = LocalBox(t, real: true);
            if (cube.Size == real.Size)
                return PlaceBy(t, cube, cube.Size, 0.0);
            // A glass by its own size. Where the half-metre cube still rested on the counter's edge, the glass under its middle would go down past it: it's
            // put a little further on then, up to where it stands as high.
            var a = PlaceBy(t, cube, cube.Size, 0.0);
            Plan? first = null;
            for (double on = 0.0; on < 0.45; on += 0.1)
            {
                var b = PlaceBy(t, real, cube.Size, on);
                first ??= b;
                if (b.Ok && (!a.Ok || b.Pos.Y + real.Position.Y > a.Pos.Y + cube.Position.Y - 0.06f))
                    return b;
            }
            return first;
        }

        /// <summary>The plan for a thing of this box; far: the size its distance goes by; on: so much further away (m).</summary>
        Plan PlaceBy(EntityBase t, Aabb box, Vec3 far, double on)
        {
            var phys = (SessionPhysics)Game.Physics;
            var basis = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(YawOf(Facing) + GrabYaw));
            var ex = new List<int> { Eid, t.Eid };
            var eye = AimEye(Position + Vec3.UnitY * 0.5f);
            var look = Aim.Length() > 0.1f ? Aim : (AimFlat - Vec3.UnitY * 0.5f).Normalized();
            var hit = Game.Physics.Ray(eye, eye + look * (float)(PlaceReach + 1.5), 1u, ex);
            var p = hit != null ? hit.Value.Position : eye + look * 2f;
            double feet = Position.Y - 0.85;
            double half = new System.Numerics.Vector2(far.X, far.Z).Length() * 0.5;
            var flat = new Vec3(p.X - Position.X, 0, p.Z - Position.Z);
            var dir = flat.Length() > 0.05f ? Vec3.Normalize(flat) : AimFlat;
            double d = flat.Length();
            if (hit != null && hit.Value.Normal.Y < 0.5f)
                d -= half + 0.05;   // looking at a wall: set it down in front of the wall
            d = GdMath.Clamp(d, 0.45 + half, PlaceReach);
            d += on;
            var xz = Position + dir * (float)d;
            double top = d < PlaceReach ? Math.Max(p.Y, feet) : feet + 0.3;
            var halfExt = Vec3.Max(box.Size - Vec3.One * 0.04f, Vec3.One * 0.05f) * 0.5f;
            var off = Vec3.Transform(box.Position + box.Size * 0.5f, basis);
            bool ok = false;
            string why = "No room";
            var rest = Vec3.Zero;
            foreach (double lift in new[] { box.Size.Y * 0.5 + 0.8, box.Size.Y * 0.5 + 0.06 })
            {
                var start = new Vec3(xz.X, (float)(top + lift), xz.Z);
                var motion = Vec3.UnitY * (float)-(lift + 2.5);
                if (phys.OverlapBox(start, halfExt, basis, 1u, ex))
                    continue;   // starts inside something: try lower
                float safe = phys.BoxCast(start, halfExt, basis, motion, 1u, ex);
                if (safe >= 1f)
                {
                    why = "Too far";
                    break;      // nothing under it within reach
                }
                rest = start + motion * safe;
                ok = true;
                break;
            }
            double bottom = rest.Y - box.Size.Y * 0.5;
            if (ok && (bottom - feet > 2.3 || bottom - feet < -2.0))
            {
                ok = false;
                why = "Too far";
            }
            var chest = Position + Vec3.UnitY * 0.3f;
            if (ok)
            {
                // Line of sight from your chest: no setting things down through a fence or a wall.
                var lh = Game.Physics.Ray(chest, rest, 1u, ex);
                if (lh != null && lh.Value.Entity == null)
                {
                    ok = false;
                    why = "Blocked";
                }
            }
            if (!ok)
                rest = new Vec3(xz.X, (float)(Math.Max(top, feet) + box.Size.Y * 0.5), xz.Z);
            if (ReferenceEquals(t, GrabTarget))
            {
                if (t.Mass * 9.8 > LiftCap(t))
                {
                    ok = false;
                    why = "Too heavy";
                }
                else
                {
                    var gp = ToGlobal(t, GrabLocal);
                    if (Vec3.Distance(gp, HoldPoint(t, gp)) > PlaceGrip)
                    {
                        ok = false;
                        why = "Snagged";
                    }
                }
            }
            return new Plan { Pos = rest - off + Vec3.UnitY * 0.02f, Rot = basis, Ok = ok, Why = ok ? "" : why, Box = box };
        }

        /// <summary>player.gd:1940-1948 put_down.</summary>
        public void PutDown()
        {
            var t = (EntityBase)GrabTarget!;
            var pl = PlacePlan(t);
            if (pl != null && pl.Ok)
                SetDown(t, pl.Pos, pl.Rot);
            else
            {
                Release();
                t.Velocity = Velocity * 0.5f;
            }
            GrabLock = true;
        }

        /// <summary>No puff of smoke as you set it down or catch it: anything of the casino's (glasses, bottles, scratchers. 2026-12-22, the
        /// owner: "there was a smoke effect when a drink disappeared": an empty glass set down went into this puff, and Lilith took it
        /// a moment later. No smoke at LILITH'S, their rule since 12-20).</summary>
        static bool NoPuff(EntityBase t) => t.Meta.TryGetValue("zone", out var z) && z as string == "casino" || t.Meta.ContainsKey("no_puff");

        /// <summary>player.gd:1952-1966 set_down: exactly there, still; everyone holding it lets go.</summary>
        public void SetDown(EntityBase t, Vec3 pos, Quat rot)
        {
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody q && q.Valid && ReferenceEquals(q.GrabTarget, t))
                {
                    q.Release();
                    q.GrabLock = true;
                }
            t.Position = pos;
            t.Rotation = rot;
            t.Velocity = Vec3.Zero;
            t.AngularVelocity = Vec3.Zero;
            t.LastV = Vec3.Zero;
            t.Meta["last_toucher"] = (long)PeerId;
            if (!NoPuff(t))
                Game.Fx("poof", pos, 0.35);
            if (Game is GameSession gs && gs.Mode != null)
                gs.Mode.OnPlaced(this, t);
        }

        // ------------------------------------------------------------------ slap (player.gd:1390-1407, :1992-2016)

        static readonly List<int> SelfEx = new List<int> { 0 };

        /// <summary>player.gd:1390-1407 _query: rigid bodies overlapping a sphere (not the picking-only layers 22-23).</summary>
        List<EntityBase> Query(Vec3 center, float r)
        {
            SelfEx[0] = Eid;
            var hits = Game.Physics.Capsule(center, r, 2f * r, 0xFFFFFFFFu & ~((1u << 21) | (1u << 22)), SelfEx, 32);
            var outl = new List<EntityBase>();
            for (int i = 0; i < hits.Count; i++)
                if (hits[i].IsRigid && hits[i].Entity is EntityBase e && !outl.Contains(e))
                    outl.Add(e);
            return outl;
        }

        /// <summary>player.gd:1992-1993 _may_touch.</summary>
        bool MayTouch(EntityBase c) => !c.Meta.TryGetValue("touch_only", out var t) || (int)GdVar.Int(t) == PeerId;

        /// <summary>player.gd:1996-2016 _slap.</summary>
        public void Slap()
        {
            Facing = AimFlat;   // slap where you're looking
            SlapCooldown = 0.4;
            SlapAnim = 0.25;
            foreach (var c in Query(Position + Facing * 0.8f, 0.75f))
            {
                if (!MayTouch(c))
                    continue;
                if (c is PlayerBody p)
                {
                    if (p.Vehicle != null || Benched)
                        continue;
                    p.ApplyCentralImpulse((Facing * 6.0f + new Vec3(0, 2.5f, 0)) * p.Mass);
                    // KNOCK_IMMUNE: down from a slap, or just up from one = shoved, not knocked (no stun-lock).
                    if (!p._slapKo && p.SlapImmune <= 0.0)
                    {
                        p.Knock(0.8);
                        p._slapKo = true;
                    }
                    if (Game is GameSession gs && gs.Mode != null)
                        gs.Mode.OnSlap(this, p);
                }
                else
                {
                    c.ApplyCentralImpulse((Facing * 5.0f + new Vec3(0, 2.0f, 0)) * Math.Min(c.Mass, 25f));
                    c.Meta["last_toucher"] = (long)PeerId;
                }
            }
        }
    }
}
