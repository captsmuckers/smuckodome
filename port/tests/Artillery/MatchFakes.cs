// Shared by the artillery match tests (not a test class): the recording host and lab the golden exporter
// tools/port_export/artillery_match.gd fakes, the scripted driver, and the state digest (its state()).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public sealed class FakeMatchHost : IMatchHost
    {
        public List<int> Every = new List<int>();
        public HashSet<int> Bots = new HashSet<int>();
        public Dictionary<int, GdDict<string, object?>> Players = new Dictionary<int, GdDict<string, object?>>();
        public HashSet<int> Away = new HashSet<int>();
        public string Lab = "";
        public List<object?[]> Events = new List<object?[]>();
        public List<object?> Says = new List<object?>();
        public List<object?> Logs = new List<object?>();
        public List<object?> Ends = new List<object?>();
        public long Clock;
        public GodotGlobalRandom Rand = new GodotGlobalRandom(0);

        public List<int> Everyone() => new List<int>(Every);
        public string PNameOf(int pid) => GdFormat.F("P%d", pid);
        public bool IsBotId(int pid) => Bots.Contains(pid);
        public bool IsAway(int pid) => Away.Contains(pid);
        public void ClearAway(int pid) => Away.Remove(pid);
        public bool HasBody(int pid) => Every.Contains(pid) && !Bots.Contains(pid);
        public string? BodyLook(int pid) => HasBody(pid) ? "body" : null;
        public GdDict<string, object?>? PlayerInfo(int pid) => Players.TryGetValue(pid, out var d) ? d : null;
        public string LabName => Lab;
        public object? Setting(string id) => null;
        public void Announce(string text, bool big) => Says.Add(new object?[] { "say", text, big });
        public void LogLine(string s) => Logs.Add(new object?[] { "log", s });
        public void EndRound(List<int> ids) => Ends.Add(new List<int>(ids));
        public void OnEmit(object?[] ev) => Events.Add(ev);
        public void OnRoster() { }
        public void OnPracticeReset() { }
        public void SendState() { }
        public long TicksUsec() { Clock += 250; return Clock; }
        public double BotSkill(int pid) => 0.35 + 0.65 * (double)((pid * 37) % 100) / 99.0;
        public GodotGlobalRandom Random => Rand;
    }

    public sealed class FakeMatchLab : IMatchLab
    {
        public List<object?> Log = new List<object?>();
        public void Tick(double dt) { }
        public void OnStarted() => Log.Add(new object?[] { "started" });
        public bool Drives(Unit u) => false;
        public ArtCtl Drive(Unit u, double dt) => new ArtCtl();
        public void OnEvent(string kind, GdDict<string, object?> d) => Log.Add(new object?[] { kind, MatchFakes.Plain(d) });
    }

    public static class MatchFakes
    {
        /// <summary>A loose value as the exporter writes it (Vector2 -> [x, y], GdDict -> object, -INF -> null).</summary>
        public static object? Plain(object? v)
        {
            switch (v)
            {
                case Vector2 p: return new[] { p.X, p.Y };
                case double d when !double.IsFinite(d): return null;
                case GdDict<string, object?> g:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (var kv in g)
                        o[kv.Key] = Plain(kv.Value);
                    return o;
                }
                case List<int> l: return l;
                default: return v;
            }
        }

        public static GdDict<string, object?> Cfg(JsonElement e) => (GdDict<string, object?>)ArtilleryGolden.Loose(e.ToObject())!;

        /// <summary>The exporter's make(): a match with lab_cfg, the people, the level made like build_static.</summary>
        public static Match Make(JsonElement cfg, List<int> pids, List<int> bots, string lab, bool withLab, FakeMatchHost host)
        {
            var m = new Match(host);
            m.LabCfg = Cfg(cfg);
            host.Lab = lab;
            foreach (int pid in pids)
            {
                host.Every.Add(pid);
                if (bots.Contains(pid))
                    host.Bots.Add(pid);
                host.Players[pid] = new GdDict<string, object?> { ["name"] = GdFormat.F("P%d", pid), ["look"] = GdFormat.F("look%d", pid) };
            }
            if (withLab)
                m.Lab = new FakeMatchLab();
            m.LevelSeed = GdVar.Int(m.LabCfg.Get("seed", 0L));
            m.Terrain = new Terrain();
            m.Terrain.Generate(GdVar.Str(m.Opt("map")), m.LevelSeed, (int)GdVar.Int(m.LabCfg.Get("squads", GdMath.ClampI(pids.Count, 2, 6))));
            m.Sea = Terrain.Sea0;
            return m;
        }

        public static float[] V2(Vector2 v) => new[] { v.X, v.Y };

        public static object State(Match m, bool full = false)
        {
            var us = new List<object?[]>();
            foreach (var u in m.Units)
                us.Add(new object?[] { u.Id, u.X, u.Y, u.Vx, u.Vy, u.Hp, u.Alive, u.Ground, u.Facing, u.Jet, u.Fuel, u.Walking, u.Drowned, u.DmgTurn, u.RestT, u.Flew });
            var ss = new List<object?[]>();
            foreach (var s in m.Shots)
                ss.Add(new object?[] { s.Id, s.W, s.X, s.Y, s.Vx, s.Vy, s.Fuse, s.Age, s.Resting });
            var ps = new List<object?[]>();
            foreach (var p in m.Props)
                ps.Add(new object?[] { p.Id, p.Kind, p.X, p.Y, p.Vy, p.Alive, p.Fuse });
            var sqs = new List<object?[]>();
            foreach (var sq in m.Squads)
                sqs.Add(new object?[] { sq.Next, sq.Out, sq.Locker.Values() });
            var st = new Dictionary<string, object?>();
            foreach (var kv in m.Stats)
                st[GdFormat.Str(kv.Key)] = new[] { kv.Value.Dmg, kv.Value.Kills, kv.Value.Self, kv.Value.Drowned };
            return new Dictionary<string, object?>
            {
                ["tp"] = m.TPhase, ["pt"] = m.PhaseT, ["act"] = m.Active, ["asq"] = m.ActiveSq, ["wp"] = m.Weapon, ["fz"] = m.Fuse,
                ["sl"] = m.ShotsLeft, ["fd"] = m.Fired, ["ch"] = m.Charge, ["wind"] = m.Wind, ["sea"] = m.Sea, ["rot"] = m.RotationN,
                ["sd"] = m.Sudden, ["sdr"] = m.SdRate, ["tn"] = m.TurnN, ["aim"] = V2(m.Aim), ["ap"] = V2(m.AimPt), ["st"] = m.SettleT,
                ["jw"] = m.JumpWait, ["seq"] = m.Terrain.Seq, ["hash"] = full ? m.Terrain.FullHash() : 0L, ["units"] = us, ["shots"] = ss,
                ["props"] = ps, ["squads"] = sqs, ["stats"] = st,
            };
        }

        /// <summary>The exporter's drive(): the active squad's owner follows plans[turn_n % size].</summary>
        public static void Drive(Match m, List<JsonElement> plans, ref int k)
        {
            if (m.TPhase != "aim" && m.TPhase != "retreat")
            {
                k = 0;
                return;
            }
            var sq = m.Squads[m.ActiveSq];
            var u = m.UnitById(m.Active);
            if (u == null)
                return;
            var pl = plans[m.TurnN % plans.Count];
            int kk = k;
            k = kk + 1;
            if (kk == 0 && m.TPhase == "aim")
                m.Pick(Weapons.IndexOf(pl.Str(0)), pl.Int(1));
            int b = 0;
            int dir = 0;
            int walk = pl.Int(6);
            int holdFrom = walk + 2;
            if (kk < walk)
                dir = pl.Int(5);
            if (kk == pl.Int(7) || kk == pl.Int(8))
                b |= 1;
            if (kk >= holdFrom && kk < holdFrom + pl.Int(4))
                b |= 2;
            if (m.TPhase == "retreat")
            {
                dir = pl.Int(5) != 0 ? -pl.Int(5) : 1;
                b = 0;
            }
            var ap = new Vector2((float)(u.X + pl.Double(2)), (float)(u.Y + pl.Double(3)));
            if (dir != 0 || (b & 15) != 0)
                m.TurnInput = true;
            m.Ctl[sq.Pid] = new ArtCtl { Dir = dir, B = b, Aim = ap };
        }
    }
}
