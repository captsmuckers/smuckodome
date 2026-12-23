using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The yard's evening (App/Yard/YardLook) is one light in a scene everybody shares: it must be on in the yard, gone down in
    /// SMUCKO'S (the same scene, its own light), gone in every game that follows (2026-12-22: tracks had the yard's light instead of
    /// their own), and back on whenever the yard is. No graphics here: SceneLook.Lab lets it change the settings anyway.
    /// </summary>
    public class YardLookTests
    {
        /// <summary>The scene's light as one line.</summary>
        static string Now(Light sun, UnityEngine.Camera cam)
            => string.Join(" ", RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance,
                sun.enabled, sun.intensity, sun.color, sun.transform.rotation.eulerAngles, cam.backgroundColor);

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator EveningOnlyUpInTheYard()
        {
            var mine = new List<GameObject>();
            var keep = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.fog);
            SceneLook.Lab = true;
            try
            {
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional)
                        l.gameObject.SetActive(false);
                var sun = new GameObject("test sun").AddComponent<Light>();
                mine.Add(sun.gameObject);
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                var cam = UnityEngine.Camera.main;
                if (cam == null)
                {
                    cam = new GameObject("test camera") { tag = "MainCamera" }.AddComponent<UnityEngine.Camera>();
                    mine.Add(cam.gameObject);
                }
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
                RenderSettings.fog = false;
                string day = Now(sun, cam);

                var reg = new ModeRegistry();
                using (var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: reg))
                {
                    var gs = srv.Session;
                    string evening = "";
                    IEnumerator Yard(string from)
                    {
                        gs.ServerLoadMode("lobby");
                        yield return srv.UntilTicks(() => gs.Mode is LobbyMode y && y.Look.On && gs.PlayersByPeer.ContainsKey(1), 15, "the yard's evening after " + from);
                        for (int i = 0; i < 3; i++)
                            yield return null;
                        string now = Now(sun, cam);
                        if (evening == "")
                            evening = now;
                        Assert.AreNotEqual(day, now, "the evening changes something");
                        Assert.AreEqual(evening, now, "the same evening after " + from);
                        Assert.AreEqual(YardLook.Place, ArtLook.Place);
                    }

                    yield return Yard("the start");

                    // down to the casino and up again, twice
                    for (int i = 0; i < 2; i++)
                    {
                        var y = (LobbyMode)gs.Mode!;
                        y.Area.GoIn(gs.PlayersByPeer[1]);
                        yield return srv.UntilTicks(() => y.Casino != null && y.Casino.EnvOn, 20, "SMUCKO'S own light");
                        Assert.IsFalse(y.Look.On, "no evening down there");
                        Assert.AreEqual("casino", ArtLook.Place);
                        Assert.IsFalse(RenderSettings.fog, "no haze down there");
                        Assert.IsFalse(sun.enabled, "no sun down there");
                        Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
                        yield return new WaitForSeconds(0.5f);   // (the door lets you through again)
                        y.Area.GoOut(gs.PlayersByPeer[1]);
                        yield return srv.UntilTicks(() => y.Look.On, 20, "the evening back upstairs");
                        yield return null;
                        Assert.AreEqual(evening, Now(sun, cam), "the same evening after SMUCKO'S");
                    }

                    // every game: none of it left, and the evening is back afterwards
                    var bad = new List<string>();
                    int n = 0;
                    foreach (var id in reg.Ids)
                    {
                        if (id == "lobby" || id == "template")
                            continue;
                        gs.ServerLoadMode(id);
                        yield return srv.UntilTicks(() => gs.ModeId == id && gs.PlayersByPeer.ContainsKey(1), 30, id);
                        for (int i = 0; i < 3; i++)
                            yield return null;
                        string now = Now(sun, cam);
                        // (a race has a light of its own; every other game plays in the usual day)
                        if (ArtLook.Place == YardLook.Place || (id == "kart" ? now == evening : now != day))
                            bad.Add(id + ": " + now);
                        n++;
                        yield return Yard(id);
                    }
                    Debug.Log("PCLAB yard_look games " + n + " bad " + bad.Count);
                    Assert.Greater(n, 20);
                    Assert.IsEmpty(bad, "games with something of the yard's evening left (day: " + day + ")\n" + string.Join("\n", bad));

                    // from the casino straight into a game
                    var y2 = (LobbyMode)gs.Mode!;
                    y2.Area.GoIn(gs.PlayersByPeer[1]);
                    yield return srv.UntilTicks(() => y2.Casino != null && y2.Casino.EnvOn, 20, "SMUCKO'S once more");
                    gs.ServerLoadMode("bumper");
                    yield return srv.UntilTicks(() => gs.ModeId == "bumper" && gs.PlayersByPeer.ContainsKey(1), 30, "a game from the casino");
                    for (int i = 0; i < 3; i++)
                        yield return null;
                    Assert.AreEqual(day, Now(sun, cam), "from SMUCKO'S into a game: the usual day");
                    yield return Yard("a game from the casino");

                    // from the casino into a race (it keeps the light it finds, and gives that back), then into another game
                    y2 = (LobbyMode)gs.Mode!;
                    y2.Area.GoIn(gs.PlayersByPeer[1]);
                    yield return srv.UntilTicks(() => y2.Casino != null && y2.Casino.EnvOn, 20, "SMUCKO'S before a race");
                    gs.ServerLoadMode("kart");
                    yield return srv.UntilTicks(() => gs.ModeId == "kart" && gs.PlayersByPeer.ContainsKey(1), 30, "a race from the casino");
                    yield return Yard("a race from the casino");
                    gs.ServerLoadMode("bumper");
                    yield return srv.UntilTicks(() => gs.ModeId == "bumper" && gs.PlayersByPeer.ContainsKey(1), 30, "a game after that race");
                    for (int i = 0; i < 3; i++)
                        yield return null;
                    Assert.AreEqual(day, Now(sun, cam), "SMUCKO'S, a race, the yard, a game: the usual day");
                }
            }
            finally
            {
                SceneLook.Lab = false;
                foreach (var g in mine)
                    if (g != null)
                        Object.Destroy(g);
                RenderSettings.ambientMode = keep.Item1;
                RenderSettings.ambientSkyColor = keep.Item2;
                RenderSettings.fog = keep.Item3;
            }
        }
    }
}
