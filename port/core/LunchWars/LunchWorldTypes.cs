using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>_spawn_toy's extra: a send, an expiry, overrides (hp, dmg), SUGAR RUSH, the MEGA WAVE scale, past the cap.</summary>
    public sealed class LunchToyExtra
    {
        public bool Sent;
        public double? Until;
        public double? Hp;
        public double? Dmg;
        public bool Sugar;
        public double? Mul;
        /// <summary>"force": spawned past SUPPLY_MAX (summons).</summary>
        public bool Force;
    }

    /// <summary>
    /// A toy (lunch_wars.gd toys[eid]): its body, team, look, unit, HP, lane walk, attack timers, target, owner, and the
    /// keys added later (dmg, sugar, rally / rally_t, camp, pet: null / false when absent). StunUntil / GluedUntil are
    /// the body's "stun" / "glued" metas (read by the steering, LW-30).
    /// </summary>
    public sealed class LunchToy
    {
        public ILunchBody B = null!;
        public int T;
        public int Look;
        public LunchUnit U = null!;
        public double Hp;
        public double Max;
        public int Lane;
        public double Dmul;
        public int Wp;
        public List<Vector3> Pts = new List<Vector3>();
        public double Cd;
        public ILunchBody? Tgt;
        public double Re;
        public int Owner;
        public double Stuck;
        public double Hop;
        public bool Sent;
        public double Until;
        public ILunchBody? Force;
        public double ForceT;
        public double? Dmg;
        public bool Sugar;
        public double? Rally;
        public double? RallyT;
        public int? Camp;
        public bool Pet;
        public double? StunUntil;
        public double? GluedUntil;
        /// <summary>GOOD BOY!'s faster bites (pets): the extra attack speed and until when.</summary>
        public double? Frenzy;
        public double? FrenzyT;
        /// <summary>Camp monsters: where they live and how long they stay angry.</summary>
        public Vector3? Home;
        public double? AngryT;
    }

    /// <summary>A tower (towers[t][i]): {eid, kind, lane, hp, max, cd, tgt, tgt2, ramp, force, force_t}.</summary>
    public sealed class LunchTower
    {
        public int Eid;
        public string Kind = "";
        public int Lane;
        public double Hp;
        public double Max;
        public double Cd;
        public ILunchBody? Tgt;
        public ILunchBody? Tgt2;
        public int Ramp;
        public ILunchBody? Force;
        public double ForceT;
    }

    /// <summary>A clubhouse wall piece (pieces[t][i]): {pos, size, eid, hp, max, on, door}.</summary>
    public sealed class LunchPiece
    {
        public Vector3 Pos;
        public Vector3 Size;
        public int Eid;
        public double Hp;
        public double Max;
        public bool On;
        public bool Door;
    }

    /// <summary>A broken toy WOOF WES can raise for 8 s: {pos, u, look, t}.</summary>
    public sealed record LunchWreck(Vector3 Pos, LunchUnit U, int Look, double T);
}
