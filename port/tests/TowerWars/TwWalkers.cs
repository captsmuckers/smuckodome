// A stand-in for the engine side of Tower Wars bots (ITwBotBody / ITltwBotBody): bodies that walk where they are
// steered at a flat speed, through everything (no physics). Tests only.
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal sealed class TwWalkers : ITltwBotBody
    {
        public double Speed = 6.0;   // m/s at a full stick
        public readonly GdDict<long, Vector3> Pos = new GdDict<long, Vector3>();
        public readonly Dictionary<long, Vector2> Move = new Dictionary<long, Vector2>();
        public readonly Dictionary<long, Vector3> Vel = new Dictionary<long, Vector3>();
        public int Steers;
        public int Presses;

        public bool Instant => false;

        public Vector3? PosOf(long pid) => Pos.Has(pid) ? Pos[pid] : (Vector3?)null;

        public void Steer(long pid, Vector2 move)
        {
            Steers++;
            Move[pid] = move;
        }

        public Vector3 VelocityOf(long pid) => Vel.TryGetValue(pid, out var v) ? v : Vector3.Zero;

        public double KnockedOf(long pid) => 0.0;

        public Vector3 FacingOf(long pid) => GdVec.Forward;

        public void Press(long pid, Vector2 move, Vector3 aim, int buttons)
        {
            Presses++;
            Move[pid] = move;
        }

        /// <summary>One physics step: every body walks its last input.</summary>
        public void Step(double dt)
        {
            foreach (long pid in Pos.Keys())
            {
                Vector2 m = Move.TryGetValue(pid, out var mv) ? mv : Vector2.Zero;
                var v = new Vector3((float)(m.X * Speed), 0f, (float)(m.Y * Speed));
                Vel[pid] = v;
                Pos[pid] = Pos[pid] + v * (float)dt;
            }
        }
    }
}
