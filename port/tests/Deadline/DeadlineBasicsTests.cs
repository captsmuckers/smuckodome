// Card P4-DL-05: games/deadline/game.gd basics + box -> port/core/Deadline/DeadlineRules.Basics.cs, DeadlineRules.Box.cs,
// against golden/deadline_rules (tools/port_export/deadline_rules.gd, card P4-DL-02). Picks also needs Floor.WindowGeo
// (card P4-DL-04) to rebuild the entries the exporter used.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineBasicsTests
    {
        [Test]
        public void Statics() => Golden.Run("deadline_rules", "statics", item =>
        {
            var i = item.In;
            if (i.Has("r") && !i.Has("x"))
            {
                int r = i.Int("r");
                bool full = r >= 0 && r <= 40;
                var counts = full ? Enumerable.Range(0, 13).Select(n => DeadlineRules.CountFor(r, n)).ToList()
                    : new List<int> { DeadlineRules.CountFor(r, 1), DeadlineRules.CountFor(r, 4) };
                return new Dictionary<string, object> { ["count_for"] = counts, ["spawn_delay"] = DeadlineRules.SpawnDelay(r),
                    ["hp_for"] = DeadlineRules.HpFor(r), ["clock_text"] = DeadlineRules.ClockText(r), ["is_drill"] = DeadlineRules.IsDrill(r),
                    ["cap_for"] = DeadlineRules.CapFor(full ? r % 21 : -1) };
            }
            if (i.Has("x"))
                return new Dictionary<string, object> { ["speed"] = DeadlineRules.SpeedRoll(i.Int("r"), i.Double("x")) };
            if (i.Has("pos"))
                return new Dictionary<string, object> { ["in_cab"] = DeadlineRules.InCab(DlJson.ToV3(i.Get("pos"))) };
            if (i.Has("code"))
                return new Dictionary<string, object> { ["full_mag"] = DeadlineRules.FullMag(i.Int("code")) };
            var w = DlJson.Weapon(i.Get("w"));
            var s = new DlPlayer { Perks = i.StrList("perks") };
            return new Dictionary<string, object> { ["mag_of"] = DeadlineRules.MagOf(w), ["res_of"] = DeadlineRules.ResOf(w),
                ["full"] = DeadlineRules.Full(w), ["can_reload"] = DeadlineRules.CanReload(w), ["nslots"] = DeadlineRules.NSlots(s) };
        }, Tol.Exact);

        /// <summary>The exporter's _squad: states made by _pstate (here: as a fresh DlPlayer with the body's name), then
        /// st / slots / cur / perks / loaner overwritten.</summary>
        internal static void Squad(DlRig rig, JsonElement players)
        {
            foreach (var row in players.EnumerateArray())
            {
                int pid = row.Int("pid");
                if (row.Bool("body"))
                    rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                if (row.Bool("peer"))
                    rig.Host.Peers.Add(pid);
                if (row.Bool("bot"))
                    rig.Host.Bots.Add(pid);
                var s = new DlPlayer
                {
                    Name = "P" + pid,
                    St = (DlSt)row.Int("st"),
                    Cur = row.Int("cur"),
                    Perks = row.StrList("perks"),
                    Slots = row.Get("slots").EnumerateArray().Select(DlJson.Weapon).ToList(),
                    Loaner = DlJson.IsNull(row, "loaner") ? null : DlJson.Weapon(row.Get("loaner")),
                };
                rig.S.Pl[pid] = s;
            }
        }

        static Dictionary<string, object?> Fresh(DlPlayer p) => new Dictionary<string, object?>
        {
            ["$"] = p.Money, ["hp"] = p.Hp, ["max"] = p.Max, ["st"] = (int)p.St, ["bleed"] = p.Bleed, ["hit_t"] = p.HitT,
            ["slots"] = p.Slots.Select(DlJson.WeaponOut).ToList(), ["cur"] = p.Cur, ["perks"] = p.Perks, ["cd"] = p.Cd,
            ["prev"] = p.Prev, ["rev"] = p.Rev, ["rev_by"] = p.RevBy, ["board_t"] = p.BoardT, ["board_cash"] = p.BoardCash,
            ["kills"] = p.Kills, ["downs"] = p.Downs, ["revives"] = p.Revives, ["spins"] = p.Spins, ["blame"] = p.Blame,
            ["name"] = p.Name, ["earn"] = p.Earn, ["self_rev"] = p.SelfRev, ["rounds"] = p.Rounds, ["nades"] = p.Nades, ["ads"] = p.Ads,
        };

        [Test]
        public void Players() => Golden.Run("deadline_rules", "players", item =>
        {
            var rig = new DlRig();
            rig.S.Stage = item.In.Str("stage");
            rig.Host.Lab = item.In.Str("lab");
            Squad(rig, item.In.Get("players"));
            var fresh = rig.R.PState(12345);
            var fj = Fresh(fresh);
            rig.S.Pl.Remove(12345);
            var per = new List<object>();
            foreach (var row in item.In.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                var s = rig.S.Pl[pid];
                var o = new Dictionary<string, object> { ["pid"] = pid, ["is_bot"] = rig.R.IsBot(pid) };
                o["held"] = DlJson.WeaponOut(DeadlineRules.Held(s));
                o["cur_weapon"] = DlJson.WeaponOut(DeadlineRules.CurWeapon(s));
                o["cur"] = s.Cur;
                o["nslots"] = DeadlineRules.NSlots(s);
                o["unstuck"] = rig.R.UnstuckAllowed(pid);
                rig.R.Swap(s);
                o["after_swap"] = new Dictionary<string, object> { ["cur"] = s.Cur, ["cd"] = s.Cd, ["rl"] = s.Rl, ["swaps"] = s.Swaps,
                    ["held"] = DlJson.WeaponOut(DeadlineRules.Held(s)) };
                per.Add(o);
            }
            return new Dictionary<string, object> { ["fresh"] = fj, ["per"] = per, ["shift_n"] = rig.R.ShiftN(),
                ["has_people"] = rig.R.HasPeople(), ["has_up_people"] = rig.R.HasUpPeople(),
                ["standing"] = rig.R.StandingPositions().Select(DlJson.V2).ToList(), ["is_over"] = rig.R.IsOver() };
        });

        /// <summary>game.gd:394-401 _build_entries (as the exporter builds them).</summary>
        internal static void Entries(DeadlineState s)
        {
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                var g = Floor.WindowGeo(w);
                s.Entries.Add(new DlEntry { Kind = "window", Win = w, Room = Floor.Windows[w].Room, Pos = g[0] - g[1] * 0.8f });
            }
            foreach (var v in Floor.Vents)
                s.Entries.Add(new DlEntry { Kind = "vent", Room = v.Room, Pos = new Vector2((float)v.X, (float)v.Z) });
            s.Entries.Add(new DlEntry { Kind = "stairs", Room = Floor.Stairs.Room, Pos = new Vector2((float)Floor.Stairs.X, (float)Floor.Stairs.Z) });
        }

        [Test]
        public void Picks() => Golden.Run("deadline_rules", "picks", item =>
        {
            var rig = new DlRig();
            rig.S.Stage = item.In.Str("stage");
            Squad(rig, item.In.Get("players"));
            rig.S.RoundNo = item.In.Int("round");
            rig.S.FireDrill = item.In.Bool("fire_drill");
            var zs = item.In.IntList("zeds");
            for (int j = 0; j < zs.Count; j++)
                rig.Crowd.Z[j + 1] = new DlZed { Id = j + 1, K = zs[j] };
            Entries(rig.S);
            foreach (var e in item.In.Get("open").EnumerateArray())
                rig.S.RoomOpen.Add(e.GetBoolean());
            var skip = item.In.StrList("skip");
            rig.Rand.Seed(item.In.Long("seed"));
            var kinds = Enumerable.Range(0, 4).Select(_ => rig.R.PickKind()).ToList();
            var speeds = Enumerable.Range(0, 3).Select(_ => rig.R.PickSpeed(0)).ToList();
            var entries = Enumerable.Range(0, 4).Select(_ => { var e = rig.R.PickEntry(); return e == null ? -1 : rig.S.Entries.IndexOf(e); }).ToList();
            var rolls = Enumerable.Range(0, 5).Select(_ => rig.R.Roll(skip)).ToList();
            return new Dictionary<string, object> { ["kinds"] = kinds, ["speeds"] = speeds, ["entries"] = entries, ["rolls"] = rolls,
                ["after"] = rig.Rand.Randi() };
        });

        static List<int> At(DeadlineRules r) => Enumerable.Range(0, 8).Select(i => r.BoxAt(i)?.Spot ?? -1).ToList();

        [Test]
        public void Box() => Golden.Run("deadline_rules", "box", item =>
        {
            var rig = new DlRig();
            var b = item.In.Get("box");
            rig.S.Box.Spot = b.Int("spot");
            rig.S.Box.State = b.Str("state");
            rig.S.SurplusT = item.In.Double("surplus_t");
            foreach (int sp in item.In.IntList("sale"))
                rig.S.Sale[sp] = new DlBox { Spot = sp, Limit = 99, Paid = 0 };
            var before = new Dictionary<string, object> { ["price"] = rig.R.BoxPrice(), ["spots"] = rig.R.BoxSpots(),
                ["pos"] = DlJson.V2(rig.R.BoxPos()), ["pos3"] = DlJson.V2(rig.R.BoxPos(3)), ["at"] = At(rig.R) };
            if (item.In.Bool("open"))
                rig.R.SaleOpen();
            var sale = rig.S.Sale.Select(kv => new object[] { kv.Key, kv.Value.Spot, kv.Value.Limit }).ToList();
            return new Dictionary<string, object> { ["before"] = before, ["sale"] = sale, ["spots"] = rig.R.BoxSpots(), ["at"] = At(rig.R) };
        });
    }
}
