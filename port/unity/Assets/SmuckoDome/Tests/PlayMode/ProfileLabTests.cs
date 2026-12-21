using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// A lab script run inside the server's tick, before the bodies step (profile_lab.gd:39-50: its _physics_process
    /// copies the held input into game.inputs, then the lab code resumes from "await ticked"). Each MoveNext of
    /// <see cref="Script"/> is one tick; `yield return null` = await ticked.
    /// </summary>
    public sealed class LabRunner
    {
        public readonly SessionPeer Srv;
        public readonly Dictionary<int, InputFrame> Inp = new Dictionary<int, InputFrame>();
        public IEnumerator? Script;
        public bool Done;
        public Exception? Error;
        public const double Dt = 1.0 / 60.0;

        public LabRunner(SessionPeer srv)
        {
            Srv = srv;
            srv.Session.PreTick += Tick;
        }

        void Tick()
        {
            foreach (var kv in Inp)
                Srv.Session.Inputs[kv.Key] = kv.Value;
            if (Script == null || Done)
                return;
            try
            {
                if (!Script.MoveNext())
                    Done = true;
            }
            catch (Exception e)
            {
                Error = e;
                Done = true;
            }
        }

        /// <summary>Run a script and wait for it in the test coroutine.</summary>
        public IEnumerator Run(IEnumerator script, float timeout)
        {
            Script = script;
            Done = false;
            float t0 = Time.realtimeSinceStartup;
            while (!Done)
            {
                if (Time.realtimeSinceStartup - t0 > timeout)
                    Assert.Fail("lab script timed out");
                yield return null;
            }
            if (Error != null)
                throw new Exception("lab script failed", Error);
        }

        public static IEnumerator Wait(double secs)
        {
            for (double t = 0; t < secs; t += Dt)
                yield return null;
        }

        /// <summary>A human-style input (stick "r" = the move, aim "a"), as profile_lab.gd builds it.</summary>
        public static InputFrame Human(Vec2 st, Vec3 aim, bool sprint)
            => new InputFrame
            {
                Move = st,
                Raw = st,
                Held = sprint ? Buttons.Sprint : Buttons.None,
                Aim = aim,
                CamOrigin = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
            };

        /// <summary>profile_lab.gd:258-267 _make_plat: a static box (60 x 0.5 x 60 by default) with its top at `at`.</summary>
        public GameObject Platform(Vec3 at, float size = 60f)
        {
            var go = new GameObject("lab_plat");
            go.transform.SetParent(Srv.Session.ModeRoot!.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size, 0.5f, size);
            // (no material: the project default, GodotDefault.physicMaterial, friction 1.0 like a Godot StaticBody)
            go.transform.position = SmuckoDome.Game.Space.GdSpace.ToUnity(at + new Vec3(0, -0.25f, 0));
            return go;
        }

        public PlayerBody SpawnBody(int pid, Vec3 at)
        {
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Prof", ["color"] = PlayerBody.ColorData(new Rgba(0.9f, 0.6f, 0.2f)) };
            return (PlayerBody)Srv.Session.SpawnAt("player", at, System.Numerics.Quaternion.Identity, d);
        }
    }

    /// <summary>port/PHASE2.md 4.3 step 4: profile_lab `profile_lobby`, party row (profile_lab.gd:156-170, :285-353),
    /// and round_lab `knock_immune` (round_lab.gd:... _knock).</summary>
    public class ProfileLabTests
    {
        const int A = 960;
        const double TolV = 0.03;
        const double TolPartyT = 0.017;
        static readonly Dictionary<string, double> PartyBase = new Dictionary<string, double>
        {
            ["walk"] = 4.9, ["sprint"] = 7.36, ["t95"] = 0.217, ["t_stop"] = 0.15, ["t_rev"] = 0.2,
        };

        static double Hs(PlayerBody p) => new Vec2(p.Velocity.X, p.Velocity.Z).Length();
        static double Snapped(double x, double s) => GdMath.Round(x / s) * s;

        sealed class Trial
        {
            public double Steady, T95, TStop, FaceDeg;
        }

        /// <summary>profile_lab.gd:285-327 _trial.</summary>
        static IEnumerator TrialRun(LabRunner lab, PlayerBody p, Vec3 spot, Vec2 st, Vec3 aim, double on, double off, bool spr, Trial r, List<double>? trace = null)
        {
            p.LabPlace(spot + new Vec3(-st.X, 0f, -st.Y) * 12f + new Vec3(0, 0.9f, 0));
            lab.Inp[A] = LabRunner.Human(Vec2.Zero, aim, false);
            foreach (var _ in Iter(LabRunner.Wait(0.5))) yield return null;
            var hs = new List<double>();
            double t = 0.0;
            while (t < on)
            {
                lab.Inp[A] = LabRunner.Human(st, aim, spr);
                yield return null;
                t += LabRunner.Dt;
                hs.Add(Hs(p));
            }
            var f = p.Forward;
            f.Y = 0f;
            f = Vec3.Normalize(f);
            r.FaceDeg = Snapped(Math.Acos(GdMath.Clamp(Vec3.Dot(f, Vec3.Normalize(aim)), -1.0, 1.0)) * 180.0 / Math.PI, 0.1);
            double steady = 0.0;
            int n0 = hs.Count - 18;
            for (int i = n0; i < hs.Count; i++)
                steady += hs[i];
            steady /= 18.0;
            double t95 = -1.0;
            for (int i = 0; i < hs.Count; i++)
                if (hs[i] >= 0.95 * steady)
                {
                    t95 = (i + 1) * LabRunner.Dt;
                    break;
                }
            double tStop = -1.0;
            t = 0.0;
            while (t < off)
            {
                lab.Inp[A] = LabRunner.Human(Vec2.Zero, aim, false);
                yield return null;
                t += LabRunner.Dt;
                if (tStop < 0.0 && Hs(p) < 0.25)
                    tStop = t;
            }
            r.Steady = Snapped(steady, 0.01);
            r.T95 = Snapped(t95, 0.001);
            r.TStop = Snapped(tStop, 0.001);
            trace?.AddRange(hs);
        }

        /// <summary>profile_lab.gd:331-353 _reverse.</summary>
        static IEnumerator ReverseRun(LabRunner lab, PlayerBody p, Vec3 spot, bool spr, double[] outTRevTilt)
        {
            p.LabPlace(spot + new Vec3(-14, 0.9f, 0));
            var aim = new Vec3(0, 0, -1);
            lab.Inp[A] = LabRunner.Human(Vec2.Zero, aim, false);
            foreach (var _ in Iter(LabRunner.Wait(0.5))) yield return null;
            double t = 0.0, top = 0.0;
            while (t < 1.2)
            {
                lab.Inp[A] = LabRunner.Human(new Vec2(1, 0), aim, spr);
                yield return null;
                t += LabRunner.Dt;
                top = p.Velocity.X;
            }
            t = 0.0;
            double tRev = -1.0, tilt = 0.0;
            while (t < 1.2)
            {
                lab.Inp[A] = LabRunner.Human(new Vec2(-1, 0), aim, spr);
                yield return null;
                t += LabRunner.Dt;
                double up = Math.Acos(GdMath.Clamp(p.Up.Y, -1.0, 1.0)) * 180.0 / Math.PI;
                tilt = Math.Max(tilt, up + (p.Knocked > 0.0 ? 90.0 : 0.0));
                if (tRev < 0.0 && p.Velocity.X <= -0.9 * top)
                    tRev = t;
            }
            lab.Inp[A] = LabRunner.Human(Vec2.Zero, aim, false);
            outTRevTilt[0] = Snapped(tRev, 0.001);
            outTRevTilt[1] = Snapped(tilt, 0.1);
        }

        static IEnumerable<object?> Iter(IEnumerator e)
        {
            while (e.MoveNext())
                yield return e.Current;
        }

        [UnityTest]
        public IEnumerator ProfileLobbyPartyRow()
        {
            using var srv = SessionPeer.Server(LabPort.At(10));
            var lab = new LabRunner(srv);
            srv.Session.ServerLoadMode("netlab");
            var spot = new Vec3(0, 150, 0);
            lab.Platform(spot);
            var a = lab.SpawnBody(A, spot + new Vec3(0, 1.2f, 0));
            var walk = new Trial();
            var spr = new Trial();
            var side = new Trial();
            var back = new Trial();
            var rev = new double[2];
            var revSpr = new double[2];
            var trace = new List<double>();
            IEnumerator Script()
            {
                foreach (var _ in Iter(LabRunner.Wait(1.0))) yield return null;
                foreach (var _ in Iter(TrialRun(lab, a, spot, new Vec2(1, 0), new Vec3(1, 0, 0), 1.2, 0.8, false, walk, trace))) yield return null;
                foreach (var _ in Iter(TrialRun(lab, a, spot, new Vec2(1, 0), new Vec3(1, 0, 0), 1.5, 0.8, true, spr))) yield return null;
                foreach (var _ in Iter(ReverseRun(lab, a, spot, false, rev))) yield return null;
                foreach (var _ in Iter(ReverseRun(lab, a, spot, true, revSpr))) yield return null;
                foreach (var _ in Iter(TrialRun(lab, a, spot, new Vec2(0, 1), new Vec3(1, 0, 0), 1.0, 0.6, false, side))) yield return null;
                foreach (var _ in Iter(TrialRun(lab, a, spot, new Vec2(-1, 0), new Vec3(1, 0, 0), 1.0, 0.6, false, back))) yield return null;
            }
            yield return lab.Run(Script(), 60f);

            double strafeX = Snapped(side.Steady / Math.Max(walk.Steady, 0.01), 0.01);
            double backX = Snapped(back.Steady / Math.Max(walk.Steady, 0.01), 0.01);
            var got = new Dictionary<string, double>
            {
                ["walk"] = walk.Steady, ["sprint"] = spr.Steady, ["t95"] = walk.T95, ["t_stop"] = walk.TStop, ["t_rev"] = rev[0],
            };
            string report = "PCLAB profile_lobby party: walk=" + walk.Steady + " sprint=" + spr.Steady + " t95=" + walk.T95
                + " t_stop=" + walk.TStop + " t_rev=" + rev[0] + " rev_tilt=" + Math.Max(rev[1], revSpr[1])
                + " strafe_x=" + strafeX + " back_x=" + backX + " strafe_face_deg=" + side.FaceDeg
                + " | walk trace first 20: " + string.Join(",", trace.GetRange(0, Math.Min(20, trace.Count)).ConvertAll(v => v.ToString("F3")));
            Debug.Log(report);
            var fails = new List<string>();
            foreach (var k in new[] { "t95", "t_stop", "t_rev" })
                if (Math.Abs(got[k] - PartyBase[k]) > TolPartyT)
                    fails.Add("party_same_" + k + " got " + got[k] + " want " + PartyBase[k]);
            foreach (var k in new[] { "walk", "sprint" })
                if (Math.Abs(got[k] - PartyBase[k]) > TolV)
                    fails.Add("party_same_" + k + " got " + got[k] + " want " + PartyBase[k]);
            if (Math.Abs(strafeX - 1.0) > 0.03 || Math.Abs(backX - 1.0) > 0.03)
                fails.Add("party_same_strafe " + strafeX + "/" + backX);
            if (side.FaceDeg <= 70.0)
                fails.Add("party_faces_movement " + side.FaceDeg);
            Assert.IsEmpty(fails, report);
        }

        [UnityTest]
        public IEnumerator KnockImmune()
        {
            using var srv = SessionPeer.Server(LabPort.At(11));
            var lab = new LabRunner(srv);
            srv.Session.ServerLoadMode("netlab");
            var spot = new Vec3(0, 30, 0);
            lab.Platform(spot + new Vec3(0, -0.95f, 0), 8f);   // (round_lab: an 8 x 0.5 x 8 floor at spot - 1.2, i.e. its top 0.95 below)
            var a = lab.SpawnBody(1, spot);
            var b = lab.SpawnBody(900, spot + new Vec3(0, 0, -0.9f));
            var checks = new Dictionary<string, object>();
            var fails = new List<string>();
            void Check(string what, bool ok, object got)
            {
                checks[what] = got;
                if (!ok)
                    fails.Add(what + " (got " + got + ")");
            }
            void Place()
            {
                a.Teleport(spot);
                a.Velocity = Vec3.Zero;
                a.AngularVelocity = Vec3.Zero;
                b.Teleport(spot + new Vec3(0, 0, -0.9f));
                b.Velocity = Vec3.Zero;
                b.AngularVelocity = Vec3.Zero;
                a.Facing = new Vec3(0, 0, -1);
                a.AimFlat = a.Facing;
            }
            IEnumerator Script()
            {
                yield return null;
                Place();
                foreach (var _ in Iter(LabRunner.Wait(0.3))) yield return null;
                Place();
                yield return null;
                a.Slap();
                Check("first_slap_knocks", b.Knocked > 0.7, b.Knocked);
                foreach (var _ in Iter(LabRunner.Wait(0.4))) yield return null;
                a.SlapCooldown = 0.0;
                Place();
                yield return null;
                a.Slap();
                Check("no_extend_while_down", b.Knocked < 0.5, b.Knocked);
                for (double t = 0; b.Knocked > 0.0 && t < 3.0; t += LabRunner.Dt)
                    yield return null;
                yield return null;
                Check("immune_after", b.SlapImmune > 0.9, b.SlapImmune);
                a.SlapCooldown = 0.0;
                Place();
                yield return null;
                a.Slap();
                yield return null;
                Check("immune_no_knock", b.Knocked <= 0.0, b.Knocked);
                Check("immune_still_shoved", new Vec2(b.Velocity.X, b.Velocity.Z).Length() > 2.0, b.Velocity.Length());
            }
            yield return lab.Run(Script(), 20f);
            var sb = new List<string>();
            foreach (var kv in checks) sb.Add(kv.Key + "=" + kv.Value);
            Debug.Log("PCLAB knock_immune: " + string.Join(" ", sb));
            Assert.IsEmpty(fails);
        }
    }
}
