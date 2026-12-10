using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.TapeBridge;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TapeBridge
{
    /// <summary>
    /// P4-TB-04, tape_bridge.gd:465-530: what a player holds as every peer sees it (held_of), Use while holding (tape the
    /// piece where the plan says, or rip a taped one off) and place (put it at the plan's transform and tape it to every
    /// stake, post and taped piece it touches: a box query the piece's size plus a little).
    /// </summary>
    public sealed partial class TapeBridgeMode
    {
        /// <summary>:465-469 held_of: the held entity from the player's net_flags (bit 0 holding, id &lt;&lt; 8).</summary>
        public PropBody? HeldOf(IPlayer? p)
        {
            if (!(p is EntityBase pe) || !pe.Valid)
                return null;
            if (!pe.IsPuppet && p is PlayerBody pb)
                return pb.GrabTarget as PropBody;
            if ((pe.NetFlags & 1) == 0)
                return null;
            return Game.Entities.TryGetValue(pe.NetFlags >> 8, out var e) && e is PropBody pr && pr.Valid ? pr : null;
        }

        /// <summary>:474-475 place_plan: bridge pieces use this mode's snap ghost (Use), not the generic place ghost.</summary>
        public override PlacePlan? PlacePlanFor(IPlayer p, IEntity t) => SpanOf(t) != null ? new PlacePlan { Empty = true } : null;

        /// <summary>:478-492 on_use_held: rip a taped piece off (counting your own team's), or tape it where the plan says.</summary>
        public override bool OnUseHeld(IPlayer ip, IEntity te)
        {
            if (!(te is PropBody t) || SpanOf(t) == null || !(ip is PlayerBody p))
                return true;   // grills and coolers don't get taped to things here
            if (St(t) > 0 || (t.Meta.TryGetValue("taped", out var tp) && GdVar.Int(tp) > 0))
            {
                bool own = St(t) == 1 + p.Team;
                Game.Untape(t, p.PeerId);
                t.State = 0;
                if (own)
                    SelfRips[p.PeerId] = SelfRips.Get(p.PeerId, 0) + 1;
                return true;
            }
            var pl = PlanFor(p.Position, p.AimFlat, t);
            if (pl == null)
                return true;
            Place(t, pl, p.PeerId, p.Team);
            return true;
        }

        readonly Collider[] _cols = new Collider[64];

        /// <summary>:496-530 place: everyone holding it lets go (and can't regrab at once), it goes exactly to the plan,
        /// and it is taped to every support it touches plus the plan's two ends. Returns the tapes made.</summary>
        public int Place(PropBody t, TbPlan pl, int by, int team)
        {
            foreach (var q in Players())
                if (q is PlayerBody qb && ReferenceEquals(qb.GrabTarget, t))
                {
                    qb.Release();
                    qb.GrabLock = true;
                }
            var rot = PlanRot(pl);
            t.Position = pl.Origin;
            t.Rotation = rot;
            t.Velocity = Vec3.Zero;
            t.AngularVelocity = Vec3.Zero;
            t.LastV = Vec3.Zero;
            var bodies = new List<PropBody>();
            var half = (SpanOf(t)!.Value + new Vec3(0.1f, 0.12f, 0.06f)) * 0.5f;
            int n0 = Gs.PhysicsScene.OverlapBox(pl.Origin.ToUnity(), half.ToUnitySize(), _cols, rot.ToUnity(), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n0 && bodies.Count < 32; i++)
            {
                var rb = _cols[i].attachedRigidbody;
                var c = rb != null ? rb.GetComponent<EntityBase>() as PropBody : null;
                if (c == null || ReferenceEquals(c, t) || bodies.Contains(c))
                    continue;
                if (c.Data.ContainsKey("sock") || (SpanOf(c) != null && St(c) > 0))
                    bodies.Add(c);
            }
            foreach (var s in new[] { pl.A, pl.B })
                if (s != null && Game.Entities.TryGetValue(s.B.Eid, out var se) && se is PropBody sb && !bodies.Contains(sb))
                    bodies.Add(sb);
            int n = 0;
            foreach (var b in bodies)
            {
                Game.Tape(t, b, by);
                n++;
            }
            t.State = 1 + team;
            if (by != 0)
                S.PlacedBy[by] = S.PlacedBy.Get(by, 0) + 1;
            return n;
        }
    }
}
