using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// Kart pictures and clips at moments of the race clock (a dev tool, tools/kart_film.sh): <c>--host --mode=kart
    /// --track=ID --kart-film=SCRIPT</c>. The host's kart races on CPU autopilot against seven more; the game is stepped by
    /// hand, two ticks a frame, however long a frame takes to draw, so a machine without a GPU makes the same smooth
    /// clip as a fast one, and between pictures nothing is drawn. SCRIPT, a line each, in order of time (Godot metres):
    /// <code>
    /// shot PATH.png T x,y,z,tx,ty,tz [fov]    the picture from there at race time T (several may share a T)
    /// shot PATH.png T chase                   the game's own chase camera
    /// clip DIR T0 T1                          a chase-camera picture for every 1/30 s: DIR/00000.jpg ..., and the game's sound
    ///                                         in step with them, DIR/sound.wav (run without --mute; no sound device needed)
    /// clip DIR T0 T1 x,y,z,tx,ty,tz [x,y,z,tx,ty,tz] [fov]    the same from there, or moving from the first to the second
    /// shot PATH.png T kart K x,y,z,tx,ty,tz [fov]   from there seen from kart K (0 = mine; its own right, up, behind)
    /// shot PATH.png T lilith x,y,z,tx,ty,tz [fov]   from there seen from Lilith's kart; so may a clip: clip DIR T0 T1 lilith (or kart K) x,y,z,tx,ty,tz
    /// shot PATH.png T row N BACK,LAT,UP [fov]       hook row N of this race (0 = the first), from BACK m before it, LAT right, UP high
    /// do T give K ITEM [AMMO] / use K [back] / place K S LAT [SPEED] / disarm K / spin K / bots on|off / hooks off / cost / weight / watch PLACE / arm ID,ID,... / truck S
    ///                                         a scene set by hand: S metres round the lap, LAT right of the middle; bots off =
    ///                                         the CPUs use nothing by themselves (KartItems)
    ///                                         ("do" lines after a clip's, timed before its end, happen in it)
    /// hud on|off                              the screen's text from here on (off at first)
    /// (a T below 0 is on the grid, before the lights go green: -2 the red comes on, -1 the yellow; it starts at -3.5)
    /// </code>
    /// </summary>
    [DefaultExecutionOrder(20000)]
    public sealed class KartFilm : MonoBehaviour
    {
        public static bool On => Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-film=", StringComparison.Ordinal));

        sealed class Item { public string Path = ""; public double T, T1 = -1.0; public (Vec3 At, Vec3 To, float Fov)? Pin, End; public bool? Hud; public double From; public int Kart = -1, Row = -1; public string[]? Do; }

        GameSession _s = null!;
        CameraRig _rig = null!;
        readonly List<Item> _items = new List<Item>();
        int _i, _frame;
        Item? _pinned;
        bool _hud, _busy;

        public static void Attach(GameObject go, GameSession s)
        {
            var f = go.AddComponent<KartFilm>();
            f._s = s;
            Modes.Kart.Tracks.TrackView.AtOnce = true;
            string lab = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-lab=", StringComparison.Ordinal)) ?? "--kart-lab=kart";
            KartRaceMode.LabOverride = lab.Substring(11);   // (--kart-lab=kart16: sixteen of them)
            string path = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-film=", StringComparison.Ordinal))!.Substring(12);
            double D(string x) => double.Parse(x, CultureInfo.InvariantCulture);
            foreach (var raw in File.ReadAllLines(path))
            {
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2 || p[0].StartsWith("#", StringComparison.Ordinal))
                    continue;
                if (p[0] == "hud")
                    f._items.Add(new Item { Hud = p[1] == "on" });
                else if (p[0] == "do")
                    f._items.Add(new Item { T = D(p[1]), Do = p });
                else if (p[0] == "clip")
                {
                    var it = new Item { Path = p[1], T = D(p[2]), T1 = D(p[3]), From = D(p[2]) };
                    float fov = 62f;
                    var pins = new List<float[]>();
                    for (int i = 4; i < p.Length; i++)
                        if (p[i] == "lilith")
                            it.Kart = Hers;
                        else if (p[i] == "kart")
                            it.Kart = int.Parse(p[++i]);
                        else if (p[i].Contains(","))
                            pins.Add(Array.ConvertAll(p[i].Split(','), x => (float)D(x)));
                        else
                            fov = (float)D(p[i]);
                    (Vec3, Vec3, float) At(float[] c) => (new Vec3(c[0], c[1], c[2]), new Vec3(c[3], c[4], c[5]), fov);
                    if (pins.Count > 0) it.Pin = At(pins[0]);
                    if (pins.Count > 1) it.End = At(pins[1]);
                    f._items.Add(it);
                }
                else if (p[3] == "chase")
                    f._items.Add(new Item { Path = p[1], T = D(p[2]) });
                else
                {
                    if (p[3] == "row")
                    {
                        var q = Array.ConvertAll(p[5].Split(','), x => (float)D(x));
                        f._items.Add(new Item { Path = p[1], T = D(p[2]), Row = int.Parse(p[4]), Pin = (new Vec3(q[0], q[1], q[2]), default, p.Length > 6 ? (float)D(p[6]) : 62f) });
                        continue;
                    }
                    int k = p[3] == "kart" ? 5 : p[3] == "lilith" ? 4 : 3;
                    var c = Array.ConvertAll(p[k].Split(','), x => (float)D(x));
                    f._items.Add(new Item { Path = p[1], T = D(p[2]), Pin = (new Vec3(c[0], c[1], c[2]), new Vec3(c[3], c[4], c[5]), p.Length > k + 1 ? (float)D(p[k + 1]) : 62f), Kart = k == 5 ? int.Parse(p[4]) : k == 4 ? Hers : -1 });
                }
            }
            Time.captureDeltaTime = 1f / 30f;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (_rig == null || cam != _rig.Cam || Where() is not { } w)
                return;
            cam.transform.SetPositionAndRotation(w.At, w.Rot);
            cam.fieldOfView = w.Fov;
        }

        /// <summary>The ears go where the picture is taken from. (Unity has placed its listener for the frame before anything is drawn.)</summary>
        void LateUpdate()
        {
            if (Where() is { } w && Game.Audio.AudioSystem.I != null)
                Game.Audio.AudioSystem.I.Ear.SetPositionAndRotation(w.At, w.Rot);
        }

        (Vector3 At, Quaternion Rot, float Fov)? Where()
        {
            if (_pinned?.Pin is not { } p)
                return null;
            if (_pinned.End is { } e)
            {
                float k = Mathf.SmoothStep(0f, 1f, (float)((_pinned.T - _pinned.From) / (_pinned.T1 - _pinned.From)));
                p = (Vec3.Lerp(p.At, e.At, k), Vec3.Lerp(p.To, e.To, k), p.Fov);
            }
            if (_pinned.Row >= 0 && (_s.Mode as KartRaceMode)?.Race is { } R)
            {
                var row = R.T.HookRows[_pinned.Row % R.T.HookRows.Count];
                double s = R.T.RowS(row);
                p = (R.RoadAt(s - p.At.X, p.At.Y) + new Vec3(0, p.At.Z, 0), R.RoadAt(s, 0.0) + new Vec3(0, 2.6f, 0), p.Fov);
            }
            var (at, to) = (p.At.ToUnity(), p.To.ToUnity());
            if (_pinned.Kart >= 0 && _s.Mode is KartRaceMode m && _pinned.Kart < m.Racers.Count)
            {
                var kt = m.Racers[_pinned.Kart].Kart.transform;
                (at, to) = (kt.TransformPoint(at), kt.TransformPoint(to));
            }
            if (_pinned.Kart == Hers)
            {
                if ((_s.Mode as KartRaceMode)?.ItemsView?.Things.LilithAt is { } her)
                    (_herAt, _herRot) = (her.position, Quaternion.Euler(0f, her.eulerAngles.y, 0f));   // (she's gone: from where she was)
                (at, to) = (_herAt + _herRot * at, _herAt + _herRot * to);
            }
            return (at, Quaternion.LookRotation(to - at, Vector3.up), p.Fov);
        }

        int _said;
        const int Hers = -2;
        Vector3 _herAt;
        Quaternion _herRot = Quaternion.identity;

        void Hud()
        {
            foreach (var d in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                if (d.rootVisualElement != null)
                    d.rootVisualElement.style.display = _hud ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
        }

        /// <summary>A "do" line: hands on the race.</summary>
        void Run(KartRaceMode m, string[] p)
        {
            var R = m.Race!;
            double D(string x) => double.Parse(x, CultureInfo.InvariantCulture);
            if (p[2] == "watch")   // (the chase camera behind whoever is in that place now)
            {
                foreach (var w in m.Racers)
                    if (w.R.Rank + 1 == int.Parse(p[3]))
                        _rig.WatchPeer = w.R.Pid;
                return;
            }
            if (p[2] == "cost")
            {
                Debug.Log("KartFilm: cost: " + m.ItemsView?.Cost() + "; things: " + string.Join(", ", R.Things.ConvertAll(t => t.Kind + " " + t.Pos.ToString("0.0") + " age " + t.Age.ToString("0.0"))));
                return;
            }
            if (p[2] == "weight")   // (what the track itself is made of: to compare tracks)
            {
                int n = 0, on = 0, casts = 0, lamps = 0, most = 0;
                long tris = 0, seen = 0;
                var lit = new List<Light>();
                foreach (var l in m.View!.Root.GetComponentsInChildren<Light>(true))
                {
                    lamps++;
                    if (l.isActiveAndEnabled) lit.Add(l);
                }
                foreach (var q in m.View.Root.GetComponentsInChildren<Renderer>(true))
                {
                    n++;
                    var mesh = q is SkinnedMeshRenderer sk ? sk.sharedMesh : q.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                    long t = 0;
                    for (int i = 0; mesh != null && i < mesh.subMeshCount; i++)
                        t += mesh.GetIndexCount(i) / 3;
                    tris += t;
                    if (!q.enabled || !q.gameObject.activeInHierarchy)
                        continue;
                    on++;
                    seen += t;
                    if (q.shadowCastingMode != ShadowCastingMode.Off) casts++;
                    int near = lit.FindAll(l => (q.bounds.ClosestPoint(l.transform.position) - l.transform.position).sqrMagnitude < l.range * l.range).Count;
                    most = Math.Max(most, near);
                }
                Debug.Log("KartFilm: weight: " + n + " renderers (" + on + " on, " + casts + " casting), " + tris / 1000 + "k triangles (" + seen / 1000 + "k on), " + lamps + " lamps (" + lit.Count + " on), at most " + most + " reach one object");
                return;
            }
            if (p[2] == "arm")   // (every kart with a free hand gets the next of these)
            {
                var ids = p[3].Split(',');
                for (int i = 0; i < m.Racers.Count; i++)
                    if (!m.Racers[i].R.Fin)
                        R.Give(m.Racers[i].R, ids[i % ids.Length]);
                return;
            }
            if (p[2] == "truck")   // (the arms truck, S metres round the lap)
            {
                double s0 = D(p[3]);
                R.Put("truck", null, R.RoadAt(s0, 0.0), t => { t.S = s0; t.Uses = Core.Kart.KartRace.TruckLoad; t.Since = -9.0; });
                return;
            }
            if (p[2] == "hooks")   // (off: nothing more to pick up, no arms truck)
            {
                R.Hooks.Clear();
                R.HooksRev++;
                return;
            }
            if (p[2] == "bots")
            {
                R.BotWants = p[3] == "off" ? (_, __) => (false, false) : R.BotItemNow;
                return;
            }
            var r = m.Racers[int.Parse(p[3])];
            switch (p[2])
            {
                case "give": R.Give(r.R, p[4], p.Length > 5 ? int.Parse(p[5]) : -1); break;
                case "use": r.R.GapT = 0.0; R.UseFront(r.R, p.Length > 4); break;
                case "disarm": Core.Kart.KartRace.Disarm(r.R); break;
                case "spin": r.R.HazT = 0.0; R.Spin(r.R, 1.0, null, "film"); break;
                case "place":
                {
                    double s = D(p[4]), lat = D(p[5]);
                    var at = R.RoadAt(s, lat);
                    var d = Vec3.Normalize(R.RoadAt(s + 1.0, lat) - at);
                    r.Kart.Position = at + new Vec3(0, 0.45f, 0);
                    r.Kart.Rotation = System.Numerics.Quaternion.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-d.X, -d.Z));
                    r.Kart.Velocity = d * (float)(p.Length > 6 ? D(p[6]) : 0.0);
                    r.R.RouteI = -1;
                    r.StuckT = -60.0;   // (standing still on purpose)
                    int cp = 0;   // (the stretch it's on now: not "off track")
                    while (cp + 1 < R.T.Cps.Count && R.T.Cum[R.T.Cps[cp + 1]] <= s)
                        cp++;
                    (r.R.LastCp, r.R.NextCp, r.R.OnS) = (cp, (cp + 1) % R.T.Cps.Count, -1.0);
                    r.R.HazT = 0.0;
                    r.R.Laps = Math.Max(r.R.Laps, 1);   // (well on its way: hooks are for those)
                    if (p.Length <= 6)
                        r.R.LabMv = System.Numerics.Vector2.Zero;   // (it stands there)
                    else
                        r.R.LabMv = null;
                    break;
                }
            }
        }

        void Update()
        {
            if (_busy)
                return;
            _rig = (CameraRig)_s.RigImpl!;
            var m = _s.Mode as KartRaceMode;
            while (_i < _items.Count && _items[_i].Hud is bool h)
            {
                _hud = h;
                _i++;
            }
            Hud();
            if (_i >= _items.Count)
            {
                Debug.Log("KartFilm: done");
                Application.Quit(0);
                _busy = true;
                return;
            }
            var it = _items[_i];
            double now = Clock(m);
            if (m != null && m.Got.TryGetValue("lilith", out int said) && said != _said)   // (so a script can be timed by it)
            {
                _said = said;
                Debug.Log($"KartFilm: lilith {said} at {now:0.00}: {m.LilithSaid.Line} to {m.LilithSaid.Pid}");
            }
            bool racing = m?.Start.ToGreen != null;
            // up to 1.2 s before the next picture: run on undrawn, a second of game a frame; then at the pace of a film
            double left = it.T - now;
            bool rush = !racing || left > 1.7;
            // (not Cam.enabled: Camera.main is how the track's look finds the camera)
            _rig.Cam.cullingMask = !rush && (left < 0.12 || it.T1 >= 0.0 && left < 0.5) ? ~0 : 0;
            Time.captureDeltaTime = 1f / 30f;
            if (left > 0.001 || !racing)
            {
                for (int k = 0; k < (rush && racing ? 30 : 2); k++)
                    _s.Tick();
                return;
            }
            if (it.Do != null)
            {
                Run(m!, it.Do);
                _i++;
                return;
            }
            _busy = true;
            StartCoroutine(Take(it));
        }

        /// <summary>The race time, from -3.5 on the grid.</summary>
        static double Clock(KartRaceMode? m) => m == null ? 0.0 : m.HazClockRuns ? m.HazClock : -(m.Start.ToGreen ?? KartRaceMode.GridSecs);

        // the clip's sound: Unity's mix for exactly each picture's 1/30 s
        List<float>? _wav;
        int _ch;

        void Sound(string? save)
        {
            if (_wav == null)
            {
                _ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                if (!AudioRenderer.Start())
                    Debug.Log("KartFilm: no sound");
                _wav = new List<float>();
            }
            int n = AudioRenderer.GetSampleCountForCaptureFrame() * _ch;
            using (var b = new Unity.Collections.NativeArray<float>(Math.Max(n, 1), Unity.Collections.Allocator.Temp))
                if (n > 0 && AudioRenderer.Render(b))
                    for (int i = 0; i < n; i++)
                        _wav.Add(b[i]);
            if (save == null)
                return;
            AudioRenderer.Stop();
            using var w = new BinaryWriter(File.Create(save));
            int rate = AudioSettings.outputSampleRate, bytes = _wav.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)_ch); w.Write(rate); w.Write(rate * _ch * 2); w.Write((short)(_ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float x in _wav)
                w.Write((short)(Mathf.Clamp(x, -1f, 1f) * 32767f));
            _wav = null;
        }

        IEnumerator Take(Item it)
        {
            _pinned = it;
            Modes.Kart.Items.KartItemsView.Freeze = it.T1 < 0.0;
            _rig.Cam.cullingMask = ~0;
            if (it.T1 < 0.0)
            {
                // (the picture's own camera needs a frame or two: exposure, shadows; the clock stands still)
                Time.captureDeltaTime = 0.25f;
                yield return null;
                yield return null;
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            bool clip = it.T1 >= 0.0;
            string path = clip ? Path.Combine(it.Path, _frame.ToString("D5", CultureInfo.InvariantCulture) + ".jpg") : it.Path;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, clip ? ImageConversion.EncodeToJPG(tex, 93) : ImageConversion.EncodeToPNG(tex));
            Destroy(tex);
            if (clip)
                Sound(_s.Mode is KartRaceMode q && Clock(q) < it.T1 ? null : Path.Combine(it.Path, "sound.wav"));
            _frame = clip ? _frame + 1 : 0;
            _pinned = null;
            Modes.Kart.Items.KartItemsView.Freeze = false;
            Time.captureDeltaTime = 1f / 30f;
            var m = _s.Mode as KartRaceMode;
            if (!clip)
            {
                Debug.Log("KartFilm: " + it.Path + " at " + (m != null ? Clock(m).ToString("0.00", CultureInfo.InvariantCulture) : "-"));
                _i++;
            }
            else if (m == null || Clock(m) >= it.T1)
            {
                Debug.Log("KartFilm: " + it.Path + ", " + _frame + " frames");
                _frame = 0;
                _i++;
            }
            else
            {
                it.T = Clock(m) + 1.0 / 30.0 - 0.002;
                _s.Tick();
                _s.Tick();
                while (_i + 1 < _items.Count && _items[_i + 1].Do is { } now && _items[_i + 1].T <= Clock(m))   // (hands on the race while it's filmed)
                {
                    Run(m, now);
                    _items.RemoveAt(_i + 1);
                }
            }
            _busy = false;
        }
    }
}
