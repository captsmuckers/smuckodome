// games/floor_is_lava/game.gd 2114-2458: touching the lava, hot-foot, toast, the lurkers (drag, splash, swap),
// dry spots and the lurker bot (card P4-FIL-10). See LavaRules.cs.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        static readonly (int By, double T) NoHit = (0, -100.0);

        /// <summary>game.gd:2114-2119 alive_ids</summary>
        public List<int> AliveIds()
        {
            var ids = new List<int>();
            foreach (var p in Players())
                if (!Toast.Has(p.PeerId))
                    ids.Add(p.PeerId);
            return ids;
        }

        /// <summary>game.gd:2122-2147 _touch_tick</summary>
        public void TouchTick(double dt)
        {
            bool live = Clock >= Grace;
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (Toast.Has(pid) || LabSafe.Has(pid))
                    continue;
                ImmuneT[pid] = Math.Max(0.0, ImmuneT.Get(pid, 0.0) - dt);
                double feet = p.Pos.Y - 0.85;
                bool wet = feet < LavaY + 0.05;
                bool hot = false;
                if (!wet)
                {
                    if (p.Ground is LavaBody g && !g.Dead)
                    {
                        var pc = PieceOf(g);
                        if (pc != null && pc.B >= 0.6)
                            hot = true;
                    }
                }
                if ((wet || hot) && live)
                    Touch[pid] = Touch.Get(pid, 0.0) + dt;
                else
                    Touch[pid] = 0.0;
                if (Touch[pid] >= TouchT && ImmuneT[pid] <= 0.0)
                {
                    Touch[pid] = 0.0;
                    if (Fire.Has(pid))
                        ToastPlayer(p, wet ? "toasted" : "burnt to a crisp");
                    else
                        Hotfoot(p);
                }
            }
        }

        /// <summary>game.gd:2157-2180 _hotfoot</summary>
        public void Hotfoot(LavaPlayer p)
        {
            int pid = p.PeerId;
            Fire[pid] = true;
            ImmuneT[pid] = Immune;
            Hotfoots[pid] = Hotfoots.Get(pid, 0) + 1;
            PkOff(p);
            Vector3 pos = p.Pos;
            Vector3 bestv = Vector3.Zero;
            double bd = 5.0;
            foreach (var q in Perches())
            {
                Vector3 tp = q.P;
                if (tp.Y < LavaY + 0.3 || tp.Y > pos.Y + 1.6)
                    continue;
                double d = new Vector2(tp.X - pos.X, tp.Z - pos.Z).LengthGd();
                if (d < bd)
                {
                    bd = d;
                    bestv = new Vector3(tp.X - pos.X, 0f, tp.Z - pos.Z);
                }
            }
            Vector3 side = bestv.Normalized() * (float)GdMath.Clamp(bestv.LengthGd() * 1.6, 0.0, 3.2);
            p.LinearVelocity = new Vector3(side.X, 6.5f, side.Z);
            p.LastV = p.LinearVelocity;
            Fx("fire", pos + GdVec.Down * 0.6f, 0.8);
            Sfx("fil_sizzle", pos + GdVec.Down * 0.6f, 1.0);
            SendState();
        }

        /// <summary>game.gd:2183-2212 _toast</summary>
        public void ToastPlayer(LavaPlayer p, string how = "toasted")
        {
            int pid = p.PeerId;
            if (Toast.Has(pid))
                return;
            var lh = LastHit.Get(pid, NoHit);
            int lurkerDid = Clock - lh.T < SwapWindow && Toast.Has(lh.By) ? lh.By : 0;
            int swapped = TrySwap(p);
            Toast[pid] = true;
            int tf = LavaBuild.FloorOf(p.Pos.Y - 0.85);
            ToastOn[tf] = ToastOn.Get(tf, 0) + 1;
            Fire.Remove(pid);
            if (lurkerDid != 0)
                LurkerToasts[lurkerDid] = LurkerToasts.Get(lurkerDid, 0) + 1;
            if (swapped == 0)
            {
                FellNow.Add(pid);
                FellY[pid] = p.Pos.Y;
            }
            ToastsTotal += 1;
            if (Toast.Count == 1 && Players().Count >= 3)
                FirstIn[pid] = FirstIn.Get(pid, 0) + 1;
            var sh = LastShove.Get(pid, NoHit);
            if (lurkerDid == 0 && Clock - sh.T < 3.0 && sh.By != pid && sh.By != 0 && !Toast.Has(sh.By))
                PushedIn[sh.By] = PushedIn.Get(sh.By, 0) + 1;
            Fx("poof", p.Pos, 1.2);
            Fx("steam", p.Pos, 1.0);
            Sfx("fil_sizzle", p.Pos, 1.6, 0.75);
            int left = AliveIds().Count;
            if (swapped == 0)
                Announce(GdFormat.F("%s %s", PNameOf(pid).ToUpperInvariant(), how != "toasted" ? "CRISPY" : "TOASTED"), left <= 2);
            ToLurker(p);
            SendState();
        }

        /// <summary>game.gd:2215-2216 _to_bench (two G.RandfRange draws)</summary>
        public void ToBench(LavaPlayer p)
        {
            double x = G.RandfRange(-3.0, 3.0);
            double z = G.RandfRange(-3.0, 3.0);
            Respawn(p, Bench + new Vector3((float)x, 1.2f, (float)z));
        }

        /// <summary>game.gd:2219-2232 _to_lurker (at null = where they are)</summary>
        public void ToLurker(LavaPlayer p, Vector3? at = null)
        {
            Vector3 pos = at ?? p.Pos;
            pos.X = (float)GdMath.Clamp(pos.X, -LavaBuild.HX + 0.5, LavaBuild.HX - 0.5);
            pos.Z = (float)GdMath.Clamp(pos.Z, -LavaBuild.HZ + 0.5, LavaBuild.HZ - 0.5);
            Respawn(p, new Vector3(pos.X, (float)(LavaY - LurkDepth), pos.Z));
            p.Eliminated = true;
            p.Parkour = false;
            p.GravityScale = 0.0;
            p.CollisionLayer = LurkLayer;
            p.CollisionMask = FurnLayer;
            p.NoGrab = true;
            if (p.HasGrabTarget)
                Release(p);
            Drag.Remove(p.PeerId);
        }

        /// <summary>game.gd:2235-2242 _unlurk</summary>
        public void Unlurk(LavaPlayer p)
        {
            p.GravityScale = 1.0;
            p.CollisionLayer = 1;
            p.CollisionMask = 3;
            p.NoGrab = false;
            p.Eliminated = false;
            p.GrabLock = false;
            p.Parkour = Lab != "lava_moves";
        }

        /// <summary>game.gd:2245-2246 _cd_scale</summary>
        public double CdScale() => Toast.Count > 2 * Math.Max(1, AliveIds().Count) ? 1.5 : 1.0;

        /// <summary>game.gd:2249-2290 _lurk_tick</summary>
        public void LurkTick(double dt)
        {
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (!Toast.Has(pid))
                {
                    LastPerchTick(p);
                    continue;
                }
                Inputs.TryGetValue(pid, out var inp);
                Vector2 m = inp?.M ?? Vector2.Zero;
                int b = inp?.B ?? 0;
                int pressed = b & ~LprevB.Get(pid, 0);
                LprevB[pid] = b;
                p.GrabLock = true;
                p.SlapCd = Math.Max(p.SlapCd, 0.5);
                if (p.HasGrabTarget)
                    Release(p);
                Vector3 pos = p.Pos;
                Vector3 want = new Vector3(m.X, 0f, m.Y).LimitLength(1.0) * (float)LurkSpeed;
                if (Math.Abs(pos.X) > LavaBuild.HX - 0.4)
                    want.X = (float)(-GdMath.Sign(pos.X) * 2.0);
                if (Math.Abs(pos.Z) > LavaBuild.HZ - 0.4)
                    want.Z = (float)(-GdMath.Sign(pos.Z) * 2.0);
                double vy = (LavaY - LurkDepth - pos.Y) * 6.0;
                p.LinearVelocity = new Vector3(want.X, (float)vy, want.Z);
                p.LastV = p.LinearVelocity;
                var d = Drag.Get(pid, null!) ?? new double[] { 0.0, 0.0 };
                d[1] = Math.Max(0.0, d[1] - dt);
                if ((b & 2) != 0 && d[1] <= 0.0)
                {
                    var pc = DragTarget(p);
                    if (pc != null)
                    {
                        d[0] = d[0] + dt;
                        DragPiece(p, pc);
                        if (d[0] >= DragT)
                        {
                            d[0] = 0.0;
                            d[1] = DragCd * CdScale();
                        }
                    }
                }
                else if (d[0] > 0.0)
                {
                    d[0] = 0.0;
                    d[1] = DragCd * 0.5 * CdScale();
                }
                Drag[pid] = d;
                SplashCdT[pid] = Math.Max(0.0, SplashCdT.Get(pid, 0.0) - dt);
                if ((pressed & 4) != 0 && SplashCdT[pid] <= 0.0 && Phase == "play")
                {
                    Vector3 aim = inp?.A ?? p.AimFlat;
                    LurkerSplash(p, aim);
                }
            }
        }

        /// <summary>Transform3D.affine_inverse() * v, as Godot computes it (Basis.invert by cofactors, then the
        /// inverted basis applied to v and to -origin).</summary>
        static Vector3 InvXform(LavaBody e, Vector3 v)
        {
            // rows[r][c]: column c is BX / BY / BZ, component r.
            float r00 = e.BX.X, r01 = e.BY.X, r02 = e.BZ.X;
            float r10 = e.BX.Y, r11 = e.BY.Y, r12 = e.BZ.Y;
            float r20 = e.BX.Z, r21 = e.BY.Z, r22 = e.BZ.Z;
            float co0 = r11 * r22 - r12 * r21;
            float co1 = r12 * r20 - r10 * r22;
            float co2 = r10 * r21 - r11 * r20;
            float det = r00 * co0 + r01 * co1 + r02 * co2;
            float s = 1.0f / det;
            float i00 = co0 * s, i01 = (r02 * r21 - r01 * r22) * s, i02 = (r01 * r12 - r02 * r11) * s;
            float i10 = co1 * s, i11 = (r00 * r22 - r02 * r20) * s, i12 = (r02 * r10 - r00 * r12) * s;
            float i20 = co2 * s, i21 = (r01 * r20 - r00 * r21) * s, i22 = (r00 * r11 - r01 * r10) * s;
            Vector3 o = -e.Pos;
            var org = new Vector3(i00 * o.X + i01 * o.Y + i02 * o.Z, i10 * o.X + i11 * o.Y + i12 * o.Z, i20 * o.X + i21 * o.Y + i22 * o.Z);
            return new Vector3(i00 * v.X + i01 * v.Y + i02 * v.Z + org.X, i10 * v.X + i11 * v.Y + i12 * v.Z + org.Y,
                i20 * v.X + i21 * v.Y + i22 * v.Z + org.Z);
        }

        /// <summary>game.gd:2293-2309 _drag_target</summary>
        public LavaPiece? DragTarget(LavaPlayer p)
        {
            Vector3 pos = p.Pos;
            LavaPiece? bestpc = null;
            double bd = 1e9;
            foreach (var pc in Pieces)
            {
                if (pc.Sink || !pc.Wet || pc.E.Dead)
                    continue;
                var e = pc.E;
                Vector3 lp = InvXform(e, pos);
                Vector3 s = pc.S * 0.5f + Vector3.One * 0.6f;
                if (Math.Abs(lp.X) > s.X || Math.Abs(lp.Z) > s.Z || Math.Abs(lp.Y) > s.Y + 0.8)
                    continue;
                double d = new Vector2(lp.X, lp.Z).LengthGd();
                if (d < bd)
                {
                    bd = d;
                    bestpc = pc;
                }
            }
            return bestpc;
        }

        /// <summary>game.gd:2312-2325 _drag_piece</summary>
        public void DragPiece(LavaPlayer p, LavaPiece pc)
        {
            var e = pc.E;
            Vector3 lp = InvXform(e, p.Pos);
            Vector3 h = pc.S * 0.5f;
            var corner = new Vector3((float)GdMath.Clamp(lp.X, -h.X, h.X), -h.Y, (float)GdMath.Clamp(lp.Z, -h.Z, h.Z));
            Vector3 wp = Xform(e, corner);
            Force(e, GdVec.Down * (float)DragF, wp - e.Pos);
            var hv = new Vector3(e.LinearVelocity.X, 0f, e.LinearVelocity.Z);
            CentralForce(e, -hv * (float)e.Mass * 1.5f);
            foreach (var q in Players())
            {
                if (Toast.Has(q.PeerId))
                    continue;
                if (ReferenceEquals(q.Ground, e) || q.Pos.DistanceTo(wp) < 1.5)
                    LastHit[q.PeerId] = (p.PeerId, Clock);
            }
        }

        /// <summary>game.gd:2328-2358 lurker_splash (the blob: Spawn("", from, 3.0, vel), Lurker = pid)</summary>
        public void LurkerSplash(LavaPlayer p, Vector3 aim)
        {
            int pid = p.PeerId;
            SplashCdT[pid] = SplashCd * CdScale();
            Vector3 from = p.Pos + GdVec.Up * (float)(LurkDepth + 0.7);
            Vector3 af = new Vector2(aim.X, aim.Z).LengthGd() > 0.05 ? new Vector3(aim.X, 0f, aim.Z).Normalized() : p.AimFlat;
            LavaPlayer? tgt = null;
            double bs = 1e9;
            foreach (var q in Players())
            {
                if (Toast.Has(q.PeerId))
                    continue;
                Vector3 to = q.Pos - from;
                var flat = new Vector3(to.X, 0f, to.Z);
                if (flat.LengthGd() > 11.0 || flat.LengthGd() < 0.3 || Math.Abs(to.Y) > 4.0)
                    continue;
                double ang = af.AngleTo(flat.Normalized());
                if (ang > GdMath.DegToRad(65.0))
                    continue;
                double sc = ang * 3.0 + flat.LengthGd() * 0.1;
                if (sc < bs)
                {
                    bs = sc;
                    tgt = q;
                }
            }
            Vector3 vel = af * 7.0f + GdVec.Up * 4.0f;
            if (tgt != null)
            {
                Vector3 to = tgt.Pos + GdVec.Up * 0.2f - from;
                double T = GdMath.Clamp(new Vector3(to.X, 0f, to.Z).LengthGd() / 8.0, 0.35, 1.1);
                float tf = (float)T;
                vel = new Vector3(to.X / tf, to.Y / tf, to.Z / tf) + GdVec.Up * 0.5f * 9.8f * tf;
            }
            var blob = Spawn("", from, 3.0, vel);
            blob.Lurker = pid;
            Splashes[pid] = Splashes.Get(pid, 0) + 1;
        }

        /// <summary>game.gd:2361-2372 on_splat (body null = not a player)</summary>
        public void OnSplat(LavaBody prop, LavaPlayer? body)
        {
            if (prop.Lurker == 0 || body == null)
                return;
            if (Toast.Has(body.PeerId))
                return;
            int by = prop.Lurker;
            Vector3 v = prop.LastV;
            Impulse(body, new Vector3(v.X, 0f, v.Z).Normalized() * 2.0f * (float)body.Mass);
            PkOff(body);
            LastHit[body.PeerId] = (by, Clock);
            SplashHits[by] = SplashHits.Get(by, 0) + 1;
        }

        /// <summary>game.gd:2375-2378 _last_perch_tick</summary>
        public void LastPerchTick(LavaPlayer p)
        {
            if (p.Ground != null && p.Pos.Y - 0.85 > LavaY + 0.15)
                LastPerch[p.PeerId] = p.Pos;
        }

        /// <summary>game.gd:2381-2404 _try_swap</summary>
        public int TrySwap(LavaPlayer victim)
        {
            int vid = victim.PeerId;
            var lh = LastHit.Get(vid, NoHit);
            int by = lh.By;
            if (by == 0 || by == vid || Clock - lh.T > SwapWindow || !Toast.Has(by) || SwapUsed.Has(by))
                return 0;
            var L = PlayersByPeer.Get(by, null!);
            if (L == null)
                return 0;
            SwapUsed[by] = true;
            Swaps[by] = Swaps.Get(by, 0) + 1;
            Toast.Remove(by);
            Unlurk(L);
            Vector3 at = LastPerch.Get(vid, victim.Pos);
            if (at.Y - 0.85 < LavaY + 0.1)
                at = DrySpotNear(at);
            Respawn(L, at + GdVec.Up * 0.1f);
            Fire[by] = true;
            ImmuneT[by] = Immune;
            Touch[by] = 0.0;
            Fx("fire", at, 1.0);
            Announce(GdFormat.F("SWAP! %s", PNameOf(by).ToUpperInvariant()), true);
            return by;
        }

        /// <summary>game.gd:2407-2419 _dry_spot_near</summary>
        public Vector3 DrySpotNear(Vector3 at)
        {
            Vector3 res = at;
            double bd = 1e9;
            int fl = LavaBuild.FloorOf(at.Y - 0.85);
            foreach (var q in Perches())
            {
                Vector3 tp = q.P;
                if (tp.Y < LavaY + 0.3 || LavaBuild.FloorOf(tp.Y) > fl)
                    continue;
                double d = new Vector2(tp.X - at.X, tp.Z - at.Z).LengthGd() + Math.Abs((double)tp.Y - at.Y) * 0.5;
                if (d < bd)
                {
                    bd = d;
                    res = tp + GdVec.Up * 0.9f;
                }
            }
            return res;
        }

        /// <summary>game.gd:2422-2457 _lurker_bot</summary>
        public LavaInput LurkerBot(LavaPlayer p, int pid, double t)
        {
            Vector3 pos = p.Pos;
            LavaPiece? tgt = null;
            int bn = -1;
            foreach (var pc in Pieces)
            {
                if (pc.Sink || !pc.Wet || pc.E.Dead)
                    continue;
                int n = 0;
                foreach (var q in Players())
                    if (!Toast.Has(q.PeerId) && ReferenceEquals(q.Ground, pc.E))
                        n += 1;
                int sc = n * 10 - (int)pc.E.Pos.DistanceTo(pos);
                if (sc > bn)
                {
                    bn = sc;
                    tgt = pc;
                }
            }
            Vector3 to = Vector3.Zero;
            if (tgt != null)
            {
                to = tgt.E.Pos - pos;
                to.Y = 0f;
            }
            Vector3 mv = to.LengthGd() > 0.4 ? to.Normalized() : new Vector3((float)Math.Sin(t + pid), 0f, (float)Math.Cos(t * 0.7 + pid)) * 0.3f;
            int b = to.LengthGd() < 1.2 && tgt != null ? 2 : 0;
            Vector3 aim = mv;
            if (SplashCdT.Get(pid, 0.0) <= 0.0 && Hash01(Math.Floor(t * 2.0) + pid) < 0.5)
            {
                LavaPlayer? near = null;
                double nd = 9.0;
                foreach (var q in Players())
                {
                    if (Toast.Has(q.PeerId))
                        continue;
                    double d = q.Pos.DistanceTo(pos);
                    if (d < nd)
                    {
                        nd = d;
                        near = q;
                    }
                }
                if (near != null && GdMath.FMod(t * 4.0 + pid, 2.0) < 1.0)
                {
                    aim = (near.Pos - pos).Normalized();
                    b |= 4;
                }
            }
            return new LavaInput { M = new Vector2(mv.X, mv.Z), A = aim.LengthGd() > 0.01 ? aim : GdVec.Forward, B = b };
        }

        /// <summary>game.gd:2834-2835 _hash01</summary>
        public static double Hash01(double a) => GdMath.FMod(Math.Abs(Math.Sin(a) * 43758.5453), 1.0);
    }
}
