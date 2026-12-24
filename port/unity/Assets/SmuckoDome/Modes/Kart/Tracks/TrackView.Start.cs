using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The start of every track (track.gd:324-340 build_start, reworked 2026-12-21): the chequered line, the grid marks, the
    /// truss gate with the track's crest on its banner (a painted board; the track's name in big letters used to hang there)
    /// and the start lights. Four signal heads: two hang from the beam for the back rows, two stand on the gate's legs, low
    /// enough for the front row to see under the beam, all facing the grid, with a light bar along the beam in the same
    /// colour. The gate's legs are solid on every peer, as before; the rest is looks. A track changes its colours with
    /// <see cref="GateColors"/>, or the whole gate with <see cref="Gate"/>.
    /// </summary>
    public abstract partial class TrackView
    {
        /// <summary>The gate's height, its beam's underside, and a signal head's own height (m).</summary>
        protected const double GateH = 8.6, BeamY = 6.95, HeadH = 3.0;

        /// <summary>The track's two colours, for its crest elsewhere.</summary>
        public (Color Field, Color Trim) Colors => GateColors;

        /// <summary>The banner's two colours (the crest's field, its trim).</summary>
        protected virtual (Color Field, Color Trim) GateColors => T.Id switch
        {
            "beach" => (new Color(0.05f, 0.55f, 0.65f), new Color(1f, 0.72f, 0.2f)),
            "jungle" => (new Color(0.1f, 0.42f, 0.16f), new Color(0.85f, 0.8f, 0.2f)),
            "factory" => (new Color(0.34f, 0.09f, 0.07f), new Color(1f, 0.7f, 0.08f)),
            "park" => (new Color(0.13f, 0.4f, 0.2f), new Color(0.9f, 0.55f, 0.2f)),
            "harbour" => (new Color(0.1f, 0.22f, 0.45f), new Color(0.9f, 0.25f, 0.2f)),
            "snow" => (new Color(0.15f, 0.45f, 0.75f), new Color(0.8f, 0.92f, 1f)),
            "neon" => (new Color(0.2f, 0.05f, 0.4f), new Color(0.1f, 0.95f, 1f)),
            "alley" => (new Color(0.15f, 0.16f, 0.2f), new Color(1f, 0.78f, 0.1f)),
            "haunted" => (new Color(0.22f, 0.1f, 0.32f), new Color(0.5f, 0.95f, 0.55f)),
            "volcano" => (new Color(0.4f, 0.07f, 0.05f), new Color(1f, 0.5f, 0.08f)),
            "space" => (new Color(0.08f, 0.1f, 0.3f), new Color(0.35f, 0.85f, 1f)),
            _ => (KartArt.Racing, KartArt.Gold),
        };

        void BuildStart()
        {
            double y = GroundH(Vec2.Zero);
            foreach (double side in new[] { -1.0, 1.0 })
                Collider(V3(0.5, 5, 0.5), V3(side * (W * 0.5 + 0.8), y + 2.5, 0));
            if (Draws)
            {
                int cells = (int)(W / 0.5);
                for (int k = 0; k < cells; k++)
                    for (int row = 0; row < 2; row++)
                        Box(V3(0.5, 0.02, 0.5), V3(-W * 0.5 + 0.25 + k * 0.5, y + 0.065, -0.25 + row * 0.5), (k + row) % 2 == 0 ? White : Black, default, false);
                for (int i = 0; i < T.GridSlots(); i++)
                {
                    var g = T.GridPos(i);
                    Box(V3(1.8, 0.02, 0.12), V3(g.X, g.Y - 0.685, g.Z - 1.2), White, default, false);
                }
                Gate(y);
            }
            Stands();
        }

        /// <summary>The gate over the line on ground y, and the start lights on it (only where something draws).</summary>
        protected virtual void Gate(double y)
        {
            var (field, trim) = GateColors;
            var grid = Vector3.back;   // (toward the grid: Godot's +Z)
            var foot = U(Vec2.Zero, y);
            float half = (float)W * 0.5f;
            var m = new PaintMesh().At(foot, grid);
            if (Model("toycar/gate-finish", V3(0, y, 0), V3(W + 4.4, GateH, 0), 0.0, true) == null)
            {
                foreach (float s in new[] { -1f, 1f })
                    m.Box(new Vector3(s * (half + 1.3f), (float)GateH * 0.5f, 0f), new Vector3(0.8f, (float)GateH, 0.8f), new Color(0.2f, 0.21f, 0.25f));
                m.Box(new Vector3(0f, (float)(GateH + BeamY) * 0.5f, 0f), new Vector3((float)W + 3.4f, (float)(GateH - BeamY), 0.8f), new Color(0.2f, 0.21f, 0.25f), true);
            }
            // the banner, both ways
            var pic = KartArt.Board("banner " + T.Id, KartArt.Banner(T.Id, field, trim));
            foreach (var face in new[] { grid, -grid })
                Picture(foot + face * 1.02f + Vector3.up * (float)((GateH + BeamY) * 0.5), face, 1.5f * 5.75f, 1.5f, pic, "banner");
            // the heads: hung from the beam, and on the legs turned in a little
            var heads = new List<Matrix4x4>();
            foreach (float s in new[] { -1f, 1f })
            {
                float hx = s * half * 0.45f;
                m.Bar(new Vector3(-hx, (float)BeamY + 0.3f, 0.55f), new Vector3(-hx, (float)(BeamY - 0.2), 0.55f), 0.07f, KartArt.Ink);
                heads.Add(Matrix4x4.TRS(foot + new Vector3(hx, (float)(BeamY - 0.12 - HeadH * 0.5), -0.75f), Quaternion.LookRotation(grid), Vector3.one));
                heads.Add(Matrix4x4.TRS(foot + new Vector3(s * (half + 1.0f), 3.45f, -1.35f), Quaternion.LookRotation(new Vector3(-s * 0.28f, 0f, -1f)), Vector3.one));
            }
            Lamps(heads, m);
            // a bar of light under the banner, in the lamps' colour
            m.At(foot, grid);
            _bar = Lights.Glow(Root, V3(W * 0.8, 0.2, 0.12), V3(0, y + BeamY + 0.1, 1.02), White)?.GetComponent<Renderer>();
            m.Commit(Root, "gate");
            ShowLight(KartLight.Off);
        }

        // ------------------------------------------------------------------ the lights

        static readonly Color[] LampColors = { new Color(1f, 0.01f, 0.02f), new Color(1f, 0.6f, 0.01f), new Color(0.02f, 1f, 0.2f) };
        /// <summary>How hard each glows: much more and the picture's tone curve turns the red orange.</summary>
        static readonly float[] LampPower = { 1.7f, 2.2f, 2.0f };
        /// <summary>A head's lens centres above and below its middle, how far out their glass is, the glass's radius (on Tarbo's
        /// head at its own size; the stand-in is built to match).</summary>
        const float LensStep = 0.95f, LensOut = 0.17f, LensR = 0.41f;

        readonly Renderer?[] _lens = new Renderer?[3], _halo = new Renderer?[3];
        readonly Material?[] _lensOn = new Material?[3], _lensOff = new Material?[3];
        Renderer? _bar;
        static Texture2D? _haloPic;

        /// <summary>The signal heads and their lamps: one mesh a colour for all the heads' lenses, so turning a light is a change
        /// of material.</summary>
        void Lamps(List<Matrix4x4> heads, PaintMesh bodies)
        {
            var glass = new[] { new PaintMesh(), new PaintMesh(), new PaintMesh() };
            var halo = new[] { new RockMesh(), new RockMesh(), new RockMesh() };
            foreach (var h in heads)
            {
                bool kit = Models.Place(Root, "kart/start/signal", h.MultiplyPoint3x4(new Vector3(0f, (float)-HeadH * 0.5f, 0f)), h.rotation, new Vector3(0f, (float)HeadH, 0f), false) != null;
                bodies.At(h);
                if (!kit)
                    bodies.Box(new Vector3(0f, 0f, -0.2f), new Vector3(1.05f, (float)HeadH, 0.55f), KartArt.Ink, true);
                for (int c = 0; c < 3; c++)
                {
                    var p = new Vector3(0f, (1 - c) * LensStep, LensOut);
                    glass[c].At(h);
                    glass[c].Ball(p, new Vector3(LensR, LensR, 0.14f), Color.white, 18, 8);
                    if (!kit)   // (a hood over the lamp)
                        for (int k = 0; k < 6; k++)
                        {
                            float a0 = Mathf.PI * (k / 6f), a1 = Mathf.PI * ((k + 1) / 6f);
                            Vector3 O(float a, float z) => p + new Vector3(Mathf.Cos(a) * (LensR + 0.06f), Mathf.Sin(a) * (LensR + 0.06f), z);
                            bodies.Sheet(O(a0, -0.05f), O(a1, -0.05f), O(a1, 0.45f), O(a0, 0.45f), KartArt.Ink);
                        }
                    Vector3 Q(float x, float y) => h.MultiplyPoint3x4(p + new Vector3(x, y, 0.3f));
                    float r = LensR * 3.4f;
                    var n = h.MultiplyVector(Vector3.forward);
                    int i = halo[c].Vertex(Q(-r, -r), n, new Vector2(0, 0), 1f);
                    halo[c].Vertex(Q(r, -r), n, new Vector2(1, 0), 1f); halo[c].Vertex(Q(r, r), n, new Vector2(1, 1), 1f); halo[c].Vertex(Q(-r, r), n, new Vector2(0, 1), 1f);
                    halo[c].Index(i, i + 1, i + 2);
                    halo[c].Index(i, i + 2, i + 3);
                }
            }
            for (int c = 0; c < 3; c++)
            {
                var col = LampColors[c];
                _lensOff[c] = Mats.Lit(new Color(col.r * 0.12f + 0.015f, col.g * 0.12f + 0.015f, col.b * 0.12f + 0.015f), "lamp off");
                _lensOn[c] = Mats.Glowing(new Color(col.r * 0.3f, col.g * 0.3f, col.b * 0.3f), col * LampPower[c], "lamp on");
                _lens[c] = glass[c].Commit(Root, "lamps", false, _lensOff[c])!.GetComponent<Renderer>();
                var hm = Mats.Unlit(new Color(col.r, col.g, col.b, 0.55f), "lamp halo", true, true);
                hm.SetTexture("_BaseMap", HaloPic());
                _halo[c] = halo[c].Commit(Root, "lamp halos", hm, false)!.GetComponent<Renderer>();
            }
        }

        static Texture2D HaloPic()
        {
            if (_haloPic != null)
                return _haloPic;
            const int N = 64;
            _haloPic = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "lamp halo", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f).magnitude * 2f, k = Mathf.Clamp01(1f - d);
                    k = k * k * k;
                    _haloPic.SetPixel(x, y, new Color(k, k, k, k));
                }
            _haloPic.Apply(false, true);
            return _haloPic;
        }

        readonly MaterialPropertyBlock _lampB = new MaterialPropertyBlock();
        static readonly int LampEmit = Shader.PropertyToID("_EmissionColor"), LampBase = Shader.PropertyToID("_BaseColor");

        /// <summary>The light on the gate now (KartRaceMode.Lights.cs: every frame, on a peer that draws). Each lamp comes up as its time begins and goes out over half a
        /// second (Calm.cs), once a race.</summary>
        public void ShowLight(KartLight l)
        {
            int on = (int)l - 1;   // (Off, Red, Yellow, Green)
            var bar = Color.black;
            for (int c = 0; c < 3; c++)
            {
                if (!(_lens[c] is Renderer r) || r == null)
                    continue;
                float lit = Calm.Level(r, c == on ? 1f : 0f);
                bar += LampColors[c] * (LampPower[c] * lit);
                bool shows = lit > 0.01f;
                r.sharedMaterial = shows ? _lensOn[c]! : _lensOff[c]!;
                _lampB.Clear();
                if (shows)
                {
                    _lampB.SetColor(LampEmit, LampColors[c] * (LampPower[c] * lit));
                    _lampB.SetColor(LampBase, Color.Lerp(_lensOff[c]!.GetColor(LampBase), _lensOn[c]!.GetColor(LampBase), lit));
                }
                r.SetPropertyBlock(_lampB);
                if (_halo[c] is Renderer h && h != null)
                {
                    h.enabled = shows;
                    _lampB.Clear();
                    _lampB.SetColor(LampBase, new Color(LampColors[c].r, LampColors[c].g, LampColors[c].b, 0.55f) * lit);
                    h.SetPropertyBlock(_lampB);
                }
            }
            if (_bar is Renderer b && b != null && _lensOn[0] is Material m)
            {
                b.sharedMaterial = m;
                _lampB.Clear();
                _lampB.SetColor(LampEmit, bar);
                _lampB.SetColor(LampBase, bar * 0.2f);
                b.SetPropertyBlock(_lampB);
            }
        }

        // ------------------------------------------------------------------ pictures

        /// <summary>A flat picture w x h centred at `mid` (Unity space, under the mode) facing `face`.</summary>
        protected GameObject? Picture(Vector3 mid, Vector3 face, float w, float h, Material mat, string name)
        {
            if (!Draws)
                return null;
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.transform.localPosition = mid;
            g.transform.localRotation = Quaternion.LookRotation(-face, Vector3.up);   // (a quad's picture side is its -z)
            g.transform.localScale = new Vector3(w, h, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        static Mesh? _quad;

        static Mesh QuadMesh()
        {
            if (_quad != null)
                return _quad;
            _quad = new Mesh { name = "picture" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateTangents();
            _quad.RecalculateBounds();
            return _quad;
        }
    }
}
