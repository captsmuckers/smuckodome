using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// Kart pictures and clips at moments of the race clock (a dev tool, tools/kart_film.sh): <c>--host --mode=kart
    /// --track=ID --kart-film=SCRIPT</c>. The host's kart races on CPU autopilot against seven more; the game is stepped by
    /// hand, two ticks a frame, however long a frame takes to draw, so a machine without a GPU makes the same smooth
    /// clip as a fast one, and between pictures nothing is drawn. SCRIPT, a line each, in order of time (Godot metres):
    /// <code>
    /// shot PATH.png T x,y,z,tx,ty,tz [fov]    the picture from there at race time T (several may share a T)
    /// shot PATH.png T chase                   the game's own chase camera
    /// clip DIR T0 T1                          a chase-camera picture for every 1/30 s: DIR/00000.jpg ...
    /// hud on|off                              the screen's text from here on (off at first)
    /// </code>
    /// </summary>
    public sealed class KartFilm : MonoBehaviour
    {
        public static bool On => Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-film=", StringComparison.Ordinal));

        sealed class Item { public string Path = ""; public double T, T1 = -1.0; public (Vec3 At, Vec3 To, float Fov)? Pin; public bool? Hud; }

        GameSession _s = null!;
        CameraRig _rig = null!;
        readonly List<Item> _items = new List<Item>();
        int _i, _frame;
        Item? _pinned;
        bool _hud, _busy;

        public static void Attach(GameObject go, GameSession s)
        {
            var f = go.AddComponent<KartFilm>();
            f._s = s;
            KartRaceMode.LabOverride = "kart";
            string path = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-film=", StringComparison.Ordinal))!.Substring(12);
            double D(string x) => double.Parse(x, CultureInfo.InvariantCulture);
            foreach (var raw in File.ReadAllLines(path))
            {
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2 || p[0].StartsWith("#", StringComparison.Ordinal))
                    continue;
                if (p[0] == "hud")
                    f._items.Add(new Item { Hud = p[1] == "on" });
                else if (p[0] == "clip")
                    f._items.Add(new Item { Path = p[1], T = D(p[2]), T1 = D(p[3]) });
                else if (p[3] == "chase")
                    f._items.Add(new Item { Path = p[1], T = D(p[2]) });
                else
                {
                    var c = Array.ConvertAll(p[3].Split(','), x => (float)D(x));
                    f._items.Add(new Item { Path = p[1], T = D(p[2]), Pin = (new Vec3(c[0], c[1], c[2]), new Vec3(c[3], c[4], c[5]), p.Length > 4 ? (float)D(p[4]) : 62f) });
                }
            }
            Time.captureDeltaTime = 1f / 30f;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (_pinned?.Pin is not { } p || _rig == null || cam != _rig.Cam)
                return;
            cam.transform.SetPositionAndRotation(p.At.ToUnity(), Quaternion.LookRotation((p.To - p.At).ToUnity(), Vector3.up));
            cam.fieldOfView = p.Fov;
        }

        void Hud()
        {
            foreach (var d in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                if (d.rootVisualElement != null)
                    d.rootVisualElement.style.display = _hud ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
        }

        void Update()
        {
            if (_busy)
                return;
            _rig = (CameraRig)_s.RigImpl!;
            var m = _s.Mode as KartRaceMode;
            while (_i < _items.Count && _items[_i].Hud is bool h)
            {
                _hud = h;
                _i++;
            }
            Hud();
            if (_i >= _items.Count)
            {
                Debug.Log("KartFilm: done");
                Application.Quit(0);
                _busy = true;
                return;
            }
            var it = _items[_i];
            double now = m != null ? m.HazClock : 0.0;
            bool racing = m != null && m.HazClockRuns;
            // up to 1.2 s before the next picture: run on undrawn, a second of game a frame; then at the pace of a film
            double left = it.T - now;
            bool rush = !racing || left > 1.7;
            // (not Cam.enabled: Camera.main is how the track's look finds the camera)
            _rig.Cam.cullingMask = !rush && (left < 0.12 || it.T1 >= 0.0 && left < 0.5) ? ~0 : 0;
            Time.captureDeltaTime = 1f / 30f;
            if (left > 0.001 || !racing)
            {
                for (int k = 0; k < (rush && racing ? 30 : 2); k++)
                    _s.Tick();
                return;
            }
            _busy = true;
            StartCoroutine(Take(it));
        }

        IEnumerator Take(Item it)
        {
            _pinned = it;
            _rig.Cam.cullingMask = ~0;
            if (it.T1 < 0.0)
            {
                // (the picture's own camera needs a frame or two: exposure, shadows; the clock stands still)
                Time.captureDeltaTime = 0.25f;
                yield return null;
                yield return null;
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            bool clip = it.T1 >= 0.0;
            string path = clip ? Path.Combine(it.Path, _frame.ToString("D5", CultureInfo.InvariantCulture) + ".jpg") : it.Path;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, clip ? ImageConversion.EncodeToJPG(tex, 93) : ImageConversion.EncodeToPNG(tex));
            Destroy(tex);
            _frame = clip ? _frame + 1 : 0;
            _pinned = null;
            Time.captureDeltaTime = 1f / 30f;
            var m = _s.Mode as KartRaceMode;
            if (!clip)
            {
                Debug.Log("KartFilm: " + it.Path + " at " + (m != null ? m.HazClock.ToString("0.00", CultureInfo.InvariantCulture) : "-"));
                _i++;
            }
            else if (m == null || m.HazClock >= it.T1)
            {
                Debug.Log("KartFilm: " + it.Path + ", " + _frame + " frames");
                _frame = 0;
                _i++;
            }
            else
            {
                it.T = m.HazClock + 1.0 / 30.0 - 0.002;
                _s.Tick();
                _s.Tick();
            }
            _busy = false;
        }
    }
}
