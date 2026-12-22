using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using PS = SmuckoDome.Core.Casino.PoolTableShape;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The pool table in LILITH'S lounge, to play (2026-12-22): 8-ball over Core <see cref="PoolGame"/> and <see cref="PoolSim"/>, alone or
    /// for two (<see cref="DuelTable"/>: places, stakes, leaving). The server has the table. A shot is five whole numbers from the
    /// shooter; the server runs it at once and sends the balls as they lay, the shot and what the table must hash to afterwards, and every
    /// client plays the same simulation at its own pace (the shooter from the moment the cue lands). When the balls are still the server
    /// sends the table as it is; a client that came out different takes it. Nothing in the room touches the balls: they're numbers.
    /// This file is the server half; the hands, the camera and the look are PoolTable.Client.cs / PoolTable.Look.cs.
    /// </summary>
    public sealed partial class PoolTable : DuelTable
    {
        public const string Tid = "pool";
        public override string Id => Tid;
        public override string PlayName() => "POOL";

        // ------------------------------------------------------------------ geometry

        /// <summary>The cloth's height over the floor.</summary>
        public const float Cloth = 0.7615f * (float)PS.K;
        /// <summary>The rail's top over the cloth, and its outer edge from the table's middle.</summary>
        public const float RailUp = 0.047f * (float)PS.K, OutX = 0.703f * (float)PS.K, OutY = 1.246f * (float)PS.K;

        /// <summary>A point of the simulation's plane (h over the cloth) in the world, Godot space. (The plane as seen from above, turned half
        /// round: the head end is at the north, away from the lounge's south wall.)</summary>
        public static Vec3 W(double x, double y, double h = 0) => L.At(CasinoRoom.PoolAt) + new Vec3((float)-x, Cloth + (float)h, (float)y);
        public static Vec3 Dir(double x, double y) => new Vec3((float)-x, 0, (float)y);
        public static (double X, double Y) Of(Vec3 w)
        {
            var d = w - L.At(CasinoRoom.PoolAt);
            return (-d.X, d.Z);
        }

        /// <summary>The slates hang on the long rails near the head end: place 0's on the west side, 1's on the east.</summary>
        const float SlateZ = -0.72f, Lean = 38f;
        protected override (Vec3 At, Vec3 Normal, Vec3 Right) Slate(int i)
        {
            float s = i == 0 ? -1f : 1f, a = Lean * MathF.PI / 180f;
            var n = new Vec3(s * MathF.Sin(a), MathF.Cos(a), 0);
            return (L.At(CasinoRoom.PoolAt) + new Vec3(s * (OutX + 0.062f), Cloth + 0.006f, SlateZ), n, new Vec3(0, 0, -s));
        }

        /// <summary>The stakes lie on the long rails, over their plates.</summary>
        protected override Vec3? ChipsAt(int i) => L.At(CasinoRoom.PoolAt) + new Vec3((i == 0 ? -1f : 1f) * (OutX - 0.058f), Cloth + RailUp, SlateZ);

        /// <summary>Half the way the players walk round the table on (a rounded box this far from its middle).</summary>
        const float WalkX = OutX + 0.4f, WalkZ = OutY + 0.38f;

        // ------------------------------------------------------------------ build (every peer)

        public override void Build()
        {
            BuildSlates();
            BuildLook();
        }

        /// <summary>The table and the air over it, each place its half (from close up the crosshair goes over the middle of it).</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            float s = PlaceI(place) == 0 ? -1f : 1f;
            yield return (L.At(CasinoRoom.PoolAt) + new Vec3(s * OutX * 0.5f, 0.62f, 0), new Vec3(OutX, 1.24f, OutY * 2f), 0f);
        }

        // ------------------------------------------------------------------ server

        public readonly PoolGame Gm = new PoolGame();
        System.Random _rnd = new System.Random();
        /// <summary>The shot under way: seconds until the balls are still (0: they are), its number, the balls and the numbers it began with.</summary>
        double _run;
        public int Shot;
        long[] _start = Array.Empty<long>(), _wire = Array.Empty<long>();
        long _hash;
        int _steps;
        double _since;
        /// <summary>What the shooter last showed of their aim: direction, pull (0..1), the tip's place, the ball in hand.</summary>
        readonly double[] _aim = { 0, 1, 0, 0, 0, 0, 0 };
        /// <summary>Server: the last shot's verdict (labs, her remarks).</summary>
        public PoolGame.Result? Last;
        public int ShotsTaken, ShotsRefused, Clocks;
        /// <summary>The cue's stroke before the tip meets the ball, and a beat after the balls stop.</summary>
        public const double Stroke = 0.10, Beat = 0.25;

        public bool Rolling => _run > 0;
        /// <summary>The place that shoots now (server).</summary>
        int Shooter => D.Stage == DuelStage.Practice ? D.Practiser : Gm.Turn;
        protected override int TurnOf => Math.Clamp(Shooter, 0, 1);

        /// <summary>Labs: the same rack every time.</summary>
        public void LabSeed(int seed) => _rnd = new System.Random(seed);

        protected override void Begin(bool alone)
        {
            Gm.Start(alone, D.First, _rnd.NextDouble);
            _run = 0;
            Shot++;
            Last = null;
            Point(0, 1);
            SendTable("rack");
        }

        void Point(double dx, double dy)
        {
            Array.Clear(_aim, 0, _aim.Length);
            _aim[0] = dx;
            _aim[1] = dy;
            _aim[5] = Gm.Sim.X[0];
            _aim[6] = Gm.Sim.Y[0];
        }

        protected override void Ended() => _run = 0;

        protected override void PlayTick(double dt)
        {
            _since += dt;
            if (_run > 0)
            {
                _run -= dt;
                if (_run <= 0)
                    Finish();
                return;
            }
            if (Napping)
                return;
            var r = Gm.TickClock(dt);
            if (r != null)
            {
                Clocks++;
                Last = r;
                Point(0, 1);
                Shot++;
                SendTable("clock");
            }
        }

        protected override void OnAsk(int pid, int place, string op, List<object?> a)
        {
            if (D.Stage != DuelStage.Practice && D.Stage != DuelStage.Play || place != Shooter || _run > 0)
                return;
            switch (op)
            {
                case "s_aim":
                    if (a.Count >= 7)
                    {
                        for (int i = 0; i < 7; i++)
                            _aim[i] = Math.Clamp(Finite(F(a[i])), -2, 2);
                        Stream(pid, "_c_aim", (long)Shot, _aim[0], _aim[1], _aim[2], _aim[3], _aim[4], _aim[5], _aim[6]);
                    }
                    break;
                case "s_shot":
                    if (a.Count >= 8 && I(a[0]) == Shot && Shoot(a))
                        ShotsTaken++;
                    else
                    {
                        ShotsRefused++;
                        ToPeerMsg(pid, "_c_table", TableArgs(""));   // (this is how it lies)
                    }
                    break;
            }
        }

        static double Finite(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;

        /// <summary>[shot no, cue ball x, y (grid steps; used when it's in hand), the shot's five numbers].</summary>
        bool Shoot(List<object?> a)
        {
            if (Gm.InHand)
            {
                double x = I(a[1]) * PoolSim.Grid, y = I(a[2]) * PoolSim.Grid;
                if (!Gm.Place(x, y))
                    return false;
            }
            _wire = new long[5];
            for (int i = 0; i < 5; i++)
                _wire[i] = I(a[3 + i]);
            var s = PoolShot.Unpack(_wire);
            _start = Gm.Sim.Pack();
            Gm.Sim.Strike(s);
            Gm.Sim.Run();
            _steps = Gm.Sim.Steps;
            _hash = Gm.Sim.Hash();
            _run = Stroke + _steps * PoolSim.Dt + Beat;
            _since = 0;
            Bcast("_c_shot", ShotArgs());
            return true;
        }

        object?[] ShotArgs() => new object?[] { (long)Shot, List(_start), List(_wire), _hash, _since };

        static List<object?> List(long[] a)
        {
            var o = new List<object?>(a.Length);
            foreach (long v in a)
                o.Add(v);
            return o;
        }

        /// <summary>The balls are still: the rules, then the table as it is to everyone; a decided game goes to the stakes.</summary>
        void Finish()
        {
            _run = 0;
            Last = Gm.Judge();
            Shot++;
            Point(_aim[0], _aim[1]);
            SendTable(Last.Foul != "" ? "foul" : "");
            Remark(Last);
            if (Gm.Winner < 0)
                return;
            if (!Gm.Alone && Last.Call == PoolCall.Win && Casino.Voice.Rnd() < 0.5)
                Her((int)D.P[1 - Gm.Winner].Pid, LoungeMoment.Loss, W(0, 0));   // (if she had nothing for the winner: the other one)
            if (D.Stage == DuelStage.Play)
                D.Won(Gm.Winner);
            else
                D.EndPractice();
        }

        /// <summary>Server: something for LILITH to notice.</summary>
        void Remark(PoolGame.Result r)
        {
            int seat = D.Stage == DuelStage.Practice ? D.Practiser : r.Shooter, pid = (int)D.P[seat].Pid;
            Her(pid, LoungeRemarks.OfPool(r, Gm.Alone, D.Riding > 0, Casino.Bar?.BuzzOf(pid) ?? 0, Casino.Voice.Rnd), W(0, 0));
        }

        object?[] TableArgs(string why) => new object?[] { (long)Shot, List(Gm.Sim.Pack()), List(Gm.PackRules()), why };
        void SendTable(string why) => Bcast("_c_table", TableArgs(why));

        protected override void SendGame(int pid)
        {
            if (_run > 0)
            {
                // (the table as it lay, then the shot: they come in on it where it is now)
                ToPeerMsg(pid, "_c_table", (long)Shot, List(_start), List(Gm.PackRules()), "");
                ToPeerMsg(pid, "_c_shot", ShotArgs());
            }
            else if (Shot > 0)
                ToPeerMsg(pid, "_c_table", TableArgs(""));
        }

        // ------------------------------------------------------------------ the players' bodies (server)

        protected override (Vec3 Foot, Vec3 Facing) StanceOf(int i)
        {
            var mid = L.At(CasinoRoom.PoolAt);
            if (D.Stage != DuelStage.Practice && D.Stage != DuelStage.Play)
            {
                var (at, n, _) = Slate(i);
                return (new Vec3(mid.X + MathF.Sign(n.X) * WalkX, L.C.Y, at.Z), new Vec3(-MathF.Sign(n.X), 0, 0));
            }
            if (i != Shooter)
            {
                // the other one watches from the long side away from the shooter, near the foot of the table (never in the way: nobody is)
                float side = i == 0 ? -1f : 1f;
                var foot = new Vec3(mid.X + side * (WalkX + 0.15f), L.C.Y, mid.Z + 0.75f);
                var sh = BodyAt(1 - i);
                if (Vec3.Distance(new Vec3(sh.X, foot.Y, sh.Z), foot) < 1.1f)
                    foot.Z = mid.Z - 0.55f;
                return (foot, Vec3.Normalize(new Vec3(mid.X - foot.X, 0, mid.Z - foot.Z)));
            }
            return Stance(_aim[5], _aim[6], _aim[0], _aim[1]);
        }

        /// <summary>How close to the table a shooter stands who has to lean over it from the side.</summary>
        const float LeanX = OutX + 0.24f, LeanZ = OutY + 0.24f;

        /// <summary>Where a shooter stands for a cue ball at (x, y) sent along (dx, dy): behind it on the line, outside the rail, a little left
        /// of the cue (it runs under the right shoulder); with the ball too far out for that, at the side of the table nearest the cue,
        /// leaning over.</summary>
        public static (Vec3 Foot, Vec3 Facing) Stance(double x, double y, double dx, double dy)
        {
            var mid = L.At(CasinoRoom.PoolAt);
            var d = Dir(dx, dy);
            d = d.Length() > 1e-3f ? Vec3.Normalize(d) : new Vec3(0, 0, 1);
            var c = W(x, y) - mid;
            // back along the line to the walk round the table
            float tx = d.X > 1e-4f ? (c.X + WalkX) / d.X : d.X < -1e-4f ? (c.X - WalkX) / d.X : 99f;
            float tz = d.Z > 1e-4f ? (c.Z + WalkZ) / d.Z : d.Z < -1e-4f ? (c.Z - WalkZ) / d.Z : 99f;
            float t = MathF.Min(tx, tz) - 0.14f;   // (up against the rail)
            if (t > 1.2f)
            {
                var q = c - d * 0.8f;
                var f = LeanX - MathF.Abs(q.X) < LeanZ - MathF.Abs(q.Z) ? new Vec3(q.X < 0 ? -LeanX : LeanX, 0, Math.Clamp(q.Z, -LeanZ, LeanZ))
                    : new Vec3(Math.Clamp(q.X, -LeanX, LeanX), 0, q.Z < 0 ? -LeanZ : LeanZ);
                var over = new Vec3(q.X - f.X, 0, q.Z - f.Z);
                var face = Vec3.Normalize(over / MathF.Max(0.1f, over.Length()) * 0.55f + d);
                return (new Vec3(mid.X + f.X, L.C.Y, mid.Z + f.Z), face);
            }
            var foot = c - d * t;
            var left = new Vec3(d.Z, 0, -d.X);
            foot += left * 0.14f;
            return (new Vec3(mid.X + foot.X, L.C.Y, mid.Z + foot.Z), d);
        }

        static bool Close(Vec3 p) => MathF.Abs(p.X) < WalkX - 0.05f && MathF.Abs(p.Z) < WalkZ - 0.05f;

        /// <summary>Round the table, never through it: along the walk, the shorter way.</summary>
        protected override Vec3 StepTo(Vec3 from, Vec3 to, float most)
        {
            var mid = L.At(CasinoRoom.PoolAt);
            Vec3 a = from - mid, b = to - mid;
            var ab = new Vec3(b.X - a.X, 0, b.Z - a.Z);
            float d = ab.Length();
            if (d <= most)
                return to;
            if ((Close(a) || Close(b)) && d > 0.45f)
            {
                // (up to the rail, or back from it, square on: round the table on the walk)
                var via = Close(a) ? OnRound(Round(a)) : OnRound(Round(b));
                var av = new Vec3(via.X - a.X, 0, via.Z - a.Z);
                if (Close(a) || av.Length() > 0.3f)
                    return Close(a) ? from + av / MathF.Max(av.Length(), 1e-4f) * most : StepTo(from, new Vec3(mid.X + via.X, to.Y, mid.Z + via.Z), most);
            }
            else if (d <= 0.45f)
                return from + ab / d * most;
            if (!Crosses(a, b))
                return from + ab / d * most;
            // onto the walk, then along it
            float pa = Round(a), pb = Round(b), len = 4 * (WalkX + WalkZ);
            float way = pb - pa;
            way -= MathF.Round(way / len) * len;
            var next = OnRound(pa + MathF.Sign(way) * MathF.Min(MathF.Abs(way), 0.25f));
            var s = new Vec3(next.X - a.X, 0, next.Z - a.Z);
            float sl = s.Length();
            return sl < 1e-4f ? to : from + s / sl * MathF.Min(most, sl);
        }

        /// <summary>Does the straight way from a to b (from the table's middle) cut the table, with a body's width round it?</summary>
        static bool Crosses(Vec3 a, Vec3 b)
        {
            const float hx = WalkX - 0.08f, hz = WalkZ - 0.08f;
            float t0 = 0, t1 = 1;
            foreach (var (p, q, h) in new[] { (a.X, b.X - a.X, hx), (a.Z, b.Z - a.Z, hz) })
            {
                if (MathF.Abs(q) < 1e-6f)
                {
                    if (MathF.Abs(p) >= h)
                        return false;
                    continue;
                }
                float u = (-h - p) / q, v = (h - p) / q;
                t0 = MathF.Max(t0, MathF.Min(u, v));
                t1 = MathF.Min(t1, MathF.Max(u, v));
            }
            return t0 < t1;
        }

        /// <summary>How far round the walk a point is (from the north-west corner, clockwise from above), and the point that far round.</summary>
        static float Round(Vec3 p)
        {
            float kx = MathF.Abs(p.X) / WalkX, kz = MathF.Abs(p.Z) / WalkZ, k = MathF.Max(1e-3f, MathF.Max(kx, kz));
            float x = Math.Clamp(p.X / k, -WalkX, WalkX), z = Math.Clamp(p.Z / k, -WalkZ, WalkZ);
            if (kz >= kx)
                return p.Z < 0 ? x + WalkX : 2 * WalkX + 2 * WalkZ + (WalkX - x);
            return p.X > 0 ? 2 * WalkX + (z + WalkZ) : 4 * WalkX + 2 * WalkZ + (WalkZ - z);
        }

        static Vec3 OnRound(float s)
        {
            float w = 2 * WalkX, h = 2 * WalkZ, len = 2 * (w + h);
            s = ((s % len) + len) % len;
            if (s < w) return new Vec3(s - WalkX, 0, -WalkZ);
            if (s < w + h) return new Vec3(WalkX, 0, s - w - WalkZ);
            if (s < 2 * w + h) return new Vec3(WalkX - (s - w - h), 0, WalkZ);
            return new Vec3(-WalkX, 0, WalkZ - (s - 2 * w - h));
        }
    }
}
