using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part E (card L1-24e): one tick. step (inputs, flippers, substeps), the ball motion and contacts
    /// (_move) and ball-ball contacts (_ball_pairs). Needs parts A-D. Only + - * / and sqrt: the arithmetic is in the
    /// same order as the GDScript (no fused multiply-add, no reassociation) so the bits match.
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:444-505 step: one tick (1/60 s). Input bits: 1 left flipper, 2 right flipper, 4 plunger held, 8 nudge.</summary>
        public void Step(int inp)
        {
            Tick += 1;
            int edge = inp & ~PrevIn;
            int fell = PrevIn & ~inp;
            PrevIn = inp;
            if (Phase == P_IDLE || Phase == P_OVER)
            {
                LowerFlippers();
                return;
            }
            bool live = Phase == P_PLAY && !Tilted;
            for (int s = 0; s < 2; s++)
            {
                int bit = 1 << s;
                if ((edge & bit) != 0 && live)
                {
                    AddEv(E_FLIP, s);
                    LaneChange(s);
                }
                if ((fell & bit) != 0 && live)
                    AddEv(E_FLIP_DOWN, s);
            }
            if ((inp & 4) != 0 && Phase == P_PLAY)
                Pull = Math.Min(1.0, Pull + DT / PullTime);
            else if (Pull > 0.0)
            {
                Launch(Pull);
                Pull = 0.0;
            }
            if ((edge & 8) != 0 && Phase == P_PLAY)
                Nudge();
            Timers();
            bool[] held = { (inp & 1) != 0 && live, (inp & 2) != 0 && live };
            double vmax = 0.0;
            for (int i = 0; i < MaxBalls; i++)
                if (Bst[i] == 1)
                    vmax = Math.Max(vmax, Math.Abs(Vx[i]) + Math.Abs(Vy[i]));
            double fmov = 0.0;
            for (int s = 0; s < 2; s++)
            {
                double want = held[s] ? FlUp : FlRest;
                if (Fa[s] != want)
                    fmov = FlWUp * FlLen;
            }
            int n = (int)GdMath.ClampI((long)Math.Ceiling((vmax + fmov) * DT / StepMax), 2, 40);
            double h = DT / n;
            for (int k = 0; k < n; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    double want = held[s] ? FlUp : FlRest;
                    if (want > Fa[s])
                    {
                        Fw[s] = FlWUp;
                        Fa[s] = Math.Min(want, Fa[s] + FlWUp * h);
                    }
                    else if (want < Fa[s])
                    {
                        Fw[s] = -FlWDown;
                        Fa[s] = Math.Max(want, Fa[s] - FlWDown * h);
                    }
                    else
                        Fw[s] = 0.0;
                }
                for (int i = 0; i < MaxBalls; i++)
                    if (Bst[i] == 1)
                        Move(i, h);
                BallPairs();
            }
            for (int i = 0; i < MaxBalls; i++)
            {
                if (Bst[i] == 1)
                    AfterMove(i);
                else if (Bst[i] == 2)
                    Held(i);
                else if (Bst[i] == 3)
                    OnRamp(i);
            }
            EndCheck();
        }

        /// <summary>:616-809 _move: move ball i by h seconds and resolve its contacts.</summary>
        public void Move(int i, double h)
        {
            double x = Bx[i];
            double y = By[i];
            double ux = Vx[i];
            double uy = Vy[i] - G * h;
            double k = 1.0 - Drag * h;
            ux *= k;
            uy *= k;
            double sp = Math.Sqrt(ux * ux + uy * uy);
            if (sp > VMax)
            {
                ux *= VMax / sp;
                uy *= VMax / sp;
            }
            x += ux * h;
            y += uy * h;
            // static colliders near the ball
            var cell = Grid[Cell(x, y)];
            foreach (int refId in cell)
            {
                if (refId >= 0)
                {
                    int o = refId * 7;
                    double ax = Segs[o];
                    double ay = Segs[o + 1];
                    double ex = Segs[o + 2] - ax;
                    double ey = Segs[o + 3] - ay;
                    double ll = ex * ex + ey * ey;
                    if (ll <= 0.0)
                        continue;
                    double t = ((x - ax) * ex + (y - ay) * ey) / ll;
                    t = GdMath.Clamp(t, 0.0, 1.0);
                    double qx = ax + ex * t;
                    double qy = ay + ey * t;
                    double dx = x - qx;
                    double dy = y - qy;
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= R * R)
                        continue;
                    int kind = (int)Segs[o + 5];
                    double d = Math.Sqrt(d2);
                    double nx, ny;
                    if (d > 1e-9)
                    {
                        nx = dx / d;
                        ny = dy / d;
                    }
                    else
                    {
                        double el = Math.Sqrt(ll);
                        nx = -ey / el;
                        ny = ex / el;
                    }
                    if (kind == 3)
                    {
                        // one-way gate: solid only for a ball on its upper side coming down
                        double el = Math.Sqrt(ll);
                        double gx = -ey / el;
                        double gy = ex / el;
                        if (gy < 0.0)
                        {
                            gx = -gx;
                            gy = -gy;
                        }
                        double side = (x - ax) * gx + (y - ay) * gy;
                        if (side < 0.0 || ux * gx + uy * gy > 0.0)
                            continue;
                        nx = gx;
                        ny = gy;
                        d = side;
                    }
                    x += nx * (R - d);
                    y += ny * (R - d);
                    double vn = ux * nx + uy * ny;
                    if (vn < 0.0)
                    {
                        double e = Segs[o + 4];
                        if (kind == 2 && !Tilted && -vn > 0.12)
                        {
                            double outV = Math.Max(SlingKick, -vn * 0.7);
                            ux += (outV - vn) * nx;
                            uy += (outV - vn) * ny;
                            int sd = (int)Segs[o + 6];
                            Flash[3] = 0.15;
                            AddEv(E_SLING, sd);
                            Stat("slings");
                            Add(110);
                            Bonus += 50;
                            if (Mission < 0)
                                MissionSel = (MissionSel + 1) % Missions.Length;
                        }
                        else
                        {
                            ux -= (1.0 + e) * vn * nx;
                            uy -= (1.0 + e) * vn * ny;
                            double tx = ux - (ux * nx + uy * ny) * nx;
                            double ty = uy - (ux * nx + uy * ny) * ny;
                            ux -= tx * 0.03;
                            uy -= ty * 0.03;
                            if (-vn > 0.9)
                                AddEv(E_WALL, (int)(Math.Min(-vn, 4.0) * 25.0));
                        }
                    }
                }
                else
                {
                    int o = (-refId - 1) * 5;
                    double cx = Circs[o];
                    double cy = Circs[o + 1];
                    double rr = Circs[o + 2] + R;
                    double dx = x - cx;
                    double dy = y - cy;
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= rr * rr)
                        continue;
                    double d = Math.Sqrt(d2);
                    double nx = d > 1e-9 ? dx / d : 0.0;
                    double ny = d > 1e-9 ? dy / d : 1.0;
                    x = cx + nx * rr;
                    y = cy + ny * rr;
                    double vn = ux * nx + uy * ny;
                    int id = (int)Circs[o + 4];
                    if (id >= 0)
                    {
                        // a pop bumper: it fires the ball away hard
                        if (vn < 0.25 && !Tilted)
                        {
                            double outV = Math.Max(BumpKick, -vn * 0.8);
                            ux += (outV - vn) * nx;
                            uy += (outV - vn) * ny;
                            Bumper(id);
                        }
                        else if (vn < 0.0)
                        {
                            ux -= 1.6 * vn * nx;
                            uy -= 1.6 * vn * ny;
                        }
                    }
                    else if (vn < 0.0)
                    {
                        double e = Circs[o + 3];
                        ux -= (1.0 + e) * vn * nx;
                        uy -= (1.0 + e) * vn * ny;
                    }
                }
            }
            // the drop targets (up ones are walls; a hit from the front knocks one down)
            if (Math.Abs(y - DropY) < R + 0.01 && x > Drops[0] - DropHw - R && x < Drops[2] + DropHw + R)
            {
                for (int j = 0; j < 3; j++)
                {
                    if ((DropsBits & (1 << j)) != 0)
                        continue;
                    double ax = Drops[j] - DropHw;
                    double t = GdMath.Clamp((x - ax) / (2.0 * DropHw), 0.0, 1.0);
                    double qx = ax + 2.0 * DropHw * t;
                    double dx = x - qx;
                    double dy = y - DropY;
                    double d2 = dx * dx + dy * dy;
                    double rr = R + 0.004;
                    if (d2 >= rr * rr)
                        continue;
                    double d = Math.Sqrt(d2);
                    double nx = d > 1e-9 ? dx / d : 0.0;
                    double ny = d > 1e-9 ? dy / d : -1.0;
                    x = qx + nx * rr;
                    y = DropY + ny * rr;
                    double vn = ux * nx + uy * ny;
                    if (vn < 0.0)
                    {
                        ux -= 1.35 * vn * nx;
                        uy -= 1.35 * vn * ny;
                        if (ny < -0.3 && -vn > 0.25 && !Tilted)
                            Drop(j);
                    }
                }
            }
            // the flippers
            for (int s = 0; s < 2; s++)
            {
                Vector2 p = Pivots[s];
                double sg = s == 0 ? 1.0 : -1.0;
                double c = Cos(Fa[s]);
                double sn = Sin(Fa[s]);
                double dxs = sg * c;
                double dys = sn;
                double rx = x - p.X;
                double ry = y - p.Y;
                double t = GdMath.Clamp((rx * dxs + ry * dys) / FlLen, 0.0, 1.0);
                double qx = p.X + dxs * FlLen * t;
                double qy = p.Y + dys * FlLen * t;
                double dx = x - qx;
                double dy = y - qy;
                double rad = FlRp + (FlRt - FlRp) * t + R;
                double d2 = dx * dx + dy * dy;
                if (d2 >= rad * rad)
                    continue;
                double d = Math.Sqrt(d2);
                double nx, ny;
                if (d > 1e-9)
                {
                    nx = dx / d;
                    ny = dy / d;
                }
                else
                {
                    nx = -dys * sg;
                    ny = dxs * sg;
                }
                x = qx + nx * rad;
                y = qy + ny * rad;
                // the flipper's surface velocity at the contact point
                double l = FlLen * t;
                double w = Fw[s];
                double svx = w * l * (-sg * sn);
                double svy = w * l * c;
                double rvx = ux - svx;
                double rvy = uy - svy;
                double vn = rvx * nx + rvy * ny;
                if (vn < 0.0)
                {
                    rvx -= (1.0 + FlE) * vn * nx;
                    rvy -= (1.0 + FlE) * vn * ny;
                    // a little grip along the rubber
                    double tvx = rvx - (rvx * nx + rvy * ny) * nx;
                    double tvy = rvy - (rvx * nx + rvy * ny) * ny;
                    rvx -= tvx * 0.04;
                    rvy -= tvy * 0.04;
                    ux = rvx + svx;
                    uy = rvy + svy;
                }
            }
            Bx[i] = x;
            By[i] = y;
            Vx[i] = ux;
            Vy[i] = uy;
        }

        /// <summary>:812-839 _ball_pairs.</summary>
        public void BallPairs()
        {
            for (int i = 0; i < MaxBalls; i++)
            {
                if (Bst[i] != 1)
                    continue;
                for (int j = i + 1; j < MaxBalls; j++)
                {
                    if (Bst[j] != 1)
                        continue;
                    double dx = Bx[j] - Bx[i];
                    double dy = By[j] - By[i];
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= 4.0 * R * R || d2 < 1e-12)
                        continue;
                    double d = Math.Sqrt(d2);
                    double nx = dx / d;
                    double ny = dy / d;
                    double push = (2.0 * R - d) * 0.5;
                    Bx[i] -= nx * push;
                    By[i] -= ny * push;
                    Bx[j] += nx * push;
                    By[j] += ny * push;
                    double vn = (Vx[j] - Vx[i]) * nx + (Vy[j] - Vy[i]) * ny;
                    if (vn < 0.0)
                    {
                        double imp = -0.95 * vn;
                        Vx[i] -= imp * nx;
                        Vy[i] -= imp * ny;
                        Vx[j] += imp * nx;
                        Vy[j] += imp * ny;
                    }
                }
            }
        }
    }
}
