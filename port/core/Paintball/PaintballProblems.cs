using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>The problems whose bodies move in Unity (dog, leaf blower, robo-mower: PC PB-13/14).</summary>
    public interface IPbProblemHooks
    {
        void SpawnDog();
        void TickDog(double dt);
        void TickBlower(double dt);
        void SpawnMower();
        void TickMower(double dt);
    }

    /// <summary>
    /// scripts/modes/paintball.gd problems (card P4-PB-06): 1338-1360 _begin_problem, 1363-1388 _stop_problems,
    /// 1391-1404 _tick_problem, 1408-1440 _tick_sprinklers, 1698-1744 _tick_storm, 1747-1779 _bolt_spot,
    /// 1782-1821 _tick_supply. Entities are PbState.Entities (players and props, insertion order); spawns and
    /// despawns go to PbState.Log ("spawn", kind, pos, eid) / ("despawn", eid) and take eids from PbState.NextEid.
    /// Golden: port/golden/paintball_rules/problems.json.
    /// </summary>
    public static class PaintballProblems
    {
        static readonly string[] CrateKinds = { "slugger", "splatter", "bighead", "jug" };

        static Vector3 F3(Vector3 v, double k) => v * (float)k;

        static void Say(PbState s, string text) => s.Log.Add(new PbCall("say", text, true));

        /// <summary>game.spawn("prop", at, {mass, frozen}): a new eid, into Entities, logged.</summary>
        static PbProp SpawnProp(PbState s, Vector3 at, double mass, bool frozen, string crate = "")
        {
            var e = new PbProp { Eid = s.NextEid++, Pos = at, Mass = mass, Freeze = frozen, Crate = crate };
            s.Entities[e.Eid] = e;
            s.Log.Add(new PbCall("spawn", "prop", at, e.Eid));
            return e;
        }

        /// <summary>game.despawn(eid): marks it dead and drops it from Entities when present; always logged.</summary>
        static void Despawn(PbState s, int eid)
        {
            if (s.Entities.Has(eid))
            {
                s.Entities[eid].Dead = true;
                s.Entities.Remove(eid);
            }
            s.Log.Add(new PbCall("despawn", eid));
        }

        /// <summary>The live rigid bodies that are not frozen, in game.entities order (a snapshot).</summary>
        static List<PbEnt> LooseBodies(PbState s)
        {
            var o = new List<PbEnt>();
            foreach (var kv in s.Entities)
                if (!kv.Value.Dead && !kv.Value.Freeze)
                    o.Add(kv.Value);
            return o;
        }

        /// <summary>paintball.gd:1338-1360 _begin_problem.</summary>
        public static void BeginProblem(PbState s, string pr, IPbProblemHooks h)
        {
            Say(s, PaintballRules.ProblemNames[pr] + "!");
            switch (pr)
            {
                case "sprinklers":
                    s.SprkOn = true;
                    s.SprkT = 10.0;
                    break;
                case "dog":
                    h.SpawnDog();
                    break;
                case "blower":
                    s.WindT = 2.0;
                    s.WindWarn = false;
                    break;
                case "mower":
                    h.SpawnMower();
                    break;
                case "storm":
                    if (s.Map != null && s.Map.HasGround)
                        s.Map.GroundSlippery = true;   // (the ground's friction 0.15: Unity)
                    s.BoltT = 3.0;
                    break;
                case "supply":
                    s.CrateT = 1.0;
                    break;
            }
            if (s.Lab.StartsWith("paintball", StringComparison.Ordinal))
            {
                var list = s.LabM.Get("problems", null) is List<object?> old ? new List<object?>(old) : new List<object?>();
                list.Add(pr);
                s.LabM["problems"] = list;
            }
        }

        /// <summary>
        /// paintball.gd:1363-1388 _stop_problems. The dog, mower and the dog's carried prop are Unity's (PC PB-13/14
        /// despawns them); props with meta "loose" have no PbProp flag and are Unity's too.
        /// </summary>
        public static void StopProblems(PbState s)
        {
            s.SprkOn = false;
            s.Wind = Vector3.Zero;
            s.WindWarn = false;
            if (s.Map != null && s.Map.HasGround)
                s.Map.GroundSlippery = false;
            foreach (var b in s.Bolts)
                if (!b.Ring.Dead)
                    Despawn(s, b.Ring.Eid);
            s.Bolts.Clear();
            foreach (var c in s.Crates)
                if (!c.Dead)
                    Despawn(s, c.Eid);
            s.Crates.Clear();
            s.Active = new List<string>();
        }

        /// <summary>paintball.gd:1391-1404 _tick_problem.</summary>
        public static void TickProblem(PbState s, string pr, double dt, GodotGlobalRandom g, IPbProblemHooks h)
        {
            switch (pr)
            {
                case "sprinklers": TickSprinklers(s, dt); break;
                case "dog": h.TickDog(dt); break;
                case "blower": h.TickBlower(dt); break;
                case "mower": h.TickMower(dt); break;
                case "storm": TickStorm(s, dt, g); break;
                case "supply": TickSupply(s, dt, g); break;
            }
        }

        /// <summary>paintball.gd:1408-1440 _tick_sprinklers: on 10 s, off 6; jets shove and wash paint off.</summary>
        public static void TickSprinklers(PbState s, double dt)
        {
            s.SprkT -= dt;
            if (s.SprkT <= 0.0)
            {
                s.SprkOn = !s.SprkOn;
                s.SprkT = s.SprkOn ? 10.0 : 6.0;
            }
            if (!s.SprkOn)
                return;
            var m = s.Map!;
            s.SprkPhase = (s.SprkPhase + dt * 1.3) % GdMath.TAU;
            for (int i = 0; i < m.Sprinklers.Count; i++)
            {
                Vector3 sp = m.Sprinklers[i];
                double a = PaintballRules.JetAngle(i, s.SprkPhase);
                var dir = new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a));
                foreach (var e in LooseBodies(s))
                {
                    Vector3 to = e.Pos - sp;
                    to.Y = 0f;
                    float d = to.LengthGd();
                    if (d > m.JetLen || d < 0.2 || dir.AngleTo(to / d) > 0.22)
                        continue;
                    if (e is PbBody p)
                    {
                        if (s.Out.Get(p.Pid, false))
                            continue;
                        s.Log.Add(new PbCall("force", p.Pid, F3(dir, 2400.0)));
                        double sk = s.Soak.Get(p.Pid, 0.0) + dt;
                        s.Soak[p.Pid] = sk;
                        if (sk > 0.5)
                        {
                            s.Soak[p.Pid] = 0.0;
                            s.Log.Add(new PbCall("knock", p.Pid, 0.9));
                            s.Log.Add(new PbCall("imp", p.Pid, F3(F3(GdVec.Up, 2.5), p.Mass)));
                            PaintballRules.Heal(s, p, PaintballRules.WashHeal);
                        }
                    }
                    else
                        s.Log.Add(new PbCall("eforce", e.Eid, F3(F3(dir, Math.Min(e.Mass, 25.0)), 25.0)));
                }
            }
        }

        /// <summary>paintball.gd:1698-1744 _tick_storm: warned rings, then a strike that shoves (never knocks down).</summary>
        public static void TickStorm(PbState s, double dt, GodotGlobalRandom g)
        {
            s.BoltT -= dt;
            if (s.BoltT <= 0.0)
            {
                s.BoltT = g.RandfRange(PaintballRules.BoltEvery[0], PaintballRules.BoltEvery[1]);
                var spot = BoltSpot(s, g);
                if (spot != null)
                {
                    Vector3 at = spot.Value.At;
                    var ring = SpawnProp(s, at, 10.0, true);
                    int li = -1;
                    if (s.Lab != "")
                    {
                        s.BoltLog.Add(new List<object?> { GdMath.Snapped(s.Clock, 0.01), spot.Value.Aimed });
                        li = s.BoltLog.Count - 1;
                    }
                    s.Bolts.Add(new PbBolt { Ring = ring, At = at, Left = PaintballRules.BoltWarn, LogIndex = li });
                }
            }
            var keep = new List<PbBolt>();
            foreach (var b in s.Bolts)
            {
                b.Left -= dt;
                if (b.Left > 0.0)
                {
                    keep.Add(b);
                    continue;
                }
                if (!b.Ring.Dead)
                    Despawn(s, b.Ring.Eid);
                Vector3 at = b.At;
                s.Log.Add(new PbCall("fx", "boom", at + F3(GdVec.Up, 0.5), 0.7));
                var struck = new List<object?>();
                foreach (var e in LooseBodies(s))
                {
                    Vector3 d = e.Pos - at;
                    if (!(d.LengthGd() < PaintballRules.BoltR + 0.2))
                        continue;
                    Vector3 flat = new Vector2(d.X, d.Z).LengthGd() > 0.05 ? new Vector3(d.X, 0f, d.Z).Normalized() : new Vector3(1f, 0f, 0f);
                    if (e is PbBody p)
                    {
                        if (s.Out.Get(p.Pid, false))
                            continue;
                        // A shove out of the ring, never a knock-down
                        s.BoltHit[p.Pid] = s.Clock;
                        struck.Add(p.Pid);
                        s.Log.Add(new PbCall("imp", p.Pid, F3(F3(flat, PaintballRules.BoltShove) + F3(GdVec.Up, 1.5), p.Mass)));
                        p.LastV = p.Vel;
                        continue;
                    }
                    s.Log.Add(new PbCall("eimp", e.Eid, F3(F3(flat, 4.0) + F3(GdVec.Up, 7.0), Math.Min(e.Mass, 60.0))));
                }
                if (b.LogIndex >= 0)
                    s.BoltLog[b.LogIndex].Add(struck);
            }
            s.Bolts = keep;
        }

        /// <summary>
        /// paintball.gd:1747-1779 _bolt_spot: (spot, aimed pid) or null. Aimed strikes (BOLT_AIMED) go near a live player
        /// who wasn't the last one aimed at and isn't cooling down; every strike keeps BOLT_R + 1 m from cooling players.
        /// </summary>
        public static (Vector3 At, int Aimed)? BoltSpot(PbState s, GodotGlobalRandom g)
        {
            var ps = new List<PbBody>();
            foreach (var q in PaintballRules.Players(s))
                if (!s.Out.Get(q.Pid, false))
                    ps.Add(q);
            bool Cooling(PbBody q) => s.Clock - s.BoltHit.Get(q.Pid, -99.0) < PaintballRules.BoltPlayerCd;
            bool Clear(Vector3 pos)
            {
                foreach (var q in ps)
                    if (Cooling(q) && new Vector2(q.Pos.X - pos.X, q.Pos.Z - pos.Z).LengthGd() < PaintballRules.BoltR + 1.0)
                        return false;
                return true;
            }
            int aimed = 0;
            Vector3? at = null;
            if (g.Randf() < PaintballRules.BoltAimed)
            {
                var cands = new List<PbBody>();
                foreach (var q in ps)
                    if (q.Pid != s.BoltLast && !Cooling(q))
                        cands.Add(q);
                if (cands.Count > 0)
                {
                    var q = cands[(int)(g.Randi() % (uint)cands.Count)];
                    double ox = g.RandfRange(-1.5, 1.5);
                    double oz = g.RandfRange(-1.5, 1.5);
                    Vector3 pos = q.Pos + new Vector3((float)ox, 0f, (float)oz);
                    if (Clear(pos))
                    {
                        at = pos;
                        aimed = q.Pid;
                    }
                }
            }
            if (at == null)
            {
                var half = s.Map!.Half;
                for (int i = 0; i < 10; i++)
                {
                    double x = g.RandfRange(-(double)half.X * 0.7, (double)half.X * 0.7);
                    double z = g.RandfRange(-(double)half.Y * 0.7, (double)half.Y * 0.7);
                    var pos = new Vector3((float)x, 0f, (float)z);
                    if (Clear(pos))
                    {
                        at = pos;
                        break;
                    }
                }
            }
            if (at == null)
                return null;
            Vector3 spot = at.Value;
            spot.Y = 0.05f;
            if (aimed != 0)
            {
                s.BoltLast = aimed;
                s.BoltHit[aimed] = s.Clock;
            }
            return (spot, aimed);
        }

        /// <summary>
        /// paintball.gd:1782-1821 _tick_supply: crates drop into the middle; touch one for a SLUGGER, a SPLATTER, a paint
        /// refill or BIG HEAD (the other team's heads swell for BIG_HEAD_TIME).
        /// </summary>
        public static void TickSupply(PbState s, double dt, GodotGlobalRandom g)
        {
            s.CrateT -= dt;
            var live = new List<PbProp>();
            foreach (var c in s.Crates)
                if (!c.Dead)
                    live.Add(c);
            s.Crates = live;
            if (s.CrateT <= 0.0 && s.Crates.Count < 2)
            {
                s.CrateT = g.RandfRange(7.0, 10.0);
                string kind = CrateKinds[(int)(g.Randi() % (uint)CrateKinds.Length)];
                if (s.Lab.StartsWith("paintball", StringComparison.Ordinal) && s.BigHeads == 0)
                    kind = "bighead";   // make sure the lab sees one
                var cb = s.Map!.CrateBox;
                double x = g.RandfRange(cb.Position.X, cb.End.X);
                double z = g.RandfRange(cb.Position.Y, cb.End.Y);
                s.Crates.Add(SpawnProp(s, new Vector3((float)x, 12f, (float)z), 8.0, false, kind));
            }
            foreach (var c in s.Crates)
            {
                foreach (var p in PaintballRules.Players(s))
                {
                    if (s.Out.Get(p.Pid, false))
                        continue;
                    if (!(p.Pos.DistanceTo(c.Pos) < 1.3))
                        continue;
                    string kind = c.Crate;
                    s.Log.Add(new PbCall("fx", "poof", c.Pos, 1.0));
                    if (kind == "bighead")
                    {
                        int t = 1 - p.Team;
                        s.HeadT[t] = PaintballRules.BigHeadTime;
                        s.BigHeads += 1;
                        if (s.Lab != "")
                            s.LabM["big_head_at"] = GdMath.Snapped(s.RoundT, 0.1);
                        Say(s, "BIG HEADS!");
                    }
                    else
                        PaintballRules.Take(s, p, kind);
                    Despawn(s, c.Eid);
                    break;
                }
            }
        }
    }
}
