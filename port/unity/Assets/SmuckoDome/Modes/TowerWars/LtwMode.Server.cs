using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd, the server (P4-TW-32): the yards from the players (bots fill the rest; BOTS OFF: a yard per
    /// person), the race pick, the match step (Core LtwRules.Sim at 60 Hz: income, stock, research, construction, rush
    /// hour, the gate queues, pests walking, gadgets firing), the players' orders (TwReqMsg: build / upgrade / sell /
    /// research / send, each checked by the Core rules), the bots (Core, through <see cref="ITwBotBody"/> here), what goes
    /// out (grids when they change, the pests 10 a second, the shared state 4 a second, tells, announcements), the end and
    /// the results card.
    /// </summary>
    public sealed partial class LtwMode
    {
        /// <summary>Server: the match (null on a client).</summary>
        public LtwMatch? M;
        bool _botsOn = true;
        public bool Instant;
        public int SimMult = 1;
        double _netT, _csT;
        readonly HashSet<int> _synced = new HashSet<int>();
        /// <summary>Labs: the bytes of the last pest packet, and every byte this mode sent to one client (ltw_net).</summary>
        public int LastPacket;
        public long NetBytes;
        public int GridsSent;

        public override void ServerStart()
        {
            Scoring ??= new ModeScoring(this);
            _botsOn = BotsOn();
            int humans = Game.Roster.Players.Count;
            int n = MinLanes;
            switch (Lab)
            {
                case "ltw_load": n = MaxLanes; break;
                case "ltw_net": n = 8; break;
                case "ltw_bots8": n = 8; break;
                case "ltw_path": case "ltw_kill": case "ltw_send": case "ltw_econ": case "ltw_bots": case "ltw_build": case "ltw_branch": case "ltw_tiers":
                case "ltw_race_pick":
                    n = 4; break;
                case "ltw_races": n = Races.N; break;
            }
            n = Math.Clamp(Math.Max(n, humans), 2, MaxLanes);
            if (!_botsOn)
                n = Math.Clamp(humans, 2, MaxLanes);   // BOTS OFF: a yard per person; a spare one stays empty
            M = new LtwMatch { NLanes = n, IsBot = pid => pid > 0 && Game.Roster.IsBot((int)pid) };
            M.Rand = new SmuckoDome.Core.Rng.GodotGlobalRandom(Lab != "" ? 4242 : BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            M.Picking = WantsPick();
            M.PickT = Races.PickT;
            SetupLanes(n);
            Game.Net.ToAll(new LtwSetupMsg { N = n }, Delivery.Reliable);
            for (int i = 0; i < n; i++)
                M.Lanes.Add(NewLane(i));
            if (!M.Picking)
                foreach (var l in M.Lanes)
                    l.Race = BotsPickRaces() ? LtwRules.BotRace(M) : 0;
            BotsSetup();
            LabSetup();
        }

        /// <summary>line_tower_wars.gd:508-515 _wants_pick: a real match picks; labs don't (unless the pick lab).</summary>
        bool WantsPick() => Lab.StartsWith("ltw_race_pick", StringComparison.Ordinal) || Lab == "";

        /// <summary>line_tower_wars.gd:518-519 _bots_pick_races.</summary>
        bool BotsPickRaces() => Lab.StartsWith("ltw_bots", StringComparison.Ordinal) || Lab == "ltw_net" || Lab == "ltw_load" || Lab == "ltw_walk";

        /// <summary>line_tower_wars.gd:661-670 _new_lane: a bot's yard until somebody takes it.</summary>
        LtwLane NewLane(int i)
        {
            var kinds = new byte[G.Cols * G.Rows];
            var dist = G.ComputeDist(kinds);
            var l = new LtwLane
            {
                I = i, Pid = -(i + 1), Bot = true, Name = "Bot " + BotNames[i % BotNames.Length], Gold = StartGold * StartGoldX(), Inc = 0.0,
                Lives = StartLives, Alive = true, Kinds = kinds, Lvls = new byte[kinds.Length], Dist = dist, Nxt = G.ComputeNext(kinds, dist),
                Busy = new byte[kinds.Length], Race = M!.Picking ? -1 : 0,
            };
            foreach (var cd in T.Creeps)
            {
                l.Stock.Add(cd.Stock);
                l.StT.Add(0.0);
            }
            for (int k = 0; k < T.Towers.Count; k++)
            {
                l.Res.Add(0);
                l.ResT.Add(0.0);
            }
            return l;
        }

        /// <summary>line_tower_wars.gd:657-658 start_gold_x: RICH = x2.</summary>
        double StartGoldX() => Setting("gold") as string == "rich" ? 2.0 : 1.0;

        // ------------------------------------------------------------------ the people and the bots (server)

        /// <summary>line_tower_wars.gd:778-801 spawn_data: a human takes over the free bot yard farthest round the ring from
        /// every other human.</summary>
        public override SpawnData SpawnData(int pid)
        {
            var d = new SpawnData();
            if (M == null)
                return d;
            int li = LtwRules.LaneOfPid(M, pid);
            if (li < 0 && pid > 0)
            {
                LtwLane? best = null;
                int bd = -1;
                foreach (var l in M.Lanes)
                {
                    if (!(l.Bot && l.Alive))
                        continue;
                    int dd = M.NLanes;
                    foreach (var h in M.Lanes)
                        if (!h.Bot)
                        {
                            int g = Math.Abs(h.I - l.I);
                            dd = Math.Min(dd, Math.Min(g, M.NLanes - g));
                        }
                    if (dd > bd)
                    {
                        bd = dd;
                        best = l;
                    }
                }
                if (best != null)
                {
                    TakeLane(best, pid);
                    li = best.I;
                }
            }
            if (li >= 0)
                d.Values["hat"] = PlayerBody.ColorData(LaneColors[li % LaneColors.Length]);
            return d;
        }

        /// <summary>line_tower_wars.gd:804-825 _take_lane.</summary>
        void TakeLane(LtwLane l, long pid)
        {
            long old = l.Pid;
            if (Game.PlayersByPeer.TryGetValue((int)old, out var op) && op != null)
                Game.Despawn(op.Eid);
            Game.Inputs.Remove((int)old);
            l.Pid = pid;
            l.Bot = false;
            l.Name = PNameOf((int)pid);
            BotForget(l.I);
            M!.HadHumans = true;
            if (M.Picking)
            {
                l.Race = -1;   // (they pick their own)
                l.Rnd = false;
            }
            if (M.Clock > 1.0)
                Game.Announce(l.Name + " took over lot " + (l.I + 1));
        }

        /// <summary>line_tower_wars.gd:837-853 _lanes_tick: a person gone = a bot takes the yard; bots get a body.</summary>
        void LanesTick()
        {
            foreach (var l in M!.Lanes)
            {
                if (!l.Bot && !Game.PlayersByPeer.ContainsKey((int)l.Pid) && !Game.Roster.Players.ContainsKey((int)l.Pid))
                {
                    string was = l.Name;
                    l.Pid = -(l.I + 1) - 100 * (1 + (int)(M.Rand.Randi() % 50));
                    l.Bot = true;
                    l.Name = "Bot " + BotNames[l.I % BotNames.Length];
                    BotForget(l.I);
                    if (l.Alive)
                        Game.Announce(was + " left: " + l.Name + " takes over the lot");
                }
                if (l.Bot && l.Alive && _botsOn && !Game.PlayersByPeer.ContainsKey((int)l.Pid))
                {
                    var pos = W(l.I, new Vec2((float)M.Rand.RandfRange(-2, 2), (float)(G.HalfL + 1.4)), 1.2);
                    var c = LaneColors[l.I % LaneColors.Length];
                    ((GameSession)Game).SpawnAt("player", pos, Quat.Identity, new GdDict<string, object?>
                    {
                        ["peer"] = l.Pid, ["name"] = l.Name, ["color"] = PlayerBody.ColorData(c.Lerp(new Rgba(1, 1, 1), 0.3f)), ["hat"] = PlayerBody.ColorData(c),
                    });
                }
            }
        }

        /// <summary>line_tower_wars.gd:856-868 _sync_tick: a peer that got here late gets the yard count and every grid.</summary>
        void SyncTick()
        {
            int my = Game.Net.MyId;
            foreach (var kv in Game.PlayersByPeer)
            {
                int pid = kv.Key;
                if (pid <= 0 || pid == my || _synced.Contains(pid) || Game.Roster.IsBot(pid) && !Game.Roster.Players.ContainsKey(pid))
                    continue;
                _synced.Add(pid);
                Game.Net.ToPeer(pid, new LtwSetupMsg { N = NLanes }, Delivery.Reliable);
                foreach (var l in M!.Lanes)
                    Game.Net.ToPeer(pid, GridMsg(l), Delivery.Reliable);
            }
            _synced.RemoveWhere(p => !Game.Roster.Players.ContainsKey(p));
        }

        /// <summary>line_tower_wars.gd:1584-1587 _mask_tick: people's {grab} and {use} are the cursor's here.</summary>
        void MaskTick()
        {
            foreach (var p in Players())
                if (p.PeerId > 0 && !Game.Roster.IsBot(p.PeerId) && p is PlayerBody pb)
                    pb.ButtonMask = ~(2 | 8);
        }


        // ------------------------------------------------------------------ the step (server; line_tower_wars.gd:1905-1935)

        public override void ServerTick(double dt)
        {
            if (M == null)
                return;
            Now += dt;
            if (Lab.StartsWith("ltw", StringComparison.Ordinal))
                LabTick(dt);
            LanesTick();
            SyncTick();
            MaskTick();
            if (M.Picking)
                LtwRules.PickTick(M, dt);
            else
                for (int s = 0; s < SimMult; s++)
                    LtwRules.Sim(M, dt);
            Drain();
            _netT -= dt;
            if (_netT <= 0.0)
            {
                _netT = NetT;
                SendCreeps();
            }
            _csT -= dt;
            if (_csT <= 0.0)
            {
                _csT = 0.25;
                var st = SharedState();
                CountNet(st);
                Game.Net.ToAll(st, Delivery.Unreliable);
            }
            LtwRules.CheckEnd(M);
            TimeLeft = M.TimeLeft;
        }

        /// <summary>What the Core logged this step, done: changed grids out, tells to their players, announcements.</summary>
        void Drain()
        {
            if (M!.GridLog.Count > 0)
            {
                var seen = new HashSet<int>();
                foreach (var (i, _) in M.GridLog)
                    if (seen.Add(i))
                    {
                        var g = GridMsg(M.Lanes[i]);
                        CountNet(g);
                        GridsSent++;
                        Game.Net.ToAll(g, Delivery.Reliable);
                    }
                M.GridLog.Clear();
            }
            foreach (var (pid, text) in M.Tells)
                Tell(pid, text);
            M.Tells.Clear();
            foreach (var s in M.Said)
                Game.Announce(s);
            M.Said.Clear();
        }

        LtwGridMsg GridMsg(LtwLane l) => new LtwGridMsg { I = l.I, Kinds = (byte[])l.Kinds.Clone(), Lvls = LtwRules.LvlBytes(l) };

        void CountNet(SmuckoDome.Core.Net.INetMessage m)
        {
            if (Lab != "ltw_net")
                return;
            var w = new NetWriter();
            m.Write(w);
            NetBytes += w.ToSegment().Count;
        }

        public override bool IsOver()
        {
            if (Lab.StartsWith("ltw", StringComparison.Ordinal) && !LabDone)
                return false;
            return M != null && M.Winner >= 0;
        }

        // ------------------------------------------------------------------ orders (server; line_tower_wars.gd:3170-3246)

        public override string SrvPick(int pid, int r) => M == null ? "no pick" : LtwRules.SrvPick(M, pid, r);

        public override string SrvReq(int pid, int a, int arg)
        {
            if (M == null)
                return "no yard";
            int li = LtwRules.LaneOfPid(M, pid);
            if (li < 0 || !M.Lanes[li].Alive)
                return "no yard";
            if (!RateOk(pid))
                return "slow down";
            var l = M.Lanes[li];
            string why;
            int slot1 = a - ABuild;
            int nc = G.Cols * G.Rows;
            if (slot1 >= 1 && slot1 <= Races.Slots)
                why = arg >= 0 && arg < nc ? LtwRules.Build(M, li, arg, CardKind(li, slot1)) : "not on the lawn";
            else if (a == AUpgrade)
            {
                int c = arg % nc;
                why = l.Towers.ContainsKey(c) ? LtwRules.Upgrade(M, li, c, arg / nc) : "nothing there";
            }
            else if (a > AResearch && a <= AResearch + Races.Slots)
                why = LtwRules.Research(M, li, CardKind(li, a - AResearch));
            else if (a == ASell)
            {
                why = "";
                if (l.Towers.ContainsKey(arg))
                    LtwRules.Sell(M, li, arg);
                else
                    why = "nothing there";
            }
            else if (a >= ASend && a < ASend + T.TierN)
                why = LtwRules.Send(M, li, a - ASend + T.TierN * Math.Clamp(arg, 0, 2));   // arg = the tier tab
            else
                why = "?";
            if (why != "")
                Tell(pid, why);
            Drain();
            return why;
        }

        public override string SrvReqMany(int pid, int a, int[] cells)
        {
            if (M == null || (a != AUpgrade && a != ASell))
                return "?";
            int li = LtwRules.LaneOfPid(M, pid);
            if (li < 0 || !M.Lanes[li].Alive || cells.Length == 0)
                return "no yard";
            string first = SrvReq(pid, a, cells[0]);
            if (first == "slow down" || first == "no yard")
                return first;
            var l = M.Lanes[li];
            int nc = G.Cols * G.Rows;
            int n = Math.Min(cells.Length, ManyMax);
            int done = first == "" ? 1 : 0;
            string why = first;
            for (int j = 1; j < n; j++)
            {
                int arg = cells[j];
                int c = arg % nc;
                if (arg < 0 || !l.Towers.ContainsKey(c))
                    continue;
                string w = "";
                if (a == AUpgrade)
                    w = LtwRules.Upgrade(M, li, c, arg / nc);
                else
                    LtwRules.Sell(M, li, c);
                if (w == "")
                    done++;
                else if (why == "")
                    why = w;
            }
            if (a == AUpgrade && done > 0 && done < n)
                Tell(pid, done + " of " + n + " upgrading (" + why + ")");
            Drain();
            return done > 0 ? "" : why;
        }

        /// <summary>line_tower_wars.gd:733-734 card_kind: the card's build slot (1-5) for yard li: the kind of its race.</summary>
        int CardKind(int li, int slot1) => LtwRules.KindFor(Math.Clamp(M!.Lanes[li].Race, 0, Races.N - 1), slot1 - 1);

        // ------------------------------------------------------------------ what goes out (line_tower_wars.gd:2019-2106)

        /// <summary>line_tower_wars.gd:2019-2049 _send_creeps: 10 bytes a pest, then the shots.</summary>
        void SendCreeps()
        {
            var m = M!;
            int n = m.Creeps.Count;
            var buf = new byte[2 + n * 10 + 2 + m.Shots.Count];
            Put16(buf, 0, n);
            int o = 2;
            foreach (var d in m.Creeps.Values())
            {
                Put16(buf, o, d.Id);
                buf[o + 2] = (byte)d.Lane;
                buf[o + 3] = (byte)d.K;
                Put16(buf, o + 4, (int)(d.X * 100.0));
                Put16(buf, o + 6, (int)(d.Z * 100.0));
                buf[o + 8] = (byte)Math.Clamp((int)(d.Hp / d.Max * 255.0), 1, 255);
                buf[o + 9] = (byte)((d.SlowT > 0.0 ? 1 : 0) | (d.Hop > 0.0 ? 2 : 0));
                o += 10;
            }
            Put16(buf, o, m.NShots);
            o += 2;
            for (int k = 0; k < m.Shots.Count; k++)
                buf[o + k] = m.Shots[k];
            m.Shots.Clear();
            m.NShots = 0;
            LastPacket = buf.Length;
            var msg = new LtwCreepsMsg { Buf = buf };
            CountNet(msg);
            Game.Net.ToAll(msg, Delivery.Unreliable);
        }

        static void Put16(byte[] b, int o, int v)
        {
            b[o] = (byte)(v & 0xff);
            b[o + 1] = (byte)((v >> 8) & 0xff);
        }

        /// <summary>line_tower_wars.gd:2055-2061 _res_left.</summary>
        static int ResLeft(LtwLane l, int s)
        {
            int k = LtwRules.KindFor(Math.Max(0, l.Race), s);
            return l.Res[k] == 1 ? (int)Math.Ceiling(l.ResT[k]) : 0;
        }

        /// <summary>line_tower_wars.gd:2064-2067 _race_shown: -1 = not picked yet, RANDOM hidden while picking.</summary>
        int RaceShown(LtwLane l) => l.Race < 0 ? -1 : (M!.Picking && l.Rnd ? Races.Random : l.Race);

        /// <summary>line_tower_wars.gd:2070-2106 _shared_state.</summary>
        public LtwStateMsg SharedState()
        {
            var m = M!;
            int nk = T.Creeps.Length;
            var st = new LtwStateMsg { N = NLanes, It = (int)Math.Ceiling(m.IncomeT), El = (int)m.Clock, Rush = m.Clock >= T.RushAt, Pick = m.Picking ? (int)Math.Ceiling(m.PickT) : -1 };
            var coming = new int[m.Lanes.Count, nk];
            foreach (var l in m.Lanes)
            {
                foreach (var e in l.Queue)
                    coming[l.I, e.K]++;
                foreach (var e in l.Rq)
                    coming[l.I, e.K]++;
            }
            foreach (var d in m.Creeps.Values())
                coming[d.Lane, d.K]++;
            foreach (var l in m.Lanes)
            {
                var pk = new List<byte>();
                for (int k = 0; k < nk; k++)
                    pk.Add((byte)Math.Clamp(l.Stock[k], 0, 255));
                for (int k = 0; k < nk; k++)
                    pk.Add((byte)Math.Clamp((int)(l.StT[k] / T.Creeps[k].Rs * 100.0), 0, 100));
                for (int s = 0; s < Races.Slots; s++)
                    pk.Add((byte)l.Res[LtwRules.KindFor(Math.Max(0, l.Race), s)]);
                for (int s = 0; s < Races.Slots; s++)
                    pk.Add((byte)Math.Clamp(ResLeft(l, s), 0, 255));
                pk.Add((byte)Math.Min(l.Towers.Count, 255));
                pk.Add((byte)(RaceShown(l) + 1));
                var cb = new byte[nk];
                for (int k = 0; k < nk; k++)
                    cb[k] = (byte)Math.Min(coming[l.I, k], 255);
                st.L.Add(new LtwRow
                {
                    Pid = l.Pid, Name = l.Name, Lives = l.Lives, Alive = l.Alive, Gold = (long)l.Gold, Income = (long)(T.BaseIncome + l.Inc + l.Tgold),
                    Target = LtwRules.TargetOf(m, l.I), PathLen10 = (int)(G.PathLen(l.Dist) * 10.0), Pk = pk.ToArray(), Coming = cb,
                });
            }
            return st;
        }

        // ------------------------------------------------------------------ results (line_tower_wars.gd:2152-2195)

        public override string ResultsText()
        {
            var m = M;
            if (m == null)
                return "";
            var lines = new List<string>();
            if (m.Winner >= 0)
            {
                var w = m.Lanes[m.Winner];
                lines.Add(GdFormat.F("%s WINS! (%s, %d lives left)", w.Name, m.OverWhy, w.Lives));
                if (!w.Bot)
                    NoteAll(new[] { (int)w.Pid }, "Line Tower Wars win");
            }
            var order = new List<int>();
            if (m.Winner >= 0)
                order.Add(m.Winner);
            var rest = LtwRules.AliveLanes(m);
            rest.Remove(m.Winner);
            rest.Sort((a, b) => m.Lanes[b].Lives.CompareTo(m.Lanes[a].Lives));
            order.AddRange(rest);
            var outs = new List<int>(m.OutOrder);
            outs.Reverse();
            order.AddRange(outs);
            var place = new List<string>();
            for (int j = 0; j < order.Count; j++)
            {
                var l = m.Lanes[order[j]];
                place.Add(GdFormat.F("%d. %s  (%s, %s, income %d)", j + 1, l.Name, Races.RaceInfos[Math.Clamp(l.Race, 0, Races.N - 1)].Name,
                    l.Alive ? l.Lives + " lives" : "overrun", (long)(T.BaseIncome + l.Inc)));
            }
            lines.Add(string.Join("  ", place));
            lines.Add("");
            var inc = new GdDict<int, double>();
            var maze = new GdDict<int, double>();
            foreach (var l in m.Lanes)
                if (!l.Bot)
                {
                    inc[(int)l.Pid] = T.BaseIncome + l.Inc;
                    maze[(int)l.Pid] = G.PathLen(l.Dist);
                }
            Award(lines, inc, "Tycoon: %s (income %d)");
            Award(lines, Humans(m.Kills), "Exterminator: %s (%d pests)");
            Award(lines, Humans(m.LeaksCaused), "Worst neighbor: %s (%d lives taken)");
            Award(lines, maze, "Architect: %s (a %d-tile maze)");
            Award(lines, Humans(m.LivesLost), "Leaky: %s (%d pests got in)", AwardKind.Shame);
            return string.Join("\n", lines);
        }

        static GdDict<int, double> Humans(GdDict<long, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                if (kv.Key > 0)
                    o[(int)kv.Key] = kv.Value;
            return o;
        }
    }
}
