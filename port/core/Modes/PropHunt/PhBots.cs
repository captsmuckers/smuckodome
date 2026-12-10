using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PropHunt
{
    /// <summary>
    /// games/prop_hunt/game.gd:1650-2101, the bots. The prop bots (card P4-PH-05, 1650-1856): walk to a cluster of one
    /// kind of thing (find_slot), become one more of it, step into the gap and lock; slip away after their own taunt
    /// when no hunter is near; sloppy ones sometimes bolt from a hunter at arm's length. The hunter bots (card
    /// P4-PH-06, 1851-2101): hear sounds off by a couple of metres, see moving things that should stand still, probe
    /// lukewarm suspects with a ball, grab only a hot one, else follow the last sound or sweep the rooms. Brains in
    /// <see cref="PhState.Bs"/>, spots in <see cref="PhState.Slots"/>. find_slot's shape query (is this spot free?) is
    /// <c>blocked</c>; _bot_look's sight ray is <c>los</c>.
    /// The gate is `Modes.PropHunt.PhBotsTests` (golden prop_hunt_rules/bots_props and bots_hunt).
    /// </summary>
    public static class PhBots
    {
        /// <summary>game.gd:1650-1656 bot_input for a prop (_bot_prop 1783-1838 with _brain, _route, _steer,
        /// _decoy_nodes, find_slot). <paramref name="skill"/> = BotBrain.skill(pid). Null = no body.</summary>
        public static InputFrame? PropInput(PhState s, PhRoster r, int pid, Func<int, double> skill, Func<Vector3, bool> blocked,
            GodotGlobalRandom g)
        {
            var p = r.Bodies.Has(pid) ? r.Bodies[pid] : null;   // _player(pid): no body -> null
            if (p == null)
                return null;
            return BotProp(s, r, pid, p, skill, blocked, g);
        }

        /// <summary>game.gd:1857-2101 the hunter bots (card P4-PH-06): bot_input for a hunter (_bot_hunter, _bot_hunt,
        /// _bot_listen, _bot_look, _bot_suspect, _bot_ball_near, _bot_sweep, _off_spot over <see cref="PhState.Layout"/>,
        /// SWEEP / HOT / WARM). <paramref name="los"/> = _bot_look's sight ray from the hunter to a prop is clear;
        /// <paramref name="aimError"/> = BotBrain.aim_error(pid, 0.8); a throw is <see cref="PhCallKind.ThrowAt"/>.
        /// Null = no body.</summary>
        public static InputFrame? HuntInput(PhState s, PhRoster r, int pid, Func<int, double> skill, Func<PhBody, PhBody, bool> los,
            Func<int, Vector3> aimError, GodotGlobalRandom g, PhEvents ev)
        {
            var p = r.Bodies.Has(pid) ? r.Bodies[pid] : null;   // _player(pid): no body -> null
            if (p == null)
                return null;
            return BotHunter(s, r, pid, p, skill, los, aimError, g, ev);
        }

        // ------------------------------------------------------------ prop bots (card P4-PH-05)

        /// <summary>game.gd:1659-1662 _brain: the bot's memory, created on first use (the defaults already match the
        /// GDScript dict: slot {}, tgt 0, goal INF, re/since/stuck 0, noise_t -10, tick 0).</summary>
        static PhBotBrain Brain(PhState s, int pid)
        {
            if (!s.Bs.Has(pid))
                s.Bs[pid] = new PhBotBrain();
            return s.Bs[pid];
        }

        /// <summary>game.gd:1666-1684 _route: the next point to walk to from pos toward goal, through the room doors
        /// (the walls have few gaps).</summary>
        static Vector3 Route(Vector3 pos, Vector3 goal)
        {
            string a = PhRules.RoomOf(pos);
            string b = PhRules.RoomOf(goal);
            if (a == b)
                return goal;
            if (a == "bath")
                return pos.Z < -9.6 && Math.Abs(pos.X - PhRules.BathDoor.X) > 0.5
                    ? PhRules.BathDoor + new Vector3(0, 0, -0.9f)
                    : PhRules.BathDoor + new Vector3(0, 0, 1.0f);
            if (b == "bath" && a == "living")
                return pos.Z > -8.6 && Math.Abs(pos.X - PhRules.BathDoor.X) > 0.5
                    ? PhRules.BathDoor + new Vector3(0, 0, 1.0f)
                    : PhRules.BathDoor + new Vector3(0, 0, -1.0f);
            if (a != "yard")
            {
                double[] d = PhRules.Doors[a];
                if (pos.Z < PhRules.ZF - 0.8 && Math.Abs(pos.X - d[0]) > d[1] - 0.5)
                    return new Vector3((float)d[0], 0, (float)(PhRules.ZF - 1.0));
                return new Vector3((float)d[0], 0, (float)(PhRules.ZF + 1.0));
            }
            double[] dd = PhRules.Doors[b == "bath" ? "living" : b];
            if (pos.Z > PhRules.ZF + 0.3 && Math.Abs(pos.X - dd[0]) > dd[1] - 0.5)
                return new Vector3((float)dd[0], 0, (float)(PhRules.ZF + 1.0));
            return new Vector3((float)dd[0], 0, (float)(PhRules.ZF - 1.2));
        }

        /// <summary>game.gd:1686-1700 _steer: walk toward goal through the doors; sprint when far; a stuck bot jumps
        /// (b |= 1) and veers off by a random angle. Sets "a" (the aim), so the frame carries it.</summary>
        static InputFrame Steer(PhBotBrain br, PhBody p, Vector3 goal, bool sprint, GodotGlobalRandom g)
        {
            Vector3 pos = p.Pos;
            Vector3 to = Route(pos, goal);
            Vector2 d = new Vector2(to.X - pos.X, to.Z - pos.Z);
            if (d.LengthGd() < 0.3)
                return Frame(Vector2.Zero, 0, p.Facing);
            Vector2 m = d.Normalized() * (float)GdMath.Clamp(d.LengthGd() / 1.0, 0.3, 1.0);
            int b = sprint && d.LengthGd() > 2.0 ? 16 : 0;
            float hv = new Vector2(p.Vel.X, p.Vel.Z).LengthGd();
            br.Stuck = hv < 0.35 ? br.Stuck + 0.0167 : 0.0;
            if (br.Stuck > 0.8)
            {
                b |= 1;
                br.Stuck = -0.4;
                m = m.Rotated(g.RandfRange(-1.3, 1.3));
            }
            return Frame(m, b, new Vector3(m.X, 0, m.Y));
        }

        /// <summary>game.gd:1703-1709 _decoy_nodes: the real scenery entities (skip ids with no entity).</summary>
        static List<PhEnt> DecoyNodes(PhState s)
        {
            var o = new List<PhEnt>();
            foreach (int id in s.Decoys)
            {
                var e = s.Ents.Get(id, null!);
                if (e != null)
                    o.Add(e);
            }
            return o;
        }

        /// <summary>game.gd:1713-1763 find_slot: a free spot next to a cluster of the same thing. Returns null for the
        /// GDScript {} (no spot). <paramref name="blocked"/> is the shape query (is this spot free?).</summary>
        static PhBotSlot? FindSlot(PhState s, int pid, int wantKind, Vector3 near, bool away, Func<Vector3, bool> blocked,
            GodotGlobalRandom g)
        {
            List<PhEnt> ds = DecoyNodes(s);
            var cands = new List<PhEnt>();
            foreach (var e in ds)
            {
                int k = e.Kind;
                if (wantKind >= 0 && k != wantKind)
                    continue;
                int n = 0;
                foreach (var o in ds)
                {
                    if (o.Eid != e.Eid && o.Kind == k && PhRules.Flat(o.Pos, e.Pos) < 3.5)
                        n += 1;
                }
                if (n >= 2)
                    cands.Add(e);
            }
            g.Shuffle(cands);
            if (near != GdVec.Inf && away)
                cands = cands.FindAll(c => PhRules.Flat(c.Pos, near) > 6.0);   // (bots moving on after a taunt)
            else if (near != GdVec.Inf)
                GdSort.Custom(cands, (a, b) => PhRules.Flat(a.Pos, near) < PhRules.Flat(b.Pos, near));
            foreach (var e in cands)
            {
                int k = e.Kind;
                Vector3 size = PhRules.Kinds[k].Size;
                double r = Math.Max(size.X, size.Z) + 0.25;
                double a0 = (double)g.Randf() * GdMath.TAU;
                for (int i = 0; i < 10; i++)
                {
                    double a = a0 + GdMath.TAU * i / 10.0;
                    Vector3 pos = e.Pos + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)r;
                    pos.Y = 0;
                    if (pos.X < PhRules.X0 + 0.6 || pos.X > PhRules.X1 - 0.6 || pos.Z < PhRules.ZB + 0.6 || pos.Z > PhRules.ZY - 0.6
                        || Math.Abs(pos.Z - PhRules.ZF) < 0.7)
                        continue;
                    bool taken = false;
                    foreach (var kv in s.Slots)
                    {
                        if (kv.Key != pid && PhRules.Flat(kv.Value, pos) < 1.1)
                            taken = true;
                    }
                    if (taken)
                        continue;
                    if (blocked(pos))
                        continue;
                    s.Slots[pid] = pos;
                    return new PhBotSlot(e.Eid, k, pos);
                }
            }
            return null;
        }

        /// <summary>game.gd:1783-1838 _bot_prop: walk to a cluster of one kind of thing, become one more of it, step
        /// into the gap and lock; slip away after their own taunt when no hunter is near; sloppy ones sometimes bolt
        /// from a hunter at arm's length.</summary>
        static InputFrame BotProp(PhState s, PhRoster r, int pid, PhBody p, Func<int, double> skill, Func<Vector3, bool> blocked,
            GodotGlobalRandom g)
        {
            PhBotBrain br = Brain(s, pid);
            double sk = (!s.Lab.StartsWith("ph_", StringComparison.Ordinal) || s.Lab == "ph_bots") ? skill(pid) : 0.7;
            br.Tick += 1;
            PhBotSlot? slot = br.Slot;
            if (slot == null || !s.Ents.Has(slot.Src))
            {
                slot = FindSlot(s, pid, -1, br.AwayFrom ?? GdVec.Inf, br.AwayFrom != null, blocked, g);
                br.Slot = slot;
                br.Since = 0.0;
                if (slot == null)
                    return Frame(Vector2.Zero, 0);
            }
            if (!s.Disg.Has(pid))
            {
                Vector3 sp = s.Ents[slot.Src].Pos;
                if (PhRules.Flat(p.Pos, sp) > 1.6 || PhRules.RoomOf(p.Pos) != PhRules.RoomOf(sp))
                    return Steer(br, p, sp, true, g);
                Vector3 to = sp - p.Pos;
                return Frame(Vector2.Zero, br.Tick % 2 == 0 ? 8 : 0, to.Normalized());
            }
            Vector3 slotPos = slot.Pos;
            br.Since += 0.0167;
            double nearH = 99.0;
            foreach (var h in PhRules.Hunters(s, r))
                nearH = Math.Min(nearH, PhRules.Flat(h.Pos, p.Pos));
            bool labGate = s.Lab == "" || s.Lab == "ph_bots";
            if (s.Locked.Has(pid) && s.Released && labGate)
            {
                // Relocate after my taunt (it just told everyone where I am), when it's safe to move.
                bool heardMe = s.Now - s.LastTaunt.Get(pid, -99.0) < 1.0;
                if (heardMe && nearH > 15.0 && !br.MovedOn && (double)g.Randf() < sk * 0.7)
                {
                    br.MovedOn = true;
                    br.AwayFrom = p.Pos;
                    s.Slots.Remove(pid);
                    br.Slot = null;
                    return Frame(Vector2.Zero, 2);   // unlock
                }
                if (!heardMe)
                    br.MovedOn = false;
                // Nerves: a hunter at arm's length.
                if (nearH < 3.0 && (double)g.Randf() < (1.0 - sk) * 0.02)
                {
                    br.AwayFrom = p.Pos;
                    s.Slots.Remove(pid);
                    br.Slot = null;
                    br.BoltUntil = s.Now + 2.0;
                    return Frame(Vector2.Zero, 2);
                }
            }
            if (s.Now < br.BoltUntil && !s.Locked.Has(pid))
            {
                Vector3 away = Vector3.Zero;
                foreach (var h in PhRules.Hunters(s, r))
                    away += (p.Pos - h.Pos).Normalized();
                return Frame(new Vector2(away.X, away.Z).Normalized(), 16);
            }
            if (PhRules.Flat(p.Pos, slotPos) > 0.35 && !s.Locked.Has(pid) && br.Since < 12.0)
            {
                if (nearH < 14.0 && s.Released && labGate && sk > 0.5)
                    return Frame(Vector2.Zero, br.Tick % 2 == 0 ? 2 : 0);   // a hunter in earshot: lock where I am
                InputFrame o = Steer(br, p, slotPos, false, g);
                if (PhRules.Flat(p.Pos, slotPos) < 1.0)
                    o.Move *= 0.5f;
                return o;
            }
            if (!s.Locked.Has(pid))
                return Frame(Vector2.Zero, br.Tick % 2 == 0 ? 2 : 0);
            return Frame(Vector2.Zero, 0);
        }

        /// <summary>A bot frame (the exporter's {"m","r","a","b"}): Raw zero (props never set "r"), Aim (0,0,-1) when
        /// the GDScript dict had no "a" (only _steer and the turn-to-source branch set it).</summary>
        static InputFrame Frame(Vector2 move, int held, Vector3? aim = null) => new InputFrame
        {
            Move = move,
            Raw = Vector2.Zero,
            Aim = aim ?? new Vector3(0, 0, -1),
            Held = (Buttons)held,
        };

        // ------------------------------------------------------------ hunter bots (card P4-PH-06)

        /// <summary>game.gd:1851-1852 SWEEP: the rooms a hunter sweeps in turn (the nearest unvisited one).</summary>
        static readonly Vector3[] Sweep =
        {
            new Vector3(-12, 0, -6), new Vector3(-15, 0, -11), new Vector3(-3, 0, -9), new Vector3(-2, 0, -3), new Vector3(8, 0, -8),
            new Vector3(13, 0, -4), new Vector3(-12, 0, 2), new Vector3(-1, 0, 2), new Vector3(-9, 0, 9), new Vector3(3, 0, 8),
            new Vector3(14, 0, 9),
        };

        /// <summary>game.gd:1853 HOT: suspicion score at or below this: walk up and grab.</summary>
        const double Hot = -3.5;

        /// <summary>game.gd:1854 WARM: ...this: worth a ball.</summary>
        const double Warm = -0.8;

        /// <summary>One thing in game.entities as the bots see it: a decoy / ball (PhEnt) or a player body
        /// (is_player meta, Pid = peer id). Eid / Pos / Vel from either; Kind / Grabbers only mean anything for
        /// entities (a body's kind_of is -1, its disguise lives in PhState.Disg).</summary>
        sealed class Thing
        {
            public int Eid;
            public Vector3 Pos;
            public Vector3 Vel;
            public bool IsPlayer;
            public int Pid;
            public int Kind;
            public int Grabbers;
        }

        /// <summary>game.entities.get(eid): a decoy / ball (s.Ents) or a player body (PhBody whose Eid == eid), or
        /// null when there is no such thing (the GDScript's null / not is_instance_valid).</summary>
        static Thing? Ent(PhState s, PhRoster r, int eid)
        {
            var e = s.Ents.Get(eid, null!);
            if (e != null)
                return new Thing { Eid = e.Eid, Pos = e.Pos, Vel = e.Vel, Kind = e.Kind, Grabbers = e.Grabbers };
            foreach (var kv in r.Bodies)
            {
                if (kv.Value.Eid == eid)
                    return new Thing { Eid = kv.Value.Eid, Pos = kv.Value.Pos, Vel = kv.Value.Vel, IsPlayer = true, Pid = kv.Value.Pid };
            }
            return null;
        }

        /// <summary>p.grab_target: the held thing = GrabEnt's entity, else GrabPlayer's body, else null.</summary>
        static Thing? GrabTarget(PhState s, PhRoster r, PhBody p)
        {
            if (p.GrabEnt != 0)
            {
                var e = s.Ents.Get(p.GrabEnt, null!);
                return e == null ? null : new Thing { Eid = e.Eid, Pos = e.Pos, Vel = e.Vel, Kind = e.Kind, Grabbers = e.Grabbers };
            }
            if (p.GrabPlayer != 0)
            {
                var b = r.Bodies.Get(p.GrabPlayer, null!);
                return b == null ? null : new Thing { Eid = b.Eid, Pos = b.Pos, Vel = b.Vel, IsPlayer = true, Pid = b.Pid };
            }
            return null;
        }

        /// <summary>The internal bot dict ({"m","a","b","_drop"}) _bot_hunt builds and _bot_hunter post-processes;
        /// "r" is never set (Raw stays zero).</summary>
        struct HuntOut
        {
            public Vector2 M;
            public Vector3? A;
            public int B;
            public bool Drop;
        }

        /// <summary>A _steer frame back into the internal dict (its "a" is always set, never "_drop").</summary>
        static HuntOut FromFrame(InputFrame f) => new HuntOut { M = f.Move, A = f.Aim, B = (int)f.Held, Drop = false };

        /// <summary>game.gd:1857-1863 _bot_hunter: _bot_hunt, then keep the ball in hand (b |= 2) while it is held and
        /// the frame does not already drop it; "_drop" is internal and erased here.</summary>
        static InputFrame BotHunter(PhState s, PhRoster r, int pid, PhBody p, Func<int, double> skill, Func<PhBody, PhBody, bool> los,
            Func<int, Vector3> aimError, GodotGlobalRandom g, PhEvents ev)
        {
            HuntOut o = BotHunt(s, r, pid, p, skill, los, aimError, g, ev);
            Thing? held = GrabTarget(s, r, p);
            if (held != null && s.Balls.Contains(held.Eid) && !o.Drop)
                o.B |= 2;   // keep the ball in hand
            return Frame(o.M, o.B, o.A);
        }

        /// <summary>game.gd:1866-1959 _bot_hunt: a hunter searches like a person - it hears (off by a couple of metres),
        /// sees moving things that should stand still, remembers the classic house, probes lukewarm suspects with a ball
        /// and only grabs a hot one; with nothing hot it walks to the last sound, else sweeps the rooms.</summary>
        static HuntOut BotHunt(PhState s, PhRoster r, int pid, PhBody p, Func<int, double> skill, Func<PhBody, PhBody, bool> los,
            Func<int, Vector3> aimError, GodotGlobalRandom g, PhEvents ev)
        {
            PhBotBrain br = Brain(s, pid);
            double sk = (!s.Lab.StartsWith("ph_", StringComparison.Ordinal) || s.Lab == "ph_bots") ? skill(pid) : 0.7;
            if (PhRules.Hiding(s) || p.Knocked > 0.0 || s.Lab == "ph_step" || s.Lab == "ph_disguise")   // (those labs walk the host about in the open)
            {
                br.Tgt = 0;
                return new HuntOut { M = Vector2.Zero, B = 0 };
            }
            Vector3 pos = p.Pos;
            BotListen(s, br, p, sk, g);
            BotLook(s, r, br, p, los);
            Thing? held = GrabTarget(s, r, p);
            bool holdingBall = held != null && s.Balls.Contains(held.Eid);
            // A ball in the air: see what it hit (a squeak near the target = got one; nothing = scenery or a miss).
            if (br.Probe != null)
            {
                (int probeEid, double probeT) = br.Probe.Value;
                if (s.Now - probeT > 1.4)
                {
                    Thing? e = Ent(s, r, probeEid);
                    if (e != null)
                    {
                        bool hit = false;
                        foreach (var n in br.Heard)
                            if (n.T >= probeT && PhRules.Flat(n.Pos, e.Pos) < 1.8)
                                hit = true;
                        if (hit)
                            br.Hot[e.Eid] = s.Now;
                        else
                            br.Checked[e.Eid] = true;
                    }
                    br.Probe = null;
                }
            }
            br.Re -= 0.0167;
            Thing? tgt = br.Tgt != 0 ? Ent(s, r, br.Tgt) : null;
            if (tgt != null && tgt.IsPlayer && (PhRules.IsHunter(s, tgt.Pid) || s.Found.Contains(tgt.Pid)))
            {
                tgt = null;
                br.Tgt = 0;
            }
            if (br.Re <= 0.0)
            {
                br.Re = GdMath.Lerp(0.7, 0.25, sk);
                (Thing E, double Score)? pick = BotSuspect(s, r, br, pos, sk, g);
                if (pick != null && (tgt == null || pick.Value.Score < br.TgtScore - 1.0))
                {
                    tgt = pick.Value.E;
                    br.Tgt = tgt.Eid;
                    br.TgtScore = pick.Value.Score;
                    br.Since = 0.0;
                }
            }
            // No ball yet and the pile is close (the hunters count next to it): take one first.
            if (!holdingBall && held == null && tgt == null && !br.NoBall)
            {
                Thing? ball = BotBallNear(s, r, pos, 7.0);
                if (ball != null)
                {
                    Vector3 to = ball.Pos - pos;
                    to.Y = 0;
                    if (to.LengthGd() < 1.0)
                        return new HuntOut { M = new Vector2(to.X, to.Z).Normalized() * 0.3f, A = (to.Normalized() + new Vector3(0, -0.5f, 0)).Normalized(), B = 2 };
                    return FromFrame(Steer(br, p, ball.Pos, true, g));
                }
                br.NoBall = true;
            }
            if (tgt != null)
            {
                br.Since += 0.0167;
                Vector3 tp = tgt.Pos;
                double score = br.TgtScore;
                if (br.Hot.Has(tgt.Eid))
                    score = Hot - 5.0;
                bool undisguised = tgt.IsPlayer && !s.Disg.Has(tgt.Pid);
                if (br.Since > 10.0)
                {
                    br.Checked[tgt.Eid] = true;
                    br.Tgt = 0;
                    return new HuntOut { M = Vector2.Zero, B = 0 };
                }
                // Lukewarm and holding a ball: throw it from a few metres.
                if (holdingBall && score > Hot && !undisguised)
                {
                    double d = PhRules.Flat(pos, tp);
                    if (d < 7.0 && PhRules.RoomOf(pos) == PhRules.RoomOf(tp) && br.Probe == null)
                    {
                        ev.Calls.Add(new PhCall(PhCallKind.ThrowAt, pid, tp + new Vector3(0, 0.3f, 0) + aimError(pid), 0, "", 0, null, null));
                        br.Probe = (tgt.Eid, s.Now);
                        br.Tgt = 0;
                        br.NoBall = false;
                        s.LabM["bot_balls"] = GdVar.Int(s.LabM.Get("bot_balls", 0)) + 1;
                        return new HuntOut { M = Vector2.Zero, B = 0, Drop = true };
                    }
                    return FromFrame(Steer(br, p, tp, true, g));
                }
                if (score > Hot && !undisguised)
                {
                    br.Tgt = 0;   // not sure enough to put a hand on it: keep listening
                    return BotSweep(s, br, p, pos, g);
                }
                if (holdingBall)
                    return new HuntOut { M = Vector2.Zero, B = 0, Drop = true };   // drop the ball: hands free to grab
                if (held != null && held.Eid == tgt.Eid)   // p.grab_target == tgt (the same thing, by eid)
                {
                    br.Checked[tgt.Eid] = true;
                    br.Tgt = 0;
                    return new HuntOut { M = Vector2.Zero, B = 0 };
                }
                if (PhRules.Flat(pos, tp) < 1.2 && PhRules.RoomOf(pos) == PhRules.RoomOf(tp))
                {
                    Vector3 to2 = tp - pos;
                    return new HuntOut { M = new Vector2(to2.X, to2.Z).Normalized() * 0.25f, A = new Vector3(to2.X, 0, to2.Z).Normalized(), B = 2 };
                }
                return FromFrame(Steer(br, p, tp, true, g));
            }
            // Nothing hot: go where the last sound came from, else sweep.
            foreach (var n in br.Heard)
            {
                if (n.T > br.NoiseT && PhRules.Flat(n.Pos, pos) < 30.0)
                {
                    br.NoiseT = n.T;
                    br.Goal = n.Pos;
                }
            }
            Vector3 goal = br.Goal;
            if (goal != GdVec.Inf && PhRules.Flat(goal, pos) > 2.0)
                return FromFrame(Steer(br, p, goal, true, g));
            br.Goal = GdVec.Inf;
            return BotSweep(s, br, p, pos, g);
        }

        /// <summary>game.gd:1963-1982 _bot_listen: the sounds the hunter hears, where it thinks they came from (off by
        /// up to ~2.5 m, less for sharp bots); a person misses some, and walls blur the spot further.</summary>
        static void BotListen(PhState s, PhBotBrain br, PhBody p, double sk, GodotGlobalRandom g)
        {
            if (!br.HasHeard)
            {
                br.HasHeard = true;
                br.Heard = new List<PhNoise>();
                br.Hot = new GdDict<int, double>();
                br.Moving = new GdDict<int, double>();
                br.SeenT = -1.0;
            }
            List<PhNoise> heard = br.Heard;
            foreach (var n in s.Noises)
            {
                if (n.T <= br.SeenT)
                    continue;
                double d = PhRules.Flat(n.Pos, p.Pos);
                if (d > 22.0 || (double)g.Randf() < (1.0 - sk) * 0.4)
                    continue;   // too far, or not listening (a person misses some)
                double err = (0.9 + (1.0 - sk) * 2.0) * GdMath.Clamp(d / 10.0, 0.4, 1.5);
                if (PhRules.RoomOf(n.Pos) != PhRules.RoomOf(p.Pos))
                    err *= 1.6;   // through a wall
                float ox = (float)g.RandfRange(-err, err);
                float oz = (float)g.RandfRange(-err, err);
                heard.Add(new PhNoise(n.Pos + new Vector3(ox, 0, oz), n.T));
            }
            if (s.Noises.Count > 0)
                br.SeenT = Math.Max(br.SeenT, s.Noises[s.Noises.Count - 1].T);
            br.Heard = heard.FindAll(n => s.Now - n.T < 12.0);
        }

        /// <summary>game.gd:1986-2007 _bot_look: things the hunter sees moving that shouldn't (a disguised prop walking,
        /// in plain view), and people out in the open. <paramref name="los"/> is the sight ray (scripted in the export);
        /// it is only consulted past the distance / moving filter.</summary>
        static void BotLook(PhState s, PhRoster r, PhBotBrain br, PhBody p, Func<PhBody, PhBody, bool> los)
        {
            if (br.Tick % 6 != 0)
            {
                br.Tick += 1;
                return;
            }
            br.Tick += 1;
            foreach (var q in PhRules.Props(s, r))
            {
                double d = PhRules.Flat(q.Pos, p.Pos);
                float mv = new Vector2(q.Vel.X, q.Vel.Z).LengthGd();
                bool open = !s.Disg.Has(q.Pid);
                if (d > 13.0 || (mv < 0.5 && !open))
                    continue;
                if (los(p, q))
                {
                    if (!open && !br.Moving.Has(q.Eid))
                        s.LabM["seen_moving"] = GdVar.Int(s.LabM.Get("seen_moving", 0)) + 1;
                    br.Moving[q.Eid] = s.Now;
                    if (open)
                        br.Hot[q.Eid] = s.Now;
                }
            }
        }

        /// <summary>game.gd:2011-2048 _bot_suspect: the most suspicious thing near the hunter (lower score = likelier),
        /// or null for the GDScript {}. Candidates are the decoys then the props (a disguised prop is just another
        /// thing in the room to the bot).</summary>
        static (Thing E, double Score)? BotSuspect(PhState s, PhRoster r, PhBotBrain br, Vector3 pos, double sk, GodotGlobalRandom g)
        {
            GdDict<int, bool> checkedD = br.Checked;
            GdDict<int, double> hot = br.Hot;
            GdDict<int, double> moving = br.Moving;
            bool classic = s.RoundSeeds.Count > 0 && s.RoundSeeds[s.RoundSeeds.Count - 1] == 0;
            var cands = new List<Thing>();
            foreach (var e in DecoyNodes(s))
                cands.Add(new Thing { Eid = e.Eid, Pos = e.Pos, Vel = e.Vel, Kind = e.Kind, Grabbers = e.Grabbers });
            foreach (var q in PhRules.Props(s, r))
                cands.Add(new Thing { Eid = q.Eid, Pos = q.Pos, Vel = q.Vel, IsPlayer = true, Pid = q.Pid });
            Thing? best = null;
            double bs = 1e9;
            foreach (var e in cands)
            {
                if (checkedD.Has(e.Eid))
                    continue;
                Vector3 ep = e.Pos;
                double d = PhRules.Flat(ep, pos);
                double sc = 0.0;
                if (hot.Has(e.Eid) && s.Now - hot[e.Eid] < 20.0)
                    sc -= 10.0;
                if (moving.Has(e.Eid) && s.Now - moving[e.Eid] < 15.0)
                    sc -= 7.0;
                if (d > 12.0 && sc > -5.0)
                    continue;
                foreach (var n in br.Heard)
                {
                    double nd = PhRules.Flat(n.Pos, ep);
                    if (nd < 2.5)
                        sc -= (2.5 - nd) * 1.1 * GdMath.Clamp(1.2 - (s.Now - n.T) / 12.0, 0.2, 1.0);
                }
                if (classic && OffSpot(s, e))
                    sc -= 2.5;   // "there weren't five chairs here before" (fooled by knocked-over furniture too)
                if (sc > -0.5)
                    continue;   // nothing points at it: not worth a look
                sc += d * 0.12 + (double)g.Randf() * (1.0 - sk) * 2.0;
                if (sc < bs)
                {
                    bs = sc;
                    best = e;
                }
            }
            if (best == null || bs > Warm)
                return null;
            return (best, bs);
        }

        /// <summary>game.gd:2051-2062 _bot_ball_near: the nearest free ball (no hands on it, not rolling fast) within
        /// r of pos, or null.</summary>
        static Thing? BotBallNear(PhState s, PhRoster r, Vector3 pos, double rad)
        {
            Thing? best = null;
            double bd = rad;
            foreach (int id in s.Balls)
            {
                Thing? b = Ent(s, r, id);
                if (b == null || b.Grabbers > 0 || b.Vel.LengthGd() > 1.0)
                    continue;
                double d = PhRules.Flat(b.Pos, pos);
                if (d < bd)
                {
                    bd = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>game.gd:2065-2086 _bot_sweep: walk to the nearest unvisited SWEEP point (a point counts as visited
        /// for 25 s; when all are, clear and pick one at random).</summary>
        static HuntOut BotSweep(PhState s, PhBotBrain br, PhBody p, Vector3 pos, GodotGlobalRandom g)
        {
            GdDict<int, double> visited = br.Visited;
            int i = br.SweepI;
            if (i < 0 || PhRules.Flat(Sweep[i], pos) < 1.5)
            {
                if (i >= 0)
                    visited[i] = s.Now;
                int bi = -1;
                double bd = 1e9;
                for (int k = 0; k < Sweep.Length; k++)
                {
                    if (s.Now - visited.Get(k, -99.0) < 25.0)
                        continue;
                    double d = PhRules.Flat(Sweep[k], pos) + (double)g.Randf() * 4.0;
                    if (d < bd)
                    {
                        bd = d;
                        bi = k;
                    }
                }
                if (bi < 0)
                {
                    visited.Clear();
                    bi = (int)(g.Randi() % (uint)Sweep.Length);
                }
                br.SweepI = bi;
                i = bi;
            }
            return FromFrame(Steer(br, p, Sweep[i], false, g));
        }

        /// <summary>game.gd:2090-2097 _off_spot: is this thing somewhere real scenery of its kind doesn't start? (Bot
        /// hunters remember the classic house; a player counts as its disguise.)</summary>
        static bool OffSpot(PhState s, Thing e)
        {
            int k = e.IsPlayer ? s.Disg.Get(e.Pid, -1) : e.Kind;
            if (k < 0)
                return true;
            foreach (var row in s.Layout)
            {
                if ((int)row[0] == k && PhRules.Flat(e.Pos, new Vector3((float)row[1], 0, (float)row[2])) < 0.6)
                    return false;
            }
            return true;
        }
    }
}