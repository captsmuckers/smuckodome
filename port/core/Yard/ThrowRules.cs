using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's throw games, server side (scripts/lobby/throws.gd): beanbags thrown from one line at the
    /// CORNHOLE board (hole 3, board 1, first to 21: a personal tally) and five TIN CANS on a plank (all down: a
    /// moment, then they stand back up).
    /// </summary>
    public sealed class ThrowRules
    {
        readonly IYardWorld _w;

        public readonly List<int> Bags = new List<int>();
        public readonly GdDict<int, Vector3> Homes = new GdDict<int, Vector3>();
        public readonly GdDict<int, int> HeldBy = new GdDict<int, int>();
        public sealed class Throw
        {
            public int By;
            public double T;
            public int Cans;
        }
        /// <summary>_thrown: bag eid -&gt; {by, t, cans}.</summary>
        public readonly GdDict<int, Throw> Thrown = new GdDict<int, Throw>();
        public readonly GdDict<int, double> Back = new GdDict<int, double>();
        public readonly GdDict<int, double> Idle = new GdDict<int, double>();
        /// <summary>pid -&gt; cornhole points toward 21.</summary>
        public readonly GdDict<int, int> Points = new GdDict<int, int>();
        public int Holes;
        public int OnBoardN;
        public int Wins;
        public readonly List<int> Cans = new List<int>();
        public readonly List<Vector3> CanSpots = new List<Vector3>();
        public double CanT;
        /// <summary>seconds since every can went down (-1 = not all down).</summary>
        public double AllDown = -1.0;
        public int LastBy;
        public double LastT = 99.0;
        public int Clears;
        public int CanResets;
        public double SyncT;
        /// <summary>_sent: pid -&gt; the last {"pts"} sent.</summary>
        public readonly GdDict<int, int> Sent = new GdDict<int, int>();

        public ThrowRules(IYardWorld w) { _w = w; }

        static readonly Vector3 Zero3 = Vector3.Zero;

        /// <summary>throws.gd:47-58 server_start: four beanbags, five cans.</summary>
        public void ServerStart()
        {
            double[] xs = { -28.0, -26.5, -21.0, -19.5 };
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3((float)xs[i], 0.2f, (float)(YardGames.ThrowLineZ + 0.8));
                var b = _w.Spawn("prop", "beanbag", at, Zero3);
                Bags.Add(b.Eid);
                Homes[b.Eid] = at;
            }
            for (int i = 0; i < YardGames.CanN; i++)
            {
                CanSpots.Add(new Vector3((float)(YardGames.CanPlank.X - 1.0 + i * 0.5), (float)(YardGames.CanPlank.Y + 0.12), YardGames.CanPlank.Z));
                Cans.Add(SpawnCan(CanSpots[i]).Eid);
            }
        }

        YardBody SpawnCan(Vector3 at) => _w.Spawn("prop", "can", at, Zero3);

        /// <summary>throws.gd:67-71 tick.</summary>
        public void Tick(double dt)
        {
            LastT += dt;
            TickBags(dt);
            TickCans(dt);
            Sync(dt);
        }

        /// <summary>throws.gd:76-84 _home.</summary>
        public void Home(int id)
        {
            var e = _w.Alive(id);
            if (e == null)
                return;
            _w.Drop(e);
            _w.Fx("poof", e.Pos, 0.3);
            YardOps.Put(_w, e, Homes[id], Zero3);
            Back.Remove(id);
            Idle.Remove(id);
        }

        /// <summary>throws.gd:87-122 _tick_bags.</summary>
        public void TickBags(double dt)
        {
            foreach (int id in Back.Keys())
            {
                if (!Back.ContainsKey(id))
                    continue;
                Back[id] -= dt;
                if (Back[id] <= 0.0)
                    Home(id);
            }
            foreach (int id in Bags)
            {
                var e = _w.Alive(id);
                if (e == null)
                    continue;
                if (e.Grabbers > 0)
                {
                    HeldBy[id] = e.LastToucher;
                    Thrown.Remove(id);
                    Back.Remove(id);
                    Idle[id] = 0.0;
                    continue;
                }
                if (HeldBy.ContainsKey(id))   // just thrown (or dropped)
                {
                    int by = HeldBy[id];
                    HeldBy.Remove(id);
                    if (by != 0)
                    {
                        Thrown[id] = new Throw { By = by, T = 0.0, Cans = CansDown() };
                        LastBy = by;
                        LastT = 0.0;
                    }
                }
                var pos = e.Pos;
                if (Thrown.ContainsKey(id))
                {
                    var th = Thrown[id];
                    th.T += dt;
                    bool inHole = Math.Abs((double)pos.X - YardGames.Hole.X) < YardGames.HoleW * 0.5 && Math.Abs((double)pos.Z - YardGames.Hole.Z) < YardGames.HoleW * 0.5
                        && pos.Y < YardGames.BoardH - 0.04;
                    bool resting = th.T > 0.4 && e.Vel.LengthGd() < 0.3;
                    if (inHole || resting || th.T > 5.0)
                    {
                        Thrown.Remove(id);
                        Landed(th.By, pos, inHole, th.Cans);
                        if (pos.Z < YardGames.ThrowLineZ - 0.5)
                            Back[id] = YardGames.BagBack;
                    }
                    continue;
                }
                // Lying around somewhere else: back to the line after a while
                bool far = pos.DistanceTo(Homes[id]) > 1.5;
                Idle[id] = far ? Idle.Get(id, 0.0) + dt : 0.0;
                if (Idle[id] > 12.0 || pos.Y < -3.0)
                    Home(id);
            }
        }

        /// <summary>throws.gd:125-127 _on_board.</summary>
        public static bool OnBoard(Vector3 p)
        {
            var c = YardGames.HoleBoard;
            return Math.Abs((double)p.X - c.X) < YardGames.BoardSize.X * 0.5 && Math.Abs((double)p.Z - c.Z) < YardGames.BoardSize.Y * 0.5
                && p.Y > YardGames.BoardH - 0.05 && p.Y < YardGames.BoardH + 0.35;
        }

        /// <summary>throws.gd:130-156 _landed.</summary>
        public void Landed(int by, Vector3 pos, bool inHole, int cansBefore)
        {
            int pts = 0;
            if (inHole)
            {
                pts = YardGames.HolePts;
                Holes++;
                _w.Fx("poof", YardGames.Hole + GdVec.Up * 0.3f, 0.6);
                _w.Sfx("kart_item", YardGames.Hole, 1.0, 1.1);
            }
            else if (OnBoard(pos))
            {
                pts = YardGames.BoardPts;
                OnBoardN++;
                _w.Sfx("click", pos, 0.8, 1.0);
            }
            if (pts > 0 && _w.HasPlayer(by))
            {
                int total = Points.Get(by, 0) + pts;
                if (total >= YardGames.WinPts)
                {
                    Wins++;
                    Points[by] = 0;
                    _w.Note(by, "21! CORNHOLE CHAMP", true);
                    _w.Announce(GdFormat.F("%s won a game of cornhole", _w.PNameOf(by)));
                    _w.Sfx("jingle", YardGames.Hole, 1.0, 1.0);
                }
                else
                {
                    Points[by] = total;
                    _w.Note(by, GdFormat.F("%s  +%d   (%d / %d)", inHole ? "CORNHOLE!" : "On the board", pts, total, YardGames.WinPts), inHole);
                }
                return;
            }
            // Near the cans? Say how many it got.
            int got = CansDown() - cansBefore;
            if (got > 0 && _w.HasPlayer(by) && AllDown < 0.0)
                _w.Note(by, GdFormat.F("%d can%s!", got, got == 1 ? "" : "s"), false);
        }

        /// <summary>throws.gd:161-163 _can_down (e null = down).</summary>
        public static bool CanDown(YardBody? e, Vector3 spot)
        {
            return e == null || e.Pos.Y < spot.Y - 0.12 || e.Up.Dot(GdVec.Up) < 0.6
                || new Vector2(e.Pos.X - spot.X, e.Pos.Z - spot.Z).LengthGd() > 0.35;
        }

        /// <summary>throws.gd:166-171 _cans_down.</summary>
        public int CansDown()
        {
            int n = 0;
            for (int i = 0; i < Cans.Count; i++)
                if (CanDown(_w.Alive(Cans[i]), CanSpots[i]))
                    n++;
            return n;
        }

        /// <summary>throws.gd:174-194 _tick_cans.</summary>
        public void TickCans(double dt)
        {
            int down = CansDown();
            if (AllDown >= 0.0)
            {
                AllDown += dt;
                if (AllDown > YardGames.CanReset)
                    ResetCans();
                return;
            }
            if (down == Cans.Count)
            {
                AllDown = 0.0;
                Clears++;
                int by = LastT < 5.0 ? LastBy : 0;
                _w.Fx("boom", YardGames.CanPlank + GdVec.Up * 0.3f, 0.5);
                _w.Sfx("announce_big", YardGames.CanPlank, 1.0, 1.2);
                if (by != 0 && _w.HasPlayer(by))
                {
                    _w.Note(by, "ALL CANS DOWN!", true);
                    _w.Announce(GdFormat.F("%s cleared the tin cans", _w.PNameOf(by)));
                }
                return;
            }
            CanT = down > 0 && Thrown.IsEmpty ? CanT + dt : 0.0;
            if (CanT > YardGames.CanIdle)
                ResetCans();
        }

        /// <summary>throws.gd:197-207 _reset_cans.</summary>
        public void ResetCans()
        {
            CanResets++;
            AllDown = -1.0;
            CanT = 0.0;
            for (int i = 0; i < Cans.Count; i++)
            {
                var e = _w.Alive(Cans[i]);
                if (e == null)
                {
                    Cans[i] = SpawnCan(CanSpots[i]).Eid;
                    continue;
                }
                _w.Drop(e);
                YardOps.Put(_w, e, CanSpots[i], Zero3);
            }
            _w.Fx("poof", YardGames.CanPlank + GdVec.Up * 0.2f, 0.5);
        }

        /// <summary>throws.gd:212-221 _sync: {"pts"} to each player when it changed (every 0.3 s).</summary>
        public void Sync(double dt)
        {
            SyncT += dt;
            if (SyncT < 0.3)
                return;
            SyncT = 0.0;
            foreach (var p in _w.Players)
            {
                int pts = Points.Get(p.PeerId, 0);
                if (!Sent.ContainsKey(p.PeerId) || Sent[p.PeerId] != pts)
                {
                    Sent[p.PeerId] = pts;
                    _w.Me(p.PeerId, "throws", new[] { new KeyValuePair<string, object>("pts", (long)pts) });
                }
            }
        }

        /// <summary>throws.gd:229-235 prompt: the CORNHOLE tally while you hold a beanbag at the throw games.
        /// mePts: the last _c_me "pts" (null = none yet).</summary>
        public static string Prompt(string heldToy, Vector3 pos, long? mePts)
        {
            if (heldToy != "beanbag")
                return "";
            if (pos.X < -23.5)
                return GdFormat.F("CORNHOLE %d/%d", mePts ?? 0, YardGames.WinPts);
            return "";
        }
    }
}
