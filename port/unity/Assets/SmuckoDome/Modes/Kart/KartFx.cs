using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>One kart's smoke, sparks, dust and boost trails, from its flags and how it moves. Puffs and sparks stay where they were
    /// made, in the world.</summary>
    public sealed class KartFx
    {
        /// <summary>The sparks' colors: before the first tier, blue, orange, purple.</summary>
        public static readonly Color[] TierColor = { new Color(1f, 0.93f, 0.72f), new Color(0.25f, 0.62f, 1f), new Color(1f, 0.52f, 0.08f), new Color(0.86f, 0.25f, 1f) };
        /// <summary>What flies up off the road: earth, or snow (brown puffs on white snow looked like dirt on the screen).</summary>
        static readonly Color Earth = new Color(0.62f, 0.52f, 0.38f), SnowDust = new Color(0.93f, 0.95f, 1f);
        public Color Dust = Earth;
        public static Color DustOf(string track) => track == "snow" ? SnowDust : Earth;

        readonly VehicleBody _v;
        readonly Transform _root;
        readonly ParticleSystem _smoke, _spark;
        readonly TrailRenderer[] _trail = new TrailRenderer[2];
        readonly Renderer[] _glow = new Renderer[2];
        float _smokeN, _sparkN, _draft, _draftN, _pop;
        int _tier, _fl, _glowTier;
        static Material? _puffM, _sparkM, _trailM;

        /// <summary>(tests) puffs and sparks made so far, by kind.</summary>
        public int Puffs, Sparks, Bursts;

        public KartFx(Transform under, VehicleBody v)
        {
            _v = v;
            _root = new GameObject("kart fx").transform;
            _root.SetParent(under, false);
            if (_puffM == null)
            {
                _puffM = Mats.VertexUnlit(Color.white, "kart puff");
                _puffM.SetTexture("_BaseMap", SoftPuff.Mat(Color.white, "kart puff tex").GetTexture("_BaseMap"));
                _sparkM = Mats.VertexUnlit(Color.white, "kart spark");
                Mats.SetClear(_sparkM, true, 5);
                _sparkM.SetTexture("_BaseMap", SoftPuff.Mat(Color.white, "kart spark tex", true).GetTexture("_BaseMap"));
                _trailM = Mats.VertexUnlit(Color.white, "kart trail");
                Mats.SetClear(_trailM, true, 4);
            }
            _smoke = Make("smoke", _puffM!, 140);
            _spark = Make("sparks", _sparkM!, 160);
            var r = _spark.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1.2f;
            var over = _smoke.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 0.8f), new Keyframe(1f, 1.25f)));
            Fade(_smoke, 0.0f, 0.12f);
            Fade(_spark, 0.0f, (Calm.On ? 0.4f : 0.02f));
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject("trail");
                g.transform.SetParent(_root, false);
                var t = g.AddComponent<TrailRenderer>();
                t.sharedMaterial = _trailM;
                t.time = 0.28f;
                t.minVertexDistance = 0.25f;
                t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 0f));
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.emitting = false;
                _trail[i] = t;
                var d = Items.KartKit.Put(_root, "spark glow", Items.KartKit.Disc, Items.KartKit.Light, false);
                _glow[i] = d.GetComponent<Renderer>();
                _glow[i].enabled = false;
            }
        }

        internal static void Fade(ParticleSystem ps, float a0, float at)
        {
            var c = ps.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(1f, at), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
        }

        ParticleSystem Make(string name, Material m, int most) => MakeOn(_root, name, m, most);

        internal static ParticleSystem MakeOn(Transform root, string name, Material m, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startSpeed = 0f;
            var em = ps.emission;
            em.enabled = false;   // (made one by one)
            var sh = ps.shape;
            sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public void Dispose()
        {
            if (_root != null)
                Object.Destroy(_root.gameObject);
        }

        static float R(float a, float b) => Random.Range(a, b);

        void Puff(Vector3 at, Vector3 vel, float size, float life, Color c)
        {
            Puffs++;
            _smoke.Emit(new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startLifetime = life, startColor = c, rotation = R(0f, 360f), angularVelocity = R(-60f, 60f) }, 1);
        }

        void Spark(Vector3 at, Vector3 vel, float size, float life, Color c)
        {
            Sparks++;
            _spark.Emit(new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startLifetime = life, startColor = c }, 1);
        }

        public void Frame(float dt, int fl, KartTune tune, bool grass, KartLook look, bool mine)
        {
            var at = _v.DrawnPose;
            Vector3 rightOf = at.rotation * Vector3.right;
            bool air = (fl & 64) != 0, boost = (fl & 32) != 0;
            int d = (fl >> 1) & 7, tier = Mathf.Max(0, d - 1);
            bool drift = d != 0;
            float v = look.Speed, fast = Mathf.Clamp01(v / (float)tune.Top);
            var vel = look.Vel;
            Vector3 Wheel(int i) => look.At(new Vector3(i == 0 ? -0.55f : 0.55f, -0.36f, -0.68f));
            // tyre smoke: drifting, sliding; dust off the road
            bool slide = !air && (drift || Mathf.Abs(look.Side) > 3.2f) && v > 4f;
            float rate = slide ? 55f * Mathf.Lerp(0.5f, 1f, fast) : grass && !air && v > 4f ? 34f * fast : 0f;
            _smokeN = rate > 0f ? _smokeN + rate * dt : 0f;
            for (; _smokeN >= 1f; _smokeN -= 1f)
            {
                int i = Random.value < 0.5f ? 0 : 1;
                var c = grass ? Color.Lerp(Dust, Color.white, R(0f, 0.2f)) : Color.Lerp(new Color(0.93f, 0.93f, 0.96f), TierColor[tier], tier > 0 ? 0.22f : 0f);
                c.a = grass ? 0.5f : 0.42f;
                // (out to the sides and low, so it never comes between the kart and whoever follows it)
                var off = rightOf * (i == 0 ? -1f : 1f);
                if (mine)
                    c.a *= 0.75f;
                Puff(Wheel(i) + off * R(0.15f, 0.4f), vel * 0.22f + off * R(1.4f, 2.8f) + Vector3.up * R(0.2f, 0.6f), R(0.4f, 0.75f), R(0.3f, 0.55f), c);
            }
            // sparks off the back wheels, in the color of what letting go would give
            _sparkN = drift && !air ? _sparkN + ((Calm.On ? 14f + 8f * tier : tier == 0 ? 26f : 45f + 25f * tier)) * dt : 0f;
            for (; _sparkN >= 1f; _sparkN -= 1f)
            {
                int i = Random.value < 0.5f ? 0 : 1;
                var back = -vel.normalized;
                var side = rightOf * (i == 0 ? -1f : 1f);
                Spark(Wheel(i), vel * (Calm.On ? 0.6f : 0.45f) + (Calm.On ? back * R(0.8f, 2.2f) + side * R(0.2f, 1.6f) + Vector3.up * R(0.6f, 2f) : back * R(1.5f, 4.5f) + side * R(0.2f, 2.6f) + Vector3.up * R(1.2f, 4.2f)) * (1f + 0.2f * tier), R(0.05f, 0.09f) * (1f + 0.35f * tier), Calm.On ? R(0.6f, 0.9f) : R(0.14f, 0.32f), Calm.On ? Soft(TierColor[tier], 0.6f) : Color.Lerp(TierColor[tier], Color.white, R(0f, 0.35f)));
            }
            if (tier > _tier)
                Burst(Wheel(0), Wheel(1), vel, TierColor[tier], 12 + 4 * tier);
            _pop = Mathf.Max(0f, tier > _tier ? 1f : _pop - dt * 4f);
            for (int i = 0; i < 2; i++)
            {
                // (calm: steady, up and away in half a second)
                float lit = Calm.Level(_glow[i], Calm.Held(_glow[i], drift && tier > 0 && !air) ? 1f : 0f);
                _glow[i].enabled = lit > 0.01f;
                if (lit <= 0.01f)
                    continue;
                if (tier > 0)
                    _glowTier = tier;
                float s = Calm.On ? 0.36f + 0.08f * _glowTier : (0.34f + 0.07f * tier + 0.5f * _pop) * R(0.85f, 1.15f);
                var cam = Camera.main;
                _glow[i].transform.position = Wheel(i) + Vector3.up * 0.1f;
                if (cam != null)
                    _glow[i].transform.rotation = Quaternion.FromToRotation(Vector3.up, cam.transform.position - _glow[i].transform.position);
                _glow[i].transform.localScale = Vector3.one * s;
                var c = Calm.Glow(_glow[i], TierColor[_glowTier] * (Calm.On ? 0.9f : 1.1f), true);
                c.a = 0.75f;
                Items.KartKit.Tint(_glow[i], c * lit);
            }
            // a hop, a jump, a landing: a puff at each wheel
            if (look.Landed > 1.5f || ((fl & 64) != 0 && (_fl & 64) == 0 && vel.y > 1f))
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var c = grass ? Dust : new Color(0.9f, 0.9f, 0.92f);
                    c.a = 0.4f;
                    Puff(at.position + o * 0.6f + Vector3.down * 0.3f, vel * 0.3f + o * Mathf.Clamp(look.Landed * 0.4f, 1.2f, 3.5f) + Vector3.up * 0.4f, R(0.5f, 0.8f), R(0.3f, 0.5f), c);
                }
            // tucked in behind someone: the air streams off past its sides, thicker till it slings
            float draft = (fl & 128) != 0 ? 1f + ((fl >> 14) & 3) : 0f;   // (1..4)
            _draft = Mathf.MoveTowards(_draft, draft, dt * 6f);
            _draftN = _draft > 0.5f ? _draftN + 22f * _draft * dt : 0f;
            for (; _draftN >= 1f; _draftN -= 1f)
            {
                // (a tube of rushing air round the kart, drawn in tighter and bluer as it builds)
                float a = R(0f, Mathf.PI), k = _draft / 4f, r = Mathf.Lerp(1.5f, 1.05f, k);
                Spark(look.At(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r - 0.15f, R(2.0f, 3.6f))), vel * Mathf.Lerp(0.55f, 0.35f, k), 0.04f + 0.035f * k, R((Calm.On ? 0.25f : 0.1f), (Calm.On ? 0.35f : 0.14f)),   // (gone before it reaches the driver)
                    Color.Lerp((Calm.On ? new Color(1f, 1f, 1f, 0.2f) : new Color(1f, 1f, 1f, 0.35f)), (Calm.On ? new Color(0.35f, 0.8f, 1f, 0.4f) : new Color(0.35f, 0.8f, 1f, 0.95f)), k));
            }
            // a boost: two ribbons, hotter the more of them stack up
            int stack = (fl >> 12) & 3;
            var hot = Color.Lerp(new Color(1f, 0.6f, 0.15f), new Color(0.45f, 0.75f, 1f), stack / 3f);
            for (int i = 0; i < 2; i++)
            {
                _trail[i].transform.position = look.At(new Vector3(i == 0 ? -0.42f : 0.42f, 0.02f, -0.95f));
                _trail[i].emitting = boost;
                _trail[i].widthMultiplier = 1f + 0.35f * stack;
                _trail[i].startColor = new Color(hot.r, hot.g, hot.b, 0.75f);
                _trail[i].endColor = new Color(hot.r, hot.g * 0.6f, hot.b * 0.5f, 0f);
            }
            if (boost && (_fl & 32) == 0)
                Burst(look.At(new Vector3(-0.3f, 0f, -1f)), look.At(new Vector3(0.3f, 0f, -1f)), vel * 0.8f, hot, 18);
            _tier = drift ? tier : 0;
            _fl = fl;
        }

        static Color Soft(Color c, float a) => new Color(c.r, c.g, c.b, a);

        void Burst(Vector3 a, Vector3 b, Vector3 vel, Color c, int n)
        {
            Bursts++;
            for (int i = 0; i < n; i++)
                Spark(i % 2 == 0 ? a : b, vel * 0.6f + new Vector3(R(-4f, 4f), R(1f, 5f), R(-4f, 4f)) * (Calm.On ? 0.5f : 1f), R(0.08f, 0.14f), Calm.On ? R(0.7f, 1f) : R(0.18f, 0.36f), Calm.On ? Soft(c, 0.5f) : Color.Lerp(c, Color.white, R(0f, 0.5f)));
        }
    }

    /// <summary>The wind past my kart: streaks through the edges of the view near the top speed, and its sound.</summary>
    public sealed class KartWind
    {
        readonly Transform _root;
        readonly ParticleSystem _ps;
        readonly AudioSource? _snd;
        float _n, _gain, _tuck;
        Vector3 _pos;
        float _v;
        static Material? _mat;
        static AudioClip? _clip;

        /// <summary>(tests) streaks made so far.</summary>
        public int Made;

        public KartWind(Transform under)
        {
            _root = new GameObject("kart wind").transform;
            _root.SetParent(under, false);
            if (_mat == null)
            {
                _mat = Mats.VertexUnlit(Color.white, "kart wind");
                Mats.SetClear(_mat, true, 6);
                _mat.SetTexture("_BaseMap", SoftPuff.Mat(Color.white, "kart wind tex", true).GetTexture("_BaseMap"));
            }
            _ps = KartFx.MakeOn(_root, "streaks", _mat, 80);
            var r = _ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            if (Calm.On)
                KartFx.Fade(_ps, 0f, 0.4f);
            r.velocityScale = 0.11f;
            r.lengthScale = 1f;
            _snd = SmuckoDome.Game.Audio.AudioSystem.LoopClip(_root.gameObject, Wind(), 60f);
            if (_snd != null)
                _snd.spatialBlend = 0f;   // (in my own ears)
        }

        /// <summary>Four seconds of rushing air that loops: soft noise, swelling a little.</summary>
        static AudioClip Wind()
        {
            if (_clip != null)
                return _clip;
            const int Rate = 22050, N = Rate * 4, Over = Rate / 2;
            var rnd = new System.Random(4711);
            var x = new float[N + Over];
            float low = 0f, lower = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                low += (w - low) * 0.22f;
                lower += (low - lower) * 0.03f;
                x[i] = (low - lower) * (0.8f + 0.2f * Mathf.Sin(i * Mathf.PI * 2f * 3f / N));
            }
            var y = new float[N];
            for (int i = 0; i < N; i++)
                y[i] = i < Over ? Mathf.Lerp(x[N + i], x[i], i / (float)Over) : x[i];
            _clip = AudioClip.Create("kart_wind", N, 1, Rate, false);
            _clip.SetData(y, 0);
            return _clip;
        }

        public void Dispose()
        {
            if (_root != null)
                Object.Destroy(_root.gameObject);
        }

        public void Frame(float dt, Camera cam, VehicleBody? kart, KartTune tune, bool boost)
        {
            float v = 0f;
            var c = cam.transform;
            var way = c.forward;
            if (kart != null)
            {
                var d = kart.transform.position - _pos;
                _pos = kart.transform.position;
                if (d.sqrMagnitude < 25f && dt > 0f)
                {
                    v = d.magnitude / dt;
                    if (v > 1f)
                        way = d.normalized;
                }
            }
            _v = Mathf.Lerp(_v, v, 1f - Mathf.Exp(-8f * dt));
            float k = _v / (float)tune.Top, on = Mathf.Clamp01((k - 0.78f) / 0.45f);
            if (_snd != null)
            {
                _gain = Mathf.Lerp(_gain, Mathf.Clamp01((k - 0.35f) / 0.95f), 1f - Mathf.Exp(-5f * dt));
                // (tucked in behind someone it rises, till the slingshot)
                float tuck = kart != null && (kart.NetFlags & 128) != 0 ? 1f + ((kart.NetFlags >> 14) & 3) : 0f;
                _tuck = Mathf.MoveTowards(_tuck, tuck, dt * 5f);
                _snd.volume = 0.2f * (_gain * _gain + 0.09f * _tuck) * (float)SmuckoDome.Game.Audio.Volumes.Gain("SFX");
                _snd.pitch = 0.75f + 0.55f * _gain + 0.13f * _tuck;
            }
            float fx = (float)UserSettings.FxScale;
            _n = on > 0f && fx > 0f ? _n + ((Calm.On ? 6f + 22f * on * on : 10f + 42f * on * on + (boost ? 26f : 0f))) * fx * dt : 0f;
            for (; _n >= 1f; _n -= 1f)
            {
                // down both sides of the view, over the roadside; never between me and my kart, nor over it
                float side = (Random.value < 0.5f ? -1f : 1f) * Random.Range(3.6f, 7.5f);
                var level = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
                var at = c.position + level * Random.Range(10f, 18f) + Vector3.Cross(Vector3.up, level) * side + Vector3.up * Random.Range(-1.1f, 2.6f);
                var col = new Color(1f, 1f, 1f, Calm.On ? 0.06f + 0.1f * on : (0.1f + 0.2f * on) * (boost ? 1.5f : 1f));
                Made++;
                _ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = -way * (4f + _v * 0.35f), startSize = Random.Range(0.02f, 0.045f), startLifetime = Random.Range((Calm.On ? 0.6f : 0.25f), (Calm.On ? 0.9f : 0.45f)), startColor = col }, 1);
            }
        }
    }
}
