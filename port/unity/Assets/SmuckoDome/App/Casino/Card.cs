using System;
using System.Collections.Generic;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/cards.gd (P4-CAS-36): a playing card on a casino felt. 0..51 (suit = c / 13: spades, hearts, diamonds, clubs;
    /// rank = c % 13), -1 face down. It deals out of the shoe (hidden until its turn), slides when its hand re-centres,
    /// flips over (a squash through edge-on), sweeps into the discard rack and frees itself; a dead hand dims. Faces come
    /// from the card atlas (games/blackjack/cards.png, synced by AssetSync to Resources/Cards/cards): the ace's cell
    /// emptied with its pip drawn big, one face per suit (+ the back), as cards.gd composes them; the rank on top waits
    /// for 3D text (TODO-L2). With no atlas (or nothing drawing): plain faces. Unity space (the table hands it Unity poses).
    /// </summary>
    public sealed class Card : MonoBehaviour
    {
        public const float W = 0.22f, H = 0.31f, Slide = 0.32f, FlipTime = 0.35f;
        public const int CellW = 140, CellH = 190;
        public static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
        /// <summary>(labs) card sounds asked for.</summary>
        public static int Sounds;
        /// <summary>-2 not set yet, -1 face down, 0..51.</summary>
        public int Face = -2;
        public bool Dark { get; private set; }
        public string Rank => Face >= 0 ? Ranks[Face % 13] : "";
        Transform _body = null!;
        Renderer? _mesh;
        Pose _from, _to;
        float _k = 1f, _wait, _flipK, _flipWait;
        int _flipTo = -3;
        bool _freeAfter;
        string _snd = "";

        public static int Suit(int c) => c / 13;
        public static bool IsRed(int c) => c >= 0 && (Suit(c) == 1 || Suit(c) == 2);
        public bool Busy => _k < 1f || _flipTo != -3;
        public Pose To => _to;

        public static Card Make(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Card>();
            var body = new GameObject("body").transform;
            body.SetParent(go.transform, false);
            c._body = body;
            if (Build.Draws)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(body, false);
                q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // (flat, the texture's top toward local +Z: away from the reader)
                q.transform.localScale = new Vector3(W, H, 1f);
                c._mesh = q.GetComponent<Renderer>();
                c._mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            c.enabled = false;
            return c;
        }

        void Show(int c)
        {
            Face = c;
            if (_mesh != null)
                _mesh.sharedMaterial = Material(c < 0 ? -1 : Suit(c), Dark);
        }

        /// <summary>cards.gd place: lie there now (late joiners, the first sync).</summary>
        public void Place(Pose at, int c)
        {
            Show(c);
            transform.SetPositionAndRotation(at.position, at.rotation);
            _to = at;
            _k = 1f;
            gameObject.SetActive(true);
        }

        /// <summary>cards.gd deal: slide out of the shoe onto the table after wait s (hidden until then).</summary>
        public void Deal(Pose from, Pose to, int c, float wait = 0f)
        {
            Show(c);
            transform.SetPositionAndRotation(from.position, from.rotation);
            _from = from;
            _to = to;
            _k = 0f;
            _wait = wait;
            _snd = "cs_card_deal";
            SetVisible(wait <= 0f);
            enabled = true;
        }

        /// <summary>cards.gd slide: to a new spot (the hand re-centres when it grows).</summary>
        public void SlideTo(Pose to, float wait = 0f)
        {
            if ((to.position - _to.position).sqrMagnitude < 1e-8f && Quaternion.Angle(to.rotation, _to.rotation) < 0.01f)
                return;
            if (_k >= 1f)
                _from = new Pose(transform.position, transform.rotation);
            _to = to;
            if (_k >= 1f)
            {
                _k = 0f;
                _wait = wait;
            }
            enabled = true;
        }

        /// <summary>cards.gd flip: turn over to face c after wait s.</summary>
        public void Flip(int c, float wait = 0f)
        {
            if (c == Face && _flipTo == -3)
                return;
            _flipTo = c;
            _flipK = 0f;
            _flipWait = wait;
            enabled = true;
        }

        /// <summary>cards.gd sweep: slide away (to the discard rack) and free itself.</summary>
        public void Sweep(Pose to, float wait = 0f)
        {
            _from = new Pose(transform.position, transform.rotation);
            _to = to;
            _k = 0f;
            _wait = wait;
            _freeAfter = true;
            _snd = "cs_card_sweep";
            enabled = true;
        }

        /// <summary>cards.gd dim: a dead hand (bust) fades on the felt.</summary>
        public void Dim(bool on)
        {
            if (on != Dark)
            {
                Dark = on;
                Show(Face);
            }
        }

        void SetVisible(bool on)
        {
            if (_mesh != null)
                _mesh.enabled = on;
            Hidden = !on;
        }

        /// <summary>Hidden until its deal starts (labs).</summary>
        public bool Hidden { get; private set; }

        void Update() => Step(Time.deltaTime);

        /// <summary>cards.gd:262-299 _process (labs step it by hand).</summary>
        public void Step(float dt)
        {
            bool moving = false;
            if (_k < 1f)
            {
                moving = true;
                if (_wait > 0f)
                    _wait -= dt;
                else
                {
                    SetVisible(true);
                    if (_snd != "")
                    {
                        Sound(_snd);
                        _snd = "";
                    }
                    _k = Mathf.Min(1f, _k + dt / Slide);
                    float e = 1f - Mathf.Pow(1f - _k, 3f);
                    var p = Vector3.Lerp(_from.position, _to.position, e) + Vector3.up * (Mathf.Sin(_k * Mathf.PI) * 0.05f);
                    transform.SetPositionAndRotation(p, Quaternion.Slerp(_from.rotation, _to.rotation, e));
                    if (_k >= 1f)
                    {
                        transform.SetPositionAndRotation(_to.position, _to.rotation);
                        if (_freeAfter)
                        {
                            Destroy(gameObject);
                            return;
                        }
                    }
                }
            }
            if (_flipTo != -3)
            {
                moving = true;
                if (_flipWait > 0f)
                    _flipWait -= dt;
                else if (_k >= 1f)
                {
                    if (_flipK <= 0f)
                        Sound("cs_card_flip");
                    _flipK = Mathf.Min(1f, _flipK + dt / FlipTime);
                    if (_flipK >= 0.5f && Face != _flipTo)
                        Show(_flipTo);
                    _body.localScale = new Vector3(Mathf.Max(Mathf.Abs(Mathf.Cos(_flipK * Mathf.PI)), 0.04f), 1f, 1f);
                    _body.localPosition = new Vector3(0, Mathf.Sin(_flipK * Mathf.PI) * 0.07f, 0);
                    if (_flipK >= 1f)
                    {
                        _body.localScale = Vector3.one;
                        _body.localPosition = Vector3.zero;
                        _flipTo = -3;
                    }
                }
            }
            if (!moving)
                enabled = false;
        }

        void Sound(string ev)
        {
            Sounds++;
            AudioSystem.At(ev, transform.position.ToGd(), 0.8);
        }

        // ------------------------------------------------------------------ faces

        static readonly Dictionary<int, Material> _faces = new Dictionary<int, Material>();
        static Texture2D? _atlas;
        static bool _atlasTried;

        /// <summary>cards.gd:135-158 material: suit 0..3 (the rank is drawn on top), -1 the back; dark: greyed.</summary>
        public static Material Material(int s, bool dark = false)
        {
            int key = s + (dark ? 100 : 0);
            if (_faces.TryGetValue(key, out var m) && m != null)
                return m;
            if (dark)
            {
                m = new Material(Material(s));
                m.color = new Color(0.42f, 0.42f, 0.42f);
                return _faces[key] = m;
            }
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            m = new Material(sh);
            var tex = FaceTexture(s);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap"))
                    m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_AlphaClip"))
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.EnableKeyword("_ALPHATEST_ON");
                }
            }
            else
                m.color = s < 0 ? new Color(0.75f, 0.15f, 0.15f) : Color.white;
            return _faces[key] = m;
        }

        /// <summary>cards.gd:87-109 _face_image: the back (the fifth row's first cell), or the ace's cell of suit s emptied
        /// (its border and corners kept) with its centre pip drawn bigger, twice. null: no atlas.</summary>
        static Texture2D? FaceTexture(int s)
        {
            if (!_atlasTried)
            {
                _atlasTried = true;
                _atlas = Resources.Load<Texture2D>("Cards/cards");
            }
            if (_atlas == null || !_atlas.isReadable)
                return null;
            int rows = _atlas.height / CellH;
            // (Godot's image y runs down; Unity's GetPixels y runs up: row r from the top is at height - (r + 1) * CellH)
            int Y(int row, int yFromTop, int h) => _atlas.height - row * CellH - yFromTop - h;
            var tex = new Texture2D(CellW, CellH, TextureFormat.RGBA32, true);
            if (s < 0)
                tex.SetPixels(_atlas.GetPixels(0, Y(4, 0, CellH), CellW, CellH));
            else
            {
                tex.SetPixels(_atlas.GetPixels(0, Y(s, 0, CellH), CellW, CellH));
                Fill(tex, 4, 10, CellW - 8, CellH - 20, Color.white);
                Fill(tex, 10, 4, CellW - 20, CellH - 8, Color.white);
                var pip = _atlas.GetPixels(50, Y(s, 75, 40), 40, 40);
                Blit(tex, pip, 40, 54, 10, 98);
                Blit(tex, pip, 40, 64, 66, 114);
            }
            tex.Apply(true);
            return tex;
        }

        /// <summary>Fill a rectangle given in Godot's top-down pixel space.</summary>
        static void Fill(Texture2D t, int x, int yTop, int w, int h, Color c)
        {
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++)
                px[i] = c;
            t.SetPixels(x, t.height - yTop - h, w, h, px);
        }

        /// <summary>Scale an n x n block to size x size (nearest) and blit it at (x, yTop), Godot's top-down space.</summary>
        static void Blit(Texture2D t, Color[] src, int n, int size, int x, int yTop)
        {
            var px = new Color[size * size];
            for (int yy = 0; yy < size; yy++)
                for (int xx = 0; xx < size; xx++)
                    px[yy * size + xx] = src[(yy * n / size) * n + xx * n / size];
            t.SetPixels(x, t.height - yTop - size, size, size, px);
        }
    }
}
