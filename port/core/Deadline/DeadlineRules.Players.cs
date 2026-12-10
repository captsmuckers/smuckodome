using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-18: the per-player rules that are not weapons: on_player_spawned 494-505, on_player_fell 508-509,
    /// _speed_fx 1266-1276, _downed_near 2939-2951, _revive_tick 2954-2964, _back_to_work 3991-4004. Golden:
    /// deadline_players/sessions (tools/port_export/deadline_players.gd, card P4-DL-11); gate: DeadlinePlayersTests.
    /// _players_tick 1200-1259, _use_tick 2930-2936, _ads_tick / _sprint_tick 1289-1319 are stubbed here but their golden
    /// comes with the weapons area (card P4-DL-21).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:494-505 (a late joiner mid-round is THE NEW HIRE on the balcony).</summary>
        public void OnPlayerSpawned(int pid)
        {
            if (Host.IsPeer(pid))
                Seams.SendSeed(pid);
            bool fresh = !S.Pl.Has(pid);
            var s = PState(pid);
            if (fresh && S.RoundNo >= 1 && (S.Stage == "wave" || S.Stage == "elevator"))
            {
                s.St = DlSt.Hire;
                s.Money = DeadlineTables.StartMoney + 150 * S.RoundNo;
                var p = Host.Body(pid);
                if (p != null)
                    ToBalcony(p);
            }
        }

        /// <summary>game.gd:508-509</summary>
        public void OnPlayerFell(int pid) => Host.Respawn(pid, Floor.Start + GdVec.Up);

        /// <summary>game.gd:1266-1276 ADRENAL SHOT / the stink cloud as the body's speed x (Host.SetBoost; 1.0 = none,
        /// sent only when a boost was set before).</summary>
        public void SpeedFx(DlBody p, DlPlayer s, int b)
        {
            double k = 1.0;
            if (s.St == DlSt.Up && s.Perks.Contains("ADRENAL SHOT") && (b & 16) != 0 && (p.ButtonMask & 16) != 0
                && !s.Ads && !p.Grabbing && p.Knocked <= 0.0)
                k *= DeadlineTables.AdrenalK;
            if (S.Now - s.StinkT < 0.1)
                k *= DeadlineTables.StinkK;
            // (k == 1.0 erases the boost; the host ignores an erase when none was set)
            Host.SetBoost(p.Pid, k);
        }

        /// <summary>game.gd:2939-2951 the downed teammate within REVIVE_R (0 = none).</summary>
        public int DownedNear(DlBody p)
        {
            int best = 0;
            double bd = DeadlineTables.ReviveR;
            foreach (var kv in S.Pl)
            {
                if (kv.Key == p.Pid || kv.Value.St != DlSt.Down)
                    continue;
                var q = Host.Body(kv.Key);
                if (q == null)
                    continue;
                double d = q.Pos.DistanceTo(p.Pos);
                if (d < bd)
                {
                    bd = d;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>game.gd:2954-2964</summary>
        public void ReviveTick(int by, int pid, double dt)
        {
            var s = S.Pl[pid];
            if (s.RevBy != by)
            {
                s.RevBy = by;
                s.Rev = 0.0;
            }
            double t = DeadlineTables.ReviveT * (S.Pl[by].Perks.Contains("LAZARUS PILLS") ? 0.5 : 1.0);
            s.Rev = s.Rev + dt / t;
            s.RevHeld = S.Now;
            if (s.Rev >= 1.0)
                Revive(pid, by);
        }

        /// <summary>game.gd:3991-4004 back with the starting loadout (two randf_range for the spot).</summary>
        public void BackToWork(int pid)
        {
            var s = S.Pl[pid];
            s.St = DlSt.Up;
            s.Hp = s.Max;
            s.Perks = new List<string>();
            s.Slots = new List<DlWeapon> { Weapon("P9 PISTOL") };
            s.Cur = 0;
            s.Rl = 0.0;
            s.Nades = DeadlineTables.NadeStart;
            s.Loaner = null;
            var p = Host.Body(pid);
            if (p != null)
            {
                Host.SetEliminated(pid, false);
                double rx = Rand.RandfRange(-2, 2);
                double rz = Rand.RandfRange(-0.5, 0.5);
                Host.Respawn(pid, Floor.Start + new Vector3((float)rx, 1.0f, (float)rz));
            }
        }

        static readonly (int Bit, string Name)[] BufBits = { (4, "fire"), (128, "reload"), (64, "swap"), (DeadlineTables.MeleeBit, "melee") };

        /// <summary>game.gd:1200-1259 every player's tick (weapons area gate, card P4-DL-21).</summary>
        public void PlayersTick(double dt)
        {
            Seams.OobTick(dt);
            foreach (var q in Host.Players())
            {
                var hv = new Vector2(q.Vel.X, q.Vel.Z);
                if (hv.LengthGd() > 12.0 && q.Pos.Y < 4.0)
                {
                    hv = hv.LimitLength(12.0);
                    var nv = new Vector3(hv.X, q.Vel.Y, hv.Y);
                    q.Vel = nv;
                    Host.SetVelocity(q.Pid, nv);
                }
            }
            foreach (int pid in S.Pl.Keys())
            {
                var p = Host.Body(pid);
                if (p == null)
                    continue;
                var s = S.Pl[pid];
                int b = p.Buttons;
                int pressed = b & ~s.Prev;
                int released = s.Prev & ~b;
                s.Prev = b;
                s.Cd = System.Math.Max(0.0, s.Cd - dt);
                if ((released & 4) != 0 && (s.St == DlSt.Up || s.St == DlSt.Down))
                    TellCount(p, s);
                s.HitT = s.HitT + dt;
                SpeedFx(p, s, b);
                switch (s.St)
                {
                    case DlSt.Up:
                    {
                        s.Max = s.Perks.Contains("BULWARK BITTERS") ? 5 : DeadlineTables.Hits;
                        if (s.Hp < s.Max && s.HitT > DeadlineTables.RegenT)
                            s.Hp = s.Max;
                        var buf = s.Buf;
                        foreach (var bp in BufBits)
                            if ((pressed & bp.Bit) != 0)
                                WeaponFeel.BufPress(buf, bp.Name, S.Now);
                        if (WeaponFeel.BufWant(buf, "swap", S.Now) && !p.Grabbing && s.Slots.Count > 1)
                        {
                            WeaponFeel.BufTake(buf, "swap");
                            Swap(s);
                        }
                        if (WeaponFeel.BufWant(buf, "melee", S.Now) && MeleePress(p, s))
                            WeaponFeel.BufTake(buf, "melee");
                        AdsTick(p, s, b, dt);
                        SprintTick(p, s, b, dt);
                        if ((pressed & DeadlineTables.NadeBit) != 0)
                            NadePress(p, s);
                        ReloadTick(p, s, pressed, dt);
                        FireTick(p, s, b, pressed, dt);
                        UseTick(p, s, b, pressed, dt);
                        break;
                    }
                    case DlSt.Down:
                        AdsTick(p, s, 0, dt);
                        if ((pressed & 4) != 0)
                            WeaponFeel.BufPress(s.Buf, "fire", S.Now);
                        DownTick(p, s, p.Move, b, pressed, dt);
                        break;
                    case DlSt.Bench:
                    case DlSt.Hire:
                        AdsTick(p, s, 0, dt);
                        if (p.Pos.Y < Floor.BalconyY - 1.0)
                            ToBalcony(p);
                        break;
                }
            }
        }

        /// <summary>game.gd:2930-2936 hold {use}: revive or board up (weapons area gate).</summary>
        public void UseTick(DlBody p, DlPlayer s, int b, int pressed, double dt)
        {
            int downed = DownedNear(p);
            if (downed > 0 && (b & 8) != 0)
                ReviveTick(p.Pid, downed, dt);
            else if ((b & 8) != 0)
                Seams.BoardTick(p.Pid, s, Seams.WindowNear(p.Pos), dt);
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:345 _send_seed(pid): the level seed to one peer (engine: the mode's message).</summary>
        public virtual void SendSeed(int pid) { }
    }
}
