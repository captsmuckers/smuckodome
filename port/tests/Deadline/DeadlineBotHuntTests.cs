// Not in game.gd: Deadline's bots hunt the shift's last few down anywhere on the floor (DeadlineRules.LastFew); they
// used to hang out while a straggler 18 m+ away kept the shift going (playtest 2026-12-17: round 3 ran past 10 min).
// People's rules are unchanged; the golden sessions (DeadlineBotInputTests) never meet LastFew.
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineBotHuntTests
    {
        const int Bot = 941;

        /// <summary>A bot standing in the Cubicle Farm's west end with a loaded pistol, round 2, the farm open.</summary>
        static DlRig Rig(int queue, int spawned)
        {
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new BotInputSeams(r, rig.Log);
            rig.Crowd.Grid = r.Grid;
            s.RoundNo = 2;
            s.Power = false;
            s.Stage = "";
            s.Now = 10.0;
            s.Perks = Floor.ClassicPerks();
            s.DoorPaid = Enumerable.Range(0, Floor.Doors.Length).Select(_ => 0).ToList();
            s.RoomOpen = Enumerable.Range(0, Floor.Rooms.Length).Select(x => x == (int)Room.Farm).ToList();
            s.Boards = Enumerable.Repeat(Floor.BoardsPerWindow, Floor.Windows.Length).ToList();
            s.Traps[0].State = "off";
            s.Queue = queue;
            s.SpawnedRound = spawned;
            var b = rig.Host.AddBody(Bot, new Vector3(-20f, 0f, -1f));
            b.AimFlat = new Vector3(0f, 0f, 1f);
            rig.Host.Bots.Add(Bot);
            var ps = r.PState(Bot);
            ps.St = DlSt.Up;
            ps.Money = 0;
            ps.Slots.Clear();
            ps.Slots.Add(new DlWeapon { W = "P9 PISTOL", Ammo = 8, Res = 40 });
            ps.Cur = 0;
            return rig;
        }

        static void Zed(DlRig rig, int id, double x, double z, int st, int win = -1)
            => rig.Crowd.Z[id] = new DlZed { Id = id, K = 0, X = x, Z = z, St = st, E = new DlEntry { Kind = win >= 0 ? "window" : "vent", Win = win } };

        /// <summary>The last one 40 m away down the farm: the bot goes for it (was: hung about).</summary>
        [Test]
        public void HuntsTheLastOneAcrossTheFloor()
        {
            var rig = Rig(0, 12);
            Zed(rig, 5, 20.0, -1.0, 3);
            Assert.IsTrue(rig.R.LastFew());
            var o = rig.R.BotInput(Bot, 3.0)!;
            Assert.AreEqual("approach", rig.R.BWhy);
            Assert.Greater(o.M.X, 0.2f, "walks east, toward it");
            Assert.Greater(o.A.X, 0.9f, "aims at it");
        }

        /// <summary>The last one still walking up outside a window: the bot waits inside that window.</summary>
        [Test]
        public void WaitsInsideTheWindowOfOneOutside()
        {
            var rig = Rig(0, 12);
            Zed(rig, 6, 27.0, 2.0, 0, 3);   // (SOut at the farm's east window, x 24 z 2)
            var o = rig.R.BotInput(Bot, 3.0)!;
            Assert.AreEqual("hunt", rig.R.BWhy);
            Assert.Greater(o.M.X, 0.2f);
            Assert.AreEqual(0, o.B & 4, "doesn't shoot through the wall");
        }

        /// <summary>Mid-shift (more to spawn, many about, or nothing dealt with yet): game.gd as it was, no hunt.</summary>
        [Test]
        public void OnlyTheLastFew()
        {
            var more = Rig(5, 12);
            Zed(more, 5, 20.0, -1.0, 3);
            Assert.IsFalse(more.R.LastFew(), "more still to spawn");
            more.R.BotInput(Bot, 3.0);
            Assert.AreNotEqual("approach", more.R.BWhy);
            var many = Rig(0, 12);
            for (int k = 0; k <= DeadlineRules.HuntLeft; k++)
                Zed(many, 10 + k, 20.0, -1.0 + k * 0.5, 3);
            Assert.IsFalse(many.R.LastFew(), "more than the last few");
            var fresh = Rig(0, 1);
            Zed(fresh, 5, 20.0, -1.0, 3);
            Assert.IsFalse(fresh.R.LastFew(), "none dealt with yet (a lab or a fresh floor)");
            var boss = Rig(0, 12);
            boss.S.RoundNo = Enumerable.Range(1, 40).First(n => boss.R.BossRound(n));
            Zed(boss, 5, 20.0, -1.0, 3);
            Assert.IsFalse(boss.R.LastFew(), "the CEO is still to come");
        }
    }
}
