using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A beer from the tap (2026-12-21, the owner: "can we have her actually pull the tap"): the mug held by its handle, tilted under the
    /// spout and stood up as it fills; her other hand closed on the tap's handle, which comes toward her with it and goes back when she
    /// lets it.
    /// </summary>
    public sealed partial class Lilith
    {
        sealed class Tap
        {
            public Transform Handle = null!, Spout = null!;
            public Vector3 Home;
            public Quaternion HomeQ;
            /// <summary>World: where it turns, where the beer comes out, the middle of the handle's grip.</summary>
            public Vector3 Pivot, Mouth, Grip;
        }
        Tap? _tap;
        /// <summary>When the mug is in her hand, under the bar (clip seconds).</summary>
        const float TapMug = 2.38f;
        const float TapReach = 2.55f, TapOn = 3.35f, TapOff = 6.25f, TapPull = 25f;

        /// <summary>The tap nearest to her right hand (null: none stands there).</summary>
        Tap? FindTap()
        {
            Tap? best = null;
            float near = 1.0f;
            var at = transform.position + transform.right * 0.27f + transform.forward * 0.58f;
            foreach (var f in transform.root.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.name.StartsWith("Spout_0", System.StringComparison.Ordinal))
                    continue;
                float d = Flat(f.GetComponent<Renderer>().bounds.center - at).magnitude;
                if (d >= near)
                    continue;
                Transform? h = null;
                foreach (var q in f.transform.parent.GetComponentsInChildren<MeshFilter>())
                    if (q.name == "Handle_" + f.name.Substring(6))
                        h = q.transform;
                if (h == null)
                    continue;
                near = d;
                var sb = f.GetComponent<Renderer>().bounds;
                var hb = h.GetComponent<Renderer>().bounds;
                best = new Tap { Handle = h, Spout = f.transform, Home = h.position, HomeQ = h.rotation };
                best.Pivot = new Vector3(hb.center.x, hb.min.y, hb.center.z);
                best.Grip = best.Pivot + Vector3.up * (hb.size.y * 0.36f);
                best.Mouth = new Vector3(sb.center.x, sb.min.y, sb.center.z) - transform.forward * (sb.extents.z * 0.55f);
            }
            return best;
        }

        void PullTap(TakeRun k, float t)
        {
            _tap ??= FindTap();
            if (_tap == null)
            {
                FillTo(Mathf.Clamp01((t - 3.5f) / 2.9f));
                return;
            }
            float open = Ease5((t - TapOn) / 0.4f) * (1f - Ease5((t - TapOff) / 0.35f)), pace = k.S.Pace;
            float run = (t - TapOn - 0.2f) / pace, stop = (t - TapOff - 0.12f) / pace;
            float level = Mathf.Clamp01((t - TapOn - 0.35f) / (TapOff - TapOn - 0.25f));
            FillTo(level);
            // the handle, and her right hand on it
            var turn = Quaternion.AngleAxis(TapPull * open, -transform.right);
            _tap.Handle.SetPositionAndRotation(_tap.Pivot + turn * (_tap.Home - _tap.Pivot), turn * _tap.HomeQ);
            float on = Ease5((t - TapReach) / 0.65f) * (1f - Ease5((t - TapOff - 0.42f) / 0.5f));
            float close = Ease5((t - TapReach - 0.42f) / 0.28f) * (1f - Ease5((t - TapOff - 0.36f) / 0.22f));
            LayOn(false, TapHandle, _tap.Pivot + turn * (_tap.Grip - _tap.Pivot), turn * Standing, on, close);
            // the mug under the spout, leaning, stood up as it fills
            if (_propL == null)
                return;
            var g = _propL.transform;
            float under = Ease5((t - 2.5f) / 0.85f) * (1f - Ease5((t - TapOff - 0.35f) / 0.7f));
            if (under > 0f)
            {
                float h = PropHeight(k.GlassModel), grip = GripAt(k.GlassModel);
                float lean = 38f * under * (1f - Ease5((level - 0.35f) / 0.5f));
                // (its left side down: the beer runs down the wall by her hand)
                var rot = Quaternion.AngleAxis(lean, transform.forward) * Standing;
                var up = rot * Vector3.up;
                var want = _tap.Mouth - Vector3.up * 0.03f - up * (h * (1f - grip)) - rot * Vector3.right * (0.02f * (lean / 38f));
                var p = PoseFor(true, k.GlassModel);
                if (p != null && _handL != null)
                {
                    Wrist(true, Quaternion.Slerp(_handL.rotation, rot * Quaternion.Inverse(p.Rot), under));
                    LeanFor(true, (want - _handL.TransformPoint(p.Pos)) * under);
                    Shift(true, (want - _handL.TransformPoint(p.Pos)) * under);
                    g.SetPositionAndRotation(_handL.TransformPoint(p.Pos), _handL.rotation * p.Rot);
                }
            }
            if (run > 0f)
                Flow(_tap.Mouth, Vector3.zero, 0.0055f, _propL, run, stop);
        }

        /// <summary>The beer's own foam on top, thicker as it fills.</summary>
        void Head(float level)
        {
            foreach (var l in _liquid)
                if (l.T != null && l.T.parent != null && l.T.parent.Find("foam") is Transform f)
                    DrinkFill.Foam(l.T, f, l.Scale.y, level);
        }

        void LetTapGo()
        {
            if (_tap != null && _tap.Handle != null)
                _tap.Handle.SetPositionAndRotation(_tap.Home, _tap.HomeQ);
            _tap = null;
        }
    }
}
