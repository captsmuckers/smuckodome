using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.WorldButtons
{
    /// <summary>
    /// scripts/world_buttons.gd, the server half and the picker (PHASE2 step 8): add / led, press with every check
    /// (unknown, rate, player, range, sight, team, cooldown, disabled), the {grab}/{use} input mask (plain bits and press
    /// counters), hold-to-use, LEDs (server text, one player's flash), the camera-ray pick (pick()). One per mode load,
    /// built in BuildStatic on every peer so keys line up. Godot space.
    /// The client visuals (cap, glyph, hover outline, LED panels and their text) are WorldButtonsNode.Client.cs.
    /// The press animation, the click / clunk and the client's hello (LED catch-up) are in WorldButtonsNode.Client.cs;
    /// the client's hover and press go to the server as ButtonMsg (s_hover / s_press / s_hello).
    /// </summary>
    public sealed partial class WorldButtonsNode : IWorldButtons
    {
        public const int MaskBits = 2 | 8;   // {grab} and {use}
        static readonly int[] PcNib = { 0, 2 };

        sealed class Btn
        {
            public string Tid = "", Bid = "", Label = "";
            public GameObject Root = null!;
            public Vec3 Size;
            public bool Sphere, Hold;
            public int Team = -1;
            public double Cooldown;
        }

        sealed class LedE
        {
            public string Tid = "", Lid = "", Text = "";
            public string Flash = "";
            public double FlashUntil = -1;
        }

        sealed class InState
        {
            public int Prev, Own, Raw;
            public readonly int[] Off = new int[2];
            public readonly int[] Last = { -1, -1 };
            public InputFrame Out;
            public long Tick = -1;
        }

        readonly IGame _game;
        readonly Func<PhysicsScene> _scene;
        readonly Func<int, int> _teamOf;
        readonly Dictionary<string, IButtonHandler> _handlers = new Dictionary<string, IButtonHandler>();
        readonly Dictionary<string, Btn> _all = new Dictionary<string, Btn>();
        readonly Dictionary<string, LedE> _leds = new Dictionary<string, LedE>();
        readonly Dictionary<int, (int Sec, int N)> _rate = new Dictionary<int, (int, int)>();
        readonly Dictionary<int, string> _hoverOf = new Dictionary<int, string>();
        readonly Dictionary<int, InState> _in = new Dictionary<int, InState>();
        readonly Dictionary<string, double> _cd = new Dictionary<string, double>();
        readonly Dictionary<string, string> _srvLed = new Dictionary<string, string>();
        readonly HashSet<string> _logged = new HashSet<string>();
        readonly RaycastHit[] _hits = new RaycastHit[16];
        double _clock;
        long _tick;

        /// <summary>world_buttons.gd:65 stats.</summary>
        public int Pressed, Masked, Held;
        public readonly Dictionary<string, int> Refused = new Dictionary<string, int>();
        /// <summary>Server -&gt; clients (LED text, one player's flash). GameSession wires these to messages.</summary>
        public Action<string, string>? SendLed;
        public Action<int, string, string, double>? SendFlash;
        /// <summary>Server: world_buttons.gd:444 bcast("_c_press", [key, pid]) (to every client; the host animates itself).</summary>
        public Action<string, int>? SendPressed;
        /// <summary>Server: world_buttons.gd:435 to_peer(pid, "_c_nope", [key, err]) (a client only; the host is direct).</summary>
        public Action<int, string, string>? SendNope;

        public WorldButtonsNode(IGame game, Func<PhysicsScene> scene, Func<int, int> teamOf)
        {
            _game = game;
            _scene = scene;
            _teamOf = teamOf;
        }

        public static string Key(string tid, string bid) => tid + "|" + bid;

        /// <summary>world_buttons.gd:98-101 face() as a Godot rotation: +Y = normal, -Z = text up, +X to the right.</summary>
        public static Quat FaceRot(WorldButtonPose p)
        {
            var y = Vec3.Normalize(p.Normal);
            var z = -Vec3.Normalize(p.TextUp - y * Vec3.Dot(p.TextUp, y));
            var x = Vec3.Cross(y, z);
            var m = new System.Numerics.Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
            return Quat.Normalize(Quat.CreateFromRotationMatrix(m));
        }

        GameObject Place(Transform parent, string name, WorldButtonPose pose)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pose.Position.ToUnity();
            root.transform.localRotation = FaceRot(pose).ToUnity();
            return root;
        }

        public void Add(IButtonHandler h, string bid, Transform parent, WorldButtonPose pose, ButtonOptions o)
        {
            string tid = h.HandlerId;
            _handlers[tid] = h;
            var root = Place(parent, "WBtn_" + bid.Replace(".", "_").Replace("/", "_").Replace("|", "_"), pose);
            var e = new Btn
            {
                Tid = tid, Bid = bid, Root = root, Size = o.Size, Sphere = o.Sphere, Hold = o.Hold, Team = o.Team, Cooldown = o.Cooldown,
                Label = (o.Label != "" ? o.Label : (o.Glyph != "" ? o.Glyph : bid) + " BUTTON").ToUpperInvariant(),
            };
            _all[Key(tid, bid)] = e;
            var body = new GameObject("pick");
            body.layer = PhysicsLayers.ButtonPick;
            body.transform.SetParent(root.transform, false);
            if (e.Sphere)
                body.AddComponent<SphereCollider>().radius = o.Size.X * 0.5f + 0.02f;
            else
            {
                body.transform.localPosition = new Vector3(0, o.Size.Y * 0.5f, 0);
                body.AddComponent<BoxCollider>().size = new Vector3(o.Size.X + 0.03f, o.Size.Y + 0.04f, o.Size.Z + 0.03f);
            }
            body.AddComponent<ButtonTag>().Key = Key(tid, bid);
            body.GetComponent<ButtonTag>().Face = !e.Sphere;
            if (Build.Draws)
                AddLook(Key(tid, bid), root, o);
        }

        public void Led(IButtonHandler h, string lid, Transform parent, WorldButtonPose pose, LedOptions o)
        {
            _handlers[h.HandlerId] = h;
            var root = Place(parent, "WLed_" + lid, pose);
            _leds[Key(h.HandlerId, lid)] = new LedE { Tid = h.HandlerId, Lid = lid, Text = o.Text };
            if (Build.Draws)
                LedLook(Key(h.HandlerId, lid), root, o);
        }

        public Vec3 PosOf(string key)
        {
            if (!_all.TryGetValue(key, out var e) || e.Root == null)
                return GdVec.Inf;
            return e.Root.transform.TransformPoint(e.Sphere ? Vector3.zero : new Vector3(0, e.Size.Y * 0.5f, 0)).ToGd();
        }

        Vec3 NormalOf(Btn e) => e.Root.transform.up.ToGd();

        public List<string> Near(Vec3 pos, double reach = WorldButtonRules.Reach)
        {
            var o = new List<string>();
            foreach (var k in _all.Keys)
                if (Vec3.Distance(PosOf(k), pos) <= reach)
                    o.Add(k);
            return o;
        }

        public Vec3 SpotFor(string key, double back = 1.3, double groundY = 0.0)
        {
            var at = PosOf(key);
            if (!GdVec.IsFinite(at))
                return GdVec.Inf;
            var n = NormalOf(_all[key]);
            n.Y = 0;
            n = n.Length() > 0.05f ? Vec3.Normalize(n) : new Vec3(0, 0, -1);
            var p = at + n * (float)back;
            return new Vec3(p.X, (float)(groundY + 0.95), p.Z);
        }

        /// <summary>world_buttons.gd:336-358 pick: the button the camera ray points at ("" = none, out of reach of the
        /// body, behind its board, or hidden behind something solid). exclude: colliders the wall check ignores.</summary>
        public IReadOnlyCollection<string> Keys => _all.Keys;

        /// <summary>world_buttons.gd:519-526 take_box: the handler's take volume for pid now, or null.</summary>
        (Vec3 Lo, Vec3 Size)? TakeBox(int pid, string key) =>
            _all.TryGetValue(key, out var e) && _handlers.TryGetValue(e.Tid, out var h) && h is ITakeVolumes tv ? tv.TakeBox(pid, e.Bid) : null;

        static Vec3 Closest((Vec3 Lo, Vec3 Size) b, Vec3 q) => Vec3.Clamp(q, b.Lo, b.Lo + b.Size);

        /// <summary>world_buttons.gd:535-551 sight_box: a clear line from the head into a take volume (to its nearest
        /// point or its middle; a hit inside the volume, grown 0.25 m, is the machine itself).</summary>
        bool SightBox(IPlayer p, (Vec3 Lo, Vec3 Size) b)
        {
            var eye = p.Position + new Vec3(0, (float)WorldButtonRules.Eye, 0);
            var glo = b.Lo - new Vec3(0.25f);
            var ghi = b.Lo + b.Size + new Vec3(0.25f);
            foreach (var at in new[] { Closest(b, eye), b.Lo + b.Size * 0.5f })
            {
                if (!WallHit(eye, at, null, out var hit) || Vec3.Distance(hit, at) < 0.3f || Vec3.Clamp(hit, glo, ghi) == hit)
                    return true;
            }
            return false;
        }

        public string Pick(Vec3 o, Vec3 dir, Vec3 body, ICollection<Collider>? exclude = null, double reach = WorldButtonRules.Reach)
        {
            dir = Vec3.Normalize(dir);
            float len = Vec3.Distance(o, body) + (float)reach + 0.5f;
            int n = _scene().Raycast(o.ToUnity(), dir.ToUnity(), _hits, len, 1 << PhysicsLayers.ButtonPick, QueryTriggerInteraction.Collide);
            int bi = -1;
            for (int i = 0; i < n; i++)
                if (_hits[i].collider.GetComponent<ButtonTag>() != null && (bi < 0 || _hits[i].distance < _hits[bi].distance))
                    bi = i;
            if (bi < 0)
                return "";
            var hit = _hits[bi];
            var tag = hit.collider.GetComponent<ButtonTag>();
            var at = hit.point.ToGd();
            if (Vec3.Distance(at, body) > reach)
                return "";
            if (tag.Face && Vec3.Dot(o - at, hit.collider.transform.parent.up.ToGd()) < -0.05f)
                return "";
            if (WallHit(o, at, exclude, out var wall) && Vec3.Distance(wall, at) > 0.16f)
                return "";
            return tag.Key;
        }

        /// <summary>The nearest hit on Godot layer 1 (Unity Default) between two points, skipping `exclude` and players.</summary>
        bool WallHit(Vec3 from, Vec3 to, ICollection<Collider>? exclude, out Vec3 at)
        {
            at = default;
            var d = to - from;
            float len = d.Length();
            if (len < 1e-5f)
                return false;
            int n = _scene().Raycast(from.ToUnity(), (d / len).ToUnity(), _hits, len, 1 << 0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if ((exclude != null && exclude.Contains(c)) || c.GetComponentInParent<PlayerBody>() != null)
                    continue;
                if (_hits[i].distance < best)
                {
                    best = _hits[i].distance;
                    at = _hits[i].point.ToGd();
                    any = true;
                }
            }
            return any;
        }

        // ------------------------------------------------------------------ server

        public void Tick(double dt)
        {
            _clock += dt;
            _tick++;
            foreach (var kv in _hoverOf)
            {
                if (!_all.TryGetValue(kv.Value, out var e) || !_in.TryGetValue(kv.Key, out var st))
                    continue;
                if (st.Own == 0 || (st.Raw & MaskBits) == 0 || !e.Hold || !_handlers.TryGetValue(e.Tid, out var h))
                    continue;
                if (Check(kv.Key, e.Tid, e.Bid, false) != "")
                    continue;
                Held++;
                h.OnHold(kv.Key, e.Bid, dt);
            }
        }

        /// <summary>world_buttons.gd:382-424 filter. GameSession calls it before and after the mode's tick; each frame
        /// is filtered once (a frame equal to this tick's filtered output is left alone).</summary>
        public void Filter(GdDict<int, InputFrame> inputs)
        {
            var keys = inputs.Keys();
            for (int ki = 0; ki < keys.Count; ki++)
            {
                int pid = keys[ki];
                var inp = inputs[pid];
                _in.TryGetValue(pid, out var st);
                if (st != null && st.Tick == _tick && Same(inp, st.Out))
                    continue;
                int raw = (int)inp.Held;
                if (st == null)
                {
                    st = new InState { Prev = raw, Raw = raw };
                    _in[pid] = st;
                }
                bool hov = Hovering(pid);
                int edges = raw & ~st.Prev;
                st.Prev = raw;
                st.Raw = raw;
                int own = st.Own;
                if (hov)
                    own |= edges & MaskBits;
                own &= raw;
                st.Own = own;
                if (own != 0)
                {
                    inp.Held = (Buttons)(raw & ~own);
                    Masked++;
                }
                if (inp.Human && (inp.PressCounters != 0 || st.Last[0] >= 0))
                {
                    int pc = inp.PressCounters;
                    for (int i = 0; i < PcNib.Length; i++)
                    {
                        int sh = PcNib[i] * 4;
                        int real = (pc >> sh) & 15;
                        int outv = real;
                        if (st.Last[i] < 0)
                        {
                            st.Last[i] = real;
                            st.Off[i] = 0;
                        }
                        if (hov)
                        {
                            outv = st.Last[i];
                            st.Off[i] = (real - outv) & 15;
                        }
                        else
                            outv = (real - st.Off[i]) & 15;
                        st.Last[i] = outv;
                        pc = (pc & ~(15 << sh)) | (outv << sh);
                    }
                    inp.PressCounters = pc;
                }
                st.Out = inp;
                st.Tick = _tick;
                inputs[pid] = inp;
            }
        }

        static bool Same(in InputFrame a, in InputFrame b) => a.Held == b.Held && a.PressCounters == b.PressCounters && a.Seq == b.Seq
            && a.Move == b.Move && a.Aim == b.Aim && a.Human == b.Human;

        public string Press(int pid, string tid, string bid)
        {
            string err = Check(pid, tid, bid, true);
            string key = Key(tid, bid);
            if (err != "")
            {
                Refused[err] = (Refused.TryGetValue(err, out var c) ? c : 0) + 1;
                if (_logged.Add(pid + "/" + err))
                    _game.Roster.LogLine(GdFormat.F("world buttons: refused %s from %s (%s)", key, (_game.Roster.Players.TryGetValue(pid, out var re) ? re.Name : pid.ToString()), err));
                if (_game.Net.HasLocalPlayer && pid == _game.Net.MyId)
                    ClientNope(key, err);
                else
                    SendNope?.Invoke(pid, key, err);
                if (_handlers.TryGetValue(tid, out var hr) && (err == "team" || err == "disabled" || err == "cooldown"))
                    hr.ButtonRefused(pid, bid, err);
                return err;
            }
            Pressed++;
            var e = _all[key];
            if (e.Cooldown > 0.0)
                _cd[key] = _clock + e.Cooldown;
            if (_game.Net.HasLocalPlayer)
                ClientPressed(key, pid);
            SendPressed?.Invoke(key, pid);
            _handlers[tid].OnButton(pid, bid);
            return "";
        }

        /// <summary>Labs: forget pid's presses this second (world_buttons.gd _rate.erase(pid): a lab presses many buttons in one tick).</summary>
        public void LabResetRate(int pid) => _rate.Remove(pid);

        public string PressKey(int pid, string key) => _all.TryGetValue(key, out var e) ? Press(pid, e.Tid, e.Bid) : "unknown";

        string Check(int pid, string tid, string bid, bool counted)
        {
            string key = Key(tid, bid);
            if (!_all.TryGetValue(key, out var e) || !_handlers.ContainsKey(tid))
                return "unknown";
            if (counted)
            {
                int sec = (int)Math.Floor(_clock);
                var rt = _rate.TryGetValue(pid, out var r) ? r : (-1, 0);
                if (rt.Item1 != sec)
                    rt = (sec, 0);
                rt.Item2++;
                _rate[pid] = rt;
                if (rt.Item2 > WorldButtonRules.Rate)
                    return "rate";
            }
            if (!_game.PlayersByPeer.TryGetValue(pid, out var p) || p == null)
                return "player";
            if (TakeBox(pid, key) is (Vec3, Vec3) tb)
            {
                // a take from a pick volume round a machine (any side): reach to the volume, sight into it
                if (Vec3.Distance(p.Position, Closest(tb, p.Position)) > WorldButtonRules.Reach)
                    return "range";
                if (!SightBox(p, tb))
                    return "sight";
            }
            else
            {
                var at = PosOf(key);
                if (!GdVec.IsFinite(at) || Vec3.Distance(p.Position, at) > WorldButtonRules.Reach)
                    return "range";
                if (!Sight(p, at, e))
                    return "sight";
            }
            if (e.Team >= 0 && _teamOf(pid) != e.Team)
                return "team";
            if (counted && _cd.TryGetValue(key, out var until) && _clock < until)
                return "cooldown";
            if (!_handlers[tid].ButtonEnabled(pid, bid))
                return "disabled";
            return "";
        }

        /// <summary>world_buttons.gd:498-511 sight: a clear line from the head, from in front of the face.</summary>
        bool Sight(IPlayer p, Vec3 at, Btn e)
        {
            var eye = p.Position + new Vec3(0, (float)WorldButtonRules.Eye, 0);
            if (!e.Sphere && Vec3.Dot(eye - at, NormalOf(e)) < -0.05f)
                return false;
            return !WallHit(eye, at, null, out var hit) || Vec3.Distance(hit, at) < 0.2f;
        }

        public bool Hovering(int pid)
        {
            if (!_hoverOf.TryGetValue(pid, out var k) || !_game.PlayersByPeer.TryGetValue(pid, out var p) || p == null)
                return false;
            if (TakeBox(pid, k) is (Vec3, Vec3) tb)
                return Vec3.Distance(p.Position, Closest(tb, p.Position)) <= WorldButtonRules.Reach + 0.6;
            return Vec3.Distance(p.Position, PosOf(k)) <= WorldButtonRules.Reach + 0.6;
        }

        public string HoverOf(int pid) => _hoverOf.TryGetValue(pid, out var k) ? k : "";

        /// <summary>The local player's own hover (world_buttons.gd hover: the client's pick).</summary>
        public string LocalHover { get; private set; } = "";
        string _sentHover = "";
        bool _grabWas, _useWas;
        /// <summary>(labs) presses this peer sent / made for its own player.</summary>
        public int LocalPresses;

        /// <summary>
        /// world_buttons.gd:711-746 _process, the local player's half: pick the button under the camera ray, tell the
        /// server what you aim at (the host directly), and on a fresh press of the mode's first press action (or its
        /// second) press it: the host presses at once, a client sends ButtonMsg (the server's s_press). Unlit: nothing.
        /// grabDown / useDown: whether {grab} / {use} are held now (the sampler's actions).
        /// </summary>
        public void LocalTick(int myId, Vec3? camO, Vec3? camDir, Vec3 body, int myTeam, bool grabDown, bool useDown, Buttons actions,
            Action<ButtonMsg>? toServer)
        {
            string k = camO is Vec3 o && camDir is Vec3 d ? Pick(o, d, body) : "";
            LocalHover = k;
            if (k != _sentHover)
            {
                _sentHover = k;
                if (_game.IsServer)
                    AimAt(myId, k);
                else
                    toServer?.Invoke(new ButtonMsg { Kind = 1, A = k });
            }
            bool grabJust = grabDown && !_grabWas, useJust = useDown && !_useWas;
            _grabWas = grabDown;
            _useWas = useDown;
            bool first = (actions & Buttons.Grab) != 0 ? grabJust : useJust;
            bool second = (actions & Buttons.Grab) != 0 && (actions & Buttons.Use) != 0 && useJust;
            if (k == "" || !(first || second) || !_all.TryGetValue(k, out var e))
                return;
            bool lit = !(e.Team >= 0 && myTeam != e.Team) && (!_handlers.TryGetValue(e.Tid, out var h) || h.ButtonLit(e.Bid));
            if (!lit)
            {
                Clunk(k, 0.3, 1.5);   // (world_buttons.gd:745: an unlit button just clunks)
                return;
            }
            LocalPresses++;
            _predicted[k] = _clock;   // (I animate it now; the server's _c_press for my press is skipped)
            Anim(k);
            if (_game.IsServer)
                Press(myId, e.Tid, e.Bid);
            else
                toServer?.Invoke(new ButtonMsg { Kind = 0, A = e.Tid, B = e.Bid });
        }

        /// <summary>world_buttons.gd:876-898 the hover card under the crosshair: the button's name (the handler's
        /// button_label wins) and its chip ("[cap] press" with the mode's first press action, "RED ONLY" / "not now" when
        /// unlit, else the handler's button_chip, filled for the device). Null: no such button.</summary>
        public (string Name, string Chip)? HoverCard(string key, int myTeam, bool pad, Buttons actions)
        {
            if (!_all.TryGetValue(key, out var e) || !_handlers.TryGetValue(e.Tid, out var hd))
                return null;
            string nm = e.Label;
            string o = hd.ButtonLabel(e.Bid);
            if (o != "")
                nm = o.ToUpperInvariant();
            bool lit = hd.ButtonLit(e.Bid);
            string first = (actions & Buttons.Grab) != 0 ? "grab" : "use";
            string chip = "[" + SmuckoDome.Game.UI.PromptText.CapOf(first, pad) + "] press";
            int t = e.Team;
            bool other = t >= 0 && t < 2 && myTeam != t;
            if (!lit)
                chip = other ? (t == 0 ? "RED" : "BLUE") + " ONLY" : "not now";
            if (!other)
            {
                string c = hd.ButtonChip(e.Bid, lit);   // (the handler says what a press does and costs)
                if (c != "")
                    chip = SmuckoDome.Game.UI.PromptText.FillPrompt(c, pad);
            }
            return (nm, chip);
        }

        public void AimAt(int pid, string key)
        {
            if (key == "" || !_all.ContainsKey(key))
                _hoverOf.Remove(pid);
            else
                _hoverOf[pid] = key;
        }

        // ------------------------------------------------------------------ LEDs

        public void SetLed(string tid, string lid, string text, Rgba? col = null)
        {
            string key = Key(tid, lid);
            if (_srvLed.TryGetValue(key, out var old) && old == text)
                return;
            _srvLed[key] = text;
            SendLed?.Invoke(key, text);
        }

        public void Flash(int pid, string tid, string lid, string text, double secs = 1.4, Rgba? col = null)
        {
            string key = Key(tid, lid);
            if (_game.Net.HasLocalPlayer && pid == _game.Net.MyId)
                ClientFlash(key, text, secs);
            SendFlash?.Invoke(pid, key, text, secs);
        }

        /// <summary>Client (and a host): the server's LED text arrived.</summary>
        public void ClientLed(string key, string text) => _srvLed[key] = text;

        /// <summary>Client: one player's flash.</summary>
        public void ClientFlash(string key, string text, double secs)
        {
            if (!_leds.TryGetValue(key, out var e))
                return;
            e.Flash = text;
            e.FlashUntil = _clock + secs;
        }

        /// <summary>What this peer's LED shows now (world_buttons.gd:806-830 _led_draw): a flash, the handler's own text,
        /// the server's, or its start text. (Drawn by ClientDraw; labs read it.)</summary>
        public string LedShown(string key)
        {
            if (!_leds.TryGetValue(key, out var e))
                return "";
            if (_clock < e.FlashUntil)
                return e.Flash;
            if (_handlers.TryGetValue(e.Tid, out var h) && h.LedTextFor(e.Lid) is LedText lt)
                return lt.Text;
            return _srvLed.TryGetValue(key, out var s) ? s : e.Text;
        }

        /// <summary>Client clock for flashes when this peer is not the server (the server's runs in Tick).</summary>
        public void ClientTick(double dt)
        {
            if (!_game.IsServer)
                _clock += dt;
        }
    }

    /// <summary>The picker collider's button key (Godot set_meta("wbtn") / "wface").</summary>
    public sealed class ButtonTag : MonoBehaviour
    {
        public string Key = "";
        public bool Face = true;
    }
}
