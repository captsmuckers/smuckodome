using NUnit.Framework;
using SmuckoDome.Game.UI;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Texts that didn't fit (2026-12-23): the chip count broke in two when a big sum went off, and the results' ribbon lay over its own last letters.</summary>
    public class SmallLooksTests
    {
        [Test]
        public void TheChipCountStaysInOneLine()
        {
            Assert.IsTrue(WalletCardView.Fits("3,000", "", "CHIPS"));
            Assert.IsTrue(WalletCardView.Fits("1,234,567", "", "SMUCKBUCKS"), "without a change the name is always there");
            Assert.IsTrue(WalletCardView.Fits("150", "+25", "CHIPS"));
            Assert.IsFalse(WalletCardView.Fits("4,000", "-5,000", "CHIPS"), "the name steps aside");
            Assert.IsFalse(WalletCardView.Fits("12,000", "+250", "SMUCKBUCKS"));
        }

        [Test]
        public void ALongHeadGetsSmallerLetters()
        {
            Assert.AreEqual(50, ResultsCardView.HeadSize("GAME OVER"));
            foreach (var s in new[] { "MATCH ENDED EARLY", "THE LONGEST NAME YOU CAN HAVE WINS" })
            {
                int size = ResultsCardView.HeadSize(s);
                Assert.Less(size, 50);
                Assert.GreaterOrEqual(size, 30, "still a head line");
            }
        }
    }
}
