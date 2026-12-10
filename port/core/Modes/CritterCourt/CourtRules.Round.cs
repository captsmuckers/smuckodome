using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A4 (P4-CC-05): the round flow: a fresh round, the server's round tick (inputs, players, rockets,
    /// golds, the Pen, events, the win check, NEXT HIT WINS), the end of a round (the overtime at a dead-even buzzer),
    /// the input filter and the players on the court. (The state halves of _to_pen / _make_animal / _make_human are
    /// in CourtRules.Shove.cs; _next_round, server_start and server_tick's filler bots and sync timer are engine side,
    /// P4-CC-14.)</summary>
    public static partial class CourtRules
    {
        static readonly string[] NoOtLabs = { "critter_rocket", "critter_pen", "critter_balance", "critter_reload" };

        /// <summary>game.gd:629-669 setup_round (the cover itself is laid by the engine: the "lay_cover" call).</summary>
        public static void SetupRound(CcCtx c, int n)
        {
            var s = c.S;
            s.RoundT = 0.0;
            s.CcOt = false;
            s.Turned = new[] { 0, 0 };
            s.LastHumanCalled = new[] { false, false };
            s.Feed.Clear();
            s.PenT = 0.0;
            s.LastOut = s.Clock;
            s.AloneT = 0.0;
            EventReset(c);
            s.Clouds.Clear();
            s.Webs.Clear();
            s.Slime.Clear();
            s.Bot.Clear();
            if (s.Pete != null)
            {
                s.Props.Remove(s.Pete.Eid);
                c.Ev.Add("despawn", s.Pete.Eid);
            }
            s.Pete = null;
            foreach (var r in s.Rockets)
                c.Ev.Fx("_c_boom", r.Id, Vector3.Zero, 3);
            s.Rockets.Clear();
            foreach (var p in Players(c.R))
            {
                int pid = p.Pid;
                int keepLast = Ensure(s, pid).LastKind;
                MakeHuman(c, p);
                p.CollisionMask = 3;
                var st = new CcPlayer { LastKind = keepLast };
                s.Ps[pid] = st;
                if (!SoloLab(s.Lab))
                    st.Prot = StartProt;
                p.Eliminated = false;
            }
            if (!SoloLab(s.Lab))
                c.Ev.Add("lay_cover");
            s.Golds.Clear();
            var sz = SizeOf(s.SizeI);
            int gn = sz.Gold;
            for (int t = 0; t < 2; t++)
            {
                for (int k = 0; k < gn / 2; k++)
                {
                    double z = CourtCz(s.SizeI) + (k + 0.5 - gn / 4.0) * (sz.Hz * 1.6 / Math.Max(gn / 2.0, 1.0));
                    s.Golds.Add((new Vector3((float)(Side(t) * GoldX), 0.35f, (float)z), t));
                }
            }
            s.Dirty = true;
        }

        /// <summary>game.gd:734-760 round_tick (the labs' own scripted ticks are engine side).</summary>
        public static void RoundTick(CcCtx c, double dt)
        {
            var s = c.S;
            s.RoundT += dt;
            FilterInputs(c, false);
            TickPlayers(c, dt);
            TickRockets(c, dt);
            TickGolds(c);
            TickPen(c, dt);
            TickEvent(c, dt);
            if (!SoloLab(s.Lab))
                CheckWin(s, c.R, c.Ev, w => EndRound(c, w));
            // NEXT HIT WINS: the first team to make an animal in overtime takes the round
            if (s.CcOt && s.Phase == "play")
            {
                int d0 = s.Turned[0] - s.OtTurned[0];
                int d1 = s.Turned[1] - s.OtTurned[1];
                if (d0 != d1)
                    EndRound(c, TeamIds(c.R, d0 > d1 ? 0 : 1));
            }
        }

        /// <summary>game.gd:768-789 end_round: a dead-even buzzer goes to NEXT HIT WINS (OT_T) once; otherwise the
        /// comeback-kid credit, the round length and round_mode's end_round (the "end" call).</summary>
        public static void EndRound(CcCtx c, List<int> winners)
        {
            var s = c.S;
            if (s.Phase == "play" && winners.Count == 0 && s.RoundLeft <= 0.0 && !s.CcOt && HumansOf(s, c.R, 0) > 0 && HumansOf(s, c.R, 1) > 0
                && Array.IndexOf(NoOtLabs, s.Lab) < 0)
            {
                s.CcOt = true;
                s.OtRounds += 1;
                s.OtTurned = new[] { s.Turned[0], s.Turned[1] };
                s.RoundLeft = OtT;
                c.Ev.Say("NEXT HIT WINS", true);
                s.Dirty = true;
                return;
            }
            if (s.Phase == "play")
            {
                foreach (var kv in s.CameBack)
                {
                    int pid = kv.Key;
                    if (Ensure(s, pid).Form == 0 && c.R.Bodies.Has(pid))
                        s.ComebackKid[pid] = s.ComebackKid.Get(pid, 0) + 1;
                }
                s.CameBack.Clear();
            }
            if (s.Phase == "play")
                s.RoundLengths.Add(GdMath.Snapped(s.RoundT, 0.1));
            c.Ev.End(winners);
        }

        /// <summary>game.gd:834-867 _filter_inputs: keep each player's raw input (CcState.Raw), this tick's presses, and
        /// hand the body a filtered copy (F set). frozen: the countdown (server_tick, phase != "play").</summary>
        public static void FilterInputs(CcCtx c, bool frozen)
        {
            var s = c.S;
            foreach (var p in Players(c.R))
            {
                int pid = p.Pid;
                var inp = s.Inputs.Get(pid, null!) ?? new CcInput();
                if (!inp.F)
                    s.Raw[pid] = inp;
                var raw = s.Raw.Get(pid, null!) ?? new CcInput();
                int b = raw.B;
                s.Press[pid] = b & ~s.RPrev.Get(pid, 0);
                s.RPrev[pid] = b;
                var st = Ensure(s, pid);
                var o = raw.Copy();
                o.F = true;
                Vector2 m = raw.M;
                if (frozen && s.Phase == "countdown")
                {
                    m = Vector2.Zero;
                    b = b & 1;
                }
                if (st.Form == 0)
                {
                    b &= ~8;   // {use} is the dive, not "get in"
                    if (p.Grab == 0)
                        b &= ~4;   // {slap} is the launcher (holding a teammate: it throws them)
                    if (st.Beat > 0.0)
                    {
                        m = Vector2.Zero;
                        b = 0;
                    }
                }
                else
                {
                    b &= ~(2 | 4 | 8 | 16);
                    m = AnimalMove(p, st, m);
                    b = AnimalButtons(st, b);
                }
                o.M = m;
                o.B = b;
                s.Inputs[pid] = o;
            }
        }

        /// <summary>game.gd:869-927 _tick_players: timers, the beat into the Pen, animals, landing, reload, the
        /// self-refilling launcher, dives, shots, falling off.</summary>
        public static void TickPlayers(CcCtx c, double dt)
        {
            var s = c.S;
            foreach (var p in Players(c.R))
            {
                int pid = p.Pid;
                var st = Ensure(s, pid);
                int pr = s.Press.Get(pid, 0);
                st.DiveCd = Math.Max(0.0, st.DiveCd - dt);
                st.DiveT = Math.Max(0.0, st.DiveT - dt);
                if (st.Prot > 0.0)
                    st.Prot = Math.Max(0.0, st.Prot - dt);
                if ((pr & 2) != 0)
                    st.GrabT = s.Clock;
                if (st.Beat > 0.0)
                {
                    st.Beat = st.Beat - dt;
                    if (st.Beat <= 0.0)
                        ToPen(c, p);
                    continue;
                }
                if (st.Form != 0)
                {
                    TickAnimal(c, p, st, dt);
                    continue;
                }
                if (st.Flying)
                {
                    st.LandT = st.LandT - dt;
                    TickLanding(c, p, st);
                }
                // reload
                if (st.Reload > 0.0)
                {
                    st.Reload = st.Reload - dt;
                    if (st.Reload <= 0.0 && st.Spare > 0 && st.Tube == 0)
                    {
                        st.Spare = st.Spare - 1;
                        st.Tube = 1;
                        s.Dirty = true;
                    }
                }
                // the launcher refills by itself: one rocket every REFILL_T while it isn't full (no rack to walk to)
                if (st.Tube + st.Spare < Mag)
                {
                    st.Refill = st.Refill + dt * (HumansOf(s, c.R, p.Team) < HumansOf(s, c.R, 1 - p.Team) ? BehindK : 1.0);
                    if (st.Refill >= RefillT)
                    {
                        st.Refill = 0.0;
                        GiveRocket(s, st);
                        AudioAtAll(c, "click", p.Pos, 0.6);
                    }
                    if (RefillQ(st.Refill) != (st.RefillQ ?? -1))
                    {
                        st.RefillQ = RefillQ(st.Refill);
                        s.Dirty = true;
                    }
                }
                else
                    st.Refill = 0.0;
                // dive
                if ((pr & 8) != 0 && p.Grab == 0 && p.Knocked <= 0.0 && st.DiveCd <= 0.0)
                {
                    Vector2 mv = s.Raw.Has(pid) ? s.Raw[pid].M : Vector2.Zero;
                    Vector3 d3 = mv.LengthGd() > 0.2 ? new Vector3(mv.X, 0, mv.Y).Normalized() : p.AimFlat;
                    Impulse(c, p, (d3 * 7.0f + GdVec.Up * 2.5f) * (float)p.Mass);
                    p.AngVel += d3.Cross(GdVec.Down) * 4.0f;
                    Knock(c, p, DiveLow);
                    st.DiveCd = DiveCd;
                    st.DiveT = DiveLow;
                }
                // fire
                if ((pr & 4) != 0 && p.Grab == 0 && p.Knocked <= 0.0 && !p.Vehicle)
                {
                    if (st.Tube > 0 && st.Reload <= 0.0)
                        Fire(c, p, st);
                }
                // fell off somehow
                if (p.Pos.Y < -2.0)
                    Respawn(c, p, RoundSpawn(s, c.R, pid, 0, c.G) + GdVec.Up);
            }
        }
    }
}
