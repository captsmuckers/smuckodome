using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>The bodies the rules touch (ILunchBody over a PlayerBody or a prop) and the spawns whose look is the
    /// engine's (lunch_wars.gd 843-853 _spawn_piece, 973-983 _spawn_lunch, 1091-1226 the toys' parts, 1796-1822 the
    /// towers, 2019 the fort panels, 6625-6631 the camp monsters). One wrapper per entity, so the rules' reference
    /// compares (a toy's target, the lunch carrier) work.</summary>
    public sealed partial class LunchWarsMode
    {
        /// <summary>A kid (a PlayerBody) or a toy / building (a prop) as the rules see it.</summary>
        public sealed class LwBody : ILunchBody
        {
            public readonly EntityBase N;
            readonly LunchWarsMode _m;
            readonly PlayerBody? _p;

            public LwBody(LunchWarsMode m, EntityBase n)
            {
                _m = m;
                N = n;
                _p = n as PlayerBody;
            }

            public int PeerId => _p != null ? _p.PeerId : 0;
            public int Eid => N.Eid;
            public bool IsPlayer => _p != null;
            public bool IsToy => _p == null && N.Meta.ContainsKey("toy");
            public bool Valid => N != null && N.Valid;
            public Vec3 Position { get => N.Position; set => N.Position = value; }
            public Vec3 Velocity { get => N.Velocity; set => N.Velocity = value; }
            public float Mass => N.Mass;

            public Vec3 Facing
            {
                get => _p != null ? _p.Facing : _m.Forward(N);
                set
                {
                    if (_p != null)
                        _p.Facing = value;
                }
            }

            public double Knocked => _p != null ? _p.Knocked : 0.0;
            public bool Grabbing => _p != null && _p.GrabTarget != null;

            public double SlapAnim
            {
                get => _p != null ? _p.SlapAnim : 0.0;
                set
                {
                    if (_p != null)
                        _p.SlapAnim = value;
                }
            }

            public void SetSpeedMod(double speed)
            {
                if (_p != null)
                    _p.Mods["speed"] = speed;
            }

            public long ButtonMask
            {
                get => _p != null ? _p.ButtonMask : -1;
                set
                {
                    if (_p != null)
                        _p.ButtonMask = (int)value;
                }
            }

            public void ApplyImpulse(Vec3 impulse) => N.ApplyCentralImpulse(impulse);

            public void Knock(double secs)
            {
                if (_p != null)
                    _p.Knock(secs);
            }

            public int GrabEid => _p != null && _p.GrabTarget != null && _p.GrabTarget.Valid ? _p.GrabTarget.Eid : 0;
            public void ApplyForce(Vec3 force) => N.ApplyCentralForce(force);

            public void SetKnocked(double secs)
            {
                if (_p != null)
                    _p.Knocked = secs;
            }
        }

        readonly Dictionary<EntityBase, LwBody> _bodies = new Dictionary<EntityBase, LwBody>();

        /// <summary>The one wrapper for an entity.</summary>
        public LwBody Body(IEntity e)
        {
            var n = (EntityBase)e;
            if (!_bodies.TryGetValue(n, out var b))
            {
                if (_bodies.Count > 4096)
                    Prune();
                b = new LwBody(this, n);
                _bodies[n] = b;
            }
            return b;
        }

        void Prune()
        {
            var dead = new List<EntityBase>();
            foreach (var kv in _bodies)
                if (!kv.Value.Valid)
                    dead.Add(kv.Key);
            foreach (var n in dead)
                _bodies.Remove(n);
        }

        /// <summary>-global_basis.z (Godot space).</summary>
        Vec3 Forward(IEntity e) => Vec3.Transform(new Vec3(0, 0, -1), e.Rotation);

        // ------------------------------------------------------------------ spawn data (Godot-shaped: lists, longs)

        static List<object?> Col(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
        static List<object?> Vl(Vec3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };

        /// <summary>A spawn dict from the rules (Rgba / Vector3 / int values) in the wire's types.</summary>
        static object? Norm(object? v)
        {
            switch (v)
            {
                case Rgba c: return Col(c);
                case Vec3 x: return Vl(x);
                case int i: return (long)i;
                case float f: return (double)f;
                case GdDict<string, object?> d:
                    var o = new GdDict<string, object?>();
                    foreach (var kv in d)
                        o[kv.Key] = Norm(kv.Value);
                    return o;
                case List<object?> l:
                    var ol = new List<object?>();
                    foreach (var x2 in l)
                        ol.Add(Norm(x2));
                    return ol;
                default: return v;
            }
        }

        static GdDict<string, object?> Part(Vec3 size, Rgba c, Vec3 off = default, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["size"] = Vl(size), ["color"] = Col(c) };
            if (off != default) d["offset"] = Vl(off);
            if (nocol) d["nocol"] = true;
            return d;
        }

        static GdDict<string, object?> CylP(double r, double h, Rgba c, Vec3 off = default, bool nocol = true, Vec3 rot = default)
        {
            var d = new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = r, ["height"] = h, ["color"] = Col(c) };
            if (off != default) d["offset"] = Vl(off);
            if (rot != default) d["rot"] = Vl(rot);
            if (nocol) d["nocol"] = true;
            return d;
        }

        static GdDict<string, object?> SphP(double r, Rgba c, Vec3 off = default, bool nocol = true)
        {
            var d = new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = r, ["color"] = Col(c) };
            if (off != default) d["offset"] = Vl(off);
            if (nocol) d["nocol"] = true;
            return d;
        }

        IEntity SpawnProp(Vec3 pos, GdDict<string, object?> d, double yaw = 0.0) => Game.Spawn("prop", pos, (float)yaw, new SpawnData { Values = d });

        // ------------------------------------------------------------------ the buildings

        /// <summary>lunch_wars.gd 843-853 _spawn_piece.</summary>
        int SpawnPiece(int t, int i, Vec3 pos, Vec3 size, bool door)
        {
            var col = door ? Wood : LunchRules.TEAM_COLORS[t].Lerp(Wall, 0.55);
            var e = SpawnProp(pos, new GdDict<string, object?>
            {
                ["size"] = Vl(size), ["color"] = Col(col), ["frozen"] = true, ["nograb"] = true, ["mass"] = 15.0, ["fragility"] = 0.0,
                ["name"] = LunchRules.TEAM_NAMES[t] + " " + (door ? "door" : "wall"), ["friction"] = 0.8,
            });
            e.Meta["piece"] = (long)t;
            return e.Eid;
        }

        /// <summary>lunch_wars.gd 973-983 _spawn_lunch.</summary>
        int SpawnLunch(int t, Vec3 pos)
        {
            var col = LunchRules.TEAM_COLORS[t];
            var e = SpawnProp(pos, new GdDict<string, object?>
            {
                ["parts"] = new List<object?>
                {
                    Part(V(0.8, 0.45, 0.5), col), Part(V(0.82, 0.08, 0.52), White, V(0, 0.12, 0), true), Part(V(0.4, 0.1, 0.08), Black, V(0, 0.3, 0), true),
                },
                ["mass"] = 20.0, ["fragility"] = 0.0, ["name"] = LunchRules.TEAM_NAMES[t] + " LUNCH BOX", ["friction"] = 0.9,
            });
            e.Meta["lunch"] = (long)t;
            return e.Eid;
        }

        /// <summary>lunch_wars.gd 1796-1822 _build_tower's body.</summary>
        int SpawnTower(int t, int i, string kind, Vec3 pos)
        {
            var col = LunchRules.TEAM_COLORS[t];
            double h = kind == "roof" ? 3.4 : 3.0;
            List<object?> parts;
            if (kind == "roof")
                parts = new List<object?>
                {
                    Part(V(1.1, h, 1.1), new Rgba(0.82f, 0.8f, 0.75f)), Part(V(1.4, 0.3, 1.4), col, V(0, h * 0.5 - 0.1, 0), true),
                    CylP(0.5, 0.25, new Rgba(0.3f, 0.6f, 0.9f), V(0, h * 0.5 + 0.15, 0)), CylP(0.1, 0.5, White, V(0, h * 0.5 + 0.45, 0)),
                };
            else if (kind == "inner")
                parts = new List<object?>
                {
                    CylP(0.65, h, new Rgba(0.35f, 0.6f, 0.85f), default, false), CylP(0.85, 0.25, col, V(0, h * 0.5 - 0.1, 0)),
                    CylP(0.12, 0.6, White, V(0, h * 0.5 + 0.3, 0)), CylP(0.4, 0.08, new Rgba(0.5f, 0.8f, 1.0f), V(0, h * 0.5 + 0.6, 0)),
                };
            else
                parts = new List<object?>
                {
                    Part(V(1.1, h, 1.1), new Rgba(0.85f, 0.85f, 0.9f)), Part(V(1.45, 0.45, 1.45), col, V(0, h * 0.5 - 0.1, 0), true),
                    CylP(0.12, 1.0, Black, V(0, h * 0.5 + 0.1, -0.55), true, V(90, 0, 0)),
                };
            string nm = kind == "outer" ? "OUTER TOWER" : kind == "inner" ? "INNER TOWER" : "ROOF SPRINKLER";
            var e = SpawnProp(pos, new GdDict<string, object?>
            {
                ["parts"] = parts, ["frozen"] = true, ["nograb"] = true, ["mass"] = 80.0, ["fragility"] = 0.0, ["name"] = LunchRules.TEAM_NAMES[t] + " " + nm,
            });
            e.Meta["tower"] = new List<object?> { (long)t, (long)i };
            return e.Eid;
        }

        /// <summary>lunch_wars.gd 2019-2022: KEV's FORT TIME panel.</summary>
        int SpawnFortPanel(int t, Vec3 pos, double yaw)
        {
            var e = SpawnProp(pos, new GdDict<string, object?>
            {
                ["size"] = Vl(V(2.6, 1.8, 0.2)), ["color"] = Col(new Rgba(0.78f, 0.62f, 0.42f)), ["frozen"] = true, ["nograb"] = true, ["mass"] = 40.0,
                ["fragility"] = 0.0, ["name"] = LunchRules.TEAM_NAMES[t] + " FORT",
            }, yaw);
            return e.Eid;
        }

        // ------------------------------------------------------------------ toys

        /// <summary>lunch_wars.gd 1091-1122 _toy_parts (looks 0-3, the turret; pets are a box in the team band).</summary>
        static List<object?> ToyParts(int t, int look, LunchUnit u)
        {
            var s = u.Size;
            var tc = LunchRules.TEAM_COLORS[t];
            var c = look < LunchRules.TREE_COLORS.Length ? LunchRules.TREE_COLORS[look] : new Rgba(0.75f, 0.6f, 0.45f);
            var band = Part(V(s.X * 1.04, s.Y * 0.2, s.Z * 1.04), tc, V(0, -s.Y * 0.05, 0), true);
            if (u.Turret)
                return new List<object?>
                {
                    Part(s, new Rgba(0.98f, 0.78f, 0.2f)), band, Part(V(s.X * 0.5, s.Y * 0.3, s.Z * 0.5), new Rgba(0.95f, 0.35f, 0.3f), V(0, s.Y * 0.62, 0), true),
                    CylP(0.07, 0.5, Black, V(0, s.Y * 0.65, -0.3), true, V(90, 0, 0)),
                };
            switch (look)
            {
                case 0:
                    return new List<object?>
                    {
                        Part(s, c), band, CylP(s.X * 0.18, 0.12, c.Lightened(0.2), V(s.X * 0.22, s.Y * 0.55, s.Z * 0.22)),
                        CylP(s.X * 0.18, 0.12, c.Lightened(0.2), V(-s.X * 0.22, s.Y * 0.55, -s.Z * 0.22)),
                    };
                case 1:
                    return new List<object?>
                    {
                        SphP(s.Y * 0.5, c, default, false), band, SphP(s.Y * 0.16, c.Darkened(0.15), V(s.X * 0.3, s.Y * 0.45, 0)),
                        SphP(s.Y * 0.16, c.Darkened(0.15), V(-s.X * 0.3, s.Y * 0.45, 0)),
                    };
                case 2:
                    return new List<object?>
                    {
                        Part(s, c), band, CylP(0.04, 0.4, Black, V(0, s.Y * 0.5 + 0.2, 0)), SphP(0.08, new Rgba(1, 0.3f, 0.2f), V(0, s.Y * 0.5 + 0.42, 0)),
                    };
                default:
                    if (u.Fly != null)
                        return new List<object?>
                        {
                            Part(V(s.X * 0.4, s.Y, s.Z), c), Part(V(s.X * 1.8, 0.05, s.Z * 0.55), c.Lightened(0.3), default, true),
                            Part(V(s.X * 0.42, s.Y * 0.3, s.Z * 0.3), tc, V(0, 0, s.Z * 0.45), true),
                        };
                    return new List<object?> { Part(s, c), band, CylP(0.08, 0.5, White, V(0, 0, -s.Z * 0.6), true, V(90, 0, 0)) };
            }
        }

        /// <summary>lunch_wars.gd 1176-1226 _spawn_toy's body (the rules keep the toy's state).</summary>
        int SpawnToy(int t, int look, LunchUnit u, Vec3 pos, LunchToyExtra extra, int owner)
        {
            var parts = ToyParts(t, look, u);
            var s = u.Size;
            var tc = LunchRules.TEAM_COLORS[t];
            if (u.Mega)
            {
                parts.Add(Part(V(s.X * 1.3, s.Y * 0.14, s.Z * 0.6), tc.Darkened(0.2), V(0, s.Y * 0.36, 0), true));
                parts.Add(CylP(s.X * 0.32, 0.2, tc, V(0, s.Y * 0.5 + 0.1, 0)));
                parts.Add(SphP(0.13, new Rgba(1.0f, 0.25f, 0.2f), V(0, s.Y * 0.5 + 0.3, 0)));
            }
            if (extra.Sugar)
            {
                parts.Add(CylP(0.1, 0.22, new Rgba(0.9f, 0.7f, 0.4f), V(0, s.Y * 0.5 + 0.12, 0)));
                parts.Add(SphP(0.13, new Rgba(1.0f, 0.62f, 0.8f), V(0, s.Y * 0.5 + 0.28, 0)));
            }
            if (extra.Mul != null)
                parts.Add(Part(V(s.X * 1.06, s.Y * 0.12, s.Z * 1.06), tc.Lightened(0.3), V(0, s.Y * 0.3, 0), true));
            if (extra.Sent && owner != 0)
            {
                var rc = Game.Roster.Players.TryGetValue(owner, out var re) ? re.Color : R.Heroes != null ? R.Heroes.HeroOf(owner).C : new Rgba(1, 0.85f, 0.3f);
                parts.Add(Part(V(s.X * 1.08, s.Y * 0.14, s.Z * 1.08), rc, V(0, s.Y * 0.18, 0), true));
            }
            var d = new GdDict<string, object?>
            {
                ["parts"] = parts, ["mass"] = (double)u.Mass, ["fragility"] = 0.0, ["lock_tilt"] = true, ["friction"] = 0.4, ["adamp"] = 3.0,
                ["name"] = LunchRules.TEAM_NAMES[t] + " " + u.Name,
            };
            if (u.Fly != null)
            {
                d["gravity"] = 0.0;
                d["damp"] = 0.6;
            }
            if (u.Turret)
            {
                d["frozen"] = true;
                d["nograb"] = true;
            }
            var e = SpawnProp(pos, d);
            ((EntityBase)e).NetSync = false;     // (lunch_wars.gd 1209: positions go out in the toy stream, not the snapshot)
            e.Meta["toy"] = (long)t;
            return e.Eid;
        }

        /// <summary>lunch_wars.gd 6625-6631 _spawn_camp_toy (the camp looks: a box in a camp colour for now).</summary>
        int SpawnCampToy(int ci, LunchUnit u, Vec3 pos)
        {
            var s = u.Size;
            var c = u.Name.Contains("TRUCK") ? new Rgba(0.95f, 0.95f, 1.0f) : u.Name.Contains("NEST") ? new Rgba(0.85f, 0.7f, 0.3f) : new Rgba(0.4f, 0.7f, 0.35f);
            var d = new GdDict<string, object?>
            {
                ["parts"] = new List<object?> { Part(s, c), Part(V(s.X * 0.6, s.Y * 0.25, s.Z * 0.6), new Rgba(0.9f, 0.3f, 0.3f), V(0, s.Y * 0.5 + 0.1, 0), true) },
                ["mass"] = (double)u.Mass, ["fragility"] = 0.0, ["lock_tilt"] = true, ["friction"] = 0.6, ["adamp"] = 3.0, ["name"] = u.Name,
            };
            if (u.Still)
            {
                d["frozen"] = true;
                d["nograb"] = true;
            }
            var e = SpawnProp(pos, d);
            ((EntityBase)e).NetSync = false;     // (lunch_wars.gd 6632)
            e.Meta["toy"] = 2L;
            return e.Eid;
        }
    }
}
