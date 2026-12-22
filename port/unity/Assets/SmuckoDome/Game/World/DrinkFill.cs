using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// The drink in the glass (2026-12-21): the bar kit has filled glasses for some of LILITH'S drinks; the others are served in its
    /// empty ones, which used to be so white nobody could tell. Now that they're clear, the liquid is made here: a tapered body
    /// inside the glass, in the drink's colour. Visual only.
    /// </summary>
    public static class DrinkFill
    {
        /// <summary>Drink id -> its colour (alpha below 1: see-through).</summary>
        static readonly Dictionary<string, Rgba> Colours = new Dictionary<string, Rgba>
        {
            ["moon"] = new Rgba(0.62f, 0.6f, 0.72f), ["water"] = new Rgba(0.1f, 0.17f, 0.2f, 0.3f),
            ["pickle"] = new Rgba(0.2f, 0.32f, 0.03f, 0.85f), ["coffee"] = new Rgba(0.09f, 0.045f, 0.022f),
        };

        /// <summary>The empty glasses' insides, as shares of their height: radius at the bottom and at the drink's top, and the
        /// heights of the two (from the kit's meshes, Lilith.Grip's profiles, less the glass's thickness).</summary>
        static readonly Dictionary<string, (float R0, float R1, float Y0, float Y1)> Insides = new Dictionary<string, (float, float, float, float)>
        {
            ["bar/glass"] = (0.2f, 0.262f, 0.07f, 0.84f), ["bar/whisky"] = (0.44f, 0.5f, 0.12f, 0.62f), ["bar/cup"] = (0.36f, 0.44f, 0.1f, 0.84f),
        };

        /// <summary>A beer's head: a pale disc on the liquid, its own piece ("foam", beside it).</summary>
        public static Transform FoamOn(Transform liquid)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (g.TryGetComponent<Collider>(out var c))
            {
                if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
            }
            g.name = "foam";
            var m = Mats.Lit(new Color(0.93f, 0.88f, 0.76f), "beer_foam");
            m.SetFloat("_Smoothness", 0.15f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.transform.SetParent(liquid.parent, false);
            return g.transform;
        }

        /// <summary>The head where the liquid's top is, thicker as the glass fills (level 0..1); full: the liquid's own height scale when full.</summary>
        public static void Foam(Transform liquid, Transform foam, float full, float level)
        {
            var b = liquid.GetComponent<MeshFilter>().sharedMesh.bounds;
            var top = liquid.localPosition + liquid.localRotation * Vector3.Scale(new Vector3(b.center.x, b.max.y, b.center.z), liquid.localScale);
            float thick = b.size.y * full * 0.11f * Mathf.Clamp01(level * 1.6f), wide = b.size.x * liquid.localScale.x * 0.97f;
            foam.localRotation = liquid.localRotation;
            foam.localPosition = top - liquid.localRotation * Vector3.up * (thick * 0.35f);
            foam.localScale = new Vector3(wide, Mathf.Max(1e-4f, thick * 0.5f), wide);
            foam.gameObject.SetActive(level > 0.03f);
        }

        /// <summary>Pours `drink` into a glass just placed upright (Models.Place's holder). Nothing for a glass that comes full.</summary>
        static readonly Dictionary<Material, Material> _china = new Dictionary<Material, Material>();

        public static void Into(GameObject? glass, string model, string? drink)
        {
            if (glass != null && model == "bar/cup" && Build.Draws)
                foreach (var r in glass.GetComponentsInChildren<Renderer>())   // (pure white, it shone like a lamp in her candlelight: old china)
                    if (r.sharedMaterial is Material white)
                    {
                        if (!_china.TryGetValue(white, out var dim) || dim == null)
                            _china[white] = dim = Mats.Tinted(white, new Color(0.34f, 0.3f, 0.24f));
                        r.sharedMaterial = dim;
                    }
            if (glass != null && model == "bar/mug" && Build.Draws)
                foreach (var f in glass.GetComponentsInChildren<MeshFilter>())
                    if (f.name.StartsWith("Liquid", System.StringComparison.Ordinal))
                    {
                        Foam(f.transform, FoamOn(f.transform), f.transform.localScale.y, 1f);
                        break;
                    }
            if (glass == null || drink == null || !Build.Draws || !Colours.TryGetValue(drink, out var c) || !Insides.TryGetValue(model, out var g))
                return;
            float h = 0f;
            foreach (var r in glass.GetComponentsInChildren<Renderer>())
                h = Mathf.Max(h, r.bounds.size.y);
            if (h <= 0f)
                return;
            var body = MeshBuild.Cone(glass.transform, g.R0 * h, g.R1 * h, (g.Y1 - g.Y0) * h, new Vec3(0, g.Y0 * h, 0), c);
            if (body == null)
                return;
            body.name = "drink";
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                var m = Mats.Lit(c.ToUnity(), "drink_" + drink);
                m.SetFloat("_Smoothness", 0.6f);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
