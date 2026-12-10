// Card P4-LC-03: games/lawn_chairs/game.gd seat decisions (_free_chair_near, _try_sits, _seat, _culprit, _seat_tick) ->
// port/core/Modes/LawnChairs/ChairSeats.cs, against golden/lawn_chairs_seats.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.LawnChairs;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.LawnChairs
{
    public class ChairSeatsTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        /// <summary>A chair row: [eid, pos, [bx, by, bz], vel, angvel, grabbers].</summary>
        static void SetChair(LcChair c, JsonElement row)
        {
            c.Pos = ModeJson.Vec(row[1]);
            c.BX = ModeJson.Vec(row[2][0]);
            c.BY = ModeJson.Vec(row[2][1]);
            c.BZ = ModeJson.Vec(row[2][2]);
            c.Vel = ModeJson.Vec(row[3]);
            c.AngVel = ModeJson.Vec(row[4]);
            c.Grabbers = row[5].GetInt32();
        }

        static List<object> Calls(LcState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "fx": o.Add(new object[] { "fx", c.Text, ModeJson.V3(c.V), ChairSeats.SeatPoofScale }); break;
                    case "jump_gun": o.Add(new object[] { "jump_gun", c.A }); break;
                    case "dog_flee": o.Add(new object[] { "dog_flee" }); break;
                    case "force": o.Add(new object[] { "force", c.A, ModeJson.V3(c.V) }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(LcState s, LcRoster r, LcSeats t) => new
        {
            seats = s.SeatOf.Select(kv => new object[] { kv.Key, kv.Value.Alive ? kv.Value.Eid : 0 }).ToList(),
            sitter = P(s.SitterOf),
            held = P(s.HeldSince),
            holder = P(s.HolderOf),
            slap_log = s.SlapLog.Keys(),
            sep = s.Sep.Select(sp => new object[] { sp.Pid, sp.Chair.Alive ? sp.Chair.Eid : 0 }).ToList(),
            steals = P(s.Steals),
            heckle = P(s.HeckleSteals),
            calm = P(t.Calm),
            dog = new object[] { s.DogState, s.DogChair, s.DogLife },
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Pos), ModeJson.V3(kv.Value.Vel),
                t.Players[kv.Key].Knocked, ModeJson.V3(t.Players[kv.Key].Facing) }).ToList(),
            chairs = s.Chairs.Where(c => c.Alive).Select(c => new object[] { c.Eid, c.State, ModeJson.V3(c.Vel), ModeJson.V3(c.AngVel) }).ToList(),
        };

        [Test]
        public void FreeNear() => Golden.Run("lawn_chairs_seats", "free_near", item =>
        {
            var s = new LcState();
            foreach (var row in item.In.List("chairs"))
            {
                var c = new LcChair { Eid = row[0].GetInt32() };
                SetChair(c, row);
                int how = row[6].GetInt32();
                if (how == 1)
                    s.SitterOf[c.Eid] = 40 + s.Chairs.Count;
                if (how == 3)
                    c.Alive = false;
                s.Chairs.Add(c);
            }
            var best = ChairSeats.FreeChairNear(s, ModeJson.Vec(item.In.Get("pos")), item.In.Double("r"));
            return new { eid = best?.Eid ?? 0 };
        });

        [Test]
        public void SeatTicks() => Golden.Run("lawn_chairs_seats", "seat_ticks", item =>
        {
            var s = new LcState();
            var r = new LcRoster();
            var t = new LcSeats();
            foreach (var row in item.In.List("chairs"))
            {
                var c = new LcChair { Eid = row[0].GetInt32() };
                SetChair(c, row);
                s.Chairs.Add(c);
            }
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                r.Bodies[pid] = new LcBody { Pid = pid, PName = kind == 1 ? nm : "", Mass = 70.0, Pos = ModeJson.Vec(row[3]) };
                t.Players[pid] = new LcSeatPlayer { Pid = pid };
                if (kind == 0)
                    r.Names[pid] = nm;
                s.Alive.Add(pid);
            }
            if (item.In.Bool("dog"))
                s.Dog = 900;
            LcChair Ch(int eid) => s.Chairs.First(c => c.Eid == eid);
            foreach (var o in item.In.List("opening"))
                ChairSeats.Seat(s, r.Bodies[o[0].GetInt32()], Ch(o[1].GetInt32()));
            var want = item.Out.Get("steps").EnumerateArray().ToList();
            var steps = new List<object> { new { calls = Calls(s), state = State(s, r, t) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                foreach (var pr in op.List("p"))
                {
                    int pid = pr[0].GetInt32();
                    var b = r.Bodies[pid];
                    var sp = t.Players[pid];
                    b.Pos = ModeJson.Vec(pr[1]);
                    b.Vel = ModeJson.Vec(pr[2]);
                    sp.Knocked = pr[3].GetDouble();
                    sp.GrabKind = pr[4].GetString()!;
                    sp.GrabId = pr[5].GetInt32();
                    sp.Strength = pr[6].GetDouble();
                    b.Eliminated = pr[7].GetBoolean();
                    if (b.Eliminated)
                        s.Alive.Remove(pid);
                    else if (!s.Alive.Contains(pid))
                        s.Alive.Add(pid);
                }
                foreach (var cr in op.List("c"))
                    SetChair(Ch(cr[0].GetInt32()), cr);
                if (op.Has("lost"))
                {
                    var c = Ch(op.Int("lost"));
                    foreach (var q in t.Players.Values())
                        if (q.GrabKind == "chair" && q.GrabId == c.Eid)
                        {
                            q.GrabKind = "";
                            q.GrabId = 0;
                        }
                    if (s.DogChair == c.Eid)
                        s.DogChair = 0;
                    c.Alive = false;
                }
                if (op.Has("gone"))
                {
                    int gone = op.Int("gone");
                    r.Bodies.Remove(gone);
                    t.Players.Remove(gone);
                    foreach (var q in t.Players.Values())
                        if (q.GrabKind == "player" && q.GrabId == gone)
                        {
                            q.GrabKind = "";
                            q.GrabId = 0;
                        }
                }
                if (op.Has("slap"))
                {
                    var sl = op.Get("slap");
                    t.LastSlapper[sl[0].GetInt32()] = (sl[1].GetInt32(), sl[2].GetDouble());
                }
                if (op.Has("calm"))
                {
                    var cl = op.Get("calm");
                    t.Calm[cl[0].GetInt32()] = cl[1].GetInt32();
                }
                if (op.Has("stage"))
                    s.Stage = op.Str("stage");
                if (op.Has("dog"))
                {
                    var d = op.Get("dog");
                    s.DogState = d[0].GetString()!;
                    s.DogChair = d[1].GetInt32();
                    s.DogLife = d[2].GetDouble();
                }
                var tries = op.IntList("tries");
                if (tries.Count > 0)
                    ChairSeats.TrySits(s, r, t, tries);
                ChairSeats.SeatTick(s, r, t);
                s.Now += op.Double("dt");
                var calls = Calls(s);
                // the golden writes the state only on some steps: compare what it has
                if (k + 1 < want.Count && want[k + 1].Has("state"))
                    steps.Add(new { calls, state = State(s, r, t) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        });
    }
}
