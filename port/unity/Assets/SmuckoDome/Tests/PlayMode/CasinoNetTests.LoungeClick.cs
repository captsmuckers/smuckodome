using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The lounge's jukebox, humidor and seats over the network (2026-12-21): a client's own click on each (by aiming) reaches the
    /// host; the other client sees the record change and the cigar lit; one who comes down later has the room's song and sees the
    /// cigar burning; sitting down and standing up make no sound on any of them.</summary>
    public partial class CasinoNetTests
    {
        [UnityTest]
        public IEnumerator LoungeClicks()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var peers = new Dictionary<string, SessionPeer>();
                foreach (var n in new[] { "Smoker", "Friend", "Latecomer" })
                    peers[n] = DeadlineLabTests.Join(Port, n, kids);
                int Pid(string n) => PidOf(srv, n);
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in peers)
                        if (Pid(kv.Key) == 0 || !gs.PlayersByPeer.ContainsKey(Pid(kv.Key)) || !(kv.Value.Session.Mode is LobbyMode))
                            return false;
                    return true;
                }, 30, "all three in the yard");
                IEnumerator Down(string n)
                {
                    y.Respawn(gs.PlayersByPeer[Pid(n)], CasinoArea.DoorSpot());
                    yield return srv.WaitTicks(0.3);
                    y.Area.GoIn(gs.PlayersByPeer[Pid(n)]);
                    yield return srv.UntilTicks(() => y.Area.Loaded.ContainsKey(Pid(n)) && AreaOf(peers[n]).Casino != null, 20, n + "'s casino");
                    AreaOf(peers[n]).Casino!.Btn.LabDrive = true;
                }
                yield return Down("Smoker");
                yield return Down("Friend");
                int pid = Pid("Smoker");
                var c = y.Casino!;
                var sc = AreaOf(peers["Smoker"]).Casino!;
                var fc = AreaOf(peers["Friend"]).Casino!;
                var me = peers["Smoker"].Session.PlayersByPeer[pid];
                IEnumerator ClickAt(Vec3 stand, Vec3 at, string key, bool there = false)
                {
                    if (!there)
                        y.Respawn(gs.PlayersByPeer[pid], L.At(stand));
                    yield return srv.UntilTicks(() => Vec3.Distance(me.Position, L.At(stand)) < 0.4f, 5, "there");
                    yield return srv.WaitTicks(0.5);
                    var eye = me.Position + new Vec3(0, 0.9f, 0);
                    var d = L.At(at) - eye;
                    sc.Btn.LocalTick(me, eye, d, false, false, false);
                    Assert.AreEqual(key, sc.Btn.Hover);
                    c.Btn.LabResetRate(pid);
                    sc.Btn.LocalTick(me, eye, d, true, false, false);
                    sc.Btn.LocalTick(me, eye, d, false, false, false);
                }
                yield return srv.WaitTicks(0.5);
                Assert.AreEqual(0, fc.Lounge.LoungeSong);
                yield return ClickAt(LoungeTable.Juke2 + new Vec3(1.0f, 1.0f, 0), LoungeTable.Juke2 + new Vec3(0.3f, 1.0f, 0), "@lounge|j1");
                yield return srv.UntilTicks(() => sc.Lounge.LoungeSong == 1 && fc.Lounge.LoungeSong == 1 && fc.Lounge.SongsHeard == 1, 3, "the next song for both");
                yield return ClickAt(LoungeTable.Juke + new Vec3(-1.0f, 1.0f, 0), LoungeTable.Juke + new Vec3(-0.3f, 1.0f, 0), "@lounge|j0");
                yield return srv.UntilTicks(() => sc.Lounge.CasinoSong == 1 && fc.Lounge.CasinoSong == 1, 3, "the casino's for both");
                yield return ClickAt(new Vec3(CigarsTable.StandX - 0.9f, 1.0f, CigarsTable.StandZ), new Vec3(CigarsTable.StandX, 1.0f, CigarsTable.StandZ), "@cigar|h0");
                yield return srv.UntilTicks(() => sc.Cigars.MyLeft() > 0.0 && fc.Cigars.LeftOf(pid) > 0.0 && c.Cigars.LeftOf(pid) > 0.0, 3, "lit, for all to see");

                yield return Down("Latecomer");
                var lc = AreaOf(peers["Latecomer"]).Casino!;
                yield return srv.UntilTicks(() => lc.Lounge.LoungeSong == 1 && lc.Lounge.CasinoSong == 1 && lc.Cigars.LeftOf(pid) > 0.0, 5, "the latecomer has the songs and the cigar");
                Assert.AreEqual(0, lc.Lounge.SongsHeard, "nobody pressed it while they were there");

                int i = 1;
                yield return srv.WaitTicks(0.5);
                var from = LoungeTable.Seats()[i].At + LoungeTable.Seats()[i].Out + Vec3.UnitY;
                y.Respawn(gs.PlayersByPeer[pid], L.At(from));
                yield return srv.WaitTicks(1.2);
                int was = CasinoLabTests.Heard();
                yield return ClickAt(from, LoungeTable.Seats()[i].At + new Vec3(0, 0.6f, 0), "@lounge|c" + i, there: true);   // (a respawn here would be a thud of the test's own)
                yield return srv.UntilTicks(() => sc.Lounge.Sitters.ContainsKey(pid) && fc.Lounge.Sitters.ContainsKey(pid), 3, "seated");
                yield return srv.WaitTicks(1.0);
                c.Stand(gs.PlayersByPeer[pid]);
                yield return srv.WaitTicks(1.2);
                Assert.AreEqual(was, CasinoLabTests.Heard(), "no sound from sitting or standing, on the host or a client");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
                AudioSystem.SetSong(LoungeTable.LoungeMusic, 0);
                AudioSystem.SetSong(LoungeTable.FloorMusic, 0);
            }
        }
    }
}
