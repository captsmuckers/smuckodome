using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Fluid, not stiff (2026-12-20, the owner on lilith_take7_best.mp4: "robotic and stiff"; client-side presentation over
    /// whatever clip plays, inside the server's timing):
    /// <list type="bullet">
    /// <item>a breath and a slow sway on top of every clip and hold, so she is never dead still (<see cref="Breathe"/>);</item>
    /// <item>her eyes lead: what she looks at is what she is about to do: the spot she is setting a glass on, where her walk
    /// goes next, else the customer (<see cref="LookPoint"/>); the head turns first, the chest follows a beat later
    /// (Look), the hips last (the walk's own eased turn);</item>
    /// <item>her arms swing with her catwalk stride, against her legs (<see cref="ArmSwing"/>).</item>
    /// </list>
    /// The crossfades between clips are longer (Lilith.cs GestureFade / IdleFade).
    /// </summary>
    public sealed partial class Lilith
    {
        Transform? _spineF, _chestF, _upperArmR, _upperArmL, _footRF, _footLF;
        float _swing;
        /// <summary>Breath (chest rise, degrees) and sway (spine side to side, degrees).</summary>
        public const float BreathDeg = 1.4f, SwayDeg = 0.9f;
        /// <summary>The most her arms swing on the catwalk (degrees each way).</summary>
        public const float SwingDeg = 9f;

        void FlowBones()
        {
            if (_spineF != null || _anim == null || !_anim.isHuman)
                return;
            _spineF = _anim.GetBoneTransform(HumanBodyBones.Spine);
            _chestF = _anim.GetBoneTransform(HumanBodyBones.Chest);
            _upperArmR = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _upperArmL = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _footRF = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
            _footLF = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        }

        /// <summary>After the clip: a breath (~14 a minute, the chest rising) and a slow sway (~11 s), small, on top of every
        /// clip, so no hold is ever frozen.</summary>
        void Breathe()
        {
            FlowBones();
            if (_chestF == null || _spineF == null)
                return;
            float br = Mathf.Sin(_t * Mathf.PI * 2f / 4.3f);
            float sw = Mathf.Sin(_t * Mathf.PI * 2f / 11f + 0.7f);
            _chestF.rotation = Quaternion.AngleAxis(-BreathDeg * br, transform.right) * _chestF.rotation;   // (rising: a touch back)
            _spineF.rotation = Quaternion.AngleAxis(SwayDeg * sw, transform.forward) * _spineF.rotation;
        }

        /// <summary>On the catwalk: each arm swings against the leg on its side (the left arm forward with the right foot
        /// ahead), by how far the feet are apart along her way; eased in and out with the walk.</summary>
        void ArmSwing(float dt)
        {
            FlowBones();
            float want = _walk != null ? 1f : 0f;
            _swing = Mathf.MoveTowards(_swing, want, dt * 2.5f);
            if (_swing <= 0f || _footRF == null || _footLF == null || _upperArmR == null || _upperArmL == null)
                return;
            float ahead = Vector3.Dot(_footRF.position - _footLF.position, transform.forward);   // + right foot ahead
            float a = Mathf.Clamp(ahead / 0.35f, -1f, 1f) * SwingDeg * _swing;
            _upperArmL.rotation = Quaternion.AngleAxis(a, transform.right) * _upperArmL.rotation;    // (forward with the right foot)
            _upperArmR.rotation = Quaternion.AngleAxis(-a, transform.right) * _upperArmR.rotation;
        }

        /// <summary>What her eyes go to now (world; null: the customer as before): the spot of the set-down under way, or on a
        /// walk the next corner of her path (or its end) so her head turns before her hips do.</summary>
        Vector3? LookPoint()
        {
            foreach (var g in _goals)
                if (!g.Hold && _t >= g.T0 - 0.4f && _t < (!NewBody ? g.T1 + 0.2f : Mathf.Lerp(g.T0, g.T1, _target != null ? 0.45f : 1f)))
                    return NewBody && _target != null ? Vector3.Lerp(g.Spot, _target.position + Vector3.up * 1.5f, 0.45f) : g.Spot;   // (a glance at the spot, then back up to him before the glass is down)
            if (_walk != null && _walk.W.Path.Count > 0)
            {
                var path = _walk.W.Path;
                var pos = transform.position;
                int near = 0;
                float best = float.MaxValue;
                for (int i = 0; i < path.Count; i++)
                {
                    float d = (Flat(path[i] - pos)).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        near = i;
                    }
                }
                var to = path[Mathf.Min(near + 1, path.Count - 1)];
                if (Flat(to - pos).magnitude < 0.4f)
                    return pos + _walk.W.EndFwd * 2f + Vector3.up * (NewBody ? 1.5f : 1.2f);   // (arriving: where she'll face)
                return to + Vector3.up * 1.2f;
            }
            return null;
        }
    }
}
