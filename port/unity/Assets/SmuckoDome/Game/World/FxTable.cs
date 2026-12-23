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
            ["boom"] = ("explosion", 0.8f),
            ["_c_boom"] = ("explosion", 0.8f),
            ["splash"] = ("water_splash", 0.8f),
            ["splat"] = ("splat_burst", 0.8f),
            ["steam"] = ("steam", 0.8f),
            ["fire"] = ("fire_burst", 0.7f),
            ["impact_heavy"] = ("hit_heavy", 1.0f),
            ["impact_light"] = ("hit_light", 0.8f),
            ["gust"] = ("wind", 0.8f),
            ["hiccup"] = ("bubbles", 0.6f),
            ["tape"] = ("hit_light", 0.5f),
            // Kart: cartoony (blasts, spin-outs and shields poof in cartoon smoke; hooks and bullets spark)
            ["kart:poof"] = ("cartoon_poof", 0.9f),
            ["kart:boom"] = ("cartoon_explosion", 0.8f),
            ["kart:sparks"] = ("sparks", 0.8f),
            ["kart:fire"] = ("fire_burst", 0.9f),
            ["kart:steam"] = ("cartoon_smoke", 0.9f),
            // the fantasy modes: Neighbor Siege, Lunch Wars, Tower Wars (magic)
            ["siege:boom"] = ("magic_explosion", 0.35f),   // (Hovl's red energy blast is an area spell: ~8 m across at scale 1)
            ["siege:poof"] = ("magic_dust", 0.7f),
            ["siege:splash"] = ("magic_splash", 0.6f),
            ["lunch:poof"] = ("magic_dust", 0.7f),
            ["lunch:boom"] = ("magic_explosion", 0.35f),
            ["ltw:poof"] = ("magic_dust", 0.7f),
            ["tltw:poof"] = ("magic_dust", 0.7f),
            // Lunch Wars shots landing (LunchWorldFx), by what was thrown; zones (ground spells) by kind, sized by their radius
            // (Hovl's circles are ~4 m across at scale 1, its shields 2.8 m)
            ["lunch:hit"] = ("magic_hit", 0.5f),
            ["lunch:hit_zap"] = ("magic_electro", 0.5f),
            ["lunch:hit_water"] = ("magic_frost", 0.5f),
            ["lunch:hit_juice"] = ("magic_fire_hit", 0.5f),
            ["lunch:hit_bubble"] = ("magic_holy", 0.5f),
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
            // Tower Wars: a gadget's shot landing (TwSfx.HitOf), a pest popping
            ["tw:ltw_stun"] = ("magic_star", 0.35f),
            ["tw:ltw_chain"] = ("magic_electro", 0.35f),
            ["tw:ltw_boing"] = ("magic_holy", 0.35f),
            ["tw:ltw_splash"] = ("magic_explosion", 0.25f),
            ["tw:splash"] = ("magic_splash", 0.35f),
            ["tw:ltw_chill"] = ("magic_frost", 0.35f),
            ["tw:ltw_hit"] = ("magic_hit", 0.3f),
            ["tw:pop"] = ("magic_dust", 0.35f),
            // Deadline (realistic): blood on a hit, a fire explosion, smoke
            ["deadline:blood"] = ("blood", 1.2f),
            ["deadline:boom"] = ("fire_explosion", 0.9f),
            ["deadline:poof"] = (FxGrit.Name, 1f),
            ["deadline:spawn"] = ("dust_ground", 0.6f),
            // Sentai (the giant robot fight): big explosions, impacts, ground dust, sparks
            ["sentai:boom"] = ("explosion_big", 1.0f),
            ["sentai:hit"] = ("hit_heavy", 1.6f),
            ["sentai:spark"] = ("sparks", 1.2f),
            ["sentai:dust"] = ("ground_hit", 1.4f),
            // Paintball: the burst where a ball lands (tinted the team's colour)
            ["paintball:splat"] = ("splat_burst", 0.35f),
        };

        static readonly Dictionary<string, GameObject?> _loaded = new Dictionary<string, GameObject?>();
        static readonly List<(GameObject Go, float Until)> _live = new List<(GameObject, float)>();

        /// <summary>At most this many effects at once (a busy Tower Wars lane fires dozens a second).</summary>
        public const int MaxLive = 48;

        /// <summary>(labs, shots) effects started from the table.</summary>
        public static int Played;

        /// <summary>The row for event in mode ("mode:event", else "event"), or null.</summary>
        public static (string Fx, float Scale)? Row(string evt, string mode = "")
        {
            if (mode != "" && Rows.TryGetValue(mode + ":" + evt, out var r))
                return r;
            return Rows.TryGetValue(evt, out var g) ? g : ((string, float)?)null;
        }

        /// <summary>The pack effect for a row, or null (pack not installed, nothing draws).</summary>
        public static GameObject? Prefab(string fx)
        {
            if (!_loaded.TryGetValue(fx, out var p))
                _loaded[fx] = p = Models.Load("fx/" + fx);
            return p;
        }

        /// <summary>Is there a pack effect for this event (in mode)?</summary>
        public static bool Has(string evt, string mode = "") => Row(evt, mode) is { } r && (r.Fx == FxGrit.Name ? Build.Draws : Prefab(r.Fx) != null);

        /// <summary>Plays the event's effect at pos (Godot space), size times its scale, turned to face dir (Godot space;
        /// zero = upright), tinted (null = the pack's colours). False when there is nothing to play: draw the old look.</summary>
        public static bool Play(string evt, Vec3 pos, double size = 1.0, string mode = "", Vec3 dir = default, Color? tint = null)
            => PlayU(evt, pos.ToUnity(), (float)size, mode, dir == default ? Vector3.zero : dir.ToUnity(), tint);

        /// <summary><see cref="Play"/> in Unity space.</summary>
        public static bool PlayU(string evt, Vector3 pos, float size = 1f, string mode = "", Vector3 dir = default, Color? tint = null)
        {
            if (Row(evt, mode) is not { } row)
                return false;
            if (row.Fx == FxGrit.Name)
            {
                if (!Build.Draws)
                    return false;
                Sweep();
                if (_live.Count < MaxLive)
                {
                    _live.Add((FxGrit.Throw(pos, Mathf.Max(0.05f, size * row.Scale), tint), Time.time + FxGrit.Life));
                    Played++;
                }
                return true;
            }
            var prefab = Prefab(row.Fx);
            if (prefab == null)
                return false;
            Sweep();
            if (_live.Count >= MaxLive)
                return true;   // (too many at once: this one is skipped, the old look isn't drawn either)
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
                if (!main.loop)
                    life = Mathf.Max(life, main.duration + main.startLifetime.constantMax + main.startDelay.constantMax);
                else
                    life = Mathf.Max(life, 2.5f);
            }
            if (mode == "kart")
                go.AddComponent<NearFade>();   // (they're driven through at 100 km/h)
            life = Mathf.Min(life, 8f);
            Object.Destroy(go, life);
            _live.Add((go, Time.time + life));
            Played++;
            if (SmuckoDome.Game.Audio.AudioSystem.LogStarts)
                Debug.Log("fx: " + evt + " (" + row.Fx + ") at " + pos.ToString("0.0") + " by " + SmuckoDome.Game.Audio.AudioSystem.Callers());
            return true;
        }

        /// <summary>A looping pack effect (a spell's circle on the ground) for its time, or null: the caller keeps its
        /// own shape. The caller may destroy it sooner.</summary>
        public static GameObject? Hold(string evt, Vec3 pos, double size, double seconds, string mode = "")
        {
            if (Row(evt, mode) is not { } row)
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

        static void Sweep()
        {
            float now = Time.time;
            for (int i = _live.Count - 1; i >= 0; i--)
                if (_live[i].Go == null || now >= _live[i].Until)
                    _live.RemoveAt(i);
        }
    }
}
