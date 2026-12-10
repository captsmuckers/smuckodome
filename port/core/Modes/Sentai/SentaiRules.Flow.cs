using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group A2 (port/PHASE4.md P4-SEN-04): the match flow: releasing / parking bodies, the bench, the round
    /// tick, the end checks (city share, every kaiju down, the clock and the burning city), wind-ups that land later,
    /// sounds later, the state message, unstuck.</summary>
    public static partial class SentaiRules
    {
        /// <summary>_release_all: everyone back to a normal body (match end, mode end).</summary>
        public static void ReleaseAll(SentaiState s)
        {
            foreach (var p in s.Bodies.Values())
            {
                p.ButtonMask = -1;
                p.FaceAim = false;
                if (p.Freeze)
                {
                    Park(p, false);
                    if (p.Pos.Y > 3.0f)
                        p.Pos = new Vector3(p.Pos.X, 1.2f, p.Pos.Z);
                }
            }
        }

        /// <summary>_park(p, on): frozen kinematic and stopped (inside a giant or the robot), or free again.</summary>
        public static void Park(SentaiBody p, bool on)
        {
            if (on)
            {
                p.Freeze = true;
                p.Vel = Vector3.Zero;
            }
            else
            {
                p.Freeze = false;
                p.Vel = Vector3.Zero;
                p.LastV = Vector3.Zero;
            }
        }

        /// <summary>end_round (game.gd:822-831): everyone released, the round machine's end (s.BaseEndRound), the state
        /// out (clients see "post"), "NEXT TIME, ON YARDRANGER..." after the sting.</summary>
        public static void EndRound(SentaiState s, List<int> winners)
        {
            if (s.Phase != "play")
                return;
            ReleaseAll(s);
            var w = winners.ToList();
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.End, Ids = w.ToList() });
            if (s.BaseEndRound != null)
            {
                s.BaseEndRound(s, w);
            }
            else
            {
                s.Phase = "post";
                s.LastWinners = w.ToList();
            }
            SendState(s);
            SndLater(s, 1.6, "st_vo_jikai", null, 0.9);
        }

        /// <summary>round_tick (game.gd:926-959): the FIGHT!! card and the summons on the first tick, late joiners,
        /// the bots' inputs (fillers, and the lab host), pressed buttons, wind-ups, every kaiju, hero and squad, the end
        /// checks, the state message at 15 Hz.</summary>
        public static void RoundTick(SentaiState s, double dt)
        {
            if (s.Now == 0.0)
            {
                Cap(s, "FIGHT!!", "", new Rgba(1.0f, 0.85f, 0.2f), "st_vo_henshin");
                int j = 0;
                foreach (var kv in s.K)
                {
                    SndLater(s, 1.2 + 2.2 * j, "st_vo_summon_" + Kaiju[kv.Value.Nm].Name.ToLowerInvariant(), null, 0.9);
                    j++;
                }
            }
            s.Now += dt;
            AssignLate(s);
            foreach (int pid in s.Fill.ToList())
                if (s.Bodies.Has(pid))
                    s.Inputs[pid] = BotInput(s, pid, s.Now) ?? new SentaiInput();
            if (s.LabHostBot && s.Bodies.Has(1))
                s.Inputs[1] = BotInput(s, 1, s.Now) ?? new SentaiInput();
            var pressed = new GdDict<int, int>();
            foreach (int pid in Everyone(s))
            {
                int b = s.Inputs.TryGetValue(pid, out var inp) ? inp.B : 0;
                pressed[pid] = b & ~s.Prev.Get(pid, 0);
                s.Prev[pid] = b;
            }
            PendTick(s, dt);
            foreach (int pid in s.K.Keys())
                KaijuTick(s, pid, dt, pressed.Get(pid, 0));
            foreach (int pid in s.HR.Keys())
                HeroTick(s, pid, dt, pressed.Get(pid, 0));
            for (int k = 0; k < s.SQ.Count; k++)
                SquadTick(s, k, dt, pressed);
            CheckEnd(s, dt);
            s.SendT -= dt;
            if (s.SendT <= 0.0)
            {
                s.SendT = 1.0 / 15.0;
                SendState(s);
            }
        }

        /// <summary>_check_end: the explosion's wait, the city fallen (kaiju), every kaiju down (squad), and past
        /// MATCH_T the city burning a building every BURN_EVERY (one global randi per building).</summary>
        public static void CheckEnd(SentaiState s, double dt)
        {
            if (s.Ending > 0.0)
            {
                s.Ending -= dt;
                if (s.Ending <= 0.0)
                    EndRound(s, s.EndIds);
                return;
            }
            if (s.CityTotal > 0.0 && s.Flat / s.CityTotal >= CityTarget)
            {
                Cap(s, "THE CITY HAS FALLEN!", "", new Rgba(0.9f, 0.3f, 0.9f), "st_defeat");
                SndLater(s, 0.5, "st_vo_laugh", null, 0.9);
                EndIn(s, 1.5, ItIds(s));
                return;
            }
            int alive = 0;
            foreach (var kv in s.K)
                if (Pl(s, kv.Key) != null && kv.Value.St != 4)
                    alive++;
            if (alive == 0)
            {
                EndIn(s, s.K.Count > 0 ? 2.5 : 0.1, CrowdIds(s));
                return;
            }
            if (s.Now >= MatchT)
            {
                if (!s.Burning)
                {
                    s.Burning = true;
                    Cap(s, "THE CITY BURNS!!", "", new Rgba(1.0f, 0.4f, 0.1f), "st_alarm");
                }
                s.BurnT -= dt;
                if (s.BurnT <= 0.0)
                {
                    s.BurnT = BurnEvery;
                    var up = new List<int>();
                    for (int i = 0; i < s.City.Count; i++)
                        if (s.City[i].Up)
                            up.Add(i);
                    if (up.Count > 0)
                    {
                        int i = up[(int)(s.Rng.Randi() % (uint)up.Count)];
                        Fx(s, "boom", s.City[i].P + Up * 1.5f, Vector3.Zero, new Rgba(1.0f, 0.45f, 0.1f), 1.4);
                        Flatten(s, i, 0);
                    }
                }
            }
        }

        /// <summary>_end_in(t, ids): the match ends in t seconds (the explosion plays first).</summary>
        public static void EndIn(SentaiState s, double t, List<int> ids)
        {
            s.Ending = t;
            s.EndIds = ids.ToList();
        }

        /// <summary>_pend_tick: wind-ups land when their time runs out (whatever happened meanwhile is checked on landing).</summary>
        public static void PendTick(SentaiState s, double dt)
        {
            var due = new List<SentaiPend>();
            foreach (var e in s.Pend)
            {
                e.T -= dt;
                if (e.T <= 0.0)
                    due.Add(e);
            }
            foreach (var e in due)
            {
                s.Pend.Remove(e);
                Land(s, e.Id, e.What);
            }
        }

        /// <summary>_wind(pid, kind, t, what): a kaiju winds up (k.wind) and the blow lands in t.</summary>
        public static void Wind(SentaiState s, int pid, int kind, double t, string what)
        {
            var k = s.K[pid];
            k.Wind = kind;
            k.WindT = t;
            k.WindLen = t;
            s.Pend.Add(new SentaiPend { T = t, Id = pid, What = what });
        }

        /// <summary>_snd_later(t, ev, at, size, pitch): a one-off sound t seconds from now (at null: an interface sound).</summary>
        public static void SndLater(SentaiState s, double t, string ev, Vector3? at, double size = 1.0, double pitch = 1.0)
        {
            if (t <= 0.0)
            {
                if (at == null)
                    SndUi(s, ev, size);
                else
                    Snd(s, ev, at.Value, size, pitch);
                return;
            }
            s.Later.Add(new SentaiLater { T = t, Ev = ev, At = at, Size = size, Pitch = pitch });
        }

        /// <summary>_later_tick(dt)</summary>
        public static void LaterTick(SentaiState s, double dt)
        {
            var due = new List<SentaiLater>();
            foreach (var e in s.Later)
            {
                e.T -= dt;
                if (e.T <= 0.0)
                    due.Add(e);
            }
            foreach (var e in due)
            {
                s.Later.Remove(e);
                SndLater(s, 0.0, e.Ev, e.At, e.Size, e.Pitch);
            }
        }

        /// <summary>_send_state (game.gd:2599-2642): the 15 Hz state message (also logged as an St call).</summary>
        public static SentaiStateMsg SendState(SentaiState s)
        {
            var d = new SentaiStateMsg();
            foreach (var kv in s.K)
            {
                var k = kv.Value;
                double wp = 0.0;
                if (k.Wind != 0 && k.BeamT < 0.0)
                    wp = 1.0 - k.WindT / Math.Max(k.WindLen, 0.01);
                d.K.Add(new SentaiKaijuRow
                {
                    Pid = kv.Key, St = k.St, HpShare = GdMath.Snapped(k.Hp / Math.Max(k.HpMax, 1.0), 0.01),
                    Grow = GdMath.Snapped(k.Grow, 0.01), Yaw = GdMath.Snapped(k.Yaw, 0.01), Sw = k.Sw, Br = k.Br,
                    Name = Kaiju[k.Nm].Name, Sl = k.Sl, T = GdMath.Snapped(k.T, 0.05), Nm = k.Nm, Form = k.Form, Wind = k.Wind,
                    WindP = GdMath.Snapped(wp, 0.02), BeamA = k.BeamT >= 0.0 ? GdMath.Snapped(k.BeamA, 0.01) : -9.0,
                    Air = k.Air > 0.0, Phase = KPhase(k), Sq = k.Sq,
                });
            }
            foreach (var q in s.SQ)
            {
                var row = new SentaiSquadRow();
                foreach (string slot in Slots)
                {
                    row.Slots.Add(q.Slots.Get(slot, 0));
                    row.Pcs.Add(q.Pc.Get(slot, 0));
                    row.Blk.Add(q.Block.Get(slot, false));
                }
                if (q.Open != 0)
                {
                    var who = q.Open == 1 ? Present(s, q.Ids) : row.Slots.Where(x => x != 0 && Pl(s, x) != null).ToList();
                    double win = q.Open == 2 || q.OpenT < SyncLoosen ? SyncWin : SyncWinLate;
                    foreach (int x in who)
                        row.Pips.Add((x, ToHtml(HeroColor(s, x)), q.Press.Has(x) && s.Now - q.Press[x] <= win));
                }
                double face = q.Yaw + q.Yoff;
                int sup = q.Sup ? 2 : (q.SupT > 0.0 ? 1 : 0);
                row.St = q.St;
                row.HpShare = GdMath.Snapped(q.Hp / RobotHp, 0.01);
                row.Pos = SnappedF(q.Pos, 0.01);
                row.Face = GdMath.Snapped(face, 0.01);
                row.Lean = GdMath.Snapped(q.Lean, 0.01);
                row.Open = q.Open;
                row.T = GdMath.Snapped(q.T, 0.05);
                row.Walk = GdMath.Snapped(q.Walk, 0.05);
                row.Sup = sup;
                row.SupP = sup == 1 ? GdMath.Snapped(1.0 - q.SupT / SuperT, 0.02) : 0.0;
                row.Gauge = GdMath.Snapped(q.Gauge, 0.02);
                row.BustT = GdMath.Snapped(q.BustT, 0.02);
                row.SinceParry = GdMath.Snapped(Math.Min(s.Now - q.ParryT, 9.0), 0.02);
                row.Fwd = GdMath.Snapped(q.Vel.Dot(new Vector2((float)-Math.Sin(face), (float)-Math.Cos(face))) / RobotSpeed, 0.02);
                d.S.Add(row);
            }
            foreach (var kv in s.HR)
            {
                var h = kv.Value;
                double chg = h.Hold >= HeavyT ? GdMath.Clamp((h.Hold - HeavyT) / (HeavyFull - HeavyT), 0.0, 1.0) : -1.0;
                d.H[kv.Key] = new SentaiHeroRow
                {
                    Sq = h.Sq, Ci = h.Ci, Armed = h.Sp > 0.0, Max = h.SpMax && h.Sp > 0.0, Mv = h.Mv, MvN = h.MvN,
                    Charge = GdMath.Snapped(chg, 0.05), Inv = Invuln(s, kv.Key),
                };
            }
            d.Ct = GdMath.Snapped(s.Flat / Math.Max(s.CityTotal, 1.0), 0.005);
            d.Tg = CityTarget;
            d.Rt = GdMath.Snapped(s.Now, 0.01);
            d.Bt = Beat;
            d.Ph = s.Phase;
            d.Bn = s.Burning;
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.St, State = d });
            return d;
        }

        /// <summary>unstuck_allowed(p): not from inside a giant or the robot.</summary>
        public static string UnstuckAllowed(SentaiBody p) => p.Freeze ? "you're inside something big" : "";

        /// <summary>round_lines(): none.</summary>
        public static List<string> RoundLines() => new List<string>();

        /// <summary>_bench_tick: the round machine's part (s.BaseBenchTick), then bodies inside a giant or the robot,
        /// and posing heroes, are frozen (they can't walk, jump or slap on their own).</summary>
        public static void BenchTick(SentaiState s)
        {
            s.BaseBenchTick?.Invoke(s);
            if (s.Phase != "play")
                return;
            foreach (var kv in s.K)
            {
                var p = Pl(s, kv.Key);
                if (p != null && kv.Value.St != 0)
                    p.Frozen = true;
            }
            foreach (var kv in s.HR)
            {
                var p = Pl(s, kv.Key);
                if (p != null && (kv.Value.PoseT > 0.0 || PilotSq(s, kv.Key) >= 0))
                    p.Frozen = true;
            }
        }
    }
}
