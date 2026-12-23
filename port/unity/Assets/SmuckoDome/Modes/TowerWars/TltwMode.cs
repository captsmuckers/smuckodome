using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// scripts/modes/team_line_tower_wars.gd (TEAM LINE TOWER WARS, RED vs BLUE, last team with flamingos standing) on Core
    /// <see cref="TltwRules"/> (P4-TW-36 / 37 / 38): META, _init, the level (the street with its player-only wall, both
    /// teams' lots, the flamingo lawns), the server (TltwMode.Server.cs: slots, the pick, the Core step, orders, tower props,
    /// slapping pests, bots, the state per peer, results), the pests on every peer (this file), the labs (TltwMode.Labs.cs).
    /// Towers are frozen props (spawned with their "tw" data, never in snapshots); pests are data in a packed stream 8 a
    /// second, deaths a reliable list. Owner rules: unique builder races, no clock, sends on the command card (the TLTW send
    /// pads are gone), adult theme (user-facing text). NOT here (PC handoff): the RTS cursor / ghost / card / tips / race
    /// card / sfx. The yard signs and the lives count are world text.
    /// </summary>
    public sealed partial class TltwMode : TowerWarsModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "tltw",
            Name = "TEAM LINE TOWER WARS",
            Type = MatchFormat.Teams,
            Quick = false,
            Length = "LONG",
            MinPlayers = 1,
            MaxPlayers = 2 * G.MaxLanes,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "RED vs BLUE. Pests walk in the back gate of every lot and try to reach the patio door. Each one that gets in knocks over your team's FLAMINGOS. Out of flamingos = you lose.",
                How = new[]
                {
                    "First pick a BUILDER RACE on the race card. Then RTS controls: pick a kit on the card (1-4), its ghost follows the cursor, click a lot of your team to build it.",
                    "Pests walk round your towers: build a MAZE, never closed. Build and upgrade in ANY of your team's lots with your own gold.",
                    "The card's bottom row SENDS pests into the enemy lot straight across from the lot you stand in: gold now, INCOME every 12 s.",
                    "The HOA board (the card's last button): chip in for WATER PRESSURE, MORE FLAMINGOS, BLOCK PARTY (sends into every enemy lot) or HELP A NEIGHBOR.",
                    "Neighborhood waves hit every lot every 45 s. 14:00 BLOCK PARTY: waves every 25 s, tougher pests. No clock: the last team with flamingos wins.",
                },
                Tip = "{slap} a pest in your team's lots for a bounty. The street's double yellow line is a wall for people: nobody crosses.",
                Team = "Teams",
            },
            Settings = new[]
            {
                new GdDict<string, object?>
                {
                    ["id"] = "gold", ["label"] = "STARTING GOLD", ["default"] = "normal", ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { "normal", "NORMAL" }, new List<object?> { "rich", "RICH (x2)" } },
                    ["help"] = "RICH: every lot starts with twice the gold.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "tltw_path", "tltw_build", "tltw_towers", "tltw_econ", "tltw_send", "tltw_work", "tltw_branch", "tltw_races", "tltw_net", "tltw_6v6", "tltw_3v3" },
        };

        public const double PatioZ = 12.3, WalkZ = 16.0, SnapT = 0.125, LateGold = 40.0;
        public const int LivesBase = 20, LivesPerYard = 15, ManyMax = 48, StateMax = 1100;
        public const int ABuild = 16, AUpgrade = 32, ASell = 33, ASend = 48, AHoa = 64, AResearch = 96;   // (ltw_hud.gd A_HOA 64, team_line_tower_wars.gd:148 A_RESEARCH 96: the card's ids)
        public static readonly string[] BotNames = { "Barb", "Doug", "Linda", "Gary", "Sheryl", "Hank", "Donna", "Rusty", "Pam", "Earl", "Kathy", "Wayne", "Trish", "Dale", "Connie", "Butch" };
        public static readonly Rgba[] TeamColors = { new Rgba(0.95f, 0.25f, 0.2f), new Rgba(0.25f, 0.5f, 1.0f) };
        static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f), Asphalt = new Rgba(0.22f, 0.22f, 0.24f), Wood = new Rgba(0.55f, 0.38f, 0.22f),
            White = new Rgba(0.95f, 0.95f, 0.95f);
        public int TeamSize = 3;
        /// <summary>Every peer: each team's flamingos (the client hides the fallen ones).</summary>
        readonly List<GameObject>[] _flamingos = { new List<GameObject>(), new List<GameObject>() };
        /// <summary>team_line_tower_wars.gd:431-433 _signs (a yard sign per lane) and _lives_lbl (per team): drawn text.</summary>
        readonly Dictionary<int, WorldText> _signs = new Dictionary<int, WorldText>();
        readonly WorldText?[] _livesLbl = new WorldText?[2];

        /// <summary>team_line_tower_wars.gd:236-273 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            Title = "TEAM LINE TOWER WARS";
            Blurb = "Maze your lot, send pests at theirs, keep your flamingos standing.";
            KillY = -6.0;
            CamDist = 27.0;
            CamDistMax = 40.0;   // (line_tower_wars.gd:212 / team_line_tower_wars.gd:243 cam_dist_max)
            CamPitch = -58.0;
            CamOffset = new Vec3(0, 24, 18);
            if (Lab == "tltw_6v6")
                TeamSize = G.MaxLanes;
            NetSetup();
            CursorMode = true;   // (team_line_tower_wars.gd:172 cursor_mode: the mouse is free, the HUD runs the cursor)
            HudSetup();   // (P4-TW-25 / 26: the HUD, every window)
        }

        /// <summary>No title while the builders are picked (as in LtwMode): the card has its own heading there.</summary>
        public override HudData Hud() => new HudData { Title = M != null && M.Picking ? "" : Title, Timer = -1.0 };

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
        public static Vec3 CellPos(int L, int ci, double y = 0.0)
        {
            var v = G.CellXz(L, ci);
            return new Vec3(v.X, (float)y, v.Y);
        }

        /// <summary>team_line_tower_wars.gd:439-497 build_static.</summary>
        public override void BuildStatic()
        {
            double halfW = G.Street + G.Pitch * G.MaxLanes;
            WallIn(V(-halfW - 6, -3, -23), V(halfW + 6, 0, 23));
            Build.Box(transform, V(halfW * 2 + 12, 1, 46), V(0, -0.5, 0), Grass);
            Build.Box(transform, V(halfW * 2 + 12, 0.2, 18), V(0, -0.1, 32), Grass, default, false);
            Build.Box(transform, V(G.Street * 2, 0.02, 46), V(0, 0.01, 0), Asphalt, default, false);
            foreach (double s in new[] { -0.14, 0.14 })
                Build.Box(transform, V(0.12, 0.03, 44), V(s, 0.02, 0), new Rgba(0.95f, 0.85f, 0.3f), default, false);
            Build.Barrier(transform, V(0.3, 45.0, 48), V(0, 22.5, 0));   // (the team line: people can't cross; pests and thrown things do)
            Build.Box(transform, V(halfW * 2, 0.03, 3.0), V(0, 0.015, WalkZ), new Rgba(0.78f, 0.76f, 0.72f), default, false);
            Build.Box(transform, V(halfW * 2, 0.025, 3.0), V(0, 0.012, G.GridTop - 2.5), new Rgba(0.55f, 0.5f, 0.44f), default, false);
            Build.FenceWall(transform, V(halfW * 2 + 4, 1.4, 0.2), V(0, 0.7, G.GridTop - 4.2));
            Build.FenceWall(transform, V(halfW * 2 + 4, 1.4, 0.2), V(0, 0.7, WalkZ + 2.6));
            Build.FenceWall(transform, V(0.2, 1.4, 40), V(-halfW - 1.5, 0.7, 0));
            Build.FenceWall(transform, V(0.2, 1.4, 40), V(halfW + 1.5, 0.7, 0));
            for (int t = 0; t < 2; t++)
            {
                var col = TeamColors[t];
                double f = G.F(t);
                for (int k = 0; k <= G.MaxLanes; k++)
                {
                    double x = f * (G.Street + G.Pitch * k);
                    Build.FenceWall(transform, V(0.2, 1.2, G.GridBot - G.GridTop + 5.0), V(x, 0.6, (G.GridTop + G.GridBot + 4.5) * 0.5 - 0.25));
                }
                for (int i = 0; i < G.MaxLanes; i++)
                {
                    int L = t * G.MaxLanes + i;
                    double lx = G.LaneX(L);
                    for (int r = 0; r < G.Rows; r++)
                        Build.Box(transform, V(G.Cols * G.Cell, 0.02, G.Cell), V(lx, 0.012, G.GridTop + (r + 0.5) * G.Cell),
                            r % 2 == 0 ? new Rgba(0.4f, 0.68f, 0.3f) : new Rgba(0.34f, 0.6f, 0.26f), default, false);
                    Build.Box(transform, V(G.Cols * G.Cell + 0.4, 0.015, 0.25), V(lx, 0.02, G.GridBot + 0.12), new Rgba(0.7f, 0.68f, 0.64f), default, false);
                    Build.Box(transform, V(G.Cols * G.Cell + 0.4, 0.015, 0.25), V(lx, 0.02, G.GridTop - 0.12), new Rgba(0.55f, 0.42f, 0.3f), default, false);
                    Build.Box(transform, V(G.Pitch - 0.4, 0.02, 4.4), V(lx, 0.014, (G.GridBot + WalkZ - 1.5) * 0.5), new Rgba(0.8f, 0.62f, 0.48f), default, false);
                    Build.Box(transform, V(G.Pitch - 0.4, 0.025, 0.3), V(lx, 0.02, G.GridBot + 0.35), col.Lerp(White, 0.3f), default, false);
                    Build.Box(transform, V(10.0, 4.0, 6.0), V(lx, 2.0, WalkZ + 14.0), new Rgba(0.82f, 0.78f, 0.7f));   // (the house)
                    foreach (double s in new[] { -1.0, 1.0 })
                        Build.Box(transform, V(0.3, 1.6, 0.3), V(lx + s * (G.Cols * G.Cell * 0.5 + 0.3), 0.8, G.GridTop - 0.3), Wood);
                    // the yard sign (owner name, filled in by the client state: :481-482). Godot's is a billboard; here it
                    // stands across its own lane (facing the yard, readable from both sides), so seen at an angle across
                    // the road it narrows with the lane instead of running into the next yard's sign (audit #11)
                    // the yard across the road sees its back: it turns to read the right way round (was mirrored)
                    if (Build.LabelText(transform, "", V(lx, 2.6, G.GridTop - 0.6), 96, col.Lightened(0.35), false) is WorldText sg)
                    {
                        sg.FaceViewer = true;
                        _signs[L] = sg;
                    }
                }
                if (!Game.Roster.Dedicated)
                {
                    var fl = new Rgba(1.0f, 0.45f, 0.7f);
                    for (int k = 0; k < 60; k++)
                    {
                        var fp = V(f * (1.2 + (k % 6) * 0.9), 0, -17.5 + (k / 6) * 0.95);
                        var go = Build.Box(transform, V(0.18, 0.16, 0.32), fp + V(0, 0.58, 0), fl, default, false);
                        Build.Box(go.transform, V(0.05, 0.5, 0.05), fp + V(0, 0.25, 0), new Rgba(0.2f, 0.2f, 0.2f), default, false);
                        _flamingos[t].Add(go);
                    }
                }
                _livesLbl[t] = Build.LabelText(transform, "", V(f * 3.5, 2.4, -14.0), 64, col.Lightened(0.25));   // (:495)
            }
            Build.Surround(transform, Vec3.Zero, new Vec2((float)(halfW + 2), 20), 31, "ns", 14.0);
        }

        /// <summary>team_line_tower_wars.gd:423-426 spawn_point: on your patio.</summary>
        public override Vec3 SpawnPoint(int pid, int idx)
        {
            int L = LaneOfPidAny(pid);
            if (L < 0)
                L = Teams.Get(pid, idx % 2) * G.MaxLanes;
            return V(G.LaneX(L) + (idx % 5 - 2) * 1.2, 1.2, PatioZ + 1.4);
        }

        public override void OnPlayerFell(IPlayer p)
        {
            int L = LaneOfPidAny(p.PeerId);
            if (L < 0)
                L = Teams.Get(p.PeerId, 0) * G.MaxLanes;
            Respawn(p, V(G.LaneX(L), 1.2, PatioZ + 1.4));
        }

        public override Vec3 UnstuckPoint(IPlayer p)
        {
            int L = LaneOfPidAny(p.PeerId);
            if (L < 0)
                L = Teams.Get(p.PeerId, 0) * G.MaxLanes;
            return V(G.LaneX(L), 1.2, PatioZ + 1.4);
        }

        public override string TeamName(int t) => T.TeamNames[Math.Clamp(t, 0, 1)];
        public override List<int> TeamScore() => M != null ? new List<int> { (int)M.Tlives[0], (int)M.Tlives[1] } : new List<int> { CTeamLives(0), CTeamLives(1) };

        /// <summary>The yard pid plays (server: the slots; client: my record / the lane rows).</summary>
        public int LaneOfPidAny(long pid)
        {
            if (Game != null && Game.IsServer && M != null)
            {
                var s = TltwRules.SlotOfPid(M, pid);
                return s != null ? s.L : -1;
            }
            for (int i = 0; i + 4 < Cs.Ln.Length; i += 5)
                if (Cs.Ln[i + 1] == pid)
                    return Cs.Ln[i];
            return -1;
        }

        // ================================================================== every peer: the state, the pests (team_line_tower_wars.gd:2263-2335, 3887-3922)

        /// <summary>Every peer: my state from the server (and the host's own).</summary>
        public TltwStateMsg Cs = new TltwStateMsg();
        public TltwTextMsg CText = new TltwTextMsg();
        sealed class PestVis
        {
            public GameObject? Go;
            public int K, St, Hp;
            public Vec3 Pos, Vel;
        }
        readonly Dictionary<int, PestVis> _cv = new Dictionary<int, PestVis>();
        readonly Dictionary<int, double> _gone = new Dictionary<int, double>();
        double _cnow;
        public int PacketsSeen, ShotsSeen, DeadSeen, LeaksSeen, StatesSeen, TextsSeen, PestsDrawn;
        public int PestsShown => _cv.Count;

        int CTeamLives(int t) => Cs.Team.Length >= 9 * (t + 1) ? Cs.Team[9 * t] : 0;

        void NetSetup()
        {
            var n = Game.Net;
            n.Register<TltwCreepsMsg>(TwMsgIds.TltwCreeps);
            n.Register<TltwDeadMsg>(TwMsgIds.TltwDead);
            n.Register<TltwStateMsg>(TwMsgIds.TltwState);
            n.Register<TltwTextMsg>(TwMsgIds.TltwText);
            Subs.Add(n.OnClient<TltwCreepsMsg>(m => OnCreeps((byte[])m.Data.Clone(), (int[])m.Shots.Clone())));
            Subs.Add(n.OnClient<TltwDeadMsg>(m => OnDead((int[])m.Ids.Clone())));
            Subs.Add(n.OnClient<TltwStateMsg>(m =>
            {
                var w = new SmuckoDome.Core.Net.NetWriter();
                m.Write(w);
                var c = new TltwStateMsg();
                c.Read(new SmuckoDome.Core.Net.NetReader(w.ToSegment()));   // (a deep copy: the facade reuses m)
                Cs = c;
                StatesSeen++;
                if (!Game.Roster.Dedicated)
                    StateSounds();   // (P4-TW-29)
                ShowFlamingos();
            }));
            Subs.Add(n.OnClient<TltwTextMsg>(m =>
            {
                CText = new TltwTextMsg { Names = new List<(int, string)>(m.Names), Logs = new List<(int, string[])>(m.Logs), Feed = new List<(int, string)>(m.Feed) };
                TextsSeen++;
                ShowSigns();
            }));
        }

        /// <summary>team_line_tower_wars.gd:2576-2582 _refresh_world_bits: each lane's yard sign.</summary>
        void ShowSigns()
        {
            foreach (var kv in _signs)
            {
                string txt = "SOLD\n(nobody home)";
                foreach (var (l, nm) in CText.Names)
                    if (l == kv.Key)
                        txt = nm.ToUpperInvariant() + "'S YARD";
                kv.Value.Text = txt;
            }
        }

        void ShowFlamingos()
        {
            for (int t = 0; t < 2; t++)
            {
                int up = CTeamLives(t);
                if (_livesLbl[t] is WorldText ll)
                    ll.Text = TeamRules.TeamNames[t] + " FLAMINGOS: " + up;   // (:2587-2588)
                for (int k = 0; k < _flamingos[t].Count; k++)
                    if (_flamingos[t][k] != null)
                        _flamingos[t][k].SetActive(k < up);
            }
        }

        /// <summary>team_line_tower_wars.gd:2263-2308 _c_creeps.</summary>
        void OnCreeps(byte[] data, int[] shots)
        {
            PacketsSeen++;
            _cnow = Now;
            bool draw = !Game.Roster.Dedicated;
            for (int j = 0; j < data.Length / 10; j++)
            {
                int o = j * 10;
                int id = data[o] | (data[o + 1] << 8);
                int kk = data[o + 2], hp = data[o + 3];
                var pos = new Vec3((short)(data[o + 4] | (data[o + 5] << 8)) / 20f, data[o + 8] / 20f, (short)(data[o + 6] | (data[o + 7] << 8)) / 20f);
                if (_gone.TryGetValue(id, out var gt) && _cnow - gt < 1.0)
                    continue;
                if (!_cv.TryGetValue(id, out var v))
                {
                    if (_sndReady && draw && T.Creeps[Math.Min(kk & 15, T.Creeps.Length - 1)].Boss)
                        TwSfx.Boss(pos, InMyYard(pos), "whistle");   // the HOA board walks in (P4-TW-29)
                    v = new PestVis { K = kk & 15, St = kk >> 4, Pos = pos };
                    if (draw)
                    {
                        var cd = T.Creeps[Math.Min(kk & 15, T.Creeps.Length - 1)];
                        float s = (float)(0.45 * (cd.Sc ?? 1.0));
                        var col = TeamColors[Math.Clamp(kk >> 4, 0, 1)].Lerp(new Rgba(0.5f, 0.45f, 0.4f), 0.5f);
                        v.Go = Build.Box(transform, V(s, s, s), pos + V(0, s * 0.5, 0), col, default, false);
                        v.Go.name = "Pest" + id;
                    }
                    _cv[id] = v;
                    PestsDrawn++;
                }
                else
                {
                    var dv = pos - v.Pos;
                    v.Vel = dv.Length() < 2.0f ? dv / (float)SnapT : Vec3.Zero;
                    if (dv.Length() >= 2.0f && v.Go != null)
                        v.Go.transform.position = pos.ToUnity();
                    v.Pos = pos;
                }
                v.Hp = hp;
            }
            ShotsSeen += shots.Length / 2;
            if (draw)
                ShotSounds(shots);
            _sndReady = true;
        }

        /// <summary>team_line_tower_wars.gd:2312-2328 _c_dead.</summary>
        void OnDead(int[] ids)
        {
            foreach (int x in ids)
            {
                int id = x & 0xFFFF;
                _gone[id] = Now;
                DeadSeen++;
                if (x >> 16 != 0)
                    LeaksSeen++;
                if (_cv.TryGetValue(id, out var v))
                {
                    if (!Game.Roster.Dedicated && x >> 16 == 0)
                    {
                        var at = (v.Go != null ? v.Go.transform.position.ToGd() : v.Pos) + new Vec3(0, 0.3f, 0);
                        TwSfx.PestDied(at, InMyYard(at));   // (a leak's alarm comes from the server, to the yard's owner)
                    }
                    if (v.Go != null)
                        Destroy(v.Go);
                    _cv.Remove(id);
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:2478-2515 _process: pests glide on their last velocity between packets.</summary>
        public override void ClientFrame(double dt)
        {
            base.ClientFrame(dt);
            HudTick(dt);   // (the HUD's view, TltwMode.Hud.cs)
            if (!Game.IsServer)
                Now += dt;
            foreach (var v in _cv.Values)
            {
                if (v.Go == null)
                    continue;
                var at = v.Go.transform.position;
                var want = v.Pos.ToUnity();
                var p = Vector3.MoveTowards(at, want, (float)(Math.Max(v.Vel.Length(), 1.0) * 1.5 * dt));
                v.Go.transform.position = new Vector3(p.x, want.y + v.Go.transform.localScale.y * 0.5f, p.z);
            }
        }
    }
}
