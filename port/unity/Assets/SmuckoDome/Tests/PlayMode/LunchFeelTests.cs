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
        /// <summary>lunch_feel.gd 615-677: the target ring's pick, the server's rule: in reach (+0.4 for kids, + half
        /// the radius for toys), inside 50 degrees of the aim (18 for throws; anything within 0.8 m counts), the best of
        /// angle + 2 x distance; kids before toys.</summary>
        /// <summary>lunch_feel.gd 655-667: the local swing on the press. A fresh press starts it (held: once), the cooldown
        /// is 0.9 x the attack time, holding something blocks it, and the pose comes off 0.22 s later.</summary>
        [Test]
        public void LocalSwing()
        {
            var s = new LunchFeel.Swing();
            Assert.AreEqual(1, s.Tick(0.016, true, true, 1.0), "the press: the swing starts this frame");
            Assert.AreEqual(0, s.Tick(0.016, true, true, 1.0), "held: not again");
            Assert.AreEqual(0, s.Tick(0.1, false, true, 1.0));
            Assert.AreEqual(-1, s.Tick(0.11, false, true, 1.0), "0.22 s later the pose comes off");
            Assert.AreEqual(0, s.Tick(0.1, true, true, 1.0), "a new press inside the cooldown (0.9 s): nothing");
            Assert.AreEqual(0, s.Tick(0.6, false, true, 1.0));
            Assert.AreEqual(0, s.Tick(0.016, true, false, 1.0), "holding something: no swing");
            Assert.AreEqual(0, s.Tick(0.016, false, true, 1.0));
            Assert.AreEqual(1, s.Tick(0.016, true, true, 1.0), "the cooldown over: it swings");
        }

        [Test]
        public void TargetPick()
        {
            var pos = new Vec3(0, 1, 0);
            var aim = new Vec3(0, -0.2f, -1);   // (looking along -Z, a little down)
            var none = new List<(int, Vec3, double)>();
            // a kid 1.5 m ahead with reach 1.2 (+0.4): in
            Assert.AreEqual(7, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (7, new Vec3(0, 1, -1.5f)) }, none));
            // 1.7 m ahead: out of reach
            Assert.AreEqual(-1, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (7, new Vec3(0, 1, -1.7f)) }, none));
            // 60 degrees off the aim at 1.4 m: out for melee (50)
            var off60 = new Vec3((float)(1.4 * System.Math.Sin(System.Math.PI / 3)), 1, (float)(-1.4 * System.Math.Cos(System.Math.PI / 3)));
            Assert.AreEqual(-1, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (7, off60) }, none));
            // ... but within 0.8 m anything counts
            Assert.AreEqual(8, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (8, new Vec3(0.7f, 1, 0.2f)) }, none));
            // two kids: the straighter one, even a bit farther (angle + 2 x distance)
            var a30 = new Vec3((float)(1.0 * System.Math.Sin(System.Math.PI / 6)), 1, (float)(-1.0 * System.Math.Cos(System.Math.PI / 6)));
            Assert.AreEqual(9, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (3, a30), (9, new Vec3(0, 1, -1.4f)) }, none));
            // throws: 18 degrees
            var a25 = new Vec3((float)(4 * System.Math.Sin(25 * System.Math.PI / 180)), 1, (float)(-4 * System.Math.Cos(25 * System.Math.PI / 180)));
            Assert.AreEqual(-1, LunchFeel.PickTarget(pos, aim, 6.0, true, new[] { (4, a25) }, none));
            Assert.AreEqual(4, LunchFeel.PickTarget(pos, aim, 6.0, false, new[] { (4, a25) }, none));
            // toys: only with no kid in reach; a big toy's half radius adds reach
            var toy = new[] { (20, new Vec3(0, 1, -2.0f), 2.0) };
            Assert.AreEqual(20, LunchFeel.PickTarget(pos, aim, 1.2, false, new (int, Vec3)[0], toy), "1.2 + 2.0 x 0.5 = 2.2 m");
            Assert.AreEqual(-1, LunchFeel.PickTarget(pos, aim, 1.2, false, new (int, Vec3)[0], new[] { (20, new Vec3(0, 1, -2.0f), 1.0) }), "1.2 + 1.0 x 0.5 = 1.7 m: out (half the radius, not all of it)");
            Assert.AreEqual(7, LunchFeel.PickTarget(pos, aim, 1.2, false, new[] { (7, new Vec3(0, 1, -1.5f)) }, new[] { (21, new Vec3(0, 1, -1.0f), 2.0) }), "kids first, even with a toy closer");
        }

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
            // a flash on a toy: one more pass on its meshes, then back (none with Reduce flashing)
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
