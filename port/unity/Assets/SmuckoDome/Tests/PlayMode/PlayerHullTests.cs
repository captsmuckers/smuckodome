using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.PropHunt;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The player's collider swap (PlayerBody.Hull.cs, S-FW for Prop Hunt, game.gd:949-1025): a player walks on the template
    /// yard as a capsule; becomes a chair's disguise hull (Core PhRules.DisguiseShape, centred -0.85 + h/2 like game.gd:957);
    /// still stands at the same height, walks, and stops at the fence (it collides, no tunnelling); the axis lock holds its
    /// yaw against a spin; RestoreHull gives the capsule back and it walks again. (LabPort +2.)
    /// </summary>
    public class PlayerHullTests
    {
        [UnityTest]
        public IEnumerator HullSwapWalksAndCollides()
        {
            using var srv = SessionPeer.Server(LabPort.At(2), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("template");
            const int pid = 950;
            var p = (PlayerBody)gs.SpawnAt("player", new Vec3(-5, 1.2f, 6), Quat.Identity,
                new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Hull" });
            var still = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            InputFrame Walk(float z) => new InputFrame { Move = new Vec2(0, z), Aim = new Vec3(0, 0, z), CamOrigin = GdVec.Inf };
            IEnumerator Run(double secs, InputFrame f)
            {
                for (int i = 0; i < secs * 60; i++)
                {
                    gs.Inputs[pid] = f;
                    gs.Tick();
                    if (i % 60 == 59)
                        yield return null;
                }
            }
            yield return Run(5.0, still);   // (the round's countdown)
            p.LabPlace(new Vec3(-5, 1.0f, 6));
            yield return Run(1.0, still);
            float capY = p.Position.Y;
            float z0 = p.Position.Z;
            yield return Run(1.5, Walk(-1));
            float capWalk = z0 - p.Position.Z;
            yield return Run(0.5, still);

            var size = PhRules.Kinds[SmuckoDome.Core.PropHunt.PropHuntProcgen.Chair].Size;
            p.SetHull(PhRules.DisguiseShape(size), new Vec3(0, (float)(-0.85 + size.Y * 0.5), 0));
            bool capOff = !p.GetComponent<CapsuleCollider>().enabled;
            var mc = p.GetComponent<MeshCollider>();
            bool hullOn = mc != null && mc.enabled && mc.convex;
            yield return Run(1.0, still);
            float hullY = p.Position.Y;
            float z1 = p.Position.Z;
            yield return Run(1.5, Walk(-1));
            float hullWalk = z1 - p.Position.Z;
            yield return Run(4.0, Walk(-1));   // into the fence at z -9
            float stopZ = p.Position.Z;

            p.SetAxisLock(true);
            var yaw0 = p.Rotation;
            p.AngularVelocity = new Vec3(0, 6, 0);
            p.ApplyCentralImpulse(new Vec3(30, 0, 0));
            yield return Run(1.0, still);
            float turned = (float)(2.0 * Math.Acos(Math.Min(1.0, Math.Abs(Quat.Dot(yaw0, p.Rotation)))) * 180.0 / Math.PI);
            p.SetAxisLock(false);

            p.RestoreHull();
            bool capBack = p.GetComponent<CapsuleCollider>().enabled && !mc!.enabled && p.HullPoints == null;
            yield return Run(1.0, still);
            float backY = p.Position.Y;
            float z2 = p.Position.Z;
            yield return Run(1.5, Walk(1));
            float backWalk = p.Position.Z - z2;

            Debug.Log(GdFormat.F("PCLAB player_hull: capsule y %.3f walk %.2f m; hull on %s (capsule off %s) y %.3f walk %.2f m, stopped at z %.3f; locked turn %.2f deg; restored %s y %.3f walk %.2f m",
                (double)capY, (double)capWalk, hullOn.ToString(), capOff.ToString(), (double)hullY, (double)hullWalk, (double)stopZ, (double)turned,
                capBack.ToString(), (double)backY, (double)backWalk));
            Assert.Greater(capWalk, 4.0f, "the capsule walks");
            Assert.IsTrue(hullOn && capOff, "the hull replaces the capsule");
            Assert.AreEqual(capY, hullY, 0.08f, "the hull stands at the capsule's height (feet on the ground)");
            Assert.Greater(hullWalk, 3.0f, "the hull walks");
            Assert.Greater(stopZ, -9.0f + 0.1f, "the hull stops at the fence (z -9) instead of passing through");
            Assert.Less(stopZ, -7.5f, "the hull got to the fence");
            Assert.Less(turned, 1.0f, "the axis lock holds the yaw");
            Assert.IsTrue(capBack, "RestoreHull gives the capsule back");
            Assert.AreEqual(capY, backY, 0.08f, "back at the capsule's height");
            Assert.Greater(backWalk, 4.0f, "the capsule walks again");
        }
    }
}
