using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 704-824 (P4-LW-11): the world buttons (lockers, chests, the shop) on the server, their lit
    /// state and LED texts on the client. Also _send_why / _send (1751-1789) and pay (2545-2547), pulled forward from
    /// LW-15 because the chest buttons need them.</summary>
    public sealed partial class LunchRules
    {
        public void OnButton(int pid, string bid)
        {
            var parts = bid.Split('.');
            int t = int.Parse(parts[1]);
            switch (parts[0])
            {
                case "pick":
                    PickHero(t, pid, int.Parse(parts[2]));
                    break;
                case "random":
                    PickHero(t, pid, RandomHero(t), RANDOM_BONUS);
                    break;
                case "send":
                    Send(t, int.Parse(parts[2]), int.Parse(parts[3]), pid);
                    break;
                case "shop":
                    if (pid == E.MyId)
                        E.ShopLocal();
                    else
                        E.ShopRpc(pid);
                    break;
            }
        }

        public bool ButtonEnabled(int pid, string bid)
        {
            var parts = bid.Split('.');
            int t = int.Parse(parts[1]);
            switch (parts[0])
            {
                case "pick":
                    return Clock < PICK_TIME && HeroOfPid(pid) < 0 && CanPick(t, int.Parse(parts[2]));
                case "random":
                    return Clock < PICK_TIME && HeroOfPid(pid) < 0;
                case "send":
                    return SendWhy(t, int.Parse(parts[2]), int.Parse(parts[3]), pid) == "";
            }
            return true;
        }

        public void ButtonRefused(int pid, string bid, string why)
        {
            var parts = bid.Split('.');
            if (why != "disabled")
                return;
            switch (parts[0])
            {
                case "pick":
                case "random":
                    E.Flash(pid, "m", bid, Clock < PICK_TIME && HeroOfPid(pid) < 0 ? "TAKEN" : "CLOSED");
                    break;
                case "send":
                {
                    string w = SendWhy(int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]), pid);
                    string text = w switch { "money" => "NEED $", "locked" => "LOCKED", "rate" => "WAIT", "boss" => "COOLDOWN", "hero" => "PICK A HERO", _ => "NO" };
                    E.Flash(pid, "m", bid, text);
                    break;
                }
            }
        }

        /// <summary>Client: lit = worth pressing for me now.</summary>
        public bool ButtonLit(string bid)
        {
            if (Cs == null)
                return true;
            var parts = bid.Split('.');
            int me = E.MyId;
            switch (parts[0])
            {
                case "pick":
                {
                    if (!Cs.Pick || ClHero(me) >= 0)
                        return false;
                    int t = int.Parse(parts[1]);
                    foreach (var kv in Cs.Kids)
                        if (kv.Value.H == int.Parse(parts[2]) && ClTeam(kv.Key) == t)
                            return false;
                    return true;
                }
                case "random":
                    return Cs.Pick && ClHero(me) < 0;
                case "send":
                {
                    int i = int.Parse(parts[3]);
                    return Cs.Clk >= SENDS[i].At && Cs.MeW >= SENDS[i].Cost
                        && (i < SENDS.Length - 1 || Cs.Boss[int.Parse(parts[1])][int.Parse(parts[2])] <= Cs.Clk);
                }
            }
            return true;
        }

        int ClHero(int pid) => Cs != null && Cs.Kids.TryGetValue(pid, out var k) ? k.H : -1;

        int ClTeam(int pid) => E.BodyTeam(pid);

        /// <summary>Client: LED texts from the client state (null = none).</summary>
        public LunchLed? LedText(string lid)
        {
            if (Cs == null)
                return null;
            var parts = lid.Split('.');
            var ok = new Rgba(0.55f, 1.0f, 0.55f);
            var shortC = new Rgba(1.0f, 0.4f, 0.3f);
            var dim = new Rgba(0.6f, 0.6f, 0.6f);
            double clk = Cs.Clk;
            switch (parts[0])
            {
                case "send":
                {
                    int i = int.Parse(parts[3]);
                    var sd = SENDS[i];
                    if (clk < sd.At)
                        return new LunchLed(Mmss((long)sd.At), dim);
                    if (i == SENDS.Length - 1)
                    {
                        double ready = Cs.Boss[int.Parse(parts[1])][int.Parse(parts[2])];
                        if (ready > clk)
                            return new LunchLed(((long)Math.Ceiling(ready - clk)).ToString(), dim);
                    }
                    long w = Cs.MeW;
                    return new LunchLed("$" + sd.Cost, w >= sd.Cost ? ok : shortC);
                }
                case "chest":
                {
                    int t = int.Parse(parts[1]);
                    int lane = int.Parse(parts[2]);
                    string line = LANES[lane];
                    if (Cs.Broken[1 - t][lane])
                        line += "  ·  BROKEN";
                    long q = Cs.Q[t][lane];
                    long nw = Math.Max(0, (long)Math.Ceiling(Cs.Wave - clk));
                    return new LunchLed($"{line}\nNEXT {nw}{(q > 0 ? "  ·  +" + q : "")}", new Rgba(1, 0.9f, 0.6f));
                }
                case "pick":
                {
                    int hi = int.Parse(parts[2]);
                    var h = LunchHeroes.HEROES[hi];
                    int t2 = int.Parse(parts[1]);
                    foreach (var kv in Cs.Kids)
                    {
                        if (kv.Value.H == hi && ClTeam(kv.Key) == t2)
                        {
                            string who = PnameOf(kv.Key).ToUpperInvariant();
                            return new LunchLed(h.Name + "\n" + (who.Length > 12 ? who.Substring(0, 12) : who), TEAM_COLORS[t2].Lightened(0.4));
                        }
                    }
                    return new LunchLed(h.Name + "\n" + h.Role, Cs.Pick ? new Rgba(1, 0.9f, 0.6f) : dim);
                }
            }
            return null;
        }

        // ------------------------------------------------------------------ sends (LW-15's, pulled forward)

        public string SendWhy(int t, int lane, int i, int pid)
        {
            var s = SlotOf(pid);
            if (s == null || Teams.Get(pid, -1) != t)
                return "team";
            if (HeroOfPid(pid) < 0)
                return "hero";
            var sd = SENDS[i];
            if (Clock < sd.At)
                return "locked";
            if (i == SENDS.Length - 1 && Clock < BossAt[t][lane])
                return "boss";
            if (Clock < s.SendT)
                return "rate";
            if (s.Wallet < sd.Cost)
                return "money";
            return "";
        }

        /// <summary>A send: its toys join the next wave out of that chest; the sender's allowance goes up for good.</summary>
        public string Send(int t, int lane, int i, int pid)
        {
            string why = SendWhy(t, lane, i, pid);
            if (why != "")
                return why;
            var s = SlotOf(pid)!;
            var sd = SENDS[i];
            Pay(s, sd.Cost);
            s.Inc += sd.Inc;
            s.SendT = Clock + SEND_RATE;
            SentN[pid] = SentN.Get(pid, 0) + 1;
            var q = ChestQ[t][lane];
            if (i == SENDS.Length - 1)
            {
                BossAt[t][lane] = Clock + BOSS_CD;
                int look = BOSS_LOOKS[BossN[t][lane] % BOSS_LOOKS.Length];
                BossN[t][lane] += 1;
                q.Add(new[] { look, 4, pid });
            }
            else
            {
                foreach (var g in sd.Units)
                    for (int k = 0; k < g[2]; k++)
                        q.Add(new[] { g[0], g[1], pid });
            }
            E.Fx("tape", At(t, CHEST[lane], 1.2), 1.0);
            return "";
        }

        public void Pay(LunchSlot s, double amount)
        {
            s.Wallet -= amount;
            Spent[s.Pid] = Spent.Get(s.Pid, 0.0) + amount;
        }
    }
}
