using System;
using System.Collections;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Not a test: a photographer (tools/casino_studio.sh). Builds the casino in an editor that draws, with its own light and look, and takes the
    /// pictures a script asks for, two minutes a round instead of a client build. Ignored in every ordinary run. Script lines (casino room space):
    /// <code>
    /// kit x,z,yaw                        the casino kit's sample there
    /// at x,z / chips N                   the host's player stands there / has so many
    /// me off / me on                     that player isn't drawn (the game hides you from your own eyes at a machine)
    /// press TABLE BUTTON                 that player presses it, for real (the log has the refusal, "" = pressed)
    /// hide NAME                          an object of that name off (to look behind it)
    /// spin MACHINE A,B,C BET              a slot machine's spin, landing on those stops
    /// rain CABINET BALLS SECS            pachinko: that many balls, one every SECS (the last ones three cups' worth)
    /// cab CABINET FEVER TILT             pachinko: the cabinet's seconds of FEVER and of TILT left
    /// hand                               a made-up deal lying on the poker table
    /// bj N SEAT                          a made-up deal at blackjack: N cards at every place, seen from SEAT
    /// drop SLOT / race / wheel           Peg Drop, Derby, Big Spin at work (MoneyStudio)
    /// stakes                             made-up bets on the roulette felt and the craps rail
    /// secs S                             let the casino run
    /// shot PATH.png x,y,z,tx,ty,tz [fov]
    /// </code>
    /// </summary>
    public class CasinoStudioTests
    {
        static float[] F(string x) => Array.ConvertAll(x.Split(','), y => float.Parse(y, CultureInfo.InvariantCulture));

        [UnityTest, Timeout(1200000)]
        public IEnumerator Shots()
        {
            var script = Environment.GetEnvironmentVariable("CASINO_SHOTS");
            if (string.IsNullOrEmpty(script) || !Build.Draws)
                Assert.Ignore("a photographer, not a test: tools/casino_studio.sh");
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;   // (a picture a tick, however slow the machine is)
            using var srv = SessionPeer.Server(LabPort.At(17), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            LobbyMode? y = null;
            for (int i = 0; i < 600 && (y == null || !gs.PlayersByPeer.ContainsKey(1)); i++)
            {
                gs.Tick();
                y = gs.Mode as LobbyMode;
                yield return null;
            }
            y!.Area.Keep = true;
            var c = y.Area.Make();
            y.Area.GoIn(gs.PlayersByPeer[1]);   // (what lies about in the casino is drawn for who's in it)
            y.Look?.Set(false);   // (the yard's evening off first, as LobbyMode's frame does: going later it takes the casino's own light with it)
            c.SetEnv(true);
            var cg = new GameObject("studio camera");
            var cam = cg.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 1 };   // (HDR: without it nothing blooms)
            var flat = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            ArtLook.Setup(cam);
            ArtLook.OnMode("lobby");
            ArtLook.Place = "casino";
            IEnumerator Secs(double s)
            {
                cam.enabled = false;   // (nobody looks: ten times as fast)
                for (double t = 0; t < s; t += Time.deltaTime > 0 ? Time.deltaTime : 0.02)
                {
                    gs.Tick();
                    foreach (var tb in c.Tables.Values())
                        tb.ClientTick(Time.deltaTime);
                    yield return null;
                }
            }
            yield return Secs(1.5);
            foreach (var raw in File.ReadAllLines(script!))
            {
                var p = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0 || p[0][0] == '#')
                    continue;
                if (p[0] == "kit")
                {
                    var a = F(p[1]);
                    KitSample.Build(c.Root, L.At(new Vec3(a[0], 0, a[1])), a[2]);
                }
                else if (p[0] == "at")
                {
                    var a = F(p[1]);
                    y.Respawn(gs.PlayersByPeer[1], L.At(new Vec3(a[0], 1f, a[1])));
                    yield return Secs(0.4);
                }
                else if (p[0] == "press")
                {
                    if (c.Btn.At == null || c.Btn.At.Value.Tid != p[1])
                        c.Btn.Enter(1, p[1], SmuckoDome.Core.Casino.ButtonRules.PlaceOf(p[2]));
                    yield return Secs(0.35);
                    Debug.Log("CasinoStudio: press " + p[1] + " " + p[2] + " \"" + c.Btn.Press(1, p[1], p[2]) + "\"");
                    yield return Secs(0.35);
                }
                else if (p[0] == "me")
                    foreach (var r in ((SmuckoDome.Game.Entities.PlayerBody)gs.PlayersByPeer[1]).GetComponentsInChildren<Renderer>(true))
                        r.forceRenderingOff = p[1] == "off";
                else if (p[0] == "chips")
                    c.WalletOf(1)!.Chips = long.Parse(p[1]);
                else if (p[0] == "hide")
                {
                    if (GameObject.Find(p[1]) is GameObject h)
                        h.SetActive(false);
                }
                else if (p[0] == "spin")   // (as the server's word comes: every screen lands on these stops)
                {
                    var st = Array.ConvertAll(p[2].Split(','), int.Parse);
                    c.Slots!.OnMsg("_c_spin", new System.Collections.Generic.List<object?> { long.Parse(p[1]), SmuckoDome.Core.Casino.SlotsRules.Pack(st), long.Parse(p[3]) });
                }
                else if (p[0] == "rain")   // (as the server's word comes: launches whose own path ends where they say)
                {
                    int cab = int.Parse(p[1]), n = int.Parse(p[2]);
                    var rng = new System.Random(5);
                    for (int i = 0; i < n; i++)
                    {
                        string want = i % 4 == 1 ? "tulip" : i % 9 == 5 ? "start" : "out";
                        for (int tries = 0; tries < 4000; tries++)
                        {
                            int lu = rng.Next(1024), lv = rng.Next(256), sd = rng.Next(65536);
                            string r = SmuckoDome.Core.Casino.PachinkoRules.Sim(lu, lv, sd, false).Pocket;
                            if (r != want)
                                continue;
                            c.Pachinko!.OnMsg("_c_balls", new System.Collections.Generic.List<object?> { new System.Collections.Generic.List<object?> { SmuckoDome.Core.Casino.PachinkoRules.Pack(cab, SmuckoDome.Core.Casino.PachinkoRules.PocketCode(r), lu, lv, sd, 0.0) } });
                            break;
                        }
                        yield return Secs(double.Parse(p[3], CultureInfo.InvariantCulture));
                    }
                }
                else if (p[0] == "cab")
                    (c.Pachinko!.Cabs[int.Parse(p[1])].Fever, c.Pachinko!.Cabs[int.Parse(p[1])].Tilt) = (F(p[2])[0], F(p[3])[0]);
                else if (p[0] == "hand")   // (a made-up deal on the poker table: two cards at every place, five in the middle, one face down)
                {
                    for (int i = 0; i < 6; i++)
                        for (int k = 0; k < 2; k++)
                            Card.Make(c.Root, "studio card").Place(HoldemTable.HolePose(i, k), i == 3 ? -1 : (i * 9 + k * 14) % 52);
                    for (int k = 0; k < 5; k++)
                        Card.Make(c.Root, "studio card").Place(HoldemTable.BoardPose(k, 0), new[] { 12, 24, 9, 35, 40 }[k]);
                }
                else if (p[0] == "bj")   // (a made-up deal at blackjack, seen by whoever sits at place SEAT)
                {
                    int n = int.Parse(p[1]), me = int.Parse(p[2]);
                    foreach (Transform t in c.Root)
                        if (t.name == "studio card")
                            UnityEngine.Object.Destroy(t.gameObject);
                    for (int i = 0; i <= 6; i++)
                        for (int k = 0; k < (i == 6 ? 2 : n); k++)
                            Card.Make(c.Root, "studio card").Place(BlackjackTable.HandPose(i, k, i == 6 ? 2 : n, i == me), i == 6 && k == 1 ? -1 : (i * 9 + k * 17 + 9) % 52);
                }
                else if (MoneyStudio.Do(c, p)) { }
                else if (p[0] == "stakes")   // (made-up bets of three players on the roulette felt and the craps rail)
                {
                    var l = new System.Collections.Generic.List<SmuckoDome.Core.Casino.RouletteBet>();
                    foreach (var (sq, n, who) in new[] { ("n5", 25, 1), ("n13", 140, 2), ("n0", 10, 3), ("red", 630, 1), ("red", 85, 2), ("red", 5, 3), ("even", 100, 1), ("low", 1160, 2) })
                        l.Add(new SmuckoDome.Core.Casino.RouletteBet { Pid = who, Sq = sq, Amt = n });
                    var w = new System.Collections.Generic.List<object?>();
                    foreach (var x in SmuckoDome.Core.Casino.RouletteRules.PackedBets(l))
                        w.Add((long)x);
                    c.Roulette!.OnMsg("_c_bets", new System.Collections.Generic.List<object?> { w });
                    c.Craps!.MinePass = 90;
                    c.Craps.Cs["bets"] = new GdDict<string, object?> { ["pass"] = 640L, ["dont"] = 85L };
                }
                else if (p[0] == "secs")
                    yield return Secs(double.Parse(p[1], CultureInfo.InvariantCulture));
                else if (p[0] == "shot")
                {
                    var a = F(p[2]);
                    var at = L.At(new Vec3(a[0], a[1], a[2])).ToUnity();
                    cg.transform.SetPositionAndRotation(at, Quaternion.LookRotation(L.At(new Vec3(a[3], a[4], a[5])).ToUnity() - at, Vector3.up));
                    cam.fieldOfView = p.Length > 3 ? F(p[3])[0] : 60f;
                    cam.enabled = true;
                    for (int i = 0; i < 6; i++)
                        yield return null;
                    yield return new WaitForEndOfFrame();
                    var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    var was = RenderTexture.active;
                    Graphics.Blit(rt, flat);
                    RenderTexture.active = flat;
                    t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    RenderTexture.active = was;
                    File.WriteAllBytes(p[1], t.EncodeToPNG());
                    UnityEngine.Object.Destroy(t);
                    Debug.Log("CasinoStudio: " + p[1]);
                }
            }
            Time.captureDeltaTime = 0f;
            c.SetEnv(false);
            UnityEngine.Object.Destroy(cg);
        }
    }

    /// <summary>One of everything the kit has, standing together: what a machine and a table made of it look like.</summary>
    static class KitSample
    {
        public static void Build(Transform parent, Vec3 at, float yaw)
        {
            var k = CasinoKit.Lacquer(CasinoKit.Oxblood);
            // a machine: cabinet, recess with a screen, a ball and a card behind glass, bulbs, a desk with its pedestal (machine space, +x to the player)
            var b = new KitBuilder(parent, at, new Vec3(0, yaw, 0), "kit sample");
            const float w = 1.5f, h = 2.6f;
            var (x, y0, y1) = b.Cabinet(-0.42f, 0.40f, w, h, k, 0.78f);
            b.Window(0.98f, 0.62f, new Vec3(x + 0.03f, y0 + 0.62f, 0.0f), CasinoKit.BlackGlass);
            var bulbs = new System.Collections.Generic.List<Vec3>();
            for (int i = 0; i < 11; i++)
                bulbs.Add(new Vec3(x + 0.012f, y1 - 0.10f, -0.60f + i * 0.12f));
            for (int i = 0; i < 6; i++)
                foreach (float s in new[] { -1f, 1f })
                    bulbs.Add(new Vec3(x + 0.012f, y1 - 0.22f - i * 0.12f, s * 0.60f));
            b.Bulbs(bulbs, new Vec3(1, 0, 0), 0.021f, CasinoKit.Amber);
            const float tilt = 35f * Mathf.PI / 180f;
            b.Desk(new Vec3(0.64f, 0.9f, 0), new Vec3(Mathf.Sin(tilt), Mathf.Cos(tilt), 0), new Vec3(Mathf.Cos(tilt), -Mathf.Sin(tilt), 0), w, 0.48f);
            b.Pedestal(new Vec3(0.34f, 0.74f, w - 0.12f), new Vec3(0.62f, 0, 0), k);
            b.Done();
            CasinoSigns.Plate(b.Go!.transform, "hilo", "HI-LO", 'y', new Vec3(0.41f, h - 0.225f, 0), 0.30f, 90f);
            // a table: a padded rail, felt with a brass line, a turned leg; chips, cards, dice, balls on it; a lamp over it
            var t = new KitBuilder(parent, at + new Vec3(0.35f, 0, 2.35f), default, "kit sample table");
            const float r = 0.85f, top = 0.90f;
            t.Turn(CasinoKit.Walnut, new[] { new Vector2(0, top - 0.10f), new Vector2(r - 0.04f, top - 0.10f), new Vector2(r + 0.02f, top - 0.07f), new Vector2(r + 0.03f, top - 0.02f), new Vector2(r, top), new Vector2(0, top) }, default, default, 56);
            t.Turn(CasinoKit.Felt(CasinoKit.FeltGreen), new[] { new Vector2(r - 0.05f, top + 0.001f), new Vector2(0, top + 0.001f) }, default, default, 56);
            t.Turn(CasinoKit.Brass, new[] { new Vector2(r * 0.645f, top + 0.002f), new Vector2(r * 0.625f, top + 0.002f) }, default, default, 56);
            t.Rail(KitBuilder.Circle(new Vec3(0, top + 0.035f, 0), r, 64), 0.13f, CasinoKit.Leather(new Rgba(0.22f, 0.06f, 0.035f)), true);
            t.Turn(CasinoKit.Mahogany, new[] { new Vector2(0.30f, 0.05f), new Vector2(0.31f, 0.08f), new Vector2(0.20f, 0.13f), new Vector2(0.12f, 0.20f), new Vector2(0.10f, 0.28f), new Vector2(0.15f, 0.40f),
                new Vector2(0.17f, 0.50f), new Vector2(0.14f, 0.60f), new Vector2(0.09f, 0.67f), new Vector2(0.13f, 0.72f), new Vector2(0.26f, 0.80f) }, default, default, 40);
            t.Turn(CasinoKit.OldBrass, new[] { new Vector2(0, 0f), new Vector2(0.34f, 0f), new Vector2(0.345f, 0.03f), new Vector2(0.31f, 0.055f), new Vector2(0, 0.055f) }, default, default, 40);
            t.Lamp(new Vec3(0, 2.05f, 0), 0.34f, CasinoKit.BottleGreen, 4.0f);
            t.Ball(CasinoKit.Steel, 0.045f, new Vec3(0.42f, top + 0.046f, 0.25f));
            t.Ball(CasinoKit.Lacquer(CasinoKit.Ivory), 0.045f, new Vec3(0.52f, top + 0.046f, 0.14f));
            t.Ball(CasinoKit.Lacquer(new Rgba(0.6f, 0.03f, 0.05f)), 0.045f, new Vec3(0.40f, top + 0.046f, 0.10f));
            t.Done();
            CasinoRoom.PointLight(t.Go!.transform, new Vec3(0, 1.95f, 0), new Rgba(1f, 0.8f, 0.55f), 2.2f, 3.2f);
            for (int i = 0; i < 3; i++)
            {
                var c = CasinoKit.Card(t.Go.transform, new[] { 0, 24, 38 }[i], 0.24f);
                if (c == null)
                    continue;
                c.transform.localPosition = new Vector3(0.05f + i * 0.01f, top + 0.002f + i * 0.003f, -0.02f + i * 0.13f);
                c.transform.localRotation = Quaternion.Euler(0, -90f + (i - 1) * 9f, 0);
            }
            var cols = new[] { "black", "blue", "green", "red" };
            for (int s = 0; s < 4; s++)
                for (int i = 0; i < 4 + s * 2; i++)
                    SmuckoDome.Game.World.Build.Model(t.Go.transform, "casino/chip_" + cols[s], new Vec3(-0.30f + (s % 2) * 0.12f, top + 0.002f + i * 0.0105f, -0.30f + s / 2 * 0.12f), new Vec3(0.10f, 0, 0.10f), i * 37);
            SmuckoDome.Game.World.Build.Model(t.Go.transform, "casino/die_red", new Vec3(0.30f, top + 0.002f, -0.25f), new Vec3(0.07f, 0, 0), 25);
            SmuckoDome.Game.World.Build.Model(t.Go.transform, "casino/die_white", new Vec3(0.20f, top + 0.002f, -0.36f), new Vec3(0.07f, 0, 0), 60);
        }
    }
}
