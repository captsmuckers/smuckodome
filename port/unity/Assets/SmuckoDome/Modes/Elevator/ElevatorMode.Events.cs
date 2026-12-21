using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.Elevator.ElevatorRules;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Elevator
{
    /// <summary>
    /// elevator.gd:1000-1145 _event's body (the 19 hijinks; Core picks and books the event, then calls
    /// <see cref="EventBody"/>) and prop.gd:304-322 _ai_step for the props they spawn ("bee", "hop"; the uncle is driven by
    /// the rules' TickHazards, the dummy has no AI), stepped here because PropBody has no AI yet (P4-S-PROP AI).
    /// </summary>
    public sealed partial class ElevatorMode
    {
        readonly GdDict<int, string> _ai = new GdDict<int, string>();
        readonly GdDict<int, double> _aiT = new GdDict<int, double>();

        Vec3 RndOn(double margin = 0.6)
        {
            double r = Rl.Half - margin;
            var g = Game.Rng;
            return new Vec3((float)g.RandfRange(-r, r), 0, (float)g.RandfRange(-r, r));
        }

        EntityBase Prop(Vec3 at, GdDict<string, object?> d, string ai = "")
        {
            var e = (EntityBase)Gs.SpawnAt("prop", at, Quat.Identity, d);
            if (ai != "")
            {
                _ai[e.Eid] = ai;
                _aiT[e.Eid] = 0.0;
            }
            return e;
        }

        static GdDict<string, object?> Sphere(double r, Rgba c) => P(("shape", "sphere"), ("radius", r), ("color", C(c)));

        List<PlayerBody> Bodies(List<ElvBody> bs)
        {
            var o = new List<PlayerBody>();
            foreach (var b in bs)
                if (PlayerOf(b.Pid) is PlayerBody pb)
                    o.Add(pb);
            return o;
        }

        void EventBody(string e, double dur)
        {
            var g = Game.Rng;
            int grid = Rl.Grid;
            double half = Rl.Half;
            switch (e)
            {
                case "BEES":
                    for (int i = 0; i < 6 + grid; i++)
                        Prop(RndOn(0.8) + Vec3.UnitY * (float)(3.0 + g.Randf() * 2.0), P(("parts", new List<object?> { Sphere(0.15, new Rgba(1, 0.85f, 0.1f)) }),
                            ("mass", 0.5), ("gravity", 0.0), ("damp", 2.0), ("life", dur + 2.0), ("fragility", 0.0), ("name", "")), "bee");
                    break;
                case "PIANO":
                    Prop(RndOn(1.1) + Vec3.UnitY * 12, P(("parts", new List<object?>
                    {
                        P(("size", L(1.5, 1.2, 0.6)), ("color", C(Black))),
                        P(("size", L(1.5, 0.06, 0.25)), ("offset", L(0, 0.1, -0.42)), ("color", C(White))),
                    }), ("mass", 200.0), ("life", dur), ("fragility", 0.0), ("name", "")));
                    break;
                case "TILT":
                    Rl.TiltTarget = Norm(new Vec3((float)g.RandfRange(-1, 1), 0, (float)g.RandfRange(-1, 1))) * (float)GdMath.DegToRad(14.0);
                    Rl.TiltT = 2.5;
                    break;
                case "EARTHQUAKE":
                {
                    var dir = Norm(new Vec3((float)g.RandfRange(-1, 1), 0, (float)g.RandfRange(-1, 1)));
                    foreach (var p in Bodies(Rl.Riders()))
                    {
                        p.ApplyCentralImpulse((dir * 3.5f + Vec3.UnitY * 1.5f) * p.Mass);
                        p.Knock(0.6);
                    }
                    break;
                }
                case "MARIACHI BAND":
                    for (int i = 0; i < 4 + (grid - 4); i++)
                        Prop(RndOn(0.8) + Vec3.UnitY * 2.5f, P(("parts", new List<object?> { P(("size", L(0.45, 1.1, 0.35)), ("color", L(0.9, 0.3, 0.2))) }),
                            ("mass", 10.0), ("life", dur + 3.0), ("bounce", 0.3), ("fragility", 0.0), ("name", "")), "hop");
                    break;
                case "GREASED FLOOR":
                    Rl.GreaseT = Math.Min(dur, 5.0);
                    foreach (var t in _tiles)
                        if (t != null && t.Valid) t.Slippery = true;
                    break;
                case "NO RAILINGS":
                    Rl.NorailT = dur;
                    break;
                case "OVERWEIGHT":
                    Rl.OverweightT = dur;
                    Game.Announce("BALANCE IT OR ELSE");
                    break;
                case "BOWLING BALL RAIN":
                    for (int i = 0; i < 3 + grid / 2; i++)
                        Prop(RndOn(0.6) + Vec3.UnitY * (float)(8.0 + i * 1.5), P(("parts", new List<object?> { Sphere(0.3, new Rgba(0.15f, 0.1f, 0.3f)) }),
                            ("mass", 12.0), ("life", dur + 2.0), ("bounce", 0.2), ("fragility", 0.0), ("name", "")));
                    break;
                case "FRIDGE DELIVERY":
                {
                    // 120 kg on one edge: twice a person. Shove it off or counter-balance it.
                    int a = (int)(g.Randi() % 4);
                    double r = half - 0.7, w = half - 1.1;
                    Vec3 spot = a switch
                    {
                        0 => new Vec3((float)-r, 0, (float)g.RandfRange(-w, w)),
                        1 => new Vec3((float)r, 0, (float)g.RandfRange(-w, w)),
                        2 => new Vec3((float)g.RandfRange(-w, w), 0, (float)-r),
                        _ => new Vec3((float)g.RandfRange(-w, w), 0, (float)r),
                    };
                    Prop(spot + Vec3.UnitY * 7.0f, P(("size", L(0.8, 1.7, 0.75)), ("color", C(White)), ("mass", 120.0), ("life", 20.0),
                        ("fragility", 0.0), ("name", ""), ("friction", 0.9)));
                    break;
                }
                case "WIND":
                {
                    double ang = g.Randf() * Math.PI * 2;
                    Rl.WindDir = new Vec3((float)Math.Cos(ang), 0, (float)Math.Sin(ang));
                    Rl.WindT = Math.Min(dur, 6.0);
                    var names = new (Vec3 D, string N)[] { (Vec3.UnitX, "LEFT"), (-Vec3.UnitX, "RIGHT"), (Vec3.UnitZ, "THE BALCONY"), (-Vec3.UnitZ, "THE FRONT") };
                    var best = names[0];
                    foreach (var d in names)
                        if (Vec3.Dot(d.D, Rl.WindDir) > Vec3.Dot(best.D, Rl.WindDir))
                            best = d;
                    Game.Announce("WIND FROM " + best.N);
                    // junk blowing through so you can see which way it goes
                    for (int i = 0; i < 5; i++)
                    {
                        var at = -Rl.WindDir * (float)(half + 3.5) + new Vec3((float)g.RandfRange(-2, 2), (float)(1.0 + g.Randf() * 2.0), (float)g.RandfRange(-2, 2));
                        var v = Rl.WindDir * 7.0f;
                        Prop(at, P(("size", L(0.4, 0.02, 0.3)), ("color", L(0.9, 0.9, 0.85)), ("mass", 0.3), ("gravity", 0.1), ("damp", 0.2), ("life", 4.0),
                            ("fragility", 0.0), ("name", ""), ("nograb", true), ("vel", V(v))));
                    }
                    break;
                }
                case "LOW BEAM":
                    // a girder sweeps across the floor at shin height: JUMP it or get herded to one side
                    Rl.BeamAxis = (int)(g.Randi() % 2);
                    Rl.BeamDir = g.Randf() < 0.5 ? 1.0 : -1.0;
                    Rl.BeamT = 0.0;
                    Rl.Beam = true;
                    _beam = Kin(Rl.PlatformXf * new Vec3((float)(-half * Rl.BeamDir), 0.45f, 0), Rot(Rl.PlatformXf),
                        P(("size", L(0.25, 0.25, 2 * half + 0.6)), ("color", L(0.95, 0.45, 0.1))),
                        P(("size", L(0.27, 0.08, 2 * half + 0.62)), ("color", C(Black)), ("nocol", true)));
                    Game.Announce("JUMP!");
                    break;
                case "TRAP DOOR":
                {
                    // the middle opens up: the one place everybody likes to stand
                    double rad = R.Tile * (grid >= 7 ? 1.5 : 1.05);
                    Rl.TrapTiles.Clear();
                    for (int i = 0; i < Rl.TileState.Count; i++)
                    {
                        var c = Rl.TileLocal(i);
                        if (Rl.TileState[i] == 0 && new System.Numerics.Vector2(c.X, c.Z).Length() <= rad)
                        {
                            Rl.TrapTiles.Add(i);
                            Rl.TileState[i] = 3;
                            if (i < _tiles.Count && _tiles[i] is KinematicBody t) t.NetFlags = 1;
                        }
                    }
                    Rl.TrapT = 0.0;
                    Game.Announce("GET OUT OF THE MIDDLE");
                    break;
                }
                case "BOUNCY FLOOR":
                    Rl.BounceT = Math.Min(dur, 5.5);
                    Rl.BounceNext = 0.6;
                    Game.Announce("BOING BOING BOING");
                    break;
                case "BEACH BALLS":
                {
                    var cols = new[] { new Rgba(1, 0.3f, 0.3f), new Rgba(0.3f, 0.6f, 1), new Rgba(1, 0.9f, 0.2f), new Rgba(0.4f, 0.9f, 0.4f) };
                    for (int i = 0; i < 3 + grid / 2; i++)
                        Prop(RndOn(0.8) + Vec3.UnitY * (float)(5.0 + i), P(("parts", new List<object?> { Sphere(0.6, cols[i % cols.Length]) }),
                            ("mass", 3.0), ("bounce", 0.75), ("damp", 0.1), ("life", dur + 3.0), ("fragility", 0.0), ("name", "")));
                    break;
                }
                case "LARGE UNCLE":
                {
                    var u = Prop(RndOn(1.0) + Vec3.UnitY * 4.0f, P(("size", L(0.9, 1.9, 0.7)), ("color", L(0.5, 0.35, 0.7)), ("mass", 150.0), ("fragility", 0.0),
                        ("name", ""), ("lock_tilt", true), ("friction", 0.9), ("life", 25.0)));
                    Rl.Uncles.Add(new ElvBody { Tag = "uncle" + u.Eid, Mass = 150.0, Pos = u.Position });
                    Game.Announce("He walks to the low side. Shove him off!");
                    break;
                }
                case "THE FLOOR IS LAVA":
                {
                    // one half of the floor gets hot: everybody crowds onto the other half... and it tips
                    int ax = (int)(g.Randi() % 2);
                    double sg = g.Randf() < 0.5 ? 1.0 : -1.0;
                    Rl.LavaTiles.Clear();
                    for (int i = 0; i < Rl.TileState.Count; i++)
                    {
                        var c = Rl.TileLocal(i);
                        double v = ax == 0 ? c.X : c.Z;
                        if (Rl.TileState[i] == 0 && v * sg > 0.1)
                        {
                            Rl.LavaTiles.Add(i);
                            Rl.TileState[i] = 4;
                            if (i < _tiles.Count && _tiles[i] is KinematicBody t) t.NetFlags = 1;
                        }
                    }
                    Rl.LavaT = 0.0;
                    Game.Announce("GET OFF THE GLOWING TILES");
                    break;
                }
                case "TELEPORTER MALFUNCTION":
                {
                    // only riders standing on the floor; a full rotation: everyone ends up where somebody else was
                    var rs = Bodies(Rl.Standing());
                    var spots = new List<Vec3>();
                    foreach (var p in rs)
                        spots.Add(p.Position);
                    for (int i = 0; i < rs.Count; i++)
                    {
                        var to = spots[(i + 1) % rs.Count];
                        Game.Fx("poof", rs[i].Position, 0.7);
                        Respawn(rs[i], to + Vec3.UnitY * 0.3f);
                        rs[i].Knock(0.3);
                    }
                    Game.Announce("Wait, where am I?");
                    break;
                }
                case "SEESAW":
                    Rl.SeesawAxis = g.Randf() < 0.5 ? Vec3.UnitX : Vec3.UnitZ;
                    Rl.SeesawT = Math.Min(dur, 6.0);
                    break;
            }
        }

        static Vec3 Norm(Vec3 v) => v.LengthSquared() > 1e-12f ? Vec3.Normalize(v) : Vec3.Zero;

        /// <summary>prop.gd:304-322 _ai_step "bee" (chase the nearest player still in, bump them) and "hop".</summary>
        void AiStep(double dt)
        {
            var g = Game.Rng;
            foreach (int eid in _ai.Keys())
            {
                if (!(Game.Entities.TryGetValue(eid, out var en) && en is PropBody pr && pr.Valid))
                {
                    _ai.Remove(eid);
                    _aiT.Remove(eid);
                    continue;
                }
                double t = _aiT.Get(eid, 0.0) - dt;
                _aiT[eid] = t;
                if (_ai[eid] == "bee")
                {
                    PlayerBody? tgt = null;
                    float bd = float.MaxValue;
                    foreach (var kv in Game.PlayersByPeer)
                        if (kv.Value is PlayerBody pb && pb.Valid && !pb.Eliminated)
                        {
                            float d = Vec3.DistanceSquared(pb.Position, pr.Position);
                            if (d < bd)
                            {
                                bd = d;
                                tgt = pb;
                            }
                        }
                    if (tgt == null)
                        continue;
                    var to = tgt.Position + Vec3.UnitY * 0.4f - pr.Position;
                    double k = Rl.T * 8.0 + eid;
                    var wob = new Vec3((float)Math.Sin(k * 1.3), (float)Math.Cos(k * 1.7), (float)Math.Sin(k * 2.1));
                    pr.ApplyCentralForce((Norm(to) * 14.0f + wob * 8.0f) * pr.Mass);
                    if (to.Length() < 0.9f && t <= 0.0)
                    {
                        _aiT[eid] = 0.5;
                        var push = Norm(new Vec3((float)g.RandfRange(-1, 1), 0.5f, (float)g.RandfRange(-1, 1)));
                        tgt.ApplyCentralImpulse(push * 2.5f * tgt.Mass);
                    }
                }
                else if (_ai[eid] == "hop" && t <= 0.0)
                {
                    _aiT[eid] = g.RandfRange(0.6, 1.4);
                    pr.ApplyCentralImpulse(new Vec3((float)g.RandfRange(-3, 3), 5.5f, (float)g.RandfRange(-3, 3)) * pr.Mass);
                    // apply_torque_impulse(y * mass): EntityBase has no torque impulse; a spin of the same sign instead
                    // (TUNE: PhysX caps it at maxAngularVelocity 7 rad/s anyway)
                    pr.AngularVelocity += new Vec3(0, (float)g.RandfRange(-2, 2) * 3f, 0);
                }
            }
        }
    }
}
