using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;
using Bld = SmuckoDome.Game.World.Build;

namespace SmuckoDome.Tests.PlayMode
{
    public partial class CasinoNetTests
    {
        /// <summary>
        /// casino_area_batch (scripts/lobby/casino_batch_lab.gd:35-212, driven by casino_area_lab.gd; P4-CAS-18): does
        /// the budgeted, batched build lose anything? A host and two real clients: "Batch" (the client's build: a part at a
        /// time, BuildBudgetMs of work a frame, then the static batch) and "NoBatch" (LabDirect + LabNoBatch: the whole
        /// build in one frame, no batch). Both go down, back up, down again (the second build after the first copy went).
        /// Then each copy's colliders (path, kind, trigger, layer, place, turn, scale, size) and GameObjects (path, place)
        /// are listed twice 1 s apart (what moves on its own in that second is "moving", as Godot's lab), and the two
        /// builds compared: the same colliders exactly, beyond what moves; the same objects within Godot's slack.
        /// Beyond Godot's lab (which compares what's drawn: Unity's batch keeps every renderer, so it compares what's
        /// built): the build ran over several frames, each frame stopped within the budget (the work before its last part
        /// was under it), and the server never heard "ready" from Batch before its last part ran. The batch plan found
        /// parts to fold; with something drawing they're all statically batched (headless: nothing combines).
        /// </summary>
        [UnityTest]
        public IEnumerator AreaBatch()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var bc = DeadlineLabTests.Join(Port, "Batch", kids);
                var nc = DeadlineLabTests.Join(Port, "NoBatch", kids);
                int bid = 0, nid = 0;
                yield return srv.UntilTicks(() =>
                {
                    bid = PidOf(srv, "Batch");
                    nid = PidOf(srv, "NoBatch");
                    return bid != 0 && nid != 0 && gs.PlayersByPeer.ContainsKey(bid) && gs.PlayersByPeer.ContainsKey(nid)
                        && bc.Session.Mode is LobbyMode && nc.Session.Mode is LobbyMode;
                }, 30, "both clients in the yard");
                var ba = AreaOf(bc);
                var na = AreaOf(nc);
                na.LabDirect = true;
                na.LabNoBatch = true;
                int earlyReady = 0, buildingFrames = 0;
                bool Loaded()
                {
                    if (ba.Building)
                    {
                        buildingFrames++;
                        if (A.Loaded.ContainsKey(bid))   // (the server took its "ready" while it was still building)
                            earlyReady++;
                    }
                    return A.Loaded.ContainsKey(bid) && A.Loaded.ContainsKey(nid);
                }

                // down, back up, down again (casino_batch_lab.gd host_tick steps 0-4)
                double t0 = srv.Ticks;
                A.GoIn(gs.PlayersByPeer[bid]);
                A.GoIn(gs.PlayersByPeer[nid]);
                yield return srv.UntilTicks(Loaded, 40, "both clients' casinos built and ready");
                m["loaded_1"] = Math.Round((srv.Ticks - t0) / 60.0, 1);
                var frames1 = ba.BuildFrames;
                yield return srv.WaitTicks(2.0);
                A.GoOut(gs.PlayersByPeer[bid]);
                A.GoOut(gs.PlayersByPeer[nid]);
                yield return srv.WaitTicks(2.0);
                t0 = srv.Ticks;
                A.GoIn(gs.PlayersByPeer[bid]);
                A.GoIn(gs.PlayersByPeer[nid]);
                yield return srv.UntilTicks(Loaded, 40, "both clients' casinos built again");
                m["loaded_4"] = Math.Round((srv.Ticks - t0) / 60.0, 1);
                yield return srv.UntilTicks(() => ba.Casino != null && na.Casino != null, 10, "both copies in");
                var cb = ba.Casino!;
                var cn = na.Casino!;

                // the build itself: over several frames, each within the budget; ready only once it was built
                double overBudget = 0.0, maxFrame = 0.0;
                foreach (var x in ba.FrameMsBeforeLast)
                    overBudget = Math.Max(overBudget, x);
                foreach (var x in ba.FrameMs)
                    maxFrame = Math.Max(maxFrame, x);
                double maxStep = 0.0;
                string maxStepName = "";
                foreach (var e in cb.BuildProf)
                    if (e.Ms > maxStep)
                    {
                        maxStep = e.Ms;
                        maxStepName = e.Name;
                    }
                m["build_frames"] = new List<object?> { (long)frames1, (long)ba.BuildFrames };
                m["build_parts"] = (long)cb.StepsRun;
                m["build_work_ms"] = Math.Round(ba.LoadMs, 1);
                m["build_wall_ms"] = Math.Round(ba.BuildWallMs, 1);
                m["direct_ms"] = Math.Round(na.LoadMs, 1);
                m["max_frame_ms"] = Math.Round(maxFrame, 1);
                m["max_before_last_ms"] = Math.Round(overBudget, 2);
                m["max_part"] = maxStepName + " " + Math.Round(maxStep, 1);
                m["frames_seen_building"] = (long)buildingFrames;
                m["early_ready"] = (long)earlyReady;
                m["loads"] = new List<object?> { (long)ba.Loads, (long)na.Loads };
                m["direct_parts"] = (long)cn.StepsRun;

                // the batch plan (batch.gd stats)
                var bt = cb.Batcher;
                m["batched_plan"] = bt != null ? (long)bt.Planned : -1L;
                m["candidates"] = bt != null ? (long)bt.Candidates : -1L;
                m["meshes"] = bt != null ? (long)bt.Meshes : -1L;
                m["batched"] = bt != null ? (long)bt.Batched : -1L;
                m["groups"] = bt != null ? (long)bt.Combined : -1L;
                m["held"] = bt != null ? (long)bt.HeldN : -1L;
                m["batch_ms"] = bt != null ? Math.Round(bt.Ms, 1) : -1.0;
                m["nobatch_batcher"] = cn.Batcher != null;
                int notStatic = 0, folded = 0, tableRoots = 0;
                if (bt != null)
                {
                    var roots = new HashSet<Transform>();
                    foreach (var t in cb.Tables.Values())
                        roots.Add(t.Root);
                    foreach (var (part, anchor) in bt.Folded)
                    {
                        if (part == null)
                            continue;
                        folded++;
                        if (roots.Contains(part.transform))
                            tableRoots++;
                        if (Bld.Draws && (!part.TryGetComponent<Renderer>(out var r) || !r.isPartOfStaticBatch))
                            notStatic++;
                    }
                }
                m["folded_alive"] = (long)folded;
                m["folded_table_roots"] = (long)tableRoots;
                m["draws"] = Bld.Draws;
                m["not_static"] = (long)notStatic;

                // what each copy built, twice 1 s apart (casino_batch_lab.gd _compare)
                var colB1 = Colliders(cb.Root);
                var colN1 = Colliders(cn.Root);
                var objB1 = Objects(cb.Root);
                var objN1 = Objects(cn.Root);
                yield return srv.WaitTicks(1.0);
                var colB = Colliders(cb.Root);
                var colN = Colliders(cn.Root);
                var objB = Objects(cb.Root);
                var objN = Objects(cn.Root);
                int movColB = Changed(colB1, colB), movColN = Changed(colN1, colN);
                int movB = Changed(objB1, objB), movN = Changed(objN1, objN);
                var onlyColB = Only(colB, colN);
                var onlyColN = Only(colN, colB);
                var onlyB = Only(objB, objN);
                var onlyN = Only(objN, objB);
                m["colliders_batch"] = (long)colB.Count;
                m["colliders_nobatch"] = (long)colN.Count;
                m["moving_colliders"] = new List<object?> { (long)movColB, (long)movColN };
                m["only_batch_colliders"] = (long)onlyColB.Count;
                m["only_nobatch_colliders"] = (long)onlyColN.Count;
                m["only_batch_colliders_sample"] = Sample(onlyColB);
                m["only_nobatch_colliders_sample"] = Sample(onlyColN);
                m["parts_batch"] = (long)objB.Count;
                m["parts_nobatch"] = (long)objN.Count;
                m["moving_batch"] = (long)movB;
                m["moving_nobatch"] = (long)movN;
                m["only_batch"] = (long)onlyB.Count;
                m["only_nobatch"] = (long)onlyN.Count;
                m["only_batch_sample"] = Sample(onlyB);
                m["only_nobatch_sample"] = Sample(onlyN);
                m["tables"] = new List<object?> { (long)cb.Tables.Count, (long)cn.Tables.Count };
                m["buttons"] = new List<object?> { (long)cb.Btn.All.Count, (long)cn.Btn.All.Count };

                int movCol = Math.Max(movColB, movColN);
                int gap = Math.Abs(objB.Count - objN.Count);
                bool ok = frames1 > 1 && ba.BuildFrames > 1 && overBudget < CasinoArea.BuildBudgetMs && earlyReady == 0 && buildingFrames > 0
                    && ba.Loads == 2 && na.Loads == 2 && cb.StepsRun == cn.StepsRun + (bt != null ? 1 + CasinoBatch.ScanParts + CasinoBatch.FoldParts : 0)
                    && bt != null && bt.Candidates > 0 && bt.Planned > 0 && folded == bt.Planned && tableRoots == 0 && cn.Batcher == null
                    && (Bld.Draws ? bt.Batched == bt.Planned && notStatic == 0 : bt.Batched == 0)
                    && colB.Count == colN.Count && onlyColB.Count <= movCol && onlyColN.Count <= movCol
                    && cb.Tables.Count == cn.Tables.Count && cb.Btn.All.Count == cn.Btn.All.Count
                    && gap <= 12 && onlyN.Count <= Math.Max(movB, movN) + 12 && onlyB.Count <= Math.Max(movB, movN) + 12;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_area_batch " + GdJson.Stringify(d) + "   (Godot, drawn parts on two real clients: loaded_1 2.1, loaded_4 1.8, "
                    + "parts_batch 7056, parts_nobatch 7062, folded 1497, batched 1521 in 209 multimeshes, folded_moving_with_anchor 93, "
                    + "fold_mismatch 0, moving_batch 281, moving_nobatch 293, only_batch 102, only_nobatch 108 (the cross table's cars), "
                    + "nobatch_batched 0, errors 0 / 0, tables 20 (lounge skipped), ok)");
                Assert.IsTrue(ok, "casino_area_batch: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        static string PathOf(Transform t, Transform root)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null && p != root; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        static string V(Vector3 v) => v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2");

        static string Here(Transform t, Transform root)
        {
            var pos = root.InverseTransformPoint(t.position);
            var rot = (Quaternion.Inverse(root.rotation) * t.rotation).normalized;
            if (rot.w < 0f)
                rot = new Quaternion(-rot.x, -rot.y, -rot.z, -rot.w);   // (one sign for the same turn)
            return V(pos) + "|" + rot.x.ToString("F3") + "," + rot.y.ToString("F3") + "," + rot.z.ToString("F3") + "," + rot.w.ToString("F3");
        }

        /// <summary>Every collider under the casino's root: where, what shape, solid or a trigger, on which layer.</summary>
        static List<string> Colliders(Transform root)
        {
            var o = new List<string>();
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                var t = c.transform;
                string shape = c switch
                {
                    BoxCollider b => "box " + V(b.size) + " " + V(b.center),
                    SphereCollider s => "sphere " + s.radius.ToString("F3") + " " + V(s.center),
                    CapsuleCollider k => "capsule " + k.radius.ToString("F3") + " " + k.height.ToString("F3") + " " + k.direction,
                    MeshCollider mc => "mesh " + mc.convex + " " + (mc.sharedMesh != null ? mc.sharedMesh.vertexCount : 0),
                    _ => c.GetType().Name,
                };
                o.Add(PathOf(t, root) + "|" + shape + "|" + c.enabled + (c.isTrigger ? "|trigger" : "") + "|" + t.gameObject.layer + "|"
                    + t.gameObject.activeInHierarchy + "|" + Here(t, root) + "|" + V(t.lossyScale));
            }
            return o;
        }

        /// <summary>Every GameObject under the casino's root: its path and place.</summary>
        static List<string> Objects(Transform root)
        {
            var o = new List<string>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root)
                    o.Add(PathOf(t, root) + "|" + V(root.InverseTransformPoint(t.position)));
            return o;
        }

        static Dictionary<string, int> Count(List<string> l)
        {
            var d = new Dictionary<string, int>();
            foreach (var e in l)
                d[e] = d.TryGetValue(e, out var n) ? n + 1 : 1;
            return d;
        }

        /// <summary>The entries of x not in y (a multiset difference).</summary>
        static List<string> Only(List<string> x, List<string> y)
        {
            var c = Count(y);
            var o = new List<string>();
            foreach (var e in x)
                if (c.TryGetValue(e, out var n) && n > 0)
                    c[e] = n - 1;
                else
                    o.Add(e);
            return o;
        }

        static int Changed(List<string> x, List<string> y) => Only(x, y).Count;

        static List<object?> Sample(List<string> l)
        {
            var o = new List<object?>();
            for (int i = 0; i < l.Count && i < 6; i++)
                o.Add(l[i]);
            return o;
        }
    }
}
