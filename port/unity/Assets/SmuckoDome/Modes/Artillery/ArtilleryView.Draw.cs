using System;
using System.Collections.Generic;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Artillery
{
    /// <summary>
    /// games/artillery/view.gd, what a screen draws and sends (cards P4-ART-11..14), with primitives:
    /// units (a capsule in the squad colour, a helmet, name + HP drawn with IMGUI over them; the grave or the splash on
    /// death, the -N popups), mines and drums with their blinking lamps, shots in flight (interpolated to the 30 Hz
    /// state; rocket trails), booms, the sea, windsocks, the active unit's arrow, gun, power dots, reticle and the
    /// airstrike column, the detonator timer (IMGUI text), the side-on camera (_camera_tick: follow the newest shot,
    /// hold on a blast, frame the active unit with its nearest enemies; wheel zoom) through CameraRig.Override, your turn's
    /// input (_send_input: walk, jump, hold {grab} to charge, aim with the mouse on the z = 0 plane, {slap} opens the
    /// weapons case, 1-5 set the fuse) and the weapons case (an IMGUI panel: weapon buttons with ammo, the fuse row).
    /// Godot -> Unity: the game plane is z = 0 in both, so x / y carry over and Godot z becomes -z.
    /// TODO-L2: character models and animations, Label3D text in the world, sounds, Fx particles, far hills, tide
    /// gauges, the noise texture, gamepad aiming.
    /// </summary>
    public sealed partial class ArtilleryView
    {
        const float Fov = 30f, DistMin = 16f, DistMax = 120f, HoldImpact = 1f, FrameRange = 40f;

        sealed class UnitView
        {
            public GameObject N = null!;
            public Renderer Body = null!;
            public string Name = "";
            public Color Col;
            public int Hp = -1, Fl = 1;
            public bool Dead;
        }

        sealed class ShotView
        {
            public GameObject? N;
            public Vector3 To;
            public string Kind = "";
            public double Seen, Trail;
        }

        sealed class PropView
        {
            public GameObject N = null!;
            public GameObject? Light;
            public bool Armed;
            public float LampK;
            public Vector3 LampSize;
        }

        readonly Dictionary<int, UnitView> _uv = new Dictionary<int, UnitView>();
        readonly Dictionary<int, ShotView> _shots = new Dictionary<int, ShotView>();
        readonly Dictionary<int, PropView> _props = new Dictionary<int, PropView>();
        readonly List<(Vector3 P, int N, float Until)> _popups = new List<(Vector3, int, float)>();
        readonly List<(GameObject G, float Until)> _fx = new List<(GameObject, float)>();
        readonly List<GameObject> _socks = new List<GameObject>();
        GameObject? _sea, _arrow, _gun, _gunTube, _reticle, _strike;
        readonly List<GameObject> _dots = new List<GameObject>();
        bool _scenery;
        double _t;
        Vector3 _focus = new Vector3(60, 20, 0);
        float _dist = 55f;
        bool _userZoom;
        float _holdT;
        Vector3 _holdP;
        // input
        bool _myTurn, _prevSlap, _panel;
        int _prevKeys;
        float _blockFire, _sendAcc;
        /// <summary>Tests: (dir, buttons, aim point or null = keep) instead of the devices.</summary>
        public Func<(int Dir, int B, Vec2? Ap)>? InputOverride;
        /// <summary>Tests: pick (weapon, fuse) once.</summary>
        public (int W, int Fz)? PickOverride;
        public int Sent;
        /// <summary>Tests: what was drawn (chunks with a mesh, units, windsocks).</summary>
        public (int Chunks, int Units, int Socks, int Props) Drawn => (_chunks.Count, _uv.Count, _socks.Count, _props.Count);
        static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();

        static Material MatOf(Color c)
        {
            if (!Mats.TryGetValue(c, out var m))
            {
                m = SmuckoDome.Game.World.Mats.Lit(c);
                Mats[c] = m;
            }
            return m;
        }

        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        GameObject Prim(PrimitiveType t, Transform parent, Vector3 local, Vector3 scale, Color c)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(t);
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = MatOf(c);
            return g;
        }

        // ------------------------------------------------------------------ hooks from the data half

        void DrawReset()
        {
            foreach (var v in _uv.Values) Destroy(v.N);
            _uv.Clear();
            foreach (var p in _props.Values) Destroy(p.N);
            _props.Clear();
            foreach (var s in _shots.Values) if (s.N != null) Destroy(s.N);
            _shots.Clear();
        }

        void DrawRoster()
        {
            if (!Visual)
                return;
            for (int k = 0; k < Roster.Count; k++)
                foreach (var (id, nm) in Roster[k].Units)
                    if (!_uv.ContainsKey(id))
                        MakeUnit(id, nm, k);
        }

        void MakeUnit(int uid, string uname, int k)
        {
            var col = C(Roster[k].Color);
            var root = new GameObject("unit" + uid);
            root.transform.SetParent(transform, false);
            var body = Prim(PrimitiveType.Capsule, root.transform, new Vector3(0, 0.65f, 0), new Vector3(0.55f, 0.65f, 0.55f), new Color(0.85f, 0.78f, 0.65f));
            Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 1.22f, 0), new Vector3(0.42f, 0.26f, 0.42f), col);   // the helmet
            var p = UPos.TryGetValue(uid, out var up) ? up : Vec2.Zero;
            root.transform.localPosition = new Vector3(p.X, p.Y, 0);
            _uv[uid] = new UnitView { N = root, Body = body.GetComponent<Renderer>(), Name = uname, Col = col };
        }

        void DrawState(ArtStatePacket s)
        {
            if (!Visual)
                return;
            var a = s.Units;
            for (int i = 0; i + 4 < a.Length; i += 5)
            {
                int uid = (int)a[i];
                if (!_uv.TryGetValue(uid, out var v))
                    continue;
                int hp = (int)a[i + 3], fl = (int)a[i + 4];
                if (v.Hp != hp)
                {
                    if (v.Hp >= 0 && hp < v.Hp && (fl & 1) != 0)
                        _popups.Add((v.N.transform.localPosition + new Vector3(0, 2.4f, 0), v.Hp - hp, Time.time + 1.4f));
                    v.Hp = hp;
                }
                v.Fl = fl;
            }
            var pr = s.Props;
            for (int k = 0; k + 4 < pr.Length; k += 5)
            {
                int id = (int)pr[k];
                if (!_props.TryGetValue(id, out var d))
                    _props[id] = d = MakeProp((int)pr[k + 1]);
                d.N.transform.localPosition = new Vector3(pr[k + 2], pr[k + 3], 0);
                d.Armed = (int)pr[k + 4] == 1;
            }
            var sp = s.Shots;
            for (int k = 0; k + 2 < sp.Length; k += 3)
                if (_shots.TryGetValue((int)sp[k], out var sv))
                {
                    sv.To = new Vector3(sp[k + 1], sp[k + 2], -0.3f);
                    sv.Seen = _t;
                }
        }

        PropView MakeProp(int kind)
        {
            var root = new GameObject("prop");
            root.transform.SetParent(transform, false);
            GameObject? light = null;
            if (kind == 0)   // a mine: a dark disc with a red lamp
            {
                Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.06f, 0), new Vector3(0.62f, 0.07f, 0.62f), new Color(0.2f, 0.22f, 0.18f));
                light = Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 0.16f, -0.12f), Vector3.one * 0.12f, new Color(1, 0.1f, 0.05f));
            }
            else   // a fuel drum
            {
                Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.47f, 0), new Vector3(0.66f, 0.475f, 0.66f), new Color(0.75f, 0.15f, 0.1f));
                foreach (var y in new[] { 0.2f, 0.75f })
                    Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, y, 0), new Vector3(0.69f, 0.03f, 0.69f), new Color(0.3f, 0.3f, 0.3f));
            }
            return new PropView { N = root, Light = light };
        }

        void DrawEv(object?[] ev)
        {
            if (!Visual)
                return;
            switch (GdVar.Str(ev[0]))
            {
                case "c":
                {
                    var p = new Vector3((float)(F(ev[2]) / 16.0), (float)(F(ev[3]) / 16.0), -0.3f);
                    _holdP = p;
                    _holdT = HoldImpact;
                    DropShot(I(ev[5]));
                    Boom(p, (float)(F(ev[4]) / 16.0));
                    break;
                }
                case "q":
                    if (_props.TryGetValue(I(ev[1]), out var pv))
                    {
                        Destroy(pv.N);
                        _props.Remove(I(ev[1]));
                    }
                    break;
                case "l":
                    Launch(ev);
                    break;
                case "s":
                    DropShot(I(ev[1]));
                    break;
                case "g":
                    Tracer(new Vector3((float)F(ev[2]), (float)F(ev[3]), -0.3f), new Vector3((float)F(ev[4]), (float)F(ev[5]), -0.3f));
                    break;
                case "d":
                    OnDeath(I(ev[1]), I(ev[2]) == 1);
                    break;
            }
        }

        void OnDeath(int uid, bool drowned)
        {
            if (!_uv.TryGetValue(uid, out var v) || v.Dead)
                return;
            v.Dead = true;
            if (drowned)
            {
                v.N.SetActive(false);
                return;
            }
            for (int i = v.N.transform.childCount - 1; i >= 0; i--)
                Destroy(v.N.transform.GetChild(i).gameObject);
            Prim(PrimitiveType.Cube, v.N.transform, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.7f, 0.2f), new Color(0.55f, 0.55f, 0.58f));   // a grave
        }

        void Launch(object?[] ev)
        {
            int sid = I(ev[1]);
            var w = Weapons.GetW(I(ev[2]));
            var p = new Vector3((float)F(ev[3]), (float)F(ev[4]), -0.3f);
            var node = new GameObject("shot" + sid);
            node.transform.SetParent(transform, false);
            node.transform.localPosition = p;
            if (w.Kind == "thrown")
                Prim(PrimitiveType.Sphere, node.transform, Vector3.zero, Vector3.one * 0.32f, C(w.Color));
            else
            {
                var cap = Prim(PrimitiveType.Capsule, node.transform, Vector3.zero, new Vector3(0.2f, 0.3f, 0.2f), C(w.Color));
                cap.transform.localRotation = Quaternion.Euler(0, 0, -90);
            }
            _shots[sid] = new ShotView { N = node, To = p, Kind = w.Kind, Seen = _t };
        }

        void DropShot(int sid)
        {
            if (_shots.TryGetValue(sid, out var d))
            {
                if (d.N != null) Destroy(d.N);
                _shots.Remove(sid);
            }
        }

        void Boom(Vector3 p, float r)
        {
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
                SmuckoDome.Game.World.CalmFx.Blob(transform, p, r, new Color(0.9f, 0.5f, 0.15f), 0.55f, 1.8f);
            else
                _fx.Add((Prim(PrimitiveType.Sphere, transform, p, Vector3.one * r * 2f, new Color(1f, 0.6f, 0.15f)), Time.time + 0.35f));
        }

        void Puff(Vector3 p, float r)
        {
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
                SmuckoDome.Game.World.CalmFx.Blob(transform, p, r, new Color(0.7f, 0.7f, 0.7f), 0.3f, 1.6f);
            else
                _fx.Add((Prim(PrimitiveType.Sphere, transform, p, Vector3.one * r * 2f, new Color(0.85f, 0.85f, 0.85f)), Time.time + 0.5f));
        }

        void Tracer(Vector3 a, Vector3 b)
        {
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
            {
                SmuckoDome.Game.World.CalmFx.Line(transform, a, b, new Color(0.9f, 0.8f, 0.45f), 0.05f);
                return;
            }
            var g = Prim(PrimitiveType.Cube, transform, (a + b) * 0.5f, new Vector3(Vector3.Distance(a, b), 0.05f, 0.05f), new Color(1f, 0.9f, 0.5f));
            g.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            _fx.Add((g, Time.time + 0.15f));
        }

        // ------------------------------------------------------------------ scenery (view.gd:684-848)

        void BuildScenery()
        {
            if (_scenery || Terrain == null)
                return;
            _scenery = true;
            float wm = (float)Terrain.WidthM();
            _sea = Prim(PrimitiveType.Cube, transform, new Vector3(wm * 0.5f, (float)Sea - 15.5f, 60f), new Vector3(wm + 600f, 31f, 260f), new Color(0.1f, 0.28f, 0.4f));
            for (float x = 18f; x < wm - 10f; x += 35f)
            {
                float y = TopAt(x);
                if (y <= SmuckoDome.Core.Artillery.Terrain.Sea0 + 1.0)
                    continue;
                var root = new GameObject("sock");
                root.transform.SetParent(transform, false);
                root.transform.localPosition = new Vector3(x, y - 1f, 6f);
                Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 2f, 0), new Vector3(0.14f, 2f, 0.14f), new Color(0.8f, 0.8f, 0.8f));
                var sock = Prim(PrimitiveType.Cube, root.transform, new Vector3(0.6f, 3.8f, 0), new Vector3(1.2f, 0.35f, 0.35f), new Color(1f, 0.45f, 0.1f));
                sock.name = "Sock";
                _socks.Add(root);
            }
        }

        float TopAt(float x)
        {
            float y = (float)Terrain!.HeightMeters() - 0.5f;
            while (y > 0f && !Terrain.IsSolid(x, y))
                y -= 0.25f;
            return y;
        }

        // ------------------------------------------------------------------ per frame

        void VisualTick(float dt)
        {
            _t += dt;
            BuildScenery();
            foreach (var kv in _uv)
            {
                var v = kv.Value;
                if (v.Dead)
                    continue;
                var tr = v.N.transform;
                var target = UPos.TryGetValue(kv.Key, out var up) ? new Vector3(up.X, up.Y, 0) : tr.localPosition;
                tr.localPosition = Vector3.Distance(tr.localPosition, target) > 6f ? target : Vector3.Lerp(tr.localPosition, target, 1f - Mathf.Exp(-18f * dt));
                bool active = St != null && St.Au == kv.Key;
                v.Body.sharedMaterial = MatOf(active ? Color.Lerp(v.Col, Color.white, 0.55f) : new Color(0.85f, 0.78f, 0.65f));
            }
            foreach (var d in _props.Values)
                if (d.Light != null)
                {
                    // (it blinks, fast when it's about to go off. Reduce flashing: lit all the time, and the lamp grows to twice its size and stays so)
                    bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
                    d.Light.SetActive(calm || _t % (d.Armed ? 0.25 : 1.2) < (d.Armed ? 0.12 : 0.15));
                    d.LampK = Mathf.MoveTowards(d.LampK, calm && d.Armed ? 1f : 0f, dt / 0.6f);
                    if (d.LampSize == Vector3.zero)
                        d.LampSize = d.Light.transform.localScale;
                    d.Light.transform.localScale = d.LampSize * (1f + 1.2f * d.LampK);
                }
            foreach (int sid in new List<int>(_shots.Keys))
            {
                var d = _shots[sid];
                if (_t - d.Seen > 1.5)
                {
                    DropShot(sid);
                    continue;
                }
                if (d.N == null)
                    continue;
                var was = d.N.transform.localPosition;
                d.N.transform.localPosition = Vector3.Distance(was, d.To) > 12f ? d.To : Vector3.Lerp(was, d.To, 1f - Mathf.Exp(-25f * dt));
                var vel = d.N.transform.localPosition - was;
                if (d.Kind == "thrown")
                    d.N.transform.localRotation = Quaternion.Euler(0, 0, (float)(_t * 9.0 * Mathf.Rad2Deg));
                else if (vel.sqrMagnitude > 1e-6f)
                    d.N.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg);
                d.Trail += dt;
                if (d.Trail > 0.05 && d.Kind != "thrown")
                {
                    d.Trail = 0.0;
                    Puff(d.N.transform.localPosition, 0.25f);
                }
            }
            for (int i = _fx.Count - 1; i >= 0; i--)
                if (Time.time > _fx[i].Until)
                {
                    Destroy(_fx[i].G);
                    _fx.RemoveAt(i);
                }
            if (_sea != null)
                _sea.transform.localPosition = new Vector3(_sea.transform.localPosition.x, (float)Sea - 15.5f, 60f);
            foreach (var s in _socks)
            {
                var sock = s.transform.Find("Sock");
                float k = Mathf.Clamp((float)Wind / 9f, -1f, 1f);
                sock.localPosition = new Vector3(0.6f * Mathf.Sign(k == 0 ? 1 : k), 3.8f - (1f - Mathf.Abs(k)) * 0.5f, 0);
                sock.localScale = new Vector3(0.3f + 0.9f * Mathf.Abs(k), 0.35f, 0.35f);
            }
            ActiveTick();
            CameraTick(dt);
        }

        /// <summary>view.gd:849-998 the active unit's arrow, gun, power dots, reticle and the airstrike column.</summary>
        void ActiveTick()
        {
            if (_arrow == null)
            {
                _arrow = Prim(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f), Color.white);
                _gun = new GameObject("gun");
                _gun.transform.SetParent(transform, false);
                _gunTube = Prim(PrimitiveType.Cube, _gun.transform, new Vector3(0.25f, 0, 0), new Vector3(0.8f, 0.13f, 0.13f), Color.gray);
                for (int k = 0; k < 9; k++)
                    _dots.Add(Prim(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * (0.12f + k * 0.024f), Color.Lerp(new Color(1, 0.9f, 0.2f), new Color(1, 0.15f, 0.1f), k / 8f)));
                _reticle = Prim(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(0.5f, 0.02f, 0.5f), Color.white);
                _reticle.transform.localRotation = Quaternion.Euler(90, 0, 0);
                _strike = Prim(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(1.2f, 30f, 1.2f), new Color(1f, 0.2f, 0.1f));
            }
            int au = St?.Au ?? -1;
            bool show = au >= 0 && _uv.TryGetValue(au, out var av) && !av.Dead;
            _arrow.SetActive(show);
            _gun!.SetActive(show && St!.Ph == "aim");
            _reticle!.SetActive(false);
            _strike!.SetActive(false);
            foreach (var d in _dots) d.SetActive(false);
            if (!show)
                return;
            var v = _uv[au];
            var pos = v.N.transform.localPosition;
            float face = (v.Fl & 4) != 0 ? 1f : -1f;
            _arrow.GetComponent<Renderer>().sharedMaterial = MatOf(v.Col);
            _arrow.transform.localPosition = pos + new Vector3(0, 2.75f + Mathf.Sin((float)_t * (SmuckoDome.Game.Feel.Flashing.Reduced ? 1.5f : 4f)) * 0.12f, -0.3f);
            _arrow.transform.localRotation = Quaternion.Euler(45, (float)_t * 120f, 45);
            var w = Weapons.GetW(St!.Wp);
            var a = St.Aim.LengthSquared() > 1e-6f ? St.Aim : new Vec2(face, 0);
            var mz = pos + new Vector3(0, 0.85f, -0.35f);
            _gun.transform.localPosition = mz;
            _gun.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(a.Y, a.X) * Mathf.Rad2Deg);
            _gunTube!.GetComponent<Renderer>().sharedMaterial = MatOf(C(w.Color));
            if (St.Ph != "aim" || (St.Fd && St.Sh <= 0))
                return;
            switch (w.Kind)
            {
                case "launched":
                case "thrown":
                case "hitscan":
                    _reticle.SetActive(true);
                    _reticle.transform.localPosition = mz + new Vector3(a.X, a.Y, 0) * 3.2f;
                    if (St.Pw >= 0.0)
                    {
                        int nshow = (int)Math.Ceiling(St.Pw * _dots.Count);
                        for (int k = 0; k < _dots.Count; k++)
                        {
                            _dots[k].SetActive(k < nshow);
                            _dots[k].transform.localPosition = mz + new Vector3(a.X, a.Y, 0) * (0.8f + k * 0.32f);
                        }
                    }
                    break;
                case "strike":
                    _strike.SetActive(true);
                    _strike.transform.localPosition = new Vector3(St.Ap.X, 30f, 0f);
                    break;
            }
        }

        // ------------------------------------------------------------------ the camera (view.gd:1001-1078)

        CameraRigView? Rig => Mode.Game is GameSession gs && gs.RigImpl != null ? new CameraRigView(gs.RigImpl) : null;

        readonly struct CameraRigView
        {
            public readonly SmuckoDome.Game.Camera.CameraRig R;
            public CameraRigView(SmuckoDome.Game.Camera.CameraRig r) { R = r; }
        }

        void CameraTick(float dt)
        {
            var rig = Rig;
            if (rig == null || Terrain == null)
                return;
            if (Mouse.current != null && Application.isFocused)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel > 0f) { _dist = Mathf.Clamp(_dist * 0.9f, DistMin, DistMax); _userZoom = true; }
                else if (wheel < 0f) { _dist = Mathf.Clamp(_dist * 1.1f, DistMin, DistMax); _userZoom = true; }
            }
            _holdT -= dt;
            var want = _focus;
            float wantD = _dist;
            ShotView? newest = null;
            foreach (var d in _shots.Values) newest = d;
            if (newest != null && newest.N != null)
            {
                want = newest.N.transform.localPosition;
                wantD = Mathf.Max(_dist, 36f);
            }
            else if (newest != null)
                want = newest.To;
            else if (_holdT > 0f)
                want = _holdP;
            else
            {
                int au = St?.Au ?? -1;
                if (au >= 0 && _uv.TryGetValue(au, out var me))
                {
                    var mp = me.N.transform.localPosition;
                    Vector3 lo = mp, hi = mp;
                    int sq = SqOf.TryGetValue(au, out var s0) ? s0 : -1;
                    var near = new List<Vector3>();
                    foreach (var kv in _uv)
                    {
                        if (kv.Value.Dead || (SqOf.TryGetValue(kv.Key, out var s1) ? s1 : -1) == sq)
                            continue;
                        var p = kv.Value.N.transform.localPosition;
                        if (Mathf.Abs(p.x - mp.x) < FrameRange)
                            near.Add(p);
                    }
                    near.Sort((x, y) => Mathf.Abs(x.x - mp.x).CompareTo(Mathf.Abs(y.x - mp.x)));
                    for (int i = 0; i < Math.Min(2, near.Count); i++)
                    {
                        lo = new Vector3(Mathf.Min(lo.x, near[i].x), Mathf.Min(lo.y, near[i].y), 0);
                        hi = new Vector3(Mathf.Max(hi.x, near[i].x), Mathf.Max(hi.y, near[i].y), 0);
                    }
                    want = (lo + hi) * 0.5f + new Vector3(0, 1.5f, 0);
                    float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.78f;
                    float halfW = (hi.x - lo.x) * 0.5f + 6f, halfH = (hi.y - lo.y) * 0.5f + 5f;
                    float tv = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                    wantD = Mathf.Clamp(Mathf.Max(halfW / (tv * Mathf.Max(aspect, 0.5f)), halfH / tv), 26f, 62f);
                }
            }
            if (!_userZoom)
                _dist = Mathf.Lerp(_dist, wantD, 1f - Mathf.Exp(-2f * dt));
            want.x = Mathf.Clamp(want.x, 8f, (float)Terrain.WidthM() - 8f);
            want.y = Mathf.Clamp(want.y, (float)Sea + 5f, (float)Terrain.HeightMeters());
            _focus = Vector3.Lerp(_focus, want, 1f - Mathf.Exp(-3.5f * dt));
            var pos = _focus + new Vector3(0, _dist * 0.14f, -_dist);   // (Godot +z toward the viewer = Unity -z)
            var look = _focus + new Vector3(0, 0.5f, 0);
            rig.Value.R.Override = (pos, Quaternion.LookRotation(look - pos, Vector3.up), Fov, 900f);
        }

        void ReleaseCamera()
        {
            if (Mode != null && Mode.Game is GameSession gs && gs.RigImpl != null)
                gs.RigImpl.Override = null;
        }

        // ------------------------------------------------------------------ your turn: input and the weapons case (view.gd:1081-1203)

        void SendInput(float dt)
        {
            int me = Mode.Game.Net.MyId;
            _myTurn = me != 0 && St != null && St.Pid == me && (St.Ph == "aim" || St.Ph == "retreat") && St.Au >= 0;
            _blockFire = Mathf.Max(0f, _blockFire - dt);
            if (!_myTurn)
            {
                _panel = false;
                return;
            }
            _sendAcc += dt;
            if (_sendAcc < 1f / 60f)
                return;
            _sendAcc = 0f;
            int dir = 0, b = 0;
            var ap = St!.Ap;
            if (PickOverride is { } po)
            {
                PickOverride = null;
                Mode.SendPick(po.W, po.Fz);
            }
            if (InputOverride != null)
            {
                var (d0, b0, a0) = InputOverride();
                dir = d0;
                b = b0;
                if (a0 is Vec2 aa) ap = aa;
            }
            else if (Visual && Application.isFocused)
            {
                var gs = Mode.Game as GameSession;
                var ctl = gs?.Sampler?.Controls;
                if (ctl != null)
                {
                    var mv = ctl.Move.ReadValue<Vector2>();
                    dir = Mathf.RoundToInt(Mathf.Clamp(mv.x, -1f, 1f));
                    if (ctl.Jump.IsPressed()) b |= 1;
                    if (ctl.Grab.IsPressed() && _blockFire <= 0f && !_panel) b |= 2;
                    bool slap = ctl.Slap.IsPressed();
                    if (slap && !_prevSlap)
                    {
                        _panel = !_panel;
                        _blockFire = 0.25f;
                    }
                    _prevSlap = slap;
                }
                var cam = gs?.RigImpl?.Cam;
                if (cam != null && Mouse.current != null)
                {
                    var ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                    if (Mathf.Abs(ray.direction.z) > 0.001f)
                    {
                        float tt = -ray.origin.z / ray.direction.z;
                        var hit = ray.origin + ray.direction * tt;
                        ap = new Vec2(hit.x, hit.y);
                    }
                }
                var kb = Keyboard.current;
                if (kb != null)
                {
                    int keys = 0;
                    var dk = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key };
                    for (int k = 0; k < 5; k++)
                        if (dk[k].isPressed) keys |= 1 << k;
                    int kp = keys & ~_prevKeys;
                    _prevKeys = keys;
                    for (int k = 0; k < 5; k++)
                        if ((kp & (1 << k)) != 0)
                            Mode.SendPick(St.Wp, k + 1);
                }
            }
            Mode.SendCtl(dir, b, ap);
            Sent += 1;
        }

        GUIStyle? _lbl, _big;

        /// <summary>The top-left line: wind, sea level, the round (rot is rotations completed, game.gd:108: the round being
        /// played is rot + 1; Godot's sea gauges climb one notch a rotation up to the sudden-death mark, view.gd:827-839).</summary>
        public string WindLine() => St == null ? "" : GdFormat.F("WIND %+.1f   SEA %.1f m   %s", St.Wind, St.Sea,
            St.Sd ? "SUDDEN DEATH" : GdFormat.F("ROUND %d / %d", (long)(St.Rot + 1), (long)Math.Max(St.Sdr, St.Rot + 1)));

        void OnGUI()
        {
            if (!Visual || Mode == null)
                return;
            var gs = Mode.Game as GameSession;
            var cam = gs?.RigImpl?.Cam;
            _lbl ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _big ??= new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            if (cam != null)
            {
                foreach (var v in _uv.Values)
                {
                    if (!v.N.activeSelf)
                        continue;
                    var sp = cam.WorldToScreenPoint(v.N.transform.position + new Vector3(0, v.Dead ? 1.1f : 2.0f, 0));
                    if (sp.z <= 0f)
                        continue;
                    _lbl.normal.textColor = Color.Lerp(v.Col, Color.white, 0.3f);
                    GUI.Label(new Rect(sp.x - 80, Screen.height - sp.y - 22, 160, 44), v.Dead ? v.Name : v.Name + "\n" + Math.Max(v.Hp, 0), _lbl);
                }
                for (int i = _popups.Count - 1; i >= 0; i--)
                {
                    var (p, n, until) = _popups[i];
                    if (Time.time > until)
                    {
                        _popups.RemoveAt(i);
                        continue;
                    }
                    var sp = cam.WorldToScreenPoint(transform.TransformPoint(p + new Vector3(0, (1.4f - (until - Time.time)) * 1.1f, 0)));
                    _big.normal.textColor = new Color(1f, 0.35f, 0.25f);
                    GUI.Label(new Rect(sp.x - 60, Screen.height - sp.y - 20, 120, 40), "-" + n, _big);
                }
                int au = St?.Au ?? -1;
                if (au >= 0 && _uv.TryGetValue(au, out var av) && !av.Dead)
                {
                    // the detonator timer
                    int secs = (int)Math.Ceiling(St!.Tl);
                    var sp = cam.WorldToScreenPoint(av.N.transform.position + new Vector3(0, 0.75f, 0));
                    _big.normal.textColor = St.Ph == "retreat" ? new Color(1f, 0.7f, 0.1f) : new Color(1f, 0.18f, 0.12f);
                    if (sp.z > 0f)
                        GUI.Label(new Rect(sp.x - 110, Screen.height - sp.y - 20, 60, 40), GdFormat.F("%02d", (long)Math.Clamp(secs, 0, 99)), _big);
                }
            }
            // (the WIND / SEA / ROUND line: a rimmed HUD label, WindLine + ArtilleryMode.HudPanels, section 7 item #2)
            if (!_panel || St == null)
                return;
            // the weapons case
            int nW = Weapons.List.Count;
            float bw = 132, bh = 66, gap = 8;
            float total = nW * bw + (nW - 1) * gap + 20;
            var box = new Rect((Screen.width - total) / 2f, Screen.height - 90 - bh - 70, total, bh + 70);
            GUI.Box(box, "");
            for (int i = 0; i < nW; i++)
            {
                var w = Weapons.GetW(i);
                int ammo = i < St.Lk.Count ? St.Lk[i] : -1;
                GUI.enabled = ammo != 0;
                GUI.color = i == St.Wp ? new Color(1f, 0.85f, 0.3f) : Color.white;
                if (GUI.Button(new Rect(box.x + 10 + i * (bw + gap), box.y + 10, bw, bh), w.Name + "\n" + (ammo < 0 ? "∞" : "x" + ammo)))
                {
                    Mode.SendPick(i, St.Fz);
                    _panel = false;
                    _blockFire = 0.3f;
                }
            }
            GUI.enabled = true;
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + total / 2 - 180, box.y + bh + 24, 60, 36), "FUSE", _lbl);
            for (int k = 0; k < 5; k++)
            {
                GUI.color = k + 1 == St.Fz ? new Color(1f, 0.85f, 0.3f) : Color.white;
                if (GUI.Button(new Rect(box.x + total / 2 - 110 + k * 50, box.y + bh + 24, 44, 36), (k + 1).ToString()))
                {
                    Mode.SendPick(St.Wp, k + 1);
                    _blockFire = 0.3f;
                }
            }
            GUI.color = Color.white;
        }
    }
}
