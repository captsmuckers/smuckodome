using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// The game's look. The owner picked C "Chunky" (2026-12-19) from the art style test (2026-12-18), so C is the default
    /// on every drawing client. <c>--art=0</c> = the old flat look (no post, no bevels) for comparison; <c>--art=A|B</c> =
    /// the rejected test looks, kept while they cost nothing. (<c>--look=</c> is the character look, so the flag is --art.)
    /// <list type="bullet">
    /// <item><b>A, "Ink"</b>: toon ramp (2 hard bands, cool shadow tint, hard highlight and rim) + screen-space ink lines
    /// (depth and normal edges) + a saturated, untonemapped grade.</item>
    /// <item><b>B, "Painted"</b>: soft wrapped light, a warm rim, cool-to-warm split toning, soft bloom, vignette:
    /// painterly stylised PBR.</item>
    /// <item><b>C, "Chunky"</b>: URP Lit PBR, every Build box chamfered, heavy post: SSAO, ACES, strong bloom,
    /// contrast.</item>
    /// </list>
    /// Pieces: <see cref="Mats"/> asks <see cref="Template"/> for its lit templates (the single material source);
    /// CharacterRig / Wear pass their glTF models to <see cref="Restyle"/>; Build.Prim swaps cubes for
    /// <see cref="ArtMesh.Box"/>; the camera gets renderer 1 (Resources/ArtLook/Renderer: post data, SSAO, the ink pass),
    /// a global Volume and the <see cref="Driver"/> (sky, sun shadows, shader globals). Assets: Editor/LookAssets.Make.
    /// </summary>
    public static class ArtLook
    {
        public const string StylizedName = "Stylized", SkyName = "SkyGradient", InkName = "EdgeOutline";
        public const string StylizedShader = "SmuckoDome/Stylized", SkyShader = "SmuckoDome/SkyGradient", InkShader = "SmuckoDome/EdgeOutline";
        public const string RendererResource = "ArtLook/Renderer", AoFeature = "ArtLook SSAO", InkFeature = "ArtLook Ink";
        /// <summary>Renderer index of Resources/ArtLook/Renderer in Settings/URP's list (0 = the game's own).</summary>
        public const int RendererIndex = 1;

        /// <summary>"C" (default), "A", "B", or "" (--art=0: the old flat look).</summary>
        public static readonly string Id = Parse(Environment.GetCommandLineArgs());

        public static string Parse(string[] args)
        {
            foreach (var a in args)
                if (a.StartsWith("--art=", StringComparison.Ordinal))
                {
                    var v = a.Substring(6).Trim().ToUpperInvariant();
                    return v == "0" || v == "OLD" ? "" : v == "A" || v == "B" ? v : "C";
                }
            return "C";
        }

        /// <summary>A look is on and something draws.</summary>
        public static bool On => Id != "" && !Mats.NoGraphics;
        public static bool Toon => On && (Id == "A" || Id == "B");
        /// <summary>Look C: Build boxes get chamfered meshes.</summary>
        public static bool Bevel => On && Id == "C";

        public static string Title => Id switch { "A" => "A Ink", "B" => "B Painted", "C" => "C Chunky", _ => "old" };

        static Shader? _sty;

        /// <summary>Look C's base exposure (EV, ColorAdjustments.postExposure) outdoors in daylight.</summary>
        public const float BaseExposure = 0.2f;
        /// <summary>Extra EV under a roof (something solid above the camera): the sun is shut out there, so rooms only
        /// have the ambient and their lamps. Faded in over <see cref="ExposureFade"/> seconds.</summary>
        public const float RoofExposure = 0.55f, ExposureFade = 0.6f;

        /// <summary>Per-mode extra EV on top of <see cref="BaseExposure"/> (C's ACES + contrast darken the night and
        /// interior sets that were tuned for the old flat look). Unlisted modes: 0.</summary>
        public static readonly Dictionary<string, float> ModeExposure = new Dictionary<string, float>
        {
            { "elevator", 0.6f },   // (the night shaft)
            { "sentai", 0.35f },    // (the city at dusk)
            { "floor_is_lava", 0.3f },   // (the rooms; the lava is emissive and blooms on its own)
            { "deadline", 0.15f },
            { "fire", 0.1f },
        };
        /// <summary>Extra EV in a place inside a mode (<see cref="Place"/>): the casino is a dark room by design.</summary>
        public static readonly Dictionary<string, float> PlaceExposure = new Dictionary<string, float> { { "casino", 1.0f }, { "lounge", 1.1f }, { "yard", 0.45f } };   // (LILITH'S lounge: darker than the floor)

        /// <summary>The mode now loaded (AppEntry: GameSession.ModeLoaded).</summary>
        public static string Mode { get; private set; } = "";
        /// <summary>A place inside the mode with its own light ("casino": Casino.SetEnv), or "".</summary>
        public static string Place { get; set; } = "";
        public static void OnMode(string id) { Mode = id ?? ""; Place = ""; }

        /// <summary>The EV look C wants for the current mode / place, with or without a roof over the camera.</summary>
        public static float ExposureFor(string mode, string place, bool roofed)
            => BaseExposure + (ModeExposure.TryGetValue(mode, out var m) ? m : 0f) + (PlaceExposure.TryGetValue(place, out var p) ? p : 0f)
                + (roofed && place == "" ? RoofExposure : 0f);

        /// <summary>Mats.Template's hook: the opaque lit templates (Lit, LitGlow) as this look draws them.</summary>
        public static Material Template(string name, Material m)
        {
            if (!On || (name != Mats.LitName && name != Mats.LitGlowName))
                return m;
            var c = new Material(m) { name = m.name + " " + Id };
            if (Toon)
            {
                if (_sty == null)
                    _sty = Resources.Load<Material>(Mats.Dir + StylizedName)?.shader ?? Shader.Find(StylizedShader);
                if (_sty != null)
                    c.shader = _sty;
                c.SetFloat("_Smoothness", Id == "A" ? 0.55f : 0.3f);
            }
            else
                c.SetFloat("_Smoothness", 0.32f);   // (C: satin plastic-paint PBR)
            return c;
        }

        static readonly Dictionary<Material, Material> _restyled = new Dictionary<Material, Material>();

        /// <summary>A glTF model's materials (characters, wear) in this look: A / B draw them with the stylised shader (base
        /// colour and texture kept); C keeps glTFast's PBR. Shared per source material.</summary>
        public static void Restyle(Transform model)
        {
            if (!Toon)
                return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var src = ms[i];
                    if (src == null || src.shader == _sty)
                        continue;
                    if (!_restyled.TryGetValue(src, out var dst) || dst == null)
                    {
                        dst = new Material(Mats.Template(Mats.LitName)) { name = src.name + " " + Id };
                        var tex = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : src.mainTexture;
                        if (tex != null)
                            dst.SetTexture("_BaseMap", tex);
                        dst.color = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                        _restyled[src] = dst;
                    }
                    ms[i] = dst;
                }
                r.sharedMaterials = ms;
            }
        }

        /// <summary>Put the look on the drawing client's camera (AppEntry.MakeHumanClient). No-op with --art=0.</summary>
        public static void Setup(UnityEngine.Camera cam)
        {
            if (!On || cam.GetComponent<Driver>() != null)
                return;
            cam.gameObject.AddComponent<Driver>();
        }

        /// <summary>The contact shading at full size (clean), or at half size on the Low and Medium graphics settings: a quarter of the work
        /// for a weak card. (URP keeps the switch to itself.)</summary>
        public static void ShadeSize()
        {
            var rd = Resources.Load<ScriptableRendererData>(RendererResource);
            if (rd == null || Application.isEditor)   // (it would change the asset)
                return;
            string q = QualitySettings.names[QualitySettings.GetQualityLevel()];
            foreach (var f in rd.rendererFeatures)
            {
                if (f == null || f.name != AoFeature)
                    continue;
                const System.Reflection.BindingFlags Mine = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var set = f.GetType().GetField("m_Settings", Mine)?.GetValue(f);
                set?.GetType().GetField("Downsample", Mine)?.SetValue(set, q == "Low" || q == "Medium");
            }
        }

        /// <summary>The camera side of a look: renderer, features, post Volume, sky, sun shadows, shader globals.</summary>
        public sealed class Driver : MonoBehaviour
        {
            UnityEngine.Camera _cam = null!;
            Material? _sky;
            float _sunCheck, _roofCheck;
            bool _roofed;
            ColorAdjustments? _grade;

            void Start()
            {
                _cam = GetComponent<UnityEngine.Camera>();
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                    {
                    urp.shadowDistance = 30f;   // (a shorter shadow range and a bigger map: sharper shadows)
                    urp.mainLightShadowmapResolution = 4096;
                }
                var data = _cam.GetUniversalAdditionalCameraData();
                data.SetRenderer(RendererIndex);
                data.renderPostProcessing = true;
                data.stopNaN = true;   // (one pixel without a result, from a face without a normal, and the bloom makes a white flash of it: 2026-12-23)
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;   // (not FXAA: that softens the picture)
                data.antialiasingQuality = AntialiasingQuality.High;
                var rd = Resources.Load<ScriptableRendererData>(RendererResource);
                if (rd != null)
                {
                    foreach (var f in rd.rendererFeatures)
                        if (f != null)
                            f.SetActive(f.name == InkFeature ? Id == "A" : f.name == AoFeature ? Id == "C" : f.isActive);
                    ShadeSize();
                }
                else
                    Debug.LogWarning("ArtLook: no " + RendererResource + " (run Editor LookAssets.Make)");
                var vg = new GameObject("ArtLook volume");
                vg.transform.SetParent(transform, false);
                var vol = vg.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 10;
                vol.sharedProfile = Profile();
                vol.sharedProfile.TryGet(out _grade);
                var skyTpl = Resources.Load<Material>(Mats.Dir + SkyName);
                if (skyTpl != null)
                    RenderSettings.skybox = _sky = new Material(skyTpl);
                Globals();
                Debug.Log("ArtLook: " + Title + (rd != null ? "" : " (no renderer asset)"));
            }

            static void G(string n, float f) => Shader.SetGlobalFloat(n, f);
            static void G(string n, Color c) => Shader.SetGlobalColor(n, c);

            static void Globals()
            {
                if (Id == "A")
                {
                    G("_SD_Bands", 2f); G("_SD_Wrap", 0.15f); G("_SD_ShadowTint", new Color(0.6f, 0.58f, 0.86f));
                    G("_SD_Rim", 0.45f); G("_SD_RimPower", 3.5f); G("_SD_RimColor", new Color(1f, 0.97f, 0.9f));
                    G("_SD_Spec", 0.5f); G("_SD_SpecHard", 1f);
                    G("_SD_AmbSky", new Color(1.1f, 1.1f, 1.15f)); G("_SD_AmbGround", new Color(0.9f, 0.85f, 0.9f));
                    G("_SD_Ink", new Color(0.07f, 0.05f, 0.1f, 0.92f)); G("_SD_InkWidth", 2.6f); G("_SD_InkDepth", 0.02f); G("_SD_InkNormal", 0.18f);
                }
                else
                {
                    G("_SD_Bands", 0f); G("_SD_Wrap", 0.6f); G("_SD_ShadowTint", new Color(0.66f, 0.62f, 0.86f));
                    G("_SD_Rim", 0.7f); G("_SD_RimPower", 2.6f); G("_SD_RimColor", new Color(1f, 0.78f, 0.52f));
                    G("_SD_Spec", 0.3f); G("_SD_SpecHard", 0f);
                    G("_SD_AmbSky", new Color(1.08f, 1.04f, 1.0f)); G("_SD_AmbGround", new Color(0.95f, 0.78f, 0.66f));
                }
            }

            static VolumeProfile Profile()
            {
                var p = ScriptableObject.CreateInstance<VolumeProfile>();
                var tm = p.Add<Tonemapping>(true);
                var ca = p.Add<ColorAdjustments>(true);
                var bl = p.Add<Bloom>(true);
                var vg = p.Add<Vignette>(true);
                switch (Id)
                {
                    case "A":
                        tm.mode.Override(TonemappingMode.None);
                        ca.saturation.Override(12f); ca.contrast.Override(10f); ca.postExposure.Override(-0.15f);
                        bl.threshold.Override(1.05f); bl.intensity.Override(0.35f); bl.scatter.Override(0.55f);
                        vg.intensity.Override(0.12f);
                        break;
                    case "B":
                        tm.mode.Override(TonemappingMode.Neutral);
                        ca.saturation.Override(16f); ca.contrast.Override(8f); ca.postExposure.Override(0.15f);
                        var wb = p.Add<WhiteBalance>(true);
                        wb.temperature.Override(10f); wb.tint.Override(3f);
                        var st = p.Add<SplitToning>(true);
                        st.shadows.Override(new Color(0.42f, 0.52f, 0.72f)); st.highlights.Override(new Color(1f, 0.82f, 0.6f)); st.balance.Override(-10f);
                        bl.threshold.Override(0.8f); bl.intensity.Override(0.75f); bl.scatter.Override(0.8f);
                        bl.tint.Override(new Color(1f, 0.9f, 0.78f));
                        vg.intensity.Override(0.26f); vg.smoothness.Override(0.5f);
                        break;
                    default:
                        tm.mode.Override(TonemappingMode.ACES);
                        ca.saturation.Override(20f); ca.contrast.Override(16f); ca.postExposure.Override(BaseExposure);
                        var smh = p.Add<ShadowsMidtonesHighlights>(true);
                        smh.shadows.Override(new Vector4(0.92f, 0.95f, 1.08f, 0f));
                        // threshold above 1 (gamma): only emissive glows (neon, lamps, lava, FX) bloom; lit white walls, signs,
                        // TMP world text (colour <= 1) and the sky round the HUD stay crisp
                        bl.threshold.Override(1.1f); bl.intensity.Override(0.9f); bl.scatter.Override(0.7f);
                        vg.intensity.Override(0.3f); vg.smoothness.Override(0.45f);
                        break;
                }
                return p;
            }

            void LateUpdate()
            {
                if (_cam == null)
                    return;
                if (_sky != null)
                {
                    // the mode's clear colour leads (SceneLook "horizon"); the look sets the top and the ground from it
                    var hz = _cam.backgroundColor;
                    Color.RGBToHSV(hz, out float h, out float s, out float v);
                    Color top, ground;
                    if (Id == "B")
                    {
                        top = Color.Lerp(Color.HSVToRGB(h, Mathf.Clamp01(s * 1.2f), v * 0.85f), new Color(0.42f, 0.55f, 0.82f), 0.35f);
                        hz = Color.Lerp(hz, new Color(1f, 0.86f, 0.7f), 0.15f);
                    }
                    else
                    {
                        top = Color.HSVToRGB(h, Mathf.Clamp01(s * (Id == "A" ? 2.0f : 1.7f)), v * (Id == "A" ? 0.85f : 0.62f));
                        if (Id == "C")
                            hz = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.15f), v * 0.85f);   // (a less white haze behind the HUD's top line)
                    }
                    ground = hz * 0.45f;
                    G("_SD_SkyTop", top); G("_SD_SkyHorizon", hz); G("_SD_SkyGround", ground);
                    if (_cam.clearFlags == CameraClearFlags.SolidColor)
                        _cam.clearFlags = CameraClearFlags.Skybox;
                }
                if (_grade != null && Id == "C")
                {
                    _roofCheck -= Time.unscaledDeltaTime;
                    if (_roofCheck <= 0f)
                    {
                        _roofCheck = 0.25f;
                        _roofed = Physics.Raycast(_cam.transform.position, Vector3.up, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    }
                    float want = ExposureFor(Mode, Place, _roofed), cur = _grade.postExposure.value;
                    if (!Mathf.Approximately(want, cur))
                        _grade.postExposure.Override(Mathf.MoveTowards(cur, want, Time.unscaledDeltaTime / ExposureFade));
                }
                _sunCheck -= Time.unscaledDeltaTime;
                if (_sunCheck <= 0f)
                {
                    _sunCheck = 1f;
                    foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && (l.cullingMask & 1) != 0 && l.shadows == LightShadows.None)
                        {
                            l.shadows = LightShadows.Soft;
                            l.shadowStrength = Id == "B" ? 0.65f : Id == "A" ? 0.8f : 0.9f;
                            l.shadowBias = 0.05f;
                            l.shadowNormalBias = 0.4f;
                        }
                }
            }
        }
    }
}
