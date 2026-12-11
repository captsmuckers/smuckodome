using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App
{
    /// <summary>
    /// "lobby", THE YARD (scripts/modes/lobby.gd): a flat 80 x 80 m yard, players in the base spawn grid, filler-free
    /// bots wander (bots.gd:144-146), and the VOTE, all of it in Core <see cref="YardVote"/> (lobby.gd:6-35, 660-938,
    /// golden yard_vote): cast, names and LENGTH / player-range tags, TOWER WARS types, filters and Random votes, Start
    /// now, the 20 s window and 5 s countdown, the winner. The list is Godot's GAMES plus every other mode this build
    /// registers (as add-on rows from its META), limited to what the build has (YardVote.Installed).
    /// TODO-L2: the vote menu UI and HUD rows (lobby.gd:1000-1020), the yard's houses, toys, courts, casino,
    /// wardrobe, board, the BOTS ON/OFF box (P4-YARD cards, port/PHASE4.md section 6).
    /// </summary>
    public sealed class LobbyMode : ModeBase
    {
        public const float Half = 40f;
        public const double VoteTime = YardVote.VoteTime;
        public const double VoteWindow = YardVote.VoteWindow;

        /// <summary>The vote (Core); made on first use (it needs the session's room and random).</summary>
        public YardVote Vote => _vote ??= MakeVote();
        YardVote? _vote;

        /// <summary>lobby.gd:42 last_played (static: survives the yard being rebuilt).</summary>
        public static string LastPlayed { get => YardVote.LastPlayed; set => YardVote.LastPlayed = value; }
        public GdDict<int, string> Votes => Vote.Votes;
        public double Countdown => Vote.Countdown;
        public double Window => Vote.Window;
        public int Voted => Vote.Voted;
        public int Total => Vote.Total;
        /// <summary>Labs: what the last closed vote picked and how (lobby.gd:872, the LAB line's fields).</summary>
        public GdDict<string, object?>? LastResult;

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

        // ------------------------------------------------------------------ the vote (Core YardVote)

        IModeRegistry Reg => ((GameSession)Game).Modes;

        YardVote MakeVote()
        {
            var addOns = new List<YardGame>();
            foreach (var id in Reg.Ids)
            {
                if (id == "lobby" || id == "template")   // (the template is a worked example, not a game)
                    continue;
                bool builtIn = false;
                foreach (var g in YardVote.Games)
                    builtIn |= g[0] == id;
                if (builtIn)
                    continue;   // (GAMES has its own name, type, length and range: lobby.gd:6-27)
                var m = Reg.MetaOf(id);
                addOns.Add(new YardGame
                {
                    Id = id, Name = m != null && m.Name != "" ? m.Name : id.ToUpperInvariant(), Type = m?.Type ?? "Free-for-all",
                    Length = m != null && m.Length != "" ? m.Length : null,
                    Players = m != null ? new[] { m.MinPlayers, m.MaxPlayers } : null, Quick = m?.Quick ?? false,
                });
            }
            // BOTS ON: the yard's BOTS box (bots_board.gd) is not ported yet; the slice plays with bots on.
            return new YardVote(new Room(this), Game.Rng, addOns) { BotsOn = true, Installed = Reg.Has };
        }

        /// <summary>The yard as the vote sees it: bodies, roster, host, announce / log / load.</summary>
        sealed class Room : IYardRoom
        {
            readonly LobbyMode _m;
            public Room(LobbyMode m) { _m = m; }
            public IReadOnlyList<int> Bodies => _m.Game.PlayersByPeer.Keys();
            public bool InRoster(int pid) => _m.Game.Roster.Players.ContainsKey(pid);
            public string RosterName(int pid) => _m.Game.Roster.Players[pid].Name;
            public string BodyName(int pid) => _m.Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null ? p.PName : "";
            public bool IsHost(int pid) => _m.Game.Roster.IsHost(pid);
            public void Announce(string text) => _m.Game.Announce(text);
            public void Log(string line) => _m.Game.Roster.LogLine(line);
            public void RequestMode(string id)
            {
                _m.LastResult = _m.Vote.LastHow;
                _m.Game.Roster.LogLine("Vote: " + GdJson.Stringify(_m.LastResult));
                _m.Game.RequestMode(id);
            }
        }

        /// <summary>all_games() ids, in vote-list order.</summary>
        public List<string> AllGames()
        {
            var o = new List<string>();
            foreach (var g in Vote.AllGames())
                o.Add(g[0]);
            return o;
        }

        public bool Fits(string id, int n) => Vote.Fits(id, n);

        /// <summary>lobby.gd:670-686 cast.</summary>
        public void Cast(int pid, string id) => Vote.Cast(pid, id);

        /// <summary>lobby.gd:825-840 start_now_by.</summary>
        public void StartNowBy(int pid, string pick = "") => Vote.StartNowBy(pid, pick);

        void Tally(double dt) => Vote.Tally(dt);
    }
}
