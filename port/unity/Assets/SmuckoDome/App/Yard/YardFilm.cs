using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// <c>--yard-film=SCRIPT</c> (a <c>--host --mode=lobby</c> run under its own Xvfb: tools/yard_film.sh): pictures of THE YARD, a
    /// step of the game at a time, so a machine without a GPU gets them too (App/Casino/LoungeFilm is the same for the casino).
    /// Script lines (yard metres, Godot axes: -Z is the house, +X the bowling lane; # = a comment):
    /// <code>
    /// tp x,z [yaw]                            stand there (yaw in degrees: 0 looks at the house, 90 to the west)
    /// wait S                                  let S seconds go by
    /// key K                                   press and let go (E sits in / gets out of the nearest vehicle)
    /// beside KIND                             stand beside that vehicle (kart cart chair mower tub hottub)
    /// hold K[,K2] S                           hold keys for S seconds (W,D: drive to the right)
    /// steady K[,K2] S                         the same, and log how evenly my vehicle and I are drawn (only at the game's own pace)
    /// walk x,z                                turn there and walk until there (a joined player can't be put anywhere)
    /// view PATH.png KIND dx,dy,dz[,tx,ty,tz] [fov]   from beside the first vehicle of that kind (its own axes, -Z ahead), looking at it (or at t)
    /// shot PATH.png                           what the player sees
    /// shot PATH.png x,y,z,tx,ty,tz [fov]      from there
    /// hud on|off
    /// dump PATH.txt                           every object of the yard, one a line (place, mesh, colour, collider, text; then the
    ///                                         loose things): two builds that should look the same can be compared with diff
    /// model NAME x,y,z [height] [yaw]         stand that model there (Resources/Models/NAME; to see it in the yard's light)
    /// label TEXT x,y,z                        and a name to it
    /// clear                                   take them away again
    /// stats                                   log what the whole yard has to draw (renderers, triangles, lights)
    /// </code>
    /// A joined player (<c>--join=HOST</c>) films too, at the game's own pace: no tp, beside, stats or dump there.
    /// </summary>
    public sealed partial class YardFilm : MonoBehaviour
    {
        const string Flag = "--yard-film=";
        static string Arg => Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith(Flag, StringComparison.Ordinal)) ?? "";
        public static bool On => Arg != "";
        /// <summary>--yard-live: the host's game runs at its own pace too (for two players in one yard).</summary>
        public static bool Live => Array.IndexOf(Environment.GetCommandLineArgs(), "--yard-live") >= 0;

        GameSession _s = null!;
        Keyboard _kb = null!;
        (Vector3 At, Quaternion Rot, float Fov)? _pin;
        bool _hud = true, _draw, _live;
        readonly List<GameObject> _shown = new List<GameObject>();

        public static void Attach(GameObject go, GameSession s)
        {
            var f = go.AddComponent<YardFilm>();
            f._s = s;
            f._live = Live || !s.Net.IsServer;
            if (!f._live)
                Time.captureDeltaTime = 1f / 30f;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        CameraRig Rig => (CameraRig)_s.RigImpl!;
        PlayerBody? Me => _s.PlayersByPeer.TryGetValue(_s.Net.MyId, out var p) ? p as PlayerBody : null;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (_pin is not { } p || _s.RigImpl == null || cam != Rig.Cam)
                return;
            cam.transform.SetPositionAndRotation(p.At, p.Rot);
            cam.fieldOfView = p.Fov;
        }

        static float F(string x) => float.Parse(x, CultureInfo.InvariantCulture);
        static float[] Fs(string x) => Array.ConvertAll(x.Split(','), F);

        IEnumerator Start()
        {
            _kb = InputSystem.AddDevice<Keyboard>("film keys");
            while (_s.Mode == null || Me == null || !Me.Valid)
                yield return Step();
            yield return Wait(3.0);   // (the toys settle)
            foreach (var raw in File.ReadAllLines(Arg.Substring(Flag.Length)))
            {
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length > 0 && !p[0].StartsWith("#", StringComparison.Ordinal))
                    yield return Do(p);
            }
            Debug.Log("YardFilm: done");
            Application.Quit(0);
        }

        IEnumerator Do(string[] p)
        {
            var yard = (LobbyMode)_s.Mode!;
            switch (p[0])
            {
                case "tp":
                {
                    var a = Fs(p[1]);
                    yard.Respawn(Me!, new Vec3(a[0], 1.0f, a[1]));
                    if (p.Length > 2)
                        Rig.Yaw = F(p[2]) * Mathf.Deg2Rad;
                    yield return Wait(1.0);
                    break;
                }
                case "wait": yield return Wait(F(p[1])); break;
                case "key":
                    InputSystem.QueueStateEvent(_kb, new KeyboardState((Key)Enum.Parse(typeof(Key), p[1], true)));
                    yield return Wait(_live ? 0.25 : 0.1);
                    InputSystem.QueueStateEvent(_kb, new KeyboardState());
                    yield return Wait(1.0);
                    break;
                case "hold":
                    Hold(p[1]);
                    yield return Wait(F(p[2]));
                    Hold("");
                    break;
                case "steady":
                    Hold(p[1]);
                    yield return Steady(F(p[2]));
                    Hold("");
                    break;
                case "walk":
                {
                    var a = Fs(p[1]);
                    Hold("W");
                    for (int i = 0; i < 900; i++)
                    {
                        var d = new Vec3(a[0], 0, a[1]) - new Vec3(Me!.Position.X, 0, Me.Position.Z);
                        if (d.Length() < 0.5f)
                            break;
                        Rig.Yaw = Mathf.Atan2(-d.X, -d.Z);
                        yield return Step();
                    }
                    Hold("");
                    yield return Wait(0.6);
                    break;
                }
                case "view":
                    foreach (var e in new List<IEntity>(_s.Entities.Values()))
                        if (e is VehicleBody v && v.Valid && v.VehicleKind == p[2])
                        {
                            var a = Fs(p[3]);
                            var on = v.DrawnPose;
                            var at = on.position + on.rotation * new Vec3(a[0], a[1], a[2]).ToUnity();
                            var to = a.Length > 3 ? on.position + on.rotation * new Vec3(a[3], a[4], a[5]).ToUnity() : on.position + Vector3.up * 0.35f;
                            _pin = (at, Quaternion.LookRotation(to - at, Vector3.up), p.Length > 4 ? F(p[4]) : 50f);
                            break;
                        }
                    yield return Picture(p[1]);
                    break;
                case "beside":
                    foreach (var e in new List<IEntity>(_s.Entities.Values()))
                        if (e is VehicleBody v && v.Valid && v.VehicleKind == p[1])
                        {
                            yard.Respawn(Me!, v.Position + new Vec3(0, 0.6f, -1.6f));
                            break;
                        }
                    yield return Wait(1.0);
                    break;
                case "hud": _hud = p[1] == "on"; break;
                case "shot":
                    if (p.Length > 2)
                    {
                        var a = Fs(p[2]);
                        var at = new Vec3(a[0], a[1], a[2]).ToUnity();
                        _pin = (at, Quaternion.LookRotation(new Vec3(a[3], a[4], a[5]).ToUnity() - at, Vector3.up), p.Length > 3 ? F(p[3]) : 60f);
                    }
                    yield return Picture(p[1]);
                    break;
                case "stats": Stats(); break;
                case "model":
                {
                    var a = Fs(p[2]);
                    var g = Models.Place(yard.transform, p[1], new Vec3(a[0], a[1], a[2]), new Vec3(0, p.Length > 3 ? F(p[3]) : 0f, 0), p.Length > 4 ? F(p[4]) : 0.0);
                    var size = Models.SizeOf(p[1]);
                    Debug.Log("YardFilm: model " + p[1] + (g == null ? " isn't installed" : " " + size.ToString("0.00")));
                    if (g != null) _shown.Add(g);
                    break;
                }
                case "label":
                {
                    var a = Fs(p[2]);
                    if (Build.Label(yard.transform, p[1], new Vec3(a[0], a[1], a[2]), 14) is GameObject l) _shown.Add(l);
                    break;
                }
                case "clear":
                    foreach (var g in _shown) Destroy(g);
                    _shown.Clear();
                    break;
                case "dump": Dump(p[1]); break;
                case "hold1": case "lob": case "burst": case "score": yield return Play(p); break;   // (YardFilm.Games.cs)
                default: Debug.Log("YardFilm: what is \"" + p[0] + "\"?"); break;
            }
        }

        /// <summary>Every frame: how far the vehicle's model moved against how far it should have at its speed, and whether I stay where I was on it.</summary>
        IEnumerator Steady(float secs)
        {
            VehicleBody? on = null;
            foreach (var e in _s.Entities.Values())
                if (e is VehicleBody v && v.Valid && (on == null || Vector3.Distance(v.transform.position, Me!.transform.position) < Vector3.Distance(on.transform.position, Me!.transform.position)))
                    on = v;
            var model = on!.GetComponentInChildren<VehicleLook>()?.transform.parent;
            if (model == on.transform)
                model = on.GetComponentInChildren<VehicleLook>()!.transform;
            if (model == null || Me!.Rig == null)
            {
                Debug.Log("YardFilm: steady: no model");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
            var end = new WaitForEndOfFrame();
            float t0 = Time.realtimeSinceStartup, worst = 0f, slip = 0f, drop = 0f;
            int n = 0, still = 0;
            Vector3 was = Vector3.zero, seat = Vector3.zero;
            float speed = 0f;
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                yield return end;
                var at = model.position;
                var me = Quaternion.Inverse(model.rotation) * (Me.Rig.Holder.position - at);
                if (n > 0)
                {
                    float v = (at - was).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
                    if (n > 5 && speed > 2f)
                    {
                        worst = Mathf.Max(worst, Mathf.Abs(v - speed) * Time.deltaTime);
                        if (v < 0.2f)
                            still++;
                    }
                    speed = n == 1 ? v : Mathf.Lerp(speed, v, 0.2f);
                    slip = Mathf.Max(slip, (me - seat).magnitude);
                }
                else
                    drop = me.y;
                (was, seat) = (at, n == 0 ? me : seat);
                n++;
            }
            Debug.Log($"YardFilm: steady {on.VehicleKind}: {n / secs:0} frames a second, speed {speed:0.0}, a frame at most {worst * 100f:0.0} cm off its step, {still} frames standing still, rider moved on the seat by at most {slip * 1000f:0.0} mm (feet {drop:0.00} m over the model's origin)");
        }

        void Hold(string keys)
        {
            var ks = keys == "" ? Array.Empty<Key>() : Array.ConvertAll(keys.Split(','), k => (Key)Enum.Parse(typeof(Key), k, true));
            InputSystem.QueueStateEvent(_kb, new KeyboardState(ks));
        }

        IEnumerator Picture(string path)
        {
            _draw = true;
            for (int i = 0; i < 4; i++)
                yield return Step();
            yield return new WaitForEndOfFrame();
            Save(path);
            _draw = false;
            _pin = null;
            Debug.Log("YardFilm: " + path);
        }

        static void Stats()
        {
            int n = 0;
            long tris = 0;
            var mats = new HashSet<Material>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null)
                {
                    n++;
                    for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
                        tris += f.sharedMesh.GetIndexCount(i) / 3;
                    mats.UnionWith(r.sharedMaterials);
                }
            Debug.Log("YardFilm: stats renderers " + n + " triangles " + tris + " materials " + mats.Count + " lights " + FindObjectsByType<Light>(FindObjectsSortMode.None).Length);
        }

        /// <summary>The yard as text, in building order.</summary>
        void Dump(string path)
        {
            var o = new List<string>();
            void Walk(Transform t, string at)
            {
                var c = new List<string> { at + "/" + t.name, t.localPosition.ToString("0.000"), t.localEulerAngles.ToString("0.0"), t.localScale.ToString("0.000"), t.gameObject.activeSelf ? "on" : "off" };
                foreach (var k in t.GetComponents<Component>())
                {
                    string what = k == null ? "?" : k.GetType().Name;
                    if (k is MeshFilter f && f.sharedMesh != null)
                        what += " " + f.sharedMesh.name + " " + f.sharedMesh.vertexCount + " " + f.sharedMesh.bounds.size.ToString("0.000");
                    else if (k is Renderer r && r.sharedMaterial != null)
                        what += (r.enabled ? " " : " hidden ") + r.sharedMaterial.name + (r.sharedMaterial.HasProperty("_BaseColor") ? " " + r.sharedMaterial.GetColor("_BaseColor") : "") + " " + r.shadowCastingMode;
                    else if (k is Collider q)
                        what += (q.enabled ? " " : " off ") + (q is BoxCollider b ? b.center.ToString("0.000") + b.size.ToString("0.000") : q is CapsuleCollider a ? a.radius.ToString("0.000") + " " + a.height.ToString("0.000") : q is SphereCollider h ? h.radius.ToString("0.000") : "")
                            + " layer " + q.gameObject.layer + (q.sharedMaterial != null ? " " + q.sharedMaterial.name + " " + q.sharedMaterial.dynamicFriction + " " + q.sharedMaterial.bounciness : "");
                    else if (k is WorldText w)
                        what += " " + w.Text.Replace("\n", "|") + " " + w.Size;
                    c.Add(what);
                }
                o.Add(string.Join("; ", c));
                foreach (Transform u in t)
                    Walk(u, at + "/" + t.name);
            }
            Walk(((LobbyMode)_s.Mode!).transform, "");
            foreach (var kv in _s.Entities)
                if (kv.Value is EntityBase e && e.Valid && !(e is PlayerBody))
                {
                    o.Add("ENTITY " + kv.Key + " " + e.Mass.ToString("0.000"));
                    Walk(e.transform, "e" + kv.Key);
                }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, o);
            Debug.Log("YardFilm: " + path + ", " + o.Count + " objects");
        }

        IEnumerator Wait(double s)
        {
            for (int i = 0; i < Math.Max(1, (int)Math.Round(s * 30.0)); i++)
                yield return Step();
        }

        /// <summary>One picture's time: two ticks of the game, then the next frame (drawn only for a picture).</summary>
        object? Step()
        {
            if (_pin is { } p)
                ShotCam.PinAt(p.At, p.Rot, p.Fov);
            else
                ShotCam.PinAt(null, Quaternion.identity, 0f);
            if (!_live)
            {
                _s.Tick();
                _s.Tick();
            }
            if (_s.RigImpl != null)
            {
                Rig.Cam.cullingMask = _draw ? ~0 : 0;
                if (_live)
                    Rig.Cam.enabled = _draw;   // (nothing at all is drawn between the pictures: without a graphics card the game would run at a frame a second)
                if (_draw)
                    foreach (var d in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                    if (d.rootVisualElement != null)
                        d.rootVisualElement.style.display = _hud ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
            }
            return _live ? new WaitForSecondsRealtime(1f / 30f) : null;
        }

        static void Save(string path)
        {
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
            Destroy(tex);
        }
    }
}
