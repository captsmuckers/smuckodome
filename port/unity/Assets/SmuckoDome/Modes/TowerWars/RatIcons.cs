using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static SmuckoDome.Modes.TowerWars.RatMesh;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// RAT RACE's button pictures: Resources/RatRace/icons.png (a tile a rig, branch, animal and order) and crews.png (each crew's five rigs
    /// together), both drawn from the game's own models by tools/rat_icons.sh. <see cref="Of"/> gives a tile by the ids Core's card already
    /// carries ("t12", "t12_1", "c5", "up", "sell" ...). A new model or name here: run the script again.
    /// </summary>
    public static class RatIcons
    {
        public const int Cols = 12, Tile = 128, CrewW = 320, CrewH = 200;
        static readonly string[] Orders = { "up", "sell", "research", "back", "all", "cancel", "face", "water", "flamingo", "party", "gift" };

        /// <summary>The tiles in the atlas' order: "r<crew><slot>_<level>" for rigs (2, and the branches 4 and 5), "v:<animal>", the orders.</summary>
        public static readonly List<string> Names = Make();
        static readonly Dictionary<string, int> Index = new Dictionary<string, int>();

        static List<string> Make()
        {
            var o = new List<string>();
            for (int c = 0; c < 5; c++)
                for (int s = 0; s < 5; s++)
                    foreach (int lv in new[] { 2, 4, 5 })
                        o.Add("r" + c + s + "_" + lv);
            foreach (var l in new[] { RatVermin.Ltw, RatVermin.Tltw })
                foreach (var v in l)
                    if (!o.Contains("v:" + v))
                        o.Add("v:" + v);
            o.AddRange(Orders);
            return o;
        }

        static Texture2D? _tex, _crews;
        static readonly Dictionary<string, Sprite?> Sprites = new Dictionary<string, Sprite?>();

        static Sprite? Cut(string name)
        {
            if (Sprites.TryGetValue(name, out var s))
                return s;
            if (Index.Count == 0)
                for (int i = 0; i < Names.Count; i++)
                    Index[Names[i]] = i;
            _tex ??= Resources.Load<Texture2D>("RatRace/icons");
            if (_tex == null || !Index.TryGetValue(name, out int k))
                return Sprites[name] = null;
            float px = _tex.width / (float)Cols, py = _tex.height / (float)((Names.Count + Cols - 1) / Cols);
            return Sprites[name] = Sprite.Create(_tex, new Rect(k % Cols * px, _tex.height - (k / Cols + 1) * py, px, py), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>The picture for a card's icon id (null: none, the caller writes something). team: the team game's own kinds.</summary>
        public static Sprite? Of(string id, bool team)
        {
            if (id.Length > 1 && (id[0] == 't' || id[0] == 'c') && char.IsDigit(id[1]))
            {
                int u = id.IndexOf('_');
                if (!int.TryParse(u < 0 ? id.Substring(1) : id.Substring(1, u - 1), out int k))
                    return null;
                if (id[0] == 'c')
                {
                    var l = team ? RatVermin.Tltw : RatVermin.Ltw;
                    return k < l.Length ? Cut("v:" + l[k]) : null;
                }
                int lv = u < 0 ? 2 : id[u + 1] == '0' ? 4 : 5;
                var (c, s, v) = team ? RatRigs.OfTltw(k, lv) : RatRigs.OfLtw(k, lv);
                return Cut("r" + c + s + "_" + v);
            }
            return Cut(id);
        }

        /// <summary>A crew's five rigs together.</summary>
        public static Sprite? CrewOf(int c)
        {
            string id = "crew" + c;
            if (Sprites.TryGetValue(id, out var s))
                return s;
            _crews ??= Resources.Load<Texture2D>("RatRace/crews");
            if (_crews == null)
                return Sprites[id] = null;
            float w = _crews.width / 5f;
            return Sprites[id] = Sprite.Create(_crews, new Rect(c * w, 0, w, _crews.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Puts a picture on an element (null: takes it off).</summary>
        public static void Put(VisualElement e, Sprite? s)
        {
            if (s == null)
            {
                e.style.backgroundImage = StyleKeyword.None;
                return;
            }
            e.style.backgroundImage = Background.FromSprite(s);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        }

        // ------------------------------------------------------------------ the studio (Tests/PlayMode/RatStudioTests.cs)

        /// <summary>From where a tile is taken.</summary>
        public static Quaternion View(string name) => name[0] == 'r' && char.IsDigit(name[1]) ? Quaternion.Euler(32f, 205f, 0f) : name.StartsWith("v:", StringComparison.Ordinal) ? Quaternion.Euler(26f, 232f, 0f) : Quaternion.Euler(18f, 180f, 0f);

        public static void Stage(string name, Transform at)
        {
            if (name[0] == 'r' && char.IsDigit(name[1]))
            {
                var r = RatRig.Put(at, Vector3.zero, (name[1] - '0', name[2] - '0', name[4] - '0'), 0, 1f, "icon");
                foreach (Transform t in r.Go.transform)
                    if (t.name == "head")
                        t.localRotation = Quaternion.identity;
                return;
            }
            if (name.StartsWith("v:", StringComparison.Ordinal))
            {
                Set(RatMesh.Put(at, RatVermin.Get(name.Substring(2)).Mesh, Vector3.zero, "icon"), new Vector4(0.9f, 1f, 0, 0));
                return;
            }
            var b = new RatMesh();
            Sign(name, b);
            Set(RatMesh.Put(at, b.Done("icon " + name), Vector3.zero, "icon"), Vector4.zero);
        }

        public static void StageCrew(int c, Transform at)
        {
            var x = new[] { -0.75f, 0.75f, -1.65f, 1.65f, 0f };
            var z = new[] { 0.65f, 0.65f, -0.55f, -0.55f, -0.75f };
            for (int s = 0; s < 5; s++)
            {
                var r = RatRig.Put(at, new Vector3(-x[s], 0, z[s]), (c, s, s == 4 ? 3 : 2), 0, 1f, "crew");
                foreach (Transform t in r.Go.transform)
                    if (t.name == "head")
                        t.localRotation = Quaternion.Euler(0, x[s] * -14f, 0);
            }
        }

        /// <summary>The orders' own little models.</summary>
        static void Sign(string name, RatMesh b)
        {
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            Color green = C(0.35f, 0.95f, 0.3f, 0.45f), steel = C(0.72f, 0.76f, 0.82f), red = C(0.95f, 0.12f, 0.08f, 0.3f), gold = C(1f, 0.76f, 0.15f, 0.25f), note = C(0.35f, 0.7f, 0.35f, 0.15f), dark = C(0.08f, 0.08f, 0.1f);
            void Arrow(float y, Color c) { b.Box(V(-0.2f, y, 0), V(0.62f, 0.2f, 0.16f), c, 0.03f, Quaternion.Euler(0, 0, 42f)); b.Box(V(0.2f, y, 0), V(0.62f, 0.2f, 0.16f), c, 0.03f, Quaternion.Euler(0, 0, -42f)); }
            switch (name)
            {
                case "up": Arrow(0.75f, green); Arrow(0.35f, green); break;
                case "back": b.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -90f)); Arrow(0.5f, steel); break;   // (the picture is taken from the front: it points left)
                case "cancel": foreach (int s in new[] { -1, 1 }) b.Box(V(0, 0.5f, 0), V(1.1f, 0.24f, 0.18f), red, 0.04f, Quaternion.Euler(0, 0, s * 45f)); break;
                case "sell": case "gift":
                    for (int i = 0; i < (name == "sell" ? 4 : 2); i++) { b.Box(V(i % 2 * 0.05f, 0.09f + i * 0.17f, 0), V(1.0f, 0.15f, 0.55f), note, 0.02f, Quaternion.Euler(0, i * 7f - 8f, 0)); b.Box(V(i % 2 * 0.05f, 0.09f + i * 0.17f, 0), V(0.2f, 0.165f, 0.57f), C(0.95f, 0.92f, 0.8f), 0.01f, Quaternion.Euler(0, i * 7f - 8f, 0)); }
                    if (name == "gift") foreach (int s in new[] { -1, 1 }) { b.Ball(V(s * 0.33f, 0.52f, 0.08f), V(0.2f, 0.12f, 0.16f), C(0.85f, 0.6f, 0.45f), 8); b.Cyl(V(s * 0.4f, 0.52f, 0.08f), V(s * 0.85f, 0.62f, 0), 0.1f, 0.13f, s < 0 ? C(0.15f, 0.2f, 0.45f) : C(0.5f, 0.12f, 0.12f), 9); }
                    else for (int i = 0; i < 3; i++) b.Cyl(V(0.36f, 0.76f + i * 0.07f, 0.18f), V(0.36f, 0.81f + i * 0.07f, 0.18f), 0.2f, 0.2f, gold, 14);
                    break;
                case "research":
                    b.Box(V(0, 0.5f, -0.1f), V(1.05f, 0.85f, 0.05f), C(0.08f, 0.25f, 0.7f, 0.25f), 0.02f); for (int i = 0; i < 4; i++) { b.Box(V(0, 0.22f + i * 0.19f, -0.065f), V(0.95f, 0.012f, 0.01f), C(0.7f, 0.85f, 1f, 0.6f), 0f); b.Box(V(-0.36f + i * 0.24f, 0.5f, -0.065f), V(0.012f, 0.78f, 0.01f), C(0.7f, 0.85f, 1f, 0.6f), 0f); }
                    b.M = Matrix4x4.TRS(V(0.05f, 0.5f, 0.08f), Quaternion.Euler(0, 0, 40f), Vector3.one); b.Gloss = 0.8f; b.Box(V(0, 0, 0), V(0.15f, 0.8f, 0.1f), steel, 0.03f); foreach (int s in new[] { -1, 1 }) { b.Box(V(-0.12f, s * 0.48f, 0), V(0.12f, 0.3f, 0.1f), steel, 0.03f, Quaternion.Euler(0, 0, s * 12f)); b.Box(V(0.12f, s * 0.48f, 0), V(0.12f, 0.3f, 0.1f), steel, 0.03f, Quaternion.Euler(0, 0, -s * 12f)); }
                    break;
                case "all": for (int i = 0; i < 4; i++) { float x = (i % 2 - 0.5f) * 0.58f, y = 0.5f + (i / 2 - 0.5f) * 0.58f; b.Box(V(x, y, 0), V(0.46f, 0.46f, 0.12f), gold, 0.04f); b.Box(V(x, y, 0.05f), V(0.28f, 0.28f, 0.06f), dark, 0.02f); } break;
                case "face":   // (a hard hat: whoever runs this alley)
                    b.Gloss = 0.7f; b.Lathe(V(0, 0.2f, 0), new[] { (0.62f, 0f, gold), (0.62f, 0.06f, gold), (0.46f, 0.09f, gold), (0.44f, 0.26f, gold), (0.32f, 0.44f, gold), (0f, 0.52f, gold) }, 18); b.Box(V(0, 0.6f, 0), V(0.13f, 0.26f, 0.8f), C(1f, 0.85f, 0.35f, 0.3f), 0.05f); b.Box(V(0, 0.42f, 0.42f), V(0.22f, 0.18f, 0.12f), C(1f, 0.97f, 0.8f, 1f), 0.03f);
                    break;
                case "water":   // (MORE MUSCLE: brass knuckles)
                    b.Gloss = 0.9f; for (int i = 0; i < 4; i++) b.Ring(V((i - 1.5f) * 0.3f, 0.66f, 0), Vector3.forward, 0.145f, 0.055f, gold, 14, 7); b.Box(V(0, 0.36f, 0), V(1.05f, 0.24f, 0.14f), gold, 0.06f); foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.45f, 0.5f, 0), V(0.12f, 0.2f, 0.12f), gold, 0.03f); break;
                case "flamingo": Set0(b); break;
                case "party":   // (BLOCK PARTY: dynamite)
                    foreach (var p in new[] { V(-0.22f, 0, 0), V(0.22f, 0, 0), V(0, 0, 0.2f), V(0, 0, -0.16f) }) b.Cyl(p + V(0, 0.05f, 0), p + V(0, 0.8f, 0), 0.19f, 0.19f, red, 12, C(0.9f, 0.8f, 0.6f)); b.Box(V(0, 0.42f, 0), V(0.86f, 0.12f, 0.8f), dark, 0.03f); b.Tube(new[] { V(0, 0.8f, 0.1f), V(0.08f, 1.0f, 0.1f), V(0.26f, 1.06f, 0.1f) }, 0.03f, 0.03f, C(0.85f, 0.8f, 0.6f)); b.Ball(V(0.28f, 1.07f, 0.1f), 0.1f, C(1f, 0.8f, 0.25f, 1f)); break;
            }
        }

        static void Set0(RatMesh b)
        {
            var pink = C(1f, 0.2f, 0.4f, 1f); var blue = C(0.3f, 0.7f, 1f, 1f);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            b.Box(V(0, 0.55f, -0.08f), V(1.0f, 1.0f, 0.06f), C(0.07f, 0.07f, 0.09f), 0.04f);
            b.Tube(new[] { V(-0.32f, 0.9f, 0), V(0.32f, 0.9f, 0), V(0, 0.52f, 0), V(-0.32f, 0.9f, 0) }, 0.045f, 0.045f, pink, 7);
            b.Tube(new[] { V(0, 0.52f, 0), V(0, 0.22f, 0) }, 0.045f, 0.045f, pink, 7); b.Tube(new[] { V(-0.2f, 0.2f, 0), V(0.2f, 0.2f, 0) }, 0.045f, 0.045f, pink, 7);
            b.Ball(V(0.08f, 0.8f, 0.02f), 0.08f, C(0.6f, 1f, 0.3f, 1f), 8); b.Tube(new[] { V(0.08f, 0.8f, 0.03f), V(0.36f, 1.0f, 0.03f) }, 0.025f, 0.025f, blue, 5);
        }
    }
}
