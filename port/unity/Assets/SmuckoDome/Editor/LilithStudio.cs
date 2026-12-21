using System;
using System.IO;
using SmuckoDome.Game.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Studio pictures of the bartender (the installed pack only), to compare her URP materials with the seller's HDRP
    /// renders: a dark red backdrop, a soft key, a fill and a rim, no post. Needs graphics (run under Xvfb, without
    /// -nographics):
    /// <c>Unity -batchmode -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.LilithStudio.Shots -- --out=DIR [--lilith-face=jawOpen:1]</c>.
    /// Writes DIR/studio_full.png, studio_medium.png, studio_face.png (and studio_back.png). Without the pack it does nothing.
    /// </summary>
    public static class LilithStudio
    {
        /// <summary>A contact sheet of the bar kit's pieces (Resources/Models/bar; <c>--group=G</c> for another group, e.g. casino
        /// or kart), each seen from its front (-Z) at three quarters, to check the conversion and which way each piece faces:
        /// DIR/&lt;group&gt;_&lt;name&gt;.png.</summary>
        public static void BarSheet()
        {
            string outDir = ".", group = "bar";
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--out=", StringComparison.Ordinal)) outDir = a.Substring(6);
                if (a.StartsWith("--group=", StringComparison.Ordinal)) group = a.Substring(8);
            }
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);
            var lg = new GameObject("sun").AddComponent<Light>();
            lg.type = LightType.Directional;
            lg.transform.rotation = Quaternion.Euler(40, 30, 0);
            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            foreach (var p in Resources.LoadAll<GameObject>("Models/" + group))
            {
                var g = UnityEngine.Object.Instantiate(p);
                var rs = g.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { UnityEngine.Object.DestroyImmediate(g); continue; }
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float d = b.extents.magnitude * 2.6f + 0.2f;
                cam.transform.position = b.center + new Vector3(0.45f, 0.35f, -1f).normalized * d;
                cam.transform.LookAt(b.center);
                cam.fieldOfView = 40f;
                var rt = new RenderTexture(512, 512, 24) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(512, 512, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                File.WriteAllBytes(Path.Combine(outDir, group + "_" + p.name + ".png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(g);
            }
        }

        /// <summary>Measures her walk clips' root motion at her game size (1.86 m; prints "LilithStudio: walk ..." per clip: length,
        /// distance, average speed, turn), the numbers Core BarRules' walk timing is set from. No graphics needed.</summary>
        public static void MeasureWalk()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            if (prefab == null || ctl == null)
            {
                Debug.Log("LilithStudio: no bartender / clips installed");
                return;
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var her = UnityEngine.Object.Instantiate(prefab);
            var bounds = new Bounds(her.transform.position, Vector3.zero);
            foreach (var r in her.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(r.bounds);
            float k = Lilith.Height / Mathf.Max(0.01f, bounds.size.y);
            her.transform.localScale *= k;
            var anim = her.GetComponentInChildren<Animator>();
            anim.runtimeAnimatorController = ctl;
            anim.applyRootMotion = true;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Debug.Log("LilithStudio: scale " + k + " humanScale " + anim.humanScale);
            foreach (var c in ctl.animationClips)
            {
                if (!c.name.Contains("Walk") && !c.name.Contains("Catwalk"))
                    continue;
                anim.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anim.Rebind();
                anim.Play(c.name, 0, 0f);
                anim.Update(0f);
                var p0 = anim.transform.position;
                float path = 0f, dt = 1f / 60f;
                var prev = p0;
                for (float t = 0; t < c.length; t += dt)
                {
                    anim.Update(dt);
                    path += Vector3.Distance(prev, anim.transform.position);
                    prev = anim.transform.position;
                }
                var d = anim.transform.position - p0;
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "LilithStudio: walk {0}: len {1:0.000} s, moved ({2:0.000},{3:0.000}) = {4:0.000} m, path {5:0.000} m, avg {6:0.000} m/s, turn {7:0.0} deg, clip.averageSpeed {8}",
                    c.name, c.length, d.x, d.z, new Vector2(d.x, d.z).magnitude, path, path / Mathf.Max(0.01f, c.length), anim.transform.eulerAngles.y, c.averageSpeed));
            }
            UnityEngine.Object.DestroyImmediate(her);
        }

        public static void Shots()
        {
            string outDir = ".";
            string prefix = "studio";
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--out=", StringComparison.Ordinal)) outDir = a.Substring(6);
                if (a.StartsWith("--prefix=", StringComparison.Ordinal)) prefix = a.Substring(9);
            }
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null)
            {
                Debug.Log("LilithStudio: no bartender installed");
                return;
            }
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.3f, 0.3f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.12f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.04f, 0.04f);
            var her = UnityEngine.Object.Instantiate(prefab);
            her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180f, 0));   // (the model faces +Z; the camera is at -Z)
            var b = Lilith.Attach(her);
            // --play=action --at=seconds: pose her that far into an action (an animation check); else 1 s of idling
            string play = "";
            float at = 1f;
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--play=", StringComparison.Ordinal)) play = a.Substring(7);
                if (a.StartsWith("--at=", StringComparison.Ordinal)) float.TryParse(a.Substring(5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at);
            }
            if (play != "")
                Debug.Log("LilithStudio: play " + play + " " + b.Play(play) + " (" + b.Acting + ")");
            for (int i = 0; i < Mathf.RoundToInt(at * 30f); i++)
                b.Step(1f / 30f);
            var head = her.GetComponentInChildren<Animator>()?.GetBoneTransform(HumanBodyBones.Head);
            float hy = head != null ? head.position.y : 1.6f;

            // backdrop: a curved-ish red-black wall behind her
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 2.2f), Quaternion.identity);
            wall.transform.localScale = new Vector3(8f, 5f, 1f);
            var wm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            wm.SetColor("_BaseColor", new Color(0.22f, 0.02f, 0.025f));
            wm.SetFloat("_Smoothness", 0.2f);
            wall.GetComponent<Renderer>().sharedMaterial = wm;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            var fm = new Material(wm);
            fm.SetColor("_BaseColor", new Color(0.05f, 0.02f, 0.02f));
            floor.GetComponent<Renderer>().sharedMaterial = fm;

            Light L(string n, LightType t, Color c, float i, Vector3 pos, Vector3 look, bool shadows)
            {
                var g = new GameObject(n);
                var l = g.AddComponent<Light>();
                l.type = t;
                l.color = c;
                l.intensity = i;
                l.range = 10f;
                l.spotAngle = 60f;
                l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                g.transform.position = pos;
                g.transform.LookAt(look);
                return l;
            }
            var key = L("key", LightType.Directional, new Color(1f, 0.96f, 0.92f), 1.25f, new Vector3(-1.5f, 3f, -2.5f), new Vector3(0, 1.2f, 0), true);
            L("fill", LightType.Directional, new Color(0.85f, 0.88f, 1f), 0.35f, new Vector3(2f, 1.5f, -2f), new Vector3(0, 1.3f, 0), false);
            L("rim", LightType.Directional, new Color(1f, 0.55f, 0.5f), 0.9f, new Vector3(1.2f, 2.5f, 2.5f), new Vector3(0, 1.4f, 0), false);

            var cg = new GameObject("cam");
            var cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.01f, 0.01f);
            cam.nearClipPlane = 0.02f;
            cam.allowMSAA = true;
            void Shot(string name, Vector3 at, Vector3 look, float fov, int w = 1280, int h = 1280)
            {
                cam.fieldOfView = fov;
                cg.transform.position = at;
                cg.transform.LookAt(look);
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, prefix + "_" + name + ".png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            Shot("warmup", new Vector3(0, 1, -3), Vector3.up, 30f, 64, 64);   // (the first render after a new scene comes out unlit)
            File.Delete(Path.Combine(outDir, prefix + "_warmup.png"));
            Shot("full", new Vector3(0.3f, 1.0f, -4.2f), new Vector3(0, 0.95f, 0), 32f, 960, 1280);
            Shot("medium", new Vector3(0.2f, hy - 0.05f, -1.5f), new Vector3(0, hy - 0.3f, 0), 30f);
            Shot("face", new Vector3(0.08f, hy + 0.04f, -0.55f), new Vector3(0, hy + 0.04f, 0), 26f);
            Shot("back", new Vector3(-0.5f, hy + 0.1f, 1.6f), new Vector3(0, hy - 0.1f, 0), 30f);
            Debug.Log("LilithStudio: shots in " + outDir + " (key " + key.intensity + ")");
        }
    }
}
