using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-22 / 23: the yard-sale boxes and the twelve items in the world (kart_race.gd:2011-2045 _box_tick, :2069-2072
    /// _drop_pos, :2075-2204 _use_item, :2207-2340 _items_tick, :2344-2351 _jet_bowl, :2389-2412 on_splat / on_prop_fell /
    /// on_player_fell). The odds, the floatie and the spin-out rules are Core's (KartItems); the props are the server's.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>kart_race.gd:79 boxes: [prop, home, respawn timer].</summary>
        public sealed class BoxSpot
        {
            public IEntity Prop = null!;
            public Vec3 Home;
            public double T;
        }

        /// <summary>A dropped / thrown item: [prop, owner pid, life or age, uses or hits, ...] (kart_race.gd:80-85).</summary>
        public sealed class Thing
        {
            public IEntity Prop = null!;
            public int Owner;
            public double T;
            public int N;
            public Vec3 Home;
            public double Speed;
            public readonly HashSet<int> Hit = new HashSet<int>();
        }

        public readonly List<BoxSpot> Boxes = new List<BoxSpot>();
        public readonly List<Thing> Traps = new List<Thing>();     // sprinklers: life
        public readonly List<Thing> Gnomes = new List<Thing>();
        public readonly List<Thing> Pies = new List<Thing>();
        public readonly List<Thing> Carts = new List<Thing>();     // runaway carts: age, hits, already-hit pids, speed
        public readonly List<Thing> Slicks = new List<Thing>();    // lemonade: life, uses
        public readonly List<Thing> Decoys = new List<Thing>();    // fake boxes: life, home

        static bool Alive(IEntity? e) => e != null && e.Valid && !(e is IProp p && p.Dead);

        /// <summary>kart_race.gd:2011-2044 _box_tick: the boxes bob and spin; a kart through one takes it (back in 2.5 s) and,
        /// empty-handed, rummages for 0.9 s; then the item rolls (Core's odds).</summary>
        void BoxTick(double dt)
        {
            var R = Race!;
            var spin = Quat.CreateFromAxisAngle(GdVec.Up, (float)(R.Clock * 2.0)) * Quat.CreateFromAxisAngle(GdVec.Right, 0.4f);
            foreach (var bx in Boxes)
            {
                var prop = bx.Prop;
                if (!prop.Valid)
                    continue;
                if (bx.T > 0.0)
                {
                    bx.T -= dt;
                    if (bx.T <= 0.0)
                    {
                        prop.Rotation = spin;
                        prop.Position = bx.Home;
                    }
                    continue;
                }
                prop.Rotation = spin;
                prop.Position = bx.Home + GdVec.Up * (float)(Math.Sin(R.Clock * 3.0) * 0.15);
                if (R.State != "race")
                    continue;
                foreach (var r in Racers)
                {
                    if (r.R.Fin || !r.Kart.Valid)
                        continue;
                    var d = r.Kart.Position - bx.Home;
                    if (new Vec2(d.X, d.Z).LengthGd() < 1.9f && Math.Abs(d.Y) < 2.2f)
                    {
                        bx.T = 2.5;
                        prop.Rotation = Quat.Identity;
                        prop.Position = bx.Home + GdVec.Down * 8.0f;
                        Game.Fx("poof", bx.Home, 0.8);
                        if (r.R.Item == "" && r.R.RollT <= 0.0)
                        {
                            r.R.RollT = 0.9;   // rummaging through the yard sale...
                            Count("items_got");
                        }
                        break;
                    }
                }
            }
            foreach (var r in Racers)
            {
                if (r.R.RollT > 0.0)
                {
                    r.R.RollT -= dt;
                    if (r.R.RollT <= 0.0 && !r.R.Fin)
                    {
                        r.R.Item = R.RollItem(r.R, Game.Rng);
                        if (r.Kart.Valid)
                            Snd("kart_item", r.Kart.Position, 0.8);
                    }
                }
            }
        }

        /// <summary>kart_race.gd:2069-2072 _drop_pos: the ground under a kart-relative spot.</summary>
        Vec3 DropPos(Vec3 at, Vec3 off, double lift)
        {
            var p = at + off;
            return new Vec3(p.X, (float)(T!.GroundH(new Vec2(p.X, p.Z)) + lift), p.Z);
        }

        static GdDict<string, object?> Part(string shape, double r, double h, Rgba c, Vec3? off = null, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["shape"] = shape, ["radius"] = r, ["height"] = h, ["color"] = ColorData(c) };
            if (off != null)
                d["offset"] = VecData(off.Value);
            if (nocol)
                d["nocol"] = true;
            return d;
        }

        static GdDict<string, object?> BoxPart(Vec3 size, Vec3 off, Rgba c, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["size"] = VecData(size), ["offset"] = VecData(off), ["color"] = ColorData(c) };
            if (nocol)
                d["nocol"] = true;
            return d;
        }

        /// <summary>kart_race.gd:2075-2203 _use_item.</summary>
        void UseItem(Racer r)
        {
            var R = Race!;
            if (r.R.Item == "" || r.R.Fin || R.State != "race")
                return;
            var v = r.Kart;
            string it = r.R.Item;
            r.R.Item = "";
            r.R.Items += 1;
            Count("items_used");
            Count("used_" + it);
            var fwd = -Vec3.Transform(GdVec.Back, v.Rotation);
            fwd.Y = 0f;
            fwd = fwd.Normalized();
            var at = v.Position;
            double yaw = Math.Atan2(-fwd.X, -fwd.Z);
            switch (it)
            {
                case "pie":
                {
                    var vel = fwd * (float)(Math.Max(v.Velocity.Dot(fwd), 0.0) + 22.0) + GdVec.Up * 0.8f;
                    var pie = SpawnProp(at + fwd * 2.0f + GdVec.Up * 0.25f, 0.0, new GdDict<string, object?>
                    {
                        ["shape"] = "cyl", ["radius"] = 0.3, ["height"] = 0.12, ["color"] = ColorData(new Rgba(0.85f, 0.65f, 0.35f)), ["mass"] = 1.5,
                        ["fragility"] = 0.0, ["splat"] = true, ["gravity"] = 0.25, ["life"] = 3.0, ["vel"] = VecData(vel), ["model"] = "food/pie",
                        ["name"] = "", ["nograb"] = true,
                    });
                    if (pie != null)
                    {
                        pie.Meta["last_toucher"] = (long)r.R.Pid;
                        Pies.Add(new Thing { Prop = pie, Owner = r.R.Pid });
                    }
                    Game.Fx("poof", at + fwd * 1.5f, 0.4);
                    break;
                }
                case "sprinkler":
                {
                    var sp = SpawnProp(DropPos(at, -fwd * 2.4f, 0.15), 0.0, new GdDict<string, object?>
                    {
                        ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
                        ["parts"] = new List<object?>
                        {
                            Part("cyl", 0.35, 0.25, new Rgba(0.2f, 0.6f, 0.25f), null, true),
                            BoxPart(new Vec3(1.6f, 0.08f, 0.12f), new Vec3(0, 0.2f, 0), new Rgba(0.9f, 0.85f, 0.2f), true),
                        },
                    });
                    if (sp != null)
                        Traps.Add(new Thing { Prop = sp, Owner = r.R.Pid, T = 25.0 });
                    break;
                }
                case "gnome":
                {
                    var g = SpawnProp(at - fwd * 2.6f + GdVec.Up * 0.6f, 0.0, new GdDict<string, object?>
                    {
                        ["mass"] = 45.0, ["fragility"] = 0.0, ["name"] = "", ["bounce"] = 0.2, ["life"] = 30.0,
                        ["parts"] = new List<object?>
                        {
                            Part("cyl", 0.35, 0.7, new Rgba(0.2f, 0.35f, 0.8f)),
                            Part("sphere", 0.28, 1.0, new Rgba(1.0f, 0.82f, 0.7f), new Vec3(0, 0.55f, 0)),
                            Part("cyl", 0.22, 0.35, new Rgba(0.9f, 0.15f, 0.15f), new Vec3(0, 0.88f, 0)),
                            Part("cyl", 0.1, 0.25, new Rgba(0.9f, 0.15f, 0.15f), new Vec3(0, 1.15f, 0), true),
                            BoxPart(new Vec3(0.36f, 0.25f, 0.12f), new Vec3(0, 0.38f, -0.3f), White, true),
                        },
                    });
                    if (g != null)
                    {
                        g.Meta["last_toucher"] = (long)r.R.Pid;
                        Gnomes.Add(new Thing { Prop = g, Owner = r.R.Pid });
                    }
                    break;
                }
                case "coupon":
                    R.Boost(r.R, 1.6, 1.4, CouponPow);
                    break;
                case "blower":
                {
                    Game.Fx("steam", at + fwd * 3.0f + GdVec.Up * 0.5f, 1.2);
                    Game.Fx("steam", at + fwd * 7.0f + GdVec.Up * 0.5f, 1.8);
                    Snd("kart_boost", at + fwd * 2.0f, 1.3, 0.7);
                    foreach (var o in Racers)
                    {
                        if (o == r || !o.Kart.Valid)
                            continue;
                        var d = o.Kart.Position - at;
                        d.Y = 0f;
                        if (d.LengthGd() < 18.0f && d.Normalized().Dot(fwd) > 0.7f)
                            if (R.Spin(o.R, 0.9, r.R, "leaf-blowered"))
                                o.Kart.ApplyCentralImpulse((fwd * 5.0f + d.Normalized() * 3.0f + GdVec.Up * 3.0f) * o.Kart.Mass);
                    }
                    foreach (var kv in Game.Entities)
                    {
                        var e = kv.Value;
                        if (e is PropBody pb && pb.Valid && !pb.Freeze)
                        {
                            var d2 = e.Position - at;
                            if (d2.LengthGd() < 14.0f && d2.Normalized().Dot(fwd) > 0.6f)
                                e.ApplyCentralImpulse((fwd * 8.0f + GdVec.Up * 4.0f) * e.Mass);
                        }
                    }
                    break;
                }
                case "jet":
                    r.R.JetT = 3.0;
                    Snd("fire", at, 1.4);
                    break;
                case "cart":
                {
                    double spd = Math.Max(v.Velocity.Dot(fwd), 0.0) + 14.0;
                    var c = SpawnProp(at + fwd * 2.4f + GdVec.Up * 0.3f, yaw, new GdDict<string, object?>
                    {
                        ["mass"] = 30.0, ["fragility"] = 0.0, ["bounce"] = 0.75, ["friction"] = 0.05, ["life"] = 6.0, ["vel"] = VecData(fwd * (float)spd),
                        ["nograb"] = true, ["name"] = "", ["lock_tilt"] = true,
                        ["parts"] = new List<object?>
                        {
                            BoxPart(new Vec3(0.8f, 0.55f, 1.1f), new Vec3(0, 0.3f, 0), new Rgba(0.75f, 0.78f, 0.8f)),
                            BoxPart(new Vec3(0.8f, 0.06f, 0.06f), new Vec3(0, 0.75f, 0.6f), new Rgba(0.9f, 0.2f, 0.2f), true),
                            Part("sphere", 0.1, 1.0, Black, new Vec3(-0.32f, -0.05f, -0.45f), true),
                            Part("sphere", 0.1, 1.0, Black, new Vec3(0.32f, -0.05f, -0.45f), true),
                            Part("sphere", 0.1, 1.0, Black, new Vec3(-0.32f, -0.05f, 0.45f), true),
                            Part("sphere", 0.1, 1.0, Black, new Vec3(0.32f, -0.05f, 0.45f), true),
                        },
                    });
                    if (c != null)
                        Carts.Add(new Thing { Prop = c, Owner = r.R.Pid, Speed = Math.Max(spd, 22.0) });
                    break;
                }
                case "lemonade":
                {
                    var pd = SpawnProp(DropPos(at, -fwd * 2.8f, 0.04), 0.0, new GdDict<string, object?>
                    {
                        ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
                        ["parts"] = new List<object?>
                        {
                            Part("cyl", 2.0, 0.03, new Rgba(1.0f, 0.92f, 0.35f, 0.8f), null, true),
                            Part("cyl", 0.25, 0.5, new Rgba(0.95f, 0.95f, 0.6f), new Vec3(0.6f, 0.25f, 0.4f), true),
                        },
                    });
                    if (pd != null)
                        Slicks.Add(new Thing { Prop = pd, Owner = r.R.Pid, T = 20.0, N = 3 });
                    Snd("splash", at - fwd * 2.0f, 0.6, 1.3);
                    break;
                }
                case "floatie":
                {
                    r.R.ShieldT = 12.0;
                    if (r.Ring != null && r.Ring.Valid)
                        Game.Despawn(r.Ring.Eid);
                    r.Ring = SpawnProp(at, 0.0, new GdDict<string, object?>
                    {
                        ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
                        ["parts"] = new List<object?>
                        {
                            Part("cyl", 1.25, 0.35, new Rgba(1.0f, 0.45f, 0.7f, 0.55f), null, true),
                            Part("cyl", 0.95, 0.4, new Rgba(1.0f, 1.0f, 1.0f, 0.25f), null, true),
                        },
                    });
                    Snd("kart_pop", at, 0.7, 1.4);
                    break;
                }
                case "horn":
                {
                    Snd("kart_horn", at, 2.0);
                    Game.Fx("poof", at + GdVec.Up * 0.6f, 3.5);
                    long blown = 0;
                    foreach (var o in Racers)
                    {
                        if (o == r || !o.Kart.Valid)
                            continue;
                        var d = o.Kart.Position - at;
                        d.Y = 0f;
                        if (d.LengthGd() < 8.0f)
                        {
                            if (R.Spin(o.R, 0.8, r.R, "air-horned"))
                                o.Kart.ApplyCentralImpulse((d.Normalized() * 6.0f + GdVec.Up * 3.0f) * o.Kart.Mass);
                            blown += 1;
                        }
                    }
                    // ...and it clears the junk round you
                    foreach (var lst in new[] { Traps, Gnomes, Slicks, Decoys, Pies, Carts })
                        foreach (var t in lst.ToArray())
                            if (t.Prop.Valid && t.Prop.Position.DistanceTo(at) < 8.0f)
                            {
                                Game.Fx("poof", t.Prop.Position, 0.6);
                                Game.Despawn(t.Prop.Eid);
                                lst.Remove(t);
                            }
                    Count("horn_hits", blown);
                    break;
                }
                case "hoa":
                {
                    long fined = 0;
                    foreach (var o in Racers)
                    {
                        if (o == r || o.R.Fin || o.R.Rank >= r.R.Rank || !o.Kart.Valid)
                            continue;
                        if (R.ShieldPop(o.R))
                            continue;
                        o.R.FinedT = 3.0;
                        fined += 1;
                        Game.Fx("poof", o.Kart.Position + GdVec.Up * 1.5f, 0.8);
                        Snd("kart_hit", o.Kart.Position, 0.8, 0.8);
                    }
                    Count("hoa_fined", fined);   // (a fine isn't a hit: not Menace)
                    break;
                }
                case "decoy":
                {
                    var home = DropPos(at, -fwd * 3.0f, 1.1);
                    var dc = SpawnProp(home, 0.0, new GdDict<string, object?>
                    {
                        ["size"] = VecData(new Vec3(0.9f, 0.9f, 0.9f)), ["nocol"] = true, ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                        ["color"] = ColorData(new Rgba(0.8f, 0.5f, 0.4f)), ["model"] = "survival/box", ["name"] = "",
                    });
                    if (dc != null)
                        Decoys.Add(new Thing { Prop = dc, Owner = r.R.Pid, T = 30.0, Home = home });
                    break;
                }
            }
        }

        KartRacer? RacerAt(int pid) => ByPid.TryGetValue(pid, out var r) ? r.R : null;

        /// <summary>kart_race.gd:2207-2340 _items_tick: pies home in, sprinklers soak, gnomes trip, carts bowl, lemonade
        /// slides, fake yard sales fool.</summary>
        void ItemsTick(double dt)
        {
            var R = Race!;
            // Pies home in a little on the nearest kart ahead
            foreach (var pr in Pies.ToArray())
            {
                var pie = pr.Prop;
                if (!Alive(pie))
                {
                    Pies.Remove(pr);
                    continue;
                }
                var vel = pie.Velocity;
                var hv = new Vec3(vel.X, 0, vel.Z);
                if (hv.LengthGd() < 1.0f)
                    continue;
                VehicleBody? best = null;
                double bd = 40.0;
                foreach (var o in Racers)
                {
                    if (o.R.Pid == pr.Owner || o.R.Fin || !o.Kart.Valid)
                        continue;
                    var d = o.Kart.Position - pie.Position;
                    double dl = d.LengthGd();
                    if (dl < bd && new Vec3(d.X, 0, d.Z).Normalized().Dot(hv.Normalized()) > 0.8f)
                    {
                        bd = dl;
                        best = o.Kart;
                    }
                }
                if (best != null)
                {
                    var want = (best.Position + GdVec.Up * 0.1f - pie.Position).Normalized() * hv.LengthGd();
                    pie.Velocity = new Vec3((float)GdMath.Lerp(vel.X, want.X, 0.12), (float)GdMath.Lerp(vel.Y, want.Y, 0.08), (float)GdMath.Lerp(vel.Z, want.Z, 0.12));
                }
            }
            // Sprinklers: spin, spray, soak whoever drives over them
            foreach (var t in Traps.ToArray())
            {
                var sp = t.Prop;
                t.T -= dt;
                if (!sp.Valid || t.T <= 0.0)
                {
                    if (sp.Valid)
                        Game.Despawn(sp.Eid);
                    Traps.Remove(t);
                    continue;
                }
                var home = sp.Position;
                sp.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)(R.Clock * 6.0));
                if (GdMath.FMod(R.Clock + t.T, 0.6) < dt)
                    Game.Fx("splash", home + GdVec.Up * 0.4f, 0.5);
                foreach (var o in Racers)
                {
                    if (o.R.Fin || !o.Kart.Valid || (o.R.Pid == t.Owner && t.T > 24.0))
                        continue;
                    var d = o.Kart.Position - home;
                    if (new Vec2(d.X, d.Z).LengthGd() < 1.7f && Math.Abs(d.Y) < 1.5f)
                    {
                        Game.Fx("splash", home + GdVec.Up * 0.8f, 1.6);
                        R.Spin(o.R, 1.2, RacerAt(t.Owner), "soaked by a sprinkler");
                        Game.Despawn(sp.Eid);
                        Traps.Remove(t);
                        break;
                    }
                }
            }
            // Gnomes: hit one (at speed) and you spin; the gnome goes flying
            R.GnomeSpots.Clear();
            foreach (var g in Gnomes.ToArray())
            {
                var gn = g.Prop;
                if (!Alive(gn))
                {
                    Gnomes.Remove(g);
                    continue;
                }
                bool hit = false;
                foreach (var o in Racers)
                {
                    if (o.R.Fin || !o.Kart.Valid || o.R.SpinT > 0.0)
                        continue;
                    var d = o.Kart.Position - gn.Position;
                    if (d.LengthGd() < 1.5f && o.Kart.Velocity.LengthGd() > 4.0f)
                    {
                        gn.ApplyCentralImpulse((o.Kart.Velocity.Normalized() * 6.0f + GdVec.Up * 8.0f) * gn.Mass);
                        R.Spin(o.R, 1.0, RacerAt(g.Owner), "gnomed");
                        Game.Fx("poof", gn.Position, 0.8);
                        Gnomes.Remove(g);
                        hit = true;
                        break;
                    }
                }
                if (!hit)
                    R.GnomeSpots.Add(new Vec2(gn.Position.X, gn.Position.Z));   // (the CPUs steer round them: _bot_drive)
            }
            // Runaway carts: keep rolling (bouncing off walls), bowl through up to 3 karts
            foreach (var c in Carts.ToArray())
            {
                var cp = c.Prop;
                if (!Alive(cp))
                {
                    Carts.Remove(c);
                    continue;
                }
                c.T += dt;
                var lv = cp.Velocity;
                var hv = new Vec3(lv.X, 0, lv.Z);
                if (hv.LengthGd() < 3.0f && c.T > 0.4)
                {
                    Game.Fx("poof", cp.Position, 0.7);
                    Game.Despawn(cp.Eid);
                    Carts.Remove(c);
                    continue;
                }
                cp.Velocity = hv.Normalized() * (float)c.Speed + new Vec3(0, lv.Y, 0);
                foreach (var o in Racers)
                {
                    if (o.R.Fin || !o.Kart.Valid || c.Hit.Contains(o.R.Pid) || (o.R.Pid == c.Owner && c.T < 1.0))
                        continue;
                    if (o.Kart.Position.DistanceTo(cp.Position) < 1.7f)
                    {
                        c.Hit.Add(o.R.Pid);
                        if (R.Spin(o.R, 1.0, RacerAt(c.Owner), "run over by a shopping cart"))
                            o.Kart.ApplyCentralImpulse((hv.Normalized() * 3.0f + GdVec.Up * 4.0f) * o.Kart.Mass);
                        c.N += 1;
                        Count("cart_hits");
                        Snd("impact_heavy", cp.Position, 1.0);
                    }
                }
                if (c.N >= 3)
                {
                    Game.Despawn(cp.Eid);
                    Carts.Remove(c);
                }
            }
            // Lemonade: whoever drives through slides (no spin, but no grip either)
            foreach (var s in Slicks.ToArray())
            {
                s.T -= dt;
                if (!s.Prop.Valid || s.T <= 0.0 || s.N <= 0)
                {
                    if (s.Prop.Valid)
                        Game.Despawn(s.Prop.Eid);
                    Slicks.Remove(s);
                    continue;
                }
                var home = s.Prop.Position;
                foreach (var o in Racers)
                {
                    if (o.R.Fin || !o.Kart.Valid || o.R.SlickT > 0.0 || o.R.SpinT > 0.0 || (o.R.Pid == s.Owner && s.T > 19.0))
                        continue;
                    var d = o.Kart.Position - home;
                    if (new Vec2(d.X, d.Z).LengthGd() < 2.1f && Math.Abs(d.Y) < 1.5f)
                    {
                        if (R.ShieldPop(o.R))
                            continue;
                        o.R.SlickT = 1.4;
                        o.R.C.Drift = false;
                        o.R.C.Charge = 0.0;
                        o.R.C.Lvl = 0;
                        o.D.Wob = Game.Rng.Randf() < 0.5 ? 4.0 : -4.0;   // a fishtail (kart_drive.gd)
                        s.N -= 1;
                        Count("slips");   // (a slip: not a spin-out, not a hit for the awards)
                        Snd("splash", o.Kart.Position, 0.7, 1.4);
                    }
                }
            }
            // Fake yard sales: they look just like the real thing (almost)
            var spin = Quat.CreateFromAxisAngle(GdVec.Up, (float)(-R.Clock * 2.0)) * Quat.CreateFromAxisAngle(GdVec.Right, 0.4f);
            foreach (var dc in Decoys.ToArray())
            {
                dc.T -= dt;
                if (!dc.Prop.Valid || dc.T <= 0.0)
                {
                    if (dc.Prop.Valid)
                        Game.Despawn(dc.Prop.Eid);
                    Decoys.Remove(dc);
                    continue;
                }
                dc.Prop.Rotation = spin;
                dc.Prop.Position = dc.Home + GdVec.Up * (float)(Math.Sin(R.Clock * 3.0 + 1.0) * 0.15);
                foreach (var o in Racers)
                {
                    if (o.R.Fin || !o.Kart.Valid || (o.R.Pid == dc.Owner && dc.T > 29.0))
                        continue;
                    var d = o.Kart.Position - dc.Home;
                    if (new Vec2(d.X, d.Z).LengthGd() < 1.7f && Math.Abs(d.Y) < 2.2f)
                    {
                        Game.Fx("poof", dc.Home, 1.2);
                        R.Spin(o.R, 1.1, RacerAt(dc.Owner), "fooled by a fake yard sale");
                        Count("decoy_hits");
                        Game.Despawn(dc.Prop.Eid);
                        Decoys.Remove(dc);
                        break;
                    }
                }
            }
        }

        /// <summary>kart_race.gd:2344-2351 _jet_bowl: the jetpack bowls over anyone it touches.</summary>
        void JetBowl(Racer r)
        {
            foreach (var o in Racers)
            {
                if (o == r || o.R.SpinT > 0.0 || !o.Kart.Valid)
                    continue;
                if (o.Kart.Position.DistanceTo(r.Kart.Position) < 2.3f)
                    if (Race!.Spin(o.R, 1.0, r.R, "bowled over"))
                        o.Kart.ApplyCentralImpulse((r.Kart.Velocity.Normalized() * 4.0f + GdVec.Up * 4.0f) * o.Kart.Mass);
            }
        }

        /// <summary>kart_race.gd:2390-2397 on_splat: a pie that hits a kart spins its driver out.</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            int owner = prop.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            if (!(body is VehicleBody))
                return;
            foreach (var o in Racers)
                if (o.Kart == body && o.R.Pid != owner)
                {
                    Game.Fx("splat", body.Position + GdVec.Up * 0.8f, 1.4);
                    if (Race!.Spin(o.R, 1.1, RacerAt(owner), "pied"))
                        Count("pie_hits");
                }
        }

        /// <summary>kart_race.gd:2400-2404 on_prop_fell: the boxes never fall (they hide under the road).</summary>
        public override void OnPropFell(IProp prop)
        {
            foreach (var bx in Boxes)
                if (bx.Prop == prop)
                    return;
            base.OnPropFell(prop);
        }

        /// <summary>kart_race.gd:2407-2412 on_player_fell.</summary>
        public override void OnPlayerFell(IPlayer p)
        {
            if (ByPid.TryGetValue(p.PeerId, out var r))
                Respawn(r, true);
            else
                Respawn(p, T!.GridPos(0) + GdVec.Up);
        }
    }
}
