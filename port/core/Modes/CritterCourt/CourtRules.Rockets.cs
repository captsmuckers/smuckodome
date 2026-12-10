using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A3 (P4-CC-04): the hit side: rockets in flight (people first, then the world ray through
    /// <see cref="ICcWorld.Ray"/>), touching a body (catch or boom), catches, blasts, the splash shove, turning a human
    /// into an animal and the animal roulette.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1058-1127 _tick_rockets.</summary>
        public static void TickRockets(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1143-1156 _hit_body: a rocket's body touched a player: maybe a catch, otherwise it goes off on
        /// them.</summary>
        public static void HitBody(CcCtx c, CcRocket r, CcBody p, Vector3 at) => throw new NotImplementedException();

        /// <summary>game.gd:1159-1172 _catch.</summary>
        public static void Catch(CcCtx c, CcRocket r, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1176-1209 explode: transform whoever is in the inner blast (enemy rockets only), shove everyone
        /// in the splash and the cover props. direct = the body the rocket hit (distance 0).</summary>
        public static void Explode(CcCtx c, CcRocket r, Vector3 at, CcBody? direct) => throw new NotImplementedException();

        /// <summary>game.gd:1212-1239 _shove_splash.</summary>
        public static void ShoveSplash(CcCtx c, CcBody p, CcPlayer st, Vector3 at, double d, double k, bool own, bool mate, int by)
            => throw new NotImplementedException();

        /// <summary>game.gd:1245-1268 _turn: a human becomes an animal. Returns the animal index.</summary>
        public static int Turn(CcCtx c, CcBody p, int by, string why) => throw new NotImplementedException();

        /// <summary>game.gd:1272-1292 _roll: random but not mean (never the same animal twice in a row, never 3 of a kind
        /// on one team).</summary>
        public static int Roll(CcCtx c, CcBody p) => throw new NotImplementedException();

        /// <summary>game.gd:1296-1300 _animal_pool.</summary>
        public static List<int> AnimalPool() => throw new NotImplementedException();

        /// <summary>game.gd:1303-1304 _stats_of.</summary>
        public static CcAnimalStats StatsOf(CcPlayer st) => throw new NotImplementedException();
    }
}
