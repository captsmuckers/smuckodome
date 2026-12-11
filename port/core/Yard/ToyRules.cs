using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's toys, server side (scripts/lobby/toys.gd): the garage vehicles and rack toys that go home by
    /// themselves (slots: flipped, abandoned, idle), helium balloons (lift by count, a ceiling, a gentle fall, let go,
    /// pop), paint refill at the rack, the kiddie pool wash, the foam rocket blast, the leaf blower cone and the
    /// trampoline. Aim, paint shots and rocket flight stay in the engine (they cast rays).
    /// </summary>
    public sealed class ToyRules
    {
        readonly IYardWorld _w;
        readonly GodotGlobalRandom _rng;

        /// <summary>A toy slot: {kind "veh"/"toy", data (toy or vehicle kind), home, id, idle, flip, wait}.</summary>
        public sealed class SlotRow
        {
            public string Kind = "";
            /// <summary>data.toy for "toy" slots, data.kind for "veh".</summary>
            public string Toy = "";
            public Vector3 Home;
            /// <summary>The home basis: a yaw in degrees.</summary>
            public double Yaw;
            public int Id;
            public double Idle;
            public double Flip;
            public double Wait = -1.0;
        }

        public readonly List<SlotRow> Slots = new List<SlotRow>();
        /// <summary>pid -&gt; balloon eids, bottom first.</summary>
        public readonly GdDict<int, List<int>> Floats = new GdDict<int, List<int>>();
        /// <summary>_fall: pid -&gt; true while coming down gently.</summary>
        public readonly GdDict<int, bool> Fall = new GdDict<int, bool>();
        /// <summary>paint slot -&gt; paint left.</summary>
        public readonly GdDict<int, double> Ammo = new GdDict<int, double>();
        public readonly GdDict<int, double> GustT = new GdDict<int, double>();
        /// <summary>_painted: eid -&gt; true (has paint on it).</summary>
        public readonly GdDict<int, bool> Painted = new GdDict<int, bool>();
        public double WashT;
        /// <summary>labs shorten these.</summary>
        public double AbandonV = YardGames.VehAbandon;
        public double RackIdleV = YardGames.RackIdle;
        public int Returns, Pops, LetGos, Blasts;

        public ToyRules(IYardWorld w, GodotGlobalRandom rng) { _w = w; _rng = rng; }

        static Vector3 HomeRot(SlotRow s) => new Vector3(0, (float)s.Yaw, 0);

        /// <summary>toys.gd:106-107 _slot.</summary>
        public void Slot(string kind, string toy, Vector3 pos, double yaw)
        {
            Slots.Add(new SlotRow { Kind = kind, Toy = toy, Home = pos, Yaw = yaw, Id = 0, Idle = 0.0, Flip = 0.0, Wait = -1.0 });
        }

        /// <summary>toys.gd:110-119 _spawn_slot.</summary>
        public void SpawnSlot(int i)
        {
            var s = Slots[i];
            var e = _w.Spawn(s.Kind == "veh" ? "vehicle" : "prop", s.Toy, s.Home, HomeRot(s));
            e.Slot = i;
            s.Id = e.Eid;
            s.Idle = 0.0;
            s.Flip = 0.0;
            s.Wait = -1.0;
            if (s.Kind != "veh" && s.Toy == "paintgun" && !Ammo.ContainsKey(i))
                Ammo[i] = YardGames.PaintMax;
        }

        /// <summary>toys.gd:164-194 _tick_slots.</summary>
        public void TickSlots(double dt)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                var s = Slots[i];
                var e = _w.Alive(s.Id);
                if (e == null)
                {
                    if (s.Wait < 0.0)
                        s.Wait = YardGames.RespawnT;
                    s.Wait -= dt;
                    if (s.Wait <= 0.0)
                        SpawnSlot(i);
                    continue;
                }
                var home = s.Home;
                if (s.Kind == "veh")
                {
                    s.Flip = e.Up.Dot(GdVec.Up) < 0.35 ? s.Flip + dt : 0.0;
                    bool empty = e.Crew == 0;
                    s.Idle = empty && e.Pos.DistanceTo(home) > 3.0 ? s.Idle + dt : 0.0;
                    if (s.Flip > YardGames.VehFlipT || s.Idle > AbandonV || e.Pos.Y < -3.0)
                        Return(s, e);
                    continue;
                }
                if (e.FloatPid != 0 || e.Grabbers > 0)
                {
                    s.Idle = 0.0;
                    continue;
                }
                double limit = RackIdleV;
                if (e.LetGo)
                    limit = YardGames.BalloonAway;
                else if (s.Toy == "balloon")
                    limit = YardGames.BalloonIdle;
                s.Idle = e.Pos.DistanceTo(home) > 1.2 || e.LetGo ? s.Idle + dt : 0.0;
                if (s.Idle > limit)
                    Return(s, e);
            }
        }

        /// <summary>toys.gd:197-211 _return.</summary>
        public void Return(SlotRow s, YardBody e)
        {
            Returns++;
            _w.Fx("poof", e.Pos, 0.6);
            if (s.Kind == "veh")
                _w.Eject(e);
            else
            {
                _w.Drop(e);
                e.LetGo = false;
                if (s.Toy == "balloon")
                {
                    e.GravityScale = 0.0;
                    _w.Gravity(e, 0.0);
                    e.LinearDamp = 2.5;
                    _w.Damp(e, 2.5);
                }
            }
            YardOps.Put(_w, e, s.Home, HomeRot(s));
            s.Idle = 0.0;
            s.Flip = 0.0;
            _w.Fx("poof", s.Home, 0.4);
        }

        /// <summary>toys.gd:216-217 balloons_of.</summary>
        public int BalloonsOf(int pid) => Floats.TryGetValue(pid, out var l) ? l.Count : 0;

        static readonly Vector3[] Offs = { new Vector3(0.25f, 2.3f, 0.1f), new Vector3(-0.35f, 2.15f, 0.15f), new Vector3(0.05f, 2.55f, -0.2f) };

        /// <summary>toys.gd:220-274 _tick_floats. now: the wobble clock (Time.get_ticks_msec() * 0.001).</summary>
        public void TickFloats(double dt, double now)
        {
            // Grabbing a balloon ties it to you.
            foreach (var p in new List<YardBody>(_w.Players))
            {
                var g = p.GrabTarget;
                if (g != null && g.Toy == "balloon" && g.FloatPid == 0)
                {
                    _w.Release(p);
                    p.GrabTarget = null;
                    p.GrabLock = true;
                    if (BalloonsOf(p.PeerId) >= YardGames.MaxBalloons)
                        _w.Note(p.PeerId, "Three balloons is the limit", false);
                    else if (!p.InVehicle)
                        Attach(p, g);
                }
            }
            double t = now;
            foreach (int pid in Floats.Keys())
            {
                var p = _w.Player(pid);
                var list = Floats[pid];
                if (p == null)
                {
                    foreach (int id in new List<int>(list))
                    {
                        var b = _w.Alive(id);
                        if (b != null)
                            Detach(pid, b, false);
                    }
                    Floats.Remove(pid);
                    continue;
                }
                foreach (int id in new List<int>(list))
                    if (_w.Alive(id) == null)
                        list.Remove(id);
                if (list.Count == 0)
                {
                    Floats.Remove(pid);
                    Fall[pid] = true;
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    var b = _w.Alive(list[i])!;
                    var off = Offs[i % 3];
                    off += new Vector3((float)(Math.Sin(t * 1.3 + i) * 0.08), (float)(Math.Sin(t * 2.0 + i * 2.0) * 0.06), 0);
                    double a = Math.Sin(t * 1.1 + i) * 0.12;
                    b.Pos = p.Pos + off;
                    b.Up = new Vector3((float)Math.Sin(a), (float)Math.Cos(a), 0);
                    _w.Moved(b);
                }
                if (p.InVehicle)
                    continue;
                double y = p.Pos.Y;
                double vy = p.Vel.Y;
                double want = YardGames.Rise[Math.Min(list.Count, YardGames.MaxBalloons)];
                if (y > YardGames.MaxH - 1.0)
                    want = Math.Min(want, (YardGames.MaxH - y) * 1.5);   // eases to a hover at the ceiling
                _w.Force(p, new Vector3(0, p.Mass, 0) * (float)(9.8 + (want - vy) * 5.0));
                if (y > YardGames.MaxH)   // hard ceiling
                {
                    p.Pos.Y = (float)YardGames.MaxH;
                    _w.Moved(p);
                    if (vy > 0.0)
                    {
                        p.Vel.Y = 0f;
                        _w.Velocity(p);
                    }
                }
            }
            // Coming down gently after the last balloon
            foreach (int pid in Fall.Keys())
            {
                var p = _w.Player(pid);
                if (p == null || p.InVehicle || Floats.ContainsKey(pid) || p.OnGround)
                {
                    Fall.Remove(pid);
                    continue;
                }
                double vy = p.Vel.Y;
                if (vy < -YardGames.FallV)
                    _w.Force(p, new Vector3(0, p.Mass, 0) * (float)(9.8 + (-YardGames.FallV - vy) * 6.0));
            }
        }

        /// <summary>toys.gd:277-292 _attach.</summary>
        public void Attach(YardBody p, YardBody b)
        {
            int pid = p.PeerId;
            _w.Drop(b);
            YardOps.SetFreeze(_w, b, true);
            b.FloatPid = pid;
            b.NoGrab = true;
            b.LetGo = false;
            if (!Floats.TryGetValue(pid, out var list))
                list = new List<int>();
            list.Add(b.Eid);
            Floats[pid] = list;
            Fall.Remove(pid);
            _w.Sfx("grab", b.Pos, 0.6, 1.6);
            if (list.Count == 1)
                _w.Note(pid, "Up you go!  {use} lets a balloon go", false);
        }

        /// <summary>toys.gd:295-303 let_go (the top balloon).</summary>
        public void LetGo(YardBody p)
        {
            if (!Floats.TryGetValue(p.PeerId, out var list) || list.Count == 0)
                return;
            var b = _w.Alive(list[list.Count - 1]);
            if (b != null)
                Detach(p.PeerId, b, false);
            LetGos++;
        }

        /// <summary>toys.gd:306-316 pop. by = who did it.</summary>
        public void Pop(YardBody p, int by, YardBody? which = null)
        {
            if (!Floats.TryGetValue(p.PeerId, out var list) || list.Count == 0)
                return;
            var b = which ?? _w.Alive(list[list.Count - 1]);
            if (b == null)
                return;
            Detach(p.PeerId, b, true);
            Pops++;
            if (by != 0 && by != p.PeerId)
                _w.Announce(GdFormat.F("%s popped %s's balloon", _w.PNameOf(by), p.PName));
        }

        /// <summary>toys.gd:319-336 _detach.</summary>
        public void Detach(int pid, YardBody b, bool popped)
        {
            var list = Floats.TryGetValue(pid, out var l) ? l : new List<int>();
            list.Remove(b.Eid);
            b.FloatPid = 0;
            b.NoGrab = false;
            if (list.Count == 0)
            {
                Floats.Remove(pid);
                Fall[pid] = true;
            }
            if (popped)
            {
                _w.Fx("poof", b.Pos, 0.7);
                _w.Sfx("kart_pop", b.Pos, 1.0, 1.3);
                _w.Despawn(b.Eid);   // the slot brings a fresh one back to the post
                return;
            }
            YardOps.SetFreeze(_w, b, false);
            b.GravityScale = -0.25;
            _w.Gravity(b, -0.25);
            b.LinearDamp = 0.4;
            _w.Damp(b, 0.4);
            float vx = (float)_rng.RandfRange(-0.4, 0.4);
            float vz = (float)_rng.RandfRange(-0.4, 0.4);
            b.Vel = new Vector3(vx, 1.2f, vz);
            _w.Velocity(b);
            b.LetGo = true;
        }

        /// <summary>toys.gd:447-451 _tick_refill.</summary>
        public void TickRefill(double dt)
        {
            foreach (int slot in Ammo.Keys())
            {
                var e = _w.Alive(Slots[slot].Id);
                if (e != null && e.Pos.DistanceTo(Slots[slot].Home) < 3.0 && Ammo[slot] < YardGames.PaintMax)
                    Ammo[slot] = Math.Min(YardGames.PaintMax, Ammo[slot] + YardGames.PaintRefill * dt);
            }
        }

        /// <summary>toys.gd:454-464 _tick_wash.</summary>
        public void TickWash(double dt)
        {
            WashT += dt;
            if (WashT < 1.0)
                return;
            WashT = 0.0;
            foreach (var p in new List<YardBody>(_w.Players))
            {
                double d = new Vector2(p.Pos.X - YardGames.Pool.X, p.Pos.Z - YardGames.Pool.Z).LengthGd();
                if (d < YardGames.PoolR && p.Pos.Y < 1.6 && Painted.ContainsKey(p.Eid))
                {
                    Painted.Remove(p.Eid);
                    _w.Fx("splash", p.Pos, 0.6);
                    _w.Wash(p.Eid);
                }
            }
        }

        /// <summary>toys.gd:512-540 _blast.</summary>
        public void Blast(Vector3 pos, int by)
        {
            Blasts++;
            _w.Fx("boom", pos, 1.3);
            var victims = new List<string>();
            foreach (var e in _w.Entities)
            {
                if (!e.Rigid || e.Freeze)
                    continue;
                var to = e.Pos - pos;
                double d = to.LengthGd();
                if (d > YardGames.BlastR || e.Toy == "rocket")
                    continue;
                double k = 1.0 - d / YardGames.BlastR;
                var flat = new Vector3(to.X, 0, to.Z);
                if (flat.LengthGd() > 0.1)
                    flat = flat.Normalized();
                else
                {
                    float rx = (float)_rng.RandfRange(-1, 1);
                    float rz = (float)_rng.RandfRange(-1, 1);
                    flat = new Vector3(rx, 0, rz).Normalized();
                }
                if (e.IsPlayer)
                {
                    var j = (flat * 9.0f + GdVec.Up * 7.5f) * (float)(0.35 + 0.65 * k) * e.Mass;
                    _w.Impulse(e, j);
                    float ax = (float)_rng.RandfRange(-5, 5);
                    float az = (float)_rng.RandfRange(-5, 5);
                    e.AngVel += new Vector3(ax, 0, az);
                    _w.Velocity(e);
                    _w.Knock(e, 0.6 + 1.2 * k);
                    if (BalloonsOf(e.PeerId) > 0)
                        Pop(e, by);
                    if (e.PeerId != by)
                        victims.Add(e.PName);
                }
                else if (e.IsVehicle)
                    _w.Impulse(e, (flat * 4.0f + GdVec.Up * 3.0f) * (float)k * e.Mass);
                else
                {
                    _w.Impulse(e, (flat * 6.0f + GdVec.Up * 4.0f) * (float)k * (float)Math.Min(e.Mass, 20.0));
                    e.LastToucher = by;
                }
            }
            if (victims.Count > 0)
                _w.Announce(GdFormat.F("%s foam-rocketed %s", _w.PNameOf(by), string.Join(", ", victims)));
        }

        /// <summary>toys.gd:543-565 _blow (p holds the blower t).</summary>
        public void Blow(YardBody p, YardBody t, double dt)
        {
            var dir = p.AimFlat;
            var origin = t.Pos;
            foreach (var e in _w.Entities)
            {
                if (e == p || e == t || !e.Rigid || e.Freeze || e.IsVehicle)
                    continue;
                var to = e.Pos - origin;
                var flat = new Vector3(to.X, 0, to.Z);
                double d = flat.LengthGd();
                if (d > YardGames.BlowerLen || d < 0.1 || Math.Abs(to.Y) > 3.0 || dir.AngleTo(flat / (float)d) > 32.0 * Math.PI / 180.0)
                    continue;
                double k = 1.0 - d / YardGames.BlowerLen;
                if (e.IsPlayer)
                    _w.Force(e, (dir * 1100.0f + GdVec.Up * 120.0f) * (float)k);
                else
                    _w.Force(e, dir * (float)Math.Min(e.Mass, 15.0) * 30.0f * (float)k);
            }
            _w.Force(p, -dir * 150.0f);
            GustT[p.PeerId] = GustT.Get(p.PeerId, 0.0) - dt;
            if (GustT[p.PeerId] <= 0.0)
            {
                GustT[p.PeerId] = 0.12;
                _w.Gust(origin + dir * 0.6f, dir);
            }
        }

        /// <summary>toys.gd:568-579 _tick_tramp.</summary>
        public void TickTramp()
        {
            var tp = YardGames.Tramp;
            foreach (var e in _w.Entities)
            {
                if (!e.Rigid || e.Freeze || e.IsVehicle)
                    continue;
                double d = new Vector2(e.Pos.X - tp.X, e.Pos.Z - tp.Z).LengthGd();
                if (d > YardGames.TrampR)
                    continue;
                double feet = e.Pos.Y - (e.IsPlayer ? 0.85 : 0.25);
                if (feet > YardGames.TrampTop - 0.15 && feet < YardGames.TrampTop + 0.35 && e.Vel.Y < 1.0)
                {
                    e.Vel.Y = (float)YardGames.TrampV;
                    _w.Velocity(e);
                    if (e.IsPlayer)
                        _w.Fx("poof", e.Pos + GdVec.Down * 0.8f, 0.4);
                }
            }
        }

        /// <summary>toys.gd:611-628 prompt, from the last _c_me {bal, ammo, rcd} (null = key missing).</summary>
        public static string Prompt(string heldToy, long? bal, long? ammo, double? rcd)
        {
            long b = bal ?? 0;
            string up = b > 0 ? GdFormat.F("    {use} balloon (%d)", b) : "";
            switch (heldToy)
            {
                case "paintgun":
                {
                    long a = ammo ?? YardGames.PaintMax;
                    if (a <= 0)
                        return "=NO PAINT    {grab} put down" + up;
                    return GdFormat.F("={slap} fire    PAINT %d/%d    {grab} put down%s", a, YardGames.PaintMax, up);
                }
                case "rpg":
                    if ((rcd ?? 0.0) > 0.0)
                        return "=reloading    {grab} put down" + up;
                    return "={slap} fire    {grab} put down" + up;
                case "blower":
                    return "={slap} blow    {grab} put down" + up;
                case "frisbee":
                    return "={slap} fling    {grab} let go: drop" + up;
            }
            return GdStrings.StripEdges(up);
        }
    }
}
