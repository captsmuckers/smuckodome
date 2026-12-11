using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Paintball;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Backyard Paintball's network labs with a real client in-process (cards P4-PB-24/25): paintball_sfx_net
    /// (pb_lab.gd:1219-1310) and paintball_gunfeel (pb_feel_lab.gd, behind 60 +- 10 ms of fake lag). Godot spawned a
    /// --join process; here the client is a second SessionPeer and the test reads both modes directly.
    /// </summary>
    public class PaintballNetLabTests
    {
        static PaintballMode? ModeOf(SessionPeer p) => p.Session.Mode as PaintballMode;

        /// <summary>paintball_sfx_net: the client hears the host's MARKER, its own out sting and kill confirm, the other
        /// player's reload and the splat; never the host's hit markers or its own SLUGGER echoed; the host hears the client's
        /// SLUGGER and its own cues. (Godot on this PC: client marker 3, out 1, confirm 1, reload 1, splat 9; host slugger 1,
        /// hit 2, confirm 1, out 1.)</summary>
        [UnityTest]
        public IEnumerator SfxNet()
        {
            PaintballMode.LabOverride = "paintball_sfx_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(7846, dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("paintball");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is PaintballMode, 10, "the mode loaded");
                var m = (PaintballMode)srv.Session.Mode!;
                var cl = DeadlineLabTests.Join(7846, "Ears", kids);
                yield return NetHandshakeTests.Until(() => ModeOf(cl) is PaintballMode cm && cm.Map != null, 30, "the client built the map");
                var c = ModeOf(cl)!;
                m.LabHeardSource = () =>
                {
                    var d = new Dictionary<string, int>(c.Heard);
                    if (d.Count == 0) d["_"] = 0;   // (reports have started)
                    return d;
                };
                yield return NetHandshakeTests.Until(() => m.LabDone, 160, "the lab's verdict");
                Debug.Log("PCLAB paintball_sfx_net " + GdJson.Stringify(m.LabM));
                Assert.IsTrue(m.LabM.TryGetValue("ok", out var ok) && ok is bool b && b, m.LabM.TryGetValue("FAIL", out var fl) ? (string)fl! : "");
            }
            finally
            {
                PaintballMode.LabOverride = "";
                foreach (var k in kids) k.Dispose();
            }
        }

        static readonly string[] Steps = { "fire", "miss", "head", "refuse", "known", "hold", "reload", "hurt", "spread", "wrong" };
        static readonly Vec3 Me = new Vec3(-4, 1.0f, 6), Enemy = new Vec3(4, 1.0f, 6);

        sealed class ClStep
        {
            public string Step = "", How = "lmb";
            public Vec3 Tgt;
            public double T, Hold;
            public bool Down, Up, Sent, Watch;
            public int AliveBefore, AliveAfter = -1;
            public Dictionary<string, int> BaseHm = new Dictionary<string, int>();
            public int Shots, Cut, Late, Refused, Empty, Rl, Fires, Delays;
            public Dictionary<string, double>? Rep;
        }

        static int Tal(PaintballMode c, string ev) => c.Heard.TryGetValue(ev, out var n) ? n : 0;
        static int Fires(PaintballMode c) => Tal(c, "pnt_marker") + Tal(c, "pnt_slugger") + Tal(c, "pnt_splatter");

        /// <summary>paintball_gunfeel (pb_feel_lab.gd): a client behind 60 +- 10 ms of fake lag aims and clicks like a person.
        /// fire / miss / head: the shot on the frame of the press, 1 local = 1 server shot, no echo, the predicted marker
        /// confirmed (head: upgraded); refuse: drawn, refused, cut, the marker cancelled; known: only the empty click; hold:
        /// drawn - cut = fired; reload: one hopper sound, the server reloads; hurt: felt once; spread: the client's and the
        /// server's seeded deviations match; wrong: a marker on someone the server already counted out is cancelled within
        /// a marker's 280 ms.</summary>
        [UnityTest]
        public IEnumerator GunFeel()
        {
            PaintballMode.LabOverride = "paintball_gunfeel";
            var kids = new List<SessionPeer>();
            var fails = new List<string>();
            var res = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(7847, dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("paintball");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is PaintballMode, 10, "the mode loaded");
                var m = (PaintballMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,0", new GodotRng(67))!);
                int relay = proxy.Start("127.0.0.1", 7847);
                var cl = DeadlineLabTests.Join(7847, "Gunner", kids, relay);
                yield return NetHandshakeTests.Until(() => ModeOf(cl) is PaintballMode cm && cm.Map != null, 30, "the client built the map");
                var c = ModeOf(cl)!;
                int pid = cl.Net.MyId;
                yield return NetHandshakeTests.Until(() => m.PlayerOf(pid) != null && c.PlayerOf(pid) != null && m.S.RoundN >= 1 && c.C.St.Has(pid), 20, "the client's body and state");

                // ---------------- the client (pb_feel_lab.gd _go / _process)
                ClStep? cs = null;
                (Vec3, Vec3) ClCam()
                {
                    var me = c.PlayerOf(pid);
                    var at = me != null ? me.Position : Me;
                    var tgt = cs != null ? cs.Tgt : Enemy;
                    var eye = at + Vec3.UnitY * 0.9f;
                    var f = tgt - eye;
                    var flat = Vec3.Normalize(new Vec3(f.X, 0, f.Z));
                    var right = Vec3.Normalize(Vec3.Cross(flat, Vec3.UnitY));
                    var co = eye - flat * 3.2f + right * 0.6f + Vec3.UnitY * 0.2f;
                    return (co, Vec3.Normalize(tgt - co));
                }
                c.LabCam = ClCam;
                cl.Session.LocalBot = (me, t) =>
                {
                    var (co, a) = ClCam();
                    int b = 0;
                    if (cs != null && !cs.Sent)
                    {
                        cs.T += GameSession.Dt;
                        if (cs.How == "ads" && !cs.Up)
                            b |= 4;
                        if (cs.T >= 1.0 && !cs.Down)
                            cs.Down = true;
                        if (cs.Down && !cs.Up && cs.T >= 1.0 + cs.Hold)
                            cs.Up = true;
                        if (cs.Down && !cs.Up)
                            b |= cs.How == "lmb" || cs.How == "ads" ? 2 : cs.How == "r" ? 128 : 0;
                        if (cs.Watch)
                        {
                            int al = c.Ls.Alive();
                            if (c.GfRefused == cs.Refused)
                                cs.AliveBefore = Math.Max(cs.AliveBefore, al);
                            else if (cs.AliveAfter < 0)
                                cs.AliveAfter = al;
                        }
                    }
                    var f = new InputFrame { Aim = a, CamOrigin = co, Human = true };
                    f.Held = c.LocalInputBits((Buttons)b);
                    if (cs != null && !cs.Sent && cs.T >= 2.4 + cs.Hold)
                    {
                        cs.Sent = true;
                        int shots = c.Ls.Stats["shots"] - cs.Shots;
                        var v = new Dictionary<string, double>
                        {
                            ["shots"] = shots, ["cut_shots"] = c.Ls.Stats["cut_shots"] - cs.Cut, ["late"] = c.C.GfLate - cs.Late,
                            ["refused"] = c.GfRefused - cs.Refused, ["echo_snd"] = Fires(c) - cs.Fires - shots,
                            ["empty"] = Tal(c, "pnt_empty") - cs.Empty, ["reload_sounds"] = Tal(c, "pnt_reload") - cs.Rl,
                            ["rtt_ms"] = (int)(c.Rtt.Mine * 1000), ["alive_before"] = cs.AliveBefore, ["alive_after"] = cs.AliveAfter,
                            ["cancel_ms"] = c.Hm.LastCancelMs, ["why"] = c.LastRefuseWhy, ["showing"] = c.Hm.Showing() == "" ? 0 : 1,
                        };
                        foreach (var kv in c.Hm.Stats)
                            v["hm." + kv.Key] = kv.Value - (cs.BaseHm.TryGetValue(kv.Key, out var bh) ? bh : 0);
                        v["delays"] = c.GfDelays.Count - cs.Delays;
                        v["delay0"] = c.GfDelays.Count > cs.Delays ? c.GfDelays[cs.Delays] : -1;
                        cs.Rep = v;
                    }
                    return f;
                };

                // ---------------- the server (pb_feel_lab.gd tick)
                bool ghost = false, hurtWait = false;
                var host = m.PlayerOf(1)!;
                m.LabTickHook = dt =>
                {
                    host.Position = new Vec3(-12, 1.0f, -11);
                    host.Velocity = Vec3.Zero;
                    var ds = new List<PlayerBody>();
                    foreach (var kv in m.Game.PlayersByPeer)
                        if (kv.Key >= 900 && kv.Key < 910 && kv.Value is PlayerBody d && d.Valid) ds.Add(d);
                    var at = new[] { Enemy, new Vec3(12, 1.0f, -10), new Vec3(-14, 1.0f, -9) };
                    for (int i = 0; i < ds.Count && i < 3; i++)
                    {
                        ds[i].Position = at[i];
                        ds[i].Velocity = Vec3.Zero;
                        ds[i].Rotation = System.Numerics.Quaternion.Identity;
                        m.Game.Inputs[ds[i].PeerId] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
                        m.Ps(ds[i].PeerId).Hp = 100.0;
                        if (!(i == 0 && ghost))
                            m.S.Out.Remove(ds[i].PeerId);
                    }
                    var cp = m.PlayerOf(pid);
                    if (cp != null)
                    {
                        if (!hurtWait)
                            m.Ps(pid).Hp = 100.0;
                        cp.Position = cp.Position.DistanceTo(Me) < 1.5f ? new Vec3(Me.X, cp.Position.Y, Me.Z) : Me;
                    }
                };
                // (Godot revives the client on RED: team 0, fresh)
                var cpb = m.PlayerOf(pid)!;
                m.S.Out.Remove(pid);
                m.S.OutT.Remove(pid);
                cpb.Eliminated = false;
                cpb.Knocked = 0.0;
                cpb.Team = 0;
                m.Teams[pid] = 0;
                R.Fresh(m.S, pid);
                m.S.BoardDirty = true;   // (the client learns teams from the board: Godot synced the body's team)
                yield return new WaitForSecondsRealtime(2.0f);
                PlayerBody E1()
                {
                    foreach (var kv in m.Game.PlayersByPeer)
                        if (kv.Key == 900 && kv.Value is PlayerBody d) return d;
                    throw new InvalidOperationException("no e1");
                }
                for (int si = 0; si < Steps.Length; si++)
                {
                    string step = Steps[si];
                    var s = m.Ps(pid);
                    s.W = "marker";
                    s.Mag = 20;
                    s.Res = 60;
                    s.Rl = 0.0;
                    s.Cd = 0.0;
                    s.Bloom = 0.0;
                    if (step == "known") { s.Mag = 0; s.Res = 0; }
                    if (step == "reload") s.Mag = 5;
                    m.S.SyncT = 0.0;
                    yield return new WaitForSecondsRealtime(step == "known" ? 1.0f : 0.6f);
                    // go
                    int f0 = s.Fired;
                    if (step == "refuse")
                    {
                        s.Mag = 0;   // (no state goes out until the client has pressed)
                        s.Res = 0;
                        m.S.SyncT = 1.6;
                    }
                    if (step == "wrong")
                    {
                        ghost = true;
                        m.S.Out[900] = true;   // (out on the server; no state goes out until the client has pressed)
                        m.S.SyncT = 1.6;
                    }
                    if (step == "spread")
                        m.DevLog.Clear();
                    var e1 = E1();
                    Vec3 tgt = step switch
                    {
                        "miss" => m.PlayerOf(pid)!.Position + new Vec3(2, 30, 0),
                        "head" => e1.Position + Vec3.UnitY * 0.68f,
                        "spread" => new Vec3(Enemy.X, 1.0f, Enemy.Z + 8.0f),
                        _ => e1.Position,
                    };
                    string how = step == "head" ? "ads" : step == "reload" ? "r" : step == "hurt" ? "none" : "lmb";
                    c.GfDev.Clear();
                    cs = new ClStep
                    {
                        Step = step, Tgt = tgt, How = how, Hold = step == "hold" ? 1.0 : step == "spread" ? 0.6 : 0.08, Watch = step == "refuse",
                        BaseHm = new Dictionary<string, int>(c.Hm.Stats), Shots = c.Ls.Stats["shots"], Cut = c.Ls.Stats["cut_shots"], Late = c.C.GfLate,
                        Refused = c.GfRefused, Empty = Tal(c, "pnt_empty"), Rl = Tal(c, "pnt_reload"), Fires = Fires(c), Delays = c.GfDelays.Count,
                    };
                    var cpS = m.PlayerOf(pid);
                    res["_go_" + step] = GdFormat.F("knocked %.2f rl %.2f cd %.2f raise %.2f mag %d out %s", cpS != null ? cpS.Knocked : -1.0, s.Rl, s.Cd, s.Raise ?? 0.0, (long)s.Mag, m.IsOut(pid) ? "y" : "n");
                    float st = Time.realtimeSinceStartup;
                    bool hurtDone = false;
                    hurtWait = step == "hurt";
                    while (cs.Rep == null)
                    {
                        if (step == "hurt" && !hurtDone && Time.realtimeSinceStartup - st > 1.0f)
                        {
                            hurtDone = true;
                            m.SyncIn();
                            R.Damage(m.S, m.S.Bodies[pid], m.S.Bodies[900], 10.0, new Vec3(-1, 0, 0), false, Guns.W("marker"), m.Game.Rng);
                            m.FlushOut();
                        }
                        if (Time.realtimeSinceStartup - st > 25f)
                        {
                            fails.Add(step + ": the client never answered");
                            break;
                        }
                        yield return null;
                    }
                    hurtWait = false;
                    if (cs.Rep != null)
                        Check(m, c, step, pid, s, cs.Rep, s.Fired - f0, fails, res);
                    if (ghost)
                    {
                        ghost = false;
                        m.S.SyncT = 0.0;
                    }
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                m.LabM["steps"] = res;
                m.LabM["refusals_sent"] = (long)m.S.Refusals;
                m.LabM["ok"] = fails.Count == 0;
                if (fails.Count > 0)
                    m.LabM["FAIL"] = string.Join(" | ", fails);
                Debug.Log("PCLAB paintball_gunfeel " + GdJson.Stringify(m.LabM));
                Assert.IsEmpty(fails, string.Join("\n", fails));
            }
            finally
            {
                PaintballMode.LabOverride = "";
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>pb_feel_lab.gd:160-237 _check.</summary>
        static void Check(PaintballMode m, PaintballMode c, string step, int pid, PbPlayer s, Dictionary<string, double> rep, int srv, List<string> f, GdDict<string, object?> res)
        {
            var line = new GdDict<string, object?>();
            foreach (var kv in rep) line[kv.Key] = kv.Value;
            line["server_shots"] = (long)srv;
            res[step] = line;
            int I(string k) => rep.TryGetValue(k, out var v) ? (int)v : 0;
            int shots = I("shots");
            if (I("echo_snd") != 0)
                f.Add(step + ": my own shot's sound came back from the server");
            switch (step)
            {
                case "fire": case "miss": case "head":
                    if (shots != 1 || srv != 1)
                        f.Add(GdFormat.F("%s: local shots %d, server shots %d (want 1 / 1)", step, (long)shots, (long)srv));
                    if (I("delays") < 1)
                        f.Add(step + ": no press -> effect timing");
                    else if (I("delay0") > 1)
                        f.Add(GdFormat.F("%s: the shot came %d physics frames after the press", step, (long)I("delay0")));
                    if (I("late") != 0)
                        f.Add(step + ": the server fired a ball the client hadn't drawn");
                    if (step == "miss")
                    {
                        if (I("hm.pred") != 0)
                            f.Add("miss: predicted a hit on the sky");
                    }
                    else
                    {
                        if (I("hm.pred") != 1 || I("hm.confirmed") != 1 || I("hm.cancelled") != 0)
                            f.Add(GdFormat.F("%s: hit marker pred / confirmed / cancelled %d / %d / %d", step, (long)I("hm.pred"), (long)I("hm.confirmed"), (long)I("hm.cancelled")));
                        if (step == "head" && I("hm.upgraded") != 1)
                            f.Add("head: the headshot wasn't marked as one");
                    }
                    break;
                case "refuse":
                    if (shots != 1 || srv != 0)
                        f.Add(GdFormat.F("refuse: local shots %d, server shots %d (want 1 drawn, 0 fired)", (long)shots, (long)srv));
                    if (I("refused") < 1 || I("cut_shots") != 1)
                        f.Add(GdFormat.F("refuse: refusals %d, shots cut %d (want 1 / 1)", (long)I("refused"), (long)I("cut_shots")));
                    if (I("alive_before") < 1 || I("alive_after") != 0)
                        f.Add(GdFormat.F("refuse: effects alive before / after the cut %d / %d", (long)I("alive_before"), (long)I("alive_after")));
                    if (I("hm.pred") == 1 && I("hm.cancelled") != 1)
                        f.Add("refuse: the predicted marker wasn't cancelled");
                    break;
                case "known":
                    if (shots != 0 || srv != 0)
                        f.Add(GdFormat.F("known: local shots %d, server shots %d (want none)", (long)shots, (long)srv));
                    if (I("empty") < 1)
                        f.Add("known: no empty click");
                    if (I("cut_shots") != 0)
                        f.Add("known: something was cut");
                    break;
                case "hold":
                {
                    int kept = shots - I("cut_shots");
                    if (srv < 5 || kept != srv || I("cut_shots") > 1)
                        f.Add(GdFormat.F("hold: local shots %d (%d cut), server shots %d", (long)shots, (long)I("cut_shots"), (long)srv));
                    break;
                }
                case "reload":
                    if (I("reload_sounds") != 1)
                        f.Add(GdFormat.F("reload: hopper sounds on the press %d (want 1)", (long)I("reload_sounds")));
                    if (s.Mag <= 5)
                        f.Add("reload: the server never reloaded");
                    break;
                case "hurt":
                    if (I("hm.hurt") != 1)
                        f.Add(GdFormat.F("hurt: hits felt %d (want 1)", (long)I("hm.hurt")));
                    break;
                case "spread":
                {
                    var sv = new List<ServerRay>();
                    foreach (var e in m.DevLog) sv.Add(new ServerRay(e.Pid, e.N, e.K, e.Dev));
                    var cr = new List<ClientRay>();
                    foreach (var e in c.GfDev) cr.Add(new ClientRay(e.N, e.K, e.Dev));
                    var dv = WeaponFeel.DevMatch(sv, pid, cr);
                    line["dev"] = GdFormat.F("matched %d wide %d bad %d client %d server %d worst %.4f", (long)dv.Matched, (long)dv.Wide, (long)dv.Bad, (long)dv.Client, (long)dv.Server, dv.Worst);
                    if (dv.Matched < 3 || dv.Wide < 1 || dv.Bad != 0)
                        f.Add("spread: client vs server deviations " + line["dev"]);
                    break;
                }
                case "wrong":
                    if (I("hm.pred") != 1 || I("hm.confirmed") != 0 || I("hm.cancelled") != 1 || I("hm.late") != 0)
                        f.Add(GdFormat.F("wrong: hit marker pred %d confirmed %d cancelled %d late %d", (long)I("hm.pred"), (long)I("hm.confirmed"), (long)I("hm.cancelled"), (long)I("hm.late")));
                    if (I("cancel_ms") < 0 || I("cancel_ms") >= 280)
                        f.Add(GdFormat.F("wrong: the wrong marker went after %d ms", (long)I("cancel_ms")));
                    if (I("showing") != 0)
                        f.Add("wrong: a marker still showing after the cancel");
                    if (shots != 1 || srv != 1)
                        f.Add(GdFormat.F("wrong: local shots %d, server shots %d (want 1 / 1)", (long)shots, (long)srv));
                    break;
            }
        }
    }
}
