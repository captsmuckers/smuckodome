using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Boom &amp; Sons on every frame: the light where the camera is, the machinery that never stops, the meltdown that turns all of it red, the
    /// smoke and steam, the shaking, the sounds.</summary>
    public sealed partial class FactoryView
    {
        sealed class Beacon { public Transform Head = null!; public Renderer R = null!; public Light? L; public float K; }
        readonly List<Beacon> _beacons = new List<Beacon>();
        readonly List<(Vector3 From, Vector3 Way, float K)> _jets = new List<(Vector3, Vector3, float)>();
        Puffs? _pit, _stackSmoke, _jetSteam, _haze, _weld, _top;
        readonly List<Renderer> _overrun = new List<Renderer>();
        Light? _weldL;
        float _alarm, _melt;

        void MeltLooks()
        {
            // red lamps that turn, all over the works
            foreach (var (x, y, z, light) in new[] { (6.8, 11.0, 32.0, true), (-8.6, 11.0, 8.0, true), (7.2, 11.5, -30.0, true), (19.6, 12.5, -44.0, false), (18.4, 11.0, -10.0, true), (36.2, 12.0, -27.0, true), (36.4, 11.5, 11.0, true),
                (47.8, 11.0, 4.0, false), (48.0, 12.5, -20.0, true), (64.6, 11.0, -36.0, true), (48.8, 14.0, -69.0, true), (30.0, 11.0, 28.6, false), (56.0, 12.0, 28.0, true) })
            {
                var n = Node("beacon");
                n.localPosition = Q(x, y, z);
                var b = new Beacon { Head = n, K = (float)(x + z), R = Piece(n, "lamp", new ToyMesh().Lathe(Vector3.zero, ToyMesh.C.White, new[] { (0.55f, 0f), (0.6f, 0.5f), (0.4f, 1.0f), (0f, 1.15f) }, 12).Done("beacon"), _redLamp) };
                _fab.Box(_black, Q(x, y - 0.15, z), new Vector3(1.4f, 0.3f, 1.4f));
                // (two beams of it, going round)
                var m = new RockMesh();
                foreach (float s in new[] { -1f, 1f })
                {
                    int i = m.Vertex(new Vector3(0, 0.2f, 0), Vector3.up, new Vector2(0.4f, 1f), 1f);
                    m.Vertex(new Vector3(0, 0.9f, 0), Vector3.up, new Vector2(0.6f, 1f), 1f);
                    m.Vertex(new Vector3(0, 2.6f, s * 9f), Vector3.up, new Vector2(1f, 0f), 1f);
                    m.Vertex(new Vector3(0, -2.4f, s * 9f), Vector3.up, new Vector2(0f, 0f), 1f);
                    m.Index(i, i + 1, i + 2);
                    m.Index(i, i + 2, i + 3);
                }
                _beamM ??= BeamMat();
                var beam = m.Commit(n, "beam", _beamM, false)!;
                beam.transform.localRotation = Quaternion.identity;
                if (light)
                    b.L = Lit(x, y, z, Col(1.0, 0.1, 0.05), 30, 0);
                _beacons.Add(b);
            }
            _fab.Commit(Root, "beacons", false);
            // steel over the furnace's top and down its flanks, when it goes
            double xm = (FurX0 + FurX1) * 0.5, hw = (FurX1 - FurX0) * 0.5;
            foreach (double s in new[] { -1.0, 1.0 })
                for (int k = 0; k < 5; k++)
                {
                    double z = -37 + k * 7.4, x = xm + s * (hw + 0.2);
                    if (s < 0 && ByPress(z, 3.0))
                        z += 4.2;
                    var m = new RockMesh();
                    double bottom = z > WayZ0 - 1.5 ? WayHigh + 1.2 : 0.4, zz = z;
                    float wide = 1.5f + 1.3f * Hh(k, 121);
                    m.Sheet(5, 14, wide, 21f, (u, v) => Q(x + s * 0.12 * Math.Sin(v * 9), 21.8 + (bottom - 21.8) * v, zz + (u - 0.5) * wide * (0.7 + 0.6 * v)), (u, v) => 1.7f - 1.7f * Mathf.Abs(u - 0.5f) * 2f);
                    if (m.Commit(Root, "overrun", _pour, false)?.GetComponent<Renderer>() is Renderer r)
                        _overrun.Add(r);
                }
            // steam from every joint
            foreach (var (x, y, z, dx, dz) in new[] { (-8.7, 5.5, 14.0, 1.0, 0.2), (-8.7, 5.5, -26.0, 1.0, 0.0), (17.6, 5.0, -30.0, 0.4, 0.8), (47.6, 9.0, -33.0, 1.0, 0.2), (65.0, 6.0, -8.0, -1.0, 0.1), (36.4, 10.0, -12.0, -1.0, 0.1), (65.0, 6.0, -44.0, -1.0, 0.0), (30.0, 9.0, 29.0, 0.2, -1.0) })
                _jets.Add((Q(x, y, z), new Vector3((float)dx, 0.25f, -(float)dz).normalized, (float)(x + z)));
            _jetSteam = new Puffs(Root, _steamM, _jets.Count * 7);
            _pit = new Puffs(Root, SoftPuff.Mat(new Color(0.88f, 0.94f, 0.95f, 0.42f), "works_pit_steam"), 30);
            _top = new Puffs(Root, SoftPuff.Mat(new Color(0.96f, 0.97f, 0.98f, 0.75f), "works_plume"), 16);
            _stackSmoke = new Puffs(Root, _sootM, Stacks.Length * 11);
            _haze = new Puffs(Root, SoftPuff.Mat(new Color(0.62f, 0.55f, 0.48f, 0.16f), "works_haze"), 22);
            _weld = new Puffs(Root, _sparkM, 26, true);
            _weldL = Lit(0, 0, 0, Col(0.6, 0.8, 1.0), 14, 0);
        }

        Material? _beamM;

        static Material BeamMat()
        {
            var m = Mats.Unlit(new Color(1.6f, 0.08f, 0.04f, 0.5f), "works_beam", true, true);
            m.SetTexture("_BaseMap", ShaftPic());
            return m;
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            if (!_watching)
            {
                _watching = true;
                if (_sky != null)
                {
                    _skyWas = RenderSettings.skybox;
                    RenderSettings.skybox = _sky;
                }
                RenderPipelineManager.beginCameraRendering += Watch;
            }
            _alarm = (float)WorksMotion.Alarm(T.Erupt, t);
            _melt = (float)WorksMotion.Melt(T.Erupt, t);
            BeltFrame(t);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            HallFrame(t, now, _alarm);
            MachineFrame(t, now);
            PeopleFrame(t, now);
            Sounds(_t0, t);
            _t0 = t;
        }

        void MachineFrame(double t, float now)
        {
            // the alarm's lamps
            foreach (var b in _beacons)
            {
                b.Head.localRotation = Quaternion.Euler(0, now * (Calm.On ? 40f : 260f) + b.K * 40f, 0);
                Emit(b.R, new Color(0.25f, 0.015f, 0.01f) + new Color(4.5f, 0.2f, 0.08f) * _alarm);
                if (b.Head.childCount > 1)
                    Shown(b.Head.GetChild(1), _alarm > 0.05f);
                Glare(b.L, (Calm.On ? _alarm * 80f : _alarm * (70f + 60f * Mathf.Sin(now * 9f + b.K))));
            }
            foreach (var r in _overrun)
            {
                Shown(r, _melt > 0.02f);
                if (_melt > 0.02f)
                    LavaOf(r, Mathf.Min(1f, _melt * 1.1f), 2.1f);
            }
            _crust.SetFloat(GlowId, 1.35f + 0.9f * _melt + 0.15f * Mathf.Sin(now * 1.4f));
            _hot.SetColor(EmitId, new Color(3f, 1.15f, 0.25f) * (1f + (Calm.On ? 0.25f : 0.6f) * _melt + (Calm.On ? 0.04f : 0.08f) * Mathf.Sin(now * (Calm.On ? 0.9f : 7f))));
            foreach (var (l, i, ph) in _fires)
                l.intensity = i * ((Calm.On ? 0.9f + 0.05f * Mathf.Sin(now * 1.1f + ph) + _melt * 0.7f : 0.9f + 0.1f * Mathf.Sin(now * 5.3f + ph) * Mathf.Sin(now * 3.1f + ph * 2f) + _melt * (0.7f + 0.25f * Mathf.Sin(now * 11f + ph))));
            foreach (var (l, i) in _lamps)
                l.intensity = i * (1f - 0.6f * _alarm);
            // steam and smoke
            int nj = _jets.Count;
            _jetSteam!.Set(_mpb!, now, k =>
            {
                var (from, way, ph) = _jets[k % nj];
                float idle = Mathf.Repeat(now * 0.13f + ph * 0.37f, 1f) < 0.16f ? 0.6f : 0f, much = Mathf.Max(idle, _alarm), a = Cyc(now, 1.1f, (k / nj) / 7f);
                return (from + way * (6f * a) + Vector3.up * (1.6f * a * a), 0.3f + 1.2f * a, much * 0.9f * (1f - a), default);
            });
            var pit = Q(Tower.X, PitY, Tower.Y);
            _pit!.Set(_mpb!, now, k =>
            {
                float a = Cyc(t, 0.055f, Hh(k, 131)), w = k * 2.4f + now * 0.05f, r = 3f + 12f * Hh(k, 132);
                return (pit + new Vector3(Mathf.Cos(w) * r, 1f + 44f * a, Mathf.Sin(w) * r), 3.5f + 5f * a, Mathf.Min(1f, a * 8f) * (1f - a), default);
            });
            var top = Q(Tower.X, 74, Tower.Y);
            _top!.Set(_mpb!, now, k => { float a = Cyc(t, 0.05f, k / 16f); return (top + new Vector3(26f * a + 7f * Mathf.Sin(k * 2.4f), 34f * a, 12f * a + 7f * Mathf.Cos(k * 2.4f)), 11f + 15f * a, Mathf.Min(1f, a * 6f) * (1f - a) * 0.9f, default); });
            int ns = Stacks.Length;
            _stackSmoke!.Set(_mpb!, now, k =>
            {
                var (x, z, h, r) = Stacks[k % ns];
                float a = Cyc(t, 0.07f, (k / ns) / 11f);
                return (Q(x, h, z) + new Vector3(34f * a + 4f * a * a, 20f * a, 13f * a) + new Vector3(Mathf.Sin(k * 1.9f), 0, Mathf.Cos(k * 1.9f)) * (3f * a), r * 0.8f + 8f * a, (1f - a) * Mathf.Min(1f, a * 9f), default);
            });
            _haze!.Set(_mpb!, now, k => { float a = Cyc(t, 0.02f, Hh(k, 141)); return (Q(-10 + 78 * a, 13 + 8 * Hh(k, 142), -66 + 96 * Hh(k, 143)), 7f + 4f * Hh(k, 144), Mathf.Sin(a * Mathf.PI) * (0.8f + 0.2f * _alarm), default); });
            // somebody welding the big one, now here, now there
            int job = (int)(now / (Calm.On ? 9f : 3.7f));
            float on = Mathf.Repeat(now, (Calm.On ? 9f : 3.7f));
            var at = Q(14 + (Hh(job, 151) < 0.5f ? 3.2 : -3.2), 5.5, -30 + 16 * Hh(job, 152));
            bool weld = on < (Calm.On ? 6f : 2.4f) && _alarm < 0.5f && (Calm.On || Mathf.Sin(now * 31f) > -0.5f);   // (a steady glow, no arc light)
            _weld!.Set(_mpb!, now, k => { float a = Cyc(now, Calm.On ? 0.8f : 1.6f, Hh(k, 153)), w = k * 2.4f + Mathf.Floor(now * (Calm.On ? 0.8f : 1.6f) + Hh(k, 153)); var v = new Vector3(Mathf.Cos(w) * 1.8f, 1.2f + 1.6f * Hh(k, 154), Mathf.Sin(w) * 1.8f); return (at + v * a + Vector3.down * 5f * a * a, 0.04f, 1f - a, (v + Vector3.down * 10f * a) * 0.05f); }, on < (Calm.On ? 6f : 2.5f) && _alarm < 0.5f);
            Glare(_weldL, weld ? (Calm.On ? 35f : 60f) : 0f, at);
            // the crusher eats a car every six seconds
            if (_jaw != null && _squash != null)
            {
                var c = FactoryTrack.Crusher.GetCenter();
                float f = Mathf.Repeat((float)(t % 6000.0), 6f);
                float shut = f < 1f ? 0f : f < 3f ? Mathf.SmoothStep(0f, 1f, (f - 1f) / 2f) : f < 3.8f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (f - 3.8f) / 1.4f);
                _jaw.localPosition = Q(c.X + 5.0 - 7.2 * shut, 1, c.Y);
                float gap = Mathf.Lerp(7f, 1.9f, shut);
                _squash.localPosition = Q(c.X - 4.3 + gap * 0.5, f > 5.2f ? 1.2 + 9 * (6f - f) : 1.2, c.Y);
                _squash.localScale = new Vector3(Mathf.Min(1.8f, gap / 1.9f), 1.8f, 1.8f);
                Shown(_squash, f < 3.9f || f > 5.2f);
            }
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _in, _inTower;
        Color _fog;
        float _fog0, _fog1;

        bool _watching;

        /// <summary>The light goes by where the picture is taken from, whoever moved the camera last.</summary>
        void Watch(ScriptableRenderContext _, Camera cam)
        {
            if (cam == Camera.main && Root != null)
                LightFrame(cam, Time.time);
        }

        /// <summary>Cold bright day outside; under the roof warm smoke and lamplight; in the tower daylight from above; all of it red in the meltdown.</summary>
        void LightFrame(Camera cam, float now)
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Flat;
            }
            float hall = 0f, tower = 0f;
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, -at.z);
                hall = InHall(q, 0.0) && at.y < Roof ? 1f : 0f;
                tower = hall < 0.5f && FromTower(q) < FactoryTrack.TowerR + 1.0 && at.y < 74 || hall < 0.5f && InHall(q, 5.0) && q.X > 48 && q.X < 72 && q.Y < -69 ? 1f : 0f;
            }
            float step = Time.deltaTime * (Calm.On ? 1.2f : 3f);
            _in = Mathf.MoveTowards(_in, hall, step);
            _inTower = Mathf.MoveTowards(_inTower, tower, step);
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                        _fog0 = RenderSettings.fogStartDistance;
                        _fog1 = RenderSettings.fogEndDistance;
                    }
            if (_sun != null)
                _sun.intensity = _sunI * (1f - 0.97f * _in) * (1f - 0.72f * _inTower);
            var smoke = Color.Lerp(new Color(0.36f, 0.31f, 0.27f), new Color(0.42f, 0.07f, 0.04f), _alarm * 0.8f);
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(_fog, new Color(0.62f, 0.69f, 0.71f), _inTower), smoke, _in);
            RenderSettings.fogStartDistance = Mathf.Lerp(_fog0, 25f, _in);
            RenderSettings.fogEndDistance = Mathf.Lerp(_fog1, 230f, _in);
            float beat = Calm.On ? 0.5f : 0.5f + 0.5f * Mathf.Sin(now * 9f);   // LARGE: the whole hall's light, in the meltdown
            var inside = Color.Lerp(new Color(0.86f, 0.8f, 0.78f), new Color(1.25f, 0.42f, 0.34f) * (0.85f + 0.25f * beat), _alarm * 0.85f);
            var air = Color.Lerp(new Color(1.12f, 1.16f, 1.24f), new Color(0.95f, 1.03f, 1.08f), _inTower);
            air = Color.Lerp(air, new Color(1.2f, 0.72f, 0.62f), _alarm * 0.35f * beat);
            RenderSettings.ambientLight = Color.Lerp(air, inside, _in);
        }

        public override void Gone()
        {
            if (_watching)
                RenderPipelineManager.beginCameraRendering -= Watch;
            if (_watching && _sky != null)
                RenderSettings.skybox = _skyWas;
            _watching = false;
            if (_hasAmbient)
                RenderSettings.ambientMode = _ambientMode;
            _hasAmbient = false;
            if (_sun != null)
            {
                _sun.intensity = _sunI;
                RenderSettings.fogColor = _fog;
                RenderSettings.fogStartDistance = _fog0;
                RenderSettings.fogEndDistance = _fog1;
            }
            _sun = null;
        }

        /// <summary>Each press as it bites, close to; a shell; the sweeper going by; the furnace all through the meltdown.</summary>
        public override double ShakeAt(Vec3 p)
        {
            double s = 0.0;
            var q = new Vec2(p.X, p.Z);
            if (InHall(q, 0.0))
                s += 0.035 * WorksMotion.Melt(T.Erupt, _t0);
            foreach (var h in T.Hazards)
            {
                var (st, u) = h.At(_t0);
                if (st != KartHazardState.Active)
                    continue;
                double d = Vec2.Distance(q, h.Pos(_t0)), a = u * h.On;
                if (h.Id == "press")
                    s += 0.1 * Math.Exp(-a * 6.0) * Math.Max(0.0, 1.0 - d / 34.0);
                else if (h.Id == "test_shell")
                    s += 0.12 * Math.Exp(-a * 5.0) * Math.Max(0.0, 1.0 - d / 30.0);
                else if (h.Id == "sweeper")
                    s += 0.025 * Math.Max(0.0, 1.0 - d / 14.0);
            }
            return Math.Min(s, 0.14);
        }

        // ------------------------------------------------------------------ sounds (the game's own events)

        readonly List<(AudioSource S, Vector3 P, float V)> _loops = new List<(AudioSource, Vector3, float)>();
        bool _looped;

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's); the furnace roars all the time.</summary>
        void Sounds(double t0, double t)
        {
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            if (!_looped)
            {
                _looped = true;
                foreach (var (ev, x, y, z, vol, pitch) in new[] { ("fil_lava_loop", 42.0, 4.0, -20.0, 0.7f, 0.8f), ("fil_lava_loop", 14.0, 4.0, -60.0, 0.7f, 1.2f), ("fil_lava_loop", -58.0, 12.0, -62.0, 0.45f, 0.9f) })
                {
                    var g = Node("loop");
                    g.localPosition = Q(x, y, z);
                    if (AudioSystem.LoopPlayer(g.gameObject, ev, -6.0) is AudioSource a)
                    {
                        a.pitch = pitch;
                        _loops.Add((a, g.localPosition, vol));
                    }
                }
            }
            float gain = (float)Volumes.Gain("SFX");
            foreach (var (s, _, v) in _loops)
                s.volume = v * gain * (1f + 0.4f * _melt);
            if (t <= t0 || t - t0 > 0.5)
                return;
            bool At(KartHazard h, double c)
            {
                double b = KaboomMotion.Into(h, t);
                return b >= c && b - (t - t0) < c;
            }
            if (T.Erupt is KartHazard e)
            {
                for (int k = 0; k < 4; k++)   // the klaxon, everywhere
                    if (At(e, 0.02 + k * 1.15)) AudioSystem.Ui("st_alarm", k < 3 ? 0.55 : 0.35);
                if (At(e, e.Warn)) { AudioSystem.Ui("st_collapse", 0.55); AudioSystem.At("fil_surge", V3(42, 4, -20), 1.6, 0.8); }
                foreach (double k in new[] { 3.2, 5.6, 7.7 })
                    if (At(e, e.Warn + k)) AudioSystem.Ui("boom", 0.3);
            }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit, vol, pitch) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.7 * vol, pitch);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, vol, pitch);
                }
            // the sweeper's chain; the chain hall's clank; the crusher
            if (Math.Floor(t / 0.9) != Math.Floor(t0 / 0.9) && T.Hazards.Find(x => x.Id == "sweeper") is KartHazard sw)
                AudioSystem.At("veh_rattle", W3(sw.Pos(t), GroundH(sw.Pos(t)) + 1), 0.6, 0.7);
            if (Math.Floor((t - 2.4) / 6.0) != Math.Floor((t0 - 2.4) / 6.0))
                AudioSystem.At("veh_crash_metal", W3(FactoryTrack.Crusher.GetCenter(), 2), 0.9, 0.7);
            if (Math.Floor(t / 1.35) != Math.Floor(t0 / 1.35))   // (somebody hammering on the big one)
                AudioSystem.At("dl_hammer", V3(14, 5, -22), 0.5, 0.8 + 0.3 * Hh((int)(t / 1.35), 161));
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none), how loud, how high.</summary>
        static readonly (string Id, string Warn, string Hit, double Vol, double Pitch)[] Cues =
        {
            ("ladle", "creak", "fil_sizzle", 0.9, 1.0), ("press", "clunk", "st_slam", 1.1, 0.8), ("paint", "clink", "hose_spray", 0.8, 1.2), ("robot_arm", "fil_en_whir", "st_robot_swing", 0.9, 1.1),
            ("scald", "fil_en_hiss", "steam", 1.0, 1.0), ("tipper", "city_rev", "veh_engine_big", 0.9, 0.9), ("magnet", "clunk", "ltw_zap", 0.9, 0.6), ("test_shell", "dl_launcher", "boom", 1.2, 0.9),
            ("spill", "", "fil_surge", 1.0, 1.0), ("rocket", "fuse", "dl_rocket", 1.1, 0.9),
        };
    }
}
