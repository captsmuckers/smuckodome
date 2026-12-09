// Fakes for the round machine tests: a fake game (IRoundHost + IRoundGame) that does what the shims in
// tools/port_export/rounds.gd do on the GDScript side, and a runner that replays a golden scenario's ops and takes
// the same snapshot after each op.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    /// <summary>A player body (player.gd flags the machine sets) in the fake game.</summary>
    public sealed class FakeBody
    {
        public string PName = "";
        public bool Frozen;
        public bool Benched;
        public bool Eliminated;
        public int Respawns;
        public float X;
        public float Z;
    }

    /// <summary>The roster + bodies side (Net.players, Net.is_bot, Net.lab, game.players_by_peer, mode.teams).</summary>
    public class FakeRoster : IRosterView
    {
        public readonly GdDict<int, string> Roster = new GdDict<int, string>();
        public readonly HashSet<int> BotClients = new HashSet<int>();
        public readonly GdDict<int, FakeBody> Bodies = new GdDict<int, FakeBody>();
        public string LabName = "";

        public bool IsBotClient(int pid) => BotClients.Contains(pid);
        public bool InRoster(int pid) => Roster.Has(pid);
        public bool HasBody(int pid) => Bodies.Has(pid);
        public bool InLab => LabName != "";

        /// <summary>mode.gd:283-287 pname_of.</summary>
        public string NameOf(int pid)
        {
            if (Roster.Has(pid))
                return Roster[pid];
            return Bodies.Has(pid) && Bodies[pid].PName != "" ? Bodies[pid].PName : "someone";
        }

        /// <summary>A person ("human"), a --bot client ("botclient": in the roster and a bot), a filler bot the mode
        /// spawned ("bot": a body only, named by its body), or a "ghost" (neither).</summary>
        public FakeBody? Join(int pid, string name, string kind)
        {
            if (kind == "human" || kind == "botclient")
                Roster[pid] = name;
            if (kind == "botclient")
                BotClients.Add(pid);
            if (kind == "ghost")
                return null;
            var b = new FakeBody { PName = kind == "human" || kind == "botclient" ? "" : name };
            Bodies[pid] = b;
            return b;
        }
    }

    public sealed class FakeRoundHost : FakeRoster, IRoundHost, IRoundGame
    {
        public RoundMachine M = null!;
        public readonly GdDict<int, int> Teams = new GdDict<int, int>();
        public readonly GdDict<int, int> TeamPlan = new GdDict<int, int>();
        public readonly Dictionary<string, object?> Settings = new Dictionary<string, object?>();
        public readonly HashSet<int> Away = new HashSet<int>();
        public readonly List<(string, bool)> Said = new List<(string, bool)>();
        public readonly List<int> Setups = new List<int>();
        public readonly List<List<int>> OvertimeCalls = new List<List<int>>();
        public bool ShortRoundsFlag;
        public bool OvertimeBeginResult;
        public List<int>? TimeoutOverride;   // round_lab _lab_tw
        public List<int>? Alive;             // a game's alive_ids() (null = everyone())
        public bool FreezeItOnly;            // hide-and-seek freeze_in_countdown
        public int Recomputes;
        public int RoundTicks;

        // ---- IRoundHost
        public List<int> PeersWithBodies() => Bodies.Keys();
        public object? Setting(string id) => Settings.TryGetValue(id, out var v) ? v : null;
        public bool IsAway(int pid) => Away.Contains(pid);
        public void Announce(string text, bool big) => Said.Add((text, big));
        public void RespawnAllForRound()
        {
            foreach (var kv in Bodies)
                kv.Value.Respawns += 1;
        }
        public void SetFrozen(int pid, bool frozen) => Bodies[pid].Frozen = frozen;
        public void SetBenched(int pid, bool benched)
        {
            Bodies[pid].Eliminated = benched;
            Bodies[pid].Benched = benched;
        }
        public bool ShortRounds => ShortRoundsFlag;
        public string Lab => LabName;
        public int TeamOf(int pid) => TeamRules.TeamOf(Teams, TeamPlan, pid);
        public List<int> TeamIds(int t)
        {
            var o = new List<int>();
            foreach (var kv in Teams)
                if (kv.Value == t && Bodies.Has(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        // ---- IRoundGame (round_mode.gd defaults, with the switches the exporter's shims have)
        public void SetupRound(int n) => Setups.Add(n);
        public void RoundTick(double dt) => RoundTicks++;
        public List<int> TimeoutWinners() => TimeoutOverride != null ? new List<int>(TimeoutOverride) : M.DefaultTimeoutWinners();
        public bool OvertimeBegin(List<int> tied)
        {
            OvertimeCalls.Add(new List<int>(tied));
            return OvertimeBeginResult;
        }
        /// <summary>round_mode.gd:153-165 overtime_pick: the tied body closest to overtime_center() = spawn_center
        /// (0, 1.5, 0), on the floor plane, in Vector2 (float) math.</summary>
        public List<int> OvertimePick(List<int> tied)
        {
            int best = 0;
            double bd = double.PositiveInfinity;
            foreach (int pid in tied)
            {
                if (!Bodies.Has(pid))
                    continue;
                var b = Bodies[pid];
                float dx = b.X - 0f, dz = b.Z - 0f;
                double d = MathF.Sqrt(dx * dx + dz * dz);
                if (d < bd)
                {
                    bd = d;
                    best = pid;
                }
            }
            return best != 0 ? new List<int> { best } : new List<int>();
        }
        public bool FreezeInCountdown(int pid) => FreezeItOnly ? M.IsIt(pid) : M.CountdownFreeze;
        public string RoundBanner() => GdFormat.F("ROUND %d", (long)M.RoundN);
        public void PracticeReset() { }
        public void RecomputeTarget() => Recomputes++;
        public List<int> AliveIds() => Alive == null ? M.Everyone() : M.Everyone().FindAll(p => Alive.Contains(p));

        /// <summary>mode.gd voice_fx under round_mode's: out of the round = ghost, else eliminated = ghost, else "".</summary>
        public string VoiceFx(int pid)
            => M.VoiceFx(pid) ?? (Bodies.Has(pid) && Bodies[pid].Eliminated ? "ghost" : "");
    }

    /// <summary>A fresh machine like the exporter's _new_mode(cfg).</summary>
    public sealed class RoundRig
    {
        public readonly FakeRoundHost Host = new FakeRoundHost();
        public readonly ModeScoring Scoring;
        public readonly RoundMachine M;

        public RoundRig(string format, string title = "TEST GAME", long seed = 1, double? roundTime = null)
        {
            RoundMachine.ItTurns = new GdDict<string, long>();
            Scoring = new ModeScoring(Host);
            M = new RoundMachine(Host, Host, Scoring, format, title, new GodotGlobalRandom(seed));
            Host.M = M;
            if (roundTime != null)
                M.RoundTime = roundTime.Value;
        }

        public void Join(int pid, string name, string kind = "human")
        {
            Host.Join(pid, name, kind);
            if (M.Format == MatchFormat.Teams)
                Host.TeamOf(pid);   // (game.gd spawn: spawn_data -> team_spawn_data -> team_of)
        }

        public void Leave(int pid)
        {
            Host.Roster.Remove(pid);
            Host.BotClients.Remove(pid);
            Host.Bodies.Remove(pid);
            M.OnPlayerLeft(pid);
        }

        public void Ticks(int n, double dt = 1.0 / 60.0)
        {
            for (int i = 0; i < n; i++)
                M.Tick(dt);
        }

        /// <summary>Countdown (3 s) into play, or post (3 s) into the next round: 181 ticks at 60 Hz.</summary>
        public void Phase() => Ticks(181);
    }

    /// <summary>Replays tools/port_export/rounds.gd scenarios (ops) and snapshots, key for key.</summary>
    public static class RoundScenario
    {
        static List<int> Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToList();

        public static RoundRig Make(JsonElement cfg)
        {
            var rig = new RoundRig(cfg.Has("format") ? cfg.Str("format") : MatchFormat.FreeForAll,
                cfg.Has("title") ? cfg.Str("title") : "TEST GAME", cfg.Has("seed") ? cfg.Long("seed") : 1);
            if (cfg.Has("round_time")) rig.M.RoundTime = cfg.Double("round_time");
            if (cfg.Has("quiet_go")) rig.M.QuietGo = cfg.Bool("quiet_go");
            if (cfg.Has("countdown_freeze")) rig.M.CountdownFreeze = cfg.Bool("countdown_freeze");
            if (cfg.Has("tie_round")) rig.M.TieRound = cfg.Bool("tie_round");
            rig.Host.ShortRoundsFlag = cfg.Has("short_rounds") && cfg.Bool("short_rounds");
            rig.Host.FreezeItOnly = cfg.Has("freeze_it_only") && cfg.Bool("freeze_it_only");
            return rig;
        }

        public static object Run(GoldenItem item)
        {
            var rig = Make(item.In.Get("cfg"));
            var m = rig.M;
            var h = rig.Host;
            var snaps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                var extra = new Dictionary<string, object?>();
                switch (op.Str(0))
                {
                    case "join": rig.Join(op.Int(1), op.Str(2), op.Str(3)); break;
                    case "leave": rig.Leave(op.Int(1)); break;
                    case "start": m.Start(); break;
                    case "tick": rig.Ticks(op.Int(1), op.Double(2)); break;
                    case "end": m.EndRound(Ints(op[1])); break;
                    case "end_its": m.EndRound(new List<int>(m.ItIds())); break;
                    case "end_crowd": m.EndRound(m.CrowdIds()); break;
                    case "helper_crowd":
                        foreach (int pid in m.CrowdIds())
                        {
                            if (pid != 1)
                            {
                                m.CreditHelper(pid);
                                break;
                            }
                        }
                        break;
                    case "pts": m.AddPoints(op.Int(1), op.Double(2)); break;
                    case "helper": m.CreditHelper(op.Int(1)); break;
                    case "set": h.Settings[op.Str(1)] = op[2].ToObject(); break;
                    case "away":
                        if (op[2].GetBoolean()) h.Away.Add(op.Int(1)); else h.Away.Remove(op.Int(1));
                        break;
                    case "move":
                        h.Bodies[op.Int(1)].X = (float)op.Double(2);
                        h.Bodies[op.Int(1)].Z = (float)op.Double(3);
                        break;
                    case "tw": h.TimeoutOverride = op[1].ValueKind == JsonValueKind.Null ? null : Ints(op[1]); break;
                    case "otb": h.OvertimeBeginResult = op[1].GetBoolean(); break;
                    case "alive": h.Alive = op[1].ValueKind == JsonValueKind.Null ? null : Ints(op[1]); break;
                    case "practicing": m.Practicing = op[1].GetBoolean(); break;
                    case "quiet": m.LabQuiet = op[1].GetBoolean(); break;
                    case "plan": h.TeamPlan[op.Int(1)] = op.Int(2); break;
                    case "pick_its": m.PickIts(); break;
                    case "it_order": extra["io"] = m.ItOrder(Ints(op[1])); break;
                    case "turns_set": RoundMachine.ItTurns[op.Str(1)] = op.Long(2); break;
                    case "results":
                        extra["res"] = m.ResultsText(new List<string>());
                        extra["aw"] = rig.Scoring.Awarded.Select(a => (a.Peer, a.Title, a.Kind)).ToList();
                        break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
                snaps.Add(Snap(rig, extra));
            }
            return new { snaps };
        }

        static List<(int, T)> Pairs<T>(GdDict<int, T> d) => d.Select(kv => (kv.Key, kv.Value)).ToList();

        static string PhaseName(RoundPhase p) => p switch
        {
            RoundPhase.Countdown => "countdown",
            RoundPhase.Play => "play",
            RoundPhase.Post => "post",
            _ => "done",
        };

        public static Dictionary<string, object?> Snap(RoundRig rig, Dictionary<string, object?> extra)
        {
            var m = rig.M;
            var h = rig.Host;
            var flags = new List<object>();
            var voice = new List<object>();
            var dbg = new List<string>();
            foreach (var kv in h.Bodies)
            {
                var b = kv.Value;
                flags.Add((kv.Key, b.Frozen, b.Benched, b.Eliminated, b.Respawns));
                voice.Add((kv.Key, h.VoiceFx(kv.Key)));
                dbg.Add(m.DebugSummary(kv.Key));
            }
            var hud = m.Hud(new List<string>());
            var s = new Dictionary<string, object?>
            {
                ["ph"] = PhaseName(m.Phase), ["rn"] = m.RoundN, ["rl"] = m.RoundLeft, ["pt"] = m.PhaseT,
                ["sd"] = m.SuddenDeath, ["ot"] = m.Overtime, ["ott"] = m.OvertimeT, ["rw"] = Pairs(m.RoundWins),
                ["tw"] = m.TeamWins.ToList(), ["rp"] = Pairs(m.RoundPoints), ["mp"] = Pairs(m.MatchPoints),
                ["its"] = new List<int>(m.ItIds()), ["ev"] = m.Everyone(), ["bn"] = m.BenchedIds(), ["cr"] = m.CrowdIds(),
                ["over"] = m.IsOver, ["mw"] = m.MatchWinners(), ["cw"] = Pairs(m.ConnectedWins()),
                ["lw"] = m.LastWinners.ToList(), ["ann"] = h.Said.ToList(),
                ["hud"] = new List<object?> { hud.Title, hud.Timer, hud.Lines, hud.Center },
                ["flags"] = flags, ["voice"] = voice, ["dbg"] = dbg,
                ["turns"] = RoundMachine.ItTurns.Select(kv => (kv.Key, kv.Value)).ToList(),
                ["rc"] = h.Recomputes, ["setups"] = h.Setups.ToList(), ["otc"] = h.OvertimeCalls.ToList(),
                ["teams"] = Pairs(h.Teams), ["unit"] = m.ResultsUnit(), ["ts"] = m.TeamScore(),
                ["rcount"] = m.RoundCount(), ["wn"] = m.WinsNeeded(),
            };
            h.Said.Clear();
            h.Setups.Clear();
            h.OvertimeCalls.Clear();
            foreach (var kv in extra)
                s[kv.Key] = kv.Value;
            return s;
        }
    }
}
