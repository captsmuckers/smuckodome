using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>The pool table's shape (metres, seen from above: x across, y along; the middle of the cloth is 0,0; the head end, where
    /// you break from, is -y). Measured off the lounge's table model at the cushions' nose height, at the size it stands in the room.</summary>
    public static class PoolTableShape
    {
        /// <summary>The model's metres to the room's (2.55 m of table over the model's 2.491).</summary>
        public const double K = 1.0237;
        /// <summary>A ball's radius; how near its middle comes to a cushion's nose (the nose is above the ball's middle).</summary>
        public const double R = 0.0285 * K, Rc = 0.0269 * K;
        /// <summary>The cloth between the noses: half the width, half the length.</summary>
        public const double HalfW = 0.5607 * K, HalfL = 1.1207 * K;
        /// <summary>The head string (behind it: the kitchen) and the foot spot, where the rack's first ball stands.</summary>
        public const double Head = -HalfL * 0.5, Foot = HalfL * 0.5;

        public readonly struct Pocket
        {
            public readonly double X, Y, Drop;
            public Pocket(double x, double y, double d) { X = x * K; Y = y * K; Drop = d * K; }
        }

        /// <summary>The six pockets: a ball whose middle comes within Drop of one's middle falls in. (0, 1 the head corners; 2, 3 the
        /// sides; 4, 5 the foot corners.)</summary>
        public static readonly Pocket[] Pockets =
        {
            new Pocket(-0.577, -1.137, 0.057), new Pocket(0.577, -1.137, 0.057),
            new Pocket(-0.617, 0.0, 0.053), new Pocket(0.617, 0.0, 0.053),
            new Pocket(-0.577, 1.137, 0.057), new Pocket(0.577, 1.137, 0.057),
        };

        /// <summary>A straight piece of a cushion, its cloth side to the left going from A to B... either way: contact is by distance.</summary>
        public readonly struct Seg
        {
            public readonly double Ax, Ay, Bx, By;
            public Seg(double ax, double ay, double bx, double by) { Ax = ax * K; Ay = ay * K; Bx = bx * K; By = by * K; }
        }

        /// <summary>The noses and the pockets' jaws, one quarter of the table from the model (the other three are its mirror images).</summary>
        static readonly double[][] LongRail = { new[] { 0.6108, 0.0603 }, new[] { 0.5856, 0.0735 }, new[] { 0.5674, 0.0856 }, new[] { 0.5607, 0.0963 }, new[] { 0.5607, 1.0287 }, new[] { 0.5674, 1.0445 }, new[] { 0.5857, 1.065 }, new[] { 0.6121, 1.0871 } };
        static readonly double[][] EndRail = { new[] { 0.0, 1.1207 }, new[] { 0.4687, 1.1207 }, new[] { 0.484, 1.1273 }, new[] { 0.5051, 1.1456 }, new[] { 0.5272, 1.172 } };
        public static readonly Seg[] Cushions = Make();

        static Seg[] Make()
        {
            var o = new List<Seg>();
            foreach (int sx in new[] { -1, 1 })
                foreach (int sy in new[] { -1, 1 })
                    foreach (var line in new[] { LongRail, EndRail })
                        for (int i = 0; i + 1 < line.Length; i++)
                            o.Add(new Seg(line[i][0] * sx, line[i][1] * sy, line[i + 1][0] * sx, line[i + 1][1] * sy));
            return o.ToArray();
        }

        /// <summary>May a ball be put down here (its middle over the cloth, clear of the noses)?</summary>
        public static bool OnCloth(double x, double y) => Math.Abs(x) <= HalfW - Rc && Math.Abs(y) <= HalfL - Rc;
    }

    /// <summary>How the cue ball is struck: a direction (any length), the speed it leaves at (m/s), where the tip meets it, in ball
    /// radii from the middle (Side + = the right side as you look along the shot, Up + = above the middle: follow).</summary>
    public struct PoolShot
    {
        public double Dx, Dy, Speed, Side, Up;
        /// <summary>The hardest shot; the furthest from the middle the tip holds.</summary>
        public const double MaxSpeed = 8.0, MaxOff = 0.5;

        /// <summary>The shot as it travels: whole numbers, so both ends work from the same one. Nonsense becomes a legal shot.</summary>
        public long[] Pack() => new[] { Q(Dx, 1e6), Q(Dy, 1e6), Q(Speed, 1e4), Q(Side, 1e4), Q(Up, 1e4) };
        public static PoolShot Unpack(IReadOnlyList<long> a)
        {
            double dx = a[0] / 1e6, dy = a[1] / 1e6, l = Math.Sqrt(dx * dx + dy * dy);
            if (!(l > 1e-3)) { dx = 0; dy = 1; l = 1; }
            double s = a[3] / 1e4, u = a[4] / 1e4, o = Math.Sqrt(s * s + u * u);
            if (o > MaxOff) { s *= MaxOff / o; u *= MaxOff / o; }
            return new PoolShot { Dx = dx / l, Dy = dy / l, Speed = Math.Max(0.05, Math.Min(MaxSpeed, a[2] / 1e4)), Side = s, Up = u };
        }
        static long Q(double v, double k) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : (long)Math.Round(Math.Max(-1e6, Math.Min(1e6, v)) * k);
    }

    public enum PoolEv { Ball, Cushion, Pot }

    /// <summary>
    /// The pool balls (2026-12-22): a deterministic simulation in the plane, a millisecond a step, that the server and every client run
    /// from the same start and that comes out the same everywhere: only + - * / and square roots, no engine physics, no clock, no
    /// chance. Balls slide until they roll, keep the side they were given, throw each other a little; cushions are the table's own
    /// noses and jaws; a ball that reaches a pocket's mouth drops. Ball 0 is the cue ball, 1-7 the solids, 8, 9-15 the stripes.
    /// </summary>
    public sealed class PoolSim
    {
        public const int N = 16;
        public const double Dt = 0.001, G = 9.81;
        /// <summary>Cloth: sliding and rolling friction, how fast side dies (rad/s²). Ball on ball: bounce, friction. Cushion: bounce,
        /// friction, how much of the roll into it survives.</summary>
        public const double Slide = 0.2, Roll = 0.011, SideDies = 11.0, BallE = 0.95, BallMu = 0.06, CushE = 0.86, CushMu = 0.14, CushRoll = 0.12;
        /// <summary>A shot is over after this at the latest (steps).</summary>
        public const int MaxSteps = 40000;
        /// <summary>Positions rest on this grid (metres), so a state sent as whole numbers is the state.</summary>
        public const double Grid = 1e-7;
        const double R = PoolTableShape.R, Rc = PoolTableShape.Rc;

        public readonly double[] X = new double[N], Y = new double[N], Vx = new double[N], Vy = new double[N];
        /// <summary>Spin about x, y (rolling) and straight up (side), rad/s, z up.</summary>
        public readonly double[] Wx = new double[N], Wy = new double[N], Wz = new double[N];
        public readonly bool[] On = new bool[N];
        readonly bool[] _live = new bool[N];
        public int Steps;

        public struct Event
        {
            public int Step;
            public PoolEv Kind;
            /// <summary>Ball: the two balls. Cushion: the ball. Pot: the ball, the pocket.</summary>
            public int A, B;
            /// <summary>How hard (m/s into each other).</summary>
            public double V;
            /// <summary>Where the ball (Ball: the second one) was.</summary>
            public double X, Y;
        }
        public readonly List<Event> Events = new List<Event>();

        // ---- setting up

        public void Clear()
        {
            for (int i = 0; i < N; i++)
            {
                On[i] = false;
                X[i] = Y[i] = 0;
            }
            Stop();
        }

        void Stop()
        {
            for (int i = 0; i < N; i++)
            {
                Vx[i] = Vy[i] = Wx[i] = Wy[i] = Wz[i] = 0;
                _live[i] = false;
            }
        }

        public static double Snap(double v) => Math.Round(v / Grid) * Grid;

        public void Put(int i, double x, double y)
        {
            On[i] = true;
            X[i] = Snap(x);
            Y[i] = Snap(y);
            Vx[i] = Vy[i] = Wx[i] = Wy[i] = Wz[i] = 0;
        }

        /// <summary>The rack: the 8 in the middle, a solid and a stripe in the back corners, the rest by rnd (0..1 each call); hair's-breadth
        /// gaps, also by rnd, so no two breaks are the same. The cue ball on the head spot.</summary>
        public void Rack(Func<double> rnd)
        {
            Clear();
            Put(0, 0, PoolTableShape.Head);
            var rest = new List<int>();
            for (int i = 1; i < N; i++)
                if (i != 8)
                    rest.Add(i);
            for (int i = rest.Count - 1; i > 0; i--)
            {
                int k = Math.Min(i, (int)(rnd() * (i + 1)));
                (rest[i], rest[k]) = (rest[k], rest[i]);
            }
            int corner = rest[0];
            rest.RemoveAt(0);
            int oi = rest.FindIndex(b => b < 8 != corner < 8);
            int other = rest[oi];
            rest.RemoveAt(oi);
            const double gap = 0.00003;
            double pitch = 2 * R + gap * 2, rowY = pitch * 0.8660254037844386;
            int n = 0;
            for (int row = 0; row < 5; row++)
                for (int c = 0; c <= row; c++)
                {
                    int b = row == 2 && c == 1 ? 8 : row == 4 && c == 0 ? corner : row == 4 && c == 4 ? other : rest[n++];
                    Put(b, (c - row * 0.5) * pitch + (rnd() - 0.5) * gap, PoolTableShape.Foot + row * rowY + (rnd() - 0.5) * gap);
                }
        }

        /// <summary>Is there room for ball i here?</summary>
        public bool Free(int i, double x, double y)
        {
            if (!PoolTableShape.OnCloth(x, y))
                return false;
            for (int k = 0; k < N; k++)
                if (k != i && On[k] && Sq(X[k] - x) + Sq(Y[k] - y) < Sq(2 * R + 1e-6))
                    return false;
            return true;
        }

        /// <summary>The free place for ball i nearest to where it's wanted (the spot, a hand's place), looking down the table first.</summary>
        public (double X, double Y) Nearest(int i, double x, double y, double maxY = double.PositiveInfinity)
        {
            x = Math.Max(-PoolTableShape.HalfW + Rc, Math.Min(PoolTableShape.HalfW - Rc, x));
            y = Math.Max(-PoolTableShape.HalfL + Rc, Math.Min(Math.Min(maxY, PoolTableShape.HalfL - Rc), y));
            if (Free(i, x, y))
                return (x, y);
            for (int ring = 1; ring < 400; ring++)
            {
                double d = ring * 0.004;
                foreach (var (ux, uy) in Around)
                    if (y + uy * d <= maxY && Free(i, x + ux * d, y + uy * d))
                        return (x + ux * d, y + uy * d);
            }
            return (x, y);
        }
        static readonly (double, double)[] Around =
        {
            (0, 1), (0, -1), (0.5, 0.8660254), (-0.5, 0.8660254), (0.8660254, 0.5), (-0.8660254, 0.5), (1, 0), (-1, 0),
            (0.8660254, -0.5), (-0.8660254, -0.5), (0.5, -0.8660254), (-0.5, -0.8660254),
        };

        /// <summary>The state between shots as whole numbers: x, y per ball in <see cref="Grid"/>s; a ball off the table is long.MinValue.</summary>
        public long[] Pack()
        {
            var o = new long[N * 2];
            for (int i = 0; i < N; i++)
            {
                o[i * 2] = On[i] ? (long)Math.Round(X[i] / Grid) : long.MinValue;
                o[i * 2 + 1] = On[i] ? (long)Math.Round(Y[i] / Grid) : 0;
            }
            return o;
        }

        public void Unpack(IReadOnlyList<long> a)
        {
            Stop();
            for (int i = 0; i < N; i++)
            {
                On[i] = a[i * 2] != long.MinValue;
                X[i] = On[i] ? a[i * 2] * Grid : 0;
                Y[i] = On[i] ? a[i * 2 + 1] * Grid : 0;
            }
        }

        /// <summary>FNV-1a over the state's whole numbers: the same table, the same hash.</summary>
        public long Hash()
        {
            ulong h = 14695981039346656037UL;
            foreach (long v in Pack())
                for (int b = 0; b < 8; b++)
                    h = (h ^ (byte)(v >> (b * 8))) * 1099511628211UL;
            return (long)h;
        }

        // ---- a shot

        public void Strike(PoolShot s)
        {
            Events.Clear();
            Steps = 0;
            Vx[0] = s.Dx * s.Speed;
            Vy[0] = s.Dy * s.Speed;
            // the tip off the middle by (Side, Up) radii: spin = 5/2 v off / R; rolling forward is about (-dy, dx), side about up
            double k = 2.5 * s.Speed / R;
            Wx[0] = -s.Dy * k * s.Up;
            Wy[0] = s.Dx * k * s.Up;
            Wz[0] = k * s.Side;   // (struck on the right it turns anticlockwise from above)
            _live[0] = true;
        }

        public bool Moving
        {
            get
            {
                for (int i = 0; i < N; i++)
                    if (_live[i])
                        return true;
                return false;
            }
        }

        /// <summary>The whole shot at once.</summary>
        public void Run()
        {
            while (Step()) { }
        }

        /// <summary>One millisecond. false: everything lies still (and rests on the grid).</summary>
        public bool Step()
        {
            if (!Moving)
                return false;
            Steps++;
            if (Steps > MaxSteps)
                Stop();
            for (int i = 0; i < N; i++)
                if (_live[i])
                    Cloth(i);
            Move(Dt);
            for (int i = 0; i < N; i++)
                if (_live[i] && Vx[i] == 0 && Vy[i] == 0 && Wx[i] == 0 && Wy[i] == 0 && Wz[i] == 0)
                    _live[i] = false;
            if (Moving)
                return true;
            Settle();
            return false;
        }

        /// <summary>At rest: onto the grid, and nothing left overlapping by a rounding.</summary>
        void Settle()
        {
            for (int i = 0; i < N; i++)
                if (On[i])
                {
                    X[i] = Snap(X[i]);
                    Y[i] = Snap(Y[i]);
                }
        }

        /// <summary>The cloth's friction on one ball: it slides (the drag against the way its foot slips turns it toward rolling) or rolls.</summary>
        void Cloth(int i)
        {
            double ux = Vx[i] - R * Wy[i], uy = Vy[i] + R * Wx[i], u = Math.Sqrt(ux * ux + uy * uy);
            if (u > 1e-9)
            {
                double full = 3.5 * Slide * G * Dt;
                double k = u <= full ? 2.0 / 7.0 : Slide * G * Dt / u;   // (the slip gone within this step: exactly rolling)
                double ax = -ux * k, ay = -uy * k;
                Vx[i] += ax;
                Vy[i] += ay;
                Wx[i] += 2.5 * ay / R;
                Wy[i] -= 2.5 * ax / R;
                if (u <= full)
                {
                    Wx[i] = -Vy[i] / R;
                    Wy[i] = Vx[i] / R;
                }
            }
            else
            {
                double v = Math.Sqrt(Vx[i] * Vx[i] + Vy[i] * Vy[i]), d = Roll * G * Dt;
                double k = v <= d ? 0 : (v - d) / v;
                Vx[i] *= k;
                Vy[i] *= k;
                Wx[i] = -Vy[i] / R;
                Wy[i] = Vx[i] / R;
                if (k == 0)
                    Vx[i] = Vy[i] = Wx[i] = Wy[i] = 0;
            }
            double w = SideDies * Dt;
            Wz[i] = Wz[i] > w ? Wz[i] - w : Wz[i] < -w ? Wz[i] + w : 0;
        }

        static double Sq(double v) => v * v;

        /// <summary>Everything moves t seconds, stopping at each thing that meets another on the way, in order.</summary>
        void Move(double t)
        {
            for (int guard = 0; guard < 400 && t > 0; guard++)
            {
                double best = t;
                int kind = -1, a = 0, b = 0;
                for (int i = 0; i < N; i++)
                {
                    if (!On[i])
                        continue;
                    for (int j = i + 1; j < N; j++)
                        if (On[j] && (_live[i] || _live[j]))
                        {
                            double h = HitBall(i, j, best);
                            if (h < best) { best = h; kind = 0; a = i; b = j; }
                        }
                    if (!_live[i])
                        continue;
                    if (Math.Abs(X[i]) + Math.Abs(Vx[i]) * best > PoolTableShape.HalfW - Rc - 1e-4 || Math.Abs(Y[i]) + Math.Abs(Vy[i]) * best > PoolTableShape.HalfL - Rc - 1e-4)
                    {
                        for (int c = 0; c < PoolTableShape.Cushions.Length; c++)
                        {
                            double h = HitCushion(i, c, best);
                            if (h < best) { best = h; kind = 1; a = i; b = c; }
                        }
                        for (int p = 0; p < 6; p++)
                        {
                            double h = HitPocket(i, p, best);
                            if (h < best) { best = h; kind = 2; a = i; b = p; }
                        }
                    }
                }
                for (int i = 0; i < N; i++)
                    if (_live[i])
                    {
                        X[i] += Vx[i] * best;
                        Y[i] += Vy[i] * best;
                    }
                t -= best;
                if (kind < 0)
                    return;
                if (kind == 0 && Touching(a, b))
                    Together(a, b);
                else if (kind == 0)
                    Balls(a, b);
                else if (kind == 1)
                    Cushion(a, b);
                else
                    Drop(a, b);
            }
        }

        /// <summary>When do these two touch (seconds from now, under max; max = not in time)? Only while they close in.</summary>
        double HitBall(int i, int j, double max)
        {
            double dx = X[j] - X[i], dy = Y[j] - Y[i], vx = Vx[j] - Vx[i], vy = Vy[j] - Vy[i];
            double b = dx * vx + dy * vy;
            if (b >= -1e-12)
                return max;
            double c = dx * dx + dy * dy - 4 * R * R;
            if (c <= 0)
                return 0;
            double a = vx * vx + vy * vy, disc = b * b - a * c;
            if (disc < 0)
                return max;
            double t = (-b - Math.Sqrt(disc)) / a;
            return t < max ? Math.Max(0, t) : max;
        }

        double HitCushion(int i, int k, double max)
        {
            var s = PoolTableShape.Cushions[k];
            double ex = s.Bx - s.Ax, ey = s.By - s.Ay, len = Math.Sqrt(ex * ex + ey * ey);
            ex /= len;
            ey /= len;
            double px = X[i] - s.Ax, py = Y[i] - s.Ay;
            double nx = -ey, ny = ex, d = px * nx + py * ny, vn = Vx[i] * nx + Vy[i] * ny;
            if (d < 0) { d = -d; vn = -vn; }
            double best = max;
            if (vn < 0)
            {
                double t = d <= Rc ? 0 : (d - Rc) / -vn;
                if (t < best)
                {
                    double along = (px + Vx[i] * t) * ex + (py + Vy[i] * t) * ey;
                    if (along >= 0 && along <= len)
                        best = t;
                }
            }
            best = HitPoint(i, s.Ax, s.Ay, Rc, best);
            return HitPoint(i, s.Bx, s.By, Rc, best);
        }

        double HitPoint(int i, double x, double y, double r, double max)
        {
            double dx = x - X[i], dy = y - Y[i], b = -(dx * Vx[i] + dy * Vy[i]);
            if (b >= -1e-12)
                return max;
            double c = dx * dx + dy * dy - r * r;
            if (c <= 0)
                return 0;
            double a = Vx[i] * Vx[i] + Vy[i] * Vy[i], disc = b * b - a * c;
            if (disc < 0)
                return max;
            double t = (-b - Math.Sqrt(disc)) / a;
            return t < max ? Math.Max(0, t) : max;
        }

        double HitPocket(int i, int p, double max)
        {
            var q = PoolTableShape.Pockets[p];
            if (Sq(X[i] - q.X) + Sq(Y[i] - q.Y) <= q.Drop * q.Drop)
                return 0;
            return HitPoint(i, q.X, q.Y, q.Drop, max);
        }

        /// <summary>Two balls meet: the push along the line between them, and the little drag of their faces across it (throw; side is
        /// passed on). Never more energy after than before.</summary>
        void Balls(int i, int j)
        {
            double dx = X[j] - X[i], dy = Y[j] - Y[i], d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-9) { dx = 1; dy = 0; d = 1; }
            dx /= d;
            dy /= d;
            double vn = (Vx[i] - Vx[j]) * dx + (Vy[i] - Vy[j]) * dy;
            if (vn <= 0)
                return;
            double jn = 0.5 * (1 + BallE) * vn;
            // the faces' slip across the line (t = the line turned left): i's face at +R along it, j's at -R
            double tx = -dy, ty = dx;
            double slip = (Vx[i] - Vx[j]) * tx + (Vy[i] - Vy[j]) * ty + R * (Wz[i] + Wz[j]);
            double jt = Math.Min(BallMu * jn, Math.Abs(slip) / 7.0) * (slip > 0 ? 1 : -1);
            Vx[i] -= jn * dx + jt * tx;
            Vy[i] -= jn * dy + jt * ty;
            Vx[j] += jn * dx + jt * tx;
            Vy[j] += jn * dy + jt * ty;
            Wz[i] -= 2.5 * jt / R;
            Wz[j] -= 2.5 * jt / R;
            _live[i] = _live[j] = true;
            if (vn > 0.01)
                Events.Add(new Event { Step = Steps, Kind = PoolEv.Ball, A = i, B = j, V = vn, X = X[j], Y = Y[j] });
        }

        /// <summary>Does another ball touch one of these two (or as good as)? Then it isn't a matter between two balls.</summary>
        bool Touching(int i, int j)
        {
            for (int k = 0; k < N; k++)
                if (On[k] && k != i && k != j && (Sq(X[k] - X[i]) + Sq(Y[k] - Y[i]) < Sq(2 * R + 0.0002) || Sq(X[k] - X[j]) + Sq(Y[k] - Y[j]) < Sq(2 * R + 0.0002)))
                    return true;
            return false;
        }

        readonly bool[] _in = new bool[N];
        readonly double[] _ax = new double[N], _ay = new double[N];
        readonly bool[] _met = new bool[N * N];

        /// <summary>A hit among balls that touch (the rack, a cluster, a frozen pair): one after the other, it would run through them like
        /// through a Newton's cradle and one ball would get it all. They push each other at the same time instead, as very stiff springs,
        /// two microseconds a step, until they're all apart. (The rest of the table waits that fraction of a millisecond.)</summary>
        void Together(int a, int b)
        {
            const double h = 2e-6, w = 15700.0, damp = 0.0163 * w;   // (a contact of 0.2 ms; the damping that gives BallE)
            for (int i = 0; i < N; i++)
                _in[i] = i == a || i == b;
            for (bool more = true; more;)
            {
                more = false;
                for (int i = 0; i < N; i++)
                    if (_in[i])
                        for (int k = 0; k < N; k++)
                            if (On[k] && !_in[k] && Sq(X[k] - X[i]) + Sq(Y[k] - Y[i]) < Sq(2 * R + 0.004))
                                _in[k] = more = true;
            }
            Array.Clear(_met, 0, _met.Length);
            double before = 0, after = 0;
            for (int i = 0; i < N; i++)
                if (_in[i])
                    before += Sq(Vx[i]) + Sq(Vy[i]);
            for (int n = 0; n < 1500; n++)
            {
                bool any = false;
                for (int i = 0; i < N; i++)
                    _ax[i] = _ay[i] = 0;
                for (int i = 0; i < N; i++)
                    if (_in[i])
                        for (int j = i + 1; j < N; j++)
                        {
                            if (!_in[j])
                                continue;
                            double dx = X[j] - X[i], dy = Y[j] - Y[i], d2 = dx * dx + dy * dy;
                            if (d2 >= 4 * R * R)
                                continue;
                            double d = Math.Sqrt(d2), sink = 2 * R - d;
                            dx /= d;
                            dy /= d;
                            double vn = (Vx[i] - Vx[j]) * dx + (Vy[i] - Vy[j]) * dy;
                            if (!_met[i * N + j])
                            {
                                _met[i * N + j] = true;
                                if (vn > 0.01)
                                    Events.Add(new Event { Step = Steps, Kind = PoolEv.Ball, A = i, B = j, V = vn, X = X[j], Y = Y[j] });
                            }
                            if (sink < 1e-9 && vn <= 0)
                                continue;
                            any = true;
                            double f = Math.Max(0, 0.5 * w * w * sink + damp * vn);
                            _ax[i] -= f * dx;
                            _ay[i] -= f * dy;
                            _ax[j] += f * dx;
                            _ay[j] += f * dy;
                        }
                if (!any && n > 0)
                    break;
                for (int i = 0; i < N; i++)
                    if (_in[i])
                    {
                        Vx[i] += _ax[i] * h;
                        Vy[i] += _ay[i] * h;
                        X[i] += Vx[i] * h;
                        Y[i] += Vy[i] * h;
                    }
            }
            Apart();
            for (int i = 0; i < N; i++)
                if (_in[i])
                    after += Sq(Vx[i]) + Sq(Vy[i]);
            double k2 = after > before ? Math.Sqrt(before / after) : 1;
            for (int i = 0; i < N; i++)
                if (_in[i])
                {
                    Vx[i] *= k2;
                    Vy[i] *= k2;
                    if (Vx[i] != 0 || Vy[i] != 0)
                        _live[i] = true;
                }
        }

        /// <summary>Whatever still overlaps by a hair, moved apart.</summary>
        void Apart()
        {
            for (int pass = 0; pass < 40; pass++)
            {
                bool any = false;
                for (int i = 0; i < N; i++)
                    for (int j = i + 1; j < N; j++)
                    {
                        if (!On[i] || !On[j])
                            continue;
                        double dx = X[j] - X[i], dy = Y[j] - Y[i], d = Math.Sqrt(dx * dx + dy * dy), m = 2 * R - d;
                        if (m <= 1e-9 || d < 1e-9)
                            continue;
                        any = true;
                        m = (m * 0.5 + 1e-10) / d;
                        X[i] -= dx * m;
                        Y[i] -= dy * m;
                        X[j] += dx * m;
                        Y[j] += dy * m;
                    }
                if (!any)
                    return;
            }
        }

        void Cushion(int i, int k)
        {
            var s = PoolTableShape.Cushions[k];
            double ex = s.Bx - s.Ax, ey = s.By - s.Ay, l2 = ex * ex + ey * ey;
            double u = Math.Max(0, Math.Min(1, ((X[i] - s.Ax) * ex + (Y[i] - s.Ay) * ey) / l2));
            double nx = X[i] - (s.Ax + ex * u), ny = Y[i] - (s.Ay + ey * u), d = Math.Sqrt(nx * nx + ny * ny);
            if (d < 1e-9)
                return;
            nx /= d;   // (off the cushion, toward the cloth)
            ny /= d;
            double vn = Vx[i] * nx + Vy[i] * ny;
            if (vn >= 0)
                return;
            double e = CushE - 0.03 * Math.Min(6, -vn);   // (a hard ball sinks deeper into the rubber)
            double jn = -(1 + e) * vn, tx = -ny, ty = nx;
            // the ball's face at the nose (-R along n) slips along the rail: side takes hold there
            double slip = Vx[i] * tx + Vy[i] * ty - R * Wz[i];
            double jt = Math.Min(CushMu * jn, Math.Abs(slip) * 2.0 / 7.0) * (slip > 0 ? -1 : 1);
            Vx[i] += jn * nx + jt * tx;
            Vy[i] += jn * ny + jt * ty;
            Wz[i] -= 2.5 * jt / R;
            // the nose, over the ball's middle, eats most of its roll into the rail
            double wt = Wx[i] * tx + Wy[i] * ty, cut = wt * (1 - CushRoll);
            Wx[i] -= cut * tx;
            Wy[i] -= cut * ty;
            Events.Add(new Event { Step = Steps, Kind = PoolEv.Cushion, A = i, B = k, V = -vn, X = X[i], Y = Y[i] });
        }

        void Drop(int i, int p)
        {
            Events.Add(new Event { Step = Steps, Kind = PoolEv.Pot, A = i, B = p, V = Math.Sqrt(Vx[i] * Vx[i] + Vy[i] * Vy[i]), X = X[i], Y = Y[i] });
            On[i] = false;
            _live[i] = false;
            Vx[i] = Vy[i] = Wx[i] = Wy[i] = Wz[i] = 0;
            X[i] = Y[i] = 0;
        }

        /// <summary>The energy on the table, per kilo of ball (J/kg).</summary>
        public double Energy()
        {
            double e = 0;
            for (int i = 0; i < N; i++)
                e += 0.5 * (Sq(Vx[i]) + Sq(Vy[i])) + 0.2 * R * R * (Sq(Wx[i]) + Sq(Wy[i]) + Sq(Wz[i]));
            return e;
        }

        // ---- the aiming line

        /// <summary>What the cue ball meets first going this way: the ball (-1: a cushion) and where the cue ball's middle is then.</summary>
        public (int Ball, double X, double Y) FirstAlong(double dx, double dy)
        {
            double l = Math.Sqrt(dx * dx + dy * dy), best = 4.0;
            dx /= l;
            dy /= l;
            int hit = -1;
            for (int i = 1; i < N; i++)
            {
                if (!On[i])
                    continue;
                double px = X[i] - X[0], py = Y[i] - Y[0], along = px * dx + py * dy, off = px * dy - py * dx;
                double under = 4 * R * R - off * off;
                if (along <= 0 || under <= 0)
                    continue;
                double t = along - Math.Sqrt(under);
                if (t < best) { best = Math.Max(0, t); hit = i; }
            }
            double ex = dx > 1e-9 ? (PoolTableShape.HalfW - Rc - X[0]) / dx : dx < -1e-9 ? (-PoolTableShape.HalfW + Rc - X[0]) / dx : 9;
            double ey = dy > 1e-9 ? (PoolTableShape.HalfL - Rc - Y[0]) / dy : dy < -1e-9 ? (-PoolTableShape.HalfL + Rc - Y[0]) / dy : 9;
            double w = Math.Max(0, Math.Min(ex, ey));
            if (w < best) { best = w; hit = -1; }
            return (hit, X[0] + dx * best, Y[0] + dy * best);
        }
    }
}
