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
    /// Settings &gt; Video &gt; Reduce flashing, ON (Flashing.Reduced): nothing visible blinks, flashes or trembles; a lamp, colour, size or text
    /// changes at most once in two seconds, softly. These tests look after that calm mode only; the lively look (the normal one) may do as it likes.
    /// They read the source of App, Game and Modes for the ways it has been broken before: a clock with a remainder, fast sines, random values on
    /// something visible, things gone within half a second, the packs' effects past FxTable. A line that asks Flashing.Reduced itself is fine; the lively half
    /// of a choice made on another line stands in <see cref="LivelyOnly"/>; a line that is fine in both (a bot's thumb, a slow turn) in <see cref="Allowed"/>
    /// with its reason. A scan can't see everything: also read what you write, and use <see cref="CalmLamp"/> for what is switched.
    /// </summary>
    public class NoBlinkTests
    {
        /// <summary>Folders left out, and why.</summary>
        static readonly (string Dir, string Why)[] LeftOut =
        {
            ("Modes/Sentai/", "tabled 2026-12-23, can't be started; must be fixed before it comes back (the list is at the top of SentaiMode.cs)"),
        };

        /// <summary>Lines that match and are fine: file, a piece of the line, why.</summary>
        static readonly (string File, string Piece, string Why)[] Allowed =
        {
            ("App/Casino/BalloonLook.cs", "Mathf.Cos(_beat * 5.2f)", "the pump's handle goes up and down as somebody pumps: movement"),
            ("App/Casino/Casino.cs", "_ticks % 30 == 0", "when a message is sent"),
            ("App/Casino/SlotsTable.cs", "_ticks % 30 == 0", "when a message is sent"),
            ("App/Casino/CigarLook.cs", "Mathf.Cos(t * 3.1f) * 0.004f", "a wisp of smoke drifts by four millimetres"),
            ("App/Casino/ClimbLook.cs", "Mathf.Cos(t * 10f)", "a rung breaks and hangs: one swing, damped"),
            ("App/Casino/DrunkLook.cs", "Mathf.Repeat(_t, 4.3f)", "a drunk's eyelids close slowly, every four seconds"),
            ("App/Casino/DrunkLook.cs", "Mathf.Repeat(_t / life", "bubbles rise over a head for two to three seconds each"),
            ("Game/Entities/Lilith.Poise.cs", "Mathf.Repeat((_t - _poseAt) / 3.6f", "her hand wipes the bar: movement"),
            ("Game/Entities/Lilith.Poise.cs", "Mathf.Repeat(_t + (left", "her fingers, every thirteen seconds: movement"),
            ("Game/Entities/Lilith.cs", "Mathf.Sin(_t * 4.2f)", "she nods by two degrees: movement"),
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
            ("Modes/Kart/KartFlag.cs", "0.006f * Mathf.Sin(v * 6.5f + _t * 2.3f)", "a flag's cloth waves by six millimetres"),
            ("Modes/Kart/Items/KartLilithView.cs", "_v += new Vector3(Mathf.Sin(_t * 7f", "a bat's way through the air"),
            ("Modes/Kart/Items/KartLilithView.cs", "_nodV += ", "a figure on a spring nods"),
            ("Modes/Kart/Items/KartLilithView.cs", "var rest = sh + ", "her hand at rest moves by a centimetre and a half"),
            ("Modes/Kart/Tracks/BeachMotion.cs", "FPosMod(t / secs + from, 1.0)", "a round of the wheel or the coaster: where a car is"),
            ("Modes/Kart/Tracks/BeachView.Fun.cs", "1.45f + 0.35f * Mathf.Sin(now * 3f)", "the hall of mirrors: one glass stretches you slowly, once in two seconds"),
            ("Modes/Kart/Tracks/BeachView.Fun.cs", "(Time.frameCount + i) % 3 == 0", "every third picture the mirrored figure's pose is taken again; it's drawn in every one"),
            ("Modes/Kart/Tracks/CoveMotion.cs", "GdMath.FPosMod(t, e.Period)", "a hazard's timetable"),
            ("Modes/Kart/Tracks/HarbourView.Hazards.cs", "0.7f + 0.3f * Mathf.Sin(now * 5f + k)", "how far out a brawler staggers"),
            ("Modes/Kart/Tracks/HarbourView.Hazards.cs", "1f + 0.04f * Mathf.Sin(now * 4f)", "a full net sags by four hundredths as it swings"),
            ("Modes/Kart/Tracks/HarbourView.Hazards.cs", "(int)(t / 3.0)) % 3 != 1", "which of three places a ball goes to"),
            ("Modes/Kart/Tracks/HarbourView.Kraken.cs", "u.P[j] += Way(h.Dir)", "an arm of the kraken winds"),
            ("Modes/Kart/Tracks/JungleView.Hazards.cs", "O(at, 0.25 + 0.3 * Math.Abs(Math.Sin(now * 6.0 + k)))", "how high the water jumps; the third value of Puff is its look"),
            ("Modes/Kart/Tracks/JungleView.Hazards.cs", "Time.frameCount > 5", "figures out of sight are moved every eighth picture"),
            ("Modes/Kart/Tracks/JungleView.Snakes.cs", "o.Body.Skin(", "a snake breathes and its arches sway"),
            ("Modes/Kart/Tracks/KaboomMotion.cs", "GdMath.FPosMod(t - h.Phase, h.Period)", "a hazard's timetable"),
            ("Modes/Kart/Tracks/KitView.cs", "GdMath.FMod(c.T, cyc)", "a figure's walk: where it is on its round"),
            ("Modes/Kart/Tracks/NeonView.Stars.cs", "_steps.Cycle(t) % 2 == k", "which of her two feet comes next: the tread under it goes through Calm.Level"),
            ("Modes/Kart/Tracks/NeonView.Stars.cs", "_whiskers[k].SetPosition", "the dragon's whiskers wave"),
            ("Modes/Kart/Tracks/SnowMotion.cs", "GdMath.FPosMod(t - e.Phase + Lead, e.Period)", "a hazard's timetable"),
            ("Modes/Kart/Tracks/SnowView.Hazards.cs", "AudioSystem.At(\"lw_swing_pillow\"", "a sound"),
            ("Modes/Kart/Tracks/SnowView.cs", "Mathf.PingPong(y, 256)", "a picture made once"),
            ("Modes/Kart/Tracks/SpaceView.Halls.cs", "0.12f * Mathf.Sin(t * 19f)", "a mesh made once: t is the place along it"),
            ("Modes/Kart/Tracks/SpaceView.Hazards.cs", "1f + 0.02f * Mathf.Sin(now * 6f)", "a puddle's edge moves by two hundredths"),
            ("Modes/Kart/Tracks/SpeedwayView.Live.cs", "++_tick % 5 != 0", "how often the board is looked at"),
            ("Modes/Kart/Tracks/VolcanoView.Hazards.cs", "Mathf.Repeat(time * 0.45f", "a puff's way up, over two seconds"),
            ("Modes/Kart/Tracks/WildMesh.cs", "Mathf.PingPong(u, 1f)", "a mesh made once"),
            ("Modes/Kart/Tracks/WorksMotion.cs", "GdMath.FPosMod(", "where a crane or a belt is on its round"),
            ("Modes/Kart/Tracks/BeachView.Hazards.cs", "0.1f * Mathf.Sin(now * 6f + k)", "a crab's place"),
            ("Modes/Kart/Tracks/BeachView.Hazards.cs", "0.09f * Mathf.Abs(Mathf.Sin(now * 3.1f))", "a jammed door pushes a little"),
            ("Modes/Kart/Tracks/FactoryView.People.cs", "Mathf.PingPong(now * 0.6f", "a rat runs to and fro"),
            ("Modes/Kart/Tracks/GridlockView.People.cs", "Mathf.PingPong(way, len)", "somebody walks to and fro"),
            ("Modes/Kart/Tracks/HarbourView.Crew.cs", "Mathf.PingPong(u, span)", "a gunner walks to and fro"),
            ("Modes/Kart/Tracks/HarbourView.Crew.cs", "0.35 * Math.Sin(now * 5 + h.K)", "a parrot's way through the air"),
            ("Modes/Kart/Tracks/HarbourView.Hazards.cs", "float spin = 190f", "which way a loose cannon turns this time"),
            ("Modes/Kart/Tracks/JungleView.Beasts.cs", "Mathf.Sin(now * 9f + ph) : -78f", "a bird's wings"),
            ("Modes/Kart/Tracks/JungleView.Beasts.cs", "1.3 * Math.Sin(now * 5.0 + ph)", "a bat's place"),
            ("Modes/Kart/Tracks/JungleView.Beasts.cs", "0.5 * Math.Sin(now * 7.0 + ph)", "how high a bat flies"),
            ("Modes/Kart/Tracks/JungleView.Beasts.cs", "Mathf.Sin(now * 6f + ph) : -80f", "a bat's wings"),
            ("Modes/Kart/Tracks/JungleView.Places.cs", "48f * Mathf.Sin(now * 7.5f", "a butterfly's wings"),
            ("Modes/Kart/Tracks/SnowView.People.cs", "y = Lie(at) + 3.4", "a sledge bounces down its run"),
            ("Modes/Kart/Tracks/SpaceView.Life.cs", "Mathf.PingPong(now * 1.1f", "somebody walks to and fro"),
            ("Modes/Kart/Tracks/SpaceView.Life.cs", "Mathf.PingPong(way, len)", "somebody walks to and fro"),
            ("Modes/Kart/Tracks/VolcanoView.Hazards.cs", "float wob = 0.12f", "the edge of falling lava, by twelve centimetres"),
            ("Modes/LunchWars/LunchWarsMode.cs", "Debugging && R.Clock % 10.0", "a line in the log"),
            ("Modes/NeighborSiege/NeighborSiegeMode.Server.cs", "_tick % 15 == 0", "when a message is sent"),
            ("Modes/TugOfWar/TugOfWarMode.cs", "(int)(_clock * 2.0) % 4", "a creak of the rope: a sound"),
        };

        /// <summary>The lively half of a choice made near by: not used, or not shown, when Flashing.Reduced (each file is checked to ask for it).</summary>
        static readonly (string File, string Piece)[] LivelyOnly =
        {
            ("Modes/Kart/KartRaceScreen.cs", "0.08f * Mathf.Sin(Time.unscaledTime * 7f)"),   // (the item in the slot pulses)
            ("Modes/Kart/Tracks/NeonView.Halls.cs", "((int)Math.Floor(beat) + k) % 4 < 2"),   // (the club's floor on the beat)
            ("Modes/Kart/Tracks/ParkView.Beasts.cs", "0.15f * Mathf.Sin(now * 13f)"),   // (the dragon's fire)
            ("App/Casino/HumidorLook.cs", "float k = calm ?"),
            ("App/Casino/CasinoKit.cs", "Mathf.Repeat(Time.time / 1.2f - i / 3f, 1f)"),
            ("App/Casino/PinballTable.Client.cs", "Bulbs[k] = attract"),
            ("App/Casino/HoldemTable.View.cs", "double pulse = 0.5 + 0.5"),
            ("Game/World/Signs/SignMotion.cs", "return u.Act >= '3'"),
            ("Modes/Artillery/ArtilleryView.Draw.cs", "SetActive(calm || _t"),
            ("Modes/Bumper/BumperMode.cs", "float j = (long)(S.Clock * 20.0)"),
            ("Modes/Firefighters/FireFx.cs", "_light.intensity = _i *"),
            ("Modes/LunchWars/LunchFeel.cs", "new Vector2(Rf(-a, a)"),
            ("Modes/LunchWars/LunchHudModel.cs", "double f = age % 1.0"),
            ("Modes/PatioPanic/PatioPanicMode.cs", "var jit = new Vec3("),
            ("Modes/PatioPanic/PatioPanicMode.cs", "var rattle = "),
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

        // Somebody or something that moves: a position, a rotation or a limb's angle gets the sine. Kart has a few hundred of them
        // (crews, crowds, beasts), so they're let through together: only up to ten radians a second (faster is a tremble), and never a
        // line that has anything to do with light, colour, size or being there at all.
        static readonly Regex Moves = new Regex(@"local(?:Rotation|Position|EulerAngles)\b|\.(?:position|rotation)\b|\b(?:Turn|Swing|Go)\(|\b(?:float|double)?\s*\w*(?:[bB]ob|[aA]rm|[lL]eg|[hH]ead|[sS]way|[rR]oll|[lL]ean|[fF]lap|[hH]op|[nN]od|[lL]ift|[jJ]olt|[sS]hake|[gG]ape|[rR]each|[cC]heer)\w*\s*=(?!=)");
        static readonly Regex Seen = new Regex(@"[cC]olor|Rgba|[eE]mi[st]|[iI]ntensity|[aA]lpha|[gG]low|[lL]ight|\b[lL]it|SetActive|enabled|localScale|[tT]int|[oO]pacity|[sS]hown?\(|[vV]isible|[pP]uls|[bB]right|[fF]lick|[sS]park|[fF]lash|[fF]lame|Mats\.|Paint|Glare");
        const double Tremble = 10.0;

        /// <summary>From here on a sine of a clock counts as fast (radians a second: 3 is a wave in two seconds).</summary>
        const double Fast = 2.9;

        /// <summary>A clock with a remainder (not "now * (k % 2 == 0 ? 9 : -7)": there it's an index that has one).</summary>
        static bool Clocked(string s)
        {
            foreach (Match m in Remainder.Matches(s))
                if (!Index.IsMatch(m.Value))
                    return true;
            return false;
        }

        static readonly Regex Index = new Regex(@"\(\s*[ijk]\s*%");

        /// <summary>What's wrong with a line of source, or "".</summary>
        static string Look(string line, bool crowd = false)
        {
            string s = line.Trim();
            if (s.StartsWith("//", StringComparison.Ordinal) || s.Contains("Flashing.Reduced") || crowd && s.Contains("Calm.On"))   // (Modes/Kart asks by way of its own Calm)
                return "";
            int c = s.IndexOf("   //", StringComparison.Ordinal);
            if (c >= 0)
                s = s.Substring(0, c);
            if (Clocked(s) || AgePart.IsMatch(s) || Mod.IsMatch(s)) return "a clock with a remainder";
            bool moves = crowd && Moves.IsMatch(s) && !Seen.IsMatch(s);
            if (PingPong.IsMatch(s) && !moves) return "to and fro (PingPong)";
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
                    if (double.Parse(n, CultureInfo.InvariantCulture) is double r && (moves ? r > Tremble : r >= Fast))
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
            var lively = new HashSet<int>();
            int files = 0;
            foreach (var (file, path) in Sources())
            {
                files++;
                int n = 0;
                foreach (var line in File.ReadLines(path))
                {
                    n++;
                    string why = Look(line, file.StartsWith("Modes/Kart/", StringComparison.Ordinal));
                    if (why == "")
                        continue;
                    int ok = -1;
                    for (int i = 0; i < Allowed.Length; i++)
                        if (Allowed[i].File == file && line.Contains(Allowed[i].Piece))
                            ok = i;
                    int half = Array.FindIndex(LivelyOnly, a => a.File == file && line.Contains(a.Piece));
                    if (ok >= 0)
                        used.Add(ok);
                    else if (half >= 0 && (File.ReadAllText(path) is var all && (all.Contains("Flashing.Reduced") || file.StartsWith("Modes/Kart/", StringComparison.Ordinal) && all.Contains("Calm.On"))))
                        lively.Add(half);
                    else
                        bad.Add(file + ":" + n + " " + why + ": " + line.Trim());
                }
            }
            Assert.Greater(files, 300, "the source is where it should be");
            Assert.IsEmpty(bad, "make it steady (CalmLamp), or allow the line here with its reason:\n" + string.Join("\n", bad));
            for (int i = 0; i < Allowed.Length; i++)
                Assert.IsTrue(used.Contains(i), "no longer there, take it off the list: " + Allowed[i].File + " " + Allowed[i].Piece);
            for (int i = 0; i < LivelyOnly.Length; i++)
                Assert.IsTrue(lively.Contains(i), "no longer there, take it off the list: " + LivelyOnly[i].File + " " + LivelyOnly[i].Piece);
        }

        /// <summary>The setting picks between the packs' lively effects and the calm ones, at once.</summary>
        [Test]
        public void TheSettingPicksTheEffects()
        {
            Game.UI.UserSettings.UseMemory();
            try
            {
                Assert.AreEqual("hit_heavy", FxTable.Row("impact_heavy")!.Value.Fx, "off: as lively as it was");
                Assert.AreEqual("smoke_puff", FxTable.Row("poof", "deadline")!.Value.Fx);
                Assert.Less(FxTable.Row("poof", "lobby")!.Value.Scale, 0.3f, "in the yard and the casino a small puff");
                Assert.AreEqual(FxBlast.Name, FxTable.Row("boom", "deadline")!.Value.Fx);
                Game.UI.UserSettings.SetVideo("reduce_flashing", "1");
                Assert.AreEqual(FxGrit.Name, FxTable.Row("impact_heavy")!.Value.Fx, "on: chips");
                Assert.AreEqual("", FxTable.Row("poof", "lobby")!.Value.Fx);
                Assert.IsNull(FxTable.Row("zone_heal", "lunch"), "no circles");
                Assert.AreEqual(FxBlast.Name, FxTable.Row("boom", "deadline")!.Value.Fx, "an explosion is one in both");
            }
            finally
            {
                Game.UI.UserSettings.UseMemory();
            }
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
            foreach (var l in new[] { "float glow = Mathf.Sin(now * 9f);", "b.localRotation = Quaternion.Euler(0, 0, 3f * Mathf.Sin(now * 17f));", "_lamp.localScale = Vector3.one * Mathf.Sin(now * 5f);" })
                Assert.AreNotEqual("", Look(l, true), "not even in a crowd: " + l);
            Assert.AreEqual("", Look("b.Body.localRotation = Quaternion.Euler(9f * Mathf.Sin(now * 5f), 0, 0);", true), "somebody walks");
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

        /// <summary>The one at my feet always shows something, whatever goes on elsewhere, and never more than the limit is bright.</summary>
        [Test]
        public void TheOneAtMyFeetIsNeverMissing()
        {
            Vector3 eye = new Vector3(0, 2, -4), look = Vector3.forward;
            var feet = new Vector3(0, 0, 0);
            Assert.AreEqual(FxView.Near, FxLimit.View(feet, eye, look));
            Assert.AreEqual(FxView.Near, FxLimit.View(new Vector3(0, 0, -8), eye, look), "just behind me, at my feet");
            Assert.AreEqual(FxView.Unseen, FxLimit.View(new Vector3(0, 0, -60), eye, look), "behind me");
            Assert.AreEqual(FxView.Far, FxLimit.View(new Vector3(0, 0, 90), eye, look), "far away");
            var lim = new FxLimit(2);
            for (int i = 0; i < 50; i++)   // a fight far off and one behind my back
            {
                Assert.AreEqual(FxShow.Soft, lim.Next(FxView.Far, false, true, i * 0.01f));
                Assert.AreEqual(FxShow.Nothing, lim.Next(FxView.Unseen, false, true, i * 0.01f));
            }
            Assert.AreEqual(FxShow.Full, lim.Next(FxView.Near, false, true, 0.5f), "they took nothing from the one near me");
            Assert.AreEqual(FxShow.Soft, new FxLimit(2).Next(FxView.Near, false, false, 0f), "no room for another: something soft");
            var bright = new List<float> { 0.5f };
            for (int i = 0; i < 1200; i++)
            {
                float t = 0.51f + i / 60f;
                var s = lim.Next(FxView.Near, false, true, t);
                Assert.AreNotEqual(FxShow.Nothing, s, "never nothing");
                if (s == FxShow.Full)
                    bright.Add(t);
            }
            Assert.Greater(bright.Count, 10);
            for (int i = 2; i < bright.Count; i++)
                Assert.GreaterOrEqual(bright[i] - bright[i - 2], 1.99f, "two within two seconds");
        }

        /// <summary>The dim ring is really there, and one at a spot.</summary>
        [Test]
        public void TheRingIsThere()
        {
            int had = CalmFx.Rings;
            var at = new Vector3(500, 0, 500);
            CalmFx.Ring(at, 2f, Color.red);
            CalmFx.Ring(at + Vector3.right * 0.1f, 2f, Color.red);
            Assert.AreEqual(had + 1, CalmFx.Rings);
            CalmFx.Ring(at + Vector3.right * 10f, 2f, Color.red);
            Assert.AreEqual(had + 2, CalmFx.Rings);
            foreach (var f in UnityEngine.Object.FindObjectsByType<CalmFx>(FindObjectsSortMode.None))
                if ((f.transform.position - at).magnitude < 20f)
                    UnityEngine.Object.DestroyImmediate(f.gameObject);
        }

        /// <summary>One explosion is one flash: its light rises once and falls once, quickly up and gone within 0.6 s, and it never fills the picture.</summary>
        [Test]
        public void AnExplosionHasOnePeak()
        {
            foreach (bool warn in new[] { false, true })
            {
                int turns = 0, dir = 1;
                float was = 0f, top = 0f, topAt = 0f;
                for (int i = 1; i <= 480; i++)
                {
                    float t = i / 240f, v = (warn ? 0f : FxBlast.CoreAt(t)) + 0.4f * FxBlast.RingAt(t, warn);
                    Assert.LessOrEqual(v, 1.41f);
                    if (v > top) { top = v; topAt = t; }
                    int d = v > was + 1e-5f ? 1 : v < was - 1e-5f ? -1 : dir;
                    if (d != dir) { turns++; dir = d; }
                    was = v;
                }
                Assert.AreEqual(1, turns, "one peak, ring alone: " + warn);
                Assert.LessOrEqual(topAt, 0.16f, "there in time");
                Assert.AreEqual(0f, was, 1e-3f, "and gone");
            }
            Assert.AreEqual(0f, FxBlast.CoreAt(0.6f), 1e-3f, "the light is gone after 0.6 s");
            // the core at arm's length: its disc is at most a quarter of a 16:9 picture
            foreach (float d in new[] { 0.3f, 1f, 3f, 10f, 40f })
            {
                float r = FxBlast.Capped(3f, d, 62f, FxBlast.CoreWide), high = 2f * d * Mathf.Tan(31f * Mathf.Deg2Rad);
                Assert.LessOrEqual(Mathf.PI * r * r / (high * high * 16f / 9f), 0.25f, "at " + d + " m");
            }
            Assert.AreEqual(3f, FxBlast.Capped(3f, 40f, 62f, FxBlast.CoreWide), 1e-4f, "far away: its own size");
        }

        /// <summary>The one place for the strength: at 0 the packs' tamed effects come back, for every explosion.</summary>
        [Test]
        public void ReducedFlashingBringsTheTamedOnesBack()
        {
            float had = FxBlast.Strength;
            try
            {
                int n = 0;
                foreach (var row in FxTable.Rows)
                    if (row.Value.Fx == FxBlast.Name)
                    {
                        n++;
                        int c = row.Key.IndexOf(':');
                        string mode = c < 0 ? "" : row.Key.Substring(0, c), evt = row.Key.Substring(c + 1);
                        FxBlast.Strength = 1f;
                        Assert.AreEqual(FxBlast.Name, FxTable.Row(evt, mode)!.Value.Fx, row.Key);
                        FxBlast.Strength = 0f;
                        Assert.AreEqual(FxTable.Tamed[row.Key].Fx, FxTable.Row(evt, mode)!.Value.Fx, row.Key);
                    }
                Assert.AreEqual(7, n);
                Assert.IsTrue(FxTable.IsBig(FxBlast.Name), "counted as an explosion: two within two seconds");
            }
            finally
            {
                FxBlast.Strength = had;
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
