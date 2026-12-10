using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group A4 (port/PHASE4.md P4-SEN-06): wind-ups landing, a giant's area attack, flings and knocks, the city
    /// taking damage (hits, crushes, flattening), the kaiju taking damage, hit effects.</summary>
    public static partial class SentaiRules
    {
        public static void Land(SentaiState s, int id, string what)
        {
            if (!s.K.Has(id))
                return;
            throw new NotImplementedException("P4-SEN-06");
        }

        public static void Area(SentaiState s, int pid, Vector3 pos, Vector3 fwd, double r, double half, double dmg, double knockR,
            int most = 3, int bdmg = 2) => throw new NotImplementedException("P4-SEN-06");

        public static Vector3 ClampCity(Vector3 p, double margin) => throw new NotImplementedException("P4-SEN-06");

        public static bool Front(Vector3 from, Vector3 f, Vector3 at, double minDot) => throw new NotImplementedException("P4-SEN-06");

        public static void Knock(SentaiState s, SentaiBody? p, Vector3 dir, double speed, double t) => throw new NotImplementedException("P4-SEN-06");

        /// <summary>_invuln(pid): a hero rolling, teching or just back up from a fling can't be flung.</summary>
        public static bool Invuln(SentaiState s, int pid)
            => s.HR.TryGetValue(pid, out var h) && (h.Inv > 0.0 || h.RollT > 0.0);

        public static void Fling(SentaiState s, SentaiBody? p, Vector3 dir, double speed, int by, double strength)
            => throw new NotImplementedException("P4-SEN-06");

        public static List<int> SmallHeroes(SentaiState s) => throw new NotImplementedException("P4-SEN-06");

        public static void HitBuilding(SentaiState s, int i, int dmg, int by) => throw new NotImplementedException("P4-SEN-06");

        public static bool CrushBuilding(SentaiState s, int i, int by) => throw new NotImplementedException("P4-SEN-06");

        public static void Flatten(SentaiState s, int i, int by) => throw new NotImplementedException("P4-SEN-06");

        public static void DamageKaiju(SentaiState s, int pid, double dmg, int by) => throw new NotImplementedException("P4-SEN-06");

        public static void Hit(SentaiState s, Vector3 at, double strength, string kind, int by, int victim, Rgba c)
            => throw new NotImplementedException("P4-SEN-06");
    }
}
