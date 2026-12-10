// Grenades in flight (card P4-DL-23's ray half): games/deadline/game.gd _nade_tick / _nade_done / _boom / _knock_players ->
// port/core/Deadline/DeadlineRules.Nades.cs, against golden/deadline_nades (tools/port_export/deadline_nades.gd). The physics
// world is the exporter's scripted box: RayHost answers IDeadlineHost.Ray with the same maths as its _x_ray. The FAX's
// flight (_fax_step) is a logged seam. No other card's helpers are needed (the fake crowd's blast hits nobody, so _earn
// never runs).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    /// <summary>FakeDlHost with the exporter's scripted box world behind Ray().</summary>
    public sealed class RayHost : IDeadlineHost
    {
        readonly FakeDlHost _h;
        public RayHost(FakeDlHost h) { _h = h; }

        static readonly (int Axis, double Value, Vector3 Normal)[] Planes =
        {
            (0, -4.0, new Vector3(1, 0, 0)), (0, 6.0, new Vector3(-1, 0, 0)), (2, -5.0, new Vector3(0, 0, 1)), (2, 7.0, new Vector3(0, 0, -1)),
            (1, 3.2, new Vector3(0, -1, 0)),
        };

        static float At(Vector3 v, int ax) => ax == 0 ? v.X : (ax == 1 ? v.Y : v.Z);

        /// <summary>tools/port_export/deadline_nades.gd _x_ray: the first plane the segment crosses.</summary>
        public DlRayHit? Ray(Vector3 from, Vector3 to, bool excludePlayers)
        {
            double best = -1.0;
            var bn = Vector3.Zero;
            foreach (var pl in Planes)
            {
                double den = (double)At(to, pl.Axis) - At(from, pl.Axis);
                if (den == 0.0)
                    continue;
                double t = (pl.Value - At(from, pl.Axis)) / den;
                if (t >= 0.0 && t <= 1.0 && (best < 0.0 || t < best))
                {
                    best = t;
                    bn = pl.Normal;
                }
            }
            if (best < 0.0)
                return null;
            return new DlRayHit(from + (to - from) * (float)best, bn, false, false, 0);
        }

        public string Lab => _h.Lab;
        public bool Dedicated => _h.Dedicated;
        public bool IsPeer(int pid) => _h.IsPeer(pid);
        public bool IsBot(int pid) => _h.IsBot(pid);
        public bool ShortRounds => _h.ShortRounds;
        public bool HasArg(string arg) => _h.HasArg(arg);
        public IReadOnlyList<DlBody> Players() => _h.Players();
        public DlBody? Body(int pid) => _h.Body(pid);
        public string PNameOf(int pid) => _h.PNameOf(pid);
        public int SpawnProp(Vector3 pos, DlPropSpec data) => _h.SpawnProp(pos, data);
        public void SpawnBot(int pid, Vector3 pos, string name) => _h.SpawnBot(pid, pos, name);
        public bool HasEntity(int eid) => _h.HasEntity(eid);
        public void Despawn(int eid) => _h.Despawn(eid);
        public void Respawn(int pid, Vector3 pos) => _h.Respawn(pid, pos);
        public void Impulse(int pid, int eid, Vector3 imp) => _h.Impulse(pid, eid, imp);
        public void Force(int pid, Vector3 f) => _h.Force(pid, f);
        public void Knock(int pid, double t) => _h.Knock(pid, t);
        public void Slap(int pid) => _h.Slap(pid);
        public void Release(int pid) => _h.Release(pid);
        public void SetEliminated(int pid, bool on) => _h.SetEliminated(pid, on);
        public void SetVelocity(int pid, Vector3 v) => _h.SetVelocity(pid, v);
        public void SetBoost(int pid, double k) => _h.SetBoost(pid, k);
        public void SetButtonMask(int pid, int mask) => _h.SetButtonMask(pid, mask);
        public Vector3? PropPos(int eid) => _h.PropPos(eid);
        public void Announce(string text, bool big) => _h.Announce(text, big);
        public void PrivateSay(int pid, string text) => _h.PrivateSay(pid, text);
        public void Sound(string ev, Vector3 pos, double size, double pitch) => _h.Sound(ev, pos, size, pitch);
        public void SndTo(int pid, string ev, double vol) => _h.SndTo(pid, ev, vol);
        public void Sting(string name, Vector3? pos, double volDb) => _h.Sting(name, pos, volDb);
        public void Fx(string kind, Vector3 pos, double size) => _h.Fx(kind, pos, size);
        public void Boom(int id, Vector3 pos, string kind) => _h.Boom(id, pos, kind);
        public void Spray(Vector3 pos, Vector3 dir, int vis) => _h.Spray(pos, dir, vis);
        public void Laser(Vector3 from, Vector3 to) => _h.Laser(from, to);
        public void Fax(int id, int ownerEid, Vector3 dir, double t) => _h.Fax(id, ownerEid, dir, t);
        public void Nade(int id, Vector3 pos, Vector3 vel, string kind) => _h.Nade(id, pos, vel, kind);
        public void Board(int w, int k, int pid, int pay) => _h.Board(w, k, pid, pay);
        public void Shot(int pid, Vector3 from, Vector3 to, int vis) => _h.Shot(pid, from, to, vis);
        public void Earn(int pid, int n) => _h.Earn(pid, n);
        public void Mark(int pid, int k) => _h.Mark(pid, k);
        public void Refuse(int pid, int why, int mag, int fired) => _h.Refuse(pid, why, mag, fired);
        public void Fired(int pid, int n, Vector3 to, int vis) => _h.Fired(pid, n, to, vis);
        public void Hurt(int pid, Vector3 from) => _h.Hurt(pid, from);
        public void Award(int pid, string title, string kind) => _h.Award(pid, title, kind);
        public void EndMatch() => _h.EndMatch();
        public void DoorOpened(int door) => _h.DoorOpened(door);
    }

    public sealed class NadeSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public readonly List<DlLure> Lures = new List<DlLure>();
        public NadeSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override bool FaxStep(DlNade nd)
        {
            _log.Add(new object?[] { "fax_step", nd.Id, nd.T });
            return nd.T >= 1.6;
        }
        public override List<DlLure> CrowdLures() => Lures;
    }

    public class DeadlineNadesTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_nades", "sessions", item =>
        {
            var log = new List<object?[]>();
            var fake = new FakeDlHost(log);
            var crowd = new FakeDlCrowd(log);
            var r = new DeadlineRules(new DeadlineState(), new RayHost(fake), crowd, new SmuckoDome.Core.Rng.GodotGlobalRandom(0), new Grid());
            var seams = new NadeSeams(r, log);
            r.Seams = seams;
            var s = r.S;
            foreach (var row in item.In.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                var b = fake.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                b.Mass = row.Double("mass");
                b.Eliminated = row.Bool("eliminated");
                s.Pl[pid] = new DlPlayer();
            }
            foreach (var n in item.In.Get("nades").EnumerateArray())
            {
                var nd = new DlNade
                {
                    Id = n.Int("id"), Pos = DlJson.ToV3(n.Get("pos")), Vel = DlJson.ToV3(n.Get("vel")), Kind = n.Str("kind"), By = n.Int("by"),
                    Up = n.Bool("up"),
                };
                if (nd.Kind == "fax")
                {
                    nd.Dir = new Vector2(1f, 0f);
                    nd.Dmg = 100.0;
                }
                r.Nades.Add(nd);
            }
            var steps = new List<object>();
            for (int tick = 0; tick < 960; tick++)
            {
                if (r.Nades.Count == 0)
                    break;
                s.Now += 1.0 / 60.0;
                r.NadeTick(1.0 / 60.0);
                if (log.Count == 0 && tick % 20 != 0)
                    continue;
                steps.Add(new Dictionary<string, object>
                {
                    ["tick"] = tick,
                    ["nades"] = r.Nades.Select(nd => new object[] { nd.Id, DlJson.V3(nd.Pos), DlJson.V3(nd.Vel), nd.T, nd.Rest, nd.Lured ?? -1.0, nd.Booms }).ToList(),
                    ["lures"] = seams.Lures.Select(l => new object[] { DlJson.V2(l.Pos), l.R, l.T, l.Kind }).ToList(),
                    ["log"] = log.ToList(),
                });
                log.Clear();
            }
            return new Dictionary<string, object>
            {
                ["steps"] = steps, ["blame"] = s.Pl.Select(kv => new object[] { kv.Key, kv.Value.Blame }).ToList(),
            };
        });
    }
}
