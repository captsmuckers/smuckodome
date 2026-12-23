using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.TowerWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Not a test: draws RAT RACE's buttons out of its own models (tools/rat_icons.sh) and contact sheets of them. Ignored in every ordinary run.
    /// RAT_STUDIO=FOLDER: writes icons.png and crews.png there (the script copies them to Modes/TowerWars/Resources/RatRace), and sheet_*.png,
    /// every rig at every level and every animal from the games' own angle.
    /// </summary>
    public class RatStudioTests
    {
        Camera _cam = null!;
        Transform _stage = null!;

        [UnityTest, Timeout(1800000)]
        public IEnumerator Icons()
        {
            var dir = Environment.GetEnvironmentVariable("RAT_STUDIO");
            if (string.IsNullOrEmpty(dir) || !Build.Draws)
                Assert.Ignore("a photographer, not a test: tools/rat_icons.sh");
            LogAssert.ignoreFailingMessages = true;
            var sun = new GameObject("key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(48f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.46f, 0.55f);
            RenderSettings.fog = false;
            _cam = new GameObject("studio").AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 60f;
            _stage = new GameObject("stage").transform;

            // the atlas: 12 across, 128 px each
            int cols = RatIcons.Cols, rows = (RatIcons.Names.Count + cols - 1) / cols, px = RatIcons.Tile;
            var atlas = new Texture2D(cols * px, rows * px, TextureFormat.RGBA32, false);
            atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
            for (int i = 0; i < RatIcons.Names.Count; i++)
            {
                RatIcons.Stage(RatIcons.Names[i], _stage);
                yield return null;
                var t = Shoot(px, px, RatIcons.View(RatIcons.Names[i]), 1.06f);
                atlas.SetPixels32(i % cols * px, atlas.height - (i / cols + 1) * px, px, px, t.GetPixels32());
                UnityEngine.Object.Destroy(t);
                Clear();
                yield return null;
            }
            atlas.Apply();
            File.WriteAllBytes(Path.Combine(dir, "icons.png"), atlas.EncodeToPNG());

            // the crews: each its five rigs together
            var crews = new Texture2D(RatIcons.CrewW * 5, RatIcons.CrewH, TextureFormat.RGBA32, false);
            for (int c = 0; c < 5; c++)
            {
                RatIcons.StageCrew(c, _stage);
                yield return null;
                var t = Shoot(RatIcons.CrewW, RatIcons.CrewH, Quaternion.Euler(30f, 180f, 0f), 1.02f);
                crews.SetPixels32(c * RatIcons.CrewW, 0, RatIcons.CrewW, RatIcons.CrewH, t.GetPixels32());
                UnityEngine.Object.Destroy(t);
                Clear();
                yield return null;
            }
            crews.Apply();
            File.WriteAllBytes(Path.Combine(dir, "crews.png"), crews.EncodeToPNG());

            // contact sheets, from the games' camera's angle
            for (int c = 0; c < 5; c++)
            {
                for (int s = 0; s < 5; s++)
                    for (int lv = 1; lv <= 5; lv++)
                        RatRig.Put(_stage, new Vector3((lv - 3) * 1.7f, 0, (2 - s) * 1.9f), (c, s, lv), 0, 1f, "r");
                yield return null;
                File.WriteAllBytes(Path.Combine(dir, "sheet_crew" + c + ".png"), Shoot(1100, 1000, Quaternion.Euler(50f, 0f, 0f), 1.03f, new Color(0.17f, 0.17f, 0.19f, 1f)).EncodeToPNG());
                int tris = 0, n = 0;
                foreach (var mf in _stage.GetComponentsInChildren<MeshFilter>()) { tris += (int)mf.sharedMesh.GetIndexCount(0) / 3; n++; }
                Debug.Log("RatStudio: crew " + c + ": 25 rigs, " + n + " meshes, " + tris + " triangles");
                Clear();
                yield return null;
            }
            var all = new List<string>(RatVermin.Ltw);
            foreach (var v in RatVermin.Tltw)
                if (!all.Contains(v))
                    all.Add(v);
            for (int i = 0; i < all.Count; i++)
            {
                var l = RatVermin.Get(all[i]);
                var r = RatMesh.Put(_stage, l.Mesh, new Vector3((i % 6 - 2.5f) * 2.9f, l.Air * 0.4f, (1.5f - i / 6) * 3.1f), all[i]);
                r.transform.localRotation = Quaternion.Euler(0, 145f, 0);
                RatMesh.Set(r, new Vector4(0.9f, 1f, 0, 0));
                Debug.Log("RatStudio: " + all[i] + " " + l.Mesh.GetIndexCount(0) / 3 + " triangles, " + l.Length + " long");
            }
            yield return null;
            File.WriteAllBytes(Path.Combine(dir, "sheet_vermin.png"), Shoot(1300, 1000, Quaternion.Euler(45f, 0f, 0f), 1.03f, new Color(0.17f, 0.17f, 0.19f, 1f)).EncodeToPNG());
            Debug.Log("RatStudio: done " + dir);
            UnityEngine.Object.Destroy(_cam.gameObject);
            UnityEngine.Object.Destroy(_stage.gameObject);
            UnityEngine.Object.Destroy(sun.gameObject);
        }

        void Clear()
        {
            for (int i = _stage.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(_stage.GetChild(i).gameObject);
        }

        /// <summary>What stands on the stage, filling w x h, seen along rot; back alpha 0: cut out.</summary>
        Texture2D Shoot(int w, int h, Quaternion rot, float room, Color back = default)
        {
            // (its corners as the camera has them: the picture fits what is there)
            var inv = Quaternion.Inverse(rot);
            Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            foreach (var r in _stage.GetComponentsInChildren<MeshRenderer>())
            {
                var b = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                b.Expand(-0.4f);
                for (int i = 0; i < 8; i++)
                {
                    var p = inv * r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                }
            }
            var mid = (lo + hi) * 0.5f;
            _cam.transform.SetPositionAndRotation(rot * new Vector3(mid.x, mid.y, lo.z - 5f), rot);
            _cam.orthographicSize = Mathf.Max((hi.y - lo.y) * 0.5f, (hi.x - lo.x) * 0.5f * h / w) * room;
            _cam.aspect = (float)w / h;
            const int over = 3;
            Color[] Take(Color c)
            {
                var rt = new RenderTexture(w * over, h * over, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _cam.targetTexture = rt;
                _cam.backgroundColor = c;
                _cam.Render();
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = was;
                _cam.targetTexture = null;
                rt.Release();
                var px = t.GetPixels();
                UnityEngine.Object.Destroy(t);
                return px;
            }
            // (cut out by taking it on black and on white: whatever the camera does to alpha, the difference is what's see-through)
            var a = Take(back.a > 0f ? back : Color.black);
            var z = back.a > 0f ? a : Take(Color.white);
            var o = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var res = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, al = 0;
                    for (int j = 0; j < over; j++)
                        for (int i = 0; i < over; i++)
                        {
                            int q = (y * over + j) * w * over + x * over + i;
                            float k = back.a > 0f ? 1f : 1f - Mathf.Clamp01(((z[q].r - a[q].r) + (z[q].g - a[q].g) + (z[q].b - a[q].b)) / 3f);
                            r += a[q].r; g += a[q].g; b += a[q].b; al += k;
                        }
                    al = Mathf.Max(al, 1e-4f);
                    res[y * w + x] = new Color(Mathf.Clamp01(r / al), Mathf.Clamp01(g / al), Mathf.Clamp01(b / al), al / (over * over));
                }
            o.SetPixels(res);
            o.Apply();
            return o;
        }
    }
}
