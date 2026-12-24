using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Game.Input;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// The player's settings (Godot: user://settings.cfg; here PlayerPrefs, as the audio volumes and the player name
    /// already are): scripts/video.gd [video] (window, size, VSync, the frame cap, 3D resolution, anti-aliasing, quality,
    /// shadows, screen effects), settings.gd's camera prefs [controls] (mouse sensitivity, controller look speed, invert),
    /// Tower Wars' grid hotkeys, and the controls' bindings (Input.Bindings' store). Settings &gt; Video / Controls write
    /// here and apply at once; the game applies the saved ones at start. Only what the player chose is applied (an
    /// untouched setting leaves the project's own value: the window, the quality level). Tests use the in-memory store.
    /// </summary>
    public static class UserSettings
    {
        /// <summary>video.gd:7-8 DEFAULTS ("mode" "" = the build's own window).</summary>
        public static readonly Dictionary<string, string> VideoDefaults = new Dictionary<string, string>
        {
            ["mode"] = "", ["resolution"] = "1920x1080", ["vsync"] = "1", ["max_fps"] = "0", ["scale"] = "1", ["msaa"] = "2",
            ["shadows"] = "1", ["quality"] = "medium", ["screen_fx"] = "full", ["reduce_flashing"] = "0",
        };
        public static readonly (string V, string Name)[] Modes = { ("windowed", "Windowed"), ("borderless", "Borderless fullscreen"), ("fullscreen", "Fullscreen") };
        public static readonly string[] Resolutions = { "1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160" };
        public static readonly (string V, string Name)[] Fps = { ("0", "Unlimited"), ("30", "30"), ("60", "60"), ("120", "120"), ("144", "144"), ("165", "165"), ("240", "240") };
        public static readonly (string V, string Name)[] Scales = { ("0.5", "50% (fastest)"), ("0.67", "67%"), ("0.75", "75%"), ("0.85", "85%"), ("1", "100% (sharpest)") };
        public static readonly (string V, string Name)[] Quality = { ("low", "Low (fastest)"), ("medium", "Medium"), ("high", "High (prettiest)") };
        public static readonly (string V, string Name)[] Msaa = { ("0", "Off"), ("1", "2x"), ("2", "4x"), ("3", "8x") };
        /// <summary>video.gd:17-19 SCREEN_FX: Full (already capped), Reduced (tint + vignette only), Off.</summary>
        public static readonly (string V, string Name)[] ScreenFxs = { ("full", "Full"), ("reduced", "Reduced"), ("off", "Off") };
        public static readonly (double V, string Name)[] MouseSens = { (0.12, "Low"), (0.18, "Lower"), (0.25, "Normal"), (0.35, "Higher"), (0.5, "High") };
        public static readonly (double V, string Name)[] PadSens = { (100.0, "Slow"), (130.0, "Slower"), (160.0, "Normal"), (210.0, "Faster"), (270.0, "Fast") };

        // ------------------------------------------------------------------ the store

        static readonly Dictionary<string, string> _mem = new Dictionary<string, string>();
        static bool _prefs;

        public static string? Get(string key) => _prefs ? (PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null) : (_mem.TryGetValue(key, out var v) ? v : null);

        public static void Set(string key, string? v)
        {
            if (_prefs)
            {
                if (v == null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key, v);
                PlayerPrefs.Save();
            }
            else if (v == null)
                _mem.Remove(key);
            else
                _mem[key] = v;
        }

        /// <summary>The game: everything in PlayerPrefs (the bindings too), read back now.</summary>
        public static void UsePlayerPrefs()
        {
            _prefs = true;
            Bindings.Load = Get;
            Bindings.Save = Set;
            Bindings.Reload();
            Changed?.Invoke();
        }

        /// <summary>Tests: a fresh in-memory store, every setting and binding on its default.</summary>
        public static void UseMemory()
        {
            _prefs = false;
            _mem.Clear();
            Bindings.UseMemory();
            Changed?.Invoke();
        }

        /// <summary>A setting changed (the camera, the screen effects' readers).</summary>
        public static event Action? Changed;

        // ------------------------------------------------------------------ video (video.gd)

        public static string Video(string k) => Get("video." + k) ?? VideoDefaults[k];
        public static bool VideoChosen(string k) => Get("video." + k) != null;

        /// <summary>video.gd set_value: keep it and apply.</summary>
        public static void SetVideo(string k, string v)
        {
            Set("video." + k, v);
            ApplyVideo();
            Changed?.Invoke();
        }

        /// <summary>video.gd:22-28 screen_fx (--screen-fx=full|reduced|off on the command line wins: tests, shots).</summary>
        public static string ScreenFx
        {
            get
            {
                string v = Video("screen_fx");
                foreach (var a in Environment.GetCommandLineArgs())
                    if (a.StartsWith("--screen-fx=", StringComparison.Ordinal))
                        v = a.Substring(12);
                return v is "full" or "reduced" or "off" ? v : "full";
            }
        }

        /// <summary>Screen effects as a scale (Lunch Wars' feel: 1 full, 0.4 reduced, 0 off).</summary>
        public static double FxScale => ScreenFx switch { "off" => 0.0, "reduced" => 0.4, _ => 1.0 };

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        /// <summary>video.gd apply: the window (only once chosen), its size, VSync, the frame cap, and (in a player; never the
        /// editor's asset) the URP 3D resolution, anti-aliasing and shadows; the quality level (low / medium / high = the
        /// project's Low / Medium / High) once chosen.</summary>
        public static void ApplyVideo()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;
            if (VideoChosen("mode") || VideoChosen("resolution"))
            {
                string mode = Video("mode");
                var fm = mode switch { "borderless" => FullScreenMode.FullScreenWindow, "fullscreen" => FullScreenMode.ExclusiveFullScreen, _ => FullScreenMode.Windowed };
                var res = Video("resolution").Split('x');
                if (fm == FullScreenMode.Windowed && res.Length == 2)
                    Screen.SetResolution(int.Parse(res[0]), int.Parse(res[1]), fm);
                else
                    Screen.fullScreenMode = fm;
            }
            QualitySettings.vSyncCount = Video("vsync") == "1" ? 1 : 0;
            int fps = int.Parse(Video("max_fps"));
            Application.targetFrameRate = fps <= 0 ? -1 : fps;
            if (VideoChosen("quality"))
            {
                int want = Array.IndexOf(QualitySettings.names, Video("quality") switch { "low" => "Low", "high" => "High", _ => "Medium" });
                if (want >= 0)
                    QualitySettings.SetQualityLevel(want, true);
            }
            SmuckoDome.Game.World.ArtLook.ShadeSize();
            if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = F(Video("scale"));
                urp.msaaSampleCount = Video("msaa") switch { "1" => 2, "2" => 4, "3" => 8, _ => 1 };
                if (VideoChosen("shadows"))
                    urp.shadowDistance = Video("shadows") == "1" ? 50f : 0f;
            }
        }

        // ------------------------------------------------------------------ camera feel (settings.gd:272-276, 308-321)

        public static double Num(string key, double def) => Get(key) is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        public static double MouseSensNow => Num("controls.mouse_sens", 0.25);
        public static double PadSensNow => Num("controls.pad_sens", 160.0);
        public static bool InvertYNow => Get("controls.invert_y") == "1";

        public static void SetCamera(string key, string v)
        {
            Set("controls." + key, v);
            Changed?.Invoke();
        }

        /// <summary>The camera rig reads these (CameraRig's public Sens / PadSens / InvertY; set live on the running one).</summary>
        public static void ApplyCamera(SmuckoDome.Game.Camera.CameraRig? rig)
        {
            if (rig == null)
                return;
            rig.Sens = MouseSensNow;
            rig.PadSens = PadSensNow;
            rig.InvertY = InvertYNow;
        }

        /// <summary>controls.gd:45-55 ltw_grid: Tower Wars' Warcraft 3 grid hotkeys (QWER / ASDF / ZXCV).</summary>
        /// <summary>menu.gd:228 / hud.gd:492-495 [net] look: the look last picked (the mirror; "" = from the name).
        /// An unknown look reads as "".</summary>
        public static string Look
        {
            get
            {
                string l = Get("net.look") ?? "";
                return SmuckoDome.Core.Players.Looks.Valid(l) ? l : "";
            }
            set => Set("net.look", SmuckoDome.Core.Players.Looks.Valid(value) ? value : "");
        }

        /// <summary>Kart: the steering help (Core KartHelp), for people who find the karts too twitchy. On for a new player (the owner, 2026-12-22).</summary>
        public const bool SteerHelpDefault = true;
        public static bool SteerHelp
        {
            get => Get("controls.steer_help") is string s ? s == "1" : SteerHelpDefault;
            set
            {
                Set("controls.steer_help", value ? "1" : "0");
                Changed?.Invoke();
            }
        }

        public static bool LtwGrid
        {
            get => Get("controls.ltw_grid") == "1";
            set
            {
                Set("controls.ltw_grid", value ? "1" : "0");
                Changed?.Invoke();
            }
        }

        public static string Str(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    }
}
