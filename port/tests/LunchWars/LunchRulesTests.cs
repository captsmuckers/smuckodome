// scripts/modes/lunch_wars.gd (constants + geometry, the pick, the world buttons) -> port/core/LunchWars/LunchRules
// .Consts / .Pick / .Buttons.cs (P4-LW-09..11), against golden/lunch_rules (tools/port_export/lunch_rules.gd: the real
// functions cut into one flat script, a recording fake game / Net / buttons, the real heroes behind it). The fake
// engine here copies the exporter's rule for rule.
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
    public class LunchRulesTests
    {
        sealed class Body : ILunchBody
        {
            public int PeerId { get; set; }
            public int Eid { get; set; }
            public int Team = -1;
            public string Pname = "";
            public bool IsPlayer => true;
            public bool IsToy => false;
            public bool Valid => true;
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public float Mass => 60f;
            public Vector3 Facing { get; set; }
            public double Knocked => 0.0;
            public bool Grabbing => false;
            public double SlapAnim { get; set; }
            public void SetSpeedMod(double speed) { }
            public long ButtonMask { get; set; }
            public void ApplyImpulse(Vector3 impulse) { }
            public void Knock(double secs) { }
            public int GrabEid => 0;
            public void ApplyForce(Vector3 force) { }
            public void SetKnocked(double secs) { }
        }

        /// <summary>tools/port_export/lunch_rules.gd FakeNet + Game2 + FakeButtons.</summary>
        sealed class Engine : ILunchEngine
        {
            public readonly GdDict<int, string> NetPlayers = new GdDict<int, string>();
            public readonly HashSet<int> NetBots = new HashSet<int>();
            public string LabName = "";
            public bool Full;
            public int Me = 1;
            public bool Bots = true;
            public readonly GdDict<int, Body> ByPeer = new GdDict<int, Body>();
            public readonly GdDict<int, Vector3> Entities = new GdDict<int, Vector3>();
            public readonly GdDict<int, bool> Inputs = new GdDict<int, bool>();
            public int NextEid = 100;
            public List<object?> Log = new List<object?>();

            public int NetPlayerCount => NetPlayers.Count;
            public bool NetHas(int pid) => NetPlayers.Has(pid);
            public bool IsBot(int pid) => NetBots.Contains(pid);
            public string Lab => LabName;
            public bool LwFull => Full;
            public int MyId => Me;
            public bool BotsOn() => Bots;

            public string BasePnameOf(int pid)
            {
                if (NetPlayers.Has(pid))
                    return NetPlayers[pid];
                var b = ByPeer.Get(pid, null!);
                return b != null && b.Pname != "" ? b.Pname : "someone";
            }

            public ILunchBody? PlayerByPeer(int pid) => ByPeer.Get(pid, null!);
            public int BodyTeam(int pid) => ByPeer.TryGetValue(pid, out var b) ? b.Team : -1;
            public Vector3? EntityPos(int eid) => Entities.TryGetValue(eid, out var p) ? p : (Vector3?)null;
            public void EraseInput(int pid) => Inputs.Remove(pid);
            public void Fx(string kind, Vector3 pos, double size) => Log.Add(new List<object?> { "fx", kind, V(pos), size });

            public void Despawn(int eid)
            {
                Log.Add(new List<object?> { "despawn", eid });
                Entities.Remove(eid);
                foreach (var pid in ByPeer.Keys())
                    if (ByPeer[pid].Eid == eid)
                        ByPeer.Remove(pid);
            }

            public int Spawn(string kind, Vector3 pos, GdDict<string, object?> data)
            {
                NextEid += 1;
                Log.Add(new List<object?> { "spawn", kind, V(pos), J(data), NextEid });
                if (kind == "player")
                {
                    var b = new Body { PeerId = Convert.ToInt32(data["peer"]), Eid = NextEid, Team = Convert.ToInt32(data["team"]), Pname = (string)data["name"]!, Position = pos };
                    ByPeer[b.PeerId] = b;
                }
                else
                    Entities[NextEid] = pos;
                return NextEid;
            }

            public void Flash(int pid, string mode, string bid, string text) => Log.Add(new List<object?> { "flash", pid, mode, bid, text });
            public void ShopLocal() => Log.Add(new List<object?> { "c_shop_local", Me });
            public void ShopRpc(int pid) => Log.Add(new List<object?> { "c_shop_rpc", pid });

            // The world isn't built in lunch_rules' export (server_start's clubhouse / lunch / towers were cut there):
            // those spawns make nothing (eid 0) and the world calls are not used by the pick and the buttons.
            public int SpawnPiece(int t, int i, Vector3 pos, Vector3 size, bool door) => 0;
            public int SpawnLunch(int t, Vector3 pos) => 0;
            public int SpawnTower(int t, int i, string kind, Vector3 pos) => 0;
            public ILunchBody? Entity(int eid) => null;
            public IReadOnlyList<ILunchBody> Players() => ByPeer.Values();
            static Exception No() => new NotSupportedException("not used by the pick and the buttons");
            public void SetState(int eid, int state) => throw No();
            public void Loosen(int eid) => throw No();
            public int Grabbers(int eid) => throw No();
            public void Release(ILunchBody p) => throw No();
            public void Respawn(ILunchBody p, Vector3 at) => throw No();
            public void ResetProp(int eid, Vector3 pos) => throw No();
            public void Announce(string text, bool big) => throw No();
            public int SpawnToy(int t, int look, LunchUnit u, Vector3 pos, LunchToyExtra extra, int owner) => throw No();
            public int SpawnFortPanel(int t, Vector3 pos, double yaw) => throw No();
            public void Sfx(string ev, Vector3 at, double size, double pitch, int team, int byPid) => throw No();
            public void TeamCue(int t, string ev, double vol) => throw No();
            public void CueTo(int pid, string ev, double vol) => throw No();
            public void CoinFx(int pid, Vector3 at, long amount, bool lastHit) => throw No();
            public void ShotFx(Vector3 from, Vector3 to, double dur, string kind) => throw No();
            public void ZoneFx(Vector3 pos, double r, double dur, string kind) => throw No();
            public void LineFx(Vector3 from, Vector3 to, double width, double dur, string kind) => throw No();
            public void HitFx(int kind, int id, Vector3 at, long amount, int flags, int byPid, int victim) => throw No();
            public void Feed(string kind, string an, int ah, string bn, int bh, int team) => throw No();
            public void Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim) => throw No();
            public void OnCast(int pid, int slot) => throw No();
            public long InputButtons(int pid) => throw No();
            public Vector3? InputAim(int pid) => throw No();
            public Vector3? InputOrigin(int pid) => throw No();
            public void SetInputAim(int pid, Vector3 aim) => throw No();
            public void SetInputs(int pid, Vector2 m, Vector2 r, Vector3 a, long b) => throw No();
            public Vector3 ButtonPos(string key) => throw No();
            public Vector3 ButtonSpot(string key, double back) => throw No();
            public string ButtonPress(int pid, string tid, string bid) => throw No();
            public void ShowPingLocal(int kind, Vector3 at, int byPid) => throw No();
            public void PingRpc(int to, int kind, Vector3 at, int byPid) => throw No();
            public Vector3 EntityForward(int eid) => throw No();
            public void SetYawRate(int eid, double rate) => throw No();
            public int SpawnCampToy(int ci, LunchUnit u, Vector3 pos) => throw No();
        }

        /// <summary>The mode as the heroes see it during the pick: the rules' clock / HP, the engine's bodies and fx.</summary>
        sealed class HeroHost : ILunchHost
        {
            public LunchRules R = null!;
            public double Clock => R.Clock;
            public GdDict<int, double> KidHp => R.KidHp;
            public ILunchBody? PlayerByPeer(int pid) => R.E.PlayerByPeer(pid);
            public bool IsBot(int pid) => R.E.IsBot(pid);
            public bool Autopilot => R.Autopilot;
            public void Fx(string kind, Vector3 pos, double size) => R.E.Fx(kind, pos, size);
            static Exception No() => new NotSupportedException("not used by the pick");
            public int TeamOf(int pid, int dflt) => throw No();
            public IReadOnlyList<ILunchBody> Players() => throw No();
            public long InputButtons(int pid) => throw No();
            public Vector3? InputAim(int pid) => throw No();
            public Vector3? InputOrigin(int pid) => throw No();
            public void SetInputAim(int pid, Vector3 aim) => throw No();
            public int HitFlags { get => throw No(); set => throw No(); }
            public bool Napping(int pid) => throw No();
            public double? NapUntil(int pid) => throw No();
            public bool CarryingLunch(ILunchBody p) => throw No();
            public double CarryMul(ILunchBody p) => throw No();
            public bool CanSee(int team, ILunchBody q) => throw No();
            public bool InTent(ILunchBody q) => throw No();
            public bool HasToy(int eid) => throw No();
            public IEnumerable<int> ToyIds() => throw No();
            public int ToyTeam(int eid) => throw No();
            public ILunchBody? ToyBody(int eid) => throw No();
            public string ToyArm(int eid) => throw No();
            public void ForceToy(int eid, ILunchBody p, double until) => throw No();
            public void Sfx(string ev, Vector3 pos, double size, double pitch, int team, int pid) => throw No();
            public void ShotFx(Vector3 from, Vector3 to, double dur, string kind) => throw No();
            public void ZoneFx(Vector3 pos, double r, double secs, string kind) => throw No();
            public void LineFx(Vector3 a, Vector3 b, double w, double secs, string kind) => throw No();
            public void Later(double secs, Action fn) => throw No();
            public List<ILunchBody> EnemiesIn(int t, Vector3 pos, Vector3 dir, double r, double deg) => throw No();
            public ILunchBody? FirstInLine(int t, Vector3 pos, Vector3 dir, double r, double w, bool withToys) => throw No();
            public ILunchBody? TargetAtAim(int t, Vector3 pos, Vector3 fa, double rng, double deg) => throw No();
            public void HitKid(ILunchBody e, double dmg, int t, int by) => throw No();
            public void HitToy(int eid, double dmg, int t, int by, Vector3 from, bool kb) => throw No();
            public void HitBuilding(ILunchBody tgt, double dmg, int t, int by) => throw No();
            public void HitBuildings(int t, Vector3 pos, Vector3 dir, double r, double deg, double dmg, int most, int by) => throw No();
            public void StunToy(int eid, double secs) => throw No();
            public void FloatKid(ILunchBody q, double secs, int t, int pid) => throw No();
            public void Fort(int t, Vector3 spot, double secs, int pid) => throw No();
            public void Turret(int t, Vector3 spot, double dmg, int pid, int most) => throw No();
            public void Rally(int t, Vector3 pos, double r, double add, double secs) => throw No();
            public void Golem(int t, Vector3 pos, double hp, double secs, int pid) => throw No();
            public void AddZone(LunchZone z) => throw No();
            public void HealToys(int t, Vector3 pos, double r, double amt) => throw No();
            public int ToysNear(int t, Vector3 pos, double r) => throw No();
            public int WrecksNear(Vector3 pos, double r) => throw No();
            public void Respawn(ILunchBody p, Vector3 at) => throw No();
            public void PetHeel(int pid) => throw No();
            public string PetFetch(int pid, ILunchBody? tg, Vector3 spot, double dmg) => throw No();
            public string PetTreat(int pid, double heal, double bite) => throw No();
            public string PetRaise(int pid, int n, Vector3 pos) => throw No();
            public string PetUlt(int pid, double secs, int dogs, ILunchBody? tg) => throw No();
            public IReadOnlyList<long> PetCard(int pid) => throw No();
            public void OnCast(int pid, int slot) => throw No();
            public void ChannelDone(ILunchBody p, LunchChan c) => throw No();
            public void Pay(LunchWallet s, double cost) => throw No();
            public Vector3? WalkieTarget(int t, ILunchBody p) => throw No();
        }

        // ------------------------------------------------------------------ JSON forms

        static List<object?> V(Vector3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };
        static List<object?> V2(Vector2 v) => new List<object?> { (double)v.X, (double)v.Y };
        static List<object?> C(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };

        static object? J(object? x)
        {
            switch (x)
            {
                case Rgba c: return C(c);
                case Vector3 v: return V(v);
                case Vector2 v2: return V2(v2);
                case GdDict<string, object?> d:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (var kv in d)
                        o[kv.Key] = J(kv.Value);
                    return o;
                }
                case List<object?> l: return l.Select(J).ToList();
                default: return x;
            }
        }

        static Dictionary<string, object?> Unit(LunchUnit u)
        {
            var o = new Dictionary<string, object?>
            {
                ["name"] = u.Name, ["hp"] = u.Hp, ["dmg"] = u.Dmg, ["atk"] = u.Atk, ["arm"] = u.Arm, ["spd"] = u.Spd, ["rng"] = u.Rng, ["cd"] = u.Cd,
                ["mass"] = u.Mass, ["size"] = V(u.Size), ["sup"] = u.Sup, ["gold"] = u.Gold, ["xp"] = u.Xp,
            };
            if (u.Ranged) o["ranged"] = true;
            if (u.Once) o["once"] = true;
            if (u.Small) o["small"] = true;
            if (u.Hop) o["hop"] = true;
            if (u.Boss) o["boss"] = true;
            if (u.Hug) o["hug"] = true;
            if (u.Magnet) o["magnet"] = true;
            if (u.Stomp) o["stomp"] = true;
            if (u.Glue) o["glue"] = true;
            if (u.Mega) o["mega"] = true;
            if (u.Turret) o["turret"] = true;
            if (u.Heal != null) o["heal"] = u.Heal.Value;
            if (u.Fly != null) o["fly"] = u.Fly.Value;
            return o;
        }

        static Dictionary<string, object?> Slot(LunchSlot s)
        {
            var brain = new Dictionary<string, object?>();
            if (s.Brain.PickAt != null)
                brain["pick_at"] = s.Brain.PickAt.Value;
            return new Dictionary<string, object?>
            {
                ["pid"] = s.Pid, ["bot"] = s.Bot, ["name"] = s.Name, ["wallet"] = s.Wallet, ["inc"] = s.Inc, ["body"] = s.Body, ["brain"] = brain, ["send_t"] = s.SendT,
            };
        }

        static object? Led(LunchLed? l) => l == null ? null : new List<object?> { l.Text, C(l.Color) };

        // ------------------------------------------------------------------ consts

        [Test]
        public void Consts() => Golden.Run("lunch_rules", "consts", item =>
        {
            if (item.Id == "tables")
            {
                return new Dictionary<string, object?>
                {
                    ["MATCH_TIME"] = LunchRules.MATCH_TIME, ["PICK_TIME"] = LunchRules.PICK_TIME, ["FIRST_WAVE"] = LunchRules.FIRST_WAVE, ["WAVE_EVERY"] = LunchRules.WAVE_EVERY,
                    ["RECESS_LEFT"] = LunchRules.RECESS_LEFT, ["FORTIFY_UNTIL"] = LunchRules.FORTIFY_UNTIL, ["SCALE_FROM"] = LunchRules.SCALE_FROM, ["TICK"] = LunchRules.TICK,
                    ["ALLOWANCE"] = LunchRules.ALLOWANCE, ["START_MONEY"] = LunchRules.START_MONEY, ["RANDOM_BONUS"] = LunchRules.RANDOM_BONUS, ["SEND_CAP"] = LunchRules.SEND_CAP,
                    ["SEND_RATE"] = LunchRules.SEND_RATE, ["BOSS_CD"] = LunchRules.BOSS_CD, ["SUPPLY_MAX"] = LunchRules.SUPPLY_MAX, ["PIECE_HP"] = LunchRules.PIECE_HP,
                    ["LUNCH_BACK"] = LunchRules.LUNCH_BACK, ["LUNCH_BACK_LATE"] = LunchRules.LUNCH_BACK_LATE, ["BOUNTY_R"] = LunchRules.BOUNTY_R, ["XP_R"] = LunchRules.XP_R,
                    ["LAST_HIT"] = LunchRules.LAST_HIT, ["SENT_BOUNTY"] = LunchRules.SENT_BOUNTY, ["ASSIST_T"] = LunchRules.ASSIST_T, ["ASSIST_R"] = LunchRules.ASSIST_R,
                    ["PASSIVE_XP"] = LunchRules.PASSIVE_XP, ["BUYBACK_CD"] = LunchRules.BUYBACK_CD, ["RECALL_T"] = LunchRules.RECALL_T, ["FOUNTAIN"] = LunchRules.FOUNTAIN,
                    ["FOUNTAIN_R"] = LunchRules.FOUNTAIN_R, ["TOY_KID_MUL"] = LunchRules.TOY_KID_MUL, ["NAP_BASE"] = LunchRules.NAP_BASE, ["NAP_LV"] = LunchRules.NAP_LV,
                    ["NAP_TEAM"] = LunchRules.NAP_TEAM, ["NAP_LATE"] = LunchRules.NAP_LATE, ["HOME"] = V2(LunchRules.HOME), ["CLUB"] = LunchRules.CLUB,
                    ["TABLE"] = V2(LunchRules.TABLE), ["NAP_TENT"] = V2(LunchRules.NAP_TENT), ["ROAD_Z"] = LunchRules.ROAD_Z, ["ALLEY_Z"] = LunchRules.ALLEY_Z,
                    ["POOL"] = V2(LunchRules.POOL), ["POOL_R"] = LunchRules.POOL_R, ["SANDBOX"] = V2(LunchRules.SANDBOX), ["LANES"] = LunchRules.LANES,
                    ["CHEST"] = LunchRules.CHEST.Select(V2).ToList(), ["CHEST_W"] = LunchRules.CHEST_W,
                    ["TOWERS"] = LunchRules.TOWERS.Select(x => (object?)new List<object?> { V2(x.Pos), x.Lane, x.Kind }).ToList(),
                    ["TOWER_HP"] = LunchRules.TOWER_HP.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), ["XP_BIG_TEAM"] = LunchRules.XP_BIG_TEAM,
                    ["TOWER_PER_KID"] = LunchRules.TOWER_PER_KID, ["TOWER_RANGE"] = LunchRules.TOWER_RANGE.ToDictionary(kv => kv.Key, kv => (object?)kv.Value),
                    ["TOWER_KIDS_YARD"] = LunchRules.TOWER_KIDS_YARD, ["LOCKER_X"] = LunchRules.LOCKER_X, ["LOCKER_Z0"] = LunchRules.LOCKER_Z0, ["LOCKER_DZ"] = LunchRules.LOCKER_DZ,
                    ["SHOP"] = V2(LunchRules.SHOP), ["TREE_COLORS"] = LunchRules.TREE_COLORS.Select(C).ToList(),
                    ["UNITS"] = LunchRules.UNITS.Select(row => (object?)row.Select(Unit).ToList()).ToList(),
                    ["WAVE_ROBOT"] = Unit(LunchRules.WAVE_ROBOT), ["WAVE_LOBBER"] = Unit(LunchRules.WAVE_LOBBER), ["WAVE_TANK"] = Unit(LunchRules.WAVE_TANK),
                    ["WAVE_MEGA"] = Unit(LunchRules.WAVE_MEGA), ["MEGA_RALLY"] = LunchRules.MEGA_RALLY, ["MEGA_RALLY_R"] = LunchRules.MEGA_RALLY_R,
                    ["MEGA_WAVE"] = LunchRules.MEGA_WAVE, ["RUSH_T"] = LunchRules.RUSH_T, ["RUSH_DMG"] = LunchRules.RUSH_DMG, ["RUSH_TAKEN"] = LunchRules.RUSH_TAKEN,
                    ["RUSH_SPD"] = LunchRules.RUSH_SPD, ["GUARD_R"] = LunchRules.GUARD_R, ["TURRET"] = Unit(LunchRules.TURRET),
                    ["SENDS"] = LunchRules.SENDS.Select(s => (object?)new Dictionary<string, object?>
                    {
                        ["key"] = s.Key, ["name"] = s.Name, ["units"] = s.Units, ["cost"] = s.Cost, ["inc"] = s.Inc, ["at"] = s.At,
                    }).ToList(),
                    ["BOSS_LOOKS"] = LunchRules.BOSS_LOOKS,
                    ["MULT"] = LunchRules.MULT.ToDictionary(kv => kv.Key, kv => (object?)kv.Value.ToDictionary(x => x.Key, x => (object?)x.Value)),
                    ["HP_TEXT"] = LunchRules.HP_TEXT, ["BOT_NAMES"] = LunchRules.BOT_NAMES, ["SAD_ADJ"] = LunchRules.SAD_ADJ, ["SAD_FOOD"] = LunchRules.SAD_FOOD,
                    ["SAD_DETAIL"] = LunchRules.SAD_DETAIL,
                };
            }
            var pts = new[] { new Vector2(0, 0), new Vector2(16.0f, 4.2f), new Vector2(-28.5f, 4.6f), new Vector2(45.0f, -3.0f), new Vector2(30.61f, 0.0f),
                new Vector2(-30.6f, 2.0f), new Vector2(0.001f, -16.25f) };
            var geo = new List<object?>();
            for (int t = 0; t < 2; t++)
            {
                foreach (var v in pts)
                {
                    var p3 = new Vector3(v.X, 0.4f, v.Y);
                    geo.Add(new Dictionary<string, object?>
                    {
                        ["t"] = t, ["v"] = V2(v), ["f"] = LunchRules.F(t), ["at"] = V(LunchRules.At(t, v)), ["at_y"] = V(LunchRules.At(t, v, 1.2)),
                        ["side"] = LunchRules.Side(p3), ["yard"] = LunchRules.InYard(p3, t),
                        ["near2"] = new List<object?> { LunchRules.Near2(p3, new Vector3(1, 5, 1), 1.5), LunchRules.Near2(p3, new Vector3(16, 0, 4), 0.5) },
                    });
                }
            }
            var lanes = new List<object?>();
            for (int t = 0; t < 2; t++)
                for (int lane = 0; lane < 2; lane++)
                    foreach (double off in new[] { -1.5, 0.0, 2.0 })
                        lanes.Add(new Dictionary<string, object?> { ["t"] = t, ["lane"] = lane, ["off"] = off, ["pts"] = LunchRules.LanePts(t, lane, off).Select(V).ToList() });
            var chest = new List<object?>();
            var locker = new List<object?>();
            for (int t = 0; t < 2; t++)
            {
                for (int lane = 0; lane < 2; lane++)
                    chest.Add(V(LunchRules.ChestOut(t, lane)));
                for (int i = 0; i < 8; i++)
                    locker.Add(V(LunchRules.LockerPos(t, i)));
            }
            var r = new LunchRules(new Engine(), new GodotGlobalRandom(0));
            r.Teams[1] = 0;
            r.Teams[2] = 1;
            r.Teams[-1] = 1;
            var spawns = new List<object?>();
            foreach (int pid in new[] { 1, 2, -1, 7, 8 })
                foreach (int idx in new[] { 0, 1, 2, 4, 5, 8, 9, 11 })
                    spawns.Add(new List<object?> { pid, idx, V(r.SpawnPoint(pid, idx)) });
            var misc = new Dictionary<string, object?>
            {
                ["wall_layout"] = LunchRules.WallLayout().Select(w => (object?)new List<object?> { V2(w.Pos), V(w.Size), w.Door }).ToList(),
                ["chest_out"] = chest, ["locker"] = locker, ["spawn_point"] = spawns,
                ["settings"] = LunchRules.Settings().Select(s => J(s)).ToList(),
                ["mmss"] = new long[] { 0, 5, 59, 60, 61, 600, 1199, 3599, 3600, 7322 }.Select(s => (object?)new List<object?> { s, LunchRules.Mmss(s) }).ToList(),
            };
            return new Dictionary<string, object?> { ["points"] = geo, ["lanes"] = lanes, ["misc"] = misc };
        });

        // ------------------------------------------------------------------ sessions

        static Dictionary<string, object?> Snap(LunchRules r, Engine e)
        {
            var sl = new List<object?>();
            for (int t = 0; t < 2; t++)
                sl.Add(r.Slots[t].Select(s => (object?)Slot(s)).ToList());
            var kids = new Dictionary<string, object?>();
            if (r.Heroes != null)
                foreach (var kv in r.Heroes.K)
                    kids[kv.Key.ToString()] = new Dictionary<string, object?> { ["hero"] = kv.Value.Hero, ["lv"] = kv.Value.Lv, ["ranks"] = (int[])kv.Value.Ranks.Clone(), ["en"] = kv.Value.En };
            var bodies = new Dictionary<string, object?>();
            foreach (var kv in e.ByPeer)
                bodies[kv.Key.ToString()] = new Dictionary<string, object?> { ["eid"] = kv.Value.Eid, ["team"] = kv.Value.Team, ["pname"] = kv.Value.Pname };
            var s2 = new Dictionary<string, object?>
            {
                ["slots"] = sl, ["teams"] = r.Teams.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value),
                ["kid_hp"] = r.KidHp.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value), ["kids"] = kids, ["bodies"] = bodies,
                ["gates"] = r.Gates.ToList(), ["gates_open"] = r.GatesOpen, ["team_size"] = r.TeamSize, ["bot_seq"] = r.BotSeq, ["bots_on"] = r.BotsOnFlag,
                ["log"] = e.Log, ["inputs"] = e.Inputs.Keys(),
                ["chest_q"] = r.ChestQ.Select(tq => (object?)tq.Select(lq => (object?)lq.Select(x => (object?)x.ToList()).ToList()).ToList()).ToList(),
                ["boss_at"] = r.BossAt.Select(x => (object?)x.ToList()).ToList(), ["boss_n"] = r.BossN.Select(x => (object?)x.ToList()).ToList(),
                ["spent"] = r.Spent.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value),
                ["sent_n"] = r.SentN.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value),
            };
            e.Log = new List<object?>();
            return s2;
        }

        static LunchCs? CsOf(JsonElement j)
        {
            if (j.ValueKind == JsonValueKind.Null)
                return null;
            var cs = new LunchCs { Pick = j.Bool("pick"), Clk = j.Double("clk"), MeW = j.Get("me").Long("w"), Wave = j.Double("wave") };
            foreach (var p in j.Get("kids").EnumerateObject())
                cs.Kids[int.Parse(p.Name)] = new LunchCsKid { H = p.Value.Int("h") };
            for (int t = 0; t < 2; t++)
                for (int l = 0; l < 2; l++)
                {
                    cs.Boss[t][l] = j.Get("boss")[t][l].GetDouble();
                    cs.Broken[t][l] = j.Get("broken")[t][l].GetBoolean();
                    cs.Q[t][l] = j.Get("q")[t][l].GetInt64();
                }
            return cs;
        }

        static object? Op(LunchRules r, Engine e, JsonElement op)
        {
            int I(int k) => op[k].GetInt32();
            switch (op[0].GetString())
            {
                case "net": e.NetPlayers[I(1)] = op[2].GetString()!; break;
                case "leave":
                    e.NetPlayers.Remove(I(1));
                    if (e.ByPeer.TryGetValue(I(1), out var lb))
                        e.Despawn(lb.Eid);
                    break;
                case "bot_client": e.NetBots.Add(I(1)); break;
                case "bots": e.Bots = op[1].GetBoolean(); break;
                case "lab": e.LabName = op[1].GetString()!; e.Full = op[2].GetBoolean(); break;
                case "auto": r.Autopilot = op[1].GetBoolean(); break;
                case "size": r.TeamSize = I(1); break;
                case "start": r.ServerStart(); break;
                case "spawn_data":
                {
                    var (team, hat) = r.SpawnData(I(1));
                    return new Dictionary<string, object?> { ["team"] = team, ["hat"] = C(hat) };
                }
                case "body":
                {
                    int pid = I(1);
                    e.NextEid += 1;
                    var b = new Body { PeerId = pid, Eid = e.NextEid, Team = r.Teams.Get(pid, -1), Pname = e.NetPlayers.Get(pid, "") };
                    e.ByPeer[pid] = b;
                    e.Inputs[pid] = true;
                    r.OnPlayerSpawned(b);
                    break;
                }
                case "input": e.Inputs[I(1)] = true; break;
                case "slots_tick": r.SlotsTick(); break;
                case "clock": r.Clock = op[1].GetDouble(); break;
                case "pick_tick": r.PickTick(); break;
                case "pick": r.PickHero(I(1), I(2), I(3), op[4].GetDouble()); break;
                case "can_pick": return new List<object?> { r.CanPick(0, I(1)), r.CanPick(1, I(1)) };
                case "random": return r.RandomHero(I(1));
                case "bot_hero": return r.BotHero(I(1));
                case "team_heroes": return new List<object?> { r.TeamHeroes(0), r.TeamHeroes(1) };
                case "pname": return r.PnameOf(I(1));
                case "slot_of":
                {
                    var s = r.SlotOf(I(1));
                    return new List<object?> { s == null ? null : Slot(s), s != null ? r.SlotTeam(s) : -1 };
                }
                case "hero_of": return r.HeroOfPid(I(1));
                case "open_gates": r.OpenGates(); break;
                case "xp": r.Heroes!.GiveXp(I(1), op[2].GetDouble()); break;
                case "wallet": r.SlotOf(I(1))!.Wallet = op[2].GetDouble(); break;
                case "press":
                {
                    bool en = r.ButtonEnabled(I(1), op[2].GetString()!);
                    if (en)
                        r.OnButton(I(1), op[2].GetString()!);
                    else
                        r.ButtonRefused(I(1), op[2].GetString()!, "disabled");
                    return en;
                }
                case "enabled": return r.ButtonEnabled(I(1), op[2].GetString()!);
                case "refused": r.ButtonRefused(I(1), op[2].GetString()!, op[3].GetString()!); break;
                case "send_why": return r.SendWhy(I(1), I(2), I(3), I(4));
                case "me": e.Me = I(1); break;
                case "cs": r.Cs = CsOf(op[1]); break;
                case "lit": return r.ButtonLit(op[1].GetString()!);
                case "led": return Led(r.LedText(op[1].GetString()!));
                case "team_body":
                    if (e.ByPeer.TryGetValue(I(1), out var tb))
                        tb.Team = I(2);
                    break;
                default: throw new InvalidOperationException("unknown op " + op[0].GetString());
            }
            return null;
        }

        static List<object?> Session(GoldenItem item)
        {
            var e = new Engine();
            var rng = new GodotGlobalRandom(0);
            rng.Seed(item.In.Long("seed"));
            var r = new LunchRules(e, rng);
            r.HeroHost = new HeroHost { R = r };
            var steps = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = Op(r, e, op);
                var s = Snap(r, e);
                s["res"] = res;
                steps.Add(s);
            }
            return steps;
        }

        [Test]
        public void Pick() => Golden.Run("lunch_rules", "pick", item => Session(item));

        [Test]
        public void Buttons() => Golden.Run("lunch_rules", "buttons", item => Session(item));
    }
}
