using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The owner, 2026-12-21: "the kart itself gets blurry". It was drawn at its last physics pose, 60 times a second, against a camera that glides at
    /// the screen's own rate. Here the real rig follows a kart flat out up the straight at 60, 144 and 240 frames a second (none of
    /// them quite even), and what's on the kart is measured on a 1080p screen: how far each frame is off the line between its neighbours.
    /// </summary>
    public class KartSharpTests
    {
        static double Jitter(double fps, bool between, out double worstDriver, out double lateBy)
        {
            KartRaceMode.LabOverride = "kart_drift";   // (the host goes straight up the road for its first 6 seconds)
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            KartLook.Between = between;
            GameObject? rigGo = null;
            worstDriver = lateBy = 0.0;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                var rig = CameraRig.Create(srv.Session, null);
                rigGo = rig.gameObject;
                rig.enabled = false;
                srv.Session.RigImpl = rig;
                rig.ResetFor(m);
                rig.Cam.aspect = 16f / 9f;
                double acc = 0.0, now = 0.0;
                srv.Session.TickClock = () => acc * 60.0;
                var rnd = new System.Random(5);
                KartLook? look = null;
                Transform? spot = null;
                var on = new List<Vector2>();
                var driver = new List<Vector2>();
                for (int f = 0; now < 6.55; f++)
                {
                    double dt = 1.0 / fps * (0.85 + 0.3 * rnd.NextDouble());
                    now += dt;
                    for (acc += dt; acc >= 1.0 / 60.0; acc -= 1.0 / 60.0)
                        srv.Session.Tick();
                    if (!srv.Session.PlayersByPeer.TryGetValue(1, out var p) || !(p.Vehicle is VehicleBody kart))
                        continue;
                    if (look == null)
                    {
                        look = KartLook.On(kart, m);
                        look.enabled = false;
                        kart.GetComponent<KartLookBack>().enabled = false;
                        spot = new GameObject("spot").transform;
                        spot.SetParent(kart.transform, false);
                        spot.localPosition = new Vector3(0.4f, 0.1f, -0.8f);
                    }
                    look.Undo();
                    look.Seat();
                    rig.Frame(dt, false);
                    look.Draw((float)dt);
                    lateBy = Math.Max(lateBy, now > 5.0 ? Vector3.Distance(kart.DrawnPose.position, kart.transform.position) : 0.0);
                    if (now < 5.4 || kart.Velocity.Length() < 18f)
                        continue;
                    Vector2 Px(Vector3 w)
                    {
                        var v = rig.Cam.WorldToViewportPoint(w);
                        return new Vector2(v.x * 1920f, v.y * 1080f);
                    }
                    on.Add(Px(spot!.position));
                    driver.Add(Px(((PlayerBody)p).DrawnPose.position));
                }
                double Worst(List<Vector2> l)
                {
                    double w = 0.0;
                    for (int i = 1; i < l.Count - 1; i++)
                        w = Math.Max(w, (l[i] - (l[i - 1] + l[i + 1]) * 0.5f).magnitude);
                    return w;
                }
                Assert.Greater(on.Count, fps * 0.6, "it drove");
                worstDriver = Worst(driver);
                return Worst(on);
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                KartRaceMode.LabOverride = "";
                KartLook.Between = true;
            }
        }

        [UnityTest]
        public IEnumerator TheKartIsSharpAtAnyFrameRate()
        {
            var bad = new List<string>();
            foreach (double fps in new[] { 60.0, 144.0, 240.0 })
            {
                double was = Jitter(fps, false, out double wasDriver, out _);
                yield return null;
                double now = Jitter(fps, true, out double nowDriver, out double late);
                yield return null;
                Debug.Log(GdFormat.F("PCLAB kart_sharp %d fps: jitter on a 1080p screen %.2f px drawn at the ticks, %.2f px between them (the driver %.2f / %.2f); drawn at most %.2f m behind the physics", (long)fps, was, now, wasDriver, nowDriver, late));
                if (now > 1.0 || nowDriver > 1.0)
                    bad.Add(fps + " fps: " + now + " / " + nowDriver);
                Assert.Less(late, 0.36, "a tick late at most");
            }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        /// <summary>Somebody walking (the yard, 120 frames a second): what hangs on them moves on evenly every frame. A body that holds something or sits is drawn
        /// where it is, and what the mirror turns stays turned.</summary>
        [UnityTest]
        public IEnumerator SomebodyWalkingIsSharpToo()
        {
            double Uneven(bool on, out double late)
            {
                WalkDraw.On = on;
                late = 0.0;
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    srv.Session.ServerLoadMode("lobby");
                    double acc = 0.0, worst = 0.0;
                    srv.Session.TickClock = () => acc * 60.0;
                    srv.Session.LocalBot = (me, t) => InputFrame.Of(new System.Numerics.Vector2(0f, -1f), Buttons.None);
                    Transform? spot = null;
                    var at = new List<Vector3>();
                    PlayerBody? b = null;
                    for (int f = 0; f < 240; f++)
                    {
                        for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                            srv.Session.Tick();
                        acc = Math.Max(acc, 0.0);
                        if (!srv.Session.PlayersByPeer.TryGetValue(1, out var p))
                            continue;
                        b = (PlayerBody)p;
                        if (spot == null)
                        {
                            spot = new GameObject("spot").transform;
                            spot.SetParent(b.transform, false);
                        }
                        b.GetComponent<WalkDraw>()?.Draw();
                        late = Math.Max(late, Vector3.Distance(spot.position, b.transform.position));
                        if (f > 40 && f < 85)   // (before they get to a wall)
                            at.Add(spot.position);
                    }
                    for (int i = 1; i < at.Count - 1; i++)
                        worst = Math.Max(worst, (at[i] - (at[i - 1] + at[i + 1]) * 0.5f).magnitude);
                    Assert.Greater(Vector3.Distance(at[0], at[at.Count - 1]), 0.8f, "they walked");
                    if (on)
                    {
                        var d = b!.GetComponent<WalkDraw>();
                        b.NetFlags |= 1;
                        d.Draw();
                        Assert.Less(Vector3.Distance(spot!.position, b.transform.position), 1e-4f, "holding something: where it is");
                        b.NetFlags &= ~1;
                        d.Draw();
                        spot.localRotation = Quaternion.Euler(0f, 90f, 0f);   // (the mirror)
                        b.NetFlags |= 1;
                        d.Draw();
                        Assert.Less(Quaternion.Angle(spot.localRotation, Quaternion.Euler(0f, 90f, 0f)), 0.1f, "left as it was turned");
                        Assert.Less(spot.localPosition.magnitude, 1e-4f, "and back in its place");
                    }
                    return worst;
                }
                finally
                {
                    WalkDraw.On = true;
                }
            }
            double was = Uneven(false, out _);
            yield return null;
            double now = Uneven(true, out double behind);
            Debug.Log(GdFormat.F("PCLAB walk_sharp: a frame is off by %.1f mm drawn at the ticks, %.1f mm between them; at most %.0f mm behind", was * 1000.0, now * 1000.0, behind * 1000.0));
            Assert.Greater(was, 0.01, "(the fault)");
            Assert.Less(now, was * 0.25);
            Assert.Less(behind, 0.25);
        }

        /// <summary>Somebody carrying a box as they walk: both move on evenly, and the box doesn't stir in their hands.</summary>
        [UnityTest]
        public IEnumerator WhatTheyCarryIsSharpToo()
        {
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 20; i++)
                gs.Tick();
            yield return null;
            var b = (PlayerBody)gs.PlayersByPeer[1];
            var box = (PropBody)gs.SpawnAt("prop", b.Position + new System.Numerics.Vector3(0f, 0.2f, -0.8f), System.Numerics.Quaternion.Identity,
                new GdDict<string, object?> { ["size"] = new List<object?> { 0.4, 0.4, 0.4 }, ["mass"] = 2.0 });
            box.Freeze = true;
            Transform Spot(Component on)
            {
                var t = new GameObject("spot").transform;
                t.SetParent(on.transform, false);
                return t;
            }
            Transform mine = Spot(b), its = Spot(box);
            double acc = 0.0, worst = 0.0, stir = 0.0;
            gs.TickClock = () => acc * 60.0;
            gs.LocalBot = (me, t) => InputFrame.Of(new System.Numerics.Vector2(0f, -1f), Buttons.None);
            var at = new List<Vector3>();
            var apart = new List<Vector3>();
            for (int f = 0; f < 75; f++)   // (before they get to a wall)
            {
                for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                {
                    box.Position = b.Position + new System.Numerics.Vector3(0f, 0.2f, -0.8f);   // (carried: with them, a tick behind)
                    box.Velocity = System.Numerics.Vector3.Zero;
                    gs.Tick();
                    b.NetFlags = 1 | box.Eid << 8;   // (held)
                }
                acc = Math.Max(acc, 0.0);
                b.GetComponent<WalkDraw>().Draw();
                if (box.GetComponent<WalkDraw>() is WalkDraw w && w != null)
                    w.Draw();
                if (f > 20)
                {
                    at.Add(mine.position);
                    apart.Add(its.position - mine.position);
                }
            }
            Assert.IsNotNull(box.GetComponent<WalkDraw>(), "picked up: drawn between ticks from then on");
            for (int i = 1; i < at.Count - 1; i++)
            {
                worst = Math.Max(worst, (at[i] - (at[i - 1] + at[i + 1]) * 0.5f).magnitude);
                stir = Math.Max(stir, (apart[i] - apart[i - 1]).magnitude);
            }
            Debug.Log(GdFormat.F("PCLAB carry_sharp: a frame is off by %.1f mm, the box stirs %.1f mm in their hands", worst * 1000.0, stir * 1000.0));
            Assert.Greater(Vector3.Distance(at[0], at[at.Count - 1]), 0.8f, "they walked");
            Assert.Less(worst, 0.01);
            Assert.Less(stir, 0.01);
        }

        /// <summary>A ball rolls and a crate flies, 120 pictures a second: they move on evenly in every one; their bodies go
        /// exactly where they went before; what lies still isn't touched; and a tick finds the picture where the body is.</summary>
        [UnityTest]
        public IEnumerator LooseThingsAreSharpToo()
        {
            (double Off, List<System.Numerics.Vector3> Path, double Still, double InTick) Run(bool on)
            {
                WalkDraw.On = on;
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    var gs = srv.Session;
                    gs.ServerLoadMode("lobby");
                    double acc = 0.0, off = 0.0, rest = 0.0, inTick = 0.0;
                    gs.TickClock = () => acc * 60.0;
                    for (int i = 0; i < 20; i++)
                        gs.Tick();
                    var size = new List<object?> { 0.4, 0.4, 0.4 };
                    PropBody Box(float x, bool fly) => (PropBody)gs.SpawnAt("prop", new System.Numerics.Vector3(x, 14f, 0f), System.Numerics.Quaternion.Identity, fly
                        ? new GdDict<string, object?> { ["size"] = size, ["mass"] = 2.0, ["vel"] = new List<object?> { 6.0, 2.0, 1.0 } }
                        : new GdDict<string, object?> { ["size"] = size, ["mass"] = 2.0, ["frozen"] = true });
                    PropBody flies = Box(0f, true), lies = Box(-6f, false);
                    Transform a = new GameObject("spot").transform, c = new GameObject("spot").transform;
                    a.SetParent(flies.transform, false);
                    c.SetParent(lies.transform, false);
                    gs.PreTick += () => inTick = Math.Max(inTick, Vector3.Distance(a.position, flies.transform.position));
                    var at = new List<Vector3>();
                    var path = new List<System.Numerics.Vector3>();
                    for (int f = 0; f < 110; f++)
                    {
                        for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                        {
                            gs.Tick();
                            path.Add(flies.Position);
                        }
                        acc = Math.Max(acc, 0.0);
                        flies.GetComponent<WalkDraw>()?.Draw();
                        lies.GetComponent<WalkDraw>()?.Draw();
                        if (f > 6)
                            at.Add(a.position);
                        rest = Math.Max(rest, Vector3.Distance(c.position, lies.transform.position));
                    }
                    for (int i = 1; i < at.Count - 1; i++)
                        off = Math.Max(off, (at[i] - (at[i - 1] + at[i + 1]) * 0.5f).magnitude);
                    return (off, path, rest, inTick);
                }
                finally
                {
                    WalkDraw.On = true;
                }
            }
            var was = Run(false);
            yield return null;
            var now = Run(true);
            Debug.Log(GdFormat.F("PCLAB loose_sharp: a picture is off by %.1f mm drawn at the ticks, %.1f mm between them", was.Off * 1000.0, now.Off * 1000.0));
            Assert.Greater(was.Off, 0.02, "(the fault)");
            Assert.Less(now.Off, was.Off * 0.1);
            CollectionAssert.AreEqual(was.Path, now.Path, "the body goes the very same way");
            Assert.AreEqual(0.0, now.Still, "what lies still isn't touched");
            Assert.Less(now.InTick, 1e-5, "a tick finds it where the body is");
        }

        /// <summary>Somebody drives a cart in the yard, 120 pictures a second: cart and driver move on evenly in every one, the driver stays in the seat, and what the
        /// camera follows moves as they do.</summary>
        [UnityTest]
        public IEnumerator SomebodyDrivingIsSharpToo([Values("cart", "mower", "kart")] string kind)
        {
            (double Cart, double Driver, double Seat, double Camera) Run(bool on)
            {
                WalkDraw.On = on;
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    var gs = srv.Session;
                    gs.ServerLoadMode("lobby");
                    double acc = 0.0;
                    gs.TickClock = () => acc * 60.0;
                    for (int i = 0; i < 20; i++)
                        gs.Tick();
                    var b = (PlayerBody)gs.PlayersByPeer[1];
                    var v = (VehicleBody)gs.SpawnAt("vehicle", b.Position + new System.Numerics.Vector3(0f, 0.6f, 0f), System.Numerics.Quaternion.Identity, new GdDict<string, object?> { ["kind"] = kind });
                    Assert.IsTrue(v.Enter(b), "in it");
                    gs.LocalBot = (me, t) => InputFrame.Of(new System.Numerics.Vector2(0f, -1f), Buttons.None);
                    Transform Spot(Component of)
                    {
                        var t = new GameObject("spot").transform;
                        t.SetParent(of.transform, false);
                        return t;
                    }
                    Transform cart = Spot(v), driver = Spot(b);
                    List<Vector3> at = new List<Vector3>(), his = new List<Vector3>(), cam = new List<Vector3>(), sits = new List<Vector3>();
                    for (int f = 0; f < 150; f++)
                    {
                        for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                            gs.Tick();
                        acc = Math.Max(acc, 0.0);
                        b.GetComponent<WalkDraw>()?.Draw();
                        v.GetComponent<WalkDraw>()?.Draw();
                        if (f < 60)
                            continue;
                        at.Add(cart.position);
                        his.Add(driver.position);
                        sits.Add(cart.InverseTransformPoint(driver.position));   // (seen from the vehicle, which tips and turns)
                        cam.Add(b.DrawnPosition.ToUnity());
                    }
                    Assert.AreSame(v, b.SeatedIn, "still in it");
                    Assert.Greater(Vector3.Distance(at[0], at[at.Count - 1]), 0.8f, "they drove");
                    double Most(List<double> w)   // (nine pictures in ten: they may bump into something)
                    {
                        w.Sort();
                        return w[w.Count * 9 / 10];
                    }
                    double Off(List<Vector3> p)
                    {
                        var w = new List<double>();
                        for (int i = 1; i < p.Count - 1; i++)
                            w.Add((p[i] - (p[i - 1] + p[i + 1]) * 0.5f).magnitude);
                        return Most(w);
                    }
                    var seat = new List<double>();
                    for (int i = 1; i < at.Count; i++)
                        seat.Add((sits[i] - sits[i - 1]).magnitude);
                    return (Off(at), Off(his), Most(seat), Off(cam));
                }
                finally
                {
                    WalkDraw.On = true;
                }
            }
            var was = Run(false);
            yield return null;
            var now = Run(true);
            Debug.Log(GdFormat.F("PCLAB drive_sharp " + kind + ": a picture is off by %.1f mm drawn at the ticks; between them the vehicle %.1f, its driver %.1f, the camera's point %.1f, the driver stirs %.1f mm in the seat (%.1f before)", was.Cart * 1000.0,
                now.Cart * 1000.0, now.Driver * 1000.0, now.Camera * 1000.0, now.Seat * 1000.0, was.Seat * 1000.0));
            Assert.Greater(was.Cart, 0.005, "(the fault)");
            Assert.Less(now.Cart, was.Cart * 0.25);
            Assert.Less(now.Driver, was.Cart * 0.25);
            Assert.Less(now.Camera, was.Cart * 0.25);
            Assert.Less(now.Seat, 0.0001, "exactly in the seat");
        }

        /// <summary>A figure its mode poses at the ticks (Big Rick on the host): drawn on its way between them, and back in the last pose when a tick looks.</summary>
        [UnityTest]
        public IEnumerator AFigurePosedAtTheTicksIsSharpToo()
        {
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            yield return null;
            var root = new GameObject("figure").transform;
            var arm = new GameObject("arm").transform;
            arm.SetParent(root, false);
            var d = TickDraw.For(root, gs);
            double acc = 0.0, off = 0.0, found = 0.0;
            int n = 0;
            gs.TickClock = () => acc * 60.0;
            gs.PreTick += () =>
            {
                found = Math.Max(found, Vector3.Distance(root.localPosition, new Vector3(n * 0.05f, 0f, 0f)) + Quaternion.Angle(arm.localRotation, Quaternion.Euler(0f, 0f, n * 2f)));
                n++;
                root.localPosition = new Vector3(n * 0.05f, 0f, 0f);
                arm.localRotation = Quaternion.Euler(0f, 0f, n * 2f);
            };
            var at = new List<Vector3>();
            for (int f = 0; f < 60; f++)
            {
                for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                    gs.Tick();
                acc = Math.Max(acc, 0.0);
                d.Draw();
                if (f > 6)
                    at.Add(arm.TransformPoint(Vector3.right * 0.1f));
            }
            for (int i = 1; i < at.Count - 1; i++)
                off = Math.Max(off, (at[i] - (at[i - 1] + at[i + 1]) * 0.5f).magnitude);
            UnityEngine.Object.Destroy(root.gameObject);
            Assert.Less(off, 0.001, "even steps");
            Assert.Less(found, 0.05, "a tick finds its last pose");
        }

        /// <summary>The PC measured it (2026-12-23): on 11 of 12 tracks the hazards stood still in every other picture on the host's screen. The time
        /// they're drawn at goes on evenly at 120 pictures a second, the race's own clock isn't touched, and it stands still on the results.</summary>
        [UnityTest]
        public IEnumerator TheHazardsAreDrawnBetweenTicks()
        {
            KartRaceMode.LabOverride = "kart";
            KartRaceMode.TrackArg = "snow";
            KartRaceMode.CupState = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("kart");
                var m = (KartRaceMode)gs.Mode!;
                double acc = 0.0, last = -1.0, off = 0.0, behind = 0.0;
                gs.TickClock = () => acc * 60.0;
                int n = 0;
                for (int f = 0; f < 120 * 30 && n < 240; f++)
                {
                    for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                        gs.Tick();
                    acc = Math.Max(acc, 0.0);
                    if (m.Race!.State != "race" || m.Race.RaceT < 0.1)
                        continue;
                    Assert.AreEqual(m.Race.RaceT, m.HazClock, 1e-9, "the race's own clock is the rules'");
                    if (n++ > 0)
                        off = Math.Max(off, Math.Abs(m.HazSeen - last - 1.0 / 120.0));
                    last = m.HazSeen;
                    behind = Math.Max(behind, m.HazClock - m.HazSeen);
                }
                Assert.AreEqual(240, n, "the race was on");
                Assert.Less(off, 1e-4, "even steps");
                Assert.Less(behind, 1.0 / 60.0 + 1e-6, "a tick behind at most");
                gs.SetState("results");
                acc = 0.0;
                double a = m.HazSeen;
                acc = 0.5 / 60.0;
                Assert.AreEqual(a, m.HazSeen, 1e-12, "no to and fro while the race isn't ticked");
            }
            finally
            {
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.CupState = null;
            }
            yield return null;
        }

        /// <summary>The PC saw a kart at 26 m/s move 0.24 m in one tick and 0.43 in the next. Eight CPUs race: every tick a kart moves as far as its speed
        /// says, unless a wall, another kart or a rescue had a hand in it.</summary>
        [UnityTest]
        public IEnumerator NoKartHitches([Values("court", "park", "volcano", "snow", "factory", "harbour", "alley", "haunted", "jungle", "space", "neon", "beach")] string track)
        {
            KartRaceMode.LabOverride = "kart";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.ItemsOff = true;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                var was = new Dictionary<int, (Vector3 P, Vector3 V, bool Gnd)>();
                var said = new List<string>();
                long steps = 0;
                for (int i = 0; i < 60 * 75; i++)
                {
                    srv.Session.Tick();
                    foreach (var r in m.Racers)
                    {
                        var rb = r.Kart.GetComponent<Rigidbody>();
                        var (p, v) = (rb.position, rb.linearVelocity);
                        if (was.TryGetValue(r.Kart.Eid, out var w) && m.Race!.State == "race" && w.V.magnitude > 10f && v.magnitude > 10f)
                        {
                            bool alone = r.D.WallT <= 0.0 && r.R.HazT <= 0.0 && !m.Racers.Exists(o => o != r && Vector3.Distance(o.Kart.transform.position, p) < 3f);
                            float moved = (p - w.P).magnitude, due = v.magnitude / 60f;
                            if (alone && moved < 3f)
                            {
                                steps++;
                                if (moved < due * 0.8f)
                                    said.Add(p.ToString("0.0") + " moved " + moved.ToString("0.000") + " of " + due.ToString("0.000") + " m, up " + (r.Kart.Position.Y - m.T!.GroundH(new System.Numerics.Vector2(r.Kart.Position.X, r.Kart.Position.Z))).ToString("0.00") + (r.R.C.Gnd ? " on the ground" : " in the air") + (w.Gnd ? "" : ", just landed"));
                            }
                        }
                        was[r.Kart.Eid] = (p, v, r.R.C.Gnd);
                    }
                    if (i % 300 == 0)
                        yield return null;
                }
                Debug.Log("PCLAB kart_hitch " + track + ": " + said.Count + " short steps of " + steps + ": " + string.Join("; ", said.GetRange(0, Math.Min(8, said.Count))));
                Assert.IsEmpty(said);
            }
            finally
            {
                KartRaceMode.ItemsOff = false;
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }
    }
}
