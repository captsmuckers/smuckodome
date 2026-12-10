// games/big_rick/game.gd groups A0-A3 (PHASE4 P4-BR-02..05) -> port/core/Modes/BigRick, against golden/big_rick
// (tools/port_export/big_rick.gd: poses, course, food, crew).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public class BrRulesATests
    {
        static double[] V(Vector3 v) => BrLog.V(v);

        // ---------------------------------------------------------------- P4-BR-02 (A0)

        [Test]
        public void Poses() => Golden.Run("big_rick", "poses", item =>
        {
            string n = item.In.Has("pose") ? item.In.Str("pose") : "";
            switch (item.In.Str("kind"))
            {
                case "pose":
                {
                    var r = RickPoses.Poses[n];
                    var sk = RickRig.Table[n];
                    return (object)new
                    {
                        id = RickPoses.PoseId(n), mouth_open = RickPoses.PoseMouth(n),
                        row = new object[] { r.Clip, r.Speed, r.Bend, r.Drop, r.Pitch, r.Mouth, r.Hold, r.Swell, r.Cheeks },
                        mouth = V(sk.Mouth), head = V(sk.Head), hand = V(sk.Hand), lap = V(sk.Lap),
                    };
                }
                case "pose?": return new { id = RickPoses.PoseId(n), mouth_open = RickPoses.PoseMouth(n) };
                case "name": return new { name = RickPoses.PoseName(item.In.Int("i")) };
                default:
                {
                    var pos = ModeJson.Vec(item.In.Get("pos"));
                    float yaw = (float)item.In.Double("yaw");
                    return new
                    {
                        mouth = V(RickRig.Mouth(pos, yaw, n)), head = V(RickRig.Head(pos, yaw, n)), hand = V(RickRig.Hand(pos, yaw, n)),
                        lap = V(RickRig.Lap(pos, yaw, n)), fwd = V(RickRig.Forward(yaw)),
                    };
                }
            }
        }, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-03 (A1)

        [Test]
        public void Course() => Golden.Run("big_rick", "course", item =>
        {
            if (item.In.Has("ops"))
            {
                var ss = new BrSession(item.In.Long("seed"));
                ss.Roster(item.In.Get("roster"));
                return (object)new { steps = ss.Run(item.In.Get("ops")) };
            }
            if (item.In.Str("kind") == "wide")
            {
                var s = new RickState { Pose = item.In.Str("pose") };
                return new { wide = RickRules.Wide(s), r = RickRules.MouthRadius(s) };
            }
            int n = item.In.Int("n");
            return new { cake = RickRules.CakeNeeded(n), spawns_ok = RickRules.SpawnsOk(n), spawn = V(RickRules.SpawnPoint(n)),
                status = RickRules.CakeStatus(RickRules.CakeNeeded(n)) };
        }, Tol.Exact);

        static object Session(GoldenItem item)
        {
            var ss = new BrSession(item.In.Long("seed"));
            ss.Roster(item.In.Get("roster"));
            return new { steps = ss.Run(item.In.Get("ops")) };
        }

        // ---------------------------------------------------------------- P4-BR-04 (A2)

        [Test]
        public void Food() => Golden.Run("big_rick", "food", Session, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-05 (A3)

        [Test]
        public void Crew() => Golden.Run("big_rick", "crew", item =>
        {
            if (item.In.Has("ops"))
                return Session(item);
            if (item.In.Str("kind") == "bar")
                return new { bar = RickRules.Bar(item.In.Double("v"), item.In.Int("n")) };
            var ss = new BrSession(1);
            var w = ss.W;
            foreach (var row in item.In.List("roster"))
                ss.AddPlayer(row[0].GetInt32(), row[1].GetString()!, Vector3.Zero, row[2].GetBoolean());
            var t = item.In.Get("tallies");
            GdDict<int, double> D(string k)
            {
                var d = new GdDict<int, double>();
                foreach (var e in t.Get(k).EnumerateArray())
                    d[e[0].GetInt32()] = e[1].GetDouble();
                return d;
            }
            GdDict<int, int> I(string k)
            {
                var d = new GdDict<int, int>();
                foreach (var e in t.Get(k).EnumerateArray())
                    d[e[0].GetInt32()] = e[1].GetInt32();
                return d;
            }
            var s = w.S;
            s.Dealt = D("dealt");
            s.LongShot = D("long_shot");
            s.MadS = D("mad_s");
            s.Poured = D("poured");
            s.Hero = I("hero");
            s.CakeBoss = I("cake_boss");
            s.Medic = I("medic");
            s.Rescues = I("rescues");
            s.Eaten = I("eaten");
            s.FedFriend = I("fed_friend");
            s.Friendly = I("friendly");
            s.Downs = I("downs");
            s.Burped = I("burped");
            s.Won = item.In.Bool("won");
            s.Finish = item.In.Str("finish");
            s.RoundLeft = item.In.Double("round_left");
            s.Total = item.In.Double("total");
            s.Awake = item.In.Double("awake");
            s.Wipes = item.In.Int("wipes");
            s.Tips = item.In.Int("tips");
            var sc = new ModeScoring(new RickRosterView(w));
            string text = RickRules.ResultsText(w, sc);
            return new
            {
                text,
                awarded = sc.Awarded.Select(a => new object[] { a.Peer, a.Title, a.Kind }).ToList(),
                detail = sc.AwardDetail.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
            };
        }, Tol.Exact);
    }
}
