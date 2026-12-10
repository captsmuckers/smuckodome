// Cards P4-DL-22 / 23 (and the players' tick of 18, the down tick of 17): games/deadline/game.gd weapons ->
// port/core/Deadline/DeadlineRules.Weapons.cs, DeadlineRules.Fire.cs, against golden/deadline_weapons
// (tools/port_export/deadline_weapons.gd, card P4-DL-21). The engine half of shooting is logged by ShotSeams exactly as the
// exporter's shims log it.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class ShotSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public ShotSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        static float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public override int MeleeTarget(DlBody p) { _log.Add(new object?[] { "melee_target", p.Pid }); return 0; }
        public override void Melee(DlBody p, DlPlayer s, int id) => _log.Add(new object?[] { "melee", p.Pid, id });
        public override Vector3 Muzzle(DlBody p) => p.Pos + new Vector3(0f, 1.4f, 0f);
        public override Vector3 ShootLine(DlBody p, double dmg, double push, int pierce, int vis, double rng = 26.0, double spread = 0.0)
        {
            _log.Add(new object?[] { "shoot_line", p.Pid, dmg, push, pierce, vis, rng, spread });
            return p.Pos + new Vector3(0f, 1.4f, -10f);
        }
        public override void ShotBlast(DlBody p, Vector3 end, double r, double dmg, double push, string how, double stun) => _log.Add(new object?[] { "shot_blast", p.Pid, V(end), r, dmg, push, how, stun });
        public override void Cone(DlBody p, double rng, double deg, double dmg, double push, double stun, string how, int vis) => _log.Add(new object?[] { "cone", p.Pid, rng, deg, dmg, push, stun, how, vis });
        public override void Club(DlBody p, double dmg, double push) => _log.Add(new object?[] { "club", p.Pid, dmg, push });
        public override void Laser(DlBody p) => _log.Add(new object?[] { "laser", p.Pid });
        public override void Shred(DlBody p, DlPlayer s, double dmg, double push) => _log.Add(new object?[] { "shred", p.Pid, dmg, push });
        public override void ThrowFax(DlBody p, double dmg, bool up) => _log.Add(new object?[] { "throw_fax", p.Pid, dmg, up });
        public override void BoardTick(int pid, DlPlayer s, int w, double dt) => _log.Add(new object?[] { "board_tick", pid, w });
        public override int WindowNear(Vector3 pos) => -1;
    }

    public class DeadlineWeaponTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_weapons", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new ShotSeams(r, rig.Log);
            rig.Host.Lab = "";
            rig.Host.Dedicated = i.Bool("dedicated");
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                var b = rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                b.Aim = DlJson.ToV3(row.Get("aim"));
                b.AimFlat = b.Aim;
                if (pid != 940)
                {
                    b.Cam = Vector3.Zero;   // (has a camera: the exporter's has_cam; its origin is not read here)
                    rig.Host.Peers.Add(pid);
                }
                var ps = r.PState(pid);
                ps.St = (DlSt)row.Int("st");
                foreach (var w in row.Get("slots").EnumerateArray().Skip(1))
                    ps.Slots.Add(DeadlineRules.Weapon(w.Str(0), w[1].GetBoolean()));
                ps.Perks = row.StrList("perks");
                if (ps.St == DlSt.Down)
                {
                    ps.Loaner = DeadlineRules.Weapon("P9 PISTOL");
                    ps.Loaner.Res = 12;
                    ps.Bleed = 30.0;
                }
            }
            rig.Rand.Seed(i.Long("seed"));
            var frames = i.Get("frames").EnumerateArray().ToList();
            var steps = new List<object>();
            for (int f = 0; f < frames.Count; f++)
            {
                s.Now += 1.0 / 60.0;
                foreach (var b in rig.Host.Bodies)
                    b.Buttons = frames[f].Int(b.Pid.ToString());
                r.PlayersTick(1.0 / 60.0);
                if (f % 10 == 9)
                {
                    steps.Add(new Dictionary<string, object>
                    {
                        ["frame"] = f,
                        ["players"] = s.Pl.Select(kv =>
                        {
                            var v = kv.Value;
                            var hw = DeadlineRules.Held(v);
                            return new object?[] { kv.Key, (int)v.St, v.Cur, new object[] { hw.W, hw.Ammo, hw.Res, hw.Up }, v.Cd, v.Rl, v.Fired, v.Nades,
                                v.AdsK, v.Bloom, v.Bleed, v.Swaps, v.Reloads };
                        }).ToList(),
                        ["nades"] = r.Nades.Count, ["shots"] = s.StatShots, ["log"] = rig.Log.ToList(),
                    });
                    rig.Log.Clear();
                }
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });
    }
}
