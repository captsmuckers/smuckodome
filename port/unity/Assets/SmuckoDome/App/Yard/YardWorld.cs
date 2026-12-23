using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// The engine side of the Core yard rules (<see cref="IYardWorld"/>, scripts/lobby/part.gd's helpers): the
    /// session's entities seen as <see cref="YardBody"/> (refreshed on every lookup, so a put in this tick is already
    /// there), and every call the rules make applied to the real bodies at once. One per yard; the parts share it.
    /// </summary>
    public sealed class YardWorld : IYardWorld
    {
        readonly LobbyMode _m;
        readonly Dictionary<int, YardBody> _cache = new Dictionary<int, YardBody>();
        IGame G => _m.Game;

        public YardWorld(LobbyMode m) { _m = m; }

        /// <summary>The live entity behind a body (null when gone).</summary>
        public IEntity? Entity(int eid) => G.Entities.TryGetValue(eid, out var e) && e != null && e.Valid ? e : null;

        YardBody Wrap(IEntity e)
        {
            if (!_cache.TryGetValue(e.Eid, out var b))
            {
                b = new YardBody { Eid = e.Eid };
                _cache[e.Eid] = b;
            }
            b.Pos = e.Position;
            b.Up = Vec3.Transform(Vec3.UnitY, e.Rotation);
            b.Vel = e.Velocity;
            b.AngVel = e.AngularVelocity;
            b.Grabbers = e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
            b.LastToucher = e.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            b.Freeze = e.Freeze;
            b.Mass = e.Mass;
            b.Rigid = !(e is KinematicBody);
            b.FloatPid = e.Meta.TryGetValue("float_pid", out var fp) ? (int)GdVar.Int(fp) : 0;
            b.LetGo = e.Meta.ContainsKey("let_go");
            b.NoGrab = e.Meta.ContainsKey("nograb");
            b.Slot = e.Meta.TryGetValue("slot", out var sl) ? (int)GdVar.Int(sl) : -1;
            if (e is PropBody pb)
                b.Toy = pb.Data.TryGetValue("toy", out var t) && t is string ts ? ts : "";
            if (e is IVehicle v)
            {
                b.IsVehicle = true;
                b.Toy = v.VehicleKind;
                b.Crew = v.Riders.Count;
            }
            if (e is IPlayer p)
            {
                b.IsPlayer = true;
                b.PeerId = p.PeerId;
                b.PName = p.PName;
                b.InVehicle = p.Vehicle != null;
                b.AimFlat = p.AimFlat;
                b.GrabTarget = p.GrabTarget != null && p.GrabTarget.Valid ? Wrap(p.GrabTarget) : null;
                b.OnGround = p is PlayerBody body && body.Ground() != null;
            }
            return b;
        }

        public YardBody? Alive(int eid)
        {
            var e = Entity(eid);
            if (e == null)
            {
                _cache.Remove(eid);
                return null;
            }
            return Wrap(e);
        }

        public bool HasPlayer(int pid) => G.PlayersByPeer.ContainsKey(pid);
        public YardBody? Player(int pid) => G.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? Wrap(p) : null;
        public string PNameOf(int pid) => _m.PNameOf(pid);

        public IReadOnlyList<YardBody> Players
        {
            get
            {
                var o = new List<YardBody>();
                foreach (var kv in G.PlayersByPeer)
                    if (kv.Value != null && kv.Value.Valid)
                        o.Add(Wrap(kv.Value));
                return o;
            }
        }

        public IReadOnlyList<YardBody> Entities
        {
            get
            {
                var o = new List<YardBody>();
                foreach (var kv in G.Entities)
                    if (kv.Value != null && kv.Value.Valid)
                        o.Add(Wrap(kv.Value));
                return o;
            }
        }

        public YardBody Spawn(string kind, string toy, Vec3 pos, Vec3 rotDeg)
        {
            var data = new SpawnData { Values = YardProps.Data(kind, toy) };
            var e = G.Spawn(kind, pos, (float)(rotDeg.Y * Math.PI / 180.0), data);
            if (rotDeg.X != 0 || rotDeg.Z != 0)
                e.Rotation = GdSpace.EulerDegToUnity(rotDeg).ToGd();
            return Wrap(e);
        }

        public void Despawn(int eid)
        {
            _cache.Remove(eid);
            G.Despawn(eid);
        }

        public void Note(int pid, string text, bool big)
        {
            if (G is GameSession gs)
                gs.AnnounceTo(pid, text, big);
        }
        public void Announce(string text) => G.Announce(text);
        /// <summary>(the rules' puff at the ring hid the ball in the net: sparks off the ring there instead, and only a little dust at the cornhole)</summary>
        public void Fx(string name, Vec3 pos, double size)
        {
            if (name == "poof" && Vec3.Distance(pos, YardGames.Hoop) < 0.5f)
                G.Fx("hoop", YardGames.Hoop, size);
            else
                G.Fx(name, pos, name == "poof" && Vec3.Distance(pos, YardGames.Hole) < 0.5f ? size * 0.12 : size);
        }
        public void Sfx(string ev, Vec3 pos, double size, double pitch) => G.Sfx(ev, pos, size, pitch);
        public void Boards(string hoop, string lane)
        {
            _m.SetCourtBoards(hoop, lane);
            _m.Courts?.SendBoards(hoop, lane);
        }
        public void Me(int pid, string part, IReadOnlyList<KeyValuePair<string, object>> d) => _m.SetMe(pid, part, d);
        public void Gust(Vec3 pos, Vec3 dir) => G.Fx("gust", pos, 0.5);
        /// <summary>toys.gd:463 bcast("_c_wash"): the paint on that body comes off on every peer (the splash is ToyRules').</summary>
        public void Wash(int eid) => _m.Toys?.SendWash(eid);

        public void Put(YardBody b, Vec3 pos, Vec3 rotDeg)
        {
            var e = Entity(b.Eid);
            if (e == null)
                return;
            e.Position = pos;
            e.Rotation = rotDeg == Vec3.Zero ? Quat.Identity : GdSpace.EulerDegToUnity(rotDeg).ToGd();
            e.Velocity = Vec3.Zero;
            e.AngularVelocity = Vec3.Zero;
            e.LastV = Vec3.Zero;
        }

        public void Drop(YardBody b)
        {
            var e = Entity(b.Eid);
            if (e == null)
                return;
            foreach (var kv in G.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid && kv.Value.GrabTarget == e)
                    kv.Value.Release();
        }

        public void Freeze(YardBody b, bool on)
        {
            var e = Entity(b.Eid);
            if (e != null)
                e.Freeze = on;
        }

        public void Gravity(YardBody b, double scale)
        {
            if (Entity(b.Eid) is EntityBase e)
                e.UseGravity = scale > 0.0;   // TUNE: Godot gravity_scale -0.25 (a balloon let go drifts up); here it just floats
        }

        public void Damp(YardBody b, double damp)
        {
            if (Entity(b.Eid) is EntityBase e)
                e.SetLinearDamp(damp, false);
        }

        public void Eject(YardBody b)
        {
            if (Entity(b.Eid) is IVehicle v)
                v.EjectAll(false);
        }

        public void Force(YardBody b, Vec3 f) => Entity(b.Eid)?.ApplyCentralForce(f);
        public void Impulse(YardBody b, Vec3 j) => Entity(b.Eid)?.ApplyCentralImpulse(j);
        public void Knock(YardBody b, double t)
        {
            if (Entity(b.Eid) is IPlayer p)
                p.Knock(Vec3.Zero, t);
        }
        public void Release(YardBody b)
        {
            if (Entity(b.Eid) is IPlayer p)
                p.Release();
            b.GrabTarget = null;
        }

        public void Velocity(YardBody b)
        {
            var e = Entity(b.Eid);
            if (e == null)
                return;
            e.Velocity = b.Vel;
            e.AngularVelocity = b.AngVel;
        }

        public void Moved(YardBody b)
        {
            var e = Entity(b.Eid);
            if (e == null)
                return;
            e.Position = b.Pos;
        }
    }
}
