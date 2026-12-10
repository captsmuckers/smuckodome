// games/floor_is_lava/game.gd 2887-3131 bot_input (card P4-FIL-14; exporter + stubs: P4-FIL-03). See LavaBots.cs.
// Global randf / randi / randf_range go through G, in the GDScript's order.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.inputs.get(pid, {}).get("b", 0): last tick's buttons.</summary>
        int HeldB(int pid) => Inputs.TryGetValue(pid, out var li) && li != null ? li.B : 0;

        static bool IsWalk(string a) => a == "go" || a == "jump" || a == "long";

        /// <summary>game.gd:2887-3131 bot_input: {"m", "b"} (+ "a") for bot pid at clock t; null = {} (no body).
        /// A lurker in play gets LurkerBot's. Reads Inputs[pid] (last tick's output) for held buttons.</summary>
        public LavaInput? BotInput(int pid, double t)
        {
            var p = PlayersByPeer.Get(pid, null!);
            if (p == null)
                return null;
            if (Phase == "play" && Toast.Has(pid))
                return LurkerBot(p, pid, t);
            if ((Phase != "play" && Phase != "countdown") || Toast.Has(pid))
                return new LavaInput { M = Vector2.Zero, B = 0 };
            Vector3 pos = p.Pos;
            double feet = pos.Y - 0.85;
            int k = LavaBuild.FloorOf(feet);
            var pl = PlanFor(pid, k, pos);
            var rs = Tower.Routes[k];
            if (rs.Count == 0)
                return new LavaInput { M = Vector2.Zero, B = 0 };
            var route = rs[pl.R];
            bool open = k >= LavaBuild.NF || Lk[k] == 1;
            double sk = BotSloppy() ? Skill(pid) : 1.0;
            if (pl.SkSet == null)
            {
                pl.SkSet = true;
                // a sloppy climber sometimes tries a dead end first (a shelf that leads nowhere) before the real way up
                if (sk < 1.0 && k < LavaBuild.NF && k < Tower.Decoys.Count && Tower.Decoys[k].Count > 0 && (double)G.Randf() < (1.0 - sk) * 0.45)
                {
                    var dd = Tower.Decoys[k][(int)(G.Randi() % (uint)Tower.Decoys[k].Count)];
                    pl.Decoy = dd.P;
                    pl.DecoyT = G.RandfRange(3.0, 6.0);
                }
            }
            if (open && (pl.DecoyT ?? 0.0) > 0.0 && k < LavaBuild.NF)
            {
                pl.DecoyT = pl.DecoyT!.Value - 1.0 / 60.0;
                Vector3 dp = pl.Decoy!.Value;
                var dto = new Vector3(dp.X - pos.X, 0f, dp.Z - pos.Z);
                Vector3 dmv = dto.LengthGd() > 0.3 ? dto.Normalized() : Vector3.Zero;
                if (feet - LavaBuild.B(k) < 0.4 && dto.LengthGd() > 1.6)
                    dmv = NavDir(pid, k, pos, dp, dmv);
                bool dgr = p.Ground != null || p.FeetGround != null;
                int db = dgr && dto.LengthGd() < 1.8 && dp.Y > feet + 0.3 && p.LinearVelocity.Y < 0.5 ? 1 : 0;
                return new LavaInput { M = new Vector2(dmv.X, dmv.Z).LimitLength(1.0), A = dmv.LengthGd() > 0.01 ? dmv : GdVec.Forward, B = db };
            }
            if (k >= LavaBuild.NF && feet > LavaBuild.TankTop - 0.3)
                return new LavaInput { M = Vector2.Zero, B = 0 };   // on the water tower: stay put
            double dt = 1.0 / 60.0;
            pl.T = pl.T + dt;
            int i = pl.I;
            if (!open)
            {
                // hatches shut: climb as far as the route's last perch and wait there
                int wi = WaitI(route);
                if (i >= wi)
                {
                    i = wi;
                    pl.I = wi;
                    pl.T = 0.0;
                }
            }
            else if (pl.Wait > 0.0)
                pl.Wait = pl.Wait - dt;
            if (i >= route.Count)
                i = route.Count - 1;
            var w = route[i];
            Vector3 target = w.P;
            var to = new Vector3(target.X - pos.X, 0f, target.Z - pos.Z);
            double dist = to.LengthGd();
            bool grounded = p.Ground != null || p.FeetGround != null;
            Vector3 mv = Vector3.Zero;
            int b = 0;
            // already up on a later perch of the route: carry on from there
            if (IsWalk(w.A) && grounded)
            {
                int j = i + 1;
                while (j < route.Count && IsWalk(route[j].A) && (open || j <= WaitI(route)))
                {
                    Vector3 pj = route[j].P;
                    bool close = route[j].Hs.HasValue ? WpGap(route[j], pos) < 0.2 : new Vector2(pj.X - pos.X, pj.Z - pos.Z).LengthGd() < 1.0;
                    if (Math.Abs(pj.Y - feet) < 0.3 && close)
                    {
                        i = j;
                        pl.I = j;
                        pl.T = 0.0;
                        w = route[j];
                        target = w.P;
                        to = new Vector3(target.X - pos.X, 0f, target.Z - pos.Z);
                        dist = to.LengthGd();
                    }
                    j += 1;
                }
            }
            if (p.Climbing && w.A != "climb")
            {
                // on a climb that isn't on the way (walked into a rope): down it and off
                Vector3 cn = p.ClimbN;
                return new LavaInput { M = new Vector2(cn.X, cn.Z), A = cn, B = 0 };
            }
            switch (w.A)
            {
                case "go":
                case "jump":
                {
                    bool onIt = dist < 0.35 && Math.Abs(target.Y - feet) < 0.3;
                    if (onIt && grounded)
                    {
                        if (((open && pl.Wait <= 0.0) || (!open && i < WaitI(route))) && i + 1 < route.Count)
                        {
                            pl.I = i + 1;
                            pl.T = 0.0;
                            pl.Wait = (double)G.Randf() * (1.0 - sk) * 1.4;   // (a sloppy climber dithers on the edge)
                            pl.Jd = 2.6 + G.RandfRange(-1.0, 0.6) * (1.0 - sk) * 1.6;   // where they take off for the next jump
                        }
                    }
                    else
                    {
                        mv = to.Normalized() * (float)GdMath.Clamp(dist * 1.6, 0.3, 1.0);
                        if (feet - LavaBuild.B(k) < 0.4 && dist > 1.6)
                            mv = NavDir(pid, k, pos, target, mv);   // on the floor, far off: round the furniture
                        double jd = w.Jd.HasValue ? w.Jd.Value + ((pl.Jd ?? 2.6) - 2.6) * 0.5 : (pl.Jd ?? 2.6);
                        bool near = w.Hs.HasValue ? WpGap(w, pos) < 0.9 : dist < 1.6;
                        if (grounded && ((w.A == "jump" && dist < jd && dist > 0.4) || (target.Y > feet + 0.3 && near)))
                            b |= 1;
                    }
                    break;
                }
                case "long":
                {
                    Vector3 e = w.E!.Value;
                    Vector3 rbk = w.Rb!.Value;
                    Vector3 fwd = new Vector3(target.X - e.X, 0f, target.Z - e.Z).Normalized();
                    bool onLand = Math.Abs(target.Y - feet) < 0.3 && (w.Hs.HasValue ? WpGap(w, pos) < 0.05 : dist < 0.6);
                    if (grounded && onLand && p.LinearVelocity.Y <= 0.5)
                    {
                        pl.Lr = null;
                        pl.Lj = null;
                        if (dist < 0.35)
                        {
                            if (((open && pl.Wait <= 0.0) || (!open && i < WaitI(route))) && i + 1 < route.Count)
                            {
                                pl.I = i + 1;
                                pl.T = 0.0;
                                pl.Wait = (double)G.Randf() * (1.0 - sk) * 1.4;
                            }
                        }
                        else
                            mv = to.Normalized() * (float)GdMath.Clamp(dist * 1.6, 0.3, 1.0);   // landed: on to its middle
                    }
                    else if (grounded && pl.Lj == null && Math.Abs(feet - e.Y) < 0.3)
                    {
                        if (!(pl.Lr ?? false))
                        {
                            var tb = new Vector3(rbk.X - pos.X, 0f, rbk.Z - pos.Z);
                            if (tb.LengthGd() > 0.3)
                                mv = tb.Normalized() * (float)GdMath.Clamp(tb.LengthGd() * 2.0, 0.3, 1.0);
                            else
                                pl.Lr = true;
                        }
                        if (pl.Lr ?? false)
                        {
                            Vector3 aimAt = e + fwd * 2.0f;
                            mv = new Vector3(aimAt.X - pos.X, 0f, aimAt.Z - pos.Z).Normalized();
                            b |= 16;
                            // (sloppy bots take off a little early or late)
                            double along = new Vector3(pos.X - e.X, 0f, pos.Z - e.Z).Dot(fwd);
                            if (along > -0.2 - (1.0 - sk) * G.RandfRange(-0.3, 0.5))
                            {
                                b |= 1;
                                pl.Lj = true;
                            }
                        }
                    }
                    else if (!grounded && pl.Lj == null)
                    {
                        var tb2 = new Vector3(rbk.X - pos.X, 0f, rbk.Z - pos.Z);
                        mv = tb2.Normalized() * (float)GdMath.Clamp(tb2.LengthGd(), 0.0, 1.0);
                    }
                    else
                    {
                        mv = dist > 0.05 ? to.Normalized() : Vector3.Zero;
                        b |= 16;
                        if (pl.Lj != null && p.LinearVelocity.Y > 0.0)
                            b |= 1;
                        if (grounded && p.LinearVelocity.Y <= 0.0 && !onLand && Math.Abs(feet - e.Y) >= 0.3)
                        {
                            pl.Lj = null;   // (came down somewhere else: the stuck timer starts the way again)
                            pl.Lr = null;
                        }
                    }
                    break;
                }
                case "climb":
                {
                    Vector3 n = w.N ?? Vector3.Zero;
                    Vector3 c = w.C ?? Vector3.Zero;
                    bool lunge = w.Lunge ?? false;
                    if (lunge && pl.Lunged != null && !p.Climbing && !grounded)
                    {
                        pl.Lunged = null;   // lunged off the top of this one: on to the next climb
                        pl.I = i + 1;
                        pl.T = 0.0;
                    }
                    else if (!p.Climbing && !p.Mantling && grounded && feet > w.T!.Value - 0.6 && i + 1 < route.Count)
                    {
                        pl.I = i + 1;   // topped out onto the perch it leads to
                        pl.T = 0.0;
                    }
                    else if (p.Climbing && lunge && pos.Y + 0.25 >= w.T!.Value - 0.08)
                    {
                        // at the top of a climb with a gap over it: a lunge up (stick toward it, a fresh jump)
                        var ax2 = new Vector3(c.X - pos.X, 0f, c.Z - pos.Z);
                        mv = ax2.LengthGd() > 0.02 ? ax2.Normalized() : p.Facing;
                        if (n != Vector3.Zero)
                            mv = -n;
                        if ((HeldB(pid) & 1) == 0)
                        {
                            b |= 1;
                            pl.Lunged = true;
                        }
                    }
                    else if (!p.Climbing && !grounded && n == Vector3.Zero && new Vector2(target.X - pos.X, target.Z - pos.Z).LengthGd() < 1.2 && pos.Y > w.B!.Value - 0.5)
                    {
                        // in the air by a rope (after a lunge): a light touch toward it
                        var ax3 = new Vector3(target.X - pos.X, 0f, target.Z - pos.Z);
                        mv = (ax3.LengthGd() > 0.02 ? ax3.Normalized() : p.Facing) * (float)GdMath.Clamp(ax3.LengthGd() * 3.0, 0.32, 1.0);
                    }
                    else if (p.Climbing)
                    {
                        if (n == Vector3.Zero)
                        {
                            var ax = new Vector3(target.X - pos.X, 0f, target.Z - pos.Z);
                            mv = ax.LengthGd() > 0.05 ? ax.Normalized() : GdVec.Forward;
                        }
                        else
                        {
                            Vector3 tt = n.Cross(GdVec.Up);
                            mv = -n + tt * (float)GdMath.Clamp((c - pos).Dot(tt) * 2.0, -1.0, 1.0);
                            if (pos.Y > LavaBuild.B(k) + LavaBuild.Clear - 1.0 && pl.T > 3.0)
                                mv = (-n + tt * (float)GdMath.Sign((c - pos).Dot(tt))).Normalized();
                        }
                        if (pl.T > 4.0)
                        {
                            var cc = new Vector3(c.X - pos.X, 0f, c.Z - pos.Z);
                            mv = (mv + cc.Normalized()).Normalized();
                        }
                    }
                    else
                    {
                        mv = dist > 0.05 ? to.Normalized() : -n;
                        if (feet - LavaBuild.B(k) < 0.4 && dist > 1.6)
                            mv = NavDir(pid, k, pos, target, mv);
                        if (grounded && dist < 2.4)
                            b |= 1;
                    }
                    break;
                }
                case "up":
                    if (grounded)
                    {
                        if (p.LinearVelocity.LengthGd() < 1.6)
                            b |= 1;
                    }
                    else if (pos.Y > LavaBuild.B(k) + LavaBuild.Clear - 0.8)
                        mv = to.Normalized();
                    break;
            }
            // a jump is held until the top, like a person does
            if (!grounded && !p.Climbing && p.LinearVelocity.Y > 0.0 && (HeldB(pid) & 1) != 0)
                b |= 1;
            // standing with jump still held never jumps again: let go for a tick so the next one is a fresh press
            if (grounded && (b & 1) != 0 && (HeldB(pid) & 1) != 0 && !p.Climbing && p.LinearVelocity.Y < 0.5 && p.JumpBuf <= 0.0)
                b &= ~1;
            // stuck on one waypoint: start the route again (or try another)
            if (pl.T > (w.A == "climb" ? 8.0 : 6.0))
            {
                pl.Tries = pl.Tries + 1;
                pl.I = 0;
                pl.T = 0.0;
                if (pl.Tries >= 2)
                {
                    pl.R = (pl.R + 1) % rs.Count;
                    pl.Tries = 0;
                }
            }
            // wedged (pushing, not moving, on the ground): hop
            if (grounded && !p.Climbing && mv.LengthGd() > 0.5 && new Vector2(p.LinearVelocity.X, p.LinearVelocity.Z).LengthGd() < 0.5)
            {
                pl.Stall = (pl.Stall ?? 0.0) + dt;
                if (pl.Stall.Value > 0.4 && (HeldB(pid) & 1) == 0)
                {
                    b |= 1;
                    pl.Stall = 0.0;
                }
            }
            else
                pl.Stall = 0.0;
            if ((route[0].Way ?? "") == "fast")
                b |= 16;   // (the fast way: sprinting, climbing in the fast gear)
            Vector3 aim = mv.LengthGd() > 0.01 ? mv : GdVec.Forward;
            // shove a neighbour now and then (not while climbing)
            if (p.SlapCd <= 0.0 && grounded && Phase == "play" && Hash01(Math.Floor(t * 1.5) + pid * 1.7) < 0.08 && Lab != "lava_routes" && Lab != "lava_procgen")
            {
                foreach (var o in Players())
                {
                    if (ReferenceEquals(o, p) || Toast.Has(o.PeerId))
                        continue;
                    Vector3 d = o.Pos - pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < 1.1 && Math.Abs(d.Y) < 0.6)
                    {
                        aim = new Vector3(d.X, 0f, d.Z).Normalized();
                        b |= 4;
                        break;
                    }
                }
            }
            // a fresh jump is held while rising even the tick or two the feet rays still see the edge it left
            int held = HeldB(pid) & 1;
            if ((b & 1) != 0 && held == 0)
                pl.Jh = 0.35;
            else if ((pl.Jh ?? 0.0) > 0.0)
            {
                pl.Jh = pl.Jh!.Value - dt;
                if (p.LinearVelocity.Y > 0.0 && !p.Climbing && held != 0)
                    b |= 1;
            }
            return new LavaInput { M = new Vector2(mv.X, mv.Z).LimitLength(1.0), A = aim, B = b };
        }
    }
}
