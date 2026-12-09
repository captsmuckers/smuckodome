// Card 100: games/lawn_chairs/game.gd pure parts, part A (the ring, spawns, helpers) -> port/core/Modes/LawnChairs/ChairRules.cs,
// against golden/lawn_chairs (tools/port_export/lawn_chairs.gd runs the real functions).
using NUnit.Framework;
using SmuckoDome.Core.Modes.LawnChairs;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.LawnChairs
{
    public class ChairRulesATests
    {
        [Test]
        public void Consts() => Golden.Run("lawn_chairs", "consts", item => new
        {
            yard = ChairRules.Yard, music_first = ModeJson.V2(ChairRules.MusicFirst), music_next = ModeJson.V2(ChairRules.MusicNext),
            music_r3 = ModeJson.V2(ChairRules.MusicR3), music_after_fake = ModeJson.V2(ChairRules.MusicAfterFake), hush = ChairRules.Hush,
            fake_len = ModeJson.V2(ChairRules.FakeLen), sit_window = ChairRules.SitWindow, reveal = ChairRules.Reveal,
            ot_reveal = ChairRules.OtReveal, ot_music = ModeJson.V2(ChairRules.OtMusic), sit_r = ChairRules.SitR,
            unseat_dist = ChairRules.UnseatDist, fake_p = ChairRules.FakeP, fake_max = ChairRules.FakeMax,
            dog_delay = ModeJson.V2(ChairRules.DogDelay), refill_max = ChairRules.RefillMax, lob_late = ChairRules.LobLate,
            points_to_win = ChairRules.PointsToWin, small_below = ChairRules.SmallBelow, doghouse = ModeJson.V3(ChairRules.Doghouse),
            dog_home = ModeJson.V3(ChairRules.DogHome), seat_local = ModeJson.V3(ChairRules.SeatLocal),
        });

        [Test]
        public void Ring() => Golden.Run("lawn_chairs", "ring", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "n":
                {
                    int n = i.Int("n");
                    v = new object[] { ChairRules.OutPerStop(n), ChairRules.WantedFor(n, false), ChairRules.WantedFor(n, true), ChairRules.RingRadius(n) };
                    break;
                }
                case "spawn":
                {
                    var r = new LcRoster();
                    for (int j = 1; j <= i.Int("n"); j++)
                        r.Everyone.Add(j);
                    var s = new LcState { RoundN = i.Int("round") };
                    v = ModeJson.V3(ChairRules.RoundSpawn(s, r, i.Int("i")));
                    break;
                }
                default:
                {
                    var a = ModeJson.Vec(i.Get("a"));
                    v = new object[] { ChairRules.Flat(a, ModeJson.Vec(i.Get("b"))), ChairRules.Outside(a) };
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);
    }
}
