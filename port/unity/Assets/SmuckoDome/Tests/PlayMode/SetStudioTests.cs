using System;
using System.Collections;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Not a test: a photographer of the minigames' sets (tools/set_studio.sh), as <see cref="CasinoStudioTests"/> is the casino's. Ignored in every
    /// ordinary run. Script lines (Godot metres, as the modes have them):
    /// <code>
    /// game ID                            load that game (its own light and set)
    /// secs S                             let it run
    /// ticks N                            let it run N ticks (a slow machine draws few pictures a second: secs is less than it says)
    /// lab NAME                           before "game": Hot Tiles' and Meat Grinder's lab (pp_match, sj_duck, ...)
    /// hide KIND x,z [secs]               (prop_hunt) the player becomes that thing and stands there
    /// tune sun X | shade R,G,B | ev X    try another light on it
    /// shot PATH.png x,y,z,tx,ty,tz [fov]
    /// behind PATH.png dist,up,tx,ty,tz   from behind the player, over the shoulder, toward that point
    /// </code>
    /// </summary>
    public class SetStudioTests
    {
        static float[] F(string x) => Array.ConvertAll(x.Split(','), y => float.Parse(y, CultureInfo.InvariantCulture));

        [UnityTest, Timeout(1800000)]
        public IEnumerator Shots()
        {
            var script = Environment.GetEnvironmentVariable("SET_SHOTS");
            if (string.IsNullOrEmpty(script) || !Build.Draws)
                Assert.Ignore("a photographer, not a test: tools/set_studio.sh");
            LogAssert.ignoreFailingMessages = true;
            using var srv = SessionPeer.Server(LabPort.At(18), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            var sun = new GameObject("Sun").AddComponent<Light>();   // (AppEntry.MakeHumanClient's)
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
            var cg = new GameObject("studio camera") { tag = "MainCamera" };
            var cam = cg.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 1 };
            var flat = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            ArtLook.Setup(cam);
            gs.ModeLoaded += ArtLook.OnMode;
            IEnumerator Secs(double s)
            {
                for (double t = 0; t < s; t += Time.deltaTime > 0 ? Time.deltaTime : 0.02)
                {
                    gs.Tick();
                    yield return null;
                }
            }
            IEnumerator Take(string path, Vector3 at, Vector3 to, float fov)
            {
                cg.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at, Vector3.up));
                cam.fieldOfView = fov;
                for (int i = 0; i < 6; i++)
                    yield return null;
                yield return new WaitForEndOfFrame();
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                var was = RenderTexture.active;
                Graphics.Blit(rt, flat);
                RenderTexture.active = flat;
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = was;
                File.WriteAllBytes(path, t.EncodeToPNG());
                UnityEngine.Object.Destroy(t);
                Debug.Log("SetStudio: " + path);
            }
            foreach (var raw in File.ReadAllLines(script!))
            {
                var p = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0 || p[0][0] == '#')
                    continue;
                switch (p[0])
                {
                    case "game":
                        gs.ServerLoadMode(p[1]);
                        yield return Secs(1.5);
                        int drawn = 0, tris = 0;
                        foreach (var mf in gs.ModeRoot!.GetComponentsInChildren<MeshFilter>())
                            if (mf.sharedMesh != null && mf.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled)
                            {
                                drawn++;
                                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                                    tris += (int)mf.sharedMesh.GetIndexCount(i) / 3;
                            }
                        Debug.Log("SetStudio: " + p[1] + ": " + drawn + " renderers, " + tris + " triangles");
                        break;
                    case "tune":   // sun POWER | shade R,G,B | ev X (this run only: finding a set's light)
                        if (p[1] == "sun") sun.intensity = F(p[2])[0];
                        else if (p[1] == "shade") RenderSettings.ambientLight = new Color(F(p[2])[0], F(p[2])[1], F(p[2])[2]);
                        else if (p[1] == "ev") { ArtLook.ModeExposure[gs.ModeId] = F(p[2])[0]; yield return new WaitForSecondsRealtime(1.5f); }
                        break;
                    case "ticks": for (int i = 0, n = int.Parse(p[1]); i < n; i++) { gs.Tick(); yield return null; } break;
                    case "lab": SmuckoDome.Modes.PatioPanic.PatioPanicMode.LabOverride = SmuckoDome.Modes.SprinklerJump.SprinklerJumpMode.LabOverride = p.Length > 1 ? p[1] : ""; break;
                    case "hide":   // hide KIND x,z: EVIDENCE ROOM: the player becomes that thing and stands there
                    {
                        var a = F(p[2]);
                        var ph = (SmuckoDome.Modes.PropHunt.PropHuntMode)gs.Mode!;
                        var me = (SmuckoDome.Game.Entities.PlayerBody)gs.PlayersByPeer[1];
                        me.Position = new Vec3(a[0], 1f, a[1]);
                        ph.LabDisguise(1, int.Parse(p[1], CultureInfo.InvariantCulture));
                        me.Rotation = System.Numerics.Quaternion.Identity;
                        yield return Secs(p.Length > 3 ? F(p[3])[0] : 1.0);
                        // (the hidden one and a real one: the same mesh, paint, size, light and shadow, or the game is given away)
                        int kind = int.Parse(p[1], CultureInfo.InvariantCulture);
                        var mine = me.transform.Find("Disguise")?.GetComponentInChildren<MeshRenderer>();
                        MeshRenderer? real = null;
                        foreach (var e in gs.Entities.Values())
                            if (e is SmuckoDome.Game.Entities.PropBody pb && SmuckoDome.Modes.PropHunt.PropHuntMode.KindOf(pb) == kind)
                                foreach (var r in pb.GetComponentsInChildren<MeshRenderer>())
                                    if (r.enabled)
                                        real = r;
                        Assert.IsNotNull(mine, "the hidden one is drawn");
                        Assert.IsNotNull(real, "a real one stands somewhere");
                        Assert.AreSame(real!.GetComponent<MeshFilter>().sharedMesh, mine!.GetComponent<MeshFilter>().sharedMesh, "one mesh");
                        Assert.AreSame(real.sharedMaterial, mine.sharedMaterial, "one material");
                        Assert.Less((real.transform.lossyScale - mine.transform.lossyScale).magnitude, 1e-4f, "one size");
                        Assert.AreEqual((real.gameObject.layer, real.shadowCastingMode, real.receiveShadows, real.lightProbeUsage, real.renderingLayerMask), (mine.gameObject.layer, mine.shadowCastingMode, mine.receiveShadows, mine.lightProbeUsage, mine.renderingLayerMask), "one light, one shadow");
                        Assert.AreEqual(1, me.transform.Find("Disguise").GetComponentsInChildren<Renderer>().Length, "nothing else hangs on it");
                        Debug.Log("SetStudio: hidden and real are drawn alike, kind " + kind + ", height over the floor " + (mine.bounds.min.y).ToString("F3") + " / " + real.bounds.min.y.ToString("F3"));
                        break;
                    }
                    case "secs": yield return Secs(double.Parse(p[1], CultureInfo.InvariantCulture)); break;
                    case "shot":
                    {
                        var a = F(p[2]);
                        yield return Take(p[1], new Vec3(a[0], a[1], a[2]).ToUnity(), new Vec3(a[3], a[4], a[5]).ToUnity(), p.Length > 3 ? F(p[3])[0] : 70f);
                        break;
                    }
                    case "behind":
                    {
                        var a = F(p[2]);
                        var me = gs.PlayersByPeer[1].Position.ToUnity();
                        var to = new Vec3(a[2], a[3], a[4]).ToUnity();
                        var d = to - me;
                        d.y = 0;
                        yield return Take(p[1], me - d.normalized * a[0] + Vector3.up * a[1], to, 70f);
                        break;
                    }
                }
            }
            UnityEngine.Object.Destroy(cg);
            UnityEngine.Object.Destroy(sun.gameObject);
        }
    }
}
