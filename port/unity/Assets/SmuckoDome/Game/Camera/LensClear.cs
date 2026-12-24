using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;

namespace SmuckoDome.Game.Camera
{
    /// <summary>
    /// A person the lens is about to go through isn't drawn (2026-12-23). With a wall behind you the camera's arm shrinks to nothing and the picture is the inside of a
    /// head, or of the winner's crown: gold and white over all of it within a few frames, which is a flash. The body comes back when the lens is clear of it again.
    /// Looks only, on this machine only. Sits on the body; lets go by itself when nobody asks any more (another camera took over).
    /// </summary>
    public sealed class LensClear : MonoBehaviour
    {
        /// <summary>Gone when the lens is nearer to the body's middle line than this, back when it's farther than <see cref="Back"/> (m): not to and fro at the edge.</summary>
        public const float Near = 0.7f, Back = 0.95f;
        readonly List<Renderer> _off = new List<Renderer>();
        int _asked;
        float _next;
        public bool Hidden { get; private set; }

        /// <summary>The lens' distance from the line through a body, knees to the top of a hat.</summary>
        public static float Gap(Vector3 body, Vector3 lens)
        {
            Vector3 lo = body + Vector3.down * 0.5f, up = Vector3.up * 1.6f;
            float k = Mathf.Clamp01(Vector3.Dot(lens - lo, up) / up.sqrMagnitude);
            return Vector3.Distance(lens, lo + up * k);
        }

        public static void Check(PlayerBody b, Vector3 lens) => Check(b.gameObject, b.DrawnPosition.ToUnity(), lens);

        public static void Check(GameObject b, Vector3 at, Vector3 lens)
        {
            float gap = Gap(at, lens);
            var c = b.GetComponent<LensClear>();
            if (c == null)
            {
                if (gap >= Near)
                    return;
                c = b.AddComponent<LensClear>();
            }
            c._asked = Time.frameCount;
            c.Set(c.Hidden ? gap < Back : gap < Near);
        }

        void Set(bool hide)
        {
            if (hide && (!Hidden || Time.unscaledTime >= _next))
            {
                // (looked through again now and then: a hat, a thing in the hand may have come)
                _next = Time.unscaledTime + 0.25f;
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (!r.forceRenderingOff)
                    {
                        r.forceRenderingOff = true;
                        _off.Add(r);
                    }
            }
            else if (!hide && Hidden)
            {
                foreach (var r in _off)
                    if (r != null)
                        r.forceRenderingOff = false;
                _off.Clear();
            }
            Hidden = hide;
        }

        void Update()
        {
            if (Hidden && Time.frameCount - _asked > 2)
                Set(false);
        }

        void OnDisable() => Set(false);
    }
}
