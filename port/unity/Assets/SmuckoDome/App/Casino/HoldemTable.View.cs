using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Pk = SmuckoDome.Core.Casino.PokerTable;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// P4-CAS-37 view (the PC handoff; poker.gd:172-183, 255-318, 1192-1195, 1256-1306, 1405-1426, 1568-1575): the cards on
    /// the felt on every drawing peer. Hole cards at hole_xf (mine face up from my own message, others face down until a
    /// showdown), the board turned to face my place (board_xf); new cards slide out from the dealer button in the deal's
    /// order (round by round from the dealer's left, then the board), shown cards flip, cards that leave the state are
    /// swept into the middle; a join mid-hand lays them out without animation. The turn ring at the actor's place pulses
    /// (gold, red under 6 s). The table's look: the padded rail, the brass betting line, the lamp. RAISE reads BET
    /// BUTTON before anyone bet (button_label). The chips, pot, dealer button, plaque and neon are HoldemTable.Chips.cs.
    /// </summary>
    public sealed partial class HoldemTable
    {
        public const float HoleSc = 0.9f, BoardSc = 0.92f;   // poker.gd:59-60
        /// <summary>(client) "b&lt;k&gt;" / "h&lt;place&gt;_&lt;k&gt;" -&gt; the card on the felt.</summary>
        public readonly Dictionary<string, Card> Cards = new Dictionary<string, Card>();
        /// <summary>(labs) the place the board faces now (-1: the open floor).</summary>
        public int View = -2;
        bool _cardsSynced;
        readonly GameObject?[] _rings = new GameObject?[Pk.Seats];
        Material?[] _ringMats = new Material?[Pk.Seats];
        /// <summary>(labs) the ring shown (-1 none) and whether it's red (under 6 s).</summary>
        public int RingAt = -1;
        public bool RingRed;
        static Mesh? _ringMesh, _railMesh;

        // ------------------------------------------------------------------ geometry (world, Unity poses)

        static Vec3 LookX(Vec3 dir) => Vec3.Normalize(Vec3.Cross(Vec3.UnitY, -dir));   // (Godot Basis.looking_at: z = -dir, x = up x z)

        static Pose Flat(Vec3 o, Vec3 dirGd) => new Pose(o.ToUnity(), Quaternion.LookRotation(dirGd.ToUnity(), Vector3.up));

        /// <summary>poker.gd:172-175 hole_xf: hole card k at place i, flat, its top toward the middle.</summary>
        public static Pose HolePose(int i, int k)
        {
            var o = L.At(PkAt + Rim(i, -0.3f)) + new Vec3(0, Top + 0.006f + 0.003f * k, 0);
            var dir = -OutOf(i);
            return Flat(o + LookX(dir) * ((k - 0.5f) * 0.13f), dir);
        }

        /// <summary>poker.gd:179-182 board_xf: board card k of 5, turned to face place v (-1: the open floor, east).</summary>
        public static Pose BoardPose(int k, int v)
        {
            var f = v >= 0 ? -OutOf(v) : new Vec3(-1, 0, 0);
            return Flat(L.At(PkAt) + new Vec3(0, Top + 0.006f, 0) + f * -0.1f + LookX(f) * ((k - 2) * 0.235f), f);
        }

        /// <summary>poker.gd:1262: the middle, where folded / finished cards are swept.</summary>
        static Pose MidPose() => Flat(L.At(PkAt) + new Vec3(0, Top + 0.01f, 0), new Vec3(0, 0, -1));

        /// <summary>poker.gd:1192-1195 face_of: a poker card (rank * 4 + suit) -&gt; the atlas face (cards.gd).</summary>
        public static int FaceOf(int c) => c < 0 ? -1 : (3 - c % 4) * 13 + (c / 4 + 1) % 13;

        /// <summary>poker.gd:1277-1281: the deal order of a fresh card ("b" after every hole card; hole cards round by
        /// round from the dealer's left).</summary>
        public static int DealOrder(string key, int dealer)
        {
            if (key[0] == 'b')
                return 1000 + int.Parse(key.Substring(1));
            int us = key.IndexOf('_');
            int place = int.Parse(key.Substring(1, us - 1)), k = int.Parse(key.Substring(us + 1));
            return k * 10 + (((place - dealer - 1) % Pk.Seats) + Pk.Seats) % Pk.Seats;
        }

        // ------------------------------------------------------------------ the cards (poker.gd:1256-1306 _sync_cards)

        /// <summary>key -&gt; (pose, face, scale).</summary>
        Dictionary<string, (Pose At, int Face, float Sc)> WantedCards(int v)
        {
            var want = new Dictionary<string, (Pose, int, float)>();
            if (Cs.Get("b", null) is List<int> bi)
                for (int k = 0; k < bi.Count; k++)
                    want["b" + k] = (BoardPose(k, v), FaceOf(bi[k]), BoardSc);
            else if (Cs.Get("b", null) is System.Collections.IList bl)
                for (int k = 0; k < bl.Count; k++)
                    want["b" + k] = (BoardPose(k, v), FaceOf(Convert.ToInt32(bl[k])), BoardSc);
            for (int i = 0; i < Pk.Seats; i++)
            {
                var cards = CardsOf(i);
                for (int k = 0; k < cards.Count; k++)
                    want["h" + i + "_" + k] = (HolePose(i, k), FaceOf(cards[k]), HoleSc);
            }
            return want;
        }

        void SyncCards()
        {
            if (Root == null || Casino.Game.Roster.Dedicated || Cs.Count == 0)
                return;
            int v = MyPlace();
            View = v;
            var want = WantedCards(v);
            var mid = MidPose();
            var gone = new List<string>();
            foreach (var key in Cards.Keys)
                if (!want.ContainsKey(key))
                    gone.Add(key);
            for (int j = 0; j < gone.Count; j++)
            {
                var old = Cards[gone[j]];
                Cards.Remove(gone[j]);
                if (old != null)
                    old.Sweep(mid, 0.03f * j);
            }
            int d = (int)N(Cs.Get("d", 0L));
            var src = new Pose(ButtonPos(Math.Max(0, d)).ToUnity() + new Vector3(0, 0.02f, 0), mid.rotation);
            var fresh = new List<(int O, string Key)>();
            foreach (var kv in want)
            {
                var w = kv.Value;
                if (Cards.TryGetValue(kv.Key, out var c) && c != null)
                {
                    c.SlideTo(w.At);
                    if (w.Face != c.Face)
                        c.Flip(w.Face, c.Busy ? Card.Slide : 0f);
                }
                else
                    fresh.Add((DealOrder(kv.Key, d), kv.Key));
            }
            fresh.Sort((a, b) => a.O != b.O ? a.O.CompareTo(b.O) : string.CompareOrdinal(a.Key, b.Key));
            float wait = 0f;
            foreach (var f in fresh)
            {
                var w = want[f.Key];
                var c = Card.Make(Root, "Card_" + f.Key);
                c.transform.localScale = Vector3.one * w.Sc;
                Cards[f.Key] = c;
                if (!_cardsSynced)
                    c.Place(w.At, w.Face);
                else
                {
                    c.Deal(src, w.At, w.Face, wait);
                    wait += 0.12f;
                }
            }
            _cardsSynced = true;
        }

        // ------------------------------------------------------------------ the look (poker.gd:255-318, client)

        /// <summary>A torus (y up) of the given radii: rings round the tube's centre line, segs round the tube.</summary>
        static Mesh Torus(float rIn, float rOut, int rings, int segs)
        {
            float rc = (rIn + rOut) * 0.5f, rt = (rOut - rIn) * 0.5f;
            var v = new Vector3[(rings + 1) * (segs + 1)];
            var n = new Vector3[v.Length];
            for (int i = 0; i <= rings; i++)
            {
                float a = i * Mathf.PI * 2f / rings;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= segs; j++)
                {
                    float b = j * Mathf.PI * 2f / segs;
                    var nn = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v[i * (segs + 1) + j] = c * rc + nn * rt;
                    n[i * (segs + 1) + j] = nn;
                }
            }
            var tri = new int[rings * segs * 6];
            int t = 0;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a0 = i * (segs + 1) + j, a1 = a0 + segs + 1;
                    tri[t++] = a0; tri[t++] = a0 + 1; tri[t++] = a1;
                    tri[t++] = a1; tri[t++] = a0 + 1; tri[t++] = a1 + 1;
                }
            var m = new Mesh { name = "torus", vertices = v, normals = n, triangles = tri };
            m.RecalculateBounds();
            return m;
        }

        static GameObject MeshAt(Transform parent, string name, Mesh mesh, Material mat, Vec3 pos, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static readonly Rgba Gold = new Rgba(1.0f, 0.85f, 0.25f), RedRing = new Rgba(1.0f, 0.3f, 0.2f);
        static readonly Rgba Brass = new Rgba(0.85f, 0.65f, 0.3f), FeltL = new Rgba(0.08f, 0.42f, 0.36f);   // layout.gd:138-139

        /// <summary>poker.gd:261-273 + 314-318 + 300-306: the turn rings, the padded rail, the betting line, the lamp.</summary>
        void BuildView()
        {
            if (!Bld.Draws)
                return;
            var c = L.At(PkAt);
            _railMesh ??= Torus(1.0f, 1.16f, 48, 12);
            MeshAt(Root, "Rail", _railMesh, Mats.Lit(new Color(0.2f, 0.08f, 0.07f)), c + new Vec3(0, Top + 0.01f, 0), new Vector3((A + 0.1f) / 1.08f, 0.5f, (B + 0.1f) / 1.08f));
            var line = Bld.Cyl(Root, 1.0, 0.004, c + new Vec3(0, Top + 0.001f, 0), Brass, default, false);   // the betting line
            line.transform.localScale = new Vector3((A - 0.42f) * 2f, 0.002f, (B - 0.42f) * 2f);
            var inner = Bld.Cyl(Root, 1.0, 0.004, c + new Vec3(0, Top + 0.002f, 0), FeltL.Darkened(0.1), default, false);
            inner.transform.localScale = new Vector3((A - 0.44f) * 2f, 0.002f, (B - 0.44f) * 2f);
            _ringMesh ??= Torus(0.2f, 0.235f, 32, 8);
            for (int i = 0; i < Pk.Seats; i++)
            {
                var col = new Color(Gold.R, Gold.G, Gold.B);
                _ringMats[i] = Mats.Glowing(col, col * 3f);
                var r = MeshAt(Root, "TurnRing" + i, _ringMesh, _ringMats[i]!, L.At(PkAt + Rim(i, -0.3f)) + new Vec3(0, Top + 0.004f, 0), new Vector3(1f, 0.25f, 1f));
                r.SetActive(false);
                _rings[i] = r;
            }
            CasinoRoom.PointLight(Root, L.At(PkAt + new Vec3(0, 2.4f, 0)), new Rgba(1, 0.88f, 0.7f), 1.6f, 3.6f);
        }

        /// <summary>poker.gd:1323 + 1405-1408 (client, every frame): the actor's ring while betting, pulsing gold, fast and red
        /// under 6 s.</summary>
        void RingTick()
        {
            int a = Actor;
            bool on = a >= 0 && a < Pk.Seats && Ph == "bet";
            RingAt = on ? a : -1;
            double left = TurnLeft();
            RingRed = on && left < 6.0;
            for (int i = 0; i < Pk.Seats; i++)
            {
                var r = _rings[i];
                if (r == null)
                    continue;
                bool show = on && i == a;
                if (r.activeSelf != show)
                    r.SetActive(show);
                if (!show)
                    continue;
                double pulse = 0.5 + 0.5 * Math.Sin(_cl * 1000.0 / (left < 6.0 ? 90.0 : 220.0));
                var col = RingRed ? RedRing : Gold;
                var cc = new Color(col.R, col.G, col.B);
                if (_ringMats[i] != null)
                {
                    _ringMats[i]!.color = cc;
                    Mats.Glow(_ringMats[i]!, cc * (float)(1.5 + 2.5 * pulse));
                }
            }
        }

        /// <summary>poker.gd:1568-1575 button_label: RAISE reads BET BUTTON before anyone has bet this street.</summary>
        public override string ButtonLabel(string bid)
        {
            int dot = bid.IndexOf('.');
            string act = dot >= 0 ? bid.Substring(dot + 1) : bid;
            if (act != "raise" || N(Opts[0]) > 0 || Ph != "bet")
                return "";
            long pre = 0;
            for (int i = 0; i < Pk.Seats; i++)
                pre = Math.Max(pre, N(Row(i)[3]));
            return pre == 0 ? "BET BUTTON" : "";
        }
    }
}
