using System;
using System.Numerics;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>The problems whose bodies move in Unity (dog, leaf blower, robo-mower: PC PB-13/14).</summary>
    public interface IPbProblemHooks
    {
        void SpawnDog();
        void TickDog(double dt);
        void TickBlower(double dt);
        void SpawnMower();
        void TickMower(double dt);
    }

    /// <summary>
    /// scripts/modes/paintball.gd problems (card P4-PB-06): 1338-1360 _begin_problem, 1363-1388 _stop_problems,
    /// 1391-1404 _tick_problem, 1408-1440 _tick_sprinklers, 1698-1744 _tick_storm, 1747-1779 _bolt_spot,
    /// 1782-1821 _tick_supply. Entities are PbState.Entities (players and props, insertion order); spawns and
    /// despawns go to PbState.Log ("spawn", kind, pos, eid) / ("despawn", eid) and take eids from PbState.NextEid.
    /// Golden: port/golden/paintball_rules/problems.json.
    /// </summary>
    public static class PaintballProblems
    {
        /// <summary>paintball.gd:1338-1360 _begin_problem.</summary>
        public static void BeginProblem(PbState s, string pr, IPbProblemHooks h) => throw new NotImplementedException();

        /// <summary>paintball.gd:1363-1388 _stop_problems.</summary>
        public static void StopProblems(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:1391-1404 _tick_problem.</summary>
        public static void TickProblem(PbState s, string pr, double dt, GodotGlobalRandom g, IPbProblemHooks h)
            => throw new NotImplementedException();

        /// <summary>paintball.gd:1408-1440 _tick_sprinklers.</summary>
        public static void TickSprinklers(PbState s, double dt) => throw new NotImplementedException();

        /// <summary>paintball.gd:1698-1744 _tick_storm.</summary>
        public static void TickStorm(PbState s, double dt, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>paintball.gd:1747-1779 _bolt_spot: (spot, aimed pid) or null.</summary>
        public static (Vector3 At, int Aimed)? BoltSpot(PbState s, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>paintball.gd:1782-1821 _tick_supply.</summary>
        public static void TickSupply(PbState s, double dt, GodotGlobalRandom g) => throw new NotImplementedException();
    }
}
