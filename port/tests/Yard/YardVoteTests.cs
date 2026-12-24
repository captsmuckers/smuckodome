// scripts/modes/lobby.gd (the yard's vote) -> port/core/Yard/YardVote.cs, against golden/yard_vote
// (tools/port_export/yard_vote.gd): names / tags / player ranges, pools and random picks, and 260 whole votes
// (players join and leave, cast, Start now, ticks) with every announce, log line and mode request.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Yard;

namespace SmuckoDome.Core.Tests.Yard
{
    public class YardVoteTests
    {
        /// <summary>(2026-12-23: LINE / TEAM LINE TOWER WARS are RAT RACE and TEAM RAT RACE now)</summary>
        static readonly (string Old, string New)[] RatRace =
            { ("TOWER WARS (FREE-FOR-ALL)", "RAT RACE"), ("TOWER WARS (TEAMS)", "TEAM RAT RACE"), ("TOWER WARS", "RAT RACE") };

        /// <summary>The exporter's shims: Net.players (roster), game.players_by_peer (bodies), host 1; Net's calls
        /// come before game's in each step (the exporter concatenates Net._x_log + game._x_log).</summary>
        sealed class Room : IYardRoom
        {
            public readonly List<int> BodyIds = new List<int>();
            public readonly Dictionary<int, string> Roster = new Dictionary<int, string>();
            public readonly List<object?[]> NetCalls = new List<object?[]>();
            public readonly List<object?[]> GameCalls = new List<object?[]>();
            public IReadOnlyList<int> Bodies => BodyIds;
            public bool InRoster(int pid) => Roster.ContainsKey(pid);
            public string RosterName(int pid) => Roster[pid];
            public string BodyName(int pid) => BodyIds.Contains(pid) ? "Bot" + pid : "";
            public bool IsHost(int pid) => pid != 0 && pid == 1;
            public void Announce(string text) => GameCalls.Add(new object?[] { "say", text, false });
            public void Log(string line) => NetCalls.Add(new object?[] { "log", line });
            public void RequestMode(string id) => GameCalls.Add(new object?[] { "mode", id });
        }

        static List<List<YardGame>>? _cats;

        static List<List<YardGame>> Catalogs()
        {
            if (_cats != null)
                return _cats;
            var item = Golden.Items("yard_vote", "catalogs")[0];
            _cats = new List<List<YardGame>>();
            foreach (var c in item.Out.EnumerateArray())
            {
                var metas = c.Get("metas");
                var list = new List<YardGame>();
                foreach (var r in c.Get("rows").EnumerateArray())
                {
                    var g = new YardGame { Id = r.Str(0), Name = r.Str(1), Type = r.Str(2) };
                    if (metas.Has(g.Id))
                    {
                        var m = metas.Get(g.Id);
                        if (m.Has("length"))
                            g.Length = m.Str("length");
                        if (m.Has("players"))
                            g.Players = m.IntList("players");
                        if (m.Has("quick"))
                            g.Quick = m.Bool("quick");
                    }
                    list.Add(g);
                }
                _cats.Add(list);
            }
            return _cats;
        }

        static YardVote Make(JsonElement input, Room room, GodotGlobalRandom rng)
        {
            var v = new YardVote(room, rng, Catalogs()[input.Int("cat")]) { BotsOn = input.Bool("bots") };
            YardVote.LastPlayed = input.Has("last") ? input.Str("last") : "";
            return v;
        }

        [Test]
        public void Names() => Golden.Run("yard_vote", "names", item =>
        {
            var v = Make(item.In, new Room(), new GodotGlobalRandom(0));
            string id = item.In.Str("id");
            if (id == "*all_games")
                return new { all = v.AllGames() };
            var fits = new List<bool>();
            var note = new List<string>();
            for (int n = 0; n < 18; n++)
            {
                fits.Add(v.Fits(id, n));
                note.Add(v.RangeNote(id, n));
            }
            return new
            {
                name = v.NameOf(id), filter = YardVote.FilterOf(id), random_name = YardVote.RandomName(id), quick = v.IsQuick(id),
                length = v.LengthOf(id), players = v.PlayersOf(id), fits, note, entry = YardVote.EntryOf(id), type = v.TypeOf(id),
            };
        }, names: Renamed.Kart.Concat(RatRace).ToArray());

        [Test]
        public void Pools() => Golden.Run("yard_vote", "pools", item =>
        {
            var rng = new GodotGlobalRandom(item.In.Long("seed"));
            var v = Make(item.In, new Room(), rng);
            string f = item.In.Str("filter");
            int n = item.In.Int("n");
            string pick = v.RandomPick(f, n);
            return new { pool = v.Pool(f, n), pool_random = v.Pool(f, n, true), pick, next_randi = rng.Randi() };
        }, names: RatRace);

        [Test]
        public void Votes() => Golden.Run("yard_vote", "votes", item =>
        {
            var rng = new GodotGlobalRandom(item.In.Long("seed"));
            var room = new Room();
            var v = Make(item.In, room, rng);
            var steps = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "join":
                        int pid = op.Int(1);
                        if (!room.BodyIds.Contains(pid))
                            room.BodyIds.Add(pid);
                        if (op[2].GetBoolean())
                            room.Roster[pid] = "P" + pid;
                        break;
                    case "leave":
                        room.BodyIds.Remove(op.Int(1));
                        room.Roster.Remove(op.Int(1));
                        break;
                    case "cast":
                        v.Cast(op.Int(1), op.Str(2));
                        break;
                    case "start":
                        v.StartNowBy(op.Int(1), op.Str(2));
                        break;
                    case "tick":
                        v.Tally(op.Double(1));
                        break;
                }
                var calls = room.NetCalls.Concat(room.GameCalls).ToList();
                room.NetCalls.Clear();
                room.GameCalls.Clear();
                var how = v.LastHow ?? new GdDict<string, object?>();
                v.LastHow = null;
                steps.Add(new Dictionary<string, object?>
                {
                    ["votes"] = v.Votes.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    ["countdown"] = v.Countdown, ["window"] = v.Window, ["voted"] = v.Voted, ["total"] = v.Total,
                    ["forced"] = v.Forced, ["forced_by"] = v.ForcedBy, ["leader"] = v.LeaderId, ["leader_random"] = v.LeaderRandom,
                    ["last"] = YardVote.LastPlayed, ["calls"] = calls, ["how"] = how,
                });
            }
            return new { steps, next_randi = rng.Randi() };
        }, names: Renamed.Kart.Concat(RatRace).ToArray());

        /// <summary>Port-only Installed filter: a build without TOWER WARS and LUNCH WARS never lists, pools or picks them.</summary>
        [Test]
        public void InstalledFilter()
        {
            var room = new Room();
            room.BodyIds.Add(1);
            room.Roster[1] = "P1";
            var v = new YardVote(room, new GodotGlobalRandom(5), new[] { new YardGame { Id = "fuse_box", Name = "FUSE BOX", Type = "Free-for-all" } })
            {
                Installed = id => id != "towers" && id != "lunch",
            };
            var ids = v.AllGames().Select(g => g[0]).ToList();
            CollectionAssert.DoesNotContain(ids, "towers");
            CollectionAssert.DoesNotContain(ids, "lunch");
            CollectionAssert.Contains(ids, "fuse_box");
            CollectionAssert.DoesNotContain(v.Pool("Teams"), "towers");
            for (int i = 0; i < 50; i++)
                Assert.That(v.RandomPick("all", 1), Is.Not.EqualTo("towers").And.Not.EqualTo("lunch"));
            v.Cast(1, "lunch");
            Assert.IsFalse(v.Votes.ContainsKey(1), "an entry this build lacks is refused");
        }

        [TearDown]
        public void ResetStatic() => YardVote.LastPlayed = "";
    }
}
