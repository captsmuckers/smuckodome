using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>--mesh-check (tools): every 5 seconds the log names each new mesh in the scene that has a corner whose normal is no direction (zero, or
    /// not a number). The light on such a face has no result, and the bloom makes a white flash of it (2026-12-23, thin plates in Junkyard Hill).
    /// Meshes that can't be read any more are only counted.</summary>
    public static class MeshCheck
    {
        static readonly HashSet<Mesh> _seen = new HashSet<Mesh>();
        static readonly List<Vector3> _n = new List<Vector3>();
        static float _next;
        static int _shut;

        public static void Frame()
        {
            if (Time.realtimeSinceStartup < _next)
                return;
            _next = Time.realtimeSinceStartup + 5f;
            int now = 0;
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var m = f.sharedMesh;
                if (m == null || !_seen.Add(m))
                    continue;
                now++;
                if (!m.isReadable)
                {
                    _shut++;
                    continue;
                }
                m.GetNormals(_n);
                int bad = Bad(_n);
                if (bad > 0)
                    Debug.LogWarning("mesh-check: " + Path(f.transform) + ", mesh " + m.name + ": " + bad + " of " + _n.Count + " corners have no normal");
            }
            if (now > 0)
                Debug.Log("mesh-check: " + _seen.Count + " meshes seen, " + _shut + " of them can't be read");
        }

        /// <summary>How many of them are no direction.</summary>
        public static int Bad(List<Vector3> normals)
        {
            int bad = 0;
            foreach (var n in normals)
                if (!(n.sqrMagnitude > 0.25f))   // (written so that a NaN counts as well)
                    bad++;
            return bad;
        }

        static string Path(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                s = p.name + "/" + s;
            return s;
        }
    }
}
