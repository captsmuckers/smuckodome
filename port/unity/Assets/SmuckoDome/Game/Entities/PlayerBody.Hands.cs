using System.Collections.Generic;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// player.gd's hands: slap (player.gd:1996-2016) in step 4 because the knock labs need it; grab, carry, throw and
    /// place are phase 2 step 5 and fill the stubs below.
    /// </summary>
    public sealed partial class PlayerBody
    {
        public IEntity? GrabTarget { get; private set; }
        /// <summary>player.gd:150 grab_cand: what you'd grab this tick (net_flags high bits).</summary>
        public IEntity? GrabCand { get; private set; }
        /// <summary>meta "grabbers": how many players hold this body.</summary>
        public int Grabbers => Meta.TryGetValue("grabbers", out var g) ? (int)Core.Gd.GdVar.Int(g) : 0;
        /// <summary>player.gd:156 scripted: input from a bot or lab (no "r"): old hold-to-carry, instant throws.</summary>
        public bool Scripted;

        public double CarrySpeed() => 1.0;
        public bool CarrySprint() => true;

        public void Release() => GrabTarget = null;
        public bool Grab(IEntity target) => false;

        void HandsInput(InputFrame inp, bool hasInput) { }
        void HandsTimers(double dt) { }

        /// <summary>The hands part of _server_step (player.gd:513-590); step 4: only the slap.</summary>
        void HandsStep(InputFrame inp, bool hasInput, int b, int pressed, double dt)
        {
            if (GrabTarget == null && (pressed & 4) != 0 && SlapCooldown <= 0.0 && Knocked <= 0.0)
                Slap();
        }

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
        bool MayTouch(EntityBase c) => !c.Meta.TryGetValue("touch_only", out var t) || (int)Core.Gd.GdVar.Int(t) == PeerId;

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
                    c.ApplyCentralImpulse((Facing * 5.0f + new Vec3(0, 2.0f, 0)) * System.Math.Min(c.Mass, 25f));
                    c.Meta["last_toucher"] = (long)PeerId;
                }
            }
        }
    }
}
