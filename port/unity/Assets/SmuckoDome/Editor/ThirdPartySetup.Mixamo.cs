using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Mixamo clips for the bartender (Assets/ThirdParty/Mixamo, git-ignored: Mixamo content never enters the public
    /// repo). Each FBX imports as a Humanoid (its own X Bot avatar) with one clip named after the file ("X Bot@Talking.fbx"
    /// -> "Talking"), root motion baked into the pose (she stays on her spot, feet on the floor), idles looped. Then
    /// <c>Resources/Models/lilith/anim.controller</c>: one state per clip, named as the clip, no transitions (Lilith.cs
    /// crossfades between them by name). Without the clips nothing is made and she keeps the procedural idle.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string MixamoDir = Root + "/Mixamo";
        const string ControllerOut = Root + "/Resources/Models/lilith/anim.controller";
        /// <summary>The player avatar's seated idles (AvatarSkin.SitClips).</summary>
        const string SitOut = Root + "/Resources/Models/avatar/sit.controller";

        /// <summary>The idle set (looped); every other clip is a one-shot.</summary>
        public static readonly string[] MixamoLoops = { "Breathing Idle", "Idle", "Female Idle", "Bored", "Leaning", "Leaning (1)", "Look Around", "Look Around (1)", "weight shift", "Female Walk", "Catwalk Walk Forward", "Catwalk Idle" };

        /// <summary>Clips whose root motion stays a root-motion curve (not baked into the pose): her walk and its start / stop /
        /// turn-around (2026-12-20). Lilith.cs moves her by it (the start, stop and turn) or at its stride (the loop), so her
        /// feet never slide; without root motion applied they play on the spot like the rest.</summary>
        public static readonly string[] MixamoRootMotion = { "Catwalk Walk Forward", "Catwalk Walk Stop", "Catwalk Walk Start Backwards 180L", "Catwalk Walk Start Backwards 180R", "Female Start Walking", "Catwalk Sequence 01", "Catwalk Sequence 03" };

        /// <summary>Rokoko Studio's free mocap (pc_run/Rokoko_Free_Mocap_FBX_263.zip, git-ignored like Mixamo): the clips
        /// she uses, as <c>Rokoko@&lt;Clip&gt;.fbx</c> (ThirdPartySetup.Fetch copies only the listed ones out of the zip).</summary>
        const string RokokoDir = Root + "/Rokoko";

        /// <summary>The Rokoko takes trimmed to a loop (seconds into the take; 0, 0 = the whole take): their root's walk and
        /// turn baked into the pose (she stays on her spot facing her way; the hips keep their sway). Chosen with
        /// LilithKnee.Loops (the window whose end pose meets its start, calm hands).</summary>
        public static readonly (string Name, float Start, float End)[] RokokoClips =
        {
            ("GentleSwayingDancing", 1.2f, 9.2f),
            ("Flirty", 4.6f, 13.4f),
            ("HeadTilts", 11.6f, 19.8f),
            ("LookingTouchingMirrorReflection", 7.8f, 16.4f),
            ("Leaning_Idle01", 5.6f, 17.6f),
            ("Sitting_Idle01", 8.6f, 16.6f),
            ("Sitting_Idle02", 6.0f, 14.0f),
        };

        /// <summary>Parts of a long take as clips of their own (seconds into it), facing her way from their first frame: she reaches up to
        /// the back bar's shelves twice, first her left hand, then her right.</summary>
        public static readonly (string Take, string Name, float Start, float End)[] Parts =
        {
            ("Organise_Shelves_01", "Shelf_Reach", 1.75f, 4.15f),
            ("Organise_Shelves_03", "Shelf_Low", 2.6f, 4.6f),   // (a small thing off the console, her right hand)
        };

        /// <summary>The bartender packs (ThirdPartySetup.Fetch): The Mighty Cat's bartender, ActorCore's motions, Kevin
        /// Iglesias' female idle.</summary>
        const string MightyCatDir = Root + "/MightyCat", ActorCoreDir = Root + "/ActorCore", KevinHumanDir = Root + "/KevinIglesiasHuman";

        /// <summary>Their looping takes (idles, the counter lean, listening); every other take is a one-shot.</summary>
        public static readonly string[] BarLoops = { "Counter_Idle", "Idle", "Interact_Lean_Listen_01", "Interact_Lean_Listen_02", "Lean_On_Counter", "BarChatLean", "HumanF_Idle01" };

        [MenuItem("SmuckoDome/Lilith animations")]
        public static void Animations() => Mixamo();

        static void Mixamo()
        {
            var dirs = new[] { MixamoDir, RokokoDir, MightyCatDir, ActorCoreDir, KevinHumanDir }.Where(AssetDatabase.IsValidFolder).ToArray();
            if (!AssetDatabase.IsValidFolder(MixamoDir))
            {
                Debug.Log("ThirdPartySetup: no Mixamo clips; the bartender keeps the procedural idle");
                return;
            }
            var clips = new List<AnimationClip>();
            foreach (var g in AssetDatabase.FindAssets("t:Model", dirs))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var file = Path.GetFileNameWithoutExtension(p);
                string name = file.Contains("@") ? file.Substring(file.IndexOf('@') + 1) : file;
                if (file.StartsWith("HumanF@", StringComparison.Ordinal))
                    name = "HumanF_" + name;   // (Kevin Iglesias' female idle)
                if (name.StartsWith("AS_Bartender_", StringComparison.Ordinal))
                    name = name.Substring("AS_Bartender_".Length);   // (The Mighty Cat's: Pour_Drink_01, Clean_Wipe_Counter_01...)
                // (the bartender packs' and ActorCore's takes: in place, facing her way, the hips' own motion kept)
                bool inPlace = !p.StartsWith(MixamoDir + "/", StringComparison.Ordinal) && !p.StartsWith(RokokoDir + "/", StringComparison.Ordinal);
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importBlendShapes = false;
                mi.importAnimation = true;
                var src = mi.defaultClipAnimations;
                if (src.Length == 0)
                {
                    Debug.LogWarning("ThirdPartySetup: no animation in " + p);
                    continue;
                }
                var c = src[0];
                // (the longest take: ActorCore files carry a one-frame "0_T-Pose" take first, the motion second)
                var takes = mi.importedTakeInfos;
                if (takes.Length > 1)
                {
                    var t = takes.OrderByDescending(x => x.stopTime - x.startTime).First();
                    c.takeName = t.name;
                    c.firstFrame = t.startTime * t.sampleRate;
                    c.lastFrame = t.stopTime * t.sampleRate;
                }
                c.name = name;
                c.loopTime = MixamoLoops.Contains(name);
                bool rm = MixamoRootMotion.Contains(name);
                c.lockRootRotation = !rm;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = !rm;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionXZ = false;
                c.keepOriginalPositionY = false;
                c.heightFromFeet = true;   // (the feet stay on the floor)
                if (inPlace)
                {
                    c.loopTime = BarLoops.Contains(name);
                    c.loopPose = c.loopTime;
                    c.lockRootRotation = true;
                    c.lockRootPositionXZ = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalOrientation = false;
                    c.keepOriginalPositionXZ = false;
                    c.keepOriginalPositionY = false;
                    c.heightFromFeet = true;
                }
                int rk = Array.FindIndex(RokokoClips, r => r.Name == name);
                if (rk >= 0)
                {
                    var (_, start, end) = RokokoClips[rk];
                    if (end > start)
                    {
                        float fps = mi.importedTakeInfos.Length > 0 && mi.importedTakeInfos[0].sampleRate > 0f ? mi.importedTakeInfos[0].sampleRate : 30f;
                        c.firstFrame = start * fps;
                        c.lastFrame = end * fps;
                    }
                    c.loopTime = true;
                    c.loopPose = true;   // (the loop's seam blended)
                    c.lockRootRotation = true;
                    c.lockRootPositionXZ = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalOrientation = false;
                    c.keepOriginalPositionXZ = false;
                    c.keepOriginalPositionY = false;
                    c.heightFromFeet = true;
                }
                var all = new List<ModelImporterClipAnimation> { c };
                foreach (var (take, part, start, end) in Parts)
                    if (take == name)
                    {
                        float fps = mi.importedTakeInfos.Length > 0 && mi.importedTakeInfos[0].sampleRate > 0f ? mi.importedTakeInfos[0].sampleRate : 30f;
                        all.Add(new ModelImporterClipAnimation
                        {
                            name = part, takeName = c.takeName, firstFrame = start * fps, lastFrame = end * fps, lockRootRotation = true, lockRootPositionXZ = true,
                            lockRootHeightY = true, heightFromFeet = true,
                        });
                    }
                mi.clipAnimations = all.ToArray();
                mi.SaveAndReimport();
                clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview__")));
            }
            if (clips.Count == 0)
                return;
            // the seated idles are the player's (AvatarSkin: a seated player breathes and shifts), not hers: their own
            // controller, Resources/Models/avatar/sit.controller
            var sit = clips.Where(c => c.name.StartsWith("Sitting_", StringComparison.Ordinal)).ToList();
            clips = clips.Where(c => !c.name.StartsWith("Sitting_", StringComparison.Ordinal)).ToList();
            AssetDatabase.DeleteAsset(SitOut);
            if (sit.Count > 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SitOut)!);
                var sc = AnimatorController.CreateAnimatorControllerAtPath(SitOut);
                foreach (var c in sit.OrderBy(x => x.name))
                    sc.layers[0].stateMachine.AddState(c.name).motion = c;
                EditorUtility.SetDirty(sc);
                Debug.Log("ThirdPartySetup: avatar sit idles (" + sit.Count + "): " + string.Join(", ", sit.Select(x => x.name + " " + x.length.ToString("0.0") + "s")));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerOut)!);
            AssetDatabase.DeleteAsset(ControllerOut);
            var ctl = AnimatorController.CreateAnimatorControllerAtPath(ControllerOut);
            var sm = ctl.layers[0].stateMachine;
            AnimatorState? def = null;
            foreach (var clip in clips.OrderBy(x => x.name))
            {
                var st = sm.AddState(clip.name);
                st.motion = clip;
                st.iKOnFeet = true;
                st.writeDefaultValues = true;
                if (clip.name == "Breathing Idle")
                    def = st;
            }
            if (def != null)
                sm.defaultState = def;
            EditorUtility.SetDirty(ctl);
            Debug.Log("ThirdPartySetup: lilith animations (" + clips.Count + "): " + string.Join(", ", clips.Select(x => x.name + (x.isLooping ? "*" : "") + " " + x.length.ToString("0.0") + "s")));
        }
    }
}
