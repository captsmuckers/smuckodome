using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// <c>--lilith-demo[=DIR]</c> (a <c>--host --mode=lobby</c> run, for a recorded video): a scripted, repeatable ~80 s scene
    /// at LILITH'S. The host's own player (the customer: name it with <c>--name=Vinny</c>) is taken down to the casino,
    /// walks up to the bar and sits on a stool; then each exchange of the pre-rendered demo set (DIR/demo.json: what he
    /// says, her reply's wav, Rhubarb cues, mood and action) plays: he says his line in chat, she answers through the
    /// real talk path (BarTalk: the line, her voice from her mouth, lip sync, mood, action) with a short pause to "think";
    /// he orders twice along the way and she makes and slides each drink (the serving routine); at the end he gets up and
    /// leaves, the camera stays on her, and the game quits 3 s later (<c>--lilith-demo-stay</c> keeps it open). The camera
    /// (<see cref="LilithDemoCam"/>) cuts between an establishing dolly, an over-the-shoulder two-shot when he talks, a
    /// close-up on her when she talks, and a side view down the counter while she serves.
    /// The demo's audio isn't in the repo: DIR is copied at start into Assets/ThirdParty/LilithDemo (editor, git-ignored) or
    /// the build's StreamingAssets/lilith_demo; without DIR it plays what was copied there before.
    /// </summary>
    public static class LilithDemo
    {
        public static readonly bool On = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--lilith-demo" || a.StartsWith("--lilith-demo=", StringComparison.Ordinal));
        static bool Stay => Array.IndexOf(Environment.GetCommandLineArgs(), "--lilith-demo-stay") >= 0;

        static string SourceArg()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--lilith-demo=", StringComparison.Ordinal))
                    return a.Substring("--lilith-demo=".Length);
            return "";
        }

        /// <summary>Where the demo's files live while it runs (never in git).</summary>
        public static string Dir => Application.isEditor ? Path.Combine(Application.dataPath, "ThirdParty", "LilithDemo") : Path.Combine(Application.streamingAssetsPath, "lilith_demo");

        public sealed class Exchange
        {
            public string Id = "", Player = "", PlayerSays = "", Say = "", Mood = "", Action = "", Wav = "", Cues = "";
            public double Duration;
        }

        static List<Exchange>? _set;

        /// <summary>Copies the set in (when DIR is given) and reads demo.json. Empty when there's none.</summary>
        public static List<Exchange> Load()
        {
            if (_set != null)
                return _set;
            _set = new List<Exchange>();
            string src = SourceArg(), dir = Dir;
            try
            {
                if (src != "" && File.Exists(Path.Combine(src, "demo.json")))
                {
                    Directory.CreateDirectory(dir);
                    foreach (var f in Directory.GetFiles(src))
                    {
                        string n = Path.GetFileName(f);
                        if (n == "demo.json" || n.EndsWith(".wav", StringComparison.Ordinal) || n.EndsWith(".cues.json", StringComparison.Ordinal))
                            File.Copy(f, Path.Combine(dir, n), true);
                    }
                }
                string dj = Path.Combine(dir, "demo.json");
                if (!File.Exists(dj))
                {
                    Debug.LogWarning("lilith demo: no demo.json in " + (src != "" ? src : dir));
                    return _set;
                }
                if (GdJson.Parse(File.ReadAllText(dj)) is GdDict<string, object?> d && d.Get("exchanges", null) is List<object?> ex)
                    foreach (var o in ex)
                        if (o is GdDict<string, object?> e)
                            _set.Add(new Exchange
                            {
                                Id = e.Get("id", "") as string ?? "", Player = e.Get("player", "") as string ?? "", PlayerSays = e.Get("player_says", "") as string ?? "",
                                Say = e.Get("say", "") as string ?? "", Mood = e.Get("mood", "") as string ?? "", Action = e.Get("action", "") as string ?? "",
                                Wav = e.Get("wav", "") as string ?? "", Cues = e.Get("cues", "") as string ?? "", Duration = GdVar.Float(e.Get("duration_s", 0.0)),
                            });
                Debug.Log("lilith demo: " + _set.Count + " exchanges from " + dir);
            }
            catch (Exception e)
            {
                Debug.LogWarning("lilith demo: " + e.Message);
            }
            return _set;
        }

        public static IBarBrain Brain() => new DemoBrain(Load());

        /// <summary>Her side of the demo: each line he says gets its pre-rendered reply (by text, else the next one), after a
        /// beat to "think".</summary>
        sealed class DemoBrain : IBarBrain
        {
            readonly List<Exchange> _set;
            int _next;
            public string Tier => "demo";
            public DemoBrain(List<Exchange> set) { _set = set; }

            public async Task<TalkReply> TalkAsync(TalkRequest req, CancellationToken ct)
            {
                await Task.Delay(1100, ct).ConfigureAwait(false);
                int k = _set.FindIndex(e => e.PlayerSays.Trim() == req.Text.Trim());
                if (k < 0)
                    k = _set.Count > 0 ? _next % _set.Count : -1;
                if (k < 0)
                    return new TalkReply { Say = "Mm.", Mood = "bored", Action = "none", Fallback = "demo: empty set" };
                _next = k + 1;
                var e = _set[k];
                string cuesPath = Path.Combine(Dir, e.Cues);
                return new TalkReply
                {
                    Say = e.Say, Mood = e.Mood, Action = e.Action, Heard = req.Text, Fallback = "demo",
                    WavPath = Path.Combine(Dir, e.Wav), Cues = File.Exists(cuesPath) ? Rhubarb.ParseCues(File.ReadAllText(cuesPath)) : new List<MouthCue>(),
                };
            }
        }

        // ------------------------------------------------------------------ the director (the host: server and client in one)

        /// <summary>The camera's shot now ("" = the game's camera) and when it started (Time.time).</summary>
        public static string Shot = "";
        public static float ShotAt;
        static void Cut(string shot)
        {
            if (Shot == shot)
                return;
            Shot = shot;
            ShotAt = Time.time;
        }

        enum Ph { Wait, Enter, Walk, Sit, Talk, Reply, Gap, Leave, Done }
        static Ph _ph = Ph.Wait;
        static double _t, _phT;
        static int _k, _said0;
        static bool _ordered1, _ordered2;
        public static int Seat = 2;
        static readonly Vec3 Start = new Vec3(5.2f, 1.0f, 3.4f), Exit = new Vec3(5.0f, 0f, 4.2f);

        static void Go(Ph p)
        {
            _ph = p;
            _phT = _t;
            Debug.Log("lilith demo: " + p.ToString().ToLowerInvariant() + (p == Ph.Talk ? " " + _k : "") + " at " + Math.Round(_t - _t0, 2) + " s");
        }

        static double _t0;

        /// <summary>--lilith-demo-from=K: start seated at exchange K (retakes; K = 0 still walks up).</summary>
        static int From()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--lilith-demo-from=", StringComparison.Ordinal) && int.TryParse(a.Substring(19), out int k))
                    return Math.Max(0, k);
            return 0;
        }

        /// <summary>Its input for the host's own player (GameSession.LocalBot): walks to the stool, then sits still.</summary>
        public static Vec2 Move;
        static Buttons _press;
        public static InputFrame Input(int pid, double t)
        {
            var f = InputFrame.Of(Move, _press);
            _press = 0;
            return f;
        }

        /// <summary>The server's half, every casino tick (Casino.Tick).</summary>
        public static void Tick(Casino c, double dt)
        {
            _t += dt;
            var g = c.Game;
            int me = g.Net.MyId;
            var p = c.PlayerOf(me) as PlayerBody;
            if (p == null)
                return;
            var set = Load();
            var bar = c.Bar;
            double since = _t - _phT;
            switch (_ph)
            {
                case Ph.Wait:
                    if (!c.Area.Zones.ContainsKey(me))
                        _phT = _t;   // (counts from when he's down in the casino: the host's own client builds it meanwhile)
                    else if (since > 4.0)
                    {
                        _t0 = _t;
                        _k = Math.Min(From(), set.Count);
                        if (_k > 0)
                        {
                            // (a retake from exchange K: straight onto his stool, past the orders before it)
                            var s0 = LoungeTable.Seats()[Seat];
                            c.Mode.Respawn(p, L.At(s0.At + s0.Out * 0.9f) + Vec3.UnitY);
                            _ordered1 = true;
                            _ordered2 = _k > 4;
                            Cut("two");
                            Go(Ph.Walk);
                            break;
                        }
                        c.Mode.Respawn(p, L.At(Start));
                        p.Facing = Vec3.UnitX;
                        Lilith.Current?.Play("wipe");
                        Cut("establish");
                        Go(Ph.Enter);
                    }
                    break;
                case Ph.Enter:
                    if (since > 3.0)
                        Go(Ph.Walk);
                    break;
                case Ph.Walk:
                {
                    var s = LoungeTable.Seats()[Seat];
                    var to = L.At(s.At + s.Out * 0.9f);
                    var d = new Vec2(to.X - p.Position.X, to.Z - p.Position.Z);
                    if (since > 1.2)
                        Cut("walk");
                    if (d.Length() < 0.3f || since > 12.0)
                    {
                        Move = Vec2.Zero;
                        c.Btn.LabResetRate(me);
                        c.Btn.Enter(me, LoungeTable.Tid, "c" + Seat, true);
                        Go(Ph.Sit);
                    }
                    else
                        Move = Vec2.Normalize(d) * 0.42f;
                    break;
                }
                case Ph.Sit:
                    if (since > 2.0)
                        Go(Ph.Talk);
                    break;
                case Ph.Talk:
                    if (_k >= set.Count)
                    {
                        Go(Ph.Leave);
                        break;
                    }
                    Cut("two");
                    _said0 = bar.Talk.Said;
                    c.Session.Chat.Say(me, set[_k].PlayerSays, false);
                    Go(Ph.Reply);
                    break;
                case Ph.Reply:
                    if (bar.Talk.Said > _said0)
                    {
                        Cut("her");
                        if (set[_k].Id.EndsWith("_strong", StringComparison.Ordinal) && !_ordered2)
                        {
                            _ordered2 = true;
                            bar.DemoOrder(me, 6);   // THE GRANDMA ("the strongest thing you've got")
                        }
                        Go(Ph.Gap);
                    }
                    else if (since > 8.0)
                        Go(Ph.Gap);   // (no reply: on with the scene)
                    break;
                case Ph.Gap:
                {
                    double dur = bar.Talk.LastReply != null && _k < set.Count ? Math.Max(set[_k].Duration, 1.5) : 2.0;
                    if (since > dur * 0.8 && bar.MakingNow != null && Shot == "her")
                        Cut("serve");
                    if (since > dur + 1.3)
                    {
                        if (_k == 0 && !_ordered1)
                        {
                            _ordered1 = true;
                            bar.DemoOrder(me, 2);   // BUBBLY, after "can I get a whiskey sour?" (the closest on the rail)
                            Cut("serve");
                        }
                        _k++;
                        Go(Ph.Talk);
                    }
                    break;
                }
                case Ph.Leave:
                    if (since < 0.1)
                    {
                        _press = Buttons.Jump;   // (stand up)
                        Cut("end");
                        Lilith.Current?.Play("wipe");
                    }
                    else if (since > 0.8 && since < 4.0)
                    {
                        var to = L.At(Exit);
                        var d = new Vec2(to.X - p.Position.X, to.Z - p.Position.Z);
                        Move = d.Length() > 0.3f ? Vec2.Normalize(d) * 0.45f : Vec2.Zero;
                    }
                    else if (since >= 4.0)
                    {
                        Move = Vec2.Zero;
                        Debug.Log("lilith demo: done at " + Math.Round(_t - _t0, 1) + " s (served " + bar.Served + ", lines " + bar.Talk.Said + ")");
                        Go(Ph.Done);
                    }
                    break;
                case Ph.Done:
                    if (since > 3.0 && !Stay)
                    {
                        Debug.Log("lilith demo: quitting");
                        Application.Quit(0);
                        _phT = double.MaxValue / 2;
                    }
                    break;
            }
        }
    }

    /// <summary>
    /// The demo's camera (on the host's camera, pinned just before it renders, like ShotCam): an establishing dolly over
    /// the floor toward the bar, a tracking shot as he walks up, over his shoulder when he talks, a close-up of her face when
    /// she talks (it follows her head), a side view down the counter while she makes a drink, a slow pull-back at the end.
    /// Cuts on a shot change, a slow drift within a shot.
    /// </summary>
    public sealed class LilithDemoCam : MonoBehaviour
    {
        UnityEngine.Camera _cam = null!;
        Vector3 _look;
        string _shot = "";
        float _fov0;

        public static void Attach(UnityEngine.Camera cam)
        {
            if (!LilithDemo.On || cam.GetComponent<LilithDemoCam>() != null)
                return;
            var c = cam.gameObject.AddComponent<LilithDemoCam>();
            c._cam = cam;
            c._fov0 = cam.fieldOfView;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        static Vector3 U(float x, float y, float z) => L.At(new Vec3(x, y, z)).ToUnity();

        Vector3 Customer()
        {
            if (FindFirstObjectByType<SmuckoDome.App.AppEntry>() is SmuckoDome.App.AppEntry e && e.Session != null
                && e.Session.PlayersByPeer.TryGetValue(e.Session.Net.MyId, out var p) && p is Component pc)
                return pc.transform.position;
            return U(10.35f, 0f, 1.9f);
        }

        Vector3 Head() => Lilith.Current != null ? Lilith.Current.MouthPos : U(CasinoRoom.LilithX, 1.62f, BarTable.HomeZ);

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam || LilithDemo.Shot == "")
                return;
            float st = Time.time - LilithDemo.ShotAt;
            bool cut = _shot != LilithDemo.Shot;
            _shot = LilithDemo.Shot;
            Vector3 pos, look;
            float fov;
            var head = Head();
            string shot = _shot;
            if (shot == "her" && Lilith.Current != null && Lilith.Current.Serving)
                shot = "serve";   // (she's off making a drink while she talks: follow the work, not her back)
            switch (shot)
            {
                case "establish":
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st / 7f));
                    pos = Vector3.Lerp(U(3.6f, 2.9f, -2.6f), U(5.6f, 2.3f, -0.9f), k);
                    look = U(11.8f, 1.2f, 2.2f);
                    fov = 50f;
                    break;
                }
                case "walk":
                    pos = U(8.2f, 1.75f, 4.9f) + Vector3.up * 0.02f * st;
                    look = Vector3.Lerp(Customer() + Vector3.up * 1.1f, head, 0.35f);
                    fov = 48f;
                    break;
                case "two":
                {
                    var c = Customer();
                    var toHer = head - (c + Vector3.up * 1.4f);
                    toHer.y = 0f;
                    toHer = toHer.sqrMagnitude > 1e-4f ? toHer.normalized : Vector3.right;
                    var side = Vector3.Cross(Vector3.up, toHer);
                    pos = c + Vector3.up * 1.62f - toHer * 0.85f + side * 0.42f + toHer * 0.02f * st;
                    look = head - Vector3.up * 0.12f;
                    fov = 42f;
                    break;
                }
                case "her":
                {
                    var c = Customer();
                    var toCust = c - head;
                    toCust.y = 0f;
                    toCust = toCust.sqrMagnitude > 1e-4f ? toCust.normalized : Vector3.left;
                    var side = Vector3.Cross(Vector3.up, toCust);
                    pos = head + toCust * (1.55f - 0.03f * st) + side * 0.28f + Vector3.up * 0.1f;
                    look = head + Vector3.up * 0.02f;
                    fov = 30f;
                    break;
                }
                case "serve":
                    pos = U(10.1f, 2.05f, -0.9f) + Vector3.right * 0.02f * st;
                    look = Vector3.Lerp(U(12.6f, 1.15f, 2.6f), head, 0.5f);
                    fov = 50f;
                    break;
                default:   // "end"
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st / 7f));
                    pos = Vector3.Lerp(U(9.6f, 1.75f, 1.1f), U(7.6f, 2.4f, 0.0f), k);
                    look = head - Vector3.up * 0.2f;
                    fov = 40f;
                    break;
                }
            }
            if (cut)
                _look = look;
            else
                _look = Vector3.Lerp(_look, look, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(_look - pos, Vector3.up);
            cam.fieldOfView = fov;
        }

        void OnDestroy()
        {
            if (_cam != null)
                _cam.fieldOfView = _fov0;
        }
    }
}
