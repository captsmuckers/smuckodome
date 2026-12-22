using System;

namespace SmuckoDome.Core.Casino
{
    /// <summary>What a two-player table asks of the casino's bank. Chips on the table are always the bank's escrow, never the table's own count.</summary>
    public interface IDuelBank
    {
        /// <summary>This player's stake off them and onto the table: false when they can't.</summary>
        bool Take(long pid, long chips);
        /// <summary>The whole pot to the winner (either may be gone: their wallet file).</summary>
        void Pay(long winner, long loser, long stake);
        /// <summary>Whatever this player has on the table back to them.</summary>
        void Refund(long pid);
    }

    public enum DuelStage
    {
        /// <summary>Nobody, or people at the table settling who plays and for how much.</summary>
        Setup,
        /// <summary>One player alone, for nothing.</summary>
        Practice,
        Play,
        /// <summary>Won and lost: a moment to look at it.</summary>
        Over,
    }

    /// <summary>
    /// The pool table's and the dartboard's two places and the money between them (2026-12-22): who stands where, the stake both agree
    /// to, a game for it, and what happens to the chips when somebody leaves, drops or the server stops. The stakes go into escrow
    /// together or not at all; every game ends in exactly one Pay or a Refund of both; a player who walks off or drops out has
    /// <see cref="Grace"/> seconds to come back before the game is the other's; if both are gone, both get their own back.
    /// </summary>
    public sealed class DuelRules
    {
        public const double Grace = 20.0, OverFor = 6.0;
        /// <summary>What they can play for, each.</summary>
        public static readonly long[] Stakes = { 0, 5, 10, 25, 50, 100, 250, 500 };

        public sealed class Place
        {
            /// <summary>0 = nobody.</summary>
            public long Pid;
            /// <summary>The wallet they are, so a player who drops and comes back (with another id) is still them; "" never matches.</summary>
            public string Key = "";
            public string Name = "";
            public bool Ready;
            /// <summary>Playing, but not here: seconds gone (-1: here).</summary>
            public double Away = -1;
            /// <summary>The id their stake is held under (it doesn't change when they come back with another).</summary>
            public long StakePid;
        }

        public readonly Place[] P = { new Place(), new Place() };
        public DuelStage Stage = DuelStage.Setup;
        public int StakeI;
        public long Stake => Stakes[StakeI];
        /// <summary>The chips each has on the table now (0: a friendly game).</summary>
        public long Riding;
        /// <summary>The last game's winner (0, 1; -1 none), and whether it was walked away from.</summary>
        public int Winner = -1;
        public bool Forfeit;
        public double OverT;
        /// <summary>Who starts the next game: whoever lost the last.</summary>
        public int First;
        /// <summary>Why the last try to start failed: 0, 1 the player short of chips; -1 nobody.</summary>
        public int Short = -1;
        /// <summary>Games begun; changes with every game, so nobody mistakes one for another.</summary>
        public int Game;
        readonly IDuelBank _bank;

        public DuelRules(IDuelBank bank) { _bank = bank; }

        public int PlaceOf(long pid)
        {
            for (int i = 0; i < 2; i++)
                if (pid != 0 && P[i].Pid == pid)
                    return i;
            return -1;
        }

        public bool Here(int i) => P[i].Pid != 0 && P[i].Away < 0;
        public bool Both => P[0].Pid != 0 && P[1].Pid != 0;

        /// <summary>Which place would this player get (-1: none)? Their own if they were playing; else a free one, the one asked for first.</summary>
        public int Offer(long pid, string key, int want)
        {
            for (int i = 0; i < 2; i++)
                if (P[i].Pid != 0 && (P[i].Pid == pid || (key != "" && P[i].Key == key)))
                    return i;
            if (Stage == DuelStage.Play || Stage == DuelStage.Over)
                return -1;
            if (want >= 0 && P[want].Pid == 0)
                return want;
            return P[0].Pid == 0 ? 0 : P[1].Pid == 0 ? 1 : -1;
        }

        /// <summary>They step up. The place they got, or -1 (somebody else's game). Coming in on a player practising leaves the practice alone.</summary>
        public int Join(long pid, string key, string name, int want)
        {
            int i = Offer(pid, key, want);
            if (i < 0)
                return -1;
            var p = P[i];
            if (p.Pid != 0 && p.Pid != pid && p.Away < 0)
                return -1;   // (the same wallet is already standing there)
            bool back = p.Pid != 0;
            p.Pid = pid;
            p.Key = key;
            p.Name = name;
            p.Away = -1;
            if (!back)
            {
                p.Ready = false;
                P[1 - i].Ready = false;
            }
            return i;
        }

        /// <summary>The stake up or down; both have to agree again.</summary>
        public bool ChangeStake(long pid, int by)
        {
            if (PlaceOf(pid) < 0 || Stage != DuelStage.Setup)
                return false;
            int n = Math.Max(0, Math.Min(Stakes.Length - 1, StakeI + Math.Sign(by)));
            if (n == StakeI)
                return false;
            StakeI = n;
            P[0].Ready = P[1].Ready = false;
            Short = -1;
            return true;
        }

        /// <summary>Ready (or not after all). Alone, that's a practice; with both ready the stakes go down and the game is on.</summary>
        public bool Ready(long pid)
        {
            int i = PlaceOf(pid);
            if (i < 0 || Stage != DuelStage.Setup)
                return false;
            if (!Both)
            {
                Stage = DuelStage.Practice;
                Practiser = i;
                Winner = -1;
                Game++;
                P[i].Ready = false;
                return true;
            }
            P[i].Ready = !P[i].Ready;
            Short = -1;
            if (P[0].Ready && P[1].Ready && Here(0) && Here(1))
                Begin();
            return true;
        }

        void Begin()
        {
            P[0].Ready = P[1].Ready = false;
            long s = Stake;
            if (s > 0)
            {
                if (!_bank.Take(P[0].Pid, s)) { Short = 0; return; }
                if (!_bank.Take(P[1].Pid, s))
                {
                    _bank.Refund(P[0].Pid);
                    Short = 1;
                    return;
                }
            }
            P[0].StakePid = P[0].Pid;
            P[1].StakePid = P[1].Pid;
            Riding = s;
            Winner = -1;
            Forfeit = false;
            Stage = DuelStage.Play;
            Game++;
        }

        /// <summary>The practising player puts the cue down: back to the talk about a game.</summary>
        public bool EndPractice()
        {
            if (Stage != DuelStage.Practice)
                return false;
            Stage = DuelStage.Setup;
            return true;
        }

        /// <summary>The game is decided: the pot, once.</summary>
        public bool Won(int winner, bool forfeit = false)
        {
            if (Stage != DuelStage.Play || winner < 0 || winner > 1)
                return false;
            Stage = DuelStage.Over;
            OverT = OverFor;
            Winner = winner;
            Forfeit = forfeit;
            First = 1 - winner;
            long s = Riding;
            Riding = 0;
            if (s > 0)
                _bank.Pay(P[winner].StakePid, P[1 - winner].StakePid, s);
            return true;
        }

        /// <summary>Called off (the server is stopping, both gone): everybody's own chips back.</summary>
        public void CallOff()
        {
            if (Stage == DuelStage.Play)
            {
                bool money = Riding > 0;
                Riding = 0;
                if (money)
                {
                    _bank.Refund(P[0].StakePid);
                    _bank.Refund(P[1].StakePid);
                }
            }
            Stage = DuelStage.Setup;
            Winner = -1;
            Forfeit = false;
            for (int i = 0; i < 2; i++)
                P[i].Ready = false;
        }

        /// <summary>They left the table, or the game. In a game they have <see cref="Grace"/> seconds; otherwise the place is free at once.</summary>
        public void Left(long pid)
        {
            int i = PlaceOf(pid);
            if (i < 0)
                return;
            if (Stage == DuelStage.Play)
            {
                if (P[i].Away < 0)
                    P[i].Away = 0;
                return;
            }
            Clear(i);
            P[1 - i].Ready = false;
            if (Stage == DuelStage.Practice && P[1 - i].Pid != 0 && Practiser == i)
                Stage = DuelStage.Setup;   // (the one practising went; the one waiting has the table)
            if (P[0].Pid == 0 && P[1].Pid == 0)
            {
                Stage = DuelStage.Setup;
                StakeI = 0;
                Winner = -1;
                Short = -1;
            }
        }

        /// <summary>Who is practising (the other one is waiting for a game).</summary>
        public int Practiser;

        void Clear(int i) => P[i] = new Place();

        public void Tick(double dt)
        {
            if (Stage == DuelStage.Play)
            {
                for (int i = 0; i < 2; i++)
                    if (P[i].Away >= 0)
                        P[i].Away += dt;
                bool a = P[0].Away >= 0, b = P[1].Away >= 0;
                if (a && b)
                {
                    if (P[0].Away > Grace || P[1].Away > Grace)
                    {
                        CallOff();
                        Clear(0);
                        Clear(1);
                        StakeI = 0;
                    }
                }
                else if (a && P[0].Away > Grace)
                    Won(1, true);
                else if (b && P[1].Away > Grace)
                    Won(0, true);
            }
            else if (Stage == DuelStage.Over)
            {
                OverT -= dt;
                if (OverT > 0)
                    return;
                Stage = DuelStage.Setup;
                for (int i = 0; i < 2; i++)
                    if (P[i].Away >= 0)
                        Clear(i);
                if (P[0].Pid == 0 && P[1].Pid == 0)
                    StakeI = 0;
            }
        }
    }

    /// <summary>The duel's money on the casino's own bank: each stake is a bet at the table (escrow, range, balance, the bank's own checks).
    /// Free chips stay free, whoever wins them (as at the poker table).</summary>
    public sealed class DuelBank : IDuelBank
    {
        readonly CasinoBank _b;
        readonly string _tid;
        /// <summary>The live casino prepares and saves round every call, and says when a bet is refused.</summary>
        readonly Func<long, long, string> _bet;
        public DuelBank(CasinoBank b, string tid, Func<long, long, string>? bet = null)
        {
            _b = b;
            _tid = tid;
            _bet = bet ?? ((pid, n) => _b.TryBet(pid, _tid, "stake", n));
        }

        public bool Take(long pid, long chips)
        {
            if (_bet(pid, chips) != "")
                return false;
            var w = _b.WalletOf(pid);
            long free = w != null ? SmuckoDome.Core.Economy.ChipsRules.TakeFree(w, chips, _b.HeldTotal(pid) - chips) : 0;
            if (free > 0)
                Free()[pid] = free;
            return true;
        }

        SmuckoDome.Core.Gd.GdDict<long, long> Free()
        {
            if (!_b.FreeHeld.Has(_tid))
                _b.FreeHeld[_tid] = new SmuckoDome.Core.Gd.GdDict<long, long>();
            return _b.FreeHeld[_tid];
        }

        public void Pay(long winner, long loser, long stake)
        {
            var f = Free();
            long lf = f.Get(loser, 0);
            f.Remove(loser);
            if (lf > 0)
                f[winner] = f.Get(winner, 0) + lf;
            long pot = _b.HeldOn(_tid, loser) + _b.HeldOn(_tid, winner);   // (what's really there: never a chip more)
            _b.Settle(_tid, loser, stake, 0);
            _b.Settle(_tid, winner, stake, pot);
        }

        public void Refund(long pid) => _b.Refund(_tid, pid);
    }
}
