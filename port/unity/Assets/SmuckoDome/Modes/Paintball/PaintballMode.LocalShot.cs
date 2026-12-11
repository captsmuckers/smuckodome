using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Card P4-PB-17 on S-SHOOT: paintball.gd:2488-2819, the marker in my hands. On the physics frame my trigger press is
    /// read (LocalInputBits), this client paints its own shot (LocalShot: the pop, the ball from the muzzle down my own
    /// seeded cone), kicks the camera (Recoil), predicts the hit marker from its own camera ray against the bodies it
    /// draws (Hitmarker), and runs the server's timers itself (cooldown that may dip a tick below 0 as the server's does,
    /// magazine, staged reload, the raise after a sprint, the ADS blend, the input buffer) so it fires when the server
    /// will. The server skips my echo (Core DecodeTracers: look 2), tells me the real count when the trigger comes up
    /// (_c_refuse why 0) or a pull didn't fire (why 1 knocked, 2 reloading, 4 empty: the shots past its count are cut).
    /// </summary>
    public sealed partial class PaintballMode
    {
        /// <summary>paintball.gd:2551 _g: the predicted marker state.</summary>
        public sealed class GunState
        {
            public double T, Cd, Ads, Bloom, Bt = -9.0, NoSprint = -9.0, Raise, Rl, RlIn, RlEnd = -9.0, RlSeenBy, AnimT = -9.0;
            public bool Run, RlInDone = true, SrvRl;
            public int Prev, Res;
            public string W = "";
            public bool HasAds;
            public readonly GdDict<string, double> Buf = new GdDict<string, double>();
            public readonly List<long> Fly = new List<long>();
            public readonly List<long> Rels = new List<long>();
        }

        public readonly GunState G = new GunState();
        public readonly LocalShot Ls = new LocalShot();
        public readonly Recoil Rc = new Recoil();
        public readonly Hitmarker Hm = new Hitmarker();
        /// <summary>(labs) shots the server fired that I hadn't drawn (shown late), refusals, my own predicted deviations,
        /// press-to-shot frames, empty clicks.</summary>
        public int GfRefused;
        public readonly List<(int N, int K, Vec2 Dev)> GfDev = new List<(int, int, Vec2)>();
        public readonly List<int> GfDelays = new List<int>();
        int _pressFrame = -1, _frameN;
        /// <summary>(labs) a lab client has no camera rig: its camera (origin, aim) comes from here.</summary>
        public Func<(Vec3 Co, Vec3 A)>? LabCam;
        /// <summary>paintball.gd:212-213 pose_b: buttons a screenshot pose / lab holds down.</summary>
        public int PoseB;
        bool _gfReady;

        long NowMs() => (long)(UnityEngine.Time.realtimeSinceStartupAsDouble * 1000.0);

        /// <summary>paintball.gd:2563-2570 _gf_ready: the marker sounds go to the tally (and audio when S-AUD hooks it).</summary>
        void GfReady()
        {
            if (_gfReady)
                return;
            _gfReady = true;
            Hm.SoundCb = kind => Hear(kind == Hitmarker.Head ? "pnt_head" : kind == Hitmarker.Kill || kind == Hitmarker.HeadKill ? "pnt_confirm" : "pnt_hit");
            Ls.SoundSink = (ev, vol, pitch) =>
            {
                Heard[ev] = (Heard.TryGetValue(ev, out var n) ? n : 0) + 1;
                return SmuckoDome.Game.Audio.AudioSystem.UiStop(ev, vol, pitch);   // (mine: flat, cut if the server refuses)
            };
        }

        partial void MyRttImpl(ref double rtt) => rtt = Game.IsServer ? 0.0 : Rtt.Mine;

        (Vec3 Co, Vec3 A)? Cam()
        {
            if (LabCam != null)
                return LabCam();
            var rig = Game.Rig;
            if (rig == null)
                return null;
            return (rig.CamPosition, rig.Aim());
        }

        /// <summary>paintball.gd:2582-2584 local_input_bits.</summary>
        public override Buttons LocalInputBits(Buttons b)
        {
            PbLocal((int)b | PoseB);
            return b;
        }

        /// <summary>paintball.gd:2595-2683 _pb_local: one physics frame of my marker.</summary>
        public void PbLocal(int b)
        {
            if ((Game.IsServer && Game.Roster.Dedicated) || Map == null)
                return;
            _frameN++;
            var me = MyBody();
            int my = Game.Net.MyId;
            if (me == null || !C.St.Has(my) || (C.St[my].Fl & 1) != 0)
            {
                G.HasAds = false;
                return;
            }
            GfReady();
            var st = C.St[my];
            var g = G;
            const double dt = 1.0 / 60.0;
            g.T += dt;
            double t = g.T;
            int pressed = b & ~g.Prev;
            if ((g.Prev & 2) != 0 && (b & 2) == 0)
            {
                g.Rels.Add(Ls.Usec());
                if (g.Rels.Count > 8)
                    g.Rels.RemoveAt(0);
            }
            g.Prev = b;
            string wid = Guns.Ids[st.W];
            if (wid != g.W)   // (a new weapon: its magazine, from the state)
            {
                g.W = wid;
                C.PredMag = st.Mag;
                g.Res = st.Res;
                g.Rl = 0.0;
            }
            var wd = Guns.W(wid);
            if (C.PredMag < 0)
            {
                C.PredMag = st.Mag;
                g.Res = st.Res;
            }
            bool knocked = me.Knocked > 0.0;
            if ((pressed & 2) != 0)
            {
                g.Buf["fire"] = t;
                _pressFrame = _frameN;
            }
            if ((pressed & 128) != 0)
                g.Buf["reload"] = t;
            g.Cd = Math.Max(-dt, g.Cd - dt);
            bool adsOn = (b & (4 | 64)) != 0 && !knocked;
            g.Ads = WeaponFeel.AdsStep(g.Ads, adsOn, WeaponFeel.Paintball, wid, dt);
            g.HasAds = true;
            C.G["ads"] = g.Ads;
            if (t - g.Bt > Guns.BloomHold)
                g.Bloom = Math.Max(0.0, g.Bloom - Guns.BloomDecay * dt);
            C.G["bloom"] = g.Bloom;
            // the run, as the server's
            if ((b & 2) != 0)
                g.NoSprint = t + 0.35;
            var inp = Game.Inputs.TryGetValue(my, out var fi) ? fi.Move : Vec2.Zero;
            bool run = (b & 16) != 0 && (inp.Length() > 0.3f || me.Velocity.Length() > 1.0f) && !adsOn && (b & 256) == 0 && t >= g.NoSprint;
            if (g.Run && !run)
                g.Raise = Math.Max(g.Raise, WeaponFeel.Cls(WeaponFeel.Paintball, wid).Raise);
            else if (run && !g.Run && g.Rl > 0.0)
                g.Rl = 0.0;
            g.Run = run;
            g.Raise = Math.Max(0.0, g.Raise - dt);
            // the reload (staged: the paint counts when the hopper goes back on)
            if (g.Rl > 0.0)
            {
                g.Rl -= dt;
                if (!g.RlInDone && wd.Reload - g.Rl >= g.RlIn)
                {
                    g.RlInDone = true;
                    int take = Math.Min(wd.Mag - C.PredMag, g.Res);
                    C.PredMag += Math.Max(0, take);
                    g.Res -= Math.Max(0, take);
                    Ls.End();
                    Ls.Sound("pnt_reload_done", 0.8);
                }
                if (g.Rl <= 0.0)
                {
                    g.Rl = 0.0;
                    g.RlEnd = t;
                }
            }
            else if (g.Res > 0 && C.PredMag < wd.Mag && ((g.Buf.Has("reload") && t - g.Buf["reload"] <= WeaponFeel.BufferT) || C.PredMag == 0))
            {
                g.Buf.Remove("reload");
                g.Rl = wd.Reload;
                g.RlIn = WeaponFeel.ReloadPlanFor(WeaponFeel.Paintball, wid, wd.Reload).In;
                g.RlInDone = false;
                g.RlSeenBy = t + 0.5 + MyRtt();
                g.AnimT = NowMs() * 0.001;
                Ls.End();
                Ls.Sound("pnt_reload", 0.8);
            }
            // the trigger
            bool fresh = g.Buf.Has("fire") && t - g.Buf["fire"] <= WeaponFeel.BufferT;
            if (!((b & 2) != 0 || fresh) || g.Cd > 0.0 || g.Raise > 0.0)
                return;
            bool reloading = g.Rl > 0.0 || (g.SrvRl && t - g.RlEnd > 0.6);
            if (reloading || knocked)
            {
                g.Buf.Remove("fire");
                return;
            }
            if (C.PredMag > 0)
            {
                g.Buf.Remove("fire");
                g.Cd += wd.Cd;
                C.PredMag -= 1;
                g.Fly.Add(NowMs());
                if (g.Fly.Count > 24)
                    g.Fly.RemoveAt(0);
                PbShoot(me, st, wid, wd, t);
            }
            else if (g.Res <= 0)
            {
                g.Buf.Remove("fire");
                g.Cd = 0.4;
                Ls.End();
                Ls.Sound("pnt_empty", 0.7);
            }
        }

        /// <summary>paintball.gd:2687-2693 _pb_in_flight: balls of mine on their way (a state can't show them yet).</summary>
        int PbInFlight()
        {
            long lim = NowMs() - (long)((MyRtt() + 0.05) * 1000.0);
            int n = 0;
            foreach (long ms in G.Fly)
                if (ms > lim) n++;
            return n;
        }

        /// <summary>paintball.gd:2698-2768 _pb_shoot: the same two rays as the server's shoot() against what I draw.</summary>
        void PbShoot(PlayerBody me, PbSt st, string wid, GunStats wd, double t)
        {
            var g = G;
            var cam = Cam();
            if (cam == null)
                return;
            int sn = Ls.Begin();
            var (co, aim) = cam.Value;
            aim = aim.Normalized();
            var vel = me.Velocity;
            double hs = new Vec2(vel.X, vel.Z).Length();
            bool crouch = (g.Prev & 256) != 0 || (st.Fl & 16) != 0;
            double spreadDeg = Guns.Spread(wid, g.Ads, crouch, hs, Math.Abs(vel.Y) > 2.5, g.Run, g.Bloom);
            var f = new Vec3(aim.X, 0, aim.Z).Normalized();
            var muzzle = me.Position + Vec3.UnitY * 0.35f + f * 0.45f + f.Cross(Vec3.UnitY) * 0.28f;
            var rids = new List<int>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid) rids.Add(pb.Eid);
            bool hit = false;
            int widx = Array.IndexOf(Guns.Ids, wid);
            int my = Game.Net.MyId;
            for (int k = 0; k < wd.Pellets; k++)
            {
                var d = Guns.Cone(aim, spreadDeg, WeaponFeel.ShotRng(my, sn, k));   // (the server rolls the same: Shoot)
                if (Lab != "")
                {
                    GfDev.Add((sn, k, WeaponFeel.DevOf(aim, d)));
                    if (GfDev.Count > 128)
                        GfDev.RemoveAt(0);
                }
                if (C.ClWind != Vec3.Zero)
                    d = Vec3.Normalize(d + C.ClWind * 0.004f);
                float skip = Math.Max(0f, (me.Position - co).Dot(d) - 0.6f);
                var c0 = co + d * skip;
                var c1 = co + d * (float)wd.Range;
                var wh = Game.Physics.Ray(c0, c1, 1u, rids);
                var target = wh is RayHit w0 ? w0.Position : c1;
                double bestT = wh == null ? 1.0 : c0.DistanceTo(target) / c0.DistanceTo(c1);
                bool on = false;
                foreach (var kv in Game.PlayersByPeer)
                {
                    if (!(kv.Value is PlayerBody q) || !q.Valid || q == me || ClTeam(q) == ClTeam(me) || ClTeam(q) < 0)
                        continue;
                    if (!C.St.Has(q.PeerId) || (C.St[q.PeerId].Fl & 1) != 0)
                        continue;
                    var h = ShotGeom.CapsuleHit(c0, c1, q.Position, q.Up, (C.St[q.PeerId].Fl & 4) != 0, ClTeam(q) < 2 && C.ClHeads[ClTeam(q)]);
                    if (h is BodyHit bh && bh.T < bestT)
                    {
                        bestT = bh.T;
                        target = bh.P;
                        on = true;
                    }
                }
                hit |= on;
                var n = wh is RayHit wn ? wn.Normal : Vec3.UnitY;
                var fl = StartTracer(muzzle, target, n, Math.Clamp(ClTeam(me), 0, 1), widx, 0, null, wh == null && !on, 1);
                Ls.Track(fl?.Ball, "tracer", fl?.Life ?? 0.2);
                Ls.Track(fl?.Streak, "streak", fl?.Life ?? 0.2);
            }
            Ls.Track(null, "flash", 0.1);
            Ls.Sound(FireSfx[Math.Clamp(widx, 0, 2)], 0.95);
            Ls.End();
            if (_pressFrame >= 0)
            {
                GfDelays.Add(_frameN - _pressFrame);
                _pressFrame = -1;
            }
            if (hit)
                Hm.Predict(Hitmarker.WindowFor(MyRtt()));
            Hm.Pulse();
            Rc.Shot(Game.Rig, WeaponFeel.Paintball, wid, NowMs() * 0.001, GdMath.Lerp(1.0, WeaponFeel.AdsRecoil, g.Ads));
            g.Bloom = Math.Min(wd.BloomMax, g.Bloom + wd.Bloom);
            g.Bt = t;
            C.LastLocalShot = NowMs() * 0.001;
            UiShotT = UnityEngine.Time.realtimeSinceStartupAsDouble;
        }

        /// <summary>paintball.gd:1995-2018 _on_my_state's magazine half: the server's count wins unless my own shots /
        /// reload are newer. Returns whether my own reload already played its sounds.</summary>
        partial void PredictMyStateImpl(PbSt mine, ref bool mineRl)
        {
            double now = NowMs() * 0.001;
            int real = mine.Mag;
            bool rl = (mine.Fl & 2) != 0;
            var g = G;
            bool localRl = g.Rl > 0.0 || g.T - g.RlEnd < 0.5;
            bool quiet = now - C.LastLocalShot > 0.45 && !localRl;
            g.SrvRl = rl;
            if (C.PredMag < 0 || quiet || (real < C.PredMag && !localRl))
            {
                C.PredMag = real;
                g.Res = mine.Res;
            }
            else
            {
                int fly = PbInFlight();
                if (real > C.PredMag + fly)
                {
                    C.PredMag = real - fly;
                    g.Res = mine.Res;
                }
            }
            if (!rl && g.Rl > 0.0 && g.T > g.RlSeenBy && !g.RlInDone)
                g.Rl = 0.0;   // (a reload of mine the server never started)
            mineRl = now - g.AnimT < 2.5 + MyRtt();
        }

        /// <summary>paintball.gd:2072-2083 _c_hm: the server's word on my hit.</summary>
        partial void ShotConfirmImpl(int dmg, bool head, bool kill, Vec3 at)
        {
            GfReady();
            UiHitMark(dmg, head, kill, at);
            Hm.Confirm(kill && head ? Hitmarker.HeadKill : kill ? Hitmarker.Kill : head ? Hitmarker.Head : Hitmarker.Hit);
        }

        /// <summary>paintball.gd:2087-2099 _c_hurt.</summary>
        partial void ShotHurtImpl(Vec3 from, int dmg)
        {
            GfReady();
            UiHurt(from, dmg);
            Hm.Hurt(from);
            var me = MyBody();
            if (me != null)
                Rc.Nudge(Game.Rig, me.Position, from);
        }

        /// <summary>paintball.gd:2791-2817 _c_refuse.</summary>
        /// <summary>(labs) the last refusal's reason (1 knocked, 2 reloading, 4 empty).</summary>
        public int LastRefuseWhy = -1;

        partial void ShotRefusedImpl(PbRefuseMsg rf)
        {
            GfReady();
            if (rf.Why != 0)
                LastRefuseWhy = rf.Why;
            int cut = 0;
            if (rf.Why == 0)
            {
                // (the release it answers is at least a few frames old; a fresher one it can't have seen yet)
                long lim = Ls.Usec() - (long)(Math.Max(0.012, MyRtt() * 0.3) * 1e6);
                long at = 0;
                foreach (long r in G.Rels)
                    if (r <= lim)
                        at = r;
                if (at > 0)
                    cut = Ls.RefuseAt(rf.Fired, at);
            }
            else
            {
                GfRefused++;
                cut = Ls.Refuse(rf.Fired, 0.0);
                C.PredMag = rf.Mag;
                if (rf.Res >= 0)
                    G.Res = rf.Res;
                if (rf.Why == 2)
                    G.SrvRl = true;
            }
            if (cut > 0)
                Hm.CancelPending();
        }

        /// <summary>paintball.gd:2488-2513 _local_shooter: the shoulder camera, the zoom, recoil recovery, the marker.</summary>
        void LocalShooter(double dt)
        {
            Ls.Tick();
            Hm.Tick();
            var rig = Game.Rig as CameraRig;
            var me = MyBody();
            int my = Game.Net.MyId;
            bool alive = me != null && C.St.Has(my) && (C.St[my].Fl & 1) == 0;
            if (rig == null)
                return;
            if (!alive)
            {
                rig.Shoulder = Vec2.Zero;
                rig.Zoom = 0.0;
                return;
            }
            var wd = Guns.W(Guns.Ids[C.St[my].W]);
            rig.Shoulder = new Vec2(0.62f, 0.12f);
            rig.ZoomFov = wd.Zoom;
            rig.Zoom = G.Ads;
            Rc.Tick(rig, dt, NowMs() * 0.001);
        }
    }
}
