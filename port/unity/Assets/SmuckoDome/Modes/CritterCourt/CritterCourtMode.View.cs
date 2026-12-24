using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using CR = SmuckoDome.Core.Modes.CritterCourt.CourtRules;
using Vec3 = System.Numerics.Vector3;
using WorldText = SmuckoDome.Game.World.WorldText;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>A transient visual: drifts with a velocity, grows, and frees itself after its life (Godot create_tween /
    /// create_timer.queue_free). Step(dt) runs from the mode's client tick (so the host's labs see it per tick).</summary>
    public sealed class CcTimed : MonoBehaviour
    {
        public float Life = 1f, T;
        public Vec3 Vel;
        public Vector3 Grow0 = Vector3.one, Grow1 = Vector3.one;
        public bool Grow;

        public bool Step(float dt)
        {
            T += dt;
            if (Vel != Vec3.Zero)
                transform.position += Vel.ToUnity() * dt;
            if (Grow)
                transform.localScale = Vector3.Lerp(Grow0, Grow1, Mathf.Clamp01(T / Life));
            if (T < Life)
                return true;
            Destroy(gameObject);
            return false;
        }
    }

    /// <summary>
    /// cc_ui.gd (card P4-CC-18): the widgets fed from your unpacked state: MAG rocket pips (gold ones first, the first one
    /// dimmed while reloading), the refill bar, a red tint that fades when you run dry, the last-life cone, and the YOU'RE A
    /// &lt;ANIMAL&gt; banner for BANNER_T when you turn (IMGUI placeholder for the Control's _draw).
    /// </summary>
    public sealed class CcUi
    {
        public const double BannerT = 2.4;
        public int Mag = 4, Loaded, Golds, LastForm = -1;
        public bool Human = true, Reloading, Cone;
        public double Refill, RefillTarget, BannerLeft, DryT, T;
        public string Banner = "";

        /// <summary>cc_ui.gd:37-58 feed.</summary>
        public void Feed(CcPack? st, int mag, string animal)
        {
            Mag = mag;
            if (st == null)
            {
                Human = true;
                Loaded = 0;
                return;
            }
            var s = st;
            Human = s.Form == 0;
            if (s.Form != 0 && LastForm == 0 && animal != "")
            {
                Banner = "YOU'RE A " + animal;
                BannerLeft = BannerT;
            }
            LastForm = s.Form;
            int before = Loaded;
            Loaded = s.Tube + s.Spare;
            Golds = s.Gold;
            Reloading = s.Reloading;
            Cone = s.Cone;
            RefillTarget = GdMath.Clamp(s.RefillQ / 15.0, 0.0, 1.0);
            if (Loaded == 0 && before > 0 && Human)
                DryT = 0.9;
            if (Loaded >= Mag)
                RefillTarget = 0.0;
        }

        /// <summary>cc_ui.gd:61-66 _process.</summary>
        public void Tick(double dt)
        {
            T += dt;
            BannerLeft = Math.Max(0.0, BannerLeft - dt);
            DryT = Math.Max(0.0, DryT - dt);
            Refill = RefillTarget < Refill ? RefillTarget : Math.Min(RefillTarget, Refill + dt * 1.2);
        }

        /// <summary>cc_ui.gd:69-104 _draw as IMGUI.</summary>
        public void Draw()
        {
            float w = Screen.width, h = Screen.height;
            var old = GUI.color;
            if (BannerLeft > 0.0)
            {
                float a = Mathf.Clamp01((float)(BannerLeft / 0.4));
                var st = new GUIStyle(GUI.skin.label) { fontSize = 54, alignment = TextAnchor.MiddleCenter };
                GUI.color = new Color(1f, 0.92f, 0.35f, a);
                GUI.Label(new Rect(0, h * 0.3f - 46, w, 70), Banner, st);
            }
            if (Human)
            {
                float pw = 26, ph = 46, gap = 10, tw = Mag * pw + (Mag - 1) * gap, x0 = w * 0.5f - tw * 0.5f, y0 = h - 160;
                // (empty: it turns red once and fades back; it used to blink ten times a second, 2026-12-23)
                GUI.color = Color.Lerp(new Color(0, 0, 0, 0.45f), new Color(0.6f, 0.14f, 0.1f, 0.45f), (float)(DryT / 0.9));
                GUI.DrawTexture(new Rect(x0 - 12, y0 - 10, tw + 24, ph + 30), Texture2D.whiteTexture);
                for (int i = 0; i < Mag; i++)
                {
                    var c = i < Loaded ? (i < Golds ? new Color(1f, 0.82f, 0.2f) : new Color(0.95f, 0.62f, 0.3f)) : new Color(0.18f, 0.16f, 0.15f, 0.75f);
                    if (i == 0 && Reloading && i < Loaded)
                        c *= 0.55f;
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(x0 + i * (pw + gap), y0, pw, ph), Texture2D.whiteTexture);
                }
                if (Loaded < Mag)
                {
                    GUI.color = new Color(0, 0, 0, 0.6f);
                    GUI.DrawTexture(new Rect(x0, y0 + ph + 8, tw, 6), Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 0.9f, 0.5f);
                    GUI.DrawTexture(new Rect(x0, y0 + ph + 8, tw * (float)Refill, 6), Texture2D.whiteTexture);
                }
                if (Cone)
                {
                    GUI.color = new Color(1f, 0.55f, 0.15f);
                    GUI.DrawTexture(new Rect(x0 + tw + 20, y0 + 8, 22, 30), Texture2D.whiteTexture);
                }
            }
            GUI.color = old;
        }
    }

    /// <summary>
    /// game.gd client visuals (cards P4-CC-15 rockets / booms / turn spins, CC-16 court: golds, the Pen platform, edge and
    /// warning ring, the Pen arrow, the reticle, the camera turn; CC-17 people: launchers, cones, the protection ring, the
    /// animal looks with their ticket and status, Animals.animate; CC-18 the fx rpcs, the widgets, prompt_for). The host
    /// ticks it with its server tick (Godot's _process at --fixed-fps), a client every rendered frame. Meshes only where
    /// something draws; the state the labs read (ArrowTarget, EdgeOn, Ui, the flying rockets, spins) always.
    /// TODO-L2: confetti / trail emitters (S-FX), sounds (S-AUD), Label3D text is WorldText, the rail posts.
    /// </summary>
    public sealed partial class CritterCourtMode
    {
        sealed class Fly
        {
            public GameObject Node = null!;
            public Vec3 Pos, Vel;
            public double T;
            public GameObject? Ring;
        }

        sealed class Spin
        {
            public int Pid, Kind;
            public double T;
            public GameObject Node = null!;
            public string Text = "?";
        }

        readonly Dictionary<int, Fly> _fly = new Dictionary<int, Fly>();
        readonly List<Spin> _spins = new List<Spin>();
        readonly List<CcTimed> _timed = new List<CcTimed>();
        readonly Dictionary<int, (GameObject Node, Vec3 Vel, double T)> _websCl = new Dictionary<int, (GameObject, Vec3, double)>();
        readonly List<GameObject> _goldNodes = new List<GameObject>();
        readonly Dictionary<int, GameObject> _launchers = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> _cones = new Dictionary<int, GameObject>();
        sealed class LookCur
        {
            public string Key = "";
            public CcLook Look = null!;
            public GameObject Ticket = null!, Status = null!;
            public float Lx, Lz;
            public string StatusText = "";
        }
        readonly Dictionary<int, LookCur> _looks = new Dictionary<int, LookCur>();
        public readonly CcUi Ui = new CcUi();
        /// <summary>game.gd _update_pen_goal: where the Pen arrow floats (null: hidden). The labs read it.</summary>
        public Vec3? ArrowTarget;
        public bool EdgeOn, WarnOn;
        public Vec3? ReticleAt;
        GameObject? _arrow, _edge, _warn, _reticle;
        float _warnShown;
        readonly Dictionary<int, GameObject> _safe = new Dictionary<int, GameObject>();
        static Mesh? _ringMesh;
        static Material? _ringMat, _warnMat;

        /// <summary>Who can't be hit yet: a flat gold ring round their feet, there all the time.</summary>
        static GameObject SafeRing(Transform player)
        {
            if (_ringMesh == null)
            {
                const int N = 32;
                var v = new Vector3[N * 2];
                var n = new Vector3[N * 2];
                var t = new int[N * 6];
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    v[i * 2] = new Vector3(Mathf.Cos(a) * 0.62f, 0, Mathf.Sin(a) * 0.62f);
                    v[i * 2 + 1] = new Vector3(Mathf.Cos(a) * 0.76f, 0, Mathf.Sin(a) * 0.76f);
                    n[i * 2] = n[i * 2 + 1] = Vector3.up;
                    int j = (i + 1) % N;
                    new[] { i * 2, j * 2, i * 2 + 1, i * 2 + 1, j * 2, j * 2 + 1 }.CopyTo(t, i * 6);
                }
                _ringMesh = new Mesh { name = "cc safe ring", vertices = v, normals = n, triangles = t };
            }
            if (_ringMat == null)
                _ringMat = SmuckoDome.Game.World.Mats.Unlit(new Color(1f, 0.84f, 0.4f, 0.8f), "cc safe ring", true);
            var g = new GameObject("cc_safe");
            g.transform.SetParent(player, false);
            g.transform.localPosition = new Vector3(0, (float)(PlayerBody.BodyH * -0.5) + 0.04f, 0);
            g.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = _ringMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        string _yawKey = "";
        double _clockCl;
        public string LastSpin = "";
        public int FlyingNow => _fly.Count;

        static bool Draws => Looks.Draws;

        GameObject Prim(PrimitiveType t, Vec3 pos, Vector3 scale, Rgba c, Transform? parent = null, bool world = true)
        {
            var g = new GameObject("cc_fx");
            g.transform.SetParent(parent ?? transform, false);
            if (world) g.transform.position = pos.ToUnity(); else g.transform.localPosition = pos.ToUnity();
            if (Draws)
                Looks.Part(g.transform, t, Vector3.zero, scale, c);
            return g;
        }

        CcTimed Timed(GameObject g, float life)
        {
            var t = g.AddComponent<CcTimed>();
            t.Life = life;
            _timed.Add(t);
            return t;
        }

        static Rgba TeamCol(int t) => Core.Teams.TeamPlanner.TeamColors[Math.Clamp(t, 0, 1)];
        static Rgba Lighter(Rgba c, float k) => new Rgba(c.R + (1 - c.R) * k, c.G + (1 - c.G) * k, c.B + (1 - c.B) * k, c.A);

        int MyId() => Game.Net.MyId;
        PlayerBody? Me() => PlayerOf(MyId());

        // ------------------------------------------------------------ rpcs (game.gd:2238-2414, 3016-3115)

        partial void ClientRocketVisual(CcRocketMsg r)
        {
            var col = r.Gold ? new Rgba(1.0f, 0.8f, 0.15f) : Lighter(TeamCol(r.Team), 0.25f);
            var node = Prim(PrimitiveType.Sphere, r.Pos, new Vector3(0.41f, 0.41f, 0.62f), col);
            node.name = "rocket" + r.Id;
            var land = Predict(r.Pos, r.Vel);
            GameObject? ring = null;
            if (land is Vec3 l)
                ring = Prim(PrimitiveType.Cylinder, l + new Vec3(0, 0.06f, 0), new Vector3(1.8f, 0.01f, 1.8f), new Rgba(1, 0.15f, 0.1f, 0.85f));
            _fly[r.Id] = new Fly { Node = node, Pos = r.Pos, Vel = r.Vel, Ring = ring };
        }

        /// <summary>game.gd:2284-2300 _predict: fly the arc ahead (1/30 s steps, 140 of them) to where it lands (not a player).</summary>
        public Vec3? Predict(Vec3 pos, Vec3 vel)
        {
            if (!(Game.Physics is SessionPhysics ph))
                return null;
            var p = pos;
            var v = vel;
            const float step = 1f / 30f;
            for (int i = 0; i < 140; i++)
            {
                v += new Vec3(0, -(float)CR.RG * step, 0);
                var nxt = p + v * step;
                if (ph.Ray(p, nxt, 1u) is RayHit h && !(h.Entity is PlayerBody))
                    return h.Position;
                p = nxt;
            }
            return null;
        }

        partial void ClientBoomVisual(CcBoomMsg b)
        {
            DropFly(b.Id);
            if (b.Kind == 0)
                Game.Fx("boom", b.Pos, 0.8);
            else if (b.Kind == 1)
                Game.Fx("poof", b.Pos, 0.6);
            else if (b.Kind == 2)
                Game.Fx("poof", b.Pos, 1.2);
        }

        void DropFly(int id)
        {
            if (!_fly.TryGetValue(id, out var f))
                return;
            _fly.Remove(id);
            if (f.Node != null) Destroy(f.Node);
            if (f.Ring != null) Destroy(f.Ring);
        }

        partial void ClientTurnVisual(CcTurnMsg t)
        {
            if (PlayerOf(t.Pid) is not PlayerBody p)
                return;
            Game.Fx("poof", p.Position, 1.2);
            var g = new GameObject("spin" + t.Pid);
            g.transform.SetParent(transform, false);
            g.transform.position = (p.Position + new Vec3(0, 1.6f, 0)).ToUnity();
            if (Draws)
            {
                var l = WorldText.Make(g.transform, "?", Vector3.zero, 72, new Color(1f, 0.95f, 0.4f), true, WorldText.DefaultPx, 16, null, "text");   // (game.gd:2373-2375)
                l.Overlay = true;
            }
            _spins.Add(new Spin { Pid = t.Pid, Kind = t.Kind, Node = g });
        }

        partial void ClientFxVisual(CcFxMsg f)
        {
            switch (f.Method)
            {
                case "_c_sound":
                    break;   // (the sound bank: TODO-L2)
                case "_c_carrier":
                {
                    var box = Prim(PrimitiveType.Cube, f.A + new Vec3(0, 3.0f, 0), new Vector3(1.0f, 0.8f, 1.2f), new Rgba(0.75f, 0.6f, 0.4f));
                    var t = Timed(box, 1.1f);
                    t.Vel = new Vec3(0, -8.0f, 0);
                    Game.Fx("poof", f.A, 1.0);
                    break;
                }
                case "_c_cloud":
                {
                    var c = Prim(PrimitiveType.Sphere, f.A + new Vec3(0, 0.4f, 0), new Vector3(1.6f, 1.2f, 1.6f), new Rgba(0.55f, 0.85f, 0.25f, 0.3f));
                    Timed(c, Math.Max(0.1f, f.F));
                    break;
                }
                case "_c_web":
                {
                    var w = Prim(PrimitiveType.Sphere, f.A, new Vector3(0.32f, 0.32f, 0.32f), new Rgba(0.95f, 0.95f, 0.98f));
                    _websCl[f.Id] = (w, f.B, 0.0);
                    break;
                }
                case "_c_web_end":
                    if (_websCl.TryGetValue(f.Id, out var we))
                    {
                        _websCl.Remove(f.Id);
                        if (we.Node != null) Destroy(we.Node);
                    }
                    if (f.Flag)
                        Timed(Prim(PrimitiveType.Sphere, f.A, new Vector3(1.2f, 0.8f, 1.2f), new Rgba(1, 1, 1, 0.45f)), 1.0f);
                    break;
                case "_c_wave":
                {
                    var r = Prim(PrimitiveType.Cylinder, f.A + new Vec3(0, 0.1f, 0), new Vector3(1.2f, 0.02f, 1.2f), new Rgba(1, 0.9f, 0.7f, 0.9f));
                    var t = Timed(r, 0.35f);
                    t.Grow = true;
                    t.Grow0 = r.transform.localScale;
                    t.Grow1 = new Vector3(5.0f, 0.3f, 5.0f);
                    Game.Fx("poof", f.A, 1.6);
                    break;
                }
                case "_c_launch":
                    Game.Fx("boom", f.A, 1.0);
                    break;
            }
        }

        // ------------------------------------------------------------ the tick (game.gd:2462-2489 _process)

        public override void ClientFrame(double dt)
        {
            if (!Game.IsServer || HostFrames)
                ClientTick(dt);
        }

        /// <summary>game.gd _process: rockets in flight, spins, webs, golds, people, the Pen, the arrow, the reticle, the camera,
        /// the widgets.</summary>
        public void ClientTick(double dt)
        {
            _clockCl += dt;
            foreach (var id in new List<int>(_fly.Keys))
            {
                var f = _fly[id];
                f.T += dt;
                if (f.T > CR.RLife + 0.5 || f.Node == null)
                {
                    DropFly(id);
                    continue;
                }
                f.Vel += new Vec3(0, -(float)(CR.RG * dt), 0);
                f.Pos += f.Vel * (float)dt;
                f.Node.transform.position = f.Pos.ToUnity();
                if (f.Vel.Length() > 0.1f)
                    f.Node.transform.rotation = Quaternion.LookRotation((-f.Vel).ToUnity());
            }
            TickSpins(dt);
            foreach (var id in new List<int>(_websCl.Keys))
            {
                var w = _websCl[id];
                double t = w.T + dt;
                if (w.Node == null || t > 1.5)
                {
                    if (w.Node != null) Destroy(w.Node);
                    _websCl.Remove(id);
                    continue;
                }
                w.Node.transform.position += w.Vel.ToUnity() * (float)dt;
                _websCl[id] = (w.Node, w.Vel, t);
            }
            _timed.RemoveAll(t => t == null || !t.Step((float)dt));
            UpdateGolds();
            UpdatePeople(dt);
            UpdatePenVisual(dt);
            UpdatePenGoal();
            UpdateReticle();
            AimCamera();
            Ui.Feed(ClOf(MyId()), CR.Mag, ClOf(MyId()) is CcPack me && me.Form != 0 && me.Kind >= 0 ? CcAnimals.StatsOf(me.Kind).Name.ToUpperInvariant() : "");
            Ui.Tick(dt);
        }

        /// <summary>game.gd:2383-2412 _tick_spins: a question mark over a turned player's head, then the animal.</summary>
        void TickSpins(double dt)
        {
            var keep = new List<Spin>();
            foreach (var s in _spins)
            {
                if (s.Node == null)
                    continue;
                s.T += dt;
                if (PlayerOf(s.Pid) is PlayerBody p)
                    s.Node.transform.position = (p.DrawnPosition + new Vec3(0, 1.5f, 0)).ToUnity();
                if (s.T < 0.9)
                {
                    // ("?" stands there until it is decided: eight names raced by here, fourteen a second, 2026-12-23)
                }
                else if (s.T < 2.2)
                {
                    if (s.Text.EndsWith("?", StringComparison.Ordinal))
                    {
                        s.Text = CcAnimals.StatsOf(s.Kind).Name + "!";
                        LastSpin = s.Text;
                    }
                }
                else
                {
                    Destroy(s.Node);
                    continue;
                }
                if (WorldText.Of(s.Node) is WorldText tm)
                    tm.Text = s.Text;
                keep.Add(s);
            }
            _spins.Clear();
            _spins.AddRange(keep);
        }

        /// <summary>game.gd:2492-2515 _update_golds.</summary>
        void UpdateGolds()
        {
            while (_goldNodes.Count < ClGolds.Count)
                _goldNodes.Add(Prim(PrimitiveType.Sphere, Vec3.Zero, new Vector3(0.41f, 0.41f, 0.62f), new Rgba(1.0f, 0.8f, 0.15f)));
            float now = (float)_clockCl;
            for (int i = 0; i < _goldNodes.Count; i++)
            {
                bool on = i < ClGolds.Count;
                _goldNodes[i].SetActive(on);
                if (on)
                {
                    _goldNodes[i].transform.position = (ClGolds[i] + new Vec3(0, 0.15f + 0.1f * Mathf.Sin(now * 4f + i), 0)).ToUnity();
                    _goldNodes[i].transform.rotation = Quaternion.Euler(0, -(now * 2f + i) * Mathf.Rad2Deg, 0);
                }
            }
        }

        static bool HidesBody(CcPack st) => st.Form != 0 && !st.Beat && st.InPen;

        /// <summary>game.gd:2917-2987 _update_people: launchers on humans, cones, the protection ring; animal looks instead of
        /// bodies, with their ticket ("1 UP") and status line.</summary>
        void UpdatePeople(double dt)
        {
            float now = (float)_clockCl;
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid || ClOf(kv.Key) is not CcPack st)
                    continue;
                int pid = kv.Key;
                bool animal = HidesBody(st);
                if (!_launchers.TryGetValue(pid, out var gun) || gun == null)
                {
                    gun = Prim(PrimitiveType.Cylinder, new Vec3(0.3f, 0.25f, -0.2f), new Vector3(0.22f, 0.45f, 0.22f), new Rgba(0.72f, 0.58f, 0.38f), p.transform, false);
                    gun.transform.localRotation = GdSpace.EulerDegToUnity(new Vec3(90, 0, 0));
                    gun.name = "cc_launcher";
                    _launchers[pid] = gun;
                }
                gun.SetActive(st.Form == 0 && p.GrabTarget == null);
                _cones.TryGetValue(pid, out var cone);
                if (st.Cone && st.Form == 0)
                {
                    if (cone == null)
                    {
                        var c = Lighter(TeamCol(TeamOf(pid)), 0.4f);
                        cone = Prim(PrimitiveType.Cylinder, new Vec3(0, 0.72f, 0), new Vector3(0.67f, 0.2f, 0.67f), new Rgba(c.R, c.G, c.B, 0.55f), p.transform, false);
                        cone.name = "cc_cone";
                        _cones[pid] = cone;
                    }
                    cone.SetActive(true);
                }
                else if (cone != null)
                    cone.SetActive(false);
                bool bodyOn = !animal;   // (who can't be hit stands in a ring of light: the body used to blink five times a second, 2026-12-23)
                bool ringOn = st.Protected && !animal;
                _safe.TryGetValue(pid, out var safe);
                if (ringOn && safe == null && Draws)
                    _safe[pid] = safe = SafeRing(p.transform);
                if (safe != null)
                    safe.SetActive(ringOn);
                for (int i = 0; i < p.transform.childCount; i++)
                {
                    var ch = p.transform.GetChild(i);
                    if (SmuckoDome.Game.Entities.Looks.IsBodyLook(ch))
                        ch.gameObject.SetActive(bodyOn);
                }
                string want = animal ? GdFormat.F("%d:%d", (long)st.Kind, (long)TeamOf(pid)) : "";
                _looks.TryGetValue(pid, out var cur);
                if ((cur?.Key ?? "") != want)
                {
                    if (cur != null)
                    {
                        if (cur.Look.Root != null) Destroy(cur.Look.Root.gameObject);
                        if (cur.Ticket != null) Destroy(cur.Ticket);
                        if (cur.Status != null) Destroy(cur.Status);
                    }
                    _looks.Remove(pid);
                    cur = null;
                    if (want != "")
                    {
                        var look = CcAnimalLooks.Build(p.transform, st.Kind, TeamCol(TeamOf(pid)));
                        var ticket = Prim(PrimitiveType.Cube, new Vec3(0, (float)CcAnimalLooks.Top[Math.Clamp(st.Kind, 0, 8)] + 0.35f, 0.1f),
                            new Vector3(0.36f, 0.2f, 0.03f), new Rgba(1.0f, 0.85f, 0.2f), p.transform, false);
                        ticket.name = "cc_ticket";
                        if (Draws)
                            WorldText.Make(ticket.transform, "1 UP", Vector3.zero, 30, new Color(0.3f, 0.15f, 0.0f), true, 0.004, 0, null, "1up");   // (game.gd:3000-3002)
                        var status = new GameObject("cc_status");
                        status.transform.SetParent(p.transform, false);
                        status.transform.localPosition = new Vector3(0, 1.05f, 0);
                        if (Draws)
                        {
                            WorldText.Make(status.transform, "", Vector3.zero, 34, new Color(0.75f, 1f, 0.5f), true, 0.005, 10, null, "text");   // (game.gd:3006-3011)
                        }
                        cur = new LookCur { Key = want, Look = look, Ticket = ticket, Status = status, Lx = p.DrawnPosition.X, Lz = p.DrawnPosition.Z };
                        _looks[pid] = cur;
                    }
                }
                if (cur == null)
                    continue;
                var drawn = p.DrawnPosition;   // (where it's drawn: the body's own place stands still between two ticks)
                double spd = Math.Sqrt((drawn.X - cur.Lx) * (drawn.X - cur.Lx) + (drawn.Z - cur.Lz) * (drawn.Z - cur.Lz)) / Math.Max(dt, 0.001);
                cur.Lx = drawn.X;
                cur.Lz = drawn.Z;
                CcAnimalLooks.Animate(cur.Look, now + pid, spd);
                int act = st.Act;
                cur.Look.Root.localScale = (act & 1) != 0 ? new Vector3(1.15f, 0.8f, 1.15f) : (act & 2) != 0 ? new Vector3(1, 0.88f, 1.1f) : Vector3.one;   // (2, winding up: crouched and still)
                foreach (var (sh, _, _) in cur.Look.Tags["shell"])
                    if (sh != null) sh.localScale = Vector3.one * ((act & 1) != 0 ? 1.35f : 1.0f);
                cur.Ticket.SetActive(st.Ticket);
                cur.StatusText = (act & 8) != 0 ? "@ DIZZY @" : (act & 16) != 0 ? "WEBBED" : (act & 1) != 0 ? "SHELL" : (act & 32) != 0 ? "DENIED" : st.Mud ? "IN THE MUD" : "";
                if (WorldText.Of(cur.Status) is WorldText stm)
                    stm.Text = cur.StatusText;
            }
        }

        /// <summary>The host's Pen is as wide as the game says: people stand on it, so at the ticks.</summary>
        void HostPen()
        {
            if (Game.IsServer && Math.Abs(CR.PenR(S) - PenR) > 1e-6)
                SetPenRadius(CR.PenR(S));
        }

        /// <summary>game.gd:2594-2646 _update_pen_visual: the warning (it comes up once, stays while the Pen is about to shrink and fades) and the
        /// edge; the platform itself follows the state (OnState / SetPenRadius).</summary>
        void UpdatePenVisual(double dt)
        {
            double r = Game.IsServer ? CR.PenR(S) : ClPenR;
            HostPen();
            var pen = CR.Pen + new Vec3(0, (float)CR.PenY + 0.03f, 0);
            if (_warn == null)
            {
                _warn = Prim(PrimitiveType.Cylinder, pen + new Vec3(0, 0.022f, 0), new Vector3(1, 0.005f, 1), new Rgba(1f, 0.25f, 0.15f, 0.7f));   // (over the yellow disc: whoever stands on it is who it is for)
                if (_warn.GetComponentInChildren<MeshRenderer>() is MeshRenderer own)
                {
                    own.sharedMaterial = _warnMat = _warnMat != null ? _warnMat : SmuckoDome.Game.World.Mats.Lit(new Color(1f, 0.25f, 0.15f, 0.5f), "cc warning");   // (its own, see-through: it fades)
                    own.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (_edge == null)
                _edge = Prim(PrimitiveType.Cylinder, pen + new Vec3(0, 0.01f, 0), new Vector3(1, 0.005f, 1), new Rgba(1f, 0.85f, 0.3f, 0.8f));
            _warn.transform.localScale = new Vector3((float)(r * 2.0), 1, (float)(r * 2.0));
            _edge.transform.localScale = new Vector3((float)(r * 2.0), 1, (float)(r * 2.0));
            WarnOn = ClWarn;   // (it blinked three times a second, 2026-12-23)
            _warnShown = Mathf.MoveTowards(_warnShown, WarnOn ? 1f : 0f, (float)dt * (WarnOn ? 5f : 1.2f));   // (up in 0.2 s: in a stalemate the rules warn for only 0.4 s, every 3 s)
            _warn.SetActive(_warnShown > 0f);
            if (_warnShown > 0f && _warnMat != null)
                _warnMat.SetColor("_BaseColor", new Color(1f, 0.25f, 0.15f, 0.5f * _warnShown));
        }

        /// <summary>game.gd:2441-2474 _update_pen_goal: in the Pen as an animal, the arrow floats over the nearest enemy animal
        /// there (Pete when there's none), and the ring's edge glows.</summary>
        void UpdatePenGoal()
        {
            ArrowTarget = null;
            var me = Me();
            var st = ClOf(MyId());
            bool inPen = me != null && st != null && st.Form != 0 && st.InPen && !st.Launch && !st.Beat;
            if (inPen)
            {
                Vec3? best = null;
                double bd = 1e9;
                foreach (var kv in Game.PlayersByPeer)
                {
                    if (!(kv.Value is PlayerBody q) || !q.Valid || ClOf(kv.Key) is not CcPack qs || qs.Form == 0 || !qs.InPen || TeamOf(kv.Key) == TeamOf(me!.PeerId))
                        continue;
                    double d = Vec3.Distance(q.Position, me!.Position);
                    if (d < bd)
                    {
                        bd = d;
                        best = q.Position;
                    }
                }
                if (best == null && ClHasPete)
                    best = ClPete;
                ArrowTarget = best;
            }
            if (_arrow == null)
                _arrow = Prim(PrimitiveType.Cylinder, Vec3.Zero, new Vector3(0.84f, 0.4f, 0.84f), new Rgba(1.0f, 0.3f, 0.2f));
            _arrow.SetActive(ArrowTarget != null);
            if (ArrowTarget is Vec3 at)
                _arrow.transform.position = (at + new Vec3(0, (float)(1.5 + 0.15 * Math.Sin(_clockCl * 8.0)), 0)).ToUnity();
            EdgeOn = inPen;
            _edge?.SetActive(inPen);
        }

        /// <summary>game.gd:2653-2676 _update_reticle: where your next rocket would land (a human with rockets).</summary>
        void UpdateReticle()
        {
            ReticleAt = null;
            var me = Me();
            var st = ClOf(MyId());
            if (me != null && st != null && st.Form == 0 && me.GrabTarget == null && st.Tube + st.Spare > 0)
            {
                var aim = me.Aim;
                var flat = Vec3.Normalize(new Vec3(aim.X, 0, aim.Z) + new Vec3(1e-6f, 0, 0));
                var origin = me.Position + new Vec3(0, 0.5f, 0) + flat * 0.55f;
                var cands = new List<(Vec3, int)>();
                foreach (var kv in Game.PlayersByPeer)
                    if (kv.Value is PlayerBody q && q.Valid && ClOf(kv.Key) is CcPack qs && qs.Form == 0)
                        cands.Add((q.Position, TeamOf(kv.Key)));
                var dir = CR.AimDir(origin, aim, TeamOf(me.PeerId), cands);
                ReticleAt = Predict(origin, dir * (float)CR.RSpeed);
            }
            if (_reticle == null)
                _reticle = Prim(PrimitiveType.Cylinder, Vec3.Zero, new Vector3(1.1f, 0.01f, 1.1f), new Rgba(1, 0.95f, 0.3f, 0.8f));
            _reticle.SetActive(ReticleAt != null);
            if (ReticleAt is Vec3 r)
                _reticle.transform.position = (r + new Vec3(0, 0.07f, 0)).ToUnity();
        }

        /// <summary>game.gd:2680-2693 _aim_camera: across the court at the round start, toward the Pen as an animal.</summary>
        void AimCamera()
        {
            var me = Me();
            if (me == null || !(Game is GameSession gs) || gs.RigImpl == null || ClOf(me.PeerId) is not CcPack st)
                return;
            bool animal = st.Form != 0 && st.InPen;
            int team = TeamOf(me.PeerId);
            string key = GdFormat.F("%d:%d:%s:%d", (long)ClRound, (long)team, animal.ToString(), (long)ClSize);
            if (key == _yawKey)
                return;
            _yawKey = key;
            if (animal)
                gs.RigImpl.Yaw = (float)(Vec3.Distance(me.Position, CR.Pen) > 3.0
                    ? Math.Atan2(-(CR.Pen.X - me.Position.X), -(CR.Pen.Z - me.Position.Z)) : -Math.PI * 0.5 * CR.Side(team));
            else
                gs.RigImpl.Yaw = (float)(team == 0 ? -Math.PI * 0.5 : Math.PI * 0.5);
        }

        /// <summary>game.gd:3137-3152 prompt_for: key chips only.</summary>
        public override string PromptFor(IPlayer p)
        {
            if (ClOf(p.PeerId) is not CcPack st)
                return "";
            if (st.Form != 0)
            {
                if (st.Beat || st.Launch || st.Mud || !st.InPen)
                    return "=";
                return "=" + CcAnimals.StatsOf(st.Kind).Keys;
            }
            if (st.Beat)
                return "=";
            if (p is PlayerBody pb && pb.GrabTarget != null)
                return "{slap} throw";
            var parts = new List<string> { "{slap} fire", "{use} dive" };
            if (RoundIncoming())
                parts.Add("{grab} CATCH");
            return "=" + string.Join("    ", parts);
        }

        /// <summary>game.gd:3156-3170 _round_incoming: an enemy rocket flying toward me, within 12 m.</summary>
        bool RoundIncoming()
        {
            var me = Me();
            if (me == null)
                return false;
            foreach (var f in _fly.Values)
            {
                var rel = me.Position - f.Pos;
                if (rel.Length() < 12.0f && Vec3.Dot(rel, f.Vel) > 0f)
                    return true;
            }
            return false;
        }

        void OnGUI()
        {
            if (Game == null || Game.Roster.Dedicated || ClOf(MyId()) == null)
                return;
            Ui.Draw();
            if (ClOt && Phase == SmuckoDome.Core.Modes.RoundPhase.Play)
            {
                var st = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.UpperCenter };
                GUI.Label(new Rect(0, 60, Screen.width, 40), "NEXT HIT WINS", st);
            }
        }
    }
}
