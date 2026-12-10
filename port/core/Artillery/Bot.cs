using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>A bot's chosen (or candidate) shot (bot.gd best / best_fine: {"wi", "dir", "p", "fuse", "at", "tx",
    /// "score", ("target"), ("strike")}). Wi null = the {"score": -INF} start value.</summary>
    public sealed class BotShot
    {
        public int? Wi;
        public Vector2 Dir;
        public double P;
        public int Fuse;
        public Vector2 At;
        public double Tx;
        public double Score = double.NegativeInfinity;
        public int? Target;
        public Vector2? Strike;
    }

    /// <summary>One search candidate (bot.gd _cands rows: [wi, side, angle, power, fuse, step] for launched/thrown
    /// weapons, [wi, enemy id] for guns and strikes).</summary>
    public sealed class BotCand
    {
        public int Wi;
        public int Side;
        public double A;
        public double P;
        public int Fz;
        public double Step;
        /// <summary>The enemy id of a [wi, id] row (Aimed = true).</summary>
        public int Target;
        public bool Aimed;
    }

    /// <summary>games/artillery/bot.gd: one bot's turn (card P4-ART-01). It drives the same controls a person sends
    /// (dir, buttons, aim point) plus the exact power for a charged shot. The search budget is
    /// <see cref="IMatchHost.TicksUsec"/> (wall clock in play, a fake clock in the goldens).</summary>
    public sealed class Bot
    {
        public const long BudgetUs = 4000;               // bot.gd:18
        public const double Coarse = 1.0 / 30.0;         // :19
        public const double ThinkCap = 4.0;              // :20 decide with whatever the search has by then
        public const double TurnCap = 6.0;               // :21 aim + charge included: nobody wants to watch a bot think

        readonly Match _mode;
        readonly Unit _u;
        public double Skill = 0.7;
        public string St = "think";
        public double T = 0.0;
        public readonly List<BotCand> Cands = new List<BotCand>();
        public int Ci;
        public BotShot Best = new BotShot();
        /// <summary>Where the chosen shot should land (labs); INF = none.</summary>
        public Vector2 Pred = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        public bool Walked;
        public double WalkT;
        public int WalkDir;
        double _hold;
        bool _press;
        public Vector2 AimPt = Vector2.Zero;
        public double Power = 1.0;
        public double ThinkMin = 1.0;
        int _retreat;
        List<Unit> _alive = new List<Unit>();
        public double Total;
        /// <summary>[score, cand] of launched/thrown coarse results.</summary>
        public readonly List<(double Score, BotCand Cand)> CoarseHits = new List<(double, BotCand)>();
        public bool Refining;
        public BotShot BestFine = new BotShot();
        public double AimWait = 0.5;

        /// <summary>bot.gd:49-55 _init. (BotBrain.skill is called first, as GDScript evaluates the get() default.)</summary>
        public Bot(Match m, Unit unit)
        {
            _mode = m;
            _u = unit;
            int pid = m.Squads[unit.Squad].Pid;
            double brain = m.Host.BotSkill(pid);
            Skill = GdVar.Float(m.LabCfg.Get("skill", brain));
            ThinkMin = GdVar.Float(m.LabCfg.Get("think", GdMath.Lerp(1.2, 0.5, Skill)));
            MakeCands();
        }

        /// <summary>bot.gd:58-59 _usable.</summary>
        bool Usable(int wi) => _mode.Squads[_u.Squad].Locker.Get(wi, -1) != 0;

        /// <summary>bot.gd:62-87 _make_cands.</summary>
        void MakeCands()
        {
            Cands.Clear();
            Ci = 0;
            CoarseHits.Clear();
            Refining = false;
            Best = new BotShot();
            BestFine = new BotShot();
            _alive = _mode.AliveUnits();
            string only = GdVar.Str(_mode.LabCfg.Get("weapon", ""));
            for (int wi = 0; wi < Weapons.List.Count; wi++)
            {
                var w = Weapons.List[wi];
                if (!Usable(wi) || (only != "" && w.Id != only))
                    continue;
                switch (w.Kind)
                {
                    case "launched":
                        foreach (int side in new[] { -1, 1 })
                            for (int a = -24; a < 89; a += 8)
                                for (int pk = 0; pk < 5; pk++)
                                    Cands.Add(new BotCand { Wi = wi, Side = side, A = a, P = 0.2 + pk * 0.2, Fz = -1, Step = Coarse });
                        break;
                    case "thrown":
                        foreach (int side in new[] { -1, 1 })
                            for (int a = -8; a < 81; a += 8)
                                for (int pk = 0; pk < 5; pk++)
                                    Cands.Add(new BotCand { Wi = wi, Side = side, A = a, P = 0.2 + pk * 0.2, Fz = 3, Step = Coarse });
                        break;
                    case "hitscan":
                    case "strike":
                        foreach (var e in _alive)
                        {
                            if (e.Squad != _u.Squad)
                                Cands.Add(new BotCand { Wi = wi, Target = e.Id, Aimed = true });
                        }
                        break;
                }
            }
        }

        /// <summary>bot.gd:90-142 tick: this tick's controls.</summary>
        public ArtCtl Tick(double dt)
        {
            T += dt;
            Total += dt;
            var output = new ArtCtl { Dir = 0, B = 0, Aim = AimPt };
            switch (St)
            {
                case "think":
                    Search();
                    if (Ci >= Cands.Count && !Refining)
                        StartRefine();
                    if ((Ci >= Cands.Count && T >= ThinkMin) || Total > ThinkCap)
                        Decide();
                    break;
                case "walk":
                    WalkT -= dt;
                    output.Dir = SafeAhead(WalkDir) ? WalkDir : 0;
                    if (WalkT <= 0.0 || output.Dir == 0)
                    {
                        Walked = true;
                        MakeCands();
                        St = "think";
                        T = ThinkMin;
                    }
                    break;
                case "aim":
                    if (T >= AimWait)
                    {
                        St = "fire";
                        _hold = 0.0;
                    }
                    break;
                case "fire":
                {
                    var w = Weapons.GetW(_mode.Weapon);
                    if (w.Kind == "launched" || w.Kind == "thrown")
                    {
                        _hold += dt;
                        if (_hold < System.Math.Max(Power * Match.ChargeT - dt, dt))
                            output.B = 2;
                        output.Pw = Power;
                    }
                    else
                    {
                        if (!_press)
                        {
                            output.B = 2;
                            _press = true;
                        }
                        else if (_mode.Fired && _mode.ShotsLeft > 0)
                        {
                            // a second barrel: re-aim at the same target after a moment
                            _hold += dt;
                            if (_hold > 0.6)
                            {
                                _press = false;
                                _hold = 0.0;
                                Retarget();
                            }
                        }
                    }
                    if (_mode.TPhase == "retreat")
                    {
                        St = "retreat";
                        _retreat = (Best.Wi != null ? Best.Tx : _u.X) > _u.X ? -1 : 1;
                    }
                    break;
                }
                case "retreat":
                    output.Dir = SafeAhead(_retreat) ? _retreat : 0;
                    break;
            }
            output.Aim = AimPt;
            return output;
        }

        /// <summary>bot.gd:145-191 _search: candidates until the tick's budget is spent.</summary>
        void Search()
        {
            long t0 = _mode.Host.TicksUsec();
            var o = _mode.Muzzle(_u);
            while (Ci < Cands.Count && _mode.Host.TicksUsec() - t0 < BudgetUs)
            {
                var c = Cands[Ci];
                Ci += 1;
                int wi = c.Wi;
                var w = Weapons.List[wi];
                switch (w.Kind)
                {
                    case "launched":
                    case "thrown":
                    {
                        double rad = GdMath.DegToRad(c.A);
                        var dir = new Vector2((float)(System.Math.Cos(rad) * c.Side), (float)System.Math.Sin(rad));
                        bool fine = c.Step < Coarse;
                        var r = SimShot(o, dir, c.P, w, c.Fz, c.Step);
                        if (r != null)
                        {
                            var d = new BotShot { Wi = wi, Dir = dir, P = c.P, Fuse = c.Fz, At = r.Value.P, Tx = r.Value.P.X, Score = r.Value.Score };
                            if (fine)
                            {
                                if (r.Value.Score > BestFine.Score)
                                    BestFine = d;
                            }
                            else
                            {
                                CoarseHits.Add((r.Value.Score, c));
                            }
                        }
                        break;
                    }
                    case "hitscan":
                    {
                        var e = _mode.UnitById(c.Target);
                        if (e == null || !e.Alive)
                            continue;
                        Vector2 to = e.Center() - o;
                        if (to.LengthGd() > (w.Range ?? 0.0))
                            continue;
                        var tr = Sim.Trace(_mode.Terrain, o, to.Normalized(), w.Range ?? 0.0, _alive, _u.Id);
                        if (tr.Unit == e.Id)
                        {
                            double dmg = (double)(w.Dmg ?? 0) * (double)(w.Shots ?? 1);
                            double s = dmg + (e.Hp <= dmg ? 25.0 : 0.0) + (e.Y - _mode.Sea < 3.0 ? 8.0 : 0.0);
                            Offer(s, new BotShot { Wi = wi, Dir = to.Normalized(), P = 1.0, Fuse = 3, At = e.Center(), Tx = e.X, Target = e.Id });
                        }
                        break;
                    }
                    case "strike":
                    {
                        var e = _mode.UnitById(c.Target);
                        if (e == null || !e.Alive)
                            continue;
                        double s = 0.0;
                        int n = w.Bombs ?? 0;
                        double radius = w.Radius ?? 0.0;
                        for (int k = 0; k < n; k++)
                        {
                            double bx = e.X + (k - (n - 1) * 0.5) * (w.Spacing ?? 0.0);
                            foreach (var v in _alive)
                            {
                                double dd = System.Math.Abs(v.X - bx);
                                if (dd < radius + 0.5)
                                {
                                    double dmg = (double)(w.Dmg ?? 0) * (1.0 - dd / (radius + 0.5)) * 0.7;
                                    s += v.Squad == _u.Squad ? -dmg * 1.6 : dmg;
                                }
                            }
                        }
                        Offer(s * 0.75, new BotShot { Wi = wi, Dir = new Vector2(0, -1), P = 1.0, Fuse = 3, At = new Vector2((float)e.X, (float)e.Y), Tx = e.X,
                            Strike = new Vector2((float)e.X, (float)(e.Y + 2.0)) });
                        break;
                    }
                }
            }
        }

        /// <summary>bot.gd:195-205 _sim: simulate one shot and score its landing (null = useless: sea, off the map,
        /// muzzle in the dirt).</summary>
        (double Score, Vector2 P)? SimShot(Vector2 o, Vector2 dir, double power, WeaponRow w, int fz, double step)
        {
            var start = o + dir * 0.6f;
            if (_mode.Terrain.IsSolid(start.X, start.Y))
                return null;
            var hits = w.Kind == "launched" ? _alive : new List<Unit>();
            var r = Sim.Predict(_mode.Terrain, start.X, start.Y, dir * (float)(w.Speed ?? 0.0) * (float)power, _mode.Wind, w.Wind ?? 0.0,
                w.Bounce ?? 0.0, w.Kind == "thrown" ? (double)fz : -1.0, _mode.Sea, hits, _u.Id, 7.0, step);
            if (!(r.How == "hit" || r.How == "fuse"))
                return null;
            return (Score(r.P, w), r.P);
        }

        /// <summary>bot.gd:208-224 _score.</summary>
        double Score(Vector2 p, WeaponRow w)
        {
            double s = 0.0;
            foreach (var v in _alive)
            {
                var hit = Sim.BlastOn(v, p, w.Radius ?? 0.0, w.Dmg ?? 0, w.Knock ?? 0.0);
                double d = hit.Dmg;
                if (d <= 0.0)
                    continue;
                if (v.Squad == _u.Squad)
                {
                    s -= d * 1.6;
                }
                else
                {
                    s += d;
                    if (v.Hp <= d)
                        s += 25.0;
                    else if (v.Y - _mode.Sea < 3.0)
                        s += 8.0;
                }
            }
            return s;
        }

        /// <summary>bot.gd:227-230 _offer.</summary>
        void Offer(double score, BotShot d)
        {
            if (score > Best.Score)
            {
                d.Score = score;
                Best = d;
            }
        }

        /// <summary>bot.gd:234-244 _start_refine: around the best 3 coarse shots, at the server's own step rate.</summary>
        void StartRefine()
        {
            Refining = true;
            GodotIntroSort.Sort(CoarseHits, (x, y) => x.Score > y.Score);   // (hundreds of rows with tied scores: Godot's exact order)
            int lim = System.Math.Min(3, CoarseHits.Count);
            for (int i = 0; i < lim; i++)
            {
                var e = CoarseHits[i];
                if (e.Score <= 0.0)
                    continue;
                var c = e.Cand;
                foreach (double da in new[] { -4.0, -2.0, 0.0, 2.0, 4.0 })
                {
                    foreach (double dp in new[] { -0.1, -0.05, 0.0, 0.05, 0.1 })
                        Cands.Add(new BotCand { Wi = c.Wi, Side = c.Side, A = c.A + da, P = GdMath.Clamp(c.P + dp, 0.05, 1.0), Fz = c.Fz, Step = Sim.DT });
                }
            }
        }

        /// <summary>bot.gd:247-283 _decide: the best shot (or a short walk, or skip), with skill noise.</summary>
        void Decide()
        {
            if (BestFine.Score > Best.Score || (Best.Wi == null && BestFine.Wi != null))
                Best = BestFine;
            if (Best.Score < 12.0 && !Walked && Total < 1.5)
            {
                Unit? near = null;
                double nd = double.PositiveInfinity;
                foreach (var v in _alive)
                {
                    if (v.Squad != _u.Squad && System.Math.Abs(v.X - _u.X) < nd)
                    {
                        nd = System.Math.Abs(v.X - _u.X);
                        near = v;
                    }
                }
                WalkDir = near == null ? 0 : (near.X > _u.X ? 1 : -1);
                if (WalkDir != 0 && SafeAhead(WalkDir))
                {
                    St = "walk";
                    WalkT = _mode.Host.Random.RandfRange(0.8, 1.4);
                    return;
                }
                Walked = true;
            }
            if (Best.Score <= 0.0)
            {
                _mode.Pick(Weapons.IndexOf("skip"), 3);
                AimPt = _mode.Muzzle(_u) + new Vector2((float)(_u.Facing * 4.0), 1.0f);
                St = "fire";
                return;
            }
            int bwi = Best.Wi!.Value;
            _mode.Pick(bwi, Best.Fuse);
            string kind = Weapons.List[bwi].Kind;
            if (kind == "launched" || kind == "thrown")
                Pred = Best.At;
            var dir = Best.Dir;
            Power = Best.P;
            // skill noise (a sharp bot barely misses, a sloppy one overshoots)
            double e = 1.0 - Skill;
            if (e > 0.0)
            {
                dir = dir.Rotated(GdMath.DegToRad(_mode.Host.Random.Randfn(0.0, e * 6.0)));
                Power = GdMath.Clamp(Power + _mode.Host.Random.Randfn(0.0, e * 0.07), 0.05, 1.0);
            }
            var o = _mode.Muzzle(_u);
            AimPt = Best.Strike ?? (o + dir * 5.0f);
            St = "aim";
            T = 0.0;
            AimWait = GdMath.Clamp(TurnCap - Total - Power * Match.ChargeT, 0.1, 0.5);
        }

        /// <summary>bot.gd:289-293 _retarget.</summary>
        void Retarget()
        {
            var e = _mode.UnitById(Best.Target ?? 0);
            if (e != null && e.Alive)
            {
                var o = _mode.Muzzle(_u);
                AimPt = o + (e.Center() - o).Normalized() * 5.0f;
            }
        }

        /// <summary>bot.gd:297-303 _safe_ahead: ground ahead, not dropping towards the sea.</summary>
        bool SafeAhead(int dir)
        {
            if (dir == 0)
                return false;
            double x = _u.X + dir * 1.2;
            double sy = Sim.SurfaceBelow(_mode.Terrain, x, _u.Y + 0.6, 4.0);
            return !double.IsNaN(sy) && sy > _mode.Sea + 1.5;
        }
    }

    /// <summary>Godot's SortArray (core/templates/sort_array.h, 4.7.2) as Array.sort_custom runs it: introsort (median
    /// of 3, depth 2*log2(n), heap sort fallback) then a final insertion sort. Not stable: with ties the order is
    /// Godot's own, which GdSort.Custom (stable) does not reproduce past 16 rows. The bot's coarse list has hundreds
    /// of tied scores and picks the first 3, so the exact order decides the shot.</summary>
    internal static class GodotIntroSort
    {
        const int Threshold = 16;

        public static void Sort<T>(List<T> list, System.Func<T, T, bool> less)
        {
            var a = list.ToArray();
            if (a.Length != 0)
            {
                Introsort(a, 0, a.Length, Bitlog(a.Length) * 2, less);
                FinalInsertionSort(a, 0, a.Length, less);
            }
            for (int i = 0; i < a.Length; i++)
                list[i] = a[i];
        }

        static int Bitlog(int n)
        {
            int k;
            for (k = 0; n != 1; n >>= 1)
                ++k;
            return k;
        }

        static T MedianOf3<T>(T a, T b, T c, System.Func<T, T, bool> less)
        {
            if (less(a, b))
            {
                if (less(b, c))
                    return b;
                if (less(a, c))
                    return c;
                return a;
            }
            if (less(a, c))
                return a;
            if (less(b, c))
                return c;
            return b;
        }

        static void PushHeap<T>(int first, int hole, int top, T value, T[] a, System.Func<T, T, bool> less)
        {
            int parent = (hole - 1) / 2;
            while (hole > top && less(a[first + parent], value))
            {
                a[first + hole] = a[first + parent];
                hole = parent;
                parent = (hole - 1) / 2;
            }
            a[first + hole] = value;
        }

        static void AdjustHeap<T>(int first, int hole, int len, T value, T[] a, System.Func<T, T, bool> less)
        {
            int top = hole;
            int second = 2 * hole + 2;
            while (second < len)
            {
                if (less(a[first + second], a[first + (second - 1)]))
                    second--;
                a[first + hole] = a[first + second];
                hole = second;
                second = 2 * (second + 1);
            }
            if (second == len)
            {
                a[first + hole] = a[first + (second - 1)];
                hole = second - 1;
            }
            PushHeap(first, hole, top, value, a, less);
        }

        static void PopHeap<T>(int first, int last, int result, T value, T[] a, System.Func<T, T, bool> less)
        {
            a[result] = a[first];
            AdjustHeap(first, 0, last - first, value, a, less);
        }

        static void MakeHeap<T>(int first, int last, T[] a, System.Func<T, T, bool> less)
        {
            if (last - first < 2)
                return;
            int len = last - first;
            int parent = (len - 2) / 2;
            while (true)
            {
                AdjustHeap(first, parent, len, a[first + parent], a, less);
                if (parent == 0)
                    return;
                parent--;
            }
        }

        static void PartialSort<T>(int first, int last, int middle, T[] a, System.Func<T, T, bool> less)
        {
            MakeHeap(first, middle, a, less);
            for (int i = middle; i < last; i++)
            {
                if (less(a[i], a[first]))
                    PopHeap(first, middle, i, a[i], a, less);
            }
            while (middle - first > 1)   // sort_heap
            {
                PopHeap(first, middle - 1, middle - 1, a[middle - 1], a, less);
                middle--;
            }
        }

        static int Partitioner<T>(int first, int last, T pivot, T[] a, System.Func<T, T, bool> less)
        {
            while (true)
            {
                while (less(a[first], pivot))
                    first++;
                last--;
                while (less(pivot, a[last]))
                    last--;
                if (!(first < last))
                    return first;
                (a[first], a[last]) = (a[last], a[first]);
                first++;
            }
        }

        static void Introsort<T>(T[] a, int first, int last, int maxDepth, System.Func<T, T, bool> less)
        {
            while (last - first > Threshold)
            {
                if (maxDepth == 0)
                {
                    PartialSort(first, last, last, a, less);
                    return;
                }
                maxDepth--;
                int cut = Partitioner(first, last, MedianOf3(a[first], a[first + (last - first) / 2], a[last - 1], less), a, less);
                Introsort(a, cut, last, maxDepth, less);
                last = cut;
            }
        }

        static void UnguardedLinearInsert<T>(int last, T value, T[] a, System.Func<T, T, bool> less)
        {
            int next = last - 1;
            while (less(value, a[next]))
            {
                a[last] = a[next];
                last = next;
                next--;
            }
            a[last] = value;
        }

        static void LinearInsert<T>(int first, int last, T[] a, System.Func<T, T, bool> less)
        {
            T val = a[last];
            if (less(val, a[first]))
            {
                for (int i = last; i > first; i--)
                    a[i] = a[i - 1];
                a[first] = val;
            }
            else
            {
                UnguardedLinearInsert(last, val, a, less);
            }
        }

        static void InsertionSort<T>(int first, int last, T[] a, System.Func<T, T, bool> less)
        {
            if (first == last)
                return;
            for (int i = first + 1; i != last; i++)
                LinearInsert(first, i, a, less);
        }

        static void FinalInsertionSort<T>(T[] a, int first, int last, System.Func<T, T, bool> less)
        {
            if (last - first > Threshold)
            {
                InsertionSort(first, first + Threshold, a, less);
                for (int i = first + Threshold; i != last; i++)
                    UnguardedLinearInsert(i, a[i], a, less);
            }
            else
            {
                InsertionSort(first, last, a, less);
            }
        }
    }
}
