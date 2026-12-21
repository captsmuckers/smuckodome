using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Cards P4-DL-39/40: the engine half of shooting (game.gd:1554-1576 melee target / melee, 1683-1722 cone / club,
    /// 1834-1994 muzzle, cam_dir, aim assist, shoot_line, 2079-2159 history / view lag / camera trust, 2209-2440 shot
    /// blast, cam_shot, laser, shred, fax) on S-SHOOT: a person's shot is their camera ray (InputFrame.CamOrigin + Aim,
    /// trusted near the body), wobbled by the shot's seeded roll (the client draws the same), tested against the
    /// coworkers as that shooter saw them (Core ZHistory rewound by <see cref="ViewLag"/>: one crowd packet plus the
    /// round trip from <see cref="RttTracker"/>), stopped by walls and the ceilings (Core CeilClip) and by a wall right at
    /// the muzzle. Bots have no camera: their flat aim with a little assist.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        /// <summary>(labs) the last person's shot, and every person's hit: [id, head?, t].</summary>
        public readonly GdDict<string, object?> LastShot = new GdDict<string, object?>();
        public readonly List<(int Id, bool Head, double T)> ShotLog = new List<(int, bool, double)>();
        public readonly List<int> BlastLog = new List<int>();
        /// <summary>(labs) [pid, shot number, ray, WeaponFeel.DevOf offset] of the people's seeded rays.</summary>
        public readonly List<(int Pid, int N, int K, Vec2 Dev)> DevLog = new List<(int, int, int, Vec2)>();
        readonly Dictionary<int, (double T, int St)> _camOk = new Dictionary<int, (double, int)>();
        public int Heads;

        static Vec2 Flat(Vec3 v) => new Vec2(v.X, v.Z);

        /// <summary>game.gd:2093-2098 _view_lag: how far back a person's view of the coworkers is.</summary>
        public double ViewLag(int pid)
        {
            bool hostLocal = pid == 1 && !Game.Roster.Dedicated;
            double rtt = pid != 1 && Game.Roster.Players.Has(pid) ? Rtt.Of(pid) : 0.0;
            return LagRewind.ViewLag(rtt, CrowdTables.SendHz, DeadlineTables.ZhistT, hostLocal);
        }

        DlZed Seen(DlZed d, double lag) => R.ZHist.Seen(d, lag, S.Now);

        /// <summary>game.gd:2137-2159 _cam_state: 1 trusted camera, 0 none (a bot), -1 untrusted (blocked shot).</summary>
        public int CamState(DlBody p)
        {
            if (_camOk.TryGetValue(p.Pid, out var c) && c.T == S.Now)
                return c.St;
            int st = 0;
            if (p.Cam is Vec3 co)
            {
                var pivot = p.Pos + new Vec3(0, 0.9f, 0);
                st = 1;
                if (co.DistanceTo(pivot) > DeadlineTables.CamTrust)
                    st = -1;
                else if (WorldRay(pivot, co, true) is DlRayHit hit && !(hit.Rigid && !hit.Frozen) && hit.Pos.DistanceTo(co) > 0.3f)
                    st = -1;   // (a static wall between your head and your camera: the rig never puts it there)
            }
            else if (Game.Inputs.TryGetValue(p.Pid, out var inp) && inp.CamOrigin.IsFinite() && !R.IsBot(p.Pid))
                st = -1;   // (sent one, but the body threw it out as too far)
            _camOk[p.Pid] = (S.Now, st);
            return st;
        }

        /// <summary>game.gd:1554-1567 _melee_target: the nearest coworker in reach in front (as the shooter saw them).</summary>
        int MeleeTarget(DlBody p)
        {
            var o = Flat(p.Pos);
            var f = Flat(p.AimFlat).Normalized();
            int best = 0;
            double bd = 1e9;
            double lag = R.Predicts(p.Pid) ? ViewLag(p.Pid) : 0.0;
            foreach (var kv in Crowd.Z)
            {
                var d = Seen(kv.Value, lag);
                var rel = new Vec2((float)d.X, (float)d.Z) - o;
                double dist = rel.Length();
                if (dist < 1.35 + d.R && dist > 0.01 && f.AngleTo(rel / (float)dist) < GdMath.DegToRad(70.0) && dist < bd)
                {
                    bd = dist;
                    best = kv.Key;
                }
            }
            return best;
        }

        void Melee(DlBody p, DlPlayer s, int id)
        {
            s.Cd = 0.45;
            var d = Crowd.Z[id];
            var dir = (new Vec2((float)d.X, (float)d.Z) - Flat(p.Pos)).Normalized();
            R.Hit(p.Pid, id, 90.0, dir * 6.0f, "melee", 0.7);
            FxAllSound("slap", new Vec3((float)d.X, 1.2f, (float)d.Z), 0.9, 0.9, 0);
        }

        /// <summary>game.gd:1683-1704 _cone (flamethrower, sonic): everything in front within range and angle.</summary>
        void Cone(DlBody p, double rng, double deg, double dmg, double push, double stun, string how, int vis)
        {
            var o = Flat(p.Pos);
            var f = Flat(p.AimFlat).Normalized();
            PlayerOf(p.Pid)!.Facing = new Vec3(f.X, 0, f.Y);
            foreach (int id in Crowd.Z.Keys())
            {
                if (!Crowd.Z.ContainsKey(id))
                    continue;
                var d = Crowd.Z[id];
                var rel = new Vec2((float)d.X, (float)d.Z) - o;
                double dist = rel.Length();
                if (dist < rng + d.R && dist > 0.05 && Math.Abs(f.AngleTo(rel / (float)dist)) < GdMath.DegToRad(deg))
                    R.Hit(p.Pid, id, dmg, rel / (float)dist * (float)push, how, stun);
            }
            foreach (var q in _bodyList)
            {
                if (q.Pid == p.Pid || q.Eliminated)
                    continue;
                var rel2 = Flat(q.Pos) - o;
                double dist2 = rel2.Length();
                if (dist2 < rng * 0.8 && dist2 > 0.05 && Math.Abs(f.AngleTo(rel2 / (float)dist2)) < GdMath.DegToRad(deg))
                    PlayerOf(q.Pid)?.ApplyCentralForce(new Vec3(rel2.X, 0, rel2.Y) / (float)dist2 * (float)(push * q.Mass * 6.0));
            }
            if ((int)(S.Now * 10.0) % 2 == 0)
                R.Host.Spray(Muzzle(p), new Vec3(f.X, 0, f.Y), vis);
        }

        /// <summary>game.gd:1708-1722 _club: a wide swing, up to 3 coworkers.</summary>
        void Club(DlBody p, double dmg, double push)
        {
            var o = Flat(p.Pos);
            var f = Flat(p.AimFlat).Normalized();
            int n = 0;
            foreach (int id in Crowd.Z.Keys())
            {
                if (n >= 3 || !Crowd.Z.ContainsKey(id))
                    continue;
                var d = Crowd.Z[id];
                var rel = new Vec2((float)d.X, (float)d.Z) - o;
                double dist = rel.Length();
                if (dist < 2.1 + d.R && dist > 0.05 && Math.Abs(f.AngleTo(rel / (float)dist)) < GdMath.DegToRad(80.0))
                {
                    R.Hit(p.Pid, id, dmg, rel / (float)dist * (float)push, "melee", 1.2);
                    n++;
                }
            }
            var pb = PlayerOf(p.Pid);
            if (pb != null)
                pb.SlapAnim = 0.25;
            p.SlapAnim = 0.25;
            FxAllSound(n > 0 ? "slap" : "kart_skid", p.Pos, 1.0, 0.7, 0);
        }

        /// <summary>game.gd:1727-1728 _muzzle.</summary>
        public static Vec3 Muzzle(DlBody p) => p.Pos + new Vec3(0, 0.35f, 0) + p.AimFlat * 0.45f;

        /// <summary>game.gd:1835-1867 _cam_dir: where the crosshair points, flat (bots: their flat aim).</summary>
        Vec2 CamDir(DlBody p, Vec3 o)
        {
            var f = Flat(p.AimFlat).Normalized();
            if (CamState(p) <= 0 || !(p.Cam is Vec3 co))
                return f;
            var a = p.Aim.Normalized();
            double far = 60.0;
            if (WorldRay(co, co + a * (float)far, true) is DlRayHit hit)
                far = co.DistanceTo(hit.Pos);
            var c2 = Flat(co);
            var a2 = Flat(a);
            double al = a2.Length();
            if (al > 0.05)
            {
                var ad = a2 / (float)al;
                foreach (var kv in Crowd.Z)
                {
                    var d = kv.Value;
                    var rel = new Vec2((float)d.X, (float)d.Z) - c2;
                    double along = rel.Dot(ad);
                    if (along <= 0.0 || Math.Abs(rel.X * ad.Y - rel.Y * ad.X) > d.R + 0.1)
                        continue;
                    double t = along / al;
                    if (t >= far)
                        continue;
                    double y = co.Y + a.Y * t - d.Y;
                    if (y > -0.2 && y < 1.9 * CrowdTables.Kinds[d.K].Scale)
                        far = t;
                }
            }
            var tgt = co + a * (float)far;
            var v = new Vec2(tgt.X - o.X, tgt.Z - o.Z);
            if (v.Length() < 0.8f || v.Normalized().Dot(f) < 0.2f)
                return f;
            return v.Normalized();
        }

        /// <summary>game.gd:1872-1898 _aim: aim assist toward a coworker in sight within `deg` (bots).</summary>
        Vec2 AimAssist(DlBody p, Vec3 o, double deg = 10.0, double rng = 24.0)
        {
            var f = CamDir(p, o);
            if (CamState(p) > 0)
                deg = Math.Min(deg, 3.0);
            var best = f;
            double ba = GdMath.DegToRad(deg);
            var o2 = Flat(o);
            foreach (var kv in Crowd.Z)
            {
                var d = kv.Value;
                var rel = new Vec2((float)d.X, (float)d.Z) - o2;
                double dist = rel.Length();
                if (dist < 0.3 || dist > rng)
                    continue;
                double a = f.AngleTo(rel / (float)dist);
                if (Math.Abs(a) >= ba)
                    continue;
                if (WorldRay(o, new Vec3((float)d.X, o.Y, (float)d.Z), true) is DlRayHit hit && !(hit.Rigid && !hit.Frozen))
                    continue;
                ba = Math.Abs(a);
                best = rel / (float)dist;
            }
            return best;
        }

        /// <summary>game.gd:1931-1993 _shoot_line: the hitscan line (a person's: <see cref="CamShot"/>). Returns the end.</summary>
        Vec3 ShootLine(DlBody p, double dmg, double push, int pierce, int vis, double rng, double spread)
        {
            R.ShotVoid = false;
            int cst = CamState(p);
            if (cst > 0)
                return CamShot(p, dmg, push, pierce, vis, rng, spread);
            var o = Muzzle(p);
            if (cst < 0)
            {
                R.ShotVoid = true;
                if (Lab != "")
                {
                    LastShot.Clear();
                    LastShot["blocked"] = true;
                }
                return o;
            }
            var dir = AimAssist(p, o, R.IsBot(p.Pid) ? 10.0 : 0.0);
            if (spread > 0.0)
                dir = dir.Rotated(Game.Rng.RandfRange(-spread, spread));
            var pb = PlayerOf(p.Pid);
            if (pb != null)
                pb.Facing = new Vec3(dir.X, 0, dir.Y);
            var o2 = Flat(o);
            double wall = rng;
            var d3 = new Vec3(dir.X, 0, dir.Y);
            if (Game.Physics.Ray(o, o + d3 * (float)rng, 1u, PlayerEids()) is RayHit hit)
            {
                wall = o.DistanceTo(hit.Position);
                if (hit.Entity is PropBody pr && !pr.Freeze)
                    pr.ApplyImpulseAt(d3 * 3.0f, hit.Position);
            }
            var cands = new List<(double Along, int Id)>();
            foreach (var kv in Crowd.Z)
            {
                var d = kv.Value;
                var rel = new Vec2((float)d.X, (float)d.Z) - o2;
                double along = rel.Dot(dir);
                if (along < 0.0 || along > wall)
                    continue;
                if (Math.Abs(rel.X * dir.Y - rel.Y * dir.X) < d.R + 0.12)
                    cands.Add((along, kv.Key));
            }
            cands.Sort((a, b) => a.Along.CompareTo(b.Along));
            var end = o + d3 * (float)wall;
            int n = 0;
            foreach (var c in cands)
            {
                if (n >= pierce)
                    break;
                var d = Crowd.Z[c.Id];
                end = new Vec3((float)d.X, o.Y, (float)d.Z);
                if (R.Headshot(p, d))
                {
                    Heads++;
                    R.Hit(p.Pid, c.Id, dmg * DeadlineTables.HeadX, dir * (float)push, "head", 0.15);
                }
                else
                    R.Hit(p.Pid, c.Id, dmg, dir * (float)push, "gun", 0.15);
                n++;
            }
            ShotFx(R.EchoSkip, o, end, vis);
            return end;
        }

        /// <summary>game.gd:2249-2335 _cam_shot: a person's camera ray is THE shot.</summary>
        Vec3 CamShot(DlBody p, double dmg, double push, int pierce, int vis, double rng, double spread)
        {
            var o = Muzzle(p);
            var co = p.Cam!.Value;
            SmuckoDome.Core.Rng.GodotRng? roll = null;
            int sn = 0, sk = 0;
            if (R.SRoll != null && R.SRoll[0] == p.Pid)
            {
                sn = R.SRoll[1];
                sk = R.SRoll[2];
                roll = WeaponFeel.ShotRng(R.SRoll[0], R.SRoll[1], R.SRoll[2]);
                R.SRoll[2] += 1;
            }
            var a0 = p.Aim.Normalized();
            var a = roll != null ? ShotGeom.Wobble(a0, spread, roll) : DeadlineHits.Wobble(a0, spread, null, Game.Rng);
            if (Lab != "" && roll != null)
            {
                DevLog.Add((p.Pid, sn, sk, WeaponFeel.DevOf(a0, a)));
                if (DevLog.Count > 256)
                    DevLog.RemoveAt(0);
            }
            double t0 = Math.Max(0.0, (o - co).Dot(a) - 0.2);
            double t1 = t0 + rng;
            double wall = t1;
            var hit = WorldRay(co + a * (float)t0, co + a * (float)t1, true);
            if (hit != null)
                wall = co.DistanceTo(hit.Pos);
            double roof = DeadlineHits.CeilClip(co, a, t0, wall);
            bool roofed = roof < wall - 0.001;
            if (roofed)
            {
                wall = roof;
                hit = null;
            }
            double lag = ViewLag(p.Pid);
            var cands = new List<(double T, int Id, bool Head)>();
            foreach (var kv in Crowd.Z)
            {
                var d = Seen(kv.Value, lag);
                if (DeadlineHits.RayZombie(co, a, d) is ZedHit zr && zr.T >= t0 && zr.T <= wall)
                    cands.Add((zr.T, kv.Key, zr.Head));
            }
            cands.Sort((x, y) => x.T.CompareTo(y.T));
            var tgt = co + a * (float)(cands.Count > 0 ? cands[0].T : wall);
            var mh = WorldRay(o, tgt, true);
            if (Lab != "")
            {
                LastShot.Clear();
                LastShot["co"] = co;
                LastShot["a"] = a;
                LastShot["wall"] = GdMath.Snapped(wall, 0.01);
                LastShot["roof"] = roofed;
                LastShot["cands"] = (long)cands.Count;
                LastShot["t0"] = GdMath.Snapped(t0, 0.01);
                LastShot["lag"] = lag;
            }
            if (mh is DlRayHit m && o.DistanceTo(m.Pos) < DeadlineTables.MuzzleBlock && m.Pos.DistanceTo(tgt) > 0.3f)
            {
                ShotFx(R.EchoSkip, o, m.Pos, vis);
                if (Lab != "")
                    LastShot["end"] = m.Pos;
                return m.Pos;
            }
            var dir3 = tgt - o;
            var dir = Flat(dir3).Length() > 0.05f ? Flat(dir3).Normalized() : Flat(p.AimFlat).Normalized();
            var pb = PlayerOf(p.Pid);
            if (pb != null)
                pb.Facing = new Vec3(dir.X, 0, dir.Y);
            if (hit is DlRayHit h && cands.Count == 0 && h.Rigid && !h.Frozen && Game.Entities.TryGetValue(h.Eid, out var he) && he is EntityBase eb)
                eb.ApplyImpulseAt(a * 3.0f, h.Pos);
            var end = tgt;
            int n = 0;
            foreach (var c in cands)
            {
                if (n >= pierce)
                    break;
                if (!Crowd.Z.ContainsKey(c.Id))
                    continue;
                end = co + a * (float)c.T;
                if (Lab != "")
                    ShotLog.Add((c.Id, c.Head, c.T));
                if (c.Head)
                {
                    Heads++;
                    R.Hit(p.Pid, c.Id, dmg * DeadlineTables.HeadX, dir * (float)push, "head", 0.15);
                }
                else
                    R.Hit(p.Pid, c.Id, dmg, dir * (float)push, "gun", 0.15);
                n++;
            }
            ShotFx(R.EchoSkip, o, end, vis);
            if (Lab != "")
                LastShot["end"] = end;
            return end;
        }

        /// <summary>game.gd:2209-2245 _shot_blast: rocket / coffee, only on coworkers in sight of the blast's middle.</summary>
        void ShotBlast(DlBody p, Vec3 end, double r, double dmg, double push, string how, double stun)
        {
            if (R.ShotVoid)
                return;
            double floorY = end.Y >= Floor.BalconyY - 0.2 && OnBalcony(end) ? Floor.BalconyY : 0.0;
            if (end.Y - floorY > DeadlineTables.BlastHigh)
                return;
            var m = Muzzle(p);
            var back = m - end;
            var c = back.Length() > 0.01f ? end + back.Normalized() * Math.Min(0.35f, back.Length()) : end;
            var c2 = Flat(c);
            foreach (int id in Crowd.Z.Keys())
            {
                if (!Crowd.Z.ContainsKey(id))
                    continue;
                var d = Crowd.Z[id];
                var q = new Vec2((float)d.X, (float)d.Z);
                double dd = q.DistanceTo(c2);
                if (dd >= r + d.R || Math.Abs(d.Y + 0.8 - c.Y) > r + 1.0)
                    continue;
                bool walled = true;
                foreach (double hy in new[] { Math.Clamp(c.Y, d.Y + 0.3, d.Y + 2.2), d.Y + Floor.WallH - 0.25 })
                {
                    double ty = d.Y + (hy < d.Y + 2.25 ? 0.9 : Floor.WallH - 0.25);
                    var h = WorldRay(new Vec3(c.X, (float)hy, c.Z), new Vec3((float)d.X, (float)ty, (float)d.Z), true);
                    if (h == null || (h.Rigid && !h.Frozen))
                    {
                        walled = false;
                        break;
                    }
                }
                if (walled)
                    continue;
                var dir = dd > 0.01 ? (q - c2).Normalized() : new Vec2(1, 0);
                Crowd.Damage(id, dmg, dir * (float)(push * (1.0 - 0.5 * dd / (r + d.R))), p.Pid, how, stun);
                if (Lab != "")
                    BlastLog.Add(id);
            }
        }

        static bool OnBalcony(Vec3 v) => v.X > Floor.BalconyLo.X && v.X < Floor.BalconyHi.X && v.Z > Floor.BalconyLo.Y && v.Z < Floor.BalconyHi.Y;

        /// <summary>game.gd:2350-2370 _laser: coworkers near the red dot chase it.</summary>
        void Laser(DlBody p)
        {
            var o = Muzzle(p);
            var dir = p.Aim;
            if (dir.Y > -0.05f)
                dir.Y = -0.12f;
            dir = dir.Normalized();
            var to = o + dir * 20.0f;
            if (to.Y < 0.0f)
                to = o + dir * (o.Y / -dir.Y);
            if (WorldRay(o, to, true) is DlRayHit h)
                to = h.Pos;
            Crowd.Lures.Add(new DlLure { Pos = Flat(to), R = 7.0, T = 0.25, Kind = "laser" });
            if ((int)(S.Now * 10.0) % 2 == 0)
                R.Host.Laser(o, to);
        }

        /// <summary>game.gd:2374-2393 _shred: whatever touches it, overheats after 8 s.</summary>
        void Shred(DlBody p, DlPlayer s, double dmg, double push)
        {
            s.Heat += 0.1;
            s.HeatAt = S.Now;
            if (s.Heat >= 8.0)
            {
                s.Heat = 0.0;
                s.HeatLock = S.Now + 4.0;
                return;
            }
            var o = Flat(p.Pos);
            var f = Flat(p.AimFlat).Normalized();
            foreach (int id in Crowd.Z.Keys())
            {
                if (!Crowd.Z.ContainsKey(id))
                    continue;
                var d = Crowd.Z[id];
                var rel = new Vec2((float)d.X, (float)d.Z) - o;
                double dist = rel.Length();
                if (dist < 1.5 + d.R && dist > 0.05 && Math.Abs(f.AngleTo(rel / (float)dist)) < GdMath.DegToRad(55.0))
                    R.Hit(p.Pid, id, dmg, rel / (float)dist * (float)push, "melee", 0.2);
            }
            if ((int)(S.Now * 10.0) % 3 == 0)
                R.Host.Spray(Muzzle(p), new Vec3(f.X, 0.3f, f.Y), 1);
        }

        /// <summary>game.gd:2406-2416 _throw_fax.</summary>
        void ThrowFax(DlBody p, double dmg, bool up)
        {
            S.ShotN += 1;
            var f = Flat(p.AimFlat).Normalized();
            R.Nades.Add(new DlNade { Id = S.ShotN, Kind = "fax", By = p.Pid, Dir = f, T = 0.0, Dmg = dmg, Pos = p.Pos, Vel = Vec3.Zero, Up = up, Rest = false });
            R.Host.Fax(S.ShotN, p.Eid, new Vec3(f.X, 0, f.Y), 1.6);
        }

        /// <summary>game.gd:2420-2440 _fax_step: out and home, hitting what it passes (once per half).</summary>
        bool FaxStep(DlNade nd)
        {
            var pb = PlayerOf(nd.By);
            const double T = 1.6;
            if (pb == null || nd.T >= T)
                return true;
            double f = nd.T / T;
            double dist = Math.Sin(f * Math.PI) * (!nd.Up ? 9.0 : 13.0);
            var at = Flat(pb.Position) + nd.Dir * (float)(0.6 + dist);
            int half = f < 0.5 ? 0 : 1;
            foreach (int id in Crowd.Z.Keys())
            {
                if (!Crowd.Z.ContainsKey(id))
                    continue;
                var d = Crowd.Z[id];
                string key = id + "_" + half;
                if (nd.Hit.Contains(key))
                    continue;
                if (new Vec2((float)d.X, (float)d.Z).DistanceTo(at) < d.R + 0.6)
                {
                    nd.Hit.Add(key);
                    R.Hit(nd.By, id, nd.Dmg, nd.Dir * (half == 0 ? 7.0f : -5.0f), "prop", 0.8);
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the shooting seams

        public sealed partial class DlEngineSeams
        {
            public override int MeleeTarget(DlBody p) => M.MeleeTarget(p);
            public override void Melee(DlBody p, DlPlayer s, int id) => M.Melee(p, s, id);
            public override Vec3 Muzzle(DlBody p) => DeadlineMode.Muzzle(p);
            public override Vec3 ShootLine(DlBody p, double dmg, double push, int pierce, int vis, double rng = 26.0, double spread = 0.0) =>
                M.ShootLine(p, dmg, push, pierce, vis, rng, spread);
            public override void ShotBlast(DlBody p, Vec3 end, double r, double dmg, double push, string how, double stun) => M.ShotBlast(p, end, r, dmg, push, how, stun);
            public override void Cone(DlBody p, double rng, double deg, double dmg, double push, double stun, string how, int vis) => M.Cone(p, rng, deg, dmg, push, stun, how, vis);
            public override void Club(DlBody p, double dmg, double push) => M.Club(p, dmg, push);
            public override void Laser(DlBody p) => M.Laser(p);
            public override void Shred(DlBody p, DlPlayer s, double dmg, double push) => M.Shred(p, s, dmg, push);
            public override void ThrowFax(DlBody p, double dmg, bool up) => M.ThrowFax(p, dmg, up);
            public override bool FaxStep(DlNade nd) => M.FaxStep(nd);
            public override List<DlLure> CrowdLures() => M.Crowd.Lures;
            public override void SoundSkip(int pid, string ev, Vec3 pos, double size, double pitch) => M.FxAllSound(ev, pos, size, pitch, pid);
        }
    }
}
