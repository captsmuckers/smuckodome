using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Audio = SmuckoDome.Game.Audio.AudioSystem;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-38 (part), scripts/modes/lunch_ui.gd 2112-2286: the world effects every window draws from the relays
    /// (LunchWarsMode.ClientFx): shots (a ball flying from -> to over dur, lobbed ones arc 1.2 m, a trail behind; the
    /// shot's own sounds: towers fire, toys pew, slow ones whoosh mid-air), ground zones (a disc, or a ball for bubble /
    /// timeout, for their time) and the coins you earned (+$N rising off where it came from; a last hit bigger with a coin
    /// sound). Placeholder looks. Not here: the world labels' clutter rule (2288-2355, needs the HUD's panels).
    /// </summary>
    public sealed class LunchWorldFx : MonoBehaviour
    {
        public static readonly Dictionary<string, Rgba> SHOT_COL = new Dictionary<string, Rgba>
        {
            ["pebble"] = new Rgba(0.6f, 0.55f, 0.5f), ["cotton"] = new Rgba(1, 1, 1), ["bubble"] = new Rgba(0.7f, 0.9f, 1.0f, 0.6f), ["ball"] = new Rgba(0.8f, 1.0f, 0.3f),
            ["pea"] = new Rgba(0.4f, 0.85f, 0.3f), ["rock"] = new Rgba(0.5f, 0.45f, 0.4f), ["juice"] = new Rgba(1.0f, 0.7f, 0.25f), ["bottle"] = new Rgba(0.3f, 0.8f, 0.45f),
            ["zap"] = new Rgba(0.6f, 0.9f, 1.0f), ["dart"] = new Rgba(0.95f, 0.3f, 0.25f), ["water"] = new Rgba(0.35f, 0.65f, 1.0f), ["brick"] = new Rgba(0.85f, 0.4f, 0.3f),
            ["glue"] = new Rgba(0.95f, 0.95f, 0.7f), ["block"] = new Rgba(0.98f, 0.78f, 0.2f),
        };
        public static readonly Dictionary<string, Rgba> ZONE_COL = new Dictionary<string, Rgba>
        {
            ["juice"] = new Rgba(1.0f, 0.7f, 0.25f, 0.35f), ["marbles"] = new Rgba(0.7f, 0.75f, 0.9f, 0.4f), ["glue"] = new Rgba(0.95f, 0.95f, 0.75f, 0.45f),
            ["suds"] = new Rgba(0.95f, 0.97f, 1.0f, 0.45f), ["volcano"] = new Rgba(0.9f, 0.35f, 0.15f, 0.45f), ["warn"] = new Rgba(1.0f, 0.4f, 0.2f, 0.3f),
            ["heal"] = new Rgba(0.5f, 1.0f, 0.6f, 0.25f), ["bubble"] = new Rgba(0.7f, 0.9f, 1.0f, 0.35f), ["taunt"] = new Rgba(1.0f, 0.35f, 0.2f, 0.4f),
            ["timeout"] = new Rgba(1.0f, 0.85f, 0.3f, 0.45f),
        };
        static readonly string[] Big = { "rock", "bubble", "bottle", "juice" };
        static readonly string[] Arc = { "juice", "bottle", "brick" };
        public static readonly Rgba GOLD = new Rgba(1.0f, 0.84f, 0.25f);

        public LunchWarsMode M = null!;
        Transform _root = null!;
        sealed class Shot { public GameObject Go = null!; public Vec3 From, To; public double T, Dur; public bool Arc; public string Kind = ""; }
        readonly List<Shot> _shots = new List<Shot>();
        readonly List<(GameObject Go, double Until)> _zones = new List<(GameObject, double)>();
        sealed class Coin { public TextMesh L = null!; public double T; }
        readonly List<Coin> _coins = new List<Coin>();
        readonly Dictionary<Rgba, Material> _mats = new Dictionary<Rgba, Material>();
        /// <summary>(labs) live shots / zones / coins; the last coin's text; the sounds played (event).</summary>
        public int ShotsLive => _shots.Count;
        public int ZonesLive => _zones.Count;
        public int CoinsLive => _coins.Count;
        public string LastCoin = "";
        public readonly List<string> Sounds = new List<string>();
        double Now => Time.realtimeSinceStartupAsDouble;

        public static LunchWorldFx Attach(LunchWarsMode m)
        {
            var f = m.gameObject.AddComponent<LunchWorldFx>();
            f.M = m;
            f._root = new GameObject("LunchWorldFx").transform;
            f._root.SetParent(m.transform, false);
            m.ClientFx += f.OnFx;
            return f;
        }

        void OnDestroy()
        {
            if (M != null)
                M.ClientFx -= OnFx;
        }

        public void OnFx(string kind, object? rec)
        {
            switch (rec)
            {
                case LwShotMsg s: Shoot(s.From, s.To, s.Dur, s.Kind); break;
                case LwZoneMsg z: Zone(z.Pos, z.R, z.Dur, z.Kind); break;
                case LwCoinMsg c: CoinPop(c.At, c.Amount, c.Last); break;
            }
        }

        Material Mat(Rgba c)
        {
            if (_mats.TryGetValue(c, out var m) && m != null)
                return m;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            m = new Material(sh) { name = "lunch_world_fx" };
            var col = new Color(c.R, c.G, c.B, c.A);
            m.color = col;
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", col);
            if (c.A < 1f && m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return _mats[c] = m;
        }

        GameObject Prim(PrimitiveType t, Vec3 at, Material mat)
        {
            var go = GameObject.CreatePrimitive(t);
            var col = go.GetComponent<Collider>();
            if (col != null)
                DestroyImmediate(col);   // (never in the physics, not for a step: see LunchFeel)
            go.transform.SetParent(_root, false);
            go.transform.position = at.ToUnity();
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Rgba ShotCol(string kind) => SHOT_COL.TryGetValue(kind, out var c) ? c : new Rgba(1, 1, 1);

        /// <summary>lunch_ui.gd 2155-2167 shot.</summary>
        public void Shoot(Vec3 from, Vec3 to, double dur, string kind)
        {
            if (_shots.Count > 120)
                return;
            bool big = Array.IndexOf(Big, kind) >= 0;
            var go = Prim(PrimitiveType.Sphere, from, Mat(ShotCol(kind)));
            go.transform.localScale = Vector3.one * (big ? 0.36f : 0.18f);
            _shots.Add(new Shot { Go = go, From = from, To = to, Dur = Math.Max(0.05, dur), Arc = Array.IndexOf(Arc, kind) >= 0, Kind = kind });
            foreach (var (ev, size, pitch, along) in ShotSfx(kind, dur))
            {
                Sounds.Add(ev);
                if (!M.Game.Roster.Dedicated)
                    Audio.At(ev, Vec3.Lerp(from, to, (float)along), size, pitch);
            }
        }

        /// <summary>lunch_ui.gd 2170-2184 shot_sfx (pure): a projectile's sounds [event, size, pitch, where along 0..1].
        /// Towers fire, toys pew, and slow ones (0.35 s and up) whoosh mid-air.</summary>
        public static List<(string Ev, double Size, double Pitch, double Along)> ShotSfx(string kind, double dur)
        {
            var o = new List<(string, double, double, double)>();
            switch (kind)
            {
                case "dart": o.Add(("lw_tower_dart", 1.1, 1.0, 0.0)); break;
                case "water": o.Add(("lw_tower_water", 1.1, 1.0, 0.0)); break;
                case "brick": case "glue": o.Add(("lw_toy_shot", 0.6, kind == "brick" ? 1.0 : 0.8, 0.0)); break;
            }
            if (dur >= 0.35 && kind != "dart" && kind != "water" && kind != "zap")
                o.Add(("lw_flight", 0.6, kind == "pea" || kind == "pebble" || kind == "cotton" ? 1.2 : 0.9, 0.5));
            return o;
        }

        /// <summary>lunch_ui.gd 2187-2208 zone: a disc on the ground (a ball at chest height for bubble / timeout).</summary>
        public void Zone(Vec3 pos, double r, double dur, string kind)
        {
            bool ball = kind == "bubble" || kind == "timeout";
            var c = ZONE_COL.TryGetValue(kind, out var zc) ? zc : new Rgba(1, 1, 1, 0.3f);
            var at = new Vec3(pos.X, ball ? pos.Y + 0.8f : 0.06f, pos.Z);
            var go = Prim(ball ? PrimitiveType.Sphere : PrimitiveType.Cylinder, at, Mat(c));
            float d = (float)(r * 2.0);
            go.transform.localScale = ball ? Vector3.one * d : new Vector3(d, 0.02f, d);
            _zones.Add((go, Now + dur));
        }

        /// <summary>lunch_ui.gd 2233-2251 coin: +$N rising off where it came from (a last hit: bigger, with coins).</summary>
        public void CoinPop(Vec3 at, long amount, bool lastHit)
        {
            if (_coins.Count > 30)
                return;
            if (lastHit)
            {
                Sounds.Add("slot_coins");
                if (!M.Game.Roster.Dedicated)
                    Audio.At("slot_coins", at, 0.6, 1.25);
            }
            var go = new GameObject("coin");
            go.transform.SetParent(_root, false);
            go.transform.position = (at + Vec3.UnitY * 1.2f).ToUnity();
            var l = go.AddComponent<TextMesh>();
            l.text = "+$" + amount;
            l.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (l.font != null)
                go.GetComponent<MeshRenderer>().sharedMaterial = l.font.material;
            l.fontSize = 28;
            l.anchor = TextAnchor.MiddleCenter;
            l.color = new Color(GOLD.R, GOLD.G, GOLD.B, 1f);
            l.characterSize = lastHit ? 0.028f : 0.02f;
            _coins.Add(new Coin { L = l });
            LastCoin = l.text;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>lunch_ui.gd 2254-2286 _fx_tick.</summary>
        public void Tick(double dt)
        {
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                var s = _shots[i];
                s.T += dt;
                double f = Math.Clamp(s.T / s.Dur, 0.0, 1.0);
                var p = Vec3.Lerp(s.From, s.To, (float)f);
                if (s.Arc)
                    p.Y += (float)(Math.Sin(f * Math.PI) * 1.2);
                if (s.Go != null)
                {
                    s.Go.transform.position = p.ToUnity();
                    if (M.Feel != null && s.Kind != "brick")   // (a short trail: thrown things read as shots, not dots)
                        M.Feel.Trail(p, ShotCol(s.Kind), Array.IndexOf(Big, s.Kind) >= 0 ? 1.6 : 1.0);
                }
                if (f >= 1.0)
                {
                    if (s.Go != null)
                        Destroy(s.Go);
                    _shots.RemoveAt(i);
                }
            }
            double now = Now;
            for (int i = _zones.Count - 1; i >= 0; i--)
                if (now >= _zones[i].Until)
                {
                    if (_zones[i].Go != null)
                        Destroy(_zones[i].Go);
                    _zones.RemoveAt(i);
                }
            M.FeedRows.Tick(now);   // (lunch_ui.gd _feed_tick)
            var cam = Camera.main;
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                var c = _coins[i];
                c.T += dt;
                if (c.L != null)
                {
                    c.L.transform.position += Vector3.up * (float)(dt * 0.9);
                    var col = c.L.color;
                    col.a = (float)Math.Clamp(1.6 - c.T, 0.0, 1.0);
                    c.L.color = col;
                    if (cam != null)
                        c.L.transform.rotation = cam.transform.rotation;
                }
                if (c.T > 1.6)
                {
                    if (c.L != null)
                        Destroy(c.L.gameObject);
                    _coins.RemoveAt(i);
                }
            }
        }
    }
}
