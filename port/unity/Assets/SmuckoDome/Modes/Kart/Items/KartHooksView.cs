using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// How one track's rail looks. Add a row to <see cref="Tracks"/> to dress a track's hooks: the colors of the beam, posts and
    /// chains, whether the chains glow, and (for more than paint) its own <see cref="Post"/> and <see cref="Beam"/>. Tracks
    /// without a row get <see cref="Default"/>, a painted steel gantry.
    /// </summary>
    public sealed partial class KartRailTheme
    {
        public Color Steel = new Color(0.98f, 0.72f, 0.1f), Trim = new Color(0.16f, 0.17f, 0.2f), Chain = new Color(0.72f, 0.76f, 0.82f);
        /// <summary>Added light on the chains (black = none).</summary>
        public Color ChainGlow = Color.black;
        /// <summary>The beam's height over the road, and the hanging weapons' middle.</summary>
        public float Height = 4.7f, Hang = 1.35f;
        /// <summary>A post's foot (kit, foot, height of the beam, toward the road); null = a braced steel post.</summary>
        public Action<KartKit, Vector3, float, Vector3>? Post;
        /// <summary>The beam (kit, from, to); null = a girder with a trolley track.</summary>
        public Action<KartKit, Vector3, Vector3>? Beam;
        /// <summary>Where a hook hangs off the beam (kit, there, along the beam); null = a plain block.</summary>
        public Action<KartKit, Vector3, Vector3>? Head;
        /// <summary>What it hangs by (kit, how long; down from the origin); null = a chain.</summary>
        public Action<KartKit, float>? Line;
        /// <summary>Something that hangs there with the weapon and stays (kit; the weapon's middle at the origin).</summary>
        public Action<KartKit>? Holder;
        /// <summary>The look of one row (it knows where on the track it is); null = this one.</summary>
        public Func<SmuckoDome.Core.Kart.KartTrack, SmuckoDome.Core.Kart.BoxRow, KartRailTheme>? At;

        public static readonly KartRailTheme Default = new KartRailTheme();

        static Dictionary<string, KartRailTheme>? _tracks;
        /// <summary>(made when first asked for: the themes are in two files)</summary>
        public static Dictionary<string, KartRailTheme> Tracks => _tracks ??= new Dictionary<string, KartRailTheme>
        {
            // Mount Kaboom: a black iron bar across two basalt columns, its chains red-hot
            ["volcano"] = new KartRailTheme
            {
                Chain = new Color(0.1f, 0.08f, 0.08f), ChainGlow = new Color(1.5f, 0.24f, 0.02f), Post = Basalt, Beam = Iron,
            },
            ["court"] = Pit, ["alley"] = Hoist, ["haunted"] = Cages, ["park"] = Logging, ["jungle"] = Ruins,   // (KartRailThemes.cs)
            ["harbour"] = Spar, ["factory"] = Works, ["snow"] = Lift,   // (KartRailThemes.Three.cs)
            ["beach"] = PierArch,
        };

        public static KartRailTheme Of(string track) => Tracks.TryGetValue(track, out var t) ? t : Default;

        /// <summary>A cluster of six-sided basalt columns, broken off at different heights, a hot seam between them.</summary>
        static void Basalt(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            Color a = new Color(0.3f, 0.25f, 0.27f), b = new Color(0.4f, 0.34f, 0.35f), hot = new Color(1f, 0.42f, 0.06f);
            void Column(Vector3 o, float r, float top, Color c) => k.Column(foot + o + Vector3.down * 0.4f, r, top + 0.4f, c, 6, o.x * 3f + 0.2f);
            Column(Vector3.zero, 0.4f, h + 0.45f, b);
            Column(side * 0.62f - road * 0.1f, 0.36f, h * 0.68f, a);
            Column(-side * 0.6f - road * 0.15f, 0.34f, h * 0.5f, a);
            Column(-road * 0.6f + side * 0.2f, 0.38f, h * 0.82f, a);
            Column(road * 0.45f - side * 0.35f, 0.24f, h * 0.24f, b);
            k.Box(foot + side * 0.34f + road * 0.26f + Vector3.up * h * 0.3f, new Vector3(0.12f, h * 0.55f, 0.12f), hot);
            k.Box(foot - side * 0.33f + road * 0.24f + Vector3.up * h * 0.2f, new Vector3(0.1f, h * 0.36f, 0.1f), hot);
        }

        static void Iron(KartKit k, Vector3 a, Vector3 b)
        {
            var iron = new Color(0.13f, 0.11f, 0.12f);
            k.Rod(a, b, 0.17f, iron, -1f, 8);
            int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 2.2f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                var d = (b - a).normalized * 0.13f;
                k.Rod(p - d, p + d, 0.24f, i % 2 == 0 ? new Color(0.22f, 0.18f, 0.18f) : new Color(0.85f, 0.26f, 0.05f), -1f, 8);
            }
        }
    }

    /// <summary>The rails over the road and what hangs from them (every peer that draws): a lamp in each hook's color, a pool of
    /// its light on the road, the chain, the weapon swinging. Which are there is the server's (KartHooksMsg); the swinging,
    /// the whip of a snatched chain and the new weapon sliding down are each screen's own. No colliders.</summary>
    public sealed class KartHooksView
    {
        sealed class HookView
        {
            public KartHook H = null!;
            public Transform Swing = null!, Hold = null!;
            public Renderer Lamp = null!, Cone = null!, Pool = null!;
            public GameObject? Weapon;
            public KartClass Shown;
            public bool Was, Two;
            public float Whip, Drop = 1f, Phase, Lit;
            public Vector3 Axis;
        }

        readonly KartRaceMode _m;
        readonly List<HookView> _hooks = new List<HookView>();
        readonly List<(Transform T, VehicleBody? To, float Age, Vector3 From)> _flying = new List<(Transform, VehicleBody?, float, Vector3)>();
        Transform? _root;
        float _t;
        Material? _chainM;

        public KartHooksView(KartRaceMode m) { _m = m; }

        /// <summary>(tests, shots) where hook i's weapon is drawn, Unity space.</summary>
        public Vector3 At(int i) => _hooks[i].Hold.position;
        public int Count => _hooks.Count;
        public Transform? Root => _root;
        /// <summary>The last lap: two on every hook, and the lamps burn red-hot.</summary>
        public bool Double;

        public void Build(List<KartHook> hooks)
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root.gameObject);
            _hooks.Clear();
            _root = new GameObject("hooks").transform;
            _root.SetParent(_m.transform, false);
            var th = KartRailTheme.Of(_m.TrackId);
            _chainM = KartKit.Paint;
            if (th.ChainGlow != Color.black)
            {
                _chainM = new Material(KartKit.Paint) { name = "hot chain" };
                _chainM.SetTexture("_EmissionMap", null);
                _chainM.SetColor("_EmissionColor", th.ChainGlow);
            }
            var t = _m.T!;
            for (int row = 0; row < t.HookRows.Count; row++)
                Row(th.At?.Invoke(t, t.HookRows[row]) ?? th, row, hooks.FindAll(h => h.Row == row));
        }

        /// <summary>How high the beam can hang at p: under a tunnel's roof, under it.</summary>
        float Clear(Vec3 p, float want)
        {
            float up = want + 1.2f;
            double f = _m.Ray(p + new Vec3(0, 0.6f, 0), p + new Vec3(0, up, 0));
            return f >= 1.0 ? want : Mathf.Max(3.2f, 0.6f + (float)f * (up - 0.6f) - 0.45f);
        }

        void Row(KartRailTheme th, int row, List<KartHook> hooks)
        {
            var t = _m.T!;
            var br = t.HookRows[row];
            Vec2 c = t.RowCenter(br), rt = t.RowRight(br);
            float g = (float)t.GroundH(c), h = th.Height;
            foreach (var k in hooks)
                h = Mathf.Min(h, Clear(k.Pos, th.Height));
            float edge = (float)(t.W * 0.5 + 1.2);
            // a post on each side where there's room (the right one always: KartTrack.RowOk); else the beam reaches out from the right one
            bool Free(float lat)
            {
                var p = c + rt * lat;
                return t.RoadDist(p).D >= t.W * 0.5 + 0.3 && t.ShortcutDist(p).D >= 3.5 && !t.IsWater(p);
            }
            bool left = Free(-edge), right = Free(edge) || !left;
            Vector3 U(float lat, float y, float along = 0f)
            {
                var p = c + rt * lat + new Vec2(rt.Y, -rt.X) * along;
                return new Vec3(p.X, g + y, p.Y).ToUnity();
            }
            var kit = new KartKit();
            float l0 = left ? -edge : 99f, l1 = right ? edge : -99f;
            foreach (var k in hooks)
            {
                float lat = Vec2.Dot(new Vec2(k.Pos.X, k.Pos.Z) - c, rt);
                l0 = Mathf.Min(l0, lat - 0.5f);
                l1 = Mathf.Max(l1, lat + 0.5f);
            }
            var across = (U(1f, 0f) - U(0f, 0f)).normalized;
            foreach (float s in new[] { -1f, 1f })
            {
                if (s < 0f ? !left : !right)
                    continue;
                var p = c + rt * (s * edge);
                var foot = new Vec3(p.X, (float)t.GroundH(p), p.Y).ToUnity();
                float ph = g + h - foot.y;
                if (th.Post != null)
                    th.Post(kit, foot, ph, across * -s);
                else
                    Steel(kit, th, foot, ph, across * -s);
            }
            Vector3 a = U(l0 - 0.3f, h), b = U(l1 + 0.3f, h);
            if (th.Beam != null)
                th.Beam(kit, a, b);
            else
            {
                var rot = Quaternion.LookRotation(b - a);
                float len = (b - a).magnitude;
                kit.Box((a + b) * 0.5f, new Vector3(0.34f, 0.12f, len), th.Steel, rot);
                kit.Box((a + b) * 0.5f + Vector3.up * 0.34f, new Vector3(0.34f, 0.12f, len), th.Steel, rot);
                int n = Mathf.Max(3, Mathf.RoundToInt(len / 0.9f));
                for (int i = 0; i < n; i++)
                    kit.Box(Vector3.Lerp(a, b, (i + 0.5f) / n) + Vector3.up * 0.17f, new Vector3(0.1f, 0.1f, 0.95f), th.Trim, rot * Quaternion.Euler(i % 2 == 0 ? 22 : -22, 0, 0));
            }
            foreach (var k in hooks)
            {
                // the hook's arm: out from the beam to where the weapon hangs (a staggered row)
                var top = k.Pos.ToUnity();
                top.y = g + h - 0.1f;
                var on = a + (b - a) * Mathf.Clamp01(Vector3.Dot(top - a, b - a) / (b - a).sqrMagnitude);
                on.y = top.y;
                if ((top - on).magnitude > 0.4f)
                    kit.Box((top + on) * 0.5f, new Vector3(0.16f, 0.16f, (top - on).magnitude + 0.3f), th.Trim, Quaternion.LookRotation(top - on));
                if (th.Head != null)
                    th.Head(kit, top, (b - a).normalized);
                else
                    kit.Box(top, new Vector3(0.42f, 0.26f, 0.42f), th.Trim);
                _hooks.Add(Hook(th, k, top, Quaternion.LookRotation(U(0f, 0f, 1f) - U(0f, 0f, 0f))));
            }
            KartKit.Put(_root!, "rail " + row, kit.ToMesh("kart rail"), KartKit.Paint);
        }

        static void Steel(KartKit k, KartRailTheme th, Vector3 foot, float h, Vector3 road)
        {
            var rot = Quaternion.LookRotation(road);
            k.Box(foot + Vector3.up * (h * 0.5f + 0.2f), new Vector3(0.32f, h + 0.5f, 0.32f), th.Steel, rot);
            k.Box(foot + Vector3.up * 0.2f, new Vector3(0.8f, 0.5f, 0.8f), th.Trim, rot);
            for (int i = 0; i < 4; i++)   // black bands
                k.Box(foot + Vector3.up * (0.75f + i * 0.5f), new Vector3(0.335f, 0.22f, 0.335f), th.Trim, rot);
            Vector3 a = foot + Vector3.up * (h - 1.0f), b = foot + Vector3.up * (h - 0.02f) + road * 1.0f;
            k.Box((a + b) * 0.5f, new Vector3(0.16f, 0.16f, (b - a).magnitude), th.Trim, Quaternion.LookRotation(b - a));
        }

        HookView Hook(KartRailTheme th, KartHook h, Vector3 top, Quaternion ahead)
        {
            var v = new HookView { H = h, Phase = h.Row * 1.7f + h.Lane * 2.3f, Was = h.Up, Axis = ahead * Vector3.right };
            v.Swing = new GameObject("hook").transform;
            v.Swing.SetParent(_root, false);
            v.Swing.SetPositionAndRotation(top, ahead);
            float mid = h.Pos.Y - 1.1f + th.Hang, len = Mathf.Max(0.3f, top.y - mid - 0.75f);
            var line = new KartKit();
            if (th.Line != null)
                th.Line(line, len);
            else
                line.Chain(Vector3.zero, len, th.Chain, 0.2f);
            if (th.Holder != null)
            {
                var hold = new KartKit();
                th.Holder(hold);
                KartKit.Put(v.Swing, "holder", hold.ToMesh("kart hook holder"), KartKit.Paint).transform.localPosition = Vector3.down * (top.y - mid);
            }
            KartKit.Put(v.Swing, "chain", line.ToMesh("kart chain"), _chainM!);
            v.Hold = new GameObject("hold").transform;
            v.Hold.SetParent(v.Swing, false);
            v.Hold.localPosition = Vector3.down * (top.y - mid);
            var lamp = KartKit.Put(_root!, "lamp", KartKit.Ball, KartKit.Solid, false);
            lamp.transform.position = top + Vector3.down * 0.05f - ahead * Vector3.forward * 0.42f;
            lamp.transform.localScale = Vector3.one * 0.62f;
            v.Lamp = lamp.GetComponent<Renderer>();
            var cone = KartKit.Put(_root!, "light", ConeMesh, KartKit.Light, false);
            cone.transform.position = top;
            cone.transform.localScale = new Vector3(1f, top.y - (h.Pos.Y - 1.1f), 1f);
            v.Cone = cone.GetComponent<Renderer>();
            var pool = KartKit.Put(_root!, "pool", KartKit.Disc, KartKit.Light, false);
            pool.transform.position = new Vector3(top.x, h.Pos.Y - 1.1f + 0.1f, top.z);
            pool.transform.localScale = Vector3.one * 1.05f;
            pool.transform.rotation = Tilt(h.Pos);
            v.Pool = pool.GetComponent<Renderer>();
            Hang(v);
            return v;
        }

        /// <summary>Flat on the road at p.</summary>
        Quaternion Tilt(Vec3 p)
        {
            double H(float x, float z) => _m.T!.GroundH(new Vec2(p.X + x, p.Z + z));
            var n = new Vec3((float)(H(-1f, 0f) - H(1f, 0f)), 2f, (float)(H(0f, -1f) - H(0f, 1f)));
            return Quaternion.FromToRotation(Vector3.up, n.ToUnity());
        }

        static Mesh? _cone;
        static Mesh ConeMesh => _cone != null ? _cone : _cone = ArtMesh.Lathe(new[] { new Vector2(0.95f, -1f), new Vector2(0.16f, 0f) }, 14, "hook light");

        void Hang(HookView v)
        {
            if (v.Weapon != null)
                UnityEngine.Object.Destroy(v.Weapon);
            v.Shown = v.H.Class;
            v.Weapon = KartWeaponArt.Hanging(v.Hold, v.H.Class, 1.5f);
            v.Two = Double;
            if (Double)   // the last lap: a second one, back to back with it
            {
                var both = new GameObject("two");
                both.transform.SetParent(v.Hold, false);
                v.Weapon.transform.SetParent(both.transform, false);
                v.Weapon.transform.localPosition += new Vector3(-0.42f, 0f, 0f);
                var b = KartWeaponArt.Hanging(both.transform, v.H.Class, 1.5f).transform;
                b.localRotation = Quaternion.Euler(0f, 180f, 0f) * b.localRotation;
                b.localPosition += new Vector3(0.42f, 0f, 0.1f);
                v.Weapon = both;
            }
        }

        /// <summary>A kart tore it off: the chain whips up, the weapon flies to the kart.</summary>
        public void Snatch(int i, VehicleBody? by)
        {
            if (i >= _hooks.Count)
                return;
            var v = _hooks[i];
            v.Whip = 1f;
            if (v.Weapon == null)
                return;
            var w = v.Weapon.transform;
            w.SetParent(_root, true);
            _flying.Add((w, by, 0f, w.position));
            v.Weapon = null;
            v.Was = false;
            if (!Calm.On)
                FxTable.PlayU("sparks", v.Hold.position, 0.7f, "kart");
        }

        public void Frame(float dt)
        {
            _t += dt;
            foreach (var v in _hooks)
            {
                bool up = v.H.Up;
                if (up && (!v.Was || v.Weapon == null || v.Shown != v.H.Class || v.Two != Double))
                {
                    Hang(v);
                    v.Drop = v.Was ? 1f : 0f;
                }
                if (!up && v.Weapon != null)
                {
                    UnityEngine.Object.Destroy(v.Weapon);   // (the snatch message was lost)
                    v.Weapon = null;
                }
                v.Was = up;
                v.Drop = Mathf.Min(1f, v.Drop + dt * 3f);
                v.Whip = Mathf.Max(0f, v.Whip - dt * 0.7f);
                float ease = 1f - (1f - v.Drop) * (1f - v.Drop);
                float sway = Mathf.Sin(_t * 1.9f + v.Phase) * 7f + Mathf.Sin(_t * 3.1f + v.Phase * 2f) * 2.5f;
                float w0 = 1f - v.Whip;   // (up out of the way at once, a moment there, then it falls back and swings itself out)
                float whip = v.Whip <= 0f ? 0f : 100f * Mathf.Min(1f, w0 * 14f) * (w0 < 0.28f ? 1f : v.Whip * 1.39f * Mathf.Cos((w0 - 0.28f) * 13f));
                v.Swing.rotation = Quaternion.AngleAxis(-whip, v.Axis) * Quaternion.LookRotation(Vector3.Cross(v.Axis, Vector3.up)) * Quaternion.Euler(sway * 0.35f, Mathf.Sin(_t * 0.9f + v.Phase) * 22f, sway);
                if (v.Weapon != null)
                    v.Hold.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, ease);
                v.Lit = Mathf.MoveTowards(v.Lit, up ? 1f : 0f, dt * (Calm.On ? 2f : 6f));
                var c = KartWeaponArt.Of(v.H.Class);
                float k = (Calm.On ? v.Lit : v.Lit * (0.92f + 0.08f * Mathf.Sin(_t * 9f + v.Phase)));
                if (Double)   // (its own color, half way to white heat)
                {
                    float hot = Calm.On ? 0.5f : 0.5f + 0.5f * Mathf.Sin(_t * 11f + v.H.Row);
                    c = Color.Lerp(c * 1.3f, new Color(2.6f, 0.5f, 0.12f), hot);
                }
                v.Lamp.transform.localScale = Vector3.one * (Double ? 0.78f : 0.62f);
                KartKit.Tint(v.Lamp, Color.Lerp(new Color(0.12f, 0.12f, 0.13f), c * 1.25f, k));
                KartKit.Tint(v.Cone, c * (0.3f * k));
                KartKit.Tint(v.Pool, c * (0.85f * k));
            }
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                var (w, to, age, from) = _flying[i];
                age += dt;
                float u = age / 0.22f;
                if (u >= 1f || to == null || !to.Valid)
                {
                    UnityEngine.Object.Destroy(w.gameObject);
                    _flying.RemoveAt(i);
                    continue;
                }
                var tr = KartLook.Drawn(to);
                w.position = Vector3.Lerp(from, tr.position + tr.up * 0.7f - tr.forward * 0.9f, u * u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.8f;
                w.Rotate(0f, 900f * dt, 500f * dt);
                w.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.5f, u);
                _flying[i] = (w, to, age, from);
            }
        }
    }
}
