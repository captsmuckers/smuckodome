using System.Collections.Generic;
using SmuckoDome.Game.Feel;
using UnityEngine;

namespace SmuckoDome.Game.World.Signs
{
    /// <summary>
    /// What moves on the signs (one of these per track, drawing peers only): tubes lit in turn, a bad tube's stutter, bulbs that
    /// chase, video walls. Tubes swap between two shared materials and a video wall moves its picture's offset, so nothing is
    /// made per frame. Twenty steps a second are plenty.
    /// Reduce flashing: they stand still. Every tube and bulb is steadily lit (of a figure drawn in two places, '1' lit and '2' dark,
    /// so it reads as one drawing), a video wall shows one picture.
    /// </summary>
    public sealed class SignMotion : MonoBehaviour
    {
        sealed class Tube { public Renderer R = null!; public Material On = null!, Off = null!; public char Act; public float Phase, Next; public bool Lit = true; }
        sealed class Screen { public Material M = null!; public int Frames, Across; public float Fps, Phase; public int Now = -1; }

        readonly List<Tube> _tubes = new List<Tube>();
        readonly List<Screen> _screens = new List<Screen>();
        readonly System.Random _rnd = new System.Random(4711);
        float _step;

        public static SignMotion On(Transform root) => root.TryGetComponent<SignMotion>(out var m) ? m : root.gameObject.AddComponent<SignMotion>();

        /// <summary>act 1 / 2: lit in turn (3 and up: one step of a chase of three); f: flickers.</summary>
        public void Add(Renderer r, Material on, Material off, char act, float phase) => _tubes.Add(new Tube { R = r, On = on, Off = off, Act = act, Phase = phase });

        /// <summary>A flipbook picture: frames in a square sheet, `across` a side.</summary>
        public void AddScreen(Material m, int across, float fps, float phase) => _screens.Add(new Screen { M = m, Across = across, Frames = across * across, Fps = fps, Phase = phase });

        /// <summary>Is a tube lit at t? The calm look doesn't ask the time.</summary>
        bool IsLit(Tube u, float t, bool calm)
        {
            if (calm)
                return u.Act != '2';
            if (u.Act == 'f')
            {
                // (mostly lit, now and then a burst of stutters)
                if (t < u.Next)
                    return u.Lit;
                bool lit = !u.Lit;
                u.Next = t + (lit ? (_rnd.NextDouble() < 0.6 ? 0.05f + 0.12f * (float)_rnd.NextDouble() : 1.5f + 5f * (float)_rnd.NextDouble()) : 0.05f + 0.1f * (float)_rnd.NextDouble());
                return lit;
            }
            return u.Act >= '3' ? Mathf.FloorToInt(t * 7f + u.Phase) % 3 == u.Act - '3' : Mathf.FloorToInt(t * 1.8f + u.Phase) % 2 == u.Act - '1';
        }

        void Update()
        {
            float t = Time.time;
            if (t < _step)
                return;
            _step = t + 0.05f;
            bool calm = Flashing.Reduced;
            foreach (var u in _tubes)
            {
                if (u.R == null)
                    continue;
                bool lit = IsLit(u, t, calm);
                if (lit == u.Lit)
                    continue;
                u.Lit = lit;
                u.R.sharedMaterial = lit ? u.On : u.Off;
            }
            foreach (var s in _screens)
            {
                int f = calm ? 0 : Mathf.FloorToInt((t + s.Phase) * s.Fps) % s.Frames;
                if (f == s.Now || s.M == null)
                    continue;
                s.Now = f;
                float k = 1f / s.Across;
                s.M.SetTextureOffset("_BaseMap", new Vector2(f % s.Across * k, 1f - (f / s.Across + 1) * k));
            }
        }

        void OnDestroy()
        {
            foreach (var s in _screens)
                if (s.M != null)
                    Destroy(s.M);
        }
    }
}
