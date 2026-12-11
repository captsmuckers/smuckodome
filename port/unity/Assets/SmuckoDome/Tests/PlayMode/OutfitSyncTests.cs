using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Rig part (c4): what you wear reaches everyone (net.gd:300 the roster's "outfit", :664-670 _dress, game.gd:313-324
    /// _on_look_changed). Olive (Ann below; its own name: wallet files are kept by name, WalletNetTests uses Ann) buys and wears the ball cap at THE MIRROR: the server's roster has it and every client's
    /// roster gets it (a copy out of the message); in the yard her body is respawned where she stands wearing it, so
    /// Bea's copy of Ann's body carries the outfit in its spawn data (the rig dresses from it where something draws).
    /// </summary>
    public class OutfitSyncTests
    {
        [UnityTest]
        public IEnumerator OutfitReachesEveryone()
        {
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var ann = DeadlineLabTests.Join(LabPort.At(5), "Olive", kids);
                var bea = DeadlineLabTests.Join(LabPort.At(5), "Pia", kids);
                int aid = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Olive") aid = kv.Key;
                    return aid != 0 && gs.PlayersByPeer.ContainsKey(aid) && bea.Session.PlayersByPeer.ContainsKey(aid) && ann.Session.Wallets.Mine != null;
                }, 30, "Olive and Pia in the yard, Olive's wallet");
                int eid0 = ((IEntity)gs.PlayersByPeer[aid]).Eid;
                int r0 = gs.Redressed;
                if (!ann.Session.Wallets.Mine!.Owned.Contains("ballcap"))
                    ann.Session.Wallets.RequestBuy("ballcap");
                yield return srv.UntilTicks(() => ann.Session.Wallets.Mine!.Owned.Contains("ballcap"), 5, "the cap bought");
                ann.Session.Wallets.RequestWear("head", "ballcap");
                yield return srv.UntilTicks(() => srv.Roster.Players[aid].Outfit.Get("head", "") == "ballcap", 5, "the server's roster");
                yield return srv.UntilTicks(() => bea.Roster.Players.TryGetValue(aid, out var e) && e.Outfit.Get("head", "") == "ballcap", 5, "Bea's roster");
                m["bea_roster"] = true;
                m["ann_roster"] = ann.Roster.Players[aid].Outfit.Get("head", "");
                yield return srv.UntilTicks(() => gs.Redressed > r0, 5, "Ann respawned dressed");
                var nb = (PlayerBody)gs.PlayersByPeer[aid];
                m["respawned"] = nb.Eid != eid0;
                m["server_body"] = nb.Outfit.Get("head", "");
                yield return srv.UntilTicks(() => bea.Session.PlayersByPeer.TryGetValue(aid, out var b) && b is PlayerBody pb && pb.Outfit.Get("head", "") == "ballcap", 5, "Bea's copy of Ann wears it");
                m["bea_body"] = "ballcap";
                // the roster copy is Bea's own: the next roster message doesn't change it under her
                var keep = bea.Roster.Players[aid].Outfit;
                ann.Session.Wallets.RequestWear("head", "");
                yield return srv.UntilTicks(() => bea.Roster.Players[aid].Outfit.Get("head", "") == "", 5, "taken off again");
                m["copy_kept"] = keep.Get("head", "") == "ballcap";
                bool ok = (bool)m["bea_roster"]! && (string)m["ann_roster"]! == "ballcap" && (bool)m["respawned"]! && (string)m["server_body"]! == "ballcap"
                    && (string)m["bea_body"]! == "ballcap" && (bool)m["copy_kept"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m) d[kv.Key] = kv.Value;
                Debug.Log("PCLAB outfit_sync " + GdJson.Stringify(d) + "   (Godot net.gd _dress: _sync + look_changed; game.gd _on_look_changed respawns in the yard)");
                Assert.IsTrue(ok, "outfit_sync: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
