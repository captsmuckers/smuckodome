// games/artillery/labs.gd:1-233, 431-462, 695-709 -> the bot-only labs run headless in dotnet (card P4-ART-07):
// art_ffa_2/4/6, art_empty, art_sudden, art_practice drive the Core Match + Bot with no engine. ArtLab is the
// labs.gd port (configure, start's bot ids, on_started, tick, on_event, _prac_started, _sudden_report, _report);
// LabRound stands in for round_mode.gd (phase play/post, end_round, practice -> practice_reset + next round).
// Plus BotMatches: whole all-bot matches bit-exact against golden/artillery_match/bot_matches.json.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    /// <summary>labs.gd as far as the bot-only labs use it. m = the LAB metrics, fails = the FAIL reasons.</summary>
    public sealed class ArtLab : IMatchLab
    {
        public readonly string Name;
        public Match Mode = null!;
        public LabRound Round = null!;
        public readonly GdDict<string, object?> M = new GdDict<string, object?>();
        public readonly List<string> Fails = new List<string>();
        public double T;
        public bool Done;
        readonly List<double> _seaLog = new List<double>();

        public ArtLab(string name) { Name = name; }

        /// <summary>labs.gd:62-94 configure (the bot-only labs).</summary>
        public void Configure(GdDict<string, object?> c)
        {
            switch (Name)
            {
                case "art_ffa_2": c["squads"] = 2L; break;
                case "art_ffa_4": c["squads"] = 4L; break;
                case "art_ffa_6": c["squads"] = 6L; break;
                case "art_sudden":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["map"] = "test", ["seed"] = 0L, ["units"] = 1L, ["hp"] = 1000L,
                        ["sd_rotations"] = 1L, ["think"] = 0.2, ["weapon"] = "skip", ["hazards"] = "off" });
                    break;
                case "art_practice":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["map"] = "test", ["seed"] = 0L, ["units"] = 1L, ["hp"] = 1000L,
                        ["sd_rotations"] = 1L, ["think"] = 0.2, ["weapon"] = "skip", ["hazards"] = "off" });
                    break;
                case "art_empty":
                    c.Merge(new GdDict<string, object?> { ["squads"] = 2L, ["order"] = new List<object?>() });
                    break;
            }
        }

        /// <summary>labs.gd:96-106 start: the bot bodies 900, 901, ... (the host is 1).</summary>
        public List<int> StartIds()
        {
            var ids = new List<int> { 1 };
            long n = GdVar.Int(Mode.LabCfg.Get("squads", 2L));
            for (int k = 0; k < n - 1; k++)
                ids.Add(900 + k);
            return ids;
        }

        public void OnStarted()
        {
            if (Name == "art_practice")
            {
                PracStarted();
                return;
            }
            M["squads"] = Mode.Squads.Count;
            M["units"] = Mode.Units.Count;
            M["map"] = Mode.Terrain.MapId;
            M["seed"] = Mode.LevelSeed;
        }

        public bool Drives(Unit u) => false;
        public ArtCtl Drive(Unit u, double dt) => new ArtCtl();

        /// <summary>labs.gd:118-149 tick (the bot-only labs' time caps).</summary>
        public void Tick(double dt)
        {
            T += dt;
            switch (Name)
            {
                case "art_practice":
                    if (T > 1800.0)
                    {
                        Fail("practice didn't start over");
                        Report();
                    }
                    break;
                case "art_ffa_2":
                case "art_ffa_4":
                case "art_ffa_6":
                    if (T > 2400.0)
                    {
                        Fail(GdFormat.F("no winner after %.0f s of play (turn %d, rotation %d)", T, Mode.TurnN, Mode.RotationN));
                        Report();
                    }
                    break;
                case "art_sudden":
                    if (T > 900.0)
                    {
                        Fail(GdFormat.F("the sea never finished it (rotation %d, sea %.1f)", Mode.RotationN, Mode.Sea));
                        Report();
                    }
                    break;
            }
        }

        /// <summary>labs.gd:153-231 on_event (the keys the bot-only labs read).</summary>
        public void OnEvent(string what, GdDict<string, object?> d)
        {
            switch (what)
            {
                case "turn":
                    _seaLog.Add(GdMath.Snapped(Mode.Sea, 0.01));
                    break;
                case "boom":
                    if ((string)d["w"]! == "mine" || (string)d["w"]! == "drum")
                        M["hazard_booms"] = GdVar.Int(M.Get("hazard_booms", 0L)) + 1;
                    break;
                case "sudden":
                    M["sudden_at_rotation"] = (long)(int)d["rot"]!;
                    M["sea_rate"] = GdMath.Snapped((double)d["rate"]!, 0.01);
                    M["map_top"] = GdMath.Snapped((double)d["top"]!, 0.1);
                    break;
                case "drown":
                    M["drowned"] = GdVar.Int(M.Get("drowned", 0L)) + 1;
                    break;
                case "practice_reset":
                    M["resets"] = GdVar.Int(M.Get("resets", 0L)) + 1;
                    M["reset_clean"] = !Mode.Started && Mode.Squads.Count == 0 && Mode.Units.Count == 0 && Mode.Shots.Count == 0
                        && Mode.Props.Count == 0 && Mode.Terrain.Seq == 0 && Mode.Terrain.FullHash() == GdVar.Int(M.Get("_hash0", -1L))
                        && Mode.TurnN == 0 && Mode.RotationN == 0 && !Mode.Sudden && GdMath.IsEqualApprox(Mode.Sea, Terrain.Sea0);
                    break;
                case "over":
                {
                    int winners = ((List<int>)d["squads"]!).Count;
                    M["winners"] = winners;
                    M["turns"] = Mode.TurnN;
                    M["rotations"] = Mode.RotationN;
                    M["sudden"] = Mode.Sudden;
                    M["game_s"] = GdMath.Snapped(T, 0.1);
                    switch (Name)
                    {
                        case "art_empty":
                            M["phase"] = Round.Phase;
                            if (winners != 0 || Mode.Squads.Count != 0 || Round.Phase != "post")
                                Fail("an empty match didn't end at once");
                            Report();
                            break;
                        case "art_practice":
                            M["overs"] = GdVar.Int(M.Get("overs", 0L)) + 1;
                            break;
                        case "art_ffa_2":
                        case "art_ffa_4":
                        case "art_ffa_6":
                            if (winners < 1 || winners > 2)
                                Fail(GdFormat.F("%d winners", winners));
                            Report();
                            break;
                        case "art_sudden":
                            SuddenReport();
                            break;
                    }
                    break;
                }
            }
        }

        /// <summary>labs.gd:431-442 _prac_started.</summary>
        void PracStarted()
        {
            M["starts"] = GdVar.Int(M.Get("starts", 0L)) + 1;
            if (GdVar.Int(M["starts"]) == 1)
            {
                M["_hash0"] = Mode.Terrain.FullHash();
                M["squads"] = Mode.Squads.Count;
                return;
            }
            M["squads_again"] = Mode.Squads.Count;
            if (GdVar.Int(M.Get("overs", 0L)) < 1 || GdVar.Int(M.Get("resets", 0L)) < 1 || !GdVar.Truthy(M.Get("reset_clean", false))
                || GdVar.Int(M["squads_again"]) != GdVar.Int(M["squads"]))
                Fail("practice restart");
            Report();
        }

        /// <summary>labs.gd:446-459 _sudden_report.</summary>
        void SuddenReport()
        {
            long sdr = GdVar.Int(Mode.LabCfg["sd_rotations"]);
            if (!M.Has("sudden_at_rotation"))
                Fail("sudden death never started");
            for (int i = 1; i < _seaLog.Count; i++)
            {
                if (_seaLog[i] < _seaLog[i - 1])
                    Fail("the sea went down");
            }
            if (GdVar.Int(M.Get("drowned", 0L)) < 1)
                Fail("nobody drowned");
            if (Mode.RotationN > sdr + 5)
                Fail(GdFormat.F("took %d rotations (sudden death at %d)", Mode.RotationN, sdr));
            Report();
        }

        void Fail(string why) => Fails.Add(why);

        /// <summary>labs.gd:700-709 _report (once).</summary>
        void Report()
        {
            if (Done)
                return;
            Done = true;
            if (Fails.Count > 0)
                M["FAIL"] = string.Join("; ", Fails.Take(6));
        }
    }

    /// <summary>round_mode.gd's part in these labs: play -> end_round -> post; practicing: after the post wait,
    /// practice_reset and the next round (round_mode.gd:470-475, 569-573).</summary>
    public sealed class LabRound
    {
        public string Phase = "play";
        public double PostT;
        public bool Practicing;
        public List<int>? Winners;
    }

    public class MatchLabTests
    {
        sealed class RoundHost : IMatchHost
        {
            readonly FakeMatchHost _h;
            readonly LabRound _r;
            public RoundHost(FakeMatchHost h, LabRound r) { _h = h; _r = r; }
            public List<int> Everyone() => _h.Everyone();
            public string PNameOf(int pid) => _h.PNameOf(pid);
            public bool IsBotId(int pid) => _h.IsBotId(pid);
            public bool IsAway(int pid) => false;
            public void ClearAway(int pid) { }
            public bool HasBody(int pid) => true;
            public string? BodyLook(int pid) => "body";
            public GdDict<string, object?>? PlayerInfo(int pid) => null;
            public string LabName => _h.Lab;
            public object? Setting(string id) => null;
            public void Announce(string text, bool big) { }
            public void LogLine(string s) { }
            public void EndRound(List<int> ids)
            {
                _r.Winners = new List<int>(ids);
                _r.Phase = "post";
                _r.PostT = 3.0;
            }
            public void OnEmit(object?[] ev) { }
            public void OnRoster() { }
            public void OnPracticeReset() { }
            public void SendState() { }
            public long TicksUsec() => _h.TicksUsec();
            public double BotSkill(int pid) => _h.BotSkill(pid);
            public SmuckoDome.Core.Rng.GodotGlobalRandom Random => _h.Random;
        }

        /// <summary>Runs one lab to its report (or a tick cap past its own time cap). Returns the lab.</summary>
        static ArtLab RunLab(string name, long seed, bool practicing = false)
        {
            var fake = new FakeMatchHost { Lab = name };
            fake.Rand.Seed(seed);
            var round = new LabRound { Practicing = practicing };
            var host = new RoundHost(fake, round);
            var m = new Match(host);
            var lab = new ArtLab(name) { Mode = m, Round = round };
            m.Lab = lab;
            lab.Configure(m.LabCfg);
            fake.Every = lab.StartIds();
            m.LevelSeed = m.LabCfg.Has("seed") ? GdVar.Int(m.LabCfg["seed"]) : seed;
            m.Terrain = new Terrain();
            m.Terrain.Generate(GdVar.Str(m.Opt("map")), m.LevelSeed, (int)GdVar.Int(m.LabCfg["squads"]));
            m.Sea = Terrain.Sea0;
            const double dt = 1.0 / 60.0;
            for (int i = 0; i < 3000 * 60 && !lab.Done; i++)
            {
                if (round.Phase == "play")
                {
                    m.RoundTick(dt);
                }
                else if (round.Phase == "post")
                {
                    round.PostT -= dt;
                    if (round.PostT <= 0.0)
                    {
                        if (round.Practicing)
                        {
                            m.PracticeReset(2);
                            round.Phase = "play";
                        }
                        else
                        {
                            round.Phase = "done";
                        }
                    }
                }
                else
                {
                    break;
                }
            }
            return lab;
        }

        static string Show(ArtLab lab) => string.Join(", ", lab.M.Select(kv => kv.Key + "=" + GdVar.Str(kv.Value)));

        [Test]
        [Category("Slow")]
        public void Ffa([Values("art_ffa_2", "art_ffa_4", "art_ffa_6")] string name, [Values(11L, 4242L)] long seed)
        {
            var lab = RunLab(name, seed);
            Assert.That(lab.Done, Is.True, "no report: " + Show(lab));
            Assert.That(lab.Fails, Is.Empty, Show(lab));
            Assert.That(GdVar.Int(lab.M["winners"]), Is.InRange(1, 2), Show(lab));
        }

        [Test]
        public void Empty()
        {
            var lab = RunLab("art_empty", 5);
            Assert.That(lab.Done, Is.True);
            Assert.That(lab.Fails, Is.Empty, Show(lab));
            Assert.That(lab.M["phase"], Is.EqualTo("post"));
            Assert.That(lab.Mode.TPhase, Is.EqualTo("over"));
        }

        [Test]
        public void Sudden()
        {
            var lab = RunLab("art_sudden", 7);
            Assert.That(lab.Done, Is.True, "no report: " + Show(lab));
            Assert.That(lab.Fails, Is.Empty, Show(lab));
            Assert.That(GdVar.Int(lab.M["drowned"]), Is.GreaterThanOrEqualTo(1));
            Assert.That(GdVar.Int(lab.M["sudden_at_rotation"]), Is.EqualTo(1));
        }

        [Test]
        public void Practice()
        {
            var lab = RunLab("art_practice", 9, practicing: true);
            Assert.That(lab.Done, Is.True, "no report: " + Show(lab));
            Assert.That(lab.Fails, Is.Empty, Show(lab));
            Assert.That(GdVar.Int(lab.M["starts"]), Is.EqualTo(2));
            Assert.That(GdVar.Truthy(lab.M["reset_clean"]), Is.True);
        }

        /// <summary>Whole all-bot matches (the art_ffa set-up through the exporter's fakes) bit-exact: every event,
        /// lab event, the winner, a state digest every 120 ticks, and the bot clock's reads.</summary>
        [Test]
        public void BotMatches() => Golden.Run("artillery_match", "bot_matches", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(item.In.Long("seed"));
            var pids = item.In.IntList("pids");
            var m = MatchFakes.Make(item.In.Get("cfg"), pids, pids, "art_x", true, host);
            var digests = new List<object>();
            int ticks = 0;
            int max = item.In.Int("ticks");
            for (int t = 0; t < max; t++)
            {
                m.RoundTick(1.0 / 60.0);
                ticks += 1;
                if (t % 120 == 0)
                    digests.Add(MatchFakes.State(m));
                if (m.TPhase == "over")
                    break;
            }
            return new
            {
                ticks, events = host.Events, lab = ((FakeMatchLab)m.Lab!).Log, end = host.Ends, final = MatchFakes.State(m, true),
                digests, clock = host.Clock,
            };
        });
    }
}
