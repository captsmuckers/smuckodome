using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Her own glass and rag on the counter, and what she does with them while nobody orders: whole captured performances (she takes
    /// them up from where they stand, polishes, and puts them back there).
    /// </summary>
    public sealed partial class Lilith
    {
        GameObject? _myGlass, _myRag;
        Vector3 _myGlassAt, _myRagAt;
        Quaternion _myRot = Quaternion.identity;
        const string MyGlass = "bar/whisky", MyRag = "bar/rag";

        /// <summary>The two things where the performer picks them up, in front of the wipe point (made the first time she's there).</summary>
        bool Laid()
        {
            if (_myGlass != null && _myRag != null)
                return true;
            if (!_pts.TryGetValue("wipe", out var at) || !_sampled.TryGetValue("polish", out var raw) || transform.parent == null || _propR != null || _propL != null)
                return false;
            Vector3 Spot(Vector3 p, string model)
            {
                var w = at.TransformPoint(p);
                return new Vector3(w.x, at.position.y + Top + PropHeight(model) * GripAt(model), w.z);
            }
            _myRot = Quaternion.LookRotation(Flat(at.forward).normalized, Vector3.up);
            _myGlassAt = Spot(raw.l[0], MyGlass);
            _myRagAt = Spot(raw.r[0], MyRag);
            Prop(MyGlass, true);
            Prop(MyRag, false);
            (_myGlass, _myRag) = (_propL, _propR);
            _propL = _propR = null;
            if (_myRag != null)
                _ragSpot = _myRagAt - Vector3.up * (PropHeight(MyRag) * GripAt(MyRag));
            PutBack();
            return _myGlass != null && _myRag != null;
        }

        /// <summary>Her glass and rag on their spots (a chore cut short by an order: they can't go with her).</summary>
        void PutBack()
        {
            PutDownNow();
            if (_myGlass != null)
            {
                bool held = _propL == _myGlass && Reach(_handL, _myGlassAt);
                if (_propL == _myGlass) _propL = null;
                _myGlass.transform.SetParent(transform.parent, true);
                if (held)
                    _downL = new Down(_myGlass.transform, _handL!, _myGlassAt, _t);
                else
                    _myGlass.transform.SetPositionAndRotation(_myGlassAt, _myRot);
            }
            if (_myRag != null)
            {
                bool held = _propR == _myRag && Reach(_hand, _myRagAt);
                if (_propR == _myRag) _propR = null;
                _myRag.transform.SetParent(transform.parent, true);
                if (held)
                    _downR = new Down(_myRag.transform, _hand!, _myRagAt, _t);
                else
                {
                    _myRag.transform.SetPositionAndRotation(_myRagAt, _myRot);
                    SetRagShape(_myRag.transform, false);
                }
            }
        }

        static bool Reach(Transform? hand, Vector3 spot) => hand != null && Vector3.Distance(hand.position, spot) < 0.75f;

        /// <summary>A thing going from her hand to its spot: from where, held how, since when.</summary>
        sealed class Down
        {
            public readonly Transform T;
            public readonly Vector3 From, To, Grip;
            public readonly Quaternion Rot;
            public readonly float At;
            public Down(Transform t, Transform hand, Vector3 to, float at) => (T, From, Rot, Grip, To, At) = (t, t.position, t.rotation, hand.position - t.position, to, at);
        }
        Down? _downL, _downR;
        const float DownIn = 0.36f, DownGo = 0.3f;

        /// <summary>An order in the middle of it: she sets the glass and the rag down, quickly, with her hands on them, and lets go (they used to be on the
        /// counter from one picture to the next). Every drawn frame, after her arms.</summary>
        void SetDown()
        {
            foreach (bool left in new[] { true, false })
            {
                if ((left ? _downL : _downR) is not { } d)
                    continue;
                float u = (_t - d.At) / DownIn, k = Smooth(Mathf.Clamp01(u)), go = 1f - Smooth(Mathf.Clamp01((_t - d.At - DownIn) / DownGo));
                if (d.T == null || go <= 0f)
                {
                    if (left) _downL = null; else _downR = null;
                    continue;
                }
                d.T.SetPositionAndRotation(Vector3.Lerp(d.From, d.To, k), Quaternion.Slerp(d.Rot, _myRot, k));
                if (!left && u >= 0.8f)
                    SetRagShape(d.T, false);
                var (arm, fore, hand) = left ? (_armL, _foreL, _handL) : (_armR, _foreR, _hand);
                if (arm != null && fore != null && hand != null)
                    ArmIK(arm, fore, hand, d.T.position + d.Grip, fore.position, go);
            }
        }

        /// <summary>What's on its way down is there.</summary>
        void PutDownNow()
        {
            foreach (var d in new[] { _downL, _downR })
                if (d != null && d.T != null)
                    d.T.SetPositionAndRotation(d.To, _myRot);
            if (_downR != null && _downR.T != null)
                SetRagShape(_downR.T, false);
            _downL = _downR = null;
        }

        void Polish()
        {
            PutDownNow();
            if (!_pts.TryGetValue("home", out var home) || !_pts.TryGetValue("wipe", out var wipe) || !Laid())
                return;
            bool first = _rng.Next(2) == 0;
            if (ForcedChores.Count > 0)
                first = ForcedChores.Dequeue() != 3;
            GoTo(wipe);
            _steps.Add(new WorkStep
            {
                Kind = "take", Arg = first ? "polish" : "polish2", Pos = wipe.position + Vector3.up * Top,
                Before = () => _waiting = (_myRag, MyRag, _myGlass, MyGlass),
            });
            GoTo(home);
        }
    }
}
