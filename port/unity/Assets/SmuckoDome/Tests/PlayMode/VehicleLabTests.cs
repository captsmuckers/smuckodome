using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A flat 200 m floor and nothing else (labs that need room: lab.gd's own mode is not ported).</summary>
    public sealed class FlatTestMode : ModeBase
    {
        public override void BuildStatic() => Build.Box(transform, new Vec3(200, 1, 200), new Vec3(0, -0.5f, 0), new Rgba(0.4f, 0.6f, 0.3f));
    }

    /// <summary>The build's modes plus "flat" (FlatTestMode).</summary>
    public sealed class FlatRegistry : IModeRegistry
    {
        readonly ModeRegistry _r = new ModeRegistry();
        public bool Has(string id) => id == "flat" || _r.Has(id);
        public ModeBase Create(string id, GameObject host) => id == "flat" ? host.AddComponent<FlatTestMode>() : _r.Create(id, host);
        public ModeMeta? MetaOf(string id) => id == "flat" ? null : _r.MetaOf(id);
        public IReadOnlyList<string> Ids => _r.Ids;
    }

    /// <summary>P4-S-VEH-02..04: the vehicle body and seating, ported from lab.gd's "drive" scenario (timeline :82-83, the
    /// cart :139-140, metrics :272-284): walk up to a cart, {use} gets in, drive up then right, boost on {jump}, coast,
    /// {use} gets out. Godot 4180e4f7 baseline (headless, --fixed-fps 60): seated, speed_drive 8.29, speed_boost 14.41,
    /// turn_ms_right 600, exited, upright after exit.</summary>
    public class VehicleLabTests
    {
        [UnityTest]
        public IEnumerator Drive()
        {
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new FlatRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("flat");
            var me = (PlayerBody)gs.PlayersByPeer[1]!;
            me.Teleport(new Vec3(0, 1.0f, 0));
            for (int i = 0; i < 30; i++) gs.Tick();
            var cart = (VehicleBody)gs.SpawnAt("vehicle", new Vec3(1.2f, 0.7f, 0), Quat.Identity, new GdDict<string, object?> { ["kind"] = "cart" });
            var up = new Vec2(0, -1);
            var right = new Vec2(1, 0);
            var z = Vec2.Zero;
            const int U = 8, J = 1;
            var timeline = new (double T, Vec2 M, int B, string Phase)[]
            {
                (0.5, z, 0, "idle"), (0.1, z, U, "enter"), (0.3, z, 0, "seated"), (2.0, up, 0, "drive_up"), (1.5, right, 0, "drive_right"),
                (0.1, right, J, "boost"), (1.0, right, 0, "boosting"), (1.5, z, 0, "coast"), (0.1, z, U, "exit"), (1.0, z, 0, "out"),
            };
            var m = new GdDict<string, object?>();
            foreach (var st in timeline)
            {
                for (double t = 0; t < st.T - 1e-9; t += 1.0 / 60.0)
                {
                    gs.Inputs[1] = new InputFrame { Move = st.M, Held = (Buttons)st.B, Aim = Vec3.Zero, CamOrigin = GdVec.Inf };
                    gs.Tick();
                    if (st.Phase == "seated")
                        m["seated"] = me.Vehicle == cart;
                    if (st.Phase.StartsWith("drive", StringComparison.Ordinal) || st.Phase == "boosting")
                    {
                        string key = "speed_" + (st.Phase == "boosting" ? "boost" : "drive");
                        double sp = new Vec2(cart.Velocity.X, cart.Velocity.Z).Length();
                        m[key] = Math.Max((double)m.Get(key, 0.0)!, Math.Round(sp, 2));
                        if (st.Phase == "drive_right" && !m.Has("turn_ms_right"))
                        {
                            var f = Vec3.Transform(-Vec3.UnitZ, cart.Rotation);
                            f.Y = 0;
                            if (Vec3.Normalize(f).AngleTo(Vec3.UnitX) * 180.0 / Math.PI < 15.0)
                                m["turn_ms_right"] = (long)(t * 1000);
                        }
                    }
                    if (st.Phase == "out")
                    {
                        m["exited"] = me.Vehicle == null;
                        m["player_upright_after_exit"] = Vec3.Transform(Vec3.UnitY, me.Rotation).AngleTo(Vec3.UnitY) * 180.0 / Math.PI < 30.0;
                    }
                }
                if (st.Phase == "seated")
                    yield return null;
            }
            Debug.Log("PCLAB drive: " + GdJson.Stringify(m));
            Assert.AreEqual(true, m["seated"], "seated");
            Assert.AreEqual(true, m["exited"], "exited");
            Assert.AreEqual(true, m["player_upright_after_exit"], "upright after exit");
            Assert.That((double)m["speed_drive"]!, Is.InRange(8.29 * 0.9, 8.29 * 1.1), "speed_drive within 10 % of Godot");
            Assert.That((double)m["speed_boost"]!, Is.InRange(14.41 * 0.9, 14.41 * 1.1), "speed_boost within 10 % of Godot");
            Assert.IsTrue(m.Has("turn_ms_right"), "turned right");
        }
    }
}
