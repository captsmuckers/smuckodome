// scripts/directory.gd (+ panel.gd _dur/_vtext, os_tools.gd _private_rank) -> port/core/RoomManager, against
// golden/roommanager (tools/port_export/roommanager.gd: the REAL directory.gd functions in a flat script with fake
// OS/Net/bug files). "protocol" items are scenarios: packets, clock steps, process exits, closes; after every op the
// exact JSON sent back, the log lines, spawned room commands, kills, bug file lines, the rooms table and the room list.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.RoomManager;
using SmuckoDome.Core.Tests.Harness;
using Manager = SmuckoDome.Core.RoomManager.RoomManager;

namespace SmuckoDome.Core.Tests.RoomManager
{
    public class RoomManagerGoldenTests
    {
        const string GodotExe = "/srv/smuckodome/SmuckoDome.x86_64";

        [Test]
        public void Protocol() => Golden.Run("roommanager", "protocol", RunScenario);

        [Test]
        public void Versions() => Golden.Run("roommanager", "versions", item =>
        {
            string v = item.In.Str("v");
            var newer = item.In.StrList("others").Select(b => RoomText.IsNewer(v, b)).ToList();
            return new { key = RoomText.VerKey(v), newer };
        });

        [Test]
        public void Natural() => Golden.Run("roommanager", "natural", item =>
        {
            string a = item.In.Str("a");
            return new { cmp = item.In.StrList("others").Select(b => RoomText.NaturalNoCaseCmp(a, b)).ToList() };
        });

        [Test]
        public void CleanName() => Golden.Run("roommanager", "clean_name", item =>
        {
            string s = string.Concat(item.In.IntList("cps").Select(char.ConvertFromUtf32));
            return new { clean = RoomText.CleanName(s) };
        });

        [Test]
        public void Panel() => Golden.Run("roommanager", "panel", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "dur": return new { text = RoomText.Dur(item.In.Long("x")) };
                case "vtext": return new { text = RoomText.VText(item.In.Str("x")) };
                default: return (object)new { rank = RoomText.PrivateRank(item.In.Str("x")) };
            }
        });

        static object RunScenario(GoldenItem item)
        {
            var cfg = item.In.Get("cfg");
            var procs = new FakeProcesses();
            var host = new FakeHost();
            var files = new FakeFiles();
            var m = new Manager(procs, host, files)
            {
                Port = cfg.Int("port"), PortLo = cfg.Int("port_lo"), PortHi = cfg.Int("port_hi"), MaxRooms = cfg.Int("max_rooms"),
                IdleExit = cfg.Long("idle_exit"), RoomExe = GodotExe,
                BugFile = cfg.Has("bug_file") ? cfg.Str("bug_file") : "",
            };
            if (cfg.Has("bug_counts"))
                foreach (var p in cfg.Get("bug_counts").EnumerateObject())
                    files.Counts[p.Name] = p.Value.GetInt32();
            var net = new List<string>();
            m.ManagerLine += net.Add;
            int changed = 0;
            m.Changed += () => changed++;
            var sent = new List<(string, string)>();
            var peers = new Dictionary<string, FakePeer>();
            var snaps = new List<object>();
            int nSent = 0, nNet = 0, nLogs = 0, nSpawn = 0, nKill = 0, nBugs = 0;
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "pkt":
                    {
                        string who = op.Str(1);
                        if (!peers.TryGetValue(who, out var p))
                            peers[who] = p = new FakePeer(who, sent);
                        m.HandlePacket(p, op.Str(2));
                        break;
                    }
                    case "tick":
                        for (int k = 0; k < op.Int(1); k++)
                            m.Tick(op.Double(2));
                        break;
                    case "exit":
                        procs.Running.Remove(op.Int(1));
                        break;
                    case "fail_spawn":
                        procs.FailNext = true;
                        break;
                    case "close":
                        m.CloseRoom(op.Int(1));
                        break;
                    case "stop_all":
                        m.StopAll();
                        break;
                    case "set":
                        Assert.AreEqual("max_rooms", op.Str(1));
                        m.MaxRooms = op.Int(2);
                        break;
                    default:
                        Assert.Fail("unknown op " + op.Str(0));
                        break;
                }
                var logs = m.Logs.Skip(nLogs).Where(e => e.Source != "manager").Select(e => new object[] { e.Source, e.Line }).ToList();
                var spawned = procs.Started.Skip(nSpawn).Select(s => new object[] { s.Pid, s.Exe, GodotArgs(s.Args) }).ToList();
                snaps.Add(new Dictionary<string, object?>
                {
                    ["sent"] = sent.Skip(nSent).Select(s => new object[] { s.Item1, s.Item2 }).ToList(),
                    ["net"] = net.Skip(nNet).ToList(),
                    ["logs"] = logs,
                    ["spawned"] = spawned,
                    ["killed"] = procs.Killed.Skip(nKill).ToList(),
                    ["bugs"] = files.Appended.Skip(nBugs).Where(a => a.Path != "").Select(a => new object[] { a.Path, a.Line }).ToList(),
                    ["rooms"] = RoomsSnap(m),
                    ["list"] = m.RoomList(),
                    ["players"] = m.PlayerCount(),
                    ["changed"] = changed,
                    ["bug_count"] = m.BugCount,
                    ["full"] = m.LiveCount() >= m.MaxRooms,
                });
                nSent = sent.Count;
                nNet = net.Count;
                nLogs = m.Logs.Count;
                nSpawn = procs.Started.Count;
                nKill = procs.Killed.Count;
                nBugs = files.Appended.Count;
            }
            return new { snaps };
        }

        /// <summary>The Unity room command is [-batchmode, -nographics, "--", user args...]; Godot's was [--headless, "--",
        /// the same user args]. The user args must match exactly; the engine part is checked here.</summary>
        static List<string> GodotArgs(List<string> unity)
        {
            int dd = unity.IndexOf("--");
            Assert.That(dd, Is.GreaterThan(0), "room args need a lone --");
            CollectionAssert.AreEqual(new[] { "-batchmode", "-nographics" }, unity.Take(dd).ToList());
            var o = new List<string> { "--headless", "--" };
            o.AddRange(unity.Skip(dd + 1));
            return o;
        }

        static List<object> RoomsSnap(Manager m)
        {
            var o = new List<object>();
            foreach (var kv in m.Rooms)
            {
                var r = kv.Value;
                o.Add(new Dictionary<string, object?>
                {
                    ["port"] = kv.Key, ["name"] = r.Name, ["pid"] = r.Pid, ["locked"] = r.Locked, ["players"] = r.Players, ["max"] = r.Max,
                    ["mode"] = r.Mode, ["last_beat"] = r.LastBeat, ["started"] = r.Started, ["ready"] = r.Ready, ["nonce"] = r.Nonce,
                    ["names"] = r.Names, ["version"] = r.Version, ["closing"] = r.Closing,
                });
            }
            return o;
        }
    }
}
