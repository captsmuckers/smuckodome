// scripts/feel/weapon_feel.gd -> port/core/Feel/WeaponFeel.cs, against golden/weapon/*.json (tools/port_export/weapon.gd).
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class WeaponFeelTests
    {
        static IReadOnlyDictionary<string, FeelRow> Table(JsonElement input) =>
            input.Str("table") == "deadline" ? WeaponFeel.Deadline : WeaponFeel.Paintball;

        static object Cls(WeightClass c) => new { ads_in = c.AdsIn, ads_out = c.AdsOut, raise = c.Raise, swap = c.Swap };

        static Vector2 V2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());

        static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        [Test]
        public void Tables() => Golden.Run("weapon", "weapon_tables", item =>
        {
            if (item.Id == "constants")
            {
                var cl = new Dictionary<string, object>();
                foreach (var kv in WeaponFeel.Classes)
                    cl[kv.Key] = Cls(kv.Value);
                var dl = WeaponFeel.DlSpreadK;
                return new Dictionary<string, object>
                {
                    ["BUFFER_T"] = WeaponFeel.BufferT, ["RECOVER_DELAY"] = WeaponFeel.RecoverDelay,
                    ["RECOVER_RATE"] = WeaponFeel.RecoverRate, ["RESET_T"] = WeaponFeel.ResetT,
                    ["ADS_RECOIL"] = WeaponFeel.AdsRecoil, ["LOOP"] = WeaponFeel.Loop, ["CLASSES"] = cl,
                    ["STAGES"] = new { @in = WeaponFeel.Stages.In, @out = WeaponFeel.Stages.Out },
                    ["DL_SPREAD"] = new { ads = dl.Ads, air = dl.Air, bloom = dl.Bloom, bloom_max = dl.BloomMax, hip = dl.Hip, move = dl.Move },
                    ["DL_BLOOM_HOLD"] = WeaponFeel.DlBloomHold, ["DL_BLOOM_DECAY"] = WeaponFeel.DlBloomDecay,
                };
            }
            var t = Table(item.In);
            string name = item.In.Str("name");
            var r = WeaponFeel.Row(t, name);
            return new
            {
                @class = r.Class,
                pattern = r.Pattern,
                bloom = r.Bloom,
                stages = r.Stages == null ? null : (object)new { @in = r.Stages.In, @out = r.Stages.Out },
                cls = Cls(WeaponFeel.Cls(t, name)),
            };
        }, Tol.Exact);

        [Test]
        public void Kick() => Golden.Run("weapon", "weapon_kick", item =>
        {
            var t = Table(item.In);
            var ks = new List<object>();
            for (int i = 0; i < item.In.Int("n"); i++)
            {
                var v = WeaponFeel.Kick(t, item.In.Str("name"), i);
                ks.Add(new[] { v.X, v.Y });
            }
            return ks;
        }, Tol.Exact);

        [Test]
        public void ReloadPlan() => Golden.Run("weapon", "weapon_reload", item =>
        {
            var p = WeaponFeel.ReloadPlanFor(Table(item.In), item.In.Str("name"), item.In.Double("total"));
            return new { t = p.T, @in = p.In, @out = p.Out };
        });

        [Test]
        public void AdsStep() => Golden.Run("weapon", "weapon_ads", item =>
            WeaponFeel.AdsStep(item.In.Double("k"), item.In.Bool("want"), Table(item.In), item.In.Str("name"), item.In.Double("dt")));

        [Test]
        public void DlSpread() => Golden.Run("weapon", "weapon_dl_spread", item => new
        {
            spread = WeaponFeel.DlSpread(item.In.Str("name"), item.In.Double("ads"), item.In.Double("speed"), item.In.Bool("air"), item.In.Double("bloom")),
            bloom_add = WeaponFeel.DlBloomAdd(item.In.Str("name")),
        });

        [Test]
        public void Buffer() => Golden.Run("weapon", "weapon_buf", item =>
        {
            var buf = new Dictionary<string, double>();
            var results = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                string a = op.Str(1);
                double now = op.Double(2);
                switch (op.Str(0))
                {
                    case "press": WeaponFeel.BufPress(buf, a, now); results.Add(null); break;
                    case "want": results.Add(WeaponFeel.BufWant(buf, a, now)); break;
                    case "take": WeaponFeel.BufTake(buf, a); results.Add(null); break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return new { results, keys = buf.Count };
        });

        [Test]
        public void ShotRng() => Golden.Run("weapon", "weapon_shot_rng", item =>
        {
            var r = WeaponFeel.ShotRng(item.In.Long("pid"), item.In.Long("n"), item.In.Long("k"));
            long seed = r.Seed;
            var draws = new List<object> { r.Randf(), r.Randf(), r.Randi(), r.RandfRange(-1f, 1f), r.RandiRange(0, 99) };
            return new { seed, draws, state = r.State };
        }, Tol.Exact);

        [Test]
        public void DevOf() => Golden.Run("weapon", "weapon_dev_of", item =>
        {
            var v = WeaponFeel.DevOf(V3(item.In.Get("aim")), V3(item.In.Get("d")));
            return new[] { v.X, v.Y };
        }, Tol.Float32);

        [Test]
        public void DevMatch() => Golden.Run("weapon", "weapon_dev_match", item =>
        {
            var srv = new List<ServerRay>();
            foreach (var e in item.In.List("srv"))
                srv.Add(new ServerRay(e.Int(0), e.Int(1), e.Int(2), V2(e[3])));
            var cl = new List<ClientRay>();
            foreach (var e in item.In.List("cl"))
                cl.Add(new ClientRay(e.Int(0), e.Int(1), V2(e[2])));
            var m = WeaponFeel.DevMatch(srv, item.In.Int("pid"), cl);
            return new { matched = m.Matched, wide = m.Wide, bad = m.Bad, client = m.Client, server = m.Server, worst = m.Worst };
        });
    }
}
