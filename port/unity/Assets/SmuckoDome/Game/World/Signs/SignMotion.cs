using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World.Signs
{
    /// <summary>
    /// The signs stand still (the owner's medical safety rule, 2026-12-23: nothing visible blinks). It used to light tubes in
    /// turn, make a bad tube stutter, chase bulbs and run video walls; now each part is given its one look when it's added:
    /// every tube and bulb steadily lit (of a figure drawn in two places, '1' lit and '2' dark, so it reads as one drawing),
    /// a video wall one picture. It still owns the video walls' materials.
    /// </summary>
    public sealed class SignMotion : MonoBehaviour
    {
        readonly List<Material> _screens = new List<Material>();

        public static SignMotion On(Transform root) => root.TryGetComponent<SignMotion>(out var m) ? m : root.gameObject.AddComponent<SignMotion>();

        /// <summary>act 2: the second of two places a figure is drawn in, dark; every other one is lit.</summary>
        public void Add(Renderer r, Material on, Material off, char act, float phase) => r.sharedMaterial = act == '2' ? off : on;

        /// <summary>A flipbook picture (frames in a square sheet, `across` a side): its first frame.</summary>
        public void AddScreen(Material m, int across, float fps, float phase)
        {
            m.SetTextureOffset("_BaseMap", new Vector2(0f, 1f - 1f / across));
            _screens.Add(m);
        }

        void OnDestroy()
        {
            foreach (var m in _screens)
                if (m != null)
                    Destroy(m);
        }
    }
}
