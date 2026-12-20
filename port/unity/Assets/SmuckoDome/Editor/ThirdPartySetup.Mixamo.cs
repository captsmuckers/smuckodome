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

        /// <summary>The idle set (looped); every other clip is a one-shot.</summary>
        public static readonly string[] MixamoLoops = { "Breathing Idle", "Idle", "Female Idle", "Bored", "Leaning", "Leaning (1)", "Look Around", "Look Around (1)", "weight shift", "Female Walk", "Catwalk Walk Forward", "Catwalk Idle" };

        /// <summary>Clips whose root motion stays a root-motion curve (not baked into the pose): her walk and its start / stop /
        /// turn-around (2026-12-20). Lilith.cs moves her by it (the start, stop and turn) or at its stride (the loop), so her
        /// feet never slide; without root motion applied they play on the spot like the rest.</summary>
        public static readonly string[] MixamoRootMotion = { "Catwalk Walk Forward", "Catwalk Walk Stop", "Catwalk Walk Start Backwards 180L", "Catwalk Walk Start Backwards 180R", "Female Start Walking", "Catwalk Sequence 01", "Catwalk Sequence 03" };

        static void Mixamo()
        {
            if (!AssetDatabase.IsValidFolder(MixamoDir))
            {
                Debug.Log("ThirdPartySetup: no Mixamo clips; the bartender keeps the procedural idle");
                return;
            }
            var clips = new List<AnimationClip>();
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { MixamoDir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var file = Path.GetFileNameWithoutExtension(p);
                string name = file.Contains("@") ? file.Substring(file.IndexOf('@') + 1) : file;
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
                mi.clipAnimations = new[] { c };
                mi.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview__"));
                if (clip != null)
                    clips.Add(clip);
            }
            if (clips.Count == 0)
                return;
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
