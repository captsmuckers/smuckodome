using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// team_line_tower_wars.gd, the server (P4-TW-37 / 38 server half): the yards (team_size a side; a human takes a bot's
    /// yard on the team with fewer humans; full = a new pair of yards opens), closed yards' fence and sign, the race pick
    /// and the match step (Core TltwRules.Step: waves, income, stock, research, construction, pests, towers, BLOCK PARTY,
    /// the winner), {slap} on pests (the step's InteractTick), the orders (build / upgrade / sell in any yard of your team,
    /// research, sends from the yard you stand in, the HOA board), tower props from the Core's log, the pest stream and
    /// deaths, the per-peer state, the results.
    /// </summary>
    public sealed partial class TltwMode
    {
        public TltwMatch? M;
        bool _botsOn = true;
        double _snapT, _csT, _netClk;
        public bool Instant;
        readonly GdDict<long, int> _eids = new GdDict<long, int>();            // Core tower eid -> the prop entity
        readonly GdDict<int, int> _prevB = new GdDict<int, int>();
        readonly GdDict<int, double> _slapCd = new GdDict<int, double>();
        readonly GdDict<int, (int Hash, double At)> _textSent = new GdDict<int, (int, double)>();
        /// <summary>Labs: bytes sent to one client (tltw_net), the biggest state and pest packets.</summary>
        public long NetBytes;
        public int StateMaxSeen, SnapMax, PropsSpawned;

        public override void ServerStart()
        {
            _botsOn = BotsOn();
            int humans = Game.Roster.Players.Count;
            switch (Lab)
            {
                case "tltw_6v6": TeamSize = G.MaxLanes; break;
                case "tltw_races": case "tltw_show": TeamSize = 5; break;
            }
            TeamSize = TltwSetup.TeamSize(TeamSize, humans, _botsOn);
            var rand = new SmuckoDome.Core.Rng.GodotGlobalRandom(Lab != "" ? 4242 : BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            M = TltwSetup.NewMatch(TeamSize, rand, WantsPick(), BotsPickRaces(), StartGoldX());
            M.IsBot = BotClient;   // (team_line_tower_wars.gd Net.is_bot: --bot clients)
            M.SfxTo = (ev, pid) => Game.Sfx(ev, System.Numerics.Vector3.Zero, 0.8, 1.0, (int)pid);   // (P4-TW-29: the leak alarm, the gift's till)
            M.InteractTick = InteractTick;
            for (int L = 0; L < 2 * G.MaxLanes; L++)
            {
                if (M.Slots[L] is TltwSlot s)
                    Teams[(int)s.Pid] = L / G.MaxLanes;
                else
                    CloseLane(L);
            }
            BotsSetup();
            LabSetup();
        }

        bool WantsPick() => Lab.StartsWith("tltw_race_pick", StringComparison.Ordinal) || Lab == "";
        bool BotsPickRaces() => Lab == "tltw_3v3" || Lab == "tltw_6v6" || Lab == "tltw_net" || Lab == "tltw_match";
        double StartGoldX() => TltwSetup.StartGoldX(Setting("gold") as string ?? "normal");

        /// <summary>team_line_tower_wars.gd:718-733 _close_lane: a fence across the patio and a FOR SALE sign.</summary>
        void CloseLane(int L)
        {
            double lx = G.LaneX(L);
            var gs = (GameSession)Game;
            var f = gs.SpawnAt("prop", V(lx, 0.6, G.GridBot + 4.2), Quat.Identity, new GdDict<string, object?>
            {
                ["size"] = L3(G.Pitch - 0.6, 1.2, 0.25), ["color"] = PlayerBody.ColorData(new Rgba(0.92f, 0.92f, 0.88f)), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
            });
            var s = gs.SpawnAt("prop", V(lx, 1.7, G.GridBot + 3.9), Quat.Identity, new GdDict<string, object?>
            {
                ["size"] = L3(2.4, 1.0, 0.08), ["color"] = PlayerBody.ColorData(new Rgba(0.85f, 0.15f, 0.12f)), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["name"] = "",
            });
            M!.ClosedProps[L].Clear();
            if (f != null) M.ClosedProps[L].Add(f.Eid);
            if (s != null) M.ClosedProps[L].Add(s.Eid);
        }

        // ------------------------------------------------------------------ people and bots (Core TltwRules.Slots)

        /// <summary>The engine's side into the match before a Core slots call: who is connected (join order), which pids
        /// have a body, the bots switch, STARTING GOLD, the mode's teams, the bots' brains.</summary>
        void SlotsIn()
        {
            var m = M!;
            m.Players.Clear();
            foreach (var kv in Game.Roster.Players)
                m.Players.Add(kv.Key);
            m.BodiesUp.Clear();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid)
                    m.BodiesUp.Add(kv.Key);
            m.BotsOn = _botsOn;
            m.GoldX = StartGoldX();
            m.Forget = Bots != null ? Bots.Forget : null;
            m.Teams.Clear();
            foreach (var kv in Teams)
                m.Teams[kv.Key] = kv.Value;
            _propsAt = m.Props.Count;
            _pidsBefore = new long[m.Slots.Length];
            for (int L = 0; L < m.Slots.Length; L++)
                _pidsBefore[L] = m.Slots[L]?.Pid ?? 0;
        }

        int _propsAt;
        long[] _pidsBefore = Array.Empty<long>();

        /// <summary>After a Core slots call: the teams back, a taken bot's body and inputs gone, an opened yard's fence and
        /// sign despawned (the Core logs them as "despawn" props: real entity ids, not tower ids), bot bodies spawned.</summary>
        void SlotsOut()
        {
            var m = M!;
            Teams.Clear();
            foreach (var kv in m.Teams)
                Teams[(int)kv.Key] = kv.Value;
            TeamSize = m.TeamSize;
            for (int i = m.Props.Count - 1; i >= _propsAt; i--)
                if ((string)m.Props[i][0] == "despawn")
                {
                    Game.Despawn((int)Convert.ToInt64(m.Props[i][1]));
                    m.Props.RemoveAt(i);
                }
            for (int L = 0; L < m.Slots.Length && L < _pidsBefore.Length; L++)
            {
                var s = m.Slots[L];
                long old = _pidsBefore[L];
                if (s == null || old >= 0 || s.Pid == old)
                    continue;
                if (!s.Bot)   // (a person took this bot's yard: the bot's body and inputs go)
                {
                    if (Game.PlayersByPeer.TryGetValue((int)old, out var op) && op != null)
                        Game.Despawn(op.Eid);
                    Game.Inputs.Remove((int)old);
                    if (!m.Picking && m.Clock <= 0.0 && Lab != "" && !BotsPickRaces())
                        s.Race = 0;   // (labs: a human yard is BACKYARD)
                }
            }
            foreach (var pid in m.Bodies)
            {
                var s = TltwRules.SlotOfPid(m, pid);
                if (s == null || Game.PlayersByPeer.ContainsKey((int)pid))
                    continue;
                int t = s.L / G.MaxLanes;
                var pos = V(G.LaneX(s.L) + m.Rand.RandfRange(-3, 3), 1.2, PatioZ + 1.4);
                ((GameSession)Game).SpawnAt("player", pos, Quat.Identity, new GdDict<string, object?>
                {
                    ["peer"] = s.Pid, ["name"] = "Bot " + s.Name, ["color"] = PlayerBody.ColorData(TeamColors[t].Lerp(new Rgba(1, 1, 1), 0.4f)),
                    ["team"] = (long)t, ["hat"] = PlayerBody.ColorData(TeamColors[t]),
                });
            }
            m.Bodies.Clear();
        }

        /// <summary>team_line_tower_wars.gd:747-769 spawn_data (Core TltwRules.SpawnData).</summary>
        public override SpawnData SpawnData(int pid)
        {
            var d = new SpawnData();
            if (M == null)
                return d;
            SlotsIn();
            // (mode.pname_of: TltwRules.PnameOf reads M.Names, which nothing filled, so every person's yard read SOMEONE'S)
            if (pid > 0)
                M.Names[pid] = PNameOf(pid);
            int tt = TltwRules.SpawnData(M, pid);
            SlotsOut();
            d.Values["team"] = (long)tt;
            d.Values["hat"] = PlayerBody.ColorData(TeamColors[tt]);
            return d;
        }

        /// <summary>team_line_tower_wars.gd:824-843 _slots_tick (Core TltwRules.SlotsTick), before each step.</summary>
        void SlotsTick()
        {
            SlotsIn();
            TltwRules.SlotsTick(M!);
            SlotsOut();
        }

        /// <summary>team_line_tower_wars.gd:1808-1834 _interact_tick / _slap_creeps: {slap} knocks a pest in your team's
        /// lots (12 damage, the bounty is yours); people's {grab} and {use} are the cursor's.</summary>
        void InteractTick(double dt)
        {
            var m = M!;
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (pid > 0 && !BotClient(pid) && p is PlayerBody pm)
                    pm.ButtonMask = ~(2 | 8);
                int b = Game.Inputs.TryGetValue(pid, out var f) ? (int)f.Held : 0;
                int pressed = b & ~_prevB.Get(pid, 0);
                _prevB[pid] = b;
                _slapCd[pid] = _slapCd.Get(pid, 0.0) - dt;
                if (p is PlayerBody pb && (pb.Knocked > 0.0 || pb.GrabTarget != null))
                    continue;
                if ((pressed & 4) != 0 && _slapCd[pid] <= 0.0)
                {
                    _slapCd[pid] = 0.45;
                    int t = Teams.Get(pid, -1);
                    var aim = p is PlayerBody ab ? ab.Facing : new Vec3(0, 0, -1);
                    aim.Y = 0;
                    if (aim.LengthSquared() > 1e-6f)
                        aim = Vec3.Normalize(aim);
                    var at = p.Position + aim * 0.8f;
                    foreach (var cr in new List<TltwCreep>(m.Creeps.Values()))
                        if (cr.L / G.MaxLanes == t && cr.Y <= 1.6 && new Vec2((float)(cr.X - at.X), (float)(cr.Z - at.Z)).Length() < 1.0f)
                            TltwRules.Hurt(m, cr, 12.0, pid);
                }
            }
        }

        // ------------------------------------------------------------------ the step

        /// <summary>Labs (tltw_6v6, team_line_tower_wars.gd:2127-2133 server_tick): the mode's server tick, timed.</summary>
        public double LabTickMs, LabMaxMs;
        public long LabTicks;

        public override void ServerTick(double dt)
        {
            if (Lab != "tltw_6v6")
            {
                ServerStep(dt);
                return;
            }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            ServerStep(dt);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            LabTickMs += ms;
            LabMaxMs = Math.Max(LabMaxMs, ms);
        }

        void ServerStep(double dt)
        {
            if (M == null)
                return;
            Now += dt;
            if (Lab.StartsWith("tltw", StringComparison.Ordinal))
                LabTick(dt);
            SlotsTick();
            TltwRules.Step(M, dt);
            TimeLeft = M.TimeLeft;
            Drain();
            if (M.Picking)
            {
                _csT -= dt;
                if (_csT <= 0.0)
                {
                    _csT = 0.25;
                    SendState();
                }
                return;
            }
            _snapT -= dt;
            if (_snapT <= 0.0)
            {
                _snapT = SnapT;
                SendCreeps();
            }
            _netClk += dt;
            _csT -= dt;
            if (_csT <= 0.0)
            {
                _csT = 0.25;
                SendState();
            }
        }

        /// <summary>The Core's logs: tower props spawned / despawned, announcements, tells.</summary>
        void Drain()
        {
            var m = M!;
            var gs = (GameSession)Game;
            foreach (var e in m.Props)
            {
                long ceid = Convert.ToInt64(e[1]);
                if ((string)e[0] == "spawn")
                {
                    int L = Convert.ToInt32(e[2]), ci = Convert.ToInt32(e[3]), k = Convert.ToInt32(e[4]), lvl = Convert.ToInt32(e[5]), owner = Convert.ToInt32(e[6]), busy = Convert.ToInt32(e[7]);
                    int t = L / G.MaxLanes;
                    float h = busy == 1 ? 0.3f : 0.5f + 0.25f * Math.Min(lvl, 5);
                    var col = busy == 1 ? new Rgba(0.55f, 0.45f, 0.3f) : KindCol(k).Lerp(TeamColors[t], 0.15f);
                    var ent = gs.SpawnAt("prop", CellPos(L, ci, h * 0.5), Quat.Identity, new GdDict<string, object?>
                    {
                        ["size"] = L3(G.Cell * 0.7, h, G.Cell * 0.7), ["color"] = PlayerBody.ColorData(col), ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 50.0, ["name"] = "",
                        ["tw"] = new List<object?> { (long)L, (long)ci, (long)k, (long)lvl, (long)owner, (long)busy },
                    });
                    if (ent != null)
                    {
                        _eids[ceid] = ent.Eid;
                        PropsSpawned++;
                    }
                }
                else if (_eids.TryGetValue(ceid, out var eid))
                {
                    Game.Despawn(eid);
                    _eids.Remove(ceid);
                }
            }
            m.Props.Clear();
            foreach (var (pid, text) in m.Tells)
                Tell(pid, text);
            m.Tells.Clear();
            foreach (var s in m.Said)
                Game.Announce(s);
            m.Said.Clear();
        }

        static List<object?> L3(double x, double y, double z) => new List<object?> { x, y, z };

        static Rgba KindCol(int k)
        {
            if (k <= 0)
                return new Rgba(0.6f, 0.6f, 0.6f);
            int r = TltwRules.RaceOfKind(k), s = TltwRules.SlotOf(k);
            return Races.RaceInfos[Math.Clamp(r, 0, Races.N - 1)].Col.Lerp(new Rgba(1, 1, 1), 0.12f * s);
        }

        public override bool IsOver()
        {
            if (Lab.StartsWith("tltw", StringComparison.Ordinal) && !LabDone)
                return false;
            return M != null && TltwRules.IsOver(M);
        }

        // ------------------------------------------------------------------ orders (team_line_tower_wars.gd:2954-3131)

        public override string SrvPick(int pid, int r) => M == null ? "no pick" : TltwRules.SrvPick(M, pid, r);

        /// <summary>team_line_tower_wars.gd:3061-3066 _send_from: the team yard you stand in, else your own.</summary>
        int SendFrom(TltwSlot s, Vec3 pos)
        {
            int L = G.LaneAt(pos.X);
            return L >= 0 && L / G.MaxLanes == s.L / G.MaxLanes && M!.Slots[L] != null ? L : s.L;
        }

        public override string SrvReq(int pid, int a, int arg)
        {
            var m = M;
            if (m == null)
                return "no alley";
            var s = TltwRules.SlotOfPid(m, pid);
            if (s == null)
                return "no alley";
            if (!RateOk(pid))
                return "slow down";
            int t = s.L / G.MaxLanes;
            string why;
            int nk = 2 * G.MaxLanes * G.N;
            int k = a - ABuild >= 0 && a - ABuild < Races.Slots ? TltwRules.KindFor(Math.Max(0, s.Race), a - ABuild) : -1;
            if (k >= 0)
            {
                int L = arg / G.N;
                if (arg < 0 || L >= m.Slots.Length)
                    why = "not in an alley";
                else
                {
                    why = TltwRules.Build(m, s, L, arg % G.N, k);
                    if (why == "")
                        s.Kit = k;
                }
            }
            else if (a == AUpgrade)
            {
                int key = arg % nk;
                why = m.Towers.ContainsKey(key) ? TltwRules.Upgrade(m, s, key, arg / nk) : "nothing there";
            }
            else if (a >= AResearch && a < AResearch + Races.Slots)
            {
                int rk = TltwRules.KindFor(Math.Max(0, s.Race), a - AResearch);
                why = rk >= 0 ? TltwRules.Research(m, s, rk) : "?";
            }
            else if (a == ASell)
                why = SellWhy(s, arg);
            else if (a >= ASend && a < ASend + T.TierN)
            {
                var pos = Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null ? p.Position : V(G.LaneX(s.L), 0, PatioZ);
                why = TltwRules.Send(m, s, SendFrom(s, pos), a - ASend + T.TierN * Math.Clamp(arg, 0, TltwSetup.Tiers - 1));
            }
            else if (a >= AHoa && a < AHoa + 4)
                why = TltwRules.Hoa(m, s, t, a - AHoa);
            else
                why = "?";
            if (why != "")
                Tell(pid, why);
            Drain();
            return why;
        }

        string SellWhy(TltwSlot s, int key)
        {
            var m = M!;
            if (!m.Towers.TryGetValue(key, out var tw))
                return "nothing there";
            bool busy = TltwRules.IsBusy(tw);
            if (busy && (tw.Ps ?? tw.Os) != s.L)
                return "only whoever paid can cancel it";
            if (!busy && tw.Os != s.L)
                return "only whoever built it can sell it";
            TltwRules.Sell(m, s, key);
            return "";
        }

        public override string SrvReqMany(int pid, int a, int[] keys)
        {
            var m = M;
            if (m == null || (a != AUpgrade && a != ASell) || keys.Length == 0)
                return "?";
            string first = SrvReq(pid, a, keys[0]);
            if (first == "slow down" || first == "no alley")
                return first;
            var s = TltwRules.SlotOfPid(m, pid);
            if (s == null)
                return "no alley";
            int nk = 2 * G.MaxLanes * G.N;
            int n = Math.Min(keys.Length, ManyMax);
            int done = first == "" ? 1 : 0;
            string why = first;
            for (int j = 1; j < n; j++)
            {
                int arg = keys[j];
                int key = arg % nk;
                if (arg < 0 || !m.Towers.ContainsKey(key))
                    continue;
                string w = a == AUpgrade ? TltwRules.Upgrade(m, s, key, arg / nk) : SellWhy(s, key);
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

        // ------------------------------------------------------------------ what goes out (team_line_tower_wars.gd:2209-2259, 3769-3884)

        void CountNet(INetMessage msg, bool lab = true)
        {
            if (Lab != "tltw_net" && Lab != "tltw_6v6")
                return;
            var w = new NetWriter();
            msg.Write(w);
            NetBytes += w.ToSegment().Count;
        }

        static int Bytes(INetMessage msg)
        {
            var w = new NetWriter();
            msg.Write(w);
            return w.ToSegment().Count;
        }

        /// <summary>team_line_tower_wars.gd:2209-2259 _send_creeps: chunks of 10-byte pests (the first carries the shots), then
        /// the deaths.</summary>
        void SendCreeps()
        {
            var m = M!;
            var ids = new List<int>(m.Creeps.Keys());
            int i = 0;
            bool first = true;
            while (i < ids.Count || first)
            {
                int room = StateMax - 100 - (first ? m.Shots.Count * 4 : 0);
                int n = Math.Min(Math.Max(30, room / 10), ids.Count - i);
                var data = new byte[n * 10];
                for (int j = 0; j < n; j++)
                {
                    var cr = m.Creeps[ids[i + j]];
                    int o = j * 10;
                    Put16(data, o, cr.Id);
                    data[o + 2] = (byte)(cr.K | (cr.St << 4));
                    data[o + 3] = (byte)Math.Clamp((int)(cr.Hp / cr.Mx * 255.0), 1, 255);
                    Put16(data, o + 4, (int)Math.Round(cr.X * 20.0));
                    Put16(data, o + 6, (int)Math.Round(cr.Z * 20.0));
                    data[o + 8] = (byte)Math.Clamp((int)(cr.Y * 20.0), 0, 255);
                    data[o + 9] = (byte)(cr.SlowT > 0.0 ? 1 : 0);
                }
                var msg = new TltwCreepsMsg { Data = data, Shots = first ? m.Shots.ToArray() : Array.Empty<int>() };
                CountNet(msg);
                SnapMax = Math.Max(SnapMax, Bytes(msg));
                Game.Net.ToAll(msg, Delivery.Unreliable);
                first = false;
                i += n;
                if (n == 0)
                    break;
            }
            if (m.Dead.Count > 0)
            {
                var dm = new TltwDeadMsg { Ids = m.Dead.ToArray() };
                CountNet(dm);
                Game.Net.ToAll(dm, Delivery.Reliable);
            }
            m.Shots.Clear();
            m.Dead.Clear();
        }

        static void Put16(byte[] b, int o, int v)
        {
            b[o] = (byte)(v & 0xff);
            b[o + 1] = (byte)((v >> 8) & 0xff);
        }

        /// <summary>team_line_tower_wars.gd:3769-3822 _client_state + 3864-3884 _peer_state: one peer's packet.</summary>
        TltwStateMsg PeerState(long pid)
        {
            var m = M!;
            var st = new TltwStateMsg
            {
                Ts = m.TeamSize, IncT = (int)Math.Ceiling(m.IncT), PartyUnl = Math.Max(0, (int)Math.Ceiling(T.PartyAtUnlock / m.Pace - m.Clock)),
                WaveT = (int)Math.Ceiling(m.WaveT), WaveN = m.WaveN + 1, Party = m.Party, El = (int)(m.Clock * m.Pace), Pick = m.Picking ? (int)Math.Ceiling(m.PickT) : -1,
            };
            var ln = new List<int>();
            for (int L = 0; L < m.Slots.Length; L++)
            {
                var s = m.Slots[L];
                if (s == null)
                    continue;
                TltwRules.StockInit(s);
                TltwRules.ResInit(s);
                long inc = (long)(s.Inc * (m.Party ? 1.5 : 1.0));
                ln.AddRange(new[] { L, (int)s.Pid, m.LaneN[L], m.LaneQ[L].Count | ((TltwRules.RaceShown(m, s) + 1) << 20), (int)inc });
                if (s.Pid == pid)
                {
                    st.HasMe = true;
                    st.MeGold = (long)s.Gold;
                    st.MeInc = inc;
                    st.MeKit = s.Kit;
                    st.MeL = L;
                    st.MeRace = s.Race;
                    int nk = T.Creeps.Length;
                    st.MeStock = new byte[nk];
                    st.MeRefill = new byte[nk];
                    for (int k = 0; k < nk; k++)
                    {
                        st.MeStock[k] = (byte)Math.Clamp(s.Stock![k], 0, 255);
                        st.MeRefill[k] = (byte)Math.Clamp((int)(s.StT![k] / T.Creeps[k].Rs * 100.0), 0, 255);
                    }
                    st.MeRes = new byte[Races.Slots];
                    st.MeResLeft = new int[Races.Slots];
                    for (int j = 0; j < Races.Slots; j++)
                    {
                        int kk = TltwRules.KindFor(Math.Max(0, s.Race), j);
                        st.MeRes[j] = (byte)(kk >= 0 ? s.Res![kk] : 0);
                        st.MeResLeft[j] = kk >= 0 && s.Res![kk] == 1 ? (int)Math.Ceiling(s.ResT![kk] / m.Pace) : 0;
                    }
                }
            }
            st.Ln = ln.ToArray();
            var tm = new List<int>();
            for (int t = 0; t < 2; t++)
            {
                long inc = 0, cn = 0;
                for (int L = t * G.MaxLanes; L < (t + 1) * G.MaxLanes; L++)
                    if (m.Slots[L] != null)
                    {
                        inc += m.Slots[L]!.Inc;
                        cn += m.LaneN[L];
                    }
                var f = m.HoaFund[t];
                tm.AddRange(new[] { (int)m.Tlives[t], (int)m.MaxLives[t], (int)m.Pressure[t], (int)m.FlamingosBought[t], (int)f[0], (int)f[1], (int)f[2], (int)inc, (int)cn });
            }
            st.Team = tm.ToArray();
            var unl = new int[T.Creeps.Length];
            for (int k = 0; k < unl.Length; k++)
                unl[k] = Math.Max(0, (int)Math.Ceiling(TltwRules.UnlockAt(m, k) - m.Clock));
            st.Unl = unl;
            return st;
        }

        TltwTextMsg Text()
        {
            var m = M!;
            var t = new TltwTextMsg();
            for (int L = 0; L < m.Slots.Length; L++)
                if (m.Slots[L] != null)
                {
                    t.Names.Add((L, TltwRules.OwnerName(m, L)));
                    t.Logs.Add((L, m.LaneLog[L].ToArray()));
                }
            t.Feed = new List<(int, string)>(m.Feed);
            return t;
        }

        /// <summary>team_line_tower_wars.gd:3825-3853 _send_state: every peer its own packet; the text part only when it
        /// changed, at most once a second. Labs measure a bot's yard as a stand-in client.</summary>
        void SendState()
        {
            var text = Text();
            int th = Bytes(text) * 31 + GdJson.Stringify(new List<object?> { text.Names.Count, text.Feed.Count, string.Join("|", text.Logs.ConvertAll(x => string.Join(",", x.Log))) }).GetHashCode();
            var to = new List<int>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Key > 0 && !Game.Roster.IsBot(kv.Key))
                    to.Add(kv.Key);
            if (Lab == "tltw_net" || Lab == "tltw_6v6")
                to.Add(-999);
            foreach (int pid in to)
            {
                long who = pid == -999 ? LabPeer() : pid;
                var pkt = PeerState(who);
                var tx = _textSent.Get(pid, (0, -100.0));
                bool sendText = tx.Hash != th && _netClk - tx.At >= 1.0;
                if (sendText)
                    _textSent[pid] = (th, _netClk);
                if (pid == -999)
                {
                    NetBytes += Bytes(pkt);
                    StateMaxSeen = Math.Max(StateMaxSeen, Bytes(pkt));
                    if (sendText)
                        NetBytes += Bytes(text);
                    continue;
                }
                if (sendText)
                    Game.Net.ToPeer(pid, text, Delivery.Reliable);
                Game.Net.ToPeer(pid, pkt, Delivery.Unreliable);
            }
        }

        long LabPeer()
        {
            foreach (var s in M!.Slots)
                if (s != null && s.Pid != 1)
                    return s.Pid;
            return 1;
        }

        // ------------------------------------------------------------------ results (team_line_tower_wars.gd:3974-4027)

        public override string ResultsText()
        {
            var m = M;
            if (m == null)
                return "";
            var lines = new List<string>();
            int w = TltwRules.FinalWinner(m);
            if (w < 0)
                lines.Add("A DRAW. Both sides are infested.");
            else if (m.Winner >= 0 && m.Tlives[w] > 0)
                lines.Add(GdFormat.F("%s WINS! %s is in the dark.", T.TeamNames[w], T.TeamNames[1 - w]));
            else if (m.Winner >= 0)
                lines.Add(GdFormat.F("%s WINS! Both sides went dark at once; %s earned more.", T.TeamNames[w], T.TeamNames[w]));
            else
                lines.Add(GdFormat.F("TIME! %s WINS with %d lights on (vs %d)", T.TeamNames[w], m.Tlives[w], m.Tlives[1 - w]));
            if (w >= 0)
            {
                var ids = new List<int>();
                foreach (var kv in Teams)
                    if (kv.Value == w && kv.Key > 0)
                        ids.Add(kv.Key);
                NoteAll(ids, "Team Rat Race win");
            }
            lines.Add(GdFormat.F("Pests stopped: RED %d, BLUE %d.  Pests that got in: RED %d, BLUE %d", m.TeamKills[0], m.TeamKills[1], m.TeamLeaks[0], m.TeamLeaks[1]));
            lines.Add("");
            Award(lines, Humans(m.Kills), "Pest control: %s (%d pests)");
            Award(lines, Humans(m.Built), "Junk dealer: %s (%d things built)");
            Award(lines, Humans(m.SentGold), "Mail-order menace: %s ($%d of pests sent)");
            var inc = new GdDict<int, double>();
            foreach (var s in m.Slots)
                if (s != null && !s.Bot)
                    inc[(int)s.Pid] = s.Inc;
            Award(lines, inc, "Tycoon: %s (+%d income)");
            Award(lines, Humans(m.Chipped), "Good company: %s ($%d chipped in)");
            Award(lines, Humans(m.LeaksIn), "Left the door open: %s (%d pests got in)", AwardKind.Shame);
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
