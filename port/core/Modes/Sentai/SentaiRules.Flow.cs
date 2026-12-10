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
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>round_tick (game.gd:926-959): the FIGHT!! card and the summons on the first tick, late joiners,
        /// the bots' inputs (fillers, and the lab host), pressed buttons, wind-ups, every kaiju, hero and squad, the end
        /// checks, the state message at 15 Hz.</summary>
        public static void RoundTick(SentaiState s, double dt)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_check_end: the explosion's wait, the city fallen (kaiju), every kaiju down (squad), and past
        /// MATCH_T the city burning a building every BURN_EVERY (one global randi per building).</summary>
        public static void CheckEnd(SentaiState s, double dt)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_end_in(t, ids): the match ends in t seconds (the explosion plays first).</summary>
        public static void EndIn(SentaiState s, double t, List<int> ids)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_pend_tick: wind-ups land when their time runs out (whatever happened meanwhile is checked on landing).</summary>
        public static void PendTick(SentaiState s, double dt)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_wind(pid, kind, t, what): a kaiju winds up (k.wind) and the blow lands in t.</summary>
        public static void Wind(SentaiState s, int pid, int kind, double t, string what)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_snd_later(t, ev, at, size, pitch): a one-off sound t seconds from now (at null: an interface sound).</summary>
        public static void SndLater(SentaiState s, double t, string ev, Vector3? at, double size = 1.0, double pitch = 1.0)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_later_tick(dt)</summary>
        public static void LaterTick(SentaiState s, double dt)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>_send_state (game.gd:2599-2642): the 15 Hz state message (also logged as an St call).</summary>
        public static SentaiStateMsg SendState(SentaiState s)
        {
            throw new System.NotImplementedException("P4-SEN-04");
        }

        /// <summary>unstuck_allowed(p): not from inside a giant or the robot.</summary>
        public static string UnstuckAllowed(SentaiBody p) => throw new System.NotImplementedException("P4-SEN-04");

        /// <summary>round_lines(): none.</summary>
        public static List<string> RoundLines() => throw new System.NotImplementedException("P4-SEN-04");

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
