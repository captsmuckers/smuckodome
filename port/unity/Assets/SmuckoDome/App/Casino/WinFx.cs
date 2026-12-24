using System.Collections.Generic;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using UnityEngine;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/win_fx.gd: a bet's result shown where it happened, and the casino's pop-up words (casino.gd
    /// pop). WIN: lights, confetti and "+250" rising in gold for everyone in the room (a BIG win: more of everything);
    /// LOSE: only you see yours ("-50" sinking in red); PUSH: only you, a grey "PUSH". No screen text.
    /// P4-CAS-19 calls it; what each one looks like is P4-CAS-25's. Every call is kept in <see cref="Casino.FxLog"/>
    /// (labs, and what CAS-25 draws from).
    /// </summary>
    public static class WinFx
    {
        public enum Kind { Win, Lose, Push, Word }

        public struct Shown
        {
            public Kind Kind;
            public Vec3 Pos;
            public string Text;
            public Rgba Col;
            public bool Mine, Big, Lights;
            public double Size;
        }

        /// <summary>win_fx.gd:19-20 big: 5x the stake, or 500+.</summary>
        public static bool Big(long stake, long net) => net >= 500 || (stake > 0 && net >= stake * 5);

        /// <summary>win_fx.gd:25-32 play: mine = my result (losses and pushes show only to me); lights false = no lamps (the
        /// copy in front of my own camera).</summary>
        public static void Play(Casino c, Vec3 pos, long stake, long pay, bool mine, bool lights = true)
        {
            long net = pay - stake;
            if (net > 0)
                Add(c, new Shown { Kind = Kind.Win, Pos = pos, Text = "+" + SmuckoDome.Core.Economy.ChipsRules.Fmt(net), Mine = mine, Big = Big(stake, net), Lights = lights });
            else if (mine && net < 0)
                Add(c, new Shown { Kind = Kind.Lose, Pos = pos, Text = "-" + SmuckoDome.Core.Economy.ChipsRules.Fmt(-net), Mine = true });
            else if (mine && stake > 0)
                Add(c, new Shown { Kind = Kind.Push, Pos = pos, Text = "PUSH", Col = new Rgba(0.85f, 0.85f, 0.85f), Mine = true });
        }

        /// <summary>win_fx.gd:101-103 word: a word or two that rises and fades.</summary>
        public static void Word(Casino c, Vec3 pos, string text, Rgba col, double size = 1.0) =>
            Add(c, new Shown { Kind = Kind.Word, Pos = pos, Text = text, Col = col, Size = size });

        /// <summary>win_fx.gd:106-128 _number: 96 px at 0.0035 x scale, outline 22, billboard, over everything.</summary>
        static void Number(Transform parent, Vec3 pos, string text, Rgba col, double scale, float dur, float rise)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return;
            SmuckoDome.Game.World.WorldTextRise.Spawn(parent, (pos + Vec3.UnitY * 0.25f).ToUnity(), text, new Color(col.R, col.G, col.B, col.A), 96,
                0.0035 * scale, 22, new Color(0.12f, 0.05f, 0f, 0.95f), dur, rise);
        }

        static void Add(Casino c, Shown s)
        {
            if (c.FxLog.Count >= 200)
                c.FxLog.RemoveAt(0);
            c.FxLog.Add(s);
            if (c.Game.Roster.Dedicated || c.Root == null)
                return;
            // the looks (P4-CAS-25): lamps, confetti, sounds, and the rising number / word (win_fx.gd _number)
            switch (s.Kind)
            {
                case Kind.Win:
                    Number(c.Root, s.Pos, s.Text, new Rgba(1.0f, 0.86f, 0.25f), (s.Big ? 1.6 : 1.0) * (s.Lights ? 1.0 : 0.4), s.Big ? 3.6f : 2.2f, s.Lights ? 0.9f : 0.25f);
                    WinFxPlayer.Win(c.Root, s.Pos, s.Big, s.Mine, s.Lights);
                    break;
                case Kind.Lose:
                    Number(c.Root, s.Pos, s.Text, new Rgba(1.0f, 0.35f, 0.3f), 0.85, 1.8f, -0.35f);
                    WinFxPlayer.Lose(c.Root, s.Pos, long.Parse(s.Text.Substring(1).Replace(",", "")));
                    break;
                case Kind.Push:
                    Number(c.Root, s.Pos, s.Text, s.Col, 0.6, 1.6f, 0f);
                    break;
                case Kind.Word:
                    Number(c.Root, s.Pos, s.Text, s.Col, 0.75 * (s.Size > 0 ? s.Size : 1.0), 2.6f, 0.45f);
                    break;
            }
        }
    }

    /// <summary>
    /// win_fx.gd:35-98 (P4-CAS-25): what a result looks like. A WIN: three coloured lamps taking turns fast (8 steps a
    /// second, fading over 2.2 s, a big win 3.6 s and brighter; Reduce flashing: they come up once, softly, together), a confetti burst (60 bits; big: 160, and 120 more 0.7 s
    /// later), the slot-win sound (big: the fanfare and coins); the copy in front of my own camera has no lamps and no
    /// sound. A LOSS (only mine): one dim, slow red swell and a clunk (a sad trombone past 100). Every piece frees itself.
    /// </summary>
    public sealed class WinFxPlayer : MonoBehaviour
    {
        static readonly Color[] WinCols = { new Color(1.0f, 0.82f, 0.2f), new Color(1.0f, 0.35f, 0.75f), new Color(0.35f, 1.0f, 0.5f), new Color(0.4f, 0.75f, 1.0f) };
        readonly List<Light> _lamps = new List<Light>();
        Light? _pulse;
        ParticleSystem? _again;
        bool _big;
        float _dur, _t, _againAt = -1f;
        int _step = -1;
        readonly bool _calm = SmuckoDome.Game.Feel.Flashing.Reduced;   // (for as long as this one lasts)
        /// <summary>(labs) players alive now.</summary>
        public static int Live;

        public static WinFxPlayer Win(Transform parent, System.Numerics.Vector3 pos, bool big, bool mine, bool lights)
        {
            var go = new GameObject("WinFx");
            go.transform.SetParent(parent, false);
            go.transform.position = pos.ToUnity();
            var p = go.AddComponent<WinFxPlayer>();
            p._big = big;
            p._dur = big ? 3.6f : 2.2f;
            for (int i = 0; i < (lights ? 3 : 0); i++)
            {
                var lg = new GameObject("Lamp" + i);
                lg.transform.SetParent(go.transform, false);
                float a = i * Mathf.PI * 2f / 3f;
                lg.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.8f, 1.2f, -Mathf.Sin(a) * 0.8f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = big ? 5f : 3f;
                l.color = WinCols[i];
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                p._lamps.Add(l);
            }
            Confetti(go.transform, big ? 160 : 60, big, true);
            if (big)
            {
                p._again = Confetti(go.transform, 120, true, false);
                p._againAt = 0.7f;
            }
            if (lights)
            {
                AudioSystem.At(big ? "slot_bigwin" : "slot_win", pos, mine ? 1.0 : 0.6, 1.0);
                if (big)
                    AudioSystem.At("slot_coins", pos, 0.9, 1.0);
            }
            return p;
        }

        public static WinFxPlayer Lose(Transform parent, System.Numerics.Vector3 pos, long lost)
        {
            var go = new GameObject("LoseFx");
            go.transform.SetParent(parent, false);
            go.transform.position = pos.ToUnity();
            var p = go.AddComponent<WinFxPlayer>();
            p._dur = p._calm ? 2.4f : 1.05f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 3f;
            l.color = new Color(1.0f, 0.15f, 0.1f);
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            p._pulse = l;
            if (lost >= 100)
                AudioSystem.At("trombone", pos, 0.45, 1.0);
            else
                AudioSystem.At("clunk", pos, 0.35, 0.8);
            return p;
        }

        /// <summary>0 to 1 in 0.8 s, steady, back to 0 over the last second.</summary>
        static float Swell(float t, float dur) => Mathf.SmoothStep(0f, 1f, t / 0.8f) * Mathf.SmoothStep(0f, 1f, (dur - t) / 1f);

        void OnEnable() => Live++;
        void OnDisable() => Live--;

        void Update() => Step(Time.deltaTime);

        /// <summary>One frame (labs step it by hand).</summary>
        public void Step(float dt)
        {
            _t += dt;
            // FOR A PUBLIC RELEASE: the lively lamps light everything round the machine 8 times a second, over the usual limit of three. "Reduce flashing" is the way out.
            if (_calm)
            {
                if (_pulse != null)
                    _pulse.intensity = 0.7f * Swell(_t, _dur);   // (one soft red swell)
                foreach (var l in _lamps)   // (all three together, each its own colour: up once, steady, and away)
                    l.intensity = (_big ? 0.9f : 0.55f) * Swell(_t, _dur);
            }
            else
            {
                if (_pulse != null)   // up to 1.6 in 0.15 s, down to 0 in 0.9 s
                    _pulse.intensity = _t < 0.15f ? 1.6f * _t / 0.15f : Mathf.Max(0f, 1.6f * (1f - (_t - 0.15f) / 0.9f));
                int steps = (int)(_dur * 8f), k = Mathf.Min((int)(_t / 0.125f), steps);
                if (k != _step && k < steps)
                {
                    _step = k;
                    float fade = 1f - (float)k / steps;
                    for (int i = 0; i < _lamps.Count; i++)
                    {
                        bool on = (k + i) % 3 == 0;
                        _lamps[i].color = WinCols[(k + i) % WinCols.Length];
                        _lamps[i].intensity = on ? (_big ? 2.6f : 1.6f) * fade : 0f;
                    }
                }
            }
            if (_again != null && _againAt >= 0f && _t >= _againAt)
            {
                _againAt = -1f;
                _again.Play();
            }
            if (_t >= _dur)
                Destroy(gameObject);
        }

        /// <summary>win_fx.gd:131-165 _confetti: a one-shot burst of little coloured cards.</summary>
        static Material? _confettiMat;

        static ParticleSystem Confetti(Transform parent, int n, bool big, bool now)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.1f;
            main.startLifetime = big ? 2.6f : 1.8f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(big ? 2.4f : 1.8f, big ? 4.2f : 3.0f);
            main.startSize = 0.035f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 5.5f / 9.81f;
            main.maxParticles = n;
            main.stopAction = ParticleSystemStopAction.None;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 55f;
            sh.radius = 0.25f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // (the cone points up)
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            float spin = calm ? 70f : 540f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin * Mathf.Deg2Rad, spin * Mathf.Deg2Rad);
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 1.5f;
            var g = new Gradient();
            var whole = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            if (calm)   // (each card keeps its own colour: the cloud doesn't run through them)
            {
                g.mode = GradientMode.Fixed;
                g.SetKeys(new[] { new GradientColorKey(WinCols[0], 0.25f), new GradientColorKey(WinCols[1], 0.5f), new GradientColorKey(WinCols[2], 0.75f), new GradientColorKey(WinCols[3], 1f) }, whole);
                main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            else
            {
                g.SetKeys(new[] { new GradientColorKey(WinCols[0], 0f), new GradientColorKey(WinCols[1], 0.25f), new GradientColorKey(WinCols[2], 0.5f),
                    new GradientColorKey(WinCols[3], 0.75f), new GradientColorKey(Color.white, 1f) }, whole);
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = g;
            }
            // (a ParticleSystem's default material is the Built-in pipeline's: magenta squares under URP)
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _confettiMat != null ? _confettiMat
                : (_confettiMat = SmuckoDome.Game.World.Mats.VertexUnlit(Color.white, "confetti"));
            if (now)
                ps.Play();
            return ps;
        }
    }
}
