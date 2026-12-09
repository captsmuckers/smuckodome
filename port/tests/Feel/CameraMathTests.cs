// scripts/camera_rig.gd static math -> port/core/Feel/CameraMath.cs, against golden/camera_math
// (tools/port_export/camera_math.gd runs the real functions cut out of camera_rig.gd).
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class CameraMathTests
    {
        static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        static Vector2 V2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());
        static Aabb Box(JsonElement e) => new Aabb(V3(e[0]), V3(e[1]));
        static float[] A3(Vector3 v) => new[] { v.X, v.Y, v.Z };

        static readonly Tol T = Tol.Exact;

        [Test]
        public void Consts() => Golden.Run("camera_math", "consts", item => new
        {
            pitch_min = CameraMath.PitchMin,
            pitch_max = CameraMath.PitchMax,
            up_shorten = CameraMath.UpShorten,
            up_raise = CameraMath.UpRaise,
            dist_min = CameraMath.DistMin,
            dist_max = CameraMath.DistMax,
            room_margin = CameraMath.RoomMargin,
            yaw = CameraMath.DefaultYaw,
            pitch = CameraMath.DefaultPitch,
        }, Tol.Exact);

        [Test]
        public void RoomClamp() => Golden.Run("camera_math", "room_clamp", item => new
        {
            p = A3(CameraMath.RoomClamp(V3(item.In.Get("p")), Box(item.In.Get("box")), item.In.Double("m"))),
        }, T);

        [Test]
        public void RoomExit() => Golden.Run("camera_math", "room_exit", item => new
        {
            t = CameraMath.RoomExit(V3(item.In.Get("o")), V3(item.In.Get("d")), Box(item.In.Get("box")), item.In.Double("m")),
        }, T);

        [Test]
        public void View() => Golden.Run("camera_math", "view", item =>
        {
            var body = V3(item.In.Get("body"));
            double yaw = item.In.Double("yaw"), pitch = item.In.Double("pitch");
            var v = item.In.Bool("has_arm") ? CameraMath.View(body, yaw, pitch, item.In.Double("arm")) : CameraMath.View(body, yaw, pitch);
            return new { pos = A3(v.Pos), aim = A3(v.Aim) };
        }, T);

        [Test]
        public void ToWorld() => Golden.Run("camera_math", "to_world", item =>
        {
            var w = CameraMath.ToWorld(item.In.Double("yaw"), V2(item.In.Get("stick")));
            return new { w = new[] { w.X, w.Y } };
        }, T);

        [Test]
        public void Up() => Golden.Run("camera_math", "up", item => new { up = CameraMath.Up(item.In.Double("pitch")) }, T);
    }
}
