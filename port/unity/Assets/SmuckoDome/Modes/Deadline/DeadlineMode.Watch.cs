using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using UnityEngine;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Card P4-DL-50 (part): game.gd:3935-3988 _watch_tick (client, every frame): the bodies of the ones out of play
    /// (BENCH / HIRE) are hidden; while I'm out, my camera follows a living teammate (CameraRig.WatchPeer), LMB / RMB
    /// (the pad's triggers) step to the next / previous one; back in play, the camera comes home.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        /// <summary>game.gd:3938 _hidden: pid -> hidden (out of play).</summary>
        public readonly Dictionary<int, bool> Hidden = new Dictionary<int, bool>();
        bool _watchL, _watchR;

        /// <summary>One frame: <paramref name="l"/> / <paramref name="r"/> are {grab} / {slap} held (focused, no menu).</summary>
        public void WatchTick(bool l, bool r)
        {
            var ps = View.P;
            foreach (var kv in ps)
            {
                var q = PlayerOf(kv.Key);
                if (q == null || kv.Value.Count < 4)
                    continue;
                int st = Convert.ToInt32(kv.Value[3]);
                bool outp = st == (int)DlSt.Bench || st == (int)DlSt.Hire;
                if (outp != (Hidden.TryGetValue(kv.Key, out var h) && h))
                {
                    Hidden[kv.Key] = outp;
                    foreach (var rd in q.GetComponentsInChildren<Renderer>(true))
                        rd.enabled = !outp;
                }
            }
            var rig = Gs.RigImpl;
            var me = DeadlineText.Me(View);
            if (me.Count < 4 || !(Convert.ToInt32(me[3]) == (int)DlSt.Bench || Convert.ToInt32(me[3]) == (int)DlSt.Hire))
            {
                if (Watch != 0)
                {
                    Watch = 0;
                    if (rig != null)
                        rig.WatchPeer = 0;
                }
                _watchL = l;
                _watchR = r;
                return;
            }
            var alive = new List<int>();
            foreach (var kv in ps)
            {
                if (kv.Key == Game.Net.MyId || kv.Value.Count < 4)
                    continue;
                int st = Convert.ToInt32(kv.Value[3]);
                if ((st == (int)DlSt.Up || st == (int)DlSt.Down) && Game.PlayersByPeer.ContainsKey(kv.Key))
                    alive.Add(kv.Key);
            }
            alive.Sort();
            if (alive.Count == 0)
            {
                Watch = 0;
                if (rig != null)
                    rig.WatchPeer = 0;
                return;
            }
            int step = 0;
            if (l && !_watchL)
                step = 1;
            if (r && !_watchR)
                step = -1;
            _watchL = l;
            _watchR = r;
            int i = alive.IndexOf(Watch);
            if (i < 0)
            {
                i = 0;
                step = 0;
            }
            Watch = alive[((i + step) % alive.Count + alive.Count) % alive.Count];
            if (rig != null)
                rig.WatchPeer = Watch;
        }
    }
}
