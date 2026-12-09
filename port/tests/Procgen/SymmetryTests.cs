// scripts/procgen/seeded.gd:136-231 (symmetry helpers) -> port/core/Procgen/Seeded.Symmetry.cs,
// against golden/procgen/mirror.json, rotate_n.json, yaw.json (tools/port_export/procgen.gd, _symmetry).
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class SymmetryTests
    {
        // Tagged values: {"t": "v3"|"v2"|"rect"|"aabb"|"arr", "v": [...]}.
        static object Dec(JsonElement e)
        {
            string t = e.Str("t");
            var v = e.Get("v");
            float F(int i) => (float)v.Double(i);
            switch (t)
            {
                case "v3": return new Vector3(F(0), F(1), F(2));
                case "v2": return new Vector2(F(0), F(1));
                case "rect": return new Rect2(F(0), F(1), F(2), F(3));
                case "aabb": return new Aabb(new Vector3(F(0), F(1), F(2)), new Vector3(F(3), F(4), F(5)));
                case "arr":
                    var l = new List<object>();
                    foreach (var x in v.EnumerateArray())
                        l.Add(Dec(x));
                    return l;
            }
            throw new ArgumentException("unknown tag " + t);
        }

        static object Enc(object o)
        {
            switch (o)
            {
                case Vector3 a: return new { t = "v3", v = new[] { a.X, a.Y, a.Z } };
                case Vector2 a: return new { t = "v2", v = new[] { a.X, a.Y } };
                case Rect2 a: return new { t = "rect", v = new[] { a.Position.X, a.Position.Y, a.Size.X, a.Size.Y } };
                case Aabb a: return new { t = "aabb", v = new[] { a.Position.X, a.Position.Y, a.Position.Z, a.Size.X, a.Size.Y, a.Size.Z } };
                case System.Collections.IEnumerable l:
                    var r = new List<object>();
                    foreach (object x in l)
                        r.Add(Enc(x));
                    return new { t = "arr", v = r };
            }
            throw new ArgumentException("cannot encode " + o.GetType());
        }

        // The typed overloads, picked by the value's type (the object overload handles lists).
        static object MirrorXTyped(object v, double at) => v switch
        {
            Vector3 a => Seeded.MirrorX(a, at), Vector2 a => Seeded.MirrorX(a, at),
            Rect2 a => Seeded.MirrorX(a, at), Aabb a => Seeded.MirrorX(a, at), _ => Seeded.MirrorX(v, at),
        };

        static object MirrorZTyped(object v, double at) => v switch
        {
            Vector3 a => Seeded.MirrorZ(a, at), Vector2 a => Seeded.MirrorZ(a, at),
            Rect2 a => Seeded.MirrorZ(a, at), Aabb a => Seeded.MirrorZ(a, at), _ => Seeded.MirrorZ(v, at),
        };

        static object RotateTyped(object v, int k, int n, Vector3 c) => v switch
        {
            Vector3 a => Seeded.RotateN(a, k, n, c), Vector2 a => Seeded.RotateN(a, k, n, c),
            Rect2 a => Seeded.RotateN(a, k, n, c), Aabb a => Seeded.RotateN(a, k, n, c), _ => Seeded.RotateN(v, k, n, c),
        };

        static object RingTyped(object v, int n, Vector3 c) => v switch
        {
            Vector3 a => Seeded.Ring(a, n, c), Vector2 a => Seeded.Ring(a, n, c),
            Rect2 a => Seeded.Ring(a, n, c), Aabb a => Seeded.Ring(a, n, c), _ => Seeded.Ring(v, n, c),
        };

        /// <summary>Mirrors are double math stored to float: bit-exact.</summary>
        [Test]
        public void Mirror() => Golden.Run("procgen", "mirror", item =>
        {
            object v = Dec(item.In.Get("v"));
            double at = item.In.Double("at");
            // the typed overloads and the loose (object) overload must agree with Godot
            Golden.Check(item, Enc(Seeded.MirrorX(v, at)), "mirror_x", Tol.Exact);
            Golden.Check(item, Enc(Seeded.MirrorZ(v, at)), "mirror_z", Tol.Exact);
            return new
            {
                mirror_x = Enc(MirrorXTyped(v, at)),
                mirror_z = Enc(MirrorZTyped(v, at)),
                mirror_x0 = Enc(v is Vector3 a3 ? Seeded.MirrorX(a3) : Seeded.MirrorX(v)),
                mirror_z0 = Enc(v is Vector3 b3 ? Seeded.MirrorZ(b3) : Seeded.MirrorZ(v)),
            };
        }, Tol.Exact);

        /// <summary>rotate_n turns with Godot's float32 Basis / Vector2.rotated and snaps to 1e-6: Tol.Float32.</summary>
        [Test]
        public void RotateN() => Golden.Run("procgen", "rotate_n", item =>
        {
            object v = Dec(item.In.Get("v"));
            int k = item.In.Int("k"), n = item.In.Int("n");
            var cl = item.In.DoubleList("center");
            var c = new Vector3((float)cl[0], (float)cl[1], (float)cl[2]);
            var o = new Dictionary<string, object> { ["rotate_n"] = Enc(RotateTyped(v, k, n, c)) };
            Golden.Check(item, Enc(Seeded.RotateN(v, k, n, c)), "rotate_n", Tol.Float32);
            if (item.Out.Has("rotate_n0"))
                o["rotate_n0"] = Enc(v is Vector3 a3 ? Seeded.RotateN(a3, k, n) : Seeded.RotateN(v, k, n));
            if (item.Out.Has("ring"))
                o["ring"] = Enc(RingTyped(v, n, c));
            return o;
        }, Tol.Float32);

        [Test]
        public void Yaw() => Golden.Run("procgen", "yaw", item =>
        {
            double yaw = item.In.Double("yaw");
            int k = item.In.Int("k"), n = item.In.Int("n");
            return new
            {
                yaw_mirror_x = Seeded.YawMirrorX(yaw),
                yaw_mirror_z = Seeded.YawMirrorZ(yaw),
                yaw_rotate_n = Seeded.YawRotateN(yaw, k, n),
            };
        });
    }
}
