using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-15, the engine half of games/floor_is_lava/game.gd _build_layout (459-526) and the builders
    /// (854-1455): plays Core <see cref="LavaBuild"/>'s ops into Unity objects. "box" / "cyl" / "collider" through
    /// Build.* (static, Godot layer 1), "climb" as a <see cref="ClimbVolume"/> trigger (Id = its order), "lid" as a
    /// toggled 0.12 m collider plus a hinge the lid boards hang on (par "lid"), "model" as a coloured stand-in box
    /// (looks only, when something draws: the art pass replaces it), "room" / "dress" / "decor" go to LavaDecor (FIL-18).
    /// Par: "root" = the mode, "f&lt;k&gt;" = floor k's node, "lid" = the last lid's hinge.
    /// </summary>
    public sealed class LavaBuilder
    {
        readonly Transform _root;
        readonly Transform[] _floors;
        Transform? _hinge;
        int _climbN;
        /// <summary>Per floor: the lid colliders (toggled by lk) and their hinges (the client swings them).</summary>
        public readonly List<List<(Collider Col, Transform Hinge)>> Lids = new List<List<(Collider, Transform)>>();
        /// <summary>Colliders the ops built (the DecorNoColliders check).</summary>
        public int Colliders;
        public readonly List<ClimbVolume> Climbs = new List<ClimbVolume>();
        public Action<LavaOp>? Looks;
        /// <summary>Told of every box as it is made (its surface: LavaLooks.Skin).</summary>
        public Action<LavaOp, GameObject>? Boxed;
        /// <summary>Draws a model's stand-in (LavaLooks.Model); false: the coloured box.</summary>
        public Func<LavaOp, Transform, bool>? Modelled;

        public LavaBuilder(Transform root, Transform[] floors, int firstClimbId)
        {
            _root = root;
            _floors = floors;
            _climbN = firstClimbId;
        }

        public int NextClimbId => _climbN;

        Transform Par(string par)
        {
            if (par == "root" || par == "")
                return _root;
            if (par == "lid")
                return _hinge ?? _root;
            if (par.Length > 1 && par[0] == 'f' && int.TryParse(par.Substring(1), out int k) && k >= 0 && k < _floors.Length)
                return _floors[k];
            return _root;
        }

        public void Play(List<LavaOp> ops, int from = 0)
        {
            for (int i = from; i < ops.Count; i++)
                Play(ops[i]);
        }

        public void Play(LavaOp o)
        {
            switch (o.Kind)
            {
                case "box":
                {
                    if (!o.Collide && !Build.Draws)
                        break;
                    Boxed?.Invoke(o, Build.Box(Par(o.Par), o.Size, o.Pos, o.Col, o.Rot, o.Collide));
                    if (o.Collide)
                        Colliders++;
                    break;
                }
                case "cyl":
                    if (!o.Collide && !Build.Draws)
                        break;
                    Build.Cyl(Par(o.Par), o.R, o.H, o.Pos, o.Col, o.Rot, o.Collide);
                    if (o.Collide)
                        Colliders++;
                    break;
                case "collider":
                    Build.Collider(Par(o.Par), o.Size, o.Pos, o.Yaw);
                    Colliders++;
                    break;
                case "model":
                    if (Build.Draws && o.Fit != Vec3.Zero && Modelled?.Invoke(o, Par(o.Par)) == true)
                        break;
                    if (Build.Draws && o.Fit != Vec3.Zero)   // (a model's look: its fit box, no collider)
                        Build.Box(Par(o.Par), new Vec3(Math.Max(o.Fit.X, 0.1f), Math.Max(o.Fit.Y, 0.1f), Math.Max(o.Fit.Z, 0.1f)),
                            o.Pos + new Vec3(0, Math.Max(o.Fit.Y, 0.1f) * 0.5f, 0), LavaDecor.ModelColor(o.Name), new Vec3(0, (float)o.Yaw, 0), false);
                    break;
                case "climb":
                    Climbs.Add(ClimbVolume.Make(_root, _climbN++, o.Pos, o.Size, o.N, o.Top));
                    break;
                case "lid":
                {
                    while (Lids.Count <= o.K)
                        Lids.Add(new List<(Collider, Transform)>());
                    var g = Build.Collider(_root, new Vec3((float)o.W, 0.12f, (float)o.D), o.Pos + new Vec3(0, -0.06f, 0));
                    g.name = "lid" + o.K;
                    Colliders++;
                    var h = new GameObject("hinge" + o.K).transform;
                    h.SetParent(_root, false);
                    h.localPosition = (o.Pos + new Vec3(0, -0.02f, (float)(-o.D * 0.5))).ToUnity();
                    _hinge = h;
                    Lids[o.K].Add((g.GetComponent<Collider>(), h));
                    break;
                }
                default:   // room, dress, decor: looks (LavaDecor)
                    Looks?.Invoke(o);
                    break;
            }
        }

        /// <summary>game.gd:1791-1794 _apply_lids: floor f's lid colliders off while lk[f] == 1.</summary>
        public void ApplyLids(IReadOnlyList<int> lk)
        {
            for (int f = 0; f < Math.Min(Lids.Count, LavaBuild.NF); f++)
                foreach (var (col, _) in Lids[f])
                    if (col != null)
                        col.enabled = f >= lk.Count || lk[f] != 1;
        }
    }
}
