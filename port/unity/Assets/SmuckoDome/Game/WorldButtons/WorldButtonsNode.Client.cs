using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Game.WorldButtons
{
    /// <summary>
    /// world_buttons.gd:150-258 + 775-838, the client's looks (only where something draws): each button's bezel, cap and
    /// lighter top with its glyph lying on it, a hover outline (a hull: yellow when lit, grey when not), dimmed caps
    /// when a button isn't lit for me (team / the handler's button_lit), and each LED's dark panel with its glowing
    /// text (a flash, the handler's led_text, the server's set_led, else its start text). <see cref="ClientDraw"/> runs
    /// once a frame on a drawing peer with the button under my crosshair (ClientUi's pick).
    /// </summary>
    public sealed partial class WorldButtonsNode
    {
        sealed class Look
        {
            public Renderer? Mesh, Top;
            public GameObject? Hl;
            public Material[] On = null!, Off = null!;
            public Material Hot = null!;
            public bool Lit = true;
        }

        sealed class LedLookE
        {
            public WorldText? Text;
            public Color Col;
        }

        readonly Dictionary<string, Look> _looks = new Dictionary<string, Look>();
        readonly Dictionary<string, LedLookE> _ledLooks = new Dictionary<string, LedLookE>();
        static Material? _hlOn, _hlOff;
        string _hover = "";
        double _litT;

        /// <summary>The button my outline is on now (labs).</summary>
        public string HoverShown => _hover;

        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);
        static float Lum(Rgba c) => 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;

        /// <summary>world_buttons.gd:282-289 _lit_mat: a lit colour with a little glow.</summary>
        static Material LitMat(Rgba c, float glow = 0.3f) => Mats.Glowing(C(c), C(c) * glow, "wbtn");
        static Material Flat(Rgba c) => Mats.Lit(C(c), "wbtn flat");

        static GameObject Shape(Transform parent, bool round, Vector3 s, Vector3 pos, Material m, string name)
        {
            var g = Mats.Prim(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = round ? new Vector3(s.x, s.y * 0.5f, s.z) : s;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// <summary>world_buttons.gd:150-213 (the visual half of add).</summary>
        void AddLook(string key, GameObject root, ButtonOptions o)
        {
            _hlOn ??= Mats.Hull(new Color(1.0f, 0.95f, 0.35f) * 1.4f, "wbtn hl on");
            _hlOff ??= Mats.Hull(new Color(0.65f, 0.65f, 0.65f), "wbtn hl off");
            var lk = new Look();
            _looks[key] = lk;
            var size = new Vector3(o.Size.X, o.Size.Y, o.Size.Z);
            if (!o.Visual)
            {
                var sp = Mats.Prim(PrimitiveType.Sphere);
                Object.DestroyImmediate(sp.GetComponent<Collider>());
                sp.name = "hl";
                sp.transform.SetParent(root.transform, false);
                sp.transform.localScale = Vector3.one * (o.Size.X + 0.06f);
                sp.GetComponent<Renderer>().sharedMaterial = _hlOn;
                sp.SetActive(false);
                lk.Hl = sp;
                lk.On = lk.Off = new Material[0];
                return;
            }
            bool rnd = o.Round;
            float rim = Mathf.Max(0.024f, size.x * 0.12f);
            Shape(root.transform, rnd, new Vector3(size.x + rim, 0.02f, size.z + rim), new Vector3(0, 0.006f, 0), Flat(new Rgba(0.12f, 0.09f, 0.1f)), "bezel");
            var cap = new GameObject("cap").transform;
            cap.SetParent(root.transform, false);
            var col = o.Color;
            lk.On = new[] { LitMat(col), LitMat(col.Lightened(0.3)) };
            lk.Hot = LitMat(col.Lightened(0.45), 0.9f);
            lk.Off = new[] { Flat(col.Darkened(0.55).Lerp(new Rgba(0.3f, 0.3f, 0.3f), 0.5)), Flat(col.Darkened(0.45).Lerp(new Rgba(0.35f, 0.35f, 0.35f), 0.5)) };
            var mi = Shape(cap, rnd, size, new Vector3(0, size.y * 0.5f + 0.008f, 0), lk.On[0], "mesh");
            lk.Mesh = mi.GetComponent<Renderer>();
            var top = Shape(cap, rnd, new Vector3(size.x * 0.84f, 0.01f, size.z * 0.84f), new Vector3(0, size.y + 0.009f, 0), lk.On[1], "top");   // (a lighter top slab: a toy-like cap)
            lk.Top = top.GetComponent<Renderer>();
            var hl = Shape(cap, rnd, size + new Vector3(0.05f, 0.03f, 0.05f), mi.transform.localPosition, _hlOn, "hl");
            hl.SetActive(false);
            lk.Hl = hl;
            if (o.Glyph != "")
            {
                float gh = (float)(o.GlyphH > 0 ? o.GlyphH : Mathf.Min(size.z * 0.36f, 0.1f));
                var ink = o.Ink ?? (Lum(col) > 0.55f ? new Rgba(0.12f, 0.08f, 0.06f) : new Rgba(1, 1, 0.96f));
                var l = WorldText.Make(cap, o.Glyph, new Vector3(0, size.y + 0.016f, 0), 64, C(ink), false, gh / 64.0, Lum(ink) < 0.5f ? 0 : 12,
                    C(col.Darkened(0.6)), "glyph");
                l.DoubleSided = false;
                l.transform.localRotation = WorldText.Facing(Vector3.up, Vector3.forward);   // (lying on the cap, reading up along the face's text up)
            }
        }

        /// <summary>world_buttons.gd:216-258 (the visual half of led): a dark panel in a frame and the text on it.</summary>
        void LedLook(string key, GameObject root, LedOptions o)
        {
            var sz = o.Size;
            Shape(root.transform, false, new Vector3(sz.X, 0.03f, sz.Y), new Vector3(0, 0.015f, 0), Flat(new Rgba(0.06f, 0.06f, 0.07f)), "panel");
            Shape(root.transform, false, new Vector3(sz.X + 0.04f, 0.02f, sz.Y + 0.04f), new Vector3(0, 0.008f, 0), Flat(new Rgba(0.18f, 0.17f, 0.16f)), "frame");
            var l = WorldText.Make(root.transform, o.Text, new Vector3(0, 0.033f, 0), 64, C(o.Ink), false, sz.Y * 0.62 / 64.0, 8, new Color(0.02f, 0.02f, 0.02f), "text");
            l.DoubleSided = false;
            l.transform.localRotation = WorldText.Facing(Vector3.up, Vector3.forward);
            _ledLooks[key] = new LedLookE { Text = l, Col = C(o.Ink) };
        }

        bool LitFor(Btn e, int myTeam)
        {
            if (e.Team >= 0 && myTeam != e.Team)
                return false;
            return !_handlers.TryGetValue(e.Tid, out var h) || h.ButtonLit(e.Bid);
        }

        void ShowHl(string key, bool on)
        {
            if (key == "" || !_looks.TryGetValue(key, out var lk) || lk.Hl == null)
                return;
            lk.Hl.SetActive(on);
            var r = lk.Hl.GetComponent<Renderer>();
            if (r != null)
                r.sharedMaterial = lk.Lit ? _hlOn : _hlOff;
            if (lk.Top != null && lk.On.Length > 1)
                lk.Top.sharedMaterial = on && lk.Lit ? lk.Hot : (lk.Lit ? lk.On[1] : lk.Off[1]);
        }

        /// <summary>world_buttons.gd:711-735 (the looks) + 793-838 _refresh / _led_draw: once a frame on a drawing peer;
        /// hover = the button under my crosshair ("" = none), myTeam = my team (-1 none).</summary>
        public void ClientDraw(string hover, int myTeam, double dt)
        {
            if (_looks.Count == 0 && _ledLooks.Count == 0)
                return;
            _litT -= dt;
            if (_litT <= 0.0)
            {
                _litT = 0.1;
                foreach (var kv in _looks)
                {
                    if (!_all.TryGetValue(kv.Key, out var e))
                        continue;
                    var lk = kv.Value;
                    bool lit = LitFor(e, myTeam);
                    if (lit == lk.Lit)
                        continue;
                    lk.Lit = lit;
                    if (lk.Mesh != null && lk.Top != null && lk.On.Length > 1)
                    {
                        lk.Mesh.sharedMaterial = lit ? lk.On[0] : lk.Off[0];
                        lk.Top.sharedMaterial = lit ? (kv.Key == _hover ? lk.Hot : lk.On[1]) : lk.Off[1];
                    }
                    if (kv.Key == _hover)
                        ShowHl(kv.Key, true);
                }
                foreach (var kv in _ledLooks)
                {
                    if (kv.Value.Text == null)
                        continue;
                    string txt = LedShown(kv.Key);
                    var col = kv.Value.Col;
                    if (_leds.TryGetValue(kv.Key, out var le) && _handlers.TryGetValue(le.Tid, out var h) && h.LedTextFor(le.Lid) is LedText lt && lt.Color is Rgba lc)
                        col = C(lc);
                    if (kv.Value.Text.Text != txt)
                        kv.Value.Text.Text = txt;
                    if (kv.Value.Text.Color != col)
                        kv.Value.Text.Color = col;
                }
            }
            if (hover != _hover)
            {
                ShowHl(_hover, false);
                _hover = hover;
                ShowHl(_hover, true);
            }
        }
    }
}
