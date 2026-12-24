using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:941-1126 (card P4-NS-09): aiming (the turntable faces the ring, the range reaches it), the bucket
    /// (Core Bucket over the engine's sphere query), the gunner's input (read raw, then pinned so the stick moves the ring
    /// and not the body), getting off with {use}, the gunner tick, firing (everything in the bucket gets the arc to the
    /// ring, without drag) and the catapult tick (the arm's swing, the turn carrying the bucket's load, the reload from the
    /// junk pile).
    /// </summary>
    public sealed partial class NeighborSiegeMode : ISiegeWorld
    {
        // ------------------------------------------------------------------ ISiegeWorld (the bucket's shape query, buttons)

        IReadOnlyList<SgPiece> ISiegeWorld.ShapeHits(Vec3 origin, double radius)
        {
            var o = new List<SgPiece>();
            foreach (var h in Gs.Physics.Capsule(origin, (float)radius, (float)(radius * 2.0), 0xFFFFFFFFu, null, 32))
                if (h.Entity is EntityBase e && e.Valid && !IsDead(e.Eid))
                    o.Add(PieceOf(e));
                else if (!h.IsRigid)
                    o.Add(new SgPiece { Eid = -1, Rigid = false, Data = null });
            return o;
        }

        Vec3 ISiegeWorld.SpotFor(string key) => WorldBtns.SpotFor(key);
        string ISiegeWorld.Press(int pid, string tid, string bid) => WorldBtns.Press(pid, tid, bid);
        void ISiegeWorld.AimAt(int pid, string key) => WorldBtns.AimAt(pid, key);

        List<EntityBase> Bucket(int t, double yaw)
        {
            SyncIn();
            var o = new List<EntityBase>();
            foreach (var sp in R.Bucket(S, this, t, yaw))
                if (EntOf(sp.Eid) is EntityBase e) o.Add(e);
            return o;
        }

        // ------------------------------------------------------------------ aiming

        /// <summary>neighbor_siege.gd:944-949 _aim_at_tgt.</summary>
        void AimAtTgt(int t)
        {
            var c = S.Cats[t];
            var d = c.Tgt - R.Pivot(t);
            c.Dist = new Vec2(d.X, d.Z).Length();
            c.AimWant = GdMath.RadToDeg(GdMath.Wrapf(Math.Atan2(-d.Z, d.X) - R.BaseYaw(t), -Math.PI, Math.PI));
        }

        // ------------------------------------------------------------------ input

        /// <summary>The tag on a frame this mode pinned (Godot marks the dictionary itself, inp["_gun"]): a fresh frame, from
        /// the network (Seq = the sender's tick) or a lab / bot (Seq 0), never carries it.</summary>
        const uint PinTag = 0x80000000u;

        /// <summary>neighbor_siege.gd:978-985 _read: input as the player sent it (the gunner's gets pinned after it's read,
        /// so the raw copy is remembered).</summary>
        (Vec2 M, int B) Read(PlayerBody p)
        {
            Game.Inputs.TryGetValue(p.PeerId, out var inp);
            if (Game.Inputs.ContainsKey(p.PeerId) && (inp.Seq & PinTag) != 0)
                return _raw.TryGetValue(p.PeerId, out var rr) ? rr : (Vec2.Zero, 0);
            var r = (inp.Move, (int)inp.Held);
            _raw[p.PeerId] = r;
            return r;
        }

        /// <summary>neighbor_siege.gd:988-1003 _input_tick.</summary>
        void InputTick(double dt)
        {
            foreach (var p in Players())
            {
                var r = Read(p);
                int b = r.B;
                int pressed = b & ~(_prevB.TryGetValue(p.PeerId, out var pb) ? pb : 0);
                _prevB[p.PeerId] = b;
                if (p.Knocked > 0.0 || p.Vehicle != null)
                    continue;
                if ((pressed & 8) != 0 && p.GrabTarget == null)
                    UsePressed(p);
                if ((pressed & (1 | 4)) != 0)   // (the throw button fires; jump still does too)
                    for (int t = 0; t < 2; t++)
                        if (S.Cats[t].Gunner == p.PeerId)
                            Fire(t, p.PeerId);
            }
            for (int t = 0; t < 2; t++)
                GunTick(t, dt);
        }

        /// <summary>neighbor_siege.gd:1008-1014 _use_pressed: {use} not aimed at a button: the gunner gets off.</summary>
        void UsePressed(PlayerBody p)
        {
            for (int t = 0; t < 2; t++)
                if (S.Cats[t].Gunner == p.PeerId)
                {
                    S.Cats[t].Gunner = 0;
                    LedTick();
                    return;
                }
        }

        /// <summary>neighbor_siege.gd:1018-1041 _gun_tick: the gunner is pinned to the post; the stick slides the ring.</summary>
        void GunTick(int t, double dt)
        {
            var c = S.Cats[t];
            if (c.Gunner == 0)
                return;
            var p = PlayerOf(c.Gunner);
            double pull = c.Pull;
            c.Pull = Math.Max(0.0, pull - dt);
            if (p == null || p.Knocked > 0.0 || p.GrabTarget != null || p.Vehicle != null || !R.Near2(p.Position, R.SeatPos(t), pull > 0.0 ? 3.6 : 1.8))
            {
                c.Gunner = 0;
                LedTick();
                return;
            }
            var m = Read(p).M;
            if (Game.Inputs.TryGetValue(p.PeerId, out var inp))
            {
                inp.Move = Vec2.Zero;
                inp.Raw = Vec2.Zero;
                inp.Held = (Buttons)(_raw[p.PeerId].B & ~1);   // (Jump fires; it doesn't hop you off the post)
                inp.Seq |= PinTag;
                Game.Inputs[p.PeerId] = inp;
            }
            if (m.Length() > 0.05f)
            {
                c.Tgt = R.ClampTgt(t, c.Tgt + new Vec3(m.X, 0, m.Y) * (float)(R.AimSpeed * dt));
                AimAtTgt(t);
            }
            var spot = R.SeatPos(t);
            var hv = new Vec3(spot.X - p.Position.X, 0, spot.Z - p.Position.Z) * 6.0f;
            if (hv.Length() > 6.0f) hv = Vec3.Normalize(hv) * 6.0f;
            p.Velocity = new Vec3(hv.X, p.Velocity.Y, hv.Z);
            p.Facing = new Vec3((float)R.F(t), 0, 0);
        }

        /// <summary>neighbor_siege.gd:1044-1074 _fire.</summary>
        void Fire(int t, int pid)
        {
            var c = S.Cats[t];
            if (S.BuildT > 0.0)
            {
                // (only the gunner who tried hears it, on the post's LED)
                WorldBtns.Flash(pid, "m", GdFormat.F("gun.%d", (long)t), GdFormat.F("BUILD %d", (long)Math.Ceiling(S.BuildT)), 1.2);
                return;
            }
            if (c.Cd > 0.0 || c.Swing > 0.0)
                return;
            var sh = R.Shot(t, R.Yaw(S, t), c.Dist);
            _shotId++;
            int flown = 0;
            var g = Game.Rng;
            foreach (var body in Bucket(t, R.Yaw(S, t)))
            {
                Gs.Untape(body);
                body.Meta["last_toucher"] = (long)pid;
                var x = X(body.Eid);
                x.Live = _shotId;
                x.LiveTeam = t;
                body.SetLinearDamp(0.0, true);
                S.Flying.Add((PieceOf(body), S.Clock, t));
                body.Velocity = R.VelTo(body.Position, sh.Target);   // (everything in the bucket lands on the ring)
                body.AngularVelocity = new Vec3((float)g.RandfRange(-4, 4), (float)g.RandfRange(-4, 4), (float)g.RandfRange(-4, 4));
                body.LastV = body.Velocity;
                flown++;
            }
            S.Shots[pid] = S.Shots.Get(pid, 0) + 1;
            c.Swing = 1.8;
            c.Cd = S.Owned[t].Has("reload") ? R.QuickReload : R.Reload;
            if (Arm[t] != null)
                Arm[t]!.Collides = false;   // (don't bat the payload while it swings)
            Game.Fx("poof", sh.From, 0.6);   // (1.3 hid the yard and the shot from whoever fired it)
            if (flown == 0)
                Game.Announce(TeamNames[t] + " fired an empty bucket! It reloads from the scrap heap");
        }

        /// <summary>neighbor_siege.gd:1077-1126 _cat_tick.</summary>
        void CatTick(int t, double dt)
        {
            var c = S.Cats[t];
            c.Cd = Math.Max(0.0, c.Cd - dt);
            // Arm animation: snap forward, ease back.
            if (c.Swing > 0.0)
            {
                c.Swing = Math.Max(0.0, c.Swing - dt);
                double k = 1.0 - c.Swing / 1.8;
                c.R = k < 0.12 ? GdMath.Lerp(R.RestR, R.FireR, k / 0.12) : GdMath.Lerp(R.FireR, R.RestR, GdMath.SmoothStep(0.35, 1.0, k));
                if (k > 0.35 && Arm[t] != null)
                    Arm[t]!.Collides = true;
            }
            if (c.Swing <= 0.0)
                c.Aim = GdMath.MoveToward(c.Aim, c.AimWant, R.TurnSpeed * dt);
            double y = R.Yaw(S, t);
            if (Math.Abs(y - _yawPrev[t]) > 0.0001 && c.Swing <= 0.0)
            {
                // Turning the turntable carries what's in the bucket round with it.
                var rot = YawRot(y - _yawPrev[t]);
                var pv = R.Pivot(t);
                foreach (var b in Bucket(t, _yawPrev[t]))
                {
                    b.Position = pv + Vec3.Transform(b.Position - pv, rot);
                    if (!(b is PlayerBody))
                        b.Rotation = Quat.Normalize(rot * b.Rotation);
                }
            }
            _yawPrev[t] = y;
            if (Arm[t] != null)
            {
                var (ap, ar) = Xf(R.ArmXfY(t, y, c.R));
                Arm[t]!.Position = ap;
                Arm[t]!.Rotation = ar;
            }
            if (Base[t] != null)
            {
                Base[t]!.Position = new Vec3(R.Pivot(t).X, 0, 0);
                Base[t]!.Rotation = YawRot(y);
            }
            // The bucket reloads itself from your junk pile once the arm is back.
            _loadT[t] -= dt;
            if (_loadT[t] <= 0.0 && c.Swing <= 0.0)
            {
                _loadT[t] = 0.5;
                if (Bucket(t, y).Count == 0)
                {
                    var bucket = R.RestBucket(t, y);
                    EntityBase? best = null;
                    double bd = R.LoadR;
                    foreach (var kv in Game.Entities)
                    {
                        if (!(kv.Value is EntityBase e) || !e.Valid || !Pieces.TryGetValue(e.Eid, out var sp) || sp.AmmoTeam != t
                            || X(e.Eid).Live != null || IsDead(e.Eid) || e.Freeze || Grabbers(e) > 0)
                            continue;
                        double d = Vec3.Distance(e.Position, bucket);
                        if (d < bd)
                        {
                            bd = d;
                            best = e;
                        }
                    }
                    if (best is PropBody bp)
                    {
                        ResetProp(bp, bucket + new Vec3(0, 0.55f, 0));
                        Game.Fx("poof", bucket + Vec3.UnitY * 0.5f, 0.4);
                    }
                }
            }
        }
    }
}
