using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using TMPro;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// The one world-text system (Godot's Label3D): a TextMeshPro 3D text with Godot's units. Every 3D letter in the
    /// game (Build.Label / Board / Banner / Paint / Hint, neon signs, LEDs, keypads, DMDs, boards, damage numbers) is
    /// one of these, so modes never touch TMP themselves (their asmdefs don't reference it).
    /// <list type="bullet">
    /// <item>Size: Godot <c>font_size</c> pixels times <c>pixel_size</c> metres a pixel = the em in metres (TMP's 3D
    /// text is 0.1 m an em per point, so the TMP size is size * px * 10).</item>
    /// <item>Facing: like Label3D, readable from Godot +Z (Unity -Z) unrotated; <see cref="Billboard"/> turns it to the
    /// camera every frame (BILLBOARD_ENABLED).</item>
    /// <item>Outline in Godot pixels (outline_size) and colour (outline_modulate); <see cref="Glow"/> for neon (a TMP
    /// glow round the letters). Materials are shared per look (Resources: the font's, its Outline copy, Mats/TextGlow),
    /// so their keyword variants are in every player build.</item>
    /// <item><see cref="Near"/>: Build.fade_near (shows only within near metres of the camera, fading over 2.5 m).</item>
    /// </list>
    /// Visual only: callers make one only when something draws (Build.Draws); a headless peer has none. The text a lab
    /// reads stays in the callers' own fields (this only draws it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldText : MonoBehaviour
    {
        /// <summary>Label3D's defaults (build.gd label: pixel 0.01, outline 14).</summary>
        public const double DefaultPx = 0.01;
        /// <summary>Resources path of the font (TMP Essential Resources, LiberationSans: static ASCII atlas, dynamic fallback).</summary>
        public const string FontPath = "Fonts & Materials/LiberationSans SDF";
        public const string OutlineMatPath = "Fonts & Materials/LiberationSans SDF - Outline";
        public const string GlowMatPath = "Mats/TextGlow";
        public const string OverlayMatPath = "Mats/TextOverlay";

        static TMP_FontAsset? _font;
        static bool _fontTried;
        static Material? _outlineTpl, _glowTpl, _overlayTpl;
        static readonly Dictionary<(int, Color32, bool, bool), Material> _mats = new Dictionary<(int, Color32, bool, bool), Material>();

        /// <summary>The shared font asset (null when TMP's resources are missing).</summary>
        public static TMP_FontAsset? Font
        {
            get
            {
                if (_font == null && !_fontTried)
                {
                    _fontTried = true;
                    _font = Resources.Load<TMP_FontAsset>(FontPath) ?? TMP_Settings.defaultFontAsset;
                }
                return _font;
            }
        }

        TextMeshPro _tmp = null!;
        string _text = "";
        int _size = 64, _outline;
        double _px = DefaultPx;
        Color _color = Color.white, _outlineColor = Color.black;
        int _glow;
        bool _doubleSided = true, _overlay, _fixed;
        float _alpha = 1f;

        /// <summary>BILLBOARD_ENABLED: faces the camera every frame.</summary>
        public bool Billboard;
        /// <summary>visibility_range_end (0 = always shown).</summary>
        public double Near;

        bool _face, _flipped;
        Quaternion _faceBase = Quaternion.identity;
        /// <summary>How far (metres) the camera must cross a sign's edge before <see cref="FaceViewer"/> turns it (no
        /// flicker when the camera runs along the edge).</summary>
        public const float FaceSlack = 0.3f;

        /// <summary>Readable from wherever this window's camera is: a standing sign seen from behind turns round its
        /// up axis (not mirrored), floor paint seen from above its top edge spins round (not upside down). Set it after
        /// the rotation: the rotation at that moment is the one it turns from. Not with <see cref="Billboard"/>.</summary>
        public bool FaceViewer
        {
            get => _face;
            set
            {
                if (_face)
                    transform.localRotation = _faceBase;
                _face = value;
                _faceBase = transform.localRotation;
                _flipped = false;
            }
        }

        /// <summary>Turns a <see cref="FaceViewer"/> sign to read from eye (world); true when it is turned round.</summary>
        public bool FaceTo(Vector3 eye)
        {
            if (!_face)
                return false;
            var p = transform.parent;
            var w = (p != null ? p.rotation : Quaternion.identity) * _faceBase;
            var front = w * Vector3.back;   // (TMP reads from local -Z)
            var to = eye - transform.position;
            bool flat = Mathf.Abs(front.y) > 0.7f;
            float wrong = flat ? Vector3.Dot(to, w * Vector3.up) : -Vector3.Dot(to, front);
            if (wrong > FaceSlack)
                _flipped = true;
            else if (wrong < -FaceSlack)
                _flipped = false;
            transform.localRotation = _flipped ? _faceBase * Quaternion.AngleAxis(180f, flat ? Vector3.forward : Vector3.up) : _faceBase;
            return _flipped;
        }

        /// <summary>The TextMeshPro behind it (same GameObject).</summary>
        public TextMeshPro Tmp => _tmp;

        /// <summary>A new world text under parent at a local Unity position (rotation: the caller's; identity reads from
        /// Unity -Z = Godot +Z).</summary>
        public static WorldText Make(Transform parent, string text, Vector3 localPos, int size = 64, Color? color = null, bool billboard = true,
            double px = DefaultPx, int outline = 14, Color? outlineColor = null, string name = "label")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var w = go.AddComponent<WorldText>();
            w.Init();
            w._size = size;
            w._px = px;
            w._outline = outline;
            w._color = color ?? Color.white;
            w._outlineColor = outlineColor ?? Color.black;
            w.Billboard = billboard;
            w.Text = text;
            w.Restyle();
            return w;
        }

        void Init()
        {
            if (_tmp != null)
                return;
            _tmp = gameObject.GetComponent<TextMeshPro>() ?? gameObject.AddComponent<TextMeshPro>();
            if (Font != null)
                _tmp.font = Font;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.fontStyle = FontStyles.Bold;   // (Godot's default font is a semibold sans: plain LiberationSans reads thin)
            _tmp.textWrappingMode = TextWrappingModes.NoWrap;
            _tmp.overflowMode = TextOverflowModes.Overflow;
            _tmp.rectTransform.sizeDelta = new Vector2(1f, 1f);
            _tmp.richText = false;
            _tmp.raycastTarget = false;
            var r = _tmp.GetComponent<MeshRenderer>();
            if (r != null)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        void Awake() => Init();

        /// <summary>The letters (Label3D.text).</summary>
        public string Text
        {
            get => _text;
            set
            {
                value ??= "";
                if (value == _text && _tmp.text == value)
                    return;
                _text = value;
                _tmp.text = value;
            }
        }

        /// <summary>modulate (alpha too).</summary>
        public Color Color
        {
            get => _color;
            set { _color = value; ApplyColor(); }
        }

        /// <summary>font_size in Godot pixels.</summary>
        public int Size
        {
            get => _size;
            set { _size = value; _tmp.fontSize = (float)(value * _px * 10.0); }
        }

        /// <summary>pixel_size (metres a font pixel).</summary>
        public double PixelSize
        {
            get => _px;
            set { _px = value; _tmp.fontSize = (float)(_size * value * 10.0); }
        }

        /// <summary>outline_size in Godot pixels (0 = none) and outline_modulate.</summary>
        public void SetOutline(int px, Color? color = null)
        {
            _outline = px;
            if (color.HasValue)
                _outlineColor = color.Value;
            Restyle();
        }

        /// <summary>Neon: a glow round the letters in the text colour (0 = off; 1 soft, 2 strong).</summary>
        public int Glow
        {
            get => _glow;
            set { _glow = value; Restyle(); }
        }

        /// <summary>no_depth_test: drawn over everything (damage numbers, coins).</summary>
        public bool Overlay
        {
            get => _overlay;
            set { _overlay = value; Restyle(); }
        }

        /// <summary>fixed_size: the same size on screen at any distance (Godot scales by the view depth: the em is
        /// size * pixel_size metres at 1 m).</summary>
        public bool FixedSize
        {
            get => _fixed;
            set { _fixed = value; if (!value) transform.localScale = Vector3.one; }
        }

        /// <summary>double_sided (false: the back is culled, like the boards' two labels).</summary>
        public bool DoubleSided
        {
            get => _doubleSided;
            set { _doubleSided = value; Restyle(); }
        }

        /// <summary>Line spacing in Godot terms is the font's; this is TMP's extra (em / 100) for tight LED rows.</summary>
        public float LineSpacing
        {
            get => _tmp.lineSpacing;
            set => _tmp.lineSpacing = value;
        }

        /// <summary>horizontal_alignment: -1 left, 0 centre, 1 right (the anchor stays at the position).</summary>
        public void Align(int h)
        {
            _tmp.alignment = h < 0 ? TextAlignmentOptions.Left : h > 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
            _tmp.rectTransform.pivot = new Vector2(h < 0 ? 0f : h > 0 ? 1f : 0.5f, 0.5f);
        }

        void ApplyColor()
        {
            var c = _color;
            c.a *= _alpha;
            _tmp.color = c;
        }

        void Restyle()
        {
            _tmp.fontSize = (float)(_size * _px * 10.0);
            ApplyColor();
            var m = SharedMat(_outline > 0 ? Mathf.Clamp(Mathf.RoundToInt(_outline * 20f / Mathf.Max(1, _size)), 1, 10) : 0,
                _outlineColor, _glow, _doubleSided, _overlay);
            if (m != null)
                _tmp.fontSharedMaterial = m;
        }

        /// <summary>A shared material per look: outline step (0..10, x 0.05 of TMP's width), outline colour, glow, sides.</summary>
        static Material? SharedMat(int outlineStep, Color outlineColor, int glow, bool doubleSided, bool overlay)
        {
            var f = Font;
            if (f == null || f.material == null)
                return null;
            Color32 oc = glow > 0 ? (Color32)outlineColor : outlineStep > 0 ? (Color32)outlineColor : new Color32(0, 0, 0, 0);
            var key = (outlineStep * 10 + glow, oc, overlay, doubleSided);
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            Material? tpl;
            if (overlay)
                tpl = _overlayTpl != null ? _overlayTpl : (_overlayTpl = Resources.Load<Material>(OverlayMatPath));
            else if (glow > 0)
                tpl = _glowTpl != null ? _glowTpl : (_glowTpl = Resources.Load<Material>(GlowMatPath));
            else if (outlineStep > 0)
                tpl = _outlineTpl != null ? _outlineTpl : (_outlineTpl = Resources.Load<Material>(OutlineMatPath));
            else
                tpl = f.material;
            if (tpl == null)
                tpl = f.material;
            if (outlineStep == 0 && glow == 0 && doubleSided && !overlay)
                return _mats[key] = f.material;
            m = new Material(tpl) { name = "text " + key };
            m.SetTexture(ShaderUtilities.ID_MainTex, f.material.GetTexture(ShaderUtilities.ID_MainTex));
            if (m.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineStep * 0.05f);
                m.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
                if (m.HasProperty(ShaderUtilities.ID_FaceDilate))
                    m.SetFloat(ShaderUtilities.ID_FaceDilate, outlineStep * 0.025f);   // (Godot's outline grows outward; TMP's straddles the edge)
            }
            if (glow > 0 && m.HasProperty(ShaderUtilities.ID_GlowColor))
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Glow);
                m.SetColor(ShaderUtilities.ID_GlowColor, new Color(outlineColor.r, outlineColor.g, outlineColor.b, glow > 1 ? 0.8f : 0.55f));
                m.SetFloat(ShaderUtilities.ID_GlowOuter, glow > 1 ? 0.6f : 0.4f);
                m.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
            }
            m.SetFloat("_CullMode", doubleSided ? 0f : 2f);   // (Unity CullMode.Back: TMP faces -Z, so Back culls its back)
            ShaderUtilities.GetPadding(m, false, false);       // (updates the scale ratios the outline / glow need)
            return _mats[key] = m;
        }

        void LateUpdate()
        {
            if (!Billboard && Near <= 0.0 && !_fixed && !_face)
                return;
            var cam = UnityEngine.Camera.main;
            if (cam == null)
                return;
            if (Billboard)
                transform.rotation = cam.transform.rotation;
            else if (_face)
                FaceTo(cam.transform.position);
            if (_fixed)
            {
                float depth = Mathf.Max(0.05f, Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward));
                var ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
                transform.localScale = Vector3.one * depth / Mathf.Max(1e-4f, Mathf.Abs(ps.x));
            }
            if (Near > 0.0)
            {
                float d = Vector3.Distance(cam.transform.position, transform.position);
                float a = Mathf.Clamp01((float)((Near + 2.5 - d) / 2.5));
                if (!Mathf.Approximately(a, _alpha))
                {
                    _alpha = a;
                    ApplyColor();
                    _tmp.enabled = a > 0.001f;
                }
            }
        }

        // ------------------------------------------------------------------ measuring (build.gd text_size / fit_font)

        static TextMeshPro? _meter;

        /// <summary>build.gd text_size: the text's size in metres at this font size and pixel size (multiline: the widest
        /// line by the line count). Without the font (TMP resources missing): an average-glyph estimate.</summary>
        public static Vec2 Measure(string text, int size, double px)
        {
            text ??= "";
            var f = Font;
            float em = (float)(size * px);
            if (f == null)
            {
                int lines = 1, w = 0, cur = 0;
                foreach (char ch in text)
                {
                    if (ch == '\n') { lines++; w = Math.Max(w, cur); cur = 0; }
                    else cur++;
                }
                w = Math.Max(w, cur);
                return new Vec2(w * 0.56f * em, lines * 1.16f * em);
            }
            if (_meter == null)
            {
                var go = new GameObject("WorldText meter") { hideFlags = HideFlags.HideAndDontSave };
                go.SetActive(false);
                _meter = go.AddComponent<TextMeshPro>();
                _meter.font = f;
                _meter.textWrappingMode = TextWrappingModes.NoWrap;
                _meter.fontStyle = FontStyles.Bold;
                _meter.richText = false;
            }
            _meter.fontSize = em * 10f;
            var v = _meter.GetPreferredValues(text, 0f, 0f);
            return new Vec2(v.x, v.y);
        }

        /// <summary>build.gd fit_font: the biggest font size (lo..hi, steps of 2) at which text fits box metres at px.</summary>
        public static int Fit(string text, Vec2 box, double px, int lo = 16, int hi = 64)
        {
            int f = hi;
            while (f > lo)
            {
                var s = Measure(text, f, px);
                if (s.X <= box.X && s.Y <= box.Y)
                    return f;
                f -= 2;
            }
            return lo;
        }

        /// <summary>The world text on go (or its children), if any.</summary>
        public static WorldText? Of(GameObject? go) => go == null ? null : go.GetComponentInChildren<WorldText>(true);

        /// <summary>A rotation that lays text on a face: readable from the normal side, its letters' up along up
        /// (Unity vectors; Godot's Basis(up x normal... ) / world_buttons face() frames).</summary>
        public static Quaternion Facing(Vector3 normal, Vector3 up) => Quaternion.LookRotation(-normal, up);

        /// <summary>Godot Color to Unity, for callers holding an Rgba.</summary>
        public static Color C(Rgba c) => c.ToUnity();
    }

    /// <summary>
    /// A number or word that pops up, drifts and fades (casino win_fx.gd _number): it punches in (0.3 -&gt; 1.15 -&gt; 1; Reduce flashing: it comes up softly),
    /// rises `rise` metres (negative: sinks) over dur with a sine ease-out, fades over the last 35%, then frees itself.
    /// Billboard, drawn over everything.
    /// </summary>
    public sealed class WorldTextRise : MonoBehaviour
    {
        WorldText _w = null!;
        Vector3 _from;
        float _dur, _rise, _t;
        Color _col;

        public static WorldTextRise Spawn(Transform parent, Vector3 worldPos, string text, Color col, int size, double px, int outline, Color outlineCol,
            float dur, float rise)
        {
            var w = WorldText.Make(parent, text, Vector3.zero, size, col, true, px, outline, outlineCol, "ResultNumber");
            w.Overlay = true;
            w.transform.position = worldPos;
            w.transform.localScale = Vector3.one * (Feel.Flashing.Reduced ? 1f : 0.3f);
            var r = w.gameObject.AddComponent<WorldTextRise>();
            r._w = w;
            r._from = worldPos;
            r._dur = Mathf.Max(0.05f, dur);
            r._rise = rise;
            r._col = col;
            return r;
        }

        void Update()
        {
            _t += Time.deltaTime;
            bool calm = Feel.Flashing.Reduced;
            float s = calm ? 1f : _t < 0.16f ? Mathf.Lerp(0.3f, 1.15f, 1f - Mathf.Pow(1f - _t / 0.16f, 3f)) : _t < 0.26f ? Mathf.Lerp(1.15f, 1f, (_t - 0.16f) / 0.1f) : 1f;
            transform.localScale = Vector3.one * s;
            float u = Mathf.Clamp01(_t / _dur);
            transform.position = _from + Vector3.up * _rise * Mathf.Sin(u * Mathf.PI * 0.5f);
            var c = _col;
            c.a *= (calm ? Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(_t / 0.5f)) : 1f) * (1f - Mathf.Clamp01((_t - _dur * 0.65f) / (_dur * 0.35f)));
            _w.Color = c;
            if (_t >= _dur)
                Destroy(gameObject);
        }
    }
}
