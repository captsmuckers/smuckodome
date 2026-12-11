using NUnit.Framework;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Modes.LunchWars;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-LW-37 part, lunch_ui.gd 2068-2109: the kill feed's rows.</summary>
    public class LunchFeedTests
    {
        [Test]
        public void Rows()
        {
            var f = new LunchFeedModel();
            f.Add("ko", "Bot Sallyanne Longname", 0, "Ivy", 2, 1, 0.0);
            var r = f.Rows[0];
            Assert.AreEqual("KO", r.Word);
            Assert.AreEqual("Sallyanne Lo", r.A.Text, "\"Bot \" cut, 12 letters");
            Assert.IsTrue(r.A.Kid);
            Assert.AreEqual(LunchHeroes.HEROES[0].C, r.A.Dot, "the killer's hero colour");
            Assert.AreEqual(LunchRules.TEAM_COLORS[1], r.A.Ring, "in their team's ring");
            Assert.IsNotNull(r.B, "a KO names who got it");
            Assert.AreEqual("Ivy", r.B!.Text);
            Assert.AreEqual(LunchRules.TEAM_COLORS[0], r.B.Ring, "on the other team");
            f.Add("tower", "", -1, "", -1, 0, 1.0);
            var t = f.Rows[1];
            Assert.AreEqual("TOWER", t.Word);
            Assert.AreEqual("RED", t.A.Text, "nobody did it (toys): the team's name");
            Assert.IsFalse(t.A.Kid);
            Assert.IsNull(t.B, "only a KO has a second side");
            f.Add("alarm", "Ivy", 2, "", -1, 1, 2.0);
            f.Add("truck", "Ivy", 2, "", -1, 1, 2.5);
            f.Add("cake", "Ivy", 2, "", -1, 1, 2.6);
            Assert.AreEqual("LUNCH!", f.Rows[2].Word);
            Assert.AreEqual("ICE CREAM!", f.Rows[3].Word);
            Assert.AreEqual("CAKE", f.Rows[4].Word, "any other kind in capitals");
            f.Add("wall", "Ivy", 2, "", -1, 1, 3.0);
            Assert.AreEqual(5, f.Rows.Count, "five at most");
            Assert.AreEqual("TOWER", f.Rows[0].Word, "the oldest went");
            // born 1.0 (tower), 2.0, 2.5, 2.6, 3.0: at 9.2 the tower is past 8 s, the alarm is in its last second
            f.Tick(9.2);
            Assert.AreEqual(4, f.Rows.Count, "the tower row (8.2 s old) is gone");
            Assert.AreEqual("LUNCH!", f.Rows[0].Word);
            Assert.AreEqual(0.8, f.Rows[0].Alpha, 1e-9, "fading over its 8th second");
            Assert.AreEqual(1.0, f.Rows[3].Alpha, 1e-9);
            f.Tick(11.5);
            Assert.AreEqual(0, f.Rows.Count);
        }
    }
}
