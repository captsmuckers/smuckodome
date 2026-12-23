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
    /// The lounge has three (2026-12-21, the owner: "the mirror in the corner has no reflections"): the bar's, the standing mirror's
    /// (<see cref="Standing"/>) and the vanity's (<see cref="Shaped"/>), with the same rules, so she is in none of them. At most
    /// <see cref="MaxAtOnce"/> render in a frame, the ones biggest in view; the small ones only within their <see cref="Range"/>. Each
    /// draws only the part of the picture its glass covers. A mirror seen in another is dark glass (its picture is mine, not
    /// the other mirror's).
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
        /// <summary>No more mirrors than this render in one frame.</summary>
        public const int MaxAtOnce = 2;
        /// <summary>How far the tarnish runs in from the frame (0: the material's; the small mirrors' less, or little silver is left).</summary>
        public float Edge;
        /// <summary>From farther than this (m, eye to glass) it's dark glass.</summary>
        public float Range = 100f;
        /// <summary>Every mirror there is.</summary>
        public static readonly System.Collections.Generic.List<PlanarMirror> All = new System.Collections.Generic.List<PlanarMirror>();
        /// <summary>Is it reflecting now? (labs)</summary>
        public bool Reflecting => _on;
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
        static readonly int ReflTexId = Shader.PropertyToID("_ReflTex"), OnId = Shader.PropertyToID("_On"), EdgeId = Shader.PropertyToID("_Edge"), AgeId = Shader.PropertyToID("_Age"), TintId = Shader.PropertyToID("_Tint");
        /// <summary>The small mirrors' silver: brighter than the bar's (their corners are dark: you'd hardly see yourself).</summary>
        /// <summary>Another silver for this one (outdoors, by its own bulbs, the small mirrors' is too bright).</summary>
        public Color? Silver;
        /// <summary>How old its silver is: 1 as the lounge's (tarnish, spots, soft), 0 a clean mirror you can check your hair in.</summary>
        public float Age = 1f;
        static readonly Color SmallTint = new Color(1.6f, 1.44f, 1.37f, 1f);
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
            _want = false;
        }

        void OnEnable()
        {
            All.Add(this);
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void End(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam)
                return;
            ShowMirrorOnly(false);
            foreach (var m in All)
                if (m != this && m._on)
                    m.Dark(false);
        }

        void OnDisable()
        {
            All.Remove(this);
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

        bool _want;
        static int _pickedAt = -1;
        static readonly System.Collections.Generic.List<(float Size, PlanarMirror M)> _picks = new System.Collections.Generic.List<(float, PlanarMirror)>();

        /// <summary>Once a frame: which mirrors reflect (the biggest in view, <see cref="MaxAtOnce"/> of them).</summary>
        static void Pick()
        {
            if (_pickedAt == Time.frameCount)
                return;
            _pickedAt = Time.frameCount;
            _picks.Clear();
            var main = GameCamera();
            // (a screenshot's pinned camera is placed just before it renders: judge by where it's pinned)
            var eye = ShotCam.PinnedPos ?? (main != null ? main.transform.position : Vector3.zero);
            var planes = main == null ? null : ShotCam.PinnedPos == null ? GeometryUtility.CalculateFrustumPlanes(main)
                : GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(ShotCam.PinnedFov > 0f ? ShotCam.PinnedFov : main.fieldOfView, main.aspect, main.nearClipPlane, main.farClipPlane)
                    * Matrix4x4.TRS(eye, ShotCam.PinnedRot, new Vector3(1f, 1f, -1f)).inverse);
            foreach (var m in All)
            {
                m._main = main;
                m._want = false;
                if (Off || !Active || main == null || Vector3.Dot(eye - m.Origin, m.Normal) <= 0.05f)
                    continue;
                float d = Vector3.Distance(eye, m.Origin);
                if (d > m.Range || planes != null && !GeometryUtility.TestPlanesAABB(planes, m._r.bounds))
                    continue;
                _picks.Add((m._r.bounds.size.magnitude / Mathf.Max(0.3f, d), m));
            }
            _picks.Sort((a, b) => b.Size.CompareTo(a.Size));
            for (int i = 0; i < _picks.Count && i < MaxAtOnce; i++)
                _picks[i].M._want = true;
        }

        void LateUpdate()
        {
            Pick();
            bool want = _want;
            if (want && !Mats.NoGraphics)   // (tests: the choice without the picture)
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
            if (Edge > 0f)
            {
                _mpb.SetFloat(EdgeId, Edge);
                _mpb.SetFloat(AgeId, Age);
                _mpb.SetColor(TintId, Silver ?? SmallTint);
            }
            if (_rt != null)
                _mpb.SetTexture(ReflTexId, _rt);
            _r.SetPropertyBlock(_mpb);
        }

        /// <summary>For another mirror's picture: plain dark glass (what this one shows is my view's reflection, not that one's).</summary>
        void Dark(bool on)
        {
            _mpb ??= new MaterialPropertyBlock();
            _r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(OnId, !on && _on && _rt != null ? 1f : 0f);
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
            foreach (var m in All)
                if (m != this && m._on)
                    m.Dark(true);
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
            cam.fieldOfView = ShotCam.PinnedPos != null && ShotCam.PinnedFov > 0f ? ShotCam.PinnedFov : _main.fieldOfView;
            cam.aspect = _main.aspect;
            cam.nearClipPlane = _main.nearClipPlane;
            cam.farClipPlane = Mathf.Min(_main.farClipPlane, 60f);
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.ResetProjectionMatrix();
            var part = Covered(cam.projectionMatrix * cam.worldToCameraMatrix);
            var w2c = cam.worldToCameraMatrix;
            var cp = w2c.MultiplyPoint(o + n * 0.01f);
            var cn = w2c.MultiplyVector(n).normalized;
            var pm = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            if (part.width < 0.999f || part.height < 0.999f)
            {
                // (only the glass's part of the picture, in its own place in the texture: a small mirror culls most of the room)
                float ax = part.x * 2f - 1f, bx = part.xMax * 2f - 1f, ay = part.y * 2f - 1f, by = part.yMax * 2f - 1f;
                var r0 = pm.GetRow(0);
                var r1 = pm.GetRow(1);
                var r3 = pm.GetRow(3);
                pm.SetRow(0, r0 * (2f / (bx - ax)) - r3 * ((ax + bx) / (bx - ax)));
                pm.SetRow(1, r1 * (2f / (by - ay)) - r3 * ((ay + by) / (by - ay)));
                cam.rect = part;
            }
            cam.projectionMatrix = pm;
            Rendered++;
        }

        /// <summary>The part of the reflection's picture the glass covers (0..1, in whole pixels, with a margin for the glass's softness);
        /// the whole picture when the eye is right at it.</summary>
        Rect Covered(Matrix4x4 vp)
        {
            var b = _r.localBounds;
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            for (int k = 0; k < 8; k++)
            {
                var c = transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1)));
                var q = vp * new Vector4(c.x, c.y, c.z, 1f);
                if (q.w < 0.05f)
                    return new Rect(0f, 0f, 1f, 1f);
                float x = q.x / q.w * 0.5f + 0.5f, y = q.y / q.w * 0.5f + 0.5f;
                (x0, y0, x1, y1) = (Mathf.Min(x0, x), Mathf.Min(y0, y), Mathf.Max(x1, x), Mathf.Max(y1, y));
            }
            float w = _rt!.width, h = _rt.height;
            x0 = Mathf.Floor(Mathf.Clamp01(x0 - 0.015f) * w) / w;
            y0 = Mathf.Floor(Mathf.Clamp01(y0 - 0.015f) * h) / h;
            x1 = Mathf.Ceil(Mathf.Clamp01(x1 + 0.015f) * w) / w;
            y1 = Mathf.Ceil(Mathf.Clamp01(y1 + 0.015f) * h) / h;
            return x1 - x0 < 8f / w || y1 - y0 < 8f / h ? new Rect(0f, 0f, 1f, 1f) : Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>What a mirror draws, given the game camera's culling mask: the same, plus my own body (layer 20: hidden from my
        /// machine camera, still in the glass), minus the vampire's layer, UI and the portrait studio's.</summary>
        public static int MaskFor(int main) => (main | (1 << 20)) & ~(1 << HiddenLayer) & ~NeverMask;

        /// <summary>The small mirrors' reflection size and how near they are to reflect.</summary>
        public const float SmallRes = 0.5f, SmallRange = 8f;

        /// <summary>The standing mirror's glass (the Cheval Mirror's tilting part, frame and glass in one mesh, its glass facing local
        /// +Z; measured from the mesh: 0.82 of its width, 0.93 of its height): a tall round-ended pane just in front of the pack's.</summary>
        public static PlanarMirror? Standing(MeshRenderer part, Vector3 lamp)
        {
            var b = part.localBounds;
            float w = b.extents.x * 0.825f, straight = b.extents.y * 0.64f, top = b.extents.y * 0.93f;
            const int N = 16;
            var rim = new System.Collections.Generic.List<Vector2>();
            for (int side = 1; side >= -1; side -= 2)
                for (int k = 0; k <= N; k++)
                {
                    float a = Mathf.PI * k / N;
                    rim.Add(new Vector2(side * Mathf.Cos(a) * w, side * (straight + Mathf.Sin(a) * (top - straight))));
                }
            return Pane(part, new Vector3(b.center.x, b.center.y, b.center.z - b.extents.z * 0.28f), rim, lamp);
        }

        /// <summary>A glass that is a mesh of its own, facing local +Z (the vanity's): a flat pane over it, of its outline (an oval if
        /// the mesh can't be read).</summary>
        public static PlanarMirror? Shaped(MeshRenderer glass, Vector3 lamp)
        {
            var b = glass.localBounds;
            const int N = 72;
            var far = new Vector2[N];   // (the edge's vertex in each direction from the middle)
            var mesh = glass.GetComponent<MeshFilter>() is MeshFilter mf ? mf.sharedMesh : null;
            if (mesh != null && mesh.isReadable)
                foreach (var p in Rim(mesh))
                {
                    var q = new Vector2(p.x - b.center.x, p.y - b.center.y);
                    int k = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(q.y, q.x) / (Mathf.PI * 2f), 1f) * N) % N;
                    if (q.sqrMagnitude > far[k].sqrMagnitude)
                        far[k] = q;
                }
            float half = Mathf.Min(b.extents.x, b.extents.y) * 0.5f;
            var rim = new System.Collections.Generic.List<Vector2>();
            foreach (var q in far)
                if (q.magnitude > half)
                    rim.Add(q);
            if (rim.Count < N / 3)
            {
                rim.Clear();
                for (int k = 0; k < N; k++)
                    rim.Add(new Vector2(Mathf.Cos(Mathf.PI * 2f * k / N) * b.extents.x, Mathf.Sin(Mathf.PI * 2f * k / N) * b.extents.y));
            }
            return Pane(glass, new Vector3(b.center.x, b.center.y, b.max.z + 0.001f), rim, lamp);
        }

        /// <summary>The vertices on an open sheet's edge (an edge of one triangle only, vertices in the same place taken as one).</summary>
        static System.Collections.Generic.List<Vector3> Rim(Mesh mesh)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            Vector3Int At(int i) => Vector3Int.RoundToInt(v[t[i]] * 20000f);
            var uses = new System.Collections.Generic.Dictionary<(Vector3Int, Vector3Int), (int N, int A, int B)>();
            for (int i = 0; i < t.Length; i++)
            {
                int j = i % 3 == 2 ? i - 2 : i + 1;
                var a = At(i);
                var b = At(j);
                if (a == b)
                    continue;
                bool flip = (a.x, a.y, a.z).CompareTo((b.x, b.y, b.z)) > 0;
                var key = flip ? (b, a) : (a, b);
                uses[key] = (uses.TryGetValue(key, out var u) ? u.N + 1 : 1, t[i], t[j]);
            }
            var rim = new System.Collections.Generic.List<Vector3>();
            foreach (var u in uses.Values)
                if (u.N == 1)
                {
                    rim.Add(v[u.A]);
                    rim.Add(v[u.B]);
                }
            return rim;
        }

        /// <summary>A flat mirror pane on this part at `at` (its own axes), facing its +Z, with this outline round its middle.</summary>
        static PlanarMirror? Pane(MeshRenderer part, Vector3 at, System.Collections.Generic.List<Vector2> rim, Vector3 lamp)
        {
            // (a mirror's glass faces its object's -Z, as a Quad's: turned about, so left is right)
            var v = new System.Collections.Generic.List<Vector3> { Vector3.zero };
            var uv = new System.Collections.Generic.List<Vector2> { new Vector2(0.5f, 0.5f) };
            var t = new System.Collections.Generic.List<int>();
            for (int k = 0; k < rim.Count; k++)
            {
                v.Add(new Vector3(-rim[k].x, rim[k].y, 0f));
                // (the shader's tarnish runs in from uv 0 and 1: the outline laid on the square's edge)
                var d = rim[k] / Mathf.Max(1e-5f, Mathf.Max(Mathf.Abs(rim[k].x), Mathf.Abs(rim[k].y)));
                uv.Add(new Vector2(0.5f - 0.5f * d.x, 0.5f + 0.5f * d.y));
                t.Add(0);
                t.Add(1 + k);
                t.Add(1 + (k + 1) % rim.Count);
            }
            var mesh = new Mesh { name = "mirror_pane" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.SetNormals(v.ConvertAll(_ => Vector3.back));
            mesh.RecalculateBounds();
            var g = new GameObject("mirror_pane");
            g.transform.SetParent(part.transform, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>();
            if (!(Make(g, SmallRes) is PlanarMirror pm))
            {
                Destroy(g);
                return null;
            }
            pm.Range = SmallRange;
            pm.Edge = 0.1f;
            pm.Lamp = lamp;
            return pm;
        }

        /// <summary>Marks a reflection camera (never a game camera).</summary>
        public sealed class Tag : MonoBehaviour
        {
        }
    }
}
