using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// A planar mirror for URP (LILITH'S, 2026-12-20: the vampire gag, a wall mirror behind the bartender that shows the room and
    /// the players but not her). Our own, small: Magic Mirror Lite (Digital Ruby) is Built-in only (OnWillRenderObject +
    /// UnityEngine.Camera.Render, CG surface shaders). A hidden camera sits at the game camera's pose reflected in the mirror's plane (a
    /// proper rotation, so its picture is the reflection flipped left to right; Shaders/Mirror.shader samples it at 1 - u in
    /// screen space), with an oblique near plane on the glass (nothing behind the mirror draws) and a culling mask without
    /// <see cref="HiddenLayer"/> (Lilith's: Game/Entities/Lilith.cs puts her body there; what she holds stays on Default and
    /// floats in the glass). It renders at <see cref="Res"/> of the screen's size, in HDR with 4x MSAA, and only while
    /// <see cref="Active"/> (the local viewer is in the room: CasinoArea sets it) and the game camera is in front of the glass
    /// and sees it; otherwise it is off and the glass is plain dark glass. It renders just before the game
    /// camera, from the pose that camera has this frame: no lag. (2026-12-21, the owner: "terrible and distracting": it was 512 px,
    /// aliased, clipped to 8 bits, a frame late, and full of the casino's bright screens: <see cref="MirrorOnly"/>.)
    /// </summary>
    public sealed class PlanarMirror : MonoBehaviour
    {
        /// <summary>The layer a mirror never shows (the vampire's).</summary>
        public const int HiddenLayer = 21;
        /// <summary>Layers no mirror draws besides: UI, the portrait studio's.</summary>
        const int NeverMask = (1 << 5) | (1 << 30);
        /// <summary>The reflection's size, a share of the screen's (the glass is a little soft: more is wasted).</summary>
        public float Res = 0.75f;
        /// <summary>Things only a mirror sees (a curtain drawn over the doorway, so the casino isn't in the glass): switched on just for
        /// its camera.</summary>
        public static readonly System.Collections.Generic.List<Renderer> MirrorOnly = new System.Collections.Generic.List<Renderer>();
        public static void OnlyInMirrors(GameObject? g)
        {
            if (g == null)
                return;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                r.forceRenderingOff = true;
                MirrorOnly.Add(r);
            }
        }

        static void ShowMirrorOnly(bool on)
        {
            MirrorOnly.RemoveAll(r => r == null);
            foreach (var r in MirrorOnly)
                r.forceRenderingOff = !on;
        }
        /// <summary>The lounge's gate: the local viewer is in the mirror's room (set every frame by its room's client code).</summary>
        public static bool Active;
        /// <summary>The lamp whose glow lies on the glass when it isn't reflecting (world).</summary>
        public Vector3 Lamp;
        /// <summary>--mirror-off: antique glass, no reflection (to compare).</summary>
        static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--mirror-off") >= 0;
        /// <summary>Frames this mirror has rendered (labs).</summary>
        public int Rendered { get; private set; }
        /// <summary>Its reflection camera (labs read its culling mask).</summary>
        public UnityEngine.Camera? ReflCam => _cam;
        /// <summary>The mirror the labs look at (the last one made).</summary>
        public static PlanarMirror? Last { get; private set; }

        UnityEngine.Camera? _cam;
        RenderTexture? _rt;
        Renderer _r = null!;
        MaterialPropertyBlock? _mpb;
        UnityEngine.Camera? _main;
        bool _on;
        static readonly int ReflTexId = Shader.PropertyToID("_ReflTex"), OnId = Shader.PropertyToID("_On");
        static Material? _mat;

        /// <summary>The mirror's material (Resources/Mats/Mirror.mat; Shaders/Mirror.shader), or null (no renderer can draw it).</summary>
        public static Material? Material => _mat != null ? _mat : (_mat = Resources.Load<Material>(Mats.Dir + "Mirror"));

        /// <summary>A mirror on this quad (a Quad primitive: its glass faces local -Z, the side it is seen from).</summary>
        public static PlanarMirror? Make(GameObject quad, float res = 0.75f)
        {
            var r = quad.GetComponent<Renderer>();
            var m = Material;
            if (r == null || m == null)
                return null;
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var pm = quad.AddComponent<PlanarMirror>();
            pm.Res = res;
            return pm;
        }

        void Awake()
        {
            _r = GetComponent<Renderer>();
            Last = this;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void End(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam == _cam)
                ShowMirrorOnly(false);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            if (_cam != null)
                _cam.enabled = false;
            Show(false);
        }

        void OnDestroy()
        {
            if (_cam != null)
                Destroy(_cam.gameObject);
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }
        }

        /// <summary>The glass's centre and its normal (toward the room it reflects).</summary>
        Vector3 Origin => transform.position;
        Vector3 Normal => -transform.forward;

        /// <summary>The game camera: the one drawing to the screen with the highest depth (not a reflection, not a portrait).</summary>
        static UnityEngine.Camera? GameCamera()
        {
            var c = UnityEngine.Camera.main;
            if (c != null && c.isActiveAndEnabled && c.targetTexture == null)
                return c;
            UnityEngine.Camera? best = null;
            foreach (var k in UnityEngine.Camera.allCameras)
                if (k.targetTexture == null && k.cameraType == CameraType.Game && k.GetComponent<PlanarMirror.Tag>() == null && (best == null || k.depth > best.depth))
                    best = k;
            return best;
        }

        void LateUpdate()
        {
            _main = GameCamera();
            // (a screenshot's pinned camera is placed just before it renders: judge by where it's pinned, and skip the frustum test)
            var eye = ShotCam.PinnedPos ?? (_main != null ? _main.transform.position : Vector3.zero);
            bool want = !Off && Active && _main != null && Vector3.Dot(eye - Origin, Normal) > 0.05f
                && (ShotCam.PinnedPos != null || GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(_main), _r.bounds));
            if (want)
                Ensure(_main!);
            if (_cam != null)
            {
                _cam.enabled = want;
                if (want)
                    _cam.depth = _main!.depth - 1f;   // (before the game camera, from its pose this frame)
            }
            if (want != _on || !_shown)
                Show(want);
            if (Diag && want && _rt != null && Rendered > 0 && Time.unscaledTime > _diagAt)
            {
                _diagAt = Time.unscaledTime + 3f;
                var prev = RenderTexture.active;
                RenderTexture.active = _rt;
                var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
                RenderTexture.active = prev;
                Color sum = default;
                var px = t.GetPixels();
                foreach (var c in px)
                    sum += c;
                Destroy(t);
                Debug.Log("mirror diag: rendered " + Rendered + ", rt " + _rt.width + "x" + _rt.height + ", mean " + (sum / Mathf.Max(1, px.Length)) + ", cam " + (_cam != null ? _cam.transform.position + " fwd " + _cam.transform.forward + " mask " + _cam.cullingMask + " enabled " + _cam.enabled : "-")
                    + ", main " + (_main != null ? _main.name + " " + _main.transform.position : "-"));
            }
        }

        /// <summary>--mirror-diag: log the reflection's mean colour every 3 s (screenshot runs).</summary>
        static readonly bool Diag = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--mirror-diag") >= 0;
        float _diagAt;

        bool _shown;
        void Show(bool on)
        {
            _shown = true;
            if (on != _on)
                Debug.Log("mirror: " + (on ? "reflecting" : "dark glass") + (_rt != null ? " (" + _rt.width + "x" + _rt.height + ", " + Rendered + " frames so far)" : ""));
            _on = on;
            if (_r == null)
                return;
            _mpb ??= new MaterialPropertyBlock();
            _r.GetPropertyBlock(_mpb);
            _mpb.SetVector("_GlowPos", Lamp);
            _mpb.SetFloat(OnId, on && _rt != null ? 1f : 0f);
            if (_rt != null)
                _mpb.SetTexture(ReflTexId, _rt);
            _r.SetPropertyBlock(_mpb);
        }

        /// <summary>The reflection camera and a texture at the game camera's aspect.</summary>
        void Ensure(UnityEngine.Camera main)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(main.pixelWidth * Res), 256, 2560), h = Mathf.Max(16, Mathf.RoundToInt(w / Mathf.Max(0.2f, main.aspect)));
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null)
                {
                    _rt.Release();
                    Destroy(_rt);
                }
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "mirror", antiAliasing = 4, useMipMap = false };
                _rt.Create();
                if (_cam != null)
                    _cam.targetTexture = _rt;
                Show(_on);
            }
            if (_cam != null)
                return;
            var g = new GameObject("mirror_cam");
            g.transform.SetParent(transform, false);
            g.AddComponent<Tag>();
            _cam = g.AddComponent<UnityEngine.Camera>();
            _cam.enabled = false;
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.02f, 0f, 0.01f);
            _cam.allowHDR = true;
            _cam.allowMSAA = true;
            _cam.useOcclusionCulling = false;
            var ad = g.AddComponent<UniversalAdditionalCameraData>();
            ad.renderPostProcessing = false;
            ad.renderShadows = false;
            ad.antialiasing = AntialiasingMode.None;
            ad.requiresColorOption = CameraOverrideOption.Off;
            ad.requiresDepthOption = CameraOverrideOption.Off;
            Show(_on);
        }

        /// <summary>Just before the reflection renders: its pose from the game camera as drawn, the oblique clip on the glass.</summary>
        void Begin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam || _main == null)
                return;
            ShowMirrorOnly(true);
            var mt = _main.transform;
            var n = Normal;
            var o = Origin;
            // (a screenshot's pinned pose: ShotCam puts it on the game camera only while that one renders)
            var ep = ShotCam.PinnedPos ?? mt.position;
            var er = ShotCam.PinnedPos != null ? ShotCam.PinnedRot : mt.rotation;
            var p = ep - 2f * Vector3.Dot(ep - o, n) * n;
            var f = Vector3.Reflect(er * Vector3.forward, n);
            var u = Vector3.Reflect(er * Vector3.up, n);
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
            cam.cullingMask = MaskFor(_main.cullingMask);
            cam.fieldOfView = _main.fieldOfView;
            cam.aspect = _main.aspect;
            cam.nearClipPlane = _main.nearClipPlane;
            cam.farClipPlane = Mathf.Min(_main.farClipPlane, 60f);
            cam.ResetProjectionMatrix();
            var w2c = cam.worldToCameraMatrix;
            var cp = w2c.MultiplyPoint(o + n * 0.01f);
            var cn = w2c.MultiplyVector(n).normalized;
            cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            Rendered++;
        }

        /// <summary>What a mirror draws, given the game camera's culling mask: the same, plus my own body (layer 20: hidden from my
        /// machine camera, still in the glass), minus the vampire's layer, UI and the portrait studio's.</summary>
        public static int MaskFor(int main) => (main | (1 << 20)) & ~(1 << HiddenLayer) & ~NeverMask;

        /// <summary>The standing mirror's pane: old glass with no reflection, tarnished and near black, a faint warm glow of the lamp at
        /// `lamp` (world) sliding over it. A tall round-ended sheet just in front of the pack's own glass (the Cheval Mirror's
        /// tilting part, its glass facing local +Z; measured from the mesh: 0.82 of its width, 0.93 of its height).</summary>
        public static void AntiquePane(MeshRenderer part, Vector3 lamp)
        {
            if (Material == null)
                return;
            var b = part.localBounds;
            float w = b.extents.x * 0.825f, straight = b.extents.y * 0.64f, top = b.extents.y * 0.93f, z = b.center.z - b.extents.z * 0.28f;
            const int N = 16;
            var v = new System.Collections.Generic.List<Vector3> { new Vector3(0f, 0f, z) };
            for (int side = 1; side >= -1; side -= 2)
                for (int k = 0; k <= N; k++)
                {
                    float a = Mathf.PI * k / N;
                    v.Add(new Vector3(side * Mathf.Cos(a) * w, side * (straight + Mathf.Sin(a) * (top - straight)), z));
                }
            var uv = v.ConvertAll(p => new Vector2(0.5f + p.x / (2f * w), 0.5f + p.y / (2f * top)));
            for (int k = 0; k < v.Count; k++)
                v[k] += new Vector3(b.center.x, b.center.y, 0f);
            var t = new System.Collections.Generic.List<int>();
            for (int k = 1; k < v.Count; k++)
            {
                t.Add(0);
                t.Add(k);
                t.Add(k + 1 < v.Count ? k + 1 : 1);   // (seen from +Z)
            }
            var mesh = new Mesh { name = "antique_pane" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.SetNormals(v.ConvertAll(_ => Vector3.forward));
            mesh.RecalculateBounds();
            var g = new GameObject("antique_pane");
            g.transform.SetParent(part.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            var m = new Material(Material) { name = "antique_glass" };
            m.SetVector("_GlowPos", lamp);
            m.SetFloat("_Cull", 0f);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Marks a reflection camera (never a game camera).</summary>
        public sealed class Tag : MonoBehaviour
        {
        }
    }
}
