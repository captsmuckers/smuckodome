using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// A body the heroes touch (P4-LW-01): a kid (player.gd RigidBody3D, <c>has_meta("is_player")</c>), a toy
    /// (<c>has_meta("toy")</c>, keyed by its entity id) or a building (neither). The Unity mode wraps PlayerBody /
    /// its toy and building objects; the Core tests use a plain class.
    /// </summary>
    public interface ILunchBody
    {
        int PeerId { get; }
        int Eid { get; }
        bool IsPlayer { get; }
        bool IsToy { get; }
        /// <summary><c>is_instance_valid</c>: false once freed.</summary>
        bool Valid { get; }
        Vector3 Position { get; set; }
        Vector3 Velocity { get; set; }
        float Mass { get; }
        Vector3 Facing { get; set; }
        double Knocked { get; }
        /// <summary><c>grab_target != null</c>.</summary>
        bool Grabbing { get; }
        double SlapAnim { get; set; }
        /// <summary><c>p.mods = {"speed": x}</c>.</summary>
        void SetSpeedMod(double speed);
        long ButtonMask { get; set; }
        void ApplyImpulse(Vector3 impulse);
        void Knock(double secs);
        /// <summary>The entity this kid holds (grab_target's eid), 0 = nothing (toys and buildings: 0).</summary>
        int GrabEid { get; }
        /// <summary><c>apply_central_force</c>.</summary>
        void ApplyForce(Vector3 force);
        /// <summary><c>p.knocked = secs</c> (MOM'S PICK-UP wakes a kid: 0).</summary>
        void SetKnocked(double secs);
    }

    /// <summary>A zone the heroes drop (<c>m.add_zone({...})</c>): the optional keys are null when absent.</summary>
    public sealed class LunchZone
    {
        public Vector3 Pos;
        public double R;
        public int T;
        public double Until;
        public double Dps;
        public int By;
        public double? Slow;
        public string Kind = "";
        public bool? Ground;
        public bool? Toss;
        public double? AllyHaste;
        /// <summary>The mode's next damage tick (add_zone sets it).</summary>
        public double Next;
    }

    /// <summary>
    /// The Lunch Wars mode as lunch_heroes.gd / lunch_items.gd see it (every <c>m.*</c> they call). Team lookups take
    /// the default the GDScript passes to <c>m.teams.get(pid, dflt)</c>.
    /// </summary>
    public interface ILunchHost
    {
        double Clock { get; }
        GdDict<int, double> KidHp { get; }
        int TeamOf(int pid, int dflt);
        IReadOnlyList<ILunchBody> Players();
        ILunchBody? PlayerByPeer(int pid);
        bool IsBot(int pid);
        bool Autopilot { get; }
        // game.inputs[pid]: "b" (buttons), "a" (aim), "o" (aim origin)
        long InputButtons(int pid);
        Vector3? InputAim(int pid);
        Vector3? InputOrigin(int pid);
        /// <summary>A bot's aim: <c>inp = game.inputs.get(pid, {}); inp["a"] = aim; game.inputs[pid] = inp</c>.</summary>
        void SetInputAim(int pid, Vector3 aim);
        int HitFlags { get; set; }
        bool Napping(int pid);
        /// <summary><c>m.nap_until.get(pid)</c>, null = not in it.</summary>
        double? NapUntil(int pid);
        bool CarryingLunch(ILunchBody p);
        double CarryMul(ILunchBody p);
        bool CanSee(int team, ILunchBody q);
        bool InTent(ILunchBody q);
        // m.toys
        bool HasToy(int eid);
        IEnumerable<int> ToyIds();
        int ToyTeam(int eid);
        ILunchBody? ToyBody(int eid);
        string ToyArm(int eid);
        /// <summary>NYAH NYAH! on a toy: <c>o.force = p; o.force_t = until; o.re = 0.0</c>.</summary>
        void ForceToy(int eid, ILunchBody p, double until);
        // the world
        void Fx(string kind, Vector3 pos, double size);
        void Sfx(string ev, Vector3 pos, double size, double pitch, int team, int pid);
        void ShotFx(Vector3 from, Vector3 to, double dur, string kind);
        void ZoneFx(Vector3 pos, double r, double secs, string kind);
        void LineFx(Vector3 a, Vector3 b, double w, double secs, string kind);
        void Later(double secs, Action fn);
        List<ILunchBody> EnemiesIn(int t, Vector3 pos, Vector3 dir, double r, double deg);
        ILunchBody? FirstInLine(int t, Vector3 pos, Vector3 dir, double r, double w, bool withToys);
        ILunchBody? TargetAtAim(int t, Vector3 pos, Vector3 fa, double rng, double deg);
        void HitKid(ILunchBody e, double dmg, int t, int by);
        void HitToy(int eid, double dmg, int t, int by, Vector3 from, bool kb);
        void HitBuilding(ILunchBody tgt, double dmg, int t, int by);
        void HitBuildings(int t, Vector3 pos, Vector3 dir, double r, double deg, double dmg, int most, int by);
        void StunToy(int eid, double secs);
        void FloatKid(ILunchBody q, double secs, int t, int pid);
        void Fort(int t, Vector3 spot, double secs, int pid);
        void Turret(int t, Vector3 spot, double dmg, int pid, int most);
        void Rally(int t, Vector3 pos, double r, double add, double secs);
        void Golem(int t, Vector3 pos, double hp, double secs, int pid);
        void AddZone(LunchZone z);
        void HealToys(int t, Vector3 pos, double r, double amt);
        int ToysNear(int t, Vector3 pos, double r);
        int WrecksNear(Vector3 pos, double r);
        void Respawn(ILunchBody p, Vector3 at);
        // WOOF WES's pets
        void PetHeel(int pid);
        string PetFetch(int pid, ILunchBody? tg, Vector3 spot, double dmg);
        string PetTreat(int pid, double heal, double bite);
        string PetRaise(int pid, int n, Vector3 pos);
        string PetUlt(int pid, double secs, int dogs, ILunchBody? tg);
        IReadOnlyList<long> PetCard(int pid);
        void OnCast(int pid, int slot);
        void ChannelDone(ILunchBody p, LunchChan c);
        /// <summary><c>m.pay(s, cost)</c>: the wallet goes down (the mode also counts it as spent).</summary>
        void Pay(LunchWallet s, double cost);
        /// <summary>WALKIE-TALKIE: where to go (null = nowhere).</summary>
        Vector3? WalkieTarget(int t, ILunchBody p);
    }

    /// <summary>The mode's per-kid slot dict as the shop sees it: <c>s.wallet</c>, <c>s.pid</c> (LunchSlot is one).</summary>
    public class LunchWallet
    {
        public int Pid;
        public double Wallet;
    }

    /// <summary>A heal over time: lunch_heroes.gd heal_over <c>[per second, until, stops on a kid's hit]</c>.</summary>
    public sealed class LunchHot
    {
        public double Rate;
        public double Until;
        public bool StopOnHit;
    }

    /// <summary>A channel (d.chan, WALKIE-TALKIE / recall): kind, start, at, secs, + the data (to) and the tick count (tk, once set).</summary>
    public sealed class LunchChan
    {
        public string Kind = "";
        public double Start;
        public double At;
        public double Secs;
        public Vector3? To;
        public long? Tk;
    }

    /// <summary>
    /// A kid's hero state (lunch_heroes.gd kid(): the Dictionary, field for field). The keys the GDScript only adds
    /// later (wind_tgt, press_t, skip, last_tgt, last_t) are tracked with Has* flags.
    /// </summary>
    public sealed class LunchKid
    {
        public int Hero = -1;
        public int Lv = 1;
        public double Xp;
        public double En = LunchHeroes.ENERGY;
        public int[] Ranks = new int[4];
        public double[] Ready = new double[4];
        public List<ItemSlot?> Items = new List<ItemSlot?> { null, null, null, null, null, null };
        public long Pb;
        public double Atk;
        public double Shield;
        public double ShieldT;
        public double TapeT;
        public double Slow = 1.0;
        public double SlowT;
        public double Haste;
        public double HasteT;
        public List<LunchHot> Hots = new List<LunchHot>();
        public double NonapT;
        public double Next;
        public double NextT;
        public bool NextKb;
        public double SneakT;
        public double FloatT;
        public double BraceT;
        public int Kills;
        public int Deaths;
        public int Assists;
        public int Streak;
        public GdDict<int, double> Hitby = new GdDict<int, double>();
        public double RecT = -1.0;
        public double BbT;
        public LunchChan? Chan;
        public GdDict<string, double> Buffs = new GdDict<string, double>();
        public double WindT;
        public int Shots;
        public double SourT;
        public double TauntT;
        public int TauntBy;
        public double TimeoutT;
        public double PopT;
        // added later by the GDScript
        public bool HasWindTgt;
        public ILunchBody? WindTgt;
        public bool HasPressT;
        public double PressT;
        public bool HasSkip;
        public long Skip;
        public bool HasLastTgt;
        public ILunchBody? LastTgt;
        public double LastT;
    }

    /// <summary>lunch_heroes.gd <c>stats</c>: casts / learned / attacks, and the keys added later (null = absent).</summary>
    public sealed class LunchHeroStats
    {
        public long Casts;
        public long Learned;
        public long Attacks;
        public long? Releases;
        public double? WindSum;
        public long? Taunts;
    }

    /// <summary>One ability of a hero (HEROES[i].q / e / r / f). Ar 0 / HasAr false = no "ar" key.</summary>
    public sealed record LunchAbility
    {
        public string Name { get; init; } = "";
        public double? Ar { get; init; }
        public string Icon { get; init; } = "";
        public string Aim { get; init; } = "";
        public double R { get; init; }
        public double[] Cd { get; init; } = Array.Empty<double>();
        public long En { get; init; }
        public double[] Pow { get; init; } = Array.Empty<double>();
        public string Tip { get; init; } = "";
    }

    /// <summary>A hero (lunch_heroes.gd HEROES). The optional keys (passive, shot, bldg) are null when absent.</summary>
    public sealed record LunchHero
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Role { get; init; } = "";
        public string? Passive { get; init; }
        public Rgba C { get; init; }
        public double Hp { get; init; }
        public double Hpl { get; init; }
        public double Dmg { get; init; }
        public double Dmgl { get; init; }
        public double Rng { get; init; }
        public double Acd { get; init; }
        public double Spd { get; init; }
        public double Reg { get; init; }
        public bool Ranged { get; init; }
        public string? Shot { get; init; }
        public double? Bldg { get; init; }
        public string Sig { get; init; } = "";
        public string[] Learn { get; init; } = Array.Empty<string>();
        public string[] Order { get; init; } = Array.Empty<string>();
        public LunchAbility Q { get; init; } = new LunchAbility();
        public LunchAbility E { get; init; } = new LunchAbility();
        public LunchAbility R { get; init; } = new LunchAbility();
        public LunchAbility F { get; init; } = new LunchAbility();

        /// <summary><c>h[SLOTS[slot]]</c>.</summary>
        public LunchAbility Ab(int slot) => slot switch { 0 => Q, 1 => E, 2 => R, _ => F };
    }
}
