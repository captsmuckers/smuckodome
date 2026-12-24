using System;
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
            public Transform? Cap;
            /// <summary>The press dip: seconds into it (-1 = still), and how deep (size.y * 0.7).</summary>
            public double AnimT = -1;
            public float Dip;
            public GameObject? Hl;
            public bool HlOn;
            public float HlK;
            public Material? HlMat;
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
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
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
            if (!o.Visual && o.Rim)
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                const float W = 0.022f;
                void Bar(float x, float z, float hx, float hz)
                {
                    int b = v.Count;
                    foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                        v.Add(new Vector3(x + sx * hx, 0.03f, z + sz * hz));
                    t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b, b + 2, b + 1, b, b + 3, b + 2 });   // (both faces)
                }
                foreach (float s in new[] { -1f, 1f })
                {
                    Bar(s * (size.x * 0.5f - W * 0.5f), 0f, W * 0.5f, size.z * 0.5f);
                    Bar(0f, s * (size.z * 0.5f - W * 0.5f), size.x * 0.5f, W * 0.5f);
                }
                var mesh = new Mesh { name = "wbtn rim" };
                mesh.SetVertices(v);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                var rim0 = new GameObject("hl");
                rim0.transform.SetParent(root.transform, false);
                rim0.AddComponent<MeshFilter>().sharedMesh = mesh;
                rim0.AddComponent<MeshRenderer>().sharedMaterial = _hlOn;
                rim0.SetActive(false);
                lk.Hl = rim0;
                lk.On = lk.Off = new Material[0];
                return;
            }
            if (!o.Visual)
            {
                var sp = Mats.Prim(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(sp.GetComponent<Collider>());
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
            lk.Cap = cap;
            lk.Dip = size.y * 0.7f;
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
            lk.HlOn = on;   // (HlTick brings it up and away; Reduce flashing: slowly, and the cap keeps its colour)
            if (lk.Top != null && lk.On.Length > 1)
                lk.Top.sharedMaterial = on && lk.Lit && !SmuckoDome.Game.Feel.Flashing.Reduced ? lk.Hot : (lk.Lit ? lk.On[1] : lk.Off[1]);
        }

        // ------------------------------------------------------------------ presses (world_buttons.gd:640-700)

        readonly Dictionary<string, double> _predicted = new Dictionary<string, double>();
        /// <summary>(labs) presses animated on this peer, per key; refusals heard (_c_nope).</summary>
        public readonly Dictionary<string, int> Animated = new Dictionary<string, int>();
        public int Nopes;
        bool _hello;

        /// <summary>world_buttons.gd:642-646 _c_press: someone pressed key; animate it, unless it was my own press that I
        /// already animated (in the last 0.6 s).</summary>
        public void ClientPressed(string key, int pid)
        {
            if (pid == _game.Net.MyId && _predicted.TryGetValue(key, out var t) && _clock - t < 0.6)
                return;
            Anim(key);
        }

        /// <summary>world_buttons.gd:650-653 _c_nope: my press was refused: a clunk at the button.</summary>
        public void ClientNope(string key, string why)
        {
            Nopes++;
            Clunk(key, 0.35, 1.6);
        }

        void Clunk(string key, double size, double pitch)
        {
            if (_game.Roster.Dedicated)
                return;
            var at = PosOf(key);
            if (GdVec.IsFinite(at))
                Audio.AudioSystem.At("clunk", at, size, pitch);
        }

        /// <summary>world_buttons.gd:679-697 anim: a click, and the cap dips in (0.05 s) and springs back (0.16 s, back-out).</summary>
        public void Anim(string key)
        {
            if (!_all.ContainsKey(key) || _game.Roster.Dedicated)
                return;
            Animated[key] = (Animated.TryGetValue(key, out var n) ? n : 0) + 1;
            var at = PosOf(key);
            if (GdVec.IsFinite(at))
                Audio.AudioSystem.At("click", at, 0.6, 0.9 + UnityEngine.Random.value * 0.15);
            if (_looks.TryGetValue(key, out var lk) && lk.Cap != null)
                lk.AnimT = 0.0;   // (a new press restarts it: the tween is killed)
        }

        /// <summary>The cap's dip at t seconds into the press (0 = rest; Tween TRANS_BACK EASE_OUT on the way back).</summary>
        public static float DipAt(double t, float d)
        {
            if (t < 0.05)
                return (float)(-d * t / 0.05);
            double u = Math.Min(1.0, (t - 0.05) / 0.16) - 1.0;
            const double c1 = 1.70158, c3 = c1 + 1.0;
            double f = 1.0 + c3 * u * u * u + c1 * u * u;   // ease-out back
            return (float)(-d * (1.0 - f));
        }

        /// <summary>The outlines of the buttons under the crosshair, now and just before: from dark to bright and back, at once, or with Reduce flashing half a
        /// second each way.</summary>
        void HlTick(float dt)
        {
            foreach (var lk in _looks.Values)
            {
                if (lk.Hl == null || (!lk.HlOn && lk.HlK <= 0f))
                    continue;
                lk.HlK = Mathf.MoveTowards(lk.HlK, lk.HlOn ? 1f : 0f, dt / (SmuckoDome.Game.Feel.Flashing.Reduced ? 0.5f : 0.06f));
                bool show = lk.HlK > 0f;
                if (lk.Hl.activeSelf != show)
                    lk.Hl.SetActive(show);
                if (!show || !lk.Hl.TryGetComponent<Renderer>(out var r))
                    continue;
                if (lk.HlMat == null)
                    r.sharedMaterial = lk.HlMat = new Material(_hlOn!);
                lk.HlMat.color = Color.Lerp(new Color(0.12f, 0.11f, 0.08f), lk.Lit ? _hlOn!.color : _hlOff!.color, lk.HlK);
            }
        }

        void AnimTick(double dt)
        {
            HlTick((float)dt);
            foreach (var lk in _looks.Values)
            {
                if (lk.AnimT < 0 || lk.Cap == null)
                    continue;
                lk.AnimT += dt;
                bool done = lk.AnimT >= 0.21;
                var p = lk.Cap.localPosition;
                p.y = done ? 0f : DipAt(lk.AnimT, lk.Dip);
                lk.Cap.localPosition = p;
                if (done)
                    lk.AnimT = -1;
            }
        }

        /// <summary>world_buttons.gd:715-717 s_hello: a client with a body asks once for the server's LED texts (a joiner
        /// gets what was set before it came). True once, when it's time to send it.</summary>
        public bool HelloDue(bool haveBody)
        {
            if (_hello || _game.IsServer || !haveBody || (_all.Count == 0 && _leds.Count == 0))
                return false;
            _hello = true;
            return true;
        }

        /// <summary>Server: world_buttons.gd:606-608, the LED texts a hello gets (empty: none set).</summary>
        public List<(string Key, string Text)> ServerLeds()
        {
            var o = new List<(string, string)>();
            foreach (var kv in _srvLed)
                o.Add((kv.Key, kv.Value));
            return o;
        }

        /// <summary>world_buttons.gd:711-735 (the looks) + 793-838 _refresh / _led_draw: once a frame on a drawing peer;
        /// hover = the button under my crosshair ("" = none), myTeam = my team (-1 none).</summary>
        public void ClientDraw(string hover, int myTeam, double dt)
        {
            if (_looks.Count == 0 && _ledLooks.Count == 0)
                return;
            AnimTick(dt);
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
                        lk.Top.sharedMaterial = lit ? (kv.Key == _hover && !SmuckoDome.Game.Feel.Flashing.Reduced ? lk.Hot : lk.On[1]) : lk.Off[1];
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
