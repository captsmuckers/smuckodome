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
    /// from the card atlas (games/blackjack/cards.png, synced by AssetSync to Resources/Cards/cards), composed for a table one looks at from
    /// two metres: a big rank and suit in the corners, one big pip or the crown in the middle (until 2026-12-23 only the suit was drawn).
    /// With no atlas (or nothing drawing): plain faces. Unity space (the table hands it Unity poses).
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
                var q = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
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
            if (_mesh == null)
                return;
            _mesh.sharedMaterial = FaceMaterial(c, Dark);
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

        static readonly Dictionary<int, Material> _whole = new Dictionary<int, Material>();

        /// <summary>Card c (0..51) as it lies on the table, rank and suit; -1 the back.</summary>
        public static Material FaceMaterial(int c, bool dark = false)
        {
            int key = c + (dark ? 100 : 0);
            if (_whole.TryGetValue(key, out var m) && m != null)
                return m;
            if (dark)
                return _whole[key] = new Material(FaceMaterial(c)) { color = new Color(0.39f, 0.38f, 0.35f) };
            FaceTexture(-1);   // (loads the atlas)
            if (_atlas == null || !_atlas.isReadable)
                return Material(c < 0 ? -1 : Suit(c));
            m = SmuckoDome.Game.World.Mats.UnlitCutout(new Color(0.93f, 0.90f, 0.84f));
            m.mainTexture = Compose(c);
            return _whole[key] = m;
        }

        static Color32[]? _px;

        /// <summary>The atlas's cell at (col, row) sampled at a point of it (pixels from its top left), between the pixels.</summary>
        static Color Cell(int col, int row, float x, float yTop)
        {
            x = Mathf.Clamp(x, 0.5f, CellW - 0.5f);
            yTop = Mathf.Clamp(yTop, 0.5f, CellH - 0.5f);
            _px ??= _atlas!.GetPixels32();
            float ax = col * CellW + x - 0.5f, ay = _atlas!.height - (row * CellH + yTop) - 0.5f;
            int x0 = (int)ax, y0 = (int)ay, w = _atlas.width, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, _atlas.height - 1);
            return Color.LerpUnclamped(Color.LerpUnclamped(_px[y0 * w + x0], _px[y0 * w + x1], ax - x0), Color.LerpUnclamped(_px[y1 * w + x0], _px[y1 * w + x1], ax - x0), ay - y0);
        }

        /// <summary>A face at twice the atlas's size: the cell's paper, its corner index drawn half as big again, the middle one big pip (a crown for
        /// jack, queen and king); or the back in oxblood.</summary>
        static Texture2D Compose(int c)
        {
            const int S = 2, Wd = CellW * S, Hd = CellH * S;
            var t = new Texture2D(Wd, Hd, TextureFormat.RGBA32, true) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Wd * Hd];
            int suit = c < 0 ? 0 : Suit(c), rank = c < 0 ? 0 : c % 13;
            var ink = IsRed(c) ? new Color(0.74f, 0.05f, 0.08f) : new Color(0.05f, 0.05f, 0.07f);
            // how much ink the cell has there (its antialiased edge made crisp again after the enlarging)
            float Ink(int col, int row, float x, float y)
            {
                var q = Cell(col, row, x, y);
                float d = IsRed(c) ? 1f - q.g : 1f - q.r;
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.62f, d));
            }
            for (int yy = 0; yy < Hd; yy++)
                for (int xx = 0; xx < Wd; xx++)
                {
                    float x = (xx + 0.5f) / S, y = (Hd - yy - 0.5f) / S;   // (the cell's own pixels, from the top left)
                    Color p;
                    if (c < 0)
                    {
                        p = Cell(0, 4, x, y);
                        float paper = Mathf.Min(p.g, p.b);
                        p = new Color(Mathf.Lerp(p.r * 0.62f, p.r, paper), Mathf.Lerp(p.g * 0.35f, p.g, paper), Mathf.Lerp(p.b * 0.40f, p.b, paper), p.a);
                    }
                    else
                    {
                        p = Color.white;
                        var edge = Cell(0, suit, x, y);
                        if (x < 4f || x > CellW - 4f || y < 4f || y > CellH - 4f)
                            p = edge;   // (its cut corners and rim)
                        float k = 0f;
                        foreach (bool turn in new[] { false, true })   // (the index, and the same upside down in the other corner)
                        {
                            float u = turn ? CellW - x : x, v = turn ? CellH - y : y;
                            const float Big = 1.5f;
                            float iu = (u - 7f) / Big + 7f, iv = (v - 8f) / Big + 8f;
                            if (iu > 5f && iu < 36f && iv > 7f && iv < 58f)
                                k = Mathf.Max(k, Ink(rank, suit, iu, iv));
                        }
                        float cx = x - 70f, cy = y - 95f;
                        if (rank >= 10)
                        {
                            if (Mathf.Abs(cx) < 33f && Mathf.Abs(cy) < 25f)
                                k = Mathf.Max(k, Ink(rank, suit, 70f + cx * 1.4f, 92f + cy * 1.4f));
                        }
                        else if (Mathf.Abs(cx) < 27f && Mathf.Abs(cy) < 27f)
                            k = Mathf.Max(k, Ink(0, suit, 70f + cx * 0.62f, 95f + cy * 0.62f));
                        p = new Color(Mathf.Lerp(p.r, ink.r, k), Mathf.Lerp(p.g, ink.g, k), Mathf.Lerp(p.b, ink.b, k), p.a);
                    }
                    px[yy * Wd + xx] = p;
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>cards.gd:135-158 material: suit 0..3 alone, -1 the back; dark: greyed. (The faces in play: FaceMaterial.)</summary>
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
            var tex = FaceTexture(s);
            if (tex != null)
            {
                m = SmuckoDome.Game.World.Mats.UnlitCutout(Color.white);   // (the card's cut corners)
                m.mainTexture = tex;
            }
            else
                m = SmuckoDome.Game.World.Mats.Unlit(s < 0 ? new Color(0.75f, 0.15f, 0.15f) : Color.white);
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
