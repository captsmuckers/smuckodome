using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// LILITH'S mood (the owner, 2026-12-19: dimmer, warm, intimate; no bloom on the shades and empty glasses). The Bar Pub
    /// Tavern Kit was lit for the Built-in pipeline; under the casino's look (URP, strong bloom) its pendant shades, candle
    /// flames and empty glassware flared white. Every kit piece placed (Models.Placed: the bar's dressing, the drinks
    /// served in kit glasses, what Lilith holds) gets tuned copies of its materials, made once per source material (the
    /// pack's assets are never changed):
    /// - emission down (the pendants' bulbs and shades most), so only a soft glow is left over the bloom threshold;
    /// - glass and glassware: no specular highlights (URP Lit's sun-sized white dots on every rim) and less smoothness;
    /// - lamp shades: matte, a touch darker (the light under them lit them up like bulbs);
    /// - candle flames: smaller and fainter; any light a piece brings: dimmer.
    /// The bar's own lights (the pendants' pools, Lilith's key, the room light over the bar) are dimmed where they're made.
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>The bar's lights against the casino's (1 = as before 2026-12-19).</summary>
        public const float PendantLight = 0.5f, PendantRange = 2.4f, BarRoomLight = 2.4f;
        /// <summary>Candle flames (the gothic packs' flame shaders) at this much of their own brightness (2026-12-21, the owner:
        /// bright dots that lit nothing).</summary>
        public const float FlameDim = 0.45f;

        static bool _moodHooked;

        /// <summary>Hook the tuning in (once; the casino's build calls it before dressing the bar).</summary>
        public static void HookBarMood()
        {
            if (_moodHooked)
                return;
            _moodHooked = true;
            Models.Placed += (name, g) =>
            {
                if (name.StartsWith("bar/", StringComparison.Ordinal))
                    BarMood(name.Substring(4), g);
                else if (name.StartsWith("lounge/", StringComparison.Ordinal))
                    BarMood(LoungeKind(name.Substring(7)), g, true);   // (THE LOUNGE's gothic pieces: the same tuning)
            };
        }

        static readonly Dictionary<(Material, string), Material> _moodMats = new Dictionary<(Material, string), Material>();

        static readonly string[] Glassy = { "glass", "mug", "beer", "whisky", "shot", "flute", "wine", "cocktail", "glassware", "glass_rack", "beer_bottle", "decanter", "bottle", "liquor", "shelf" };

        /// <summary>A lounge piece as the bar mood sees it: its candles as the kit's candle, its chandelier, sconces and lamps as
        /// the pendants (their glass and bulbs toned down), the wine glass and bottle as glass.</summary>
        static string LoungeKind(string piece)
        {
            if (piece.StartsWith("cand", StringComparison.Ordinal) || piece.StartsWith("skull", StringComparison.Ordinal) || piece == "tealight" || piece == "lantern")
                return "candle";
            if (piece == "chandelier" || piece == "sconce" || piece == "pillar_lamp")
                return "pendant_" + piece;
            if (piece.StartsWith("wine", StringComparison.Ordinal))
                return "glass";
            return "lounge_" + piece;
        }

        static string KindOf(string piece)
        {
            if (piece.StartsWith("pendant", StringComparison.Ordinal))
                return "pendant";
            if (piece == "candle")
                return "candle";
            if (piece == "decanter")
                return "decanter";
            foreach (var g in Glassy)
                if (piece.Contains(g))
                    return "glass";
            return "other";
        }

        /// <summary>A placed kit piece's renderers, particles and lights, tuned for the bar's mood.</summary>
        public static void BarMood(string piece, GameObject g, bool lounge = false)
        {
            string kind = KindOf(piece);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer)
                    continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null)
                        continue;
                    if (!_moodMats.TryGetValue((m, kind), out var t))
                        _moodMats[(m, kind)] = t = Tune(m, kind);
                    if (t != m)
                    {
                        mats[i] = t;
                        changed = true;
                    }
                }
                if (changed)
                    r.sharedMaterials = mats;
            }
            foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startSizeMultiplier *= 0.7f;
                var c = main.startColor;
                main.startColor = new ParticleSystem.MinMaxGradient(Fade(c.colorMin, 0.5f), Fade(c.colorMax, 0.5f));
                if (c.mode == ParticleSystemGradientMode.Color)
                    main.startColor = Fade(c.color, 0.5f);
            }
            foreach (var l in g.GetComponentsInChildren<Light>(true))
            {
                if (lounge)
                {
                    // (THE LOUNGE places its own fewer, stronger lights: a light in every candle took the walls' few
                    // per-object light slots and lit nothing but its own wick)
                    l.enabled = false;
                    continue;
                }
                if (kind == "candle")
                {
                    // (the kit's candle light is 8 at 0.7 m: a hot white spot on the slick counter top)
                    l.intensity = 0.7f;
                    l.range = 0.55f;
                    l.color = new Color(1f, 0.62f, 0.3f);
                }
                else
                    l.intensity *= 0.55f;
            }
        }

        static Color Fade(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);

        /// <summary>A tuned copy of m for this kind of piece, or m itself when nothing needs changing.</summary>
        static Material Tune(Material m, string kind)
        {
            if (m.HasProperty("_Intensity") && m.HasProperty("_ColorB"))
            {
                // (Neko Legends' flame: its glow down to a candle's, not a bloom flare)
                var f = new Material(m) { name = m.name + " (bar mood)" };
                f.SetFloat("_Intensity", m.GetFloat("_Intensity") * FlameDim);
                return f;
            }
            if (m.HasProperty("_ColorInner") && m.HasProperty("_ColorOuter"))
            {
                // (PolyKebap's flame card)
                var f = new Material(m) { name = m.name + " (bar mood)" };
                f.SetColor("_ColorInner", m.GetColor("_ColorInner") * FlameDim);
                f.SetColor("_ColorOuter", m.GetColor("_ColorOuter") * FlameDim);
                return f;
            }
            bool emissive = m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor");
            bool transparent = (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) || m.renderQueue >= 2450;
            bool lit = m.HasProperty("_Smoothness");
            bool glass = kind == "glass" && lit;
            bool shade = kind == "pendant" && lit && !transparent;
            bool blood = kind == "decanter" && lit;
            if (!emissive && !glass && !shade && !blood && !(transparent && lit))
                return m;
            if (glass && transparent)
            {
                // see-through glass (2026-12-21, the owner's "solid glowing white" drinks): the kit's glass is a premultiplied
                // see-through Lit whose shader variant isn't in the build, so its white went on top at full strength. The game's
                // own see-through template instead: a cool, thin film with a soft sheen, whatever is in it shows
                var g = SmuckoDome.Game.World.Mats.Lit(new Color(0.34f, 0.41f, 0.45f, 0.2f), m.name + " (bar mood)");
                g.SetFloat("_Smoothness", 0.55f);
                g.SetFloat("_SpecularHighlights", 0f);
                g.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                return g;
            }
            var t = new Material(m) { name = m.name + " (bar mood)" };
            if (emissive)
                t.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * (kind == "pendant" ? 0.12f : kind == "candle" ? 0.45f : 0.6f));
            if (glass || (transparent && lit))
            {
                // the kit's glass is clear (alpha 0) and mirror-smooth (0.94): all it shows is the casino's bright
                // reflections and the lights' highlights, so empty glasses and the pendants' glass shades read white
                // and bloom. Rougher (URP's fresnel falls with smoothness), a faint tint so they still read as glass.
                t.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), transparent ? (kind == "pendant" ? 0.35f : 0.25f) : 0.4f));
                if (t.HasProperty("_SpecularHighlights"))
                    t.SetFloat("_SpecularHighlights", 0f);
                t.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                if (transparent && t.HasProperty("_BaseColor"))
                {
                    var b = m.GetColor("_BaseColor");
                    t.SetColor("_BaseColor", kind == "pendant" ? new Color(0.9f, 0.62f, 0.36f, Mathf.Max(b.a, 0.24f)) : new Color(b.r * 0.85f, b.g * 0.88f, b.b * 0.9f, Mathf.Max(b.a, 0.08f)));
                }
            }
            if (blood)
            {
                // (the decanter of "something very red" read as a white lamp: it's blood-red now, glass and all)
                t.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.45f));
                if (t.HasProperty("_BaseColor"))
                {
                    var b = m.GetColor("_BaseColor");
                    t.SetColor("_BaseColor", new Color(0.42f, 0.02f, 0.05f, Mathf.Max(b.a, 0.75f)));
                }
                if (t.HasProperty("_SpecularHighlights"))
                    t.SetFloat("_SpecularHighlights", 0f);
            }
            if (shade)
            {
                t.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.3f));
                if (t.HasProperty("_BaseColor"))
                    t.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.8f, 0.75f, 0.68f, 1f));
            }
            return t;
        }
    }
}
