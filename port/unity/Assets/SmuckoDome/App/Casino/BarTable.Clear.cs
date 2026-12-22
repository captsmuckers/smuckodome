using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using B = SmuckoDome.Core.Casino.BarRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// Clearing stale glasses (2026-12-20, the owner: nothing at LILITH'S appears or disappears without her hand; it used to go
    /// up in a puff after 40 s untouched). A served drink (or scratcher) left standing on the counter past its time is queued
    /// for her; when she's free (no order waiting, between orders as the serve allows) she walks over, picks it up by hand,
    /// carries it to the glass rack at the back bar and puts it away there, and that's when it's gone. Orders that come in
    /// meanwhile wait for her (a clear is short). A player who grabs it first keeps it (the job stops, she walks home). A glass
    /// she can't reach (on the floor, a table, the ledge) stays where it is, and only goes quietly once nobody can see it
    /// (<see cref="Seen"/>); one that fell out of the world goes at once.
    /// </summary>
    public sealed partial class BarTable
    {
        /// <summary>On the casino floor a glass can be seen from this far with nothing solid between (m).</summary>
        public const float SeenR = 30f;
        /// <summary>Over this many glasses about, the idlest nobody can see goes at once; over <see cref="FullMugs"/>, the idlest whatever
        /// (the casino stays a handful of entities).</summary>
        public const int HardMugs = MaxMugs + 6, FullMugs = 40;

        /// <summary>Stale glasses waiting for her, oldest first.</summary>
        readonly List<int> _stale = new List<int>();

        public sealed class Clearing
        {
            public int Eid, Drink;
            public bool Card, Ret, Picked, Captured = true;
            public double T0, Pick, Put, Total;
            /// <summary>Room space: where she started and faced, her spot at the counter by the glass, the glass's bottom.</summary>
            public float FromX, FromZ, FromFx, FromFz, SpotX, SpotZ, GX, GY, GZ;
            public Walk? Go, Carry, Home;
            public Vec3 SpotFace => Ret ? North : Cust;
        }

        Clearing? _clearing;
        /// <summary>The clear she's on (labs), the clears done and stopped (a player took it first).</summary>
        public Clearing? ClearingNow => _clearing;
        public int Cleared, ClearsStopped;

        /// <summary>Is this (world) point on the counter's top, where her hand reaches?</summary>
        static bool OnCounter(Vec3 world)
        {
            var r = world - L.C;
            if (Math.Abs(r.Y - CasinoRoom.BarH) > 0.4f)
                return false;
            // (LILITH'S in the lounge, 2026-12-20: a straight counter, no north return)
            return Math.Abs(r.X - CasinoRoom.BarX) <= CasinoRoom.BarD * 0.5f + 0.15f && r.Z >= CasinoRoom.BarZ0 - 0.1f && r.Z <= CasinoRoom.BarZ1 + 0.1f;
        }

        /// <summary>Could a player see a glass here go? Anyone in the lounge sees all of the lounge; elsewhere within <see cref="SeenR"/>
        /// and nothing solid between (2026-12-22: it was 12 m, and the lounge is 14 m long).</summary>
        public bool Seen(Vec3 world)
        {
            bool lounge = CasinoRoom.InLounge(world);
            foreach (var p in Casino.Mode.Players())
            {
                if (lounge && CasinoRoom.InLounge(p.Position))
                    return true;
                if (!CasinoRoom.InCasino(p.Position) || Vec3.Distance(p.Position, world) > SeenR)
                    continue;
                if (Vec3.Distance(p.Position, world) < 4f)
                    return true;
                // (from the head, and from the camera's height behind it: it looks over things)
                foreach (float up in new[] { 0.7f, 1.9f })
                {
                    var hit = Btn.SolidHit(p.Position + new Vec3(0, up, 0), world + new Vec3(0, 0.15f, 0));
                    if (hit == null || Vec3.Distance(hit.Value, world) < 0.4f)
                        return true;
                }
            }
            return false;
        }

        /// <summary>A glass past its time: hers to clear if it's on the counter, else it waits until nobody can see it go.</summary>
        void Stale(int id, IEntity e)
        {
            if (_stale.Contains(id) || (_clearing != null && _clearing.Eid == id))
                return;
            if (OnCounter(e.Position))
                _stale.Add(id);
            else if (!Seen(e.Position))
                DropMug(id);
        }

        /// <summary>Every tick (server): the clear she's on, else the next stale glass when she's free.</summary>
        void TickClear()
        {
            _stale.RemoveAll(id => !(Alive(id) is IEntity e) || Held(e) || !Mugs.ContainsKey(id));
            if (_clearing != null)
            {
                var c = _clearing;
                double t = _now - c.T0;
                var e = Alive(c.Eid);
                if (!c.Picked)
                {
                    if (e == null || Held(e) || !OnCounter(e.Position))
                    {
                        // (a player took it, or it got knocked off: the job stops, she walks home from the counter)
                        ClearsStopped++;
                        _herX = c.SpotX;
                        _herZ = c.SpotZ;
                        _herFace = c.SpotFace;
                        _freeAt = _now;
                        _homeAt = _now + HomeWait + PlanWalk(new Vec2(c.SpotX, c.SpotZ), Flat(c.SpotFace), new Vec2(CasinoRoom.LilithX, HomeZ), Flat(Cust)).Time;
                        _clearing = null;
                        Bcast("_c_clear_stop");
                        return;
                    }
                    if (t >= c.Pick)
                    {
                        c.Picked = true;
                        Cleared++;
                        Mugs.Remove(c.Eid);
                        Cards.Remove(c.Eid);
                        Casino.Game.Despawn(c.Eid);   // (in her hand now: the counter's glass is gone at her hand's contact)
                    }
                }
                if (t < c.Total)
                    return;
                var (rx, rz) = StationAt("glasses");
                _herX = rx;
                _herZ = rz;
                _herFace = StationFace("glasses");
                _freeAt = _now;
                _homeAt = _now + HomeWait + (c.Home?.Time ?? 0.0);
                _clearing = null;
            }
        }

        static Vec2 Flat(Vec3 v) => new Vec2(v.X, v.Z);

        /// <summary>Starts clearing the oldest stale glass (she's free and nobody's waiting on an order).</summary>
        bool StartClear()
        {
            while (_stale.Count > 0)
            {
                int id = _stale[0];
                _stale.RemoveAt(0);
                var e = Alive(id);
                if (e == null || Held(e) || !Mugs.TryGetValue(id, out var mg) || !OnCounter(e.Position))
                    continue;
                var c = new Clearing { Eid = id, Drink = mg.D, Card = mg.Card, T0 = _now };
                var r = e.Position - L.C;
                c.GX = r.X;
                c.GY = CasinoRoom.BarH;
                c.GZ = r.Z;
                c.SpotX = SpotX;   // (no return: always from behind the front counter)
                c.Captured = Lilith.TakesOn;
                c.SpotZ = Math.Clamp(r.Z + (c.Captured ? Lilith.TakeOf("clear")!.MarkRight : 0f), SpotZ0, SpotZ1);
                bool home = _now >= _homeAt;
                c.FromX = home ? CasinoRoom.LilithX : _herX;
                c.FromZ = home ? HomeZ : _herZ;
                var ff = home ? Cust : _herFace;
                c.FromFx = ff.X;
                c.FromFz = ff.Z;
                PlanClear(c);
                _clearing = c;
                Bcast("_c_clear", ClearArgs(c, 0.0));
                return true;
            }
            return false;
        }

        /// <summary>Her clear's walks and times (server and clients: the same numbers in, the same plan out): to the counter by
        /// the glass, the reach (0.9 s) and the pick, to the rack, the put-away, done.</summary>
        static void PlanClear(Clearing c)
        {
            var (rx, rz) = StationAt("glasses");
            var rf = StationFace("glasses");
            c.Go = PlanWalk(new Vec2(c.FromX, c.FromZ), new Vec2(c.FromFx, c.FromFz), new Vec2(c.SpotX, c.SpotZ), Flat(c.SpotFace));
            c.Pick = c.Go.Time + (c.Captured ? B.ClearPick : 1.1);
            c.Carry = PlanWalk(new Vec2(c.SpotX, c.SpotZ), Flat(c.SpotFace), new Vec2(rx, rz), Flat(rf));
            c.Put = c.Pick + (c.Captured ? B.ClearTake - B.ClearPick + c.Carry.Time + 0.93 / B.TakePace : 0.5 + c.Carry.Time + 1.0);
            c.Total = c.Captured ? c.Pick + B.ClearTake - B.ClearPick + c.Carry.Time + B.ReachTake : c.Put + 0.6;
            c.Home = PlanWalk(new Vec2(rx, rz), Flat(rf), new Vec2(CasinoRoom.LilithX, HomeZ), Flat(Cust));
        }

        static object?[] ClearArgs(Clearing c, double elapsed) => new object?[]
        {
            (long)c.Eid, (long)c.Drink, elapsed, (double)c.FromX, (double)c.FromZ, (double)c.FromFx, (double)c.FromFz,
            (double)c.SpotX, (double)c.SpotZ, c.Ret ? 1L : 0L, (double)c.GX, (double)c.GY, (double)c.GZ, c.Card ? 1L : 0L, c.Captured ? 1L : 0L,
        };

        /// <summary>The rack spot at the back bar where she puts a glass away (world): low, in front of her at the glasses.</summary>
        static UnityEngine.Vector3 RackAt()
        {
            var (rx, rz) = StationAt("glasses");
            var f = StationFace("glasses");
            return L.At(new Vec3(rx, 0f, rz) + f * 0.45f + new Vec3(0, 0.9f, 0)).ToUnity();
        }

        /// <summary>Client: her clear, the same plan on every client.</summary>
        void OnClear(List<object?> a)
        {
            if (a.Count < 15)
                return;
            var c = new Clearing
            {
                Eid = (int)I(a[0]), Drink = (int)I(a[1]), FromX = (float)GdVar.Float(a[3]), FromZ = (float)GdVar.Float(a[4]),
                FromFx = (float)GdVar.Float(a[5]), FromFz = (float)GdVar.Float(a[6]), SpotX = (float)GdVar.Float(a[7]), SpotZ = (float)GdVar.Float(a[8]),
                Ret = I(a[9]) != 0, GX = (float)GdVar.Float(a[10]), GY = (float)GdVar.Float(a[11]), GZ = (float)GdVar.Float(a[12]), Card = I(a[13]) != 0, Captured = I(a[14]) != 0,
            };
            if (c.Drink < 0 || c.Drink >= B.Drinks.Length)
                return;
            PlanClear(c);
            ClientClears++;
            var her = Lilith.Current;
            if (her == null)
                return;   // (Earl's stand-in, the server and tests: nothing to animate)
            her.Planner ??= PlanWorld;
            her.ClearRoutine(new Lilith.ClearSpec
            {
                GoWalk = ToSpec(c.Go!), CarryWalk = ToSpec(c.Carry!), HomeWalk = ToSpec(c.Home!),
                Pick = (float)c.Pick, Put = (float)c.Put, Total = (float)c.Total, Elapsed = (float)GdVar.Float(a[2]),
                PickAt = L.At(new Vec3(c.GX, c.GY, c.GZ)).ToUnity(), PutAt = RackAt(),
                Model = c.Card ? "card" : HoldModel(c.Drink), Fill = B.Drinks[c.Drink].Id, Captured = c.Captured, Away = (float)(B.ClearTake - B.ClearPick),
                OnTaken = () =>
                {
                    // (hers is drawn from now on, not the real one; it goes a moment later or already has)
                    if (Casino.Game.Entities.TryGetValue(c.Eid, out var e) && e is PropBody pb && pb.Valid)
                        foreach (var r in pb.GetComponentsInChildren<UnityEngine.Renderer>(true))
                            r.forceRenderingOff = true;
                },
            });
        }

        /// <summary>Clears this client heard of (labs).</summary>
        public int ClientClears;
    }
}
