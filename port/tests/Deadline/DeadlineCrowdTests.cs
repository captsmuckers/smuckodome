// Cards P4-DL-12/13/14: games/deadline/crowd.gd server half -> port/core/Deadline/CrowdSim.cs, CrowdSim.Move.cs,
// CrowdWire.cs, against golden/deadline_crowd (tools/port_export/deadline_crowd.gd, card P4-DL-11). One session test
// covers all three files (the sim cannot run without each part); "sent" checks the packets byte for byte.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    /// <summary>The exporter's FakeMode: logs every callback, answers the bool ones from a script, tears boards.</summary>
    public sealed class FakeCrowdMode : ICrowdMode
    {
        public IList<int> Boards { get; } = new List<int>();
        public readonly List<object> Calls = new List<object>();
        public readonly List<bool> Answers = new List<bool>();

        bool A()
        {
            if (Answers.Count == 0)
                return false;
            bool a = Answers[0];
            Answers.RemoveAt(0);
            return a;
        }

        public void TearBoard(int w, DlZed d) { Calls.Add(new object[] { "tear_board", w, d.Id }); Boards[w] = System.Math.Max(0, Boards[w] - 1); }
        public void CrowdLanded(DlZed d) => Calls.Add(new object[] { "landed", d.Id });
        public void CrowdSwipe(DlZed d) => Calls.Add(new object[] { "swipe", d.Id });
        public void CrowdAttack(DlZed d) => Calls.Add(new object[] { "attack", d.Id, d.Tgt });
        public bool CrowdGrabTick(DlZed d, double dt) { bool a = A(); Calls.Add(new object[] { "grab_tick", d.Id, a }); return a; }
        public void CrowdChargeHits(DlZed d) => Calls.Add(new object[] { "charge_hits", d.Id });
        public void CrowdCrash(DlZed d) => Calls.Add(new object[] { "crash", d.Id });
        public void CrowdPop(DlZed d, int tgt) => Calls.Add(new object[] { "pop", d.Id, tgt });
        public bool CrowdGrabStart(DlZed d, int tgt) { bool a = A(); Calls.Add(new object[] { "grab_start", d.Id, tgt, a }); return a; }
        public bool CrowdSees(DlZed d, int tgt) { bool a = A(); Calls.Add(new object[] { "sees", d.Id, a }); return a; }
        public void CrowdChargeStart(DlZed d) => Calls.Add(new object[] { "charge_start", d.Id });
        public void CrowdBoss(DlZed d, int tgt, double td, double dt) => Calls.Add(new object[] { "boss", d.Id, GdMath.Snapped(td, 0.0001) });
        public void CrowdLegless(DlZed d) => Calls.Add(new object[] { "legless", d.Id });
        public void CrowdDied(DlZed d, int by, string how, Vector2 push) => Calls.Add(new object[] { "died", d.Id, by, how, new[] { push.X, push.Y } });
    }

    public class DeadlineCrowdTests
    {
        static DlEntry Entry(JsonElement e)
        {
            var o = new DlEntry { Kind = e.Str("kind"), Room = e.Int("room"), Pos = DlJson.ToV2(e.Get("pos")) };
            if (e.Has("w"))
                o.Win = e.Int("w");
            return o;
        }

        static Dictionary<string, object?> ZedOut(DlZed d)
        {
            var e = new Dictionary<string, object?> { ["kind"] = d.E.Kind };
            if (d.E.Kind == "window")
                e["w"] = d.E.Win;
            e["room"] = d.E.Room;
            e["pos"] = DlJson.V2(d.E.Pos);
            return new Dictionary<string, object?>
            {
                ["id"] = d.Id, ["k"] = d.K, ["x"] = d.X, ["z"] = d.Z, ["y"] = d.Y, ["vx"] = d.Vx, ["vz"] = d.Vz, ["yaw"] = d.Yaw ?? 0.0,
                ["hp"] = d.Hp, ["max"] = d.Max, ["st"] = d.St, ["t"] = d.T, ["spd"] = d.Spd, ["e"] = e, ["cd"] = d.Cd, ["stun"] = d.Stun,
                ["tgt"] = d.Tgt, ["stuck"] = d.Stuck, ["sx"] = d.Sx, ["sz"] = d.Sz, ["far"] = d.Far, ["chair"] = d.Chair, ["dir"] = DlJson.V2(d.Dir),
                ["hit"] = d.Hit.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value), ["life"] = d.Life, ["r"] = d.R, ["eat"] = d.Eat,
                ["dmg_grab"] = d.DmgGrab, ["boss"] = d.Boss.ToDictionary(kv => kv.Key, kv => kv.Value), ["legs"] = d.Legs ?? true,
            };
        }

        [Test, Category("Slow")]
        public void Sessions() => Golden.Run("deadline_crowd", "sessions", item =>
        {
            var i = item.In;
            var mode = new FakeCrowdMode();
            for (int w = 0; w < Floor.Windows.Length; w++)
                mode.Boards.Add(i.Int("boards"));
            foreach (var a in i.Get("answers").EnumerateArray())
                mode.Answers.Add(a.GetBoolean());
            var grid = new Grid();
            foreach (int d in i.IntList("doors"))
                grid.SetDoor(d, true);
            var g = new GodotGlobalRandom(0);
            var cr = new CrowdSim(mode, grid, g);
            foreach (var t in i.Get("targets").EnumerateArray())
                cr.Targets.Add((t.Int(0), DlJson.ToV2(t[1])));
            var moves = i.Get("moves").EnumerateArray().Select(m => new Vector2((float)m.Double(0), (float)m.Double(1))).ToList();
            var spawns = i.Get("spawns").EnumerateArray().ToList();
            var ops = new List<object>();
            var snaps = new List<object>();
            var sent = new List<object>();
            g.Seed(i.Long("seed"));
            var hows = new[] { "gun", "boom", "head", "melee" };
            for (int step = 0; step < 360; step++)
            {
                foreach (var sp in spawns)
                    if (sp.Int(4) == step)
                        cr.Spawn(sp.Int(0), Entry(sp[1]), sp.Double(2), sp.Double(3));
                for (int t = 0; t < cr.Targets.Count; t++)
                    cr.Targets[t] = (cr.Targets[t].Pid, cr.Targets[t].Pos + moves[t]);
                if (step % 37 == 20 && cr.Z.Count > 0)
                {
                    int id = cr.Z.Keys()[step % cr.Z.Count];
                    string how = hows[step % 4];
                    int r = cr.Damage(id, 40.0 + step, new Vector2(1.5f, -0.5f), 1 + step % 3, how, step % 2 == 0 ? 0.5 : 0.0);
                    ops.Add(new object[] { "damage", step, id, how, r });
                }
                if (step % 91 == 50)
                    ops.Add(new object[] { "blast", step, cr.Blast(new Vector2(0f, 0f), 6.0, 120.0, 4.0, 2, "boom") });
                if (step == 120)
                    cr.Lures.Add(new DlLure { Pos = new Vector2(-5f, 2f), R = 8.0, T = 3.0, Kind = "cake" });
                if (step == 200 && cr.Z.Count > 0)
                {
                    int kid = cr.Z.Keys()[0];
                    cr.Kill(kid, new Vector2(0f, 2f), 3, "melee");
                    ops.Add(new object[] { "kill", step, kid });
                }
                if (step == 250)
                    cr.DanceT = 1.0;
                var pkt = cr.Tick(1.0 / 60.0);
                if (pkt != null)
                    sent.Add(pkt.Select(b => (int)b).ToList());
                if (step % 30 == 29)
                    snaps.Add(new object[] { step, cr.Z.Values().Select(ZedOut).ToList(), cr.Flow.Sum(v => (long)v), cr.Crawlers });
            }
            cr.ClearAll();
            sent.Add(cr.Send().Select(b => (int)b).ToList());
            return new Dictionary<string, object> { ["ops"] = ops, ["snaps"] = snaps, ["calls"] = mode.Calls, ["sent"] = sent,
                ["packets"] = cr.Packets, ["boards"] = mode.Boards, ["after"] = g.Randi() };
        });
    }
}
