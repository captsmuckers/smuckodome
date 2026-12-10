// Test doubles for the Deadline rules: a recording IDeadlineHost and a scripted IDeadlineCrowd, matching the shims of
// tools/port_export/_deadline_game.gd (FakeNet, FakeGame, FakeCrowd): the call log uses the exporter's spelling
// (["damage", id, dmg, [px, pz], by, how, stun], ["announce", text, big], ...), so a test compares it with "log".
// Also the JSON -> state helpers the Deadline golden tests share.
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class FakeDlHost : IDeadlineHost
    {
        public readonly List<object?[]> Log;
        public string Lab { get; set; } = "deadline_export";
        public bool Dedicated { get; set; } = true;
        public readonly List<int> Peers = new List<int>();
        public readonly List<int> Bots = new List<int>();
        public readonly List<string> Args = new List<string>();
        public readonly List<DlBody> Bodies = new List<DlBody>();

        public FakeDlHost(List<object?[]> log) { Log = log; }

        public bool IsPeer(int pid) => Peers.Contains(pid);
        public bool IsBot(int pid) => Bots.Contains(pid);
        public bool HasArg(string arg) => Args.Contains(arg);
        public bool ShortRounds { get; set; }

        public DlBody AddBody(int pid, Vector3 pos)
        {
            var b = new DlBody { Pid = pid, Eid = 100 + pid, PName = "P" + pid, Pos = pos };
            Bodies.Add(b);
            return b;
        }

        public IReadOnlyList<DlBody> Players() => Bodies;
        public DlBody? Body(int pid) => Bodies.Find(b => b.Pid == pid);
        public string PNameOf(int pid) => "P" + pid;
        static float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };

        public int SpawnProp(Vector3 pos, DlPropSpec data) { Log.Add(new object?[] { "spawn", "prop", V(pos), data.Name }); return 0; }
        public void SpawnBot(int pid, Vector3 pos, string name) => Log.Add(new object?[] { "spawn", "player", V(pos), pid, name });
        public bool HasEntity(int eid) => false;
        public void Despawn(int eid) => Log.Add(new object?[] { "despawn", eid });
        public void Respawn(int pid, Vector3 pos) => Log.Add(new object?[] { "respawn", pid, V(pos) });
        public void Impulse(int pid, int eid, Vector3 imp) => Log.Add(new object?[] { "imp", pid, eid, V(imp) });
        public void Knock(int pid, double t) => Log.Add(new object?[] { "knock", pid, t });
        public void Release(int pid) => Log.Add(new object?[] { "release", pid });
        public void Force(int pid, Vector3 f) => Log.Add(new object?[] { "force", pid, V(f) });
        public void SetEliminated(int pid, bool on) { var b = Body(pid); if (b != null) { b.Eliminated = on; if (on) b.Knocked = 0.0; } }
        public void SetVelocity(int pid, Vector3 v) => Log.Add(new object?[] { "vel", pid, V(v) });
        /// <summary>p.mods["boost"] (not logged: the exporters read it off the body).</summary>
        public readonly Dictionary<int, double> Boosts = new Dictionary<int, double>();
        public void SetBoost(int pid, double k) { if (k == 1.0) Boosts.Remove(pid); else Boosts[pid] = k; }
        public void SetButtonMask(int pid, int mask) => Log.Add(new object?[] { "mask", pid, mask });
        public Vector3? PropPos(int eid) => null;
        public DlRayHit? Ray(Vector3 from, Vector3 to, bool excludePlayers) => null;
        public void Announce(string text, bool big) => Log.Add(new object?[] { "announce", text, big });
        public void PrivateSay(int pid, string text) => Log.Add(new object?[] { "private", pid, text });
        public void Sound(string ev, Vector3 pos, double size, double pitch) => Log.Add(new object?[] { "fx_all", "_c_sound", new object[] { ev, V(pos), size, pitch } });
        public void SndTo(int pid, string ev, double vol) => Log.Add(new object?[] { "snd_to", pid, ev, vol });
        public void Sting(string name, Vector3? pos, double volDb) => Log.Add(new object?[] { "fx_all", "_c_sting", new object[] { name, pos.HasValue ? (object)V(pos.Value) : new[] { "INF", "INF", "INF" }, volDb } });
        public void Fx(string kind, Vector3 pos, double size) => Log.Add(new object?[] { "fx", kind, V(pos), size });
        public void Boom(int id, Vector3 pos, string kind) => Log.Add(new object?[] { "fx_all", "_c_boom", new object[] { id, V(pos), kind } });
        public void Spray(Vector3 pos, Vector3 dir, int vis) => Log.Add(new object?[] { "fx_all", "_c_spray", new object[] { V(pos), V(dir), vis } });
        public void Laser(Vector3 from, Vector3 to) => Log.Add(new object?[] { "fx_all", "_c_laser", new object[] { V(from), V(to) } });
        public void Fax(int id, int ownerEid, Vector3 dir, double t) => Log.Add(new object?[] { "fx_all", "_c_fax", new object[] { id, ownerEid, V(dir), t } });
        public void Nade(int id, Vector3 pos, Vector3 vel, string kind) => Log.Add(new object?[] { "fx_all", "_c_nade", new object[] { id, V(pos), V(vel), kind } });
        public void Board(int w, int k, int pid, int pay) => Log.Add(new object?[] { "fx_all", "_c_board", new object[] { w, k, pid, pay } });
        public void Shot(int pid, Vector3 from, Vector3 to, int vis) => Log.Add(new object?[] { "shot", pid, V(from), V(to), vis });
        public void Earn(int pid, int n) => Log.Add(new object?[] { "earn", pid, n });
        public void Mark(int pid, int k) => Log.Add(new object?[] { "mark", pid, k });
        public void Refuse(int pid, int why, int mag, int fired) => Log.Add(pid == 1 && !Dedicated ? new object?[] { "c_refuse", why, mag, fired } : new object?[] { "rpc", pid, "_c_refuse", why, mag, fired });
        public void Fired(int pid, int n, Vector3 to, int vis) => Log.Add(pid == 1 && !Dedicated ? new object?[] { "c_fired", n, V(to), vis } : new object?[] { "rpc", pid, "_c_fired", n, V(to), vis });
        public void Slap(int pid) => Log.Add(new object?[] { "slap", pid });
        /// <summary>_c_hurt as the exporter logs it: locally on the host (pid 1, not dedicated), else the rpc.</summary>
        public void Hurt(int pid, Vector3 from) => Log.Add(pid == 1 && !Dedicated ? new object?[] { "c_hurt", V(from) } : new object?[] { "rpc", pid, "_c_hurt", V(from), null, null });
        public void Award(int pid, string title, string kind) => Log.Add(new object?[] { "award", pid, title, kind });
        public void EndMatch() => Log.Add(new object?[] { "end_match" });
        public void DoorOpened(int door) => Log.Add(new object?[] { "door", door });
    }

    /// <summary>The exporter's FakeCrowd: damage() pops the next scripted result (none left: 1), kill() erases.</summary>
    public sealed class FakeDlCrowd : IDeadlineCrowd
    {
        readonly List<object?[]> _log;
        public GdDict<int, DlZed> Z { get; } = new GdDict<int, DlZed>();
        public readonly List<int> Results = new List<int>();

        public FakeDlCrowd(List<object?[]> log) { _log = log; }

        public int Alive() => Z.Count;
        /// <summary>The walk grid the hooks test uses (crowd._walk_cell runs the real CrowdSim.WalkCell, card P4-DL-12).</summary>
        public Grid Grid = new Grid();
        public int WalkCell(Vector2 p) => new CrowdSim(null!, Grid, new GodotGlobalRandom(0)).WalkCell(p);
        int _nextId = 1;

        /// <summary>The exporter fake: logs ["spawn", k, entry kind, room, hp, spd], adds {id, k, hp, spd}.</summary>
        public int Spawn(int k, DlEntry entry, double hp, double spd)
        {
            int id = _nextId++;
            _log.Add(new object?[] { "spawn", k, entry.Kind, entry.Room, hp, spd });
            Z[id] = new DlZed { Id = id, K = k, Hp = hp, Spd = spd, X = entry.Pos.X, Z = entry.Pos.Y };
            return id;
        }

        public int Damage(int id, double dmg, Vector2 push, int by, string how, double stun = 0.0)
        {
            _log.Add(new object?[] { "damage", id, dmg, new[] { push.X, push.Y }, by, how, stun });
            if (Results.Count == 0)
                return 1;
            int r = Results[0];
            Results.RemoveAt(0);
            return r;
        }

        public List<int> Blast(Vector2 p, double r, double dmg, double push, int by, string how, double stun = 0.6)
        {
            _log.Add(new object?[] { "blast", new[] { p.X, p.Y }, r, dmg, push, by, how, stun });
            return new List<int>();
        }

        public void Kill(int id, Vector2 push, int by, string how, bool quiet = false)
        {
            _log.Add(new object?[] { "kill", id, new[] { push.X, push.Y }, by, how, quiet });
            Z.Remove(id);
        }
    }

    /// <summary>A rules instance on fakes, as the exporter's composite starts (fresh state, Net.lab "deadline_export",
    /// a dedicated server, the real walk grid).</summary>
    public sealed class DlRig
    {
        public readonly List<object?[]> Log = new List<object?[]>();
        public readonly FakeDlHost Host;
        public readonly FakeDlCrowd Crowd;
        public readonly GodotGlobalRandom Rand = new GodotGlobalRandom(0);
        public readonly DeadlineRules R;

        public DlRig()
        {
            Host = new FakeDlHost(Log);
            Crowd = new FakeDlCrowd(Log);
            R = new DeadlineRules(new DeadlineState(), Host, Crowd, Rand, new Grid());
        }

        public DeadlineState S => R.S;
    }

    public static class DlJson
    {
        public static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public static float[] V2(Vector2 v) => new[] { v.X, v.Y };
        public static Vector3 ToV3(JsonElement a) => new Vector3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());
        public static Vector2 ToV2(JsonElement a) => new Vector2((float)a[0].GetDouble(), (float)a[1].GetDouble());

        /// <summary>A weapon as the exporters write it ({"w", "ammo"[, "res"][, "up"]}; missing keys keep the defaults).</summary>
        public static DlWeapon Weapon(JsonElement d) => new DlWeapon
        {
            W = d.Str("w"),
            Ammo = d.Int("ammo"),
            Res = d.Has("res") && d.Get("res").ValueKind != JsonValueKind.Null ? d.Int("res") : 0,
            Up = d.Has("up") && d.Get("up").ValueKind == JsonValueKind.True,
        };

        /// <summary>The same shape back ({"w", "ammo", "res", "up"}).</summary>
        public static Dictionary<string, object> WeaponOut(DlWeapon w) => new Dictionary<string, object>
        {
            ["w"] = w.W, ["ammo"] = w.Ammo, ["res"] = w.Res, ["up"] = w.Up,
        };

        /// <summary>A coworker as the exporters write it ({"id", "k", "x", "y", "z", "r"[, "yaw"][, "legs"]}).</summary>
        public static DlZed Zed(JsonElement d) => new DlZed
        {
            Id = d.Int("id"),
            K = d.Int("k"),
            X = d.Double("x"),
            Y = d.Double("y"),
            Z = d.Double("z"),
            R = d.Double("r"),
            Yaw = d.Has("yaw") ? d.Double("yaw") : (double?)null,
            Legs = d.Has("legs") ? d.Bool("legs") : (bool?)null,
        };

        public static bool IsNull(JsonElement e, string key) => !e.Has(key) || e.Get(key).ValueKind == JsonValueKind.Null;
    }

}
