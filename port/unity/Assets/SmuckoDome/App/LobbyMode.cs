using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// "lobby", the yard (scripts/modes/lobby.gd), slice subset (PHASE2 step 8): a flat 80 x 80 m yard, players in the
    /// base spawn grid, filler-free bots wander (bots.gd:144-146), and the VOTE: cast (lobby.gd:670-688), the host's
    /// Start now (:826-841), the tally with its 20 s window and 5 s countdown (:849-890), most votes wins with ties at
    /// random (:905-926), the host's own pick on Start (:932-938), random picks never the game just played (:807-815).
    /// The vote list is every mode this build has (ModeRegistry) but the lobby, plus "random".
    /// TODO-L2: the vote menu UI and HUD rows (lobby.gd:1000-1020), the yard's houses, toys, courts, casino,
    /// wardrobe, board, TOWER WARS types, random filters (random:Teams...), the BOTS ON/OFF box.
    /// </summary>
    public sealed class LobbyMode : ModeBase
    {
        public const float Half = 40f;
        public const double VoteTime = 5.0;      // lobby.gd:33
        public const double VoteWindow = 20.0;   // lobby.gd:35

        /// <summary>lobby.gd:660 peer -&gt; vote id ("random" = surprise me).</summary>
        public readonly GdDict<int, string> Votes = new GdDict<int, string>();
        public double Countdown = -1.0;
        public double Window = -1.0;
        public int Voted, Total;
        public static string LastPlayed = "";
        /// <summary>Labs: what the last closed vote picked and how (lobby.gd:872, the LAB line's fields).</summary>
        public GdDict<string, object?>? LastResult;
        bool _forced;
        int _forcedBy;
        string _leaderId = "";
        bool _leaderRandom;

        public override void Configure() => Title = "THE YARD";

        public override void BuildStatic()
        {
            var go = new GameObject("yard_ground");
            go.transform.SetParent(transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(Half * 2f, 0.5f, Half * 2f);
            go.transform.position = GdSpace.ToUnity(new Vec3(0, -0.25f, 0));
            if (!Application.isBatchMode)
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Plane);   // (10 x 10 m)
                Destroy(vis.GetComponent<Collider>());
                vis.name = "yard_grass";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = new Vector3(0, 0.25f, 0);
                vis.transform.localScale = new Vector3(Half * 0.2f, 1f, Half * 0.2f);
            }
        }

        public override void ServerStart()
        {
            if (Game is GameSession gs)
                gs.VoteIn += OnVoteMsg;
        }

        void OnDestroy()
        {
            if (Game is GameSession gs)
                gs.VoteIn -= OnVoteMsg;
        }

        void OnVoteMsg(int pid, VoteMsg m)
        {
            if (m.Start)
                StartNowBy(pid, m.Id);
            else
                Cast(pid, m.Id);
        }

        public override bool IsOver() => false;

        public override InputFrame? BotInput(int pid, double t) => BotRules.Wander(pid, t);

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            Tally(dt);
        }

        // ------------------------------------------------------------------ the games (lobby.gd:705-815)

        IModeRegistry Reg => ((GameSession)Game).Modes;

        /// <summary>all_games(): every mode this build has but the lobby, as ids.</summary>
        public List<string> AllGames()
        {
            var o = new List<string>();
            foreach (var id in Reg.Ids)
                if (id != "lobby" && id != "template")   // (the template is a worked example, not a game)
                    o.Add(id);
            return o;
        }

        static string FilterOf(string randomId) => randomId.Contains(":") ? randomId.Substring(randomId.IndexOf(':') + 1) : "all";

        (int Lo, int Hi) PlayersOf(string id)
        {
            var m = Reg.MetaOf(id);
            return m != null ? (m.MinPlayers, m.MaxPlayers) : (1, 12);
        }

        /// <summary>lobby.gd:750-752 fits (bots fill a game's minimum: BOTS ON is the slice's yard setting).</summary>
        public bool Fits(string id, int n)
        {
            var r = PlayersOf(id);
            return BotRules.VoteOk(n, r.Lo, r.Hi, true);
        }

        string TypeOf(string id) => Reg.MetaOf(id)?.Type ?? "";
        string LengthOf(string id) => Reg.MetaOf(id) is ModeMeta m && m.Length != "" ? m.Length.ToUpperInvariant() : "MEDIUM";

        List<string> Pool(string filter, int n = -1, bool forRandom = false)
        {
            var o = new List<string>();
            foreach (var g in AllGames())
            {
                if (n >= 0 && !Fits(g, n))
                    continue;
                if (filter == "" || filter == "all")
                {
                    if (!forRandom || LengthOf(g) != "LONG")
                        o.Add(g);
                }
                else if ((filter == "quick" && Reg.MetaOf(g) is ModeMeta mm && mm.Quick) || TypeOf(g) == filter)
                    o.Add(g);
            }
            return o;
        }

        /// <summary>lobby.gd:807-815 random_pick.</summary>
        string RandomPick(string filter, int n = -1)
        {
            var ids = Pool(filter, n, true);
            if (ids.Count == 0)
                ids = Pool(filter, -1, true);
            if (ids.Count == 0)
                ids = Pool(filter);
            if (ids.Count > 1)
                ids.Remove(LastPlayed);
            var all = AllGames();
            return ids.Count > 0 ? ids[(int)(Game.Rng.Randi() % (uint)ids.Count)] : (all.Count > 0 ? all[0] : "lobby");
        }

        int PlayerCount() => Game.PlayersByPeer.Count;

        string PName(int pid) => Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "someone";

        // ------------------------------------------------------------------ the vote (lobby.gd:665-938)

        /// <summary>lobby.gd:670-688 cast.</summary>
        public void Cast(int pid, string id)
        {
            bool ok = id.StartsWith("random", StringComparison.Ordinal) && Pool(FilterOf(id)).Count > 0;
            if (AllGames().Contains(id))
                ok = true;
            if (ok && !id.StartsWith("random", StringComparison.Ordinal) && !Fits(id, PlayerCount()) && !Game.Roster.IsHost(pid))
                ok = false;
            if (ok && Game.Roster.Players.ContainsKey(pid))
            {
                Votes[pid] = id;
                Game.Announce(GdFormat.F("%s votes %s", PName(pid), NameOf(id)));
            }
            else if (Game.Roster.Players.ContainsKey(pid))
                Game.Roster.LogLine(GdFormat.F("Vote from %s refused: %s", PName(pid), id));
        }

        string NameOf(string id) => Reg.MetaOf(id)?.Name is string n && n != "" ? n : (id.StartsWith("random", StringComparison.Ordinal) ? "RANDOM GAME" : id.ToUpperInvariant());

        /// <summary>lobby.gd:826-841 start_now_by.</summary>
        public void StartNowBy(int pid, string pick = "")
        {
            if (pid == 0)
                pid = 1;
            if (!Game.Roster.IsHost(pid))
                return;
            if (_forced && (pick == "" || (Votes.ContainsKey(pid) && Votes[pid] == pick)))
                return;
            if (pick != "")
                Cast(pid, pick);   // (the tile the host has selected: their vote may not have reached us, or was refused)
            _forced = true;
            _forcedBy = pid;
            if (Countdown >= 0.0 && Votes.ContainsKey(pid))
            {
                _leaderId = HostPick();
                Countdown = Math.Min(Countdown, VoteTime);
            }
            Game.Announce(GdFormat.F("%s is starting the next game", PName(pid)));
        }

        /// <summary>lobby.gd:849-890 _tally.</summary>
        void Tally(double dt)
        {
            var keys = Votes.Keys();
            for (int i = 0; i < keys.Count; i++)
                if (!Game.PlayersByPeer.ContainsKey(keys[i]))
                    Votes.Remove(keys[i]);
            Total = PlayerCount();
            Voted = Votes.Count;
            if (Votes.Count == 0)
                Window = -1.0;
            else if (Window < 0.0)
            {
                Window = VoteWindow;
                if (Voted < Total)
                    Game.Announce(GdFormat.F("Voting closes in %d s", (long)VoteWindow));
            }
            else
                Window = Math.Max(Window - dt, 0.0);
            bool closing = Total > 0 && (Voted >= Total || Window == 0.0 || _forced);
            if (!closing)
            {
                Countdown = -1.0;
                _leaderId = "";
                _leaderRandom = false;
                return;
            }
            if (Countdown < 0)
            {
                Countdown = VoteTime;
                _leaderId = _forced && Votes.ContainsKey(_forcedBy) ? HostPick() : Winner();
            }
            Countdown -= dt;
            if (Countdown > 0)
                return;
            Countdown = -1.0;
            string pick = _leaderId;
            LastResult = new GdDict<string, object?>
            {
                ["picked"] = pick, ["random"] = _leaderRandom, ["type"] = TypeOf(pick),
                ["voted"] = (long)Voted, ["total"] = (long)Total, ["forced"] = _forced, ["window_left"] = Math.Round(Window, 1),
            };
            Votes.Clear();
            _forced = false;
            _forcedBy = 0;
            Window = -1.0;
            LastPlayed = pick;
            Game.Roster.LogLine("Vote: " + GdJson.Stringify(LastResult));
            ((GameSession)Game).RequestMode(pick);
        }

        /// <summary>lobby.gd:905-926 _winner: most votes; ties at random; a winning "random" rolls a game.</summary>
        string Winner()
        {
            var counts = new GdDict<string, long>();
            foreach (var kv in Votes)
                counts[kv.Value] = (counts.TryGetValue(kv.Value, out var c) ? c : 0) + 1;
            if (counts.Count == 0)
                counts["random"] = 1;   // the host started it before anyone voted
            long best = 0;
            var tied = new List<string>();
            foreach (var kv in counts)
            {
                if (kv.Value > best)
                {
                    best = kv.Value;
                    tied.Clear();
                    tied.Add(kv.Key);
                }
                else if (kv.Value == best)
                    tied.Add(kv.Key);
            }
            var all = AllGames();
            string win = tied.Count > 0 ? tied[(int)(Game.Rng.Randi() % (uint)tied.Count)] : (all.Count > 0 ? all[0] : "lobby");
            _leaderRandom = win.StartsWith("random", StringComparison.Ordinal);
            if (_leaderRandom)
                win = RandomPick(FilterOf(win), PlayerCount());
            return win;
        }

        /// <summary>lobby.gd:932-938 _host_pick.</summary>
        string HostPick()
        {
            string win = Votes[_forcedBy];
            _leaderRandom = win.StartsWith("random", StringComparison.Ordinal);
            if (_leaderRandom)
                win = RandomPick(FilterOf(win), PlayerCount());
            return win;
        }
    }
}
