using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// The one material source (the project runs URP 17). Every material built in code starts from a template asset in
    /// Resources/Mats (made by Editor/MatAssets.Make): being assets in Resources, their URP shaders and the keyword
    /// variants they use (opaque, see-through, glowing, vertex colours) are in every player build. Shader.Find on a
    /// name nothing in the build uses returns null in a player, and GameObject.CreatePrimitive's built-in default
    /// material is the Built-in pipeline's Standard shader: both draw magenta (or throw) under URP. So:
    /// <list type="bullet">
    /// <item><see cref="Prim"/> in place of GameObject.CreatePrimitive (a shared white URP Lit material: setting
    /// <c>renderer.material.color</c> afterwards makes the renderer's own copy, as before);</item>
    /// <item><see cref="Lit"/> / <see cref="Unlit"/> for a new material in a Godot colour (alpha &lt; 1: see-through);</item>
    /// <item><see cref="Glow"/> for an emissive one (neon, lamp heads, lava);</item>
    /// <item><see cref="VertexLit"/> / <see cref="VertexUnlit"/> for meshes and lines that carry their own colours.</item>
    /// </list>
    /// </summary>
    public static class Mats
    {
        /// <summary>Resources/Mats/&lt;name&gt;: the templates (Editor/MatAssets.cs writes them).</summary>
        public const string Dir = "Mats/";
        public const string LitName = "Lit", LitClearName = "LitClear", LitGlowName = "LitGlow", LitClearGlowName = "LitClearGlow",
            UnlitName = "Unlit", UnlitClearName = "UnlitClear", UnlitCutoutName = "UnlitCutout", VertexLitName = "VertexLit", VertexUnlitName = "VertexUnlit", OutlineName = "Outline";
        public static readonly string[] All = { LitName, LitClearName, LitGlowName, LitClearGlowName, UnlitName, UnlitClearName, UnlitCutoutName, VertexLitName, VertexUnlitName, OutlineName };

        /// <summary>The URP shader behind each template (the editor makes them from these).</summary>
        public const string LitShader = "Universal Render Pipeline/Lit", UnlitShader = "Universal Render Pipeline/Unlit",
            VertexLitShader = "Universal Render Pipeline/Particles/Simple Lit", VertexUnlitShader = "Universal Render Pipeline/Particles/Unlit",
            OutlineShader = "SmuckoDome/OutlineShell";

        static readonly Dictionary<string, Material?> _tpl = new Dictionary<string, Material?>();
        static Material? _white;

        /// <summary>A template (never edit it: copy it with new Material(...)). Falls back to a shader by name when the
        /// asset is missing (an editor without the assets yet), then to the opaque lit template.</summary>
        public static Material Template(string name)
        {
            if (_tpl.TryGetValue(name, out var m) && m != null)
                return m;
            m = Resources.Load<Material>(Dir + name);
            if (m == null)
            {
                var sh = Shader.Find(name == OutlineName ? OutlineShader : name.StartsWith("Unlit") ? UnlitShader : name.StartsWith("VertexLit") ? VertexLitShader : name.StartsWith("Vertex") ? VertexUnlitShader : LitShader)
                    ?? Shader.Find(LitShader) ?? Shader.Find("Hidden/InternalErrorShader");
                m = new Material(sh) { name = name };
                if (name.Contains("Clear"))
                    SetClear(m);
                if (name.Contains("Cutout"))
                    SetCutout(m);
                if (name.Contains("Glow"))
                    m.EnableKeyword("_EMISSION");
            }
            m = ArtLook.Template(name, m);   // (the art style test, --art=A|B|C: no-op otherwise)
            return (_tpl[name] = m)!;
        }

        /// <summary>The shared white lit material every <see cref="Prim"/> starts with (do not change it).</summary>
        public static Material White => _white != null ? _white : (_white = new Material(Template(LitName)) { name = "white" });

        /// <summary>No graphics device (the dedicated server build, -nographics): nothing is ever drawn.</summary>
        public static bool NoGraphics => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        static readonly Dictionary<PrimitiveType, Mesh?> _meshes = new Dictionary<PrimitiveType, Mesh?>();

        /// <summary>GameObject.CreatePrimitive with a URP material (see the class notes). With no graphics device (the
        /// dedicated server) the same object is put together by hand, the collider and the built-in mesh (mesh colliders
        /// read it) with a renderer that has no material: CreatePrimitive's default material touches a shader, which a
        /// Dedicated Server build strips ("Trying to access a shader but no shaders were included").</summary>
        public static GameObject Prim(PrimitiveType t)
        {
            if (NoGraphics)
                return PrimNoGraphics(t);
            var g = GameObject.CreatePrimitive(t);
            var r = g.GetComponent<Renderer>();
            if (r != null)
                r.sharedMaterial = White;
            return g;
        }

        static GameObject PrimNoGraphics(PrimitiveType t)
        {
            if (!_meshes.TryGetValue(t, out var mesh))
            {
                // (CreatePrimitive's own meshes: "Cylinder.fbx" is another, 2 m wide mesh, "New-Cylinder.fbx" is the primitive's)
                string file = t switch
                {
                    PrimitiveType.Sphere => "New-Sphere.fbx", PrimitiveType.Capsule => "New-Capsule.fbx", PrimitiveType.Cylinder => "New-Cylinder.fbx",
                    PrimitiveType.Plane => "New-Plane.fbx", PrimitiveType.Quad => "Quad.fbx", _ => "Cube.fbx",
                };
                mesh = _meshes[t] = Resources.GetBuiltinResource<Mesh>(file);
            }
            var g = new GameObject(t.ToString());
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().enabled = false;
            switch (t)
            {
                case PrimitiveType.Sphere: g.AddComponent<SphereCollider>(); break;
                case PrimitiveType.Capsule:
                case PrimitiveType.Cylinder: g.AddComponent<CapsuleCollider>().height = 2f; break;   // (as CreatePrimitive: r 0.5, 2 m; a cylinder collides as a capsule)
                case PrimitiveType.Cube: g.AddComponent<BoxCollider>(); break;
                default: g.AddComponent<MeshCollider>().sharedMesh = mesh; break;
            }
            return g;
        }

        static Material Make(string tpl, Color c, string? name)
        {
            var m = new Material(Template(tpl));
            if (name != null)
                m.name = name;
            m.color = c;   // (_BaseColor: [MainColor] in the URP shaders)
            return m;
        }

        /// <summary>A new lit material in colour c (StandardMaterial3D, shaded); alpha &lt; 1 draws see-through.</summary>
        public static Material Lit(Color c, string? name = null) => Make(c.a < 1f ? LitClearName : LitName, c, name);

        /// <summary>A new unshaded material in colour c (shading_mode UNSHADED); alpha &lt; 1 draws see-through.
        /// twoSided: cull_mode DISABLED. additive: blend_mode ADD (see-through only).</summary>
        public static Material Unlit(Color c, string? name = null, bool twoSided = false, bool additive = false)
        {
            var m = Make(c.a < 1f || additive ? UnlitClearName : UnlitName, c, name);
            if (twoSided)
                m.SetFloat("_Cull", (float)CullMode.Off);
            if (additive)
                SetClear(m, true);
            return m;
        }

        /// <summary>A new unshaded material with alpha cut at 0.5 (a texture's see-through parts are holes).</summary>
        public static Material UnlitCutout(Color c, string? name = null) => Make(UnlitCutoutName, c, name);

        /// <summary>Alpha test on (URP _AlphaClip, cutoff 0.5).</summary>
        public static void SetCutout(Material m)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }

        /// <summary>A new lit material in c that glows `emission` (emission_enabled; HDR, so energy &gt; 1 blooms).</summary>
        public static Material Glowing(Color c, Color emission, string? name = null)
        {
            var m = Make(c.a < 1f ? LitClearGlowName : LitGlowName, c, name);
            m.SetColor("_EmissionColor", emission);
            return m;
        }

        /// <summary>Make m glow `emission` (a URP Lit material: the keyword and colour; the variant is in the build through
        /// the LitGlow template).</summary>
        public static void Glow(Material m, Color emission)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>world_buttons.gd _hull_mat: an unshaded hull in c with its front faces culled (a slightly bigger copy of
        /// a box or ball shows only its rim round the real one: the hover outline).</summary>
        public static Material Hull(Color c, string? name = null)
        {
            var m = Make(UnlitName, c, name ?? "hull");
            m.SetFloat("_Cull", (float)CullMode.Front);
            return m;
        }

        /// <summary>teams.gd overlay's outline pass: the mesh grown out by grow metres along its normals, unshaded in c,
        /// front faces culled (SmuckoDome/OutlineShell; an extra material on a renderer).</summary>
        public static Material Outline(Color c, float grow, string? name = null)
        {
            var m = new Material(Template(OutlineName)) { name = name ?? "outline" };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Grow", grow);
            return m;
        }

        /// <summary>A shared lit material that draws a mesh's vertex colours (both sides).</summary>
        public static Material VertexLit() => Template(VertexLitName);

        /// <summary>A new unshaded, see-through material that draws vertex colours times c (lines, trails, sprites).</summary>
        public static Material VertexUnlit(Color c, string? name = null) => Make(VertexUnlitName, c, name);

        static readonly Dictionary<Color, Material> _shared = new Dictionary<Color, Material>();

        /// <summary>The shared lit material in colour c (one per colour, so the static world batches). Never change it in
        /// place: <c>renderer.material</c> makes the renderer's own copy first.</summary>
        public static Material Shared(Color c)
        {
            if (_shared.TryGetValue(c, out var m) && m != null)
                return m;
            return _shared[c] = Lit(c, "shared");
        }

        /// <summary>Paint renderer r its own lit material in c (alpha &lt; 1: see-through).</summary>
        public static Material Paint(Renderer r, Color c)
        {
            var m = Lit(c);
            r.sharedMaterial = m;
            return m;
        }

        /// <summary>renderer.material.color = c, but an alpha below 1 on an opaque material first swaps in the renderer's own
        /// see-through copy (Godot's transparency; once, then only the colour changes).</summary>
        public static void SetColor(Renderer r, Color c)
        {
            var cur = r.sharedMaterial;
            if (c.a < 1f && (cur == null || cur.renderQueue < (int)RenderQueue.Transparent))
            {
                bool unlit = cur != null && cur.shader != null && cur.shader.name.Contains("Unlit");
                bool glow = cur != null && cur.IsKeywordEnabled("_EMISSION");
                var m = unlit ? Unlit(c) : Lit(c);
                if (glow && !unlit)
                {
                    m = Glowing(c, cur!.GetColor("_EmissionColor"));
                }
                r.sharedMaterial = m;
                return;
            }
            r.material.color = c;
        }

        /// <summary>Switch a URP Lit / Unlit / Particles material to see-through (alpha blend, or additive), no depth write.
        /// The editor sets the templates up with this too, so the keyword set matches a variant in the build.</summary>
        public static void SetClear(Material m, bool additive = false, int queueOffset = 0)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            // Straight alpha, as Godot's BLEND_MODE_MIX (specular fades with the alpha too): URP Lit's "preserve specular"
            // (on by default) makes its own validation (the editor's material import, MatAssets.Make) switch the
            // material to premultiplied (SrcBlend One + _ALPHAPREMULTIPLY_ON), so it goes off here, and the templates
            // and the code agree.
            if (m.HasProperty("_BlendModePreserveSpecular"))
                m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
        }

        /// <summary>A copy of m in colour c, keeping its shader and settings (alpha &lt; 1 on an opaque one: see-through).</summary>
        public static Material Tinted(Material m, Color c)
        {
            var n = new Material(m) { color = c };
            if (c.a < 1f && n.renderQueue < (int)RenderQueue.Transparent)
                SetClear(n);
            return n;
        }
    }
}
