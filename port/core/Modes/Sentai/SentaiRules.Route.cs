using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B8 (port/PHASE4.md P4-SEN-15): bots finding their way round the blocks (route, corners, clear
    /// lines, the slab test, steering), the nearest building / small hero, and the key-chip prompt (prompt_for).</summary>
    public static partial class SentaiRules
    {
        public static Vector3 Route(SentaiState s, int pid, Vector3 from, Vector3 goal) => throw new NotImplementedException("P4-SEN-15");

        public static List<Vector3> Corners(Vector3 at) => throw new NotImplementedException("P4-SEN-15");

        public static bool ClearLine(SentaiState s, Vector3 a, Vector3 b) => throw new NotImplementedException("P4-SEN-15");

        public static bool SegBox(Vector2 a, Vector2 b, Vector2 h) => throw new NotImplementedException("P4-SEN-15");

        public static Vector2 Steer(SentaiState s, Vector3 from, Vector2 m) => throw new NotImplementedException("P4-SEN-15");

        public static int NearestBuilding(SentaiState s, Vector3 at) => throw new NotImplementedException("P4-SEN-15");

        public static SentaiBody? NearestSmallHero(SentaiState s, Vector3 at) => throw new NotImplementedException("P4-SEN-15");

        public static string PromptFor(SentaiStateMsg? cl, int me) => throw new NotImplementedException("P4-SEN-15");
    }
}
