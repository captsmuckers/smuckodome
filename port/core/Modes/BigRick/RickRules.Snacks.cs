using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-10 (group B4, PHASE4 "BrRules.Snacks.cs"): Grab &amp; Snack: the lift, rescues, swallowing, chewing,
    // spitting, human snacks thrown into the mouth.
    public static partial class RickRules
    {
        /// <summary>True in the game (the owner's safety rule: nothing trembles): somebody in his hand hangs still. False: the
        /// GDScript's shaking, which the golden tests compare.</summary>
        public static bool Still;

        static string Upper(RickWorld w, int pid) => PNameOf(w.R, pid).ToUpperInvariant();

        /// <summary>game.gd:2829-2840 _grab_player.</summary>
        public static void GrabPlayer(RickWorld w, RickBody p)
        {
            var s = w.S;
            s.HeldPid = p.Pid;
            s.Down.Remove(p.Pid);
            s.LabTellHit?.Invoke(p.Pid, "grab");
            s.Hold = new RickHold { T = 0.0, TT = LiftT, Hits = 0, Wr = 0 };
            s.Rescuers.Clear();
            Freeze(w, p, true);
            SetState(s, "lift", "lift", true);
            PlayVoice(s, w.G, w.Ev, "grab");
            Say(w.Ev, GdFormat.F("GRABBED: %s", Upper(w, p.Pid)));
            s.Grabbed[p.Pid] = s.Grabbed.Get(p.Pid, 0) + 1;
        }

        /// <summary>game.gd:2854-2875 _tick_lift.</summary>
        public static void TickLift(RickWorld w, double dt)
        {
            var s = w.S;
            var p = w.Player(s.HeldPid);
            if (p == null)
            {
                s.HeldPid = 0;
                ToIdle(w);
                return;
            }
            var h = s.Hold!;
            int b = InB(s, s.HeldPid);
            if ((b & 1) != 0 && (PrevBOf(s, s.HeldPid) & 1) == 0 && h.Wr < 16)
            {
                h.Wr += 1;
                h.TT += 0.15;   // each wriggle slows the lift
            }
            h.T += dt;
            Knock(p, 0.3, w.Ev);
            double k = GdMath.Clamp(h.T / h.TT, 0.0, 1.0);
            Vector3 hand = RickRig.Hand(s);
            Vector3 at = hand.Lerp(MouthPos(s) + RickRig.Forward(s) * 0.8f, GdMath.SmoothStep(0.75, 1.0, k));
            p.Pos = at + GdVec.Up * 0.1f + new Vector3((float)Math.Sin(s.Now * 17.0), 0, (float)Math.Cos(s.Now * 13.0)) * 0.08f * (h.Wr > 0 && !Still ? 1f : 0f);
            if (h.Hits >= RescueHits)
                DropHeld(w, true);
            else if (k >= 1.0)
                Swallow(w, p, 0);
        }

        /// <summary>game.gd:2878-2894 _drop_held.</summary>
        public static void DropHeld(RickWorld w, bool rescued)
        {
            var s = w.S;
            var p = w.Player(s.HeldPid);
            s.HeldPid = 0;
            if (p != null)
            {
                Freeze(w, p, false);
                p.Pos += RickRig.Forward(s) * 1.5f;
                Knock(p, 1.0, w.Ev);
                if (rescued)
                {
                    Say(w.Ev, GdFormat.F("SAVED: %s", Upper(w, p.Pid)));
                    foreach (int r in s.Rescuers.Keys())
                        if (r != 0)
                            s.Rescues[r] = s.Rescues.Get(r, 0) + 1;
                }
            }
            s.Rescuers.Clear();
            PlayVoice(s, w.G, w.Ev, "whoa");
            SetState(s, "recover", "idle");
            s.Atk = new RickAtk { Rec = 0.8 };
        }

        /// <summary>game.gd:2897-2918 _swallow (by: who threw them in, 0 = his own snack).</summary>
        public static void Swallow(RickWorld w, RickBody p, int by)
        {
            var s = w.S;
            if (s.HeldPid == p.Pid)
                s.HeldPid = 0;
            if (s.EatenPid != 0)
                return;
            s.EatenPid = p.Pid;
            Freeze(w, p, true);
            s.Down.Remove(p.Pid);
            s.SnackCd = 6.0;
            s.SnackT[p.Pid] = s.Now;
            s.Eaten[p.Pid] = s.Eaten.Get(p.Pid, 0) + 1;
            Damage(s, by, SnackDmg, w.Ev);
            if (by != 0)
            {
                s.FedFriend[by] = s.FedFriend.Get(by, 0) + 1;
                Say(w.Ev, GdFormat.F("%s FED %s TO RICK  +%d", Upper(w, by), Upper(w, p.Pid), (long)SnackDmg));
            }
            else
                Say(w.Ev, GdFormat.F("EATEN: %s", Upper(w, p.Pid)));
            ClearDecals(s, w.Ev);
            SetState(s, "chew", "chew", true);
            PlayVoice(s, w.G, w.Ev, "chew");
            s.LabSnackEvent?.Invoke("eaten", p.Pid);
        }

        /// <summary>game.gd:2921-2930 _tick_chew.</summary>
        public static void TickChew(RickWorld w, double dt)
        {
            var s = w.S;
            var p = w.Player(s.EatenPid);
            if (p == null)
            {
                s.EatenPid = 0;
                ToIdle(w);
                return;
            }
            Knock(p, 0.3, w.Ev);
            p.Pos = MouthPos(s) - RickRig.Forward(s) * 0.6f;
            if (s.StT >= ChewT)
                Spit(w, p);
        }

        /// <summary>game.gd:2933-2952 _spit.</summary>
        public static void Spit(RickWorld w, RickBody p)
        {
            var s = w.S;
            s.EatenPid = 0;
            SetState(s, "recover", "spit", true);
            s.Atk = new RickAtk { Rec = 1.0 };
            PlayVoice(s, w.G, w.Ev, "blegh");
            Freeze(w, p, false);
            Vector3 fwd = RickRig.Forward(s);
            Vector3 p0 = MouthPos(s) + fwd * 1.2f;
            Vector3 dir = fwd.Rotated(GdVec.Up, w.G.RandfRange(-0.6, 0.6));
            Vector3 land = s.RickPos + dir * (float)w.G.RandfRange(15.0, 20.0);
            land.X = (float)GdMath.Clamp(land.X, -Half.X + 2.0, Half.X - 2.0);
            land.Z = (float)GdMath.Clamp(land.Z, -Half.Y + 5.0, Half.Y - 2.0);
            land.Y = 0.9f;
            float tf = 1.5f;
            p.Pos = p0;
            p.Vel = (land - p0 - new Vector3(0, -4.9f, 0) * tf * tf) / tf;
            p.LastV = p.Vel;
            Knock(p, 1.5 + 0.3, w.Ev);
            s.Spat[p.Pid] = s.Now;
            Gfx(w.Ev, "splat", p0, 1.4);
        }

        /// <summary>game.gd:2955-2967 _tick_spat: spat-out players go DOWN when they land.</summary>
        public static void TickSpat(RickWorld w)
        {
            var s = w.S;
            foreach (int pid in s.Spat.Keys())
            {
                var p = w.Player(pid);
                if (p == null)
                {
                    s.Spat.Remove(pid);
                    continue;
                }
                double age = s.Now - s.Spat[pid];
                if (age > 0.5 && (p.Pos.Y < 1.4 && Math.Abs(p.Vel.Y) < 2.0 || age > 3.0))
                {
                    s.Spat.Remove(pid);
                    DownPlayer(s, w.R, p, w.Ev, "spat");
                    s.LabSnackEvent?.Invoke("landed", pid);
                }
            }
        }

        /// <summary>game.gd:2970-3001 _check_snacks: a player thrown into the mouth.</summary>
        public static void CheckSnacks(RickWorld w)
        {
            var s = w.S;
            Vector3 m = MouthPos(s);
            double r = MouthRadius(s) + 0.5;
            foreach (var p in w.R.Bodies.Values())
            {
                int pid = p.Pid;
                Vector3 pos = p.Pos;
                Vector3 prev = s.PPrev.Get(pid, pos);
                s.PPrev[pid] = pos;
                if (pid == s.HeldPid || pid == s.EatenPid || s.Spat.Has(pid) || p.Freeze)
                    continue;
                if (p.Grabbers > 0)
                {
                    s.Carried[pid] = true;
                    continue;
                }
                if (s.Carried.Has(pid))
                {
                    s.Carried.Remove(pid);
                    if (p.Vel.LengthGd() > 5.0 && s.AssistOn)
                    {
                        var nv = AssistVel(p.Pos, p.Vel, m, AssistR + 0.7);   // thrown friends get the same nudge
                        if (nv != null)
                        {
                            p.Vel = nv.Value;
                            p.LastV = nv.Value;
                        }
                    }
                }
                if (p.Vel.LengthGd() < 4.0)
                    continue;
                if (s.Now - s.SnackT.Get(pid, -99.0) < SnackCap)
                    continue;
                if (SegDist(prev, pos, m) < r)
                {
                    int by = p.LastToucher;
                    if (by == pid)
                        by = 0;
                    if (s.St == "lift")
                        DropHeld(w, false);
                    Swallow(w, p, by);
                    return;
                }
            }
        }
    }
}
