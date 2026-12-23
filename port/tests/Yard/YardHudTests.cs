// scripts/modes/lobby.gd:941-1016 (hud rows, in_wardrobe, prompt_for) + vote_menu.gd tally_text / nice_name and the
// toys / courts / throws prompts -> port/core/Yard/YardHud.cs, ToyRules / CourtRules / ThrowRules.Prompt, against
// golden/yard_games (tools/port_export/yard_games.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Yard;

namespace SmuckoDome.Core.Tests.Yard
{
    public class YardHudTests
    {
        sealed class Room : IYardRoom
        {
            public List<int> BodyIds = new List<int>();
            public Dictionary<int, string> Roster = new Dictionary<int, string>();
            public IReadOnlyList<int> Bodies => BodyIds;
            public bool InRoster(int pid) => Roster.ContainsKey(pid);
            public string RosterName(int pid) => Roster[pid];
            public string BodyName(int pid) => BodyIds.Contains(pid) ? "Bot" + pid : "";
            public bool IsHost(int pid) => false;
            public void Announce(string text) { }
            public void Log(string line) { }
            public void RequestMode(string id) { }
        }

        static List<YardGame>? _rows;

        static List<YardGame> Rows()
        {
            if (_rows != null)
                return _rows;
            var item = Golden.Items("yard_games", "hud")[0];
            _rows = item.Out.EnumerateArray().Select(r => new YardGame { Id = r.Str(0), Name = r.Str(1), Type = r.Str(2) }).ToList();
            return _rows;
        }

        /// <summary>Kart's name as Godot recorded it. Not read through Renamed.cs like the other tests' answers: the tally sorts
        /// equal votes by name, so the old name's order only comes out with the old name in the table.</summary>
        [Test]
        public void Hud()
        {
            var kart = YardVote.Games.First(g => g[0] == "kart");
            string now = kart[1];
            kart[1] = "CUL-DE-SAC CUP";
            var rats = YardVote.Games.First(g => g[0] == "towers");   // (RAT RACE since 2026-12-23)
            string rat = rats[1];
            rats[1] = "TOWER WARS";
            try { GoldenHud(); }
            finally { kart[1] = now; rats[1] = rat; }
        }

        static void GoldenHud()
        {
            Rows();
            Golden.Run("yard_games", "hud", item =>
            {
                if (item.Id == "rows")
                    return item.Out.ToObject();
                var room = new Room();
                string host = "";
                foreach (var r in item.In.List("roster"))
                {
                    room.Roster[r.Int(0)] = r.Str(1);
                    if (r[2].GetBoolean())
                        host = r.Str(1);
                }
                room.BodyIds = item.In.IntList("bodies");
                var v = new YardVote(room, new GodotGlobalRandom(0), Rows());
                foreach (var p in item.In.List("votes"))
                    v.Votes[p.Int(0)] = p.Str(1);
                v.Voted = item.In.Int("voted");
                v.Total = item.In.Int("total");
                v.Window = item.In.Double("window");
                v.Countdown = item.In.Double("countdown");
                v.LeaderId = item.In.Str("leader");
                v.LeaderRandom = item.In.Bool("leader_random");
                string PName(int pid) => room.Roster.TryGetValue(pid, out var n) ? n : (room.BodyIds.Contains(pid) ? "Bot" + pid : "someone");
                var h = YardHud.Hud(v, host, PName);
                return new
                {
                    title = h.Title, timer = h.Timer, chips = h.Chips, host_tag = h.HostTag, lines = h.Lines, voted = h.Voted,
                    center = h.Center, votes = h.Votes,
                };
            }, names: new[] { ("TOWER WARS (FREE-FOR-ALL)", "RAT RACE"), ("TOWER WARS (TEAMS)", "TEAM RAT RACE") });
        }

        /// <summary>Kart's new name in the tally and in the order of equal votes.</summary>
        [Test]
        public void KartsName()
        {
            var v = new YardVote(new Room(), new GodotGlobalRandom(0), Rows());
            var by = new GdDict<string, List<string>> { ["tug"] = new List<string> { "B" }, ["kart"] = new List<string> { "A" }, ["elevator"] = new List<string> { "C" } };
            Assert.AreEqual("Elevator of Doom 1 · Smuckodome Grand Prix 1 · Tug of War 1", YardHud.TallyText(v, by));
        }

        [Test]
        public void Prompt() => Golden.Run("yard_games", "prompt", item =>
        {
            string toy = item.In.Str("toy");
            long flags = item.In.Long("flags");
            string held = (flags & 1) != 0 && toy != "" ? toy : "";
            var pos = YardGamesTests.Vec(item.In.Get("pos"));
            var tm = item.In.Get("throws_me");
            long? pts = tm.Has("pts") ? tm.Long("pts") : (long?)null;
            var ym = item.In.Get("toys_me");
            long? bal = ym.Has("bal") ? ym.Long("bal") : (long?)null;
            long? ammo = ym.Has("ammo") ? ym.Long("ammo") : (long?)null;
            double? rcd = ym.Has("rcd") ? ym.Double("rcd") : (double?)null;
            string toys = ToyRules.Prompt(held, bal, ammo, rcd);
            string courts = CourtRules.Prompt(held);
            string throws = ThrowRules.Prompt(held, pos, pts);
            return new
            {
                line = YardHud.PromptFor(pos, toys, courts, throws), wardrobe = YardHud.InWardrobe(pos), toys, courts, throws,
            };
        });
    }
}
