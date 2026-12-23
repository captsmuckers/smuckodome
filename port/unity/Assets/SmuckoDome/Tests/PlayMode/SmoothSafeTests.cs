using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Core.Bots;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// What's drawn between two ticks (WalkDraw, TickDraw, a race's KartLook, the host's view once a picture: ModeBase.HostFrames) never reaches the game. The clock is the test's: ticks first
    /// in a frame, as in the real one, then everything that draws, at a rate of the test's choice.
    /// </summary>
    public class SmoothSafeTests
    {
        /// <summary>How long each picture takes: even rates, and one like a machine that's busy (from 220 a second down to 17).</summary>
        static double FrameTime(string rate, int f)
        {
            var uneven = new[] { 144.0, 41, 90, 220, 29, 75, 120, 61, 17, 180 };
            return 1.0 / (rate == "uneven" ? uneven[f % uneven.Length] : double.Parse(rate));
        }

        static List<T> All<T>(GameSession gs) where T : Component => gs.Entities.Values().OfType<EntityBase>().Where(e => e.Valid).SelectMany(e => e.GetComponentsInChildren<T>(true)).ToList();

        /// <summary>One picture, in the order Unity runs it: Update (KartLookBack -5000, WalkDraw and TickDraw -4900, the mode's frame), LateUpdate (KartLook).</summary>
        static void Picture(GameSession gs, double dt)
        {
            var looks = All<KartLook>(gs);
            foreach (var l in looks)
            {
                l.Undo();
                l.Seat();
            }
            foreach (var w in All<WalkDraw>(gs))
                w.Draw();
            if (gs.Mode != null)
                foreach (var t in gs.Mode.GetComponentsInChildren<TickDraw>(true))
                    t.Draw();
            gs.Frame(dt);
            foreach (var l in looks)
                l.Draw((float)dt);
        }

        static ulong Mix(ulong h, long v)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (byte)(v >> (i * 8));
                    h *= 1099511628211UL;
                }
                return h;
            }
        }

        /// <summary>The game, tick by tick: every body's place, turn, speed and flags, and every message that left.</summary>
        static List<(ulong Bodies, ulong Sent, int N)> Play(string mode, string rate, int ticks)
        {
            bool off = rate == "off";
            WalkDraw.On = !off;
            KartRaceMode.LabOverride = mode == "kart" ? "kart" : "";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            KartRaceMode.TrackArg = mode == "kart" ? "court" : "";
            string? seed = Environment.GetEnvironmentVariable("LEVEL_SEED");
            Environment.SetEnvironmentVariable("LEVEL_SEED", "4242");
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                srv.Roster.SetBotsModeBy(1, "on");
                ulong sent = 14695981039346656037UL;
                srv.Net.Outgoing = (id, body) =>
                {
                    unchecked
                    {
                        sent = Mix(sent, id);
                        for (int i = 0; i < body.Count; i++)
                        {
                            sent ^= body.Array![body.Offset + i];
                            sent *= 1099511628211UL;
                        }
                    }
                };
                gs.LocalBot = (pid, t) => gs.Mode?.BotInput(pid, t) ?? BotRules.Wander(pid, t);
                double acc = 0.0;
                if (!off)
                    gs.TickClock = () => acc * 60.0;
                gs.ServerLoadMode(mode);
                var o = new List<(ulong, ulong, int)>();
                for (int f = 0; o.Count < ticks; f++)
                {
                    double dt = off ? 1.0 / 60.0 : FrameTime(rate, f);
                    for (acc += dt; acc >= 1.0 / 60.0 - 1e-9 && o.Count < ticks; acc -= 1.0 / 60.0)
                    {
                        gs.Tick();
                        ulong h = 14695981039346656037UL;
                        int n = 0;
                        foreach (var e in gs.Entities.Values())
                            if (e is EntityBase b && b.Valid)
                            {
                                n++;
                                var (p, q, v) = (b.Position, b.Rotation, b.Velocity);
                                foreach (float x in new[] { p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W, v.X, v.Y, v.Z })
                                    h = Mix(h, BitConverter.SingleToInt32Bits(x));
                                h = Mix(h, b.NetFlags);
                            }
                        o.Add((h, sent, n));
                    }
                    acc = Math.Max(acc, 0.0);
                    if (off)
                        continue;
                    if (mode == "kart" && gs.Mode is KartRaceMode m)
                        foreach (var r in m.Racers)
                            if (r.Kart.Valid && r.Kart.GetComponent<KartLook>() == null)
                                KartLook.On(r.Kart, m);
                    Picture(gs, dt);
                }
                return o;
            }
            finally
            {
                WalkDraw.On = true;
                KartRaceMode.LabOverride = KartRaceMode.TrackArg = "";
                Environment.SetEnvironmentVariable("LEVEL_SEED", seed);
            }
        }

        /// <summary>The same game, with everything drawn at the ticks and with everything drawn between them, at five rates: after every tick every body is at the same place, as
        /// fast, and the same bytes have left. (Not Sentai and Paintball: two plain games of theirs in one program aren't one game. In the built game, a
        /// program each and the dice fixed, they were compared by hand, 2026-12-23.)</summary>
        [UnityTest]
        public IEnumerator TheSameGameWhateverThePictures([Values("lobby", "kart", "big_rick", "critter_court", "siege")] string mode)
        {
            const int Ticks = 900;
            Play(mode, "off", Ticks);   // (the first of a program makes what later ones find made)
            yield return null;
            var was = Play(mode, "off", Ticks);
            yield return null;
            var again = Play(mode, "off", Ticks);
            yield return null;
            Assert.Greater(was[Ticks - 1].N, 0);
            bool Same(List<(ulong Bodies, ulong Sent, int N)> a, bool bytes, out int at)
            {
                at = -1;
                for (int i = 0; i < Ticks && at < 0; i++)
                    if (was[i].Bodies != a[i].Bodies || bytes && was[i].Sent != a[i].Sent)
                        at = i + 1;
                return at < 0;
            }
            Assert.IsTrue(Same(again, false, out int never), "(the test's own ground: two plain games are one game; not from tick " + never + ")");
            bool bytes = Same(again, true, out _);   // (a game that sends the time of day: there the bodies must do)
            var bad = new List<string>();
            foreach (string rate in new[] { "30", "60", "120", "144", "uneven" })
            {
                if (!Same(Play(mode, rate, Ticks), bytes, out int at))
                    bad.Add(rate + " pictures a second: another game from tick " + at);
                yield return null;
            }
            Debug.Log("PCLAB same_game " + mode + ": " + was[Ticks - 1].N + " bodies, bytes " + (bytes ? "compared" : "left out") + (bad.Count == 0 ? ", the same at all five rates" : "; " + string.Join("; ", bad)));
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        /// <summary>A vehicle somebody sits in is handed to another look (a race's KartLook) and they get out: they're drawn where they stand, not in the seat they left.</summary>
        [UnityTest]
        public IEnumerator WhoGotOutIsntDrawnInTheSeat()
        {
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 20; i++)
                gs.Tick();
            var b = (PlayerBody)gs.PlayersByPeer[1];
            var v = (VehicleBody)gs.SpawnAt("vehicle", b.Position + new System.Numerics.Vector3(0f, 0.6f, 0f), System.Numerics.Quaternion.Identity, new GdDict<string, object?> { ["kind"] = "kart" });
            Assert.IsTrue(v.Enter(b), "in it");
            for (int i = 0; i < 10; i++)
                gs.Tick();
            Assert.AreSame(v, b.DrawnOn, "drawn in the seat");
            WalkDraw.Leave(v);
            v.Remove(b, false);
            for (int i = 0; i < 30; i++)
                gs.Tick();
            Assert.Less(Vector3.Distance(b.DrawnPose.position, b.transform.position), 0.3f, "drawn where they stand");
            Assert.IsNull(b.DrawnOn);
            yield return null;
        }

        /// <summary>Somebody turning with a paint gun in their hands: the gun turns with the body as it's drawn, not a tick at a time.</summary>
        [UnityTest]
        public IEnumerator APaintGunTurnsWithWhoHoldsIt()
        {
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            double acc = 0.0, now = 0.0, turned = 0.0;
            gs.TickClock = () => acc * 60.0;
            gs.LocalBot = (pid, t) => InputFrame.Of(new System.Numerics.Vector2((float)Math.Sin(now * 5.0), (float)Math.Cos(now * 5.0)), Buttons.None);
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 20; i++)
                gs.Tick();
            var b = (PlayerBody)gs.PlayersByPeer[1];
            b.Rig ??= CharacterRig.Build(b.transform, SmuckoDome.Core.Players.Looks.List[0].Id, 1.7f);   // (a run without a screen gives nobody a character)
            Assert.IsNotNull(b.Rig);
            var grip = b.gameObject.AddComponent<SmuckoDome.Modes.Paintball.PbGrip>();
            grip.enabled = false;   // (drawn by hand below)
            grip.Body = b;
            grip.Gun = new GameObject("pb_gun").transform;
            grip.Gun.SetParent(b.transform, false);
            grip.Active = true;
            float least = 999f, most = -999f, was = 0f;
            for (int f = 0; f < 240; f++)
            {
                now += 1.0 / 120.0;
                for (acc += 1.0 / 120.0; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                    gs.Tick();
                acc = Math.Max(acc, 0.0);
                Picture(gs, 1.0 / 120.0);
                grip.SendMessage("LateUpdate");
                float body = b.Rig!.Holder.eulerAngles.y, off = Mathf.DeltaAngle(body, grip.Gun.eulerAngles.y);
                if (f > 30)
                {
                    turned += Math.Abs(Mathf.DeltaAngle(was, body));
                    (least, most) = (Math.Min(least, off), Math.Max(most, off));
                }
                was = body;
            }
            Debug.Log(GdFormat.F("PCLAB paint_gun: turned %.0f degrees, the gun swung by %.2f degrees against the body", turned, (double)(most - least)));
            Assert.Greater(turned, 90.0, "(they turned)");
            Assert.Less(most - least, 0.3f, "degrees the gun swings against the body");
            yield return null;
        }

        /// <summary>Big Rick's belly jiggles the same after a long halt of the picture as without one (a spring stepped in one go over a third of a second flies off).</summary>
        [Test]
        public void RicksBellySettlesAfterALongFrame()
        {
            double Most(double frame)
            {
                var r = SmuckoDome.Modes.BigRick.RickRig.Create(new GameObject("yard").transform, false, System.Numerics.Vector3.Zero);
                r.KickJiggle(0.5);
                double most = 0.0;
                for (double t = 0.0; t < 3.0; t += frame)
                {
                    r.Step(frame);
                    most = Math.Max(most, Math.Abs(r.Jig));
                }
                UnityEngine.Object.DestroyImmediate(r.transform.parent.gameObject);
                return most;
            }
            double even = Most(1.0 / 60.0), halting = Most(0.35);
            Debug.Log(GdFormat.F("PCLAB rick_belly: at most %.2f at 60 pictures a second, %.2f in frames of 0.35 s", even, halting));
            Assert.LessOrEqual(halting, even * 1.05);
        }

        /// <summary>Before each tick everything that was moved for the picture is back: somebody walking, somebody driving, their cart, a flying crate; a race's karts and their drivers.</summary>
        [UnityTest]
        public IEnumerator ATickFindsEverythingInItsPlace([Values("lobby", "kart")] string mode)
        {
            KartRaceMode.LabOverride = mode == "kart" ? "kart" : "";
            KartRaceMode.TrackArg = mode == "kart" ? "court" : "";
            KartRaceMode.CupState = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                double acc = 0.0, worst = 0.0, drawn = 0.0;
                gs.TickClock = () => acc * 60.0;
                gs.LocalBot = (pid, t) => InputFrame.Of(new System.Numerics.Vector2(0f, -1f), mode == "kart" ? Buttons.Grab : Buttons.None);
                gs.ServerLoadMode(mode);
                for (int i = 0; i < 20; i++)
                    gs.Tick();
                var spots = new List<(Transform T, Vector3 At, string Of)>();
                void Spot(Transform on, string of)
                {
                    var t = new GameObject("spot").transform;
                    t.SetParent(on, false);
                    t.localPosition = new Vector3(0.1f, 0.2f, 0.3f);
                    spots.Add((t, t.localPosition, of));
                }
                if (mode == "lobby")
                {
                    var me = (PlayerBody)gs.PlayersByPeer[1];
                    Spot(me.transform, "somebody walking");
                    var crate = (EntityBase)gs.SpawnAt("prop", me.Position + new System.Numerics.Vector3(0f, 6f, 0f), System.Numerics.Quaternion.Identity,
                        new GdDict<string, object?> { ["size"] = new List<object?> { 0.4, 0.4, 0.4 }, ["vel"] = new List<object?> { 5.0, 3.0, 0.0 } });
                    Spot(crate.transform, "a flying crate");
                }
                else
                {
                    var m = (KartRaceMode)gs.Mode!;
                    foreach (var r in m.Racers.Take(3))
                    {
                        KartLook.On(r.Kart, m);
                        Spot(r.Kart.transform, "a kart");
                    }
                }
                string what = "";
                gs.PreTick += () =>
                {
                    foreach (var (t, at, of) in spots)
                    {
                        double d = Vector3.Distance(t.localPosition, at) + Quaternion.Angle(t.localRotation, Quaternion.identity) * 0.01;
                        if (d > worst)
                            (worst, what) = (d, of);
                    }
                };
                for (int f = 0; f < 900; f++)
                {
                    double dt = FrameTime("uneven", f);
                    for (acc += dt; acc >= 1.0 / 60.0 - 1e-9; acc -= 1.0 / 60.0)
                        gs.Tick();
                    acc = Math.Max(acc, 0.0);
                    Picture(gs, dt);
                    foreach (var (t, at, _) in spots)
                        drawn = Math.Max(drawn, Vector3.Distance(t.localPosition, at));
                }
                Debug.Log(GdFormat.F("PCLAB in_place " + mode + ": drawn up to %.0f mm away, found %.3f mm away by a tick (" + what + ")", drawn * 1000.0, worst * 1000.0));
                Assert.Greater(drawn, 0.02, "(something was drawn away from its place)");
                Assert.Less(worst, 1e-4, what);
            }
            finally
            {
                KartRaceMode.LabOverride = KartRaceMode.TrackArg = "";
            }
            yield return null;
        }
    }
}
