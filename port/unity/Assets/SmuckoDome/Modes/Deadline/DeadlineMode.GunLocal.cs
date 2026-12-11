using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.WorldButtons;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Cards P4-DL-41/42 + the CoD layout (game.gd:5597-5680 local_input_bits, 6256-6775 the gun in my hands) on S-SHOOT:
    /// on the physics frame my trigger press is sampled, this client plays the shot (LocalShot: sound + tracer), kicks
    /// the camera (Recoil), predicts the hit marker from its own camera ray against the coworkers it draws (Hitmarker), and
    /// runs the server's gun timers itself (GunPredict: cooldown, magazine, staged reload, swap / raise, ADS, the input
    /// buffer) so it fires when the server will. The server skips my echo, tells me the real count when the trigger comes
    /// up (_c_refuse why 0) or a pull didn't fire (why 1-4: the shots past its count are cut), and about a shot I didn't
    /// predict (_c_fired: shown late, not never). Placeholder looks: a thin tracer box.
    /// </summary>
    public sealed partial class DeadlineMode
    {
        public readonly GunPredict Gp = new GunPredict();
        public readonly LocalShot LocalShot = new LocalShot();
        public readonly Recoil Rc = new Recoil();
        public readonly Hitmarker Hm = new Hitmarker { TicksOn = true };
        int _code = -1;
        List<int> _ring = new List<int>();
        double _swapUntil;
        bool _srvRl;
        readonly List<long> _rels = new List<long>();
        /// <summary>(labs) echoes of my own shots that reached me anyway (must stay 0), shots shown late, refusals.</summary>
        public int GfEcho, GfLate, GfRefused;
        /// <summary>(labs) [shot number, ray, WeaponFeel.DevOf offset] of my own predicted rays.</summary>
        public readonly List<(int N, int K, Vec2 Dev)> GfDev = new List<(int, int, Vec2)>();
        /// <summary>(labs) a headless lab client has no camera rig: its camera (origin, aim) comes from here.</summary>
        public Func<(Vec3 Co, Vec3 A)>? LabCam;
        /// <summary>(labs) how many frames from a press to its shot effects (0 = the same frame).</summary>
        public readonly List<int> GfDelays = new List<int>();
        int _pressFrame = -1;
        int _frameN;
        static readonly (int, string)[] Named = { (4, "fire"), (128, "reload"), (64, "swap"), (DeadlineTables.MeleeBit, "melee") };
        bool _lmbWas, _lmbEaten, _xEaten;

        int MyId => Game.Net.MyId;
        PlayerBody? Me() => PlayerOf(MyId) ?? (Game.PlayersByPeer.TryGetValue(MyId, out var p) ? p as PlayerBody : null);

        (Vec3 Co, Vec3 A)? Cam()
        {
            if (LabCam != null)
                return LabCam();
            var rig = Game.Rig;
            if (rig == null)
                return null;
            return (rig.CamPosition, rig.Aim());
        }

        public override (Vec3 O, Vec3 Dir)? LocalCam() => Cam() is var c && c != null ? (c.Value.Co, c.Value.A) : ((Vec3, Vec3)?)null;

        /// <summary>(labs) the client-side pick, as LocalHover.</summary>
        public string LabHover() => LocalHover();

        /// <summary>The button the crosshair is on (client-side pick: the press then belongs to the button).</summary>
        string LocalHover()
        {
            var me = Me();
            var c = Cam();
            if (me == null || c == null || !(Btns is WorldButtonsNode wb))
                return "";
            return wb.Pick(c.Value.Co, c.Value.A, me.Position);
        }

        /// <summary>game.gd:5597-5660 local_input_bits: the CoD layout (keyboard + mouse; the pad's RB melee / LB throw
        /// come with the device detection of S-UI). Out: 4 fire, 1024 ADS, 512 melee, 2048 frag, 2 grab, 64 swap, 128
        /// reload, 8 use, 16 sprint. Then my own gun on this frame.</summary>
        public override Buttons LocalInputBits(Buttons bIn)
        {
            int b = (int)bIn;
            var ctl = (Game as GameSession)?.Sampler?.Controls ?? LabControls;
            EnsureActions(ctl);
            bool voting = Voting();
            bool vote = ctl != null && ctl.Vote.IsPressed() && !voting;
            int grab = b & 256;
            if (SmuckoDome.Game.Input.InputDevices.UsingPad)
            {
                int rt = b & 2, rb = b & 4, lt = b & (32 | 64), lb = b & 16;
                b &= ~(2 | 4 | 16 | 32 | 64 | 256);
                if (rt != 0) b |= 4;
                if (rb != 0) b |= DeadlineTables.MeleeBit;
                if (lt != 0) b |= DeadlineTables.AdsBit;
                if (lb != 0) b |= DeadlineTables.NadeBit;
                if (_dlSprint != null && _dlSprint.IsPressed()) b |= 16;
                if (vote || (_dlSwap != null && _dlSwap.IsPressed())) b |= 64;
                if ((b & 128) == 0)
                    _xEaten = false;
                else if (_xEaten || LocalHover() != "" || ClDownedNear())
                {
                    _xEaten = true;   // (until X is let go: a revive that ends under your thumb doesn't reload either)
                    b &= ~128;
                }
            }
            else
            {
                int lmb = b & 2, rmb = b & 4;
                b &= ~(2 | 4 | 256);
                if (lmb != 0 && !_lmbWas)
                    _lmbEaten = LocalHover() != "";   // (a click on a button: the button system presses it)
                _lmbWas = lmb != 0;
                if (lmb != 0 && !_lmbEaten)
                    b |= 4;   // (a held trigger that sweeps over a button keeps firing)
                else if (lmb != 0)
                    grab = 1;   // (a click held on a button: the server's hold reads {grab} / {use} held)
                if (rmb != 0)
                    b |= DeadlineTables.AdsBit;
                if (vote || (_dlNade != null && _dlNade.IsPressed()))
                    b |= DeadlineTables.NadeBit;
                if (_dlGrab != null && _dlGrab.IsPressed())
                    grab = 1;
                if ((b & 128) == 0)
                    _xEaten = false;
                else if (_xEaten || LocalHover() != "")
                {
                    _xEaten = true;
                    b &= ~128;
                }
            }
            if (grab != 0)
                b |= 2;
            GunLocal(b);
            return (Buttons)b;
        }

        /// <summary>(tests) the controls a lab samples when the session has no sampler of its own.</summary>
        public SmuckoDome.Game.Input.GameControls? LabControls;
        UnityEngine.InputSystem.InputAction? _dlNade, _dlGrab, _dlSprint, _dlSwap;

        /// <summary>game.gd:5683-5703 _ensure_actions: the extra Deadline keys (G throws, F grabs, the left stick click sprints,
        /// D-pad right swaps), any device. Not in Settings > Controls.</summary>
        void EnsureActions(SmuckoDome.Game.Input.GameControls? c)
        {
            if (c == null || _dlNade != null)
                return;
            _dlNade = c.Extra("dl_nade", "<Keyboard>/g", null);
            _dlGrab = c.Extra("dl_grab", "<Keyboard>/f", null);
            _dlSprint = c.Extra("dl_sprint", null, "<Gamepad>/leftStickPress");
            _dlSwap = c.Extra("dl_swap", null, "<Gamepad>/dpad/right");
        }

        /// <summary>game.gd:5627-5628: {vote} is taken while an end-match vote, the pre-match screen or practice runs.</summary>
        /// <summary>(labs) an end-match vote is running (deadline_pad sets hud._endvote_on itself).</summary>
        public bool LabVoting;

        bool Voting()
        {
            if (LabVoting)
                return true;
            if (!(Game is GameSession gs))
                return false;
            if (gs.State == "intro" || SmuckoDome.Game.UI.EndVoteModel.From(gs.LastHud).On)
                return true;
            var pv = gs.PrematchView;
            return pv != null && pv.H.TryGetValue("practice", out var pr) && pr is bool pb && pb;
        }

        /// <summary>game.gd:5711-5722 _cl_downed_near: a downed coworker (player) within revive reach of me.</summary>
        bool ClDownedNear()
        {
            var me = PlayerOf(MyId);
            if (me == null || View == null)
                return false;
            foreach (var kv in View.P)
            {
                var o = kv.Value;
                if (kv.Key == MyId || o.Count < 4 || Convert.ToInt32(o[3]) != (int)DlSt.Down)
                    continue;
                var q = PlayerOf(kv.Key);
                if (q != null && Vec3.Distance(q.Position, me.Position) < DeadlineTables.ReviveR)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:5706-5707 button_actions: on a pad only X presses a button (RT is the trigger).</summary>
        public override Buttons ButtonActions() => SmuckoDome.Game.Input.InputDevices.UsingPad ? Buttons.Use : Buttons.Grab | Buttons.Use;

        public static string WName(int code) => code >= 0 ? DeadlineTables.WKeys[code % 100] : "";

        /// <summary>game.gd:6315-6455 _gun_local(b): the trigger, the reload, the swap and ADS, on this frame.</summary>
        public void GunLocal(int b)
        {
            if (Game.IsServer && !Game.Net.HasLocalPlayer)
                return;
            _frameN++;
            var me = DeadlineText.Me(View);
            var body = Me();
            if (me.Count < 14 || body == null)
                return;
            const double dt = 1.0 / 60.0;
            if ((Gp.Prev & 4) != 0 && (b & 4) == 0)
            {
                _rels.Add(LocalShot.Usec());
                if (_rels.Count > 8)
                    _rels.RemoveAt(0);
            }
            int pressed = Gp.Edges(b, dt, Named);
            int st = Convert.ToInt32(me[3]);
            if (st != (int)DlSt.Up && st != (int)DlSt.Down)
            {
                Gp.Rl = 0.0;
                Gp.Ads = 0.0;
                return;
            }
            if ((pressed & 4) != 0)
                _pressFrame = _frameN;
            int code = _code >= 0 ? _code : ((int[])me[13])[0];
            if (st == (int)DlSt.Down)
                code = 0;
            string wname = WName(code);
            var spec = DeadlineTables.Weapons.Get(wname, DeadlineTables.Weapons["P9 PISTOL"]);
            bool carrying = body.GrabTarget != null;
            bool knocked = body.Knocked > 0 && st == (int)DlSt.Up;
            bool adsOn = (b & DeadlineTables.AdsBit) != 0 && st == (int)DlSt.Up && !knocked && !carrying;
            Gp.AdsStep(adsOn, WeaponFeel.Deadline, wname, dt);
            bool moving = body.Velocity.Length() > 0.3f;
            Gp.SprintStep((b & 4) != 0, (b & 16) != 0, moving, adsOn, st != (int)DlSt.Up || carrying, WeaponFeel.Deadline, wname);
            Gp.BloomStep(dt);
            // swap
            if (Gp.Want("swap") && st == (int)DlSt.Up && !carrying && _ring.Count > 1)
            {
                Gp.Take("swap");
                _ring.Add(_ring[0]);
                _ring.RemoveAt(0);
                _code = _ring[0];
                Gp.Mag = -1;
                Gp.Res = -1;
                Gp.StopReload();
                Gp.Cd = Math.Max(Gp.Cd, WeaponFeel.Cls(WeaponFeel.Deadline, WName(_code)).Swap);
                _swapUntil = Gp.T + 0.75;
                return;
            }
            if (Gp.Want("melee") && st == (int)DlSt.Up && Gp.Cd <= 0.0)
            {
                Gp.Take("melee");
                if (MeleeNear(body))
                {
                    Gp.StopReload();
                    Gp.Cd = 0.45;
                }
            }
            // reload (staged)
            if (Gp.Reloading)
            {
                if (Gp.ReloadStep(dt))
                {
                    Gp.MagIn(FullMag(code));
                    LocalShot.End();
                    LocalShot.Sound("dl_reload_done", 0.6);
                }
            }
            else if (Gp.Want("reload") && CanReload(code, spec))
            {
                Gp.Take("reload");
                StartReload(wname, me);
            }
            // the trigger
            string kind = spec.Kind;
            bool fresh = (pressed & 4) != 0 || Gp.Want("fire");
            bool srvRl = _srvRl && Gp.T - Gp.RlEnd > 0.7 && !Gp.Reloading;
            if (!(((b & 4) != 0) || fresh) || Gp.Cd > 0.0 || Gp.Raise > 0.0 || knocked || carrying)
                return;
            Gp.Take("fire");
            if (fresh && st == (int)DlSt.Up && MeleeNear(body))
            {
                Gp.StopReload();
                Gp.Cd = 0.45;
                return;
            }
            if (Gp.Reloading || srvRl)
                return;
            if (st == (int)DlSt.Up && (kind == "nade" || kind == "fax" || kind == "trophy") && !fresh)
                return;
            if (Gp.Mag == 0)
            {
                if (fresh && st == (int)DlSt.Up)
                {
                    LocalShot.End();
                    LocalShot.Sound("dl_dryfire", 0.55);
                }
                if (Gp.Res != 0 && CanReload(code, spec))
                    StartReload(wname, me);
                else
                    Gp.Cd = st == (int)DlSt.Up ? 0.4 : 0.3;
                return;
            }
            var perks = DeadlineWire.PerkList(Convert.ToInt32(me[5]));
            double cd = spec.Cd * (perks.Contains("TRIGGER TONIC") && st == (int)DlSt.Up ? 0.77 : 1.0);
            if (st == (int)DlSt.Down)
            {
                cd = DeadlineTables.Weapons["P9 PISTOL"].Cd;
                kind = "line";
            }
            if (Array.IndexOf(DeadlineTables.LocalKinds, kind) >= 0)
                Shoot(body, wname, code, spec, kind, cd);
            else
                Gp.TakeShot(cd, 1, 0, 0);
        }

        static int FullMag(int code) => DeadlineRules.MagOf(new DlWeapon { W = WName(Math.Max(0, code)), Up = code >= 100 });

        bool CanReload(int code, WeaponSpec spec) => spec.Rl > 0.0 && Gp.Res != 0 && (Gp.Mag < 0 || Gp.Mag < FullMag(code));

        void StartReload(string wname, List<object> me)
        {
            double total = DeadlineTables.Weapons[wname].Rl * (DeadlineWire.PerkList(Convert.ToInt32(me[5])).Contains("QUICKDRAW RYE") ? 0.5 : 1.0);
            Gp.StartReload(WeaponFeel.Deadline, wname, total, Rtt.Mine);
            LocalShot.End();
            LocalShot.Sound("dl_reload_start", 0.7);
        }

        /// <summary>game.gd:6473-6540 _gf_shoot: one shot of mine, right now.</summary>
        void Shoot(PlayerBody body, string wname, int code, WeaponSpec spec, string kind, double cd)
        {
            var cam = Cam();
            if (cam == null)
                return;
            bool up = code >= 100;
            int mag = Gp.Mag;
            int rounds = 1;
            if (kind == "burst")
                rounds = mag > 0 ? 1 + Math.Min(2, Math.Max(0, mag - 1)) : 3;
            int sn = LocalShot.Begin();
            var (co, a) = cam.Value;
            a = a.Normalized();
            var flat = new Vec3(a.X, 0, a.Z).Normalized();
            var mz = body.Position + new Vec3(0, 0.35f, 0) + flat * 0.45f;
            var v = body.Velocity;
            double spread = kind == "pellets" ? GdMath.Lerp(0.1, 0.06, Gp.Ads) : WeaponFeel.DlSpread(wname, Gp.Ads, new Vec2(v.X, v.Z).Length(), Math.Abs(v.Y) > 2.5, Gp.Bloom);
            int rays = rounds;
            double reach = spec.Rng ?? 26.0;
            if (kind == "pellets")
            {
                rays = (spec.Pellets ?? 6) * (up ? 2 : 1);
                reach = 11.0;
            }
            else if (kind == "rocket")
                reach = 30.0;
            else if (wname == "KR-45 SMG" && up)
                rays = 2;
            int vis = kind == "coffee" ? 2 : (kind == "rocket" ? 3 : 0);
            bool hit = false;
            var drawn = ClDrawnZeds();
            for (int k = 0; k < rays; k++)
            {
                double sp = spread + (kind == "burst" ? 0.012 * k : 0.0) + (rays == 2 && kind == "line" ? 0.05 : 0.0);
                var wa = ShotGeom.Wobble(a, sp, WeaponFeel.ShotRng(MyId, sn, k));
                if (Lab != "")
                {
                    GfDev.Add((sn, k, WeaponFeel.DevOf(a, wa)));
                    if (GfDev.Count > 128)
                        GfDev.RemoveAt(0);
                }
                var (end, on) = GfRay(co, wa, mz, reach, drawn);
                hit |= on;
                LocalShot.Track(Tracer(mz, end, vis, 0.2), "tracer", 0.2);
            }
            if (DeadlineTables.GunSfxTable.TryGetValue(wname, out var sfx))
                LocalShot.Sound(sfx.Event, sfx.Size * (up ? 1.25 : 1.0), sfx.Pitch * (up ? 0.85 : 1.0));
            LocalShot.End();
            if (_pressFrame >= 0)
            {
                GfDelays.Add(_frameN - _pressFrame);
                _pressFrame = -1;
            }
            if (hit)
                Hm.Predict(Hitmarker.WindowFor(Rtt.Mine));
            Hm.Pulse();
            Rc.Shot(Game.Rig, WeaponFeel.Deadline, wname, ClNow(), GdMath.Lerp(1.0, WeaponFeel.AdsRecoil, Gp.Ads));
            Gp.TakeShot(cd, rounds, WeaponFeel.DlBloomAdd(wname), WeaponFeel.DlSpreadK.BloomMax);
        }

        /// <summary>game.gd:6625-6645 _gf_ray: my camera ray as the server's _cam_shot runs it: (end, a coworker on it?).</summary>
        (Vec3 End, bool On) GfRay(Vec3 co, Vec3 a, Vec3 mz, double reach, List<DlZed> drawn)
        {
            double t0 = Math.Max(0.0, (mz - co).Dot(a) - 0.2);
            double wall = t0 + reach;
            if (WorldRay(co + a * (float)t0, co + a * (float)wall, true) is DlRayHit h)
                wall = co.DistanceTo(h.Pos);
            wall = Math.Min(wall, DeadlineHits.CeilClip(co, a, t0, wall));
            double best = wall;
            bool on = false;
            foreach (var d in drawn)
                if (DeadlineHits.RayZombie(co, a, d) is ZedHit zr && zr.T >= t0 && zr.T < best)
                {
                    best = zr.T;
                    on = true;
                }
            return (co + a * (float)best, on);
        }

        /// <summary>game.gd:6650-6660 _gf_melee_near: a drawn coworker within shove reach in front of me.</summary>
        bool MeleeNear(PlayerBody body)
        {
            var o = body.Position;
            var cam = Cam();
            var a = cam?.A ?? new Vec3(0, 0, -1);
            var f = new Vec2(a.X, a.Z).Normalized();
            foreach (var d in ClDrawnZeds())
            {
                var rel = new Vec2((float)(d.X - o.X), (float)(d.Z - o.Z));
                double dist = rel.Length();
                if (dist < 1.35 + d.R && dist > 0.01 && f.AngleTo(rel / (float)dist) < GdMath.DegToRad(70.0))
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:6558-6590 _gf_reconcile: the state packet's weapon / magazine where mine can't be better.</summary>
        void GfReconcileOnState()
        {
            var me = DeadlineText.Me(View);
            if (me.Count < 14)
                return;
            var codes = (int[])me[13];
            var ring = new List<int>();
            foreach (int c in codes)
                if (c >= 0)
                    ring.Add(c);
            if (Gp.T < _swapUntil && ring.Count > 0 && ring[0] != _code)
                return;
            _ring = ring;
            int realMag = Convert.ToInt32(me[7]);
            int realRes = Convert.ToInt32(me[11]);
            _srvRl = (bool)me[12];
            if (codes[0] != _code)
            {
                _code = codes[0];
                Gp.Mag = realMag;
                Gp.Res = realRes;
                Gp.Rl = 0.0;
                return;
            }
            bool quiet = Gp.T - Gp.Bt > 0.45 && !Gp.Reloading;
            if (Gp.Mag < 0 || realMag < Gp.Mag || quiet)
                Gp.Mag = realMag;
            else
            {
                int fly = Gp.InFlight(Rtt.Mine);
                if (realMag > Gp.Mag + fly)
                    Gp.Mag = realMag - fly;
            }
            if (Gp.Res < 0 || quiet)
                Gp.Res = realRes;
            if (!(bool)me[12] && Gp.Reloading && Gp.T > Gp.RlSeenBy && !Gp.RlInDone)
                Gp.StopReload();
        }

        /// <summary>game.gd:4255-4259 _c_mark: the server's word on my hit.</summary>
        void GfMark(int k) => Hm.Confirm(Math.Clamp(k, 1, 4));

        /// <summary>game.gd:6662-6690 _c_refuse.</summary>
        void GfRefuse(int why, int mag, int fired)
        {
            int cut = 0;
            if (why == 0)
            {
                long lim = LocalShot.Usec() - (long)(Math.Max(0.012, Rtt.Mine * 0.3) * 1e6);
                long at = 0;
                foreach (long r in _rels)
                    if (r <= lim)
                        at = r;
                if (at > 0)
                    cut = LocalShot.RefuseAt(fired, at);
            }
            else
            {
                GfRefused++;
                cut = LocalShot.Refuse(fired, 0.0);
                Gp.Mag = mag;
            }
            if (cut > 0)
                Hm.CancelPending();
            if (why == 2)
                _srvRl = true;
        }

        /// <summary>game.gd:6695-6705 _c_fired: a shot of mine I didn't predict, shown late.</summary>
        void GfFired(int n, Vec3 to, int vis)
        {
            if (n <= LocalShot.N)
                return;
            LocalShot.N = n;
            GfLate++;
            var me = Me();
            var cam = Cam();
            if (me != null && cam != null)
                Tracer(me.Position + new Vec3(0, 0.35f, 0), to, vis);
        }

        /// <summary>game.gd:6708-6719 _c_hurt.</summary>
        void GfHurt(Vec3 from)
        {
            Hm.Hurt(from);
            var me = Me();
            if (me != null)
                Rc.Nudge(Game.Rig, me.Position, from);
        }

        /// <summary>game.gd:4425-4432 (labs) an echo of mine arrived: a gun sound at my own gun.</summary>
        void GunEchoCheck(string ev, Vec3 pos)
        {
            if (Game.IsServer || !ev.StartsWith("dl_", StringComparison.Ordinal))
                return;
            bool gun = ev.StartsWith("dl_reload", StringComparison.Ordinal) || ev == "dl_dryfire";
            if (!gun)
                foreach (var kv in DeadlineTables.GunSfxTable)
                    if (kv.Value.Event == ev)
                        gun = true;
            var me = Me();
            if (gun && me != null && me.Position.DistanceTo(pos) < 2.0f)
                GfEcho++;
        }

        /// <summary>game.gd:6722-6745 _gun_frame: recoil recovery and the nudge, the crosshair's spread ticks.</summary>
        void GunFrame(double dt)
        {
            Rc.Tick(Game.Rig, dt, ClNow());
            Hm.SpreadPx = WeaponFeel.DlSpread(WName(Math.Max(0, _code)), Gp.Ads, 0, false, Gp.Bloom) / Math.Tan(GdMath.DegToRad(31.0)) * UnityEngine.Screen.height * 0.5;
            Hm.Dim = Gp.Reloading || Gp.Raise > 0.0 || Gp.Cd > 0.3;
        }
    }
}
