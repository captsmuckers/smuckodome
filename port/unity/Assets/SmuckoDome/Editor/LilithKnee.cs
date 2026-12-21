using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SmuckoDome.Game.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Leg audit of every clip of hers (2026-12-20, the owner: "her right knee shifts as if broken when she bends"): each
    /// clip plays through <see cref="Lilith.Play"/> (her tempo, crossfade from her idle, the controller's foot IK) and is
    /// stepped at 30 fps. Per knee and frame: the bend (degrees off straight) and where the knee points, as the share of
    /// its direction that is forward / sideways in her own frame (hips). A healthy bent knee points forward; flagged:
    /// bent more than 15 degrees with the knee pointing less than 40% forward (sideways or back). Prints one line per clip
    /// ("KNEE clip ...") and writes side / front frame strips (PNG) of the flagged clips round the worst frame, plus all
    /// clips with --all. Needs a display (graphics editor run):
    /// <c>Unity -batchmode -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.LilithKnee.Run -- --out=DIR [--all] [--clips=a,b]</c>
    /// </summary>
    public static class LilithKnee
    {
        const float Fps = 30f;

        /// <summary>Lilith.KneeFixes when that build has it (read by reflection: the same audit runs on the build before).</summary>
        static int Fixes
        {
            get => typeof(Lilith).GetField("KneeFixes")?.GetValue(null) is int n ? n : -1;
            set => typeof(Lilith).GetField("KneeFixes")?.SetValue(null, value);
        }

        sealed class Worst
        {
            public float T = -1f, Bend, Fwd = 1f, Side, ToeAng;
            public int Bad;
        }

        public static void Run()
        {
            string outDir = ".";
            bool all = false;
            var only = new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--out=", StringComparison.Ordinal)) outDir = a.Substring(6);
                if (a == "--all") all = true;
                if (a.StartsWith("--clips=", StringComparison.Ordinal))
                    foreach (var c in a.Substring(8).Split(','))
                        only.Add(c.Trim());
            }
            Directory.CreateDirectory(outDir);
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            if (prefab == null || ctl == null)
            {
                Debug.Log("LilithKnee: no bartender or no clips installed");
                return;
            }
            // --footik=off: the controller's states without foot IK for this run (put back before the editor quits)
            var restore = new List<UnityEditor.Animations.AnimatorState>();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--footik=off") >= 0 && ctl is UnityEditor.Animations.AnimatorController ac)
                foreach (var st in ac.layers[0].stateMachine.states)
                    if (st.state.iKOnFeet)
                    {
                        st.state.iKOnFeet = false;
                        restore.Add(st.state);
                    }
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var c in ctl.animationClips)
                if (only.Count == 0 || only.Contains(c.name))
                    names.Add(c.name);
            var report = new StringBuilder();
            foreach (var clip in names)
            {
                var (r, l, len) = Audit(prefab, clip, null);
                string line = string.Format(CultureInfo.InvariantCulture,
                    "KNEE {0,-34} len {1,5:0.00}s | R worst t={2,5:0.00} bend {3,5:0.0} off-front {4,5:0.0} fwd {5,5:0.00} side {6,5:0.00} bad {7,3} | L worst t={8,5:0.00} bend {9,5:0.0} off-front {10,5:0.0} fwd {11,5:0.00} side {12,5:0.00} bad {13,3}",
                    clip, len, r.T, r.Bend, r.ToeAng, r.Fwd, r.Side, r.Bad, l.T, l.Bend, l.ToeAng, l.Fwd, l.Side, l.Bad);
                line += " | knee fixes " + Fixes;
                Debug.Log(line);
                report.AppendLine(line);
                if (all || r.Bad > 0 || l.Bad > 0)
                {
                    float at = (r.Bad >= l.Bad ? r : l).T;
                    foreach (var a in Environment.GetCommandLineArgs())
                        if (a.StartsWith("--at=", StringComparison.Ordinal))
                            at = float.Parse(a.Substring(5), CultureInfo.InvariantCulture);
                    if (at < 0f)
                        at = len * 0.5f;
                    Strip(prefab, clip, at, outDir);
                }
            }
            File.WriteAllText(Path.Combine(outDir, "knee_report.txt"), report.ToString());
            foreach (var st in restore)
                st.iKOnFeet = true;
        }

        /// <summary>Her rest pose and her Humanoid zero pose (all muscles 0) and a few knee-stretch values: bend and direction of
        /// each knee. Prints "KNEE-POSE" lines.</summary>
        public static void Pose()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var her = UnityEngine.Object.Instantiate(prefab);
            her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180f, 0));
            var an = her.GetComponentInChildren<Animator>();
            void Log(string what)
            {
                var r = new Worst { Fwd = 9f };
                var l = new Worst { Fwd = 9f };
                MeasureAny(an, her.transform, true, r);
                MeasureAny(an, her.transform, false, l);
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "KNEE-POSE {0}: R bend {1:0.0} fwd {2:0.00} side {3:0.00} | L bend {4:0.0} fwd {5:0.00} side {6:0.00}", what, r.Bend, r.Fwd, r.Side, l.Bend, l.Fwd, l.Side));
            }
            Log("rest (bind pose)");
            var h = new HumanPoseHandler(an.avatar, an.transform);
            var pose = new HumanPose();
            h.GetHumanPose(ref pose);
            int rk = Array.IndexOf(HumanTrait.MuscleName, "Right Lower Leg Stretch"), lk = Array.IndexOf(HumanTrait.MuscleName, "Left Lower Leg Stretch");
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "KNEE-POSE rest muscles: R stretch {0:0.00} L stretch {1:0.00}", pose.muscles[rk], pose.muscles[lk]));
            foreach (float v in new[] { 1f, 0.8f, 0.5f, 0f, -0.5f })
            {
                for (int i = 0; i < pose.muscles.Length; i++)
                    pose.muscles[i] = 0f;
                pose.muscles[rk] = v;
                pose.muscles[lk] = v;
                h.SetHumanPose(ref pose);
                Log("muscles 0, knee stretch " + v.ToString("0.0", CultureInfo.InvariantCulture));
            }
            foreach (var hb in an.avatar.humanDescription.human)
                if (hb.humanName.Contains("LowerLeg") || hb.humanName.Contains("UpperLeg"))
                    Debug.Log("KNEE-POSE limit " + hb.humanName + "=" + hb.boneName + " default " + hb.limit.useDefaultValues + " min " + hb.limit.min + " max " + hb.limit.max + " center " + hb.limit.center);
            UnityEngine.Object.DestroyImmediate(her);
        }

        /// <summary>Her own frame from her hips: right = left thigh to right thigh (flattened), forward = right x up.</summary>
        static (Vector3 Fwd, Vector3 Right) Frame(Animator an)
        {
            var r = an.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - an.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
            var right = Vector3.ProjectOnPlane(r, Vector3.up).normalized;
            return (Vector3.Cross(right, Vector3.up).normalized, right);
        }

        static void MeasureAny(Animator an, Transform root, bool right, Worst w)
        {
            var hip = an.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg);
            var knee = an.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
            var foot = an.GetBoneTransform(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            Vector3 a = hip.position, k = knee.position, f = foot.position;
            w.Bend = 180f - Vector3.Angle(a - k, f - k);
            var line = (f - a).normalized;
            var off = ((k - a) - Vector3.Dot(k - a, line) * line).normalized;
            var (fwd, rt) = Frame(an);
            w.Fwd = Vector3.Dot(off, fwd);
            w.Side = Vector3.Dot(off, rt) * (right ? 1f : -1f);
        }

        /// <summary>Loop windows for long takes (--clips=a,b): her body muscles (no fingers, eyes, jaw) and her hands at 10 Hz
        /// over the whole take; for every window of 8-14 s the pose gap between its two ends (RMS muscle difference: the seam)
        /// and its hands' mean speed and hips' bob. Prints the best three per clip ("LOOP clip start end seam hands bob").</summary>
        public static void Loops()
        {
            var only = new List<string>();
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--clips=", StringComparison.Ordinal)) only.AddRange(a.Substring(8).Split(','));
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            var body = new List<int>();
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string n = HumanTrait.MuscleName[i];
                if (!n.Contains("Stretched") && !n.Contains("Spread") && !n.Contains("Eye") && !n.Contains("Jaw"))
                    body.Add(i);
            }
            foreach (var clip in only)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var g = UnityEngine.Object.Instantiate(prefab);
                var an = g.GetComponentInChildren<Animator>();
                an.runtimeAnimatorController = ctl;
                an.applyRootMotion = false;
                an.enabled = true;
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                an.Rebind();
                an.Update(0f);
                an.Play(clip, 0, 0f);
                float len = 0f;
                foreach (var c in ctl.animationClips)
                    if (c.name == clip)
                        len = c.length;
                var h = new HumanPoseHandler(an.avatar, an.transform);
                var pose = new HumanPose();
                var poses = new List<float[]>();
                var hand = new List<float>();
                var hip = new List<float>();
                Vector3? lr = null, ll = null;
                const float dt = 0.1f;
                for (float t = 0f; t < len; t += dt)
                {
                    an.Update(t == 0f ? 0f : dt);
                    h.GetHumanPose(ref pose);
                    var v = new float[body.Count];
                    for (int i = 0; i < body.Count; i++)
                        v[i] = pose.muscles[body[i]];
                    poses.Add(v);
                    var r = an.GetBoneTransform(HumanBodyBones.RightHand).position;
                    var l = an.GetBoneTransform(HumanBodyBones.LeftHand).position;
                    hand.Add(lr == null ? 0f : ((r - lr.Value).magnitude + (l - ll!.Value).magnitude) / dt);
                    lr = r;
                    ll = l;
                    hip.Add(an.GetBoneTransform(HumanBodyBones.Hips).position.y);
                }
                var best = new List<(float cost, float a, float b, float seam, float hands, float bob)>();
                int n = poses.Count;
                for (int a = 0; a < n; a += 2)
                    for (int b = a + 80; b <= Math.Min(n - 1, a + 140); b += 2)
                    {
                        float seam = 0f;
                        for (int i = 0; i < body.Count; i++)
                        {
                            float d = poses[a][i] - poses[b][i];
                            seam += d * d;
                        }
                        seam = Mathf.Sqrt(seam / body.Count);
                        float hs = 0f, lo = 9f, hi = -9f;
                        for (int k = a + 1; k <= b; k++)
                        {
                            hs += hand[k];
                            lo = Mathf.Min(lo, hip[k]);
                            hi = Mathf.Max(hi, hip[k]);
                        }
                        hs /= b - a;
                        float cost = seam * 10f + hs * 2f + (hi - lo) * 10f;
                        best.Add((cost, a * dt, b * dt, seam, hs, hi - lo));
                    }
                best.Sort((x, y) => x.cost.CompareTo(y.cost));
                var picked = new List<(float cost, float a, float b, float seam, float hands, float bob)>();
                foreach (var w in best)
                {
                    if (picked.Count >= 3)
                        break;
                    if (picked.Exists(p => Math.Abs(p.a - w.a) < 4f))
                        continue;
                    picked.Add(w);
                }
                foreach (var w in picked)
                    Debug.Log(string.Format(CultureInfo.InvariantCulture, "LOOP {0} start {1:0.0} end {2:0.0} seam {3:0.000} hands {4:0.00} m/s bob {5:0.000} m (take {6:0.0} s)",
                        clip, w.a, w.b, w.seam, w.hands, w.bob, len));
                h.Dispose();
                UnityEngine.Object.DestroyImmediate(g);
            }
        }

        /// <summary>--fbx=a.fbx,b.fbx: each model's takes, its avatar, its clips (import checks).</summary>
        /// <summary>The bar kit's held things' profiles at her game size (Lilith.PropHeight): radius from the axis (bounds centre)
        /// per tenth of the height, for Lilith.Grip.cs's Profiles. Logs "grip profile NAME: (y, r) ...".</summary>
        public static void GripProfiles()
        {
            foreach (var name in new[] { "flute", "wine", "cocktail", "glass", "beer", "beer_dark", "whisky", "shot", "cup", "mug", "bottle", "beer_bottle", "shaker" })
            {
                var p = Resources.Load<GameObject>("Models/bar/" + name);
                if (p == null)
                    continue;
                var g = UnityEngine.Object.Instantiate(p);
                var verts = new System.Collections.Generic.List<Vector3>();
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null)
                        foreach (var v in mf.sharedMesh.vertices)
                            verts.Add(mf.transform.TransformPoint(v));
                UnityEngine.Object.DestroyImmediate(g);
                if (verts.Count == 0)
                    continue;
                var b = new Bounds(verts[0], Vector3.zero);
                foreach (var v in verts)
                    b.Encapsulate(v);
                float scale = SmuckoDome.Game.Entities.Lilith.PropHeight("bar/" + name) / b.size.y;
                var r = new float[11];
                foreach (var v in verts)
                {
                    int k = Mathf.Clamp(Mathf.RoundToInt((v.y - b.min.y) / b.size.y * 10f), 0, 10);
                    r[k] = Mathf.Max(r[k], new Vector2(v.x - b.center.x, v.z - b.center.z).magnitude * scale);
                }
                var sb = new System.Text.StringBuilder("grip profile bar/" + name + ":");
                for (int k = 0; k <= 10; k++)
                    sb.Append(" (" + (k / 10f).ToString("0.0") + "f, " + r[k].ToString("0.000") + "f),");
                Debug.Log(sb.ToString());
            }
        }

        /// <summary>The grip lab (batch mode, no window): her right hand holds each kit item in turn (an empty grip with the item's
        /// profile) through the walk, every talking gesture and the work clips; logs "grip lab ITEM: frames, over, worst, parts".</summary>
        public static void GripLab()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null)
                return;
            var her = UnityEngine.Object.Instantiate(prefab);
            var bounds = new Bounds(her.transform.position, Vector3.zero);
            foreach (var r in her.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(r.bounds);
            her.transform.localScale *= Lilith.Height / bounds.size.y;
            her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.right));
            var b = Lilith.Attach(her);
            b.Step(1f / 30f);
            string only = "";
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--item=", StringComparison.Ordinal))
                    only = a.Substring(7);
            foreach (var item in new[] { "bar/glass", "bar/flute", "bar/wine", "bar/cocktail", "bar/whisky", "bar/shot", "bar/mug", "bar/cup", "bar/bottle", "bar/beer_bottle", "bar/shaker" })
            {
                if (only != "" && item != only)
                    continue;
                b.LabHold("lab:" + item, false);
                b.GripReset(false);
                var acts = new List<string> { "talk", "nod", "shake", "pick_up" };
                if (item == "bar/shaker")
                    acts.Add("shake_drink");
                if (item == "bar/bottle")
                    acts.Add("pour");
                foreach (var action in acts)
                {
                    if (!b.Play(action))
                        continue;
                    b.LabHold("lab:" + item, false);
                    for (int i = 0; i < 30 * 6 && b.Acting != ""; i++)
                        b.Step(1f / 30f);
                }
                if (item == "bar/shaker")
                {
                    // as at the bar: picked up during the reach under the back bar, held on into the shake (one hold)
                    b.LabHold("lab:" + item, false);
                    foreach (var action in new[] { "pick_bottle", "shake_drink" })
                        if (b.Play(action))
                            for (int i = 0; i < 30 * 9 && b.Acting != ""; i++)
                                b.Step(1f / 30f);
                }
                her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.right));
                var w = new Lilith.WalkSpec
                {
                    Path = new List<Vector3> { Vector3.zero, new Vector3(0, 0, 3f) }, EndFwd = Vector3.left, Len = 3f,
                    TurnIn = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90), Move = (float)SmuckoDome.Core.Casino.BarRules.MoveTime(3f),
                    TurnOut = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90),
                };
                int walks = b.Walks;
                b.LabWalk(w, b.Clock + w.Total);
                for (int i = 0; i < (int)((w.Total + 1f) * 30f) && b.Walks == walks; i++)
                    b.Step(1f / 30f);
                var (frames, bad, worst) = b.GripCheck(false);
                Debug.Log("grip lab " + item + ": frames " + frames + " over " + bad + " worst " + (worst * 100f).ToString("0.0") + " cm parts " + b.GripParts(false));
            }
            UnityEngine.Object.DestroyImmediate(her);
        }

        public static void FbxInfo()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--fbx=", StringComparison.Ordinal))
                    foreach (var path in a.Substring(6).Split(','))
                    {
                        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                        if (mi == null)
                        {
                            Debug.Log("FBXINFO " + path + ": no model importer");
                            continue;
                        }
                        foreach (var t in mi.importedTakeInfos)
                            Debug.Log("FBXINFO " + path + " take '" + t.name + "' " + t.startTime + "-" + t.stopTime + " s @" + t.sampleRate);
                        foreach (var c in mi.clipAnimations)
                            Debug.Log("FBXINFO " + path + " clip '" + c.name + "' take '" + c.takeName + "' frames " + c.firstFrame + "-" + c.lastFrame);
                        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                        {
                            if (o is Avatar av)
                                Debug.Log("FBXINFO " + path + " avatar human " + av.isHuman + " valid " + av.isValid);
                            if (o is AnimationClip ac)
                                Debug.Log("FBXINFO " + path + " anim '" + ac.name + "' " + ac.length + " s human " + ac.humanMotion);
                        }
                    }
        }

        /// <summary>--rig=Assets/...fbx: the clip on that model with its own avatar (the X Bot the clip was made on), to tell a
        /// bad clip from a bad retarget. Prints "KNEE-RIG" lines.</summary>
        public static void Rig()
        {
            string rig = "", clipName = "";
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--rig=", StringComparison.Ordinal)) rig = a.Substring(6);
                if (a.StartsWith("--clips=", StringComparison.Ordinal)) clipName = a.Substring(8);
            }
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(rig);
            if (ctl == null || model == null)
            {
                Debug.Log("LilithKnee: no rig " + rig);
                return;
            }
            foreach (var clip in clipName.Split(','))
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var g = UnityEngine.Object.Instantiate(model);
                g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180f, 0));
                var an = g.GetComponentInChildren<Animator>() ?? g.AddComponent<Animator>();
                an.runtimeAnimatorController = ctl;
                an.applyRootMotion = false;
                an.enabled = true;
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                an.Rebind();
                an.Update(0f);
                an.Play(clip, 0, 0f);
                float len = 0f;
                foreach (var c in ctl.animationClips)
                    if (c.name == clip)
                        len = c.length;
                var r = new Worst();
                var l = new Worst();
                for (float t = 0f; t < len; t += 1f / Fps)
                {
                    an.Update(1f / Fps);
                    Measure(an, g.transform, true, t, r);
                    Measure(an, g.transform, false, t, l);
                }
                if (r.Bad > 0 && an.avatar != null && an.avatar.isHuman)
                {
                    // back to the worst frame: the right leg's muscles there, and the knee with each one zeroed
                    an.Play(clip, 0, 0f);
                    an.Update(0f);
                    for (float t = 0f; t < r.T; t += 1f / Fps)
                        an.Update(1f / Fps);
                    var h = new HumanPoseHandler(an.avatar, an.transform);
                    var pose = new HumanPose();
                    h.GetHumanPose(ref pose);
                    var keep = (float[])pose.muscles.Clone();
                    var sb = new StringBuilder("KNEE-MUSCLES " + clip + " t=" + r.T.ToString("0.00", CultureInfo.InvariantCulture) + ":");
                    for (int i = 0; i < HumanTrait.MuscleCount; i++)
                    {
                        string n = HumanTrait.MuscleName[i];
                        if (!n.StartsWith("Right Upper Leg", StringComparison.Ordinal) && !n.StartsWith("Right Lower Leg", StringComparison.Ordinal) && !n.StartsWith("Right Foot", StringComparison.Ordinal))
                            continue;
                        var w0 = new Worst();
                        pose.muscles = (float[])keep.Clone();
                        h.SetHumanPose(ref pose);
                        MeasureAny(an, g.transform, true, w0);
                        pose.muscles[i] = 0f;
                        h.SetHumanPose(ref pose);
                        var w1 = new Worst();
                        MeasureAny(an, g.transform, true, w1);
                        sb.AppendFormat(CultureInfo.InvariantCulture, " | {0}={1:0.00} (zeroed: bend {2:0.0} fwd {3:0.00})", n, keep[i], w1.Bend, w1.Fwd);
                    }
                    int kr = Array.IndexOf(HumanTrait.MuscleName, "Right Lower Leg Stretch");
                    foreach (float v in new[] { 1.0f, 0.95f, 0.9f, 0.8f })
                    {
                        pose.muscles = (float[])keep.Clone();
                        pose.muscles[kr] = v;
                        h.SetHumanPose(ref pose);
                        var w2 = new Worst();
                        MeasureAny(an, g.transform, true, w2);
                        sb.AppendFormat(CultureInfo.InvariantCulture, " | stretch set {0:0.00}: bend {1:0.0} fwd {2:0.00}", v, w2.Bend, w2.Fwd);
                    }
                    Debug.Log(sb.ToString());
                }
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "KNEE-RIG {0} on {1}: R worst t={2:0.00} bend {3:0.0} fwd {4:0.00} bad {5} | L worst t={6:0.00} bend {7:0.0} fwd {8:0.00} bad {9}",
                    clip, Path.GetFileName(rig), r.T, r.Bend, r.Fwd, r.Bad, l.T, l.Bend, l.Fwd, l.Bad));
                UnityEngine.Object.DestroyImmediate(g);
            }
        }

        /// <summary>Energy of every clip (the idle audit, 2026-12-20: "an idle where she swings her arms and goes up on
        /// tiptoes"): played through Lilith.Play at her tempo, per clip the hips' vertical range, the highest heel lift off
        /// that foot's lowest point, the hands' mean speed and their largest swing (distance from the hips, range), and the
        /// hips' sideways range. Prints "MOTION" lines, writes motion_report.txt.</summary>
        public static void Motion()
        {
            string outDir = ".";
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--out=", StringComparison.Ordinal)) outDir = a.Substring(6);
            Directory.CreateDirectory(outDir);
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            var report = new StringBuilder();
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var c in ctl.animationClips)
                names.Add(c.name);
            foreach (var clip in names)
            {
                float hipMin = 9f, hipMax = -9f, sideMin = 9f, sideMax = -9f, heelR = 0f, heelL = 0f, footMinR = 9f, footMinL = 9f, footMaxR = -9f, footMaxL = -9f;
                float handPath = 0f, swingMin = 9f, swingMax = -9f, secs = 0f;
                Vector3? lastR = null, lastL = null;
                Audit(prefab, clip, (t, her) =>
                {
                    var an = her.GetComponentInChildren<Animator>();
                    var hips = an.GetBoneTransform(HumanBodyBones.Hips).position;
                    var (fwd, rt) = Frame(an);
                    hipMin = Mathf.Min(hipMin, hips.y); hipMax = Mathf.Max(hipMax, hips.y);
                    float side = Vector3.Dot(hips - her.transform.position, rt);
                    sideMin = Mathf.Min(sideMin, side); sideMax = Mathf.Max(sideMax, side);
                    float fr = an.GetBoneTransform(HumanBodyBones.RightFoot).position.y, fl = an.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;
                    footMinR = Mathf.Min(footMinR, fr); footMaxR = Mathf.Max(footMaxR, fr);
                    footMinL = Mathf.Min(footMinL, fl); footMaxL = Mathf.Max(footMaxL, fl);
                    var hr = an.GetBoneTransform(HumanBodyBones.RightHand).position;
                    var hl = an.GetBoneTransform(HumanBodyBones.LeftHand).position;
                    if (lastR != null) handPath += (hr - lastR.Value).magnitude + (hl - lastL!.Value).magnitude;
                    lastR = hr; lastL = hl;
                    float sw = Vector3.Dot(hr - hips, fwd) + Vector3.Dot(hl - hips, fwd);
                    swingMin = Mathf.Min(swingMin, sw); swingMax = Mathf.Max(swingMax, sw);
                    secs = t;
                });
                heelR = footMaxR - footMinR; heelL = footMaxL - footMinL;
                string line = string.Format(CultureInfo.InvariantCulture,
                    "MOTION {0,-34} hips bob {1,5:0.000} m  hips sway {2,5:0.000} m  heel lift R {3,5:0.000} L {4,5:0.000} m  hands {5,5:0.00} m/s  arm swing {6,5:0.00} m",
                    clip, hipMax - hipMin, sideMax - sideMin, heelR, heelL, secs > 0f ? handPath / secs : 0f, swingMax - swingMin);
                Debug.Log(line);
                report.AppendLine(line);
            }
            File.WriteAllText(Path.Combine(outDir, "motion_report.txt"), report.ToString());
        }

        /// <summary>Plays clip from her idle and measures both knees every frame; strips: render at the listed times.</summary>
        static (Worst R, Worst L, float Len) Audit(GameObject prefab, string clip, Action<float, GameObject>? atFrame)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var her = UnityEngine.Object.Instantiate(prefab);
            her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180f, 0));
            var b = Lilith.Attach(her);
            var an = her.GetComponentInChildren<Animator>();
            for (int i = 0; i < 30; i++)
                b.Step(1f / Fps);   // (a second of idling first: the clip crossfades in from her idle, as in the game)
            float len = 0f;
            foreach (var c in an.runtimeAnimatorController.animationClips)
                if (c.name == clip)
                    len = c.length;
            Fixes = 0;
            b.Play(clip);
            float dur = len / Mathf.Max(Lilith.Tempo, 0.05f) + 0.8f;
            var r = new Worst();
            var l = new Worst();
            for (float t = 0f; t < dur; t += 1f / Fps)
            {
                b.Step(1f / Fps);
                Measure(an, her.transform, true, t, r);
                Measure(an, her.transform, false, t, l);
                atFrame?.Invoke(t, her);
            }
            UnityEngine.Object.DestroyImmediate(her);
            return (r, l, len);
        }

        static void Measure(Animator an, Transform root, bool right, float t, Worst w)
        {
            var hip = an.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg);
            var knee = an.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
            var foot = an.GetBoneTransform(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            var hips = an.GetBoneTransform(HumanBodyBones.Hips);
            if (hip == null || knee == null || foot == null || hips == null)
                return;
            Vector3 a = hip.position, k = knee.position, f = foot.position;
            float bend = 180f - Vector3.Angle(a - k, f - k);
            var line = (f - a).normalized;
            var off = (k - a) - Vector3.Dot(k - a, line) * line;   // the knee's sideways offset from the hip-foot line
            if (bend < 15f || off.sqrMagnitude < 1e-8f)
                return;
            var dir = off.normalized;
            var (fwd, rt) = Frame(an);
            float df = Vector3.Dot(dir, fwd);
            float ds = Vector3.Dot(dir, rt) * (right ? 1f : -1f);   // + = outward
            // the knee against her front (round the hip-to-foot line): bad beyond 60 degrees (sideways or back)
            var pole = Vector3.ProjectOnPlane(fwd, line);
            float toeAng = pole.sqrMagnitude > 1e-8f ? Vector3.Angle(dir, pole) : 0f;
            bool bad = toeAng > 60f;
            if (bad)
                w.Bad++;
            if (w.T < 0f || toeAng > w.ToeAng)
            {
                w.ToeAng = toeAng;
                w.T = t;
                w.Bend = bend;
                w.Fwd = df;
                w.Side = ds;
            }
        }

        /// <summary>--clips=a,b --n=12: each clip's whole length in n frames (3/4 front and side), to judge its style.</summary>
        public static void Overview()
        {
            string outDir = ".";
            int n = 12;
            float from = -1f, to = -1f;   // (--from / --to: a time window instead of the whole clip: video frames)
            var only = new List<string>();
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--out=", StringComparison.Ordinal)) outDir = a.Substring(6);
                if (a.StartsWith("--n=", StringComparison.Ordinal)) n = int.Parse(a.Substring(4), CultureInfo.InvariantCulture);
                if (a.StartsWith("--from=", StringComparison.Ordinal)) from = float.Parse(a.Substring(7), CultureInfo.InvariantCulture);
                if (a.StartsWith("--to=", StringComparison.Ordinal)) to = float.Parse(a.Substring(5), CultureInfo.InvariantCulture);
                if (a.StartsWith("--clips=", StringComparison.Ordinal)) only.AddRange(a.Substring(8).Split(','));
            }
            Directory.CreateDirectory(outDir);
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            var ctl = Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            foreach (var clip in only)
            {
                float len = 0f;
                foreach (var c in ctl.animationClips)
                    if (c.name == clip)
                        len = c.length;
                float dur = len / Mathf.Max(Lilith.Tempo, 0.05f);
                var times = new List<float>();
                float t0 = from >= 0f ? from : 0.3f, t1 = to >= 0f ? to : dur - 0.3f;
                for (int i = 0; i < n; i++)
                    times.Add(t0 + i * (t1 - t0) / Mathf.Max(1, n - 1));
                Strip(prefab, clip, times, outDir);
            }
        }

        /// <summary>Side and front strips: 8 frames from at - 0.7 s to at + 0.7 s.</summary>
        static void Strip(GameObject prefab, string clip, float at, string outDir)
        {
            var times = new List<float>();
            for (int i = 0; i < 8; i++)
                times.Add(Mathf.Max(0f, at - 0.7f + i * 0.2f));
            Strip(prefab, clip, times, outDir);
        }

        static void Strip(GameObject prefab, string clip, List<float> times, string outDir)
        {
            var shots = new Dictionary<string, List<Texture2D>> { ["side"] = new List<Texture2D>(), ["front"] = new List<Texture2D>() };
            int next = 0;
            Audit(prefab, clip, (t, her) =>
            {
                if (next >= times.Count || t + 0.5f / Fps < times[next])
                    return;
                next++;
                Setup(out var cam);
                var c = her.transform.position;
                shots["side"].Add(Render(cam, c + new Vector3(-3.2f, 0.75f, 0f), c + new Vector3(0, 0.75f, 0)));
                shots["front"].Add(Render(cam, c + new Vector3(0.0f, 0.75f, -3.2f), c + new Vector3(0, 0.75f, 0)));
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
            });
            foreach (var kv in shots)
            {
                if (kv.Value.Count == 0)
                    continue;
                int w = kv.Value[0].width, h = kv.Value[0].height;
                var sheet = new Texture2D(w * kv.Value.Count, h, TextureFormat.RGB24, false);
                for (int i = 0; i < kv.Value.Count; i++)
                    sheet.SetPixels(i * w, 0, w, h, kv.Value[i].GetPixels());
                sheet.Apply();
                string safe = clip.Replace(' ', '_').Replace('(', '_').Replace(')', '_');
                File.WriteAllBytes(Path.Combine(outDir, "knee_" + safe + "_" + kv.Key + ".png"), sheet.EncodeToPNG());
            }
        }

        static void Setup(out Camera cam)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.52f, 0.5f);
            if (GameObject.Find("knee_key") == null)
            {
                var g = new GameObject("knee_key");
                var l = g.AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.1f;
                g.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                var fl = GameObject.CreatePrimitive(PrimitiveType.Plane);
                fl.name = "knee_floor";
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.27f));
                fl.GetComponent<Renderer>().sharedMaterial = m;
            }
            var cg = new GameObject("knee_cam");
            cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.05f;
        }

        static Texture2D Render(Camera cam, Vector3 pos, Vector3 look)
        {
            const int w = 300, h = 480;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();   // (the first render after a scene change can come out unlit)
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }
    }
}
