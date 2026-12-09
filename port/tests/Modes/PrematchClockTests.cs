// scripts/prematch.gd (the ready-up state machine) -> port/core/Modes/PrematchClock.cs, against golden/prematch_clock
// (tools/port_export/prematch_clock.gd runs the REAL functions with a fake Net / game / store), plus the checks of the
// flow labs in scripts/prematch_lab.gd (prematch_ready, _most_ready, _force, _off, _practice_host, _practice_vote,
// _repeat, _hold, _restart, _cap, _pv_settle, _afk) as hand tests.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    /// <summary>What the exporter's shims do: Net.players (bot flags), host_id, the log, game._state, the store's
    /// scripted answer, and the stand-ins for _go_now / _suggest / the practice-running requests.</summary>
    public sealed class FakePrematchHost : IPrematchHost
    {
        public readonly GdDict<int, bool> Players = new GdDict<int, bool>();
        public int Host;
        public string StateNow = "intro";
        public string SigNow = "";
        public string Answer = "";
        public readonly List<string> Logs = new List<string>();
        public readonly List<string> Events = new List<string>();
        public readonly List<object> Calls = new List<object>();
        public readonly List<object> Asked = new List<object>();
        public PrematchClock? Clock;

        public List<int> Roster() => Players.Keys();
        public bool IsBot(int pid) => Players.Get(pid, false);
        public int HostId => Host;
        public string PlayerName(int pid) => GdFormat.F("P%d", pid);
        public void LogLine(string line) => Logs.Add(line);
        public string State => StateNow;
        public string ModeId => "bombs";
        public string Sig() => SigNow;
        public void MapsBegin(string modeId, int n) { }
        public void SettingsTick(double dt, int n) { }
        public bool Votable(string rowId) => false;
        public string StoreAsk(int pid, string what, bool editor, int n)
        {
            Asked.Add(new object[] { pid, what, editor, n });
            return Answer;
        }
        public void MapAsk(int pid, string what, bool host) { }
        public bool AskAnyTime(int pid, string what, bool host) => true;
        public void Suggest(int pid, string kv) => Calls.Add(new object[] { "suggest", pid, kv });
        public void EpVote(int pid) => Calls.Add(new object[] { "ep_vote", pid });
        public void StartNow(string why) => Calls.Add(new object[] { "start_now", why });
        public void BackToScreen(string why) => Calls.Add(new object[] { "back_to_screen", why });
        public void Go(bool practice)
        {
            StateNow = "play";
            Calls.Add(new object[] { "go_now", practice });
            Events.Add("go");
        }
        public void LabEvent(string what) => Events.Add(what);

        public object Drain()
        {
            var x = new { ev = Events.ToList(), calls = Calls.ToList(), logs = Logs.ToList(), asked = Asked.ToList() };
            Events.Clear();
            Calls.Clear();
            Logs.Clear();
            Asked.Clear();
            return x;
        }
    }

    public class PrematchClockTests
    {
        static object State(PrematchClock m, FakePrematchHost h) => new
        {
            t = m.T,
            open_t = m.OpenT,
            most = m.MostOn,
            most_t = m.MostT,
            auto = m.Auto,
            away = m.Away.Keys(),
            ready = m.Ready.Keys(),
            go_t = m.GoT,
            go_why = m.GoWhy,
            how = m.How,
            pv_t = m.PvT,
            pv_by = m.PvBy,
            pv_yes = m.PvYes.Keys(),
            pv_no = m.PvNo.Keys(),
            pv_used = m.PvUsed,
            pv_last = m.PvLast,
            prac_in_t = m.PracInT,
            prac_why = m.PracWhy,
            acting = m.ActingHost,
            host_idle = m.HostIdle,
            take = m.Take.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            state = h.StateNow,
            clock_left = m.ClockLeft(),
            all_ready = m.AllReady(),
            ready_people = m.ReadyPeople(),
            played = m.Played.Get("bombs", ""),
        };

        static object Step(PrematchClock m, FakePrematchHost h) => new { x = h.Drain(), s = State(m, h) };

        [Test]
        public void Scenarios() => Golden.Run("prematch_clock", "scenarios", item =>
        {
            var h = new FakePrematchHost { Host = item.In.Int("host"), SigNow = item.In.Str("sig0") };
            foreach (var r in item.In.List("roster"))
                h.Players[r[0].GetInt32()] = r[1].GetBoolean();
            var played = new GdDict<string, string>();
            string p0 = item.In.Str("played0");
            if (p0 != "")
                played["bombs"] = p0;
            var m = new PrematchClock(h, played) { Allowed = item.In.Bool("allowed") };
            m.Open();
            var steps = new List<object> { Step(m, h) };
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "visit":
                        h.SigNow = op.Str(1);
                        if (!op[2].GetBoolean())
                            played.Clear();
                        h.StateNow = "intro";
                        m.Open();
                        break;
                    case "tick":
                        m.Tick(op.Double(1));
                        break;
                    case "ask":
                        h.Answer = op.Str(3);
                        m.Ask(op.Int(1), op.Str(2));
                        break;
                    case "join":
                        h.Players[op.Int(1)] = op[2].GetBoolean();
                        break;
                    case "leave":
                        h.Players.Remove(op.Int(1));
                        break;
                    case "set_t":
                        m.T = op.Double(1);
                        break;
                    case "set_open":
                        m.OpenT = op.Double(1);
                        break;
                    default:
                        Assert.Fail("unknown op " + op.Str(0));
                        break;
                }
                steps.Add(Step(m, h));
            }
            return new { steps };
        });

        // ------------------------------------------------------------------ prematch_lab.gd

        static (PrematchClock M, FakePrematchHost H) Screen(int standIns, bool bot = false, string sig = "[]", GdDict<string, string>? played = null)
        {
            var h = new FakePrematchHost { Host = 1, SigNow = sig };
            h.Players[1] = false;
            for (int k = 0; k < standIns; k++)
                h.Players[901 + k] = false;
            if (bot)
                h.Players[950] = true;
            var m = new PrematchClock(h, played ?? new GdDict<string, string>());
            m.Open();
            return (m, h);
        }

        /// <summary>Ticks at 60 Hz until the match (or practice) starts; returns the seconds it took.</summary>
        static double RunToGo(PrematchClock m, FakePrematchHost h, double max = 300.0)
        {
            double t = 0.0;
            while (h.StateNow == "intro" && t < max)
            {
                m.Tick(1.0 / 60.0);
                t += 1.0 / 60.0;
            }
            return t;
        }

        static void Run(PrematchClock m, double secs)
        {
            for (double t = 0.0; t < secs; t += 1.0 / 60.0)
                m.Tick(1.0 / 60.0);
        }

        [Test]
        public void Timer_SoftClockRunsOut_MatchIn5_Time()
        {
            var (m, h) = Screen(0);
            Assert.That(m.T, Is.EqualTo(PrematchClock.Clock));
            m.Ask(1, "unready");
            double went = RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("time"));
            Assert.That(went, Is.GreaterThan(PrematchClock.Clock).And.LessThan(PrematchClock.Clock + PrematchClock.Countdown + 1.5));
            Assert.That(h.Events, Does.Contain("countdown"));
        }

        [Test]
        public void Ready_MostThenAll_UnreadyCancels_ThenReady()
        {
            var (m, h) = Screen(3, bot: true);
            Run(m, 1.0);
            foreach (int pid in new[] { 1, 901, 902 })
                m.Ask(pid, "ready");
            Run(m, 0.5);
            Assert.That(m.MostOn, Is.True);
            double tMost = GdMath.Snapped(m.ClockLeft(), 0.1);
            Assert.That(tMost, Is.LessThanOrEqualTo(PrematchClock.Most).And.GreaterThan(PrematchClock.Most - 1.0));
            Assert.That(m.GoT, Is.LessThan(0.0));
            Assert.That(m.Ready.Has(950), Is.True);
            m.Ask(903, "ready");
            Run(m, 0.5);
            Assert.That(m.GoT > 0.0 && m.GoWhy == "ready", Is.True);
            m.Ask(903, "ready");
            Assert.That(m.GoT, Is.LessThan(0.0));
            m.Ask(903, "ready");
            double after = RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("ready"));
            Assert.That(after, Is.InRange(4.5, 5.6));
        }

        [Test]
        public void MostReady_TwentySecondClock_HostKeep_StopsAtAThird()
        {
            var (m, h) = Screen(3);
            Run(m, 1.0);
            m.Ask(901, "ready");
            m.Ask(902, "ready");
            Run(m, 0.5);
            Assert.That(!m.MostOn && m.ClockLeft() > 50.0, Is.True);
            m.Ask(903, "ready");
            Run(m, 0.5);
            Assert.That(m.MostOn && m.ClockLeft() <= PrematchClock.Most, Is.True);
            m.Ask(903, "ready");   // back to 2 of 4: it keeps running
            Run(m, 0.5);
            Assert.That(m.MostOn && m.ClockLeft() < PrematchClock.Most, Is.True);
            while (m.ClockLeft() >= 10.0)
                m.Tick(1.0 / 60.0);
            h.Answer = "ok";
            m.Ask(1, "set:bots:off");
            Assert.That(GdMath.Snapped(m.ClockLeft(), 1.0), Is.EqualTo(PrematchClock.HostKeep));
            Assert.That(m.ReadyPeople(), Is.EqualTo(2));
            m.Ask(902, "ready");   // 1 of 4: it stops
            Run(m, 0.3);
            Assert.That(m.MostOn, Is.False);
            m.Ask(902, "ready");
            m.Ask(903, "ready");
            Run(m, 0.3);
            Assert.That(m.MostOn && m.ClockLeft() <= PrematchClock.Most, Is.True);
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("time"));
            Assert.That(h.Events, Does.Contain("most").And.Contain("most_off"));
        }

        [Test]
        public void Force_GuestStartNothing_HostStartUncancellable_NobodyAway()
        {
            var (m, h) = Screen(3);
            Run(m, 1.0);
            m.Ask(901, "start");
            Assert.That(m.GoT, Is.LessThan(0.0));
            m.Ask(901, "ready");
            m.Ask(1, "start");
            Assert.That(m.GoWhy, Is.EqualTo("host"));
            m.Ask(901, "ready");
            Assert.That(m.GoT, Is.GreaterThan(0.0));
            double after = RunToGo(m, h);
            Assert.That(after, Is.InRange(4.5, 5.6));
            Assert.That(m.How, Is.EqualTo("host"));
            Assert.That(m.Away.IsEmpty, Is.True);
        }

        [Test]
        public void Off_PracticeAsksIgnored()
        {
            var (m, h) = Screen(3);
            m.Allowed = false;
            Run(m, 1.0);
            foreach (int pid in new[] { 901, 902, 903, 1 })
                m.Ask(pid, "practice");
            Assert.That(m.PvT, Is.LessThan(0.0));
            Assert.That(m.PracInT, Is.LessThan(0.0));
            m.Ask(1, "start");
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("host"));
        }

        [Test]
        public void PracticeHost_GuestVote_HostPassesIt_ReadyCleared()
        {
            var (m, h) = Screen(3);
            Run(m, 1.0);
            m.Ask(902, "ready");
            m.Ask(901, "practice");
            Assert.That(m.PvT > 0.0 && m.PvYes.Has(901), Is.True);
            m.Ask(1, "practice");
            Assert.That(m.PracInT, Is.EqualTo(PrematchClock.PracIn));
            Assert.That(m.ReadyPeople(), Is.EqualTo(0));
            double after = RunToGo(m, h);
            Assert.That(after, Is.InRange(2.5, 3.6));
            Assert.That(h.Calls.Last(), Is.EqualTo(new object[] { "go_now", true }));
        }

        [Test]
        public void PracticeVote_FailsEarly_OnePerVisit_TwoYesPassOnTime()
        {
            var (m, h) = Screen(3);
            Run(m, 0.5);
            m.Ask(901, "practice");
            m.Ask(902, "practice_no");
            m.Ask(903, "practice_no");   // 1 yes + 1 left can't beat 2 no
            Assert.That(m.PvT < 0.0 && m.PvLast == "failed", Is.True);
            m.Ask(902, "practice");
            Assert.That(m.PvT, Is.LessThan(0.0));   // one per visit
            // a new visit: 2 yes, nobody else votes: passes when the 15 s run out
            m.Open();
            m.Ask(901, "practice");
            m.Ask(902, "practice_yes");
            Assert.That(m.PvT, Is.GreaterThan(0.0));
            Run(m, PrematchClock.PVote + 0.1);
            Assert.That(m.PvLast, Is.EqualTo("passed"));
            Assert.That(m.PracInT >= 0.0 || h.StateNow == "play", Is.True);
        }

        [Test]
        public void Repeat_StartsByItself_AllReadyShortens_SettingChangeEndsIt()
        {
            var played = new GdDict<string, string>();
            played["bombs"] = "[]";
            var (m, h) = Screen(1, played: played);
            Assert.That(m.Auto && m.GoWhy == "auto" && m.GoT > PrematchClock.Repeat - 1.0, Is.True);
            double after = RunToGo(m, h);
            Assert.That(after, Is.InRange(9.0, 11.5));
            Assert.That(m.Away.IsEmpty, Is.True);
            Assert.That(m.How, Is.EqualTo("auto"));
            h.StateNow = "intro";
            m.Open();
            Run(m, 0.3);
            m.Ask(1, "ready");
            Assert.That(m.GoWhy, Is.EqualTo("auto"));
            m.Ask(901, "ready");
            Assert.That(m.GoWhy == "ready" && m.GoT <= PrematchClock.Countdown, Is.True);
            Assert.That(RunToGo(m, h), Is.LessThanOrEqualTo(5.6));
            h.StateNow = "intro";
            m.Open();
            Run(m, 0.3);
            Assert.That(m.Auto, Is.True);
            h.Answer = "game";
            m.Ask(1, "set:bots:off");
            Assert.That(!m.Auto && m.GoT < 0.0, Is.True);
        }

        [Test]
        public void Hold_StopsTheRepeat_ThenReadyFlow()
        {
            var played = new GdDict<string, string>();
            played["bombs"] = "[]";
            var (m, h) = Screen(1, played: played);
            Assert.That(m.Auto && m.GoWhy == "auto", Is.True);
            m.Ask(901, "hold");
            Assert.That(m.GoT < 0.0 && !m.Auto && m.T >= PrematchClock.Clock - 0.5, Is.True);
            Run(m, 2.0);
            Assert.That(h.StateNow == "intro" && m.GoT < 0.0, Is.True);
            m.Ask(1, "ready");
            m.Ask(901, "ready");
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("ready"));
            Assert.That(m.Away.IsEmpty, Is.True);
            Assert.That(h.Events, Does.Contain("hold"));
        }

        [Test]
        public void Away_ClockRunsOut_NotReadyAreAway()
        {
            var (m, h) = Screen(3);
            Run(m, 0.5);
            m.Ask(1, "ready");
            m.Ask(901, "ready");
            m.T = 0.2;
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("time"));
            Assert.That(m.Away.Keys(), Is.EqualTo(new List<int> { 902, 903 }));
        }

        [Test]
        public void Restart_HostChangesBots_NobodyUnreadied_CountdownAgainAt10()
        {
            var (m, h) = Screen(1);
            Run(m, 0.5);
            m.Ask(1, "ready");
            m.Ask(901, "ready");
            Run(m, 1.0);
            Assert.That(m.GoWhy, Is.EqualTo("ready"));
            h.Answer = "game";
            m.Ask(1, "set:bots:off");
            Assert.That(m.ReadyPeople(), Is.EqualTo(2));
            Assert.That(m.GoWhy == "ready" && m.GoT > PrematchClock.Restart - 0.5, Is.True);
            double after = RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("ready"));
            Assert.That(after, Is.InRange(9.0, 11.5));
            Assert.That(h.Events, Does.Contain("cd_restart"));
        }

        [Test]
        public void Cap_ClockRunsDuringCountdown_HardCapCannotBeDodged()
        {
            var (m, h) = Screen(1);
            Run(m, 0.5);
            m.Ask(1, "ready");
            m.Ask(901, "ready");
            double t0 = m.T;
            Run(m, 1.0);
            Assert.That(m.GoWhy == "ready" && m.T < t0 - 0.8, Is.True);
            m.T = 0.3;
            Run(m, 0.5);
            Assert.That(m.T <= 0.0 && m.GoWhy == "ready", Is.True);
            m.Ask(901, "ready");
            Run(m, 0.2);
            Assert.That(m.GoWhy == "time" && m.GoT > 0.0, Is.True);
            m.Ask(901, "ready");
            m.Ask(901, "ready");
            Assert.That(m.GoWhy == "time" && m.GoT > 0.0, Is.True);
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("time"));
            // next visit: the hard cap
            m.Played.Remove("bombs");
            h.StateNow = "intro";
            m.Open();
            Run(m, 0.3);
            m.OpenT = PrematchClock.HardCap - 0.3;
            m.T = 50.0;
            Run(m, 0.6);
            Assert.That(m.GoWhy == "time" && m.GoT > 0.0 && m.T > 40.0, Is.True);
            double was = m.GoT;
            h.Answer = "game";
            m.Ask(1, "set:bots:off");
            Assert.That(m.GoWhy == "time" && m.GoT <= was + 0.01, Is.True);
            m.Ask(901, "practice");
            Assert.That(m.PvT, Is.LessThan(0.0));
            RunToGo(m, h);
            Assert.That(m.How, Is.EqualTo("time"));
        }

        [Test]
        public void PvSettle_VoteOpenWhenTheClockRunsOut_SettledOnVotesCast()
        {
            var (m, h) = Screen(3);
            Run(m, 0.5);
            m.Ask(901, "practice");
            m.Ask(902, "practice_yes");
            Assert.That(m.PvT > 0.0 && m.PracInT < 0.0, Is.True);
            m.T = 0.2;
            Run(m, 0.5);
            Assert.That(m.PvLast, Is.EqualTo("passed"));
            Assert.That(m.PracInT > 0.0 || h.StateNow == "play", Is.True);
            Assert.That(m.GoT, Is.LessThan(0.0));
        }

        [Test]
        public void Afk_GuestOfferedTakeOver_ActingHostGetsNoTopUp_HostTakesBack()
        {
            var (m, h) = Screen(1);
            h.Answer = "";
            m.Ask(901, "set:bots:off");   // refused: a suggestion, no offer yet (the host is here)
            Assert.That(h.Calls.Last(), Is.EqualTo(new object[] { "suggest", 901, "bots:off" }));
            Assert.That(m.Take.IsEmpty, Is.True);
            Run(m, PrematchClock.Afk + 0.1);
            m.Ask(901, "set:bots:off");
            Assert.That(m.Take.Has(901), Is.True);
            m.Ask(901, "take_over");
            Assert.That(m.ActingHost, Is.EqualTo(901));
            Assert.That(m.Editor(901), Is.True);
            double t = m.T;
            h.Answer = "ok";
            m.Ask(901, "set:bots:off");
            Assert.That(m.T, Is.EqualTo(t));   // no 30 s top-up for the acting host
            m.Ask(901, "reset");
            Assert.That(h.Asked.Last(), Is.EqualTo(new object[] { 901, "reset", false, 2 }));   // no RESET
            m.Ask(1, "ready");
            Assert.That(m.ActingHost, Is.EqualTo(0));
            // a READY host counts as here: no offer however long they're idle
            Run(m, PrematchClock.Afk + 5.0);
            Assert.That(m.HostIdle, Is.LessThan(PrematchClock.Afk));
        }

        [Test]
        public void Suggest_CooldownOnePerPlayerAtMostThree()
        {
            var (m, _) = Screen(4);
            m.Suggest(901, "bots", "off");
            m.Suggest(901, "bots", "on");   // cooling
            Assert.That(m.Suggestions.Count, Is.EqualTo(1));
            m.Suggest(902, "bots", "on");
            m.Suggest(903, "rounds", 5L);
            m.Suggest(904, "rounds", 3L);
            Assert.That(m.Suggestions.Select(s => s.Pid), Is.EqualTo(new[] { 902, 903, 904 }));
            Run(m, 10.1);
            Assert.That(m.Suggestions, Is.Empty);
            Assert.That(m.SuggestCooling(901), Is.False);
        }
    }
}
