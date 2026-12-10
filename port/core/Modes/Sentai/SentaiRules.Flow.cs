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
