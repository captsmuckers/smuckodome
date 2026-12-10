using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PropHunt
{
    /// <summary>
    /// games/prop_hunt/game.gd:1650-1856, the prop bots (card P4-PH-05): walk to a cluster of one kind of thing
    /// (find_slot), become one more of it, step into the gap and lock; slip away after their own taunt when no hunter is
    /// near; sloppy ones sometimes bolt from a hunter at arm's length. Brains in <see cref="PhState.Bs"/>, spots in
    /// <see cref="PhState.Slots"/>. find_slot's shape query (is this spot free?) is <c>blocked</c>.
    /// The hunter bots (1857-2101) are card P4-PH-06 (not carded yet).
    /// The gate is `Modes.PropHunt.PhBotsTests` (golden prop_hunt_rules/bots_props).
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
            throw new NotImplementedException("P4-PH-06: port game.gd:1857-2101 (_bot_hunter, _bot_hunt, _bot_listen, _bot_look, _bot_suspect, _bot_ball_near, _bot_sweep, _off_spot)");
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
    }
}