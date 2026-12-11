// The replay for golden/lunch_heroes (tools/port_export/lunch_heroes.gd): the exporter's fake mode, its bodies and its
// ops, copied rule for rule, so the C# hero module sees exactly what the GDScript one saw. A step's snapshot is built
// with the exporter's keys (_snap): kids, kid_hp, bodies, toys, log (the calls made on the mode), stats, flags, inputs, res.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    sealed class LwBody : ILunchBody
    {
        public LwHost M = null!;
        public int PeerId { get; set; }
        public int Eid { get; set; }
        public bool IsPlayer { get; set; }
        public bool IsToy { get; set; }
        public bool Valid => true;
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public float Mass { get; set; } = 60f;
        public Vector3 Facing { get; set; } = new Vector3(0, 0, -1);
        public double Knocked { get; set; }
        public bool Grabbing => false;
        public double SlapAnim { get; set; }
        public double? SpeedMod;
        public void SetSpeedMod(double speed) => SpeedMod = speed;
        public long ButtonMask { get; set; } = -1;

        public void ApplyImpulse(Vector3 impulse)
        {
            Velocity += impulse / Mass;
            M.Rec("impulse", M.Ref(this), LwHost.V(impulse));
        }

        public void Knock(double secs)
        {
            Knocked = Math.Max(Knocked, secs);
            M.Rec("knock", M.Ref(this), secs);
        }

        public int GrabEid => 0;
        public void ApplyForce(Vector3 force) => throw new NotSupportedException("the heroes push, they don't pull");
        public void SetKnocked(double secs) => Knocked = secs;
    }

    sealed class LwToy
    {
        public int T;
        public LwBody B = null!;
        public string Arm = "";
        public ILunchBody? Force;
        public double ForceT;
        public double Re = 1.0;
    }

    sealed class LwInput
    {
        public long? B;
        public Vector3? A;
        public Vector3? O;
    }

    /// <summary>tools/port_export/lunch_heroes.gd FakeMode.</summary>
    sealed class LwHost : ILunchHost
    {
        public double Clock { get; set; }
        public GdDict<int, double> KidHp { get; } = new GdDict<int, double>();
        public readonly GdDict<int, int> Teams = new GdDict<int, int>();
        public readonly GdDict<int, LwToy> Toys = new GdDict<int, LwToy>();
        public readonly HashSet<int> Naps = new HashSet<int>();
        public readonly HashSet<int> Carriers = new HashSet<int>();
        public readonly HashSet<int> Bots = new HashSet<int>();
        public int HitFlags { get; set; }
        public bool Autopilot => false;
        public readonly GdDict<int, LwInput> Inputs = new GdDict<int, LwInput>();
        public readonly GdDict<int, LwBody> ByPeer = new GdDict<int, LwBody>();
        public readonly List<LwBody> Bodies = new List<LwBody>();
        public List<object?> Log = new List<object?>();
        List<(double At, Action Fn, int Flags)> _laters = new List<(double, Action, int)>();
        public int Wrecks;
        /// <summary>Buildings: eid -> team (only TargetAtAim returns them).</summary>
        public readonly GdDict<int, int> Bldgs = new GdDict<int, int>();
        public Vector3? WalkieTo;

        public static List<object?> V(Vector3 x) => new List<object?> { (double)x.X, (double)x.Y, (double)x.Z };
        public void Rec(params object?[] e) => Log.Add(new List<object?>(e));
        public List<object?> Ref(ILunchBody? b)
        {
            if (b == null)
                return new List<object?>();
            return b.IsPlayer ? new List<object?> { "b", b.PeerId } : new List<object?> { "t", b.Eid };
        }

        int TeamOfBody(LwBody b) => b.IsPlayer ? Teams.Get(b.PeerId, -1) : (Toys.Has(b.Eid) ? Toys[b.Eid].T : Bldgs[b.Eid]);
        bool IsBldg(LwBody b) => !b.IsPlayer && Bldgs.Has(b.Eid);

        public int TeamOf(int pid, int dflt) => Teams.Get(pid, dflt);
        public IReadOnlyList<ILunchBody> Players() => Bodies.FindAll(b => b.IsPlayer);
        public ILunchBody? PlayerByPeer(int pid) => ByPeer.Get(pid, null!);
        public bool IsBot(int pid) => Bots.Contains(pid);
        public long InputButtons(int pid) => Inputs.TryGetValue(pid, out var i) ? (i.B ?? 0) : 0;
        public Vector3? InputAim(int pid) => Inputs.TryGetValue(pid, out var i) ? i.A : null;
        public Vector3? InputOrigin(int pid) => Inputs.TryGetValue(pid, out var i) ? i.O : null;
        public void SetInputAim(int pid, Vector3 aim)
        {
            var i = Inputs.Get(pid, null!) ?? new LwInput();
            i.A = aim;
            Inputs[pid] = i;
        }
        public bool Napping(int pid) => Naps.Contains(pid);
        public double? NapUntil(int pid) => null;
        public bool CarryingLunch(ILunchBody p) => Carriers.Contains(p.PeerId);
        public double CarryMul(ILunchBody p) => 0.63;
        public bool CanSee(int team, ILunchBody q) => true;
        public bool InTent(ILunchBody q) => false;
        public bool HasToy(int eid) => Toys.Has(eid);
        public IEnumerable<int> ToyIds() => Toys.Keys();
        public int ToyTeam(int eid) => Toys[eid].T;
        public ILunchBody? ToyBody(int eid) => Toys[eid].B;
        public string ToyArm(int eid) => Toys[eid].Arm;
        public void ForceToy(int eid, ILunchBody p, double until)
        {
            var o = Toys[eid];
            o.Force = p;
            o.ForceT = until;
            o.Re = 0.0;
        }

        static bool Near2(Vector3 a, Vector3 b, double r) => new Vector2(a.X - b.X, a.Z - b.Z).LengthSquared() < r * r;

        public List<ILunchBody> EnemiesIn(int t, Vector3 pos, Vector3 dir, double r, double deg)
        {
            Rec("enemies_in", t, V(pos), V(dir), r, deg);
            var o = new List<ILunchBody>();
            foreach (var b in Bodies)
                if (!IsBldg(b) && TeamOfBody(b) == 1 - t && !(b.IsPlayer && Napping(b.PeerId)) && Near2(b.Position, pos, r))
                    o.Add(b);
            return o;
        }

        public ILunchBody? FirstInLine(int t, Vector3 pos, Vector3 dir, double r, double w, bool withToys)
        {
            Rec("first_in_line", t, V(pos), V(dir), r, w, withToys);
            LwBody? best = null;
            double ba = r;
            foreach (var b in Bodies)
            {
                if (TeamOfBody(b) != 1 - t || (!b.IsPlayer && !withToys) || IsBldg(b))
                    continue;
                Vector3 rel = b.Position - pos;
                rel.Y = 0f;
                double along = rel.Dot(dir);
                double side = Math.Abs(rel.Dot(new Vector3(-dir.Z, 0, dir.X)));
                if (along > 0.0 && along < ba && side < w)
                {
                    ba = along;
                    best = b;
                }
            }
            return best;
        }

        public ILunchBody? TargetAtAim(int t, Vector3 pos, Vector3 fa, double rng, double deg)
        {
            Rec("target_at_aim", t, V(pos), V(fa), rng, deg);
            LwBody? best = null;
            double bd = rng;
            foreach (var b in Bodies)
            {
                if (TeamOfBody(b) != 1 - t)
                    continue;
                double d = new Vector2(b.Position.X - pos.X, b.Position.Z - pos.Z).LengthGd();
                if (d <= bd)
                {
                    bd = d;
                    best = b;
                }
            }
            return best;
        }

        public void HitKid(ILunchBody e, double dmg, int t, int by)
        {
            Rec("hit_kid", Ref(e), dmg, t, by, HitFlags);
            KidHp[e.PeerId] = Math.Max(0.0, KidHp.Get(e.PeerId, 0.0) - dmg);
        }
        public void HitToy(int eid, double dmg, int t, int by, Vector3 from, bool kb) => Rec("hit_toy", eid, dmg, t, by, V(from), kb, HitFlags);
        public void HitBuilding(ILunchBody tgt, double dmg, int t, int by) => Rec("hit_building", Ref(tgt), dmg, t, by, HitFlags);
        public void HitBuildings(int t, Vector3 pos, Vector3 dir, double r, double deg, double dmg, int most, int by) =>
            Rec("hit_buildings", t, V(pos), V(dir), r, deg, dmg, most, by, HitFlags);

        public void Later(double secs, Action fn)
        {
            Rec("later", secs, HitFlags);
            _laters.Add((Clock + secs, fn, HitFlags));
        }

        public void RunLaters(double upto)
        {
            var keep = new List<(double, Action, int)>();
            var due = new List<(double At, Action Fn, int Flags)>();
            foreach (var l in _laters)
                if (l.At <= upto)
                    due.Add(l);
                else
                    keep.Add(l);
            _laters = keep;
            foreach (var l in due)
            {
                HitFlags = l.Flags;
                l.Fn();
                HitFlags = 0;
            }
        }

        public void Fx(string kind, Vector3 pos, double size) => Rec("fx", kind, V(pos), size);
        public void ShotFx(Vector3 a, Vector3 b, double dur, string kind) => Rec("shot_fx", V(a), V(b), dur, kind);
        public void ZoneFx(Vector3 pos, double r, double secs, string kind) => Rec("zone_fx", V(pos), r, secs, kind);
        public void LineFx(Vector3 a, Vector3 b, double w, double secs, string kind) => Rec("line_fx", V(a), V(b), w, secs, kind);
        public void Sfx(string ev, Vector3 pos, double size, double pitch, int team, int pid) => Rec("sfx", ev, V(pos), size, pitch, team, pid);
        public void StunToy(int eid, double secs) => Rec("stun_toy", eid, secs);
        public void FloatKid(ILunchBody q, double secs, int t, int pid) => Rec("float_kid", Ref(q), secs, t, pid);
        public void Fort(int t, Vector3 spot, double secs, int pid) => Rec("fort", t, V(spot), secs, pid);
        public void Turret(int t, Vector3 spot, double dmg, int pid, int most) => Rec("turret", t, V(spot), dmg, pid, most);
        public void Rally(int t, Vector3 pos, double r, double add, double secs) => Rec("rally", t, V(pos), r, add, secs);
        public void Golem(int t, Vector3 pos, double hp, double secs, int pid) => Rec("golem", t, V(pos), hp, secs, pid);

        public void AddZone(LunchZone z)
        {
            var o = new Dictionary<string, object?>
            {
                ["pos"] = V(z.Pos), ["r"] = z.R, ["t"] = z.T, ["until"] = z.Until, ["dps"] = z.Dps, ["by"] = z.By, ["kind"] = z.Kind,
            };
            if (z.Slow != null) o["slow"] = z.Slow.Value;
            if (z.Ground != null) o["ground"] = z.Ground.Value;
            if (z.Toss != null) o["toss"] = z.Toss.Value;
            if (z.AllyHaste != null) o["ally_haste"] = z.AllyHaste.Value;
            Rec("add_zone", o);
        }

        public void HealToys(int t, Vector3 pos, double r, double amt) => Rec("heal_toys", t, V(pos), r, amt);

        public int ToysNear(int t, Vector3 pos, double r)
        {
            int n = 0;
            foreach (var b in Bodies)
                if (!b.IsPlayer && Toys.Has(b.Eid) && Toys[b.Eid].T == t && Near2(b.Position, pos, r))
                    n++;
            Rec("toys_near", t, V(pos), r, n);
            return n;
        }

        public int WrecksNear(Vector3 pos, double r)
        {
            Rec("wrecks_near", V(pos), r, Wrecks);
            return Wrecks;
        }

        public void Respawn(ILunchBody p, Vector3 at)
        {
            p.Position = at;
            Rec("respawn", Ref(p), V(at));
        }

        public void PetHeel(int pid) => Rec("pet_heel", pid);
        public string PetFetch(int pid, ILunchBody? tg, Vector3 spot, double dmg) { Rec("pet_fetch", pid, Ref(tg), V(spot), dmg); return ""; }
        public string PetTreat(int pid, double heal, double bite) { Rec("pet_treat", pid, heal, bite); return ""; }
        public string PetRaise(int pid, int n, Vector3 pos) { Rec("pet_raise", pid, n, V(pos)); return ""; }
        public string PetUlt(int pid, double secs, int dogs, ILunchBody? tg) { Rec("pet_ult", pid, secs, dogs, Ref(tg)); return ""; }
        public IReadOnlyList<long> PetCard(int pid) { Rec("pet_card", pid); return new long[] { 40, 0 }; }
        public void OnCast(int pid, int slot) => Rec("on_cast", pid, slot);
        public void ChannelDone(ILunchBody p, LunchChan c) => Rec("channel_done", Ref(p), c.Kind);

        public void Pay(LunchWallet s, double cost)
        {
            s.Wallet -= cost;
            Rec("pay", cost);
        }

        public Vector3? WalkieTarget(int t, ILunchBody p)
        {
            Rec("walkie_target", t, Ref(p));
            return WalkieTo;
        }
    }

    /// <summary>One golden scenario: the world, the ops, a snapshot after each.</summary>
    static class LunchScenario
    {
        static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        public static List<object?> Run(GoldenItem item)
        {
            var host = new LwHost();
            var rng = new GodotGlobalRandom(0);
            rng.Seed(item.In.Long("seed"));
            var h = new LunchHeroes(host, rng);
            foreach (var s in item.In.List("spec"))
            {
                var b = new LwBody { M = host, Position = new Vector3((float)s[3].GetDouble(), 0.9f, (float)s[4].GetDouble()) };
                if (s[0].GetString() == "bldg")
                {
                    b.Eid = s[1].GetInt32();
                    host.Bldgs[b.Eid] = s[2].GetInt32();
                }
                else if (s[0].GetString() == "kid")
                {
                    b.IsPlayer = true;
                    b.PeerId = s[1].GetInt32();
                    host.Teams[b.PeerId] = s[2].GetInt32();
                    host.ByPeer[b.PeerId] = b;
                }
                else
                {
                    b.IsToy = true;
                    b.Eid = s[1].GetInt32();
                    b.Mass = 20f;
                    host.Toys[b.Eid] = new LwToy { T = s[2].GetInt32(), B = b, Arm = s.GetArrayLength() > 5 ? s[5].GetString()! : "" };
                }
                host.Bodies.Add(b);
            }
            var steps = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = Op(host, h, op);
                var snap = Snap(host, h);
                snap["res"] = res;
                steps.Add(snap);
            }
            return steps;
        }

        static LwBody P(LwHost m, JsonElement e) => m.ByPeer[e.GetInt32()];

        static object? Op(LwHost m, LunchHeroes h, JsonElement op)
        {
            switch (op[0].GetString())
            {
                case "clock":
                    m.Clock = op[1].GetDouble();
                    break;
                case "hero":
                    h.SetHero(op[1].GetInt32(), op[2].GetInt32());
                    break;
                case "xp":
                    h.GiveXp(op[1].GetInt32(), op[2].GetDouble());
                    break;
                case "rank":
                    return h.RankUp(op[1].GetInt32(), op[2].GetInt32());
                case "learn":
                    h.BotLearn(op[1].GetInt32());
                    break;
                case "input":
                {
                    var inp = new LwInput { B = op[2].GetInt64() };
                    if (op[3].ValueKind != JsonValueKind.Null) inp.A = Vec(op[3]);
                    if (op[4].ValueKind != JsonValueKind.Null) inp.O = Vec(op[4]);
                    m.Inputs[op[1].GetInt32()] = inp;
                    break;
                }
                case "tick":
                    m.Clock += op[1].GetDouble();
                    h.Tick(op[1].GetDouble());
                    m.RunLaters(m.Clock);
                    break;
                case "later":
                    m.Clock += op[1].GetDouble();
                    m.RunLaters(m.Clock);
                    break;
                case "attack":
                    h.Attack(P(m, op[1]), op[2].ValueKind != JsonValueKind.Null ? P(m, op[2]) : null);
                    break;
                case "release":
                    h.Release(P(m, op[1]));
                    break;
                case "cast":
                    return h.Cast(P(m, op[1]), op[2].GetInt32(), op[3].ValueKind == JsonValueKind.Null ? (Vector3?)null : Vec(op[3]),
                        op[4].ValueKind != JsonValueKind.Null ? P(m, op[4]) : null);
                case "mitigate":
                    return h.Mitigate(op[1].GetInt32(), op[2].GetDouble(), op[3].GetInt32());
                case "heal":
                    h.Heal(op[1].GetInt32(), op[2].GetDouble());
                    break;
                case "hp":
                    m.KidHp[op[1].GetInt32()] = op[2].GetDouble();
                    break;
                case "slow":
                    h.Slow(op[1].GetInt32(), op[2].GetDouble(), op[3].GetDouble());
                    break;
                case "haste":
                    h.Haste(op[1].GetInt32(), op[2].GetDouble(), op[3].GetDouble());
                    break;
                case "shield":
                    h.Shield(op[1].GetInt32(), op[2].GetDouble(), op[3].GetDouble());
                    break;
                case "hot":
                    h.HealOver(op[1].GetInt32(), op[2].GetDouble(), op[3].GetDouble(), op[4].GetBoolean());
                    break;
                case "query":
                {
                    int pid = op[1].GetInt32();
                    var p = m.ByPeer[pid];
                    return new Dictionary<string, object?>
                    {
                        ["max_hp"] = h.MaxHp(pid), ["max_energy"] = h.MaxEnergy(pid), ["attack_dmg"] = h.AttackDmg(pid), ["attack_range"] = h.AttackRange(pid),
                        ["ability_mul"] = h.AbilityMul(pid), ["sugar"] = h.Sugar(pid), ["cd_mul"] = h.CdMul(pid), ["speed"] = h.Speed(pid), ["timed_out"] = h.TimedOut(pid),
                        ["taunter"] = m.Ref(h.Taunter(pid)), ["sneaking"] = h.Sneaking(pid), ["nonap"] = h.Nonap(pid), ["points"] = h.Points(pid), ["catchup"] = h.Catchup(pid),
                        ["xp_pct"] = h.XpPct(pid), ["can_rank"] = new List<object?> { h.CanRank(pid, 0), h.CanRank(pid, 1), h.CanRank(pid, 2), h.CanRank(pid, 3) },
                        ["aim"] = LwHost.V(h.AimOf(p)), ["flat_aim"] = LwHost.V(h.FlatAim(p)), ["spot8"] = LwHost.V(h.GroundSpot(p, 8.0)),
                    };
                }
                case "kid_at_aim":
                    return m.Ref(h.KidAtAim(P(m, op[1]), op[2].GetInt32(), op[3].GetDouble(), op[4].GetDouble(), op[5].GetBoolean()));
                case "buff":
                    h.Kid(op[1].GetInt32()).Buffs[op[2].GetString()!] = op[3].GetDouble();
                    break;
                case "set":
                    Set(h.Kid(op[1].GetInt32()), op[2].GetString()!, op[3]);
                    break;
                case "knocked":
                    P(m, op[1]).Knocked = op[2].GetDouble();
                    break;
                case "move":
                    P(m, op[1]).Position = Vec(op[2]);
                    break;
                case "vel":
                    P(m, op[1]).Velocity = Vec(op[2]);
                    break;
                case "nap":
                    m.Naps.Add(op[1].GetInt32());
                    break;
                case "bot_cast":
                {
                    ILunchBody? foe = null;
                    if (op[2].ValueKind != JsonValueKind.Null)
                        foe = op[2].GetInt32() > -1000 ? P(m, op[2]) : m.Toys[-op[2].GetInt32() - 1000].B;
                    h.BotCast(P(m, op[1]), foe, new LunchBotBrain { Sieging = op[3].GetBoolean() });
                    break;
                }
                case "bot_items":
                    h.BotItems(P(m, op[1]), op[2].ValueKind != JsonValueKind.Null ? P(m, op[2]) : null,
                        new LunchBotBrain { Do = op[3].GetString()!, Healing = op[4].GetBoolean() });
                    break;
                case "buy":
                {
                    var s = new LunchWallet { Wallet = op[2].GetDouble(), Pid = op[1].GetInt32() };
                    string why = LunchItems.Buy(h, op[1].GetInt32(), s, op[3].GetString()!);
                    return new List<object?> { why, s.Wallet };
                }
                case "sell":
                {
                    var s = new LunchWallet { Wallet = op[2].GetDouble(), Pid = op[1].GetInt32() };
                    bool ok = LunchItems.Sell(h, op[1].GetInt32(), s, op[3].GetInt32());
                    return new List<object?> { ok, s.Wallet };
                }
                case "use":
                    return LunchItems.Use(h, P(m, op[1]), op[2].GetInt32());
                case "walkie_to":
                    m.WalkieTo = op[1].ValueKind != JsonValueKind.Null ? Vec(op[1]) : (Vector3?)null;
                    break;
                case "channel":
                    h.Channel(op[1].GetInt32(), op[2].GetString()!, op[3].GetDouble());
                    break;
                case "carry":
                    m.Carriers.Add(op[1].GetInt32());
                    break;
                case "wrecks":
                    m.Wrecks = op[1].GetInt32();
                    break;
                case "bot":
                    m.Bots.Add(op[1].GetInt32());
                    break;
                default:
                    throw new InvalidOperationException("unknown op " + op[0].GetString());
            }
            return null;
        }

        /// <summary>The exporter's "set" op: a kid field by its GDScript name.</summary>
        static void Set(LunchKid d, string key, JsonElement v)
        {
            switch (key)
            {
                case "en": d.En = v.GetDouble(); break;
                case "tape_t": d.TapeT = v.GetDouble(); break;
                case "brace_t": d.BraceT = v.GetDouble(); break;
                case "timeout_t": d.TimeoutT = v.GetDouble(); break;
                case "sour_t": d.SourT = v.GetDouble(); break;
                case "taunt_t": d.TauntT = v.GetDouble(); break;
                case "taunt_by": d.TauntBy = v.GetInt32(); break;
                case "next": d.Next = v.GetDouble(); break;
                case "next_t": d.NextT = v.GetDouble(); break;
                case "next_kb": d.NextKb = v.GetBoolean(); break;
                case "sneak_t": d.SneakT = v.GetDouble(); break;
                case "pop_t": d.PopT = v.GetDouble(); break;
                case "hots": d.Hots.Clear(); break;
                default: throw new InvalidOperationException("set: unknown kid field " + key);
            }
        }

        static Dictionary<string, object?> Snap(LwHost m, LunchHeroes h)
        {
            var kids = new Dictionary<string, object?>();
            foreach (var kv in h.K)
                kids[kv.Key.ToString()] = Kid(m, kv.Value);
            var bodies = new List<object?>();
            foreach (var b in m.Bodies)
            {
                var mods = new Dictionary<string, object?>();
                if (b.SpeedMod != null)
                    mods["speed"] = b.SpeedMod.Value;
                bodies.Add(new Dictionary<string, object?>
                {
                    ["ref"] = m.Ref(b), ["pos"] = LwHost.V(b.Position), ["vel"] = LwHost.V(b.Velocity), ["facing"] = LwHost.V(b.Facing),
                    ["knocked"] = b.Knocked, ["slap_anim"] = b.SlapAnim, ["mods"] = mods, ["button_mask"] = b.ButtonMask,
                });
            }
            var hp = new Dictionary<string, object?>();
            foreach (var kv in m.KidHp)
                hp[kv.Key.ToString()] = kv.Value;
            var toys = new Dictionary<string, object?>();
            foreach (var kv in m.Toys)
                toys[kv.Key.ToString()] = new Dictionary<string, object?> { ["force"] = m.Ref(kv.Value.Force), ["force_t"] = kv.Value.ForceT, ["re"] = kv.Value.Re };
            var st = new Dictionary<string, object?> { ["casts"] = h.Stats.Casts, ["learned"] = h.Stats.Learned, ["attacks"] = h.Stats.Attacks };
            if (h.Stats.Releases != null) st["releases"] = h.Stats.Releases.Value;
            if (h.Stats.WindSum != null) st["wind_sum"] = h.Stats.WindSum.Value;
            if (h.Stats.Taunts != null) st["taunts"] = h.Stats.Taunts.Value;
            var inputs = new Dictionary<string, object?>();
            foreach (var kv in m.Inputs)
            {
                var o = new Dictionary<string, object?>();
                if (kv.Value.B != null) o["b"] = kv.Value.B.Value;
                if (kv.Value.A != null) o["a"] = LwHost.V(kv.Value.A.Value);
                if (kv.Value.O != null) o["o"] = LwHost.V(kv.Value.O.Value);
                inputs[kv.Key.ToString()] = o;
            }
            var snap = new Dictionary<string, object?>
            {
                ["kids"] = kids, ["kid_hp"] = hp, ["bodies"] = bodies, ["toys"] = toys, ["log"] = m.Log, ["stats"] = st, ["flags"] = m.HitFlags, ["inputs"] = inputs,
            };
            m.Log = new List<object?>();
            return snap;
        }

        static Dictionary<string, object?> Kid(LwHost m, LunchKid d)
        {
            var items = new List<object?>();
            foreach (var sl in d.Items)
                items.Add(sl == null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["k"] = sl.K, ["n"] = sl.N, ["cd"] = sl.Cd });
            var hots = new List<object?>();
            foreach (var x in d.Hots)
                hots.Add(new List<object?> { x.Rate, x.Until, x.StopOnHit });
            var hitby = new Dictionary<string, object?>();
            foreach (var kv in d.Hitby)
                hitby[kv.Key.ToString()] = kv.Value;
            var chan = new Dictionary<string, object?>();
            if (d.Chan != null)
            {
                chan["kind"] = d.Chan.Kind;
                chan["start"] = d.Chan.Start;
                chan["at"] = d.Chan.At;
                chan["secs"] = d.Chan.Secs;
                if (d.Chan.To != null) chan["to"] = LwHost.V(d.Chan.To.Value);
                if (d.Chan.Tk != null) chan["tk"] = d.Chan.Tk.Value;
            }
            var buffs = new Dictionary<string, object?>();
            foreach (var kv in d.Buffs)
                buffs[kv.Key] = kv.Value;
            var o = new Dictionary<string, object?>
            {
                ["hero"] = d.Hero, ["lv"] = d.Lv, ["xp"] = d.Xp, ["en"] = d.En, ["ranks"] = (int[])d.Ranks.Clone(), ["ready"] = (double[])d.Ready.Clone(), ["items"] = items,
                ["pb"] = d.Pb, ["atk"] = d.Atk, ["shield"] = d.Shield, ["shield_t"] = d.ShieldT, ["tape_t"] = d.TapeT, ["slow"] = d.Slow, ["slow_t"] = d.SlowT,
                ["haste"] = d.Haste, ["haste_t"] = d.HasteT, ["hots"] = hots, ["nonap_t"] = d.NonapT, ["next"] = d.Next, ["next_t"] = d.NextT,
                ["next_kb"] = d.NextKb, ["sneak_t"] = d.SneakT, ["float_t"] = d.FloatT, ["brace_t"] = d.BraceT, ["kills"] = d.Kills, ["deaths"] = d.Deaths,
                ["assists"] = d.Assists, ["streak"] = d.Streak, ["hitby"] = hitby, ["rec_t"] = d.RecT, ["bb_t"] = d.BbT, ["chan"] = chan, ["buffs"] = buffs,
                ["wind_t"] = d.WindT, ["shots"] = d.Shots, ["sour_t"] = d.SourT, ["taunt_t"] = d.TauntT, ["taunt_by"] = d.TauntBy, ["timeout_t"] = d.TimeoutT,
                ["pop_t"] = d.PopT,
            };
            if (d.HasWindTgt) o["wind_tgt"] = m.Ref(d.WindTgt);
            if (d.HasPressT) o["press_t"] = d.PressT;
            if (d.HasSkip) o["skip"] = d.Skip;
            if (d.HasLastTgt) o["last_tgt"] = m.Ref(d.LastTgt);
            if (d.HasLastTgt) o["last_t"] = d.LastT;
            return o;
        }
    }
}
