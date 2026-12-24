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
            if (!Directory.Exists(Root))
                return;
            File.WriteAllText(Stamp, Sources() + "\n");
            File.WriteAllLines(MissingFile, ThirdPartySetup.Missing);
        }

        const string MissingFile = Root + "/setup_missing.txt";

        /// <summary>-strict, --strict or SMUCKO_STRICT=1: for whatever goes to a player. (2026-12-23: the PC built for days without 114 models; the setup said so in its
        /// log, one line each, and ended well.)</summary>
        public static bool Strict => Environment.GetEnvironmentVariable("SMUCKO_STRICT") == "1" || Array.Exists(Environment.GetCommandLineArgs(), a => a == "-strict" || a == "--strict");

        /// <summary>One list at the end of the setup, not a line here and there; strictly it's an error, and the editor ends with 1.</summary>
        public static void Say(List<string> missing)
        {
            if (missing.Count == 0)
            {
                Debug.Log("SETUP: every model's source is installed");
                return;
            }
            string all = "SETUP: " + missing.Count + " models have no source on this machine and stay boxes:\n  " + string.Join("\n  ", missing);
            if (!Strict)
            {
                Debug.LogWarning(all);
                return;
            }
            Debug.LogError(all);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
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
            if (Strict)
            {
                if (!File.Exists(MissingFile))
                    return "strict: no " + MissingFile + " (run ThirdPartySetup.Run)";
                var lacks = File.ReadAllLines(MissingFile).Where(l => l.Trim() != "").ToArray();
                if (lacks.Length > 0)
                    return "strict: " + lacks.Length + " models have no source on this machine: " + string.Join("; ", lacks);
            }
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
