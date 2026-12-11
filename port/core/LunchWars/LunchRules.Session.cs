using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 161-242 + 3917-4352 + 4649-4734 (P4-LW-26): the session. The lab set-up switches, the server
    /// tick in Godot's order, is_over, the falls, the generic HUD's centre line and wall bars, the per-kid status flags,
    /// the client state the buttons / LEDs read (the LunchCs subset; the full wire is LW-27), the bell's tie-break and the
    /// results' lines, and unstuck. LunchRules is the heroes' ILunchHost (LunchRules.Host.cs).</summary>
    public sealed partial class LunchRules
    {
        /// <summary>mode.gd time_left (the Unity mode mirrors it into ModeBase.TimeLeft).</summary>
        public double TimeLeft = MATCH_TIME;
        /// <summary>Labs: waves on, no bots.</summary>
        public bool NoBots;
        /// <summary>Labs: the lab reported (is_over waits for it in a lunch lab).</summary>
        public bool LabDone;
        public readonly int[] PeakToys = new int[2];
        /// <summary>Labs: minute -> the highest level then.</summary>
        public readonly GdDict<int, int> LvAt = new GdDict<int, int>();
        /// <summary>The lab's own tick (lunch_wars.gd _lab_tick), run first so scripted inputs are seen this tick.</summary>
        public Action<double>? LabTick;
        /// <summary>The first-shot setup (_shot_setup, screenshots only): the engine's, once after 1 s.</summary>
        public Action? ShotSetup;
        bool _shotDone;
        double _csT;

        /// <summary>lunch_wars.gd 4744-4766 _lab_setup: the lab's switches (the clocks a match lab runs for).</summary>
        partial void LabSetup()
        {
            string lab = E.Lab;
            if (!lab.StartsWith("lunch", StringComparison.Ordinal))
                return;
            LabDone = false;
            switch (lab)
            {
                case "lunch":
                case "lunch_bots":
                    Autopilot = true;
                    TimeLeft = lab == "lunch_bots" ? 180.0 : 130.0;
                    break;
                case "lunch_6v6":
                    Autopilot = true;
                    TimeLeft = E.LwFull ? MATCH_TIME : 110.0;
                    break;
                case "lunch_lane":
                case "lunch_endgame":
                    Autopilot = true;
                    TimeLeft = MATCH_TIME;
                    break;
                case "lunch_siege":
                case "lunch_sends":
                case "lunch_jungle":
                    NoBots = true;
                    break;
                default:
                    Quiet = true;
                    break;
            }
        }

        /// <summary>lunch_wars.gd 4077-4125 _server_tick, the rules' part (the client state and the toy stream are sent by
        /// the engine after it: <see cref="CsDue"/>).</summary>
        public void ServerTick(double dt)
        {
            Clock += dt;
            if (!_shotDone && Clock > 1.0)
            {
                _shotDone = true;
                ShotSetup?.Invoke();
            }
            if (E.Lab.StartsWith("lunch", StringComparison.Ordinal))
                LabTick?.Invoke(dt);
            if (Winner < 0)
                TimeLeft = Math.Max(0.0, TimeLeft - dt);
            SlotsTick();
            if (!Recess && TimeLeft <= RECESS_LEFT)
                Recess = true;
            PickTick();
            if (!GatesOpen && Clock >= PICK_TIME)
                OpenGates();
            if (!Quiet && !NoBots)
                BotsTick(dt);
            Heroes!.Tick(dt);
            AllowanceTick(dt);
            CampsTick(dt);
            WavesTick();
            ToysTick(dt);
            TowersTick(dt);
            ZonesTick(dt);
            PetsTick();
            KidsTick(dt);
            LaterTick();
            RepairTick();
            LunchTick(dt);
            for (int t = 0; t < 2; t++)
                PeakToys[t] = Math.Max(PeakToys[t], Supply[t]);
            int mn = (int)(Clock / 60.0);
            if (!LvAt.Has(mn))
            {
                int hi = 1;
                foreach (var kv in Heroes.K)
                    hi = Math.Max(hi, kv.Value.Lv);
                LvAt[mn] = hi;
            }
            _csT -= dt;
            if (_csT <= 0.0)
            {
                _csT = 0.25;
                Cs = ClientState(E.MyId);
                CsDue = true;
            }
        }

        /// <summary>Set every 0.25 s when the client state was rebuilt (the engine sends it and clears this).</summary>
        public bool CsDue;

        /// <summary>lunch_wars.gd 4206-4209.</summary>
        public bool IsOver()
        {
            if (E.Lab.StartsWith("lunch", StringComparison.Ordinal) && !LabDone)
                return false;
            return Winner >= 0 || TimeLeft == 0.0;
        }

        /// <summary>lunch_wars.gd 4212-4214 on_player_fell: back to the nap tent.</summary>
        public void OnPlayerFell(ILunchBody p)
        {
            int t = Teams.Get(p.PeerId, 0);
            E.Respawn(p, At(t, NAP_TENT, 1.2));
        }

        /// <summary>lunch_wars.gd 4217-4228 on_prop_fell: a wall piece back beside its clubhouse, a lunch box home, a toy
        /// broken (no bounty). false = not ours (mode.gd's default: despawn).</summary>
        public bool OnPropFell(int eid)
        {
            if (PieceOf.TryGetValue(eid, out var pc))
            {
                E.ResetProp(eid, At(pc.T, HOME + new Vector2((float)(-CLUB - 2.0), 0), 1.0));
                return true;
            }
            for (int t = 0; t < 2; t++)
                if (Lunch[t] != null && Lunch[t]!.Eid == eid)
                {
                    LunchHome(t);
                    return true;
                }
            if (Toys.TryGetValue(eid, out var d))
            {
                KillToy(eid, 1 - d.T, 0, false);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ HUD and client state

        /// <summary>lunch_wars.gd 4243-4256 hud(): the centre alert ("" = none).</summary>
        public string HudCenter()
        {
            string center = "";
            for (int t = 0; t < 2; t++)
            {
                if (LunchState[t] == 1)
                    center = TEAM_NAMES[t] + "'S LUNCH IS STOLEN!";
                else if (LunchState[t] == 2 && center == "")
                    center = TEAM_NAMES[t] + "'S LUNCH IS DOWN!";
            }
            return center;
        }

        /// <summary>hud() bars: each team's clubhouse (text, fraction, colour).</summary>
        public List<(string Text, double V, Rgba C)> HudBars()
        {
            var o = new List<(string, double, Rgba)>();
            for (int t = 0; t < 2; t++)
            {
                int n = Math.Max(1, Pieces[t].Count);
                o.Add((GdFormat.F("%s clubhouse %d/%d", TEAM_NAMES[t], PiecesUp(t), n), (double)PiecesUp(t) / n, TEAM_COLORS[t]));
            }
            return o;
        }

        /// <summary>lunch_wars.gd 4259-4276 _kid_flags: 1 shield, 2 slowed, 4 sneaking, 8 floating / stunned, 16 ultimate
        /// ready, 32 NOT NAP TIME, 64 channeling.</summary>
        public int KidFlags(int pid)
        {
            var d = Heroes!.Kid(pid);
            int f = 0;
            if (Clock < d.ShieldT && d.Shield > 0.0) f |= 1;
            if (Clock < d.SlowT) f |= 2;
            if (Clock < d.SneakT) f |= 4;
            if (Clock < d.FloatT) f |= 8;
            if (d.Ranks[3] > 0 && Clock >= d.Ready[3]) f |= 16;
            if (Clock < d.NonapT) f |= 32;
            if (d.Chan != null) f |= 64;
            return f;
        }

        /// <summary>lunch_wars.gd 4313-4358 _client_state (LW-27: all of it; the wire is LunchNet).</summary>
        public LunchCs ClientState(int me)
        {
            var cs = new LunchCs { Pick = Clock < PICK_TIME, Clk = Clock, Wave = WaveAt, Tl = GdMath.CeilI(TimeLeft), Wn = Waves, Recess = Recess, Truck = TruckBack() };
            for (int t = 0; t < 2; t++)
                foreach (var s in Slots[t])
                {
                    var k = new LunchCsKid { H = -1, T = t };
                    if (Heroes != null)
                    {
                        var d = Heroes.Kid(s.Pid);
                        k.H = d.Hero;
                        k.Lv = d.Lv;
                        k.K = d.Kills;
                        k.D = d.Deaths;
                        k.A = d.Assists;
                        for (int i = 0; i < 6 && i < d.Items.Count; i++)
                        {
                            var sl = d.Items[i];
                            k.It[i] = sl != null ? LunchItems.Idx(sl.K) + 1 : 0;
                            k.St[i] = sl != null ? (int)sl.N : 0;
                        }
                        k.Nw = NetWorth(s);
                    }
                    cs.Kids[s.Pid] = k;
                }
            foreach (var p in E.Players())
            {
                int pid = p.PeerId;
                double mx = MaxHp(pid);
                long pc = Math.Clamp((long)Math.Ceiling(100.0 * KidHp.Get(pid, mx) / mx), 0, 100);
                if (pc < 100)
                    cs.Hp[pid] = pc;
                long nl = GdMath.CeilI(NapUntil.Get(pid, 0.0) - Clock);
                if (nl > 0)
                    cs.Nap[pid] = nl;
                int f = KidFlags(pid);
                if (f != 0)
                    cs.Fl[pid] = f;
            }
            for (int t = 0; t < 2; t++)
            {
                cs.Kos[t] = TeamKos[t];
                cs.Ls[t] = LunchState[t];
                cs.Walls[t] = PiecesUp(t);
                for (int i = 0; i < TOWERS.Length; i++)
                {
                    var tw = Towers[t][i];
                    cs.Tw[t][i] = tw == null ? -1 : Math.Clamp((long)Math.Ceiling(100.0 * tw.Hp / tw.Max), 1, 100);
                }
                for (int lane = 0; lane < 2; lane++)
                {
                    cs.Boss[t][lane] = BossAt[t][lane];
                    cs.Broken[t][lane] = LaneBroken(t, lane);
                    cs.Q[t][lane] = ChestQ[t][lane].Count;
                }
            }
            cs.Me = MeRecord(me);
            cs.MeW = cs.Me != null ? cs.Me.W : 0;
            return cs;
        }

        /// <summary>lunch_wars.gd 4279-4295 _me_record (null = {}: no slot or no heroes).</summary>
        public LunchCsMe? MeRecord(int pid)
        {
            var s = SlotOf(pid);
            if (s == null || Heroes == null)
                return null;
            var d = Heroes.Kid(pid);
            var m = new LunchCsMe
            {
                W = (long)s.Wallet, Inc = (long)Income(s), En = (long)d.En, Emx = (long)Heroes.MaxEnergy(pid), Pts = Heroes.Points(pid),
                Xp = Heroes.XpPct(pid), Bb = d.BbT, Bbc = BuybackCost(pid),
            };
            for (int i = 0; i < 4; i++)
            {
                m.Rk[i] = d.Ranks[i];
                m.Rd[i] = d.Ready[i];
            }
            for (int i = 0; i < 6 && i < d.Items.Count; i++)
                m.Ird[i] = d.Items[i] != null ? d.Items[i]!.Cd : 0.0;
            var ch = d.Chan;
            if (ch != null)
            {
                m.Ch = ch.Kind == "recall" ? 1 : 2;
                m.Chp = Math.Clamp((long)(100.0 * (Clock - ch.Start) / Math.Max(0.1, ch.Secs)), 0, 100);
            }
            var body = E.PlayerByPeer(pid);
            m.Home = body != null && body.Valid && InYard(body.Position, Teams.Get(pid, 0)) ? 1 : 0;
            var pc = PetCard(pid);
            for (int i = 0; i < 3 && i < pc.Count; i++)
                m.Pet[i] = pc[i];
            return m;
        }

        /// <summary>lunch_wars.gd 6952-6955 _truck_back: when the truck camp is back (0 = it's up, or no camps).</summary>
        public double TruckBack() => Camps.Count == 0 || TruckUp() ? 0.0 : Camps[Camps.Count - 1].Back;

        // ------------------------------------------------------------------ results

        /// <summary>lunch_wars.gd 4651-4652 _sad_lunch (three randi() draws).</summary>
        public string SadLunch()
        {
            string a = SAD_ADJ[Rng.Randi() % (uint)SAD_ADJ.Length];
            string b = SAD_FOOD[Rng.Randi() % (uint)SAD_FOOD.Length];
            string c = SAD_DETAIL[Rng.Randi() % (uint)SAD_DETAIL.Length];
            return a + " " + b + " " + c;
        }

        /// <summary>lunch_wars.gd 4655-4660 _humans: only people (pid &gt; 0).</summary>
        public static GdDict<int, double> Humans(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d)
                if (kv.Key > 0)
                    o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>lunch_wars.gd 4672-4676 _bell_winner: more walls, then more towers, then more KOs; -1 a draw.</summary>
        public int BellWinner()
        {
            var vs = new[] { (PiecesUp(0), PiecesUp(1)), (TowersUp(0), TowersUp(1)), (TeamKos[0], TeamKos[1]) };
            foreach (var (a, b) in vs)
                if (a != b)
                    return a > b ? 0 : 1;
            return -1;
        }

        /// <summary>lunch_wars.gd 4679-4703 results_text, the head: the winner line(s) and the team line, and who won (-1 a
        /// draw). The awards are the engine's (mode.gd award / note).</summary>
        public (List<string> Lines, int W) ResultsHead()
        {
            var lines = new List<string>();
            int w = Winner;
            if (w < 0)
            {
                w = BellWinner();
                if (w >= 0)
                    lines.Add(GdFormat.F("THE BELL! %s WINS (walls %d-%d, towers %d-%d, KOs %d-%d)", TEAM_NAMES[w], PiecesUp(0), PiecesUp(1), TowersUp(0), TowersUp(1), TeamKos[0], TeamKos[1]));
                else
                    lines.Add("THE BELL! A DRAW. Everyone eats their own sad lunch.");
            }
            else
            {
                lines.Add(GdFormat.F("%s WINS! %s", TEAM_NAMES[w], WinText));
                lines.Add(GdFormat.F("%s stole: %s.", TEAM_NAMES[w], SadLunch()));
            }
            return (lines, w);
        }

        /// <summary>The results' team line (after note_all).</summary>
        public string ResultsTeamLine() =>
            GdFormat.F("Towers taken: RED %d, BLUE %d.  Walls torn off: RED %d, BLUE %d.  KOs: RED %d, BLUE %d", TowersDown[0], TowersDown[1], WallsTorn[0], WallsTorn[1], TeamKos[0], TeamKos[1]);

        // ------------------------------------------------------------------ unstuck

        /// <summary>lunch_wars.gd 4722-4724 unstuck_point's candidates (the engine's safe_spot picks one).</summary>
        public List<Vector3> UnstuckSpots(int pid)
        {
            int t = Teams.Get(pid, 0);
            return new List<Vector3>
            {
                At(t, HOME + new Vector2(-1.8f, 1.6f), 1.2), At(t, HOME + new Vector2(-1.8f, -1.6f), 1.2), At(t, HOME + new Vector2(1.8f, 0), 1.2), At(t, NAP_TENT, 1.2),
            };
        }

        /// <summary>lunch_wars.gd 4727-4732 unstuck_allowed.</summary>
        public string UnstuckAllowed(int pid)
        {
            if (LunchCarriers[0].Contains(pid) || LunchCarriers[1].Contains(pid))
                return "Not while you're carrying a lunch box!";
            if (KidHurt.Has(pid) && Clock - KidHurt[pid] < 4.0)
                return "You just got hit: no free trips home.";
            return "";
        }
    }
}
