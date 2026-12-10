// Card P4-DL-10: the data halves of two Deadline labs, run as plain tests (no golden: the lab's own asserts are the
// spec). games/deadline/game.gd:7854-7892 _lab_map_check (deadline_path, with every door open) and 9571-9662
// _lab_seed_data (deadline_box_start / deadline_perk_shuffle / deadline_perk_fixed: door costs, 200 seeds).
// The net halves (a --join client and a late joiner see the same box and perks) stay engine labs (card P4-DL-62).
// Needs Floor.Tables.cs (card 03) and Floor.Rules.cs (card 04); fails on their stubs.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineDataLabTests
    {
        const int N = 200;

        /// <summary>game.gd:394-401 _build_entries.</summary>
        static List<DlEntry> Entries()
        {
            var s = new DeadlineState();
            DeadlineBasicsTests.Entries(s);
            return s.Entries;
        }

        static void NoProblems(List<string> probs) =>
            Assert.That(probs, Is.Empty, "problems:\n  " + string.Join("\n  ", probs));

        /// <summary>game.gd:7854-7892 _lab_map_check: with every door open, every room's walkable floor is reached
        /// from the start, every room has a way in, every door joins its two rooms and has walk edges, every window
        /// faces out.</summary>
        [Test]
        public void MapCheck()
        {
            var grid = new Grid();
            for (int d = 0; d < Floor.Doors.Length; d++)
                grid.SetDoor(d, true);
            var probs = new List<string>();
            int start = Floor.CellAt(Floor.Start.X, Floor.Start.Z);
            int[] dist = grid.Bfs(new[] { start });
            var unreached = new GdDict<string, int>();
            for (int c = 0; c < grid.Room.Length; c++)
            {
                int r = grid.Room[c];
                if (r >= 0 && r != (int)Room.Cab && grid.Walkable(c) && dist[c] >= (1 << 20))
                    unreached[Floor.Rooms[r].Name] = unreached.Get(Floor.Rooms[r].Name, 0) + 1;
            }
            if (!unreached.IsEmpty)
                probs.Add("unreached " + string.Join(", ", unreached.Select(kv => kv.Key + ": " + GdFormat.Str(kv.Value))));
            var entries = Entries();
            for (int r = 0; r < Floor.Rooms.Length; r++)
            {
                if (r == (int)Room.Cab)
                    continue;
                if (!entries.Any(e => e.Room == r))
                    probs.Add("no way in: " + Floor.Rooms[r].Name);
            }
            for (int d = 0; d < Floor.Doors.Length; d++)
            {
                var dd = Floor.Doors[d];
                Vector2 c = Floor.DoorCenter(dd);
                Vector2 off = dd.Axis == "z" ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f);
                var rs = new[] { Floor.RoomAt((c - off).X, (c - off).Y), Floor.RoomAt((c + off).X, (c + off).Y) };
                if (!(rs.Contains(dd.RoomA) && rs.Contains(dd.RoomB)))
                    probs.Add(GdFormat.F("door %d joins [%d, %d]", d, rs[0], rs[1]));
                if (grid.DoorEdges[d].Count == 0)
                    probs.Add(GdFormat.F("door %d has no walk edges", d));
            }
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                var g = Floor.WindowGeo(w);
                Vector2 outp = g[0] + g[1] * 1.5f;
                Vector2 inp = g[0] - g[1] * 0.5f;
                if (Floor.RoomAt(outp.X, outp.Y) >= 0 || Floor.RoomAt(inp.X, inp.Y) != Floor.Windows[w].Room)
                    probs.Add(GdFormat.F("window %d", w));
            }
            NoProblems(probs);
        }

        /// <summary>game.gd:9574-9590 the door costs from the Farm, and every eligible box start is a real start.</summary>
        [Test]
        public void DoorCosts()
        {
            var probs = new List<string>();
            int[] cost = Floor.DoorCosts();
            var want = new (Room R, int Cost)[]
            {
                (Room.Farm, 0), (Room.Break, 750), (Room.Reception, 750), (Room.Conference, 1000), (Room.Copy, 1000),
                (Room.Restrooms, 1500), (Room.Hr, 1750), (Room.Corner, 2250), (Room.It, 2250), (Room.Mail, 2500),
            };
            foreach (var (r, c) in want)
                if (cost[(int)r] != c)
                    probs.Add(GdFormat.F("door cost %s %d, not %d", Floor.ShortName((int)r), cost[(int)r], c));
            var el = Floor.BoxStartSpots();
            for (int i = 0; i < Floor.BoxSpots.Length; i++)
            {
                int r = Floor.BoxSpots[i].Room;
                if (el.Contains(i) && (r == (int)Room.Farm || cost[r] > Floor.BoxStartMax))
                    probs.Add(GdFormat.F("spot %d isn't eligible", i));
            }
            NoProblems(probs);
        }

        /// <summary>game.gd:9594-9611 deadline_box_start: seed 0 = CONFERENCE (spot 0), 200 seeds deterministic and
        /// eligible, every eligible spot comes up, at least 2 eligible spots.</summary>
        [Test]
        public void BoxStart()
        {
            var probs = new List<string>();
            var el = Floor.BoxStartSpots();
            if (Floor.BoxStart(0) != 0)
                probs.Add(GdFormat.F("seed 0 starts at %d", Floor.BoxStart(0)));
            var seen = new GdDict<int, int>();
            for (int k = 0; k < N; k++)
            {
                long sd = k + 1;
                int a = Floor.BoxStart(sd);
                if (a != Floor.BoxStart(sd))
                    probs.Add(GdFormat.F("seed %d not deterministic", sd));
                if (!el.Contains(a))
                    probs.Add(GdFormat.F("seed %d starts at %d", sd, a));
                seen[a] = seen.Get(a, 0) + 1;
            }
            foreach (int i in el)
                if (!seen.Has(i))
                    probs.Add(GdFormat.F("spot %d never comes up", i));
            if (el.Count < 2)
                probs.Add(GdFormat.F("only %d eligible spots", el.Count));
            NoProblems(probs);
        }

        /// <summary>game.gd:9612-9619 deadline_perk_fixed: with the shuffle off every seed keeps the classic machines.</summary>
        [Test]
        public void PerkFixed()
        {
            var probs = new List<string>();
            var classic = Floor.ClassicPerks();
            for (int k = 0; k < N; k++)
            {
                var po = Floor.PerkOrder(k + 1, false);
                if (!po.Names.SequenceEqual(classic) || po.Tries != 0)
                    probs.Add(GdFormat.F("seed %d moved a perk in fixed mode", k + 1));
            }
            NoProblems(probs);
        }

        /// <summary>game.gd:9620-9658 deadline_perk_shuffle: the shuffle is the default, the validator passes classic
        /// and refuses BULWARK BITTERS / TRIGGER TONIC behind $1500+, seed 0 is classic, 200 seeds deterministic and
        /// valid, at most 1% fall back to classic, at least half are distinct.</summary>
        [Test]
        public void PerkShuffle()
        {
            var probs = new List<string>();
            if (!Floor.PerkShuffle)
                probs.Add("the shuffle isn't the default");
            var classic = Floor.ClassicPerks();
            if (Floor.PerkOrderOk(classic) != "")
                probs.Add("classic order fails: " + Floor.PerkOrderOk(classic));
            var bad = classic.ToList();
            bad[0] = "PACKHORSE PORTER";
            bad[1] = "QUICKDRAW RYE";
            bad[4] = "BULWARK BITTERS";
            bad[5] = "TRIGGER TONIC";
            if (Floor.PerkOrderOk(bad) == "")
                probs.Add("the validator passed BULWARK BITTERS / TRIGGER TONIC only behind $1500+");
            if (!Floor.PerkOrder(0, true).Names.SequenceEqual(classic))
                probs.Add("seed 0 shuffled");
            var orders = new HashSet<string>();
            int falls = 0;
            for (int k = 0; k < N; k++)
            {
                long sd = k + 1;
                var po = Floor.PerkOrder(sd, true);
                var again = Floor.PerkOrder(sd, true);
                if (Seeded.LayoutHash(new List<object?> { po.Names.Cast<object?>().ToList(), (long)po.Tries })
                    != Seeded.LayoutHash(new List<object?> { again.Names.Cast<object?>().ToList(), (long)again.Tries }))
                    probs.Add(GdFormat.F("seed %d not deterministic", sd));
                if (!Floor.PerkOrder(sd, false).Names.SequenceEqual(classic))
                    probs.Add(GdFormat.F("seed %d shuffled with the flag off", sd));
                string why = Floor.PerkOrderOk(po.Names);
                if (why != "")
                    probs.Add(GdFormat.F("seed %d: %s", sd, why));
                if (po.Tries == 0)
                    falls += 1;
                orders.Add(string.Join("|", po.Names));
            }
            if (falls > N / 100)
                probs.Add(GdFormat.F("%d fallbacks to classic", falls));
            if (orders.Count < N / 2)
                probs.Add(GdFormat.F("only %d distinct orders", orders.Count));
            NoProblems(probs);
        }
    }
}
