using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.SprinklerJump
{
    /// <summary>One row of ROUNDS_CFG (game.gd:75-79): the arm layout ("low", "low2" = two low arms, "lowhigh", or the
    /// lab-only "high"), start speed, speed-up step and cap (rad/s), reversals, the banner name.</summary>
    public sealed record SjCfg
    {
        public string Arms { get; init; } = "low";
        public double W0 { get; init; }
        public double Step { get; init; }
        public double Cap { get; init; }
        public bool Rev { get; init; }
        public string Name { get; init; } = "";
    }

    /// <summary>A player body as the rules see it (game.players_by_peer[pid]): position (Godot space), the name on
    /// the body (filler bots), the eliminated flag the rules set, and the slap cooldown the bots read.</summary>
    public sealed class SjBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public bool Eliminated;
        public double SlapCd;
    }

    /// <summary>Who is in the round: everyone() (round_mode, peer ids in order), the bodies (players_by_peer, in
    /// insertion order: players() iterates them) and the roster names (Net.players[pid].name).</summary>
    public sealed class SjRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, SjBody> Bodies = new GdDict<int, SjBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>One body against the arms' sweep in one tick (game.gd:491-511, the inner part of _hits_tick):
    /// Hit = soaked (by the high arm when High; the scan stops there); Cleared / Ducked = clean crossings of a low /
    /// high arm before that (or all of them when not hit).</summary>
    public readonly struct SjHit
    {
        public readonly bool Hit;
        public readonly bool High;
        public readonly int Cleared;
        public readonly int Ducked;

        public SjHit(bool hit, bool high, int cleared, int ducked)
        {
            Hit = hit;
            High = high;
            Cleared = cleared;
            Ducked = ducked;
        }
    }

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum SjCallKind
    {
        /// <summary>respawn(p, Pos) (to the porch).</summary>
        Respawn,
        /// <summary>end_round(Winners).</summary>
        End,
        /// <summary>the arm hit Pid: p.apply_central_impulse(Pos * p.mass), p.knock(3.0), a splash at the body.</summary>
        Knock,
    }

    /// <summary>One engine call (see <see cref="SjCallKind"/>).</summary>
    public sealed record SjCall(SjCallKind Kind, int Pid, Vector3 Pos, List<int>? Winners);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class SjEvents
    {
        public List<SjCall> Calls = new List<SjCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The mode's server state (game.gd:84-120, the vars the rules use; labs and entities left out).</summary>
    public sealed class SjState
    {
        public SjCfg Cfg = new SjCfg();
        public double Ang;
        public double PrevAng;
        public double Omega;
        public double TargetW;
        public double SpinDir = 1.0;
        public double Clock;
        public int Events;
        public double NextT = SprinklerJumpRules.Step;
        public int OtFirst = -1;
        public bool Warned;
        public string NextKind = "faster";
        public double SprayT;
        /// <summary>out: pid -&gt; true (soaked this round), in the order they went out.</summary>
        public GdDict<int, bool> Out = new GdDict<int, bool>();
        /// <summary>_pending: pid -&gt; seconds until sent to the porch.</summary>
        public GdDict<int, double> Pending = new GdDict<int, double>();
        public List<int> HitThisTick = new List<int>();
        /// <summary>last_shove: victim pid -&gt; (shover pid, clock).</summary>
        public GdDict<int, (int Shover, double Clock)> LastShove = new GdDict<int, (int Shover, double Clock)>();
        public GdDict<int, double> Cleared = new GdDict<int, double>();
        public GdDict<int, double> ShovesIn = new GdDict<int, double>();
        public GdDict<int, long> FirstOut = new GdDict<int, long>();
        public int HitsTotal;
        public int Ducked;
        public double TickDt = 1.0 / 60.0;
        public double Travel;
        public double BuzzT;
        public List<double> StartClear = new List<double>();
        public int OtRounds;
    }
}
