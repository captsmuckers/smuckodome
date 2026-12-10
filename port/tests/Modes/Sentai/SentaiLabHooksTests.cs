// The lab hooks on SentaiState (BotOverride, OutOfSync, LabCount, LabNote, LabCombinedForced, LabsOn): game.gd's
// `if labs != null:` calls into games/sentai/labs.gd from inside the rules. Null hooks = the goldens, bit-exact.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Sentai
{
    public class SentaiLabHooksTests
    {
        /// <summary>Replays golden/sentai_squad/matches item i (as SentaiRulesBTests.Matches): hook sets the hooks after
        /// setup; check = compare every step to the golden; after(si) runs after each tick.</summary>
        static SentaiState Replay(GoldenItem item, Action<SentaiState>? hook, bool check, Action<SentaiState, int>? after = null)
        {
            var s = SentaiFixture.Setup(item.In);
            hook?.Invoke(s);
            SentaiRules.SetupRound(s, 1);
            s.Phase = "play";
            foreach (var o in item.In.List("pre"))
                SentaiFixture.Set(s, o);
            var steps = item.Out.List("steps");
            if (check)
                SentaiFixture.Check(item, 0, steps[0], s);
            for (int si = 1; si < steps.Count; si++)
            {
                var st = steps[si];
                var op = st.Get("op");
                SentaiFixture.World(s, op[2]);
                foreach (var e in op[3].EnumerateArray())
                    SentaiFixture.Input(s, e);
                SentaiRules.RoundTick(s, op[1].GetDouble());
                if ((si - 1) % 10 != 0)
                    s.Calls.RemoveAll(c => c.Kind == SentaiCallKind.St);
                if (check)
                    SentaiFixture.Check(item, si, st, s);
                after?.Invoke(s, si);
                if (!check && s.Phase != "play")
                    break;   // (a hooked replay that diverged: the golden's later ticks are not this match's)
            }
            return s;
        }

        static readonly HashSet<string> CountKeys = new HashSet<string>
        {
            "sweeps", "dodged", "flat_kaiju1", "flat_kaiju2", "flat_kaiju3", "flat_fire", "flat_robot", "techs", "rolls",
            "blasts", "blasts_hit", "heavies", "heavies_hit", "dives", "dives_hit", "juggles", "launches", "team_attacks",
            "specials", "collateral", "busts", "doubles", "arm_hits", "bursts", "parries", "blocks", "robot_broke",
        };
        static readonly HashSet<string> NoteKeys = new HashSet<string> { "fell_at", "grew_at", "super_at", "combined_at", "finisher_at" };

        sealed class Log
        {
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
            public readonly Dictionary<string, double> Notes = new Dictionary<string, double>();   // first only (labs.gd note)
            public readonly List<bool> Forced = new List<bool>();

            public void Attach(SentaiState s)
            {
                s.LabCount = k => Counts[k] = Counts.TryGetValue(k, out int n) ? n + 1 : 1;
                s.LabNote = (k, at) =>
                {
                    if (!Notes.ContainsKey(k))
                        Notes[k] = at;
                };
                s.LabCombinedForced = f => Forced.Add(f);
            }
        }

        /// <summary>The key point: with every hook null the rules are what the goldens say, bit-exact; and the observing
        /// hooks (count / note / combined_forced, LabsOn without the sentai_net lab) change nothing either.</summary>
        [Test]
        public void NullAndObservingHooksStayGolden()
        {
            foreach (var item in Golden.Items("sentai_squad", "matches"))
            {
                var plain = Replay(item, null, true);
                Assert.IsNull(plain.BotOverride);
                Assert.IsNull(plain.OutOfSync);
                Assert.IsNull(plain.LabCount);
                Assert.IsNull(plain.LabNote);
                Assert.IsNull(plain.LabCombinedForced);
                var log = new Log();
                Replay(item, s =>
                {
                    log.Attach(s);
                    s.LabsOn = true;
                }, true);
            }
        }

        /// <summary>Counts and notes fire, with labs.gd's keys, at times inside the match.</summary>
        [Test]
        public void CountsAndNotesFire()
        {
            var all = new Log();
            foreach (var item in Golden.Items("sentai_squad", "matches"))
            {
                var log = new Log();
                double end = 0.0;
                Replay(item, log.Attach, false, (s, si) => end = s.Now);
                foreach (var kv in log.Counts)
                {
                    Assert.IsTrue(CountKeys.Contains(kv.Key) || kv.Key.StartsWith("fx_"), item.Where + " count key " + kv.Key);
                    Assert.Greater(kv.Value, 0);
                    all.Counts[kv.Key] = all.Counts.TryGetValue(kv.Key, out int n) ? n + kv.Value : kv.Value;
                }
                foreach (var kv in log.Notes)
                {
                    Assert.IsTrue(NoteKeys.Contains(kv.Key), item.Where + " note key " + kv.Key);
                    Assert.That(kv.Value, Is.InRange(0.0, end), item.Where + " " + kv.Key);
                    all.Notes[kv.Key] = kv.Value;
                }
                if (log.Notes.ContainsKey("combined_at"))
                    Assert.IsNotEmpty(log.Forced, item.Where + ": combined_forced comes with combined_at");
                if (log.Notes.ContainsKey("finisher_at"))
                    Assert.IsTrue(log.Notes.ContainsKey("combined_at"), item.Where + ": a finisher needs a robot");
                all.Forced.AddRange(log.Forced);
            }
            TestContext.Progress.WriteLine("lab counts: " + string.Join(", ", all.Counts.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)));
            TestContext.Progress.WriteLine("lab notes: " + string.Join(", ", all.Notes.Keys.OrderBy(k => k)));
            // the fights the six golden matches always have
            foreach (string k in new[] { "flat_kaiju1", "fx_boom" })
                Assert.IsTrue(all.Counts.ContainsKey(k), "never counted " + k);
            Assert.IsTrue(all.Counts.Keys.Count(k => CountKeys.Contains(k)) >= 8, "too few count keys fired");
            Assert.IsTrue(all.Notes.ContainsKey("grew_at"), "never noted grew_at");
        }

        /// <summary>BotOverride replaces a filler's input in RoundTick (null = the normal bot), as labs.bot_override.</summary>
        [Test]
        public void BotOverrideReplacesInput()
        {
            var item = Golden.Items("sentai_squad", "matches")[0];
            var probe = SentaiFixture.Setup(item.In);
            Assert.IsNotEmpty(probe.Fill, "match 0 has fillers");
            int target = probe.Fill[0];
            var fixedIn = new SentaiInput { M = new System.Numerics.Vector2(0.5f, -0.5f), B = 4 };
            var asked = new HashSet<int>();
            int ticks = 0, otherNormal = 0;
            Replay(item, s => s.BotOverride = pid =>
            {
                asked.Add(pid);
                return pid == target ? fixedIn : null;
            }, false, (s, si) =>
            {
                if (si > 200 || !s.Bodies.Has(target))
                    return;
                Assert.AreSame(fixedIn, s.Inputs[target], "tick " + si);
                ticks++;
                foreach (int pid in s.Fill)
                    if (pid != target && s.Inputs.TryGetValue(pid, out var inp) && !ReferenceEquals(inp, fixedIn))
                        otherNormal++;
            });
            Assert.Greater(ticks, 0);
            Assert.Greater(otherNormal, 0, "the other fillers keep their own bot");
            Assert.IsTrue(probe.Fill.All(asked.Contains), "every filler asks the override");

            // straight through BotInput too
            var s2 = SentaiFixture.Setup(item.In);
            SentaiRules.SetupRound(s2, 1);
            s2.Phase = "play";
            var normal = SentaiRules.BotInput(s2, target, 0.0);
            s2.BotOverride = _ => null;
            Assert.AreEqual(Frame(normal), Frame(SentaiRules.BotInput(s2, target, 0.0)), "null = the normal bot");
            s2.BotOverride = _ => new SentaiInput();
            Assert.AreEqual(0, SentaiRules.BotInput(s2, target, 0.0)!.B, "{} = idle");
            s2.Phase = "post";
            Assert.IsNull(SentaiRules.BotInput(s2, target, 0.0), "not playing: no frame, as game.gd (override not asked)");
        }

        static string Frame(SentaiInput? f) => f == null ? "null" : $"{f.M} {f.R} {f.A} {f.B}";

        /// <summary>OutOfSync (the sentai_combine lab) changes how the squad's GATTAI goes: the pilots press on their own
        /// 3 s cycles, not the beat.</summary>
        [Test]
        public void OutOfSyncChangesCombine()
        {
            bool changed = false;
            int combines = 0;
            foreach (var item in Golden.Items("sentai_squad", "matches"))
            {
                var a = new Log();
                Replay(item, a.Attach, false);
                if (!a.Notes.ContainsKey("combined_at"))
                    continue;
                combines++;
                var b = new Log();
                int asked = 0;
                Replay(item, s =>
                {
                    b.Attach(s);
                    s.OutOfSync = sq =>
                    {
                        asked++;
                        return sq.OpenT < 6.0;   // labs.gd out_of_sync
                    };
                }, false);
                Assert.Greater(asked, 0, item.Where + ": the GATTAI window asks OutOfSync");
                TestContext.Progress.WriteLine($"{item.Where}: combined_at {a.Notes["combined_at"]} forced {string.Join("/", a.Forced)}"
                    + $" -> out of sync: {(b.Notes.TryGetValue("combined_at", out double t) ? t.ToString() : "never")} forced {string.Join("/", b.Forced)}");
                // out of step, the squad needs longer to land the sync (or never does)
                Assert.IsTrue(!b.Notes.TryGetValue("combined_at", out double tb) || tb > a.Notes["combined_at"],
                    item.Where + ": out of sync combined no later");
                changed = true;
            }
            Assert.Greater(combines, 0, "a golden match combines");
            Assert.IsTrue(changed, "OutOfSync changed no combine");
        }
    }
}
