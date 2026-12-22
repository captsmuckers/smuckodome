using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;

namespace SmuckoDome.Core.Tests
{
    /// <summary>The two-player tables' money, on the casino's real bank: chips are never made and never lost, however a game ends.</summary>
    public class DuelTests
    {
        const string Tid = "pool";

        sealed class Tbl : IBankTable
        {
            public List<long> Steps => new List<long>();
            public long BetMin => 1;
            public long BetMax => 500;
            public long Limit => 500;
            public bool BettingOpen() => true;
            public bool InRange(long pid) => true;
            public bool Legal(string kind) => kind == "stake";
            public void OnBet(long pid, string kind, long amount) { }
            public bool OnGone(long pid) => false;
        }

        sealed class Room
        {
            public readonly CasinoBank B = new CasinoBank();
            public readonly Purse W;
            /// <summary>A wallet as it really is now: the online one, else the file (which the bank replaces when it saves).</summary>
            public sealed class Purse
            {
                readonly CasinoBank _b;
                public Purse(CasinoBank b) { _b = b; }
                public Wallet this[string key] => _b.Online.Values().FirstOrDefault(e => e.Key == key)?.W ?? _b.Files[key];
            }
            public readonly DuelRules D;
            public Room(long a = 1000, long b = 1000, long gift = 0)
            {
                W = new Purse(B);
                B.Tables[Tid] = new Tbl();
                B.Files["ka"] = new Wallet { Chips = a, ChipsGift = gift };
                B.Files["kb"] = new Wallet { Chips = b, ChipsGift = gift };
                Online(1, "ka");
                Online(2, "kb");
                D = new DuelRules(new DuelBank(B, Tid));
            }
            public void Online(long pid, string key)
            {
                B.Online[pid] = new BankEntry { Key = key, W = B.LoadWallet(key) };
                B.Names[pid] = key;
                B.Keys[pid] = key;
                B.Players.Add(pid);
            }
            public void Drop(long pid)
            {
                var w = B.WalletOf(pid)!;
                B.SaveWallet(B.Online[pid].Key, w);
                B.Online.Remove(pid);
                B.Players.Remove(pid);
                B.RefundLeavers();   // (as the casino does every half second: the table keeps what rides on a game)
            }
            public long Held => B.Escrow.Has(Tid) ? B.Escrow[Tid].Values().Sum() : 0;
            public long All => W["ka"].Chips + W["kb"].Chips + Held;
            public void Next() => B.Clock += 1;
            public Room Playing(int stakeI = 4)
            {
                D.Join(1, "ka", "A", 0);
                D.Join(2, "kb", "B", 1);
                for (int i = 0; i < stakeI; i++)
                    D.ChangeStake(1, 1);
                D.Ready(1);
                D.Ready(2);
                Next();
                return this;
            }
        }

        [Test]
        public void WinnerTakesThePot()
        {
            var r = new Room().Playing();
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            Assert.AreEqual(100, r.Held);
            Assert.AreEqual(950, r.W["ka"].Chips);
            Assert.IsTrue(r.D.Won(1));
            Assert.IsFalse(r.D.Won(0), "once");
            Assert.AreEqual((950, 1050), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.AreEqual(0, r.Held);
            Assert.AreEqual(0, r.D.First, "the loser starts the next");
            r.D.Tick(DuelRules.OverFor + 0.1);
            Assert.AreEqual(DuelStage.Setup, r.D.Stage);
            Assert.IsTrue(r.D.Both);
            Assert.AreEqual(50, r.D.Stake, "the same stake offered again");
        }

        [Test]
        public void BothMustAgreeToTheSameStake()
        {
            var r = new Room();
            r.D.Join(1, "ka", "A", 0);
            r.D.Join(2, "kb", "B", 0);
            Assert.AreEqual(1, r.D.PlaceOf(2), "the first place is taken");
            r.D.ChangeStake(1, 1);
            r.D.Ready(1);
            r.D.ChangeStake(2, 1);
            Assert.IsFalse(r.D.P[0].Ready, "a new stake asks both again");
            r.D.Ready(2);
            Assert.AreEqual(DuelStage.Setup, r.D.Stage);
            Assert.AreEqual(2000, r.W["ka"].Chips + r.W["kb"].Chips);
            r.D.Ready(1);
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            Assert.AreEqual(20, r.Held);
            Assert.IsFalse(r.D.ChangeStake(1, 1), "not during a game");
            Assert.AreEqual(-1, r.D.Join(3, "kc", "C", 0), "nobody else gets in");
            Assert.IsFalse(r.D.Ready(3));
            r.D.Left(3);
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
        }

        [Test]
        public void ShortOfChipsNobodyPays()
        {
            foreach (var (a, b, who) in new[] { (10L, 1000L, 0), (1000L, 10L, 1), (0L, 0L, 0) })
            {
                var r = new Room(a, b).Playing();
                Assert.AreEqual(DuelStage.Setup, r.D.Stage);
                Assert.AreEqual(who, r.D.Short);
                Assert.AreEqual((a, b), (r.W["ka"].Chips, r.W["kb"].Chips));
                Assert.AreEqual(0, r.Held);
            }
        }

        [Test]
        public void WalkingOffForfeitsAfterTheGraceAndComingBackDoesNot()
        {
            var r = new Room().Playing();
            r.D.Left(1);
            r.D.Tick(DuelRules.Grace - 1);
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            Assert.AreEqual(0, r.D.Join(1, "ka", "A", 1), "back in their own place");
            r.D.Tick(DuelRules.Grace);
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            r.D.Left(1);
            r.D.Tick(DuelRules.Grace + 0.1);
            Assert.AreEqual((950, 1050), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.IsTrue(r.D.Forfeit);
            r.D.Tick(DuelRules.OverFor + 0.1);
            Assert.AreEqual(0, r.D.P[0].Pid, "their place is free again");
        }

        [Test]
        public void ADroppedConnectionForfeitsAndTheStakeWaitsForIt()
        {
            var r = new Room().Playing();
            r.Drop(1);
            r.D.Left(1);
            Assert.AreEqual(100, r.Held, "the stake rides on");
            r.D.Tick(DuelRules.Grace + 0.1);
            Assert.AreEqual((950, 1050), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.AreEqual(2000, r.All);
        }

        [Test]
        public void ReconnectingWithAnotherIdCarriesOnAndIsPaid()
        {
            var r = new Room().Playing();
            r.Drop(1);
            r.D.Left(1);
            r.D.Tick(5);
            r.Online(7, "ka");
            Assert.AreEqual(0, r.D.Join(7, "ka", "A", 1));
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            r.D.Won(0);
            Assert.AreEqual((1050, 950), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.AreEqual(0, r.Held);
        }

        [Test]
        public void AWinnerWhoIsGoneIsStillPaid()
        {
            var r = new Room().Playing();
            r.Drop(1);
            r.D.Left(1);
            r.D.Won(0);   // (the other pots the 8 early meanwhile)
            Assert.AreEqual((1050, 950), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.AreEqual(2000, r.All);
        }

        [Test]
        public void BothGoneBothGetTheirOwnBack()
        {
            var r = new Room().Playing();
            r.Drop(1);
            r.Drop(2);
            r.D.Left(1);
            r.D.Left(2);
            r.D.Tick(DuelRules.Grace + 0.1);
            Assert.AreEqual((1000, 1000), (r.W["ka"].Chips, r.W["kb"].Chips));
            Assert.AreEqual(DuelStage.Setup, r.D.Stage);
            Assert.AreEqual((0, 0), (r.D.P[0].Pid, r.D.P[1].Pid));
        }

        [Test]
        public void AServerStopRefunds()
        {
            var r = new Room().Playing();
            r.D.CallOff();
            Assert.AreEqual((1000, 1000), (r.W["ka"].Chips, r.W["kb"].Chips));
            r.B.Refund(Tid);   // (the casino refunds every table's escrow after: nothing twice)
            Assert.AreEqual(2000, r.All);
            // ... and without the table's say, the casino's own refund is enough
            r = new Room().Playing();
            r.B.Refund(Tid);
            Assert.AreEqual((1000, 1000), (r.W["ka"].Chips, r.W["kb"].Chips));
            r.D.Won(0);
            Assert.AreEqual(2000, r.All, "a late verdict pays nothing that isn't there");
        }

        [Test]
        public void FreeChipsStayFreeWhoeverWinsThem()
        {
            var r = new Room(1000, 1000);   // (a day's free stack each: none of it can be cashed)
            long cash = ChipsRules.Cashable(r.W["ka"]) + ChipsRules.Cashable(r.W["kb"]);
            r.Playing(7);
            r.D.Won(1);
            Assert.AreEqual(2000, r.All);
            Assert.AreEqual(cash, ChipsRules.Cashable(r.W["ka"]) + ChipsRules.Cashable(r.W["kb"]), "no free chips turned into real ones");
        }

        [Test]
        public void PracticeIsFreeAndAChallengerWaits()
        {
            var r = new Room();
            r.D.Join(1, "ka", "A", 0);
            r.D.Ready(1);
            Assert.AreEqual(DuelStage.Practice, r.D.Stage);
            Assert.AreEqual(1, r.D.Join(2, "kb", "B", 0));
            Assert.AreEqual(DuelStage.Practice, r.D.Stage, "coming up to the table disturbs nothing");
            Assert.IsFalse(r.D.Ready(2));
            Assert.IsFalse(r.D.ChangeStake(2, 1));
            r.D.EndPractice();
            Assert.AreEqual(DuelStage.Setup, r.D.Stage);
            r.D.Ready(1);
            r.D.Ready(2);
            Assert.AreEqual(DuelStage.Play, r.D.Stage);
            Assert.AreEqual(0, r.Held);
            r.D.Won(0);
            Assert.AreEqual(2000, r.All);
        }

        [Test]
        public void AnythingAtAllKeepsTheChips()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var q = new Random(seed);
                var r = new Room(q.Next(0, 700), q.Next(0, 700));
                long all = r.All;
                var pid = new long[] { 1, 2 };
                var on = new[] { true, true };
                string[] keys = { "ka", "kb" };
                long next = 10;
                for (int k = 0; k < 120; k++)
                {
                    r.Next();
                    int i = q.Next(2);
                    switch (q.Next(9))
                    {
                        case 0: if (on[i]) r.D.Join(pid[i], keys[i], keys[i], q.Next(2)); break;
                        case 1: if (on[i]) r.D.ChangeStake(pid[i], q.Next(2) * 2 - 1); break;
                        case 2: case 3: if (on[i]) r.D.Ready(pid[i]); break;
                        case 4: r.D.Won(q.Next(2)); break;
                        case 5: r.D.Left(pid[i]); break;
                        case 6:
                            if (on[i]) { r.Drop(pid[i]); r.D.Left(pid[i]); on[i] = false; }
                            else { pid[i] = next++; r.Online(pid[i], keys[i]); on[i] = true; }
                            break;
                        case 7: r.D.Tick(q.NextDouble() * 30); break;
                        case 8: if (q.Next(6) == 0) r.D.CallOff(); else r.D.EndPractice(); break;
                    }
                    Assert.AreEqual(all, r.All, "seed " + seed + " step " + k);
                    if (r.D.Stage != DuelStage.Play)
                        Assert.AreEqual(0, r.Held, "nothing left on the table, seed " + seed + " step " + k);
                }
            }
        }
    }
}
