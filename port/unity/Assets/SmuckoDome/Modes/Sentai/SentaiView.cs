using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Sentai.Look;
using UnityEngine;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;
using Vec3 = System.Numerics.Vector3;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/ui.gd (card P4-SEN-23): the screen layer. One title card at a time (a new one waits CAP_MIN; the same
    /// word again is ignored; nothing over the FINAL ATTACK's cut-in or after the match), impact flashes and frames, a
    /// special's cut-in, the FINAL ATTACK cut-in and freeze frame, the phase tint, the phase strip, the city meter, HP and
    /// grow bars, the sync pips and beat ring. IMGUI placeholder for the Control's _draw; the state is what labs read.
    /// </summary>
    public sealed class SentaiUi
    {
        public const double CapMin = 0.8, ImpactFrame = 0.07, LinesT = 0.32;
        public static readonly string[] Phases = { "STREET", "GIANT", "FINAL" };
        public SentaiStateMsg? St;
        public int Me, Phase = 1;
        public bool Hold;
        public double CapT = 2.2, T, FedAt;
        public (string Text, string Sub, Rgba C, double Age)? Cap;
        (string, string, Rgba, double)? _capNext;
        public (Rgba C, double A) Flash;
        public readonly List<(Vector2 At, Rgba C, double S, double Age)> Impacts = new List<(Vector2, Rgba, double, double)>();
        public (string Text, Rgba C, double Age, bool Mine)? Card;
        public (Rgba[] Cols, double Dur, double Age)? Final;
        public (double Dur, double Age)? Freeze;
        public Rgba Tint;
        public readonly List<string> Shown = new List<string>();

        public void Feed(SentaiStateMsg? d, int me, int ph)
        {
            St = d;
            Me = me;
            Phase = ph;
            FedAt = T;
        }

        string Ph => St?.Ph ?? "play";

        /// <summary>ui.gd:50-66 caption.</summary>
        public void Caption(string text, string sub, Rgba c)
        {
            if (Final != null || Ph == "post")
                return;
            if (Cap is var cp && cp != null && cp.Value.Text == text && cp.Value.Age < CapT)
                return;
            if (Cap != null && Cap.Value.Age < CapMin)
            {
                _capNext = (text, sub, c, 0.0);
                return;
            }
            ShowCap((text, sub, c, 0.0));
        }

        void ShowCap((string Text, string Sub, Rgba C, double Age) e)
        {
            Cap = e;
            Card = null;
            Shown.Add(e.Text);
        }

        public void DoFlash(Rgba c, double a)
        {
            if (a > Flash.A)
                Flash = (c, a);
        }

        public void Impact(Vector2 at, Rgba c, double s)
        {
            Impacts.Add((at, c, s, 0.0));
            if (Impacts.Count > 3)
                Impacts.RemoveAt(0);
        }

        /// <summary>ui.gd:83-87 card.</summary>
        public void DoCard(string text, Rgba c, bool mine)
        {
            if (Final != null || (Cap != null && Cap.Value.Age < CapT - 0.3) || _capNext != null)
                return;
            Card = (text, c, 0.0, mine);
        }

        public void FinalCut(Rgba[] cols, double dur)
        {
            Final = (cols, dur, 0.0);
            Cap = null;
            _capNext = null;
            Card = null;
        }

        public void FreezeFrame(double dur) => Freeze = (dur, 0.0);

        /// <summary>ui.gd:104-135 _process.</summary>
        public void Tick(double dt)
        {
            T += dt;
            if (Cap != null)
            {
                var c = Cap.Value;
                c.Age += dt;
                Cap = c.Age < CapT ? c : ((string, string, Rgba, double)?)null;
            }
            if (_capNext != null && (Cap == null || Cap.Value.Age >= CapMin))
            {
                ShowCap(_capNext.Value);
                _capNext = null;
            }
            if (Ph == "post")
            {
                Cap = null;
                _capNext = null;
            }
            Flash = (Flash.C, Math.Max(0.0, Flash.A - dt * 2.5));
            for (int i = 0; i < Impacts.Count; i++)
                if (!Hold) Impacts[i] = (Impacts[i].At, Impacts[i].C, Impacts[i].S, Impacts[i].Age + dt);
            Impacts.RemoveAll(i => i.Age >= ImpactFrame + LinesT);
            if (Card != null)
            {
                var c = Card.Value;
                c.Age += dt;
                Card = c.Age > 1.3 ? ((string, Rgba, double, bool)?)null : c;
            }
            if (Final != null)
            {
                var f = Final.Value;
                f.Age += dt;
                Final = f.Age > f.Dur + 0.3 ? ((Rgba[], double, double)?)null : f;
            }
            if (Freeze != null)
            {
                var z = Freeze.Value;
                z.Age += dt;
                Freeze = z.Age > z.Dur ? ((double, double)?)null : z;
            }
            var want = Phase == 2 ? new Rgba(1.0f, 0.5f, 0.15f, 0.10f) : Phase >= 3 ? new Rgba(0.75f, 0.05f, 0.25f, 0.22f) : new Rgba(0, 0, 0, 0);
            float k = 1f - Mathf.Exp(-2f * (float)dt);
            Tint = new Rgba(Tint.R + (want.R - Tint.R) * k, Tint.G + (want.G - Tint.G) * k, Tint.B + (want.B - Tint.B) * k, Tint.A + (want.A - Tint.A) * k);
        }

        /// <summary>ui.gd _draw, as IMGUI.</summary>
        public void Draw()
        {
            float w = Screen.width, h = Screen.height;
            var old = GUI.color;
            bool playing = St != null && Ph == "play";
            if (playing && Tint.A > 0.01f)
            {
                GUI.color = new Color(Tint.R, Tint.G, Tint.B, Tint.A * 0.45f);
                GUI.DrawTexture(new Rect(0, 0, w * 0.08f, h), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(w * 0.92f, 0, w * 0.08f, h), Texture2D.whiteTexture);
            }
            if (Impacts.Count > 0 && Impacts[Impacts.Count - 1].Age < ImpactFrame)
            {
                GUI.color = new Color(0.02f, 0.02f, 0.05f, 0.55f);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            }
            if (playing && St != null)
            {
                float bw = Mathf.Min(360f, w * 0.3f), x0 = w * 0.5f - bw * 0.5f;
                for (int i = 0; i < 3; i++)
                {
                    bool cur = i + 1 == Phase;
                    GUI.color = cur ? Color.white : new Color(1, 1, 1, 0.5f);
                    GUI.Label(new Rect(x0 + i * bw / 3f, 86, bw / 3f, 20), Phases[i]);
                }
                GUI.color = Color.white;
                GUI.Label(new Rect(x0, 112, bw, 20), GdFormat.F("CITY DOWN  %d%% / %d%%", (long)Math.Round(St.Ct * 100.0), (long)Math.Round(St.Tg * 100.0)));
                float y = 140;
                foreach (var k in St.K)
                {
                    GUI.Label(new Rect(x0, y, bw, 20), GdFormat.F("%s  %d%%", k.Name, (long)Math.Round(k.HpShare * 100.0)) + (k.St == 0 ? GdFormat.F("   GROW %d%%", (long)Math.Round(k.Grow * 100.0)) : ""));
                    y += 22;
                }
            }
            if (Card != null)
            {
                var c = Card.Value;
                GUI.color = new Color(c.C.R, c.C.G, c.C.B, 0.85f);
                GUI.Label(new Rect(0, h * 0.7f, w, 60), c.Text, new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter });
            }
            if (Cap != null)
            {
                var c = Cap.Value;
                GUI.color = new Color(c.C.R, c.C.G, c.C.B, 1f);
                GUI.Label(new Rect(0, h * 0.25f, w, 90), c.Text, new GUIStyle(GUI.skin.label) { fontSize = 72, alignment = TextAnchor.MiddleCenter });
                if (c.Sub != "")
                    GUI.Label(new Rect(0, h * 0.25f + 80, w, 40), c.Sub, new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter });
            }
            if (Flash.A > 0.0)
            {
                GUI.color = new Color(Flash.C.R, Flash.C.G, Flash.C.B, (float)Flash.A);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
    }

    /// <summary>
    /// games/sentai/view.gd (cards P4-SEN-21 / SEN-22): what each screen draws from the synced state: the kaiju (street,
    /// growing, giant, falling, rising as the FINAL FORM, its breath beam) and DAI-YARDOH (assembly, limbs timed from each
    /// slot's last action, the guard, the EMBLEM BUSTER beam, the FINAL ATTACK saber, GOLD's pack) on the look.gd rigs;
    /// the bodies hidden inside them; the hero suits (helmet, belt, the special's aura, the HEAVY charge ring, the
    /// invulnerable flicker); hit-stop (the models hold, the clock stops), impact frames, cut-ins, shots (the clash's slow
    /// motion, the finisher's cut-in); the painted sky per phase; the robot's and the sync window's sounds (counted). The
    /// camera stays the player's: the shake and FOV punch go on the rig, which pulls out while you're a giant or inside the
    /// robot (CamMode). The Kenney hero animations (MV_ANIM) and the theme song (a flag) are kept as values.
    /// </summary>
    public sealed class SentaiView
    {
        static readonly Rgba[] Sky = { new Rgba(0.55f, 0.78f, 0.95f), new Rgba(0.55f, 0.78f, 0.95f), new Rgba(0.98f, 0.6f, 0.35f), new Rgba(0.42f, 0.1f, 0.22f) };
        static readonly HashSet<string> BigKinds = new HashSet<string> { "buster", "parry", "slam", "claw", "sneeze", "robot_punch", "double", "burst", "robot_hit", "rise", "fall", "final", "stomp", "beam" };

        readonly SentaiMode _m;
        readonly Transform _root;
        public readonly SentaiUi Ui = new SentaiUi();
        sealed class KModel
        {
            public Transform Node = null!;
            public int Nm, Lf, St = -1, Sw, Br, Wind, Stp = -1;
            public double SwT = 9, BrT = 9, GT, Walk, Spin;
            public Vec3 Last;
            public bool Wreck;
        }
        sealed class RModel
        {
            public Transform Node = null!;
            public Vec3 Pos;
            public double Yaw, Fin, As;
            public List<int> Pc = new List<int>();
            public readonly Dictionary<string, double> Pt = new Dictionary<string, double>();
            public readonly Dictionary<string, double> Bl = new Dictionary<string, double> { ["arm_r"] = 0, ["arm_l"] = 0 };
            public int Fl, Lk, Stp = -1, Fs;
            public bool Fan, Sfl, Slk, Mine;
        }
        readonly Dictionary<int, KModel> _k = new Dictionary<int, KModel>();
        readonly Dictionary<int, RModel> _r = new Dictionary<int, RModel>();
        readonly Dictionary<int, (string Key, Transform Helmet, Transform Belt, Transform Aura)> _suited = new Dictionary<int, (string, Transform, Transform, Transform)>();
        readonly Dictionary<int, Transform> _beams = new Dictionary<int, Transform>();
        readonly Dictionary<int, Transform> _busts = new Dictionary<int, Transform>();
        readonly Dictionary<int, (int N, double T)> _mvSeen = new Dictionary<int, (int, double)>();
        public double AnimT, Hitstop, Shake, FovKick, Slow = 1.0, SlowT;
        public int CamMode, MyPair = -1, MyPhase = 1, BeatI = -1, LitN;
        public int NHitstop, NImpact, NCards, NShots;
        public bool ThemeOn;
        public int KDraws;
        public double WalkMax;
        public Rgba SkyCol = Sky[1];
        double _beatRt, _beatLastRt = -1;
        public readonly HashSet<int> Hidden = new HashSet<int>();

        public SentaiView(SentaiMode m)
        {
            _m = m;
            _root = new GameObject("SentaiView").transform;
            _root.SetParent(m.transform, false);
        }

        // ------------------------------------------------------------ effects from the server (view.gd:74-141)

        public void Fx(string kind, Vec3 a, Vec3 b, Rgba c, double size, string word)
        {
            switch (kind)
            {
                case "boom": SentaiFx.Boom(_root, a, c, size); break;
                case "poof": _m.Game.Fx("poof", a, size); break;
                case "beam": SentaiFx.Beam(_root, a, b, c, size); break;
                case "pop": Pop(a, word, c, size); break;
                case "spark": SentaiFx.Sparks(_root, a, b, c, size); break;
                case "dust": SentaiFx.DustRing(_root, a, c, size); break;
                case "launch": SentaiFx.LaunchStreak(_root, a, c); break;
                case "hit": Hit(a, (int)b.X, (int)b.Y, c, size, word); break;
                case "card":
                    if ((int)b.Y == MyPair || (int)b.X == _m.Game.Net.MyId)
                    {
                        Ui.DoCard(word, c, (int)b.X == _m.Game.Net.MyId);
                        NCards++;
                    }
                    else
                        Pop(a, word, c, 0.8 * size);
                    break;
                case "shot":
                    if ((int)b.Y == MyPair || ((int)b.X > 0 && (int)b.X == _m.Game.Net.MyId))
                        StartShot(word, size, (int)b.Y);
                    break;
            }
        }

        readonly List<(FxTween Tw, double Size)> _words = new List<(FxTween, double)>();

        /// <summary>look.gd pop_word, stacked: a word that would start on top of one still floating near it (a hero's
        /// colour call and the special's name pop together, 0.2 m apart) starts one line above it instead, so the call-outs
        /// never draw over each other.</summary>
        void Pop(Vec3 at, string word, Rgba c, double size)
        {
            _words.RemoveAll(w => w.Tw == null);
            float line = (float)(0.95 * size);
            for (int tries = 0; tries < 6; tries++)
            {
                bool moved = false;
                foreach (var (tw, sz) in _words)
                {
                    var p = tw.transform.position.ToGd();
                    float gap = Math.Max(line, (float)(0.95 * sz));
                    if (new Vec2(p.X - at.X, p.Z - at.Z).Length() < 4.0f * (float)Math.Max(size, sz) && Math.Abs(p.Y - at.Y) < gap)
                    {
                        at.Y = p.Y + gap;
                        moved = true;
                    }
                }
                if (!moved)
                    break;
            }
            var t = SentaiFx.PopWord(_root, at, word, c, size);
            var ft = t.GetComponent<FxTween>();
            if (ft != null)
                _words.Add((ft, size));
        }

        /// <summary>view.gd:106-128 _hit: hit-stop, shake, the FOV punch, a flash, an impact frame (big hits up close).</summary>
        void Hit(Vec3 at, int by, int victim, Rgba c, double s, string kind)
        {
            int me = _m.Game.Net.MyId;
            var cam = Camera.main;
            double d = cam != null ? Vector3.Distance(cam.transform.position, at.ToUnity()) : 0.0;
            bool big = BigKinds.Contains(kind);
            bool mine = by == me || victim == me;
            if (!mine && d > (big ? 60.0 : 22.0))
                return;
            double near = mine ? 1.0 : GdMath.Clamp(1.4 - d / (big ? 60.0 : 22.0), 0.3, 1.0);
            double hs = big ? 0.07 + 0.1 * s : 0.03 + 0.055 * s;
            Hitstop = Math.Max(Hitstop, Math.Min(hs * near, 0.42));
            Shake = Math.Max(Shake, (big ? 0.12 : 0.06) * s * near);
            FovKick = Math.Max(FovKick, (big ? 3.0 : 2.0) * s * near);
            NHitstop++;
            if (s >= 0.7)
                Ui.DoFlash(c, GdMath.Clamp(0.1 + 0.08 * s, 0.0, 0.4) * near);
            if (s >= 1.2)
            {
                var sp = cam != null ? (Vector2)cam.WorldToScreenPoint(at.ToUnity()) : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                if (cam == null || cam.WorldToScreenPoint(at.ToUnity()).z > 0)
                {
                    Ui.Impact(sp, c, s);
                    NImpact++;
                }
            }
        }

        void StartShot(string kind, double dur, int pair)
        {
            NShots++;
            if (kind == "clash")
            {
                Slow = 0.3;
                SlowT = dur * 0.8;
            }
            if (kind == "final")
                Ui.FinalCut(SR.Pal[pair % 2], SR.FinishAnim);
        }

        // ------------------------------------------------------------ every frame (view.gd:157-247)

        public int NProcess, KRows;
        public void Process(double dt)
        {
            NProcess++;
            if (_m.Cl != null) KRows = Math.Max(KRows, _m.Cl.K.Count);
            var cl = _m.Cl;
            Hitstop = Math.Max(0.0, Hitstop - dt);
            SlowT = Math.Max(0.0, SlowT - dt);
            if (SlowT <= 0.0)
                Slow = 1.0;
            double adt = Hitstop > 0.0 ? 0.0 : dt * Slow;
            AnimT += adt;
            Shake = Math.Max(0.0, Shake - dt * 1.6);
            FovKick = Math.Max(0.0, FovKick - dt * 14.0);
            int me = _m.Game.Net.MyId;
            FindPair(cl, me);
            Ui.Feed(cl, me, MyPhase);
            Ui.Hold = Hitstop > 0.0;
            Ui.Tick(dt);
            if (cl == null)
                return;
            SyncSounds(dt, me, cl);
            Hidden.Clear();
            bool play = cl.Ph == "play" || cl.Ph == "countdown";
            var seen = new HashSet<int>();
            foreach (var k in cl.K)
            {
                if (_m.PlayerOf(k.Pid) is not PlayerBody p || !play)
                    continue;
                seen.Add(k.Pid);
                Hidden.Add(k.Pid);
                DrawKaiju(k.Pid, p, k, dt, adt);
            }
            foreach (int pid in new List<int>(_k.Keys))
                if (!seen.Contains(pid))
                {
                    UnityEngine.Object.Destroy(_k[pid].Node.gameObject);
                    _k.Remove(pid);
                    Beam(pid, null, 0, 0);
                }
            for (int i = 0; i < cl.S.Count; i++)
            {
                var s = cl.S[i];
                if (s.St >= 1 && s.St <= 3 && play)
                {
                    DrawRobot(i, s, dt, adt);
                    foreach (int q in s.Slots)
                        if (q != 0) Hidden.Add(q);
                }
                else if (_r.TryGetValue(i, out var r))
                {
                    UnityEngine.Object.Destroy(r.Node.gameObject);
                    _r.Remove(i);
                }
            }
            foreach (int i in new List<int>(_r.Keys))
                if (i >= cl.S.Count)
                {
                    UnityEngine.Object.Destroy(_r[i].Node.gameObject);
                    _r.Remove(i);
                }
            foreach (int i in new List<int>(_busts.Keys))
                if (!_r.ContainsKey(i)) Buster(i, null, -1.0);
            foreach (var kv in _m.Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p) || !p.Valid)
                    continue;
                bool h = Hidden.Contains(kv.Key);
                for (int c = 0; c < p.transform.childCount; c++)
                {
                    var ch = p.transform.GetChild(c);
                    if (ch.name.StartsWith("look_", StringComparison.Ordinal))
                        ch.gameObject.SetActive(!h);
                }
                if (cl.H.TryGetValue(kv.Key, out var hd) && play)
                {
                    Suit(p, SR.Pal[hd.Sq % 2][hd.Ci], hd.Armed, hd.Max, hd.Charge);
                    HeroAnim(p, hd, h, dt);
                }
                else
                    Unsuit(kv.Key);
            }
            int want = 0;
            if (Hidden.Contains(me) && !SmallKaiju(cl, me))
                want = MyPhase >= 3 ? 2 : 1;
            if (want != CamMode && _m.Game.Rig is SmuckoDome.Game.Camera.CameraRig rig)
            {
                // view.gd:233-237: pull out while you're a giant or inside the robot (further for the final form)
                rig.DistMaxNow = want == 0 ? 16.0 : want == 1 ? 40.0 : 50.0;
                rig.Distance = (float)(want == 0 ? _m.CamDist : want == 1 ? 24.0 : 30.0);
            }
            CamMode = want;
            CameraShake();
            SkyTick(dt, play);
            bool robotOut = false;
            foreach (var s in cl.S)
                if (s.St >= 1 && s.St <= 3) robotOut = true;
            ThemeOn = robotOut && play;
        }

        void FindPair(SentaiStateMsg? cl, int me)
        {
            if (cl == null)
                return;
            int pair = cl.H.TryGetValue(me, out var hd) ? hd.Sq : 0;
            foreach (var k in cl.K)
                if (k.Pid == me) pair = k.Sq;
            MyPair = pair;
            int ph = 1;
            foreach (var k in cl.K)
                if (k.Sq == pair) ph = k.Phase;
            if (cl.K.Count > 0)
                MyPhase = ph;
        }

        static bool SmallKaiju(SentaiStateMsg cl, int pid)
        {
            foreach (var k in cl.K)
                if (k.Pid == pid) return k.St == 0;
            return false;
        }

        /// <summary>lerp_angle's shortest difference.</summary>
        static double Wrap(double d)
        {
            double t = (d + Math.PI) % (Math.PI * 2.0);
            if (t < 0) t += Math.PI * 2.0;
            return t - Math.PI;
        }

        static double Smooth(double a, double b, double x)
        {
            double t = GdMath.Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>view.gd:277-402 _draw_kaiju.</summary>
        void DrawKaiju(int pid, PlayerBody p, SentaiKaijuRow k, double dt, double adt)
        {
            int st = k.St, form = k.Form;
            bool rising = st == 5;
            double u = rising ? GdMath.Clamp(1.0 - k.T / SR.RiseT, 0.0, 1.0) : 0.0;
            int lookForm = form >= 2 || (rising && u > 0.5) ? 2 : 0;
            _k.TryGetValue(pid, out var km);
            if (km == null || km.Nm != k.Nm || km.Lf != lookForm)
            {
                Vec3 oldAt = km != null ? SentaiLook.World(km.Node) : Vec3.Zero;
                if (km != null)
                    UnityEngine.Object.Destroy(km.Node.gameObject);
                var kd = SR.Kaiju[k.Nm];
                var node = lookForm == 0 ? SentaiLook.Kaiju(_root, kd.Skin, kd.Belly, kd.Spikes) : SentaiLook.KaijuFinal(_root, kd.Skin, kd.Belly, kd.Spikes);
                if (km != null)
                {
                    node.position = oldAt.ToUnity();
                    if (lookForm == 2)
                        SentaiFx.Boom(_root, oldAt + new Vec3(0, 6, 0), new Rgba(0.95f, 0.25f, 0.7f), 6.0);
                }
                km = new KModel { Node = node, Nm = k.Nm, Lf = lookForm, Sw = km?.Sw ?? k.Sw, Br = k.Br };
                _k[pid] = km;
            }
            var n = km.Node;
            if (st != km.St)
            {
                if (st == 1) km.GT = 0.0;
                if (st == 4) SentaiFx.Boom(_root, SentaiLook.World(n) + new Vec3(0, 7, 0), new Rgba(1, 0.5f, 0.1f), 7.0);
                if (st == 5) km.Wreck = false;
                km.St = st;
            }
            if (km.Wind != k.Wind)
            {
                if (km.Wind == 1) km.SwT = 0.0;
                if (km.Wind == 2) km.BrT = 0.0;
                km.Wind = k.Wind;
            }
            if (st == 0 && k.Sw != km.Sw)
                km.SwT = -0.06;
            km.Sw = k.Sw;
            km.SwT += adt;
            km.BrT += adt;
            km.GT += adt;
            if (Hitstop > 0.0 && st != 0)
                return;
            var dp = p.DrawnPosition;   // (Interp.drawn_pos)
            var at = new Vec3(dp.X, 0, dp.Z);
            double scl = 1.0, yaw = k.Yaw, tilt = 0.0;
            if (st == 0)
            {
                at = dp - new Vec3(0, 0.85f, 0);
                var f = p.Forward;   // (Godot -vis.global_basis.z: the body walks along its -Z, the model's snout faces -Z: no half turn)
                yaw = Math.Atan2(-f.X, -f.Z);
                if (k.Air)
                    tilt = Math.Sin(AnimT * 9.0) * 0.6 - 0.4;
            }
            else if (st == 1)
                scl = 1.0 + (SR.GiantScale - 1.0) * Smooth(0.0, SR.GrowAnim, km.GT);
            else if (rising)
            {
                double down = Smooth(0.0, 0.25, u) * (1.0 - Smooth(0.6, 0.85, u));
                tilt = down * 1.35;
                at.Y = (float)(-down * 2.0);
                scl = SR.GiantScale + (SR.FinalScale - SR.GiantScale) * Smooth(0.55, 0.95, u);
                km.Wreck = km.Wreck || u > 0.25;
            }
            else
                scl = form >= 2 ? SR.FinalScale : SR.GiantScale;
            double moved = new Vec2(at.X - km.Last.X, at.Z - km.Last.Z).Length() / Math.Max(dt, 0.001);
            km.Last = at;
            KDraws++;
            km.Walk = GdMath.Lerp(km.Walk, GdMath.Clamp(moved / (st == 0 ? 5.0 : SR.GiantSpeed), 0.0, 1.0), 1.0 - Math.Exp(-8.0 * dt));
            double lift = 0, spin = 0, cock = 0, charge = 0;
            switch (k.Wind)
            {
                case 1: cock = k.WindP; break;
                case 2: charge = k.WindP * 0.7; break;
                case 3: lift = Math.Sin(GdMath.Clamp(k.WindP, 0.0, 1.0) * Math.PI * 0.5) * 0.45 * scl; break;
                case 4: charge = k.BeamA < -8.0 ? k.WindP : 1.0; break;
                case 5: spin = k.WindP * Math.PI * 2.0; break;
            }
            km.Spin = spin > 0.0 ? GdMath.Lerp(km.Spin, spin, 0.5) : 0.0;
            at.Y += (float)lift;
            WalkMax = Math.Max(WalkMax, km.Walk);
            n.gameObject.SetActive(st != 4);
            n.position = at.ToUnity();
            SentaiLook.SetRot(n, tilt, spin == 0.0 ? yaw : yaw + km.Spin, 0);
            n.localScale = Vector3.one * (float)scl;
            if ((st == 0 || st == 2) && km.Walk > 0.3 && k.Wind == 0)
            {
                int stp = (int)Math.Floor(AnimT * 7.0 / Math.PI);
                if (stp != km.Stp)
                    _m.CountSound("st_kaiju_step", at);
                km.Stp = stp;
            }
            double swt = km.SwT, raise = cock, follow = 0.0;
            if (swt < 0.0)
                raise = Math.Max(raise, 1.0 + swt / 0.06);
            else if (swt < 0.6)
            {
                raise = Math.Max(raise, 1.0 - Smooth(0.0, 0.12, swt));
                follow = Math.Sin(GdMath.Clamp(swt / 0.5, 0.0, 1.0) * Math.PI);
            }
            double breath = GdMath.Clamp(1.0 - Math.Abs(km.BrT - 0.3) / 0.4, 0.0, 1.0) + charge;
            SentaiLook.PoseKaiju(n, km.Walk, AnimT, raise, follow, breath, st == 3 ? 1.0 : 0.0);
            SentaiLook.GlowKaiju(n, charge, AnimT);
            if (k.BeamA > -8.0 && st == 2)
            {
                double y = yaw + k.BeamA;
                var dir = new Vec3((float)-Math.Sin(y), 0, (float)-Math.Cos(y));
                Beam(pid, SentaiLook.World(n) + new Vec3(0, (float)(2.3 * scl), 0) + dir * 2.0f, y, scl);
            }
            else
                Beam(pid, null, 0, 0);
        }

        void Beam(int pid, Vec3? from, double yaw, double scl)
        {
            _beams.TryGetValue(pid, out var b);
            if (from == null)
            {
                if (b != null) UnityEngine.Object.Destroy(b.gameObject);
                _beams.Remove(pid);
                return;
            }
            if (b == null)
            {
                b = SentaiLook.BreathBeam(_root, SR.BeamSweepR);
                _beams[pid] = b;
            }
            b.position = from.Value.ToUnity();
            SentaiLook.SetRot(b, -0.12, yaw, 0);
            b.localScale = Vector3.one * (float)((0.9 + 0.15 * Math.Sin(AnimT * 40.0)) * Math.Max(scl / 6.5, 0.8));
        }

        /// <summary>view.gd:424-464 _draw_robot.</summary>
        void DrawRobot(int i, SentaiSquadRow s, double dt, double adt)
        {
            int st = s.St;
            if (!_r.TryGetValue(i, out var r))
            {
                var cols = new Dictionary<string, Rgba>();
                for (int j = 0; j < SR.Slots.Length; j++)
                    cols[SR.Slots[j]] = SR.Pal[i % 2][j];
                var node = RobotRig.Build(_root, cols);
                r = new RModel { Node = node, Pos = s.Pos, Yaw = s.Face, Pc = new List<int>(s.Pcs), As = st == 1 ? 0.0 : SR.AssembleT,
                    Fl = st == 1 ? 0 : 6, Lk = st == 1 ? 0 : 6, Fan = st != 1 };
                _r[i] = r;
                SentaiFx.Boom(_root, s.Pos + new Vec3(0, 6, 0), new Rgba(0.3f, 0.8f, 1.0f), 4.0);
            }
            if (Hitstop > 0.0)
                return;
            r.Pos = Vec3.Lerp(r.Pos, s.Pos, (float)(1.0 - Math.Exp(-10.0 * dt)));
            r.Yaw = r.Yaw + Wrap(s.Face - r.Yaw) * (1.0 - Math.Exp(-10.0 * dt));
            r.Node.position = r.Pos.ToUnity();
            SentaiLook.SetRot(r.Node, 0, r.Yaw, 0);
            for (int j = 0; j < SR.Slots.Length && j < s.Pcs.Count; j++)
            {
                string slot = SR.Slots[j];
                if (j >= r.Pc.Count) r.Pc.Add(s.Pcs[j]);
                if (s.Pcs[j] != r.Pc[j])
                {
                    r.Pc[j] = s.Pcs[j];
                    r.Pt[slot] = 0.0;
                }
                r.Pt[slot] = (r.Pt.TryGetValue(slot, out var v) ? v : 9.0) + adt;
            }
            foreach (var (key, idx) in new[] { ("arm_r", 1), ("arm_l", 2) })
            {
                double want = idx < s.Blk.Count && s.Blk[idx] ? 1.0 : 0.0;
                double cur = r.Bl[key];
                double step = adt * (want > 0.5 ? 9.0 : 4.0);
                r.Bl[key] = Math.Abs(want - cur) <= step ? want : cur + Math.Sign(want - cur) * step;
            }
            r.As += adt;
            double assemble = GdMath.Clamp(r.As / SR.AssembleT, 0.0, 1.0);
            r.Fin = st == 3 ? r.Fin + adt : 0.0;
            double sp = s.Sup == 2 ? 1.0 : s.Sup == 1 ? s.SupP : 0.0;
            r.Mine = i == MyPair && CamMode > 0;
            RobotSounds(r, st, r.As / SR.AssembleT, s.Walk, s.Sup, sp);
            var d = new RobotPose { T = AnimT, Walk = s.Walk, Lean = s.Lean, Fwd = s.Fwd, FinT = st == 3 ? r.Fin : 0.0, Assemble = assemble,
                Sup = s.Sup > 0 ? sp : -1.0, Bust = s.BustT, Gauge = s.Gauge };
            foreach (var kv in r.Pt) d.Pt[kv.Key] = kv.Value;
            foreach (var kv in r.Bl) d.Block[kv.Key] = kv.Value;
            RobotRig.Pose(r.Node, d);
            Buster(i, r.Node, s.BustT);
        }

        void Buster(int i, Transform? robot, double bust)
        {
            _busts.TryGetValue(i, out var b);
            if (robot == null || bust < SR.BustWind)
            {
                if (b != null) UnityEngine.Object.Destroy(b.gameObject);
                _busts.Remove(i);
                return;
            }
            if (b == null)
            {
                b = RobotRig.BusterBeam(_root, SR.BustR);
                _busts[i] = b;
                Shake = Math.Max(Shake, 0.1);
            }
            var em = robot.Find("Body/Torso/Emblem");
            b.position = em.position;
            b.rotation = Quaternion.Euler(0, robot.rotation.eulerAngles.y, 0);
            double u = GdMath.Clamp((bust - SR.BustWind) / SR.BustT, 0.0, 1.0);
            double w = (0.6 + 0.5 * Math.Sin(Math.Min(u * 4.0, 1.0) * Math.PI * 0.5) - 0.5 * Smooth(0.8, 1.0, u)) * (1.0 + 0.08 * Math.Sin(AnimT * 50.0));
            b.localScale = new Vector3((float)w, (float)w, 1f);
        }

        /// <summary>view.gd:482-529 _robot_sounds (counted on the mode).</summary>
        void RobotSounds(RModel r, int st, double asm, double walk, int sup, double sp)
        {
            while (r.Fl < 6 && asm >= RobotRig.LimbFlyAt(r.Fl)) { _m.CountSound("st_limb_fly", r.Pos); r.Fl++; }
            while (r.Lk < 6 && asm >= RobotRig.LimbLockAt(r.Lk)) { _m.CountSound("st_limb_lock", r.Pos); r.Lk++; }
            if (!r.Fan && asm >= 1.05) { r.Fan = true; _m.CountSound("st_gattai_hit", r.Pos); }
            if (sup == 1 && !r.Sfl) { r.Sfl = true; _m.CountSound("st_limb_fly", r.Pos); }
            if (sup >= 1 && sp >= RobotRig.SuperLock && !r.Slk)
            {
                r.Slk = true;
                _m.CountSound("st_limb_lock", r.Pos);
                _m.CountSound("st_gattai_hit", r.Pos);
                SentaiFx.Boom(_root, r.Pos + new Vec3(0, 10, 0), new Rgba(1.0f, 0.8f, 0.3f), 3.0);
            }
            if (sup == 0) { r.Sfl = false; r.Slk = false; }
            if ((st == 2 || st == 3) && walk > 0.25)
            {
                int stp = (int)Math.Floor(AnimT * 3.2 / Math.PI);
                if (stp != r.Stp)
                {
                    _m.CountSound("st_robot_step", r.Pos);
                    if (r.Mine) Shake = Math.Max(Shake, 0.04);
                }
                r.Stp = stp;
            }
            if (st == 3)
            {
                if (r.Fs == 0 && r.Fin > 0.05) { r.Fs = 1; _m.CountSound("st_saber_shing", r.Pos); }
                else if (r.Fs == 1 && r.Fin >= RobotRig.FinSlash) { r.Fs = 2; _m.CountSound("st_slash", r.Pos); }
                else if (r.Fs == 2 && r.Fin >= RobotRig.FinFreeze)
                {
                    r.Fs = 3;
                    Ui.FreezeFrame(SR.FinishAnim - RobotRig.FinFreeze);
                    NImpact++;
                    Hitstop = Math.Max(Hitstop, SR.FinishAnim - RobotRig.FinFreeze - 0.05);
                }
            }
            else
                r.Fs = 0;
        }

        /// <summary>view.gd:533-563 _sync_sounds: the beat tick and the pip chimes for my squad's open window.</summary>
        void SyncSounds(double dt, int me, SentaiStateMsg cl)
        {
            if (!cl.H.TryGetValue(me, out var hd) || hd.Sq >= cl.S.Count || cl.S[hd.Sq].Open == 0)
            {
                BeatI = -1;
                LitN = 0;
                return;
            }
            var s = cl.S[hd.Sq];
            if (cl.Rt != _beatLastRt)
            {
                _beatLastRt = cl.Rt;
                _beatRt = cl.Rt;
            }
            else
                _beatRt += dt;
            double bt = Math.Max(0.2, cl.Bt > 0 ? cl.Bt : SR.Beat);
            int bi = (int)Math.Floor(_beatRt / bt);
            if (BeatI >= 0 && bi != BeatI)
                _m.CountSound("st_beat");
            BeatI = bi;
            int lit = 0;
            foreach (var pip in s.Pips)
                if (pip.In) lit++;
            if (lit > LitN)
                _m.CountSound("st_sync");
            LitN = lit;
        }

        /// <summary>view.gd:573-579 _sky.</summary>
        void SkyTick(double dt, bool play)
        {
            var want = Sky[Math.Clamp(play ? MyPhase : 1, 0, 3)];
            float k = 1f - Mathf.Exp(-1.5f * (float)dt);
            SkyCol = new Rgba(SkyCol.R + (want.R - SkyCol.R) * k, SkyCol.G + (want.G - SkyCol.G) * k, SkyCol.B + (want.B - SkyCol.B) * k, 1f);
            if (!Looks.Draws)
                return;
            foreach (var go in _m.SkyParts)
                if (go != null && go.GetComponentInChildren<Renderer>() is Renderer rr)
                    rr.material.color = new Color(SkyCol.R, SkyCol.G, SkyCol.B);
        }

        /// <summary>view.gd:582-632 _suit: helmet, belt and aura in the hero's colour; the aura spins with the special
        /// armed (bigger at MAX) and grows with a HEAVY charge.</summary>
        void Suit(PlayerBody p, Rgba c, bool armed, bool mx, double chg)
        {
            int pid = p.PeerId;
            string key = GdFormat.F("%.3f,%.3f,%.3f", (double)c.R, (double)c.G, (double)c.B);
            if (!_suited.TryGetValue(pid, out var cur) || cur.Key != key || cur.Helmet == null)
            {
                Unsuit(pid);
                var hel = SentaiLook.Helmet(p.transform, c);
                hel.localPosition = new Vector3(0, 0.63f, 0);
                var belt = SentaiLook.Belt(p.transform);
                belt.localPosition = new Vector3(0, -0.08f, 0);
                var aura = SentaiLook.Aura(p.transform, c);
                aura.localPosition = new Vector3(0, -0.85f, 0);
                cur = (key, hel, belt, aura);
                _suited[pid] = cur;
            }
            var au = cur.Aura;
            au.gameObject.SetActive(armed || chg >= 0.0);
            if (chg >= 0.0)
            {
                au.localRotation = Quaternion.Euler(0, -(float)(AnimT * (10.0 + 14.0 * chg)) * Mathf.Rad2Deg, 0);
                au.localScale = Vector3.one * (float)(0.55 + 0.9 * chg + (chg >= 1.0 ? 0.15 * Math.Sin(AnimT * 30.0) : 0.0));
            }
            else if (armed)
            {
                au.localRotation = Quaternion.Euler(0, -(float)(AnimT * 6.0) * Mathf.Rad2Deg, 0);
                au.localScale = Vector3.one * (float)((mx ? 1.5 : 1.0) + 0.08 * Math.Sin(AnimT * 12.0));
            }
        }

        /// <summary>view.gd:637-657 _hero_anim: the move animation (TODO-L2: the Kenney clips) and the invulnerable flicker.</summary>
        void HeroAnim(PlayerBody p, SentaiHeroRow hd, bool hidden, double dt)
        {
            int pid = p.PeerId;
            _mvSeen.TryGetValue(pid, out var st);
            if (hd.MvN != st.N)
                st = (hd.MvN, 0.0);
            st.T += dt;
            _mvSeen[pid] = st;
            if (hidden)
                return;
            bool flick = hd.Inv && (int)(AnimT * 30.0) % 3 == 0;
            for (int c = 0; c < p.transform.childCount; c++)
            {
                var ch = p.transform.GetChild(c);
                if (ch.name.StartsWith("look_", StringComparison.Ordinal))
                    ch.gameObject.SetActive(!flick);
            }
        }

        void Unsuit(int pid)
        {
            _mvSeen.Remove(pid);
            if (!_suited.TryGetValue(pid, out var cur))
                return;
            _suited.Remove(pid);
            foreach (var n in new[] { cur.Helmet, cur.Belt, cur.Aura })
                if (n != null) UnityEngine.Object.Destroy(n.gameObject);
        }

        public int SuitedCount => _suited.Count;
        public int KaijuLookForm(int pid) => _k.TryGetValue(pid, out var k) ? k.Lf : -1;
        public int KaijuModels => _k.Count;
        public int Robots => _r.Count;
        public Transform? KaijuNode(int pid) => _k.TryGetValue(pid, out var k) ? k.Node : null;
        public Transform? RobotNode(int i) => _r.TryGetValue(i, out var r) ? r.Node : null;

        /// <summary>view.gd:145-153 _camera: shake and the FOV punch only (hits you're in or near); the camera itself is the
        /// player's.</summary>
        void CameraShake()
        {
            if (!(_m.Game.Rig is SmuckoDome.Game.Camera.CameraRig rig))
                return;
            float j = (float)(Math.Min(Shake, 0.12) * (CamMode > 0 ? 4.0 : 2.0));
            rig.ExtraFov = -FovKick;
            rig.FocusOffset = new Vec3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f)) * j;
        }

        public void Cleanup()
        {
            // view.gd:694-701: the rig back to the player's own view
            if (_m.Game.Rig is SmuckoDome.Game.Camera.CameraRig rig)
            {
                if (CamMode > 0)
                {
                    rig.DistMaxNow = 16.0;
                    rig.Distance = 7.5f;
                }
                rig.FocusOffset = Vec3.Zero;
                rig.ExtraFov = 0.0;
            }
            foreach (var kv in _suited) foreach (var n in new[] { kv.Value.Helmet, kv.Value.Belt, kv.Value.Aura }) if (n != null) UnityEngine.Object.Destroy(n.gameObject);
            _suited.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
