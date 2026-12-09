// scripts/modes/paintball/guns.gd -> port/core/Paintball/Guns.cs, against golden/paintball/guns_*.json (tools/port_export/paintball.gd).
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Paintball
{
    public class PaintballGunsTests
    {
        static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        static float[] A(Vector3 v) => new[] { v.X, v.Y, v.Z };

        [Test]
        public void Table() => Golden.Run("paintball", "guns_table", item =>
        {
            if (item.Id == "constants")
                return new Dictionary<string, object>
                {
                    ["IDS"] = Guns.Ids, ["HP"] = Guns.Hp, ["BLOOM_DECAY"] = Guns.BloomDecay, ["BLOOM_HOLD"] = Guns.BloomHold,
                    ["CROUCH_K"] = Guns.CrouchK, ["AIR_SPREAD"] = Guns.AirSpread, ["SPRINT_SPREAD"] = Guns.SprintSpread,
                    ["CAP_R"] = Guns.CapR, ["CAP_LO"] = Guns.CapLo, ["CAP_HI"] = Guns.CapHi, ["CAP_HI_CROUCH"] = Guns.CapHiCrouch,
                    ["HEAD_Y"] = Guns.HeadY, ["HEAD_Y_CROUCH"] = Guns.HeadYCrouch, ["BIG_HEAD_R"] = Guns.BigHeadR,
                    ["BIG_HEAD_Y"] = Guns.BigHeadY, ["HIST_LEN"] = Guns.HistLen, ["INTERP_DELAY"] = Guns.InterpDelay,
                    ["REWIND_MAX"] = Guns.RewindMax,
                };
            var g = Guns.W(item.In.Str("wid"));
            return new Dictionary<string, object>
            {
                ["name"] = g.Name, ["dmg"] = g.Dmg, ["head"] = g.Head, ["pellets"] = g.Pellets, ["cd"] = g.Cd, ["mag"] = g.Mag,
                ["reserve"] = g.Reserve, ["reload"] = g.Reload, ["hip"] = g.Hip, ["ads"] = g.Ads, ["move"] = g.Move,
                ["bloom"] = g.Bloom, ["bloom_max"] = g.BloomMax, ["range"] = g.Range, ["fall0"] = g.Fall0, ["fall1"] = g.Fall1,
                ["fall_k"] = g.FallK, ["recoil"] = g.Recoil, ["zoom"] = g.Zoom, ["push"] = g.Push, ["speed"] = g.Speed,
            };
        }, Tol.Exact);

        [Test]
        public void Spread() => Golden.Run("paintball", "guns_spread", item =>
            Guns.Spread(item.In.Str("wid"), item.In.Double("ads"), item.In.Bool("crouch"), item.In.Double("speed"),
                item.In.Bool("air"), item.In.Bool("sprint"), item.In.Double("bloom")));

        [Test]
        public void Cone() => Golden.Run("paintball", "guns_cone", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var dir = V3(item.In.Get("dir"));
            var shots = new List<float[]>();
            for (int i = 0; i < 3; i++)
                shots.Add(A(Guns.Cone(dir, item.In.Double("deg"), rng)));
            return new { shots, state = rng.State };   // the state proves the number of draws (exact)
        }, Tol.Float32);

        [Test]
        public void Damage() => Golden.Run("paintball", "guns_damage", item =>
            Guns.Damage(item.In.Str("wid"), item.In.Double("dist"), item.In.Bool("head")));

        [Test]
        public void History() => Golden.Run("paintball", "guns_hist", item =>
        {
            var h = new List<HistSample>();
            var got = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "push":
                        Guns.HistPush(h, op.Double(1), V3(op[2]), V3(op[3]), op[4].GetBoolean());
                        got.Add(h.Count);
                        break;
                    case "at":
                        var p = Guns.HistAt(h, op.Double(1));
                        got.Add(p == null ? new List<object>() : new List<object> { A(p.Pos), A(p.Up), p.Crouch });
                        break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return got;
        }, Tol.Float32);

        [Test]
        public void Rewind() => Golden.Run("paintball", "guns_rewind", item => Guns.RewindFor(item.In.Double("rtt")));
    }
}
