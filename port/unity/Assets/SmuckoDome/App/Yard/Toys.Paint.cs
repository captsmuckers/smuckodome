using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Net;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// toys.gd:363-445, 634-700 (P4-YARD-13, the paint marker): hold Slap with a marker in your hands and it fires paint
    /// balls (PAINT_CD apart, PAINT_MAX in the marker, refilled on the rack). A ball flies on paintball.gd's SHOT_SPEED /
    /// SHOT_G; a body it passes within 0.5 m of gets a nudge (no knockdown) and paint on it; else it splats on the first
    /// world thing it hits (a loose prop gets a small shove), pops a floating balloon, or falls out after 2.5 s. A dry
    /// marker says so on the holder's screen once every 2.5 s (Godot's note). Every peer that draws sees the balls fly and
    /// the paint stay on the bodies (10 a body) and the ground (150); the kiddie pool washes a body clean.
    /// </summary>
    public sealed partial class Toys
    {
        /// <summary>paintball.gd:42-43 SHOT_SPEED / SHOT_G.</summary>
        public const double ShotSpeed = 30.0, ShotG = 6.0;
        /// <summary>toys.gd:44 _cd: pid -&gt; paint cooldown.</summary>
        readonly GdDict<int, double> _cd = new GdDict<int, double>();
        /// <summary>toys.gd:47 _dry_t: pid -&gt; when the next "out of paint" may show (the yard's clock).</summary>
        public readonly GdDict<int, double> DryT = new GdDict<int, double>();
        sealed class Shot
        {
            public int Id, By;
            public Vec3 Pos, Vel;
            public double T;
            public Rgba Col;
            public int[] Ex = System.Array.Empty<int>();
        }
        readonly List<Shot> _shots = new List<Shot>();
        int _shotId;
        /// <summary>toys.gd:58 stats (the paint half; labs).</summary>
        public int PaintShots, PaintHits, Splats;

        // ------------------------------------------------------------------ server

        /// <summary>toys.gd:363-387 _fire_paint.</summary>
        void FirePaint(IPlayer p, IEntity t)
        {
            int pid = p.PeerId;
            if (_cd.Get(pid, 0.0) > 0.0)
                return;
            int slot = t.Meta.TryGetValue("slot", out var sv) ? (int)GdVar.Int(sv) : 0;
            if (R.Ammo.Get(slot, 0.0) < 1.0)
            {
                _cd[pid] = 0.3;
                double now = Mode.Clock;
                if (now > DryT.Get(pid, 0.0))
                {
                    DryT[pid] = now + 2.5;
                    W.Note(pid, "OUT OF PAINT!  Put the marker back on the toy rack to refill", false);
                }
                return;
            }
            R.Ammo[slot] = R.Ammo[slot] - 1.0;
            _cd[pid] = Y.PaintCd;
            var origin = t.Position + p.AimFlat * 0.4f + Vec3.UnitY * 0.05f;
            var dir = AimDir(p).Rotated(Vec3.UnitY, Mode.Game.Rng.RandfRange(-0.02, 0.02));
            var s = new Shot { Id = _shotId++, Pos = origin, Vel = dir * (float)ShotSpeed + p.Velocity * 0.3f, By = pid, Col = p.Color, Ex = new[] { p.Eid, t.Eid } };
            _shots.Add(s);
            PaintShots++;
            Mode.Game.Net.ToAll(new YardShotMsg { Id = s.Id, Pos = origin, Vel = s.Vel, Col = s.Col }, Delivery.Unreliable);
        }

        /// <summary>toys.gd:390-444 _tick_shots.</summary>
        void TickShots(double dt)
        {
            if (_shots.Count == 0)
                return;
            var ps = Mode.Players();
            var keep = new List<Shot>();
            foreach (var s in _shots)
            {
                s.T += dt;
                var pos = s.Pos;
                var vel = s.Vel + new Vec3(0, -1, 0) * (float)(ShotG * dt);
                var nxt = pos + vel * (float)dt;
                s.Vel = vel;
                bool done = false;
                foreach (var p in ps)
                {
                    if (p.PeerId == s.By || p.Vehicle != null)
                        continue;
                    if (Core.Modes.CritterCourt.CourtRules.SegSegDist(pos, nxt, p.Position + new Vec3(0, -0.5f, 0), p.Position + new Vec3(0, 0.6f, 0)) < 0.5)
                    {
                        var push = new Vec3(vel.X, 0, vel.Z).Normalized();
                        p.ApplyCentralImpulse((push * 2.2f + Vec3.UnitY * 0.8f) * p.Mass);   // a nudge, no knockdown
                        R.Painted[p.Eid] = true;
                        PaintHits++;
                        SendHit(s, nxt, -push, p.Eid, LocalOf(p, nxt));
                        done = true;
                        break;
                    }
                }
                if (!done)
                {
                    var hit = Mode.Game.Physics.Ray(pos, nxt, 1u, s.Ex);
                    if (hit != null)
                    {
                        done = true;
                        var h = hit.Value;
                        int eid = 0;
                        var local = h.Position;
                        if (h.Entity is EntityBase c && c.Kind != "player")
                        {
                            if (c.Meta.TryGetValue("float_pid", out var fp) && GdVar.Int(fp) != 0)   // shot someone's balloon
                            {
                                var holder = W.Player((int)GdVar.Int(fp));
                                if (holder != null)
                                    R.Pop(holder, s.By, W.Alive(c.Eid));
                                SendHit(s, h.Position, h.Normal, -1, Vec3.Zero);
                                continue;
                            }
                            if (!c.Freeze)
                                c.ApplyImpulseAt(vel.Normalized() * 2.5f, h.Position);
                            eid = c.Eid;
                            local = LocalOf(c, h.Position);
                            R.Painted[eid] = true;
                        }
                        Splats++;
                        SendHit(s, h.Position, h.Normal, eid, local);
                    }
                }
                if (!done && (s.T > 2.5 || nxt.Y < -2.0f))
                {
                    done = true;
                    SendHit(s, Vec3.Zero, Vec3.Zero, -1, Vec3.Zero);
                }
                s.Pos = nxt;
                if (!done)
                    keep.Add(s);
            }
            _shots.Clear();
            _shots.AddRange(keep);
        }

        /// <summary>Node3D.to_local: a world point in the entity's own space.</summary>
        static Vec3 LocalOf(IEntity e, Vec3 world) => Vec3.Transform(world - e.Position, System.Numerics.Quaternion.Inverse(e.Rotation));

        void SendHit(Shot s, Vec3 pos, Vec3 n, int eid, Vec3 local) =>
            Mode.Game.Net.ToAll(new YardHitMsg { Id = s.Id, Pos = pos, N = n, Col = s.Col, Eid = eid, Local = local }, Delivery.Unreliable);

        /// <summary>toys.gd:461-463 (the _c_wash half of _tick_wash; YardWorld.Wash).</summary>
        public void SendWash(int eid) => Mode.Game.Net.ToAll(new YardWashMsg { Eid = eid }, Delivery.Reliable);

        // ------------------------------------------------------------------ every peer that draws

        readonly List<System.IDisposable> _subs = new List<System.IDisposable>();
        /// <summary>toys.gd:62 _blobs: shot id -&gt; [the ball, its velocity].</summary>
        readonly Dictionary<int, (GameObject? Go, Vec3 Vel)> _blobs = new Dictionary<int, (GameObject?, Vec3)>();
        /// <summary>toys.gd:64 _paint: eid -&gt; the blobs stuck on it (null entries where nothing is drawn: -batchmode).</summary>
        public readonly Dictionary<int, List<GameObject?>> Paint = new Dictionary<int, List<GameObject?>>();
        /// <summary>toys.gd:63 _splats: paint on the ground and the walls.</summary>
        readonly List<GameObject?> _splats = new List<GameObject?>();
        Transform? _fx;

        public override void Build()
        {
            var n = Mode.Game.Net;
            n.Register<YardShotMsg>((ushort)(MessageIds.Lobby + 1));
            n.Register<YardHitMsg>((ushort)(MessageIds.Lobby + 2));
            n.Register<YardWashMsg>((ushort)(MessageIds.Lobby + 3));
            _subs.Add(n.OnClient<YardShotMsg>(OnShot));
            _subs.Add(n.OnClient<YardHitMsg>(OnHit));
            _subs.Add(n.OnClient<YardWashMsg>(m => OnWash(m.Eid)));
        }

        public override void Dispose()
        {
            foreach (var s in _subs)
                s.Dispose();
            _subs.Clear();
        }

        Transform FxRoot()
        {
            if (_fx == null)
            {
                _fx = new GameObject("YardPaint").transform;
                _fx.SetParent(Mode.transform, false);
            }
            return _fx;
        }

        GameObject? Prim(PrimitiveType t, Vector3 scale, Rgba c, Transform? parent = null)
        {
            if (!Looks.Draws)
                return null;
            var g = SmuckoDome.Game.World.Mats.Prim(t);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent != null ? parent : FxRoot(), false);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().material.color = new Color(c.R, c.G, c.B, 1f);
            return g;
        }

        /// <summary>toys.gd:634-647 _c_shot: a paint ball in flight.</summary>
        void OnShot(YardShotMsg m)
        {
            var mi = Prim(PrimitiveType.Sphere, Vector3.one * 0.18f, m.Col);
            if (mi != null)
                mi.transform.position = m.Pos.ToUnity();
            _blobs[m.Id] = (mi, m.Vel);
            Game.Audio.AudioSystem.At("impact_light", m.Pos, 0.35, 2.4);
        }

        /// <summary>The balls in flight, drawn on the same arc as the server's (toys.gd _process).</summary>
        public void DrawTick(double dt)
        {
            YardLayout.Gear?.Frame(Mode.Game, (float)dt);
            if (_blobs.Count == 0)
                return;
            foreach (var id in new List<int>(_blobs.Keys))
            {
                var (go, vel) = _blobs[id];
                vel += new Vec3(0, -1, 0) * (float)(ShotG * dt);
                _blobs[id] = (go, vel);
                if (go != null)
                    go.transform.position += vel.ToUnity() * (float)dt;
            }
        }

        /// <summary>toys.gd:650-679 _c_hit.</summary>
        void OnHit(YardHitMsg m)
        {
            if (_blobs.TryGetValue(m.Id, out var b))
            {
                if (b.Go != null)
                    Object.Destroy(b.Go);
                _blobs.Remove(m.Id);
            }
            if (m.Eid < 0)
                return;
            Game.Audio.AudioSystem.At("splat", m.Pos, 0.5, 1.4);
            if (m.Eid != 0 && Mode.Game.Entities.TryGetValue(m.Eid, out var ie) && ie is EntityBase ent && ent.Valid)
            {
                var blob = Prim(PrimitiveType.Sphere, new Vector3(0.3f, 0.18f, 0.3f), m.Col, ent.transform);
                if (blob != null)
                    blob.transform.localPosition = m.Local.ToUnity();
                if (!Paint.TryGetValue(m.Eid, out var list))
                    Paint[m.Eid] = list = new List<GameObject?>();
                list.Add(blob);
                while (list.Count > 10)
                {
                    if (list[0] != null)
                        Object.Destroy(list[0]);
                    list.RemoveAt(0);
                }
            }
            else
                SplatAt(m.Pos, m.N, m.Col, 0.22 + UnityEngine.Random.value * 0.16);
        }

        /// <summary>toys.gd:682-697 _splat_at.</summary>
        void SplatAt(Vec3 pos, Vec3 normal, Rgba col, double r)
        {
            var mi = Prim(PrimitiveType.Cylinder, new Vector3((float)r * 2f, 0.01f, (float)r * 2f), col);
            if (mi != null)
            {
                var n = normal.Length() > 0.1f ? Vec3.Normalize(normal) : Vec3.UnitY;
                mi.transform.position = (pos + n * 0.015f).ToUnity();
                mi.transform.rotation = Quaternion.FromToRotation(Vector3.up, n.ToUnity()) * Quaternion.AngleAxis(UnityEngine.Random.value * 360f, Vector3.up);
            }
            _splats.Add(mi);
            while (_splats.Count > 150)
            {
                if (_splats[0] != null)
                    Object.Destroy(_splats[0]);
                _splats.RemoveAt(0);
            }
        }

        /// <summary>toys.gd:700-705 _c_wash: the paint on that body comes off.</summary>
        void OnWash(int eid)
        {
            if (Paint.TryGetValue(eid, out var list))
            {
                foreach (var g in list)
                    if (g != null)
                        Object.Destroy(g);
                Paint.Remove(eid);
            }
        }
    }

    /// <summary>toys.gd _c_shot (unreliable): a paint ball leaves a marker.</summary>
    public sealed class YardShotMsg : INetMessage
    {
        public int Id;
        public Vec3 Pos, Vel;
        public Rgba Col;
        public void Write(NetWriter w) { w.VarInt(Id); w.Vec3(Pos); w.Vec3(Vel); w.Color(Col); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = r.Vec3(); Vel = r.Vec3(); Col = r.Color(); }
    }

    /// <summary>toys.gd _c_hit (unreliable): where it landed; eid &gt; 0 = on that body (local = in its space), 0 = the
    /// world, -1 = nothing to draw (a popped balloon, out of range).</summary>
    public sealed class YardHitMsg : INetMessage
    {
        public int Id, Eid;
        public Vec3 Pos, N, Local;
        public Rgba Col;
        public void Write(NetWriter w) { w.VarInt(Id); w.Vec3(Pos); w.Vec3(N); w.Color(Col); w.VarInt(Eid); w.Vec3(Local); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = r.Vec3(); N = r.Vec3(); Col = r.Color(); Eid = (int)r.VarInt(); Local = r.Vec3(); }
    }

    /// <summary>toys.gd _c_wash (reliable): the kiddie pool washed this body.</summary>
    public sealed class YardWashMsg : INetMessage
    {
        public int Eid;
        public void Write(NetWriter w) => w.VarInt(Eid);
        public void Read(NetReader r) => Eid = (int)r.VarInt();
    }
}
