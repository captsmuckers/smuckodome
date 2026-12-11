using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Codec = SmuckoDome.Core.Paintball.PaintballCodec;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Card P4-PB-12 on S-SHOOT: paintball.gd:832-1019 _muzzle, rtt_ms, _fire, paint_ray, shoot. A person's shot is their
    /// camera ray (the tick's InputFrame.CamOrigin + Aim, trusted within PlayerBody.CamOriginMax of the body), wobbled by the
    /// shot's seeded roll (WeaponFeel.ShotRng: the shooter's client draws the same), tested against the other bodies
    /// rewound by that shooter's round trip (Core's history, Guns.HistAt; <see cref="RttTracker"/>), then the marker's own
    /// line from the muzzle to that point stops at cover right in front of it. Paint stops on layer 1 only (the world:
    /// walls, props); player-only walls and world-button picks let it through. (aim_shot 2851-2902 is the lobby toys'
    /// arcing aim: it goes with the lobby, not here.)
    /// </summary>
    public sealed partial class PaintballMode : IPbFire
    {
        /// <summary>paintball.gd:99 _roll: the shot being fired, [pid, its number] (seeds its spread).</summary>
        int _rollPid = -1, _rollN;
        readonly GodotRng _rng = new GodotRng(DateTime.Now.Ticks);
        /// <summary>(labs) [pid, shot number, pellet, WeaponFeel.DevOf offset] of the seeded shots.</summary>
        public readonly List<(int Pid, int N, int K, Vec2 Dev)> DevLog = new List<(int, int, int, Vec2)>();
        /// <summary>labs: pid -&gt; fake round trip (ms).</summary>
        public readonly Dictionary<int, double> LabRttMs = new Dictionary<int, double>();
        /// <summary>labs: off to show the miss.</summary>
        public bool LagComp = true;
        /// <summary>(labs) where every pellet ended when set.</summary>
        public List<Vec3>? LabEnds;

        /// <summary>paintball.gd:834-836 _muzzle.</summary>
        public static Vec3 Muzzle(PlayerBody p)
        {
            var f = p.AimFlat;
            return p.Position + Vec3.UnitY * 0.35f + f * 0.45f + f.Cross(Vec3.UnitY) * 0.28f;
        }

        /// <summary>paintball.gd:839-849 rtt_ms (the game's own measure: FishNet has none per connection).</summary>
        public double RttMs(int pid)
        {
            if (LabRttMs.TryGetValue(pid, out var ms))
                return ms;
            if (pid == 1 || !Game.Roster.Players.Has(pid))
                return 0.0;
            return Rtt.Of(pid) * 1000.0;
        }

        List<int> PlayerEids()
        {
            var r = new List<int>();
            foreach (var q in Players())
                r.Add(q.Eid);
            return r;
        }

        /// <summary>paintball.gd:858-897 _fire: one trigger pull, damage per body (pellets add up), one hit marker.</summary>
        void IPbFire.Fire(PbBody pb, PbPlayer s, GunStats wd)
        {
            FlushOut();
            var p = PlayerOf(pb.Pid);
            if (p == null)
                return;
            int pid = p.PeerId;
            s.Cd = s.Cd + wd.Cd;
            s.Mag = s.Mag - 1;
            s.Fired = s.Fired + 1;
            var v = p.Velocity;
            double hv = new Vec2(v.X, v.Z).Length();
            double spreadDeg = Guns.Spread(s.W, s.AdsK ?? (s.Ads ? 1.0 : 0.0), s.Crouch, hv, Math.Abs(v.Y) > 2.5, s.Sprint, s.Bloom);
            s.Bloom = Math.Min(wd.BloomMax, s.Bloom + wd.Bloom);
            s.Bt = S.Clock;
            S.ShotsFired += 1;
            _rollPid = pid;
            _rollN = s.Fired;
            var res = Shoot(p, spreadDeg, wd, S.Clock - (LagComp ? Guns.RewindFor(RttMs(pid)) : 0.0));
            _rollPid = -1;
            p.ApplyCentralImpulse(-p.AimFlat * (float)(wd.Push * 4.0));
            double total = 0.0;
            bool kill = false, head = false;
            var at = Vec3.Zero;
            foreach (var kv in res)
            {
                var q = kv.Key;
                var r = kv.Value;
                if (!q.Valid || IsOut(q.PeerId))
                    continue;
                if (q.Team == p.Team)
                {
                    q.ApplyCentralImpulse(r.Dir * 30.0f);
                    S.Ff[pid] = S.Ff.Get(pid, 0) + 1;
                    continue;
                }
                total += r.Dmg;
                head = head || r.Head;
                at = r.P;
                R.Damage(S, S.Bodies[q.PeerId], S.Bodies[pid], r.Dmg, r.Dir, r.Head, wd, Game.Rng);
                FlushOut();
                kill = kill || IsOut(q.PeerId);
            }
            if (total > 0.0)
            {
                Codec.HitMark(S, pid, (int)GdMath.RoundI(total), head, kill, at);
                RunLog();
            }
        }

        public sealed class ShotRes
        {
            public double Dmg;
            public bool Head;
            public Vec3 P;
            public Vec3 Dir;
        }

        /// <summary>paintball.gd:910-914 paint_ray: layer 1 only, the bodies left out.</summary>
        RayHit? PaintRay(Vec3 a, Vec3 b, List<int> exclude) => Game.Physics.Ray(a, b, 1u, exclude);

        /// <summary>
        /// paintball.gd:921-1016 shoot: the pellets of one shot, with the other bodies where they were at server time tAt.
        /// Every pellet goes down the camera ray (with spread) to what the crosshair points at, then from the marker to
        /// that point; the nearest body on the way takes the paint. Queues a tracer per pellet. Public for the labs.
        /// </summary>
        public Dictionary<PlayerBody, ShotRes> Shoot(PlayerBody p, double spreadDeg, GunStats wd, double tAt)
        {
            var rids = PlayerEids();
            Game.Inputs.TryGetValue(p.PeerId, out var inp);
            var cam = p.Position + Vec3.UnitY * 0.55f;
            var o = inp.CamOrigin;
            if (o.IsFinite() && o.DistanceTo(p.Position) <= PlayerBody.CamOriginMax)
                cam = o;
            var aim = inp.Aim.Length() > 0.1f ? inp.Aim : p.Aim;
            aim = aim.Length() > 0.1f ? Vec3.Normalize(aim) : p.AimFlat;
            var af = new Vec3(aim.X, 0, aim.Z);
            var muzzle = p.Position + Vec3.UnitY * 0.35f;
            if (af.Length() > 0.05f)
            {
                af = Vec3.Normalize(af);
                muzzle += af * 0.45f + af.Cross(Vec3.UnitY) * 0.28f;
            }
            var bodies = new List<(PlayerBody Q, Vec3 Pos, Vec3 Up, bool Crouch, bool Big)>();
            foreach (var q in Players())
            {
                if (q == p || IsOut(q.PeerId))
                    continue;
                var smp = S.Hist.Has(q.PeerId) ? Guns.HistAt(S.Hist[q.PeerId], tAt) : null;
                var pos = smp != null ? smp.Pos : q.Position;
                var up = smp != null ? smp.Up : q.Up;
                bool cr = smp != null && smp.Crouch;
                bodies.Add((q, pos, up, cr, q.Team >= 0 && q.Team < 2 && S.HeadT[q.Team] > 0.0));
            }
            var outRes = new Dictionary<PlayerBody, ShotRes>();
            double rng = wd.Range;
            string wname = Ps(p.PeerId).W;
            bool seeded = _rollPid == p.PeerId;
            for (int k = 0; k < wd.Pellets; k++)
            {
                // (the shot's own seeded roll: the shooter's client draws its ball down the same line)
                var d = Guns.Cone(aim, spreadDeg, seeded ? WeaponFeel.ShotRng(_rollPid, _rollN, k) : _rng);
                if (Lab != "" && seeded)
                {
                    DevLog.Add((p.PeerId, _rollN, k, WeaponFeel.DevOf(aim, d)));
                    if (DevLog.Count > 256)
                        DevLog.RemoveAt(0);
                }
                if (S.Wind != Vec3.Zero)
                    d = Vec3.Normalize(d + S.Wind * 0.004f);   // the leaf blower makes paint drift
                // 1) the camera ray: what's under the crosshair (skip anything between the camera and you)
                float skip = Math.Max(0f, (p.Position - cam).Dot(d) - 0.6f);
                var c0 = cam + d * skip;
                var c1 = cam + d * (float)rng;
                var wh = PaintRay(c0, c1, rids);
                var target = wh is RayHit w0 ? w0.Position : c1;
                double bestT = wh == null ? 1.0 : c0.DistanceTo(target) / c0.DistanceTo(c1);
                bool onBody = false;
                foreach (var bd in bodies)
                {
                    var h = ShotGeom.CapsuleHit(c0, c1, bd.Pos, bd.Up, bd.Crouch, bd.Big);
                    if (h is BodyHit bh && bh.T < bestT)
                    {
                        bestT = bh.T;
                        target = bh.P;
                        onBody = true;
                    }
                }
                // 2) from the marker to that point: cover right in front of you still blocks it
                var dir = Vec3.Normalize(target - muzzle);
                var end = target + dir * 0.3f;
                var wh2 = PaintRay(muzzle, end, rids);
                var hitPos = wh2 is RayHit w2 ? w2.Position : target;
                var normal = wh2 is RayHit w2n ? w2n.Normal : (wh is RayHit w1n ? w1n.Normal : Vec3.Zero);
                var segEnd = wh2 is RayHit w2e ? w2e.Position : end;
                PlayerBody? victim = null;
                double vt = 2.0;
                bool vhead = false;
                var vp = Vec3.Zero;
                foreach (var bd in bodies)
                {
                    var h = ShotGeom.CapsuleHit(muzzle, segEnd, bd.Pos, bd.Up, bd.Crouch, bd.Big);
                    if (h is BodyHit bh && bh.T < vt)
                    {
                        vt = bh.T;
                        victim = bd.Q;
                        vhead = bh.Head;
                        vp = bh.P;
                    }
                }
                IEntity? coll = null;
                if (victim != null)
                {
                    hitPos = vp;
                    normal = -dir;
                }
                else if (wh2 is RayHit c2)
                    coll = c2.Entity;
                else if (wh is RayHit c1h && !onBody)
                    coll = c1h.Entity;
                int eid = 0;
                if (victim != null)
                {
                    eid = victim.Eid;
                    double dmg = Guns.Damage(wname, muzzle.DistanceTo(hitPos), vhead);
                    if (!outRes.TryGetValue(victim, out var r))
                        outRes[victim] = r = new ShotRes { P = hitPos, Dir = dir };
                    r.Dmg += dmg;
                    r.Head = r.Head || vhead;
                    if (vhead && victim.Team >= 0 && victim.Team < 2 && S.HeadT[victim.Team] > 0.0)
                        BigHeadHits += 1;
                }
                else if (coll is EntityBase ce && ce.Valid && !(ce is PlayerBody))
                {
                    if (Dog != null && ce == Dog)
                        DogHit(p.PeerId, "paint");
                    else if (!ce.Freeze)
                        ce.ApplyImpulseAt(dir * (float)(wd.Push * 1.5), hitPos);
                    if (ce.Valid)
                        eid = ce.Eid;
                }
                var local = Vec3.Zero;
                if (eid != 0)
                {
                    var ent = EntOf(eid);
                    if (ent != null)
                        local = Vec3.Transform(hitPos - ent.Position, System.Numerics.Quaternion.Inverse(ent.Rotation));   // (to_local)
                    else
                        eid = 0;
                }
                LabEnds?.Add(hitPos);
                Codec.QueueTracer(_tr, muzzle, hitPos, normal, p.Team, Array.IndexOf(Guns.Ids, wname), p.Eid, eid, local,
                    victim != null && vhead, wh == null && wh2 == null && victim == null);
            }
            return outRes;
        }
    }
}
