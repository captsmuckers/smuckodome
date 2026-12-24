using System;
using System.Collections.Generic;
using Vec2 = System.Numerics.Vector2;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-27 (part): the client side every frame (kart_race.gd:441-530 _process): each kart's engine loop (pitch
    /// follows its speed, a rev on the grid) and tyre squeal (drifting or sliding), from the snapshot flags (bits 1-3 drift
    /// tier, 32 boosting, 64 airborne). The drift smoke and sparks, boost flames, grass dust and speed lines (:533-658) wait
    /// for S-FX: the spark bursts the server sends are counted (<see cref="SparkBursts"/>) and the flags carry everything
    /// the effects will read.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>Every kart's engine and tyres, in dB under what Godot had (the owner, 2026-12-21: "the kart sounds volume is too loud,
        /// the rest of the sounds seemed fine"; -9 is a bit over half as loud).</summary>
        public const double KartDb = -9.0;

        sealed class EngineLoop
        {
            public AudioSource? E, S;
            public Vec3 P;
            public double V, Slip, Rev;
        }

        readonly Dictionary<int, EngineLoop> _eng = new Dictionary<int, EngineLoop>();
        readonly List<int> _gone = new List<int>();
        /// <summary>(tests) spark / flame bursts this peer was sent (kart_race.gd _c_sparks).</summary>
        public int SparkBursts;

        void OnSparks(KartSparksMsg m)
        {
            Bump("sparks");
            SparkBursts += 1;   // (the burst itself: S-FX)
        }

        void ClientCleanup()
        {
            _eng.Clear();
            VoiceCleanup();
            WarmCleanup();
            Blind(false);
            ItemsView?.Dispose();
            ItemsView = null;
            if (_shaken != null)
                _shaken.ShakeOffset = Vector2.zero;   // (the rig outlives the mode)
            _shaken = null;
            FeelCleanup();
        }

        /// <summary>kart_race.gd:441-517 _process (the sound half) and the net lab's client frame.</summary>
        /// <summary>Kart's own controls (Settings > Controls): the stick only steers; gas, brake, drift and items are buttons. The stick pulled
        /// back as the item goes: behind me (the gas stays on).</summary>
        public override void LocalDrive(SmuckoDome.Game.Input.GameControls.Driving d, ref Vec2 raw, ref int bits)
        {
            raw = Drive(d.Steer, d.Gas, d.Brake, d.Drift, d.Item, d.Back, ref bits);
            if (SmuckoDome.Game.UI.UserSettings.SteerHelp)
                bits |= KartHelp.Bit;   // (every tick says so: Settings changes it in the middle of a race)
            _rearTill = d.Rear ? Time.unscaledTime + 0.12f : 0f;   // (a menu over the race: nobody's holding it)
        }
        float _rearTill;
        bool _rear;

        /// <summary>What's sent for them (KartRace.CtlFrom reads it back).</summary>
        public static Vec2 Drive(float steer, bool gas, bool brake, bool drift, bool item, bool back, ref int bits)
        {
            bits &= ~(1 | 2 | 4 | 16 | 32);
            if (gas && !brake) bits |= 2;
            if (item) bits |= 4;
            if (drift) bits |= 16;
            if (brake) bits |= 32;
            var r = new Vec2(steer, brake || item && back ? 1f : gas ? -1f : 0f);
            return r.Length() > 1f ? Vec2.Normalize(r) : r;
        }

        public override void ClientFrame(double dt)
        {
            NetLabFrame(dt);
            View?.BuildMore(_flag != null ? Tracks.TrackView.LaterCovered : Tracks.TrackView.LaterMs);   // (what of the track isn't there yet: TrackView.Later.cs)
            FlagFrame();
            WarmFrame();   // (the whole track drawn once before the green: KartRaceMode.Warm.cs)
            ClockFrame(dt);   // (the track's timed hazards, drawn at the race clock)
            VoiceFrame((float)dt);   // (Lilith: KartRaceMode.Lilith.cs)
            ItemsFrame(dt);   // (hooks, weapons, what lies about: KartRaceMode.Items.cs)
            FeelFrame(dt);   // (what each kart looks like driving: KartRaceMode.Feel.cs)
            HudFrame(dt);   // (the badge, the title on the grid: KartRaceMode.Hud.cs)
            RescueFade(dt);   // (the off-track rescue's screen dip)
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            bool revving = false;
            if (Me != null && Me.State == "grid" && Gs.LastLocal is SmuckoDome.Core.Net.InputFrame f)
                revving = f.Raw.Y < -0.5f || (f.Held & SmuckoDome.Core.Net.Buttons.Grab) != 0;
            var mine = MyKart();
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is VehicleBody e) || !e.Valid || e.VehicleKind != "kart")
                    continue;
                if (!_eng.TryGetValue(e.Eid, out var s))
                {
                    s = new EngineLoop
                    {
                        E = AudioSystem.LoopPlayer(e.gameObject, "kart_engine", -10.0),
                        S = AudioSystem.LoopPlayer(e.gameObject, "kart_skid", -60.0),
                        P = e.DrawnPosition,
                    };
                    _eng[e.Eid] = s;
                }
                var pos = e.DrawnPosition;   // per frame: the tick position would stall every other frame on fast screens
                var vel = (pos - s.P) / (float)Math.Max(dt, 0.001);
                s.P = pos;
                if (vel.LengthGd() > 45.0f)
                    vel = Vec3.Zero;   // teleported (respawn)
                var hv = new Vec3(vel.X, 0, vel.Z);
                var fwd = -Vec3.Transform(GdVec.Back, e.Rotation);
                fwd.Y = 0f;
                fwd = fwd.Normalized();
                var right = new Vec3(-fwd.Z, 0, fwd.X);
                double a = 1.0 - Math.Exp(-8.0 * dt);
                double prevV = s.V;
                s.V = GdMath.Lerp(s.V, hv.LengthGd(), a);
                s.Slip = GdMath.Lerp(s.Slip, Math.Abs(vel.Y) < 3.0f ? Math.Abs(hv.Dot(right)) : 0.0, a);
                int fl = e.NetFlags;
                double fr = GdMath.Clamp(s.V / Tune.Top, 0.0, 1.8);
                double rev = GdMath.Clamp((s.V - prevV) / Math.Max(dt, 0.001) * 0.04, 0.0, 0.25);   // a little extra when accelerating
                s.Rev = GdMath.Lerp(s.Rev, revving && e == mine ? 1.0 : 0.0, 1.0 - Math.Exp(-6.0 * dt));
                if (s.E != null)
                {
                    s.E.pitch = (float)(0.72 + fr * 0.95 + Gears(fr) + rev + s.Rev * 0.7 + ((fl & 32) != 0 ? 0.28 : 0.0));
                    s.E.volume = (float)(Math.Pow(10.0, (-13.0 + KartDb + 8.0 * GdMath.Clamp(fr + s.Rev * 0.6, 0.0, 1.0)) / 20.0) * Volumes.Gain("SFX"));
                }
                if (s.S != null)
                {
                    bool drifting = ((fl >> 1) & 7) != 0 && (fl & 64) == 0;
                    double sq = GdMath.Clamp((s.Slip - 2.2) / 3.5, 0.0, 1.0) * GdMath.Clamp(s.V / 6.0, 0.0, 1.0);
                    if (drifting)
                        sq = Math.Max(sq, 0.75);
                    s.S.volume = (float)(Math.Max(sq * 0.9 * Math.Pow(10.0, KartDb / 20.0), 0.001) * Volumes.Gain("SFX"));
                    s.S.pitch = (float)(0.9 + sq * 0.25 + (drifting ? 0.1 * ((fl >> 1) & 7) : 0.0));
                }
            }
            _gone.Clear();
            foreach (var k in _eng.Keys)
                if (!Game.Entities.ContainsKey(k))
                    _gone.Add(k);
            foreach (var k in _gone)
                _eng.Remove(k);
        }

        /// <summary>kart_race.gd:661-697 chase_cam (P4-KART-28): fast in behind, leading into turns, the FOV with speed and a
        /// boost (S-CAM-VEH: Game/Camera/VehicleChaseCam.Kart).</summary>
        public readonly SmuckoDome.Game.Camera.VehicleChaseCam.Kart Chase = new SmuckoDome.Game.Camera.VehicleChaseCam.Kart();

        public override bool ChaseCam(SmuckoDome.Game.Camera.IChaseRig rig, IVehicle v, double dt)
        {
            if (!(v is EntityBase e))
                return false;
            Shake(rig as SmuckoDome.Game.Camera.CameraRig, e);
            if (rig is SmuckoDome.Game.Camera.CameraRig cr)
                (cr.FocusOffset, cr.ChasePitch) = (new Vec3(0f, (float)-Tune.CamDown, 0f), Tune.CamPitch);
            // the rear view: the chase goes on as it was underneath, the picture is the other way round (a cut, there and back)
            if (_rear)
                rig.Yaw -= Mathf.PI;
            bool ran = Chase.Step(rig, e.DrawnPosition, SmuckoDome.Game.Space.GdSpace.ToGd(e.DrawnPose.rotation * Vector3.forward), (v.NetFlags & 32) != 0,
                new SmuckoDome.Game.Camera.VehicleChaseCam.Feel { Top = Tune.Top, FovTop = Tune.FovTop, FovBoost = Tune.FovBoost, Back = Tune.CamBoostBack }, dt, OutOfControl(e));
            _rear = Time.unscaledTime < _rearTill;
            if (_rear)
                rig.Yaw += Mathf.PI;
            return ran;
        }

        /// <summary>Is this kart spinning or sliding, as far as this screen knows? (my own predicted kart at once; anyone's, watched or
        /// not predicted, from what everyone is told: <see cref="KartArmsState.Lost"/>)</summary>
        public bool OutOfControl(EntityBase kart)
        {
            if (kart == Own && Pc != null && Pc.SpinT > 0.0)
                return true;
            foreach (var s in Arms.Values)
                if (s.Eid == kart.Eid)
                    return s.Has(KartArmsState.Lost);
            return false;
        }

        /// <summary>The note climbing through three gears (it drops back as it changes up).</summary>
        static double Gears(double fr)
        {
            double g = fr < 0.35 ? fr / 0.35 : fr < 0.68 ? (fr - 0.35) / 0.33 : fr < 1.04 ? (fr - 0.68) / 0.36 : 1.0;
            return 0.3 * g * g - 0.08;
        }

        SmuckoDome.Game.Camera.CameraRig? _shaken;

        /// <summary>The track's rumble (TrackView.ShakeAt) on the chase camera; Settings > Video > Screen effects scales it.</summary>
        void Shake(SmuckoDome.Game.Camera.CameraRig? rig, EntityBase kart)
        {
            if (rig == null)
                return;
            double k = Calm.Level(rig, (float)(View?.ShakeAt(kart.DrawnPosition) ?? 0.0), false) * SmuckoDome.Game.UI.UserSettings.FxScale;
            if (k < 0.001 && _shaken == null)
                return;
            _shaken = k < 0.001 ? null : rig;
            float t = Time.time * (Calm.On ? 1.2f : 23f);   // (a slow sway: the picture never trembles)
            rig.ShakeOffset = k < 0.001 ? Vector2.zero : new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * (float)(2.0 * k);
        }

        /// <summary>kart_race.gd:520-526 _my_kart (on a client: the predicted kart, else the kart my status names).</summary>
        VehicleBody? MyKart()
        {
            if (Game.IsServer)
                return ByPid.TryGetValue(Game.Net.MyId, out var r) && r.Kart.Valid ? r.Kart : null;
            if (Own != null && Own.Valid)
                return Own;
            // a client that doesn't predict (a --bot client: the server drives it) still has a kart: the one _c_me names
            return MeK >= 0 && Game.Entities.TryGetValue(MeK, out var e) && e is VehicleBody v && v.Valid ? v : null;
        }
    }
}
