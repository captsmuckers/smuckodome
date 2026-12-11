using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Cards P4-PB-13 / PB-14 (problem bodies): paintball.gd:1447-1613 Biscuit the dog (steals reserve paint, drops it as
    /// a jug when painted or slapped, DOG_HITS send him inside), gun_parts (the markers' primitive bodies), 1614-1697 the
    /// leaf blower (a gust that shoves whoever has no cover behind them) and the robo-mower (lanes across the yard, eats
    /// hedges, launches people); the engine half of _stop_problems (1363-1388) and the storm's slippery lawn.
    /// </summary>
    public sealed partial class PaintballMode
    {
        public EntityBase? Dog, Mower;
        EntityBase? _dogCarry;
        double _dogT;
        int _dogVictim;
        Vec3 _dogTarget;
        public int DogHits;
        readonly Dictionary<int, double> _dogImmune = new Dictionary<int, double>();
        int _dogChase;
        double _dogChaseT;
        double _windDir = 1.0;
        int _mowLane;
        double _mowDir = 1.0;
        readonly Dictionary<int, List<double>> _stealTimes = new Dictionary<int, List<double>>();

        static readonly Rgba DogBrown = new Rgba(0.75f, 0.5f, 0.25f), DogLeg = new Rgba(0.7f, 0.45f, 0.22f), DogEar = new Rgba(0.45f, 0.28f, 0.15f);

        /// <summary>The engine half of paintball.gd:1363-1388 _stop_problems (after Core's).</summary>
        void StopEngineProblems()
        {
            SetGroundFriction(1.0);
            foreach (var e in new[] { Dog, Mower, _dogCarry })
                if (e != null && e.Valid)
                    Game.Despawn(e.Eid);
            Dog = null;
            Mower = null;
            _dogCarry = null;
            _dogVictim = 0;
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
                if (kv.Value is EntityBase e && e.Valid && e.Meta.Has("loose"))
                    Game.Despawn(e.Eid);
        }

        /// <summary>The lawn's friction (the storm: 0.15; pb_map.gd ground.physics_material_override).</summary>
        void SetGroundFriction(double f)
        {
            var g = Map?.Ground;
            if (g == null)
                return;
            foreach (var c in g.GetComponentsInChildren<Collider>())
            {
                var mat = c.sharedMaterial != null ? c.sharedMaterial : new PhysicsMaterial("ground");
                mat.dynamicFriction = (float)f;
                mat.staticFriction = (float)f;
                mat.frictionCombine = PhysicsMaterialCombine.Minimum;
                c.sharedMaterial = mat;
            }
        }

        // ================================================================== IPbProblemHooks

        void IPbProblemHooks.SpawnDog() { FlushOut(); SpawnDog(); }
        void IPbProblemHooks.TickDog(double dt) { FlushOut(); TickDog(dt); }
        void IPbProblemHooks.TickBlower(double dt) { FlushOut(); TickBlower(dt); }
        void IPbProblemHooks.SpawnMower() { FlushOut(); SpawnMower(); }
        void IPbProblemHooks.TickMower(double dt) { FlushOut(); TickMower(dt); }

        // ================================================================== Biscuit (1447-1586)

        /// <summary>paintball.gd:1447-1466 _spawn_dog.</summary>
        void SpawnDog()
        {
            if (Dog != null && Dog.Valid)
                return;   // (one Biscuit: a problem started twice never orphans a dog)
            var d = new GdDict<string, object?>
            {
                ["name"] = "Biscuit",
                ["parts"] = new List<object?>
                {
                    PartBox(new Vec3(0.32f, 0.32f, 0.75f), DogBrown),
                    PartSphere(0.2, new Rgba(0.8f, 0.55f, 0.3f), new Vec3(0, 0.22f, -0.45f)),
                    PartBox(new Vec3(0.12f, 0.2f, 0.06f), DogEar, new Vec3(-0.13f, 0.38f, -0.42f), nocol: true),
                    PartBox(new Vec3(0.12f, 0.2f, 0.06f), DogEar, new Vec3(0.13f, 0.38f, -0.42f), nocol: true),
                    PartSphere(0.06, Black, new Vec3(0, 0.22f, -0.66f), nocol: true),
                    PartBox(new Vec3(0.06f, 0.06f, 0.35f), DogBrown, new Vec3(0, 0.22f, 0.48f), nocol: true, rot: new Vec3(-35, 0, 0)),
                    PartBox(new Vec3(0.08f, 0.25f, 0.08f), DogLeg, new Vec3(-0.1f, -0.24f, -0.28f), nocol: true),
                    PartBox(new Vec3(0.08f, 0.25f, 0.08f), DogLeg, new Vec3(0.1f, -0.24f, -0.28f), nocol: true),
                    PartBox(new Vec3(0.08f, 0.25f, 0.08f), DogLeg, new Vec3(-0.1f, -0.24f, 0.28f), nocol: true),
                    PartBox(new Vec3(0.08f, 0.25f, 0.08f), DogLeg, new Vec3(0.1f, -0.24f, 0.28f), nocol: true),
                },
                ["mass"] = 14.0, ["fragility"] = 0.0, ["lock_tilt"] = true, ["damp"] = 0.5, ["label_h"] = 0.7,
                ["status"] = new List<object?> { "BISCUIT", "PAINT THIEF" },
            };
            Dog = (EntityBase)Gs.SpawnAt("prop", S.Map!.DogStart, Quat.Identity, d);
            _dogT = 2.0;
            _dogVictim = 0;
            Dog.Meta["assist_target"] = true;
            DogHits = 0;
            _dogImmune.Clear();
            _dogChase = 0;
        }

        static int Grabbers(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;

        /// <summary>paintball.gd:1471-1526 _tick_dog: he runs at whoever still has reserve paint, steals it and does
        /// zoomies with the jug in his mouth.</summary>
        void TickDog(double dt)
        {
            var dog = Dog;
            if (dog == null || !dog.Valid)
                return;
            _dogT -= dt;
            Vec3 target;
            double speed = 7.0;
            var m = S.Map!;
            double hx = m.Half.X - 4.0, hz = m.Half.Y - 3.0;
            var dpos = dog.Position;
            if (_dogVictim != 0)
            {
                if (Grabbers(dog) > 0)
                {
                    DogDrop();
                    return;
                }
                if (_dogT <= 0.0 || dpos.DistanceTo(_dogTarget) < 1.5f)
                {
                    _dogTarget = new Vec3((float)Game.Rng.RandfRange(-hx, hx), 0, (float)Game.Rng.RandfRange(-hz, hz));
                    _dogT = 2.5;
                }
                target = _dogTarget;
                speed = 6.0;
                if (_dogCarry != null && _dogCarry.Valid)
                {
                    _dogCarry.Position = dpos + Vec3.Transform(new Vec3(0.0f, 0.2f, -0.75f), dog.Rotation);
                    _dogCarry.Rotation = dog.Rotation;
                }
            }
            else
            {
                PlayerBody? best = null;
                double bd = 1e9;
                foreach (var p in Players())
                {
                    if (IsOut(p.PeerId) || Ps(p.PeerId).Res <= 0)
                        continue;
                    if ((_dogImmune.TryGetValue(p.PeerId, out var im) ? im : -1.0) > S.Clock)
                        continue;
                    double d = p.Position.DistanceTo(dpos) + 8.0 * S.DogVictims.Get(p.PeerId, 0);
                    if (d < bd)
                    {
                        bd = d;
                        best = p;
                    }
                }
                if (best != null && _dogT <= 0.0)
                {
                    if (best.PeerId != _dogChase)
                    {
                        _dogChase = best.PeerId;
                        _dogChaseT = 0.0;
                    }
                    _dogChaseT += dt;
                    if (_dogChaseT > R.DogChaseMax)
                    {
                        _dogImmune[_dogChase] = S.Clock + 8.0;
                        _dogChase = 0;
                        best = null;
                    }
                }
                if (best != null)
                    bd = best.Position.DistanceTo(dpos);
                if (best == null || _dogT > 0.0)
                {
                    target = dpos + new Vec3((float)Math.Sin(S.Clock), 0, (float)Math.Cos(S.Clock * 0.7)) * 2.0f;
                    speed = 3.0;
                }
                else
                {
                    target = best.Position;
                    if (bd < 1.1)
                        DogSteal(best);
                }
            }
            if (Dog == null || !Dog.Valid)
                return;
            var to = target - dpos;
            to.Y = 0f;
            var v = dog.Velocity;
            var hv = new Vec3(v.X, 0, v.Z);
            if (to.Length() > 0.2f)
            {
                dog.ApplyCentralForce((Vec3.Normalize(to) * (float)speed - hv) * 8.0f * dog.Mass);
                double want = Math.Atan2(-to.X, -to.Z);
                var f = Vec3.Transform(new Vec3(0, 0, -1), dog.Rotation);
                double yaw = Math.Atan2(-f.X, -f.Z);
                var av = dog.AngularVelocity;
                av.Y = (float)GdMath.Clamp(GdMath.Wrapf(want - yaw, -Math.PI, Math.PI) * 8.0, -10.0, 10.0);
                dog.AngularVelocity = av;
            }
            if (dpos.Y < 0.5f && Game.Rng.Randf() < dt * 1.5)
                dog.ApplyCentralImpulse(Vec3.UnitY * 2.5f * dog.Mass);
        }

        /// <summary>paintball.gd:1530-1546 _dog_steal: your RESERVE (not the magazine) goes, in his mouth.</summary>
        void DogSteal(PlayerBody p)
        {
            if (Lab == "paintball_dog")
            {
                if (!_stealTimes.TryGetValue(p.PeerId, out var ts))
                    _stealTimes[p.PeerId] = ts = new List<double>();
                if (ts.Count > 0)
                    S.LabM["min_gap_same_player"] = Math.Min(S.LabM.TryGetValue("min_gap_same_player", out var mg) ? Convert.ToDouble(mg) : 999.0, S.Clock - ts[ts.Count - 1]);
                ts.Add(S.Clock);
            }
            var s = Ps(p.PeerId);
            s.Res = 0;
            _dogVictim = p.PeerId;
            S.DogVictims[p.PeerId] = S.DogVictims.Get(p.PeerId, 0) + 1;
            _dogT = 0.0;
            var d = new GdDict<string, object?>
            {
                ["parts"] = new List<object?>
                {
                    PartCyl(0.16, 0.32, new Rgba(0.95f, 0.97f, 1.0f), nocol: true),
                    PartCyl(0.07, 0.1, TeamCol[Math.Clamp(p.Team, 0, 1)], new Vec3(0, 0.2f, 0), nocol: true),
                },
                ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
            };
            _dogCarry = (EntityBase)Gs.SpawnAt("prop", Dog!.Position, Quat.Identity, d);
            Fx("poof", p.Position, 0.6);
        }

        /// <summary>paintball.gd:1550-1566 _dog_hit: a paint hit or slap; enough of them send him inside.</summary>
        public void DogHit(int by, string why)
        {
            if (Dog == null || !Dog.Valid)
                return;
            DogDrop();
            DogHits += 1;
            S.LabM["dog_hits_total"] = (S.LabM.TryGetValue("dog_hits_total", out var n) ? Convert.ToInt64(n) : 0L) + 1;
            if (DogHits >= R.DogHits)
            {
                if (by != 0)
                    S.DogCatchers[by] = S.DogCatchers.Get(by, 0) + 1;
                Fx("poof", Dog.Position, 1.0);
                if (_dogCarry != null && _dogCarry.Valid)
                    Game.Despawn(_dogCarry.Eid);
                _dogCarry = null;
                Game.Despawn(Dog.Eid);
                Dog = null;
            }
        }

        /// <summary>paintball.gd:1569-1582 _dog_drop: what he carries falls as a jug anyone can grab.</summary>
        void DogDrop()
        {
            if (_dogVictim == 0 || Dog == null || !Dog.Valid)
                return;
            if (_dogCarry != null && _dogCarry.Valid)
                Game.Despawn(_dogCarry.Eid);
            _dogCarry = null;
            var j = SpawnPickup("jug", Dog.Position, false);
            j.Meta["loose"] = true;
            _dogImmune[_dogVictim] = S.Clock + R.DogImmune;
            _dogVictim = 0;
            _dogChase = 0;
            _dogT = 5.0;
        }

        // ================================================================== gun bodies (1585-1611)

        /// <summary>paintball.gd:1589-1611 gun_parts: a paintball gun's primitive body (also the pickups' look).</summary>
        public static List<object?> GunParts(string kind, Rgba c, bool nocol)
        {
            switch (kind)
            {
                case "slugger":
                    return new List<object?>
                    {
                        PartBox(new Vec3(0.14f, 0.16f, 0.85f), new Rgba(0.2f, 0.18f, 0.16f), nocol: nocol),
                        PartCyl(0.06, 0.4, new Rgba(0.1f, 0.1f, 0.1f), new Vec3(0, 0.02f, -0.55f), nocol: true, rot: new Vec3(90, 0, 0)),
                        PartSphere(0.1, c, new Vec3(0, 0.15f, 0.1f), nocol: true),
                        PartBox(new Vec3(0.06f, 0.08f, 0.2f), new Rgba(0.15f, 0.15f, 0.15f), new Vec3(0, 0.12f, -0.15f), nocol: true),
                        PartBox(new Vec3(0.08f, 0.2f, 0.08f), new Rgba(0.2f, 0.2f, 0.2f), new Vec3(0, -0.15f, 0.15f), nocol: true),
                    };
                case "splatter":
                    return new List<object?>
                    {
                        PartBox(new Vec3(0.22f, 0.18f, 0.55f), new Rgba(0.18f, 0.2f, 0.25f), nocol: nocol),
                        PartCyl(0.11, 0.2, new Rgba(0.1f, 0.1f, 0.1f), new Vec3(0, 0.0f, -0.36f), nocol: true, rot: new Vec3(90, 0, 0)),
                        PartSphere(0.15, c, new Vec3(0, 0.18f, 0.05f), nocol: true),
                        PartBox(new Vec3(0.08f, 0.2f, 0.08f), new Rgba(0.2f, 0.2f, 0.2f), new Vec3(0, -0.15f, 0.12f), nocol: true),
                    };
            }
            return new List<object?>
            {
                PartBox(new Vec3(0.12f, 0.16f, 0.6f), new Rgba(0.15f, 0.15f, 0.17f), nocol: nocol),
                PartSphere(0.13, c, new Vec3(0, 0.17f, 0.05f), nocol: true),
                PartBox(new Vec3(0.08f, 0.2f, 0.08f), new Rgba(0.2f, 0.2f, 0.2f), new Vec3(0, -0.15f, 0.12f), nocol: true),
            };
        }

        // ================================================================== the leaf blower (1614-1648)

        /// <summary>paintball.gd:1615-1648 _tick_blower: Gary revs up (warning), then a 4 s gust across the yard.</summary>
        void TickBlower(double dt)
        {
            S.WindT -= dt;
            if (S.WindT <= 0.0)
            {
                if (S.Wind != Vec3.Zero)
                {
                    S.Wind = Vec3.Zero;
                    S.WindT = 7.0;
                    S.WindWarn = false;
                }
                else if (!S.WindWarn)
                {
                    S.WindWarn = true;
                    _windDir = -_windDir;
                    S.WindT = 2.5;
                    SendAll("_c_rev", new object?[] { _windDir });
                }
                else
                {
                    S.Wind = new Vec3(0, 0, (float)(14.0 * _windDir));
                    S.WindT = 4.0;
                }
            }
            if (S.Wind == Vec3.Zero)
                return;
            var wd = Vec3.Normalize(S.Wind);
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
            {
                if (!(kv.Value is EntityBase e) || !e.Valid || e.Freeze)
                    continue;
                bool isPl = e is PlayerBody;
                if (isPl && IsOut(((PlayerBody)e).PeerId))
                    continue;
                var hit = Game.Physics.Ray(e.Position, e.Position - wd * 5.0f, 0xFFFFFFFFu, new[] { e.Eid });
                if (hit is RayHit h && (!(h.Entity is EntityBase he) || he.Freeze || he.Mass > 25.0f))
                    continue;
                if (e is PlayerBody p)
                {
                    p.ApplyCentralForce(wd * (p.Knocked <= 0.0 ? 2200.0f : 900.0f));
                    if (Game.Rng.Randf() < dt * 0.35 && p.Knocked <= 0.0)
                        p.Knock(0.8);
                }
                else
                    e.ApplyCentralForce(wd * Math.Min(e.Mass, 30.0f) * 14.0f);
            }
        }

        // ================================================================== the robo-mower (1651-1694)

        /// <summary>paintball.gd:1651-1659 _spawn_mower (frozen kinematic: the mode drives it).</summary>
        void SpawnMower()
        {
            _mowLane = 0;
            _mowDir = 1.0;
            var d = new GdDict<string, object?>
            {
                ["name"] = "ROBO-MOWER",
                ["parts"] = new List<object?>
                {
                    PartBox(new Vec3(1.3f, 0.55f, 1.0f), new Rgba(0.9f, 0.35f, 0.1f)),
                    PartBox(new Vec3(0.4f, 0.15f, 0.4f), new Rgba(0.2f, 0.9f, 0.3f), new Vec3(0, 0.35f, 0), nocol: true),
                },
                ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 200.0, ["label_h"] = 1.1,
                ["status"] = new List<object?> { "ROBO-MOWER" },
            };
            Mower = (EntityBase)Gs.SpawnAt("prop", new Vec3(-S.Map!.Half.X - 1, 0.45f, -1.5f), Quat.Identity, d);
        }

        /// <summary>paintball.gd:1663-1694 _tick_mower: lanes across the yard, eating hedges and launching people.</summary>
        void TickMower(double dt)
        {
            if (Mower == null || !Mower.Valid)
                return;
            var m = S.Map!;
            var lanes = m.MowerLanes;
            double z = lanes[_mowLane % lanes.Count];
            var p = Mower.Position;
            p.X += (float)(_mowDir * 4.0 * dt);
            p.Z = (float)GdMath.MoveToward(p.Z, z, 3.0 * dt);
            if (Math.Abs(p.X) > m.Half.X + 1.0)
            {
                _mowDir = -_mowDir;
                _mowLane += 1;
                p.X = Math.Sign(p.X) * (m.Half.X + 0.99f);
            }
            Mower.Position = new Vec3(p.X, 0.45f, p.Z);
            Mower.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(-Math.PI * 0.5 * _mowDir));
            for (int i = 0; i < Hedges.Count; i++)
            {
                var h = Hedges[i];
                if (h == null || !h.Valid)
                    continue;
                Vec3 c = m.Hedges[i].Centre, sz = m.Hedges[i].Size;
                if (Math.Abs(p.X - c.X) < sz.X * 0.5 + 0.7 && Math.Abs(p.Z - c.Z) < sz.Z * 0.5 + 0.6)
                {
                    Fx("poof", h.Position, 1.5);
                    Game.Despawn(h.Eid);
                    Hedges[i] = null;
                }
            }
            foreach (var e in Players())
            {
                if (IsOut(e.PeerId))
                    continue;
                var d = e.Position - p;
                d.Y = 0f;
                if (d.Length() < 1.2f && e.Knocked <= 0.0)
                {
                    e.ApplyCentralImpulse((Vec3.Normalize(d) * 5.0f + new Vec3((float)(_mowDir * 3.0), 6.0f, 0)) * e.Mass);
                    e.Knock(1.4);
                }
            }
        }
    }
}
