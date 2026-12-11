using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1711-1750 + 2537-2640 (P4-LW-15): the lane waves (and the queued sends joining them), money in
    /// (earn, allowance), the kids' actions (ultimate, learn, items, recall / MOM'S PICK-UP, buy, sell), net worth, the kill
    /// feed's names and the sound rate limits. (_send_why / _send / pay landed with LW-11.)</summary>
    public sealed partial class LunchRules
    {
        public void WavesTick()
        {
            if (Clock < WaveAt || Quiet)
                return;
            WaveAt += WAVE_EVERY;
            Waves += 1;
            for (int t = 0; t < 2; t++)
            {
                int n = Slots[t].Count;
                for (int lane = 0; lane < 2; lane++)
                {
                    int robots = 3 + Math.Max(0, n - 3) + (Recess ? 2 : 0);
                    int lobbers = 2 + Math.Max(0, n - 3) / 2;
                    int tanks = Waves % 3 == 0 ? 1 : 0;
                    int megas = LaneBroken(1 - t, lane) ? 1 : 0;
                    bool megaWave = LaneBroken(1 - t, 0) && LaneBroken(1 - t, 1);
                    bool sugar = Clock < RushUntil[t];
                    var bas = ChestOut(t, lane);
                    int k = 0;
                    var lists = new (LunchUnit U, int Look, int N)[] { (WAVE_ROBOT, 2, robots), (WAVE_LOBBER, 0, lobbers), (WAVE_TANK, 0, tanks), (WAVE_MEGA, 2, megas) };
                    foreach (var l in lists)
                    {
                        for (int i = 0; i < l.N; i++)
                        {
                            double x = F(t) * -(k % 3) * 0.9;
                            double z = -(k / 3) * 0.9 + Rng.RandfRange(-0.2, 0.2);
                            var at = bas + new Vector3((float)x, 0, (float)z);
                            var ex = new LunchToyExtra();
                            if (megaWave && !ReferenceEquals(l.U, WAVE_MEGA) && !ReferenceEquals(l.U, WAVE_TANK))
                                ex.Mul = MEGA_WAVE;
                            if (sugar)
                                ex.Sugar = true;
                            SpawnToy(t, l.Look, l.U, at, 0, lane, ex);
                            k += 1;
                        }
                    }
                    int alive = 0;
                    foreach (var kv in Toys)
                        if (kv.Value.T == t && kv.Value.Lane == lane && kv.Value.Sent)
                            alive += 1;
                    var q = ChestQ[t][lane];
                    while (q.Count > 0 && alive < SEND_CAP)
                    {
                        var it = q[0];
                        q.RemoveAt(0);
                        var u = UNITS[it[0]][it[1] - 1];
                        double rx = Rng.RandfRange(-1.2, 1.2);
                        double rz = Rng.RandfRange(-1.0, 0.5);
                        SpawnToy(t, it[0], u, bas + new Vector3((float)rx, 0, (float)rz), it[2], lane, new LunchToyExtra { Sent = true });
                        alive += 1;
                    }
                    E.Fx("poof", bas + GdVec.Up * 0.6f, 1.5);
                }
            }
        }

        /// <summary>Money in. at finite: a coin pops for that kid (people only, 1+).</summary>
        public void Earn(LunchSlot s, double amount, Vector3? at = null, bool lastHit = false)
        {
            if (amount <= 0.0)
                return;
            s.Wallet += amount;
            if (at != null && at.Value.IsFinite() && s.Pid > 0 && amount >= 1.0)
                E.CoinFx(s.Pid, at.Value, GdMath.RoundI(amount), lastHit);
        }

        public double Income(LunchSlot s) => ALLOWANCE + s.Inc;

        public void AllowanceTick(double dt)
        {
            TickT -= dt;
            if (TickT > 0.0)
                return;
            TickT = TICK;
            for (int t = 0; t < 2; t++)
            {
                foreach (var s in Slots[t])
                {
                    s.Wallet += Income(s) * Econ;
                    if (HeroOfPid(s.Pid) >= 0 && GatesOpen)
                        Heroes!.GiveXp(s.Pid, PASSIVE_XP);
                }
            }
        }

        /// <summary>A kid's raw-key action. kind: 0 ultimate, 1 learn slot arg, 2 use item slot arg, 3 recall / buyback,
        /// 4 buy LunchItems.Order[arg], 5 sell item slot arg. "" = done, else why not.</summary>
        public string Act(int pid, int kind, int arg)
        {
            var p = E.PlayerByPeer(pid);
            var s = SlotOf(pid);
            if (p == null || !p.Valid || Heroes == null || s == null || HeroOfPid(pid) < 0)
                return "no kid";
            switch (kind)
            {
                case 0:
                    return Heroes.Cast(p, 3);
                case 1:
                    return Heroes.RankUp(pid, (int)GdMath.ClampI(arg, 0, 3)) ? "" : "can't";
                case 2:
                    return LunchItems.Use(Heroes, p, arg);
                case 3:
                    if (Napping(pid))
                        return Buyback(p, s);
                    if (p.Knocked > 0.0 || CarryingLunch(p))
                        return "busy";
                    Heroes.Channel(pid, "recall", RECALL_T);
                    E.Sfx("lw_recall", p.Position + GdVec.Up, 0.9, 1.0, Teams.Get(pid, 0), pid);
                    return "";
                case 4:
                {
                    if (!InYard(p.Position, Teams.Get(pid, 0)) || arg < 0 || arg >= LunchItems.Order.Length)
                        return "not home";
                    string why = LunchItems.Buy(Heroes, pid, s, LunchItems.Order[arg]);
                    if (why == "")
                        E.CueTo(pid, "lw_buy", 0.7);
                    return why;
                }
                case 5:
                    if (!InYard(p.Position, Teams.Get(pid, 0)))
                        return "not home";
                    if (!LunchItems.Sell(Heroes, pid, s, arg))
                        return "empty";
                    E.CueTo(pid, "lw_sell", 0.8);
                    return "";
            }
            return "?";
        }

        /// <summary>Dota-style: a base price, more per level and a share of the kid's net worth.</summary>
        public long BuybackCost(int pid)
        {
            if (Heroes == null)
                return 0;
            var s = SlotOf(pid);
            return 100 + 10 * Heroes.Kid(pid).Lv + (s != null ? (long)(NetWorth(s) / 15.0) : 0);
        }

        /// <summary>MOM'S PICK-UP: pay to wake up in the tent now (3 minute cooldown).</summary>
        string Buyback(ILunchBody p, LunchSlot s)
        {
            int pid = p.PeerId;
            var d = Heroes!.Kid(pid);
            if (Clock < d.BbT)
                return "cooldown";
            long c = BuybackCost(pid);
            if (s.Wallet < c)
                return "money";
            Pay(s, c);
            d.BbT = Clock + BUYBACK_CD;
            NapUntil.Remove(pid);
            p.SetKnocked(0.0);
            KidHp[pid] = MaxHp(pid);
            E.Fx("tape", p.Position + GdVec.Up, 1.5);
            E.Sfx("lw_respawn", p.Position + GdVec.Up, 1.0, 1.0, Teams.Get(pid, 0), pid);
            return "";
        }

        /// <summary>Wallet + the items' worth, in 50s (0..255 x 50).</summary>
        public long NetWorth(LunchSlot s)
        {
            double v = s.Wallet;
            foreach (var sl in Heroes!.Kid(s.Pid).Items)
            {
                if (sl != null && LunchItems.Items.Has(sl.K))
                {
                    var it = LunchItems.Items[sl.K];
                    v += LunchItems.Total(sl.K) * (it.Stack != 0 ? sl.N / (double)it.Stack : 1.0);
                }
            }
            return GdMath.ClampI((long)(v / 50.0), 0, 255) * 50;
        }

        /// <summary>The kill feed: names and heroes go out to everyone (the engine's _c_feed).</summary>
        public void Feed(string kind, int a, int b, int team)
        {
            string an = a != 0 ? PnameOf(a) : "";
            string bn = b != 0 && b != -1 ? PnameOf(b) : "";
            int ah = a != 0 ? HeroOfPid(a) : -1;
            int bh = b != 0 && b != -1 ? HeroOfPid(b) : -1;
            E.Feed(kind, an, ah, bn, bh, team);
        }

        /// <summary>True at most once per gap seconds for key.</summary>
        public bool SndOk(string key, double gap)
        {
            if (Clock - SndT.Get(key, -1e9) < gap)
                return false;
            SndT[key] = Clock;
            return true;
        }
    }
}
