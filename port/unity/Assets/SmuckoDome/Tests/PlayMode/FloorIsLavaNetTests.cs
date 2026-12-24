using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.FloorIsLava;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The Floor Is Lava net labs (cards P4-FIL-24/25/26 net halves) with real FishNet clients in this process (the
    /// Godot labs started a --join process; GrandmasNapLabTests.GnSeedNet's pattern): lava_seed_net (host, a client and a
    /// late joiner build the same tower), lava_jump_net (a client's held / tapped jumps reach the server: full jumps and
    /// short hops), lava_pk_net (a client behind 60 ms of fake lag vaults, jumps onto the rope, climbs it in the fast
    /// gear and pulls up onto the tower: it draws itself where the server has it and never snaps), plus a dedicated
    /// server with a predicting client playing a real round. Godot baselines in FloorIsLavaLabTests.Godot. LabPort +10..+19.
    /// </summary>
    public class FloorIsLavaNetTests
    {
        static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["lava_seed_net"] = "{\"built\":\"09669d73\",\"clients\":2,\"layout\":\"32c21dde\",\"tower\":629273}",
            ["lava_jump_net"] = "{\"client_peer\":true,\"held_s\":[0.46,0.06,0.52,0.06,0.26,0.44],\"rises\":[1.31,0.32,1.31,0.32,1.24,1.31]}",
            ["lava_pk_net"] = "{\"client_big_steps\":0,\"client_frames\":1856,\"client_max_step_m\":0.3,\"client_off_m\":0.0,\"client_pos\":[40.0,5.35,25.02],\"climbs\":1,\"mantles\":2,\"server_pos\":[40.0,5.35,25.02]}",
            ["lava_sfx_net"] = "{\"amb_curve\":[-4.0,-9.3,-15.4,-28.5,-52.0,-80.0],\"amb_far\":-11.3,\"amb_near\":-4.0,\"client_heard\":{\"fil_climb\":3,\"fil_hatch\":3,\"fil_land\":2,\"fil_mantle\":9,\"fil_roof\":1,\"fil_sizzle\":2,\"fil_surge\":2},\"client_is_peer\":true,\"host_heard\":{\"fil_climb\":3,\"fil_hatch\":3,\"fil_land\":2,\"fil_mantle\":9,\"fil_roof\":1,\"fil_sizzle\":2,\"fil_surge\":2}}",
            ["lava_en_plan"] = "{\"client_digest_same\":\"37f27a66\",\"client_plan_same_as_server\":\"[\\\"\\\", \\\"rat\\\", \\\"\\\", \\\"\\\", \\\"cat\\\", \\\"bat\\\", \\\"bat\\\"]\",\"client_sees_the_plan\":\"{ 1: \\\"rat\\\", 4: \\\"cat\\\", 5: \\\"bat\\\", 6: \\\"bat\\\" } vs { 1: \\\"rat\\\", 4: \\\"cat\\\", 5: \\\"bat\\\", 6: \\\"bat\\\" }\",\"every_kind_turns_up\":8,\"lots_rate\":0.69,\"off_none\":0,\"ok\":true,\"plans_consistent\":[],\"server_spawned_its_plan\":\"{ 1: \\\"rat\\\", 4: \\\"cat\\\", 5: \\\"bat\\\", 6: \\\"bat\\\" }\",\"some_rate\":0.35,\"tower\":0,\"wall_s\":9.7}",
            ["lava_en_net"] = "{\"client_knocked_m\":4.42,\"client_off_m\":0.01,\"hit_after_s\":0.4,\"late_join_seen_s\":1.5,\"ok\":true,\"packets\":1249,\"server_vel_after_hit\":5.6,\"wall_s\":15.7}",
        };

        static SessionPeer Join(ushort port, string name, List<SessionPeer> kids, int relay = 0)
        {
            var node = NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", relay > 0 ? (ushort)relay : port);
            kids.Add(cl);
            return cl;
        }

        static void Table(string lab, GdDict<string, object?> m)
        {
            FloorIsLavaLabTests.Godot[lab] = Godot[lab];
            FloorIsLavaLabTests.Table(lab, m);
        }

        /// <summary>game.gd:4812-4878 lava_seed_net (FIL-24): a seeded lab, so a generated tower; two clients (one 2 s
        /// late) report seed / layout_hash / built_hash, all the host's. And Godot's own tower 629273 hashes the same here.</summary>
        [UnityTest]
        public IEnumerator LavaSeedNet()
        {
            var g = new LavaBuild(true);
            g.BuildLayout(629273);
            Debug.Log("PCLAB lava_seed_net godot tower 629273: unity layout " + g.LayoutHash.Substring(0, 8) + " built " + g.BuiltHash.Substring(0, 8) + " | godot 32c21dde 09669d73");
            Assert.AreEqual("32c21dde", g.LayoutHash.Substring(0, 8), "Godot's layout_hash for tower 629273");
            Assert.AreEqual("09669d73", g.BuiltHash.Substring(0, 8), "Godot's built_hash for tower 629273");
            FloorIsLavaMode.LabOverride = "lava_seed_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is FloorIsLavaMode, 10, "the host built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                Join(LabPort.At(10), "Seed0", kids);
                yield return NetHandshakeTests.Until(() => m.SeedRep.Count >= 1, 30, "client 1 reported its tower");
                yield return new WaitForSecondsRealtime(2.0f);
                Join(LabPort.At(10), "Seed1", kids);
                yield return NetHandshakeTests.Until(() => m.SeedRep.Count >= 2, 30, "the late joiner reported its tower");
                m.LabM["tower"] = m.TowerSeed;
                m.LabM["layout"] = m.LayoutHash.Substring(0, 8);
                m.LabM["built"] = m.BuiltHash.Substring(0, 8);
                m.LabM["clients"] = (long)m.SeedRep.Count;
                int i = 1;
                foreach (var kv in m.SeedRep)
                {
                    m.LabM["client_" + i++] = GdFormat.F("%d %s %s", kv.Value.Seed, kv.Value.Layout.Substring(0, 8), kv.Value.Built.Substring(0, 8));
                    Assert.AreEqual(m.TowerSeed, kv.Value.Seed, "seed");
                    Assert.AreEqual(m.LayoutHash, kv.Value.Layout, "layout_hash");
                    Assert.AreEqual(m.BuiltHash, kv.Value.Built, "built_hash");
                }
                Table("lava_seed_net", m.LabM);
                Assert.Greater(m.TowerSeed, 0L, "a seeded lab gets a generated tower");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                FloorIsLavaMode.LabOverride = "";
            }
        }

        /// <summary>game.gd:4342-4430 lava_jump_net (FIL-25): the client holds jump by JN_SEQ (0.6, 0.05, 0.6, 0.05, 0.3,
        /// 0.6 s, one every 1.5 s) once it stands on the rig; the server judges each jump by how long IT saw jump held.</summary>
        [UnityTest]
        public IEnumerator LavaJumpNet()
        {
            FloorIsLavaMode.LabOverride = "lava_jump_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(11), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is FloorIsLavaMode, 10, "the host built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                var cl = Join(LabPort.At(11), "Jumper", kids);
                srv.Node.MaxFrameTicks = 1;   // (in-process peers: one tick per frame, see DeadlineNetLabTests.TickClocks)
                cl.Node.MaxFrameTicks = 1;
                double t0 = -1.0;
                var start = FloorIsLavaMode.Rig + new Vec3(-20, 0.95f, 14);
                var seq = FloorIsLavaMode.JumpNetSeq;
                cl.Session.LocalBot = (pid, t) =>
                {
                    bool held = false;
                    var b = cl.Session.PredBody;
                    if (b != null && t0 < 0.0 && b.DrawnPosition.DistanceTo(start) < 0.6f && Math.Abs(b.Velocity.Y) < 0.1f)
                        t0 = t + 1.0;
                    if (t0 >= 0.0)
                        for (int i = 0; i < seq.Count; i++)
                            if (t >= t0 + 1.5 * i && t < t0 + 1.5 * i + seq[i])
                                held = true;
                    return new InputFrame { Held = held ? Buttons.Jump : Buttons.None, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf, Human = true };
                };
                yield return srv.UntilTicks(() => m.LabDone, 60, "lava_jump_net reported", 600f);   // (game time: under load FishNet drops ticks)
                Debug.Log("PCLAB lava_jump_net: " + GdJson.Stringify(m.LabM));
                Table("lava_jump_net", m.LabM);
                Assert.IsFalse(m.LabM.Has("FAIL"), GdJson.Stringify(m.LabM));
                var pred = cl.Session.Pred;
                Debug.Log("PCLAB lava_jump_net client corrections " + (pred?.Corrections ?? -1));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                FloorIsLavaMode.LabOverride = "";
            }
        }

        /// <summary>Joined in the yard, as everybody does, then the tower, the yard, a kart race and the tower again, 60 ms away: each time in the tower
        /// they walk, on the host as on their own screen. (The host asked only at a player's first input whether their body walks by its own
        /// inputs: whoever came in through the yard stood still in the tower for good, 2026-12-23.)</summary>
        [UnityTest]
        public IEnumerator FromTheYardTheyWalkInTheTower()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(13), dedicated: true, modes: new ModeRegistry());   // (nobody else to bump into: that isn't predicted)
                srv.Session.ServerLoadMode("lobby");
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,0", new GodotRng(4244))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(13));
                srv.PumpEachTick(proxy);
                srv.Node.MaxFrameTicks = 1;
                var cl = Join(LabPort.At(13), "Yardie", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                int n = -1;   // (ticks walked, 40 one way and 40 back; -1: stands)
                cl.Session.LocalBot = (pid, t) => new InputFrame
                {
                    Move = n < 0 ? Vec2.Zero : new Vec2(n++ / 40 % 2 == 0 ? 1 : -1, 0), Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf, Human = true,
                };
                yield return srv.UntilTicks(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId) && cl.Session.Mode != null, 20, "in the yard");
                int me = cl.Net.MyId;
                var bad = new List<string>();
                foreach (string mode in new[] { "lobby", "floor_is_lava", "lobby", "kart", "floor_is_lava" })
                {
                    if (srv.Session.ModeId != mode)
                        srv.Session.ServerLoadMode(mode);
                    yield return srv.UntilTicks(() => cl.Session.ModeId == mode && cl.Session.PlayersByPeer.ContainsKey(me), 30, mode + " on the client");
                    n = -1;   // (what was under way when it loaded has come in by now)
                    yield return srv.WaitTicks(2.0);
                    n = 0;
                    if (mode != "floor_is_lava")
                    {
                        yield return srv.WaitTicks(2.0);   // (inputs under way when the next one loads)
                        continue;
                    }
                    var there = srv.Session.PlayersByPeer[me];
                    var here = cl.Session.PredBody!;
                    var a = there.Position;
                    var b = here.Mover!.S.Pos;
                    double farT = 0, farH = 0;
                    yield return srv.WaitTicks(0.5);
                    int corr = cl.Session.Pred!.Corrections;
                    for (int i = 0; i < 40; i++)
                    {
                        yield return srv.WaitTicks(0.1);
                        farT = Math.Max(farT, there.Position.DistanceTo(a));
                        farH = Math.Max(farH, here.Mover!.S.Pos.DistanceTo(b));
                    }
                    corr = cl.Session.Pred.Corrections - corr;
                    n = -1;
                    yield return srv.WaitTicks(1.0);
                    double off = there.Position.DistanceTo(here.Mover!.S.Pos);
                    string line = GdFormat.F("walked %.2f m on the host, %.2f m on their screen, %d corrections in 4 s, %.3f m apart standing", farT, farH, (long)corr, off);
                    Debug.Log("PCLAB lava_from_yard " + line);
                    if (farT < 2.0 || Math.Abs(farT - farH) > 0.3 || corr > 2 || off > 0.05)
                        bad.Add(line);
                }
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>From the yard into a real round with the stick held from the start, as people do: from the first second their own screen goes
        /// one way in even steps; then the lava gets them and they swim on as a lurker; and in the next match they walk again: after the results and the yard, and
        /// straight from tower to tower, as from practice.</summary>
        [UnityTest]
        public IEnumerator FromTheYardAliveThenALurkerThenTheNextMatch()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(14), dedicated: true, modes: new ModeRegistry());
                ((Roster)srv.Session.Roster).BotsMode = "off";   // (a bot starts beside the walker and brushes past: a fair push, corrected on their own screen; 14 to 22 of them now and then, 2026-12-23)
                srv.Session.ServerLoadMode("lobby");
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,0", new GodotRng(4245))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(14));
                srv.PumpEachTick(proxy);
                srv.Node.MaxFrameTicks = 1;
                var cl = Join(LabPort.At(14), "Yardie", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                Join(LabPort.At(14), "Other", kids);    // (two more, or the round is over with the first toast)
                Join(LabPort.At(14), "Third", kids);
                var move = Vec2.Zero;
                cl.Session.LocalBot = (pid, t) => new InputFrame { Move = move, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf, Human = true };
                yield return srv.UntilTicks(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.Count == 3 && cl.Session.Mode != null, 20, "three in the yard");
                int me = cl.Net.MyId;
                yield return srv.WaitTicks(1.0);
                move = new Vec2(0, -1);
                var bad = new List<string>();
                // drawn each client tick: how far it went the wrong way, and steps no legs make
                double back = 0;
                int leaps = 0;
                Vec3? prev = null;
                bool watch = false;
                cl.AfterTick += () =>
                {
                    if (!watch || cl.Session.PredBody == null) return;
                    var at = cl.Session.PredBody.DrawnPosition;
                    if (prev is Vec3 p)
                    {
                        back = Math.Max(back, at.Z - p.Z);
                        if (at.DistanceTo(p) > 0.3) leaps++;   // (a walk is 0.1; catching up after the start signal 0.2 at first, by the delay)
                    }
                    prev = at;
                };
                for (int round = 1; round <= 3; round++)
                {
                    move = new Vec2(0, -1);
                    srv.Session.ServerLoadMode("floor_is_lava");
                    var m = (FloorIsLavaMode)srv.Session.Mode!;
                    yield return srv.UntilTicks(() => m.Phase == Core.Modes.RoundPhase.Play && cl.Session.PredBody != null, 30, "match " + round);
                    var there = srv.Session.PlayersByPeer[me];
                    var a = there.Position;
                    var here = cl.Session.PredBody!;
                    var b = here.DrawnPosition;
                    int corr = cl.Session.Pred!.Corrections;
                    back = leaps = 0; prev = null; watch = true;
                    yield return srv.WaitTicks(0.7);
                    watch = false;
                    move = Vec2.Zero;
                    corr = cl.Session.Pred.Corrections - corr;
                    yield return srv.WaitTicks(0.7);
                    double host = there.Position.DistanceTo(a), own = here.DrawnPosition.DistanceTo(b);
                    string line = GdFormat.F("match %d: %.2f m on the host, %.2f m on their screen, %d corrections, at most %.3f m the wrong way, %d leaps", (long)round, host, own, (long)corr, back, (long)leaps);
                    Debug.Log("PCLAB lava_round " + line);
                    if (host < 0.5 || Math.Abs(host - own) > 0.1 || corr > 6 || back > 0.03 || leaps > 0)   // (the tower is another each time: some furniture may be in the way)
                        bad.Add(line);
                    there.Position = new Vec3(there.Position.X, -80f, there.Position.Z);   // (lost in the lava)
                    yield return srv.UntilTicks(() => ((PlayerBody)there).Eliminated, 5, "toasted");
                    yield return srv.WaitTicks(0.5);
                    a = there.Position;
                    b = here.DrawnPosition;
                    move = new Vec2(0, 1);
                    yield return srv.WaitTicks(1.5);
                    host = Math.Abs(there.Position.Z - a.Z);
                    own = Math.Abs(here.DrawnPosition.Z - b.Z);
                    line = GdFormat.F("a lurker: %.2f m on the host, %.2f m on their screen", host, own);
                    Debug.Log("PCLAB lava_round " + line);
                    if (host < 2.0 || Math.Abs(host - own) > 0.5)
                        bad.Add(line);
                    if (round == 1)
                    {
                        m.EndRound(new List<int>());
                        yield return srv.UntilTicks(() => srv.Session.ModeId == "lobby", 60, "the results, then the yard", 120f);
                        yield return srv.WaitTicks(1.0);
                    }
                }
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>pk_lab.gd lava_pk_net (FIL-26): a client behind --fake-lag=60,10,0 runs -z from the course start,
        /// sprints the last 2.3 m to the rope, jumps at it (held 0.5 s), climbs it with sprint held and pulls up onto the
        /// rope tower; it logs where it draws itself. The server: it ended up standing on the tower, grabbed the rope,
        /// mantled; the client draws itself within 0.25 m of the server's body and never stepped 0.6 m in one frame.</summary>
        [UnityTest]
        public IEnumerator LavaPkNet()
        {
            FloorIsLavaMode.LabOverride = "lava_pk_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(12), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is FloorIsLavaMode, 10, "the host built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                var spec = FakeLagSpec.Parse("60,10,0", new GodotRng(4243))!;
                using var proxy = new UdpFakeLagProxy(spec);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(12));
                srv.PumpEachTick(proxy);   // (the relay on game time: see SessionPeer.PumpEachTick)
                srv.Node.MaxFrameTicks = 1;   // (in-process peers: one tick per frame, see DeadlineNetLabTests.TickClocks)
                var cl = Join(LabPort.At(12), "Climber", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                var rig = FloorIsLavaMode.Rig;
                bool go = false, jumped = false, stop = false;
                double jt = 0.0, maxStep = 0.0, logT = 0.0, lastT = 0.0;
                int big = 0, frames = 0;
                Vec3? prev = null;
                float ropeZ = rig.Z + FloorIsLavaMode.NetRope.Z;
                cl.Session.LocalBot = (pid, t) =>
                {
                    var f = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf, Human = true };
                    var b = cl.Session.PredBody;
                    if (b == null)
                        return f;
                    var at = b.DrawnPosition;
                    if (!go)
                    {
                        if (at.DistanceTo(rig + FloorIsLavaMode.NetStart) < 0.6f && Math.Abs(b.Velocity.Y) < 0.1f)
                        {
                            go = true;
                            prev = at;
                        }
                        return f;
                    }
                    if (prev.HasValue)
                    {
                        double step = at.DistanceTo(prev.Value);
                        maxStep = Math.Max(maxStep, step);
                        if (step > 0.4)
                            big++;
                    }
                    prev = at;
                    frames++;
                    var held = Buttons.None;
                    if (!stop)
                    {
                        f.Move = new Vec2(0, -1);
                        if (at.Z < ropeZ + 2.3f)
                            held |= Buttons.Sprint;
                        if (!jumped && at.Z < ropeZ + 1.5f)
                        {
                            jumped = true;
                            jt = t;
                        }
                        if (jumped && t < jt + 0.5)
                            held |= Buttons.Jump;
                        if (at.Y - 0.85 > 4.3)
                            stop = true;
                    }
                    if (stop)
                        f.Move = Vec2.Zero;
                    f.Held = stop ? Buttons.None : held;
                    logT += t - lastT;
                    lastT = t;
                    if (logT > 0.25 && cl.Session.Mode is FloorIsLavaMode cm)
                    {
                        logT = 0.0;
                        cm.SendPkClientLog(at, maxStep, big, frames);
                    }
                    return f;
                };
                yield return srv.UntilTicks(() => m.LabDone, 90, "lava_pk_net reported", 600f);
                Debug.Log("PCLAB lava_pk_net: " + GdJson.Stringify(m.LabM) + " corrections " + (cl.Session.Pred?.Corrections ?? -1));
                Table("lava_pk_net", m.LabM);
                Assert.IsFalse(m.LabM.Has("FAIL"), GdJson.Stringify(m.LabM));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                FloorIsLavaMode.LabOverride = "";
            }
        }

        /// <summary>A dedicated server (no host body) and one predicting client play a real round of the classic tower
        /// (FIL_SEED=0): the client builds the server's tower, gets the 10 Hz state (the lava rises after the grace),
        /// walks and jumps with its own prediction (few corrections, drawn where the server has it), and nothing throws.</summary>
        [UnityTest]
        public IEnumerator DedicatedServerAndClient()
        {
            Environment.SetEnvironmentVariable("FIL_SEED", "0");
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(13), dedicated: true, modes: new ModeRegistry());
                var cl = Join(LabPort.At(13), "Runner", kids);
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "the client registered");
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is FloorIsLavaMode cm0 && cm0.TowerSeed >= 0, 15, "the client built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                var cm = (FloorIsLavaMode)cl.Session.Mode!;
                cl.Session.LocalBot = (pid, t) => new InputFrame
                {
                    Move = GdMath.FMod(t, 4.0) < 2.0 ? new Vec2(1, 0) : new Vec2(-1, 0),
                    Held = GdMath.FMod(t, 1.3) < 0.4 ? Buttons.Jump : Buttons.None,
                    Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf, Human = true,
                };
                yield return NetHandshakeTests.Until(() => cl.Session.Pred != null && cl.Session.Pred.Acked != 0, 15, "the client predicts its own body");
                yield return NetHandshakeTests.Until(() => cm.Cl != null && cm.Cl.Y > LavaRules.Lava0 + 0.2, 30, "the lava rises on the client");
                yield return new WaitForSecondsRealtime(3f);
                var pred = cl.Session.Pred!;
                var cb = cl.Session.PredBody!;
                var sb = (PlayerBody)srv.Session.PlayersByPeer[cl.Net.MyId];
                double off = cb.DrawnPosition.DistanceTo(sb.Position);
                Debug.Log(GdFormat.F("PCLAB fil_dedicated: tower %d server built %s client %s, states in %d (server sent %d), lava %.2f (server %.2f), corrections %d, replayed %d, drawn %.2f m from the server body, phase %s",
                    m.TowerSeed, m.BuiltHash.Substring(0, 8), cm.BuiltHash.Substring(0, 8), (long)cm.StatesIn, (long)m.StatesSent, cm.Cl!.Y, m.R.LavaY,
                    (long)pred.Corrections, (long)pred.Replayed, off, m.Phase.ToString()));
                Assert.AreEqual(m.BuiltHash, cm.BuiltHash, "the client built the server's tower");
                Assert.Greater(cm.StatesIn, 20, "the 10 Hz state reached the client");
                Assert.Less(off, 1.0, "the client draws its body near the server's (one round trip of motion at most)");
                Assert.Less(pred.Corrections, 40, "prediction mostly agrees with the server");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                Environment.SetEnvironmentVariable("FIL_SEED", null);
            }
        }

        /// <summary>game.gd:4452-4590 lava_sfx_net (FIL-23): lava_sfx while a real joined client listens; the client's
        /// tally (what it would play: the server's LavaSfxMsg + fil_hatch from the lids) has all of it.</summary>
        [UnityTest]
        public IEnumerator LavaSfxNet()
        {
            FloorIsLavaMode.LabOverride = "lava_sfx_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(14), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is FloorIsLavaMode, 10, "the host built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                Join(LabPort.At(14), "Ears", kids);
                yield return NetHandshakeTests.Until(() => m.LabDone, 120, "the lab reported");
                Debug.Log("PCLAB lava_sfx_net: " + GdJson.Stringify(m.LabM));
                Table("lava_sfx_net", m.LabM);
                Assert.IsFalse(m.LabM.Has("FAIL"), "lava_sfx_net: " + GdJson.Stringify(m.LabM));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                FloorIsLavaMode.LabOverride = "";
            }
        }

        /// <summary>The joined client's view for the critter labs (en_lab.gd client(), 5x a second).</summary>
        static void EnReport(FloorIsLavaMode m, SessionPeer cl)
        {
            if (!(cl.Session.Mode is FloorIsLavaMode cm) || cm.Enemies == null)
                return;
            var rep = new FloorIsLavaMode.EnRep { Seed = cm.TowerSeed };
            foreach (var kv in cm.Enemies.Seen)
                rep.Seen[kv.Key] = (kv.Value.Kind, kv.Value.K, kv.Value.Pos, kv.Value.St, kv.Value.Packets);
            if (cl.Session.PredBody is PlayerBody me)
                rep.Me = me.DrawnPosition;
            else if (cl.Session.PlayersByPeer.TryGetValue(cl.Net.MyId, out var mine) && mine != null && mine.Valid)
                rep.Me = mine.DrawnPosition;   // (suspended: drawn from the server's snapshots)
            if (cm.TowerSeed >= 0)
            {
                rep.PlanLots = LavaCritters.Plan(cm.TowerSeed, cm.Tower.Order, "lots", LavaBuild.NF);
                rep.Digest = FloorIsLavaMode.EnDigest();
            }
            m.EnClientRep = rep;
        }

        static IEnumerator EnNetLab(string lab, ushort port, double secs, bool lag, Action<FloorIsLavaMode>? check = null)
        {
            FloorIsLavaMode.LabOverride = lab;
            var kids = new List<SessionPeer>();
            UdpFakeLagProxy? proxy = null;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("floor_is_lava");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is FloorIsLavaMode, 10, "the host built the tower");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                int relay = 0;
                if (lag)
                {
                    proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,0", new GodotRng(4244))!);
                    relay = proxy.Start("127.0.0.1", port);
                }
                yield return new WaitForSecondsRealtime(0.5f);
                var cl = Join(port, "Critter", kids, relay);
                float t0 = Time.realtimeSinceStartup;
                while (!m.LabDone && Time.realtimeSinceStartup - t0 < secs)
                {
                    EnReport(m, cl);
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM));
                Table(lab, m.LabM);
                Assert.IsTrue(m.LabDone, lab + " didn't report: " + GdJson.Stringify(m.LabM));
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(m.LabM));
                check?.Invoke(m);
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                proxy?.Dispose();
                FloorIsLavaMode.LabOverride = "";
            }
        }

        /// <summary>FIL-27 lava_en_plan (en_lab.gd:215-262, 327-358): plan() is deterministic, ~35% / ~70% of floors 2+ for
        /// SOME / LOTS (LOTS has every SOME critter), never the garage, a kind of that room; a joined client works out the
        /// same plans (the 60-seed digest and this tower's) and sees, from the packets, what the server spawned.</summary>
        [UnityTest]
        public IEnumerator LavaEnPlan() => EnNetLab("lava_en_plan", LabPort.At(15), 70, false);

        /// <summary>FIL-28 lava_en_net (en_lab.gd:364-458): a critter is out before a lagged client (60 +-10 ms) joins; the
        /// late joiner draws it; it notices the client, winds up and knocks it away (the client's own drawn body moves);
        /// held still, the client's copy sits where the server's is. The knock: one hit moves the client 2.21 / 2.49 m in
        /// Godot (two traced runs: 5 m/s, no control for 0.35 s, then the launched air brake, then crisp ground control
        /// stops it); the baseline's 4.42 m is two hits: en_lab.gd's 2.5 s window is wall-clock and the headless Godot
        /// run is ~17x faster than real time (1249 packets vs 72 here), so the rat's 7 s IMMUNE ran out inside it. Gate: one
        /// knock within ~10% of Godot's.</summary>
        [UnityTest]
        public IEnumerator LavaEnNet() => EnNetLab("lava_en_net", LabPort.At(16), 90, true, m =>
        {
            double k = (double)m.LabM["client_knocked_m"]!;
            Assert.That(k, Is.InRange(1.95, 2.75), "lava_en_net client_knocked_m (Godot, one knock: 2.21-2.49)");
        });
    }
}
