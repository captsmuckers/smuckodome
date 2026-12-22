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
            if (_myGlass != null)
            {
                if (_propL == _myGlass) _propL = null;
                _myGlass.transform.SetParent(transform.parent, true);
                _myGlass.transform.SetPositionAndRotation(_myGlassAt, _myRot);
            }
            if (_myRag != null)
            {
                if (_propR == _myRag) _propR = null;
                _myRag.transform.SetParent(transform.parent, true);
                _myRag.transform.SetPositionAndRotation(_myRagAt, _myRot);
                SetRagShape(_myRag.transform, false);
            }
        }

        void Polish()
        {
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
