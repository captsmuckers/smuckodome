using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using WorldText = SmuckoDome.Game.World.WorldText;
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
        sealed class ZoneDisc { public GameObject Go = null!; public double Born, Until; public Material Mat = null!; public Color C; }
        readonly List<ZoneDisc> _zones = new List<ZoneDisc>();
        sealed class Coin { public WorldText L = null!; public double T; }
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

        // ------------------------------------------------------------------ pings (lunch_ui.gd 853-962)
        public const double PING_LIFE = 4.0;
        public static readonly Rgba[] PING_COL = { new Rgba(1.0f, 0.3f, 0.25f), new Rgba(0.35f, 0.65f, 1.0f), new Rgba(1.0f, 0.85f, 0.25f), new Rgba(0.4f, 0.95f, 0.45f) };
        readonly List<(GameObject Go, double Born, int K)> _pings = new List<(GameObject, double, int)>();
        /// <summary>(labs) the pings shown now (kind 0 GO, 1 DEFEND, 2 HERE, 3 ON MY WAY).</summary>
        public int PingsLive => _pings.Count;
        /// <summary>The live pings for the minimap (where, kind, age in seconds).</summary>
        public IEnumerable<(Vec3 At, int K, double Age)> PingList()
        {
            double now = Now;
            foreach (var (go, born, k) in _pings)
                if (go != null)
                    yield return (go.transform.position.ToGd(), k, now - born);
        }

        /// <summary>lunch_ui.gd 861-873 _ping's spot (pure): the ground under the crosshair (the camera ray to y = 0 when
        /// it looks down, else 20 m ahead on the flat), at most 60 m from you.</summary>
        public static Vec3 PingSpot(Vec3 me, Vec3 camPos, Vec3 fwd)
        {
            var flat = new Vec3(fwd.X, 0, fwd.Z);
            var spot = me + (flat.LengthSquared() > 0f ? Vec3.Normalize(flat) : new Vec3(0, 0, -1)) * 20f;
            if (fwd.Y < -0.02f)
                spot = camPos + fwd * ((0f - camPos.Y) / fwd.Y);
            var off = new Vec3(spot.X - me.X, 0, spot.Z - me.Z);
            if (off.Length() > 60f)
                off = Vec3.Normalize(off) * 60f;
            return new Vec3(me.X + off.X, 0, me.Z + off.Z);
        }

        /// <summary>G / middle click (lunch_ui.gd _ping): ping the ground under your crosshair.</summary>
        public string PingAtCrosshair()
        {
            if (!M.Game.PlayersByPeer.TryGetValue(M.Game.Net.MyId, out var me) || me == null || !me.Valid || M.Game.Rig == null)
                return "no kid";
            return M.RequestPing(PingSpot(me.Position, M.Game.Rig.CamPosition, M.Game.Rig.Aim()));
        }

        /// <summary>lunch_ui.gd 882-939 show_ping: a beam and a ring on the ground in the ping's colour for 4 s, and its
        /// clink (the icon on top and the minimap flash come with the HUD).</summary>
        public void ShowPing(int k, Vec3 at)
        {
            var c = PING_COL[Math.Clamp(k, 0, 3)];
            var n = new GameObject("ping");
            n.transform.SetParent(_root, false);
            n.transform.position = new Vec3(at.X, 0, at.Z).ToUnity();
            var beam = Prim(PrimitiveType.Cylinder, new Vec3(at.X, 1.3f, at.Z), Mat(new Rgba(c.R, c.G, c.B, 0.6f)));
            beam.transform.SetParent(n.transform, true);
            beam.transform.localScale = new Vector3(0.1f, 1.3f, 0.1f);
            var ring = Prim(PrimitiveType.Cylinder, new Vec3(at.X, 0.08f, at.Z), Mat(new Rgba(c.R, c.G, c.B, 0.7f)));
            ring.transform.SetParent(n.transform, true);
            ring.transform.localScale = new Vector3(1.9f, 0.01f, 1.9f);
            _pings.Add((n, Now, k));
            string ev = k != 3 ? "clink" : "tick";   // (lunch_ui.gd 936: GO high, DEFEND low)
            Sounds.Add(ev);
            if (!M.Game.Roster.Dedicated)
                Audio.At(ev, at, 0.7, k == 0 ? 1.4 : (k == 1 ? 0.9 : 1.15));
        }

        public void OnFx(string kind, object? rec)
        {
            switch (rec)
            {
                case LwPingMsg pg: ShowPing(pg.K, pg.At); break;
                case LwShotMsg s: Shoot(s.From, s.To, s.Dur, s.Kind); break;
                case LwZoneMsg z: Zone(z.Pos, z.R, z.Dur, z.Kind); break;
                case LwCoinMsg c: CoinPop(c.At, c.Amount, c.Last); break;
            }
        }

        Material Mat(Rgba c)
        {
            if (_mats.TryGetValue(c, out var m) && m != null)
                return m;
            var col = new Color(c.R, c.G, c.B, c.A);
            m = SmuckoDome.Game.World.Mats.Unlit(col, "lunch_world_fx", false, false);
            if (c.A < 1f)
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 0;
            return _mats[c] = m;
        }

        GameObject Prim(PrimitiveType t, Vec3 at, Material mat)
        {
            var go = SmuckoDome.Game.World.Mats.Prim(t);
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
            _shots.Add(new Shot { Go = go, From = from, To = to, Dur = Math.Max(SmuckoDome.Game.Feel.Flashing.Reduced ? 0.3 : 0.05, dur), Arc = Array.IndexOf(Arc, kind) >= 0, Kind = kind });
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
            // (its own material: it comes up in half a second and stays so till it's over)
            var zm = new Material(Mat(c));
            var go = Prim(ball ? PrimitiveType.Sphere : PrimitiveType.Cylinder, at, zm);
            float d = (float)(r * 2.0);
            go.transform.localScale = ball ? Vector3.one * d : new Vector3(d, 0.02f, d);
            zm.color = new Color(c.R, c.G, c.B, c.A * 0.4f);
            _zones.Add(new ZoneDisc { Go = go, Born = Now, Until = Now + dur, Mat = zm, C = new Color(c.R, c.G, c.B, c.A) });
            // import pass 2: the spell's magic circle (or shield) over its disc for its time (Hovl); none with Reduce flashing (FxTable.Hold)
            var spell = SmuckoDome.Game.World.FxTable.Hold("zone_" + kind, new Vec3(pos.X, ball ? pos.Y : 0.05f, pos.Z), r, dur, "lunch");
            if (spell != null)
                spell.transform.SetParent(_root, true);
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
            // lunch_ui.gd 2237-2249: billboard, no depth test, fixed size (pixel 0.001; a last hit 0.0014), outline 8
            var l = WorldText.Make(_root, "+$" + amount, Vector3.zero, 28, new Color(GOLD.R, GOLD.G, GOLD.B, 1f), true, lastHit ? 0.0014 : 0.001, 8,
                new Color(0.25f, 0.15f, 0f), "coin");
            l.Overlay = true;
            l.FixedSize = true;
            l.transform.position = (at + Vec3.UnitY * 1.2f).ToUnity();
            _coins.Add(new Coin { L = l });
            LastCoin = l.Text;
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
                    bool large = Array.IndexOf(Big, s.Kind) >= 0;
                    if (M.Feel != null && (large || (!SmuckoDome.Game.Feel.Flashing.Reduced && s.Kind != "brick")))   // (a short trail: thrown things read as shots, not dots; Reduce flashing: only the big ones)
                        M.Feel.Trail(p, ShotCol(s.Kind), large ? 1.6 : 1.0);
                }
                if (f >= 1.0)
                {
                    if (s.Go != null)
                        Destroy(s.Go);
                    // import pass 2: a magic hit where it lands (Hovl), by what was thrown; nothing drew here before
                    var fx = SmuckoDome.Game.World.FxTable.Row("hit_" + s.Kind, "lunch") != null ? "hit_" + s.Kind : "hit";
                    SmuckoDome.Game.World.FxTable.Play(fx, s.To, Array.IndexOf(Big, s.Kind) >= 0 ? 1.5 : 1.0, "lunch");
                    _shots.RemoveAt(i);
                }
            }
            double now = Now;
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            foreach (var z in _zones)
                if (z.Go != null)
                    z.Mat.color = !calm ? z.C : new Color(z.C.r, z.C.g, z.C.b, z.C.a * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((float)(now - z.Born) / 0.6f)) * Mathf.Lerp(0.3f, 1f, Mathf.Clamp01((float)(z.Until - now) / 0.4f)));
            for (int i = _zones.Count - 1; i >= 0; i--)
                if (now >= _zones[i].Until)
                {
                    if (_zones[i].Go != null)
                        Destroy(_zones[i].Go);
                    Destroy(_zones[i].Mat);
                    _zones.RemoveAt(i);
                }
            M.FeedRows.Tick(now);   // (lunch_ui.gd _feed_tick)
            for (int i = _pings.Count - 1; i >= 0; i--)
                if (now - _pings[i].Born >= PING_LIFE || _pings[i].Go == null)
                {
                    if (_pings[i].Go != null)
                        Destroy(_pings[i].Go);
                    _pings.RemoveAt(i);
                }
            var cam = Camera.main;
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                var c = _coins[i];
                c.T += dt;
                if (c.L != null)
                {
                    c.L.transform.position += Vector3.up * (float)(dt * 0.9);
                    var col = c.L.Color;
                    col.a = (float)Math.Clamp(1.6 - c.T, 0.0, 1.0);
                    c.L.Color = col;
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
