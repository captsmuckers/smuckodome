using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A bare round game for the round-machine labs (lab.sh mode_of picks a real game per format; the labs only
    /// use the machine, with the game's round_tick off: round_mode.lab_quiet). A 60 x 60 floor.</summary>
    public sealed class RoundLabMode : RoundModeBase
    {
        public static string Format = MatchFormat.FreeForAll;
        ModeMeta? _meta;
        public override ModeMeta Meta => _meta ??= new ModeMeta { Id = "roundlab", Name = "ROUND LAB", Type = Format, MinPlayers = 2, MaxPlayers = 16 };

        public override void Configure()
        {
            base.Configure();
            Rounds.LabQuiet = true;   // round_lab.gd:32-33 start(): lab_quiet, round_time 20
            RoundTime = 20.0;
        }

        public override void BuildStatic()
        {
            var g = new GameObject("ground");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, -0.5f, 0);
            g.AddComponent<BoxCollider>().size = new Vector3(60, 1, 60);
        }
    }

    public sealed class RoundLabModes : IModeRegistry
    {
        public bool Has(string id) => id == "roundlab";
        public ModeBase Create(string id, GameObject host) => host.AddComponent<RoundLabMode>();
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "roundlab" };
    }

    /// <summary>scripts/modes/round_lab.gd round_join (:289-318) and round_leave (:187-211), on Core RoundMachine
    /// through RoundModeBase, as a host (pid 1) ticked by hand.</summary>
    public class RoundLabTests
    {
        SessionPeer _srv = null!;
        RoundLabMode _rm = null!;
        GameSession Gs => _srv.Session;
        readonly Dictionary<string, object> _m = new Dictionary<string, object>();
        readonly List<string> _fails = new List<string>();

        void Check(string what, bool ok, object? got = null)
        {
            _m[what] = got ?? ok;
            if (!ok)
                _fails.Add(what + " (got " + Show(got) + ")");
        }

        static string Show(object? o) => o is System.Collections.IEnumerable e && !(o is string)
            ? "[" + string.Join(", ", System.Linq.Enumerable.Cast<object>(e)) + "]" : Convert.ToString(o) ?? "null";

        void Tick() => Gs.Tick();

        bool Until(Func<bool> cond, double maxS = 40.0)
        {
            for (int i = 0; i < maxS * 60; i++)
            {
                if (cond())
                    return true;
                Tick();
            }
            return cond();
        }

        bool UntilPhase(RoundPhase ph) => Until(() => _rm.Phase == ph);

        PlayerBody Spawn(int pid)
        {
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot" + (pid - 900) };
            foreach (var kv in _rm.SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            var p = (PlayerBody)Gs.SpawnAt("player", _rm.SpawnPoint(pid, Gs.PlayersByPeer.Count) + Vec3.UnitY, Quat.Identity, d);
            _rm.OnPlayerSpawned(p);
            return p;
        }

        IEnumerator Setup(string format, ushort port)
        {
            RoundLabMode.Format = format;
            _m.Clear();
            _fails.Clear();
            _srv = SessionPeer.Server(port, dedicated: false, modes: new RoundLabModes());
            _srv.Manual = true;
            Gs.ServerLoadMode("roundlab");
            _rm = (RoundLabMode)Gs.Mode!;
            for (int k = 0; k < 3; k++)   // round_lab.gd:39 _bots(3)
                Spawn(900 + k);
            yield return null;
        }

        void Finish(string lab)
        {
            var parts = new List<string>();
            foreach (var kv in _m)
                parts.Add(kv.Key + "=" + Show(kv.Value));
            Debug.Log("PCLAB " + lab + ": " + (_fails.Count == 0 ? "ok " : "FAIL ") + string.Join(" ", parts));
            _srv.Dispose();
            Assert.IsEmpty(_fails, lab + ": " + string.Join("; ", _fails));
        }

        /// <summary>round_lab.gd:289-318 round_join: a mid-round joiner is benched (eliminated, not in everyone(), a
        /// benched slap doesn't knock, can't win the round) until the next round; one who joins during the countdown plays.</summary>
        [UnityTest]
        public IEnumerator RoundJoin()
        {
            yield return Setup(MatchFormat.FreeForAll, LabPort.At(11));
            var roster = (GdDict<int, RosterEntry>)Gs.Roster.Players;
            UntilPhase(RoundPhase.Play);
            for (int i = 0; i < 30; i++) Tick();
            roster[950] = new RosterEntry { Name = "Joiner" };   // (rm._lab_joiners: joins like a person would)
            var j = Spawn(950);
            Tick();
            Tick();
            Check("joiner_benched", j.Benched && j.Eliminated, new[] { j.Benched, j.Eliminated });
            Check("joiner_not_counted", !_rm.Everyone().Contains(950) && !_rm.AliveIds().Contains(950), _rm.Everyone());
            var me = (PlayerBody)Gs.PlayersByPeer[1];
            _rm.Respawn(me, new Vec3(0, 30, 0));
            _rm.Respawn(j, new Vec3(0, 30, 0.9f));
            Tick();
            j.Facing = new Vec3(0, 0, -1);
            j.AimFlat = j.Facing;
            j.Slap();
            Check("benched_slap_no_knock", me.Knocked <= 0.0, me.Knocked);
            _rm.Respawn(me, _rm.SpawnPoint(1, 0) + Vec3.UnitY);
            _rm.Respawn(j, _rm.SpawnPoint(950, 1) + Vec3.UnitY);
            _rm.EndRound(new List<int> { 950, 900 });
            Check("joiner_cant_win", _rm.Rounds.LastWinners.Count == 1 && _rm.Rounds.LastWinners[0] == 900, _rm.Rounds.LastWinners);
            UntilPhase(RoundPhase.Countdown);
            Tick();
            Check("joiner_plays_next_round", !j.Benched && !j.Eliminated && _rm.Everyone().Contains(950), new[] { j.Benched, j.Eliminated });
            roster[951] = new RosterEntry { Name = "Joiner2" };
            var c = Spawn(951);
            Tick();
            Check("countdown_joiner_plays", _rm.Everyone().Contains(951) && !c.Benched, _rm.Everyone());
            UntilPhase(RoundPhase.Play);
            Tick();
            Check("countdown_joiner_still_in", _rm.Everyone().Contains(951) && !c.Benched, c.Benched);
            Finish("round_join");
        }

        /// <summary>round_lab.gd:187-211 round_leave (1 vs All): a leaver is purged from round_wins / round_points and
        /// from the winners, even when a stale list still has them; the match ends with connected winners.</summary>
        [UnityTest]
        public IEnumerator RoundLeave()
        {
            yield return Setup(MatchFormat.OneVsAll, LabPort.At(12));
            UntilPhase(RoundPhase.Play);
            var crowd = new List<int>(_rm.CrowdIds());
            int leaver = 0;
            foreach (int pid in crowd)
                if (pid >= 900)
                    leaver = pid;
            _rm.EndRound(crowd);
            UntilPhase(RoundPhase.Play);
            _rm.AddPoints(leaver, 3.0);
            // game.gd _on_player_left: the body goes, the inputs, then the mode hears it
            if (Gs.PlayersByPeer.TryGetValue(leaver, out var lp))
                Gs.Despawn(lp.Eid);
            Gs.Inputs.Remove(leaver);
            _rm.OnPlayerLeft(leaver);
            Tick();
            Check("purged_round_points", !_rm.RoundPoints.Has(leaver), _rm.RoundPoints.Keys());
            Check("purged_round_wins", !_rm.RoundWins.Has(leaver), _rm.RoundWins.Keys());
            _rm.EndRound(crowd);   // a stale list with the leaver in it
            Check("winners_connected", !System.Linq.Enumerable.Contains(_rm.Rounds.LastWinners, leaver), _rm.Rounds.LastWinners);
            Until(() => _rm.Phase == RoundPhase.Done, 60.0);
            var mw = _rm.Rounds.MatchWinners();
            Check("match_winners_connected", !mw.Contains(leaver) && mw.Count > 0, mw);
            _m["leaver"] = leaver;
            Finish("round_leave");
        }
    }
}
