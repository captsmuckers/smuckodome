using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The yard's boards reach real clients (game.gd:1132-1144 set_board / _c_board, lobby.gd:199-202 resend;
    /// courts.gd _c_boards; titles.gd _c_titles + _wear): a round goes into the party ledger on the host (Ann wins,
    /// the host played and scored nothing), the hoop's BEST STREAK changes; Ann's client gets the Hall of Fame text, the
    /// chalkboard, and sees the CROWN on Ann and the DUNCE CAP on the host. Bea joins afterwards and gets all of it from
    /// the resends (no new event). Godot lab crown (lobby.gd:494-552) is the same pick on one peer.
    /// </summary>
    public class YardBoardsNetTests
    {
        [UnityTest]
        public IEnumerator BoardsReachClientsAndJoiners()
        {
            var kids = new List<SessionPeer>();
            var m = new GdDict<string, object?>();
            try
            {
                ushort port = LabPort.At(9);
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1), 10, "the yard");
                var ann = DeadlineLabTests.Join(port, "Ann", kids);
                int aid = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ann") aid = kv.Key;
                    return aid != 0 && ann.Session.Mode is LobbyMode && ann.Session.PlayersByPeer.ContainsKey(aid) && ann.Session.PlayersByPeer.ContainsKey(1);
                }, 30, "Ann in the yard");
                var lob = (LobbyMode)gs.Mode!;
                srv.Roster.Party.RecordRound(new List<Award> { new Award(aid, "Winner", "win") }, srv.Roster.Names());
                lob.Courts.R.HoopText = "BEST STREAK\n7 by Ann";
                lob.World.Boards(lob.Courts.R.HoopText, lob.Courts.R.LaneText);
                string hall = srv.Roster.Party.BoardText();
                m["hall"] = hall;
                var al = (LobbyMode)ann.Session.Mode!;
                yield return srv.UntilTicks(() => al.HallText == hall, 5, "Ann's Hall of Fame board");
                yield return srv.UntilTicks(() => al.HoopBoard == "BEST STREAK\n7 by Ann", 5, "Ann's BEST STREAK board");
                yield return srv.UntilTicks(() => al.Titles.Worn(aid) == "crown" && al.Titles.Worn(1) == "dunce", 5, "Ann sees the crown and the dunce cap");
                m["ann_titles"] = al.Titles.TitleOf(aid) + "/" + al.Titles.TitleOf(1);
                m["host_titles"] = lob.Titles.Champ + "/" + lob.Titles.Loser;
                m["host_board"] = lob.HallText == hall;
                // a joiner after the fact: only the resends carry it
                var bea = DeadlineLabTests.Join(port, "Bea", kids);
                int bid = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Bea") bid = kv.Key;
                    return bid != 0 && bea.Session.Mode is LobbyMode && bea.Session.PlayersByPeer.ContainsKey(aid) && bea.Session.PlayersByPeer.ContainsKey(1);
                }, 30, "Bea in the yard");
                var bl = (LobbyMode)bea.Session.Mode!;
                yield return srv.UntilTicks(() => bl.HallText == hall && bl.HoopBoard == "BEST STREAK\n7 by Ann", 8, "Bea's boards (resent)");
                yield return srv.UntilTicks(() => bl.Titles.Worn(aid) == "crown" && bl.Titles.Worn(1) == "dunce" && bl.Titles.Worn(bid) == "", 8, "Bea sees the hats (resent)");
                m["bea"] = bl.Titles.Champ + "/" + bl.Titles.Loser;
                Debug.Log("PCLAB yard_boards " + GdJson.Stringify(m));
                StringAssert.Contains("1. Ann  3 pts  <- party MVP", hall);
                Assert.AreEqual("CHAMPION/LOSER", m["ann_titles"]);
                Assert.AreEqual(aid + "/1", m["host_titles"]);
                Assert.AreEqual(true, m["host_board"]);
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
