using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>What a shot came to (<see cref="PoolGame.Judge"/>).</summary>
    public enum PoolCall { Miss, Potted, Foul, Win, Lose }

    /// <summary>
    /// 8-ball by simple house rules (2026-12-22), for two players or one practising. Open table until somebody pots a ball after the
    /// break; then solids or stripes. Fouls: the cue ball down, the wrong ball first, no ball at all, the clock. A foul gives the other
    /// player the cue ball in hand, anywhere. The 8 wins once your group is gone, in any pocket; early, or with the cue ball, it loses.
    /// Off the break it's put back and you go on. Alone: the same table, no turns, no clock, no fouls but the cue ball coming back in hand.
    /// </summary>
    public sealed class PoolGame
    {
        /// <summary>The seconds a player has for a shot (two-player games).</summary>
        public const double ShotClock = 45.0;

        public readonly PoolSim Sim = new PoolSim();
        /// <summary>Whose shot (0, 1); 0 when alone.</summary>
        public int Turn;
        public bool Alone;
        /// <summary>The next shot is the break.</summary>
        public bool Break = true;
        /// <summary>The cue ball is in the shooter's hand; before the break only behind the head string.</summary>
        public bool InHand = true;
        /// <summary>What seat 0 plays: 0 open, 1 solids, 2 stripes (seat 1 the other).</summary>
        public int Group0;
        /// <summary>-1 playing; else the winner (alone: 0 = the table is cleared).</summary>
        public int Winner = -1;
        public double Clock = ShotClock;
        /// <summary>Shots played this rack; racks cleared alone.</summary>
        public int Shots;

        public static int KindOf(int ball) => ball == 0 ? 0 : ball == 8 ? 3 : ball < 8 ? 1 : 2;
        public int GroupOf(int seat) => Group0 == 0 ? 0 : seat == 0 ? Group0 : 3 - Group0;

        public int Left(int kind)
        {
            int n = 0;
            for (int i = 1; i < PoolSim.N; i++)
                if (Sim.On[i] && KindOf(i) == kind)
                    n++;
            return n;
        }

        /// <summary>May this seat's shot meet this ball first?</summary>
        public bool Legal(int seat, int ball)
        {
            int k = KindOf(ball), g = GroupOf(seat);
            if (k == 0 || !Sim.On[ball])
                return false;
            if (Alone || Break)
                return true;
            if (g == 0)
                return k != 3;
            return Left(g) > 0 ? k == g : k == 3;
        }

        public void Start(bool alone, int breaker, Func<double> rnd)
        {
            Sim.Rack(rnd);
            Alone = alone;
            Turn = alone ? 0 : breaker;
            Break = InHand = true;
            Group0 = 0;
            Winner = -1;
            Clock = ShotClock;
            Shots = 0;
        }

        /// <summary>The cue ball in hand put down here. false: it isn't in hand, or there's no room.</summary>
        public bool Place(double x, double y)
        {
            if (!InHand || Winner >= 0 || !MayPlace(x, y))
                return false;
            Sim.Put(0, x, y);
            return true;
        }

        public bool MayPlace(double x, double y) => Sim.Free(0, x, y) && (!Break || y <= PoolTableShape.Head + 1e-6);

        /// <summary>What a finished shot was, for the players' faces and her remarks.</summary>
        public sealed class Result
        {
            public PoolCall Call;
            /// <summary>"" or why it's a foul: "scratch", "none" (no ball met), "wrong", "clock".</summary>
            public string Foul = "";
            public int First = -1;
            public readonly List<int> Potted = new List<int>();
            /// <summary>The shooter's own balls down; the most cushions and balls one of them touched on its way (a fluke or a fine shot).</summary>
            public int Own, Detours;
            /// <summary>A ball of theirs went straight in from over a metre.</summary>
            public bool Long;
            /// <summary>The 8 went when it shouldn't have.</summary>
            public bool EightLost;
            public bool WasBreak;
            public int Shooter;
        }

        /// <summary>The balls have stopped (<see cref="PoolSim.Events"/> has the shot): the rules, the table put right for the next one.</summary>
        public Result Judge()
        {
            var r = new Result { Shooter = Turn, WasBreak = Break };
            int g = GroupOf(Turn), leftBefore = g == 0 ? 7 : Left(g);
            bool scratch = false, eight = false;
            int solids = 0, stripes = 0, firstKind = 0;
            foreach (var e in Sim.Events)
            {
                if (e.Kind == PoolEv.Ball && r.First < 0 && e.A == 0)
                    r.First = e.B;
                if (e.Kind != PoolEv.Pot)
                    continue;
                if (e.A == 0) { scratch = true; continue; }
                r.Potted.Add(e.A);
                int k = KindOf(e.A);
                if (k == 3) { eight = true; continue; }
                if (k == 1) solids++; else stripes++;
                if (firstKind == 0) firstKind = k;
                if (k == g) leftBefore++;   // (it was on the table when the shot was struck)
            }
            Shots++;
            bool was = Break;
            Break = false;
            InHand = false;
            Clock = ShotClock;
            foreach (int b in r.Potted)
            {
                int d = DetoursOf(b);
                r.Detours = Math.Max(r.Detours, d);
                r.Long |= d == 0 && RunOf(b) > 1.0;
            }
            if (Alone)
            {
                r.Own = r.Potted.Count;
                if (scratch) r.Foul = "scratch";
                else if (r.First < 0) r.Foul = "none";
                r.Call = scratch ? PoolCall.Foul : r.Own > 0 ? PoolCall.Potted : PoolCall.Miss;
                if (scratch) CueBack();
                if (Left(1) + Left(2) + Left(3) == 0)
                {
                    Winner = 0;
                    r.Call = PoolCall.Win;
                }
                return r;
            }
            bool cleared = g != 0 && leftBefore == 0;
            if (scratch) r.Foul = "scratch";
            else if (r.First < 0) r.Foul = "none";
            else if (!was && (g == 0 ? KindOf(r.First) == 3 : cleared ? KindOf(r.First) != 3 : KindOf(r.First) != g)) r.Foul = "wrong";
            if (eight && !was)
            {
                bool win = cleared && r.Foul == "";
                r.Call = win ? PoolCall.Win : PoolCall.Lose;
                r.EightLost = !win;
                Winner = win ? Turn : 1 - Turn;
                if (scratch) CueBack();
                return r;
            }
            if (eight)
            {
                var (sx, sy) = Sim.Nearest(8, 0, PoolTableShape.Foot);
                Sim.Put(8, sx, sy);
            }
            if (g == 0 && !was && r.Foul == "" && firstKind != 0)
            {
                Group0 = Turn == 0 ? firstKind : 3 - firstKind;
                g = firstKind;
            }
            r.Own = g == 0 ? solids + stripes : g == 1 ? solids : stripes;
            if (r.Foul != "")
            {
                r.Call = PoolCall.Foul;
                Pass(scratch);
            }
            else if (r.Own > 0 || (was && eight))
                r.Call = PoolCall.Potted;
            else
            {
                r.Call = PoolCall.Miss;
                Turn = 1 - Turn;
            }
            return r;
        }

        /// <summary>A foul: the other player has the cue ball in hand (where it lies until they pick it up; down a pocket, on the head spot).</summary>
        void Pass(bool scratch)
        {
            Turn = 1 - Turn;
            Clock = ShotClock;
            InHand = true;
            if (scratch)
                CueBack();
        }

        void CueBack()
        {
            var (x, y) = Sim.Nearest(0, 0, PoolTableShape.Head);
            Sim.Put(0, x, y);
            InHand = true;
        }

        /// <summary>How far a potted ball ran from where it was first met to its pocket.</summary>
        double RunOf(int ball)
        {
            bool met = false;
            double x = 0, y = 0;
            foreach (var e in Sim.Events)
            {
                if (e.Kind == PoolEv.Ball && e.B == ball && !met)
                {
                    met = true;
                    x = e.X;
                    y = e.Y;
                }
                else if (e.Kind == PoolEv.Pot && e.A == ball)
                    return met ? Math.Sqrt((e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y)) : 0;
            }
            return 0;
        }

        /// <summary>How many things a potted ball met between first being hit and dropping: 0 is straight in.</summary>
        int DetoursOf(int ball)
        {
            int n = 0;
            bool hit = false;
            double px = 9, py = 9;
            foreach (var e in Sim.Events)
                if (e.Kind == PoolEv.Pot && e.A == ball)
                    (px, py) = (e.X, e.Y);
            foreach (var e in Sim.Events)
            {
                if (e.Kind == PoolEv.Ball && (e.A == ball || e.B == ball))
                {
                    if (hit) n++;
                    else if (e.A != 0) n++;   // (another ball sent it: a combination)
                    hit = true;
                }
                else if (e.Kind == PoolEv.Cushion && e.A == ball && (e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py) > 0.0169)   // (the pocket's own jaws don't count)
                    n++;
                else if (e.Kind == PoolEv.Pot && e.A == ball)
                    break;
            }
            return n;
        }

        /// <summary>The shooter's clock (two players, balls still). A result when it runs out: a foul.</summary>
        public Result? TickClock(double dt)
        {
            if (Alone || Winner >= 0)
                return null;
            Clock -= dt;
            if (Clock > 0)
                return null;
            var r = new Result { Call = PoolCall.Foul, Foul = "clock", Shooter = Turn };
            Pass(false);
            return r;
        }

        /// <summary>The state between shots, whole numbers, for the wire.</summary>
        public long[] PackRules() => new long[] { Turn, Alone ? 1 : 0, Break ? 1 : 0, InHand ? 1 : 0, Group0, Winner, (long)Math.Round(Clock * 1000), Shots };
        public void UnpackRules(IReadOnlyList<long> a)
        {
            Turn = (int)a[0]; Alone = a[1] != 0; Break = a[2] != 0; InHand = a[3] != 0; Group0 = (int)a[4]; Winner = (int)a[5]; Clock = a[6] / 1000.0; Shots = (int)a[7];
        }
    }
}
