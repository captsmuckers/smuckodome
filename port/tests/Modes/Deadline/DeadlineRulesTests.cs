// games/deadline/game.gd (pure statics) -> port/core/Modes/Deadline/DeadlineRules.cs,
// against golden/deadline_helpers (tools/port_export/deadline_helpers.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Deadline;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;
using D = SmuckoDome.Core.Modes.Deadline.DeadlineRules;

namespace SmuckoDome.Core.Tests.Modes.Deadline
{
    public class DeadlineRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static Dictionary<string, object> Weapon(DlWeapon w)
        {
            var d = new Dictionary<string, object> { ["dmg"] = w.Dmg, ["cd"] = w.Cd, ["mag"] = w.Mag, ["res"] = w.Res, ["rl"] = w.Rl, ["kind"] = w.Kind, ["push"] = w.Push };
            if (w.Rng != null) d["rng"] = w.Rng.Value;
            if (w.Pierce != null) d["pierce"] = w.Pierce.Value;
            if (w.Pellets != null) d["pellets"] = w.Pellets.Value;
            if (w.Price != null) d["price"] = w.Price.Value;
            if (w.Refill != null) d["refill"] = w.Refill.Value;
            return d;
        }

        [Test]
        public void Consts() => Golden.Run("deadline_helpers", "consts", item => new Dictionary<string, object>
        {
            ["spawn_delay"] = D.SpawnDelay, ["spawn_min"] = D.SpawnMin, ["cap"] = D.Cap,
            ["weapons"] = D.Weapons.ToDictionary(kv => kv.Key, kv => (object)Weapon(kv.Value)),
            ["gun_sfx"] = D.GunSfx.ToDictionary(kv => kv.Key, kv => new object[] { kv.Value.Event, kv.Value.Pitch, kv.Value.Size }),
            ["rolls"] = D.Rolls.Select(r => new object[] { r.Item, r.Weight }).ToList(),
            ["copy_refill"] = D.CopyRefill, ["slots"] = D.Slots, ["box_price"] = D.BoxPrice, ["copier_price"] = D.CopierPrice,
            ["trap_price"] = D.TrapPrice, ["trap_on"] = D.TrapOn, ["trap_cool"] = D.TrapCool,
            ["copy_names"] = D.CopyNames.ToDictionary(kv => kv.Key, kv => kv.Value),
            ["drops"] = D.Drops, ["drop_chance"] = D.DropChance, ["drops_per_round"] = D.DropsPerRound, ["surplus_price"] = D.SurplusPrice,
            ["callouts"] = D.Callouts.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            ["perk_info"] = D.PerkInfo.ToDictionary(kv => kv.Key, kv => (object)new Dictionary<string, object>
                { ["price"] = kv.Value.Price, ["model"] = kv.Value.Model, ["look"] = kv.Value.Look, ["what"] = kv.Value.What }),
            ["max_perks"] = D.MaxPerks, ["perk_letter"] = D.PerkLetter.ToDictionary(kv => kv.Key, kv => kv.Value),
            ["st_names"] = D.StNames, ["round_ramp"] = D.RoundRamp, ["_wkeys"] = D.WKeys,
            ["crowd"] = new[] { D.CrowdWalk, D.CrowdJog, D.CrowdSprint },
        });

        [Test]
        public void Rounds() => Golden.Run("deadline_helpers", "rounds", item =>
        {
            int r = item.In.Int("r");
            if (item.In.Has("kind"))
                return (object)new { speed = D.SpeedRoll(r, item.In.Double("x")) };
            int n = item.In.Int("n");
            return new { count = D.CountFor(r, n), cap = D.CapFor(n), delay = D.SpawnDelayFor(r), hp = D.HpFor(r), clock = D.ClockText(r), drill = D.IsDrill(r) };
        });

        static DlGun Gun(JsonElement e)
        {
            var g = new DlGun { W = e.GetProperty("w").GetString()!, Ammo = e.GetProperty("ammo").GetInt32() };
            if (e.TryGetProperty("res", out var res))
                g.Res = res.GetInt32();
            if (e.TryGetProperty("up", out var up))
                g.Up = up.GetBoolean();
            return g;
        }

        [Test]
        public void Guns() => Golden.Run("deadline_helpers", "guns", item =>
        {
            var wd = Gun(item.In.Get("w"));
            var pk = item.In.StrList("perks").ToList();
            var s = new DlPlayer { Perks = pk, Slots = item.In.StrList("slots").Select(x => new DlGun { W = x }).ToList(), Rl = 1.0 };
            var filled = new DlGun { W = wd.W, Ammo = wd.Ammo, Res = wd.Res, Up = wd.Up };
            D.Fill(filled);
            D.CancelReload(s);
            int code = D.WCode(wd);
            long bits = D.PerkBits(pk);
            var bxe = item.In.Get("box");
            var box = new DlBox { Spot = bxe.GetProperty("spot").GetInt32(), State = bxe.GetProperty("state").GetString()!,
                Item = bxe.GetProperty("item").GetString()!, Owner = bxe.GetProperty("owner").GetInt32(), T = bxe.GetProperty("t").GetDouble() };
            var perks = D.PerkInfo.Keys();
            int k = int.Parse(item.Id.Split('#')[1].Split(' ')[0]);
            return new
            {
                mag = D.MagOf(wd), res = D.ResOf(wd), fill = new[] { filled.Ammo, filled.Res ?? 0 }, full = D.Full(wd), nslots = D.NSlots(s),
                can_reload = D.CanReload(wd), dry = D.Dry(wd), owns = D.Owns(s, item.In.Str("probe")), code, full_mag = D.FullMag(code),
                full_mag_neg = D.FullMag(-1), score = D.GunScore(wd), name = D.WName(wd), price = D.PerkPrice(perks[k % perks.Count], k % 2 == 0),
                bits, list = D.PerkList(bits), list_arr = pk, box_state = D.BoxState(box), rl = s.Rl,
            };
        });

        [Test]
        public void Rays() => Golden.Run("deadline_helpers", "rays", item =>
        {
            var o = ModeJson.Vec(item.In.Get("o"));
            var a = ModeJson.Vec(item.In.Get("a"));
            var c2 = ModeJson.Vec2(item.In.Get("c2"));
            var rng = new GodotRng(item.In.Long("seed"));
            var wob = D.Wobble(a, item.In.Double("spread"), rng);
            return new
            {
                sphere = D.RaySphere(o, a, ModeJson.Vec(item.In.Get("c")), item.In.Double("r")),
                cyl = D.RayCyl(o, a, c2, item.In.Double("r"), item.In.Double("y0"), item.In.Double("y1")),
                rect = D.InRect(c2, ModeJson.Vec2(item.In.Get("lo")), ModeJson.Vec2(item.In.Get("hi"))),
                yaw_n = V(D.YawN(item.In.Double("yaw"))),
                face = ModeJson.V2(D.FaceOff(item.In.Double("yaw"))),
                wobble = V(wob),
                state = rng.State,
            };
        }, Tol.Exact);

        [Test]
        public void Pack() => Golden.Run("deadline_helpers", "pack", item =>
        {
            var ps = new GdDict<int, long[]>();
            foreach (var row in item.In.List("rows"))
                ps[row[0].GetInt32()] = row[1].EnumerateArray().Select(x => x.GetInt64()).ToArray();
            var packed = D.PackPlayers(ps);
            var back = D.UnpackPlayers(packed);
            return new { packed, back = back.Select(kv => new object[] { kv.Key, kv.Value }).ToList() };
        });
    }
}
