using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The owner's medical safety rule (2026-12-23): nothing visible blinks, flashes or trembles; a lamp, colour, size or text
    /// changes at most once in two seconds, softly. These tests read the source of App, Game and Modes for the ways it has
    /// been broken before: a clock with a remainder, fast sines, random values on something visible, things gone within half
    /// a second, the packs' effects past FxTable. A line that is fine (a bot's thumb, a slow turn) stands in <see cref="Allowed"/> with
    /// its reason. A scan can't see everything: also read what you write, and use <see cref="CalmLamp"/> for what is switched.
    /// </summary>
    public class NoBlinkTests
    {
        /// <summary>Folders left out, and why.</summary>
        static readonly (string Dir, string Why)[] LeftOut =
        {
            ("Modes/Kart/", "calmed by its own helper on its own branch; this scan finds some 215 lines there, nearly all of them somebody's arms and legs: to be read before it comes in"),
            ("Modes/Sentai/", "tabled 2026-12-23, can't be started; must be fixed before it comes back (the list is at the top of SentaiMode.cs)"),
        };

        /// <summary>Lines that match and are fine: file, a piece of the line, why.</summary>
        static readonly (string File, string Piece, string Why)[] Allowed =
        {
            ("App/Casino/BalloonLook.cs", "Mathf.Cos(_beat * 5.2f)", "the pump's handle goes up and down as somebody pumps: movement"),
            ("App/Casino/Casino.cs", "_ticks % 30 == 0", "when a message is sent"),
            ("App/Casino/CasinoRoom.Lounge.cs", "(i % 2 == 0 ? 0.1f : 0.02f)", "a curtain's folds, not a clock"),
            ("App/Casino/SlotsTable.cs", "_ticks % 30 == 0", "when a message is sent"),
            ("App/Casino/CigarLook.cs", "Mathf.Cos(t * 3.1f) * 0.004f", "a wisp of smoke drifts by four millimetres"),
            ("App/Casino/ClimbLook.cs", "Mathf.Cos(t * 10f)", "a rung breaks and hangs: one swing, damped"),
            ("App/Casino/DartsTable.Client.cs", "Mathf.Sin((float)_t * 3f) * 0.002f", "a hand held too long sways by two millimetres"),
            ("App/Casino/DerbyTable.cs", "Math.Sin(_clock * 3.0 + i) * 4.0", "a snail rocks by four degrees as it crawls"),
            ("App/Casino/DrunkLook.cs", "Mathf.Repeat(_t, 4.3f)", "a drunk's eyelids close slowly, every four seconds"),
            ("App/Casino/DrunkLook.cs", "Mathf.Repeat(_t / life", "bubbles rise over a head for two to three seconds each"),
            ("Game/Entities/ClimbPose.cs", "Math.Sin(T * 5.0)", "legs find a hold on a ledge: movement"),
            ("Game/Entities/Lilith.Poise.cs", "Mathf.Repeat((_t - _poseAt) / 3.6f", "her hand wipes the bar: movement"),
            ("Game/Entities/Lilith.Poise.cs", "Mathf.Repeat(_t + (left", "her fingers, every thirteen seconds: movement"),
            ("Game/Entities/Lilith.cs", "Mathf.Sin(_t * 4.2f)", "she nods by two degrees: movement"),
            ("Game/World/PourStream.cs", "Mathf.Sin(t * 90f - since * 3f)", "ripples along a poured drink: t is the place on it, they creep"),
            ("Game/World/FxTable.cs", "Models.Load(\"fx/\"", "the one place the packs' effects come through, calmed there"),
            ("Modes/CritterCourt/CcAnimalLooks.cs", "Math.Sin(t * 6.0) * 0.6", "wings beat once a second: movement"),
            ("Modes/CritterCourt/CcAnimalLooks.cs", "Math.Sin(t * 12.0 + i * 1.7)", "legs lift by six centimetres at a walk: movement"),
            ("Modes/CritterCourt/CcAnimalLooks.cs", "Math.Sin(t * 6.0) * 0.25", "a tail wags once a second: movement"),
            ("Modes/CritterCourt/CritterCourtMode.Server.cs", "S.Bt % 0.5 < dt", "when the teams are evened out"),
            ("Modes/CritterCourt/CritterCourtMode.View.cs", "Mathf.Sin(now * 4f + i)", "a golden egg floats up and down by ten centimetres: movement"),
            ("Modes/Deadline/DeadlineMode.Shoot.cs", "(S.Now * 10.0) %", "when a spray's damage is sent; nothing is drawn of it"),
            ("Modes/DrivewayAvalanche/DrivewayAvalancheMode.cs", "(t * 30.0) % 2", "a bot's thumb"),
            ("Modes/DrivewayAvalanche/DrivewayAvalancheMode.cs", "(t * 20.0) % 2", "a bot's thumb"),
            ("Modes/BucketBrigade/BucketBrigadeMode.cs", "GdMath.FMod(S.Bt, 0.5) < dt", "when the teams are evened out"),
            ("Modes/DrivewayAvalanche/DrivewayAvalancheMode.cs", "GdMath.FMod(t + pid, 9.0)", "a bot's mind"),
            ("Modes/DrivewayHockey/DrivewayHockeyMode.cs", "GdMath.FMod(_bt, 0.5) < dt", "when the teams are evened out"),
            ("Modes/LawnChairs/LawnChairsMode.cs", "GdMath.FMod(t * ", "a bot's thumb"),
            ("Modes/LawnChairs/LawnChairsMode.cs", "GdMath.FMod(_lt", "a test's bots"),
            ("Modes/MowYourStripes/MowYourStripesMode.cs", "GdMath.FMod(_bt, 0.5) < dt", "when the teams are evened out"),
            ("Modes/PatioPanic/PatioPanicMode.cs", "GdMath.FMod(_bt, 0.9)", "a test's bot hops"),
            ("Modes/Template/TemplateMode.cs", "GdMath.FMod(t + pid", "a bot's thumb"),
            ("Modes/TugOfWar/TugOfWarMode.cs", "GdMath.FMod(_clock, R.Beat)", "the mallet swings to the drum's beat: movement"),
            ("Modes/YardSale/YardSaleMode.cs", "GdMath.FMod(t * 2.3 + pid", "a bot's thumb"),
            ("Modes/DrivewayHockey/DrivewayHockeyMode.cs", "Math.Sin(S.Clock * 6.0 + t) * 0.22", "a keeper sways from foot to foot, once a second: movement"),
            ("Modes/Firefighters/FirefightersMode.Hoses.cs", "Math.Sin(S.T * 5.0 + pid) * 0.12", "a hose under pressure swings a little: movement"),
            ("Modes/FuseBox/FuseBoxMode.cs", "tick % 2 == 0", "a bot's thumb"),
            ("Modes/FuseBox/FuseBoxMode.cs", "(tick + j * 20) % 40", "a test's bots"),
            ("Modes/FuseBox/FuseBoxMode.cs", "(tick + j * 24) % 48", "a test's bots"),
            ("Modes/LunchWars/LunchWarsMode.cs", "Debugging && R.Clock % 10.0", "a line in the log"),
            ("Modes/NeighborSiege/NeighborSiegeMode.Server.cs", "_tick % 15 == 0", "when a message is sent"),
            ("Modes/TugOfWar/TugOfWarMode.cs", "(int)(_clock * 2.0) % 4", "a creak of the rope: a sound"),
        };

        // a clock: t, T, _t, now, clock, tick, frame, age ... (with what it hangs on: S.Clock, Time.time)
        const string W = @"(?:[A-Za-z_][\w.]*\.)?(?:_?[tT]|tm|[bB]t|_?cl[tT]?|_cl|_?beat|_?[cC]lock|\w*Clock|[nN]ow\w*|_?[tT]icks?|\w*[tT]ime\w*|\w*[fF]rame\w*|\w*[aA]ge|\w+T)(?:\(\))?";
        static readonly Regex Remainder = new Regex(@"(?<![\w""%])" + W + @"\)?(?:\s*[-+*/]\s*[\w.()]+)*\)*\s*%\s*(?:\([^)]*\)|[\d.]+[fd]?)\)?\s*(?:[<>]|[!=]=)");
        static readonly Regex AgePart = new Regex(@"\b\w*[aA]ge\s*%\s*[\d.]+");
        static readonly Regex Mod = new Regex(@"(?:F|Pos|FPos)Mod\(\s*\(?(?:" + W + @"|_bt|_lt)\b");
        static readonly Regex PingPong = new Regex(@"PingPong\(");
        static readonly Regex Repeats = new Regex(@"Repeat\([^;]*\b(?:[tT]ime|_t|_clock|AnimT)\b");
        static readonly Regex Dice = new Regex(@"(?:intensity|\.color|[aA]lpha|opacity|ShakeOffset|FocusOffset|ExtraFov|SetActive|enabled)\b[^;]*(?:Random\.|\bRf\(|NextDouble|Randf)");
        static readonly Regex Gone = new Regex(@"Destroy\([^;]*,\s*0?\.[0-4]\d*f?\)");
        static readonly Regex Pack = new Regex(@"Load\w*(?:<\w+>)?\(""(?:Models/)?fx/");
        static readonly Regex Wave = new Regex(@"(?:Sin|Cos)\(");
        static readonly Regex Rate = new Regex(@"(?<![\w.])(?:\((?:float|double)\)\s*)?\(?" + W + @"(?![\w.(])(?:\s*[-+]\s*[\w.]+\))?\s*\*\s*(\d+(?:\.\d+)?)|(\d+(?:\.\d+)?)[fd]?\s*\*\s*(?:\((?:float|double)\)\s*)?" + W + @"(?![\w.(])");

        /// <summary>From here on a sine of a clock counts as fast (radians a second: 3 is a wave in two seconds).</summary>
        const double Fast = 2.9;

        /// <summary>What's wrong with a line of source, or "".</summary>
        static string Look(string line)
        {
            string s = line.Trim();
            if (s.StartsWith("//", StringComparison.Ordinal))
                return "";
            int c = s.IndexOf("   //", StringComparison.Ordinal);
            if (c >= 0)
                s = s.Substring(0, c);
            if (Remainder.IsMatch(s) || AgePart.IsMatch(s) || Mod.IsMatch(s)) return "a clock with a remainder";
            if (PingPong.IsMatch(s)) return "to and fro (PingPong)";
            if (Repeats.IsMatch(s)) return "a clock that starts over (Repeat)";
            if (Dice.IsMatch(s)) return "a random value on something visible";
            if (Gone.IsMatch(s)) return "gone within half a second";
            if (Pack.IsMatch(s)) return "a pack's effect past FxTable";
            foreach (Match m in Wave.Matches(s))
            {
                int depth = 1, j = m.Index + m.Length, from = j;
                while (j < s.Length && depth > 0)
                {
                    depth += s[j] == '(' ? 1 : s[j] == ')' ? -1 : 0;
                    j++;
                }
                foreach (Match q in Rate.Matches(s.Substring(from, Math.Max(0, j - 1 - from))))
                {
                    string n = q.Groups[1].Success ? q.Groups[1].Value : q.Groups[2].Value;
                    if (double.Parse(n, CultureInfo.InvariantCulture) >= Fast)
                        return "a fast sine of a clock";
                }
            }
            return "";
        }

        static IEnumerable<(string File, string Path)> Sources()
        {
            string root = Path.Combine(Application.dataPath, "SmuckoDome");
            foreach (var top in new[] { "App", "Game", "Modes" })
                foreach (var p in Directory.GetFiles(Path.Combine(root, top), "*.cs", SearchOption.AllDirectories))
                {
                    string f = p.Substring(root.Length + 1).Replace('\\', '/'), name = Path.GetFileName(p);
                    if (name.Contains("Labs") || name.Contains("Film") || name.Contains("Bots"))   // (tests of the modes, the film tools, the bots' heads: they draw nothing of their own)
                        continue;
                    bool left = false;
                    foreach (var (d, _) in LeftOut)
                        left |= f.StartsWith(d, StringComparison.Ordinal);
                    if (!left)
                        yield return (f, p);
                }
        }

        [Test]
        public void NothingInTheSourceBlinks()
        {
            var bad = new List<string>();
            var used = new HashSet<int>();
            int files = 0;
            foreach (var (file, path) in Sources())
            {
                files++;
                int n = 0;
                foreach (var line in File.ReadLines(path))
                {
                    n++;
                    string why = Look(line);
                    if (why == "")
                        continue;
                    int ok = -1;
                    for (int i = 0; i < Allowed.Length; i++)
                        if (Allowed[i].File == file && line.Contains(Allowed[i].Piece))
                            ok = i;
                    if (ok >= 0)
                        used.Add(ok);
                    else
                        bad.Add(file + ":" + n + " " + why + ": " + line.Trim());
                }
            }
            Assert.Greater(files, 300, "the source is where it should be");
            Assert.IsEmpty(bad, "make it steady (CalmLamp), or allow the line here with its reason:\n" + string.Join("\n", bad));
            for (int i = 0; i < Allowed.Length; i++)
                Assert.IsTrue(used.Contains(i), "no longer there, take it off the list: " + Allowed[i].File + " " + Allowed[i].Piece);
        }

        /// <summary>The scan finds what was really in the game on 2026-12-23.</summary>
        [Test]
        public void TheScanKnowsTheOldOnes()
        {
            foreach (var l in new[]
            {
                "bool flash = Time.realtimeSinceStartup % 0.5f < 0.25f;",
                "Bulbs[k] = attract ? (k + tick / 5) % 4 == 0 : (k + tick / 3) % 2 == 0;",
                "var c = Flash[i] > 0.0 ? ((T * 8.0) % 1.0 < 0.5 ? new Color(1, 1, 0.3f) : Color.white) : new Color(1, 1, 1, 0.9f);",
                "d.Light.SetActive(_t % (d.Armed ? 0.25 : 1.2) < (d.Armed ? 0.12 : 0.15));",
                "_light.intensity = _i * (1.2f + Mathf.Sin(_t * 17f) * 0.2f + Mathf.Sin(_t * 7.3f) * 0.3f) * 2f;",
                "float a = (float)Math.Clamp(c.Flash, 0.0, 1.0) * (0.55f + 0.45f * Mathf.Sin((float)clock * 25f));",
                "bool flick = hd.Inv && (int)(AnimT * 30.0) % 3 == 0;",
                "double f = age % 1.0;",
                "Flag(i, GdMath.FMod(t * 5.0 + i, 1.0) < 0.22);",
                "rig.ShakeOffset = new Vector2(Rf(-a, a), Rf(-a, a) * 0.7f);",
                "float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f);",
            })
                Assert.AreNotEqual("", Look(l), l);
            foreach (var l in new[] { "float br = Mathf.Sin(_t * 1.36f);", "int k = i % 2 == 0 ? 1 : 0;", "// t % 2 == 0" })
                Assert.AreEqual("", Look(l), l);
        }

        /// <summary>Whatever asks for it, a CalmLamp turns round at most once in two seconds and takes half a second to come up.</summary>
        [Test]
        public void ACalmLampCantBlink()
        {
            foreach (double period in new[] { 0.05, 0.13, 0.5, 1.0, 1.7, 2.5, 4.0 })
            {
                var lamp = new CalmLamp();
                float was = 0f, dt = 1f / 60f;
                int dir = 0;
                double turned = -10.0;
                for (int i = 0; i < 60 * 40; i++)
                {
                    double t = i * dt;
                    float v = lamp.Step(t % period < period * 0.5, dt);
                    Assert.LessOrEqual(Mathf.Abs(v - was), 0.06f, "soft, period " + period);
                    int d = v > was ? 1 : v < was ? -1 : 0;
                    if (d != 0 && d != dir)
                    {
                        if (dir != 0)
                            Assert.GreaterOrEqual(t - turned, d < 0 ? 1.4 : 0.6, "period " + period + " at " + t);
                        dir = d;
                        turned = t;
                    }
                    was = v;
                }
                if (period <= 1.7)
                    Assert.AreEqual(1f, was, "a quick blink is one steady light, period " + period);
            }
        }

        /// <summary>A hundred explosions at once are two within two seconds.</summary>
        [Test]
        public void ManyAtOnceDontAddUp()
        {
            var b = new CalmBudget(2);
            var at = new List<float>();
            for (int i = 0; i < 600; i++)
                if (b.Take(i / 60f))
                    at.Add(i / 60f);
            Assert.GreaterOrEqual(at.Count, 8);
            for (int i = 2; i < at.Count; i++)
                Assert.GreaterOrEqual(at[i] - at[i - 2], 1.99f);
            Assert.IsTrue(FxTable.IsBig("fire_explosion"));
            Assert.IsFalse(FxTable.IsBig("blood"));

            var s = new CalmShow();
            float was = 0f, wentAt = -10f;
            for (int i = 0; i < 1200; i++)
            {
                float t = i / 60f, v = s.Step((i / 7) % 2 == 0, 1f / 60f);
                if (v > was && was == 0f)
                {
                    Assert.GreaterOrEqual(t - wentAt, 1.4f, "it doesn't come back at once");
                    wentAt = t;
                }
                was = v;
            }
        }

        [Test]
        public void APacksEffectHasNoFlash()
        {
            Assert.IsTrue(FxTable.IsFlash(0.1f, 0.3f), "gone at once");
            Assert.IsTrue(FxTable.IsFlash(0.3f, 2f), "big and gone");
            Assert.IsFalse(FxTable.IsFlash(1f, 3f), "a cloud");
            var had = new Gradient();
            had.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 0.5f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            var g = FxTable.Soft(had);
            Assert.AreEqual(0f, g.Evaluate(0f).a, 0.01f, "it comes up");
            Assert.AreEqual(1f, g.Evaluate(0.3f).a, 0.05f);
            Assert.AreEqual(0f, g.Evaluate(1f).a, 0.01f, "and goes");
            Assert.Less(g.Evaluate(0.02f).b, 0.3f, "no white start");

            var go = new GameObject("fx");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.5f;
            main.startSize = 0.2f;
            float life = FxTable.Calm(ps);
            Assert.IsFalse(ps.main.loop, "once, not over and over");
            Assert.AreEqual(0.25f, ps.main.simulationSpeed, 0.01f, "slow enough to take two seconds");
            Assert.Greater(life, 2f);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
