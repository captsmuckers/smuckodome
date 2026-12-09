// Shared by the phase-4 mode tests (port/tests/Modes/<Mode>/): vectors and bot inputs as the exporters write them.
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Modes
{
    /// <summary>Small helpers the phase-4 mode tests share.</summary>
    public static class ModeJson
    {
        public static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public static float[] V2(Vector2 v) => new[] { v.X, v.Y };
        public static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        public static Vector2 Vec2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());

        /// <summary>A bot's input as the exporters write it: m, r (zero when absent), a ((0,0,-1) when absent), b.</summary>
        public static object? Frame(InputFrame? f) => f == null ? null : (object)new
        {
            m = V2(f.Value.Move),
            r = V2(f.Value.Raw),
            a = V3(f.Value.Aim),
            b = (int)f.Value.Held,
        };
    }

}
