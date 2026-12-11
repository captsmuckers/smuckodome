using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 470-701 (P4-LW-10): set-up (team sizes, bot slots, the yard gates), people taking over
    /// bots, bodies for bot slots, the hero pick (lockers, the timer, bots' role order, random picks).</summary>
    public sealed partial class LunchRules
    {
        // The rest of server_start (clubhouse, lunch, towers, camps, lab set-up): LW-12 and later fill these.
        partial void BuildClubhouse(int t);
        partial void SpawnLunch(int t);
        partial void BuildTower(int t, int i);
        partial void CampsSetup();
        partial void LabSetup();

        public void ServerStart()
        {
            Heroes = new LunchHeroes(HeroHost!, Rng);
            int humans = E.NetPlayerCount;
            TeamSize = (int)GdMath.ClampI(Math.Max(TeamSize, (long)Math.Ceiling(humans / 2.0)), 1, 6);
            BotsOnFlag = E.BotsOn();
            if (!BotsOnFlag)
                TeamSize = (int)GdMath.ClampI((long)Math.Ceiling(humans / 2.0), 1, 6);
            for (int t = 0; t < 2; t++)
            {
                while (Slots[t].Count < TeamSize)
                    Slots[t].Add(NewSlot(t, Slots[t].Count));
                BuildClubhouse(t);
                SpawnLunch(t);
                for (int i = 0; i < TOWERS.Length; i++)
                    BuildTower(t, i);
                CloseGate(t);
            }
            CampsSetup();
            LabSetup();
        }

        LunchSlot NewSlot(int t, int i)
        {
            BotSeq += 1;
            int bid = -BotSeq;
            string nm = "Bot " + BOT_NAMES[(BotSeq - 1) % BOT_NAMES.Length];
            Teams[bid] = t;
            return new LunchSlot { Pid = bid, Bot = true, Name = nm, Wallet = START_MONEY, Inc = 0.0, Body = false, SendT = 0.0 };
        }

        /// <summary>A human gets a team the moment they spawn: the team with fewer humans, taking over one of its bots.</summary>
        public (int Team, Rgba Hat) SpawnData(int pid)
        {
            var s = SlotOf(pid);
            if (s == null)
            {
                var hn = new int[2];
                for (int t2 = 0; t2 < 2; t2++)
                    foreach (var x in Slots[t2])
                        if (!x.Bot)
                            hn[t2] += 1;
                int t = hn[0] <= hn[1] ? 0 : 1;
                s = TakeBotSlot(t, pid);
                if (s == null)
                    s = TakeBotSlot(1 - t, pid);
                if (s == null)
                    Teams[pid] = t;
            }
            int tt = Teams.Get(pid, 0);
            return (tt, TEAM_COLORS[tt]);
        }

        /// <summary>Taking over a bot keeps its hero, level, items and wallet.</summary>
        LunchSlot? TakeBotSlot(int t, int pid)
        {
            for (int i = Slots[t].Count - 1; i >= 0; i--)
            {
                var s = Slots[t][i];
                if (s.Bot)
                {
                    int old = s.Pid;
                    var b = E.PlayerByPeer(old);
                    if (b != null)
                        E.Despawn(b.Eid);
                    E.EraseInput(old);
                    Teams.Remove(old);
                    if (Heroes != null && Heroes.K.Has(old))
                    {
                        Heroes.K[pid] = Heroes.K[old];
                        Heroes.K.Remove(old);
                    }
                    s.Pid = pid;
                    s.Bot = false;
                    s.Name = PnameOf(pid);
                    s.Brain = new LunchBrain();
                    Teams[pid] = t;
                    return s;
                }
            }
            if (Slots[t].Count < 6)
            {
                var s = NewSlot(t, Slots[t].Count);
                Teams.Remove(s.Pid);
                s.Pid = pid;
                s.Bot = false;
                s.Name = PnameOf(pid);
                Teams[pid] = t;
                Slots[t].Add(s);
                return s;
            }
            return null;
        }

        public void OnPlayerSpawned(ILunchBody p)
        {
            if (Heroes != null)
                KidHp[p.PeerId] = MaxHp(p.PeerId);
        }

        public double MaxHp(int pid) => Heroes != null ? Heroes.MaxHp(pid) : 250.0;

        public LunchSlot? SlotOf(int pid)
        {
            for (int t = 0; t < 2; t++)
                foreach (var s in Slots[t])
                    if (s.Pid == pid)
                        return s;
            return null;
        }

        public int SlotTeam(LunchSlot s) => Slots[0].Contains(s) ? 0 : 1;

        public string PnameOf(int pid)
        {
            if (pid < 0)
            {
                for (int t = 0; t < 2; t++)
                    foreach (var s in Slots[t])
                        if (s.Pid == pid)
                            return s.Name;
                return "a bot";
            }
            return E.BasePnameOf(pid);
        }

        void SpawnBotBody(int t, LunchSlot s)
        {
            double rx = Rng.RandfRange(-1.5, 1.5);
            double rz = Rng.RandfRange(-1.2, 1.2);
            var pos = At(t, NAP_TENT + new Vector2((float)rx, (float)rz), 1.2);
            var col = Rgba.FromHsv(Rng.Randf(), 0.55, 0.9);
            E.Spawn("player", pos, new GdDict<string, object?>
            {
                ["peer"] = s.Pid, ["name"] = s.Name, ["color"] = col, ["look"] = "", ["outfit"] = new GdDict<string, object?>(), ["team"] = t, ["hat"] = TEAM_COLORS[t],
            });
            s.Body = true;
            KidHp[s.Pid] = MaxHp(s.Pid);
        }

        /// <summary>Slots whose person left become bots (keeping the hero); bot slots without a body get one.</summary>
        public void SlotsTick()
        {
            for (int t = 0; t < 2; t++)
            {
                foreach (var s in Slots[t])
                {
                    if (!s.Bot && s.Pid > 0 && E.PlayerByPeer(s.Pid) == null && !E.NetHas(s.Pid))
                    {
                        BotSeq += 1;
                        int old = s.Pid;
                        s.Pid = -BotSeq;
                        s.Bot = true;
                        s.Name = "Bot " + BOT_NAMES[(BotSeq - 1) % BOT_NAMES.Length];
                        s.Body = false;
                        Teams[s.Pid] = t;
                        if (Heroes!.K.Has(old))
                        {
                            Heroes.K[s.Pid] = Heroes.K[old];
                            Heroes.K.Remove(old);
                        }
                        Heroes.BotLearn(s.Pid);
                    }
                    if (s.Bot && BotsOnFlag && E.PlayerByPeer(s.Pid) == null)
                        SpawnBotBody(t, s);
                }
            }
        }

        // ------------------------------------------------------------------ hero pick

        public int HeroOfPid(int pid) => Heroes != null ? Heroes.Kid(pid).Hero : -1;

        /// <summary>Which heroes team t has picked.</summary>
        public List<int> TeamHeroes(int t)
        {
            var o = new List<int>();
            foreach (var s in Slots[t])
            {
                int h = HeroOfPid(s.Pid);
                if (h >= 0)
                    o.Add(h);
            }
            return o;
        }

        /// <summary>May team t pick hero hi? Each hero once per team, unless the team has more kids than heroes left.</summary>
        public bool CanPick(int t, int hi)
        {
            var taken = TeamHeroes(t);
            if (!taken.Contains(hi))
                return true;
            foreach (int h in LunchHeroes.PlayableIdx())
                if (!taken.Contains(h))
                    return false;
            return true;
        }

        public void PickHero(int t, int pid, int hi, double bonus = 0.0)
        {
            if (HeroOfPid(pid) >= 0)
                return;
            Heroes!.SetHero(pid, hi);
            var s = SlotOf(pid);
            if (s != null)
                s.Wallet += bonus;
            if (pid < 0 || E.IsBot(pid) || (pid == 1 && Autopilot))
                Heroes.BotLearn(pid);
            var p = E.PlayerByPeer(pid);
            if (p != null)
                E.Fx("tape", p.Position + GdVec.Up, 1.4);
        }

        /// <summary>A random hero this team hasn't got (any, if it has them all).</summary>
        public int RandomHero(int t)
        {
            var free = new List<int>();
            foreach (int h in LunchHeroes.PlayableIdx())
                if (CanPick(t, h) && !TeamHeroes(t).Contains(h))
                    free.Add(h);
            if (free.Count == 0)
                free = LunchHeroes.PlayableIdx();
            return free[(int)(Rng.Randi() % (uint)free.Count)];
        }

        /// <summary>A bot's pick: the team's first missing role, else random.</summary>
        public int BotHero(int t)
        {
            if (E.Lab.StartsWith("lunch", StringComparison.Ordinal) && E.LwFull)
                return RandomHero(t);
            var taken = TeamHeroes(t);
            foreach (var id in LunchHeroes.ROLE_ORDER)
            {
                int hi = LunchHeroes.HeroIdx(id);
                if (Array.IndexOf(LunchHeroes.PLAYABLE, id) >= 0 && !taken.Contains(hi))
                    return hi;
            }
            return RandomHero(t);
        }

        public void PickTick()
        {
            for (int t = 0; t < 2; t++)
            {
                foreach (var s in Slots[t])
                {
                    if (HeroOfPid(s.Pid) >= 0)
                        continue;
                    bool bot = s.Bot || E.IsBot(s.Pid) || (s.Pid == 1 && Autopilot);
                    if (bot && s.Brain.PickAt == null)
                        s.Brain.PickAt = !E.Lab.StartsWith("lunch", StringComparison.Ordinal) ? Rng.RandfRange(2.0, 14.0) : 0.3;
                    if (Clock >= PICK_TIME || (bot && Clock > (s.Brain.PickAt ?? 0.0)))
                        PickHero(t, s.Pid, bot ? BotHero(t) : RandomHero(t));
                }
            }
        }

        void CloseGate(int t)
        {
            var gs = new (Vector3 Size, Vector2 At)[] { (new Vector3(0.4f, 2.2f, 13.6f), new Vector2(30.4f, 0.3f)), (new Vector3(0.4f, 2.2f, 4.4f), new Vector2(30.4f, -16.4f)) };
            foreach (var g in gs)
            {
                int eid = E.Spawn("prop", At(t, g.At, 1.1), new GdDict<string, object?>
                {
                    ["size"] = g.Size, ["color"] = TEAM_COLORS[t].Lerp(WHITE, 0.5), ["frozen"] = true, ["nograb"] = true,
                    ["mass"] = 50.0, ["fragility"] = 0.0, ["name"] = TEAM_NAMES[t] + " gate",
                });
                Gates.Add(eid);
            }
        }

        public void OpenGates()
        {
            GatesOpen = true;
            foreach (int id in Gates)
            {
                var at = E.EntityPos(id);
                if (at != null)
                    E.Fx("poof", at.Value, 2.0);
                E.Despawn(id);
            }
            Gates.Clear();
        }
    }
}
