using System.Collections;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game.Audio;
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
            h.Y.Respawn(h.Me, L.At(new Vec3(-4f, 1, 0f)));
            yield return Secs(4);
            h.Check("on the floor", h.C.InLoungeEar < 0.01f, h.C.InLoungeEar);
            h.Check("the bell from the floor", AudioSystem.Through(bell) > 0.99f && AudioSystem.Through(slot) > 0.99f);
            h.Check("the pool from the floor", AudioSystem.Through(pool) < 0.11f, AudioSystem.Through(pool));
            h.Check("elsewhere", AudioSystem.Through(new Vec3(3, 1, 3)) > 0.99f, AudioSystem.Through(new Vec3(3, 1, 3)));
        }
    }
}
