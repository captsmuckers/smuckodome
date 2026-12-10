using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Firefighters
{
    /// <summary>
    /// P4-FF-05, firefighters.gd:646-797: the hoses. Use next to one of your hoses takes it (kinematic, no collisions,
    /// the nozzle in front of you where you look), hold throw to spray, Use again puts it down; the hose line tethers
    /// it to its hydrant. The spray is prop.gd's arc (spray_points, P4-S-PROP-06, here as <see cref="SprayPoints"/>)
    /// cut where it hits the level; it cools fires within SPRAY_R of a point, drains puddles, and shoves bodies near
    /// the arc (enemies hard, team-mates softly; soaked long enough = knocked flat, and an enemy drops a bottle).
    /// </summary>
    public sealed partial class FirefightersMode
    {
        /// <summary>prop.gd:415-416 SPRAY_SPEED, SPRAY_UP.</summary>
        public const double SpraySpeed = 15.0;
        public const double SprayUpDefault = 0.75;

        /// <summary>prop.gd:418-428 spray_points (static): n points of the water's arc, dt seconds apart, from 0.5 m in front
        /// of the nozzle (the nozzle's -Z, flattened), launched at SPRAY_SPEED along (fwd + up * UP).</summary>
        public static List<Vec3> SprayPoints(Vec3 origin, Quat rot, int n, double dt, double up = SprayUpDefault)
        {
            var fwd = Vec3.Transform(-Vec3.UnitZ, rot);
            fwd.Y = 0f;
            fwd = fwd.LengthSquared() > 1e-8f ? Vec3.Normalize(fwd) : new Vec3(0, 0, -1);
            var v = Vec3.Normalize(fwd + Vec3.UnitY * (float)up) * (float)SpraySpeed;
            var p0 = origin + fwd * 0.5f;
            var o = new List<Vec3>(n);
            for (int i = 0; i < n; i++)
            {
                float t = (float)((i + 1) * dt);
                o.Add(p0 + v * t + new Vec3(0, -4.9f * t * t, 0));
            }
            return o;
        }

        /// <summary>Basis.looking_at(flat, UP): -Z along flat.</summary>
        static Quat Facing(Vec3 flat) => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-flat.X, -flat.Z));

        public static Vec3 Anchor(PropBody h) => h.Data.TryGetValue("anchor", out var a) && a is System.Collections.IList l && l.Count >= 3
            ? new Vec3((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2])) : h.Position;

        /// <summary>:646-652 _free_hose_near: one of your team's hoses within 2 m that nobody holds.</summary>
        PropBody? FreeHoseNear(PlayerBody p)
        {
            foreach (var h in Hoses)
            {
                if (h == null || !h.Valid || TeamOfHose(h) != p.Team || HeldHose.Values().Contains(h))
                    continue;
                if (Vec3.Distance(h.Position, p.Position) < 2.0f)
                    return h;
            }
            return null;
        }

        /// <summary>Godot's collision_layer / mask 0 while held: the hose's colliders off (and back on).</summary>
        static void Collides(PropBody h, bool on)
        {
            foreach (var c in h.GetComponentsInChildren<Collider>(true))
                c.enabled = on;
        }

        /// <summary>:655-662 _take_hose.</summary>
        void TakeHose(PlayerBody p, PropBody h)
        {
            HeldHose[p.PeerId] = h;
            h.Freeze = true;
            Collides(h, false);
            h.Meta["holder"] = (long)p.PeerId;
            PlaceHose(p, h, 0.0);
        }

        /// <summary>:665-675 _drop_hose.</summary>
        void DropHose(int pid)
        {
            HeldHose.TryGetValue(pid, out var h);
            HeldHose.Remove(pid);
            if (h == null || !h.Valid)
                return;
            h.Meta.Remove("holder");
            Collides(h, true);
            h.Freeze = false;
            h.Velocity = Vec3.Zero;
            h.State = 0;
        }

        /// <summary>:679-682 _place_hose: the nozzle in front of the holder, pointing where they look (a wobble while spraying).</summary>
        void PlaceHose(PlayerBody p, PropBody h, double wobble)
        {
            var flat = p.AimFlat.Length() > 0.01f ? p.AimFlat : p.Facing;
            flat = Vec3.Transform(flat, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)wobble));
            h.Rotation = Facing(flat);
            h.Position = p.Position + flat * 0.55f + Vec3.UnitY * 0.1f;
        }

        /// <summary>:685-714 _hoses_tick: the tether; held: place, spray, state = 1 + aim height * 40 while spraying.</summary>
        void HosesTick(double dt)
        {
            foreach (var h in Hoses)
            {
                if (h == null || !h.Valid)
                    continue;
                int pid = h.Meta.TryGetValue("holder", out var hv) ? (int)GdVar.Int(hv) : 0;
                PlayerBody? p = null;
                if (pid != 0)
                {
                    p = Game.PlayersByPeer.TryGetValue(pid, out var ip) ? ip as PlayerBody : null;
                    if (p == null || !p.Valid)
                    {
                        DropHose(pid);
                        pid = 0;
                    }
                }
                var anchor = Anchor(h);
                if (pid == 0 || p == null)
                {
                    var d = h.Position - anchor;
                    d.Y = 0f;
                    if (d.Length() > Tether)
                        h.ApplyCentralForce(-Vec3.Normalize(d) * (float)((d.Length() - Tether) * 900.0));
                    h.State = 0;
                    continue;
                }
                // Held: the hose line holds you back past the tether.
                var off = p.Position - anchor;
                off.Y = 0f;
                if (off.Length() > Tether)
                    p.ApplyCentralForce(-Vec3.Normalize(off) * (float)((off.Length() - Tether) * 1800.0));
                int b = Bits(Game.Inputs, pid);
                bool spraying = (b & 4) != 0;
                PlaceHose(p, h, spraying ? Math.Sin(S.T * 5.0 + pid) * 0.12 : 0.0);
                if (spraying)
                {
                    h.Meta["spray_t"] = S.T;
                    Spray(p, h, dt);
                }
                double up = h.Meta.TryGetValue("spray_up", out var su) ? GdVar.Float(su) : SprayUpDefault;
                h.State = spraying ? 1 + (int)(up * 40.0) : 0;
            }
        }

        readonly List<int> _ex2 = new List<int> { 0, 0 };

        /// <summary>:717-787 _spray.</summary>
        void Spray(PlayerBody p, PropBody tool, double dt)
        {
            var fwd = Vec3.Transform(-Vec3.UnitZ, tool.Rotation);
            fwd.Y = 0f;
            fwd = Vec3.Normalize(fwd);
            p.ApplyCentralForce(-fwd * 120f);   // kickback: a gentle shove backwards
            double up = GdMath.Clamp(SprayUpDefault + p.Aim.Y * 1.6, 0.1, 1.8);   // aim up / down with the camera
            tool.Meta["spray_up"] = up;
            var pts = SprayPoints(tool.Position, tool.Rotation, 16, 0.07, up);
            _ex2[0] = tool.Eid;
            _ex2[1] = p.Eid;
            var prev = tool.Position;
            var used = new List<Vec3>();
            foreach (var q in pts)
            {
                var hit = Game.Physics.Ray(prev, q, 1u, _ex2);
                if (hit != null && hit.Value.Entity == null)   // (not a RigidBody3D: the level)
                {
                    used.Add(hit.Value.Position);
                    break;
                }
                used.Add(q);
                prev = q;
            }
            double rate = dt * R.SprayRate;
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 6; i++)
                {
                    if (S.Fire[t][i] <= 0.0)
                        continue;
                    foreach (var q in used)
                        if (Vec3.Distance(q, R.Slot(t, i)) < R.SprayR)
                        {
                            S.Fire[t][i] -= rate;
                            if (S.Fire[t][i] <= 0.0)
                                Extinguish(t, i, p.PeerId);
                            break;
                        }
                }
            foreach (var kv in S.GroundFires)
            {
                if (!Game.Entities.TryGetValue(kv.Key, out var g) || !(g is EntityBase gb) || !gb.Valid)
                    continue;
                foreach (var q in used)
                    if (Vec3.Distance(q, g.Position) < 1.5f)
                    {
                        kv.Value.T -= dt * 4.0;
                        break;
                    }
            }
            // Water shoves whatever it hits. Enemies fall over fast, team-mates only if you really mean it.
            var seen = new HashSet<int>();
            foreach (var q in used)
            {
                foreach (var r in Game.Physics.Capsule(q, 0.6f, 1.2f, 0xFFFFFFFFu, _ex2, 8))
                {
                    if (!r.IsRigid || !(r.Entity is EntityBase c) || !c.Valid || seen.Contains(c.Eid) || c.Freeze)
                        continue;
                    seen.Add(c.Eid);
                    if (c is PlayerBody cp)
                    {
                        bool enemy = cp.Team != p.Team;
                        cp.ApplyCentralForce(fwd * (enemy ? 2600f : 1600f));
                        double s = S.Soak.Get(cp.PeerId, 0.0) + dt;
                        S.Soak[cp.PeerId] = s;
                        if (s > (enemy ? SoakEnemy : SoakMate) && cp.Knocked <= 0.0)
                        {
                            cp.Knock(1.2);
                            S.Soak[cp.PeerId] = 0.0;
                            if (enemy)
                            {
                                Hosed[p.PeerId] = Hosed.Get(p.PeerId, 0) + 1;
                                SmashBottle(cp, p.PeerId);
                            }
                            else
                                HosedMates[p.PeerId] = HosedMates.Get(p.PeerId, 0) + 1;
                        }
                    }
                    else
                        c.ApplyCentralForce(fwd * Math.Min(c.Mass, 20f) * 30f);
                }
            }
        }

        /// <summary>:791-797 _smash_bottle: hosed flat while carrying molotovs, one slips out and smashes at their feet.</summary>
        void SmashBottle(PlayerBody c, int by)
        {
            long n = Ammo.Get(c.PeerId, 0);
            if (n <= 0)
                return;
            Ammo[c.PeerId] = n - 1;
            Molotov(c.Team, c.Position + Vec3.UnitY * 0.9f, new Vec3((float)Game.Rng.RandfRange(-1, 1), -4.0f, (float)Game.Rng.RandfRange(-1, 1)), by);
            Smashed[by] = Smashed.Get(by, 0) + 1;
        }
    }
}
