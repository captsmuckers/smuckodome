using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The dartboard on a player's own screen. The mouse (left stick) moves where you aim, {sprint} finely; your hand sways round it by
    /// itself, more with every drink. Hold {slap} and the breath is held: the hand goes quiet for two and a half seconds, once a dart; hold it
    /// too long and it shakes. Hold {grab}: the arm draws back, the ring on the board closes; let go while it's closed and the dart goes
    /// where the ring is. Too soon and it drops, too late and it strays. {crouch} ends a practice, {jump} leaves. The scores are chalked
    /// beside the board.
    /// </summary>
    public sealed partial class DartsTable
    {
        /// <summary>The leg as it's shown here (a dart counts once it's in the board).</summary>
        public readonly DartsGame C = new DartsGame();
        public int CNo;
        public bool Seen;
        int _cSeed;
        double _cBuzz, _t, _cPause;
        readonly long[] _cBest = new long[2];
        readonly List<int> _cScored = new List<int>();
        List<object?>? _next;   // (the score that waits for a dart in the air)

        // ---- my hand
        double _ax, _ay, _press = -1, _bFrom = -1, _bTo = -1, _sendT;
        bool _loosed, _grabOff;
        string _sentAim = "";
        /// <summary>The thrower's hand as they show it: where it points (metres on the board), how far drawn.</summary>
        double _sx, _sy, _draw, _tx, _ty, _tdraw;
        float _arm = 9f;
        public double Drawn => _draw;
        public (double X, double Y) AimAt => (_ax, _ay);
        public double HandClock => _t;
        public double Buzz => _cBuzz;
        /// <summary>(labs) darts that landed here, their points.</summary>
        public int LandedN;

        sealed class Dart
        {
            public GameObject? Go;
            public double X, Y;
            public float T;
            public Vector3 From;
            public bool In, Off;
            public int Seat;
            public float Tail, Side, FallV;
        }
        readonly List<Dart> _darts = new List<Dart>();

        public int CThrower => V.Stage == DuelStage.Practice ? V.Practiser : C.Turn;
        bool InGame => V.Stage == DuelStage.Practice || V.Stage == DuelStage.Play;
        bool Flying => _darts.Exists(d => !d.In);
        /// <summary>My dart's up: I may throw.</summary>
        public bool MyThrow => Seen && AtIt && InGame && Mine == CThrower && _cPause <= 0 && !C.Over && !_loosed && !Flying && AtOche;
        bool AtOche => Casino.PlayerOf(MeId) is IPlayer p && MathF.Abs(p.Position.X - (L.C.X + CasinoRoom.LoungeX1 - 0.09f - Oche - 0.22f)) < 0.35f;

        protected override void GameMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_darts" when a.Count >= 10:
                    if (Flying)
                        _next = a;
                    else
                        Take(a);
                    break;
                case "_c_throw" when a.Count >= 4:
                    Fly((int)I(a[1]), F(a[2]), F(a[3]));
                    break;
                case "_c_aim" when a.Count >= 4:
                    if (I(a[0]) == CNo && !(AtIt && Mine == CThrower))
                    {
                        _tx = F(a[1]);
                        _ty = F(a[2]);
                        _tdraw = F(a[3]);
                    }
                    break;
            }
        }

        void Take(List<object?> a)
        {
            int no = (int)I(a[0]);
            if (!(a[1] is IList pk) || pk.Count < 12)
                return;
            var p = new long[12];
            for (int i = 0; i < 12; i++)
                p[i] = I(pk[i]);
            bool chalked = Seen && (C.Left[0] != p[0] || C.Left[1] != p[1]), wasBust = C.Bust;
            C.Unpack(p);
            _cScored.Clear();
            if (a[4] is IList sc)
                foreach (var s in sc)
                    _cScored.Add((int)I(s));
            _cBest[0] = I(a[7]);
            _cBest[1] = I(a[8]);
            _cPause = F(a[9]);
            if (no != CNo || !Seen)
            {
                CNo = no;
                _cSeed = (int)I(a[2]);
                _cBuzz = F(a[3]);
                _t = F(a[5]);
                _press = _bFrom = _bTo = -1;
                _loosed = false;
                _grabOff = true;
                _tx = _ty = _tdraw = 0;
                _sentAim = "";
                if (C.Dart == 0)
                    _ax = _ay = 0;
            }
            else if (_loosed && _cPause <= 0)
                _loosed = false;   // (it wouldn't have it: still in my hand)
            // the darts in the board, for one who has just come down (or after they were pulled)
            if (a[6] is IList st)
            {
                int n = st.Count / 2;
                if (n == 0)
                    PullAll(Seen);
                else if (_darts.Count != n)
                {
                    PullAll(false);
                    for (int i = 0; i < n; i++)
                        Stick(new Dart { X = F(st[i * 2]), Y = F(st[i * 2 + 1]), Seat = C.Turn, T = 1f }, true);
                }
            }
            Seen = true;
            if (!Dedicated && chalked)
                AudioSystem.At("dt_chalk", L.At(new Vec3(CasinoRoom.LoungeX1 - 0.1f, 1.6f, ScoreZ)), 0.35);
            if (!Dedicated && C.Bust && !wasBust)
                AudioSystem.At("clunk", OnBoard(0, 0), 0.25, 0.7);
        }

        protected override void Changed(DuelStage was)
        {
            if (V.Stage == DuelStage.Setup && was != DuelStage.Setup)
                PullAll(false);
        }

        // ------------------------------------------------------------------ darts in the air and in the board

        void Fly(int seat, double x, double y)
        {
            var d = new Dart { X = x, Y = y, Seat = seat, From = HandAt };
            d.Tail = 3f + (float)((Math.Abs(x * 7919 + y * 104729) % 1.0) * 7.0);
            d.Side = (float)((Math.Abs(x * 6101 + y * 3571) % 1.0) * 8.0 - 4.0);
            if (Bld.Draws)
                d.Go = DartMesh(Root, seat);
            _darts.Add(d);
            if (!(AtIt && Mine == seat))
                _arm = 0f;
            if (!Dedicated)
                AudioSystem.At("dt_throw", d.From.ToGd(), 0.3);
        }

        void Stick(Dart d, bool quiet)
        {
            d.In = true;
            if (!_darts.Contains(d))
            {
                if (Bld.Draws)
                    d.Go = DartMesh(Root, d.Seat);
                d.Tail = 5f;
                _darts.Add(d);
            }
            double r = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            d.Off = r > DartBoard.Edge;
            if (quiet)
            {
                if (d.Off)
                    d.FallV = 99f;
                return;
            }
            LandedN++;
            if (Dedicated)
                return;
            var at = OnBoard(d.X, d.Y);
            if (d.Off)
                AudioSystem.At("dt_wall", at, 0.5);
            else
            {
                AudioSystem.At("dt_board", at, 0.6);
                if (DartBoard.ToWire(d.X, d.Y) < 0.0011)
                    AudioSystem.At("dt_wire", at, 0.22);
            }
        }

        void PullAll(bool sound)
        {
            if (_darts.Count > 0 && sound && !Dedicated)
                AudioSystem.At("dt_pull", OnBoard(0, 0), 0.5);
            foreach (var d in _darts)
                if (d.Go != null)
                    UnityEngine.Object.Destroy(d.Go);
            _darts.Clear();
        }

        void DartsTick(float dt)
        {
            foreach (var d in _darts)
            {
                var to = OnBoard(d.X, d.Y).ToUnity();
                var along = Vector3.right;   // (into the board: Unity's +x is the room's)
                if (!d.In)
                {
                    d.T += dt / (float)Flight;
                    if (d.T >= 1f)
                    {
                        Stick(d, false);
                        if (_next is { } nx && !Flying)
                        {
                            _next = null;
                            Take(nx);
                            break;   // (the darts may be others now)
                        }
                    }
                    else if (d.Go != null)
                    {
                        // a flat arc, the point leading
                        float arc = 0.09f;
                        Vector3 P(float u) => Vector3.Lerp(d.From, to, u) + Vector3.up * (4f * arc * u * (1f - u));
                        var p = P(d.T);
                        d.Go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(P(Mathf.Min(1f, d.T + 0.03f)) - P(d.T - 0.03f)) * Quaternion.Euler(0, 0, d.T * 500f));
                        continue;
                    }
                }
                if (d.Go == null || !d.In)
                    continue;
                if (d.Off)
                {
                    // out of the plaster and onto the floor
                    var g = d.Go.transform;
                    if (d.FallV >= 99f || g.position.y <= L.C.Y + 0.02f)
                    {
                        bool first = d.FallV < 98f;
                        d.FallV = 99f;
                        g.SetPositionAndRotation(new Vector3(to.x - 0.28f - d.Tail * 0.02f, L.C.Y + 0.012f, to.z), Quaternion.Euler(2f, d.Side * 22f + 60f, 0));
                        if (first)
                            AudioSystem.At("dt_floor", g.position.ToGd(), 0.35);
                    }
                    else
                    {
                        if (d.FallV == 0f)
                            g.position = to;
                        d.FallV += 9.81f * dt;
                        g.position += new Vector3(-0.35f * dt, -d.FallV * dt, 0);
                        g.rotation *= Quaternion.Euler(300f * dt, 0, 0);
                    }
                    continue;
                }
                float quiver = d.T < 3f ? Mathf.Sin((d.T += dt * 4f) * 40f) * Mathf.Exp(-(d.T - 1f) * 3f) * (SmuckoDome.Game.Feel.Flashing.Reduced ? 0f : 1.5f) : 0f;
                d.Go.transform.SetPositionAndRotation(to + along * 0.012f, Quaternion.LookRotation(along) * Quaternion.Euler(d.Tail + quiver, d.Side, 0));
            }
        }

        // ------------------------------------------------------------------ every frame (client)

        public override void ClientTick(double dt)
        {
            DartsTick((float)dt);
            if (Dedicated)
                return;
            _t += dt;
            _arm += (float)dt;
            if (_cPause > 0)
            {
                double was = _cPause;
                _cPause -= dt;
                if (C.Over && C.Winner < 0 && was > Pull - PullAt && _cPause <= Pull - PullAt)
                    PullAll(true);   // (at the board, out they come)
            }
            else if (InGame && !C.Over && V.Stage == DuelStage.Play && !V.Waits)
                C.Clock = Math.Max(0, C.Clock - dt);
            if (MyThrow)
                Handle(dt);
            else
            {
                float k = 1f - Mathf.Exp(-12f * (float)dt);
                if (!(AtIt && Mine == CThrower))
                {
                    _sx += (_tx - _sx) * k;
                    _sy += (_ty - _sy) * k;
                    _draw += (_tdraw - _draw) * k;
                }
                else if (_arm > 0.3f)
                    _draw = Math.Max(0, _draw - dt * 3);
            }
            SlatesTick();
            HeadOff(_arms && Casino.CamBy == Id);
            Show((float)dt);
        }

        void Handle(double dt)
        {
            var c = Hands();
            if (c == null)
            {
                _press = -1;
                _draw = 0;
                return;
            }
            if (V.Stage == DuelStage.Practice && c.Crouch.WasPressedThisFrame())
            {
                Ask("s_end", Delivery.Reliable);
                return;
            }
            bool grab = c.Grab.IsPressed();
            if (_grabOff)
            {
                if (grab)
                    grab = false;   // (still down from the last one)
                else
                    _grabOff = false;
            }
            float fine = c.Sprint.IsPressed() ? 0.3f : 1f;
            var m = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            if (m.magnitude > 160f)
                m = m.normalized * 160f;
            var s = c.Move.ReadValue<Vector2>();
            _ax = Math.Clamp(_ax + (m.x * 0.00045 + s.x * Mathf.Abs(s.x) * 0.32 * dt) * fine, -0.3, 0.3);
            _ay = Math.Clamp(_ay + (m.y * 0.00045 + s.y * Mathf.Abs(s.y) * 0.32 * dt) * fine, -0.3, 0.3);
            // the breath, once a dart
            bool hold = c.Slap.IsPressed();
            if (hold && _bFrom < 0)
                _bFrom = _t;
            else if (!hold && _bFrom >= 0 && _bTo < 0)
                _bTo = _t;
            var (hx, hy) = DartHand.Sway(_cSeed, _t, _cBuzz, _bFrom, _bTo);
            _sx = _ax + hx;
            _sy = _ay + hy;
            if (grab && _press < 0)
                _press = _t;
            if (_press >= 0)
            {
                _draw = Math.Min(1, (_t - _press) / DartHand.Sweet0);
                if (!grab)
                {
                    Loose();
                    return;
                }
            }
            else
                _draw = Math.Max(0, _draw - dt * 4);
            _sendT -= dt;
            if (_sendT <= 0)
            {
                _sendT = 1.0 / 15.0;
                string q = _sx.ToString("0.000") + _sy.ToString("0.000") + _draw.ToString("0.0");
                if (q != _sentAim)
                    Ask("s_aim", Delivery.UnreliableOrdered, _sx, _sy, _draw);
                _sentAim = q;
            }
        }

        void Loose()
        {
            _loosed = true;
            _arm = 0f;
            Ask("s_throw", Delivery.Reliable, (long)CNo, _ax, _ay, _press, _t, _bFrom, _bTo);
            _press = -1;
        }

        /// <summary>Labs: a dart at this spot, thrown well, now.</summary>
        public void LabThrow(double x, double y)
        {
            _ax = x;
            _ay = y;
            _press = _t - 0.7;
            Loose();
        }

        // ------------------------------------------------------------------ the eyes

        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (Mine < 0 || Btn.At?.Tid != Id)
            {
                _camOn = _arms = false;
                return null;
            }
            if (!InGame && V.Stage != DuelStage.Over || !Seen)
            {
                _camOn = _arms = false;
                return SlateView(Mine);
            }
            float z = CasinoRoom.DartsAt.Z, eye = CasinoRoom.LoungeX1 - 0.09f - Oche;
            bool mine = Mine == CThrower && V.Stage != DuelStage.Over;
            Vec3 at, to;
            float fov;
            if (mine && C.Over && _cPause > 0)
            {
                at = L.At(new Vec3(eye + 0.05f, 1.66f, z + 0.42f));   // (past my own shoulder on the right, while I go up to pull them)
                to = OnBoard(0.17, -0.04);
                fov = 30f;
            }
            else if (mine)
            {
                at = L.At(new Vec3(eye - 0.24f, 1.57f, z - 0.04f));
                to = OnBoard(0.11 + _ax * 0.3, _ay * 0.3 - 0.02);
                fov = 27f;
            }
            else
            {
                // (behind the one who throws, to the side)
                at = L.At(new Vec3(eye - 1.15f, 1.75f, z + 0.95f));
                to = L.At(new Vec3(CasinoRoom.LoungeX1 - 0.1f, 1.62f, z + 0.12f));
                fov = 36f;
            }
            float k = _camOn ? 1f - MathF.Exp(-6f * Time.deltaTime) : 1f;
            _camAt = _camOn ? Vec3.Lerp(_camAt, at, k) : at;
            _camTo = _camOn ? Vec3.Lerp(_camTo, to, k) : to;
            _fov = _camOn ? Mathf.Lerp(_fov, fov, k) : 50f;
            _camOn = true;
            _arms = mine && !(C.Over && _cPause > 0) && AtOche;
            return new CasinoFocus { Pos = _camAt, Fw = Vec3.Normalize(_camTo - _camAt), HideMe = mine && !_arms && !(C.Over && _cPause > 0), Near = _arms ? 0.12f : 0f, Fov = _fov, Key = "board" };
        }
        bool _arms;
        Vec3 _camAt, _camTo;
        float _fov;
        bool _camOn;

        // ------------------------------------------------------------------ the look

        const float ScoreZ = 6.17f, ScoreW = 0.46f, ScoreH = 0.6f;
        GameObject? _inHand, _ringGo;
        Material? _ringMat;
        readonly TMPro.TextMeshPro?[] _name = new TMPro.TextMeshPro?[2], _left = new TMPro.TextMeshPro?[2];
        TMPro.TextMeshPro? _turnT, _foot;
        GameObject? _under;

        void BuildLook()
        {
            if (!Bld.Draws)
                return;
            float x = CasinoRoom.LoungeX1;
            var outline = new List<GameObject?>();
            // a dark round of cork-backed wood behind the board, so a near miss has somewhere to go
            GameObject Disc(float r, float th, float off, Color col, float smooth, float metal)
            {
                var g = new GameObject("round");
                g.transform.SetParent(Root, false);
                g.transform.SetPositionAndRotation(L.At(new Vec3(x - off, CasinoRoom.DartsAt.Y, CasinoRoom.DartsAt.Z)).ToUnity(), Quaternion.LookRotation(Vector3.right));
                g.transform.localScale = new Vector3(r, r, th);
                g.AddComponent<MeshFilter>().sharedMesh = CigarLook.Cylinder(72);
                var m = Mats.Lit(col, "dart round");
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
                return g;
            }
            Disc(0.335f, 0.018f, 0.032f, new Color(0.10f, 0.045f, 0.03f), 0.4f, 0f);
            var rim = Disc(0.345f, 0.012f, 0.028f, new Color(0.5f, 0.36f, 0.16f), 0.62f, 0.85f);
            outline.Add(rim);
            if (Models.Load("bar/dartboard") == null)
            {
                var q = Mats.Prim(PrimitiveType.Quad);
                q.name = "dartboard_face";
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(Root, false);
                q.transform.SetPositionAndRotation(OnBoard(0, 0).ToUnity(), Quaternion.LookRotation(Vector3.right, Vector3.up));
                q.transform.localScale = Vector3.one * (float)DartBoard.Edge * 2f;
                var fm = Mats.UnlitCutout(new Color(0.62f, 0.56f, 0.5f), "dartboard face");
                fm.mainTexture = Resources.Load<Texture2D>("Lounge/dartboard");
                q.GetComponent<Renderer>().sharedMaterial = fm;
            }
            // the chalk board
            var c = L.At(new Vec3(x - 0.055f, 1.62f, ScoreZ));
            void Slab(float w, float h, float off, float th, Rgba col, float rough, float metal = 0f)
            {
                var g = CasinoRoom.VBox(Root, new Vec3(th, h, w), c + new Vec3(off, 0, 0), col);
                CasinoRoom.Shade(g, rough, metal);
                if (th > 0.02f)
                    outline.Add(g);
            }
            Slab(ScoreW + 0.07f, ScoreH + 0.07f, 0.012f, 0.026f, new Rgba(0.15f, 0.06f, 0.035f), 0.35f);
            Slab(ScoreW + 0.012f, ScoreH + 0.012f, 0.002f, 0.012f, new Rgba(0.62f, 0.45f, 0.2f), 0.3f, 0.85f);
            Slab(ScoreW, ScoreH, -0.003f, 0.012f, new Rgba(0.03f, 0.032f, 0.034f), 0.9f);
            var chalk = LoungeKit.Chalk;
            TMPro.TextMeshPro? T(float u, float v, float h, Color col) => LoungeKit.Letters(Root, c + new Vec3(-0.0105f, v, u), new Vec3(-1, 0, 0), Vec3.UnitY, h, col);
            // the ledges the stakes lie on
            for (int i = 0; i < 2; i++)
                if (ChipsAt(i) is Vec3 ca)
                    CasinoRoom.Shade(CasinoRoom.VBox(Root, new Vec3(0.055f, 0.006f, 0.12f), ca + new Vec3(0.004f, -0.003f, 0), new Rgba(0.45f, 0.32f, 0.15f)), 0.35f, 0.85f);
            for (int i = 0; i < 2; i++)
            {
                _name[i] = T(0, 0.235f, 0.055f, LoungeKit.ChalkDim);
                _left[i] = T(0, 0.105f, 0.19f, chalk);
            }
            _turnT = T(0, -0.09f, 0.075f, chalk);
            _foot = T(0, -0.225f, 0.05f, LoungeKit.ChalkDim);
            _under = CasinoRoom.VBox(Root, new Vec3(0.002f, 0.006f, 0.17f), c, new Rgba(0.85f, 0.82f, 0.74f));
            // a picture light over the lot: board, slates, scores
            var lg = new GameObject("darts_light");
            lg.transform.SetParent(Root, false);
            lg.transform.localPosition = L.At(new Vec3(x - 1.15f, 2.75f, CasinoRoom.DartsAt.Z + 0.22f)).ToUnity();
            lg.transform.localRotation = Quaternion.LookRotation((L.At(new Vec3(x, 1.52f, CasinoRoom.DartsAt.Z + 0.22f)) - L.At(new Vec3(x - 1.15f, 2.75f, CasinoRoom.DartsAt.Z + 0.22f))).ToUnity());
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.82f, 0.6f);
            l.intensity = 4.5f;
            l.range = 3.2f;
            l.spotAngle = 52f;
            l.innerSpotAngle = 30f;
            l.shadows = LightShadows.Soft;
            l.cullingMask = ~(1 << PlanarMirror.HiddenLayer);
            _inHand = DartMesh(Root, 0);
            _inHand.SetActive(false);
            _ringMat = Mats.Unlit(new Color(1f, 0.86f, 0.55f, 0.75f), "dart ring", true);
            _ringGo = new GameObject("dart_ring");
            _ringGo.transform.SetParent(Root, false);
            _ringGo.AddComponent<MeshFilter>().sharedMesh = PoolTable.RingMesh(0.82f, 1f);
            var rr = _ringGo.AddComponent<MeshRenderer>();
            rr.sharedMaterial = _ringMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            _ringGo.SetActive(false);
            for (int p = 0; p < 2; p++)
                Btn.Glows[Id + "|" + Places[p]] = AimGlow.Make(Root, L.At(new Vec3(x - 0.7f, 1.7f, CasinoRoom.DartsAt.Z)).ToUnity(), 0.5f, outline.ToArray());
        }

        /// <summary>A steel-tipped dart, its point at the origin, the tail down -z: place 0's flights wine red, place 1's bone.</summary>
        static GameObject DartMesh(Transform root, int seat)
        {
            var g = new GameObject("dart");
            g.transform.SetParent(root, false);
            void Rod(float z0, float z1, float r, Color c, float smooth, float metal)
            {
                var p = new GameObject("rod");
                p.transform.SetParent(g.transform, false);
                p.transform.localPosition = new Vector3(0, 0, -(z0 + z1) * 0.5f);
                p.transform.localScale = new Vector3(r, r, z1 - z0);
                p.AddComponent<MeshFilter>().sharedMesh = _tube != null ? _tube : _tube = CigarLook.Cylinder();
                var m = Mats.Lit(c, "dart");
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                p.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            Rod(0f, 0.034f, 0.0011f, new Color(0.7f, 0.7f, 0.72f), 0.8f, 0.9f);
            Rod(0.034f, 0.084f, 0.0033f, new Color(0.42f, 0.4f, 0.38f), 0.55f, 0.9f);
            for (int i = 0; i < 4; i++)
                Rod(0.044f + i * 0.009f, 0.047f + i * 0.009f, 0.0037f, new Color(0.62f, 0.46f, 0.22f), 0.6f, 0.9f);
            Rod(0.084f, 0.122f, 0.0021f, new Color(0.05f, 0.045f, 0.045f), 0.5f, 0f);
            var fm = Mats.Lit(seat == 0 ? new Color(0.62f, 0.05f, 0.06f) : new Color(0.78f, 0.72f, 0.58f), "flight");
            fm.SetFloat("_Cull", (float)CullMode.Off);
            var mesh = new Mesh { name = "flight" };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int k = 0; k < 4; k++)
            {
                var o = Quaternion.Euler(0, 0, 45f + 90f * k) * Vector3.up;
                int b = v.Count;
                v.AddRange(new[] { Vector3.back * 0.116f, Vector3.back * 0.124f + o * 0.018f, Vector3.back * 0.15f + o * 0.018f, Vector3.back * 0.156f });
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var f = new GameObject("flight");
            f.transform.SetParent(g.transform, false);
            f.AddComponent<MeshFilter>().sharedMesh = mesh;
            f.AddComponent<MeshRenderer>().sharedMaterial = fm;
            return g;
        }
        static Mesh? _tube;

        /// <summary>How far the arm has gone through after letting go (0..1, and back).</summary>
        float LetGo => _arm < 0.09f ? _arm / 0.09f : Mathf.Clamp01(1f - (_arm - 0.35f) / 0.4f);

        /// <summary>My own hand in my own picture: small, low on the right, clear of the board and the scores; back as it draws, through as it
        /// lets go, and it sways as the aim does.</summary>
        Vector3 OwnHand
        {
            get
            {
                Vector3 at = _camAt.ToUnity(), f = (_camTo - _camAt).ToUnity().normalized, r = Vector3.Cross(Vector3.up, f).normalized, u = Vector3.Cross(f, r);
                float shake = _press >= 0 && _t - _press > DartHand.Sweet1 ? (SmuckoDome.Game.Feel.Flashing.Reduced ? Mathf.Sin((float)_t * 3f) * 0.002f : Mathf.Sin((float)_t * 55f) * 0.0012f) : 0f;
                double hx = _sx - _ax, hy = _sy - _ay;
                return at + f * (0.60f - 0.07f * (float)_draw + 0.09f * LetGo) + r * (0.205f + (float)hx * 0.35f) + u * (-0.112f + shake + (float)hy * 0.35f + 0.02f * LetGo);
            }
        }

        /// <summary>Where a dart leaves from: the fingers, as last posed; without a body to draw, where they'd be.</summary>
        Vector3 HandAt
        {
            get
            {
                if (_held is Vector3 h)
                    return h;
                return L.At(new Vec3(CasinoRoom.LoungeX1 - 0.09f - Oche + 0.16f, 1.58f, CasinoRoom.DartsAt.Z + 0.06f)).ToUnity();
            }
        }

        /// <summary>Where the dart in the hand was last drawn.</summary>
        Vector3? _held;

        void Show(float dt)
        {
            if (_inHand != null && _inHand.activeSelf)
                _held = _inHand.transform.position;
            bool up = InGame && Seen && !C.Over && _cPause <= 0.25 && V.Pid[CThrower] != 0 && !V.Away[CThrower] && !Flying && !(_loosed && Mine == CThrower);
            var aim = OnBoard(_sx, _sy).ToUnity();
            if (_inHand != null)
                _inHand.SetActive(up);
            if (InGame && Seen && V.Pid[CThrower] != 0 && !(C.Over && _cPause > 0) && Casino.PlayerOf((int)V.Pid[CThrower]) is PlayerBody b && b.Rig != null
                && MathF.Abs(b.Position.X - (L.C.X + CasinoRoom.LoungeX1 - 0.09f - Oche - 0.22f)) < 0.4f)
                PlayPose.On(b).Dart(aim, (float)_draw, LetGo, _arms && b.PeerId == MeId && ShotCam.PinnedPos == null ? OwnHand : (Vector3?)null, up && _inHand != null ? _inHand.transform : null);
            if (_inHand == null)
                return;
            bool ring = up && MyThrow;
            _ringGo!.SetActive(ring);
            if (ring)
            {
                // open while the hand's at rest, closed while the arm is back and ready, open again when it tires
                double h = _press < 0 ? 0 : _t - _press;
                float r = _press < 0 ? 0.016f : h < DartHand.Sweet0 ? Mathf.Lerp(0.026f, 0.0075f, (float)(h / DartHand.Sweet0)) : h < DartHand.Sweet1 ? 0.0075f : Mathf.Lerp(0.0075f, 0.03f, (float)((h - DartHand.Sweet1) / 1.4));
                _ringGo.transform.SetPositionAndRotation((OnBoard(_sx, _sy, 0.004)).ToUnity(), Quaternion.FromToRotation(Vector3.up, Vector3.left));
                _ringGo.transform.localScale = Vector3.one * r;
            }
            Chalk();
        }

        string _was = "";

        void Chalk()
        {
            bool on = Seen && (InGame || V.Stage == DuelStage.Over), two = on && V.Pid[0] != 0 && V.Pid[1] != 0 && V.Stage != DuelStage.Practice;
            string s = on + "|" + two + "|" + V.Stage + V.Winner + string.Join(",", C.Left) + "," + C.Turn + C.Bust + C.Thrown[0] + "|" + string.Join(",", _cScored) + "|" + V.Name[0] + V.Name[1] + _cBest[0] + "," + _cBest[1] + Mine + V.Practiser;
            if (s == _was)
                return;
            _was = s;
            for (int i = 0; i < 2; i++)
            {
                float u = two ? (i == 0 ? -0.115f : 0.115f) : 0f;
                foreach (var w in new[] { _name[i], _left[i] })
                    w!.transform.position = new Vector3(w.transform.position.x, w.transform.position.y, L.At(new Vec3(0, 0, ScoreZ + u)).ToUnity().z);
                _name[i]!.text = two ? Short(V.Name[i]) : on && i == 0 ? Short(V.Name[V.Practiser]) : "";
                _left[i]!.text = two || on && i == 0 ? C.Left[i].ToString() : "";
            }
            string darts = "";
            foreach (int p in _cScored)
                darts += (darts == "" ? "" : "   ") + p;
            _turnT!.text = !on ? "301" : C.Bust ? darts + "   bust" : darts;
            long best = on ? (two ? 0 : _cBest[V.Practiser]) : Mine >= 0 ? _cBest[Mine] : 0;
            _foot!.text = V.Stage == DuelStage.Practice ? C.Thrown[0] + " darts" + (best > 0 ? "      best " + best : "") : best > 0 ? "best " + best + " darts" : "";
            _under!.SetActive(two && V.Stage == DuelStage.Play);
            _under.transform.position = L.At(new Vec3(CasinoRoom.LoungeX1 - 0.055f - 0.0105f, 1.62f + 0.015f, ScoreZ + (C.Turn == 0 ? -0.115f : 0.115f))).ToUnity();
        }

        static string Short(string n) => n.Length > 9 ? n.Substring(0, 9) : n;

        protected override string GoLabel(bool alone) => alone ? "Practice" : "Play";
        public override SmuckoDome.Game.Modes.TabCardData? OwnCard() => new SmuckoDome.Game.Modes.TabCardData
        {
            Id = "casino:darts", Title = "SMUCKO'S  \u00b7  DARTS", Team = "Casino", How = HowTo!, Goal = "301 at LILITH'S board: alone for practice, or for two, for fun or for chips. The winner takes both stakes.",
            Tip = "One drink at the bar shows. Four of them show a lot.",
        };
        public override List<string>? HowTo => new List<string>
        {
            "{grab} the board for a place at it. The small brass buttons set the stake; both press Play. Alone: Practice.",
            "301, three darts a turn, down to nothing exactly; below it is a bust and the turn doesn't count.",
            "Aim with the mouse (left stick). Hold {grab}: the arm draws back and the ring closes; let go while it's closed.",
            "Hold {slap} to hold your breath: a steady hand, for a moment, once a dart. What you've drunk shows. {crouch} ends a practice, {jump} leaves.",
        };
    }
}
