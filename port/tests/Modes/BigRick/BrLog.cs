// The engine-call log of the Big Rick rules in the golden form (tools/port_export/_big_rick_base.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Modes.BigRick;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public static class BrLog
    {
        public static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static object? Arg(object? a) => a is Vector3 v ? V(v) : a is IEnumerable<int> l ? l.ToList() : a;

        public static object Golden(RickCall c)
        {
            switch (c.Kind)
            {
                case RickCallKind.Points: return new object[] { "points", c.Pid, c.F };
                case RickCallKind.Start: return new object[] { "start", c.Text, c.Pid };
                case RickCallKind.Knock: return new object[] { "knock", c.Pid, c.F };
                case RickCallKind.Voice:
                {
                    var v = RickRules.Voice.Has(c.Text) ? RickRules.Voice[c.Text] : new RickRules.VoiceLine("", 1.0, "oof", 0.5);
                    return new object[] { "fx", "_c_sfx", new object[] { v.Sound, V(c.Pos!.Value), c.F, v.Stock, v.StockPitch } };
                }
                case RickCallKind.Sound: return new object[] { "fx", "_c_sound", new object[] { c.Text, V(c.Pos!.Value), c.F, c.F2 } };
                case RickCallKind.Decal:
                case RickCallKind.FxAll: return new object[] { "fx", c.Text, (c.Args ?? new object[0]).Select(Arg).ToList() };
                case RickCallKind.Spawn:
                {
                    float a = (float)c.F;
                    return new object?[] { "spawn", c.Pid, c.Text, V(c.Pos!.Value), c.Vel == null ? null : V(c.Vel.Value),
                        new double[] { System.MathF.Cos(a), 0, -System.MathF.Sin(a) } };
                }
                case RickCallKind.Despawn: return new object[] { "despawn", c.Pid };
                case RickCallKind.Say: return new object[] { "say", c.Text, c.F != 0.0 };
                case RickCallKind.Gfx: return new object[] { "gfx", c.Text, V(c.Pos!.Value), c.F };
                case RickCallKind.Respawn: return new object[] { "respawn", c.Pid, V(c.Pos!.Value) };
                case RickCallKind.EndRound: return new object[] { "end_round", (c.Args ?? new object[0]).ToList() };
                case RickCallKind.Force: return new object[] { "force", c.Pid, V(c.Pos!.Value) };
                case RickCallKind.Boost: return new object[] { "boost", c.Pid, c.F };
                case RickCallKind.Throw: return new object[] { "throw", c.Pid, c.F, V(c.Vel!.Value) };
                case RickCallKind.AimAt: return new object[] { "aim_at", c.Pid, c.Text };
            }
            return new object[] { "?", c.Kind.ToString() };
        }

        /// <summary>The log so far in the golden form; clears it.</summary>
        public static List<object> Drain(RickEvents ev)
        {
            var o = ev.Calls.Select(Golden).ToList();
            ev.Calls.Clear();
            return o;
        }
    }
}
