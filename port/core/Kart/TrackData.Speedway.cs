using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>SMUCKODOME SPEEDWAY, the 2026-12-21 rework of court.gd (no longer Maple Court): a proper race circuit, and only
    /// that (the owner: no hazards, no event, no shortcut, nothing to drive through). The first track people play: 12 m wide
    /// and readable, its character all in its corners. The grandstand straight, a fast first bend, the S, the hairpin, the tight
    /// bit, the sweepers, the chicane and home. +Z is south. Metres.</summary>
    public sealed class CourtTrack : KitTrack
    {
        /// <summary>Where the scenery has room, for the view: what, and its floor (XZ). "gravel" may touch the kerb, the rest stands
        /// 3 m or more off the road's edge. The pit lane is only for looks.</summary>
        public static readonly (string What, Rect2 At)[] ScenerySpots =
        {
            ("grandstand", Rc(V(-32, -84), V(18, 116))), ("pit lane", Rc(V(10, -72), V(7, 88))), ("pit building", Rc(V(18, -68), V(13, 80))),
            ("big screen", Rc(V(-20, -138), V(20, 5))), ("hairpin stand", Rc(V(166, -154), V(16, 52))), ("north stand", Rc(V(104, -174), V(42, 14))),
            ("sweeper stand", Rc(V(146, -14), V(14, 48))), ("infield paddock", Rc(V(36, -30), V(30, 60))),
            ("gravel", Rc(V(16, -148), V(26, 8))), ("gravel", Rc(V(134, 0), V(9, 30))), ("gravel", Rc(V(120, 50), V(14, 10))), ("gravel", Rc(V(38, 77), V(18, 9))),
            ("tyre wall", Rc(V(162.5, -142), V(1.5, 28))), ("tyre wall", Rc(V(66, -60), V(1.5, 28))), ("tyre wall", Rc(V(-10, 60), V(1.5, 12))),
        };
        /// <summary>The marshals' posts: a hut and a flag, on the outside of the bends.</summary>
        public static readonly Vector2[] MarshalPosts = { V(-6, -108), V(71, -108), V(160, -148), V(78, -92), V(136, -8), V(78, 64), V(-12, 52) };

        protected override void Define()
        {
            Id = "court";
            Title = "SMUCKODOME SPEEDWAY";
            Blurb = "Smuckodome Speedway: a proper race circuit. Flat out past the grandstand, late on the brakes for the hairpin.";
            W = 12.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -46), V(0, -92), V(8, -114), V(26, -130), V(47, -132),
                V(63, -120), V(80, -121), V(96, -137), V(116, -145), V(136, -145),
                V(148, -140), V(153, -128), V(148, -116), V(136, -111), V(114, -108), V(98, -99),
                V(90, -84), V(90, -68), V(77, -55), V(77, -37), V(90, -22), V(111, -14),
                V(126, 4), V(127, 27), V(114, 46), V(91, 54), V(65, 54), V(51, 68),
                V(31, 69), V(11, 64), V(0, 48) };
            Cps = new List<int> { 0, 3, 7, 11, 16, 20, 24, 28 };
            Pads = new List<KartPad> { PadAt(1, 0.4), PadS(73), PadAt(22, 0.5), PadAt(31, 0.15), PadS(682), JumpS(41) };
            BoxRows = new List<BoxRow> { R(0, 1, 0.65), R(8, 9, 0.6), R(17, 18, 0.5), R(26, 27, 0.4) };
            RowCands = new List<RowCand> { C(0, 1, 0.65, 0), C(8, 9, 0.6, 0), C(17, 18, 0.5, 0), C(26, 27, 0.4, 0), C(5, 6, 0.4, 0),
                C(14, 15, 0.4, 0), C(24, 25, 0.6, 0), C(29, 30, 0.4, 0) };
            CurbProps = new List<CurbProp> { P(2, 0.5, -1.0), P(7, 0.5, 1.0), P(14, 0.8, 1.0), P(19, 0.5, -1.0), P(23, 0.5, 1.0), P(28, 0.5, -1.0) };
            Doors = new List<KartDoor> { new KartDoor { Name = "pit lane", Pts = new List<Vector2> { V(13, -52), V(13, -70), V(8, -84), V(1.5, -96) } } };
            foreach (var (_, at) in ScenerySpots)
                NoScenery.Add(at);
        }
    }
}
