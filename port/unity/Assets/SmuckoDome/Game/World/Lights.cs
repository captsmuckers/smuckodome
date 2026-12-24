using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// S-BLD-LIGHT (PHASE4 6.4): omni lights, glowing boxes and a level's sky / fog / sun look, from scripts/modes/kart/kit.gd
    /// :181-213 (light, glow) and kart_race.gd:286-354 (_apply_look / _exit_tree). Visual only: nothing is made where
    /// nothing draws (a dedicated server, -batchmode tests). Positions are Godot space.
    /// </summary>
    public static class Lights
    {
        /// <summary>kit.gd:181-193 light: a point light (OmniLight3D: no shadows, attenuation 1.2). Godot light_energy is
        /// used as Unity intensity as is. // TUNE: Godot value</summary>
        public static Light? Omni(Transform parent, Vec3 pos, Rgba c, double range = 16.0, double energy = 2.2)
        {
            if (!Build.Draws)
                return null;
            var g = new GameObject("omni");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c.ToUnity();
            l.intensity = (float)energy;
            l.range = (float)range;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>kit.gd:196-213 glow: an emissive box (neon, lamp heads, lava), no collider, no shadow.</summary>
        public static GameObject? Glow(Transform parent, Vec3 size, Vec3 pos, Rgba c, double yawDeg = 0.0, double energy = 2.5)
        {
            if (!Build.Draws)
                return null;
            var g = Build.Box(parent, size, pos, c, new Vec3(0, (float)yawDeg, 0), false);
            var r = g.GetComponent<Renderer>();
            if (r != null)
            {
                var m = r.material;
                m.EnableKeyword("_EMISSION");
                var e = c.ToUnity() * (float)energy;
                m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return g;
        }
    }

    /// <summary>
    /// A level's own sky and light (kart_race.gd:286-354; track.gd:40-44 `look`): any of "top", "horizon", "haze", "ground"
    /// (sky colours), "clouds", "sky_energy", "ambient", "sun" (energy), "sun_color", "sun_rot" (Godot euler degrees),
    /// "fog" (colour), "fog_begin", "fog_end", "exposure"; "amb_sky" / "amb_side" / "amb_ground" (all three: the shade's own light from
    /// above, the side and below, in place of "ambient"). Applied on a peer that draws after the level is built, put back
    /// when the mode goes (<see cref="Restore"/>), so the next mode starts from the game's normal look. Unity has no
    /// sky shader here (the camera clears to a colour): "horizon" is the clear colour, "ambient" scales the ambient
    /// light, fog is linear distance fog.
    /// </summary>
    public sealed class SceneLook
    {
        Color _amb, _fogC, _bg, _ambSky, _ambSide, _ambGround;
        UnityEngine.Rendering.AmbientMode _ambMode;
        float _fogS, _fogE, _sunI;
        bool _fog;
        FogMode _fogMode;
        Color _sunC;
        Quaternion _sunR;
        Light? _sun;
        UnityEngine.Camera? _cam;
        bool _saved;
        /// <summary>Tests without graphics: change the settings all the same.</summary>
        public static bool Lab;
        /// <summary>A test without a screen wants the looks too.</summary>
        public static bool ForTests;
        /// <summary>Whose look is on now.</summary>
        static SceneLook? _on;
        /// <summary>Called once, just before the scene is put back: the owner puts back what else it changed of the light meanwhile. (The next look
        /// may come before this one's mode has gone; it must find the scene as it was.)</summary>
        public System.Action? Before;

        static Rgba? Col(GdDict<string, object?> lk, string k)
        {
            if (!lk.TryGetValue(k, out var v) || v == null)
                return null;
            if (v is Rgba r)
                return r;
            if (v is System.Collections.IList l && l.Count >= 3)
                return new Rgba((float)GdVar.Float(l[0]), (float)GdVar.Float(l[1]), (float)GdVar.Float(l[2]), l.Count > 3 ? (float)GdVar.Float(l[3]) : 1f);
            return null;
        }

        static Light? Sun()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        /// <summary>kart_race.gd:286-321 _apply_look (no-op where nothing draws or the look is empty).</summary>
        public void Apply(GdDict<string, object?> lk, bool clearAir = false)
        {
            if (lk.IsEmpty || !(Build.Draws || Lab || ForTests))
                return;
            // (one race straight after another: the old mode goes only after the new one has come, and would put its own "before" back over
            // this look: a cup's second race had no fog, sun or sky of its own)
            _on?.Restore();
            _on = this;
            _sun = Sun();
            _cam = UnityEngine.Camera.main;
            _ambMode = RenderSettings.ambientMode;
            _ambSky = RenderSettings.ambientSkyColor;
            _ambSide = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            _amb = RenderSettings.ambientLight;
            _fog = RenderSettings.fog;
            _fogC = RenderSettings.fogColor;
            _fogS = RenderSettings.fogStartDistance;
            _fogE = RenderSettings.fogEndDistance;
            _fogMode = RenderSettings.fogMode;
            if (_cam != null)
                _bg = _cam.backgroundColor;
            if (_sun != null)
            {
                _sunI = _sun.intensity;
                _sunC = _sun.color;
                _sunR = _sun.transform.rotation;
            }
            _saved = true;
            var hz = Col(lk, "horizon") ?? Col(lk, "haze") ?? Col(lk, "top");
            if (hz != null && _cam != null)
                _cam.backgroundColor = hz.Value.ToUnity();
            if (lk.TryGetValue("ambient", out var am))
                RenderSettings.ambientLight = _amb * (float)GdVar.Float(am);
            var shade = Col(lk, "ambient_color");
            if (shade != null)   // (the sets of the minigames: one colour from all round, not the sky's)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = shade.Value.ToUnity();
            }
            if (Col(lk, "amb_sky") is Rgba a0 && Col(lk, "amb_side") is Rgba a1 && Col(lk, "amb_ground") is Rgba a2)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = a0.ToUnity();
                RenderSettings.ambientEquatorColor = a1.ToUnity();
                RenderSettings.ambientGroundColor = a2.ToUnity();
            }
            var fc = Col(lk, "fog");
            if (fc != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fc.Value.ToUnity();
                if (!clearAir)
                {
                    RenderSettings.fogStartDistance = (float)GdVar.Float(lk.Get("fog_begin", 60.0));
                    RenderSettings.fogEndDistance = (float)GdVar.Float(lk.Get("fog_end", 300.0));
                }
            }
            if (_sun != null)
            {
                if (lk.TryGetValue("sun", out var se))
                    _sun.intensity = (float)GdVar.Float(se);   // TUNE: Godot light_energy
                var sc = Col(lk, "sun_color");
                if (sc != null)
                    _sun.color = sc.Value.ToUnity();
                if (lk.TryGetValue("sun_rot", out var sr) && sr is System.Collections.IList rl && rl.Count >= 3)
                    _sun.transform.rotation = GdSpace.EulerDegToUnity(new Vec3((float)GdVar.Float(rl[0]), (float)GdVar.Float(rl[1]), (float)GdVar.Float(rl[2])));
            }
        }

        /// <summary>kart_race.gd:324-345 _exit_tree: everything back as it was.</summary>
        public void Restore()
        {
            if (!_saved)
                return;
            _saved = false;
            if (_on == this)
                _on = null;
            var before = Before;
            Before = null;
            before?.Invoke();
            RenderSettings.ambientMode = _ambMode;
            RenderSettings.ambientLight = _amb;
            RenderSettings.ambientSkyColor = _ambSky;   // (the flat light and the sky's are one setting: this one last)
            RenderSettings.ambientEquatorColor = _ambSide;
            RenderSettings.ambientGroundColor = _ambGround;
            RenderSettings.fog = _fog;
            RenderSettings.fogColor = _fogC;
            RenderSettings.fogStartDistance = _fogS;
            RenderSettings.fogEndDistance = _fogE;
            RenderSettings.fogMode = _fogMode;
            if (_cam != null)
                _cam.backgroundColor = _bg;
            if (_sun != null)
            {
                _sun.intensity = _sunI;
                _sun.color = _sunC;
                _sun.transform.rotation = _sunR;
            }
        }
    }
}
