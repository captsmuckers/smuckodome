using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The prediction lab mode (PHASE2 step 7): the shooter row, PredictMovement on, kinematic bodies, a
    /// 40 x 120 m static platform (top y = 0).</summary>
    public sealed class PredictLabMode : ModeBase
    {
        public override void Configure()
        {
            Title = "PREDICT LAB";
            MoveProfile = "shooter";
            PredictMovement = true;
        }

        public override void BuildStatic()
        {
            var go = new GameObject("pred_plat");
            go.transform.SetParent(transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(40f, 0.5f, 120f);
            go.transform.position = new Vec3(0, -0.25f, 0).ToUnity();
        }

        public override SpawnData SpawnData(int pid)
        {
            var d = new SpawnData();
            d.Values["body"] = "kin";
            return d;
        }

        public override Vec3 SpawnPoint(int pid, int idx) => new Vec3(idx * 3f - 6f, 1.0f, 50f);
        public override bool IsOver() => false;
    }

    public sealed class PredictModes : IModeRegistry
    {
        public bool Has(string id) => id == "predlab";
        public ModeBase Create(string id, GameObject host) => host.AddComponent<PredictLabMode>();
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "predlab" };
    }

    /// <summary>
    /// port/PHASE2.md 4.3 step 7 (profile_lab.gd:372-470 profile_net, with prediction): a --join client behind the
    /// fake-lag relay (60 ms round trip, +-10 ms jitter) holds W on a lab platform. Its own drawn body reaches 0.9 x walk
    /// within 1 tick of the server body's own time to get there (no lag in it); PredictionClient.Corrections == 0 over
    /// 10 s at 0 % loss and &lt; 5 at 2 % loss; the final positions agree within 0.03 m.
    /// (Godot, no prediction, on this PC: client_t90_ms 334, server_top 6.79, walk 4.80.)
    /// </summary>
    public class PredictionLabTests
    {
        [UnityTest]
        public IEnumerator PredictedWalkNoLoss() => Run((ushort)7826, "60,10,0", 0);

        [UnityTest]
        public IEnumerator PredictedWalkTwoPercentLoss() => Run((ushort)7827, "60,10,2", 4);

        static IEnumerator Run(ushort port, string lag, int maxCorrections)
        {
            var modes = new PredictModes();
            using var srv = SessionPeer.Server(port, true, modes);
            srv.Session.RequestMode("predlab");
            var node = NetNode.Client("cl_Runner", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Runner" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, modes);
            var spec = FakeLagSpec.Parse(lag, new GodotRng(4242))!;
            using var proxy = new UdpFakeLagProxy(spec);
            int relay = proxy.Start("127.0.0.1", port);
            bool hold = false;
            cl.Session.LocalBot = (pid, t) => new InputFrame
            {
                Move = hold ? new Vec2(0, -1) : Vec2.Zero,
                Aim = new Vec3(0, 0, -1),
                CamOrigin = GdVec.Inf,
                Human = true,
            };
            cl.Node.StartClient("127.0.0.1", (ushort)relay);
            yield return NetHandshakeTests.Until(() => cl.Session.Pred != null && cl.Session.Pred.Acked != 0, 15, "own prediction running");
            yield return new WaitForSecondsRealtime(1.5f);   // (land, settle)
            var pred = cl.Session.Pred!;
            var cbody = cl.Session.PredBody!;
            int cpid = cl.Net.MyId;
            var sbody = (PlayerBody)srv.Session.PlayersByPeer[cpid];
            double walk = Profiles.MoveOf("shooter").Walk;
            int corr0 = pred.Corrections;

            // client: ticks from the press until its own drawn body is at 0.9 x walk
            int cTicks = -1, cN = 0;
            bool cGo = false;
            Action<InputFrame> onPred = f =>
            {
                if (!cGo || cTicks >= 0)
                    return;
                cN++;
                if (cbody.MoverHSpeed >= 0.9 * walk)
                    cTicks = cN;
            };
            cl.Session.Predicted += onPred;
            // server: ticks from the first applied W frame until the body is at 0.9 x walk
            int sTicks = -1, sN = 0;
            bool sGo = false;
            double sTop = 0;
            Action onSrv = () =>
            {
                if (!sGo && sbody.LastInput.Move.LengthSquared() > 0.5f)
                    sGo = true;
                if (sGo)
                {
                    sTop = Math.Max(sTop, sbody.MoverHSpeed);
                    if (sTicks < 0)
                    {
                        sN++;
                        if (sbody.MoverHSpeed >= 0.9 * walk)
                            sTicks = sN;
                    }
                }
            };
            srv.AfterTick += onSrv;
            hold = true;
            cGo = true;
            yield return new WaitForSecondsRealtime(10f);
            hold = false;
            yield return new WaitForSecondsRealtime(1.5f);
            cl.Session.Predicted -= onPred;
            srv.AfterTick -= onSrv;
            int corr = pred.Corrections - corr0;
            var cp = cbody.Mover!.S.Pos;
            var sp = sbody.Mover!.S.Pos;
            float off = Vec3.Distance(cp, sp);
            float walked = 50f - sp.Z;
            Debug.Log(GdFormat.F("PCLAB predict lag=%s walk=%.2f client_t90_ticks=%d server_t90_ticks=%d server_top=%.2f corrections=%d replayed=%d walked=%.2f off_m=%.4f",
                lag, walk, (long)cTicks, (long)sTicks, sTop, (long)corr, (long)pred.Replayed, walked, off));
            Assert.Greater(cTicks, 0, "the client's own body reached 0.9 x walk");
            Assert.Greater(sTicks, 0, "the server body reached 0.9 x walk");
            Assert.LessOrEqual(cTicks, sTicks + 1, "the client gets to 0.9 x walk within 1 tick of the body's own time (no lag)");
            Assert.LessOrEqual(corr, maxCorrections, "corrections");
            Assert.LessOrEqual(off, 0.03f, "final positions agree");
            Assert.Greater(walked, 40f, "walked ~48 m in 10 s");
        }
    }
}
