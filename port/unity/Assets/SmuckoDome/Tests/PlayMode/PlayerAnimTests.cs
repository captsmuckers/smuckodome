using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The player's animation choice (player.gd _animate / _sound_tick / _air_pose / _animate_model / _play) against
    /// Godot. Data/player_anim_godot.txt is a 655-tick scenario: idle, walk, sprint, slow, a classic jump and fall,
    /// platformer hops and a long drop, standing still in the air, grab still / moving, slap, knocked, seated, climbing,
    /// two overrides, a teleport. It holds what Godot 4 picked running those functions, copied verbatim from player.gd
    /// (only the ray, the sounds and the model's visibility stubbed). Every tick must pick the same clip at the same
    /// speed scale, with the same number of clip starts.
    /// </summary>
    public class PlayerAnimTests
    {
        static string DataFile => Path.Combine(Application.dataPath, "SmuckoDome", "Tests", "PlayMode", "Data", "player_anim_godot.txt");

        static PlayerAnim.Flags FromGodot(int nf) => new PlayerAnim.Flags
        {
            Grab = (nf & 1) != 0, Ko = (nf & 2) != 0, Slap = (nf & 4) != 0, Out = (nf & 8) != 0,
            Seated = (nf & 16) != 0, Climb = (nf & 32) != 0, Platformer = (nf & 128) != 0,
        };

        [Test]
        public void ChoiceMatchesGodotEveryTick()
        {
            var a = new PlayerAnim();
            var bad = new List<string>();
            int n = 0, changes = 0;
            string last = "";
            foreach (var line in File.ReadAllLines(DataFile))
            {
                if (line.StartsWith("#") || line.Trim() == "")
                    continue;
                var halves = line.Split('|');
                var i = halves[0].Trim().Split(' ');
                var o = halves[1].Trim().Split(' ');
                double dt = double.Parse(i[0], System.Globalization.CultureInfo.InvariantCulture);
                var pos = new Vec3(F(i[1]), F(i[2]), F(i[3]));
                int nf = int.Parse(i[4]);
                bool ground = i[5] == "1";
                string? ov = i[6] == "-" ? null : i[6];
                a.Tick(dt, pos, FromGodot(nf), () => ground, ov, out _);
                double wantSpeed = double.Parse(o[1], System.Globalization.CultureInfo.InvariantCulture);
                int wantPlays = int.Parse(o[2]);
                if (a.Cur != o[0] || Math.Abs(a.SpeedScale - wantSpeed) > 1e-4 || a.Plays != wantPlays)
                    bad.Add(GdFormat.F("tick %d: got %s x%.4f (%d) want %s x%.4f (%d)", (long)n, a.Cur, a.SpeedScale, (long)a.Plays, o[0], wantSpeed, (long)wantPlays));
                if (a.Cur != last) changes++;
                last = a.Cur;
                n++;
            }
            Debug.Log(GdFormat.F("PCLAB player_anim ticks %d clip changes %d mismatches %d %s", (long)n, (long)changes, (long)bad.Count, bad.Count > 0 ? bad[0] : ""));
            Assert.AreEqual(655, n);
            Assert.IsEmpty(bad);
        }

        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>_play: a clip starts once (0.15 s blend); a missing clip changes nothing; the old rig's fallbacks.</summary>
        [Test]
        public void PlayAndFallbacks()
        {
            var starts = new List<(string, double)>();
            var a = new PlayerAnim { OnPlay = (c, b) => starts.Add((c, b)) };
            a.Play("walk", 1.2);
            a.Play("walk", 0.9);
            a.Play("no-such-clip");
            Assert.AreEqual("walk", a.Cur);
            Assert.AreEqual(0.9, a.SpeedScale);
            Assert.AreEqual(1, starts.Count);
            Assert.AreEqual(PlayerAnim.Blend, starts[0].Item2);
            var old = new PlayerAnim(new[] { "idle", "walk", "sit", "holding-both" });
            old.Choose(new PlayerAnim.Flags { Seated = true }, () => true, null);
            Assert.AreEqual("sit", old.Cur, "no drive clip: sit");
            old.Speed = 2.4;
            old.Choose(new PlayerAnim.Flags { Grab = true }, () => true, null);
            Assert.AreEqual("holding-both", old.Cur);
            Assert.AreEqual(0.8, old.SpeedScale, 1e-9, "no holding-walk: holding-both at speed / 3");
        }

        /// <summary>The Unity body's flags: climb / mantle are bits 30 / 29 (PlayerBody.Kin) where Godot has 32.</summary>
        [Test]
        public void UnityClimbBitsMapToClimb()
        {
            var go = new GameObject("anim_flags");
            try
            {
                var b = go.AddComponent<PlayerBody>();
                b.NetFlags = 1 << 30;
                Assert.IsTrue(b.AnimFlags.Climb);
                b.NetFlags = 1 << 29;
                Assert.IsTrue(b.AnimFlags.Climb);
                b.NetFlags = 1 | 128;
                Assert.IsTrue(b.AnimFlags.Grab && b.AnimFlags.Platformer && !b.AnimFlags.Climb);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
