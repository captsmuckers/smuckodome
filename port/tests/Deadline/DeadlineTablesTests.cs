// Card P4-DL-01: games/deadline/game.gd consts (69-247 and the pure ones further down) -> port/core/Deadline/
// DeadlineTables.cs; plain state (DeadlineState.cs) and the host interface (IDeadlineHost.cs).
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineTablesTests
    {
        [Test]
        public void Tuning()
        {
            Assert.AreEqual(500, DeadlineTables.StartMoney);
            Assert.AreEqual(3, DeadlineTables.Hits);
            Assert.AreEqual(60.0, DeadlineTables.BreakT);
            Assert.AreEqual(30.0, DeadlineTables.FirstBreak);
            Assert.AreEqual(24, DeadlineTables.Cap);
            Assert.AreEqual(new[] { "gun", "head", "prop", "melee", "trap", "boom" }, DeadlineTables.KillPay.Keys().ToArray());
            Assert.AreEqual(130, DeadlineTables.KillPay["melee"]);
            Assert.AreEqual(0.2, DeadlineTables.BotHead);
            Assert.AreEqual(950, DeadlineTables.BoxPrice);
            Assert.AreEqual(3000, DeadlineTables.CopierPrice);
            Assert.AreEqual(0.025, DeadlineTables.DropChance);
            Assert.AreEqual(16, DeadlineTables.Midnight);
            Assert.AreEqual(-10.3f, DeadlineTables.Safe.Y);
            Assert.AreEqual(new[] { 0.25, 0.3, 0.5, 0.7, 0.9 }, DeadlineTables.RoundRamp);
            Assert.AreEqual(new[] { 0, 1, 3, 4, 2 }, DeadlineTables.MarkRank);
            Assert.AreEqual(2048, DeadlineTables.NadeBit);
        }

        [Test]
        public void Weapons()
        {
            var w = DeadlineTables.Weapons;
            Assert.AreEqual(20, w.Count);
            Assert.AreEqual("P9 PISTOL", w.Keys()[0]);
            Assert.AreEqual("RIPSAW DISC", w.Keys()[19]);
            Assert.AreEqual(34.0, w["P9 PISTOL"].Dmg);
            Assert.IsNull(w["P9 PISTOL"].Rng);
            Assert.AreEqual(22.0, w["KR-45 SMG"].Rng);
            Assert.AreEqual(8, w["12G PUMP"].Pellets);
            Assert.AreEqual(4, w["DMR-14 MARKSMAN"].Pierce);
            Assert.AreEqual(-1, w["MACHETE"].Mag);
            Assert.AreEqual(0, w["MACHETE"].Refill);
            Assert.AreEqual("speaker", w["SONIC CANNON"].Kind);
            Assert.AreEqual(0.075, w["KR-45 SMG"].Cd);
            // every weapon has a code on the wire and an AUGMENTOR name
            foreach (var k in w.Keys())
            {
                Assert.Contains(k, DeadlineTables.WKeys, k);
                Assert.IsTrue(DeadlineTables.CopyNames.Has(k), k);
            }
            foreach (var r in DeadlineTables.Rolls)
                Assert.IsTrue(w.Has(r.Name), r.Name);
            Assert.AreEqual(18, DeadlineTables.Rolls.Length);
            Assert.AreEqual(130, DeadlineTables.Rolls.Sum(r => r.Weight));
            Assert.AreEqual(new GunSfx("dl_rifle", 0.86, 1.15), DeadlineTables.GunSfxTable["MK-40 LMG"]);
        }

        [Test]
        public void PerksAndDrops()
        {
            Assert.AreEqual(7, DeadlineTables.PerkInfos.Count);
            Assert.AreEqual(4000, DeadlineTables.PerkInfos["PACKHORSE PORTER"].Price);
            Assert.AreEqual("pills", DeadlineTables.PerkInfos["LAZARUS PILLS"].Look);
            Assert.AreEqual(DeadlineTables.PerkInfos.Keys(), DeadlineTables.PerkLetter.Keys());
            Assert.AreEqual(6, DeadlineTables.Drops.Length);
            Assert.AreEqual("survival/box-large", DeadlineTables.Drops[5].Model);
            Assert.AreEqual("PATIENT ZERO", DeadlineTables.Callouts[5]);
            Assert.AreEqual("clocked out", DeadlineTables.StNames[(int)DlSt.Out]);
        }

        [Test]
        public void FreshState()
        {
            var p = new DlPlayer();
            Assert.AreEqual(500, p.Money);
            Assert.AreEqual(DlSt.Up, p.St);
            Assert.AreEqual(99.0, p.HitT);
            Assert.AreEqual(2, p.Nades);
            Assert.IsNull(p.Loaner);
            var s = new DeadlineState();
            Assert.AreEqual("break", s.Stage);
            Assert.AreEqual(30.0, s.StageT);
            Assert.AreEqual(8, s.ShiftEnd);
            Assert.AreEqual(8, s.Box.Limit);
            Assert.AreEqual(3, s.Traps.Length);
            s.Reset(4, 3, 5, 5, 0);
            Assert.AreEqual(new[] { 5, 5, 5, 5 }, s.Boards);
            Assert.AreEqual(new[] { true, false, false, false, false }, s.RoomOpen);
        }
    }
}
