using System.Collections;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What you hear of the casino in LILITH'S lounge (2026-12-22): next to nothing, and dull; the lounge's own sounds as they are;
    /// the same the other way; and no walls at all once nobody is down there.</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator LoungeWalls() => Played("lounge_walls", 40, WallsScript);

        /// <summary>The bar's bell rings at the first click of somebody who walks up to it (2026-12-22: it took two), and once a click.</summary>
        [UnityTest]
        public IEnumerator BellRingsAtOnce() => Played("bell_at_once", 40, BellScript);

        static IEnumerator BellScript(Hand h)
        {
            h.C.WalletOf(h.Me.PeerId)!.Chips = 500;
            h.Y.Respawn(h.Me, BarTable.BellSpot() + new Vec3(-0.25f, 1f, 0));
            yield return Secs(1.5);
            h.Look(h.C.Btn.PosOf(CasinoButtons.Key("bar", "bell")));
            yield return Secs(0.3);
            h.Check("aimed from outside", h.C.Btn.Hover.StartsWith("@bar", System.StringComparison.Ordinal), h.C.Btn.Hover);
            for (int i = 1; i <= 2; i++)
            {
                h.L = true;
                yield return Secs(0.1);
                h.L = false;
                yield return Secs(1.2);
                h.Look(h.C.Btn.PosOf(CasinoButtons.Key("bar", "bell")));
                h.Check("ring " + i + " paid", h.C.WalletOf(h.Me.PeerId)!.Chips == 500 - 10 * i, h.C.WalletOf(h.Me.PeerId)!.Chips);
            }
        }

        static IEnumerator WallsScript(Hand h)
        {
            Vec3 bell = L.At(new Vec3(CasinoRoom.TrackX0, 1.4f, CasinoRoom.TrackZ)), slot = L.At(new Vec3(-10f, 1f, 0f)), bar = L.At(new Vec3(CasinoRoom.BarX, 1.2f, 2f)), pool = L.At(CasinoRoom.PoolAt + new Vec3(0, 0.8f, 0));
            h.Y.Respawn(h.Me, L.At(new Vec3(17.5f, 1, 3.5f)));
            yield return Secs(4);
            h.Check("in the lounge", h.C.InLoungeEar > 0.99f, h.C.InLoungeEar);
            h.Check("the derby's bell", AudioSystem.Through(bell) < 0.03f, AudioSystem.Through(bell));
            h.Check("the floor", AudioSystem.Through(slot) < 0.11f, AudioSystem.Through(slot));
            h.Check("the bar", AudioSystem.Through(bar) > 0.99f && AudioSystem.Through(pool) > 0.99f, AudioSystem.Through(bar));
            h.Check("dull", AudioSystem.Dull(AudioSystem.Through(slot)) < 800f && AudioSystem.Dull(1f) > 20000f);
            // LILITH'S remarks reach either table, bar talk fades as it did
            var mouth = L.At(new Vec3(CasinoRoom.LilithX, 1.6f, 2f));
            foreach (var at in new[] { new Vec3(16.6f, 1.6f, 8.6f), new Vec3(20.2f, 1.6f, 8.6f), new Vec3(16.6f, 1.6f, 4.5f), new Vec3(22.6f, 1.6f, 5.4f) })
            {
                float c = LilithVoiceMix.Carry(Vec3.Distance(L.At(at), mouth));
                h.Check("a remark at " + at, c >= 0.6f && c <= 1f, c);
            }
            h.Check("nearer is louder", LilithVoiceMix.Carry(4f) > LilithVoiceMix.Carry(8f));
            // real voices, played the way the games play them (Sfx and At both end there): the derby's three, then the floor's and the pit's loudest
            bool silent = AudioSystem.Silent;
            var own = new GameObject("walls_audio");
            var a = AudioSystem.Ensure(own.transform);
            AudioSystem.Silent = false;
            try
            {
                Vec3 wheel = L.At(CasinoRoom.Wheel + new Vec3(0, 1, 0)), pit = L.At(CasinoRoom.Pit + new Vec3(0, 1, 0)), win = L.SlotPos(0) + new Vec3(0.5f, 1.6f, 0);
                foreach (var (ev, at, size, most) in new[]
                {
                    ("bell", bell, 0.8, 0.03f), ("click", DerbyTable.FlashPos(), 0.9, 0.03f), ("cash", L.At(new Vec3(CasinoRoom.TrackX1, 1.4f, CasinoRoom.TrackZ)), 1.0, 0.03f),
                    ("slot_bigwin", win, 1.0, 0.11f), ("slot_win", win, 1.0, 0.11f), ("slot_coins", win, 0.9, 0.11f), ("trombone", win, 0.45, 0.11f),
                    ("cs_roulette", wheel, 1.0, 0.11f), ("whistle", L.At(CasinoRoom.Wheel + new Vec3(2.5f, 2, 0)), 1.2, 0.11f), ("cash", wheel, 1.0, 0.11f),
                    ("dice", pit, 1.0, 0.03f), ("cash", pit, 0.9, 0.03f), ("clunk", pit, 0.8, 0.03f),
                })
                {
                    h.Gs.Sfx(ev, at, size);
                    AudioSource? v = null;
                    foreach (var q in a.GetComponentsInChildren<AudioSource>())
                        if (q.clip != null && System.Array.IndexOf(AudioSystem.Clips(ev), q.clip) >= 0 && Vector3.Distance(q.transform.position, at.ToUnity()) < 0.01f)
                            v = q;
                    string what = ev + " at " + (at - L.C);
                    h.Check(what + " plays", v != null);
                    if (v == null)
                        continue;
                    var low = v.GetComponent<AudioLowPassFilter>();
                    h.Check(what + " is quiet", v.volume <= size * most, v.volume);
                    h.Check(what + " is dull", low != null && low.enabled && low.cutoffFrequency < 800f);
                    v.Stop();   // (only so many of one sound play at once)
                    yield return Secs(0.3);
                    System.Threading.Thread.Sleep(40);   // (the same sound twice within 30 ms of the real clock is dropped, and a fast machine plays these 0.3 s in 10)
                }
            }
            finally
            {
                AudioSystem.Silent = silent;
                Object.Destroy(own);
            }
            h.Y.Respawn(h.Me, L.At(new Vec3(-4f, 1, 0f)));
            yield return Secs(4);
            h.Check("on the floor", h.C.InLoungeEar < 0.01f, h.C.InLoungeEar);
            h.Check("the bell from the floor", AudioSystem.Through(bell) > 0.99f && AudioSystem.Through(slot) > 0.99f);
            h.Check("the pool from the floor", AudioSystem.Through(pool) < 0.11f, AudioSystem.Through(pool));
            h.Check("elsewhere", AudioSystem.Through(new Vec3(3, 1, 3)) > 0.99f, AudioSystem.Through(new Vec3(3, 1, 3)));
        }
    }
}
