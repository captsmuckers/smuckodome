using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's courts, server side (scripts/lobby/courts.gd): the basketball half-court (make detector, SWISH,
    /// personal streaks, the best streak on a board) and the 6-pin bowling lane (pins reset by themselves, STRIKE /
    /// SPARE, the fallen pins swept onto a rack for the second ball). The engine side keeps the bodies in
    /// <see cref="IYardWorld"/> and calls <see cref="Tick"/> every physics tick.
    /// </summary>
    public sealed class CourtRules
    {
        readonly IYardWorld _w;

        public readonly List<int> Balls = new List<int>();
        public readonly List<Vector3> BallHome = new List<Vector3>();
        /// <summary>_shot: ball eid -&gt; who shot it (a shot in the air).</summary>
        public readonly GdDict<int, int> Shot = new GdDict<int, int>();
        public readonly GdDict<int, double> PrevY = new GdDict<int, double>();
        public readonly GdDict<int, int> HeldBy = new GdDict<int, int>();
        public readonly GdDict<int, double> BallIdleT = new GdDict<int, double>();
        /// <summary>pid -&gt; makes in a row.</summary>
        public readonly GdDict<int, int> Streak = new GdDict<int, int>();
        /// <summary>best: [n, name].</summary>
        public int BestN;
        public string BestName = "";
        public int Makes;
        public int Swishes;

        public readonly List<int> Pins = new List<int>();
        public readonly List<Vector3> PinSpots = new List<Vector3>();
        public int BowlBall;
        /// <summary>"ready", "rolling", "settle".</summary>
        public string BowlState = "ready";
        public double BowlT;
        public int BowlRoll;
        public int Bowler;
        public double KnockT;
        /// <summary>bowl_log: [what, pins down] per roll (labs).</summary>
        public readonly List<(string What, int Down)> BowlLog = new List<(string, int)>();
        public int Resets;
        public double BoardT;
        public string HoopText = "BEST STREAK\n-";
        public string LaneText = "LAST ROLL\n-";

        public CourtRules(IYardWorld w) { _w = w; }

        static readonly Vector3 Zero3 = Vector3.Zero;
        static readonly Vector3 PinLie = new Vector3(90, 0, 0);

        /// <summary>courts.gd:60-71 server_start: two basketballs, six pins, the bowling ball.</summary>
        public void ServerStart()
        {
            for (int i = 0; i < 2; i++)
            {
                var home = new Vector3((float)(YardGames.Court.X - 1.0 + i * 2.0), 0.4f, (float)(YardGames.Court.Z + 3.5));
                var b = _w.Spawn("prop", "basketball", home, Zero3);
                Balls.Add(b.Eid);
                BallHome.Add(home);
            }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < i + 1; j++)
                    PinSpots.Add(new Vector3((float)(YardGames.LaneX + (j - i * 0.5) * YardGames.PinGap), (float)(YardGames.PinH * 0.5 + 0.06),
                        (float)(YardGames.PinZ - i * YardGames.PinGap * 0.87)));
            foreach (var sp in PinSpots)
                Pins.Add(SpawnPin(sp).Eid);
            BowlBall = SpawnBowlBall().Eid;
        }

        YardBody SpawnPin(Vector3 at) => _w.Spawn("prop", "pin", at, Zero3);
        YardBody SpawnBowlBall() => _w.Spawn("prop", "bowling", YardGames.BallHome, Zero3);

        /// <summary>courts.gd:93-99 tick.</summary>
        public void Tick(double dt)
        {
            TickHoop(dt);
            TickLane(dt);
            BoardT -= dt;
            if (BoardT <= 0.0)
            {
                BoardT = 3.0;   // late joiners
                _w.Boards(HoopText, LaneText);
            }
        }

        /// <summary>courts.gd:104-146 _tick_hoop.</summary>
        public void TickHoop(double dt)
        {
            var rim = YardGames.Hoop;
            for (int i = 0; i < Balls.Count; i++)
            {
                var b = _w.Alive(Balls[i]);
                if (b == null)
                {
                    Balls[i] = _w.Spawn("prop", "basketball", BallHome[i], Zero3).Eid;
                    continue;
                }
                int id = b.Eid;
                var pos = b.Pos;
                double py = PrevY.Get(id, pos.Y);
                PrevY[id] = pos.Y;
                if (b.Grabbers > 0)
                {
                    HeldBy[id] = b.LastToucher;
                    Shot.Remove(id);
                    BallIdleT[id] = 0.0;
                    continue;
                }
                if (HeldBy.ContainsKey(id))   // just let go: a shot (if they're on the court)
                {
                    int by0 = HeldBy[id];
                    HeldBy.Remove(id);
                    if (by0 != 0 && OnCourt(pos) && pos.DistanceTo(rim) > 1.2)
                        Shot[id] = by0;
                }
                // Through the hoop: crossing the rim plane going down, inside the ring.
                double flat = new Vector2(pos.X - rim.X, pos.Z - rim.Z).LengthGd();
                if (py >= rim.Y && pos.Y < rim.Y && b.Vel.Y < 0.0 && flat < YardGames.RimR - YardGames.BallR * 0.6)
                {
                    int by = Shot.ContainsKey(id) ? Shot[id] : b.LastToucher;
                    Shot.Remove(id);
                    Score(by, flat < 0.16);
                }
                else if (Shot.ContainsKey(id) && pos.Y < YardGames.StreakResetY)
                {
                    int by = Shot[id];
                    Shot.Remove(id);
                    if (Streak.Get(by, 0) >= 2)
                        _w.Note(by, GdFormat.F("Streak over at %d", Streak[by]), false);
                    Streak[by] = 0;
                }
                // Lost balls go back
                bool lost = !OnCourt(pos) || pos.Y < -2.0;
                BallIdleT[id] = lost ? BallIdleT.Get(id, 0.0) + dt : 0.0;
                if (BallIdleT[id] > YardGames.BallIdle || pos.Y < -5.0)
                {
                    BallIdleT[id] = 0.0;
                    _w.Fx("poof", pos, 0.4);
                    YardOps.Put(_w, b, BallHome[i], Zero3);
                }
            }
        }

        /// <summary>courts.gd:149-151 _on_court.</summary>
        public static bool OnCourt(Vector3 p)
        {
            var c = YardGames.Court;
            return Math.Abs((double)p.X - c.X) < YardGames.CourtSize.X * 0.5 + 1.0 && Math.Abs((double)p.Z - c.Z) < YardGames.CourtSize.Y * 0.5 + 1.0;
        }

        /// <summary>courts.gd:154-174 _score.</summary>
        public void Score(int by, bool swish)
        {
            Makes++;
            if (swish)
                Swishes++;
            _w.Fx("poof", YardGames.Hoop + GdVec.Down * 0.3f, 0.6);
            _w.Sfx(swish ? "announce_big" : "kart_item", YardGames.Hoop, 1.0, 1.0);
            if (by == 0 || !_w.HasPlayer(by))
                return;
            int n = Streak.Get(by, 0) + 1;
            Streak[by] = n;
            string who = _w.PNameOf(by);
            string word = swish ? "SWISH!" : "BUCKET!";
            _w.Note(by, GdFormat.F("%s  %s", word, n > 1 ? GdFormat.F("%d in a row", n) : "Keep it going"), true);
            if (n >= 3 || swish)
                _w.Announce(GdFormat.F("%s: %s%s", who, word, n > 1 ? GdFormat.F(" (%d in a row)", n) : ""));
            if (n > BestN)
            {
                BestN = n;
                BestName = who;
                HoopText = GdFormat.F("BEST STREAK\n%d by %s", n, who);
                _w.Boards(HoopText, LaneText);
            }
        }

        /// <summary>courts.gd:179-181 _pin_down (e null = down).</summary>
        public static bool PinDown(YardBody? e, Vector3 spot)
        {
            return e == null || e.Up.Dot(GdVec.Up) < 0.75 || new Vector2(e.Pos.X - spot.X, e.Pos.Z - spot.Z).LengthGd() > 0.3
                || e.Pos.Y < 0.0;
        }

        /// <summary>courts.gd:184-224 _tick_lane.</summary>
        public void TickLane(double dt)
        {
            var ball = _w.Alive(BowlBall);
            if (ball == null)
            {
                BowlBall = SpawnBowlBall().Eid;
                return;
            }
            var bp = ball.Pos;
            bool inLane = Math.Abs((double)bp.X - YardGames.LaneX) < YardGames.LaneW * 0.5 + 0.1 && bp.Z < YardGames.FoulZ && bp.Z > YardGames.BackstopZ;
            BowlT += dt;
            switch (BowlState)
            {
                case "ready":
                {
                    if (ball.Grabbers <= 0 && inLane && ball.Vel.Z < -1.0)
                    {
                        BowlState = "rolling";
                        BowlT = 0.0;
                        Bowler = ball.LastToucher;
                        KnockT = 0.0;
                        return;
                    }
                    // Somebody knocked the pins over by hand (or walked through them): put them back.
                    int down = 0;
                    for (int i = 0; i < Pins.Count; i++)
                    {
                        var e = _w.Alive(Pins[i]);
                        if (e == null || (!e.Freeze && PinDown(e, PinSpots[i])))
                            down++;
                    }
                    KnockT = down > 0 ? KnockT + dt : 0.0;
                    if (KnockT > 4.0)
                    {
                        KnockT = 0.0;
                        ResetPins(true);
                    }
                    // A ball lying off the approach goes back to the ball return.
                    if (ball.Grabbers <= 0 && bp.DistanceTo(YardGames.BallHome) > 1.0 && ball.Vel.LengthGd() < 0.2)
                    {
                        BallIdleT[BowlBall] = BallIdleT.Get(BowlBall, 0.0) + dt;
                        if (BallIdleT[BowlBall] > 6.0)
                            BallBack(ball);
                    }
                    else
                        BallIdleT[BowlBall] = 0.0;
                    break;
                }
                case "rolling":
                {
                    bool atPins = bp.Z < YardGames.PinZ + 0.6;
                    bool stopped = ball.Vel.LengthGd() < 0.3 && BowlT > 1.0;
                    if (atPins || stopped || BowlT > YardGames.BowlMaxRoll || ball.Grabbers > 0)
                    {
                        BowlState = "settle";
                        BowlT = 0.0;
                    }
                    break;
                }
                case "settle":
                    if (BowlT > YardGames.BowlSettle)
                        Count();
                    break;
            }
        }

        /// <summary>courts.gd:227-272 _count.</summary>
        public void Count()
        {
            int standing = 0;
            var fell = new List<int>();
            for (int i = 0; i < Pins.Count; i++)
            {
                var e = _w.Alive(Pins[i]);
                if (e != null && e.Freeze)
                    continue;   // swept after the first ball
                if (PinDown(e, PinSpots[i]))
                    fell.Add(i);
                else
                    standing++;
            }
            string who = Bowler != 0 ? _w.PNameOf(Bowler) : "Somebody";
            string what;
            if (standing == 0 && BowlRoll == 0)
                what = "STRIKE!";
            else if (standing == 0)
                what = "SPARE!";
            else if (fell.Count == 0)
                what = BowlRoll == 0 ? "Gutter ball. (There are no gutters.)" : "Missed them all";
            else
                what = GdFormat.F("%d pin%s", fell.Count, fell.Count == 1 ? "" : "s");
            BowlLog.Add((what, fell.Count));
            if (Bowler != 0)
                _w.Note(Bowler, what, standing == 0);
            if (standing == 0)
            {
                _w.Announce(GdFormat.F("%s bowled a %s", who, GdStrings.TrimSuffix(what, "!")));
                _w.Fx("boom", new Vector3((float)YardGames.LaneX, 0.8f, (float)(YardGames.PinZ - 0.5)), 0.6);
            }
            LaneText = GdFormat.F("LAST ROLL\n%s: %s", who, GdStrings.TrimSuffix(what, " (There are no gutters.)"));
            _w.Boards(HoopText, LaneText);
            var ball = _w.Alive(BowlBall);
            if (ball != null)
                BallBack(ball);
            if (standing == 0 || BowlRoll == 1)
            {
                BowlRoll = 0;
                ResetPins(false);
            }
            else
            {
                BowlRoll = 1;
                // Sweep the fallen pins onto the rack by the lane for the second ball.
                for (int k = 0; k < fell.Count; k++)
                {
                    var e = _w.Alive(Pins[fell[k]]);
                    if (e == null)
                        continue;
                    _w.Drop(e);
                    YardOps.Put(_w, e, new Vector3((float)(YardGames.LaneX + 2.0), 0.2f, (float)(YardGames.PinZ - 1.4 + k * 0.4)), PinLie);
                    YardOps.SetFreeze(_w, e, true);
                }
            }
            BowlState = "ready";
            BowlT = 0.0;
        }

        /// <summary>courts.gd:275-287 _reset_pins.</summary>
        public void ResetPins(bool quiet)
        {
            Resets++;
            for (int i = 0; i < Pins.Count; i++)
            {
                var e = _w.Alive(Pins[i]);
                if (e == null)
                {
                    Pins[i] = SpawnPin(PinSpots[i]).Eid;
                    continue;
                }
                _w.Drop(e);
                YardOps.SetFreeze(_w, e, false);
                YardOps.Put(_w, e, PinSpots[i], Zero3);
            }
            BowlRoll = 0;
            if (!quiet)
                _w.Fx("poof", new Vector3((float)YardGames.LaneX, 0.4f, (float)(YardGames.PinZ - 0.4)), 0.8);
        }

        /// <summary>courts.gd:290-294 _ball_back.</summary>
        public void BallBack(YardBody ball)
        {
            BallIdleT[BowlBall] = 0.0;
            _w.Drop(ball);
            _w.Fx("poof", ball.Pos, 0.4);
            YardOps.Put(_w, ball, YardGames.BallHome, Zero3);
        }

        /// <summary>courts.gd:300-307 prompt, for the toy in your hands ("" = nothing).</summary>
        public static string Prompt(string heldToy)
        {
            switch (heldToy)
            {
                case "basketball":
                    return "={slap} shoot    {grab} let go: drop";
                case "bowling":
                    return "={slap} bowl    {grab} let go: drop";
            }
            return "";
        }
    }
}
