using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Quat = System.Numerics.Quaternion;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Card P4-DL-32: the engine behind Core's <see cref="IDeadlineHost"/>. The rules read <see cref="DlBody"/> views of
    /// the player bodies (refreshed from the PlayerBody entities before each step of the server loop) and write through
    /// the host; what they change on a view (Knocked, ButtonMask, FaceAim, SpeedMod) goes back onto the bodies at the end
    /// of the tick (<see cref="WriteBack"/>), as game.gd's direct property writes did.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        readonly Dictionary<int, DlBody> _bodies = new Dictionary<int, DlBody>();
        readonly List<DlBody> _bodyList = new List<DlBody>();
        /// <summary>(labs) the sound events the server sent (snd_log), the hit marks it sent.</summary>
        public readonly GdDict<string, int> SndSent = new GdDict<string, int>();

        /// <summary>Every body's view, from the entities and this tick's inputs (game order).</summary>
        void RefreshBodies()
        {
            var keep = new HashSet<int>();
            _bodyList.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                keep.Add(kv.Key);
                _bodyList.Add(RefreshBody(kv.Key));
            }
            var gone = new List<int>();
            foreach (int pid in _bodies.Keys)
                if (!keep.Contains(pid))
                    gone.Add(pid);
            foreach (int pid in gone)
                _bodies.Remove(pid);
        }

        DlBody RefreshBody(int pid)
        {
            var pb = PlayerOf(pid);
            if (!_bodies.TryGetValue(pid, out var b))
                _bodies[pid] = b = new DlBody();
            if (pb == null)
                return b;
            var inp = Game.Inputs.TryGetValue(pid, out var f) ? f : default;
            b.Pid = pid;
            b.Eid = pb.Eid;
            b.PName = pb.PName;
            b.Pos = pb.Position;
            b.Vel = pb.Velocity;
            b.Mass = pb.Mass;
            b.Buttons = (int)inp.Held;
            b.ButtonMask = pb.ButtonMask;
            b.Aim = pb.Aim;
            b.Cam = pb.HasCam ? pb.CamO : (Vec3?)null;
            b.Knocked = pb.Knocked;
            b.Grabbing = pb.GrabTarget != null;
            b.InVehicle = pb.Vehicle != null;
            b.IsBot = Game.Roster.IsBot(pid);
            b.Eliminated = pb.Eliminated;
            b.AimFlat = pb.AimFlat;
            b.SlapCd = pb.SlapCooldown;
            b.SlapAnim = pb.SlapAnim;
            b.FaceAim = pb.FaceAim;
            b.SpeedMod = pb.Mods.TryGetValue("speed", out var sm) ? sm : (double?)null;
            b.Grabbers = pb.Meta.TryGetValue("grabbers", out var gr) && gr != null ? Convert.ToInt32(gr) : 0;
            b.Move = inp.Move;
            return b;
        }

        /// <summary>The rules' writes on the views back onto the bodies (game.gd wrote p.knocked / p.button_mask /
        /// p.face_aim / p.mods directly).</summary>
        void WriteBack()
        {
            foreach (var b in _bodyList)
            {
                var pb = PlayerOf(b.Pid);
                if (pb == null)
                    continue;
                if (b.Knocked > pb.Knocked)
                    pb.Knocked = b.Knocked;
                pb.ButtonMask = b.ButtonMask;
                pb.FaceAim = b.FaceAim;
                if (b.SpeedMod is double sp)
                    pb.Mods["speed"] = sp;
                else
                    pb.Mods.Remove("speed");
            }
        }

        // ------------------------------------------------------------------ the props the rules spawn

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }

        public int SpawnPropSpec(Vec3 pos, DlPropSpec d)
        {
            var data = new GdDict<string, object?> { ["name"] = d.Name, ["mass"] = d.Mass, ["fragility"] = d.Fragility };
            if (d.Friction is double fr)
                data["friction"] = fr;
            if (d.Model != "")
                data["model"] = d.Model;
            var parts = new List<object?>();
            foreach (var p in d.Parts)
            {
                var g = new GdDict<string, object?>();
                foreach (var kv in p)
                    g[kv.Key] = kv.Value switch
                    {
                        Vec3 v => L(v.X, v.Y, v.Z),
                        Rgba c => L(c.R, c.G, c.B, c.A),
                        _ => kv.Value,
                    };
                parts.Add(g);
            }
            if (parts.Count > 0)
                data["parts"] = parts;
            return Gs.SpawnAt("prop", pos, Quat.Identity, data).Eid;
        }

        /// <summary>The Deadline rules' engine (IDeadlineHost): one method per kind of engine call in game.gd:405-4360.</summary>
        sealed class DlHost : IDeadlineHost
        {
            readonly DeadlineMode M;
            public DlHost(DeadlineMode m) { M = m; }
            IGame G => M.Game;

            public string Lab => M.Lab;
            public bool Dedicated => G.Roster.Dedicated;
            public bool IsPeer(int pid) => G.Roster.Players.Has(pid) && !M.Bots.Contains(pid);
            public bool IsBot(int pid) => G.Roster.IsBot(pid);
            public bool ShortRounds => G.Roster.ShortRounds;
            public bool HasArg(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;

            public IReadOnlyList<DlBody> Players() => M._bodyList;
            public DlBody? Body(int pid) => M._bodies.TryGetValue(pid, out var b) && M.PlayerOf(pid) != null ? b : null;
            public string PNameOf(int pid) => M.PNameOf(pid);
            public int SpawnProp(Vec3 pos, DlPropSpec data) => M.SpawnPropSpec(pos, data);

            public void SpawnBot(int pid, Vec3 pos, string name) => M.SpawnBotBody(pid, pos, name, M.BotColor(pid - 940));

            public bool HasEntity(int eid) => G.Entities.ContainsKey(eid);
            public void Despawn(int eid)
            {
                if (G.Entities.ContainsKey(eid))
                    G.Despawn(eid);
            }

            public void Respawn(int pid, Vec3 pos)
            {
                var pb = M.PlayerOf(pid);
                if (pb == null)
                    return;
                M.Respawn(pb, pos);
                if (M._bodies.TryGetValue(pid, out var b))
                {
                    b.Pos = pos;
                    b.Vel = Vec3.Zero;
                }
            }

            public void Impulse(int pid, int eid, Vec3 imp)
            {
                if (pid > 0)
                    M.PlayerOf(pid)?.ApplyCentralImpulse(imp);
                else if (G.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid)
                    eb.ApplyCentralImpulse(imp);
            }

            public void Force(int pid, Vec3 f) => M.PlayerOf(pid)?.ApplyCentralForce(f);

            public void Knock(int pid, double t)
            {
                M.PlayerOf(pid)?.Knock(t);
                if (M._bodies.TryGetValue(pid, out var b))
                    b.Knocked = Math.Max(b.Knocked, t);
            }

            public void Slap(int pid) => M.PlayerOf(pid)?.Slap();
            public void Release(int pid) => M.PlayerOf(pid)?.Release();

            public void SetEliminated(int pid, bool on)
            {
                var pb = M.PlayerOf(pid);
                if (pb == null)
                    return;
                pb.Eliminated = on;
                if (on)
                    pb.Knocked = 0.0;
                if (M._bodies.TryGetValue(pid, out var b))
                {
                    b.Eliminated = on;
                    if (on)
                        b.Knocked = 0.0;
                }
            }

            public void SetVelocity(int pid, Vec3 v)
            {
                var pb = M.PlayerOf(pid);
                if (pb != null)
                    pb.Velocity = v;
                if (M._bodies.TryGetValue(pid, out var b))
                    b.Vel = v;
            }

            public void SetBoost(int pid, double k)
            {
                var pb = M.PlayerOf(pid);
                if (pb == null)
                    return;
                if (k == 1.0)
                    pb.Mods.Remove("boost");
                else
                    pb.Mods["boost"] = k;
            }

            public void SetButtonMask(int pid, int mask)
            {
                var pb = M.PlayerOf(pid);
                if (pb != null)
                    pb.ButtonMask = mask;
                if (M._bodies.TryGetValue(pid, out var b))
                    b.ButtonMask = mask;
            }

            public Vec3? PropPos(int eid) => G.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb.Position : (Vec3?)null;

            public DlRayHit? Ray(Vec3 from, Vec3 to, bool excludePlayers) => M.WorldRay(from, to, excludePlayers);

            // ---- words, sounds, effects
            public void Announce(string text, bool big) => G.Announce(text, big);
            public void PrivateSay(int pid, string text) => M.PrivateSay(pid, text);
            public void Sound(string ev, Vec3 pos, double size, double pitch) => M.FxAllSound(ev, pos, size, pitch, 0);
            public void SndTo(int pid, string ev, double vol) => M.SndTo(pid, ev, vol);
            public void Sting(string name, Vec3? pos, double volDb) => M.SendAll(new DlStingMsg { Name = name, Pos = pos ?? GdVec.Inf, VolDb = (float)volDb }, Delivery.Unreliable);
            public void Fx(string kind, Vec3 pos, double size) => M.SendAll(new DlFxMsg { Kind = kind, Pos = pos, Size = (float)size }, Delivery.Unreliable);
            public void Boom(int id, Vec3 pos, string kind) => M.SendAll(new DlBoomMsg { Id = id, Pos = pos, Kind = kind }, Delivery.Reliable);
            public void Spray(Vec3 pos, Vec3 dir, int vis) => M.SendAll(new DlSprayMsg { Pos = pos, Dir = dir, Vis = vis }, Delivery.Unreliable);
            public void Laser(Vec3 from, Vec3 to) => M.SendAll(new DlLaserMsg { From = from, To = to }, Delivery.Unreliable);
            public void Fax(int id, int ownerEid, Vec3 dir, double t) => M.SendAll(new DlFaxMsg { Id = id, Owner = ownerEid, Dir = dir, T = (float)t }, Delivery.Reliable);
            public void Nade(int id, Vec3 pos, Vec3 vel, string kind) => M.SendAll(new DlNadeMsg { Id = id, Pos = pos, Vel = vel, Kind = kind }, Delivery.Reliable);
            public void Board(int w, int k, int pid, int pay) => M.SendAll(new DlBoardMsg { W = w, K = k, Pid = pid, Pay = pay }, Delivery.Reliable);
            public void Shot(int pid, Vec3 from, Vec3 to, int vis) => M.ShotToOthers(pid, from, to, vis);
            public void Earn(int pid, int n) => M.SendTo(pid, new DlEarnMsg { N = n }, Delivery.Unreliable);
            public void Mark(int pid, int k) => M.SendTo(pid, new DlMarkMsg { K = k }, Delivery.Unreliable);
            public void Refuse(int pid, int why, int mag, int fired) => M.SendTo(pid, new DlRefuseMsg { Why = why, Mag = mag, Fired = fired }, Delivery.Reliable);
            public void Fired(int pid, int n, Vec3 to, int vis) => M.SendTo(pid, new DlFiredMsg { N = n, To = to, Vis = vis }, Delivery.Reliable);
            public void Hurt(int pid, Vec3 from) => M.SendTo(pid, new DlHurtMsg { From = from }, Delivery.Unreliable);

            // ---- the match
            public void Award(int pid, string title, string kind) => M.Note(pid, title, kind);
            public void EndMatch() => M.S.Stage = "over";
            public void DoorOpened(int door) => M.Seams.DoorNode(door, false);
        }

        /// <summary>intersect_ray on layer 1 (players optionally excluded): what it hit, as Core reads it.</summary>
        public DlRayHit? WorldRay(Vec3 from, Vec3 to, bool excludePlayers)
        {
            var ex = excludePlayers ? PlayerEids() : null;
            if (!(Game.Physics.Ray(from, to, 1u, ex) is RayHit h))
                return null;
            if (h.Entity is PropBody pr)
                return new DlRayHit(h.Position, h.Normal, true, pr.Freeze, pr.Eid);
            if (h.Entity is PlayerBody pp)
                return new DlRayHit(h.Position, h.Normal, true, false, pp.Eid);
            return new DlRayHit(h.Position, h.Normal, false, false, 0);
        }

        readonly List<int> _pe = new List<int>();
        double _peT = -1.0;
        /// <summary>game.gd:1919-1927 _player_rids: every player body (shots pass friends).</summary>
        public List<int> PlayerEids()
        {
            if (_peT == S.Now && _pe.Count > 0)
                return _pe;
            _peT = S.Now;
            _pe.Clear();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid)
                    _pe.Add(pb.Eid);
            return _pe;
        }

        /// <summary>game.gd pname_of: the rules' name for pid, else the roster's.</summary>
        public new string PNameOf(int pid) => S.Pl.Has(pid) ? S.Pl[pid].Name : base.PNameOf(pid);

        public Rgba BotColor(int k) => Rgba.FromHsv((k * 0.23 + 0.05) % 1.0, 0.5, 0.85);

        /// <summary>game.spawn("player", pos, {"peer", "name", "color"}) for a filler / lab bot.</summary>
        public void SpawnBotBody(int pid, Vec3 pos, string name, Rgba col)
        {
            var data = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = name, ["color"] = L(col.R, col.G, col.B) };
            Gs.SpawnAt("player", pos, Quat.Identity, data);
            Game.Inputs[pid] = new InputFrame { Held = Buttons.Jump, CamOrigin = GdVec.Inf };   // (ready on the how-to-play card)
        }
    }
}
