using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>court.gd: MAPLE COURT as Godot had it, for the golden data recorded on it (the CPU driver, the race rules). The
    /// game's "court" is the speedway now (TrackData.Speedway.cs).</summary>
    sealed class MapleCourtTrack : KartTrack
    {
        public static readonly Vector2 CreekZ = V(30.0, 38.0), RingC = V(8, -108), Trampoline = V(113, 8), RampX = V(84, 92);
        public const double RingR = 16.0, HedgeX = 95.5;

        protected override void Define()
        {
            Id = "court";
            Title = "SMUCKODOME SPEEDWAY";   // (its name now: the recordings' MAPLE COURT is read as this, Harness/Renamed.cs)
            Blurb = "Maple Court: round the cul-de-sac, over the Hendersons' hedge. Shortcut through the backyard.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -30), V(0, -62) };
            Ring(Wp, RingC, RingR, 250.0, 220.0, 190.0, 160.0, 130.0, 100.0, 70.0, 40.0, 10.0);
            Wp.AddRange(new[] { V(44, -100), V(70, -100), V(110, -100), V(128, -88), V(132, -60),
                V(132, -30), V(132, 0), V(132, 26), V(132, 46), V(120, 60), V(82, 62),
                V(40, 62), V(10, 58), V(0, 42), V(0, 20) });
            Cps = new List<int> { 0, 2, 7, 13, 16, 23, 25 };
            BoxRows = new List<BoxRow> { R(0, 1, 0.75), R(12, 13, 0.6), R(16, 17, 0.5), R(22, 23, 0.55) };
            Shortcuts = new List<KartShortcut> { Sc("backyard", 6.0, 17, 23, 1.0, 0.35, 3,
                V(132, -6), V(122, 2), V(104, 14), V(96, 22), V(96, 46), V(88, 56), V(80, 62)) };
            RowCands = new List<RowCand> { C(0, 1, 0.75, 0), C(12, 13, 0.6, 0), C(16, 17, 0.5, 0), C(22, 23, 0.55, 0), C(17, 18, 0.55, 1), C(19, 20, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(1, 0.55, -1.0), P(13, 0.2, 1.0), P(17, 0.4, -1.0), P(18, 0.6, 1.0), P(22, 0.3, -1.0), P(23, 0.7, 1.0) };
            FallY = -1.6;
        }

        /// <summary>court.gd:42-44: the hedge jump (ramp, lip, hedge) and Dad's van's path across Elm St.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
            => new List<(Vector2, Vector2)> { (V(RampX.X, -100), V(HedgeX + 1.0, -100)), (V(2, -44), V(15, -44)) };

        static bool InCreek(Vector2 p) => p.Y > CreekZ.X && p.Y < CreekZ.Y;
        public override bool IsWater(Vector2 p) => InCreek(p);
        public override bool NoGrass(Vector2 p) => InCreek(p);
    }

    static class GoldenTracks
    {
        /// <summary>The track the golden data was recorded on: the old Maple Court, Back Alley, Pinecone Park, Frostbite Pass, Gizmo Works and Sunny Boardwalk, else the game's own.</summary>
        public static KartTrack Make(string id)
        {
            KartTrack? t = id switch { "court" => new MapleCourtTrack(), "alley" => new BackAlleyTrack(), "park" => new PineconeParkTrack(), "snow" => new OldFrostbiteTrack(),
                "factory" => new OldGizmoTrack(), "beach" => new OldBoardwalkTrack(), _ => null };
            t?.Setup();
            return t ?? KartTracks.Make(id)!;
        }

        /// <summary>Is there a copy of the old one?</summary>
        public static bool Has(string id) => Array.IndexOf(new[] { "court", "alley", "park", "snow", "factory", "beach" }, id) >= 0;

        /// <summary>A text with the reworked tracks' titles as they were when the golden data was recorded.</summary>
        public static string OldTitles(string s)
        {
            foreach (var id in new[] { "court", "alley", "park" })
                s = s.Replace(KartRace.TitleOf(id), Make(id).Title);
            return s;
        }
    }
}
