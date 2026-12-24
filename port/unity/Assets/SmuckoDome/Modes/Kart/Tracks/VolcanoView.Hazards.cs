using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Mount Kaboom's hazards and its eruption on the screen: every piece is put where <see cref="KaboomMotion"/> (Core's own
    /// hazard shapes) says it is at the race clock, each drawn frame; nothing here remembers anything but which sounds have
    /// played. Each hazard shows where it will hit through its warning (a glowing ring the size of its reach, a pour starting,
    /// dust at the cleft), fills exactly that while it hits, and leaves a mark that fades.
    /// </summary>
    public sealed partial class VolcanoView
    {
        /// <summary>A moving piece: its transform, renderer and the numbers it is tinted by.</summary>
        sealed class Piece
        {
            public GameObject G = null!;
            public Renderer R = null!;
            public void Show(bool on)
            {
                if (G.activeSelf != on)
                    G.SetActive(on);
            }
            public void At(Vector3 p, Vector3 scale)
            {
                G.transform.localPosition = p;
                G.transform.localScale = scale;
            }
        }

        static readonly int CoverId = Shader.PropertyToID("_Cover"), GlowId = Shader.PropertyToID("_Glow"), BaseId = Shader.PropertyToID("_BaseColor"),
            EmitId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb = null!;

        sealed class Vent { public KartHazard H = null!; public Piece Ring = null!, Mouth = null!, Jet = null!; public Piece[] Puffs = null!; public Light? L; public Vec2 P; }
        sealed class Fall { public KartHazard H = null!; public Mesh Sheet = null!; public Vector3[] V = null!; public Color[] C = null!; public Piece Body = null!, Pool = null!; public Piece[] Spray = null!; public double Lat; public Light? L; }
        sealed class Boulder { public KartHazard H = null!; public Piece Ball = null!; public Piece[] Dust = null!; public Light? L; }
        sealed class Bomb { public KartHazard H = null!; public Piece Ball = null!, Shadow = null!, Ring = null!, Patch = null!, Scorch = null!, Flash = null!; public Piece[] Trail = null!, Flames = null!; public Light? L; }

        readonly List<Vent> _vents = new List<Vent>();
        readonly List<Fall> _falls = new List<Fall>();
        readonly List<Boulder> _rocks = new List<Boulder>();
        readonly List<Bomb> _bombs = new List<Bomb>();
        KartHazard? _flood, _surge;
        Piece? _spill, _tongue;
        Piece[] _spurt = Array.Empty<Piece>(), _smoke = Array.Empty<Piece>(), _drops = Array.Empty<Piece>();
        Piece? _jet;
        readonly List<GameObject> _lake = new List<GameObject>();
        Light? _blastLight, _jetLight;
        readonly List<(Light L, float I, float Ph)> _lakeLights = new List<(Light, float, float)>();
        Color _ambient;
        bool _hasAmbient;
        double _t0;
        Material _steam = null!, _smokeM = null!, _hotM = null!, _dustM = null!, _shadowM = null!, _ringM = null!, _bombM = null!, _patchM = null!, _flameM = null!, _glowM = null!;
        Mesh _ball = null!, _puff = null!, _cloud = null!, _ringMesh = null!, _disc = null!, _flameMesh = null!;

        /// <summary>The lip the lava pours over, on the west gate (height, and how far out in front of it).</summary>
        const float LipY = 11.6f;
        /// <summary>Where the lake's jet stands: in the lake's wide east half, off the causeway.</summary>
        static readonly Vec2 JetAt = V(-70, -34);

        Piece Make(string name, Mesh mesh, Material mat, bool shadow = false)
        {
            var g = RockMesh.Put(Root, name, mesh, mat, shadow)!;
            g.SetActive(false);
            return new Piece { G = g, R = g.GetComponent<Renderer>() };
        }

        Piece[] Many(string name, int n, Mesh mesh, Material mat)
        {
            var o = new Piece[n];
            for (int i = 0; i < n; i++)
                o[i] = Make(name, mesh, mat);
            return o;
        }

        void Emit(Piece p, Color e)
        {
            _mpb.Clear();
            _mpb.SetColor(EmitId, Calm.Glow(p, e, true));
            p.R.SetPropertyBlock(_mpb);
        }

        void Tint(Piece p, Color c)
        {
            _mpb.Clear();
            _mpb.SetColor(BaseId, c);
            p.R.SetPropertyBlock(_mpb);
        }

        void LavaOf(Piece p, float cover, float glow)
        {
            _mpb.Clear();
            _mpb.SetFloat(CoverId, cover);
            _mpb.SetFloat(GlowId, glow);
            p.R.SetPropertyBlock(_mpb);
        }

        /// <summary>Everything the hazards draw with (visual only; hidden until its moment).</summary>
        void HazardLooks()
        {
            if (!Draws)
                return;
            _mpb = new MaterialPropertyBlock();
            _ball = RockMesh.Ball(3, 0.28f, false);
            _puff = RockMesh.Ball(5, 0.12f, true, 14, 9);
            _cloud = RockMesh.Cloud(4);
            _ringMesh = RockMesh.Ring(0.88f);
            _disc = RockMesh.Ring(0f);
            var fm = new RockMesh();
            fm.Spike(Vector3.zero, 0.5f, 1.6f, 9, 5);
            _flameMesh = fm.ToMesh("flame");
            _steam = SoftPuff.Mat(new Color(0.98f, 0.92f, 0.86f, 0.9f), "kaboom_steam");
            _smokeM = Mats.Lit(new Color(0.34f, 0.27f, 0.29f), "kaboom_smoke");
            _smokeM.SetFloat("_Smoothness", 0f);
            Mats.Glow(_smokeM, Color.black);
            _dustM = SoftPuff.Mat(new Color(0.8f, 0.66f, 0.56f, 0.85f), "kaboom_dust");
            _hotM = Flowing("kaboom_blob", 0.4f, 0.15f, 1.9f, 0.9f, 1f);
            _flameM = Mats.Glowing(new Color(0.7f, 0.25f, 0.03f), new Color(1.9f, 0.72f, 0.1f), "kaboom_flame");
            _glowM = Mats.Glowing(new Color(0.6f, 0.16f, 0.02f), new Color(1.35f, 0.3f, 0.03f), "kaboom_drop");
            _shadowM = Mats.Unlit(new Color(0.02f, 0.01f, 0.01f, 0.55f), "kaboom_shadow");
            _ringM = Mats.Glowing(new Color(0.12f, 0.05f, 0.03f), new Color(1.6f, 0.5f, 0.06f), "kaboom_ring");
            _bombM = Flowing("kaboom_bomb", 0.2f, 0.7f, 1.9f, 1.5f, 1f);
            _patchM = Flowing("kaboom_patch", 0.15f, 0.3f, 1.5f, 1.0f, 1f);
            Eruption();
            foreach (var h in T.Hazards)
                switch (h.Id)
                {
                    case "geyser": MakeVent(h); break;
                    case "fall": MakeFall(h); break;
                    case "boulder": MakeBoulder(h); break;
                    case "bomb": MakeBomb(h); break;
                    case "flood": _flood = h; MakeFlood(h); break;
                    case "surge": _surge = h; MakeSurge(h); break;
                }
            // the pack's lava is lit by lamps as well as its own glow: they burn it out to a flat yellow, so none reaches it
            foreach (var g in LavaTops)
                if (g != null)
                    g.layer = LavaLayer;
            foreach (var g in _lake)
                g.layer = LavaLayer;
            foreach (var part in Scenery())
                foreach (var l in part.GetComponentsInChildren<Light>(true))
                    l.cullingMask &= ~(1 << LavaLayer);
        }

        /// <summary>Unity's own TransparentFX layer: drawn by every camera, left out by this track's lamps.</summary>
        const int LavaLayer = 1;

        Light? Lamp(Rgba c, double range)
        {
            var l = Lights.Omni(Root, Vec3.Zero, c, range, 0.0);
            if (l != null)
                l.enabled = false;
            return l;
        }

        static void Glare(Light? l, Vector3 at, float intensity) => Calm.Light(l, intensity, at);

        // ------------------------------------------------------------------ every frame

        /// <summary>The whole show at race time t.</summary>
        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            EruptionFrame(t, now);
            foreach (var v in _vents) VentFrame(v, t);
            foreach (var f in _falls) FallFrame(f, t, now);
            foreach (var r in _rocks) RockFrame(r, t);
            foreach (var b in _bombs) BombFrame(b, t, now);
            LakeFrame(t, now);
            CrowdFrame(now, T.Erupt != null ? (float)KaboomMotion.Blast(T.Erupt, t) : 0f);
            Sounds(_t0, t);
            _t0 = t;
        }

        // ------------------------------------------------------------------ the fumaroles

        void MakeVent(KartHazard h)
        {
            float r = (float)h.R;
            var p = h.A;
            // a scorched, sulphur-rimmed plate as wide as the jet, always there
            var plate = RockMesh.Put(Root, "vent plate", _disc, Rocky(new Color(0.2f, 0.16f, 0.13f), "kaboom_vent"), false)!;
            plate.transform.localPosition = U(p, 0.058);
            plate.transform.localScale = new Vector3(r, 1f, r);
            var sul = RockMesh.Put(Root, "vent rim", _ringMesh, Mats.Lit(new Color(0.72f, 0.6f, 0.16f), "kaboom_sulphur"), false)!;
            sul.transform.localPosition = U(p, 0.063);
            sul.transform.localScale = new Vector3(r, 1f, r);
            var v = new Vent { H = h, P = p, Ring = Make("vent glow", _ringMesh, _ringM), Mouth = Make("vent mouth", _disc, _patchM), Jet = Make("vent jet", _puff, _hotM), Puffs = Many("steam", 16, SoftPuff.Quad, _steam) };
            v.L = Lamp(Col(1.0, 0.6, 0.3), 18.0);
            var cone = new RockMesh();
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2f / 9f;
                cone.Butte(U(p, 0.0f) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.95f, 0.34f, 0.3f, 0.2f, k * 40f, 1000 + k, 5, 0.6f);
            }
            cone.Commit(Root, "vent stones", _stone, false);
            _vents.Add(v);
        }

        void VentFrame(Vent v, double t)
        {
            var (s, u0) = v.H.At(t);
            float u = (float)u0, r = (float)v.H.R;
            double since = KaboomMotion.Since(v.H, t);
            bool warn = s == KartHazardState.Warn, on = s == KartHazardState.Active;
            bool tail = since >= 0.0 && since < 0.7;
            v.Mouth.Show(true);
            float heat = warn ? u : on ? 1f : 0f;
            v.Mouth.At(U(v.P, 0.07), new Vector3(0.7f + 0.9f * heat, 1f, 0.7f + 0.9f * heat));
            LavaOf(v.Mouth, 1f, 0.45f + 1.1f * heat);
            float pulse = Calm.Mark(v.H, t);   // (the ring comes up once and stays till it's over)
            v.Ring.Show(pulse > 0.01f);
            if (pulse > 0.01f)
            {
                v.Ring.At(U(v.P, 0.075), new Vector3(r, 1f, r));
                Emit(v.Ring, new Color(2.0f, 0.7f, 0.08f) * pulse);
            }
            v.Jet.Show(on || tail);
            float h = on ? 7.5f * Mathf.Min(1f, u * 6f) : tail ? 7.5f * (1f - (float)since / 0.7f) : 0f;
            if (on || tail)
            {
                float wide = 0.75f * SoftPuff.Near(Root.TransformPoint(U(v.P, 0.0)), 0.75f, true);
                v.Jet.At(U(v.P, h * 0.42f), new Vector3(wide, h * 0.55f, wide));
            }
            float time = (float)t;
            for (int i = 0; i < v.Puffs.Length; i++)
            {
                var p = v.Puffs[i];
                if (!(warn || on || tail))
                {
                    p.Show(false);
                    continue;
                }
                float a = KaboomMotion.H(i, 1) * Mathf.PI * 2f;
                float f = Mathf.Repeat((Calm.On ? time * 0.45f + KaboomMotion.H(i, 2) : time * (on ? 1.5f : 0.8f) + KaboomMotion.H(i, 2)), 1f);   // (two seconds and more for each puff's way: they swell and go slowly)
                if (warn)
                {
                    // hissing: little wisps out of the mouth, more and higher
                    bool w = i < 3 + 6 * u;
                    p.Show(w);
                    float sz = (0.18f + 0.3f * u) * Mathf.Sin(f * Mathf.PI);
                    p.At(U(v.P + V(Math.Cos(a), Math.Sin(a)) * (0.5f + 0.5f * f), 0.2f + f * (0.8f + 1.8f * u)), Vector3.one * Mathf.Max(sz, 0.001f));
                    continue;
                }
                float fade = tail ? 1f - (float)since / 0.7f : Mathf.Min(1f, u * 8f);
                p.Show(true);
                if (i < 9)
                {
                    // the skirt: a ring of steam filling the disc that hurts
                    float ring = (r - 0.75f) * (0.72f + 0.28f * Mathf.Sin(f * Mathf.PI));
                    float b = i * Mathf.PI * 2f / 9f + time * 0.8f;
                    p.At(U(v.P + V(Math.Cos(b), Math.Sin(b)) * ring, 0.55f + 0.5f * f), Vector3.one * (0.8f + 0.25f * Mathf.Sin(f * Mathf.PI)) * fade);
                }
                else
                    p.At(U(v.P + V(Math.Cos(a), Math.Sin(a)) * (0.4f + 1.5f * f), 1.5f + f * 7.5f), Vector3.one * (0.75f + 1.1f * f) * Mathf.Sin(Mathf.Min(1f, f * 1.15f) * Mathf.PI) * 1.2f * fade);
            }
            for (int i = 0; i < v.Puffs.Length; i++)
                SoftPuff.Face(v.Puffs[i].G.transform, i * 47f + time * (i % 2 == 0 ? 20f : -17f));
            Glare(v.L, U(v.P, 1.6), on ? 22f : warn ? 11f * u : 0f);
        }

        // ------------------------------------------------------------------ the lava fall

        const int FallU = 9, FallV = 14;

        void MakeFall(KartHazard h)
        {
            // where it is across the west gate's road
            double lat = _west.To(h.A).Lat;
            var f = new Fall { H = h, Lat = lat };
            var b = new RockMesh();
            // (a flattened tube: its front, round the edge, its back; HalfW across, HalfL deep)
            b.Sheet(FallU * 2 - 1, FallV, (float)h.HalfW * 4f, LipY, (u, v) => Vector3.zero, (u, v) => 1f);
            f.Sheet = b.ToMesh("lava fall");
            f.Sheet.MarkDynamic();
            f.V = f.Sheet.vertices;
            f.C = f.Sheet.colors;
            _fallM ??= Flowing("kaboom_fall", (Calm.On ? 1.7f : 9f), 0.4f, 1.45f, 2.1f, 7f);
            _fallM.SetFloat("_Near", 4.2f);   // (the chase camera goes through it behind a kart that went round: it opens)
            f.Body = Make("lava fall", f.Sheet, _fallM);
            f.Pool = Make("lava fall pool", PoolMesh(h), _patchM);
            f.Spray = Many("lava spray", 12, _puff, _glowM);
            f.L = Lamp(Col(1.0, 0.45, 0.12), 24.0);
            _falls.Add(f);
        }

        Material? _fallM;

        /// <summary>A flat pool exactly over a box hazard, a little ragged past its edge.</summary>
        Mesh PoolMesh(KartHazard h)
        {
            var b = new RockMesh();
            float l = (float)h.HalfL, w = (float)h.HalfW;
            var right = new Vec2(-h.Dir.Y, h.Dir.X);
            b.Sheet(9, 7, w * 2f + 1.2f, l * 2f + 1.2f, (u, v) => U(h.A + h.Dir * ((v - 0.5f) * 2f * (l + 0.6f)) + right * ((u - 0.5f) * 2f * (w + 0.6f)), 0.085),
                (u, v) => 1.9f - 1.6f * Mathf.Max(Mathf.Abs(u - 0.5f) * 2f * (w + 0.6f) - w + 0.2f, Mathf.Abs(v - 0.5f) * 2f * (l + 0.6f) - l + 0.2f) / 0.6f);
            return b.ToMesh("pool");
        }

        void FallFrame(Fall f, double t, float now)
        {
            var (s, u) = f.H.At(t);
            var (low, high) = KaboomMotion.Curtain(f.H, t);
            float w = (float)f.H.HalfW, l = (float)f.H.HalfL;
            double axis = _west.To(f.H.A).S;
            // idle: a few threads still run off the lip, so the half that's coming can be told from the one that's gone
            float yLow = Mathf.Lerp(LipY, 0f, (float)low), yHigh = Mathf.Lerp(LipY, 0f, (float)high);
            bool full = low > 0.0 && high < 1.0;
            f.Body.Show(full);
            if (full)
            {
                int nu = FallU * 2 - 1, k = 0;
                for (int j = 0; j < FallV; j++)
                {
                    float y = Mathf.Lerp(yHigh, yLow, (float)j / (FallV - 1));
                    // (it leaves the lip narrow and thin, and spreads to all of its box by the time it can touch a kart)
                    float sp = Mathf.SmoothStep(0.88f, 1f, Mathf.InverseLerp(LipY, 5f, y)), th = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(LipY, 4f, y));
                    for (int i = 0; i < nu; i++, k++)
                    {
                        float a = Mathf.PI * 2f * i / (nu - 1);
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        // (a rounded box: it fills its hazard's corners)
                        float m = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), 5f) + Mathf.Pow(Mathf.Abs(sa), 5f), 0.2f);
                        float wob = 0.12f * Mathf.Sin(now * 5f + i * 1.7f + y * 0.9f);
                        double lat = f.Lat + (ca * m * w + wob * ca) * sp, ss = axis + sa * m * l * th;
                        f.V[k] = U(_west.P(ss, lat), y);
                        float edge = Mathf.Min(j, FallV - 1 - j);
                        bool ragged = (low < 0.999 && j >= FallV - 3) || (high > 0.001 && j <= 2);
                        f.C[k] = new Color(1f, 1f, 1f, ragged ? 0.35f + 0.25f * edge : 1f);
                    }
                }
                f.Sheet.vertices = f.V;
                f.Sheet.colors = f.C;
                f.Sheet.RecalculateBounds();
                LavaOf(f.Body, 1f, 1.45f);
            }
            bool on = s == KartHazardState.Active;
            double since = KaboomMotion.Since(f.H, t);
            bool cooling = since >= 0.0 && since < 1.6;
            bool warn = s == KartHazardState.Warn;
            f.Pool.Show(on || cooling || warn);
            if (on || cooling || warn)
            {
                f.Pool.G.transform.localPosition = Vector3.zero;
                f.Pool.G.transform.localScale = Vector3.one;
                LavaOf(f.Pool, on ? 1f : warn ? 0.55f * (float)u : 1f - (float)since / 1.6f, on ? 1.35f : warn ? 1.3f : 1f - 0.5f * (float)since / 1.6f);
            }
            for (int i = 0; i < f.Spray.Length; i++)
            {
                var p = f.Spray[i];
                float q = Mathf.Repeat((float)t * (Calm.On ? 0.45f : 1.9f) + KaboomMotion.H(i, 11), 1f);
                p.Show(on);
                if (!on)
                    continue;
                float side = i % 2 == 0 ? 1f : -1f;
                double lat = f.Lat + (KaboomMotion.H(i, 12) - 0.5) * 2.0 * w;
                double ss = axis + side * (l * 0.7 + q * (0.3 + 0.4 * KaboomMotion.H(i, 13)));
                p.At(U(_west.P(ss, lat), 0.15f + 5.6f * q * (1f - q) * (0.5f + KaboomMotion.H(i, 14))), Vector3.one * 0.26f * (Calm.On ? Mathf.Sin(q * Mathf.PI) : 1f - q * 0.7f));
            }
            Glare(f.L, U(_west.P(axis + 1.5, f.Lat), 4.0), on ? (Calm.On ? 42f : 42f + 4f * Mathf.Sin(now * 9f)): warn ? 18f * (float)u : 6f);
        }

        /// <summary>The west gate's lip: a trough of lava over the arch, threads always running off it, and a stream at each
        /// side down onto a rock basin, off the road.</summary>
        void FallDressing()
        {
            if (!Draws)
                return;
            var h = T.Hazards.Find(x => x.Id == "fall");
            if (h == null)
                return;
            double axis = _west.To(h.A).S;
            var lip = new RockMesh();
            for (int k = -4; k <= 4; k++)
                lip.Butte(U(_west.P(axis - 0.2, k * 2.0), LipY + 0.35f), 1.25f, 1.8f, 1.5f + 0.7f * RockMesh.Hash(k + 9, 1, 1101), YawF(_west.D) + k * 9f, 1110 + k, 7, 0.8f);
            lip.Commit(Root, "fall lip", _rock);
            // (the lip's rocks stand on a shelf from the gate's front)
            var shelf = new RockMesh();
            Vector3 S(double s, double lat, float y) => U(_west.P(s, lat), y);
            shelf.Quad(S(axis + 1.5, -9, LipY + 0.4f), S(axis + 1.5, 9, LipY + 0.4f), S(axis - 3.4, 9, LipY + 0.1f), S(axis - 3.4, -9, LipY + 0.1f), Vector3.down);
            shelf.Quad(S(axis + 1.5, -9, LipY + 0.4f), S(axis + 1.5, 9, LipY + 0.4f), S(axis + 1.2, 9, LipY + 1.4f), S(axis + 1.2, -9, LipY + 1.4f), U(_west.P(1, 0)) - U(_west.P(0, 0)));
            shelf.Commit(Root, "fall shelf", _rock);
            // the trough's glow, spilling over the shelf's front, and the mountain's stream feeding it
            var feed = new RockMesh();
            feed.Sheet(25, 12, 17f, 3.4f, (u, v) => S(axis + 1.62 - 0.1 * Math.Abs(u - 0.5), (u - 0.5) * 17.4, LipY + 1.5f - v * 3.4f + 0.2f * Mathf.Sin(u * 21f)), (u, v) => 1.45f - v * (1.5f + 0.7f * Mathf.Sin(u * 37f)) - Mathf.Max(0f, Mathf.Abs(u - 0.5f) - 0.44f) * 18f - Mathf.Max(0f, 0.12f - v) * 4f);
            feed.Sheet(7, 12, 5f, 14f, (u, v) => S(axis + 1.5 - 9.0 * (1 - v), (u - 0.5) * (4.0 + v * 9.0), LipY + 1.75f + 6.4f * (1f - v) * (1f - v * 0.3f)), (u, v) => 1.7f - 2.2f * Mathf.Abs(u - 0.5f));
            foreach (int side in new[] { -1, 1 })
                feed.Sheet(4, 10, 1.4f, LipY, (u, v) => S(axis + 1.3 + 0.3 * Math.Sin(v * 2), side * 9.9 + (u - 0.5) * (0.9 + 0.7 * v), LipY + 0.8f - v * (LipY + 0.75f)), (u, v) => 1.6f - 1.7f * Mathf.Abs(u - 0.5f) * 2f - Mathf.Max(0f, 0.1f - v) * 8f);
            foreach (int side in new[] { -1, 1 })
                feed.Sheet(7, 7, 3f, 3f, (u, v) => S(axis + 1.6 + (v - 0.5) * 3.0, side * 9.9 + (u - 0.5) * 2.6, 0.06f), (u, v) => 1.8f - 3.2f * Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)));
            feed.Commit(Root, "fall feed", _lava, false);
            Light(W3(_west.P(axis + 4.0, 0), 9.5), Col(1.0, 0.45, 0.12), 28.0, 60.0);
        }

        static float YawF(Vec2 d) => Quaternion.LookRotation(new Vector3(d.X, 0f, -d.Y)).eulerAngles.y;

        // ------------------------------------------------------------------ the gully's boulders

        void MakeBoulder(KartHazard h)
        {
            var r = new Boulder { H = h, Ball = Make("boulder", _ball, Rocky(new Color(1f, 0.8f, 0.68f), "kaboom_boulder"), true), Dust = Many("boulder dust", 16, SoftPuff.Quad, _dustM) };
            r.L = Lamp(Col(1.0, 0.62, 0.34), 26.0);
            _rocks.Add(r);
        }

        void RockFrame(Boulder r, double t)
        {
            var h = r.H;
            var d = h.B - h.A;
            float len = d.Length();
            d /= len;
            bool rolling = KaboomMotion.BoulderAt(h, t, out var at, out double rolled);
            r.Ball.Show(rolling);
            float R = (float)h.R;
            if (rolling)
            {
                r.Ball.At(U(at, R * 0.94f + 0.12f * Math.Abs(Math.Sin(rolled * 1.1))), Vector3.one * R * 1.08f);
                var ax = Vector3.Cross(Vector3.up, new Vector3(d.X, 0f, -d.Y));
                r.Ball.G.transform.localRotation = Quaternion.AngleAxis((float)(rolled / R) * Mathf.Rad2Deg, ax);
            }
            // the warning: dust and pebbles shaken out of the cleft and across the first metres; then dust in its wake
            var (s, u0) = h.At(t);
            float u = (float)u0;
            bool warn = s == KartHazardState.Warn, on = s == KartHazardState.Active;
            double since = KaboomMotion.Since(h, t);
            bool crash = since >= 0.0 && since < 1.1;
            // (a light goes with it, so it reads against the dark cliffs: up in the cleft first, then over the boulder)
            Glare(r.L, U(warn && !rolling ? h.A - d : at, 7.5), warn ? 45f * u : rolling ? 55f : 0f);
            for (int i = 0; i < r.Dust.Length; i++)
            {
                var p = r.Dust[i];
                float f = Mathf.Repeat((float)t * (Calm.On ? 0.5f : 1.3f) + KaboomMotion.H(i, 21), 1f);
                float puff = Mathf.Sin(f * Mathf.PI);
                p.Show(warn || on || crash);
                SoftPuff.Face(p.G.transform, i * 47f + (float)t * 25f);
                var side = new Vec2(-d.Y, d.X) * ((KaboomMotion.H(i, 22) - 0.5f) * 3.4f);
                if (warn)
                    p.At(U(h.A + side * 1.2f + d * (-2.5f + 5.2f * f * u), 0.3f + 1.6f * f), Vector3.one * Mathf.Max(0.001f, (0.35f + 0.75f * u) * puff));
                else if (on)
                    p.At(U(at + side * 0.8f - d * (R * 0.6f + 2.6f * f), 0.25f + 0.8f * f), Vector3.one * Mathf.Max(0.001f, 0.6f * puff));
                else if (crash)
                    p.At(U(h.B + side * 1.4f + d * (3.4f - 2.4f * f), 0.5f + 2.2f * f), Vector3.one * Mathf.Max(0.001f, 0.95f * puff * (1f - (float)since / 1.1f)));
            }
        }

        // ------------------------------------------------------------------ the bombs

        void MakeBomb(KartHazard h)
        {
            var b = new Bomb
            {
                H = h, Ball = Make("lava bomb", _ball, _bombM), Shadow = Make("bomb shadow", _disc, _shadowM), Ring = Make("bomb ring", _ringMesh, _ringM),
                Patch = Make("burning patch", BlobMesh(), _patchM), Scorch = Make("scorch", _disc, _shadowM), Flash = Make("bomb burst", _puff, _hotM),
                Trail = Many("bomb trail", 16, _puff, _glowM), Flames = Many("flames", 11, _flameMesh, _flameM), L = Lamp(Col(1.0, 0.5, 0.15), 26.0),
            };
            _bombs.Add(b);
        }

        /// <summary>A round pool, radius 1, whole to its edge and a little ragged past it.</summary>
        static Mesh BlobMesh()
        {
            var b = new RockMesh();
            b.Sheet(25, 6, 6f, 1.2f, (u, v) => new Vector3(Mathf.Cos(u * Mathf.PI * 2f), 0f, Mathf.Sin(u * Mathf.PI * 2f)) * v * 1.12f, (u, v) => v < 0.85f ? 1f : 0.45f);
            return b.ToMesh("blob");
        }

        void BombFrame(Bomb b, double t, float now)
        {
            var h = b.H;
            var (s, u0) = h.At(t);
            float u = (float)u0, R = (float)h.R;
            bool up = KaboomMotion.BombAt(h, t, Mid, out var at, out double y, out _);
            var spot = h.Pos(t);
            bool warn = s == KartHazardState.Warn, on = s == KartHazardState.Active;
            double since = KaboomMotion.Since(h, t);
            b.Ball.Show(up);
            b.Shadow.Show(warn);
            float mark = Calm.Mark(h, t);
            b.Ring.Show(mark > 0.01f && (Calm.On || !on));
            if (mark > 0.01f)
                Emit(b.Ring, new Color(2.0f, 0.55f, 0.06f) * mark);
            if (warn)
            {
                // the ring is as wide as it will burn; the shadow grows into it
                b.Ring.At(U(spot, 0.082), new Vector3(R, 1f, R));
                float g = R * Mathf.Lerp(0.25f, 0.95f, u);
                b.Shadow.At(U(spot, 0.078), new Vector3(g, 1f, g));
            }
            if (up)
            {
                b.Ball.At(U(at, y), Vector3.one * 1.15f);
                b.Ball.G.transform.localRotation = Quaternion.Euler(u * 520f, u * 260f, 0f);
            }
            for (int i = 0; i < b.Trail.Length; i++)
            {
                double back = t - 0.02 * (i + 1);
                bool tr = up && KaboomMotion.BombAt(h, back, Mid, out var ta, out double ty, out _);
                b.Trail[i].Show(tr);
                if (tr && KaboomMotion.BombAt(h, back, Mid, out ta, out ty, out _))
                    b.Trail[i].At(U(ta, ty), Vector3.one * (1.1f - 0.062f * i));
            }
            float life = on ? u * (float)h.On : 0f;
            // (calm: the burst swells up and thins out over a second, no flash)
            float burst = Calm.On ? 1f : 0.28f;
            b.Flash.Show(on && life < burst);
            if (on && life < burst)
            {
                float k = (Calm.On ? life : life / 0.28f);
                b.Flash.At(U(spot, 0.4), new Vector3(1f, 0.9f, 1f) * (R * (0.5f + 0.75f * k)));
                LavaOf(b.Flash, Calm.On ? 0.8f * Calm.Swell(life, 0.4f, 0.6f) : 1.15f - k * 0.9f, Calm.On ? 1.2f : 1.9f);
            }
            bool fading = since >= 0.0 && since < 3.5;
            b.Patch.Show(on);
            if (on)
            {
                b.Patch.At(U(spot, 0.09), new Vector3(R, 1f, R));
                LavaOf(b.Patch, 1f, 1.3f - 0.35f * u);
            }
            b.Scorch.Show(on || fading);
            if (on || fading)
            {
                float k = on ? 1f : 1f - (float)since / 3.5f;
                b.Scorch.At(U(spot, 0.074), new Vector3(R * 1.1f, 1f, R * 1.1f));
                Tint(b.Scorch, new Color(0.02f, 0.01f, 0.01f, 0.7f * k));
            }
            for (int i = 0; i < b.Flames.Length; i++)
            {
                var p = b.Flames[i];
                p.Show(on);
                if (!on)
                    continue;
                float a = i * 2.4f, rr = R * 0.92f * Mathf.Sqrt((i + 0.5f) / b.Flames.Length);
                float lick = 0.7f + (Calm.On ? 0.08f * Mathf.Sin(now * 1.4f + i * 2f) : 0.3f * Mathf.Sin(now * (9f + i) + i * 2f));
                float grow = Mathf.Min(1f, life * 7f) * Mathf.Min(1f, ((float)h.On - life) * 3f);
                p.At(U(spot + V(Math.Cos(a), Math.Sin(a)) * rr, 0.05), new Vector3(0.95f, 0.95f * lick, 0.95f) * Mathf.Max(0.001f, grow));
            }
            Glare(b.L, U(up ? at : spot, up ? y : 1.6), up ? 45f : on ? (Calm.On ? 45f : (life < 0.3f ? 150f : 40f) + 6f * Mathf.Sin(now * 13f)): 0f);
        }

        // ------------------------------------------------------------------ the lake: the flood and the surge

        void MakeFlood(KartHazard h)
        {
            // the lake's own surfaces, and one over the causeway (its hazard's box, between the lake's two halves)
            for (int i = 0; i < Water.Count && i < LavaTops.Count; i++)
                if (LavaTops[i] is GameObject g && Vec2.Distance(Water[i].GetCenter(), Mid) < 24f)
                    _lake.Add(g);
            var over = Glow(V3(h.HalfW * 2.0, 0.05, h.HalfL * 2.0), W3(h.A, -1.2), Col(1.0, 0.35, 0.05), 0.0, 3.0);
            SkinBox(over, "kart_lava", 4f);
            if (over != null)
                _lake.Add(over);
            if (Game.World.Dress.Surface("kart_lava") == null)
            {
                _poolM = PoolMaterial();
                foreach (var g in new List<GameObject?>(LavaTops) { over })   // (the pools outside too)
                    if (g != null && g.GetComponent<Renderer>() is Renderer r)
                        r.sharedMaterial = _poolM;
            }
            // the skirt it spills out over its banks when it's high
            var b = new RockMesh();
            foreach (var r in LakeRects())
                foreach (var (a, c) in new[] { (r.Position, V(r.End.X, r.Position.Y)), (V(r.End.X, r.Position.Y), r.End), (r.End, V(r.Position.X, r.End.Y)), (V(r.Position.X, r.End.Y), r.Position) })
                {
                    var dir = Vec2.Normalize(c - a);
                    var o = new Vec2(dir.Y, -dir.X);   // (these edges go round with the inside on the right)
                    float len = Vec2.Distance(a, c);
                    b.Sheet(Math.Max(2, (int)(len / 1.5f)), 4, len, 1.6f, (u, v) => U(a + dir * (u * len) + o * (v * 1.5f - 0.2f), LakeHighF - 0.02f - 0.09f * v),
                        (u, v) =>
                        {
                            var p = a + dir * (u * len) + o * (v * 1.5f);
                            return K.IsWater(p + o * 0.3f) || RoadDist(p) < W * 0.5 + 0.6 ? 0f : 1.25f - v * 1.1f;
                        });
                }
            _spill = Make("lake spill", b.ToMesh("spill"), _patchM);
            _spill.At(Vector3.zero, Vector3.one);
        }

        const float LakeHighF = (float)KaboomMotion.LakeHigh;
        Material? _poolM;

        /// <summary>Without the pack's flowing lava: the game's own (Resources/Mats/Lava: cells of crust and hot seams).</summary>
        static Material PoolMaterial() => Resources.Load<Material>(Mats.Dir + "Lava") ?? Mats.Unlit(new Color(1f, 0.4f, 0.05f));

        void MakeSurge(KartHazard h)
        {
            // from the lake's edge out over the bank to the far side of its box, in lobes; the texture runs outward
            float x0 = -61f, x1 = (float)(h.A.X + h.HalfW), zh = (float)h.HalfL;
            var b = new RockMesh();
            b.Sheet(15, 20, zh * 2f + 1.2f, x1 - x0, (u, v) =>
            {
                float z = h.A.Y + (u - 0.5f) * 2f * (zh + 0.6f);
                float lobe = 0.55f * Mathf.Abs(Mathf.Sin(u * 13f));
                float x = Mathf.Lerp(x0, x1 + lobe, v);
                float hump = 0.1f + 0.16f * Mathf.Sin(v * Mathf.PI) * (1f - Mathf.Abs(u - 0.5f) * 1.2f);
                return U(V(x, z), hump);
            }, (u, v) => 1.6f - 1.45f * Mathf.InverseLerp(zh - 0.1f, zh + 0.6f, Mathf.Abs(u - 0.5f) * 2f * (zh + 0.6f)));
            var m = b.ToMesh("tongue");
            _tongueV = m.vertices;
            _tongueC = m.colors;
            _tongueC0 = m.colors;
            m.MarkDynamic();
            _tongueMesh = m;
            _tongue = Make("lava tongue", m, _surgeM ??= Flowing("kaboom_surge", (Calm.On ? 0.9f : 1.6f), 0.35f, 1.5f, 0.9f, 1.6f));
            _tongue.At(Vector3.zero, Vector3.one);
        }

        Material? _surgeM;
        Mesh _tongueMesh = null!;
        Vector3[] _tongueV = Array.Empty<Vector3>();
        Color[] _tongueC = Array.Empty<Color>(), _tongueC0 = Array.Empty<Color>();

        void LakeFrame(double t, float now)
        {
            if (_flood == null)
                return;
            float y = (float)KaboomMotion.LakeY(_flood, t);
            foreach (var g in _lake)
            {
                var p = g.transform.localPosition;
                g.transform.localPosition = new Vector3(p.x, y - 0.025f, p.z);
            }
            if (_spill != null)
            {
                float k = Mathf.InverseLerp((float)KaboomMotion.LakeBrim, LakeHighF, y);
                _spill.Show(k > 0.02f);
                if (k > 0.02f)
                    LavaOf(_spill, k, 1.4f);
            }
            if (_tongue != null && _surge != null)
            {
                float k = (float)KaboomMotion.Tongue(_surge, t);
                _tongue.Show(k > 0.01f);
                if (k > 0.01f)
                {
                    for (int i = 0; i < _tongueC.Length; i++)
                    {
                        int row = i / 15;
                        float v = row / 19f;
                        // (it ends in a ragged front at k of the way out)
                        float c = k >= 0.999f ? 1f : Mathf.Clamp01((k * 1.05f - v) * 9f);
                        _tongueC[i] = new Color(1f, 1f, 1f, Mathf.Min(_tongueC0[i].a, c));
                    }
                    _tongueMesh.colors = _tongueC;
                    LavaOf(_tongue, 1f, KaboomMotion.Since(_surge, t) >= 0.0 && k < 0.999f ? 0.8f : 1.5f);
                }
            }
            // the lava's light breathes, and leaps with the eruption
            float blast = Calm.Level(_lakeLights, T.Erupt != null ? (float)KaboomMotion.Blast(T.Erupt, t) : 0f);
            foreach (var (l, i0, ph) in _lakeLights)
                l.intensity = i0 * ((Calm.On ? 0.85f + 0.08f * Mathf.Sin(now * 1.1f + ph) + blast * 0.55f : 0.85f + 0.15f * Mathf.Sin(now * 1.7f + ph) + blast * (0.55f + 0.25f * Mathf.Sin(now * 17f + ph * 3f))));
        }

        // ------------------------------------------------------------------ the eruption

        void Eruption()
        {
            _spurt = Many("lava spurt", 90, _puff, _hotM);
            _smoke = Many("smoke", 56, _cloud, _smokeM);
            _drops = Many("lake drops", 26, _puff, _glowM);
            _jet = Make("lava jet", JetMesh(), Flowing("kaboom_jet", (Calm.On ? 3.7f : 24f), 0.12f, 1.9f, 0.8f, 6f));
            _blastLight = Lamp(Col(1.0, 0.45, 0.15), 190.0);
            _jetLight = Lamp(Col(1.0, 0.5, 0.18), 44.0);
            foreach (var (x, z, r, e) in new[] { (-91.5, -41.0, 60.0, 170.0), (-91.5, -27.0, 60.0, 170.0), (-71.0, -46.0, 60.0, 170.0), (-64.0, -34.0, 60.0, 190.0), (-71.0, -22.0, 60.0, 170.0) })
                if (Lights.Omni(Root, V3(x, 9.0, z), Col(1.0, 0.42, 0.14), r, e) is Light l)
                    _lakeLights.Add((l, (float)e, (float)(x + z)));
        }

        /// <summary>The column the lake throws up: broad out of the lava, narrow in the middle, leaning in to go out through the
        /// middle of the crater, and breaking up over the rim (metres; stands at <see cref="JetAt"/>).</summary>
        static Mesh JetMesh()
        {
            var b = new RockMesh();
            const float Neck = 44f, Top = 74f, Share = 0.72f;   // (the crater's middle, the fountain's top, the share of it that goes up)
            var lean = new Vector3(Mid.X - JetAt.X, 0f, -(Mid.Y - JetAt.Y));
            b.Sheet(33, 52, 14f, 110f, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, w = Mathf.Min(1f, v / Share), y = Top * w;
                float r = 1.9f + 2.6f * Mathf.Exp(-y * 0.45f) + 3.2f * Mathf.SmoothStep(0f, 1f, (y - 40f) / 34f) + 0.35f * Mathf.Sin(y * 0.9f + a * 2f);
                // over the top it falls outward in tongues, some long, some short
                float f = Mathf.Max(0f, (v - Share) / (1f - Share)), lobe = 0.75f + 0.35f * Mathf.Sin(a * 5f) + 0.2f * Mathf.Sin(a * 3f + 1f);
                r += 11f * lobe * f;
                y += 5f * Mathf.Sin(f * Mathf.PI * 0.6f) - 20f * lobe * f * f;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) + lean * Mathf.SmoothStep(0f, 1f, Mathf.Min(y, Neck) / Neck);
            }, (u, v) => 1.6f - 1.5f * Mathf.InverseLerp(Share * 0.9f, 1f, v));
            return b.ToMesh("jet");
        }

        void EruptionFrame(double t, float now)
        {
            var e = T.Erupt;
            if (e == null)
                return;
            float blast = Calm.Level(_spurt, (float)KaboomMotion.Blast(e, t));
            // the fountain out of the crater: each blob a throw of its own, as hard as the mountain was erupting when it left
            var rim = U(Mid, KaboomMotion.CraterY - 3.0);
            for (int i = 0; i < _spurt.Length; i++)
            {
                float h1 = KaboomMotion.H(i, 31), h2 = KaboomMotion.H(i, 32), h3 = KaboomMotion.H(i, 33);
                float life = 2.6f + 1.6f * h1;
                float age = Mathf.Repeat((float)t + h2 * life, life);
                float k = (float)KaboomMotion.Blast(e, t - age);
                bool on = t - age > 0.0 && k > 0.12f + 0.6f * h3;
                _spurt[i].Show(on);
                if (!on)
                    continue;
                float a = h2 * 37f, v0 = (18f + 17f * h1) * Mathf.Sqrt(k), side = 2f + 7f * h3;
                float y = v0 * age - 7.5f * age * age;
                float sz = (1.4f + 2.4f * h2 * h2) * Mathf.Clamp01((life - age) * 1.6f);
                _spurt[i].At(rim + new Vector3(Mathf.Cos(a) * side * age, Mathf.Max(y, -36f), Mathf.Sin(a) * side * age), new Vector3(sz, sz * (1f + 0.04f * Mathf.Abs(v0 - 15f * age)), sz));
            }
            // the smoke: great rolling puffs, lit from below at the start, thinning out high on the wind
            for (int i = 0; i < _smoke.Length; i++)
            {
                float h1 = KaboomMotion.H(i, 41), h2 = KaboomMotion.H(i, 42);
                const float Life = 10f;
                float age = Mathf.Repeat((float)t + (i + 0.6f * h1) * Life / _smoke.Length, Life);
                float k = (float)KaboomMotion.Blast(e, t - age);
                bool on = t - age > 0.0 && k > 0.1f;
                _smoke[i].Show(on);
                if (!on)
                    continue;
                float f = age / Life, a = h2 * 50f;
                float r = (3.4f + 8.5f * Mathf.Sqrt(f)) * (0.75f + 0.5f * h1) * Mathf.Min(1f, age * 2.5f) * (1f - Mathf.Pow(f, 5f)) * Mathf.Lerp(0.5f, 1f, k);
                float y = 17f + 46f * (1f - Mathf.Exp(-age * 0.42f)) + 1.2f * age;
                float sway = 6f + 10f * f;
                _smoke[i].At(rim + new Vector3(Mathf.Cos(a) * sway * 0.6f - 3f + 1.7f * age, y, Mathf.Sin(a) * sway * 0.6f + 0.6f * age), new Vector3(r, r * 0.86f, r));
                _smoke[i].G.transform.localRotation = Quaternion.Euler(0f, a * 57f + age * 14f, 12f * h1);
                float glow = Mathf.Exp(-age * 1.1f) * k;
                Emit(_smoke[i], new Color(1.7f, 0.42f, 0.06f) * glow);
            }
            // inside: the lake throws a column up through the crater
            float j = Mathf.InverseLerp(0.25f, 0.9f, blast);
            if (_jet != null)
            {
                _jet.Show(j > 0.01f);
                if (j > 0.01f)
                {
                    float w = 1f + (Calm.On ? 0.04f : 0.1f) * Mathf.Sin(now * (Calm.On ? 1.3f : 11f));
                    _jet.At(U(JetAt, -1.3), new Vector3(w, j * (1f + 0.03f * Mathf.Sin(now * (Calm.On ? 1.1f : 7f))), w));
                    LavaOf(_jet, 1f, 1.9f);
                }
            }
            for (int i = 0; i < _drops.Length; i++)
            {
                // it spits a little all the time; in the eruption it rains round the column (into the lake)
                float h1 = KaboomMotion.H(i, 51), h2 = KaboomMotion.H(i, 52);
                bool idle = i < 7;
                float life = idle ? (Calm.On ? 2.4f : 1.5f) + 2.2f * h1 : (Calm.On ? 2.3f : 1.5f) + 0.5f * h1;
                float f = Mathf.Repeat((float)t / life + h2, 1f);
                bool on = idle || j > 0.3f;
                _drops[i].Show(on && f < 0.95f);
                if (!on)
                    continue;
                float a = h2 * 41f, ly = (float)(_flood != null ? KaboomMotion.LakeY(_flood, t) : -1.2);
                var c = idle ? V(-93.0 + 28.0 * h1, -43.0 + 18.0 * h2) : JetAt;
                if (idle && Math.Abs(c.X + 82f) < 4.4f)
                    c.X += 9f;
                float o = idle ? 0.6f * f : 2.2f + 5.2f * f * (0.4f + 0.6f * h1);
                float up = idle ? 1.6f : 9f + 6f * h1;
                _drops[i].At(U(c + V(Math.Cos(a), Math.Sin(a)) * o, ly + up * 4f * f * (1f - f)), Vector3.one * ((idle ? 0.32f : 0.5f + 0.4f * h1) * (Calm.On ? Mathf.Sin(Mathf.Min(1f, f / 0.95f) * Mathf.PI) : 1f)));
            }
            float flick = Calm.On ? 0.8f : 0.8f + 0.2f * Mathf.Sin(now * 21f) * Mathf.Sin(now * 13.7f);   // LARGE: the valley's light in the eruption
            Glare(_blastLight, U(Mid, 64.0), 1700f * blast * flick);
            Glare(_jetLight, U(JetAt, 12.0), 330f * j * flick);
            // the whole valley catches the glow
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;   // (the scene takes its ambient light from the sky, too little of it: here a violet dusk against the lava's orange)
                RenderSettings.ambientMode = AmbientMode.Flat;
                _ambient = new Color(0.56f, 0.45f, 0.58f);
            }
            RenderSettings.ambientLight = Color.Lerp(_ambient, _ambient * 1.2f + new Color(0.2f, 0.07f, 0.02f), Mathf.Clamp01(blast * flick));
            float eye = 0.75f + (Calm.On ? 0.08f * Mathf.Sin(now * 1.1f) : 0.12f * Mathf.Sin(now * 1.3f)) + Calm.Level(_eyes, (float)KaboomMotion.Rumble(e, t)) * 1.3f;
            foreach (var r in _eyes)
            {
                _mpb.Clear();
                _mpb.SetColor(EmitId, new Color(2.6f, 0.9f, 0.12f) * eye);
                r.SetPropertyBlock(_mpb);
            }
        }

        AmbientMode _ambientMode;

        public override void Gone()
        {
            if (_hasAmbient)
                RenderSettings.ambientMode = _ambientMode;
            _hasAmbient = false;
        }

        /// <summary>The ground's shake at a kart: by the mountain, less further off; a jolt where a bomb lands or a boulder
        /// rolls close by.</summary>
        public override double ShakeAt(Vec3 p)
        {
            double s = 0.0;
            var q = new Vec2(p.X, p.Z);
            if (T.Erupt != null)
                s += 0.085 * KaboomMotion.Rumble(T.Erupt, _t0) * Math.Clamp(1.15 - Vec2.Distance(q, Mid) / 130.0, 0.12, 1.0);
            foreach (var h in T.Hazards)
            {
                var (st, u) = h.At(_t0);
                if (st != KartHazardState.Active)
                    continue;
                if (h.Id == "bomb")
                    s += 0.14 * Math.Max(0.0, 1.0 - u * h.On / 0.45) * Math.Max(0.0, 1.0 - Vec2.Distance(q, h.Pos(_t0)) / 28.0);
                else if (h.Id == "boulder")
                    s += 0.035 * Math.Max(0.0, 1.0 - Vec2.Distance(q, h.Pos(_t0)) / 18.0);
            }
            return Math.Min(s, 0.16);
        }

        // ------------------------------------------------------------------ sounds (the game's own events)

        AudioSource? _lakeLoop, _fallLoop;
        bool _loops;

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's).</summary>
        void Sounds(double t0, double t)
        {
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            if (!_loops)
            {
                _loops = true;
                AudioSource? Loop(Vec2 p, double db)
                {
                    var g = new GameObject("lava loop");
                    g.transform.SetParent(Root, false);
                    g.transform.localPosition = U(p, 1.0);
                    return AudioSystem.LoopPlayer(g, "fil_lava_loop", db);
                }
                _lakeLoop = Loop(V(-78, -34), -6.0);
                _fallLoop = Loop(_west.P(17.0, 0.0), -8.0);
            }
            float gain = (float)Volumes.Gain("SFX");
            if (_lakeLoop != null)
                _lakeLoop.volume = (0.5f + 0.4f * (float)(T.Erupt != null ? KaboomMotion.Rumble(T.Erupt, t) : 0.0)) * gain;
            if (_fallLoop != null)
            {
                _fallLoop.volume = 0.42f * gain;
                _fallLoop.pitch = 1.3f;
            }
            if (t <= t0 || t - t0 > 0.5)
                return;   // (the clock jumped: joined just now, or a correction)
            // did the hazard pass c seconds into its cycle in this step?
            bool At(KartHazard h, double c)
            {
                double b = KaboomMotion.Into(h, t);
                return b >= c && b - (t - t0) < c;
            }
            if (T.Erupt is KartHazard e)
            {
                // heard all round the track, less far off
                var cam = UnityEngine.Camera.main;
                double d = cam != null ? Vec2.Distance(Flat2(Root.InverseTransformPoint(cam.transform.position)), Mid) : 60.0;
                double far = Math.Clamp(1.1 - d / 190.0, 0.35, 1.0);
                if (At(e, 0.0)) { AudioSystem.Ui("fil_surge", 0.8 * far); AudioSystem.Ui("st_collapse", 0.45 * far); }
                if (At(e, 1.5)) AudioSystem.Ui("st_collapse", 0.7 * far);
                if (At(e, e.Warn)) { AudioSystem.Ui("dl_explosion", 1.0 * far); AudioSystem.Ui("st_slam", 0.9 * far); }
                if (At(e, e.Warn + 0.7)) AudioSystem.Ui("fire", 0.6 * far);
                if (At(e, e.Warn + 3.0)) AudioSystem.Ui("boom", 0.6 * far);
                if (At(e, e.Warn + 5.0)) AudioSystem.Ui("boom", 0.45 * far);
            }
            foreach (var h in T.Hazards)
            {
                var p = W3(h.Pos(t), 1.0);
                switch (h.Id)
                {
                    case "geyser":
                        if (At(h, 0.0)) AudioSystem.At("fil_en_hiss", p, 0.7, 0.8);
                        if (At(h, h.Warn)) AudioSystem.At("steam", p, 1.1, 1.3);
                        break;
                    case "fall":
                        if (At(h, h.Warn)) AudioSystem.At("fil_sizzle", p, 1.0, 0.8);
                        break;
                    case "boulder":
                        if (At(h, 0.0)) AudioSystem.At("lw_wall_crack", p, 0.9, 0.7);
                        if (At(h, h.Warn)) AudioSystem.At("st_collapse", p, 0.9, 1.15);
                        if (At(h, h.Warn + h.On)) AudioSystem.At("lw_wall_break", W3(h.B, 1.0), 1.0, 0.8);
                        break;
                    case "surge":
                        if (At(h, h.Warn)) AudioSystem.At("fil_surge", p, 1.0, 1.1);
                        break;
                    case "bomb":
                        if (At(h, 0.35)) AudioSystem.At("dl_rocket", p, 0.7, 0.8);
                        if (At(h, h.Warn)) { AudioSystem.At("boom", p, 1.2, 0.9); AudioSystem.At("molotov", p, 0.9, 0.9); }
                        break;
                }
            }
        }
    }
}
