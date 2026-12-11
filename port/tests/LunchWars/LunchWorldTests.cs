// scripts/modes/lunch_wars.gd, the world rules (clubhouse and lunch, combat, toy targeting, economy, towers, zones,
// kids, aim) -> port/core/LunchWars/LunchRules.Club / .Combat / .Toys / .Economy / .Towers / .Zones / .Kids / .Aim.cs
// (P4-LW-12..19), against golden/lunch_world (tools/port_export/lunch_world.gd: the real functions cut into one flat
// script, the real heroes behind them, a recording fake game). The fake engine here copies the exporter's rule for
// rule; WHost is what the heroes see as the mode (LW-26 makes LunchRules that itself).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchWorldTests
    {
        internal static List<object?> V(Vector3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };

        internal abstract class WBody : ILunchBody
        {
            public WEngine G = null!;
            public bool Freed;
            public abstract int PeerId { get; }
            public int Eid { get; set; }
            public abstract bool IsPlayer { get; }
            public bool IsToy { get; set; }
            public bool Valid => !Freed;
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public float Mass { get; set; } = 20f;
            public Vector3 Facing { get; set; } = new Vector3(0, 0, -1);
            public double Knocked { get; set; }
            public bool Grabbing => GrabEid != 0;
            public double SlapAnim { get; set; }
            public double? SpeedMod;
            public void SetSpeedMod(double speed) => SpeedMod = speed;
            public long ButtonMask { get; set; } = -1;
            public abstract List<object?> Ref { get; }
            public void ApplyImpulse(Vector3 impulse)
            {
                Velocity += impulse / Mass;
                G.Rec("impulse", Ref, V(impulse));
            }
            public void ApplyForce(Vector3 force) => G.Rec("force", Ref, V(force));
            public void Knock(double secs)
            {
                Knocked = Math.Max(Knocked, secs);
                G.Rec("knock", Ref, secs);
            }
            public void SetKnocked(double secs) => Knocked = secs;
            public virtual int GrabEid => 0;
        }

        internal sealed class WKid : WBody
        {
            public int Pid;
            public int Team = -1;
            public string Pname = "";
            public WEnt? Grab;
            public override int PeerId => Pid;
            public override bool IsPlayer => true;
            public override List<object?> Ref => new List<object?> { "b", Pid };
            public override int GrabEid => Grab != null && Grab.Valid ? Grab.Eid : 0;
        }

        internal sealed class WEnt : WBody
        {
            public int GrabbersN;
            /// <summary>The basis' yaw (Basis(UP, yaw)): set by lunch_steer's "face" op.</summary>
            public float Yaw;
            public override int PeerId => 0;
            public override bool IsPlayer => false;
            public override List<object?> Ref => new List<object?> { "e", Eid };
        }

        internal sealed class WInput
        {
            public long? B;
            public Vector3? A;
            public Vector2? M;
            public Vector2? R;
        }

        /// <summary>tools/port_export/lunch_world.gd FakeNet + Game + the flat script's recorded shims.</summary>
        internal sealed class WEngine : ILunchEngine
        {
            public readonly GdDict<int, string> NetPlayers = new GdDict<int, string>();
            public readonly GdDict<int, WKid> ByPeer = new GdDict<int, WKid>();
            public readonly GdDict<int, WEnt> Entities = new GdDict<int, WEnt>();
            public readonly GdDict<int, WInput> Inputs = new GdDict<int, WInput>();
            readonly List<WBody> _pending = new List<WBody>();
            public int NextEid = 100;
            public List<object?> Log = new List<object?>();

            public void Rec(params object?[] e) => Log.Add(new List<object?>(e));

            public void Flush()
            {
                foreach (var x in _pending)
                    x.Freed = true;
                _pending.Clear();
            }

            public int NetPlayerCount => NetPlayers.Count;
            public bool NetHas(int pid) => NetPlayers.Has(pid);
            public readonly HashSet<int> NetBots = new HashSet<int>();
            public LunchRules R = null!;
            public bool IsBot(int pid) => NetBots.Contains(pid);
            public string Lab => "";
            public bool LwFull => false;
            public int Me = 1;
            public int MyId => Me;
            public bool BotsOn() => true;
            public string BasePnameOf(int pid)
            {
                if (NetPlayers.Has(pid))
                    return NetPlayers[pid];
                var b = ByPeer.Get(pid, null!);
                return b != null && b.Valid && b.Pname != "" ? b.Pname : "someone";
            }
            public ILunchBody? PlayerByPeer(int pid) => ByPeer.Get(pid, null!);
            public int BodyTeam(int pid) => ByPeer.TryGetValue(pid, out var b) ? b.Team : -1;
            public IReadOnlyList<ILunchBody> Players() => ByPeer.Values().Where(b => b.Valid).Cast<ILunchBody>().ToList();
            public ILunchBody? Entity(int eid) => Entities.Get(eid, null!);
            public Vector3? EntityPos(int eid) => Entities.TryGetValue(eid, out var e) ? e.Position : (Vector3?)null;
            public void EraseInput(int pid) => Inputs.Remove(pid);
            public void Fx(string kind, Vector3 pos, double size) => Rec("fx", kind, V(pos), size);
            public void Announce(string text, bool big) => Rec("announce", text, big);

            WEnt Ent(Vector3 pos, float mass)
            {
                NextEid += 1;
                var e = new WEnt { G = this, Eid = NextEid, Position = pos, Mass = mass };
                Entities[e.Eid] = e;
                return e;
            }

            public int Spawn(string kind, Vector3 pos, GdDict<string, object?> data)
            {
                if (kind == "player")
                {
                    NextEid += 1;
                    var k = new WKid { G = this, Pid = Convert.ToInt32(data["peer"]), Eid = NextEid, Team = Convert.ToInt32(data["team"]), Pname = (string)data["name"]!,
                        Position = pos, Mass = 60f };
                    ByPeer[k.Pid] = k;
                    Rec("spawn_kid", k.Pid, V(pos), k.Pname, k.Team, NextEid);
                    return k.Eid;
                }
                var e = Ent(pos, (float)Convert.ToDouble(data.Get("mass", 20.0)));
                Rec("spawn", kind, V(pos), data.Get("name", "") as string ?? "", e.Eid);
                return e.Eid;
            }

            public int SpawnPiece(int t, int i, Vector3 pos, Vector3 size, bool door)
            {
                var e = Ent(pos, 15f);
                Rec("spawn_piece", t, i, V(pos), V(size), door, e.Eid);
                return e.Eid;
            }

            public int SpawnLunch(int t, Vector3 pos)
            {
                var e = Ent(pos, 20f);
                Rec("spawn_lunch", t, V(pos), e.Eid);
                return e.Eid;
            }

            public int SpawnTower(int t, int i, string kind, Vector3 pos)
            {
                var e = Ent(pos, 80f);
                Rec("spawn_tower", t, i, kind, V(pos), e.Eid);
                return e.Eid;
            }

            public int SpawnToy(int t, int look, LunchUnit u, Vector3 pos, LunchToyExtra extra, int owner)
            {
                var e = Ent(pos, u.Mass);
                e.IsToy = true;
                var ex = new Dictionary<string, object?>();
                if (extra.Sent) ex["sent"] = true;
                if (extra.Until != null) ex["until"] = extra.Until.Value;
                if (extra.Hp != null) ex["hp"] = extra.Hp.Value;
                if (extra.Dmg != null) ex["dmg"] = extra.Dmg.Value;
                if (extra.Sugar) ex["sugar"] = true;
                if (extra.Mul != null) ex["mul"] = extra.Mul.Value;
                if (extra.Force) ex["force"] = true;
                Rec("spawn_toy", t, look, u.Name, V(pos), ex, owner, e.Eid);
                return e.Eid;
            }

            public int SpawnFortPanel(int t, Vector3 pos, double yaw)
            {
                var e = Ent(pos, 40f);
                Rec("spawn_fort", t, V(pos), e.Eid);
                Rec("fort_yaw", e.Eid, yaw);
                return e.Eid;
            }

            /// <summary>Like game.gd: gone from the tables at once (unknown ids: nothing), freed at the end of the op.</summary>
            public void Despawn(int eid)
            {
                if (Entities.TryGetValue(eid, out var e))
                {
                    Rec("despawn", eid);
                    _pending.Add(e);
                    Entities.Remove(eid);
                    return;
                }
                foreach (var pid in ByPeer.Keys())
                {
                    if (ByPeer[pid].Eid == eid)
                    {
                        Rec("despawn", eid);
                        _pending.Add(ByPeer[pid]);
                        ByPeer.Remove(pid);
                        return;
                    }
                }
            }

            public void SetState(int eid, int state) => Rec("state", eid, state);
            public void Loosen(int eid) => Rec("loosen", eid);
            public int Grabbers(int eid) => Entities.TryGetValue(eid, out var e) ? e.GrabbersN : 0;
            public void Release(ILunchBody p)
            {
                ((WKid)p).Grab = null;
                Rec("release", p.PeerId);
            }
            public void Respawn(ILunchBody p, Vector3 at)
            {
                p.Position = at;
                p.Velocity = Vector3.Zero;
                Rec("respawn", p.PeerId, V(at));
            }
            public void ResetProp(int eid, Vector3 pos)
            {
                var e = Entities[eid];
                e.Position = pos;
                e.Velocity = Vector3.Zero;
                Rec("reset_prop", eid, V(pos));
            }
            public void Flash(int pid, string mode, string bid, string text) => Rec("flash", pid, mode, bid, text);
            public void ShopLocal() => throw new NotSupportedException();
            public void ShopRpc(int pid) => throw new NotSupportedException();
            public void Sfx(string ev, Vector3 at, double size, double pitch, int team, int byPid) => Rec("sfx", ev, V(at), size, pitch, team, byPid);
            public void TeamCue(int t, string ev, double vol) => Rec("team_cue", t, ev, vol);
            public void CueTo(int pid, string ev, double vol) => Rec("cue_to", pid, ev, vol);
            public void CoinFx(int pid, Vector3 at, long amount, bool lastHit) => Rec("coin", pid, V(at), amount, lastHit);
            public void ShotFx(Vector3 from, Vector3 to, double dur, string kind) => Rec("shot_fx", V(from), V(to), dur, kind);
            public void ZoneFx(Vector3 pos, double r, double dur, string kind) => Rec("zone_fx", V(pos), r, dur, kind);
            public void LineFx(Vector3 from, Vector3 to, double width, double dur, string kind) => Rec("line_fx", V(from), V(to), width, dur, kind);
            public void HitFx(int kind, int id, Vector3 at, long amount, int flags, int byPid, int victim) => Rec("hit_fx", kind, id, V(at), amount, flags, byPid, victim);
            public void Feed(string kind, string an, int ah, string bn, int bh, int team) => Rec("feed", kind, an, ah, bn, bh, team);
            public void Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim) =>
                Rec("callout", word, an, ah, bn, bh, team, killer, victim);
            public void OnCast(int pid, int slot) => Rec("on_cast", pid, slot);

            // ---- bots and pings (lunch_bots.gd's FakeButtons and recorded ping shims)
            public long InputButtons(int pid) => Inputs.TryGetValue(pid, out var i) ? i.B ?? 0 : 0;
            public Vector3? InputAim(int pid) => Inputs.TryGetValue(pid, out var i) ? i.A : null;
            public Vector3? InputOrigin(int pid) => null;
            public void SetInputAim(int pid, Vector3 aim)
            {
                var i = Inputs.Get(pid, null!) ?? new WInput();
                i.A = aim;
                Inputs[pid] = i;
            }
            public void SetInputs(int pid, Vector2 m, Vector2 r, Vector3 a, long b) => Inputs[pid] = new WInput { M = m, R = r, A = a, B = b };
            public Vector3 ButtonPos(string key)
            {
                if (!key.StartsWith("m|send.", StringComparison.Ordinal))
                    return GdVec.Inf;
                var p = key.Split('|')[1].Split('.');
                int t = int.Parse(p[1]), lane = int.Parse(p[2]), i = int.Parse(p[3]);
                var c = LunchRules.CHEST[lane];
                return LunchRules.At(t, new Vector2((float)(c.X - 1.2 + 0.4 * i), (float)(c.Y - 1.0)), 1.0);
            }
            public Vector3 ButtonSpot(string key, double back)
            {
                var at = ButtonPos(key);
                if (!at.IsFinite())
                    return GdVec.Inf;
                var p = at + GdVec.Forward * (float)back;
                return new Vector3(p.X, 0.95f, p.Z);
            }
            public string ButtonPress(int pid, string tid, string bid)
            {
                string r = "";
                if (!R.ButtonEnabled(pid, bid))
                {
                    R.ButtonRefused(pid, bid, "disabled");
                    r = "disabled";
                }
                else
                    R.OnButton(pid, bid);
                Rec("press", pid, tid, bid, r);
                return r;
            }
            public void ShowPingLocal(int kind, Vector3 at, int byPid) => Rec("show_ping", kind, V(at), byPid);
            public void PingRpc(int to, int kind, Vector3 at, int byPid) => Rec("c_ping", to, kind, V(at), byPid);

            // ---- the toys' steering: Basis(UP, yaw).z is (sinf, 0, cosf); the yaw rate lands in a float32 vector
            public Vector3 EntityForward(int eid)
            {
                float a = Entities[eid].Yaw;
                return -new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
            }
            public void SetYawRate(int eid, double rate) => Rec("spin", eid, (double)(float)rate);

            public int SpawnCampToy(int ci, LunchUnit u, Vector3 pos)
            {
                var e = Ent(pos, u.Mass);
                e.IsToy = true;
                Rec("spawn_camp", ci, u.Name, V(pos), e.Eid);
                return e.Eid;
            }
        }

        /// <summary>The heroes' mode: the rules and the engine (no pets: WOOF WES isn't in these sessions).</summary>
        internal sealed class WHost : ILunchHost
        {
            public LunchRules R = null!;
            public WEngine G = null!;

            public double Clock => R.Clock;
            public GdDict<int, double> KidHp => R.KidHp;
            public int TeamOf(int pid, int dflt) => R.Teams.Get(pid, dflt);
            public IReadOnlyList<ILunchBody> Players() => G.Players();
            public ILunchBody? PlayerByPeer(int pid) => G.PlayerByPeer(pid);
            public bool IsBot(int pid) => G.IsBot(pid);
            public bool Autopilot => R.Autopilot;
            public long InputButtons(int pid) => G.Inputs.TryGetValue(pid, out var i) ? i.B ?? 0 : 0;
            public Vector3? InputAim(int pid) => G.Inputs.TryGetValue(pid, out var i) ? i.A : null;
            public Vector3? InputOrigin(int pid) => null;
            public void SetInputAim(int pid, Vector3 aim)
            {
                var i = G.Inputs.Get(pid, null!) ?? new WInput();
                i.A = aim;
                G.Inputs[pid] = i;
            }
            public int HitFlags { get => R.HitFlags; set => R.HitFlags = value; }
            public bool Napping(int pid) => R.Napping(pid);
            public double? NapUntil(int pid) => R.NapUntil.TryGetValue(pid, out var v) ? v : (double?)null;
            public bool CarryingLunch(ILunchBody p) => R.CarryingLunch(p);
            public double CarryMul(ILunchBody p) => R.CarryMul(p);
            public bool CanSee(int team, ILunchBody q) => R.CanSee(team, q);
            public bool InTent(ILunchBody q) => R.InTent(q);
            public bool HasToy(int eid) => R.Toys.Has(eid);
            public IEnumerable<int> ToyIds() => R.Toys.Keys();
            public int ToyTeam(int eid) => R.Toys[eid].T;
            public ILunchBody? ToyBody(int eid) => R.Toys[eid].B;
            public string ToyArm(int eid) => R.Toys[eid].U.Arm;
            public void ForceToy(int eid, ILunchBody p, double until)
            {
                var o = R.Toys[eid];
                o.Force = p;
                o.ForceT = until;
                o.Re = 0.0;
            }
            public void Fx(string kind, Vector3 pos, double size) => G.Fx(kind, pos, size);
            public void Sfx(string ev, Vector3 pos, double size, double pitch, int team, int pid) => G.Sfx(ev, pos, size, pitch, team, pid);
            public void ShotFx(Vector3 from, Vector3 to, double dur, string kind) => G.ShotFx(from, to, dur, kind);
            public void ZoneFx(Vector3 pos, double r, double secs, string kind) => G.ZoneFx(pos, r, secs, kind);
            public void LineFx(Vector3 a, Vector3 b, double w, double secs, string kind) => G.LineFx(a, b, w, secs, kind);
            public void Later(double secs, Action fn) => R.Later(secs, fn);
            public List<ILunchBody> EnemiesIn(int t, Vector3 pos, Vector3 dir, double r, double deg) => R.EnemiesIn(t, pos, dir, r, deg);
            public ILunchBody? FirstInLine(int t, Vector3 pos, Vector3 dir, double r, double w, bool withToys) => R.FirstInLine(t, pos, dir, r, w, withToys);
            public ILunchBody? TargetAtAim(int t, Vector3 pos, Vector3 fa, double rng, double deg) => R.TargetAtAim(t, pos, fa, rng, deg);
            public void HitKid(ILunchBody e, double dmg, int t, int by) => R.HitKid(e, dmg, t, by);
            public void HitToy(int eid, double dmg, int t, int by, Vector3 from, bool kb) => R.HitToy(eid, dmg, t, by, from, kb);
            public void HitBuilding(ILunchBody tgt, double dmg, int t, int by) => R.HitBuilding(tgt, dmg, t, by);
            public void HitBuildings(int t, Vector3 pos, Vector3 dir, double r, double deg, double dmg, int most, int by) => R.HitBuildings(t, pos, dir, r, deg, dmg, most, by);
            public void StunToy(int eid, double secs) => R.StunToy(eid, secs);
            public void FloatKid(ILunchBody q, double secs, int t, int pid) => R.FloatKid(q, secs, t, pid);
            public void Fort(int t, Vector3 spot, double secs, int pid) => R.Fort(t, spot, secs, pid);
            public void Turret(int t, Vector3 spot, double dmg, int pid, int most) => R.Turret(t, spot, dmg, pid, most);
            public void Rally(int t, Vector3 pos, double r, double add, double secs) => R.Rally(t, pos, r, add, secs);
            public void Golem(int t, Vector3 pos, double hp, double secs, int pid) => R.Golem(t, pos, hp, secs, pid);
            public void AddZone(LunchZone z) => R.AddZone(z);
            public void HealToys(int t, Vector3 pos, double r, double amt) => R.HealToys(t, pos, r, amt);
            public int ToysNear(int t, Vector3 pos, double r) => R.ToysNear(t, pos, r);
            public int WrecksNear(Vector3 pos, double r) => R.WrecksNear(pos, r);
            public void Respawn(ILunchBody p, Vector3 at) => G.Respawn(p, at);
            public void PetHeel(int pid) => R.PetHeel(pid);
            public string PetFetch(int pid, ILunchBody? tg, Vector3 spot, double dmg) => R.PetFetch(pid, tg, spot, dmg);
            public string PetTreat(int pid, double heal, double bite) => R.PetTreat(pid, heal, bite);
            public string PetRaise(int pid, int n, Vector3 pos) => R.PetRaise(pid, n, pos);
            public string PetUlt(int pid, double secs, int dogs, ILunchBody? tg) => R.PetUlt(pid, secs, dogs, tg);
            public IReadOnlyList<long> PetCard(int pid) => R.PetCard(pid);
            public void OnCast(int pid, int slot) => G.OnCast(pid, slot);
            public void ChannelDone(ILunchBody p, LunchChan c) => R.ChannelDone(p, c);
            public void Pay(LunchWallet s, double cost) => R.Pay((LunchSlot)s, cost);
            public Vector3? WalkieTarget(int t, ILunchBody p) => R.WalkieTarget(t, p);
        }

        // ------------------------------------------------------------------ JSON forms

        /// <summary>_ref: [] for null or freed, ["b", pid] for a kid, ["e", eid] else.</summary>
        internal static List<object?> Ref(ILunchBody? b)
        {
            if (b == null || !b.Valid)
                return new List<object?>();
            return b.IsPlayer ? new List<object?> { "b", b.PeerId } : new List<object?> { "e", b.Eid };
        }

        /// <summary>_jv of a body field: null stays null, else _ref.</summary>
        internal static object? RefOrNull(ILunchBody? b) => b == null ? null : Ref(b);

        internal static Dictionary<string, object?> D<TK, TV>(GdDict<TK, TV> d, Func<TV, object?> f) where TK : notnull
        {
            var o = new Dictionary<string, object?>();
            foreach (var kv in d)
                o[kv.Key.ToString()!] = f(kv.Value);
            return o;
        }

        internal static Dictionary<string, object?> Zone(LunchZone z)
        {
            var o = new Dictionary<string, object?> { ["pos"] = V(z.Pos), ["r"] = z.R, ["t"] = z.T, ["until"] = z.Until, ["dps"] = z.Dps, ["by"] = z.By, ["kind"] = z.Kind, ["next"] = z.Next };
            if (z.Slow != null) o["slow"] = z.Slow.Value;
            if (z.Ground != null) o["ground"] = z.Ground.Value;
            if (z.Toss != null) o["toss"] = z.Toss.Value;
            if (z.AllyHaste != null) o["ally_haste"] = z.AllyHaste.Value;
            return o;
        }

        internal static object? Chan(LunchChan? c)
        {
            var o = new Dictionary<string, object?>();
            if (c == null)
                return o;
            o["kind"] = c.Kind;
            o["start"] = c.Start;
            o["at"] = c.At;
            o["secs"] = c.Secs;
            if (c.To != null) o["to"] = V(c.To.Value);
            if (c.Tk != null) o["tk"] = c.Tk.Value;
            return o;
        }

        internal static Dictionary<string, object?> Snap(LunchRules r, WEngine g)
        {
            var kids = new Dictionary<string, object?>();
            foreach (var kv in r.Heroes!.K)
            {
                var d = kv.Value;
                kids[kv.Key.ToString()] = new Dictionary<string, object?>
                {
                    ["hero"] = d.Hero, ["lv"] = d.Lv, ["xp"] = d.Xp, ["en"] = d.En, ["kills"] = d.Kills, ["deaths"] = d.Deaths, ["assists"] = d.Assists,
                    ["streak"] = d.Streak, ["hitby"] = D(d.Hitby, v => v), ["chan"] = Chan(d.Chan), ["float_t"] = d.FloatT, ["bb_t"] = d.BbT, ["slow"] = d.Slow,
                    ["slow_t"] = d.SlowT, ["haste"] = d.Haste, ["haste_t"] = d.HasteT,
                    ["items"] = d.Items.Select(sl => (object?)(sl == null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["k"] = sl.K, ["n"] = sl.N, ["cd"] = sl.Cd })).ToList(),
                    ["hots"] = d.Hots.Select(h => (object?)new List<object?> { h.Rate, h.Until, h.StopOnHit }).ToList(),
                    ["ranks"] = (int[])d.Ranks.Clone(), ["ready"] = (double[])d.Ready.Clone(),
                };
            }
            var toys = new Dictionary<string, object?>();
            foreach (var kv in r.Toys)
            {
                var d = kv.Value;
                var o = new Dictionary<string, object?>
                {
                    ["b"] = Ref(d.B), ["t"] = d.T, ["look"] = d.Look, ["u"] = d.U.Name, ["hp"] = d.Hp, ["max"] = d.Max, ["lane"] = d.Lane, ["dmul"] = d.Dmul,
                    ["wp"] = d.Wp, ["pts"] = d.Pts.Select(p => (object?)V(p)).ToList(), ["cd"] = d.Cd, ["tgt"] = RefOrNull(d.Tgt), ["re"] = d.Re, ["owner"] = d.Owner,
                    ["stuck"] = d.Stuck, ["hop"] = d.Hop, ["sent"] = d.Sent, ["until"] = d.Until, ["force"] = RefOrNull(d.Force), ["force_t"] = d.ForceT,
                };
                if (d.Dmg != null) o["dmg"] = d.Dmg.Value;
                if (d.Sugar) o["sugar"] = true;
                if (d.Rally != null) o["rally"] = d.Rally.Value;
                if (d.RallyT != null) o["rally_t"] = d.RallyT.Value;
                if (d.Pet) o["pet"] = true;
                if (d.Frenzy != null) o["frenzy"] = d.Frenzy.Value;
                if (d.FrenzyT != null) o["frenzy_t"] = d.FrenzyT.Value;
                if (d.Camp != null) o["camp"] = d.Camp.Value;
                if (d.Home != null) o["home"] = V(d.Home.Value);
                if (d.AngryT != null) o["angry_t"] = d.AngryT.Value;
                if (d.B.Valid)
                {
                    o["stun"] = d.StunUntil ?? -1.0;
                    o["glued"] = d.GluedUntil ?? -1.0;
                    o["pos"] = V(d.B.Position);
                    o["vel"] = V(d.B.Velocity);
                }
                toys[kv.Key.ToString()] = o;
            }
            var tw = new List<object?>();
            for (int t = 0; t < 2; t++)
            {
                tw.Add(r.Towers[t].Select(x => x == null ? null : (object?)new Dictionary<string, object?>
                {
                    ["eid"] = x.Eid, ["kind"] = x.Kind, ["lane"] = x.Lane, ["hp"] = x.Hp, ["max"] = x.Max, ["cd"] = x.Cd, ["tgt"] = RefOrNull(x.Tgt), ["tgt2"] = RefOrNull(x.Tgt2),
                    ["ramp"] = x.Ramp, ["force"] = RefOrNull(x.Force), ["force_t"] = x.ForceT,
                }).ToList());
            }
            var pieces = new List<object?>();
            for (int t = 0; t < 2; t++)
                pieces.Add(r.Pieces[t].Select(p => (object?)new Dictionary<string, object?>
                {
                    ["pos"] = V(p.Pos), ["size"] = V(p.Size), ["eid"] = p.Eid, ["hp"] = p.Hp, ["max"] = p.Max, ["on"] = p.On, ["door"] = p.Door,
                }).ToList());
            var bodies = new Dictionary<string, object?>();
            foreach (var kv in g.ByPeer)
                bodies[kv.Key.ToString()] = new Dictionary<string, object?>
                {
                    ["pos"] = V(kv.Value.Position), ["vel"] = V(kv.Value.Velocity), ["knocked"] = kv.Value.Knocked, ["grab"] = Ref(kv.Value.Grab),
                };
            var sl = new List<object?>();
            for (int t = 0; t < 2; t++)
                sl.Add(r.Slots[t].Select(s => (object?)new List<object?> { s.Pid, s.Wallet, s.Inc, s.SendT }).ToList());
            var s2 = new Dictionary<string, object?>
            {
                ["kids"] = kids, ["kid_hp"] = D(r.KidHp, v => v), ["kid_hurt"] = D(r.KidHurt, v => v), ["nap_until"] = D(r.NapUntil, v => v), ["slots"] = sl,
                ["toys"] = toys, ["towers"] = tw, ["pieces"] = pieces, ["piece_of"] = D(r.PieceOf, v => (object?)new List<object?> { v.T, v.I }),
                ["lunch"] = new List<object?> { Ref(r.Lunch[0]), Ref(r.Lunch[1]) }, ["lunch_state"] = (int[])r.LunchState.Clone(),
                ["lunch_drop_t"] = (double[])r.LunchDropT.Clone(), ["carriers"] = r.LunchCarriers.Select(c => (object?)c.ToList()).ToList(),
                ["supply"] = (int[])r.Supply.Clone(), ["zones"] = r.Zones.Select(z => (object?)Zone(z)).ToList(),
                ["wrecks"] = r.Wrecks.Select(w => (object?)new Dictionary<string, object?> { ["pos"] = V(w.Pos), ["u"] = w.U.Name, ["look"] = w.Look, ["t"] = w.T }).ToList(),
                ["laters"] = r.Laters.Count,
                ["chest_q"] = r.ChestQ.Select(tq => (object?)tq.Select(lq => (object?)lq.Select(x => (object?)x.ToList()).ToList()).ToList()).ToList(),
                ["counts"] = new Dictionary<string, object?>
                {
                    ["team_kos"] = (int[])r.TeamKos.Clone(), ["walls_torn"] = (int[])r.WallsTorn.Clone(), ["towers_down"] = (int[])r.TowersDown.Clone(),
                    ["toys_made"] = (int[])r.ToysMade.Clone(), ["toys_broken"] = (int[])r.ToysBroken.Clone(), ["steal_tries"] = (int[])r.StealTries.Clone(),
                    ["returns"] = D(r.Returns, v => v), ["repairs"] = D(r.Repairs, v => v), ["toy_kills"] = D(r.ToyKills, v => v), ["drops"] = D(r.Drops, v => v),
                    ["spent"] = D(r.Spent, v => v),
                },
                ["marks"] = new List<object?> { r.FirstTowerT, r.FirstBrokenT, r.FirstStealT, r.Winner, r.WinText, r.ThiefPid, r.FirstBlood, r.WaveAt, r.Waves, r.TickT },
                ["callouts"] = r.Callouts.Select(c => (object?)new List<object?> { c.Word, c.Killer, c.Victim }).ToList(),
                ["multi"] = D(r.Multi, v => (object?)new List<object?> { v.N, v.T }),
                ["bodies"] = bodies, ["log"] = g.Log, ["flags"] = r.HitFlags,
            };
            g.Log = new List<object?>();
            return s2;
        }

        // ------------------------------------------------------------------ the replay

        internal static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        internal static ILunchBody? By(LunchRules r, WEngine g, JsonElement x)
        {
            if (x.ValueKind == JsonValueKind.Null)
                return null;
            switch (x[0].GetString())
            {
                case "b": return g.ByPeer.Get(x[1].GetInt32(), null!);
                case "e": return g.Entities.Get(x[1].GetInt32(), null!);
                case "tw":
                {
                    var tw = r.Towers[x[1].GetInt32()][x[2].GetInt32()];
                    return tw != null ? g.Entities.Get(tw.Eid, null!) : null;
                }
                case "pc": return g.Entities.Get(r.Pieces[x[1].GetInt32()][x[2].GetInt32()].Eid, null!);
                case "toy":
                {
                    int id = ToyId(r, x[1].GetInt32());
                    return id >= 0 ? r.Toys[id].B : null;
                }
                case "lunch": return r.Lunch[x[1].GetInt32()];
            }
            return null;
        }

        internal static int ToyId(LunchRules r, int n)
        {
            var ids = r.Toys.Keys();
            if (n < 0)
                n += ids.Count;
            return n >= 0 && n < ids.Count ? ids[n] : -1;
        }

        internal static LunchToyExtra Extra(JsonElement e)
        {
            var x = new LunchToyExtra();
            foreach (var p in e.EnumerateObject())
            {
                switch (p.Name)
                {
                    case "sent": x.Sent = p.Value.GetBoolean(); break;
                    case "until": x.Until = p.Value.GetDouble(); break;
                    case "hp": x.Hp = p.Value.GetDouble(); break;
                    case "dmg": x.Dmg = p.Value.GetDouble(); break;
                    case "sugar": x.Sugar = p.Value.GetBoolean(); break;
                    case "mul": x.Mul = p.Value.GetDouble(); break;
                    case "force": x.Force = p.Value.GetBoolean(); break;
                    default: throw new InvalidOperationException("extra " + p.Name);
                }
            }
            return x;
        }

        internal static void Body(LunchRules r, WEngine g, int pid)
        {
            g.NextEid += 1;
            var k = new WKid { G = g, Pid = pid, Eid = g.NextEid, Team = r.Teams.Get(pid, -1), Pname = "P" + pid, Position = r.SpawnPoint(pid, 0), Mass = 60f };
            g.ByPeer[pid] = k;
            g.Inputs[pid] = new WInput { B = 0 };
            r.OnPlayerSpawned(k);
        }

        internal static object? Op(LunchRules r, WEngine g, JsonElement op)
        {
            int I(int k) => op[k].GetInt32();
            double Dd(int k) => op[k].GetDouble();
            WKid P(int k) => g.ByPeer[op[k].GetInt32()];
            var h = r.Heroes!;
            switch (op[0].GetString())
            {
                // ---- set-up
                case "clock": r.Clock = Dd(1); break;
                case "hero": r.PickHero(r.Teams.Get(I(1), 0), I(1), I(2)); break;
                case "xp": h.GiveXp(I(1), Dd(2)); break;
                case "learn":
                    for (int i = 0; i < 5; i++)
                        h.BotLearn(I(1));
                    break;
                case "move": By(r, g, op[1])!.Position = Vec(op[2]); break;
                case "vel": By(r, g, op[1])!.Velocity = Vec(op[2]); break;
                case "knocked": P(1).Knocked = Dd(2); break;
                case "grab": P(1).Grab = (WEnt?)By(r, g, op[2]); break;
                case "grabbers": ((WEnt)By(r, g, op[1])!).GrabbersN = I(2); break;
                case "hp": r.KidHp[I(1)] = Dd(2); break;
                case "nap": r.NapUntil[I(1)] = Dd(2); break;
                case "recess": r.Recess = op[1].GetBoolean(); break;
                case "econ": r.Econ = Dd(1); break;
                case "gates_open": r.GatesOpen = true; break;
                case "wallet": r.SlotOf(I(1))!.Wallet = Dd(2); break;
                case "buy": return LunchItems.Buy(h, I(1), r.SlotOf(I(1))!, op[2].GetString()!);
                case "rush": r.RushUntil[I(1)] = Dd(2); break;
                case "kill_tower":
                {
                    var tw = r.Towers[I(1)][I(2)];
                    if (tw != null)
                    {
                        g.Despawn(tw.Eid);
                        r.Towers[I(1)][I(2)] = null;
                    }
                    break;
                }
                case "kid_set":
                {
                    var d = h.Kid(I(1));
                    switch (op[2].GetString())
                    {
                        case "timeout_t": d.TimeoutT = Dd(3); break;
                        case "nonap_t": d.NonapT = Dd(3); break;
                        case "streak": d.Streak = I(3); break;
                        case "en": d.En = Dd(3); break;
                        case "chan": d.Chan = null; break;
                        default: throw new InvalidOperationException("kid_set " + op[2].GetString());
                    }
                    break;
                }
                case "sneak": h.Kid(I(1)).SneakT = Dd(2); break;
                case "input": g.Inputs[I(1)] = new WInput { B = 0, A = Vec(op[2]) }; break;
                // ---- spawns
                case "toy":
                {
                    LunchUnit u = I(3) switch
                    {
                        0 => LunchRules.WAVE_ROBOT, -1 => LunchRules.WAVE_LOBBER, -2 => LunchRules.WAVE_TANK, -3 => LunchRules.WAVE_MEGA, -4 => LunchRules.TURRET,
                        _ => LunchRules.UNITS[I(2)][I(3) - 1],
                    };
                    var ex = op.GetArrayLength() > 7 ? Extra(op[7]) : new LunchToyExtra();
                    return r.SpawnToy(I(1), I(2), u, Vec(op[4]), I(5), I(6), ex);
                }
                // ---- 12 club
                case "damage_piece": r.DamagePiece(I(1), I(2), Dd(3), I(4), I(5)); break;
                case "repair_tick": r.RepairTick(); break;
                case "lunch_tick": r.Clock += Dd(1); r.LunchTick(Dd(1)); break;
                case "lunch_home": r.LunchHome(I(1)); break;
                case "carry": return new List<object?> { r.CarryingLunch(P(1)), r.CarryMul(P(1)) };
                case "walls":
                    return new List<object?> { r.WallsOpen(0), r.WallsOpen(1), r.LaneBroken(0, 0), r.LaneBroken(0, 1), r.LaneBroken(1, 0), r.LaneBroken(1, 1), r.PiecesUp(0), r.PiecesUp(1) };
                case "hp_state": return LunchRules.HpState(Dd(1), Dd(2));
                // ---- 13 combat
                case "attack":
                {
                    int id = ToyId(r, I(1));
                    r.ToyAttack(id, r.Toys[id], By(r, g, op[2])!, Dd(3));
                    break;
                }
                case "deal":
                {
                    LunchUnit? u = null;
                    if (op.GetArrayLength() > 6)
                    {
                        u = new LunchUnit();
                        foreach (var p in op[6].EnumerateObject())
                            u = p.Name == "glue" ? u with { Glue = p.Value.GetBoolean() } : throw new InvalidOperationException("deal u " + p.Name);
                    }
                    r.Deal(By(r, g, op[1])!, Dd(2), I(3), I(4), Vec(op[5]), u);
                    break;
                }
                case "hit_toy": r.HitToy(ToyId(r, I(1)), Dd(2), I(3), I(4), Vec(op[5]), op[6].GetBoolean()); break;
                case "hurt_toy": return r.HurtToy(ToyId(r, I(1)), Dd(2), I(3), I(4));
                case "kill_toy": r.KillToy(ToyId(r, I(1)), I(2), I(3), op[4].GetBoolean()); break;
                case "heal_toys": r.HealToys(I(1), Vec(op[2]), Dd(3), Dd(4)); break;
                case "hit_buildings": return r.HitBuildings(I(1), Vec(op[2]), Vec(op[3]), Dd(4), Dd(5), Dd(6), I(7), I(8));
                case "hit_building": r.HitBuilding(By(r, g, op[1])!, Dd(2), I(3), I(4)); break;
                case "share_xp": r.ShareXp(I(1), Vec(op[2]), Dd(3), Dd(4)); break;
                case "open":
                {
                    var b = By(r, g, op[1])!;
                    return new List<object?> { r.BldgOpen(b), r.ArmorOf(b), r.RadiusOf(b) };
                }
                case "tower_open": return Enumerable.Range(0, 5).Select(i => (object?)r.TowerOpen(I(1), i)).ToList();
                case "mega_near": return r.MegaNear(I(1), Vec(op[2]));
                // ---- 14 toys
                case "pick_target":
                {
                    var d = r.Toys[ToyId(r, I(1))];
                    return Ref(r.PickTarget(d, d.B.Position));
                }
                case "valid": return r.ValidTarget(r.Toys[ToyId(r, I(1))], By(r, g, op[2]));
                case "toy_set":
                {
                    var d = r.Toys[ToyId(r, I(1))];
                    switch (op[2].GetString())
                    {
                        case "force": d.Force = By(r, g, op[3]); break;
                        case "force_t": d.ForceT = Dd(3); break;
                        case "wp": d.Wp = I(3); break;
                        default: throw new InvalidOperationException("toy_set " + op[2].GetString());
                    }
                    break;
                }
                case "stun": r.StunToy(ToyId(r, I(1)), Dd(2)); break;
                case "nearest_kid": return Ref(r.NearestKid(I(1), Vec(op[2]), Dd(3), I(4)));
                // ---- 15 economy
                case "waves": r.Clock = Dd(1); r.WavesTick(); break;
                case "send": return r.Send(I(1), I(2), I(3), I(4));
                case "allowance": r.AllowanceTick(Dd(1)); break;
                case "act": return r.Act(I(1), I(2), I(3));
                case "buyback_cost": return r.BuybackCost(I(1));
                case "net_worth": return r.NetWorth(r.SlotOf(I(1))!);
                case "earn": r.Earn(r.SlotOf(I(1))!, Dd(2), op[3].ValueKind == JsonValueKind.Null ? (Vector3?)null : Vec(op[3]), op[4].GetBoolean()); break;
                // ---- 16 towers
                case "towers_tick": r.Clock += Dd(1); r.TowersTick(Dd(1)); break;
                case "damage_tower": r.DamageTower(By(r, g, op[1])!, Dd(2), I(3), I(4)); break;
                case "tower_set":
                {
                    var tw = r.Towers[I(1)][I(2)]!;
                    switch (op[3].GetString())
                    {
                        case "force": tw.Force = By(r, g, op[4]); break;
                        case "force_t": tw.ForceT = Dd(4); break;
                        default: throw new InvalidOperationException("tower_set " + op[3].GetString());
                    }
                    break;
                }
                // ---- 17 zones
                case "turret": r.Turret(I(1), Vec(op[2]), Dd(3), I(4), I(5)); break;
                case "golem": r.Golem(I(1), Vec(op[2]), Dd(3), Dd(4), I(5)); break;
                case "rally": r.Rally(I(1), Vec(op[2]), Dd(3), Dd(4), Dd(5)); break;
                case "fort": r.Fort(I(1), Vec(op[2]), Dd(3), I(4)); break;
                case "float": r.FloatKid(P(1), Dd(2), I(3), I(4)); break;
                case "zone":
                {
                    var j = op[1];
                    var z = new LunchZone { Pos = Vec(j.Get("pos")), R = j.Double("r"), T = j.Int("t"), Until = j.Double("until"), Dps = j.Double("dps"), By = j.Int("by"), Kind = j.Str("kind") };
                    if (j.Has("slow")) z.Slow = j.Double("slow");
                    if (j.Has("ground")) z.Ground = j.Bool("ground");
                    if (j.Has("toss")) z.Toss = j.Bool("toss");
                    if (j.Has("ally_haste")) z.AllyHaste = j.Double("ally_haste");
                    r.AddZone(z);
                    break;
                }
                case "zones_tick": r.Clock += Dd(1); r.ZonesTick(Dd(1)); break;
                case "later_tick": r.Clock += Dd(1); r.LaterTick(); break;
                // ---- 18 kids
                case "hit_kid": r.HitKid(P(1), Dd(2), I(3), I(4)); break;
                case "hurt_kid":
                    r.HitFlags = I(5);
                    r.HurtKid(P(1), Dd(2), I(3), I(4), false);
                    r.HitFlags = 0;
                    break;
                case "kids_tick": r.Clock += Dd(1); r.KidsTick(Dd(1)); break;
                case "slap": r.OnSlap(P(1), P(2)); break;
                case "see": return new List<object?> { r.CanSee(I(1), P(2)), r.InTent(P(2)), r.Napping(I(2)) };
                // ---- 19 aim
                case "enemies_in": return r.EnemiesIn(I(1), Vec(op[2]), Vec(op[3]), Dd(4), Dd(5)).Select(b => (object?)Ref(b)).ToList();
                case "target_at_aim": return Ref(r.TargetAtAim(I(1), Vec(op[2]), Vec(op[3]), Dd(4), Dd(5)));
                case "first_in_line": return Ref(r.FirstInLine(I(1), Vec(op[2]), Vec(op[3]), Dd(4), Dd(5), op[6].GetBoolean()));
                case "toys_near": return r.ToysNear(I(1), Vec(op[2]), Dd(3));
                case "walkie_target":
                {
                    var w = r.WalkieTarget(I(1), P(2));
                    return w == null ? null : V(w.Value);
                }
                case "channel_done":
                    r.ChannelDone(P(1), new LunchChan { Kind = op[2].GetString()!, To = op.GetArrayLength() > 3 ? Vec(op[3]) : (Vector3?)null });
                    break;
                case "cast":
                    return h.Cast(P(1), I(2), op[3].ValueKind == JsonValueKind.Null ? (Vector3?)null : Vec(op[3]), op[4].ValueKind != JsonValueKind.Null ? P(4) : null);
                default: throw new InvalidOperationException("unknown op " + op[0].GetString());
            }
            return null;
        }

        internal static List<object?> Session(GoldenItem item) => Session(item, null, null);

        /// <summary>extraOp: ops of another replay (handled = true when it took the op); extraSnap: more snapshot keys.</summary>
        internal static List<object?> Session(GoldenItem item, Func<LunchRules, WEngine, JsonElement, (bool Handled, object? Res)>? extraOp,
            Action<LunchRules, WEngine, Dictionary<string, object?>>? extraSnap)
        {
            var (r, g) = World(item);
            var steps = new List<object?> { SnapAll(r, g, extraSnap) };
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                bool done = false;
                if (extraOp != null)
                    (done, res) = extraOp(r, g, op);
                if (!done)
                    res = Op(r, g, op);
                g.Flush();
                var s = SnapAll(r, g, extraSnap);
                s["res"] = res;
                steps.Add(s);
            }
            return steps;
        }

        static Dictionary<string, object?> SnapAll(LunchRules r, WEngine g, Action<LunchRules, WEngine, Dictionary<string, object?>>? extraSnap)
        {
            var s = Snap(r, g);
            extraSnap?.Invoke(r, g, s);
            return s;
        }

        /// <summary>The world a session starts in: server_start, the people's bodies, the bots' bodies.</summary>
        internal static (LunchRules R, WEngine G) World(GoldenItem item) => World(item.In.Long("seed"), item.In.Int("size"), item.In.IntList("people"));

        internal static (LunchRules R, WEngine G) World(long seed, int size, List<int> people)
        {
            var g = new WEngine();
            var rng = new GodotGlobalRandom(0);
            rng.Seed(seed);
            var r = new LunchRules(g, rng);
            g.R = r;
            r.HeroHost = new WHost { R = r, G = g };
            foreach (int p in people)
                g.NetPlayers[p] = "P" + p;
            r.TeamSize = size;
            r.ServerStart();
            foreach (int p in people)
            {
                r.SpawnData(p);
                Body(r, g, p);
            }
            r.SlotsTick();
            g.Flush();
            return (r, g);
        }

        [Test] public void Club() => Golden.Run("lunch_world", "club", item => Session(item));
        [Test] public void Combat() => Golden.Run("lunch_world", "combat", item => Session(item));
        [Test] public void Toys() => Golden.Run("lunch_world", "toys", item => Session(item));
        [Test] public void Economy() => Golden.Run("lunch_world", "economy", item => Session(item));
        [Test] public void Towers() => Golden.Run("lunch_world", "towers", item => Session(item));
        [Test] public void Zones() => Golden.Run("lunch_world", "zones", item => Session(item));
        [Test] public void Kids() => Golden.Run("lunch_world", "kids", item => Session(item));
        [Test] public void Aim() => Golden.Run("lunch_world", "aim", item => Session(item));
    }
}
