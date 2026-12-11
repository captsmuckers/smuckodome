// P4-LW-27: the client state on the wire (lunch_wars.gd 4360-4594), against Godot's own _pack_slow / _pack_fast /
// _c_slow / _c_fast (port/golden/lunch_net, tools/port_export/lunch_net.gd).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchNetTests
    {
        static GdDict<int, long> IntMap(JsonElement e)
        {
            var d = new GdDict<int, long>();
            foreach (var p in e.EnumerateObject())
                d[int.Parse(p.Name)] = p.Value.GetInt64();
            return d;
        }

        static LunchCsMe? Me(JsonElement e)
        {
            if (!e.EnumerateObject().Any())
                return null;
            var m = new LunchCsMe
            {
                W = e.Long("w"), Inc = e.Long("inc"), En = e.Long("en"), Emx = e.Long("emx"), Pts = e.Long("pts"), Xp = e.Long("xp"), Ch = e.Long("ch"),
                Chp = e.Long("chp"), Bb = e.Double("bb"), Bbc = e.Long("bbc"), Home = e.Long("home"),
            };
            for (int i = 0; i < 4; i++)
            {
                m.Rk[i] = e.Get("rk")[i].GetInt32();
                m.Rd[i] = e.Get("rd")[i].GetDouble();
            }
            for (int i = 0; i < 6; i++)
                m.Ird[i] = e.Get("ird")[i].GetDouble();
            for (int i = 0; i < 3; i++)
                m.Pet[i] = e.Get("pet")[i].GetInt64();
            return m;
        }

        static List<object?> Bytes(byte[] b) => b.Select(x => (object?)(long)x).ToList();
        static List<object?> L<T>(IEnumerable<T> v) => v.Select(x => (object?)x).ToList();

        static Dictionary<string, object?> SlowMap(LunchCs s) => new Dictionary<string, object?>
        {
            ["ls"] = L(s.Ls), ["walls"] = L(s.Walls), ["tw"] = new List<object?> { L(s.Tw[0]), L(s.Tw[1]) },
            ["broken"] = new List<object?> { L(s.Broken[0]), L(s.Broken[1]) }, ["q"] = new List<object?> { L(s.Q[0]), L(s.Q[1]) },
            ["boss"] = new List<object?> { L(s.Boss[0]), L(s.Boss[1]) },
            ["kids"] = s.Kids.ToDictionary(kv => kv.Key.ToString(), kv => (object?)new Dictionary<string, object?>
            {
                ["h"] = kv.Value.H, ["t"] = kv.Value.T, ["lv"] = kv.Value.Lv, ["k"] = kv.Value.K, ["d"] = kv.Value.D, ["a"] = kv.Value.A,
                ["it"] = L(kv.Value.It), ["st"] = L(kv.Value.St), ["nw"] = kv.Value.Nw,
            }),
            ["truck"] = s.Truck,
        };

        static object MeMap(LunchCsMe? m) => m == null ? new Dictionary<string, object?>() : new Dictionary<string, object?>
        {
            ["w"] = m.W, ["inc"] = m.Inc, ["en"] = m.En, ["emx"] = m.Emx, ["rk"] = L(m.Rk), ["pts"] = m.Pts, ["rd"] = L(m.Rd), ["ird"] = L(m.Ird),
            ["xp"] = m.Xp, ["ch"] = m.Ch, ["chp"] = m.Chp, ["bb"] = m.Bb, ["bbc"] = m.Bbc, ["home"] = m.Home, ["pet"] = L(m.Pet),
        };

        static Dictionary<string, object?> FastMap(LunchCs f) => new Dictionary<string, object?>
        {
            ["clk"] = f.Clk, ["tl"] = f.Tl, ["kos"] = L(f.Kos), ["wave"] = f.Wave, ["wn"] = f.Wn, ["recess"] = f.Recess, ["pick"] = f.Pick, ["me"] = MeMap(f.Me),
        };

        static Dictionary<string, object?> CsMap(LunchCs c)
        {
            var d = SlowMap(c);
            foreach (var kv in FastMap(c))
                d[kv.Key] = kv.Value;
            d["hp"] = c.Hp.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value);
            d["nap"] = c.Nap.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value);
            d["fl"] = c.Fl.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value);
            return d;
        }

        /// <summary>A state packed, then 6 fast sends to one recipient (keyframes at 0 and 4, deltas between, some with
        /// nothing changed) decoded by a client: Godot's bytes and Godot's rebuilt _cs.</summary>
        [Test]
        public void Wire() => Golden.Run("lunch_net", "wire", item =>
        {
            var i = item.In;
            var cs = new LunchCs { Truck = i.Double("truck"), Wn = i.Long("wn"), Recess = i.Bool("recess"), Wave = i.Double("wave"), Tl = GdMath.CeilI(i.Double("tl")) };
            for (int t = 0; t < 2; t++)
            {
                cs.Ls[t] = i.Get("ls")[t].GetInt64();
                cs.Walls[t] = i.Get("pieces")[t].GetInt64();
                cs.Kos[t] = i.Get("kos")[t].GetInt64();
                for (int k = 0; k < 5; k++)
                    cs.Tw[t][k] = i.Get("tw")[t][k].GetInt64();
                for (int lane = 0; lane < 2; lane++)
                {
                    cs.Q[t][lane] = i.Get("q")[t][lane].GetInt64();
                    cs.Boss[t][lane] = i.Get("boss")[t][lane].GetDouble();
                }
            }
            foreach (var p in i.Get("kids").EnumerateObject())
            {
                var e = p.Value;
                var k = new LunchCsKid { H = e.Int("h"), T = e.Int("t"), Lv = e.Int("lv"), K = e.Int("k"), D = e.Int("d"), A = e.Int("a"), Nw = e.Long("nw") };
                for (int j = 0; j < 6; j++)
                {
                    k.It[j] = e.Get("it")[j].GetInt32();
                    k.St[j] = e.Get("st")[j].GetInt32();
                }
                cs.Kids[int.Parse(p.Name)] = k;
            }
            var players = i.Get("players").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var slow = LunchNet.PackSlow(cs);
            var cl = new LunchNetClient();
            cl.OnSlow(slow);
            var prev = new GdDict<int, byte[]>();
            var steps = new List<object?>();
            double clk = i.Double("clk");
            foreach (var si in i.Get("steps").EnumerateArray())
            {
                cs.Clk = clk;
                cs.Pick = clk < LunchRules.PICK_TIME;
                cs.Hp = IntMap(si.Get("hp"));
                cs.Nap = IntMap(si.Get("nap"));
                cs.Fl = IntMap(si.Get("fl"));
                var fast = LunchNet.PackFast(cs, Me(si.Get("me")), players, prev, si.Bool("key"));
                cl.OnFast(fast);
                steps.Add(new Dictionary<string, object?> { ["fast"] = Bytes(fast), ["cs"] = CsMap(cl.Cs!) });
                clk = GdMath.Snapped(clk + 0.25, 0.01);
            }
            return new Dictionary<string, object?> { ["slow"] = Bytes(slow), ["steps"] = steps };
        });

        /// <summary>Short and odd frames: the decoders' size guards and a kid list cut short.</summary>
        [Test]
        public void Frames() => Golden.Run("lunch_net", "frames", item =>
        {
            var b = item.In.Get("b").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            var a = new LunchNetClient();
            bool so = a.OnSlow(b);
            var c = new LunchNetClient();
            bool fo = c.OnFast(b);
            return new Dictionary<string, object?>
            {
                ["slow_ok"] = so, ["slow"] = so ? SlowMap(a.Slow!) : new Dictionary<string, object?>(),
                ["fast_ok"] = fo, ["fast"] = fo ? FastMap(c.Fast!) : new Dictionary<string, object?>(),
            };
        });

        /// <summary>The toy stream's record (lunch_wars.gd 4141-4152 _send_toys, worked by hand from its formulas): eid u32,
        /// x / z s16 in 5 mm, height u8 in 5 cm, yaw u8 (atan2(-fwd.x, -fwd.z) of fwd = -basis.z, 256 a turn), HP % u8
        /// (ceil); 120 toys a chunk; and _c_toys's read back.</summary>
        [Test]
        public void ToyStream()
        {
            // a toy at (12.3456, 1.27, -40.001) turned 90 degrees left (yaw +pi/2: facing -x), 37.2 of 80 HP
            var rot = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, (float)(System.Math.PI / 2));
            var chunks = LunchNet.PackToys(new[] { (70001, new System.Numerics.Vector3(12.3456f, 1.27f, -40.001f), rot, 37.2, 80.0) });
            Assert.AreEqual(1, chunks.Count);
            var b = chunks[0];
            Assert.AreEqual(11, b.Length);
            Assert.AreEqual(70001, b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24), "eid");
            Assert.AreEqual(2469, (short)(b[4] | (b[5] << 8)), "x: round(12.3456 * 200)");
            Assert.AreEqual(-8000, (short)(b[6] | (b[7] << 8)), "z: round(-40.001 * 200)");
            Assert.AreEqual(25, b[8], "height: round(1.27 * 20)");
            Assert.AreEqual(64, b[9], "yaw: a quarter turn (fwd (-1, 0, 0): atan2(1, 0) = pi/2 -> 64)");
            Assert.AreEqual(47, b[10], "HP: ceil(100 * 37.2 / 80) = 47");
            var back = LunchNet.ReadToys(b);
            Assert.AreEqual(1, back.Count);
            Assert.AreEqual(12.345f, back[0].Pos.X, 1e-4f);
            Assert.AreEqual(1.25f, back[0].Pos.Y, 1e-4f);
            Assert.AreEqual(-40.0f, back[0].Pos.Z, 1e-4f);
            Assert.AreEqual(System.Math.PI / 2, back[0].Yaw, 1e-9);
            Assert.AreEqual(47, back[0].Hp);
            // clamps: off the map, below ground, a turn the other way, full / no max
            var c2 = LunchNet.PackToys(new[] { (5, new System.Numerics.Vector3(400f, -3f, -400f), System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, (float)(-System.Math.PI / 2)), 5.0, 0.0) })[0];
            Assert.AreEqual(32767, (short)(c2[4] | (c2[5] << 8)));
            Assert.AreEqual(-32767, (short)(c2[6] | (c2[7] << 8)));
            Assert.AreEqual(0, c2[8]);
            Assert.AreEqual(192, c2[9], "posmod(-64, 256)");
            Assert.AreEqual(100, c2[10], "max(1, max): 5 / 1 -> clamped 100");
            // 250 toys: chunks of 120
            var many = new List<(int, System.Numerics.Vector3, System.Numerics.Quaternion, double, double)>();
            for (int i = 0; i < 250; i++)
                many.Add((i, System.Numerics.Vector3.Zero, System.Numerics.Quaternion.Identity, 1.0, 1.0));
            var cs = LunchNet.PackToys(many);
            CollectionAssert.AreEqual(new[] { 1320, 1320, 110 }, cs.Select(x => x.Length).ToArray());
            Assert.AreEqual(250, cs.Sum(x => LunchNet.ReadToys(x).Count));
        }

        /// <summary>The server side: a slow channel only when it changes, keyframes every NET_KEY_EVERY-th send, deltas
        /// between, and a peer that leaves is forgotten (_net_send).</summary>
        [Test]
        public void ServerSends()
        {
            var cs = new LunchCs { Clk = 60.0, Tl = 900 };
            cs.Kids[5] = new LunchCsKid { H = 2, T = 0, Lv = 3 };
            var srv = new LunchNetServer();
            var players = new List<int> { 5, 6 };
            var r1 = srv.Send(cs, new List<int> { 7, 8 }, players, pid => null);
            Assert.AreEqual(2, r1.Count);
            Assert.IsNotNull(r1[0].Slow, "the first send carries the slow channel");
            Assert.AreEqual(1, r1[0].Fast[0] & 1, "and a keyframe");
            Assert.AreEqual(2, r1[0].Fast[14], "with both kids' records");
            var r2 = srv.Send(cs, new List<int> { 7, 8 }, players, pid => null);
            Assert.IsNull(r2[0].Slow, "unchanged: no slow resend");
            Assert.AreEqual(0, r2[0].Fast[0] & 1);
            Assert.AreEqual(0, r2[0].Fast[14], "nothing changed: no kid records");
            cs.Hp[6] = 40;
            cs.Kids[5].K = 1;
            var r3 = srv.Send(cs, new List<int> { 7 }, players, pid => null);
            Assert.IsNotNull(r3[0].Slow, "a kill: the slow channel again");
            Assert.AreEqual(1, r3[0].Fast[14], "one changed kid");
            for (int n = 3; n < LunchNet.NET_KEY_EVERY; n++)
                srv.Send(cs, new List<int> { 7 }, players, pid => null);
            var rk = srv.Send(cs, new List<int> { 7 }, players, pid => null);
            Assert.AreEqual(1, rk[0].Fast[0] & 1, "the 8th send is a keyframe");
            var back = srv.Send(cs, new List<int> { 7, 8 }, players, pid => null);
            Assert.IsNotNull(back[1].Slow, "peer 8 was forgotten when it left: it gets the slow channel again");
            Assert.AreEqual(1, back[1].Fast[0] & 1, "and starts on a keyframe");
        }
    }
}
