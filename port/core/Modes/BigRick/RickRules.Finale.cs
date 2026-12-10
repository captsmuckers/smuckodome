using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-12 (group B6, PHASE4 "BrRules.Finale.cs"): the birthday cake finale.
    public static partial class RickRules
    {
        /// <summary>game.gd:3565-3576 _start_finale.</summary>
        public static void StartFinale(RickWorld w)
        {
            var s = w.S;
            s.Finale = true;
            ClearDecals(s, w.Ev);
            if (s.HeldPid != 0)
                DropHeld(w, false);
            var e = w.Player(s.EatenPid);
            if (e != null)
                Spit(w, e);
            SetState(s, "finale_walk", "walk");
            PlayVoice(s, w.G, w.Ev, "whoa");
            Say(w.Ev, "BRING HIM THE CAKE!", true);
            SpawnCake(w);
        }

        /// <summary>game.gd:3579-3589 _spawn_cake (a Spawn call named "Birthday Cake": mass 40 + 15 k, model
        /// food/cake-birthday, friction 0.9, bounce 0, status _cake_status(k), status_near 40, label_h 1.4; the part is
        /// game.gd:3584).</summary>
        public static void SpawnCake(RickWorld w)
        {
            var s = w.S;
            if (s.Cake != null)
                Despawn(w, s.Cake.Eid);
            int k = CakeNeeded(w.CrewN);
            int eid = w.NewEid();
            var c = new RickEnt { Eid = eid, Pos = CakeSpot + GdVec.Up * 0.6f, Mass = 40.0 + 15.0 * k };
            s.Ents[eid] = c;
            w.Ev.Calls.Add(new RickCall(RickCallKind.Spawn, eid, 0.0, "Birthday Cake", c.Pos));
            s.Cake = c;
            s.CakeBadT = 0.0;
            FxAll(w.Ev, "_c_sound", "jingle", CakeSpot, 1.5, 1.0);
        }

        /// <summary>game.gd:3599-3642 _tick_finale.</summary>
        public static void TickFinale(RickWorld w, double dt)
        {
            var s = w.S;
            // Burp at the cake every 4 s (blows carriers off), otherwise sit there with the mouth open.
            s.BurpT -= dt;
            if (s.Cake == null)
            {
                SpawnCake(w);
                return;
            }
            var cake = s.Cake;
            Vector3 cp = cake.Pos;
            cake.State = Math.Min(cake.Grabbers, CakeNeeded(w.CrewN));
            Face(s, cp);
            if (s.BurpT <= 0.0)
            {
                s.BurpT = CakeBurp;
                s.Atk = new RickAtk { Id = "burp", Yaw = s.Yaw, T = 1.0 };
                AddDecal(s, "wedge", s.RickPos, s.Yaw, BurpR, BurpHalf, 1.0, w.Ev);
                PlayVoice(s, w.G, w.Ev, "inhale");
                s.FinaleBurp = 1.0;
            }
            if (s.FinaleBurp > 0.0)
            {
                s.FinaleBurp -= dt;
                if (s.FinaleBurp <= 0.0)
                    BurpBlast(w);
            }
            // Out of bounds / in the pool for 8 s: a fresh cake comes out.
            bool bad = cp.Y < -1.0 || Math.Abs(cp.X) > Half.X || Math.Abs(cp.Z) > Half.Y || Flat(cp - Pool).LengthGd() < PoolR;
            s.CakeBadT = bad ? s.CakeBadT + dt : 0.0;
            if (s.CakeBadT > 8.0)
            {
                SpawnCake(w);
                return;
            }
            Vector3 lap = RickRig.Lap(s);
            s.CakeBest = Math.Min(s.CakeBest, Flat(cp - lap).LengthGd());
            if (Flat(cp - lap).LengthGd() < CakeR)
            {
                // The cake carrier nearest his mouth gets Cake Boss.
                int best = 0;
                double bd = 1e9;
                Vector3 m = MouthPos(s);
                foreach (var p in w.R.Bodies.Values())
                {
                    if (p.Grab == cake.Eid || p.Pos.DistanceTo(cp) < 2.0)
                    {
                        double d = p.Pos.DistanceTo(m);
                        if (d < bd)
                        {
                            bd = d;
                            best = p.Pid;
                        }
                    }
                }
                if (best != 0)
                    s.CakeBoss[best] = 1;
                Despawn(w, cake.Eid);
                s.Cake = null;
                PlayVoice(s, w.G, w.Ev, "chew");
                Win(w, "cake");
            }
        }

        /// <summary>game.gd:3645-3652 _tick_finale_walk.</summary>
        public static void TickFinaleWalk(RickWorld w, double dt)
        {
            var s = w.S;
            Face(s, FinaleSpot + new Vector3(0, 0, -5));
            WalkFree(s, FinaleSpot, WalkSpeed[2] * dt);
            if (Flat(s.RickPos - FinaleSpot).LengthGd() < 0.3 || s.StT > 6.0)
            {
                s.RickPos = FinaleSpot;
                SetState(s, "finale", "finale", true);
                s.BurpT = CakeBurp;
            }
        }
    }
}
