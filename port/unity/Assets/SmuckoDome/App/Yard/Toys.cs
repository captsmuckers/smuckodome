using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// scripts/lobby/toys.gd:69-160 (P4-YARD-12, the slots half): the garage (karts, a cart, the office chair, the mower,
    /// a bathtub and the hot tub) and the toy rack (paint markers, the foam rocket launcher, the leaf blower, frisbees,
    /// four balloons on the post). Everything drives / floats itself home when flipped, abandoned or left lying around
    /// (Core <see cref="ToyRules"/> slots), the trampoline launches whatever lands on it, the rack refills paint and the
    /// kiddie pool washes it off. The balloon lift, rockets and the blower are here (P4-YARD-13); the paint marker's shots,
    /// splats and dry warning are <c>Toys.Paint.cs</c>.
    /// </summary>
    public sealed partial class Toys : YardPart
    {
        public readonly ToyRules R;
        readonly GdDict<int, int> _prevB = new GdDict<int, int>();
        /// <summary>toys.gd:43 _rcd: rpg slot -&gt; cooldown.</summary>
        readonly GdDict<int, double> _rcd = new GdDict<int, double>();
        /// <summary>toys.gd:48 _rockets: eid -&gt; {t, by}.</summary>
        readonly GdDict<int, (double T, int By)> _rockets = new GdDict<int, (double, int)>();
        /// <summary>stats.rockets (labs).</summary>
        public int Rockets;

        public Toys(LobbyMode mode, YardWorld w) : base(mode, w) { R = new ToyRules(w, mode.Game.Rng); }

        /// <summary>toys.gd:69-103 server_start.</summary>
        public override void ServerStart()
        {
            var g = Y.Garage;
            for (int i = 0; i < 4; i++)
                R.Slot("veh", "kart", new Vec3((float)Y.BayX[i], 0.6f, g.Z), 0.0);
            R.Slot("veh", "cart", new Vec3((float)Y.BayX[4], 0.7f, g.Z), 0.0);
            R.Slot("veh", "chair", new Vec3((float)Y.BayX[5], 0.7f, g.Z), 0.0);
            R.Slot("veh", "mower", new Vec3((float)Y.BayX[6], 0.7f, g.Z), 0.0);
            R.Slot("veh", "tub", new Vec3(-11.5f, 0.8f, 23.0f), 0.0);
            R.Slot("veh", "hottub", new Vec3(-7.0f, 0.9f, 23.0f), 0.0);
            var top = Y.Rack + new Vec3(0, (float)(Y.BenchH + 0.05), 0.15f);
            for (int i = 0; i < 2; i++)
                R.Slot("toy", "paintgun", top + new Vec3((float)(-2.9 + i * 0.9), 0.1f, 0), 0.0);
            R.Slot("toy", "rpg", top + new Vec3(-0.8f, 0.12f, 0), 90.0);
            R.Slot("toy", "blower", top + new Vec3(0.8f, 0.16f, 0), 0.0);
            for (int i = 0; i < 2; i++)
                R.Slot("toy", "frisbee", top + new Vec3((float)(2.0 + i * 0.75), 0.04f, 0), 0.0);
            for (int i = 0; i < 4; i++)
                R.Slot("toy", "balloon", Y.BalloonPost + new Vec3((float)(-0.5 + (i % 2) * 1.0), (float)(2.1 + (i / 2) * 0.45), (float)(-0.25 + (i / 2) * 0.5)), 0.0);
            for (int i = 0; i < R.Slots.Count; i++)
                R.SpawnSlot(i);
            MarkSlots();
        }

        /// <summary>toys.gd:113-114 _spawn_slot's set_meta("slot", i), and the held-tool flag (prop.gd: data "tool" makes
        /// Slap route to the mode while held) on fresh slot entities.</summary>
        void MarkSlots()
        {
            for (int i = 0; i < R.Slots.Count; i++)
                if (W.Entity(R.Slots[i].Id) is EntityBase e && !e.Meta.ContainsKey("slot"))
                {
                    e.Meta["slot"] = (long)i;
                    string toy = R.Slots[i].Toy;
                    if (toy == "paintgun" || toy == "rpg" || toy == "blower")
                        e.Meta["tool"] = toy;
                }
        }

        /// <summary>toys.gd:122-128 slot_entity: the n-th live entity of a toy / vehicle kind.</summary>
        public IEntity? SlotEntity(string toy, int n = 0)
        {
            foreach (var s in R.Slots)
                if (s.Toy == toy)
                {
                    if (n == 0)
                        return W.Entity(s.Id);
                    n--;
                }
            return null;
        }

        /// <summary>toys.gd:137-150 tick (the parts that need no aim: slots, balloons, trampoline, refill, wash).</summary>
        public override void Tick(double dt)
        {
            foreach (var k in _rcd.Keys())
                _rcd[k] = System.Math.Max(0.0, _rcd[k] - dt);
            foreach (var k in _cd.Keys())
                _cd[k] = System.Math.Max(0.0, _cd[k] - dt);
            TickInputs();
            R.TickSlots(dt);
            MarkSlots();
            R.TickFloats(dt, Mode.Clock);
            R.TickTramp();
            TickShots(dt);
            TickRockets(dt);
            R.TickRefill(dt);
            R.TickWash(dt);
        }

        /// <summary>toys.gd:153-161 _tick_inputs: Use lets the top balloon go while floating.</summary>
        void TickInputs()
        {
            foreach (var kv in Mode.Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null || !p.Valid)
                    continue;
                int pid = p.PeerId;
                int b = Mode.Game.Inputs.TryGetValue(pid, out var f) ? (int)f.Held : 0;
                int pressed = b & ~_prevB.Get(pid, 0);
                _prevB[pid] = b;
                if ((pressed & 8) != 0 && p.Vehicle == null && R.BalloonsOf(pid) > 0)
                    R.LetGo(W.Player(pid)!);
            }
        }

        /// <summary>toys.gd:346-354 on_tool: Slap held with a tool in your hands.</summary>
        public void OnTool(IPlayer p, IEntity t, double dt)
        {
            string toy = t is PropBody pb && pb.Data.TryGetValue("toy", out var tv) && tv is string ts ? ts : "";
            if (toy == "paintgun")
                FirePaint(p, t);
            else if (toy == "rpg")
                FireRocket(p, t);
            else if (toy == "blower" && W.Player(p.PeerId) is YardBody pbody && W.Alive(t.Eid) is YardBody tb)
                R.Blow(pbody, tb, dt);
        }

        /// <summary>toys.gd:357-360 _aim_dir without a crosshair (Paintball.aim_shot's no-target branch: the aim's
        /// heading, its pitch + 22 degrees, clamped to -14..40).</summary>
        static Vec3 AimDir(IPlayer p)
        {
            var aim = p.Aim;
            var flat = new Vec3(aim.X, 0, aim.Z);
            flat = flat.Length() < 0.05f ? new Vec3(0, 0, -1) : Vec3.Normalize(flat);
            double pitch = System.Math.Asin(GdMath.Clamp(aim.Y, -1.0, 1.0));
            double elev = GdMath.Clamp(pitch + 22.0 * System.Math.PI / 180.0, -14.0 * System.Math.PI / 180.0, 40.0 * System.Math.PI / 180.0);
            return Vec3.Normalize(flat * (float)System.Math.Cos(elev) + Vec3.UnitY * (float)System.Math.Sin(elev));
        }

        /// <summary>toys.gd:467-487 _fire_rocket: a foam rocket that splats on whatever it touches (or blows after
        /// ROCKET_LIFE), kicking the shooter back.</summary>
        void FireRocket(IPlayer p, IEntity t)
        {
            int slot = t.Meta.TryGetValue("slot", out var sv) ? (int)GdVar.Int(sv) : 0;
            if (_rcd.Get(slot, 0.0) > 0.0)
                return;
            _rcd[slot] = Y.RpgCd;
            var dir = AimDir(p);
            var origin = t.Position + dir * 0.95f + Vec3.UnitY * 0.05f;
            var parts = new System.Collections.Generic.List<object?>
            {
                new GdDict<string, object?> { ["size"] = new System.Collections.Generic.List<object?> { 0.16, 0.16, 0.5 }, ["color"] = new System.Collections.Generic.List<object?> { 0.35, 0.6, 0.3 } },
                new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.13, ["offset"] = new System.Collections.Generic.List<object?> { 0.0, 0.0, -0.28 }, ["color"] = new System.Collections.Generic.List<object?> { 1.0, 0.55, 0.15 } },
            };
            var r = Mode.Game.Spawn("prop", origin, (float)System.Math.Atan2(-dir.X, -dir.Z), new SpawnData { Values = new GdDict<string, object?> {
                ["toy"] = "rocket", ["name"] = "", ["mass"] = 0.8, ["gravity"] = 0.2, ["damp"] = 0.0, ["adamp"] = 2.0, ["fragility"] = 0.0, ["splat"] = true,
                ["nograb"] = true, ["life"] = Y.RocketLife + 1.0, ["vel"] = new System.Collections.Generic.List<object?> { (double)(dir.X * 15f), (double)(dir.Y * 15f), (double)(dir.Z * 15f) },
                ["parts"] = parts } });
            r.Meta["last_toucher"] = (long)p.PeerId;
            _rockets[r.Eid] = (0.0, p.PeerId);
            p.ApplyCentralImpulse(-dir * 120.0f);
            Mode.Game.Fx("poof", origin, 0.5);
            Rockets++;
        }

        /// <summary>toys.gd:490-502 _tick_rockets.</summary>
        void TickRockets(double dt)
        {
            foreach (var id in _rockets.Keys())
            {
                var r = W.Entity(id);
                if (r == null)
                {
                    _rockets.Remove(id);
                    continue;
                }
                var (t, by) = _rockets[id];
                t += dt;
                _rockets[id] = (t, by);
                if (t > Y.RocketLife)
                {
                    _rockets.Remove(id);
                    R.Blast(r.Position, by);
                    Mode.Game.Despawn(id);
                }
            }
        }

        /// <summary>toys.gd:505-509 on_splat: a rocket splats on whatever it touches: the comedy blast.</summary>
        public void OnSplat(IProp prop)
        {
            if (_rockets.TryGetValue(prop.Eid, out var rk))
            {
                _rockets.Remove(prop.Eid);
                R.Blast(prop.Position, rk.By);
            }
        }

        public override string Prompt(string heldToy, Vec3 pos, GdDict<string, object?>? me)
        {
            long? Get(string k) => me != null && me.TryGetValue(k, out var v) ? GdVar.Int(v) : (long?)null;
            double? rcd = me != null && me.TryGetValue("rcd", out var r) ? GdVar.Float(r) : (double?)null;
            return ToyRules.Prompt(heldToy, Get("bal"), Get("ammo"), rcd);
        }
    }
}
