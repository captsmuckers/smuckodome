using System;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// With somebody at the counter (2026-12-21, the owner: "not like a real person would move them"): she stands with him as the
    /// performers did, each stance a captured one held a good while, with now and then a small thing done in it, and what she does with
    /// her hands while she talks is a gesture somebody made. No pose, reach or lean from maths (the older ones are behind
    /// <see cref="Captured"/>, off).
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>The switch: captured takes, stances and gestures (true), or her arms as before 2026-12-21's evening
        /// (<c>--lilith-takes=0</c>; the server's own flag times the serves: BarTable.Captured). Also as before without the bartender
        /// pack.</summary>
        public static bool TakesOn = LabFloat("--lilith-takes=", 1f) > 0f;
        bool Captured => NewBody && TakesOn && _sampled.ContainsKey("pour");

        /// <summary>The stances: the clip, the part of it she keeps to (seconds; it turns round at the ends' own rest), how often,
        /// and whether her hands go out to where a drink stands.</summary>
        static readonly (string Clip, float From, float To, int Often, bool Far)[] Stances =
        {
            ("BarChatLean", 0f, 14f, 4, false),
            ("Counter_Idle", 0f, 99f, 2, false),
            ("Lean_On_Counter", 0.7f, 10.6f, 2, true),
            ("Interact_Lean_Listen_02", 1.1f, 6f, 1, true),
        };
        /// <summary>Small things between two stances: whole performances, from standing at the counter and back to it.</summary>
        static readonly string[] Breaks = { "Counter_Idle_Break_01" };   // (not _02: she bends right down to look under the bar)
        /// <summary>How fast her stances and gestures play (the performers' own: 1).</summary>
        const float IdlePace = 0.85f;

        string _stand = "";
        float _standEnd;

        /// <summary>A drink (or anything loose) on the counter where a lean would put her hands.</summary>
        bool InTheWay()
        {
            var fwd = Flat(transform.forward).normalized;
            foreach (var p in FindObjectsByType<PropBody>(FindObjectsSortMode.None))
            {
                var d = p.transform.position - transform.position;
                if (d.y > 0.9f && d.y < 1.6f && Vector3.Dot(d, fwd) is > 0.3f and < 0.75f && Mathf.Abs(Vector3.Dot(d, transform.right)) < 0.28f)
                    return true;
            }
            return false;
        }

        /// <summary>With him: the next stance when this one's time is up.</summary>
        void Keep()
        {
            if (_anim == null || _t < _standEnd && _idle == _stand)
                return;
            if (_stand != "" && _rng.NextDouble() < 0.22)
            {
                var b = Array.FindAll(Breaks, _len.ContainsKey);
                if (b.Length > 0)
                {
                    Go(b[_rng.Next(b.Length)], 0f, 99f);
                    return;
                }
            }
            int n = 0;
            bool taken = InTheWay();
            foreach (var s in Stances)
                if (_len.ContainsKey(s.Clip) && s.Clip != _stand && !(taken && s.Far))
                    n += s.Often;
            if (n == 0)
                return;
            int k = _rng.Next(n);
            foreach (var s in Stances)
                if (_len.ContainsKey(s.Clip) && s.Clip != _stand && !(taken && s.Far) && (k -= s.Often) < 0)
                {
                    Go(s.Clip, s.From, s.To);
                    return;
                }
        }

        void Go(string clip, float from, float to)
        {
            to = Mathf.Min(to, _len[clip] - 0.05f);
            _stand = _idle = clip;
            _standEnd = _t + (to - from) / IdlePace;
            _nextIdle = _t;   // (looked at again every frame: Keep)
            Into(clip, 0.9f, from, IdlePace);
        }

        /// <summary>Labs and the studio: this stance or gesture now, that part of it, with somebody there.</summary>
        public void LabStand(string clip, float from, float to) => Go(clip, from, to);

        /// <summary>A line's action as a performance (true: done here; none for this one: her face and voice only).</summary>
        bool Told(string action)
        {
            (string clip, float from, float to)[] has = action switch
            {
                "nod" => new[] { ("Interact_Approve_02", 0.9f, 3.4f), ("Interact_Approve_01", 0.7f, 3.1f) },
                "sarcastic_nod" => new[] { ("Interact_Approve_01", 0.7f, 3.1f) },
                "shake" => new[] { ("Interact_No_01", 1.2f, 4.4f), ("Interact_No_02", 0.6f, 4.6f) },
                "kiss" or "look_away" => Array.Empty<(string, float, float)>(),
                "talk" => new[] { ("Interact_Point_02", 1.8f, 8.2f), ("Interact_Point_03", 4.8f, 11.2f), ("Interact_Point_03", 12.4f, 19.2f) },   // (not TalkFem: her folded arms go into her)
                _ => Array.Empty<(string, float, float)>(),
            };
            if (action == "look_away")
                _awayUntil = _t + 1.4f;
            if (action == "kiss")
                _closeUntil = _t + _lineDur + 2.5f;
            has = Array.FindAll(has, h => _len.ContainsKey(h.clip));
            // (not with every line: a person talks with her hands now and then)
            if (has.Length == 0 || action == "talk" && (_lineDur < 2.2f || _rng.NextDouble() < 0.45))
                return true;
            var g = has[_rng.Next(has.Length)];
            Go(g.clip, g.from, g.to);
            return true;
        }
    }
}
