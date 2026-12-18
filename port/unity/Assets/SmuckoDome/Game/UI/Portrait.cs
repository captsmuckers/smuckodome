using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/portrait.gd: a character portrait for UI cards (the results card): the player's real look, outfit and team
    /// tint in its own little world, rendered into a texture. Godot gives it its own World3D; here it is a root far below
    /// the yard on its own layer (30), seen only by its own camera and lit by its own key light (portrait.gd's sun: -38 /
    /// 28 degrees, 1.3). shot "head" = head and shoulders (1.85 m off, at 1.28 m), "body" = waist up (3.1 m, at 1.0 m),
    /// fov 30, from the front-right. live keeps it rendering every frame (the podium's animation); otherwise it is posed
    /// 0.35 s into the clip, rendered once and stays a still picture. Null where nothing draws (headless / dedicated).
    /// </summary>
    public sealed class Portrait : IDisposable
    {
        public const int Layer = 30;
        public const float BodyH = 1.7f;
        static int _made;
        public RenderTexture Tex = null!;
        public bool Live;
        public string Look = "", Clip = "", Shot = "";
        GameObject? _root;
        UnityEngine.Camera? _cam;
        CharacterRig? _rig;

        /// <summary>(labs) whether a character model was found for the look.</summary>
        public bool HasModel => _rig != null;

        /// <summary>portrait.gd make(): look (an unknown one falls back to the first), outfit, the team tint (null: none),
        /// the texture's pixels, shot, the clip ("idle" if the model has no such clip), live.</summary>
        public static Portrait? Make(string look, GdDict<string, object?>? outfit, Rgba? tint, Vector2Int px, string shot = "head", string anim = "idle", bool live = false)
        {
            if (!Build.Draws)
                return null;
            var p = new Portrait { Live = live, Shot = shot };
            int n = _made++;
            p._root = new GameObject("portrait_" + n);
            p._root.transform.position = new Vector3(n % 16 * 20f, -5000f - n / 16 * 20f, 0f);
            p.Look = SmuckoDome.Core.Players.Looks.Valid(look) ? look : SmuckoDome.Core.Players.Looks.List[0].Id;
            p._rig = CharacterRig.Build(p._root.transform, p.Look, BodyH);
            if (p._rig != null)
            {
                p._rig.Holder.localPosition = Vector3.zero;   // (models.place: the feet on the floor at the root)
                p._rig.Dress(Cosmetics.Catalog.Clean(outfit ?? new GdDict<string, object?>()));
                if (tint != null)
                    Wear.Tint(p._rig, tint);
                var a = p._rig.Anim;
                p.Clip = a != null && a[anim] != null ? anim : "idle";
                if (a != null && a[p.Clip] != null)
                {
                    a[p.Clip].wrapMode = WrapMode.Loop;
                    a.Play(p.Clip);
                    a[p.Clip].time = 0.35f;   // (a still picture: a pose, not the bind pose)
                    a.Sample();
                    if (!live)
                        a.enabled = false;
                }
            }
            // the key light: portrait.gd's sun (rotation_degrees -38, 28) on this layer only
            var lg = new GameObject("portrait_sun");
            lg.transform.SetParent(p._root.transform, false);
            float yaw = 28f * Mathf.Deg2Rad, pitch = -38f * Mathf.Deg2Rad;
            var fwdGd = new Vector3(-Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), -Mathf.Cos(yaw) * Mathf.Cos(pitch));
            lg.transform.rotation = Quaternion.LookRotation(new Vector3(fwdGd.x, fwdGd.y, -fwdGd.z));
            var sun = lg.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.cullingMask = 1 << Layer;
            sun.shadows = LightShadows.None;
            // the camera
            var cg = new GameObject("portrait_cam");
            cg.transform.SetParent(p._root.transform, false);
            var cam = cg.AddComponent<UnityEngine.Camera>();
            cam.fieldOfView = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            var at = new Vector3(0, shot == "head" ? 1.28f : 1.0f, 0);
            float dist = shot == "head" ? 1.85f : 3.1f;
            cg.transform.localPosition = at + new Vector3(0.18f, 0.12f, -1.0f).normalized * dist;   // (Godot +z toward the viewer = Unity -z)
            cg.transform.LookAt(p._root.transform.TransformPoint(at), Vector3.up);
            p.Tex = new RenderTexture(Math.Max(8, px.x), Math.Max(8, px.y), 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "portrait_" + n };
            cam.targetTexture = p.Tex;
            p._cam = cam;
            SetLayer(p._root.transform, Layer);
            cam.enabled = live;
            if (!live)
                cam.Render();
            return p;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
                SetLayer(t.GetChild(i), layer);
        }

        public void Dispose()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _root = null;
            if (Tex != null)
            {
                Tex.Release();
                UnityEngine.Object.Destroy(Tex);
            }
        }
    }
}
