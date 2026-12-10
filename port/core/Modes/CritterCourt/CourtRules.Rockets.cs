using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A3 (P4-CC-04): the hit side: rockets in flight (people first, then the world ray through
    /// <see cref="ICcWorld.Ray"/>), touching a body (catch or boom), catches, blasts, the splash shove, turning a human
    /// into an animal and the animal roulette.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1058-1127 _tick_rockets.</summary>
        public static void TickRockets(CcCtx c, double dt)
        {
            var s = c.S;
            if (s.Rockets.Count == 0)
                return;
            var gone = new HashSet<int>();
            // rocket on rocket: both pop
            for (int i = 0; i < s.Rockets.Count; i++)
            {
                for (int j = i + 1; j < s.Rockets.Count; j++)
                {
                    var a = s.Rockets[i];
                    var b = s.Rockets[j];
                    if (a.Pos.DistanceTo(b.Pos) < 0.7)
                    {
                        gone.Add(a.Id);
                        gone.Add(b.Id);
                        Vector3 mid = (a.Pos + b.Pos) * 0.5f;
                        c.Ev.Fx("_c_boom", a.Id, mid, 2);
                        c.Ev.Fx("_c_boom", b.Id, mid, 2);
                        AnnounceFeed(c, "ROCKET ON ROCKET!");
                    }
                }
            }
            var keep = new List<CcRocket>();
            foreach (var r in s.Rockets)
            {
                if (gone.Contains(r.Id))
                    continue;
                r.T = r.T + dt;
                Vector3 pos = r.Pos;
                Vector3 vel = r.Vel;
                vel += GdVec.Down * (float)RG * (float)dt;
                Vector3 nxt = pos + vel * (float)dt;
                r.Vel = vel;
                bool done = false;
                // people first (forgiving radius against the capsule's axis, so a diver lying flat is low)
                CcBody? best = null;
                double bd = 1e9;
                foreach (var p in Players(c.R))
                {
                    if (p.Pid == r.By && r.T < 0.25)
                        continue;
                    var st = Ensure(s, p.Pid);
                    if (st.Beat > 0.0)
                        continue;
                    var ax = Axis(p, st);
                    double dd = SegSegDist(pos, nxt, ax.Lo, ax.Hi);
                    if (dd < RRad)
                    {
                        double along = pos.DistanceTo(p.Pos);
                        if (along < bd)
                        {
                            bd = along;
                            best = p;
                        }
                    }
                }
                if (best != null)
                {
                    done = true;
                    HitBody(c, r, best, nxt);
                }
                else
                {
                    var hit = c.W.Ray(pos, nxt, r.By);
                    if (hit != null)
                    {
                        done = true;
                        var hp = hit.Pid != 0 ? c.R.Body(hit.Pid) : null;
                        if (hp != null)
                            HitBody(c, r, hp, hit.Pos);
                        else
                        {
                            if (hit.Eid != 0 && hit.Dynamic)
                                c.Ev.Add("pimp_at", hit.Eid, vel.Normalized() * 30.0f, hit.Pos - hit.PropPos);
                            Explode(c, r, hit.Pos, null);
                        }
                    }
                }
                if (!done && (r.T > RLife || nxt.Y < -3.0))
                {
                    done = true;
                    c.Ev.Fx("_c_boom", r.Id, nxt, 3);
                }
                r.Pos = nxt;
                if (!done)
                    keep.Add(r);
            }
            s.Rockets = keep;
        }

        /// <summary>game.gd:1143-1156 _hit_body: a rocket's body touched a player: maybe a catch, otherwise it goes off on
        /// them.</summary>
        public static void HitBody(CcCtx c, CcRocket r, CcBody p, Vector3 at)
        {
            var s = c.S;
            var st = Ensure(s, p.Pid);
            int rawB = s.Raw.Has(p.Pid) ? s.Raw[p.Pid].B : 0;
            if (st.Form == 0 && r.Team != p.Team && p.Grab == 0)
            {
                double since = s.Clock - st.GrabT;
                var vflat = new Vector3(-r.Vel.X, 0, -r.Vel.Z);
                bool facingIt = vflat.LengthGd() > 0.1 && p.AimFlat.AngleTo(vflat.Normalized()) < GdMath.DegToRad(CatchAng);
                if ((rawB & 2) != 0 && since <= CatchWin && facingIt)
                {
                    Catch(c, r, p, st);
                    return;
                }
                if ((rawB & 2) != 0 && since <= 1.2)
                {
                    s.Butterfingers[p.Pid] = s.Butterfingers.Get(p.Pid, 0) + 1;
                    AnnounceFeed(c, GdFormat.F("BUTTERFINGERS: %s", p.PName));
                }
            }
            Explode(c, r, at, p);
        }

        /// <summary>game.gd:1159-1172 _catch.</summary>
        public static void Catch(CcCtx c, CcRocket r, CcBody p, CcPlayer st)
        {
            var s = c.S;
            c.Ev.Fx("_c_boom", r.Id, p.Pos + GdVec.Up * 0.4f, 1);
            GiveRocket(s, st);
            s.Catches[p.Pid] = s.Catches.Get(p.Pid, 0) + 1;
            s.CatchesTotal += 1;
            var shooter = c.R.Body(r.By);
            AudioAtAll(c, "grab", p.Pos, 1.0);
            if (shooter != null && Ensure(s, shooter.Pid).Form == 0 && Ensure(s, shooter.Pid).Beat <= 0.0)
            {
                Turn(c, shooter, p.Pid, "caught");
                c.Ev.Say(GdFormat.F("CATCH! %s", p.PName), true);
            }
            else
                c.Ev.Say(GdFormat.F("CATCH! %s", p.PName), true);
        }

        /// <summary>game.gd:1176-1209 explode: transform whoever is in the inner blast (enemy rockets only), shove everyone
        /// in the splash and the cover props. direct = the body the rocket hit (distance 0).</summary>
        public static void Explode(CcCtx c, CcRocket r, Vector3 at, CcBody? direct)
        {
            var s = c.S;
            c.Ev.Fx("_c_boom", r.Id, at, 0);
            double k = r.Gold ? GoldK : 1.0;
            int by = r.By;
            int team = r.Team;
            var victims = new List<CcBody>();
            foreach (var p in Players(c.R))
            {
                var st = Ensure(s, p.Pid);
                if (st.Beat > 0.0)
                    continue;
                var ax = Axis(p, st);
                Vector3 cp = ClosestPointToSegment(at, ax.Lo, ax.Hi);
                double d = p == direct ? 0.0 : cp.DistanceTo(at);
                if (d > Outer * k)
                    continue;
                bool own = p.Pid == by;
                bool mate = p.Team == team && !own;
                if (st.Form == 0 && d <= Inner * k && !own && !mate && st.Prot <= 0.0 && !r.Soft)
                {
                    var v = p;
                    var held = p.Grab > 0 ? c.R.Body(p.Grab) : null;
                    if (held != null && held.Team == p.Team && Ensure(s, held.Pid).Form == 0)
                    {
                        v = held;   // human shield!
                        s.ShieldHolder[p.Pid] = s.ShieldHolder.Get(p.Pid, 0) + 1;
                        s.ShieldTaken[held.Pid] = s.ShieldTaken.Get(held.Pid, 0) + 1;
                        c.Ev.Say("HUMAN SHIELD!", false);
                    }
                    if (!victims.Contains(v))
                        victims.Add(v);
                    continue;
                }
                ShoveSplash(c, p, st, at, d, k, own, mate, by);
            }
            foreach (var e in s.Covers)
            {
                if (e.Pos.DistanceTo(at) < Outer * k)
                {
                    Vector3 dir = (e.Pos - at).Normalized();
                    c.Ev.Add("pimp", e.Eid, (dir * 5.0f + GdVec.Up * 2.0f) * (float)e.Mass * (float)k);
                }
            }
            foreach (var v in victims)
                Turn(c, v, by, "hit");
        }

        /// <summary>p.knock(t) (player.gd:296-298): Knocked rises to t and the body lets go of what it holds.</summary>
        static void Knock(CcCtx c, CcBody p, double t)
        {
            p.Knocked = Math.Max(p.Knocked, t);
            c.Ev.Add("knock", p.Pid, t);
            Release(c, p);
        }

        /// <summary>p._release().</summary>
        static void Release(CcCtx c, CcBody p)
        {
            if (p.Grab != 0)
                c.Ev.Add("release", p.Pid);
            p.Grab = 0;
        }

        /// <summary>game.gd:1212-1239 _shove_splash.</summary>
        public static void ShoveSplash(CcCtx c, CcBody p, CcPlayer st, Vector3 at, double d, double k, bool own, bool mate, int by)
        {
            var s = c.S;
            double f = GdMath.Clamp(1.0 - Math.Pow(GdMath.Clamp((d - Inner) / (Outer - Inner), 0.0, 1.0), 1.5), 0.25, 1.0);
            Vector3 to = p.Pos - at;
            double w = 1.0;
            if (st.Form != 0)
                w = StatsOf(st).Weight;
            if (own)
            {
                Vector3 dir = to.LengthGd() > 0.05 ? to.Normalized() : GdVec.Up;
                Vector3 add = (dir * (float)JumpV * (float)f * (float)k + GdVec.Up * 1.0f) / (float)w;
                Vector3 v = p.Vel;
                p.Vel = new Vector3(v.X + add.X, Math.Max(v.Y, 0.0f) + add.Y, v.Z + add.Z);
                if (add.Y > 5.0)
                    s.RocketJumps[by] = s.RocketJumps.Get(by, 0) + 1;
                Knock(c, p, 0.35);
                return;
            }
            var flat = new Vector3(to.X, 0, to.Z);
            if (flat.LengthGd() > 0.05)
                flat = flat.Normalized();
            else
            {
                float rx = (float)c.G.RandfRange(-1, 1);
                float rz = (float)c.G.RandfRange(-1, 1);
                flat = new Vector3(rx, 0, rz).Normalized();
            }
            Vector3 add2 = (flat * (float)SplashV * (float)f * (float)k + GdVec.Up * (float)(2.0 + 1.5 * f)) / (float)w;
            p.Vel += add2;
            Knock(c, p, 0.8);
            if (mate && st.Form == 0)
            {
                st.FfBy = by;
                st.FfT = s.Clock;
            }
        }

        /// <summary>game.gd:1245-1268 _turn: a human becomes an animal. Returns the animal index.</summary>
        public static int Turn(CcCtx c, CcBody p, int by, string why)
        {
            var s = c.S;
            int pid = p.Pid;
            var st = Ensure(s, pid);
            int kind = Roll(c, p);
            st.Form = 1;
            st.Kind = kind;
            st.Ticket = !st.Cone;
            st.Beat = Beat;
            st.Tube = 0;
            st.Spare = 0;
            st.Gold = 0;
            if (p.Grab != 0)
                Release(c, p);
            var bp = c.R.Body(by);
            if (bp != null && bp.Team != p.Team)
            {
                s.Turned[bp.Team] += 1;
                s.Zookeeper[by] = s.Zookeeper.Get(by, 0) + 1;
            }
            // friendly fire: a teammate's splash shoved you into this
            if (st.FfBy != null && s.Clock - (st.FfT ?? -99.0) < 2.0 && st.FfBy.Value != by)
                s.FriendlyFire[st.FfBy.Value] = s.FriendlyFire.Get(st.FfBy.Value, 0) + 1;
            Feed(c, GdFormat.F("%s → %s (by %s)", p.PName.ToUpperInvariant(), CcAnimals.Label(kind), PNameOf(c.R, by)));
            c.Ev.Fx("_c_turn", pid, kind, bp != null ? bp.Team : p.Team, why);
            s.Dirty = true;
            return kind;
        }

        /// <summary>game.gd:1272-1292 _roll: random but not mean (never the same animal twice in a row, never 3 of a kind
        /// on one team).</summary>
        public static int Roll(CcCtx c, CcBody p)
        {
            var s = c.S;
            var st = Ensure(s, p.Pid);
            var pool = AnimalPool();
            var count = new GdDict<int, int>();
            foreach (var q in TeamPlayers(c.R, p.Team))
            {
                var qs = Ensure(s, q.Pid);
                if (qs.Form != 0 && q != p)
                    count[qs.Kind] = count.Get(qs.Kind, 0) + 1;
            }
            var ok = new List<int>();
            foreach (int k in pool)
                if (k != st.LastKind && count.Get(k, 0) < 2)
                    ok.Add(k);
            if (ok.Count == 0)
                foreach (int k in pool)
                    if (k != st.LastKind)
                        ok.Add(k);
            int pick = ok[(int)((long)c.G.Randi() % ok.Count)];
            if (pick == st.LastKind)
                s.RepeatRolls += 1;
            st.LastKind = pick;
            return pick;
        }

        /// <summary>game.gd:1296-1300 _animal_pool.</summary>
        public static List<int> AnimalPool()
        {
            var all = new List<int>();
            for (int k = 0; k < CcAnimals.Kinds.Length; k++)
                all.Add(k);
            return all;
        }

        /// <summary>game.gd:1303-1304 _stats_of.</summary>
        public static CcAnimalStats StatsOf(CcPlayer st) => CcAnimals.StatsOf(st.Kind);

        /// <summary>game.gd:2127-2130 _feed: the last four lines of the event feed.</summary>
        public static void Feed(CcCtx c, string text)
        {
            c.S.Feed.Add((text, c.S.Clock));
            if (c.S.Feed.Count > 4)
                c.S.Feed.RemoveAt(0);
        }

        /// <summary>game.gd:2133-2134 _announce_feed.</summary>
        public static void AnnounceFeed(CcCtx c, string text) => Feed(c, text);
    }
}
