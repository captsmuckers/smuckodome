using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-LW-32 / 33 (lunch_feel.gd): the combat feel's rules on the host's own window, fed the way the relays feed it
    /// (ILunchEngine.HitFx / Callout / LineFx -> ClientFx -> LunchFeel). Who sees a hit (yours, on you, or within 40 m),
    /// the numbers (yours: "30!" orange on a crit; on you: "-40" red), the hurt edge, shake only on big hits, the flash
    /// on and back off, the telegraph line for its time, the KO banner, an ultimate's two rings and its shake, and all
    /// of it fading out.
    /// </summary>
    public class LunchFeelTests
    {
        [UnityTest]
        public IEnumerator FeelRules()
        {
            using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
            var gs = srv.Session;
            gs.ServerLoadMode("lunch");
            yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode, 10, "the lunch mode");
            Assert.IsNotNull(((LunchWarsMode)gs.Mode!).Feel, "the host's window has the feel (dedicated=" + srv.Roster.Dedicated + ")");
            yield return srv.UntilTicks(() => gs.PlayersByPeer.ContainsKey(1), 20, "the host's body (bodies: " + string.Join(",", gs.PlayersByPeer.Keys()) + ")");
            yield return srv.UntilTicks(() => ((LunchWarsMode)gs.Mode!).R.Toys.Count > 0, 75, "a toy", 120f);
            var m = (LunchWarsMode)gs.Mode!;
            var f = m.Feel!;
            var E = (ILunchEngine)m;
            var me = gs.PlayersByPeer[1].Position;
            var near = me + new Vec3(6f, 0f, 0f);
            var far = me + new Vec3(90f, 0f, 0f);
            // someone else's hit near you: seen (sparks, a flash), no number, no shake
            E.HitFx(1, -1, near, 12, 0, -900, -901);
            Assert.AreEqual(1, f.Stats["hits"]);
            Assert.AreEqual(0, f.Stats["nums"]);
            Assert.Greater(f.SparksLive, 0, "sparks");
            // far and not yours: not seen at all
            E.HitFx(1, -1, far, 12, 0, -900, -901);
            Assert.AreEqual(1, f.Stats["hits"], "a far hit isn't yours to see");
            // yours, a crit: "30!" in the crit colour, a small shake
            E.HitFx(1, -1, far, 30, LunchHeroes.HF_CRIT, 1, -901);
            Assert.AreEqual(2, f.Stats["hits"], "yours, however far");
            Assert.AreEqual(("30!", LunchFeel.C_CRIT), f.NumsShown[f.NumsShown.Count - 1]);
            Assert.AreEqual(1, f.Stats["shakes"]);
            // yours, a plain hit: a number, no shake
            E.HitFx(1, -1, near, 9, 0, 1, -901);
            Assert.AreEqual("9", f.NumsShown[f.NumsShown.Count - 1].Text);
            Assert.AreEqual(1, f.Stats["shakes"], "plain hits don't shake");
            // a killing blow of yours: gold
            E.HitFx(1, -1, near, 5, LunchHeroes.HF_KILL, 1, -901);
            Assert.AreEqual(("5", LunchFeel.C_KILL), f.NumsShown[f.NumsShown.Count - 1]);
            // a tower shot on you: "-40" red, the hurt edge, a shake
            E.HitFx(0, 1, me, 40, LunchHeroes.HF_TOWER, 0, 1);
            Assert.AreEqual(("-40", LunchFeel.C_HURT), f.NumsShown[f.NumsShown.Count - 1]);
            Assert.Greater(f.Hurt, 0.25, "the red edge");
            Assert.AreEqual(3, f.Stats["shakes"]);
            // a flash on a toy: one more pass on its meshes, then back
            int toy = -1;
            foreach (var kv in m.R.Toys) { toy = kv.Key; break; }
            var te = (EntityBase)gs.Entities[toy];
            var r = te.GetComponentInChildren<Renderer>();
            if (r == null)
            {
                // (batch runs don't build looks, Looks.Draws: give it a mesh to flash)
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(te.transform, false);
                r = cube.GetComponent<Renderer>();
            }
            int n0 = r.sharedMaterials.Length;
            long fl0 = f.Stats["flashes"];   // (the tower shot flashed your own body already)
            E.HitFx(1, toy, te.Position, 7, 0, 1, -901);
            Assert.AreEqual(n0 + 1, r.sharedMaterials.Length, "flashed");
            Assert.AreEqual(fl0 + 1, f.Stats["flashes"]);
            // a telegraph line, a KO banner (you got the kill: a shake), an ultimate's rings
            E.LineFx(me, far, 0.6, 0.3, "warn");
            Assert.AreEqual(1, f.LinesLive);
            E.Callout("FIRST BLOOD", "You", -1, "Bot", -1, 0, 1, -901);
            Assert.AreEqual("FIRST BLOOD", f.BannerWord);
            Assert.AreEqual(4, f.Stats["shakes"]);
            int sp0 = f.SparksLive;
            f.CastRing(1, 3, me, new Rgba(0.3f, 0.6f, 1f));
            Assert.AreEqual(5, f.Stats["shakes"], "your own ultimate shakes");
            Assert.GreaterOrEqual(f.SparksLive, sp0 + 2 + 10, "two rings and ten sparks");
            Assert.Greater(f.Trauma, 0.5);
            // it all fades
            yield return new WaitForSecondsRealtime(1.2f);
            for (int i = 0; i < 4; i++) { f.Tick(0.5); yield return null; }
            Assert.AreEqual(n0, r.sharedMaterials.Length, "the flash is off again");
            Assert.AreEqual(0, f.LinesLive, "the line is gone");
            Assert.AreEqual(0, f.SparksLive, "sparks gone");
            Assert.AreEqual(0.0, f.Trauma, 1e-9, "the shake settled");
            Assert.AreEqual(0.0, f.Hurt, 1e-9, "the red edge faded");
            var d = new GdDict<string, object?>();
            foreach (var kv in f.Stats) d[kv.Key] = kv.Value;
            Debug.Log("PCLAB lunch_feel_fx " + GdJson.Stringify(d));
        }
    }
}
