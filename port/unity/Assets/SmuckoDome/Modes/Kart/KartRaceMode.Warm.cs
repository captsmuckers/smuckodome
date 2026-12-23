using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The whole track drawn once before the green (port-only): the graphics driver prepares a material the first time it's drawn. While
    /// everyone waits, a second camera goes round the lap and through the shortcuts, one place a frame, into a small texture nobody sees, with
    /// the game camera's formats and settings. Measured on the PC with an empty driver cache it helps a little at most: the Boardwalk's
    /// 35-193 ms freezes came from what it can't see from the grid (BeachView.Sea.cs: the sun at zero; BeachView.Fun.cs: the mirrors' karts).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>Metres between two looks, and the eye over the road.</summary>
        public const float WarmStep = 25f, WarmEye = 2.2f;

        List<(System.Numerics.Vector3 At, System.Numerics.Vector3 To)>? _warmWay;
        int _warmAt;
        UnityEngine.Camera? _warmCam;
        RenderTexture? _warmTex;

        /// <summary>Where the camera stands and what it looks at: along every stretch of the lap, then the shortcuts.</summary>
        public static List<(System.Numerics.Vector3 At, System.Numerics.Vector3 To)> WarmWay(KartTrack t)
        {
            var way = new List<(System.Numerics.Vector3, System.Numerics.Vector3)>();
            void Along(Vec2 a, Vec2 b)
            {
                float len = Vec2.Distance(a, b);
                if (len < 0.01f)
                    return;
                int n = Mathf.Max(1, Mathf.CeilToInt(len / WarmStep));
                var on = (b - a) / len * 6f;
                for (int i = 0; i < n; i++)
                {
                    var p = Vec2.Lerp(a, b, i / (float)n);
                    way.Add((t.S3(p, WarmEye), t.S3(p + on, WarmEye - 0.4)));
                }
            }
            for (int i = 0; i < t.Wp.Count; i++)
                Along(t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]);
            foreach (var sc in t.Shortcuts)
                for (int i = 0; i + 1 < sc.Pts.Count; i++)
                    Along(sc.Pts[i], sc.Pts[i + 1]);
            return way;
        }

        /// <summary>Every drawn frame. Over once the lights are green, wherever it got to (somebody joining a race gets none).</summary>
        void WarmFrame()
        {
            if (T == null || !TrackView.Draws || _warmAt < 0 || View is { Ready: false })
                return;
            if (HazClockRuns || _warmWay != null && _warmAt >= _warmWay.Count)
            {
                WarmCleanup();
                return;
            }
            if (UnityEngine.Camera.main is not { } main)
                return;
            _warmWay ??= WarmWay(T);
            if (_warmCam == null)
                (_warmCam, _warmTex) = WarmCamera.Make(transform, main);
            var (at, to) = _warmWay[_warmAt++];
            var p = at.ToUnity();
            _warmCam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(to.ToUnity() - p));
        }

        void WarmCleanup()
        {
            _warmAt = -1;
            _warmWay = null;
            if (_warmCam != null)
            {
                _warmCam.targetTexture = null;
                Destroy(_warmCam.gameObject);
            }
            _warmCam = null;
            if (_warmTex != null)
            {
                _warmTex.Release();
                Destroy(_warmTex);
            }
            _warmTex = null;
        }
    }
}
