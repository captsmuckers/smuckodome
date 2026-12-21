using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Deadline;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// DEADLINE net / lag labs with real FishNet clients in this process behind Core's fake-lag relay (the Godot labs
    /// started a --join process with --fake-lag): deadline_gunfeel (games/deadline/gunfeel_lab.gd, card P4-DL-65: the
    /// S-SHOOT acceptance gate) and the seed net halves (card 62). The client's frames come from
    /// GameSession.LocalBot (raw keyboard / mouse bits through the mode's LocalInputBits, so its own gun runs on the
    /// frame of the press exactly as a person's would) with a scripted camera (DeadlineMode.LabCam). LabPort +0..+9.
    /// </summary>
    public class DeadlineNetLabTests
    {
        [TearDown]
        public void Clean()
        {
            DeadlineMode.LabOverride = "";
            DeadlineMode.LabStartHook = null;
        }

        /// <summary>The Godot runs (VM, Godot 4.7, master 12acf1b1, 2026-12-10; both "ok").</summary>
        public static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["deadline_gunfeel"] = "{\"press_to_flash\":[\"18.3 ms / 0 frames\",\"7.3 ms / 0 frames\",\"13.8 ms / 0 frames\"],\"refusals_sent\":2,\"result\":\"ok\",\"steps\":{\"down\":{\"cut_shots\":0,\"delays\":[[11433,0]],\"dry\":0,\"echo\":0,\"fired\":20,\"hm\":{\"cancelled\":0,\"confirmed\":4,\"hurt\":0,\"late\":0,\"pred\":4,\"server\":4,\"upgraded\":0},\"late\":0,\"lmg_snd\":0,\"n\":20,\"p9_snd\":4,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":73,\"server_shots\":4,\"shots\":4},\"fire\":{\"cut_shots\":0,\"delays\":[[18337,0]],\"dry\":0,\"echo\":0,\"fired\":1,\"hm\":{\"cancelled\":0,\"confirmed\":1,\"hurt\":0,\"late\":0,\"pred\":1,\"server\":1,\"upgraded\":0},\"late\":0,\"n\":1,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":79,\"server_shots\":1,\"shots\":1},\"head\":{\"cut_shots\":0,\"delays\":[[13750,0]],\"dry\":0,\"echo\":0,\"fired\":3,\"hm\":{\"cancelled\":0,\"confirmed\":1,\"hurt\":0,\"late\":0,\"pred\":1,\"server\":1,\"upgraded\":1},\"late\":0,\"n\":3,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":73,\"server_shots\":1,\"shots\":1},\"hold\":{\"cut_shots\":0,\"delays\":[[6992,0]],\"dry\":0,\"echo\":0,\"fired\":9,\"hm\":{\"cancelled\":0,\"confirmed\":6,\"hurt\":0,\"late\":0,\"pred\":6,\"server\":6,\"upgraded\":0},\"late\":0,\"n\":9,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":74,\"server_shots\":6,\"shots\":6},\"hurt\":{\"cut_shots\":0,\"delays\":[],\"dry\":0,\"echo\":0,\"fired\":9,\"hm\":{\"cancelled\":0,\"confirmed\":0,\"hurt\":1,\"late\":0,\"pred\":0,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":9,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":76,\"server_shots\":0,\"shots\":0},\"known\":{\"cut_shots\":0,\"delays\":[],\"dry\":1,\"echo\":0,\"fired\":3,\"hm\":{\"cancelled\":0,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":0,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":3,\"refused\":1,\"reload_sounds\":0,\"rtt_ms\":75,\"server_shots\":0,\"shots\":0},\"miss\":{\"cut_shots\":0,\"delays\":[[7267,0]],\"dry\":0,\"echo\":0,\"fired\":2,\"hm\":{\"cancelled\":0,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":0,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":2,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":75,\"server_shots\":1,\"shots\":1},\"refuse\":{\"alive_after\":0,\"alive_before\":2,\"cut_shots\":1,\"delays\":[[18510,0]],\"dry\":0,\"echo\":0,\"fired\":3,\"hm\":{\"cancelled\":1,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":1,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":3,\"refused\":1,\"reload_sounds\":0,\"rtt_ms\":74,\"server_shots\":0,\"shots\":1},\"reload\":{\"cut_shots\":0,\"delays\":[],\"dry\":0,\"echo\":0,\"fired\":9,\"hm\":{\"cancelled\":0,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":0,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":9,\"refused\":0,\"reload_sounds\":1,\"rtt_ms\":73,\"server_shots\":0,\"shots\":0},\"spread\":{\"cut_shots\":0,\"delays\":[[12480,0]],\"dev\":{\"bad\":0,\"client\":6,\"matched\":6,\"server\":6,\"wide\":6,\"worst\":0.0019},\"dry\":0,\"echo\":0,\"fired\":15,\"hm\":{\"cancelled\":0,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":0,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":15,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":74,\"server_shots\":6,\"shots\":6},\"wrong\":{\"cancel_ms\":172,\"cut_shots\":0,\"delays\":[[11866,0]],\"dry\":0,\"echo\":0,\"fired\":16,\"hm\":{\"cancelled\":1,\"confirmed\":0,\"hurt\":0,\"late\":0,\"pred\":1,\"server\":0,\"upgraded\":0},\"late\":0,\"n\":16,\"refused\":0,\"reload_sounds\":0,\"rtt_ms\":73,\"server_shots\":1,\"shots\":1,\"showing\":\"\"}},\"ttk\":{\"r1\":{\"AR-7 RIFLE\":\"2/1\",\"DMR-14 MARKSMAN\":\"1/1\",\"KR-45 SMG\":\"3/2\",\"MK-40 LMG\":\"2/1\",\"P9 PISTOL\":\"3/2\"},\"r3\":{\"AR-7 RIFLE\":\"3/2\",\"DMR-14 MARKSMAN\":\"1/1\",\"KR-45 SMG\":\"6/3\",\"MK-40 LMG\":\"3/2\",\"P9 PISTOL\":\"7/4\"},\"r8\":{\"AR-7 RIFLE\":\"7/4\",\"DMR-14 MARKSMAN\":\"2/1\",\"KR-45 SMG\":\"14/7\",\"MK-40 LMG\":\"7/4\",\"P9 PISTOL\":\"16/8\"}}}",
            ["deadline_human_lag"] = "{\"result\":\"ok\",\"steps\":{\"aim0\":{\"ads\":false,\"got\":\"head\",\"k\":0,\"m\":4.0,\"want\":\"head\",\"yaw\":1.57},\"aim2\":{\"ads\":true,\"got\":\"head\",\"k\":0,\"m\":9.0,\"want\":\"head\",\"yaw\":1.68},\"mov0\":{\"ads\":false,\"got\":\"body\",\"lag\":0.237,\"z\":\"(-1.0, 0.0, 3.02)\"},\"mov1\":{\"ads\":true,\"got\":\"body\",\"lag\":0.235,\"z\":\"(-1.0, 0.0, 3.02)\"},\"roof0\":{\"ads\":true,\"end\":\"(-9.59, 2.6, -15.67)\",\"hurt\":[],\"roof\":true},\"roof1\":{\"ads\":true,\"end\":\"(14.32, 3.99, -7.0)\",\"hurt\":[],\"roof\":true},\"touch0\":{\"ads\":false,\"got\":\"body\",\"lag\":0.236,\"z\":\"(-6.07, 0.0, -0.43)\"},\"trust\":{\"assist\":{\"hit\":false,\"snapped\":false},\"bot_snaps\":true,\"dropped\":{\"hit\":false,\"state\":-1},\"far\":{\"hit\":false,\"state\":-1},\"near\":{\"hit\":true,\"state\":1},\"none\":{\"hit\":true,\"state\":0},\"wall\":{\"hit\":false,\"state\":-1}}}}",
        };

        /// <summary>In-process peers on game time. Both share one frame loop: under load a frame is long, FishNet runs up to
        /// 3 ticks in it and reads messages once a frame, so every hop waits up to 3 ticks and wall-clock windows depend on
        /// the frame rate, not the net ("the wrong marker went after 323 ms" with a 60 ms relay). So: one tick per frame on
        /// both peers (a message is read between every two ticks, as in a peer of its own), and the round trip (server),
        /// the hit marker, the predicted gun timers and the shot effects (client) read each peer's tick clock.</summary>
        static void TickClocks(SessionPeer srv, DeadlineMode m, SessionPeer cl, DeadlineMode c)
        {
            srv.Node.MaxFrameTicks = 1;
            cl.Node.MaxFrameTicks = 1;
            m.Rtt.UseClock(() => srv.Ticks / (double)NetNode.TickRate);
            c.Hm.Now = () => cl.Ticks / (double)NetNode.TickRate;
            c.Gp.Ms = () => cl.Ticks * 1000L / NetNode.TickRate;
            c.LocalShot.Usec = () => cl.Ticks * 1_000_000L / NetNode.TickRate;
        }

        static readonly string[] Steps = { "fire", "miss", "head", "refuse", "known", "hold", "reload", "hurt", "spread", "wrong", "down" };
        const int Phantom = 65000;

        /// <summary>The client's side of one step (gunfeel_lab.gd _go / _process).</summary>
        sealed class ClStep
        {
            public int Si;
            public string Step = "", How = "lmb";
            public Vec3 Tgt;
            public double T, Hold;
            public bool Down, Up, Sent, Rmb, Watch;
            public int AliveBefore = 0, AliveAfter = -1;
            public Dictionary<string, int> BaseHm = new Dictionary<string, int>();
            public int Shots, Cut, Echo, Late, Refused, Dry, Rl, Delays, P9, Lmg;
        }

        /// <summary>gunfeel_lab.gd deadline_gunfeel: a client with a 60 ms (+-10) round trip aims and clicks like a person;
        /// 11 steps (fire, miss, head, refuse, known, hold, reload, hurt, spread, wrong, down): the effect on the frame of
        /// the press, local shots = server shots, no echo, predicted markers confirmed / cancelled, refusals cut, the seeded
        /// spread the same on both sides, last stand's loaner P9 predicted.</summary>
        [UnityTest]
        public IEnumerator GunFeel()
        {
            DeadlineMode.LabOverride = "deadline_gunfeel";
            DeadlineMode.LabStartHook = mm => mm.S.Stage = "lab";
            var kids = new List<SessionPeer>();
            var fails = new List<string>();
            var res = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(0), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("deadline");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is DeadlineMode, 10, "the mode loaded");
                var m = (DeadlineMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,0", new GodotRng(65))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(0));
                srv.PumpEachTick(proxy);   // (the relay on game time: see SessionPeer.PumpEachTick)
                var cl = DeadlineLabTests.Join(LabPort.At(0), "Gunner", kids, relay);
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is DeadlineMode cm && cm.Cl != null, 30, "the client loaded the mode");
                var c = (DeadlineMode)cl.Session.Mode!;
                TickClocks(srv, m, cl, c);
                int pid = cl.Net.MyId;
                yield return NetHandshakeTests.Until(() => m.S.Pl.Has(pid) && m.PlayerOf(pid) != null && c.PlayerOf(pid) != null, 20, "the client's body");

                // ---------------- the client
                ClStep? cs = null;
                var lastRep = new Dictionary<int, DlLabRepMsg>();
                c.LabCam = () =>
                {
                    var me = c.PlayerOf(pid);
                    var at = me != null ? me.Position : Vec3.Zero;
                    var co = at + new Vec3(-2.2f, 1.2f, 0.35f);
                    var a = cs != null ? Vec3.Normalize(cs.Tgt - co) : new Vec3(1, 0, 0);
                    return (co, a);
                };
                c.LabGoHook = g =>
                {
                    var hms = new Dictionary<string, int>(c.Hm.Stats);
                    cs = new ClStep
                    {
                        Si = g.K, Step = g.Step, Tgt = g.A, Hold = g.B.X, How = g.B.Y == 1 ? "ads" : g.B.Y == 2 ? "r" : g.B.Y == 3 ? "none" : "lmb",
                        BaseHm = hms, Shots = c.LocalShot.Stats["shots"], Cut = c.LocalShot.Stats["cut_shots"], Echo = c.GfEcho, Late = c.GfLate, Refused = c.GfRefused,
                        Dry = c.LocalShot.Tally.TryGetValue("dl_dryfire", out var d) ? d : 0, Rl = c.LocalShot.Tally.TryGetValue("dl_reload_start", out var r) ? r : 0,
                        Delays = c.GfDelays.Count, P9 = c.LocalShot.Tally.TryGetValue("dl_pistol", out var p9) ? p9 : 0, Lmg = c.LocalShot.Tally.TryGetValue("dl_rifle", out var lm) ? lm : 0,
                        Watch = g.Step == "refuse",
                    };
                    c.GfDev.Clear();
                };
                cl.Session.LocalBot = (me, t) =>
                {
                    var (co, a) = c.LabCam!();
                    int b = 0;
                    if (cs != null && !cs.Sent)
                    {
                        cs.T += GameSession.Dt;
                        if (cs.Step == "wrong" && cs.T >= 0.5 && cs.T < 1.6)
                        {
                            var y0 = 0.0;
                            foreach (var z in c.ClZeds.Values)
                                if (z.Id != Phantom) { y0 = z.P1.Y; break; }
                            var at = new Vec3(cs.Tgt.X, (float)y0, cs.Tgt.Z);
                            c.ClZeds[Phantom] = new DeadlineMode.ClZed { Id = Phantom, K = 0, P0 = at, P1 = at, T0 = Time.realtimeSinceStartupAsDouble };
                        }
                        else
                            c.ClZeds.Remove(Phantom);
                        if (cs.How == "ads")
                            b |= cs.Up ? 0 : 4;
                        if (cs.T >= 1.0 && !cs.Down)
                            cs.Down = true;
                        if (cs.Down && !cs.Up && cs.T >= 1.0 + cs.Hold)
                            cs.Up = true;
                        if (cs.Down && !cs.Up)
                            b |= cs.How == "lmb" || cs.How == "ads" ? 2 : cs.How == "r" ? 128 : 0;
                        if (cs.Watch)
                        {
                            int al = c.LocalShot.Alive();
                            if (c.GfRefused == cs.Refused)
                                cs.AliveBefore = Math.Max(cs.AliveBefore, al);
                            else if (cs.AliveAfter < 0)
                                cs.AliveAfter = al;
                        }
                    }
                    var f = new InputFrame { Move = Vec2.Zero, Raw = Vec2.Zero, Aim = a, CamOrigin = co, Human = true };
                    f.Held = c.LocalInputBits((Buttons)b);
                    if (cs != null && !cs.Sent && cs.T >= 2.4 + cs.Hold)
                    {
                        cs.Sent = true;
                        var v = new Dictionary<string, double>
                        {
                            ["si"] = cs.Si, ["shots"] = c.LocalShot.Stats["shots"] - cs.Shots, ["cut_shots"] = c.LocalShot.Stats["cut_shots"] - cs.Cut,
                            ["echo"] = c.GfEcho - cs.Echo, ["late"] = c.GfLate - cs.Late, ["refused"] = c.GfRefused - cs.Refused,
                            ["dry"] = (c.LocalShot.Tally.TryGetValue("dl_dryfire", out var d) ? d : 0) - cs.Dry,
                            ["reload_sounds"] = (c.LocalShot.Tally.TryGetValue("dl_reload_start", out var r) ? r : 0) - cs.Rl,
                            ["rtt_ms"] = (int)(c.Rtt.Mine * 1000), ["n"] = c.LocalShot.N, ["alive_before"] = cs.AliveBefore, ["alive_after"] = cs.AliveAfter,
                            ["cancel_ms"] = c.Hm.LastCancelMs, ["showing"] = c.Hm.Showing() == "" ? 0 : 1,
                            ["p9_snd"] = (c.LocalShot.Tally.TryGetValue("dl_pistol", out var p9) ? p9 : 0) - cs.P9,
                            ["lmg_snd"] = (c.LocalShot.Tally.TryGetValue("dl_rifle", out var lm) ? lm : 0) - cs.Lmg,
                        };
                        foreach (var kv in c.Hm.Stats)
                            v["hm." + kv.Key] = kv.Value - (cs.BaseHm.TryGetValue(kv.Key, out var bh) ? bh : 0);
                        for (int i = cs.Delays; i < c.GfDelays.Count; i++)
                            v["delay." + (i - cs.Delays)] = c.GfDelays[i];
                        for (int i = 0; i < c.GfDev.Count; i++)
                        {
                            v["dev." + i + ".n"] = c.GfDev[i].N;
                            v["dev." + i + ".k"] = c.GfDev[i].K;
                            v["dev." + i + ".x"] = c.GfDev[i].Dev.X;
                            v["dev." + i + ".y"] = c.GfDev[i].Dev.Y;
                        }
                        c.LabReport(cs.Step, v);
                    }
                    return f;
                };

                // ---------------- the server (gunfeel_lab.gd tick / _setup / _target / _check)
                int zid = -1;
                bool downed = false;
                double tt = 0;
                m.LabTickHook = dt =>
                {
                    tt += dt;
                    if (!m.S.Pl.Has(pid))
                        return;
                    var s = m.S.Pl[pid];
                    if (!downed)
                        s.St = DlSt.Up;
                    s.Hp = 99;
                    if (downed)
                        s.Bleed = 30.0;
                    if (m.Crowd.Z.TryGetValue(zid, out var d))
                    {
                        var pp = m.PlayerOf(pid)!.Position;
                        d.X = 0.0;
                        d.Z = -0.5;
                        d.Yaw = Math.Atan2(0.0 - pp.X, -0.5 - pp.Z);
                        d.St = CrowdSim.SWalk;
                    }
                };
                for (int si = 0; si < Steps.Length; si++)
                {
                    string step = Steps[si];
                    // _setup
                    foreach (int id in m.Crowd.Z.Keys())
                        if (id != zid)
                            m.Crowd.Kill(id, Vec2.Zero, 0, "", true);
                    if (!m.Crowd.Z.ContainsKey(zid))
                        zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(0.0f, -0.5f) }, 1e7, 0.0);
                    var p = m.PlayerOf(pid)!;
                    m.Respawn(p, new Vec3(-6.0f, 1.0f, -0.5f));
                    var s = m.S.Pl[pid];
                    string gun = step == "spread" ? "KR-45 SMG" : step == "down" ? "MK-40 LMG" : "P9 PISTOL";
                    s.Slots = new List<DlWeapon> { DeadlineRules.Weapon(gun) };
                    s.Cur = 0;
                    s.Cd = 0.0;
                    s.Rl = 0.0;
                    s.Ads = false;
                    s.Bloom = 0.0;
                    var w = s.Slots[0];
                    w.Ammo = DeadlineRules.MagOf(w);
                    if (step == "known") { w.Ammo = 0; w.Res = 0; }
                    if (step == "reload") w.Ammo = 3;
                    if (step == "down")
                    {
                        downed = true;
                        m.R.GoDown(pid);
                        s.Bleed = 30.0;
                    }
                    m.S.StT = 0.0;
                    yield return srv.WaitTicks(step == "known" ? 1.0 : 0.6);   // (game time: see SessionPeer.WaitTicks)
                    // go
                    var zd = m.Crowd.Z.TryGetValue(zid, out var zz) ? zz : null;
                    Vec3 tgt = zd == null ? new Vec3(0, 1, -0.5f) : step switch
                    {
                        "miss" or "spread" => new Vec3((float)zd.X, 1.0f, (float)zd.Z + 3.5f),
                        "head" => DeadlineHits.HeadPos(zd),
                        "wrong" => new Vec3((float)zd.X - 2.0f, 0.75f, (float)zd.Z + 2.0f),
                        _ => new Vec3((float)zd.X, 0.75f, (float)zd.Z),
                    };
                    int shots0 = m.R.ShotsBy.Get(pid, 0);
                    if (step == "refuse")
                    {
                        var cw = DeadlineRules.CurWeapon(s);
                        cw.Ammo = 0;
                        cw.Res = 0;
                        m.S.StT = 1.5;
                    }
                    int how = step == "head" ? 1 : step == "reload" ? 2 : step == "hurt" ? 3 : 0;
                    if (step == "spread")
                        m.DevLog.Clear();
                    double hold = step == "hold" ? 1.2 : step == "spread" ? 0.5 : step == "down" ? 0.8 : 0.08;
                    m.LabSend(pid, new DlLabGoMsg { Step = step, A = tgt, B = new Vec3((float)hold, how, 0), K = si });
                    float st = Time.realtimeSinceStartup;
                    long stTicks = srv.Ticks;
                    bool hurtDone = false;
                    while (!(m.LabReps.TryGetValue(pid, out var rp) && (int)rp.V["si"] == si))
                    {
                        if (step == "hurt" && !hurtDone && srv.Ticks - stTicks > NetNode.TickRate)
                        {
                            hurtDone = true;
                            s.HitT = 99.0;
                            m.R.Hurt(pid, 1, new Vec2(0.0f, -0.5f));
                        }
                        if (srv.Ticks - stTicks > 25 * NetNode.TickRate || Time.realtimeSinceStartup - st > 120f)
                        {
                            fails.Add(step + ": the client never answered");
                            break;
                        }
                        yield return null;
                    }
                    if (m.LabReps.TryGetValue(pid, out var rep) && (int)rep.V["si"] == si)
                        Check(m, step, pid, s, rep.V, m.R.ShotsBy.Get(pid, 0) - shots0, fails, res);
                    downed = false;
                    yield return srv.WaitTicks(0.3);
                }
                m.LabM["steps"] = res;
                m.LabM["refusals_sent"] = (long)m.R.Refusals;
                m.LabM["result"] = fails.Count == 0 ? "ok" : "FAIL";
                if (fails.Count > 0)
                    m.LabM["problems"] = string.Join(" | ", fails);
                Debug.Log("PCLAB deadline_gunfeel " + GdJson.Stringify(m.LabM));
                Assert.IsEmpty(fails, string.Join("\n", fails));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>game.gd:10159-10371 deadline_human_lag: a client behind 120 ms (+-20) of fake lag fires like a person at
        /// mov0 / mov1 (a coworker walking across the aisle at 2.4 m/s, hip / aimed: the rewind by its view lag still
        /// gives the hit), touch0 (a coworker in contact), roof0 / roof1 (a rocket over an office wall into the ceiling,
        /// up into the Farm's upper wall: nobody past the wall hurt, the shot stops in its own room), then the server-side
        /// camera-trust rules (a camera 5.5 m out or behind a wall blocks the shot with no bot-aim fallback; input "o"
        /// that the body dropped blocks it; no camera = no aim assist for a person; the bots' 10 degree assist snaps).</summary>
        [UnityTest]
        public IEnumerator HumanLag()
        {
            DeadlineMode.LabOverride = "deadline_human_lag";
            DeadlineMode.LabStartHook = mm => mm.S.Stage = "lab";
            var kids = new List<SessionPeer>();
            var fails = new List<string>();
            var res = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("deadline");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is DeadlineMode, 10, "the mode loaded");
                var m = (DeadlineMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,20,0", new GodotRng(66))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);   // (the relay on game time: see SessionPeer.PumpEachTick)
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Human", kids, relay);
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is DeadlineMode cm && cm.Cl != null, 30, "the client loaded the mode");
                var c = (DeadlineMode)cl.Session.Mode!;
                TickClocks(srv, m, cl, c);
                int pid = cl.Net.MyId;
                yield return NetHandshakeTests.Until(() => m.S.Pl.Has(pid) && m.PlayerOf(pid) != null && c.PlayerOf(pid) != null, 20, "the client's body");

                // the client: aim at a point or at a coworker where it draws him, press at 1.0 s for 0.1 s
                string aim = "";
                string how = "fire";
                double ct = -1;
                bool? ads = null;
                Vec3 Tgt()
                {
                    if (aim.StartsWith("z:", StringComparison.Ordinal))
                    {
                        var parts = aim.Split(':');
                        int id = int.Parse(parts[1]);
                        if (c.ClZeds.TryGetValue(id, out var z))
                            return DeadlineMode.ClDrawn(z, Time.realtimeSinceStartupAsDouble) + new Vec3(0, float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), 0);
                        return new Vec3(0, 1, 0);
                    }
                    var q = aim.Substring(3).Split(',');
                    return new Vec3(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture));
                }
                c.LabCam = () =>
                {
                    var me = c.PlayerOf(pid);
                    var at = me != null ? me.Position : Vec3.Zero;
                    var tg = aim != "" ? Tgt() : at + new Vec3(1, 0, 0);
                    var fl = new Vec3(tg.X - at.X, 0, tg.Z - at.Z);
                    fl = fl.LengthSquared() > 1e-4f ? Vec3.Normalize(fl) : new Vec3(1, 0, 0);
                    var right = new Vec3(-fl.Z, 0, fl.X);
                    var co = at + new Vec3(0, 1.3f, 0) - fl * 2.0f + right * 0.4f;
                    return (co, Vec3.Normalize(tg - co));
                };
                c.LabGoHook = g =>
                {
                    aim = g.Step;
                    how = g.K == 1 ? "fire_ads" : "fire";
                    ct = 0;
                };
                cl.Session.LocalBot = (me, t) =>
                {
                    var (co, a) = c.LabCam!();
                    int b = 0;
                    if (ct >= 0)
                    {
                        ct += GameSession.Dt;
                        if (how == "fire_ads" && ct < 1.3)
                            b |= 4;
                        if (ct >= 1.0 && ct < 1.1)
                            b |= 2;
                        if (ct > 2.0)
                            ct = -1;
                    }
                    var f = new InputFrame { Aim = a, CamOrigin = co, Human = true };
                    f.Held = c.LocalInputBits((Buttons)b);
                    if (ct >= 1.0 && ct < 1.1)
                        ads = ((int)f.Held & DeadlineTables.AdsBit) != 0;   // (_hc_tick's rep "ads": _cl_ads at the release)
                    return f;
                };

                // the server
                (int Id, Vec2 From, Vec2 V, double T0)? zmove = null;
                (int Id, double Yaw)? zyaw = null;
                double tt = 0;
                m.LabTickHook = dt =>
                {
                    tt += dt;
                    if (m.S.Pl.Has(pid))
                    {
                        m.S.Pl[pid].Hp = 99;
                        m.S.Pl[pid].St = DlSt.Up;
                    }
                    if (zyaw != null && m.Crowd.Z.TryGetValue(zyaw.Value.Id, out var dy))
                        dy.Yaw = zyaw.Value.Yaw;   // (held every tick: he'd turn to whoever's nearest)
                    if (zmove != null && m.Crowd.Z.TryGetValue(zmove.Value.Id, out var d))
                    {
                        var (_, from, v, t0) = zmove.Value;
                        double k = Math.Clamp(tt - t0, 0.0, 6.0);
                        var at = from + v * (float)k;
                        d.X = at.X;
                        d.Z = at.Y;
                    }
                };
                var roof = new Dictionary<string, (Vec3 Me, Vec3 Aim, Vec2[] Zs)>
                {
                    ["roof0"] = (new Vec3(-7.5f, 1.0f, -15.0f), new Vec3(-14.5f, 4.2f, -15.0f), new[] { new Vec2(-13.2f, -15.0f), new Vec2(-18.0f, -15.0f), new Vec2(-22.0f, -15.0f), new Vec2(-30.0f, -15.0f) }),
                    ["roof1"] = (new Vec3(14.0f, 1.0f, -2.0f), new Vec3(14.0f, 5.0f, -9.5f), new[] { new Vec2(14.0f, -8.0f), new Vec2(14.0f, -11.0f), new Vec2(14.5f, -14.5f) }),
                };
                // game.gd:9809-9813 AIM_CASES rows 0 and 2 (LAG_STEPS runs aim0 / aim2 first): [kind, metres, sideways,
                // zone, ads]; _lab_aim_send 10374-10404 / _lab_aim_fire 10407-10421 / _lab_aim_check 10424-10444
                var aimCases = new Dictionary<string, (ZKind K, float M, float Side, string Want, bool Ads)>
                {
                    ["aim0"] = (ZKind.Intern, 4.0f, 0.0f, "head", false),
                    ["aim2"] = (ZKind.Intern, 9.0f, -1.0f, "head", true),
                };
                foreach (var kv in aimCases)
                {
                    string what = kv.Key;
                    var ac = kv.Value;
                    foreach (var tr in m.S.Traps)
                    {
                        tr.State = "ready";
                        tr.T = 0.0;
                    }
                    m.R.SetWet(false);
                    foreach (int id in m.Crowd.Z.Keys())
                        m.Crowd.Kill(id, Vec2.Zero, 0, "", true);
                    zmove = null;
                    var p = m.PlayerOf(pid)!;
                    var s = m.S.Pl[pid];
                    s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("P9 PISTOL") };
                    s.Cur = 0;
                    s.Cd = 0.0;
                    var me = new Vec3(-7.0f, 1.0f, -0.5f);
                    m.Respawn(p, me);
                    var zp = new Vec2(me.X + ac.M, me.Z + ac.Side);
                    int zid = m.Crowd.Spawn((int)ac.K, new DlEntry { Kind = "stairs", Pos = zp }, 9999.0, 0.0);
                    zyaw = (zid, Math.Atan2(zp.X - me.X, zp.Y - me.Z));
                    m.Crowd.Z[zid].Yaw = zyaw.Value.Yaw;
                    m.S.StT = 0.0;
                    yield return srv.WaitTicks(1.2);   // (game time: see SessionPeer.WaitTicks)
                    if (!m.Crowd.Z.TryGetValue(zid, out var zd))
                    {
                        fails.Add(what + ": the coworker is gone");
                        continue;
                    }
                    double sc = CrowdTables.Kinds[zd.K].Scale;
                    var tgt = ac.Want == "head" ? DeadlineHits.HeadPos(zd) : new Vec3((float)zd.X, (float)(0.7 * sc), (float)zd.Z);
                    int shots0 = m.ShotLog.Count, heads0 = m.Heads;
                    ads = null;
                    m.LabSend(pid, new DlLabGoMsg { Step = GdFormat.F("pt:%f,%f,%f", tgt.X, tgt.Y, tgt.Z), K = ac.Ads ? 1 : 0 });
                    yield return srv.WaitTicks(2.6);
                    string got = "";
                    for (int i = shots0; i < m.ShotLog.Count; i++)
                        if (m.ShotLog[i].Id == zid)
                        {
                            got = m.ShotLog[i].Head ? "head" : "body";
                            break;
                        }
                    var line = new GdDict<string, object?> { ["want"] = ac.Want, ["got"] = got != "" ? got : "MISS", ["ads"] = ads ?? false, ["k"] = (long)ac.K, ["m"] = (double)ac.M };
                    if (got == "")
                        line["shot"] = GdJson.Stringify(m.LastShot);
                    if (m.Crowd.Z.TryGetValue(zid, out var zd2))
                        line["yaw"] = Math.Round(zd2.Yaw ?? 0.0, 2);
                    res[what] = line;
                    if (got != ac.Want || (ads ?? false) != ac.Ads)
                        fails.Add(what + ": " + GdJson.Stringify(line));
                    if (got == "head" && m.Heads <= heads0 && ac.K != ZKind.Ceo)
                        fails.Add(what + ": a head hit that didn't count as a headshot");
                }
                zyaw = null;
                foreach (string what in new[] { "mov0", "mov1", "touch0", "roof0", "roof1" })
                {
                    foreach (int id in m.Crowd.Z.Keys())
                        m.Crowd.Kill(id, Vec2.Zero, 0, "", true);
                    zmove = null;
                    var p = m.PlayerOf(pid)!;
                    var s = m.S.Pl[pid];
                    s.Slots = new List<DlWeapon> { DeadlineRules.Weapon(what.StartsWith("roof", StringComparison.Ordinal) ? "ROCKET LAUNCHER" : "P9 PISTOL") };
                    s.Cur = 0;
                    s.Cd = 0.0;
                    var ids = new List<int>();
                    if (roof.TryGetValue(what, out var rf))
                    {
                        m.Respawn(p, rf.Me);
                        foreach (var at in rf.Zs)
                            ids.Add(m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = at }, 9999.0, 0.0));
                    }
                    else
                    {
                        var me = new Vec3(-7.0f, 1.0f, -0.5f);
                        m.Respawn(p, me);
                        var zp = what == "touch0" ? new Vec2(me.X + 0.65f, me.Z) : new Vec2(me.X + 6.0f, me.Z - 2.6f);
                        int id = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = zp }, 9999.0, 0.0);
                        ids.Add(id);
                        m.Crowd.Z[id].Yaw = Math.Atan2(zp.X - me.X, zp.Y - me.Z);
                        if (what.StartsWith("mov", StringComparison.Ordinal))
                            zmove = (id, zp, new Vec2(0.0f, 2.4f), tt + 0.6);
                    }
                    m.S.StT = 0.0;
                    yield return srv.WaitTicks(1.2);   // (game time: see SessionPeer.WaitTicks)
                    int shots0 = m.ShotLog.Count;
                    m.BlastLog.Clear();
                    m.LastShot.Clear();
                    string aimSpec = roof.TryGetValue(what, out var rf2) ? GdFormat.F("pt:%f,%f,%f", rf2.Aim.X, rf2.Aim.Y, rf2.Aim.Z) : "z:" + ids[0] + ":0.7";
                    m.LabSend(pid, new DlLabGoMsg { Step = aimSpec, K = what == "mov1" || what.StartsWith("roof", StringComparison.Ordinal) ? 1 : 0 });
                    yield return srv.WaitTicks(2.6);
                    var line = new GdDict<string, object?>();
                    string bad = "";
                    if (what.StartsWith("roof", StringComparison.Ordinal))
                    {
                        var hurt = new List<int>();
                        foreach (int id in ids)
                            if (!m.Crowd.Z.TryGetValue(id, out var d) || d.Hp < d.Max || m.BlastLog.Contains(id))
                                hurt.Add(id);
                        var end = m.LastShot.TryGetValue("end", out var e) && e is Vec3 ev ? ev : new Vec3(float.PositiveInfinity, 0, 0);
                        bool roofed = m.LastShot.TryGetValue("roof", out var rv) && rv is bool rb && rb;
                        line["roof"] = roofed;
                        line["end"] = float.IsFinite(end.X) ? end.ToString() : "?";
                        line["hurt"] = (long)hurt.Count;
                        bool home = float.IsFinite(end.X) && (what == "roof0" ? Floor.RoomAt(end.X, end.Z) == (int)Room.Conference : end.Z >= -7.02f && end.Y > 2.7f);
                        if (hurt.Count > 0)
                            bad = "hurt behind the wall";
                        else if (!roofed || !home)
                            bad = "the shot didn't stop at the ceiling / upper wall of its own room";
                    }
                    else
                    {
                        string got = "";
                        for (int i = shots0; i < m.ShotLog.Count; i++)
                            if (m.ShotLog[i].Id == ids[0])
                            {
                                got = m.ShotLog[i].Head ? "head" : "body";
                                break;
                            }
                        line["got"] = got != "" ? got : "MISS";
                        line["lag"] = Math.Round(m.ViewLag(pid), 3);
                        if (got == "")
                        {
                            line["shot"] = GdJson.Stringify(m.LastShot);
                            bad = "missed";
                        }
                    }
                    res[what] = line;
                    if (bad != "")
                        fails.Add(what + ": " + bad + " " + GdJson.Stringify(line));
                }
                zmove = null;
                foreach (int id in m.Crowd.Z.Keys())
                    m.Crowd.Kill(id, Vec2.Zero, 0, "", true);
                res["trust"] = Trust(m, pid, fails);
                m.LabM["steps"] = res;
                m.LabM["rtt_server_ms"] = Math.Round(m.Rtt.Of(pid) * 1000.0);
                m.LabM["result"] = fails.Count == 0 ? "ok" : "FAIL";
                Debug.Log("PCLAB deadline_human_lag " + GdJson.Stringify(m.LabM) + (fails.Count > 0 ? " | " + string.Join(" | ", fails) : ""));
                Assert.IsEmpty(fails, string.Join("\n", fails));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>game.gd:10311-10371 _lab_trust (server-side, on a scripted body view in the Conference Room).</summary>
        static GdDict<string, object?> Trust(DeadlineMode m, int pid, List<string> f)
        {
            var o = new GdDict<string, object?>();
            var pos = new Vec3(-10.4f, 1.0f, -15.0f);
            var fwd = new Vec3(1, 0, 0);
            var pivot = pos + new Vec3(0, 0.9f, 0);
            int zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(-6.4f, -15.0f) }, 9999.0, 0.0);
            var keep = m.Game.Inputs.TryGetValue(pid, out var kin) ? kin : default;
            var cases = new (string Name, Vec3 Co, bool Has, int Want)[]
            {
                ("near", pivot + new Vec3(-1.2f, 0.4f, 0.7f), true, 1), ("far", pivot + new Vec3(-5.5f, 0.4f, 0.0f), true, -1),
                ("wall", pivot + new Vec3(-2.6f, 0.3f, 0.0f), true, -1), ("dropped", Vec3.Zero, false, -1), ("none", Vec3.Zero, false, 0),
            };
            foreach (var cs in cases)
            {
                var gi = keep;
                gi.CamOrigin = cs.Name == "dropped" ? pivot + new Vec3(0, 0, 30) : GdVec.Inf;
                m.Game.Inputs[pid] = gi;
                var p = new DlBody { Pid = pid, Pos = pos, AimFlat = fwd, Cam = cs.Has ? cs.Co : (Vec3?)null, Aim = cs.Has ? Vec3.Normalize(new Vec3(-6.4f, 1.0f, -15.0f) - cs.Co) : fwd };
                int st = m.LabCamState(p);
                double hp0 = m.Crowd.Z[zid].Hp;
                m.LabShootLine(p, 5.0);
                bool hit = m.Crowd.Z[zid].Hp < hp0;
                o[cs.Name] = "state " + st + " hit " + hit;
                if (st != cs.Want)
                    f.Add(GdFormat.F("trust %s: camera state %d, want %d", cs.Name, (long)st, (long)cs.Want));
                if (st < 0 && hit)
                    f.Add("trust " + cs.Name + ": a blocked camera still hit");
                if (cs.Name == "near" && !hit)
                    f.Add("trust near: a trusted camera's shot missed the coworker in front");
            }
            m.Crowd.Kill(zid, Vec2.Zero, 0, "", true);
            var off = new Vec2((float)(5.0 * Math.Cos(GdMath.DegToRad(8.5))), (float)(5.0 * Math.Sin(GdMath.DegToRad(8.5))));
            int z2 = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(-10.4f + off.X, -15.0f + off.Y) }, 9999.0, 0.0);
            var gi2 = keep;
            gi2.CamOrigin = GdVec.Inf;
            m.Game.Inputs[pid] = gi2;
            var pn = new DlBody { Pid = pid, Pos = pos, AimFlat = fwd, Aim = fwd };
            m.LabCamState(pn);
            double hp1 = m.Crowd.Z[z2].Hp;
            var dir = m.LabAim(pn, m.R.IsBot(pid) ? 10.0 : 0.0);
            m.LabShootLine(pn, 5.0);
            bool snapped = Math.Abs(dir.AngleTo(new Vec2(1, 0))) > 0.01f, hit2 = m.Crowd.Z[z2].Hp < hp1;
            o["assist"] = "snapped " + snapped + " hit " + hit2;
            if (snapped || hit2)
                f.Add("trust: a person with no camera got aim assist");
            var botDir = m.LabAim(pn, 10.0);
            o["bot_snaps"] = Math.Abs(botDir.AngleTo(new Vec2(1, 0))) > 0.01f;
            if (!(bool)o["bot_snaps"]!)
                f.Add("trust: the bots' 10 degree assist didn't snap either (bad setup)");
            m.Crowd.Kill(z2, Vec2.Zero, 0, "", true);
            m.Game.Inputs[pid] = keep;
            return o;
        }

        /// <summary>game.gd:9667-9724 deadline_box_start / deadline_perk_shuffle / deadline_perk_fixed, the net halves (card 62):
        /// a host (with its own player), a client and a late joiner 2 s later: the box starts where the seed says, the
        /// perks are shuffled by default (fixed: the classic spots), and every client has the host's seed, perk order,
        /// and box spot (from its state) with only that spot's buttons in the world.</summary>
        [UnityTest]
        public IEnumerator SeedNet([Values("deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed")] string lab)
        {
            DeadlineMode.LabOverride = lab;
            DeadlineMode.LabStartHook = mm => mm.S.Stage = "lab";
            var kids = new List<SessionPeer>();
            var f = new List<string>();
            ushort port = (ushort)(lab == "deadline_box_start" ? LabPort.At(2) : lab == "deadline_perk_shuffle" ? LabPort.At(3) : LabPort.At(4));
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("deadline");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is DeadlineMode, 10, "the mode loaded");
                var m = (DeadlineMode)srv.Session.Mode!;
                var c0 = DeadlineLabTests.Join(port, "Seed0", kids);
                yield return NetHandshakeTests.Until(() => c0.Session.Mode is DeadlineMode cm && cm.Cl != null, 30, "client 1");
                yield return new WaitForSecondsRealtime(2.0f);
                var c1 = DeadlineLabTests.Join(port, "Seed1", kids);
                yield return NetHandshakeTests.Until(() => c1.Session.Mode is DeadlineMode cm && cm.Cl != null && cm.LevelSeed >= 0, 30, "the late joiner");
                yield return new WaitForSecondsRealtime(0.6f);
                if (m.S.Box.Spot != Floor.BoxStart(m.LevelSeed))
                    f.Add("box at " + m.S.Box.Spot + ", the seed says " + Floor.BoxStart(m.LevelSeed));
                if (lab == "deadline_box_start" && m.S.Box.Spot == 0)
                    f.Add("the box start lab picked a seed with the classic spot");
                if (lab == "deadline_perk_shuffle" && (m.S.PerkTries == 0 || !m.PerkShuffle))
                    f.Add("the host didn't shuffle (the default)");
                if (lab == "deadline_perk_fixed" && (m.PerkShuffle || string.Join(",", m.S.Perks) != string.Join(",", Floor.ClassicPerks()) || m.LevelSeed <= 0))
                    f.Add("fixed mode: shuffle " + m.PerkShuffle + " seed " + m.LevelSeed + " perks " + string.Join(",", m.S.Perks));
                int ci = 0;
                foreach (var k in kids)
                {
                    var c = (DeadlineMode)k.Session.Mode!;
                    if (c.LevelSeed != m.LevelSeed || c.PerkShuffle != m.PerkShuffle || string.Join(",", c.S.Perks) != string.Join(",", m.S.Perks))
                        f.Add(GdFormat.F("client %d: seed %d shuffle %s perks %s", (long)ci, c.LevelSeed, c.PerkShuffle.ToString(), string.Join(",", c.S.Perks)));
                    if (c.Cl == null || c.Cl.Bx.Spot != m.S.Box.Spot)
                        f.Add("client " + ci + " box " + (c.Cl?.Bx.Spot ?? -1) + ", the box is at " + m.S.Box.Spot);
                    var spots = DeadlineWire.ClBoxSpots(c.Cl!);
                    if (spots.Count != 1 || spots[0] != m.S.Box.Spot)
                        f.Add("client " + ci + " box buttons at " + string.Join(",", spots));
                    ci++;
                }
                m.LabM["seed"] = m.LevelSeed;
                m.LabM["box"] = (long)m.S.Box.Spot;
                m.LabM["perks"] = string.Join(",", m.S.Perks);
                m.LabM["shuffle"] = m.PerkShuffle;
                m.LabM["clients"] = (long)kids.Count;
                m.LabM["result"] = f.Count == 0 ? "ok" : "FAIL";
                Debug.Log("PCLAB " + lab + " " + GdJson.Stringify(m.LabM) + (f.Count > 0 ? " | " + string.Join(" | ", f) : ""));
                Assert.IsEmpty(f, string.Join("\n", f));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        static int I(Dictionary<string, double> v, string k, int dflt = 0) => v.TryGetValue(k, out var x) ? (int)x : dflt;

        /// <summary>gunfeel_lab.gd:186-270 _check.</summary>
        static void Check(DeadlineMode m, string step, int pid, DlPlayer s, Dictionary<string, double> rep, int srv, List<string> f, GdDict<string, object?> res)
        {
            var line = new GdDict<string, object?>();
            foreach (var kv in rep)
                if (!kv.Key.StartsWith("dev.", StringComparison.Ordinal))
                    line[kv.Key] = kv.Value;
            line["server_shots"] = (long)srv;
            line["fired"] = (long)s.Fired;
            res[step] = line;
            int echo = I(rep, "echo"), shots = I(rep, "shots"), cut = I(rep, "cut_shots");
            int pred = I(rep, "hm.pred"), conf = I(rep, "hm.confirmed"), canc = I(rep, "hm.cancelled");
            if (echo != 0)
                f.Add(GdFormat.F("%s: %d echoes of the client's own shot reached it", step, (long)echo));
            switch (step)
            {
                case "fire":
                case "miss":
                case "head":
                    if (shots != 1 || srv != 1)
                        f.Add(GdFormat.F("%s: local shots %d, server shots %d (want 1 / 1)", step, (long)shots, (long)srv));
                    if (!rep.ContainsKey("delay.0"))
                        f.Add(step + ": no press -> effect timing");
                    else if (rep["delay.0"] > 1)
                        f.Add(GdFormat.F("%s: the shot came %d physics frames after the press", step, (long)rep["delay.0"]));
                    if (I(rep, "late") != 0)
                        f.Add(step + ": the server fired a shot the client hadn't drawn");
                    if (step == "miss")
                    {
                        if (pred != 0)
                            f.Add("miss: predicted a hit on a wall");
                    }
                    else
                    {
                        if (pred != 1 || conf != 1 || canc != 0)
                            f.Add(GdFormat.F("%s: hit marker pred %d / confirmed %d / cancelled %d", step, (long)pred, (long)conf, (long)canc));
                        if (step == "head" && I(rep, "hm.upgraded") != 1)
                            f.Add("head: the headshot wasn't marked as one");
                    }
                    break;
                case "refuse":
                    if (shots != 1 || srv != 0)
                        f.Add(GdFormat.F("refuse: local shots %d, server shots %d (want 1 drawn, 0 fired)", (long)shots, (long)srv));
                    if (I(rep, "refused") < 1 || cut != 1)
                        f.Add(GdFormat.F("refuse: refusals %d, shots cut %d (want 1 / 1)", (long)I(rep, "refused"), (long)cut));
                    if (I(rep, "alive_before") < 1 || I(rep, "alive_after", -1) != 0)
                        f.Add(GdFormat.F("refuse: effects alive before / after the cut %d / %d", (long)I(rep, "alive_before"), (long)I(rep, "alive_after", -1)));
                    if (pred == 1 && canc != 1)
                        f.Add("refuse: the predicted marker wasn't cancelled");
                    break;
                case "known":
                    if (shots != 0 || srv != 0)
                        f.Add(GdFormat.F("known: local shots %d, server shots %d (want none)", (long)shots, (long)srv));
                    if (I(rep, "dry") != 1)
                        f.Add(GdFormat.F("known: dry clicks %d (want 1)", (long)I(rep, "dry")));
                    if (cut != 0)
                        f.Add("known: something was cut");
                    break;
                case "hold":
                    if (srv < 4 || shots - cut != srv || cut > 1)
                        f.Add(GdFormat.F("hold: local shots %d (%d cut), server shots %d", (long)shots, (long)cut, (long)srv));
                    break;
                case "reload":
                    if (I(rep, "reload_sounds") < 1)
                        f.Add("reload: no local reload sound on the press");
                    if (s.Rl <= 0.0 && DeadlineRules.CurWeapon(s).Ammo <= 3)
                        f.Add("reload: the server never reloaded");
                    break;
                case "hurt":
                    if (I(rep, "hm.hurt") != 1)
                        f.Add(GdFormat.F("hurt: damage arcs %d (want 1)", (long)I(rep, "hm.hurt")));
                    break;
                case "spread":
                {
                    var srvLog = new List<ServerRay>();
                    foreach (var e in m.DevLog)
                        srvLog.Add(new ServerRay(e.Pid, e.N, e.K, e.Dev));
                    var clr = new List<ClientRay>();
                    for (int i = 0; rep.ContainsKey("dev." + i + ".n"); i++)
                        clr.Add(new ClientRay(I(rep, "dev." + i + ".n"), I(rep, "dev." + i + ".k"), new Vec2((float)rep["dev." + i + ".x"], (float)rep["dev." + i + ".y"])));
                    var dv = WeaponFeel.DevMatch(srvLog, pid, clr);
                    line["dev"] = GdFormat.F("matched %d wide %d bad %d client %d server %d worst %.4f", (long)dv.Matched, (long)dv.Wide, (long)dv.Bad, (long)dv.Client, (long)dv.Server, dv.Worst);
                    if (dv.Matched < 3 || dv.Wide < 1 || dv.Bad != 0)
                        f.Add("spread: client vs server deviations " + line["dev"]);
                    break;
                }
                case "wrong":
                    if (pred != 1 || conf != 0 || canc != 1 || I(rep, "hm.late") != 0)
                        f.Add(GdFormat.F("wrong: hit marker pred %d confirmed %d cancelled %d late %d", (long)pred, (long)conf, (long)canc, (long)I(rep, "hm.late")));
                    int cms = I(rep, "cancel_ms", -1);
                    if (cms < 0 || cms >= 280)
                        f.Add(GdFormat.F("wrong: the wrong marker went after %d ms", (long)cms));
                    if (I(rep, "showing") != 0)
                        f.Add("wrong: a marker still showing after the cancel");
                    if (shots != 1 || srv != 1)
                        f.Add(GdFormat.F("wrong: local shots %d, server shots %d (want 1 / 1)", (long)shots, (long)srv));
                    break;
                case "down":
                    if (s.St != DlSt.Down)
                        f.Add("down: the client wasn't down on the server (state " + (int)s.St + ")");
                    if (srv < 2 || shots - cut != srv)
                        f.Add(GdFormat.F("down: local shots %d (%d cut), server shots %d", (long)shots, (long)cut, (long)srv));
                    if (I(rep, "p9_snd") != shots || I(rep, "lmg_snd") != 0)
                        f.Add(GdFormat.F("down: local P9 sounds %d / LMG sounds %d for %d shots", (long)I(rep, "p9_snd"), (long)I(rep, "lmg_snd"), (long)shots));
                    break;
            }
        }
    }
}
