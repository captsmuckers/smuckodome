using System.Collections.Generic;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Real art models, optional (scripts/models.gd place / fit_scale). A model is a prefab at
    /// <c>Assets/ThirdParty/Resources/Models/&lt;name&gt;.prefab</c> (name like "casino/slot_machine"; see
    /// Assets/ThirdParty/README.md). Assets/ThirdParty is git-ignored (licensed / paid packs never enter the public repo),
    /// so every caller must work without it: <see cref="Load"/> returns null and the caller keeps its box
    /// (<see cref="Build.BoxOrModel"/>) or draws nothing (<see cref="Build.Model"/>). Visual only: nothing loads where
    /// nothing draws, so colliders and gameplay never depend on a pack.
    /// </summary>
    public static class Models
    {
        public const string ResourceDir = "Models/";
        static readonly Dictionary<string, GameObject?> _cache = new Dictionary<string, GameObject?>();
        static readonly Dictionary<string, Bounds> _bounds = new Dictionary<string, Bounds>();

        /// <summary>The prefab for name, or null (no pack installed, or nothing draws). Misses are cached too.</summary>
        /// <summary>After each Place (name, the holder): a room can tune a pack's look for its lighting (LILITH'S bar dims
        /// the bar kit's glow, CasinoRoom.BarMood). Per instance; the pack's assets are never changed.</summary>
        public static System.Action<string, GameObject>? Placed;

        public static GameObject? Load(string name)
        {
            if (!Build.Draws || string.IsNullOrEmpty(name))
                return null;
            if (!_cache.TryGetValue(name, out var p))
            {
                _cache[name] = p = Resources.Load<GameObject>(ResourceDir + name);
                Flames(p);
            }
            return p;
        }

        /// <summary>The packs' candle flames: their shaders' own speed is kept, and with Reduce flashing they burn slowly (<see cref="FlameSpeeds"/>).</summary>
        static void Flames(GameObject? p)
        {
            if (p == null)
                return;
            foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null)
                        continue;
                    string prop = m.HasProperty("_FlickerSpeed") ? "_FlickerSpeed" : m.HasProperty("_FlickerSeed") && m.HasProperty("_Speed") ? "_Speed" : "";
                    if (prop != "" && !_flames.Exists(f => f.M == m))
                        _flames.Add((m, prop, m.GetFloat(prop), prop == "_Speed" ? 0.6f : 1f));
                }
            FlameSpeeds();
        }

        /// <summary>(material, its speed's name, the pack's speed, the calm one at most)</summary>
        static readonly List<(Material M, string Prop, float Own, float Calm)> _flames = new List<(Material, string, float, float)>();

        static Models() => UI.UserSettings.Changed += FlameSpeeds;

        static void FlameSpeeds()
        {
            foreach (var (m, prop, own, calm) in _flames)
                if (m != null)
                    m.SetFloat(prop, Feel.Flashing.Reduced ? Mathf.Min(own, calm) : own);
        }

        /// <summary>models.gd fit_scale: the scale that fits bounds size b into fit (axes &lt;= 0 are free); uniform (the
        /// smallest ratio) unless stretch, where free axes follow the smallest given ratio.</summary>
        public static Vector3 FitScale(Vector3 b, Vector3 fit, bool stretch)
        {
            if (fit == Vector3.zero || b.x <= 0.0001f)
                return Vector3.one;
            float rx = fit.x > 0 ? fit.x / b.x : float.PositiveInfinity;
            float ry = fit.y > 0 && b.y > 0.0001f ? fit.y / b.y : float.PositiveInfinity;
            float rz = fit.z > 0 && b.z > 0.0001f ? fit.z / b.z : float.PositiveInfinity;
            float m = Mathf.Min(rx, Mathf.Min(ry, rz));
            if (float.IsInfinity(m))
                return Vector3.one;
            return stretch ? new Vector3(float.IsInfinity(rx) ? m : rx, float.IsInfinity(ry) ? m : ry, float.IsInfinity(rz) ? m : rz) : Vector3.one * m;
        }

        /// <summary>models.gd place: the model under a holder at pos (Godot space, bottom-centre), turned yawDeg, scaled to
        /// fit (Godot axes; zero = native size). Null when the model isn't installed.</summary>
        public static GameObject? Place(Transform parent, string name, Vec3 pos, Vec3 fit = default, double yawDeg = 0.0, bool stretch = false)
            => Place(parent, name, pos.ToUnity(), Build.EulerDeg(new Vec3(0, (float)yawDeg, 0)), new Vector3(fit.X, fit.Y, fit.Z), stretch);

        /// <summary>Place in Unity space: bottom-centre at local position bottom, local rotation rot.</summary>
        public static GameObject? Place(Transform parent, string name, Vector3 bottom, Quaternion rot, Vector3 fit, bool stretch)
        {
            var prefab = Load(name);
            if (prefab == null)
                return null;
            var holder = new GameObject(name.Substring(name.LastIndexOf('/') + 1));
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = bottom;
            holder.transform.localRotation = rot;
            var n = Object.Instantiate(prefab);
            if (!_bounds.TryGetValue(name, out var b))
                _bounds[name] = b = LocalBounds(n);
            var s = FitScale(b.size, fit, stretch);
            n.transform.SetParent(holder.transform, false);
            n.transform.localRotation = Quaternion.identity;
            n.transform.localScale = Vector3.Scale(n.transform.localScale, s);
            n.transform.localPosition = -new Vector3(b.center.x * s.x, b.min.y * s.y, b.center.z * s.z);
            Placed?.Invoke(name, holder);
            return holder;
        }

        /// <summary>models.gd size_of: the model's own size (its renderers' bounds, unscaled), or zero when not installed.</summary>
        public static Vector3 SizeOf(string name)
        {
            var prefab = Load(name);
            if (prefab == null)
                return Vector3.zero;
            if (!_bounds.TryGetValue(name, out var b))
            {
                var n = Object.Instantiate(prefab);
                _bounds[name] = b = LocalBounds(n);
                n.SetActive(false);
                Object.Destroy(n);
            }
            return b.size;
        }

        /// <summary>Of the installed models in names, the one whose shape is closest to a box of size (Godot axes: width X,
        /// height Y, depth Z; turning a model a quarter turn is not tried), so stretching it in distorts it least. key picks
        /// among near-equal fits (the same on every peer: a position, never a random draw). Null when none is installed.</summary>
        public static string? BestFit(IReadOnlyList<string> names, Vec3 size, double key = 0.0)
        {
            var fits = new List<(double Cost, string Name)>();
            foreach (var n in names)
            {
                var b = SizeOf(n);
                if (b == Vector3.zero)
                    continue;
                double c = System.Math.Abs(System.Math.Log((size.Y / System.Math.Max(size.X, 0.01)) / (b.y / System.Math.Max(b.x, 0.01))))
                    + 0.5 * System.Math.Abs(System.Math.Log((size.Z / System.Math.Max(size.X, 0.01)) / (b.z / System.Math.Max(b.x, 0.01))));
                fits.Add((c, n));
            }
            if (fits.Count == 0)
                return null;
            fits.Sort((a, b) => a.Cost.CompareTo(b.Cost));
            int near = 1;
            while (near < fits.Count && fits[near].Cost < fits[0].Cost + 0.25)
                near++;
            int k = (int)(System.Math.Abs(System.Math.Floor(key * 7.31)) % near);
            return fits[k].Name;
        }

        /// <summary>The renderers' bounds of a fresh instance (at the origin, unrotated, its own scale).</summary>
        static Bounds LocalBounds(GameObject n)
        {
            n.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rs = n.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0)
                return new Bounds(Vector3.zero, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                b.Encapsulate(rs[i].bounds);
            var ls = n.transform.localScale;   // (bounds are with the prefab's own scale; FitScale multiplies onto it)
            return new Bounds(new Vector3(b.center.x / ls.x, b.center.y / ls.y, b.center.z / ls.z), new Vector3(b.size.x / ls.x, b.size.y / ls.y, b.size.z / ls.z));
        }
    }
}
