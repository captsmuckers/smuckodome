using System;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// She clears a stale glass (2026-12-20, the owner: nothing appears or disappears without her hand): a served drink left
    /// standing untouched on the counter is one of her jobs once she's free (the server times it: BarTable.Clear.cs). She
    /// walks to her side of the counter by it, reaches over and picks it up (at the contact the real glass is gone from the
    /// counter and it's in her hand), carries it to the glass rack at the back bar and puts it away there, out of sight, then
    /// walks home. A player who grabs it first keeps it: the server stops the job and she walks home empty-handed.
    /// </summary>
    public sealed partial class Lilith
    {
        public struct ClearSpec
        {
            public WalkSpec GoWalk, CarryWalk, HomeWalk;
            /// <summary>Seconds from the job's start: the pick-up contact, the put-away contact, the end (home walk after).</summary>
            public float Pick, Put, Total, Elapsed;
            /// <summary>Where the glass stands (world, its bottom) and where it goes in the rack (world).</summary>
            public Vector3 PickAt, PutAt;
            /// <summary>The glass's model ("card" the scratcher).</summary>
            public string Model;
            /// <summary>The drink left in it (its id).</summary>
            public string Fill;
            /// <summary>Timed for the captured takes; how long after the pick she turns away; told when it's in her hand.</summary>
            public bool Captured;
            public float Away;
            public Action? OnTaken;
        }

        /// <summary>Hers, standing in for the real glass till her hand closes on it (not drawn before).</summary>
        GameObject? _clearing;

        /// <summary>Clears done on this client (labs, shots).</summary>
        public int Clears { get; private set; }

        /// <summary>One clearing job on the server's schedule.</summary>
        public void ClearRoutine(ClearSpec s)
        {
            _steps.Clear();
            _at.Clear();
            _goals.Clear();
            _stepStarted = false;
            EndWalk(false);
            if (_ragRest != null && !_ragRest.activeSelf)
                _ragRest.SetActive(true);   // (a chore cut short: the rag back on its spot)
            EndTake();
            HandedOver();
            PutBack();
            Prop(null, false);
            Prop(null, true);
            if (_clearing != null)
                Destroy(_clearing);
            _clearing = null;
            float t0 = _t - Mathf.Max(0f, s.Elapsed);
            float tPick = t0 + s.Pick, tPut = t0 + s.Put, tEnd = t0 + s.Total;
            ServeStart = t0;
            ServeEnd = tEnd;
            AddWalk(s.GoWalk, t0 + s.GoWalk.Total);
            if (CanTake("clear") && CanTake("reach") && s.Captured)
            {
                // (captured: she reaches over for it, it comes away in her hand, and goes up on the back bar)
                Full(s.Model, s.Fill);
                var g = _clearing = _propR;
                _propR = null;
                if (g != null)
                {
                    g.transform.SetParent(transform.parent, true);
                    g.transform.SetPositionAndRotation(s.PickAt + Vector3.up * (PropHeight(s.Model) * GripAt(s.Model)), Quaternion.LookRotation(Flat(s.GoWalk.EndFwd).normalized, Vector3.up));
                    foreach (var r in g.GetComponentsInChildren<Renderer>())
                        r.forceRenderingOff = true;
                }
                float tTake = t0 + s.GoWalk.Total, tGo = tPick + s.Away, tReach = tGo + s.CarryWalk.Total;
                _steps.Add(new WorkStep
                {
                    Kind = "take", Arg = "clear", Pos = s.PickAt, From = tTake, Until = tGo,
                    Before = () =>
                    {
                        _waiting = (g, s.Model, null, "");
                        _onTake = () =>
                        {
                            if (g != null)
                                foreach (var r in g.GetComponentsInChildren<Renderer>())
                                    r.forceRenderingOff = false;
                            _clearing = null;
                            Clears++;
                            s.OnTaken?.Invoke();
                            Debug.Log("lilith: clear " + Clears + " picked up " + s.Model + " (put away at " + (s.Put - s.Pick).ToString("0.0") + " s)");
                        };
                    },
                });
                AddWalk(s.CarryWalk, tReach);
                Add("take", "reach", tEnd - tReach, default, default, tEnd);
                At(tPut, () => Prop(null, false));
                AddWalk(s.HomeWalk, tEnd + s.HomeWalk.Total);
                _nextChore = tEnd + s.HomeWalk.Total + R(8f, 14f) + Stay;
                foreach (var st in _steps)
                    st.Skip = st.Until >= 0f && st.Until <= _t;
                return;
            }
            // the reach over the counter: her hand to the glass, at the contact it's hers
            Add("act", "pick_up", Mathf.Max(0.3f, tPick + 0.5f - (t0 + s.GoWalk.Total)), default, default, tPick + 0.5f);
            PickUp(false, s.PickAt, s.Model, Mathf.Max(t0 + s.GoWalk.Total, tPick - 0.9f), tPick, tPick + 0.55f, () =>
            {
                Full(s.Model, s.Fill);
                Clears++;
                Debug.Log("lilith: clear " + Clears + " picked up " + s.Model + " (put away at " + (s.Put - s.Pick).ToString("0.0") + " s)");
            });
            AddWalk(s.CarryWalk, tPick + 0.5f + s.CarryWalk.Total);
            // into the rack: lowered in, let go, out of sight
            Add("act", "pick_up", Mathf.Max(0.3f, tEnd - (tPick + 0.5f + s.CarryWalk.Total)), default, default, tEnd);
            SetDown(false, s.PutAt, Mathf.Max(tPick + 0.5f + s.CarryWalk.Total, tPut - 0.9f), tPut, Mathf.Min(tEnd + 0.3f, tPut + 0.7f), () => Prop(null, false));
            AddWalk(s.HomeWalk, tEnd + s.HomeWalk.Total);
            _nextChore = tEnd + s.HomeWalk.Total + R(8f, 14f) + Stay;
            foreach (var st in _steps)
                st.Skip = st.Until >= 0f && st.Until <= _t;
        }

        /// <summary>The server stopped the job (a player took the glass): she drops the plan and walks home, hands empty.</summary>
        public void StopClear()
        {
            _steps.Clear();
            _at.Clear();
            _goals.RemoveAll(g => !g.Hold);
            _stepStarted = false;
            EndTake();
            if (_clearing != null)
                Destroy(_clearing);
            _clearing = null;
            Prop(null, false);
            ServeEnd = _t;
            if (_pts.TryGetValue("home", out var home))
                GoTo(home);
        }

        /// <summary>A pick-up: the empty hand reaches from t0 and closes on the thing at t1 (its grip point: bottom plus 40% of its
        /// height, where a set-down puts it), onContact then (the thing goes into the hand), and comes back to the clip by t2.</summary>
        public void PickUp(bool left, Vector3 bottom, string model, float t0, float t1, float t2, Action? onContact)
        {
            float h = PropHeight(model);
            _goals.Add(new HandGoal { Left = left, Spot = bottom + Vector3.up * (h * GripAt(model)), T0 = t0, T1 = Mathf.Max(t1, t0 + 0.05f), T2 = Mathf.Max(t2, t1 + 0.05f), OnContact = onContact });
        }
    }
}
