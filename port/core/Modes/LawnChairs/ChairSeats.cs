using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.LawnChairs
{
    /// <summary>What the seat decisions need of a player body beyond LcBody (player.gd): knocked, what it grabs
    /// (GrabKind "" none, "chair" GrabId = eid, "player" GrabId = pid, "prop" anything else), strength() and the facing
    /// _seat_tick turns to the chair's front.</summary>
    public sealed class LcSeatPlayer
    {
        public int Pid;
        public double Knocked;
        public string GrabKind = "";
        public int GrabId;
        public double Strength = 420.0;
        public Vector3 Facing = new Vector3(0f, 0f, -1f);
    }

    /// <summary>The seat state ChairRules' LcState leaves out (game.gd:126-127): players() in order (game.players_by_peer,
    /// the same order as LcRoster.Bodies), last_slapper (peer -&gt; [slapper, time]) and _calm (chair eid -&gt; ticks to
    /// damp). LabTug = Net.lab == "lc_tug" (Guards = lab_m["_guard"]).</summary>
    public sealed class LcSeats
    {
        public GdDict<int, LcSeatPlayer> Players = new GdDict<int, LcSeatPlayer>();
        public GdDict<int, (int Slapper, double T)> LastSlapper = new GdDict<int, (int Slapper, double T)>();
        public GdDict<int, int> Calm = new GdDict<int, int>();
        public bool LabTug;
        public int Guards;
    }

    /// <summary>
    /// games/lawn_chairs/game.gd seat decisions (card P4-LC-03): which free chair is near (_free_chair_near), who sits
    /// where at a {use} press (_try_sits, _seat's dog flee and bookkeeping), who gets the credit for a drag-off
    /// (_culprit), and _seat_tick's outcomes (the throw guard, a tipped chair, pulled off the seat, calmed chairs, the
    /// grip with hecklers, the spring force, the facing, who holds whom).
    /// Engine side: collision exceptions, applying the calls in LcState.Log: "say" (announce), "fx" (Text "poof" at V,
    /// scale SeatPoofScale: _seat's poof), "jump_gun" (A = pid: _jump_gun, game.gd:960, draws randf), "dog_flee" (the
    /// dog's poof and oof at its body), "force" (A = pid, V = apply_central_force), "imp" (from ChairRules.Unseat).
    /// Velocities, knocked and facing are set on LcBody / LcSeatPlayer / LcChair directly.
    /// </summary>
    public static class ChairSeats
    {
        /// <summary>game.gd:72</summary>
        public const double KSeat = 60.0;
        /// <summary>game.gd:73</summary>
        public const double DSeat = 12.0;
        /// <summary>game.gd:74 keep below a grab's 420 N</summary>
        public const double GripN = 370.0;
        /// <summary>game.gd:76 a heckler pulls a sitter with half strength (a mob of them can't empty every seat)</summary>
        public const double HecklerPull = 0.5;
        /// <summary>game.gd:77 hold a sitter this long before a throw counts</summary>
        public const double TugMin = 0.8;
        /// <summary>game.gd:89 player.gd STRENGTH</summary>
        public const double PlayerStrength = 420.0;
        /// <summary>game.gd:815 the poof's scale when someone sits.</summary>
        public const double SeatPoofScale = 0.3;

        /// <summary>game.gd:274-275 _seat_pt</summary>
        public static Vector3 SeatPt(LcChair c) => c.ToGlobal(ChairRules.SeatLocal);

        /// <summary>game.gd:763-773 _free_chair_near: the nearest free upright chair whose seat is within r (flat).</summary>
        public static LcChair? FreeChairNear(LcState s, Vector3 pos, double r)
        {
            LcChair? best = null;
            double bd = r;
            foreach (var c in s.Chairs)
            {
                if (!c.Alive || s.SitterOf.Has(c.Eid) || !ChairRules.Upright(c))
                    continue;
                double d = ChairRules.Flat(pos, SeatPt(c));
                if (d < bd)
                {
                    bd = d;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>game.gd:776-794 _try_sits: of those who pressed {use} (standing, still in, not knocked, not
        /// grabbing), the nearest to a free chair sits first; during a fake stop they jump the gun instead.</summary>
        public static void TrySits(LcState s, LcRoster r, LcSeats t, List<int> pids)
        {
            var tries = new List<(double D, LcBody P, LcChair C)>();
            foreach (int pid in pids)
            {
                r.Bodies.TryGetValue(pid, out var p);
                var sp = t.Players.Get(pid, null!);
                if (p == null || sp == null || s.SeatOf.Has(pid) || !s.Alive.Contains(pid) || sp.Knocked > 0.0 || sp.GrabKind != "")
                    continue;
                var c = FreeChairNear(s, p.Pos, ChairRules.SitR);
                if (c != null)
                    tries.Add((ChairRules.Flat(p.Pos, SeatPt(c)), p, c));
            }
            GdSort.Custom(tries, (a, b) => a.D < b.D);
            foreach (var tr in tries)
            {
                if (s.SitterOf.Has(tr.C.Eid))
                    continue;
                if (s.Stage == "fake")
                    s.Log.Add(new LcCall("jump_gun", tr.P.Pid));
                else
                    Seat(s, tr.P, tr.C);
            }
        }

        /// <summary>game.gd:797-815 _seat: the dog lets go of the chair, ChairRules.Seat's bookkeeping, the poof.</summary>
        public static void Seat(LcState s, LcBody p, LcChair c)
        {
            if (s.DogChair != 0 && s.DogChair == c.Eid && s.DogState == "drag")
                DogFlee(s);
            ChairRules.Seat(s, p, c);
            s.Log.Add(new LcCall("fx", V: p.Pos, Text: "poof"));
        }

        /// <summary>game.gd:1037-1042 _dog_flee's bookkeeping (the poof and the oof are the "dog_flee" call).</summary>
        public static void DogFlee(LcState s)
        {
            if (s.Dog == 0)
                return;
            s.DogState = "flee";
            s.DogChair = 0;
            s.DogLife = Math.Min(s.DogLife, 30.0);
            s.Log.Add(new LcCall("dog_flee"));
        }

        /// <summary>game.gd:864-873 _culprit: who drags pid off chair c: their holder, else whoever grabs the chair,
        /// else a slapper within the last second; 0 = nobody.</summary>
        public static int Culprit(LcState s, LcSeats t, int pid, LcChair c)
        {
            if (s.HolderOf.Has(pid))
                return s.HolderOf[pid];
            foreach (var q in t.Players.Values())
                if (q.GrabKind == "chair" && q.GrabId == c.Eid)
                    return q.Pid;
            if (t.LastSlapper.Has(pid))
            {
                var ls = t.LastSlapper[pid];
                if (s.Now - ls.T < 1.0)
                    return ls.Slapper;
            }
            return 0;
        }

        /// <summary>game.gd:876-934 _seat_tick: for each sitter the throw guard (a throw counts only after TUG_MIN of
        /// holding), off when the chair tips or they are pulled UNSEAT_DIST from the seat (credit to the culprit), the
        /// calm damping, grabbers, the spring force limited to the grip (hecklers add pull), the facing; then who holds
        /// which sitter.</summary>
        public static void SeatTick(LcState s, LcRoster r, LcSeats t)
        {
            foreach (int pid in s.SeatOf.Keys())
            {
                r.Bodies.TryGetValue(pid, out var p);
                var sp = t.Players.Get(pid, null!);
                var c = s.SeatOf[pid];
                if (p == null || sp == null || !c.Alive)
                {
                    ChairRules.Unseat(s, r, pid);
                    continue;
                }
                // Throw guard: grab-then-throw at once doesn't skip the tug.
                if (sp.Knocked >= 1.2)
                {
                    double hs = s.HeldSince.Get(pid, -1.0);
                    if (hs < 0.0 || s.Now - hs < TugMin)
                    {
                        p.Vel = c.Vel;
                        sp.Knocked = 0.0;
                        s.Log.Add(new LcCall("say", Text: GdFormat.F("%s holds on!", ChairRules.PNameOf(r, pid))));
                        if (t.LabTug)
                            t.Guards += 1;
                    }
                    else
                    {
                        ChairRules.Unseat(s, r, pid, s.HolderOf.Get(pid, 0));
                        continue;
                    }
                }
                if (c.BY.Dot(GdVec.Up) < 0.6)
                {
                    ChairRules.Unseat(s, r, pid, Culprit(s, t, pid, c));
                    continue;
                }
                Vector3 tgt = SeatPt(c);
                if (p.Pos.DistanceTo(tgt) > ChairRules.UnseatDist)
                {
                    ChairRules.Unseat(s, r, pid, Culprit(s, t, pid, c));
                    continue;
                }
                if (t.Calm.Has(c.Eid))
                {
                    c.Vel *= 0.2f;
                    c.AngVel *= 0.2f;
                    t.Calm[c.Eid] -= 1;
                    if (t.Calm[c.Eid] <= 0)
                        t.Calm.Remove(c.Eid);
                }
                // Someone else is yanking the chair: your own feet stop helping you follow it.
                if (c.Grabbers > 0)
                    sp.Knocked = Math.Max(sp.Knocked, 0.1);
                double grip = GripN * sp.Strength / PlayerStrength;
                foreach (var q in t.Players.Values())
                {
                    r.Bodies.TryGetValue(q.Pid, out var qb);
                    if (qb != null && qb.Eliminated && q.GrabKind == "player" && q.GrabId == pid)
                        grip += q.Strength * HecklerPull;   // hecklers only pull at part strength on a sitter
                }
                Vector3 f = (tgt - p.Pos) * (float)KSeat * (float)p.Mass - (p.Vel - c.Vel) * (float)DSeat * (float)p.Mass;
                s.Log.Add(new LcCall("force", pid, f.LimitLength(grip)));
                Vector3 fw = -c.BZ;
                fw.Y = 0f;
                if (fw.LengthGd() > 0.1)
                    sp.Facing = fw.Normalized();
            }
            // who is holding which sitter (for the throw guard and credit)
            var holders = new GdDict<int, int>();
            foreach (var q in t.Players.Values())
                if (q.GrabKind == "player" && t.Players.Has(q.GrabId) && !holders.Has(q.GrabId))
                    holders[q.GrabId] = q.Pid;
            foreach (int pid in s.SeatOf.Keys())
            {
                if (holders.Has(pid))
                {
                    if (!s.HeldSince.Has(pid))
                        s.HeldSince[pid] = s.Now;
                    s.HolderOf[pid] = holders[pid];
                }
                else
                {
                    s.HeldSince.Remove(pid);
                    s.HolderOf.Remove(pid);
                }
            }
        }
    }
}
