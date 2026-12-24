using System.Collections.Generic;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.DrivewayHockey.HockeyRules;

namespace SmuckoDome.Modes.DrivewayHockey
{
    /// <summary>
    /// GARAGE HOCKEY (Driveway Hockey till 2026-12-23): what the rink's things look like on a parking deck at night. Drawing only: colliders, masses
    /// and places are the game's, and the plain shapes stay where nothing draws. The puck is the one lime light in the place, with a halo under it,
    /// a shine over it and a trail behind; a goal is a roller door in a lit frame of its team's colour; the keeper is an oil drum with a cage
    /// mask and a grin painted on; the oil is a wet puddle the lamps show in; and the car that crosses says so with its engine and its headlights, which come up evenly long before it moves.
    /// </summary>
    public sealed class HockeyLooks
    {
        /// <summary>The car, over the wire (its NetFlags; bit 0 would tint it, 100 is what a body starts with).</summary>
        public const int CarParked = 0, CarWakes = 2, CarWarns = 8, CarGoes = 16;
        /// <summary>Seconds before it goes that the engine starts (the rules' own warning, CarWarn, brings the full beams).</summary>
        public const double WakesAt = 6.0;

        public static int CarStage(string state, double left) => state == "go" ? CarGoes : state == "warn" ? CarWarns : left < WakesAt ? CarWakes : CarParked;

        /// <summary>A call of the rules' in this game's words; "": nobody needs to read it, the lights and the engine say it.</summary>
        public static string Say(string s)
        {
            if (s == "BEEP BEEP!" || s == "HONK!")
                return "";
            foreach (var was in new[] { "Gary backed into ", "Gary ran over " })
                if (s.StartsWith(was, System.StringComparison.Ordinal))
                    return s.Substring(was.Length) + " got run over";
            return s;
        }

        static readonly Color Black = new Color(0.03f, 0.03f, 0.034f), Rubber = new Color(0.05f, 0.05f, 0.055f), Steel = new Color(0.42f, 0.43f, 0.45f), Bright = new Color(0.72f, 0.73f, 0.76f), Slat = new Color(0.36f, 0.37f, 0.39f),
            Bone = new Color(0.86f, 0.84f, 0.77f), Yellow = new Color(0.95f, 0.66f, 0.05f), Rust = new Color(0.32f, 0.16f, 0.08f), Lime = new Color(0.5f, 1f, 0.06f);
        static readonly Color LimeGlow = new Color(1.9f, 4.6f, 0.16f);

        readonly Transform _mode;
        readonly Color[] _team;
        readonly HashSet<int> _seen = new HashSet<int>();
        bool _built;

        public HockeyLooks(Transform mode, Color red, Color blue)
        {
            _mode = mode;
            _team = new[] { red, blue };
        }

        /// <summary>Every drawn frame.</summary>
        public void Frame(IGame g, float dt)
        {
            if (!Build.Draws)
                return;
            if (!_built)
            {
                _built = true;
                for (int t = 0; t < 2; t++)
                    Goal(t);
                Turntables();
            }
            foreach (var kv in g.Entities)
            {
                if (!_seen.Add(kv.Key) || !(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                if (e is PropBody p && p.Data.TryGetValue("look", out var v) && v is string kind)
                    Dress(p, kind);
                else if (e is KinematicBody k)
                    DressCar(k);
            }
            if (_seen.Count > 300)
                _seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
            PuckFrame();
            GoalFrame(dt);
            CarFrame(dt);
            WetFrame();
        }

        // ------------------------------------------------------------------ a kind's mesh, made once

        static readonly Dictionary<string, (Mesh Body, Mesh? Lit)> _made = new Dictionary<string, (Mesh, Mesh?)>();
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        static Mesh? Keep(SetMesh m, string name)
        {
            if (m.Triangles == 0 || m.Done(null!, "garage " + name) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (the mesh goes with its object: kept, switched off)
            g.SetActive(false);
            return g.GetComponent<MeshFilter>().sharedMesh;
        }

        static GameObject Show(Transform t, string name, Mesh mesh, Material mat, bool shadow = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static Material Lamp(string name, Color c, Color light) => _mats.TryGetValue(name, out var m) && m != null ? m : _mats[name] = Mats.Glowing(c, light, "garage " + name);

        void Dress(PropBody p, string kind)
        {
            var old = p.GetComponentsInChildren<MeshRenderer>();
            if (!_made.TryGetValue(kind, out var m) || m.Body == null)
            {
                SetMesh body = new SetMesh(), lit = new SetMesh();
                switch (kind)
                {
                    case "puck": PuckMesh(body, lit); break;
                    case "keeper0": Keeper(body, lit, _team[0]); break;
                    case "keeper1": Keeper(body, lit, _team[1]); break;
                    case "oil": Oil(body); break;
                    default: return;
                }
                if (!(Keep(body, kind) is { } b))
                    return;
                _made[kind] = m = (b, Keep(lit, kind + " light"));
            }
            foreach (var r in old)
                r.enabled = false;
            if (kind == "oil")
            {
                if (!_mats.TryGetValue("oil", out var om) || om == null)
                {
                    om = _mats["oil"] = Mats.Lit(new Color(0.012f, 0.011f, 0.016f), "garage oil");
                    om.SetFloat("_Smoothness", 0.97f);
                }
                var pool = new GameObject("puddle").transform;
                pool.SetParent(p.transform, false);
                pool.localRotation = Quaternion.Euler(0, p.transform.position.x * 97f, 0);   // (no two lie the same way)
                Show(pool, "look", m.Body, om, false);
                Film(pool);
                return;
            }
            Show(p.transform, "look", m.Body, Mats.VertexLit());
            if (m.Lit != null)
                Show(p.transform, "look light", m.Lit, kind == "puck" ? Lamp("puck", Lime, LimeGlow) : Lamp(kind, _team[kind == "keeper0" ? 0 : 1], Hot(kind == "keeper0" ? 0 : 1) * 2.6f), false);
            if (kind == "puck")
                PuckLight(p);
        }

        /// <summary>The team's colour as light: full, no grey in it.</summary>
        Color Hot(int t)
        {
            Color.RGBToHSV(_team[t], out float h, out _, out _);
            return Color.HSVToRGB(h, 0.96f, 1f).linear;
        }

        // ------------------------------------------------------------------ the puck

        PropBody? _puck;
        Transform? _over, _beam;
        TrailRenderer? _trail;
        Vector3 _last;

        /// <summary>0.72 across, 0.5 high: a slab of tyre rubber between two steel discs, a chem light burning in its groove and in its top.</summary>
        static void PuckMesh(SetMesh m, SetMesh lit)
        {
            const float r = (float)R.CanR, h = (float)R.CanH * 0.5f;
            m.Turn(Vector3.zero, new[] { (r - 0.05f, -h, Rubber), (r - 0.01f, -h + 0.03f, Rubber), (r, -h + 0.06f, Rubber), (r, -0.1f, Rubber), (r - 0.03f, -0.09f, Black) }, 30);
            m.Turn(Vector3.zero, new[] { (r - 0.03f, 0.09f, Black), (r, 0.1f, Rubber), (r, h - 0.05f, Rubber), (r - 0.03f, h, Bright), (r - 0.07f, h, Bright), (r - 0.075f, h - 0.02f, Black) }, 30);
            m.Turn(Vector3.zero, new[] { (0.15f, h - 0.02f, Black), (0.145f, h, Bright), (0f, h, Bright) }, 20);
            lit.Turn(Vector3.zero, new[] { (r - 0.012f, -0.095f, Lime), (r - 0.004f, -0.05f, Lime), (r - 0.004f, 0.05f, Lime), (r - 0.012f, 0.095f, Lime) }, 30);
            lit.Turn(Vector3.zero, new[] { (r - 0.075f, h - 0.012f, Lime), (r - 0.09f, h - 0.004f, Lime), (0.165f, h - 0.004f, Lime), (0.15f, h - 0.012f, Lime) }, 30);
            for (int i = 0; i < 3; i++)   // (spokes over the light: it's seen to spin)
            {
                var q = Quaternion.Euler(0, i * 120f, 0);
                m.Box(q * new Vector3((r + 0.1f) * 0.5f, h - 0.002f, 0), new Vector3(r - 0.18f, 0.012f, 0.05f), Rubber, 0.003f, q);
                m.Box(q * new Vector3(r - 0.004f, 0, 0), new Vector3(0.012f, 0.2f, 0.06f), Rubber, 0.003f, q);
            }
        }

        /// <summary>What it throws into the place: a halo on the floor, a shine standing over it (seen over people's heads), a trail, light. Beside it, not
        /// on it: they stay upright, and go where the puck is drawn.</summary>
        void PuckLight(PropBody p)
        {
            _puck = p;
            if (_over == null)
            {
                _over = new GameObject("puck light").transform;
                _over.SetParent(_mode, false);
                var c = new Color(0.42f, 1f, 0.05f);
                Color A(float a) => new Color(c.r, c.g, c.b, a);
                var halo = new SoftMesh();
                halo.Ring(0f, 0f, 0.36f, A(0.55f), A(0.5f));
                halo.Ring(0f, 0.36f, 0.6f, A(0.5f), A(0.2f));
                halo.Ring(0f, 0.6f, 1.25f, A(0.2f), A(0f));
                var hg = halo.Done(_over, "puck halo", SoftMesh.Shine("puck halo"));
                if (hg != null)
                    hg.transform.localPosition = new Vector3(0, -(float)R.CanH * 0.5f + 0.03f, 0);
                var beam = new SoftMesh();
                foreach (float s in new[] { -1f, 1f })
                {
                    beam.Quad(Vector3.zero, new Vector3(s * 0.24f, 0, 0), new Vector3(s * 0.2f, 0.9f, 0), new Vector3(0, 0.9f, 0), A(0.5f), A(0f), A(0f), A(0.28f));
                    beam.Quad(new Vector3(0, 0.9f, 0), new Vector3(s * 0.2f, 0.9f, 0), new Vector3(s * 0.12f, 2.5f, 0), new Vector3(0, 2.5f, 0), A(0.28f), A(0f), A(0f), A(0f));
                }
                _beam = beam.Done(_over, "puck shine", SoftMesh.Shine("puck shine"))?.transform;
                if (_beam != null)
                    _beam.localPosition = new Vector3(0, (float)R.CanH * 0.5f, 0);
                var l = new GameObject("puck lamp").AddComponent<Light>();
                l.transform.SetParent(_over, false);
                l.transform.localPosition = new Vector3(0, 0.55f, 0);
                l.type = LightType.Point;
                l.color = c;
                l.range = 4.5f;
                l.intensity = 3.5f;
                l.shadows = LightShadows.None;
                var tg = new GameObject("puck trail");
                tg.transform.SetParent(_over, false);
                tg.transform.localPosition = new Vector3(0, -0.12f, 0);
                tg.transform.localRotation = Quaternion.Euler(-90f, 0, 0);   // (lies flat)
                _trail = tg.AddComponent<TrailRenderer>();
                _trail.alignment = LineAlignment.TransformZ;
                _trail.sharedMaterial = SoftMesh.Shine("puck trail");
                _trail.time = 0.5f;
                _trail.minVertexDistance = 0.12f;
                _trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.62f), new Keyframe(1, 0.05f));
                _trail.colorGradient = new Gradient
                {
                    colorKeys = new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                    alphaKeys = new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) },
                };
                _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _last = p.DrawnPose.position;
            _over.position = _last;
            _trail?.Clear();
        }

        void PuckFrame()
        {
            if (_over == null)
                return;
            bool on = _puck != null && _puck.Valid;
            if (_over.gameObject.activeSelf != on)
                _over.gameObject.SetActive(on);
            if (!on)
                return;
            var at = _puck!.DrawnPose.position;
            _over.position = at;
            if ((at - _last).sqrMagnitude > 2.5f * 2.5f)
                _trail?.Clear();   // (put back to the middle: no streak across the rink)
            _last = at;
            var cam = UnityEngine.Camera.main;
            if (_beam != null && cam != null)
            {
                var d = cam.transform.position - at;
                _beam.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            }
        }

        // ------------------------------------------------------------------ goals: a roller door each

        readonly Material?[] _frame = new Material?[2];
        readonly Light?[] _inside = new Light?[2];
        readonly float[] _cheer = new float[2];

        void Goal(int t)
        {
            float s = (float)R.Side(t), HX = (float)R.HX, GW = (float)R.GW, GH = (float)R.GH, GD = (float)R.GD, back = HX + 0.5f + GD - 0.1f;
            var tc = _team[t];
            var dull = Color.Lerp(tc, Steel, 0.45f) * 0.8f;
            var m = new SetMesh { M = Matrix4x4.Scale(Vector3.one) };
            var lit = new SetMesh();
            // the door, down, at the back of the bay: slats, a rubber foot, a handle
            int n = 15;
            for (int i = 0; i < n; i++)
            {
                float h = GH / n;
                m.Box(new Vector3(s * (back - 0.03f), (i + 0.5f) * h, 0), new Vector3(0.06f, h * 0.9f, GW - 0.02f), i == 6 || i == 7 ? tc * 0.85f : i % 2 == 0 ? Slat : Slat * 0.88f, 0.02f);
            }
            m.Box(new Vector3(s * (back - 0.012f), GH * 0.5f, 0), new Vector3(0.02f, GH, GW), Black, 0f);
            m.Box(new Vector3(s * (back - 0.08f), 0.1f, 0), new Vector3(0.08f, 0.14f, GW - 0.05f), Rubber, 0.02f);
            // the bay's cheeks: rails, a kerb, the ceiling's own dark
            foreach (float z in new[] { -1f, 1f })
            {
                m.Box(new Vector3(s * (HX + 0.5f + GD * 0.5f), GH * 0.5f, z * (GW * 0.5f - 0.012f)), new Vector3(GD, GH, 0.02f), dull * 0.6f, 0f);
                m.Box(new Vector3(s * (back - 0.12f), GH * 0.5f, z * (GW * 0.5f - 0.05f)), new Vector3(0.14f, GH, 0.07f), Steel, 0.015f);
                m.Box(new Vector3(s * (HX + 0.5f + GD * 0.5f), 0.13f, z * (GW * 0.5f - 0.03f)), new Vector3(GD, 0.24f, 0.05f), Yellow * 0.85f, 0.015f);
                // the frame in front: a steel channel, bolted
                m.Box(new Vector3(s * (HX - 0.03f), (GH + 0.5f) * 0.5f, z * (GW * 0.5f + 0.29f)), new Vector3(0.14f, GH + 0.5f, 0.3f), Slat * 0.7f, 0.03f);
                for (int i = 0; i < 5; i++)
                    m.Box(new Vector3(s * (HX - 0.105f), 0.3f + i * 0.55f, z * (GW * 0.5f + 0.35f)), new Vector3(0.03f, 0.07f, 0.07f), Bright, 0.012f);
                lit.Box(new Vector3(s * (HX - 0.06f), GH * 0.5f, z * (GW * 0.5f + 0.09f)), new Vector3(0.12f, GH, 0.1f), Color.white, 0.02f);
            }
            m.Box(new Vector3(s * (HX + 0.5f + GD * 0.5f), GH - 0.012f, 0), new Vector3(GD, 0.02f, GW), Black * 1.6f, 0f);
            lit.Box(new Vector3(s * (HX - 0.06f), GH + 0.09f, 0), new Vector3(0.12f, 0.1f, GW + 0.28f), Color.white, 0.02f);
            lit.Box(new Vector3(s * (HX + 1.7f), GH - 0.05f, 0), new Vector3(0.09f, 0.05f, GW - 1f), Color.white, 0.01f);   // (a tube under the bay's ceiling)
            // the drum the door rolls up on, over the opening, its end plates and motor, the last slats and the striped foot of a second door hanging out of it
            m.M = Matrix4x4.TRS(new Vector3(s * (HX - 0.2f), GH + 0.5f, 0), Quaternion.Euler(90f, 0, 0), Vector3.one);
            float w = GW * 0.5f + 0.35f;
            var roll = new List<(float, float, Color)> { (0f, -w, Steel), (0.3f, -w, Steel), (0.3f, -w + 0.06f, Steel), (0.235f, -w + 0.07f, Black) };
            for (int i = 0; i <= 12; i++)
                roll.Add((i % 2 == 0 ? 0.24f : 0.225f, Mathf.Lerp(-w + 0.1f, w - 0.1f, i / 12f), i / 4 == 1 ? tc * 0.75f : Slat));
            roll.AddRange(new[] { (0.235f, w - 0.07f, Black), (0.3f, w - 0.06f, Steel), (0.3f, w, Steel), (0f, w, Steel) });
            m.Turn(Vector3.zero, roll, 18);
            m.M = Matrix4x4.identity;
            m.Box(new Vector3(s * (HX - 0.24f), GH + 0.5f, w + 0.2f), new Vector3(0.42f, 0.34f, 0.36f), Yellow * 0.8f, 0.05f);
            m.Bar(new Vector3(s * (HX - 0.1f), GH + 0.55f, w + 0.4f), new Vector3(s * (HX - 0.06f), 4.4f, w + 0.4f), 0.05f, Black);
            m.Done(_mode, "roller door " + t);
            _frame[t] = Mats.Glowing(tc, Hot(t) * 3f, "goal frame " + t);
            lit.Done(_mode, "goal frame " + t, _frame[t], false);
            var l = _inside[t] = new GameObject("goal lamp").AddComponent<Light>();
            l.transform.SetParent(_mode, false);
            l.transform.localPosition = new Vector3(s * (HX + 1.4f), 1.6f, 0);
            l.type = LightType.Point;
            l.color = Color.Lerp(tc, Color.white, 0.1f);
            l.range = 8f;
            l.intensity = 5f;
            l.shadows = LightShadows.None;
        }

        /// <summary>A puck over the line: that frame swells, once, and sinks back.</summary>
        void GoalFrame(float dt)
        {
            for (int t = 0; t < 2; t++)
            {
                if (_puck != null && _puck.Valid && _puck.transform.position.x * (float)R.Side(t) > R.HX + R.CanR && Mathf.Abs(_puck.transform.position.z) < R.GW * 0.5)
                    _cheer[t] = Mathf.Min(1f, _cheer[t] + dt * 2.2f);
                else if (_cheer[t] <= 0f)
                    continue;
                else
                    _cheer[t] = Mathf.Max(0f, _cheer[t] - dt * 0.8f);
                float k = Mathf.SmoothStep(0f, 1f, _cheer[t]);
                _frame[t]?.SetColor("_EmissionColor", Hot(t) * (3f + 5f * k));
                if (_inside[t] != null)
                    _inside[t]!.intensity = 5f + 9f * k;
            }
        }

        // ------------------------------------------------------------------ the keeper, the oil

        /// <summary>An oil drum 0.84 across and 1.05 high in the team's colour, its lid (0.94) a lit ring; a goalkeeper's mask on it, front and back: a painted shell, a steel cage
        /// before two sly eyes, and a grin across the chin.</summary>
        static void Keeper(SetMesh m, SetMesh lit, Color tc)
        {
            const float r = 0.42f, b = -0.525f;
            var body = tc * 0.62f;
            body.a = 1f;
            m.Turn(Vector3.zero, new[]
            {
                (0f, b, Rust), (r - 0.03f, b, Rust), (r, b + 0.02f, Black), (r, b + 0.13f, Black), (r - 0.012f, b + 0.14f, body), (r - 0.012f, -0.2f, body), (r, -0.18f, body), (r, -0.16f, body), (r - 0.012f, -0.14f, body),
                (r - 0.012f, 0.18f, body), (r, 0.2f, body), (r, 0.22f, body), (r - 0.012f, 0.24f, body), (r - 0.012f, 0.44f, body), (r, 0.46f, Steel), (0.47f, 0.5f, Steel), (0.47f, 0.52f, Steel),
            }, 28);
            m.Turn(Vector3.zero, new[] { (0.47f, 0.59f, Steel), (0.45f, 0.61f, Steel), (0.4f, 0.61f, Steel), (0.38f, 0.585f, body), (0.12f, 0.585f, body), (0.1f, 0.6f, Bright), (0f, 0.6f, Bright) }, 28);
            lit.Turn(Vector3.zero, new[] { (0.462f, 0.52f, Color.white), (0.468f, 0.535f, Color.white), (0.468f, 0.575f, Color.white), (0.462f, 0.59f, Color.white) }, 28);
            // the mask; half a turn on, again
            const int cols = 120, rows = 100;
            const float half = 0.9f, y0 = -0.34f, y1 = 0.42f;
            Color? At(int i, int j)
            {
                float u = (i + 0.5f) / cols * 2f - 1f, v = (j + 0.5f) / rows * 2f - 1f;   // (across, up)
                float wide = v > 0f ? 0.98f : Mathf.Lerp(0.98f, 0.8f, v * v);
                if (Mathf.Pow(Mathf.Abs(u / wide), 3.2f) + Mathf.Pow(Mathf.Abs(v), 3.2f) > 1f)
                    return null;
                if (Mathf.Pow(Mathf.Abs(u / wide), 3.2f) + Mathf.Pow(Mathf.Abs(v), 3.2f) > 0.84f)
                    return Black;   // (the shell's padded rim)
                // the grin: wide, up at the corners, big square teeth
                float low = -0.72f + 0.5f * u * u, high = -0.36f + 0.24f * u * u;
                if (Mathf.Abs(u) < 0.74f && v > low - 0.035f && v < high + 0.035f)
                {
                    float gap = Mathf.Abs(Mathf.Repeat(u / 0.185f + 0.5f, 1f) - 0.5f) * 0.185f;
                    return v < low || v > high || gap > 0.082f || Mathf.Abs(v - (low + high) * 0.5f) < 0.014f ? Black : Bone;
                }
                // the opening, and who looks out of it
                if (Mathf.Pow(Mathf.Abs(u) / 0.66f, 3f) + Mathf.Pow(Mathf.Abs(v - 0.18f) / 0.4f, 3f) < 1f)
                {
                    float eu = (Mathf.Abs(u) - 0.27f) / 0.15f, lid = 0.24f + (Mathf.Abs(u) - 0.27f) * 0.5f;
                    if (eu * eu + (v - 0.2f) * (v - 0.2f) / 0.0081f < 1f && v < lid)
                        return (Mathf.Abs(u) - 0.23f) * (Mathf.Abs(u) - 0.23f) + (v - 0.18f) * (v - 0.18f) < 0.0022f ? Black : Yellow;
                    return Black;
                }
                // paint on the shell: three stripes that spread over the brow
                float fan = v > 0.55f ? Mathf.Abs(u) / (0.35f + v) : 1f;
                return fan < 0.07f || fan > 0.2f && fan < 0.34f ? tc * 0.9f : Bone;
            }
            for (int side = 0; side < 2; side++)
            {
                // the cage stands off the shell
                Vector3 W(float u, float v, float off) { float a = side * Mathf.PI + u * half; return new Vector3(Mathf.Cos(a) * (r + off), Mathf.Lerp(y0, y1, (v + 1f) * 0.5f), Mathf.Sin(a) * (r + off)); }
                foreach (float v in new[] { -0.16f, 0.07f, 0.33f, 0.53f })
                    for (int i = 0; i < 8; i++)
                    {
                        float ha = v < 0f || v > 0.5f ? 0.56f : 0.68f, a = Mathf.Lerp(-ha, ha, i / 8f), b2 = Mathf.Lerp(-ha, ha, (i + 1) / 8f);
                        m.Bar(W(a, v, 0.026f), W(b2, v, 0.026f), 0.017f, Bright, 0.004f);
                    }
                foreach (float u in new[] { -0.46f, 0f, 0.46f })
                    m.Bar(W(u, -0.19f, 0.03f), W(u, 0.56f, 0.03f), 0.017f, Bright, 0.004f);
            }
            for (int side = 0; side < 2; side++)
                for (int j = 0; j < rows; j++)
                    for (int i = 0; i < cols;)
                    {
                        var c = At(i, j);
                        int to = i + 1;   // (as far as the colour goes on, but no further than the drum's curve allows)
                        while (to < cols && to - i < 10 && At(to, j) == c)
                            to++;
                        if (c is Color cc)
                        {
                            float a0 = side * Mathf.PI + (i / (float)cols * 2f - 1f) * half, a1 = side * Mathf.PI + (to / (float)cols * 2f - 1f) * half, am = (a0 + a1) * 0.5f;
                            float ya = Mathf.Lerp(y0, y1, j / (float)rows), yb = Mathf.Lerp(y0, y1, (j + 1) / (float)rows);
                            Vector3 P(float a, float y) => new Vector3(Mathf.Cos(a) * (r + 0.007f), y, Mathf.Sin(a) * (r + 0.007f));
                            m.Quad(P(a0, ya), P(a1, ya), P(a1, yb), P(a0, yb), new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)), cc);
                        }
                        i = to;
                    }
        }

        /// <summary>How far the puddle runs that way: uneven, but never much short of where the slipping starts, nor past it.</summary>
        static float Edge(float a) => (float)R.OilR * Mathf.Min(1.02f, 0.93f + 0.055f * Mathf.Sin(a * 2f + 0.6f) + 0.045f * Mathf.Sin(a * 3f + 2.1f) + 0.03f * Mathf.Sin(a * 5f + 4f) + 0.018f * Mathf.Sin(a * 9f + 1f));

        static readonly (float X, float Z, float R)[] Drips = { (1.62f, 0.35f, 0.1f), (1.78f, 0.2f, 0.045f), (-1.35f, 1.02f, 0.085f), (-1.5f, 1.2f, 0.04f), (0.3f, -1.62f, 0.07f), (-1.66f, -0.55f, 0.055f) };

        /// <summary>A puddle, flat on the paint, and what dripped beside it.</summary>
        static void Oil(SetMesh m)
        {
            const int n = 72;
            void Blot(Vector3 c, System.Func<float, float> r, int k0)
            {
                for (int k = 0; k < k0; k++)
                {
                    float a = k * Mathf.PI * 2f / k0, b = (k + 1) * Mathf.PI * 2f / k0;
                    Vector3 P(float an) => c + new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)) * r(an);
                    m.Quad(c, P(a), P((a + b) * 0.5f), P(b), Vector3.up, Color.white);
                }
            }
            Blot(Vector3.up * 0.006f, Edge, n);
            foreach (var (x, z, d) in Drips)
                Blot(new Vector3(x, 0.006f, z), a => d * (1f + 0.18f * Mathf.Sin(a * 2f + x * 5f)), 14);
        }

        /// <summary>What shows in a puddle: the strip lights overhead, where this camera would see them in it (worked out at every point of it, every frame,
        /// so they slide over it as you walk), and here and there, where it's thinnest, a breath of petrol's colours.</summary>
        sealed class Wet
        {
            public Transform At = null!;
            public Mesh Mesh = null!;
            public Vector3[] P = null!;
            public Color[] Film = null!, C = null!;
        }
        readonly List<Wet> _wet = new List<Wet>();
        const int WetRings = 16, WetRound = 56;

        void Film(Transform t)
        {
            var w = new Wet { At = t };
            var p = new List<Vector3>();
            var f = new List<Color>();
            var tri = new List<int>();
            for (int i = 0; i <= WetRings; i++)
                for (int k = 0; k <= WetRound; k++)
                {
                    float a = k % WetRound * Mathf.PI * 2f / WetRound, q = i / (float)WetRings;
                    p.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Edge(a) * q * 0.99f) + Vector3.up * 0.009f);
                    float thin = Mathf.Clamp01((q - 0.72f) / 0.2f) * Mathf.InverseLerp(0.55f, 0.95f, Mathf.Sin(a * 2f + 0.9f) * 0.5f + 0.5f) * (q > 0.99f ? 0.3f : 1f);
                    f.Add(Color.HSVToRGB(Mathf.Repeat(q * 3.2f + 0.12f * Mathf.Sin(a * 4f), 1f), 0.75f, 1f) * (thin * 0.13f));
                }
            for (int i = 0; i < WetRings; i++)
                for (int k = 0; k < WetRound; k++)
                {
                    int a = i * (WetRound + 1) + k, b = a + WetRound + 1;
                    tri.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            w.P = p.ToArray();
            w.Film = f.ToArray();
            w.C = f.ToArray();
            var up = new Vector3[w.P.Length];
            for (int i = 0; i < up.Length; i++)
                up[i] = Vector3.up;
            w.Mesh = new Mesh { name = "oil shine" };
            w.Mesh.MarkDynamic();
            w.Mesh.vertices = w.P;
            w.Mesh.normals = up;
            w.Mesh.colors = w.C;
            w.Mesh.triangles = tri.ToArray();
            if (!_mats.TryGetValue("wet", out var mat) || mat == null)
                mat = _mats["wet"] = SoftMesh.Shine("oil shine");
            Show(t, "oil shine", w.Mesh, mat, false).AddComponent<OwnMesh>().Mesh = w.Mesh;
            _wet.Add(w);
        }

        // (the strip lights: ParkingGarage.Hockey's rows)
        static readonly float[] StripX = { -16.2f, -5.4f, 5.4f, 16.2f }, StripZ = { -15f, -5f, 5f, 15f };
        const float StripY = 6.7f, StripHalf = 2.3f;

        void WetFrame()
        {
            var cam = UnityEngine.Camera.main;
            for (int i = _wet.Count - 1; i >= 0; i--)
            {
                var w = _wet[i];
                if (w.At == null)
                {
                    _wet.RemoveAt(i);
                    continue;
                }
                if (cam == null)
                    continue;
                var eye = cam.transform.position;
                for (int k = 0; k < w.P.Length; k++)
                {
                    var p = w.At.TransformPoint(w.P[k]);
                    var d = p - eye;
                    float down = Mathf.Max(0.05f, -d.y), s = (StripY - p.y) / down, x = p.x + d.x * s, z = p.z + d.z * s, sum = 0f;
                    float blur = 0.28f + 0.03f * s;   // (oil lies still, not quite as still as a mirror)
                    foreach (float lx in StripX)
                    {
                        float ex = Mathf.Max(0f, Mathf.Abs(x - lx) - StripHalf);
                        if (ex > 2f)
                            continue;
                        foreach (float lz in StripZ)
                        {
                            float ez = Mathf.Abs(z - lz);
                            if (ez < 2f)
                                sum += Mathf.Exp(-(ez * ez + ex * ex) / (blur * blur));
                        }
                    }
                    float flat = 1f - down / d.magnitude, seen = 0.1f + 0.75f * flat * flat;   // (the flatter you look on it, the more it's a mirror)
                    w.C[k] = w.Film[k] + new Color(0.8f, 0.95f, 0.9f) * (sum * seen) + new Color(0.02f, 0.024f, 0.032f) * (0.4f + flat);
                }
                w.Mesh.colors = w.C;
            }
        }

        // ------------------------------------------------------------------ the car

        KinematicBody? _car;
        Transform? _carLook;
        Material? _heads, _tails, _pool;
        readonly List<Light> _beams = new List<Light>();
        AudioSource? _engine;
        float _yaw, _from, _light, _turn = 1f, _z, _speed;
        int _stage;

        /// <summary>It always drives forward: on either side of the rink it waits on a steel turntable, which brings it round.</summary>
        void Turntables()
        {
            var m = new SetMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                m.M = Matrix4x4.Translate(new Vector3(0, 0.03f, s * (float)R.CarPark));
                m.Turn(Vector3.zero, new[] { (2.75f, 0f, Black), (2.72f, 0.02f, Yellow * 0.8f), (2.55f, 0.022f, Yellow * 0.8f), (2.54f, 0.01f, Black), (2.48f, 0.01f, Black), (2.47f, 0.024f, Slat * 0.6f), (0.4f, 0.026f, Slat * 0.7f), (0.38f, 0.035f, Steel), (0f, 0.036f, Steel) }, 40);
            }
            m.Done(_mode, "turntables", null, false);
        }

        void DressCar(KinematicBody k)
        {
            var old = k.GetComponentsInChildren<MeshRenderer>();
            _car = k;
            _carLook = new GameObject("car").transform;
            _carLook.SetParent(k.transform, false);
            var m = new SetMesh();
            var head = new SetMesh();
            var tail = new SetMesh();
            CarMesh(m, head, tail);
            m.Done(_carLook, "car body");
            _heads = Mats.Glowing(new Color(0.9f, 0.88f, 0.8f), Color.black, "car headlights");
            head.Done(_carLook, "car headlights", _heads, false);
            _tails = Mats.Glowing(new Color(0.4f, 0.02f, 0.01f), Color.black, "car tail lights");
            tail.Done(_carLook, "car tail lights", _tails, false);
            foreach (var r in old)
                r.enabled = false;
            // what the headlights lay on the lane: as wide as the lane, as long as the crossing
            var pool = new SoftMesh();
            Color A(float a) => new Color(1f, 0.93f, 0.72f, a);
            const float len = 18.5f, w = (float)R.LaneW * 0.5f;
            float z0 = R.CarBody.Z * 0.5f;
            // (soft on every side: brightest along the middle, nothing left at the lane's edges or at either end)
            var along = new[] { (0f, 0.25f), (0.08f, 0.6f), (0.2f, 1f), (0.45f, 0.85f), (0.75f, 0.45f), (1f, 0f) };
            const int across = 12;
            for (int i = 0; i + 1 < along.Length; i++)
                for (int q = 0; q < across; q++)
                {
                    float Wide(float t) => Mathf.Lerp(1.15f, w * 1.1f, Mathf.Clamp01(t * 5f));
                    Vector3 P(int at, int j) => new Vector3((j * 2f / across - 1f) * Wide(along[at].Item1), 0, z0 + along[at].Item1 * len);
                    Color C(int at, int j) { float x = j * 2f / across - 1f; return A(0.25f * along[at].Item2 * Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(x)) * 1.6f)); }
                    pool.Quad(P(i, q), P(i, q + 1), P(i + 1, q + 1), P(i + 1, q), C(i, q), C(i, q + 1), C(i + 1, q + 1), C(i + 1, q));
                }
            _pool = SoftMesh.Shine("headlight pool");
            _pool.SetColor("_BaseColor", Color.black);
            var pg = pool.Done(_carLook, "headlight pool", _pool);
            if (pg != null)
                pg.transform.localPosition = new Vector3(0, 0.078f, 0);
            _beams.Clear();
            foreach (float s in new[] { -1f, 1f })
            {
                var l = new GameObject("headlight").AddComponent<Light>();
                l.transform.SetParent(_carLook, false);
                l.transform.localPosition = new Vector3(s * 0.62f, 0.75f, z0 + 0.05f);
                l.transform.localRotation = Quaternion.Euler(4f, 0, 0);
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.93f, 0.76f);
                l.range = 24f;
                l.spotAngle = 38f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                _beams.Add(l);
            }
            _engine = AudioSystem.LoopPlayer(k.gameObject, "veh_engine_big", -80.0);
            _z = k.transform.position.z;
            _yaw = _from = Ahead(_z);
            _light = 0f;
            _turn = 1f;
            _stage = 0;
        }

        /// <summary>Where it goes next from there (Unity yaw).</summary>
        static float Ahead(float z) => z < 0f ? 0f : 180f;

        void CarFrame(float dt)
        {
            if (_car == null || !_car.Valid || _carLook == null)
                return;
            float z = _car.DrawnPose.position.z, was = _z;
            _z = z;
            int stage = _car.NetFlags & (CarWakes | CarWarns | CarGoes);
            bool put = Mathf.Abs(z - was) > 2f;
            _speed = put ? 0f : Mathf.Lerp(_speed, Mathf.Abs(z - was) / Mathf.Max(dt, 0.001f), 1f - Mathf.Exp(-6f * dt));
            // the table brings it round once it stands
            if (put)
                (_yaw, _turn) = (Ahead(z), 1f);
            else if (stage != CarGoes && Mathf.Abs(z) > (float)R.CarPark - 0.02f)
            {
                if (_turn >= 1f && Mathf.Abs(Mathf.DeltaAngle(_yaw, Ahead(z))) > 1f)
                    (_from, _turn) = (_yaw, 0f);
                if (_turn < 1f)
                {
                    _turn = Mathf.Min(1f, _turn + dt / 6f);
                    _yaw = _from + 180f * Mathf.SmoothStep(0f, 1f, _turn);
                    if (_turn >= 1f)
                        _yaw = Ahead(z);
                }
            }
            _carLook.localRotation = Quaternion.Euler(0, _yaw, 0);
            // the lights: side lights while it sleeps, dipped with the engine, full before it goes: a second and more to come up. The glass itself stays about
            // under what blooms: it's looked into from the rink, and must never glare
            float want = stage == CarGoes || stage == CarWarns ? 1f : stage == CarWakes ? 0.3f : 0.04f;
            _light = Mathf.MoveTowards(_light, want, dt * 0.5f);
            _heads?.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.68f) * (0.5f + _light * 2.4f));
            _tails?.SetColor("_EmissionColor", new Color(1f, 0.03f, 0.01f) * (0.6f + _light * 2.5f));
            float off = stage == CarGoes || Mathf.Abs(z) < (float)R.CarPark - 0.1f ? 0f : Mathf.Abs(Mathf.DeltaAngle(_yaw, Ahead(z)));
            float open = _light * Mathf.InverseLerp(40f, 5f, off);   // (on the lane only while it looks down the lane)
            _pool?.SetColor("_BaseColor", new Color(open, open, open, 1f));
            foreach (var l in _beams)
                l.intensity = _light * 14f;
            if (stage != _stage)
            {
                if (stage == CarWakes)
                    AudioSystem.At("truck_start", _car.Position, 1.0);
                else if (stage == CarGoes)
                    AudioSystem.At("kart_skid", _car.Position, 0.8);
                _stage = stage;
            }
            if (_engine != null)
            {
                float on = Mathf.Clamp01((_light - 0.1f) / 0.9f);
                _engine.volume = (0.12f * Mathf.Min(1f, on * 5f) + 0.4f * on) * (float)Volumes.Gain("SFX");
                _engine.pitch = 0.75f + 0.25f * on + 0.45f * Mathf.Clamp01(_speed / (float)R.CarV);
            }
        }

        /// <summary>An old two-door with a long bonnet, black, one red wing from another car: 1.9 wide, 4.2 long, 1.6 high, as the rules have it; nose along +z.</summary>
        static void CarMesh(SetMesh m, SetMesh head, SetMesh tail)
        {
            var paint = new Color(0.12f, 0.14f, 0.18f);
            var side = new Color(0.14f, 0.165f, 0.21f);
            var wing = new Color(0.5f, 0.045f, 0.03f);
            var glass = new Color(0.02f, 0.03f, 0.04f);
            // cross-sections from tail to nose: z, floor, waist, deck, half width at the waist, half width of the deck
            var c = new[]
            {
                (-2.08f, 0.5f, 0.7f, 0.86f, 0.84f, 0.76f), (-2.0f, 0.36f, 0.74f, 0.96f, 0.91f, 0.82f), (-1.3f, 0.3f, 0.78f, 1.0f, 0.95f, 0.84f), (-0.6f, 0.26f, 0.78f, 1.0f, 0.95f, 0.84f), (0.45f, 0.26f, 0.76f, 1.0f, 0.94f, 0.84f),
                (0.62f, 0.26f, 0.76f, 0.99f, 0.94f, 0.84f), (1.4f, 0.28f, 0.76f, 0.94f, 0.95f, 0.83f), (2.0f, 0.32f, 0.7f, 0.86f, 0.92f, 0.8f), (2.09f, 0.4f, 0.64f, 0.8f, 0.86f, 0.74f),
            };
            for (int i = 0; i + 1 < c.Length; i++)
            {
                var (z0, f0, w0, d0, a0, b0) = c[i];
                var (z1, f1, w1, d1, a1, b1) = c[i + 1];
                m.Quad(new Vector3(-b0, d0, z0), new Vector3(b0, d0, z0), new Vector3(b1, d1, z1), new Vector3(-b1, d1, z1), Vector3.up, paint);
                foreach (float s in new[] { -1f, 1f })
                {
                    var col = s > 0 && i >= 5 && i <= 6 ? wing : side;
                    m.Quad(new Vector3(s * a0, w0, z0), new Vector3(s * a1, w1, z1), new Vector3(s * b1, d1, z1), new Vector3(s * b0, d0, z0), new Vector3(s, 0.8f, 0), Color.Lerp(col, Color.white, 0.06f));
                    m.Quad(new Vector3(s * a0 * 0.95f, f0, z0), new Vector3(s * a1 * 0.95f, f1, z1), new Vector3(s * a1, w1, z1), new Vector3(s * a0, w0, z0), new Vector3(s, -0.1f, 0), col);
                }
            }
            foreach (int e in new[] { 0, c.Length - 1 })
            {
                var (z, f, w, d, a, b) = c[e];
                var o = e == 0 ? Vector3.back : Vector3.forward;
                m.Quad(new Vector3(-a * 0.95f, f, z), new Vector3(a * 0.95f, f, z), new Vector3(a, w, z), new Vector3(-a, w, z), o, Black);
                m.Quad(new Vector3(-a, w, z), new Vector3(a, w, z), new Vector3(b, d, z), new Vector3(-b, d, z), o, paint);
            }
            // the cabin: glass, pillars, the roof
            float rb = -0.98f, rt = -0.62f, ft = 0.22f, fb = 0.68f, top = 1.52f, bw = 0.82f, tw = 0.66f;
            m.Quad(new Vector3(-bw, 1f, fb), new Vector3(bw, 1f, fb), new Vector3(tw, top, ft), new Vector3(-tw, top, ft), new Vector3(0, 0.6f, 1), glass);
            m.Quad(new Vector3(-bw, 1f, rb), new Vector3(bw, 1f, rb), new Vector3(tw, top, rt), new Vector3(-tw, top, rt), new Vector3(0, 0.6f, -1), glass);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Quad(new Vector3(s * bw, 1f, rb), new Vector3(s * bw, 1f, fb), new Vector3(s * tw, top, ft), new Vector3(s * tw, top, rt), new Vector3(s, 0.4f, 0), glass);
                m.Bar(new Vector3(s * bw, 1f, fb), new Vector3(s * tw, top, ft), 0.06f, paint, 0.01f);
                m.Bar(new Vector3(s * bw, 1f, rb), new Vector3(s * tw, top, rt), 0.12f, paint, 0.02f);
                m.Bar(new Vector3(s * (bw + 0.005f), 1f, -0.32f), new Vector3(s * (tw + 0.005f), top, -0.3f), 0.07f, paint, 0.01f);
                m.Bar(new Vector3(s * (tw + 0.01f), top, rt), new Vector3(s * (tw + 0.01f), top, ft), 0.05f, Bright, 0.01f);
                // door, handle, a chrome line, mirror, pipe
                m.Box(new Vector3(s * 0.955f, 0.66f, 0.52f), new Vector3(0.012f, 0.62f, 0.015f), Black, 0f);
                m.Box(new Vector3(s * 0.955f, 0.66f, -0.55f), new Vector3(0.012f, 0.62f, 0.015f), Black, 0f);
                m.Box(new Vector3(s * 0.965f, 0.8f, -0.4f), new Vector3(0.03f, 0.035f, 0.16f), Bright, 0.008f);
                m.Bar(new Vector3(s * 0.955f, 0.5f, -1.0f), new Vector3(s * 0.955f, 0.5f, 0.98f), 0.022f, Bright);
                m.Box(new Vector3(s * 0.93f, 1.05f, 0.5f), new Vector3(0.12f, 0.09f, 0.07f), Bright, 0.02f);
                m.Bar(new Vector3(s * 0.5f, 0.3f, -2.1f), new Vector3(s * 0.5f, 0.3f, -1.7f), 0.09f, Steel, 0.02f);
                // wheels in their arches
                foreach (float z in new[] { -1.32f, 1.36f })
                {
                    m.Box(new Vector3(s * 0.915f, 0.44f, z), new Vector3(0.08f, 0.6f, 0.86f), Black, 0.12f);
                    var keep = m.M;
                    m.M = keep * Matrix4x4.TRS(new Vector3(s * 0.8f, 0.345f, z), Quaternion.Euler(0, 0, -s * 90f), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.345f, 0f, Rubber), (0.345f, 0.15f, Rubber), (0.32f, 0.165f, Rubber), (0.22f, 0.165f, Bone * 0.8f), (0.215f, 0.14f, Black), (0.1f, 0.135f, Black), (0.09f, 0.165f, Bright), (0f, 0.17f, Bright) }, 20);
                    for (int i = 0; i < 5; i++)
                    {
                        var q = Quaternion.Euler(0, i * 72f, 0);
                        m.Box(q * new Vector3(0.15f, 0.148f, 0), new Vector3(0.14f, 0.02f, 0.06f), Bright, 0.006f, q);
                    }
                    m.M = keep;
                }
                // lamps: two a side in front, a bar behind
                foreach (float x in new[] { 0.5f, 0.71f })
                {
                    var keep = m.M;
                    m.M = head.M = keep * Matrix4x4.TRS(new Vector3(s * x, 0.69f, 2.08f), Quaternion.Euler(90f, 0, 0), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.1f, -0.03f, Bright), (0.1f, 0.03f, Bright), (0.085f, 0.03f, Bright) }, 14);
                    head.Turn(Vector3.zero, new[] { (0.085f, 0.015f, Color.white), (0.06f, 0.032f, Color.white), (0f, 0.036f, Color.white) }, 14);
                    m.M = head.M = keep;
                }
                tail.Box(new Vector3(s * 0.56f, 0.72f, -2.085f), new Vector3(0.42f, 0.09f, 0.03f), Color.white, 0.01f);
                tail.Box(new Vector3(s * 0.56f, 0.6f, -2.085f), new Vector3(0.42f, 0.06f, 0.03f), Color.white, 0.01f);
            }
            m.Box(new Vector3(0, top + 0.012f, (rt + ft) * 0.5f), new Vector3(tw * 2f, 0.05f, ft - rt + 0.06f), paint, 0.02f);
            // grille, bumpers, bonnet scoop with a filter sticking out
            for (int i = 0; i < 4; i++)
                m.Box(new Vector3(0, 0.62f + i * 0.045f, 2.095f), new Vector3(0.78f, 0.018f, 0.02f), Steel, 0.004f);
            m.Box(new Vector3(0, 0.44f, 2.08f), new Vector3(1.8f, 0.13f, 0.1f), Bright, 0.035f);
            m.Box(new Vector3(0, 0.46f, -2.08f), new Vector3(1.8f, 0.13f, 0.1f), Bright, 0.035f);
            m.Box(new Vector3(0, 0.47f, -2.12f), new Vector3(0.4f, 0.12f, 0.02f), Bone, 0.004f);
            m.Box(new Vector3(0, 0.98f, 1.2f), new Vector3(0.5f, 0.1f, 0.6f), Black, 0.03f);
            m.Turn(new Vector3(0, 1.02f, 1.2f), new[] { (0.17f, 0f, Steel), (0.17f, 0.06f, Bright), (0.15f, 0.085f, Bright), (0f, 0.09f, Bright) }, 16);
        }
    }
}
