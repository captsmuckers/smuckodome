using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>S-FW: mode.gd tab_card() as ModeBase.TabCard (hud.gd:696-704): a mode with no card of its own shows its META
    /// card; a mode's own non-null card wins. (LabPort +8.)</summary>
    public class TabCardTests
    {
        sealed class OwnCardMode : ModeBase
        {
            public override TabCardData? TabCard() => new TabCardData { Id = "own:1", Title = "OWN", Goal = "g", Team = "t  ·  House 1" };
        }

        [UnityTest]
        public IEnumerator MetaCardThenOwnCard()
        {
            using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("bumper");
            yield return null;
            var meta = gs.Modes.MetaOf("bumper")!;
            var c = TabCardData.For(gs.Mode, gs.Modes, gs.ModeId);
            Assert.IsNull(gs.Mode!.TabCard(), "no card of its own by default");
            Assert.IsNotNull(c);
            Assert.AreEqual("bumper", c!.Id);
            Assert.AreEqual(meta.Card.Goal, c.Goal, "the META card's goal");
            CollectionAssert.AreEqual(meta.Card.How, c.How);
            Assert.AreEqual(meta.Card.Team, c.Team);
            var go = new GameObject("own_card_mode");
            try
            {
                var own = go.AddComponent<OwnCardMode>();
                var oc = TabCardData.For(own, gs.Modes, "bumper");
                Assert.AreEqual("own:1", oc!.Id, "the mode's own card wins");
                Assert.AreEqual("t  ·  House 1", oc.Team);
                Assert.IsNull(TabCardData.For(null, gs.Modes, "no_such_mode"), "no mode, no META: no card");
                Debug.Log("PCLAB tab_card: meta '" + c.Title + "' (" + c.How.Count + " lines, team " + c.Team + "), own " + oc.Id);
            }
            finally
            {
                Object.Destroy(go);
            }
        }
    }
}
