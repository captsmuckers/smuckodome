using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.UI;
using SmuckoDome.Net;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Voice
{
    /// <summary>voice.gd:438 _s_frame (client -&gt; server, unreliable ordered): one encoded 40 ms frame and the send mode.</summary>
    public sealed class VoiceFrameMsg : INetMessage
    {
        public int Mode;
        public byte[] Data = Array.Empty<byte>();
        public void Write(NetWriter w) { w.Byte((byte)Mode); w.VarInt(Data.Length); foreach (var b in Data) w.Byte(b); }
        public void Read(NetReader r)
        {
            Mode = r.Byte();
            int n = (int)Math.Min(r.VarInt(), 4096);
            Data = new byte[n];
            for (int i = 0; i < n; i++) Data[i] = r.Byte();
        }
    }

    /// <summary>voice.gd:518 _c_frame (server -&gt; client): a frame from `From`, flat or positional.</summary>
    public sealed class VoiceRelayMsg : INetMessage
    {
        public int From, Flag;
        public byte[] Data = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(From); w.Byte((byte)Flag); w.VarInt(Data.Length); foreach (var b in Data) w.Byte(b); }
        public void Read(NetReader r)
        {
            From = (int)r.VarInt();
            Flag = r.Byte();
            int n = (int)Math.Min(r.VarInt(), 4096);
            Data = new byte[n];
            for (int i = 0; i < n; i++) Data[i] = r.Byte();
        }
    }

    /// <summary>voice.gd:634 _c_fx (reliable): who sounds like what, and who is heard further.</summary>
    public sealed class VoiceFxMsg : INetMessage
    {
        public readonly List<(int Pid, string Fx, double Boost)> Rows = new List<(int, string, double)>();
        public void Write(NetWriter w)
        {
            w.VarInt(Rows.Count);
            foreach (var (p, f, b) in Rows) { w.VarInt(p); w.String(f); w.Double(b); }
        }
        public void Read(NetReader r)
        {
            Rows.Clear();
            long n = r.VarInt();
            for (long i = 0; i < n && i < 256; i++)
                Rows.Add(((int)r.VarInt(), r.String(), r.Double()));
        }
    }

    /// <summary>
    /// scripts/voice.gd on every peer (GameSession.Voice; the dedicated server only relays).
    /// Sending: a capture (the mic, the --voice-test-tone tone, or a test's queue) -&gt; 16 kHz -&gt; 40 ms frames -&gt; the
    /// gate (push-to-talk, open mic over the threshold, off; nothing while typing or unfocused) -&gt; IMA ADPCM (Core
    /// VoiceCodec) -&gt; the server. The server relays each frame to whoever should hear it (Core VoiceRules.RelayTargets:
    /// proximity / team / both, results everyone, Range + 2 + any boost), keeps each speaker's loudness (Level), and
    /// sends the effects table (an explicit SetEffect wins over the mode's VoiceFx; range boosts) when it changes and to
    /// every joiner. Receiving: per speaker a flat or positional VoiceSpeaker with the jitter queue; never your own voice;
    /// muted names are dropped. Speaking makes the character bob a little.
    /// </summary>
    public sealed class VoiceNet : IDisposable
    {
        readonly GameSession _s;
        readonly Roster _ro;
        readonly INetFacade _net;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        static readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew();
        /// <summary>Milliseconds (tests can move it).</summary>
        public Func<long> Ms = () => _sw.ElapsedMilliseconds;

        // server
        readonly VoiceInRate _inRate = new VoiceInRate();
        readonly Dictionary<int, (double Level, long At)> _lvl = new Dictionary<int, (double, long)>();
        readonly Dictionary<int, string> _fxSet = new Dictionary<int, string>();
        readonly Dictionary<int, double> _boostSet = new Dictionary<int, double>();
        object? _fxMode;
        GdDict<int, (string Fx, double Boost)> _fxSent = new GdDict<int, (string, double)>();
        double _fxT;
        public readonly Dictionary<int, int> Relayed = new Dictionary<int, int>();

        // client
        public IVoiceCapture? Capture;
        public bool TestTone;
        public int TestMode = -1;
        readonly VoiceCodec _enc = new VoiceCodec();
        readonly List<float> _buf = new List<float>();
        double _openHold, _txHold;
        public bool Transmitting { get; private set; }
        /// <summary>The RMS of the last captured frame, gate or not (Settings &gt; Voice's meter).</summary>
        public double LastMicRms;
        double _myRms;
        public readonly Dictionary<int, string> Fx = new Dictionary<int, string>();
        public readonly Dictionary<int, double> Boost = new Dictionary<int, double>();
        public readonly Dictionary<int, long> Talking = new Dictionary<int, long>();
        readonly Dictionary<int, (double Rms, long At)> _heard = new Dictionary<int, (double, long)>();
        readonly Dictionary<int, double> _env = new Dictionary<int, double>();
        readonly Dictionary<int, Dictionary<int, VoiceSpeaker>> _outs = new Dictionary<int, Dictionary<int, VoiceSpeaker>>();
        readonly Dictionary<int, float> _bobBase = new Dictionary<int, float>();
        GameObject? _root;
        public int Sent, SentBytes, RxFlat, RxPos;
        public readonly Dictionary<int, int> Rx = new Dictionary<int, int>();
        /// <summary>Echo zones (ModeBase.EchoZone): the mode that made it (Godot's Area3D went with its mode), Unity-space
        /// centre, size, amount.</summary>
        public readonly List<(object Owner, Vector3 C, Vector3 Size, double Amount)> EchoZones = new List<(object, Vector3, Vector3, double)>();

        public static void RegisterMessages(INetFacade net)
        {
            net.Register<VoiceFrameMsg>(MessageIds.VoiceFrame);
            net.Register<VoiceRelayMsg>(MessageIds.VoiceRelay);
            net.Register<VoiceFxMsg>(MessageIds.VoiceFx);
        }

        public VoiceNet(GameSession s, INetFacade net, Roster roster)
        {
            _s = s;
            _net = net;
            _ro = roster;
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<VoiceFrameMsg>((pid, m) => OnFrame(pid, m.Mode, m.Data)));
                roster.PlayerJoined += SendFx;
            }
            else
            {
                _subs.Add(net.OnClient<VoiceRelayMsg>(m => OnRelay(m.From, m.Flag, m.Data)));
                _subs.Add(net.OnClient<VoiceFxMsg>(OnFx));
            }
        }

        /// <summary>Drop the zones of modes that are gone.</summary>
        public void PruneZones() => EchoZones.RemoveAll(z => !ReferenceEquals(z.Owner, _s.Mode));

        public void Dispose()
        {
            foreach (var x in _subs) x.Dispose();
            _subs.Clear();
            _ro.PlayerJoined -= SendFx;
            Capture?.Stop();
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _root = null;
            _outs.Clear();
        }

        bool Dedicated => _ro.Dedicated;
        int Me => _net.MyId;

        // ------------------------------------------------------------------ prefs ([voice])

        public static string Pref(string key)
        {
            string? v = UserSettings.Get("voice." + key);
            if (v != null)
                return v;
            var d = VoiceRules.Defaults.Get(key, "");
            return d is bool b ? (b ? "1" : "0") : d is double x ? UserSettings.Str(x) : d is List<object?> ? "" : GdVar.Str(d);
        }

        public static double PrefD(string key) => double.TryParse(Pref(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0.0;
        public static bool PrefB(string key) => Pref(key) == "1";
        public static void SetPref(string key, string v) => UserSettings.Set("voice." + key, v);
        public static HashSet<string> Muted() => new HashSet<string>(Pref("muted").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));

        public static void SetMuted(string name, bool on)
        {
            var m = Muted();
            if (on) m.Add(name); else m.Remove(name);
            SetPref("muted", string.Join("|", m));
        }

        public int VoiceMode() => TestMode >= 0 ? TestMode : VoiceRules.ModeIndex(Pref("mode"));
        public bool IsMuted(int pid) => _ro.Players.TryGetValue(pid, out var e) && Muted().Contains(e.Name);
        public bool IsTalking(int pid) => Ms() - (Talking.TryGetValue(pid, out var t) ? t : -100000) < 300;

        // ------------------------------------------------------------------ server

        /// <summary>voice.gd:439-454 _s_frame: a known peer, a whole frame, at most 40 a second.</summary>
        public void OnFrame(int pid, int mode, byte[] data)
        {
            if (!_ro.Players.ContainsKey(pid) || data.Length != VoiceCodec.Bytes)
                return;
            if (!_inRate.Allow(pid, Ms()))
                return;
            Relay(pid, Math.Clamp(mode, 0, 2), data);
            FrameIn?.Invoke(pid, data);
        }

        /// <summary>Server: a whole voice frame came in from a player (pid, the encoded frame): the casino's bartender
        /// listens to push-to-talk near her counter.</summary>
        public event Action<int, byte[]>? FrameIn;

        /// <summary>chat.gd:98-104 team_of_peer: the body's team, else the mode's teams, else -1.</summary>
        public int TeamOf(int pid)
        {
            if (_s.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid && p.Team >= 0)
                return p.Team;
            if (_s.Mode != null && _s.Mode.Teams.Has(pid))
                return _s.Mode.Teams[pid];
            return -1;
        }

        Vec3? BodyAt(int pid) => _s.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? p.Position : (Vec3?)null;

        /// <summary>voice.gd:499-515 relay.</summary>
        public void Relay(int from, int mode, byte[] data)
        {
            long now = Ms();
            (double Level, long At) l = _lvl.TryGetValue(from, out var v) ? v : (0.0, 0L);
            _lvl[from] = (VoiceRules.Smooth(l.Level, l.At, now, VoiceCodec.Level(data)), now);
            var targets = VoiceRules.RelayTargets(from, mode, _ro.Players.Keys(), BodyAt, TeamOf, _s.State == "results",
                _boostSet.TryGetValue(from, out var b) ? b : 0.0);
            foreach (var (to, flag) in targets)
            {
                Relayed[to] = (Relayed.TryGetValue(to, out var n) ? n : 0) + 1;
                if (to == Me)
                {
                    if (!Dedicated)
                        OnRelay(from, flag, data);
                }
                else
                    _net.ToPeer(to, new VoiceRelayMsg { From = from, Flag = flag, Data = data }, Delivery.UnreliableOrdered);
            }
        }

        /// <summary>voice.gd:587-591 level: a speaker's recent loudness (0 when silent).</summary>
        public double Level(int pid) => _lvl.TryGetValue(pid, out var l) ? VoiceRules.LevelNow(l.Level, l.At, Ms()) : 0.0;

        void CheckMode()
        {
            if (!ReferenceEquals(_s.Mode, _fxMode))
            {
                _fxMode = _s.Mode;
                _fxSet.Clear();
                _boostSet.Clear();
            }
        }

        /// <summary>voice.gd:562-572 set_effect ("" = none; an unknown name is refused).</summary>
        public void SetEffect(int pid, string fx)
        {
            CheckMode();
            if (fx != "" && Array.IndexOf(VoiceRules.Effects, fx) < 0)
            {
                Debug.LogWarning("voice: unknown effect '" + fx + "'");
                return;
            }
            if (fx == "") _fxSet.Remove(pid); else _fxSet[pid] = fx;
            FxPoll();
        }

        /// <summary>voice.gd:578-584 set_range_boost (0 ends it).</summary>
        public void SetRangeBoost(int pid, double metres)
        {
            CheckMode();
            if (metres <= 0) _boostSet.Remove(pid); else _boostSet[pid] = metres;
            FxPoll();
        }

        /// <summary>The server's tick: the effects table 5 times a second.</summary>
        public void ServerTick(double dt)
        {
            _fxT -= dt;
            if (_fxT <= 0)
            {
                _fxT = VoiceRules.FxPoll;
                FxPoll();
            }
        }

        /// <summary>voice.gd:602-623 _fx_poll.</summary>
        public void FxPoll()
        {
            if (!_net.IsServer)
                return;
            CheckMode();
            var m = _s.Mode;
            var st = VoiceRules.FxTable(_ro.Players.Keys(), _fxSet, _boostSet, m != null ? pid => m.VoiceFx(pid) : (Func<int, string>?)null);
            if (VoiceRules.SameTable(st, _fxSent))
                return;
            _fxSent = st;
            foreach (int to in _ro.Players.Keys())
                SendFx(to);
        }

        public GdDict<int, (string Fx, double Boost)> FxSent => _fxSent;

        void SendFx(int to)
        {
            var msg = new VoiceFxMsg();
            foreach (var k in _fxSent.Keys())
                msg.Rows.Add((k, _fxSent[k].Fx, _fxSent[k].Boost));
            if (to == Me)
            {
                if (!Dedicated)
                    OnFx(msg);
            }
            else
                _net.ToPeer(to, msg, Delivery.Reliable);
        }

        // ------------------------------------------------------------------ client

        void OnFx(VoiceFxMsg m)
        {
            Fx.Clear();
            Boost.Clear();
            foreach (var (p, f, b) in m.Rows)
            {
                if (f != "") Fx[p] = f;
                if (b > 0) Boost[p] = b;
            }
            foreach (var pid in _outs.Keys)
                Route(pid);
        }

        /// <summary>voice.gd:519-539 _c_frame.</summary>
        public void OnRelay(int from, int flag, byte[] data)
        {
            if (Dedicated || from == Me)
                return;   // never your own voice
            Rx[from] = (Rx.TryGetValue(from, out var n) ? n : 0) + 1;
            if (flag == VoiceRules.Pos) RxPos++; else RxFlat++;
            long now = Ms();
            Talking[from] = now;
            if (IsMuted(from))
                return;
            var pcm = VoiceCodec.Decode(data);
            _heard[from] = (VoiceCodec.Rms(pcm), now);
            var sp = SpeakerOf(from, flag);
            sp.Playout.Push(pcm, now / 1000.0);
            if (flag == VoiceRules.Pos)
                Place(from);
        }

        public VoiceSpeaker SpeakerOf(int pid, int flag)
        {
            if (!_outs.TryGetValue(pid, out var d))
                _outs[pid] = d = new Dictionary<int, VoiceSpeaker>();
            if (!d.TryGetValue(flag, out var sp))
            {
                _root ??= new GameObject("Voice");
                d[flag] = sp = VoiceSpeaker.Make(_root.transform, "voice_" + pid + (flag == VoiceRules.Pos ? "_3d" : "_2d"), flag == VoiceRules.Pos);
                Route(pid);
            }
            return sp;
        }

        public IEnumerable<VoiceSpeaker> SpeakersOf(int pid) => _outs.TryGetValue(pid, out var d) ? d.Values : (IEnumerable<VoiceSpeaker>)Array.Empty<VoiceSpeaker>();

        /// <summary>voice.gd:649-656 _route: the speaker's effect (dry when effects are off).</summary>
        void Route(int pid)
        {
            string f = PrefB("fx_on") && Fx.TryGetValue(pid, out var x) ? x : "";
            foreach (var sp in SpeakersOf(pid))
                sp.SetFx(f);
        }

        /// <summary>voice.gd:542-555 _place: at the speaker's head, faded by the distance from you (or the camera).</summary>
        void Place(int pid)
        {
            if (!_outs.TryGetValue(pid, out var d) || !d.TryGetValue(VoiceRules.Pos, out var sp) || !_s.PlayersByPeer.TryGetValue(pid, out var sb) || sb == null || !sb.Valid)
                return;
            var at = sb.DrawnPosition.ToUnity() + Vector3.up * 1.4f;
            sp.transform.position = at;
            Vector3 from = _s.PlayersByPeer.TryGetValue(Me, out var lb) && lb != null && lb.Valid ? lb.DrawnPosition.ToUnity()
                : _s.RigImpl != null && _s.RigImpl.Cam != null ? _s.RigImpl.Cam.transform.position : at;
            double r = VoiceRules.Range + (Boost.TryGetValue(pid, out var b) ? b : 0.0);
            sp.SetVolume(VoiceRules.Gain(Vector3.Distance(from, at), r), PrefD("voice_vol") * SmuckoDome.Game.Audio.Volumes.Get("Master"));
            double echo = 0;
            if (PrefB("fx_on"))
                foreach (var (owner, c, size, amount) in EchoZones)
                {
                    if (!ReferenceEquals(owner, _s.Mode))
                        continue;   // (another mode's room)
                    var h = size * 0.5f;
                    var q = at - c;
                    if (Mathf.Abs(q.x) <= h.x && Mathf.Abs(q.y) <= h.y && Mathf.Abs(q.z) <= h.z)
                        echo = Math.Max(echo, amount);
                }
            sp.SetEcho(echo);
        }

        /// <summary>voice.gd:407-421 _gate.</summary>
        bool Gate(float[] frame, bool pttHeld, bool typing)
        {
            if (TestTone)
                return true;
            if (typing || !Application.isFocused && Capture is MicCapture)
                return false;
            switch (Pref("input"))
            {
                case "ptt": return pttHeld;
                case "open": return VoiceRules.OpenMic(ref _openHold, VoiceCodec.Rms(frame), PrefD("threshold"));
            }
            return false;
        }

        /// <summary>voice.gd:424-435 _frame.</summary>
        void SendFrame(float[] frame, bool pttHeld, bool typing)
        {
            if (!Gate(frame, pttHeld, typing))
                return;
            _txHold = 0.15;
            _myRms = VoiceCodec.Rms(frame);
            var data = _enc.Encode(frame);
            Sent++;
            SentBytes += data.Length;
            if (_net.IsServer)
            {
                Relay(Me, VoiceMode(), data);
                FrameIn?.Invoke(Me, data);   // (who hosts and plays talks to her too: 2026-12-22, she never heard the owner)
            }
            else
                _net.ToServer(new VoiceFrameMsg { Mode = VoiceMode(), Data = data }, Delivery.UnreliableOrdered);
        }

        /// <summary>voice.gd:354-391 _process (a human client's frame; the host's too): capture, send, play, place, bob.</summary>
        public void ClientTick(double dt, bool pttHeld, bool typing)
        {
            if (Dedicated)
                return;
            if (TestTone && Capture is not ToneCapture)
                Capture = new ToneCapture();
            if (Capture != null && Capture.Running)
                Capture.Read(_buf, dt);
            else
                _buf.Clear();
            while (_buf.Count >= VoiceCodec.Frame)
            {
                var f = _buf.GetRange(0, VoiceCodec.Frame).ToArray();
                _buf.RemoveRange(0, VoiceCodec.Frame);
                LastMicRms = VoiceCodec.Rms(f);
                SendFrame(f, pttHeld, typing);
            }
            if (_buf.Count > VoiceCodec.Frame * 8)
                _buf.Clear();   // (after a hitch: don't send old audio)
            _txHold = Math.Max(_txHold - dt, 0.0);
            Transmitting = _txHold > 0.0;
            double now = Ms() / 1000.0;
            foreach (var pid in new List<int>(_outs.Keys))
            {
                if (!_ro.Players.ContainsKey(pid))
                {
                    foreach (var sp in _outs[pid].Values)
                        UnityEngine.Object.Destroy(sp.gameObject);
                    _outs.Remove(pid);
                    continue;
                }
                foreach (var sp in _outs[pid].Values)
                {
                    sp.Playout.Tick(now);
                    if (!sp.Positional)
                        sp.SetVolume(1.0, PrefD("voice_vol") * SmuckoDome.Game.Audio.Volumes.Get("Master"));
                    if (sp.Fx == "drunk" || sp.Fx == "wasted")
                        sp.Src.pitch = (float)VoiceRules.WobblePitch(sp.Fx, now);   // (voice.gd _wobble)
                }
                Place(pid);
            }
            BobTick(dt);
            if (EchoZones.Count > 32)
                PruneZones();
        }

        /// <summary>voice.gd:662-684 _bob_tick: a speaker's character bounces with the loudness heard (you: sent).</summary>
        void BobTick(double dt)
        {
            long now = Ms();
            var lv = new Dictionary<int, double>();
            foreach (var kv in _heard)
                lv[kv.Key] = now - kv.Value.At < 120 ? kv.Value.Rms : 0.0;
            if (Transmitting || _env.ContainsKey(Me))
                lv[Me] = Transmitting ? _myRms : 0.0;
            foreach (var kv in lv)
            {
                int pid = kv.Key;
                double e = VoiceRules.BobEnvelope(_env.TryGetValue(pid, out var pe) ? pe : 0.0, kv.Value, dt);
                if (!(_s.PlayersByPeer.TryGetValue(pid, out var b) && b is PlayerBody pb && pb.Rig != null))
                {
                    _env.Remove(pid);
                    _heard.Remove(pid);
                    continue;
                }
                var h = pb.Rig.Holder;
                if (!_bobBase.TryGetValue(pid, out var y0))
                    _bobBase[pid] = y0 = h.localPosition.y;
                double off = VoiceRules.BobOffset(e, now, pid);
                if (off == 0.0)
                {
                    _env.Remove(pid);
                    _heard.Remove(pid);
                }
                else
                    _env[pid] = e;
                var lp = h.localPosition;
                h.localPosition = new Vector3(lp.x, y0 + (float)off, lp.z);
            }
        }

        /// <summary>Settings changed: effects on / off, the volume (voice.gd apply_prefs).</summary>
        public void ApplyPrefs()
        {
            foreach (var pid in _outs.Keys)
                Route(pid);
            if (Capture is MicCapture mic)
            {
                mic.SetDevice(Pref("device"));
                mic.Gain = PrefD("mic_vol");
                if (Pref("input") == "off") mic.Stop(); else mic.Start();
            }
        }
    }
}
