using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>A mode sound to every client (message 703): game.gd's game.sfx(event, pos, size, pitch) broadcast. Audio
    /// isn't played in Unity yet (S-AUD): each peer tallies what it would play (<see cref="FloorIsLavaMode.Heard"/>).</summary>
    public sealed class LavaSfxMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 Pos;
        public float Size = 1f, Pitch = 1f;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Pos.X); w.Float(Pos.Y); w.Float(Pos.Z); w.Float(Size); w.Float(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); Pos = new Vec3(r.Float(), r.Float(), r.Float()); Size = r.Float(); Pitch = r.Float(); }
    }

    /// <summary>
    /// Card P4-FIL-23 (sound half of FIL-17): the server's sounds go out as LavaSfxMsg (the host hears its own); the
    /// clients tally them, fil_hatch once per lid as it swings up (game.gd:2711), and the lava ambience level
    /// (game.gd:2659-2690 _amb_tick: lava_amb_db of the lava's height under your feet). Audio.tally becomes
    /// <see cref="Heard"/> (what this peer would play) and <see cref="SfxSent"/> (what the server sent).
    /// The labs lava_sfx / lava_sfx_net (game.gd:4452-4590) are at the end.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        /// <summary>What this peer would have played (Godot Audio.tally).</summary>
        public readonly GdDict<string, int> Heard = new GdDict<string, int>();
        /// <summary>Server: what it sent (game.sfx calls).</summary>
        public readonly GdDict<string, int> SfxSent = new GdDict<string, int>();
        /// <summary>game.gd amb_db: the lava ambience level now (dB).</summary>
        public double AmbDb = -80.0;
        /// <summary>lava_sfx_net: the --join client's last tally (game.gd lab_heard).</summary>
        public GdDict<string, int> LabHeard = new GdDict<string, int>();
        double _heardRepT;

        void SfxSetup()
        {
            Game.Net.Register<LavaSfxMsg>((ushort)(MessageIds.FloorIsLava + 3));
            _subs.Add(Game.Net.OnClient<LavaSfxMsg>(m =>
            {
                if (!Game.IsServer)
                    Hear(m.Ev);
            }));
        }

        void Hear(string ev) => Heard[ev] = Heard.Get(ev, 0) + 1;

        /// <summary>game.sfx on the server: the host plays it (if it has a player), every client gets it.</summary>
        void SfxOut(string ev, Vec3 pos, double size, double pitch)
        {
            SfxSent[ev] = SfxSent.Get(ev, 0) + 1;
            Game.Sfx(ev, pos, size, pitch);
            if (Game.Net.HasLocalPlayer)
                Hear(ev);
            var m = new LavaSfxMsg { Ev = ev, Pos = pos, Size = (float)size, Pitch = (float)pitch };
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    Game.Net.ToPeer(pid, m, Delivery.Unreliable);
        }

        /// <summary>game.gd:2659-2681 _amb_tick (data only): your feet over the lava (the camera when you're out).</summary>
        void AmbTick(LavaStateMsg st)
        {
            var me = PlayerOf(Game.Net.MyId);
            Vec3 at;
            if (me != null && !st.O.Contains(Game.Net.MyId))
                at = me.Position - new Vec3(0, 0.85f, 0);
            else if (Gs.RigImpl != null)
                at = Gs.RigImpl.CamPosition;
            else
                return;
            AmbDb = LavaRules.LavaAmbDb(at.Y - _clY);
            // (game.gd:2669-2676: the lava's rumble, an unpositioned loop that follows you, eased to its level)
            if (_amb == null)
            {
                _amb = SmuckoDome.Game.Audio.AudioSystem.LoopPlayer(gameObject, "fil_lava_loop", -80.0);
                if (_amb == null)
                    return;
                _amb.spatialBlend = 0f;
                _ambDbNow = -80.0;
            }
            _ambDbNow = GdMath.Lerp(_ambDbNow, AmbDb, 0.1);
            _amb.volume = (float)(Math.Pow(10.0, _ambDbNow / 20.0) * SmuckoDome.Game.Audio.Volumes.Gain("SFX"));
            _amb.pitch = (float)(0.9 + 0.15 * GdMath.Clamp(1.0 - (at.Y - _clY) / 9.0, 0.0, 1.0));
        }

        UnityEngine.AudioSource? _amb;
        double _ambDbNow = -80.0;

        /// <summary>game.gd:2636-2640: a lava_sfx_net client sends its tally twice a second.</summary>
        void HeardReportTick(double dt)
        {
            if (Game.IsServer || Lab != "lava_sfx_net")   // (Godot: the --join client's --lab=lava_sfx_client)
                return;
            _heardRepT -= dt;
            if (_heardRepT > 0.0)
                return;
            _heardRepT = 0.5;
            var d = new GdDict<string, object?>();
            foreach (var kv in Heard)
                d[kv.Key] = (long)kv.Value;
            Game.Net.ToServer(new LavaLabMsg { Tag = "heard", Json = GdJson.Stringify(d) }, Delivery.Reliable);
        }

        void OnHeardMsg(LavaLabMsg m)
        {
            if (m.Tag != "heard" || !(GdJson.Parse(m.Json) is GdDict<string, object?> d))
                return;
            var o = new GdDict<string, int>();
            foreach (var kv in d)
                o[kv.Key] = (int)GdVar.Float(kv.Value);
            LabHeard = o;
        }

        // ------------------------------------------------------------------ lava_sfx / lava_sfx_net (game.gd:4452-4590)

        sealed class SfxRun
        {
            public double T;
            public int Ph;
            public double? HeardT, AmbFar, AmbNear, OpenT, HotT;
            public bool Toast;
            public GdDict<string, int> Base = new GdDict<string, int>();
        }
        SfxRun? _ls;
        /// <summary>lava_sfx_net: the test says when its client is in (Godot spawned the --join process itself).</summary>
        public bool LabClientIn;

        void LabSfxTick(double dt)
        {
            _ls ??= new SfxRun();
            _ls.T += dt;
            double t = _ls.T;
            int ph = _ls.Ph;
            var host = Host;
            var bots = new List<int>(MyBots);
            var a = bots.Count > 0 ? PlayerOf(bots[0]) : null;
            var b = bots.Count > 1 ? PlayerOf(bots[1]) : null;
            if (host == null || a == null || b == null)
                return;
            bool net = Lab == "lava_sfx_net";
            R.LabSafe[1] = true;
            R.LabSafe[a.PeerId] = true;
            Inp(b.PeerId, Vec2.Zero, 0);
            if (t > (net ? 200.0 : 90.0))
            {
                LabSfxDone(new List<string> { "timeout in phase " + ph + (net && LabHeard.IsEmpty ? " (the client never reported)" : "") });
                return;
            }
            switch (ph)
            {
                case 0:
                    if (t < 0.5)
                        return;
                    if (net)
                    {
                        if (LabHeard.IsEmpty)
                            return;
                        _ls.HeardT ??= t;
                        if (t - _ls.HeardT.Value < 3.0)
                            return;
                    }
                    LabRespawn(host, new Vec3(-6, 0.95f, 4));
                    var w0 = Tower.Routes[0][0][0];
                    LabRespawn(a, w0.P + new Vec3(0, 0.95f, 0));
                    R.BotPlan[a.PeerId] = new LavaBotPlan { K = 0, R = 0, I = 0, T = 0.0, Wait = 0.6, Tries = 0 };
                    LabRespawn(b, new Vec3(4, 3.4f, 3));
                    R.LavaY = LavaRules.Lava0;
                    for (int f = 0; f < LB.NF; f++)
                        R.Lk[f] = 0;
                    R.ApplyLids();
                    R.Clock = LavaRules.Grace - 0.4;
                    R.Rising = false;
                    _ls.Base = new GdDict<string, int>();
                    foreach (var kv in LabHeard)
                        _ls.Base[kv.Key] = kv.Value;
                    Heard.Clear();
                    _ls.Ph = 1;
                    _ls.T = 0.0;
                    break;
                case 1:
                {
                    if (t > 0.3 && _ls.AmbFar == null)
                        _ls.AmbFar = AmbDb;
                    R.LavaTick(dt);
                    if (R.Lk[0] == 1 && _ls.OpenT == null)
                    {
                        _ls.OpenT = t;
                        R.Pause = 1.0;
                    }
                    if (_ls.OpenT != null)
                        R.LavaY = Math.Min(R.LavaY, 0.8);
                    if (R.LavaY > 0.6 && _ls.AmbNear == null)
                        _ls.AmbNear = AmbDb;
                    R.TouchTick(dt);
                    if (R.Fire.Has(b.PeerId) && _ls.HotT == null)
                        _ls.HotT = t;
                    if (_ls.HotT != null && !R.Toast.Has(b.PeerId) && t - _ls.HotT.Value > LavaRules.Immune + 0.3)
                        LabRespawn(b, new Vec3(4, (float)(R.LavaY + 0.6), 3));   // back in: toasted this time
                    bool moved = Heard.Get("fil_climb", 0) >= 1 && Heard.Get("fil_mantle", 0) >= 1;
                    if ((R.Toast.Has(b.PeerId) && moved && _ls.AmbNear != null) || t > 40.0)
                    {
                        _ls.Toast = R.Toast.Has(b.PeerId);
                        LabRespawn(host, new Vec3(8, (float)(LB.B(LB.NF) + 1.0), -4));
                        _ls.Ph = 2;
                        _ls.T = 0.0;
                    }
                    break;
                }
                case 2:
                    R.FloorTick();
                    if (t > 1.5)
                    {
                        _ls.Ph = 3;
                        _ls.T = 0.0;
                    }
                    break;
                case 3:
                {
                    if (t < (net ? 2.5 : 0.0))
                        return;
                    var want = new GdDict<string, int> { ["fil_surge"] = 2, ["fil_hatch"] = 3, ["fil_sizzle"] = 2, ["fil_land"] = 1, ["fil_mantle"] = 1, ["fil_climb"] = 1, ["fil_roof"] = 1 };
                    var f = new List<string>();
                    var got = new GdDict<string, object?>();
                    foreach (var kv in want)
                    {
                        int n = Heard.Get(kv.Key, 0);
                        got[kv.Key] = (long)n;
                        if (n < kv.Value)
                            f.Add(GdFormat.F("%s: %d (want %d+)", kv.Key, (long)n, (long)kv.Value));
                    }
                    LabM["host_heard"] = got;
                    var sent = new GdDict<string, object?>();
                    foreach (var kv in SfxSent)
                        sent[kv.Key] = (long)kv.Value;
                    LabM["server_sent"] = sent;
                    if (Heard.Get("fil_hatch", 0) != 3)
                        f.Add("fil_hatch should play once per lid (3), got " + Heard.Get("fil_hatch", 0));
                    if (!_ls.Toast)
                        f.Add("bot B never got toasted");
                    LabM["amb_far"] = Math.Round(_ls.AmbFar ?? 0.0, 1);
                    LabM["amb_near"] = Math.Round(_ls.AmbNear ?? -99.0, 1);
                    if (!((double)LabM["amb_near"]! > (double)LabM["amb_far"]! + 3.0))
                        f.Add("the ambience isn't louder with the lava at your feet");
                    var curve = new List<object?>();
                    double prev = double.PositiveInfinity;
                    foreach (double d in new[] { 0.0, 1.0, 3.0, 9.0, 18.0, 30.0 })
                    {
                        double c = Math.Round(LavaRules.LavaAmbDb(d), 1);
                        if (c > prev)
                            f.Add("the ambience gets louder further away");
                        prev = c;
                        curve.Add(c);
                    }
                    LabM["amb_curve"] = curve;
                    if (prev > -79.0)
                        f.Add("the ambience is still on two floors up");
                    if (net)
                    {
                        var cl = new GdDict<string, object?>();
                        foreach (var kv in want)
                        {
                            int n = LabHeard.Get(kv.Key, 0) - _ls.Base.Get(kv.Key, 0);
                            cl[kv.Key] = (long)n;
                            if (n < kv.Value)
                                f.Add(GdFormat.F("client %s: %d (want %d+)", kv.Key, (long)n, (long)kv.Value));
                        }
                        LabM["client_heard"] = cl;
                        bool cp = false;
                        foreach (var p in Players())
                            if (p.PeerId != 1 && !Game.Roster.IsBot(p.PeerId))
                                cp = true;
                        LabM["client_is_peer"] = cp;
                        if (!cp)
                            f.Add("no real --join client");
                    }
                    LabSfxDone(f);
                    break;
                }
            }
        }

        void LabSfxDone(List<string> f)
        {
            if (f.Count > 0)
                LabM["FAIL"] = string.Join("; ", f);
            Report();
        }
    }
}
