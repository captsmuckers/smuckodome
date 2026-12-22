using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SmuckoDome.Game.Entities;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Is what ThirdPartySetup made still what its code makes? (2026-12-22: three playtests were built from a copy set up by older code. Two
    /// of Lilith's clips weren't in it, and she poured shots with a glass for a bottle.) Run() leaves a stamp of its own sources; a client
    /// build refuses an old one, and a take without its clip. Without the packs it says so and builds with the stand-ins.
    /// </summary>
    public static class SetupCheck
    {
        const string Root = "Assets/ThirdParty", Stamp = Root + "/setup_stamp.txt", Anim = Root + "/Resources/Models/lilith/anim.controller";

        /// <summary>A fingerprint of the setup's sources (every Editor/ThirdPartySetup*.cs).</summary>
        public static string Sources()
        {
            using var sha = SHA256.Create();
            var all = Directory.GetFiles("Assets/SmuckoDome/Editor", "ThirdPartySetup*.cs").OrderBy(p => p, StringComparer.Ordinal);
            var text = string.Concat(all.Select(p => Path.GetFileName(p) + "\n" + File.ReadAllText(p).Replace("\r\n", "\n") + "\n"));
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>The end of ThirdPartySetup.Run.</summary>
        public static void Write()
        {
            if (Directory.Exists(Root))
                File.WriteAllText(Stamp, Sources() + "\n");
        }

        /// <summary>Lilith's takes whose clip her animator hasn't got ("take: clip").</summary>
        public static List<string> TakesWithoutClips()
        {
            var o = new List<string>();
            var ctl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Anim);
            var have = new HashSet<string>(ctl == null ? Array.Empty<string>() : ctl.animationClips.Where(c => c != null).Select(c => c.name));
            if (ctl is UnityEditor.Animations.AnimatorController a)
                foreach (var l in a.layers)
                    foreach (var s in l.stateMachine.states)
                        if (s.state.motion != null)
                            have.Add(s.state.name);
            foreach (var kv in Lilith.Takes)
                if (!have.Contains(kv.Value.Clip))
                    o.Add(kv.Key + ": " + kv.Value.Clip);
            return o;
        }

        /// <summary>Why a client can't be built as things are ("" = it can).</summary>
        public static string Problem()
        {
            if (!File.Exists(Anim))
            {
                Debug.Log("SETUP: the packs aren't installed here (no " + Anim + "): this build has the stand-ins");
                return "";
            }
            const string Fix = " Run ThirdPartySetup.Run, then build.";
            var gone = TakesWithoutClips();
            if (gone.Count > 0)
                return "Lilith has no clip for " + string.Join(", ", gone) + "." + Fix;
            if (!File.Exists(Stamp))
                return "nobody knows which setup made " + Root + " (no " + Stamp + ")." + Fix;
            if (File.ReadAllText(Stamp).Trim() != Sources())
                return Root + " was made by older setup code than this." + Fix;
            return "";
        }
    }
}
