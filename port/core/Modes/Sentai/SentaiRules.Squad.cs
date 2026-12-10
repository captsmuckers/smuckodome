using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B4 (port/PHASE4.md P4-SEN-11): the squad: the GATTAI window and combining, assembling, SUPER
    /// GATTAI, the FINAL ATTACK sequence, parking the pilots, a slot's pilot.</summary>
    public static partial class SentaiRules
    {
        public static void SquadTick(SentaiState s, int k, double dt, GdDict<int, int> pressed) => throw new NotImplementedException("P4-SEN-11");

        public static void Combine(SentaiState s, int k, List<int> ids) => throw new NotImplementedException("P4-SEN-11");

        public static void ParkPilots(SentaiState s, int k) => throw new NotImplementedException("P4-SEN-11");

        /// <summary>_pilot_of(s, slot): the slot's person or bot (with a body), or 0 (autopilot).</summary>
        public static int PilotOf(SentaiState s, SentaiSquad q, string slot)
        {
            int x = q.Slots.Get(slot, 0);
            return x != 0 && Pl(s, x) != null ? x : 0;
        }
    }
}
