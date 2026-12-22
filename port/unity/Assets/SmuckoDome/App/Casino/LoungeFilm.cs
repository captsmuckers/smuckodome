using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// <c>--lounge-film=SCRIPT</c> (a <c>--host --mode=lobby</c> run under its own Xvfb: tools/lounge_film.sh): the host's own player
    /// goes down to the casino and plays by a script, a picture at a time, with a mouse and a keyboard of its own whose moves,
    /// clicks and keys go through the Input System, the sampler, the camera and the casino's own aim-and-click, as a player's do
    /// (2026-12-21: the labs called the server's Enter / Press and never noticed that a player couldn't tell the jukebox worked, or
    /// that nobody drew the cigar). Script lines (casino room space, metres; # = a comment):
    /// <code>
    /// tp x,z [yaw]            stand there (yaw: where the view looks, degrees, 0 = north / -Z, 90 = west)
    /// wait S                  let S seconds go by
    /// hold KEY S              hold a key (w a s d space e ...)
    /// aim x,y,z               turn the view with the mouse until the crosshair is on that point (3 s at most)
    /// look DYAW DPITCH        turn the view by so many degrees
    /// click / rclick / key K  press and let go
    /// mouse DX DY S [l|r|k]   move the mouse by so many pixels over S seconds, a button held (l, r; k: left shift held)
    /// state NAME              log what I aim at, the prompt, chips, songs, cigar, sounds since the last state
    /// shot PATH.png           the window; shot PATH.png x,y,z,tx,ty,tz [fov] from there
    /// cam x,y,z,tx,ty,tz [fov] / cam off    pin the picture's camera (the aim stays mine)
    /// rec DIR / rec off       pictures at 30 a second (DIR/00000.jpg ...) and DIR/sound.wav (run without --mute)
    /// chips N / coins N       set my wallet
    /// buzz N                  how much I've had to drink (0..100)
    /// hud on|off
    /// </code>
    /// </summary>
    public sealed class LoungeFilm : MonoBehaviour
    {
        static string Arg => Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--lounge-film=", StringComparison.Ordinal)) ?? "";
        public static bool On => Arg != "";
        /// <summary><c>--lounge-live</c>: in real time, with the game's own ticks (also on a --join client: what a player's machine really
        /// plays), instead of a picture at a time.</summary>
        public static readonly bool Live = Array.IndexOf(Environment.GetCommandLineArgs(), "--lounge-live") >= 0;
        /// <summary><c>--lounge-desk=DIR</c>: a client's script has no hand on the server: its tp / in / drink lines go through files in DIR,
        /// which the host's film does for it.</summary>
        static readonly string Desk = (Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--lounge-desk=", StringComparison.Ordinal)) ?? "").Replace("--lounge-desk=", "");
        int _asks;

        GameSession _s = null!;
        Mouse _mouse = null!;
        Keyboard _kb = null!;
        (Vec3 At, Vec3 To, float Fov)? _pin;
        string? _rec;
        int _frame, _ch;
        List<float>? _wav;
        bool _hud = true, _draw;
        readonly Dictionary<string, int> _tally = new Dictionary<string, int>();

        public static void Attach(GameObject go, GameSession s)
        {
            var f = go.AddComponent<LoungeFilm>();
            f._s = s;
            if (!Live)
                Time.captureDeltaTime = 1f / 30f;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        CameraRig Rig => (CameraRig)_s.RigImpl!;
        Casino? C => (_s.Mode as LobbyMode)?.Casino;
        PlayerBody? Me => _s.PlayersByPeer.TryGetValue(_s.Net.MyId, out var p) ? p as PlayerBody : null;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (_pin is not { } p || _s.RigImpl == null || cam != Rig.Cam)
                return;
            var at = L.At(p.At).ToUnity();
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(L.At(p.To).ToUnity() - at, Vector3.up));
            cam.fieldOfView = p.Fov;
        }

        static double D(string x) => double.Parse(x, CultureInfo.InvariantCulture);
        static float[] F(string x) => Array.ConvertAll(x.Split(','), y => (float)D(y));

        IEnumerator Start()
        {
            _mouse = InputSystem.AddDevice<Mouse>("film mouse");
            _kb = InputSystem.AddDevice<Keyboard>("film keys");
            while (_s.Mode == null || Me == null || !Me.Valid)
                yield return Step();
            for (int i = 0; i < 30; i++)
                yield return Step();
            if (_s.IsServer)
                (_s.Mode as LobbyMode)!.Area!.GoIn(Me!);
            else
                yield return Ask("in");
            while (C == null)
                yield return Step();
            yield return Wait(2.0);
            yield return Click(false);   // (the first click takes the mouse)
            Debug.Log("LoungeFilm: focus " + Application.isFocused + ", cursor " + Cursor.lockState + ", music clips " + Resources.LoadAll<AudioClip>("Audio/music").Length);
            foreach (var raw in File.ReadAllLines(Arg.Substring("--lounge-film=".Length)))
            {
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0 || p[0].StartsWith("#", StringComparison.Ordinal))
                    continue;
                yield return Do(p);
            }
            Debug.Log("LoungeFilm: done");
            Application.Quit(0);
        }

        IEnumerator Do(string[] p)
        {
            switch (p[0])
            {
                case "tp":
                {
                    if (!_s.IsServer)
                    {
                        yield return Ask("tp " + p[1]);
                        if (p.Length > 2)
                            Rig.Yaw = (float)(D(p[2]) * Math.PI / 180.0);
                        yield return Wait(0.8);
                        break;
                    }
                    var a = F(p[1]);
                    (_s.Mode as LobbyMode)!.Respawn(Me!, L.At(new Vec3(a[0], 1.0f, a[1])));
                    if (p.Length > 2)
                        Rig.Yaw = (float)(D(p[2]) * Math.PI / 180.0);
                    yield return Wait(0.6);
                    break;
                }
                case "seat": yield return Seat(int.Parse(p[1]), p.Length > 2 ? D(p[2]) : 0.1); break;
                case "table":   // table TID x,z: from there, into the nearest place of that table with a click, out with {jump}
                {
                    var sp = PinballTable.StandPos() - L.C;
                    yield return Do(new[] { "tp", p[1] == "pinball" ? sp.X.ToString("0.00", CultureInfo.InvariantCulture) + "," + sp.Z.ToString("0.00", CultureInfo.InvariantCulture) : p[2] });
                    yield return Wait(1.2);
                    string near = "";
                    float nd = float.MaxValue;
                    foreach (var kv in C!.Btn.PlayZones)
                        if (kv.Key.StartsWith(p[1] + "|", StringComparison.Ordinal) && Vec3.Distance(kv.Value, Me!.Position) < nd)
                            (near, nd) = (kv.Key, Vec3.Distance(kv.Value, Me.Position));
                    if (near == "") { Debug.Log("LoungeFilm: no place at " + p[1]); break; }
                    yield return Aim(C.Btn.PlayZones[near]);
                    Mark(near + ": sit (hover " + C.Btn.Hover + ")");
                    yield return Click(false);
                    yield return Wait(1.6);
                    Debug.Log("LoungeFilm: in " + C.Btn.At);
                    if (p.Length > 3)
                    {
                        // (a machine that seats you when a game starts: this button does it)
                        yield return Aim(C.Btn.PosOf(p[1] + "|" + p[3]));
                        Mark(near + ": press " + p[3] + " (hover " + C.Btn.Hover + ")");
                        yield return Click(false);
                        yield return Wait(2.0);
                        Debug.Log("LoungeFilm: seated in [" + C.Me.SeatTid + "]");
                    }
                    Mark(near + ": stand");
                    yield return Do(new[] { "key", "Space" });
                    yield return Wait(1.6);
                    Mark(near + ": over");
                    break;
                }
                case "ride": yield return Ride(p[1]); break;
                case "drink":   // drink I [EID kept]: a full DRINKS[I] in my hands
                    if (_s.IsServer) Serve(Me!, "drink " + p[1]);
                    else yield return Ask("drink " + p[1]);
                    yield return Wait(0.6);
                    break;
                case "mark": Debug.Log("LoungeFilm: mark " + string.Join(" ", p, 1, p.Length - 1) + " t " + Time.realtimeSinceStartupAsDouble.ToString("0.00", CultureInfo.InvariantCulture)); break;
                case "wait": yield return Wait(D(p[1])); break;
                case "hold":
                    InputSystem.QueueStateEvent(_kb, new KeyboardState(KeyOf(p[1])));
                    yield return Wait(D(p[2]));
                    InputSystem.QueueStateEvent(_kb, new KeyboardState());
                    yield return Step();
                    break;
                case "key":
                    InputSystem.QueueStateEvent(_kb, new KeyboardState(KeyOf(p[1])));
                    yield return Wait(0.1);
                    InputSystem.QueueStateEvent(_kb, new KeyboardState());
                    yield return Step();
                    break;
                case "click": yield return Click(false); break;
                case "rclick": yield return Click(true); break;
                case "pot": yield return Pot(p.Length > 1 ? D(p[1]) : 0.45); break;
                case "mouse":
                {
                    int n = Math.Max(1, (int)Math.Round(D(p[3]) * 30.0));
                    string b = p.Length > 4 ? p[4] : "";
                    if (b.Contains("k"))
                        InputSystem.QueueStateEvent(_kb, new KeyboardState(Key.LeftShift));
                    for (int i = 0; i < n; i++)
                    {
                        var st = new MouseState { delta = new Vector2((float)D(p[1]) / n, (float)D(p[2]) / n) };
                        if (b.Contains("l")) st = st.WithButton(MouseButton.Left);
                        if (b.Contains("r")) st = st.WithButton(MouseButton.Right);
                        InputSystem.QueueStateEvent(_mouse, st);
                        yield return Step();
                    }
                    if (b.EndsWith("+", StringComparison.Ordinal))
                        break;   // (the button stays down for the next move)
                    InputSystem.QueueStateEvent(_mouse, new MouseState());
                    if (b.Contains("k"))
                        InputSystem.QueueStateEvent(_kb, new KeyboardState());
                    yield return Step();
                    break;
                }
                case "aim": { var a = F(p[1]); yield return Aim(L.At(new Vec3(a[0], a[1], a[2]))); break; }
                case "look": yield return Look((float)D(p[1]), (float)D(p[2])); break;
                case "state": State(p[1]); break;
                case "say": _s.Chat.Say(_s.Net.MyId, string.Join(" ", p, 1, p.Length - 1), false); break;   // (host: a chat line of mine)
                case "nap": C!.Bar.Buzz[_s.Net.MyId] = 100.0; break;   // (host: one too many)
                case "remark":   // (host: her word on that moment now, unless she's having one: Miss, Scratch, Win ...; "darts" after it: at the board)
                {
                    var m = (SmuckoDome.Core.Casino.LoungeMoment)Enum.Parse(typeof(SmuckoDome.Core.Casino.LoungeMoment), p[1]);
                    int was = C!.Voice.Remarks;
                    for (int i = 0; i < 900 && C.Voice.Remarks == was && C.Bar.Talk.OnLeft <= 0; i++) { yield return Step(); C.Voice.Tick(60); C.Voice.Offer(_s.Net.MyId, m, p.Length > 2 && p[2] == "darts"); }
                    Debug.Log("LoungeFilm: remark " + (C.Voice.Remarks > was ? C.Voice.Last!.No + " " + C.Voice.Last.Text : "none") + " frame " + _frame);
                    break;
                }
                case "gaze":   // (LILITH'S face against the way to my head, every 0.25 s for so long)
                {
                    var her = SmuckoDome.Game.Entities.Lilith.Current!;
                    object? Of(string f) => typeof(SmuckoDome.Game.Entities.Lilith).GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(her);
                    for (double t = 0; t < D(p[1]); t += 0.25)
                    {
                        var head = (Transform)Of("_head")!;
                        var face = head.rotation * (Vector3)Of("_faceAxis")!;
                        var to = (Me!.Position + new Vec3(0, 0.66f, 0)).ToUnity() - head.position;
                        var fw = her.transform.forward;
                        Debug.Log("LoungeFilm: gaze t " + t.ToString("0.00") + " off " + Vector3.Angle(Vector3.ProjectOnPlane(face, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up)).ToString("0") + " he stands at "
                            + Vector3.SignedAngle(Vector3.ProjectOnPlane(fw, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up).ToString("0") + " gesture [" + Of("_oneShot") + "] speaking " + her.Speaking);
                        yield return Wait(0.25);
                    }
                    break;
                }
                case "voice":
                {
                    var t = C!.Bar.Talk;
                    var her = SmuckoDome.Game.Entities.Lilith.Current;
                    var mix = her != null ? LilithVoiceMix.On(her) : null;
                    Debug.Log("LoungeFilm: voice " + p[1] + " frame " + _frame + " left " + t.OnLeft.ToString("0.00") + " fading " + t.Fading + " waiting " + t.InLine + " last \"" + t.LastSay + "\" gain "
                        + (mix != null ? mix.Gain.ToString("0.00") : "-") + " walls " + (mix != null ? mix.Walls.ToString("0.00") : "-") + " volume " + (mix?.Source != null ? mix.Source.volume.ToString("0.000") + (mix.Source.isPlaying ? "" : " (off)") : "-") + " orders " + t.Orders);
                    break;
                }
                case "cam":
                {
                    if (p[1] == "off") { _pin = null; break; }
                    var a = F(p[1]);
                    _pin = (new Vec3(a[0], a[1], a[2]), new Vec3(a[3], a[4], a[5]), p.Length > 2 ? (float)D(p[2]) : 60f);
                    break;
                }
                case "shot":
                {
                    var keep = _pin;
                    if (p.Length > 2) { var a = F(p[2]); _pin = (new Vec3(a[0], a[1], a[2]), new Vec3(a[3], a[4], a[5]), p.Length > 3 ? (float)D(p[3]) : 60f); }
                    _draw = true;
                    for (int i = 0; i < 4; i++)
                        yield return Step();
                    yield return new WaitForEndOfFrame();
                    Save(p[1], false);
                    _draw = false;
                    _pin = keep;
                    Debug.Log("LoungeFilm: " + p[1]);
                    break;
                }
                case "rec":
                    if (p[1] != "off") { _rec = p[1]; Directory.CreateDirectory(_rec); _frame = 0; yield return Wait(0.1); _frame = 0; Sound(false); }
                    else { Sound(true); Debug.Log("LoungeFilm: " + _rec + ", " + _frame + " frames"); _rec = null; }
                    break;
                case "chips": C!.WalletOf(_s.Net.MyId)!.Chips = (long)D(p[1]); break;
                case "buzz": C!.Bar.Buzz[_s.Net.MyId] = D(p[1]); break;   // (how drunk I am, 0..100)
                case "coins": C!.WalletOf(_s.Net.MyId)!.Coins = (long)D(p[1]); break;
                case "hud": _hud = p[1] == "on"; break;
                default: Debug.Log("LoungeFilm: what is \"" + p[0] + "\"?"); break;
            }
        }

        void Mark(string what) => Debug.Log("LoungeFilm: mark " + what + " t " + Time.realtimeSinceStartupAsDouble.ToString("0.00", CultureInfo.InvariantCulture));

        /// <summary>Walk up to a lounge seat, sit with a click held for `press` s, stand up with {jump}.</summary>
        IEnumerator Seat(int i, double press)
        {
            var s = LoungeTable.Seats()[i];
            var stand = s.At + s.Out;
            yield return Do(new[] { "tp", stand.X.ToString("0.00", CultureInfo.InvariantCulture) + "," + stand.Z.ToString("0.00", CultureInfo.InvariantCulture) });
            yield return Wait(1.2);
            yield return Aim(L.At(s.At) + Vec3.UnitY * 0.45f);
            string kind = s.Kind + " " + i;
            Mark(kind + ": sit");
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Wait(press);
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Wait(1.6);
            Debug.Log("LoungeFilm: seated in [" + C!.Me.SeatTid + " " + C.Me.SeatIdx + "]");
            Mark(kind + ": stand");
            yield return Do(new[] { "key", "Space" });
            yield return Wait(1.6);
            Mark(kind + ": over");
        }

        /// <summary>The yard's vehicle of this kind: in with {use}, out with {use}.</summary>
        IEnumerator Ride(string kind)
        {
            if (_s.IsServer) Serve(Me!, "beside " + kind);
            else yield return Ask("beside " + kind);
            yield return Wait(1.5);
            foreach (var e in new List<IEntity>(Ents()))
                if (e is VehicleBody v && v.Valid && v.VehicleKind == kind)
                {
                    yield return Aim(v.Position + Vec3.UnitY * 0.2f);
                    break;
                }
            Mark(kind + ": sit");
            yield return Do(new[] { "key", "E" });
            yield return Wait(1.6);
            Debug.Log("LoungeFilm: riding [" + (Me!.NetFlags & 16) + "]");
            Mark(kind + ": stand");
            yield return Do(new[] { "key", "E" });
            yield return Wait(1.6);
            Mark(kind + ": over");
        }

        /// <summary>A client's line for the host's film: written, then gone once it's done.</summary>
        IEnumerator Ask(string what)
        {
            string f = Path.Combine(Desk, _s.Net.MyId + "_" + ++_asks);
            File.WriteAllText(f + ".tmp", _s.Net.MyId + " " + what);
            File.Move(f + ".tmp", f + ".ask");
            while (File.Exists(f + ".ask"))
                yield return Step();
        }

        void Update()
        {
            if (Desk == "" || !_s.IsServer || !(_s.Mode is LobbyMode))
                return;
            foreach (var f in Directory.GetFiles(Desk, "*.ask"))
            {
                var t = File.ReadAllText(f).Split(new[] { ' ' }, 2);
                if (!_s.PlayersByPeer.TryGetValue(int.Parse(t[0]), out var p) || !(p is PlayerBody pb))
                    continue;
                Serve(pb, t[1]);
                File.Delete(f);
            }
        }

        IEnumerable<IEntity> Ents()
        {
            foreach (var kv in _s.Entities)
                if (kv.Value != null)
                    yield return kv.Value;
        }

        /// <summary>The server's hand for a script line.</summary>
        void Serve(PlayerBody p, string line)
        {
            var y = (_s.Mode as LobbyMode)!;
            var a = line.Split(' ');
            if (a[0] == "in")
                y.Area!.GoIn(p);
            else if (a[0] == "tp")
                y.Respawn(p, L.At(new Vec3(F(a[1])[0], 1.0f, F(a[1])[1])));
            else if (a[0] == "drink")
                y.Casino!.Bar.LabMug(p, int.Parse(a[1]));
            else if (a[0] == "beside")
            {
                if (y.Area!.Zones.ContainsKey(p.PeerId))
                    y.Area.GoOut(p);
                foreach (var e in new List<IEntity>(Ents()))
                    if (e is VehicleBody v && v.Valid && v.VehicleKind == a[1])
                    {
                        y.Respawn(p, v.Position + new Vec3(0, 0.6f, 1.6f));
                        break;
                    }
            }
        }

        IEnumerator Pot(double pull)
        {
            var t = C!.Pool;
            double bx = 0, by = 1, best = -1;
            foreach (double side in new[] { 0.0 })
                for (int b = 1; b < SmuckoDome.Core.Casino.PoolSim.N; b++)
                    foreach (var q in SmuckoDome.Core.Casino.PoolTableShape.Pockets)
                    {
                        var c = t.C.Sim;
                        if (!c.On[b])
                            continue;
                        double ux = q.X - c.X[b], uy = q.Y - c.Y[b], l = Math.Sqrt(ux * ux + uy * uy), r2 = 2 * SmuckoDome.Core.Casino.PoolTableShape.R;
                        double gx = c.X[b] - ux / l * r2 - c.X[0], gy = c.Y[b] - uy / l * r2 - c.Y[0], g = Math.Sqrt(gx * gx + gy * gy);
                        if (g < 0.1 || (gx * ux + gy * uy) / (g * l) < 0.35)
                            continue;
                        var s = new SmuckoDome.Core.Casino.PoolSim();
                        s.Unpack(c.Pack());
                        s.Strike(SmuckoDome.Core.Casino.PoolShot.Unpack(new SmuckoDome.Core.Casino.PoolShot { Dx = gx, Dy = gy, Speed = PoolTable.SpeedOf(pull) }.Pack()));
                        s.Run();
                        double v = s.On[b] || !s.On[0] ? -1 : 1 + (gx * ux + gy * uy) / (g * l) + Math.Min(1.0, g);
                        if (v > best) { best = v; bx = gx / g; by = gy / g; }
                    }
            Debug.Log("LoungeFilm: pot " + (best > 0) + " " + bx.ToString("0.000") + "," + by.ToString("0.000"));
            for (int i = 0; i < 400; i++)
            {
                var (ax, ay) = t.AimDir;
                double off = Math.Atan2(ax * by - ay * bx, ax * bx + ay * by) * 180.0 / Math.PI;   // (anticlockwise: to the left)
                if (Math.Abs(off) < 0.01)
                    break;
                bool fine = Math.Abs(off) < 1.0;
                double px = -off / (fine ? 0.012 : 0.09);
                px = Math.Sign(px) * Math.Min(Math.Abs(px) * (fine ? 0.35 : 0.2) + 0.3, fine ? 8 : 26);
                InputSystem.QueueStateEvent(_kb, fine ? new KeyboardState(Key.LeftShift) : new KeyboardState());
                InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2((float)px, 0) });
                yield return Step();
            }
            InputSystem.QueueStateEvent(_kb, new KeyboardState());
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Wait(0.8);
            float d = (float)(pull / 0.0036);
            yield return Do(new[] { "mouse", "0", (-d * 0.6f).ToString(CultureInfo.InvariantCulture), "0.5", "l+" });
            yield return Do(new[] { "mouse", "0", (d * 0.35f).ToString(CultureInfo.InvariantCulture), "0.9", "l+" });
            yield return Do(new[] { "mouse", "0", (-d * 0.75f).ToString(CultureInfo.InvariantCulture), "0.6", "l+" });
            yield return Do(new[] { "mouse", "0", "300", "0.1", "l" });
        }

        static Key KeyOf(string n) => (Key)Enum.Parse(typeof(Key), n, true);

        IEnumerator Wait(double s)
        {
            if (Live)
            {
                for (double t1 = Time.realtimeSinceStartupAsDouble + s; Time.realtimeSinceStartupAsDouble < t1;)
                    yield return Step();
                yield break;
            }
            for (int i = 0; i < Math.Max(1, (int)Math.Round(s * 30.0)); i++)
                yield return Step();
        }

        IEnumerator Click(bool right)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(right ? MouseButton.Right : MouseButton.Left));
            for (int i = 0; i < 3; i++)
                yield return Step();
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Step();
        }

        void MouseBy(float dyawDeg, float dpitchDeg) =>
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(-dyawDeg / (float)Rig.Sens, dpitchDeg * (Rig.InvertY ? -1f : 1f) / (float)Rig.Sens) });

        IEnumerator Look(float dyaw, float dpitch)
        {
            int n = Math.Max(1, (int)(Math.Max(Math.Abs(dyaw), Math.Abs(dpitch)) / 3f));
            for (int i = 0; i < n; i++)
            {
                MouseBy(dyaw / n, dpitch / n);
                yield return Step();
            }
        }

        IEnumerator Aim(Vec3 at)
        {
            float err = 0f;
            for (int i = 0; i < 90; i++)
            {
                var d = Vec3.Normalize(at - Rig.CamPosition);
                float yaw = Mathf.Atan2(-d.X, -d.Z) * Mathf.Rad2Deg, pitch = Mathf.Asin(d.Y) * Mathf.Rad2Deg;
                float dy = Mathf.DeltaAngle(Rig.Yaw * Mathf.Rad2Deg, yaw), dp = pitch - Rig.PitchDeg;
                err = Mathf.Abs(dy) + Mathf.Abs(dp);
                if (err < 0.4f)
                    break;
                float k = Mathf.Min(0.3f, 5f / Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(dy), Mathf.Abs(dp))));
                if (err < 2f) k = 0.8f;
                MouseBy(dy * k, dp * k);
                yield return Step();
                yield return Step();   // (the view follows a frame later)
            }
            Debug.Log("LoungeFilm: aim " + (at - L.C) + " off by " + err.ToString("0.0") + " deg, pitch " + Rig.PitchDeg.ToString("0"));
        }

        void State(string name)
        {
            var c = C;
            if (c == null || Me == null)
            {
                Debug.Log("LoungeFilm: state " + name + ": no casino");
                return;
            }
            var snd = new List<string>();
            foreach (var kv in AudioSystem.Tally)
            {
                int n = kv.Value - (_tally.TryGetValue(kv.Key, out var was) ? was : 0);
                if (n > 0)
                    snd.Add(kv.Key + "x" + n);
                _tally[kv.Key] = kv.Value;
            }
            var w = c.WalletOf(_s.Net.MyId);
            var pt = c.Pool;
            Debug.Log("LoungeFilm: pool " + pt.V.Stage + " mine " + pt.Mine + " shot " + pt.CShot + " playing " + pt.Playing + " placing " + pt.Placing + " pull " + pt.Pull.ToString("0.00") + " aim " + pt.AimDir + " cue ball " + pt.C.Sim.X[0].ToString("0.00") + "," + pt.C.Sim.Y[0].ToString("0.00")
                + " tip " + pt.Tip + " on " + pt.C.Left(1) + "/" + pt.C.Left(2) + "/" + pt.C.Left(3) + " played " + pt.Played + " wrong " + pt.Wrong + " cam " + c.CamBy + " focus " + c.Focus?.Key);
            var card = c.Btn.HoverCard(false);
            var cig = (CigarsTable)c.Tables[CigarsTable.Tid];
            var dt = c.Darts;
            Debug.Log("LoungeFilm: darts " + dt.V.Stage + " mine " + dt.Mine + " left " + dt.C.Left[0] + " aim " + dt.AimAt + " drawn " + dt.Drawn.ToString("0.00") + " my throw " + dt.MyThrow + " last " + dt.LastDart + " buzz " + dt.Buzz);
            Debug.Log("LoungeFilm: state " + name + ": at " + (Me.Position - L.C).ToString("0.00") + " hover [" + c.Btn.Hover + "] prompt [" + (card?.Name ?? "-") + " / " + (card?.Chip ?? "-") + "] in " + (c.Btn.At?.ToString() ?? "-")
                + " nope [" + (c.Btn.LastNope?.Why ?? "") + "] seat [" + c.Me.SeatTid + "] chips " + w?.Chips + " coins " + w?.Coins + " songs " + c.Lounge.Songs + "/" + c.Lounge.LoungeSongs + " playing [" + AudioSystem.NowPlaying
                + "] cigar " + (cig.MyLeft() > 0.0 ? "lit, puffs " + cig.Puffs : "none") + " sounds " + string.Join(" ", snd));
        }

        /// <summary>One picture's time: two ticks of the game, then the next frame.</summary>
        object? Step()
        {
            if (_pin is { } pn)
            {
                var at = L.At(pn.At).ToUnity();
                SmuckoDome.Game.World.ShotCam.PinAt(at, Quaternion.LookRotation(L.At(pn.To).ToUnity() - at, Vector3.up), pn.Fov);   // (the mirrors look from there too)
            }
            else
                SmuckoDome.Game.World.ShotCam.PinAt(null, Quaternion.identity, 0f);
            if (!Live)
            {
                _s.Tick();
                _s.Tick();
            }
            if (_s.RigImpl != null)
            {
                Rig.Cam.cullingMask = _draw || _rec != null ? (_pin == null && C is Casino hc && hc.SelfHidden ? ~(1 << Casino.SelfLayer) : ~0) : 0;   // (my own body off my own eyes, as a player sees it)
                foreach (var d in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                    if (d.rootVisualElement != null)
                        d.rootVisualElement.style.display = _hud ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
            }
            return _rec != null ? Picture() : null;
        }

        IEnumerator Picture()
        {
            yield return new WaitForEndOfFrame();
            if (_rec != null)
            {
                Save(Path.Combine(_rec, _frame++.ToString("D5", CultureInfo.InvariantCulture) + ".jpg"), true);
                Sound(false);
            }
            yield return null;
        }

        void Save(string path, bool jpg)
        {
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, jpg ? ImageConversion.EncodeToJPG(tex, 93) : ImageConversion.EncodeToPNG(tex));
            Destroy(tex);
        }

        /// <summary>The clip's sound: Unity's mix for exactly each picture's 1/30 s (as KartFilm's).</summary>
        void Sound(bool end)
        {
            if (_wav == null)
            {
                _ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                if (!AudioRenderer.Start())
                    Debug.Log("LoungeFilm: no sound");
                _wav = new List<float>();
            }
            int n = AudioRenderer.GetSampleCountForCaptureFrame() * _ch;
            using (var b = new Unity.Collections.NativeArray<float>(Math.Max(n, 1), Unity.Collections.Allocator.Temp))
                if (n > 0 && AudioRenderer.Render(b))
                    for (int i = 0; i < n; i++)
                        _wav.Add(b[i]);
            if (!end)
                return;
            AudioRenderer.Stop();
            using var w = new BinaryWriter(File.Create(Path.Combine(_rec!, "sound.wav")));
            int rate = AudioSettings.outputSampleRate, bytes = _wav.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)_ch); w.Write(rate); w.Write(rate * _ch * 2); w.Write((short)(_ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float x in _wav)
                w.Write((short)(Mathf.Clamp(x, -1f, 1f) * 32767f));
            _wav = null;
        }
    }
}
