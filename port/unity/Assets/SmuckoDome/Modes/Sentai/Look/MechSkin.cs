using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Modes.Sentai.Look
{
    /// <summary>
    /// Import pass 2 (2026-12-20): DAI-YARDOH drawn as SKULLVERTEX's Giant Mech (Assets/ThirdParty/Resources/Models/
    /// sentai/mech, Editor/ThirdPartySetup.Pass2.cs) when it is installed. The code robot (RobotRig) still builds and poses
    /// every frame, its boxes hidden: the mech's bones copy its limbs' turns (hips with the Body's bob and lean, the chest
    /// with the Torso's twist and lean, thighs, shins, upper arms and forearms with the legs' and arms' pivots), so walking,
    /// punching, guarding, the buster and the final slash read on the mech as they did on the boxes. What a skinned mech
    /// can't do it skips: the limbs don't fly apart for the assembly (the whole mech drops in instead) and its head stays
    /// (it has a cockpit, no head). The saber, the SUPER pack, the emblem's glow and the beams stay the code's (glowing
    /// effects). Without the pack nothing changes.
    /// </summary>
    public sealed class MechSkin
    {
        /// <summary>RobotRig pivot path -> mech bone name.</summary>
        static readonly (string Pivot, string Bone)[] Map =
        {
            ("Body", "hips"),
            ("Body/Torso", "chest"),
            ("Body/LegL", "thigh.L"), ("Body/LegL/Shin", "shin.L"),
            ("Body/LegR", "thigh.R"), ("Body/LegR/Shin", "shin.R"),
            ("Body/Torso/ArmL", "upper_arm.L"), ("Body/Torso/ArmL/Fore", "forearm.L"),
            ("Body/Torso/ArmR", "upper_arm.R"), ("Body/Torso/ArmR/Fore", "forearm.R"),
        };
        /// <summary>Code-robot parts that stay drawn over the mech (effects, not body).</summary>
        static readonly string[] KeepDrawn = { "Saber", "Super", "EmblemGlow" };

        readonly Transform _root, _model, _hips, _body;
        readonly List<(Transform Pivot, Transform Bone, Quaternion Bind)> _pairs = new List<(Transform, Transform, Quaternion)>();
        readonly Vector3 _hipsRest, _modelRest;

        MechSkin(Transform root, Transform model, Transform hips, Transform body)
        {
            _root = root;
            _model = model;
            _hips = hips;
            _body = body;
            _hipsRest = root.InverseTransformPoint(hips.position);
            _modelRest = model.localPosition;
        }

        /// <summary>Puts the mech on a freshly built robot (its pivots at rest) and hides the robot's boxes; null when the
        /// pack isn't installed (the boxes stay).</summary>
        public static MechSkin? Attach(Transform robot, Rgba tint)
        {
            var holder = SmuckoDome.Game.World.Models.Place(robot, "sentai/mech", Vector3.zero, Quaternion.identity, Vector3.zero, false);
            if (holder == null)
                return null;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;
            if (!bones.TryGetValue("hips", out var hips))
            {
                Object.Destroy(holder);
                return null;
            }
            var skin = new MechSkin(robot, holder.transform, hips, robot.Find("Body"));
            var inv = Quaternion.Inverse(robot.rotation);
            foreach (var (pv, bn) in Map)
            {
                var p = robot.Find(pv);
                if (p == null || !bones.TryGetValue(bn, out var b))
                    continue;
                // bone = root * pivot(t) * inverse(pivot at rest) * bone at rest (all in the robot's frame)
                var rest = Quaternion.Inverse(inv * p.rotation) * (inv * b.rotation);
                skin._pairs.Add((p, b, rest));
            }
            // hide the boxes (not the glowing effect parts)
            foreach (var r in robot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(holder.transform))
                    continue;
                bool keep = false;
                for (var t = r.transform; t != null && t != robot && !keep; t = t.parent)
                    keep = System.Array.IndexOf(KeepDrawn, t.name) >= 0;
                if (!keep)
                    r.enabled = false;
            }
            // the squad's colour, lightly (20%) over the mech's own paint
            var c = new Color(tint.R, tint.G, tint.B);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", Color.Lerp(Color.white, c, 0.2f));
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                r.SetPropertyBlock(mpb);
            return skin;
        }

        /// <summary>After RobotRig.Pose: the bones follow the pivots; the assembly drops the mech in from the sky.</summary>
        public void Apply(double assemble)
        {
            if (_model == null)
                return;
            float away = (float)(1.0 - GdMath.Clamp(assemble / 0.8, 0.0, 1.0));
            _model.localPosition = _modelRest + Vector3.up * (26f * away * away);
            var rr = _root.rotation;
            _hips.position = _root.TransformPoint(_hipsRest + _body.localPosition) + Vector3.up * (26f * away * away);
            foreach (var (p, b, rest) in _pairs)
                b.rotation = rr * (Quaternion.Inverse(rr) * p.rotation) * rest;
        }
    }
}
