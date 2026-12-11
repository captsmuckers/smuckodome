using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// S-ROPE (port/PHASE4.md P4-S-ROPE-02): a rope as a chain of segment props joined by pin joints, from
    /// scripts/modes/tug_of_war.gd:204-233 _make_rope (Godot PinJoint3D between neighbours; here a ConfigurableJoint
    /// with the linear axes locked and the angular ones free, anchored at the midpoint between the two segment
    /// centres). Segments are ordinary "prop" entities (they sync to clients like any prop) carrying the metas the
    /// player code reads: "haul" (hold-only, the fixed hold point, face the rope and walk backwards: player.gd), "rope"
    /// (the index) and "tool" (Slap/Throw goes to Mode.OnTool, never throws it). Server side only; build it from the
    /// mode's ServerStart.
    /// Also here: the rope's tapes (one rigid joint from a segment to an anchor body, like game.gd tape() with
    /// tape_flex_deg 0) and <see cref="Leash"/> (tug_of_war.gd:386-406: a holder's legs pull through a spring).
    /// </summary>
    public sealed class Rope
    {
        /// <summary>The segments in order (index i = meta "rope" i).</summary>
        public readonly List<PropBody> Segs = new List<PropBody>();
        readonly List<ConfigurableJoint> _pins = new List<ConfigurableJoint>();
        readonly Dictionary<int, FixedJoint> _tapes = new Dictionary<int, FixedJoint>();
        /// <summary>Where each taped segment sits relative to its anchor (anchor, local offset): Project holds it there.</summary>
        readonly Dictionary<int, (EntityBase Anchor, Vec3 Local)> _tapePose = new Dictionary<int, (EntityBase, Vec3)>();

        // TUNE: PhysX values: the segments' solver iterations, PhysX's defaults (6 / 1). They were 40 / 12 for the
        // tug_8v8 gap guard, but PhysX solves a whole island at its bodies' highest count, so a player touching the
        // chain met a rope that answered like a much heavier body: tug_tape's hauler, walking into the segment next to
        // the one he holds, lost 1.0 m/s in one tick (Godot 0.36, the defaults 0.30; traced per tick 2026-12-10), the
        // walk stalled, BLUE's dummy rolled onto the tail and was knocked off, and the tape never tore. With the
        // defaults tug_tape tears at Godot's 5.85 s and every Tug lab is as close to Godot or closer (8v8 gap 0.97).
        public int SolverIterations = 6;
        public int SolverVelocityIterations = 1;

        /// <summary>Spawn <paramref name="n"/> segments from <paramref name="first"/> along <paramref name="dir"/>,
        /// <paramref name="segLen"/> apart (centre to centre), with the data <paramref name="dataOf"/>(i), and pin
        /// neighbours together. Clears an old rope first.</summary>
        public void Build(GameSession g, Vec3 first, Vec3 dir, int n, double segLen, Func<int, GdDict<string, object?>> dataOf, string tool = "rope")
        {
            Clear(g);
            var step = Vec3.Normalize(dir) * (float)segLen;
            for (int i = 0; i < n; i++)
            {
                var seg = (PropBody)g.SpawnAt("prop", first + step * i, Quat.Identity, dataOf(i));
                seg.Meta["rope"] = (long)i;
                seg.Meta["haul"] = true;
                if (tool != "")
                    seg.Meta["tool"] = tool;
                var rb = seg.GetComponent<Rigidbody>();
                rb.solverIterations = SolverIterations;
                rb.solverVelocityIterations = SolverVelocityIterations;
                Segs.Add(seg);
            }
            for (int i = 0; i + 1 < n; i++)
                _pins.Add(Pin(Segs[i], Segs[i + 1], first + step * (i + 0.5f)));
        }

        /// <summary>A pin joint (Godot PinJoint3D) between a and b at the world point <paramref name="at"/>.</summary>
        public static ConfigurableJoint Pin(EntityBase a, EntityBase b, Vec3 at)
        {
            var j = a.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = b.GetComponent<Rigidbody>();
            j.autoConfigureConnectedAnchor = false;
            var u = at.ToUnity();
            j.anchor = a.transform.InverseTransformPoint(u);
            j.connectedAnchor = b.transform.InverseTransformPoint(u);
            j.xMotion = ConfigurableJointMotion.Locked;
            j.yMotion = ConfigurableJointMotion.Locked;
            j.zMotion = ConfigurableJointMotion.Locked;
            j.angularXMotion = ConfigurableJointMotion.Free;
            j.angularYMotion = ConfigurableJointMotion.Free;
            j.angularZMotion = ConfigurableJointMotion.Free;
            j.enableCollision = false;
            return j;
        }

        /// <summary>_make_rope's first half: the pins go, the tapes come off, the segments despawn.</summary>
        public void Clear(GameSession g)
        {
            foreach (var j in _pins)
                if (j != null)
                    UnityEngine.Object.Destroy(j);
            _pins.Clear();
            for (int i = 0; i < Segs.Count; i++)
            {
                Untape(i);
                if (Segs[i] != null && Segs[i].Valid)
                    g.Despawn(Segs[i].Eid);
            }
            Segs.Clear();
            _tapes.Clear();
            _tapePose.Clear();
        }

        public int Count => Segs.Count;

        /// <summary>The segment index of <paramref name="e"/> (-1 = not part of this rope).</summary>
        public int IndexOf(IEntity? e)
        {
            if (e == null)
                return -1;
            for (int i = 0; i < Segs.Count; i++)
                if (ReferenceEquals(Segs[i], e))
                    return i;
            return -1;
        }

        public bool Valid(int i) => i >= 0 && i < Segs.Count && Segs[i] != null && Segs[i].Valid;

        /// <summary>The largest centre-to-centre distance of two neighbours (the labs' max_seg_gap).</summary>
        public double MaxGap()
        {
            double gap = 0.0;
            for (int i = 0; i + 1 < Segs.Count; i++)
                if (Valid(i) && Valid(i + 1))
                    gap = Math.Max(gap, Vec3.Distance(Segs[i].Position, Segs[i + 1].Position));
            return gap;
        }

        /// <summary>
        /// Rope projection (NEW, not in Godot; TUNE: PhysX). Jolt's pins hold a 16-player pull; PhysX's PGS lets a
        /// 4 kg-segment chain under several 4000 N leashes stretch metres apart (tug 3v3: 6 m gaps), and PhysX's own
        /// joint projection drags the whole chain one way. This pass works on velocities (so the physics step still
        /// resolves contacts: moving segments by hand pushed them into players and the depenetration knocked them):
        /// a taped segment is sent back to where it was taped; for every neighbour pair whose centres would end the
        /// coming step (dt) further apart than <paramref name="maxGap"/>, both get a velocity change along the pair,
        /// split by inverse mass (frozen and taped ones don't move), that brings them to it. Momentum-conserving
        /// between segments. Call it once per tick before the physics step (the mode's ServerTick).
        /// </summary>
        public void Project(double maxGap, double dt, int iterations = 30)
        {
            foreach (var kv in _tapePose)
                if (Valid(kv.Key) && kv.Value.Anchor != null && kv.Value.Anchor.Valid)
                {
                    var s = Segs[kv.Key];
                    s.Velocity = (PlayerBody.ToGlobal(kv.Value.Anchor, kv.Value.Local) - s.Position) / (float)dt;
                }
            int n = Segs.Count;
            if (_pos.Length < n)
            {
                _pos = new Vec3[n];
                _vel = new Vec3[n];
                _w = new double[n];
            }
            for (int i = 0; i < n; i++)
            {
                bool ok = Valid(i);
                _pos[i] = ok ? Segs[i].Position : Vec3.Zero;
                _vel[i] = ok ? Segs[i].Velocity : Vec3.Zero;
                _w[i] = !ok || Segs[i].Freeze || Taped(i) ? 0.0 : 1.0 / Math.Max(Segs[i].Mass, 1e-3);
            }
            bool changed = false;
            for (int it = 0; it < iterations; it++)
            {
                bool any = false;
                for (int i = 0; i + 1 < n; i++)
                {
                    if (!Valid(i) || !Valid(i + 1))
                        continue;
                    double w = _w[i] + _w[i + 1];
                    if (w <= 0.0)
                        continue;
                    var d = (_pos[i + 1] + _vel[i + 1] * (float)dt) - (_pos[i] + _vel[i] * (float)dt);
                    double len = d.Length();
                    if (len <= maxGap + 1e-4 || len < 1e-6)
                        continue;
                    any = true;
                    var dir = d / (float)len;
                    double dv = (len - maxGap) / dt;
                    _vel[i] += dir * (float)(dv * _w[i] / w);
                    _vel[i + 1] -= dir * (float)(dv * _w[i + 1] / w);
                }
                if (!any)
                    break;
                changed = true;
            }
            if (changed)
                for (int i = 0; i < n; i++)
                    if (_w[i] > 0.0)
                        Segs[i].Velocity = _vel[i];
        }

        Vec3[] _pos = new Vec3[0];
        Vec3[] _vel = new Vec3[0];
        double[] _w = new double[0];

        /// <summary>RigidBody3D.freeze on every segment (tug _freeze_round).</summary>
        public void Freeze(bool on)
        {
            for (int i = 0; i < Segs.Count; i++)
                if (Valid(i))
                    Segs[i].Freeze = on;
        }

        // ------------------------------------------------------------------ tape (game.gd:924-1010, the rope's part)

        public bool Taped(int seg) => _tapes.ContainsKey(seg);

        /// <summary>game.gd tape(a, b): segment <paramref name="seg"/> held rigidly where it is relative to
        /// <paramref name="anchor"/> (Generic6DOF with tape_flex_deg 0 -> a FixedJoint); the "taped" meta counters.</summary>
        public bool Tape(int seg, EntityBase anchor)
        {
            if (!Valid(seg) || anchor == null || !anchor.Valid)
                return false;
            Untape(seg);
            var s = Segs[seg];
            var j = s.gameObject.AddComponent<FixedJoint>();
            j.connectedBody = anchor.GetComponent<Rigidbody>();
            j.enableCollision = false;
            _tapes[seg] = j;
            _tapePose[seg] = (anchor, PlayerBody.ToLocal(anchor, s.Position));
            s.Meta["taped"] = (long)(GdVar.Int(s.Meta.Get("taped", 0L)) + 1);
            anchor.Meta["taped"] = (long)(GdVar.Int(anchor.Meta.Get("taped", 0L)) + 1);
            return true;
        }

        /// <summary>game.gd untape(a): every tape on the segment comes off. True if there was one.</summary>
        public bool Untape(int seg)
        {
            if (!_tapes.TryGetValue(seg, out var j))
                return false;
            _tapes.Remove(seg);
            _tapePose.Remove(seg);
            if (j != null)
            {
                if (j.connectedBody != null && j.connectedBody.GetComponent<EntityBase>() is EntityBase a)
                    a.Meta["taped"] = (long)Math.Max(0, GdVar.Int(a.Meta.Get("taped", 0L)) - 1);
                UnityEngine.Object.Destroy(j);
            }
            if (Valid(seg))
                Segs[seg].Meta["taped"] = 0L;
            return true;
        }

        // ------------------------------------------------------------------ holders

        /// <summary>tug_of_war.gd:281-285 _held_rope: the segment index <paramref name="p"/> holds (-1 = none).</summary>
        public int HeldBy(PlayerBody p) => p.GrabTarget is EntityBase t && t.Valid && t.Meta.ContainsKey("rope") ? IndexOf(t) : -1;

        /// <summary>tug_of_war.gd:386-401 _leash, one holder: walking away from your grip turns into rope tension. The
        /// spring force on the player (Godot space; zero inside the slack): the grip point against the haul hold point
        /// (0.9 m ahead, 0.45 up), flat, (dist - slack) * k capped at grip. The caller applies it to the player and
        /// the opposite (scaled) to the segment.</summary>
        public static Vec3 Leash(PlayerBody p, EntityBase seg, double slack, double k, double grip)
        {
            var gp = PlayerBody.ToGlobal(seg, p.GrabLocal);
            var hold = p.Position + p.Facing * 0.9f + Vec3.UnitY * 0.45f;
            var d = gp - hold;
            d.Y = 0f;
            double dist = d.Length();
            if (dist < slack)
                return Vec3.Zero;
            return d / (float)dist * (float)Math.Min((dist - slack) * k, grip);
        }
    }
}
