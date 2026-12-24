using System.Collections.Generic;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Import pass 2 (2026-12-20): the one table from the game's effect events to the effect packs' particle prefabs
    /// (Cartoon FX Remaster Free, Hovl Magic Effects FREE: <c>Assets/ThirdParty/Resources/Models/fx/&lt;name&gt;.prefab</c>,
    /// made by Editor/ThirdPartySetup.Fx.cs). A row is looked up as "mode:event" first (each mode's theme: Deadline
    /// realistic, the fantasy modes magic, Kart cartoony), then "event". <see cref="Play"/> returns false when the event has
    /// no row, the pack isn't installed or nothing draws: the caller then draws what it drew before (its code-made shapes,
    /// or nothing), so the game looks as it did without the packs. Visual only, never networked state.
    /// </summary>
    public static class FxTable
    {
        /// <summary>event -> (effect prefab under Models/fx/, scale at size 1). The size the game passes multiplies it.</summary>
        public static readonly Dictionary<string, (string Fx, float Scale)> Rows = new Dictionary<string, (string, float)>
        {
            // game.gd fx(kind): the shared events every mode sends (GameSession.Fx)
            ["poof"] = (FxGrit.Name, 1f),   // (a few chips and crumbs, no cloud: the owner wants no smoke, and it hid what one was looking at)
            ["lobby:poof"] = ("", 0f),   // (the yard and the casino: nothing. A thing that is put back, a bounce, a bag on the board, a change of clothes: each made a grey cloud, and the owner wants no smoke)
            ["boom"] = (FxBlast.Name, 1.3f),
            ["_c_boom"] = (FxBlast.Name, 1.3f),
            ["splash"] = ("water_splash", 0.8f),
            ["splat"] = ("splat_burst", 0.8f),
            ["steam"] = ("steam", 0.8f),
            ["fire"] = (FxBlast.Name, 0.8f),
            ["impact_heavy"] = (FxGrit.Name, 0.7f),
            ["impact_light"] = (FxGrit.Name, 0.35f),
            ["gust"] = ("wind", 0.8f),
            ["hiccup"] = ("bubbles", 0.6f),
            ["tape"] = (FxGrit.Name, 0.25f),
            ["hoop"] = ("sparks", 0.45f),   // (the yard: a ball through the ring)
            // Kart: cartoony (blasts, spin-outs and shields poof in cartoon smoke; hooks and bullets spark)
            ["kart:poof"] = ("cartoon_poof", 0.9f),
            ["kart:boom"] = (FxBlast.Name, 1.5f),
            ["kart:sparks"] = ("sparks", 0.8f),
            ["kart:fire"] = ("fire_burst", 0.9f),
            ["kart:steam"] = ("cartoon_smoke", 0.9f),
            // the fantasy modes: Neighbor Siege, Lunch Wars, Tower Wars (magic)
            ["siege:boom"] = (FxBlast.Name, 1.0f),
            ["siege:poof"] = ("magic_dust", 0.7f),
            ["siege:splash"] = ("magic_splash", 0.6f),
            ["lunch:poof"] = ("magic_dust", 0.7f),
            ["lunch:boom"] = (FxBlast.Name, 1.1f),
            ["ltw:poof"] = ("magic_dust", 0.7f),
            ["tltw:poof"] = ("magic_dust", 0.7f),
            // Lunch Wars shots landing (LunchWorldFx), by what was thrown
            ["lunch:hit"] = ("magic_hit", 0.5f),
            ["lunch:hit_zap"] = ("magic_frost", 0.5f),
            ["lunch:hit_water"] = ("magic_frost", 0.5f),
            ["lunch:hit_juice"] = ("magic_fire_hit", 0.5f),
            ["lunch:hit_bubble"] = ("magic_holy", 0.5f),
            // Tower Wars: a gadget's shot landing (TwSfx.HitOf), a pest popping
            ["tw:ltw_stun"] = ("magic_star", 0.35f),
            ["tw:ltw_chain"] = ("magic_frost", 0.35f),
            ["tw:ltw_boing"] = ("magic_holy", 0.35f),
            ["tw:ltw_splash"] = ("magic_explosion", 0.25f),
            ["tw:splash"] = ("magic_splash", 0.35f),
            ["tw:ltw_chill"] = ("magic_frost", 0.35f),
            ["tw:ltw_hit"] = ("magic_hit", 0.3f),
            ["tw:pop"] = ("magic_dust", 0.35f),
            // Deadline (realistic): blood on a hit, a fire explosion, smoke
            ["deadline:blood"] = ("blood", 1.2f),
            ["deadline:boom"] = (FxBlast.Name, 1.6f),
            ["deadline:poof"] = (FxGrit.Name, 1f),
            ["deadline:spawn"] = ("dust_ground", 0.6f),
            // Sentai (the giant robot fight): big explosions, impacts, ground dust, sparks
            ["sentai:boom"] = ("explosion_big", 1.0f),
            ["sentai:hit"] = (FxGrit.Name, 1f),
            ["sentai:spark"] = ("sparks", 1.2f),
            ["sentai:dust"] = ("dust_ground", 0.8f),
            // Paintball: the burst where a ball lands (tinted the team's colour)
            ["paintball:splat"] = ("splat_burst", 0.35f),
        };

        /// <summary>What the lively look plays instead of a row above (Reduce flashing off): the packs' hits, smoke puffs, electricity and magic circles.</summary>
        public static readonly Dictionary<string, (string Fx, float Scale)> Lively = new Dictionary<string, (string, float)>
        {
            ["poof"] = ("smoke_puff", 0.8f),
            ["lobby:poof"] = ("smoke_puff", SmallPuff),   // (the yard and the casino: a small puff; at 0.8 a bag at the prize cage filled the picture)
            ["deadline:poof"] = ("smoke_puff", 0.7f),
            ["impact_heavy"] = ("hit_heavy", 1.0f),
            ["impact_light"] = ("hit_light", 0.8f),
            ["tape"] = ("hit_light", 0.5f),
            ["lunch:hit_zap"] = ("magic_electro", 0.5f),
            ["tw:ltw_chain"] = ("magic_electro", 0.35f),
            // (ground spells by kind, sized by their radius: Hovl's circles are ~4 m across at scale 1, its shields 2.8 m)
            ["lunch:zone_heal"] = ("magic_heal_circle", 0.5f),
            ["lunch:zone_volcano"] = ("magic_fire_circle", 0.5f),
            ["lunch:zone_glue"] = ("magic_frost_circle", 0.5f),
            ["lunch:zone_suds"] = ("magic_frost_circle", 0.5f),
            ["lunch:zone_marbles"] = ("magic_circle", 0.5f),
            ["lunch:zone_juice"] = ("magic_fire_circle", 0.5f),
            ["lunch:zone_taunt"] = ("magic_red_circle", 0.5f),
            ["lunch:zone_warn"] = ("magic_red_circle", 0.5f),
            ["lunch:zone_bubble"] = ("magic_shield", 0.7f),
            ["lunch:zone_timeout"] = ("magic_shield_gold", 0.7f),
        };
        const float SmallPuff = 0.16f;

        /// <summary>The same explosions from the packs, tamed, as they were on 2026-12-23: shown instead when <see cref="FxBlast.Strength"/> is 0.</summary>
        public static readonly Dictionary<string, (string Fx, float Scale)> Tamed = new Dictionary<string, (string, float)>
        {
            ["boom"] = ("explosion", 0.8f),
            ["_c_boom"] = ("explosion", 0.8f),
            ["fire"] = ("fire_burst", 0.7f),
            ["kart:boom"] = ("cartoon_explosion", 0.8f),
            ["siege:boom"] = ("magic_explosion", 0.35f),
            ["lunch:boom"] = ("magic_explosion", 0.35f),
            ["deadline:boom"] = ("fire_explosion", 0.9f),
        };

        static readonly Dictionary<string, GameObject?> _loaded = new Dictionary<string, GameObject?>();
        static readonly List<(GameObject Go, float Until, string Fx, float Born)> _live = new List<(GameObject, float, string, float)>();

        /// <summary>At most this many effects at once (a busy Tower Wars lane fires dozens a second); with Reduce flashing half as many.</summary>
        public const int MaxLively = 48, MaxCalm = 24;
        static int MaxLive => SmuckoDome.Game.Feel.Flashing.Reduced ? MaxCalm : MaxLively;
        const float NearSq = 2.5f * 2.5f;
        /// <summary>Reduce flashing only: within any two seconds near me and in sight: two explosions, four of the rest, six handfuls of chips are drawn
        /// in full (<see cref="FxLimit"/>: one more shows a dim ring, never nothing).</summary>
        static readonly FxLimit _big = new FxLimit(2), _small = new FxLimit(4), _chips = new FxLimit(6);

        /// <summary>An explosion or a burst of fire: large and bright.</summary>
        public static bool IsBig(string fx) => fx == FxBlast.Name || fx.Contains("explosion") || fx.StartsWith("fire_");

        /// <summary>(labs, shots) effects started from the table.</summary>
        public static int Played;

        /// <summary>The row for event in mode ("mode:event", else "event"), or null.</summary>
        public static (string Fx, float Scale)? Row(string evt, string mode = "")
        {
            return (mode != "" ? Find(mode + ":" + evt) : null) ?? Find(evt);
        }

        static (string Fx, float Scale)? Find(string key)
        {
            if (!SmuckoDome.Game.Feel.Flashing.Reduced && Lively.TryGetValue(key, out var l))
                return l;
            if (!Rows.TryGetValue(key, out var r))
                return null;
            return r.Fx == FxBlast.Name && FxBlast.Strength <= 0f && Tamed.TryGetValue(key, out var t) ? t : r;
        }

        /// <summary>The pack effect for a row, or null (pack not installed, nothing draws).</summary>
        public static GameObject? Prefab(string fx)
        {
            if (!_loaded.TryGetValue(fx, out var p))
                _loaded[fx] = p = Models.Load("fx/" + fx);
            return p;
        }

        /// <summary>Is there a pack effect for this event (in mode)?</summary>
        public static bool Has(string evt, string mode = "") => Row(evt, mode) is { } r && (r.Fx == FxGrit.Name || r.Fx == FxBlast.Name ? Build.Draws : Prefab(r.Fx) != null);

        /// <summary>Plays the event's effect at pos (Godot space), size times its scale, turned to face dir (Godot space;
        /// zero = upright), tinted (null = the pack's colours). False when there is nothing to play: draw the old look.</summary>
        public static bool Play(string evt, Vec3 pos, double size = 1.0, string mode = "", Vec3 dir = default, Color? tint = null)
            => PlayU(evt, pos.ToUnity(), (float)size, mode, dir == default ? Vector3.zero : dir.ToUnity(), tint);

        /// <summary><see cref="Play"/> in Unity space.</summary>
        public static bool PlayU(string evt, Vector3 pos, float size = 1f, string mode = "", Vector3 dir = default, Color? tint = null)
        {
            if (Row(evt, mode) is not { } row)
                return false;
            if (row.Fx == "")
                return true;   // (this mode shows nothing for it)
            if (row.Fx == FxGrit.Name)
            {
                if (!Build.Draws)
                    return false;
                Sweep();
                switch (Limit(_chips, row.Fx, pos))
                {
                    case FxShow.Full:
                        _live.Add((FxGrit.Throw(pos, Mathf.Max(0.05f, size * row.Scale), tint), Time.time + FxGrit.Life, row.Fx, Time.time));
                        Played++;
                        break;
                    case FxShow.Soft:
                        CalmFx.Ring(pos, Mathf.Clamp(0.7f * Mathf.Sqrt(size * row.Scale), 0.2f, 1.2f), tint ?? new Color(0.55f, 0.48f, 0.4f));
                        break;
                }
                return true;
            }
            if (row.Fx == FxBlast.Name)
            {
                if (!Build.Draws)
                    return false;
                Sweep();
                float r = row.Scale * Mathf.Sqrt(Mathf.Max(0.05f, size));
                bool mark = mode != "lobby" && size > 0.5f;   // (not on the bar for a burning drink)
                switch (Limit(_big, row.Fx, pos))
                {
                    case FxShow.Full:
                        _live.Add((FxBlast.Boom(pos, r, mark), Time.time + FxBlast.RingLife, row.Fx, Time.time));
                        Clouds(evt, mode, pos, size);
                        Played++;
                        break;
                    case FxShow.Soft:
                        FxBlast.Warn(pos, r, mark);
                        break;
                }
                return true;
            }
            var prefab = Prefab(row.Fx);
            if (prefab == null)
                return false;
            Sweep();
            bool big = IsBig(row.Fx);
            switch (Limit(big ? _big : _small, row.Fx, pos))
            {
                case FxShow.Nothing:
                    return true;   // (out of sight, or it's playing here already; the old look isn't drawn either)
                case FxShow.Soft:
                    CalmFx.Ring(pos, Mathf.Clamp((big ? 2.4f : 0.8f) * Mathf.Sqrt(size), 0.3f, 5f), tint ?? (big ? new Color(0.75f, 0.42f, 0.18f) : new Color(0.5f, 0.5f, 0.52f)));
                    return true;
            }
            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
            var go = Object.Instantiate(prefab, pos, rot);
            go.transform.localScale = prefab.transform.localScale * Mathf.Max(0.05f, size * row.Scale);
            float life = 1f;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                if (tint is Color c)
                {
                    var sc = main.startColor;
                    main.startColor = sc.mode == ParticleSystemGradientMode.Color ? new ParticleSystem.MinMaxGradient(c * new Color(1, 1, 1, sc.color.a)) : new ParticleSystem.MinMaxGradient(c);
                }
                life = Mathf.Max(life, SmuckoDome.Game.Feel.Flashing.Reduced ? Calm(ps) : Once(ps));
            }
            if (mode == "kart")
                go.AddComponent<NearFade>();   // (they're driven through at 100 km/h)
            life = Mathf.Min(life, 8f);
            Object.Destroy(go, life);
            _live.Add((go, Time.time + life, row.Fx, Time.time));
            Played++;
            if (SmuckoDome.Game.Audio.AudioSystem.LogStarts)
                Debug.Log("fx: " + evt + " (" + row.Fx + ") at " + pos.ToString("0.0") + " by " + SmuckoDome.Game.Audio.AudioSystem.Callers());
            return true;
        }

        /// <summary>An explosion's smoke and sparks: the pack's, without its flash parts (the flash is <see cref="FxBlast"/>'s one core).</summary>
        static void Clouds(string evt, string mode, Vector3 pos, float size)
        {
            string own = mode + ":" + evt;
            if (!(mode != "" && Tamed.TryGetValue(own, out var row)) && !Tamed.TryGetValue(evt, out row))
                return;
            var prefab = Prefab(row.Fx);
            if (prefab == null)
                return;
            var go = Object.Instantiate(prefab, pos, Quaternion.identity);
            go.transform.localScale = prefab.transform.localScale * Mathf.Max(0.05f, size * row.Scale);
            float life = 1f;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                life = Mathf.Max(life, SmuckoDome.Game.Feel.Flashing.Reduced ? Calm(ps, 1.3f) : Once(ps, false));
            }
            if (mode == "kart")
                go.AddComponent<NearFade>();
            Object.Destroy(go, Mathf.Min(life, 6f));
        }

        /// <summary>How the effect fx at pos is shown now.</summary>
        static FxShow Limit(FxLimit limit, string fx, Vector3 pos)
        {
            // FOR A PUBLIC RELEASE: without Reduce flashing nothing limits how many go off at once; many explosions in a row can pass three flashes a second.
            if (!SmuckoDome.Game.Feel.Flashing.Reduced)
                return _live.Count < MaxLive || fx == FxBlast.Name ? FxShow.Full : FxShow.Nothing;
            bool here = false;
            foreach (var l in _live)   // (hits in a row are one soft cloud, not a flicker of them)
                here |= l.Go != null && l.Fx == fx && Time.time - l.Born < (fx == FxBlast.Name ? FxBlast.WarnRise : FxLimit.Fresh) && (l.Go.transform.position - pos).sqrMagnitude < NearSq;
            var cam = UnityEngine.Camera.main;
            var view = cam == null ? FxView.Near : FxLimit.View(pos, cam.transform.position, cam.transform.forward);
            return limit.Next(view, here, _live.Count < MaxLive, Time.time);
        }

        /// <summary>A looping pack effect (a spell's circle on the ground) for its time, or null: the caller keeps its own shape (Reduce flashing: always;
        /// their lights start over and over). The caller may destroy it sooner.</summary>
        public static GameObject? Hold(string evt, Vec3 pos, double size, double seconds, string mode = "")
        {
            if (SmuckoDome.Game.Feel.Flashing.Reduced || Row(evt, mode) is not { } row)
                return null;
            var prefab = Prefab(row.Fx);
            if (prefab == null)
                return null;
            var go = Object.Instantiate(prefab, pos.ToUnity(), Quaternion.identity);
            go.transform.localScale = prefab.transform.localScale * Mathf.Max(0.05f, (float)size * row.Scale);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            Object.Destroy(go, Mathf.Clamp((float)seconds, 0.1f, 120f));
            Played++;
            return go;
        }

        /// <summary>The lively look: a pack's part as it was made, flash and all, but played once (some of them are loops, and burst again every second).
        /// flash false: without its flash part (an explosion has its own core, FxBlast). Returns how long it takes in seconds.</summary>
        static float Once(ParticleSystem ps, bool flash = true)
        {
            var main = ps.main;
            float life = main.startLifetime.constantMax;
            if (!flash && IsFlash(life, main.startSize.constantMax))
            {
                var em = ps.emission;
                em.enabled = false;
                return 0f;
            }
            main.loop = false;
            return main.duration + life + main.startDelay.constantMax;
        }

        /// <summary>
        /// Reduce flashing: the packs' effects without their flashes: one run, never a loop that
        /// starts over; parts that are only a flash (gone within a fifth of a second, or big and gone within a third) don't
        /// play; the rest runs slowly enough to last about two seconds, comes up and goes softly, dimmer, and without the
        /// white start. Returns how long the part takes in seconds (0: it doesn't play).
        /// </summary>
        public static float Calm(ParticleSystem ps, float secs = CalmLife)
        {
            var main = ps.main;
            float life = main.startLifetime.constantMax, size = main.startSize.constantMax;
            if (IsFlash(life, size))
            {
                var em = ps.emission;
                em.enabled = false;
                if (ps.TryGetComponent<ParticleSystemRenderer>(out var r))
                    r.enabled = false;
                return 0f;
            }
            main.loop = false;
            main.prewarm = false;
            float speed = Mathf.Clamp(life / secs, 0.12f, 1f);
            main.simulationSpeed = speed;
            var sc = main.startColor;
            if (sc.mode == ParticleSystemGradientMode.Color)
                main.startColor = new ParticleSystem.MinMaxGradient(Dim(sc.color));
            else if (sc.mode == ParticleSystemGradientMode.TwoColors)
                main.startColor = new ParticleSystem.MinMaxGradient(Dim(sc.colorMin), Dim(sc.colorMax));
            var col = ps.colorOverLifetime;
            var had = col.enabled && col.color.mode == ParticleSystemGradientMode.Gradient ? col.color.gradient : null;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Soft(had));
            return (main.duration + life + main.startDelay.constantMax) / speed;
        }

        public const float CalmLife = 2f;

        /// <summary>A part that is only a flash: its life (s) and size (m, before the row's scale).</summary>
        public static bool IsFlash(float life, float size) => life <= 0.2f || (life < 0.35f && size >= 1f);

        static Color Dim(Color c) => new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, c.a * 0.6f);

        /// <summary>A part's colours over its life, softly in (a quarter of it) and out (the last third), a near-white start
        /// replaced by the first real colour after it.</summary>
        public static Gradient Soft(Gradient? had)
        {
            var g = new Gradient();
            var ck = had != null ? had.colorKeys : new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
            bool White(Color c) => Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.8f;
            for (int i = 0; i < ck.Length; i++)
                if (White(ck[i].color))
                    foreach (var k in ck)
                        if (!White(k.color))
                        {
                            ck[i].color = k.color;
                            break;
                        }
            float A(float t) => had != null ? had.Evaluate(t).a : 1f;
            g.SetKeys(ck, new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(Mathf.Max(A(0.25f), A(0.1f)), 0.25f), new GradientAlphaKey(A(0.45f), 0.45f),
                new GradientAlphaKey(A(0.65f), 0.65f), new GradientAlphaKey(0f, 1f),
            });
            return g;
        }

        static void Sweep()
        {
            float now = Time.time;
            for (int i = _live.Count - 1; i >= 0; i--)
                if (_live[i].Go == null || now >= _live[i].Until)
                    _live.RemoveAt(i);
        }
    }
}
