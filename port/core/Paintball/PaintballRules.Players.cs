using System;
using System.Numerics;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// The server shot (paintball.gd:858-897 _fire: rays, lag compensation, tracers) stays in Unity (PC PB-12); the
    /// player tick calls it through this.
    /// </summary>
    public interface IPbFire
    {
        void Fire(PbBody p, PbPlayer s, GunStats wd);
    }

    /// <summary>
    /// scripts/modes/paintball.gd part C (card P4-PB-04): per-player state. 654-788 _tick_players (buttons, ADS blend,
    /// input buffer, sprint / raise, slide and dive, speed mods, staged reload, fire, bloom, regen, the kiddie pool),
    /// 820-831 _heal, 1024-1077 _damage / _eliminate, 1248-1273 _take. The body goes in and out as PbBody (see
    /// PaintballTypes.cs); impulses, angular velocity, knock-downs and respawns are PbState.Log calls.
    /// Golden: port/golden/paintball_rules/players.json.
    /// </summary>
    public static partial class PaintballRules
    {
        /// <summary>
        /// paintball.gd:654-786 _tick_players. input(pid) = the tick's (b, m) for that player (absent: (0, zero)).
        /// </summary>
        public static void TickPlayers(PbState s, double dt, Func<int, (int B, Vector2 M)> input, GodotGlobalRandom g, IPbFire fire)
            => throw new NotImplementedException();

        /// <summary>paintball.gd:820-829 _heal.</summary>
        public static void Heal(PbState s, PbBody p, double amount, bool fx = true) => throw new NotImplementedException();

        /// <summary>paintball.gd:1024-1044 _damage (by null = no shooter).</summary>
        public static void Damage(PbState s, PbBody q, PbBody? by, double dmg, Vector3 dir, bool head, GunStats wd, GodotGlobalRandom g)
            => throw new NotImplementedException();

        /// <summary>paintball.gd:1047-1072 _eliminate (global randf_range for the push and the spin).</summary>
        public static void Eliminate(PbState s, PbBody q, int by, bool head, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>paintball.gd:1248-1273 _take: a jug or a weapon; false = nothing changed.</summary>
        public static bool Take(PbState s, PbBody p, string kind) => throw new NotImplementedException();
    }
}
