// Card P4-NS-02: scripts/modes/neighbor_siege.gd pure parts, part A (constants, yard geometry, the catapult arc,
// slots, the bucket, reach) -> port/core/Modes/NeighborSiege/SiegeRules.cs, against golden/siege_rules
// (tools/port_export/siege_rules.gd runs the real functions). Passes as "stub" until P4-NS-02 fills the bodies (SiegeStub.cs).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.NeighborSiege
{
    public class SiegeRulesATests
    {
        [SetUp]
        public void SkipWhileStub() => SiegeStub.SkipWhileStub("P4-NS-02", () => SiegeRules.F(0));

        internal static float[] V3(Vector3 v) => ModeJson.V3(v);
        internal static Vector3 Vec(JsonElement e) => ModeJson.Vec(e);
        internal static float[] C4(Rgba c) => new[] { c.R, c.G, c.B, c.A };
        internal static object[] Xf(SgXf x) => new object[] { V3(x.X), V3(x.Y), V3(x.Z), V3(x.Origin) };

        /// <summary>A prop's data as the exporter writes it: [key, value] pairs (absent keys absent).</summary>
        internal static SgData Data(JsonElement pairs)
        {
            var d = new SgData();
            foreach (var kv in pairs.EnumerateArray())
            {
                var v = kv[1];
                switch (kv[0].GetString())
                {
                    case "size": d.Size = Vec(v); break;
                    case "shape": d.Shape = v.GetString(); break;
                    case "radius": d.Radius = v.GetDouble(); break;
                    case "height": d.Height = v.GetDouble(); break;
                    case "bounce": d.Bounce = v.GetDouble(); break;
                    case "shield": d.Shield = v.GetBoolean(); break;
                    case "fort": d.Fort = v.GetBoolean(); break;
                    case "ammo": d.Ammo = v.GetBoolean(); break;
                }
            }
            return d;
        }

        static List<object[]> Items(SgItem[] rows) => rows.Select(r => new object[]
        {
            new object[] { "id", r.Id }, new object[] { "name", r.Name }, new object[] { "cost", r.Cost },
            new object[] { "what", r.What }, new object[] { "at", ModeJson.V2(r.At) }, new object[] { "color", C4(r.Color) },
        }).ToList();

        [Test]
        public void Consts()
        {
            var item = Golden.Items("siege_rules", "consts")[0];
            var nums = new Dictionary<string, object>
            {
                ["BUILD_TIME"] = SiegeRules.BuildTime, ["ROUND_TIME"] = SiegeRules.RoundTime, ["CATCH_R"] = SiegeRules.CatchR,
                ["CATCH_FACE"] = SiegeRules.CatchFace, ["PIVOT_X"] = SiegeRules.PivotX, ["PIVOT_Y"] = SiegeRules.PivotY,
                ["ARM_PAD"] = SiegeRules.ArmPad, ["ARM_BUCKET"] = SiegeRules.ArmBucket, ["REST_R"] = SiegeRules.RestR,
                ["FIRE_R"] = SiegeRules.FireR, ["LAUNCH_ANGLE"] = SiegeRules.LaunchAngle, ["RELOAD"] = SiegeRules.Reload,
                ["FENCE_H"] = SiegeRules.FenceH, ["BARRIER_H"] = SiegeRules.BarrierH, ["HOME_X"] = SiegeRules.HomeX,
                ["TARGET_Y"] = SiegeRules.TargetY, ["AIM_SPEED"] = SiegeRules.AimSpeed, ["TURN_SPEED"] = SiegeRules.TurnSpeed,
                ["AIM_NEAR"] = SiegeRules.AimNear, ["AIM_FAR"] = SiegeRules.AimFar, ["AIM_SIDE"] = SiegeRules.AimSide,
                ["TOWER_W"] = SiegeRules.TowerW, ["TOWER_H"] = SiegeRules.TowerH, ["TOWER_HP"] = SiegeRules.TowerHp,
                ["DMG_K"] = SiegeRules.DmgK, ["MIN_HIT_V"] = SiegeRules.MinHitV, ["MIN_DMG"] = SiegeRules.MinDmg,
                ["MAX_DMG"] = SiegeRules.MaxDmg, ["ROBOT_DMG"] = SiegeRules.RobotDmg, ["TOILET_DMG"] = SiegeRules.ToiletDmg,
                ["HUT_BLEED"] = SiegeRules.HutBleed, ["PAY_PER_HP"] = SiegeRules.PayPerHp, ["PITY_PER_HP"] = SiegeRules.PityPerHp,
                ["BRACE_CD"] = SiegeRules.BraceCd, ["INCOME"] = SiegeRules.Income, ["BUILD_INCOME"] = SiegeRules.BuildIncome,
                ["DELIVERY"] = SiegeRules.Delivery, ["AMMO_CAP"] = SiegeRules.AmmoCap, ["JUNK_EVERY"] = SiegeRules.JunkEvery,
                ["LOAD_R"] = SiegeRules.LoadR, ["SNAP_R"] = SiegeRules.SnapR, ["ROOF_Y"] = SiegeRules.RoofY,
                ["WALL_Y"] = SiegeRules.WallY, ["PATCH_HP"] = SiegeRules.PatchHp, ["PATCH_MAX"] = SiegeRules.PatchMax,
                ["PATCH_STEP"] = SiegeRules.PatchStep, ["QUICK_RELOAD"] = SiegeRules.QuickReload, ["SPIKED_MUL"] = SiegeRules.SpikedMul,
            };
            foreach (var kv in nums)
                Golden.Check(item, kv.Value, kv.Key);
            Golden.Check(item, ModeJson.V2(SiegeRules.Tower), "TOWER");
            Golden.Check(item, ModeJson.V2(SiegeRules.SeatSpot), "SEAT_SPOT");
            Golden.Check(item, SiegeRules.Slots.Select(s => new object[] { s.Kind, s.X, s.Z }).ToList(), "SLOTS");
            Golden.Check(item, Items(SiegeRules.Shop), "SHOP");
            Golden.Check(item, Items(SiegeRules.Upgrades), "UPGRADES");
            Golden.Check(item, SiegeRules.AmmoJunk, "AMMO_JUNK");
            Golden.Check(item, SiegeRules.Gravity, "g");
        }

        [Test]
        public void Geometry() => Golden.Run("siege_rules", "geometry", item =>
        {
            var i = item.In;
            int t = i.Int("t");
            if (i.Has("pid"))
            {
                var from = i.List("from").Select(Vec).ToList();
                return new
                {
                    f = SiegeRules.F(t),
                    pivot = V3(SiegeRules.Pivot(t)),
                    base_yaw = SiegeRules.BaseYaw(t),
                    tower = V3(SiegeRules.TowerPos(t)),
                    seat = V3(SiegeRules.SeatPos(t)),
                    upg = Enumerable.Range(0, SiegeRules.Upgrades.Length).Select(k => V3(SiegeRules.UpgPos(t, k))).ToList(),
                    shop = Enumerable.Range(0, SiegeRules.Shop.Length).Select(k => V3(SiegeRules.ShopPos(t, k))).ToList(),
                    slot = Enumerable.Range(0, SiegeRules.Slots.Length).Select(k => V3(SiegeRules.SlotPos(t, k))).ToList(),
                    spawn = Enumerable.Range(0, 12).Select(k => V3(SiegeRules.SpawnPoint(t, k))).ToList(),
                    home = from.Select(fr => V3(SiegeRules.HomeDir(t, fr))).ToList(),
                };
            }
            double yaw = i.Double("yaw");
            var s = new SgState();
            s.Hp[t] = i.Double("hp");
            var pos = Vec(i.Get("pos"));
            return new
            {
                dir = V3(SiegeRules.Dir(yaw)),
                arm_xf = Xf(SiegeRules.ArmXfY(t, yaw, i.Double("r_deg"))),
                rest_bucket = V3(SiegeRules.RestBucket(t, yaw)),
                clamp = V3(SiegeRules.ClampTgt(t, Vec(i.Get("v")))),
                near2 = SiegeRules.Near2(Vec(i.Get("a")), Vec(i.Get("b")), i.Double("r")),
                at_tower = SiegeRules.AtTower(s, t, pos),
                at_tower_r = SiegeRules.AtTower(s, t, pos, i.Double("r")),
            };
        });

        [Test]
        public void Arcs() => Golden.Run("siege_rules", "arcs", item =>
        {
            var r = SiegeRules.Shot(item.In.Int("t"), item.In.Double("yaw"), item.In.Double("dist"));
            return new { from = V3(r.From), vel = V3(r.Vel), target = V3(r.Target), time = r.Time };
        });

        [Test]
        public void VelTo() => Golden.Run("siege_rules", "vel_to", item =>
            new { v = V3(SiegeRules.VelTo(Vec(item.In.Get("from")), Vec(item.In.Get("target")))) });

        [Test]
        public void Slots() => Golden.Run("siege_rules", "slots", item =>
        {
            var i = item.In;
            if (i.Has("data"))
            {
                var d = Data(i.Get("data"));
                return new { dims = V3(SiegeRules.Dims(d)), xf = Xf(SiegeRules.SlotXf(i.Int("t"), i.Int("k"), d)) };
            }
            var s = new SgState();
            var fill = i.List("fill");
            for (int t = 0; t < 2; t++)
            {
                var row = fill[t].IntList();
                for (int k = 0; k < row.Count; k++)
                {
                    if (row[k] == 0)
                        continue;
                    var pc = new SgPiece { Eid = 100 + t * 10 + k };
                    if (row[k] == 1)
                    {
                        pc.SlotTeam = t;
                        pc.SlotIdx = k;
                    }
                    s.Slots[t][k] = pc;
                }
            }
            return new
            {
                free = new[] { SiegeRules.FreeSlot(s, 0), SiegeRules.FreeSlot(s, 1) },
                count = new[] { SiegeRules.FreeSlotCount(s, 0), SiegeRules.FreeSlotCount(s, 1) },
            };
        });

        /// <summary>The scripted shape query (and no world buttons).</summary>
        internal sealed class FakeWorld : ISiegeWorld
        {
            public List<SgPiece> Hits = new List<SgPiece>();
            public GdDict<string, Vector3> Spots = new GdDict<string, Vector3>();
            public string Why = "";
            public List<SgCall>? Log;

            public IReadOnlyList<SgPiece> ShapeHits(Vector3 origin, double radius)
            {
                Log?.Add(new SgCall("shape", V: origin, X: radius));
                return Hits;
            }

            public Vector3 SpotFor(string key) => Spots.Has(key) ? Spots[key] : new Vector3(float.PositiveInfinity);

            public string Press(int pid, string tid, string bid)
            {
                Log?.Add(new SgCall("press", pid, Tid: tid, Lid: bid));
                return Why;
            }

            public void AimAt(int pid, string key) => Log?.Add(new SgCall("aim_at", pid, Lid: key));
        }

        [Test]
        public void Bucket() => Golden.Run("siege_rules", "bucket", item =>
        {
            var s = new SgState();
            var w = new FakeWorld { Log = s.Log };
            var made = new Dictionary<int, SgPiece>();
            foreach (var h in item.In.List("hits"))
            {
                int eid = h.Int("eid");
                if (!made.TryGetValue(eid, out var b))
                {
                    b = new SgPiece { Eid = eid, Rigid = h.Bool("rigid"), Freeze = h.Bool("freeze"), IsPlayer = h.Bool("player"), Grabbers = h.Int("grabbers") };
                    made[eid] = b;
                }
                w.Hits.Add(b);
            }
            var got = SiegeRules.Bucket(s, w, item.In.Int("t"), item.In.Double("yaw"));
            return new { ids = got.Select(b => b.Eid).ToList(), calls = SiegeRulesBTests.Calls(s) };
        });

        [Test]
        public void Reach() => Golden.Run("siege_rules", "reach", item =>
        {
            var i = item.In;
            var b = new SgPiece { IsPlayer = i.Bool("player") };
            if (!i.Bool("has_data"))
                b.Data = null;
            else if (i.Get("data").ValueKind == JsonValueKind.Array)
                b.Data = Data(i.Get("data"));
            return new { r = SiegeRules.Reach(b) };
        });
    }
}
