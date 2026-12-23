using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A figure a mode poses by hand at every tick on the host (Big Rick: his pose is part of the game there), drawn between ticks like everything else
    /// (<see cref="WalkDraw"/>): its parts are on their way from the pose before last to the last one, and back in the last one before a tick looks.
    /// </summary>
    [DefaultExecutionOrder(-4900)]
    public sealed class TickDraw : MonoBehaviour
    {
        struct At
        {
            public Vector3 P, S;
            public Quaternion Q;
            public static At Of(Transform t) => new At { P = t.localPosition, Q = t.localRotation, S = t.localScale };
        }

        static readonly List<TickDraw> All = new List<TickDraw>();
        /// <summary>A jump of more than this in a tick (m) is a new place, not a movement.</summary>
        const float Jumped = 2.5f;
        GameSession _gs = null!;
        readonly List<Transform> _t = new List<Transform>();
        At[] _was = new At[0], _now = new At[0];
        bool _ticked, _out;

        /// <summary>All of root's parts, on a peer that draws.</summary>
        public static TickDraw For(Transform root, GameSession gs)
        {
            var d = root.gameObject.AddComponent<TickDraw>();
            d._gs = gs;
            d._t.AddRange(root.GetComponentsInChildren<Transform>(true));
            d._was = new At[d._t.Count];
            d._now = new At[d._t.Count];
            All.Add(d);
            return d;
        }

        void OnDestroy() => All.Remove(this);

        internal static void BeforeTick(GameSession gs)
        {
            foreach (var d in All)
                if (d._gs == gs && d._out)
                    d.Put(1f);
        }

        internal static void AfterTick(GameSession gs)
        {
            foreach (var d in All)
                if (d._gs == gs)
                    d.Look();
        }

        void Look()
        {
            (_was, _now) = (_now, _was);
            for (int i = 0; i < _t.Count; i++)
                _now[i] = _t[i] != null ? At.Of(_t[i]) : default;
            if (!_ticked || (_now[0].P - _was[0].P).sqrMagnitude > Jumped * Jumped)
                System.Array.Copy(_now, _was, _now.Length);
            _ticked = true;
        }

        void Update() => Draw();

        /// <summary>One drawn frame (public for the tests).</summary>
        public void Draw()
        {
            if (_ticked && WalkDraw.On)
                Put(_gs.TickFrac);
        }

        void Put(float k)
        {
            _out = k < 1f;
            for (int i = 0; i < _t.Count; i++)
            {
                if (_t[i] == null)
                    continue;
                var (a, b) = (_was[i], _now[i]);
                if (!_out || a.P == b.P && a.Q == b.Q && a.S == b.S)
                    (_t[i].localPosition, _t[i].localRotation, _t[i].localScale) = (b.P, b.Q, b.S);
                else
                    (_t[i].localPosition, _t[i].localRotation, _t[i].localScale) = (Vector3.Lerp(a.P, b.P, k), Quaternion.Slerp(a.Q, b.Q, k), Vector3.Lerp(a.S, b.S, k));
            }
        }
    }
}
