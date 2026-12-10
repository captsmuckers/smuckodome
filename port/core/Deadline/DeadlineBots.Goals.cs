using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A bot's goal: where to stand and which button to press there (game.gd's [spot, bid]).</summary>
    public readonly struct BotGoal
    {
        public readonly Vector2 Spot;
        public readonly string Bid;

        public BotGoal(Vector2 spot, string bid)
        {
            Spot = spot;
            Bid = bid;
        }
    }

    /// <summary>
    /// Card P4-DL-31: the bots' spending goals and paths, game.gd:7420-7607 (minus _bot_press / _bot_press_ok, which press
    /// world buttons: engine) and _bot_go 7690-7704. _drive_bots 7707-7727 drives bodies (engine labs). Golden:
    /// deadline_bots/helpers; gate: DeadlineBotTests.Helpers (with card 30). The button spots come from
    /// <see cref="DlSeams.BotSpot"/> (engine: buttons.spot_for).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>_train_dir (game.gd:7289): pid -&gt; the bot's way round its island (+1 / -1).</summary>
        public readonly Dictionary<int, double> TrainDir = new Dictionary<int, double>();
        /// <summary>_bot_goals: goal cell -&gt; [field, time] of a cached path field.</summary>
        public readonly Dictionary<int, (int[] Field, double T)> BotGoals = new Dictionary<int, (int[], double)>();

        static readonly string[] BotPerkOrder = { "BULWARK BITTERS", "LAZARUS PILLS", "QUICKDRAW RYE", "TRIGGER TONIC", "PACKHORSE PORTER", "ADRENAL SHOT" };

        BotGoal Goal(string bid) => new BotGoal(Seams.BotSpot(bid), bid);

        /// <summary>game.gd:7420-7500 what to spend on next (null = nothing).</summary>
        public BotGoal? BotSpendGoal(int pid, DlPlayer s)
        {
            long money = s.Money;
            foreach (int i in BoxSpots())
            {
                var bo = BoxAt(i)!;
                if (bo.Owner == pid && (bo.State == "spin" || (bo.State == "offer" && BotWants(s, bo.Item))))
                    return Goal(GdFormat.F("box.%d", i));
            }
            if (S.Copier.State == "jam")
                return new BotGoal(Floor.Copier, "slap");
            if (S.Copier.State == "ready" && S.Copier.Owner == pid)
                return Goal("copier");
            for (int k = 0; k < s.Slots.Count; k++)
            {
                var wk = s.Slots[k];
                if (MagOf(wk) <= 0 || wk.W == "P9 PISTOL" || wk.Res > MagOf(wk))
                    continue;
                for (int i = 0; i < Floor.WallBuys.Length; i++)
                {
                    var wbk = Floor.WallBuys[i];
                    if (wbk.Name == wk.W && S.RoomOpen[wbk.Room]
                        && money >= (wk.Up ? DeadlineTables.CopyRefill : (DeadlineTables.Weapons[wbk.Name].Refill ?? 0)) + 300)
                        return Goal(GdFormat.F("wall.%d", i));
                }
            }
            var cw = CurWeapon(s);
            if (Dry(cw))
            {
                for (int i = 0; i < Floor.WallBuys.Length; i++)
                {
                    var wb0 = Floor.WallBuys[i];
                    if (wb0.Name == cw.W && S.RoomOpen[wb0.Room])
                    {
                        if (money >= (cw.Up ? DeadlineTables.CopyRefill : (DeadlineTables.Weapons[wb0.Name].Refill ?? 0)))
                            return Goal(GdFormat.F("wall.%d", i));
                    }
                }
                for (int k = 0; k < s.Slots.Count; k++)
                {
                    if (!Dry(s.Slots[k]))
                    {
                        s.Cur = k;
                        break;
                    }
                }
            }
            if (S.DoorPaid[1] >= 0)
            {
                if (money > 500)
                    return BotDoor(1);
            }
            else if (!Owns(s, "KR-45 SMG") && money >= 500)
                return Goal("wall.0");
            else if (S.DoorPaid[3] >= 0)
            {
                if (money > 500)
                    return BotDoor(3);
            }
            if (!S.Power && S.DoorPaid[3] < 0)
                return Goal("breaker");
            int bdoor = BotBoxDoor();
            if (bdoor >= 0 && money > 700 && S.DoorPaid[3] < 0)
                return BotDoor(bdoor);
            int bspot = S.Box.Spot;
            double bd = 1e9;
            foreach (int i in BoxSpots())
            {
                var bo = BoxAt(i)!;
                Vector2 bpos = BoxPos(i);
                double dd = bpos.DistanceTo(BotPos(pid));
                if (bo.State == "idle" && S.RoomOpen[Floor.BoxSpots[i].Room] && dd < bd)
                {
                    bd = dd;
                    bspot = i;
                }
            }
            bool boxOk = S.RoomOpen[Floor.BoxSpots[bspot].Room] && (BoxAt(bspot)?.State ?? "") == "idle";
            string bk = GdFormat.F("box.%d", bspot);
            if (boxOk && s.Spins == 0 && (money >= DeadlineTables.BoxPrice + 200 || s.FreeSpin > 0))
                return Goal(bk);
            if (S.Power && S.RoundNo >= 6 && money >= DeadlineTables.CopierPrice && S.Copier.State == "idle" && !CurWeapon(s).Up
                && CurWeapon(s).W != "P9 PISTOL")
                return Goal("copier");
            if (S.Power && S.DoorPaid[4] >= 0 && money > 900)
                return BotDoor(4);
            if (S.Power && S.DoorPaid[4] < 0 && s.Perks.Count < DeadlineTables.MaxPerks)
            {
                foreach (string pk in BotPerkOrder)
                {
                    int i = PerkIndex(pk);
                    if (!s.Perks.Contains(pk) && money >= DeadlineTables.PerkInfos[pk].Price && S.RoomOpen[Floor.Perks[i].Room])
                        return Goal(GdFormat.F("perk.%d", i));
                }
            }
            if (S.RoomOpen[(int)Room.Break] && Owns(s, "KR-45 SMG") && Owns(s, "P9 PISTOL") && money >= 1600)
            {
                int hp = 0;
                while (hp < Floor.WallBuys.Length - 1 && !(Floor.WallBuys[hp].Name == "12G PUMP" && Floor.WallBuys[hp].Room == (int)Room.Break))
                    hp += 1;
                return Goal(GdFormat.F("wall.%d", hp));
            }
            if (boxOk && (money >= 2500 || s.FreeSpin > 0 || (S.SurplusT > 0.0 && money >= DeadlineTables.SurplusPrice && s.Spins < 6)))
                return Goal(bk);
            return null;
        }

        /// <summary>game.gd:7503-7518</summary>
        public bool BotNadeOk(Vector2 pos, Vector2 zp)
        {
            double dist = zp.DistanceTo(pos);
            if (dist < 6.5 || dist > 11.0)
                return false;
            foreach (var q in Host.Players())
                if (!q.Eliminated && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(zp) < 4.5)
                    return false;
            int n = 0;
            foreach (var d in Crowd.Z.Values())
                if (new Vector2((float)d.X, (float)d.Z).DistanceTo(zp) < 2.5)
                    n += 1;
            return n >= 4;
        }

        /// <summary>game.gd:7564-7571 a door's buy spot and button (null = none).</summary>
        public BotGoal? BotDoor(int d)
        {
            var dd = Floor.Doors[d];
            Vector2 c = Floor.DoorCenter(dd);
            Vector2 a = Floor.RoomCenter(dd.RoomA);
            double sgn = dd.Axis == "z" ? GdMath.Sign((double)a.Y - c.Y) : GdMath.Sign((double)a.X - c.X);
            string bid = GdFormat.F("door.%d.%d", d, sgn > 0.0 ? 0 : 1);
            return new BotGoal(DoorSide(d, 0), bid);
        }

        /// <summary>game.gd:7574-7582</summary>
        public int BotBoxDoor()
        {
            int r = Floor.BoxSpots[S.Box.Spot].Room;
            if (S.RoomOpen[r])
                return -1;
            for (int d = 0; d < Floor.Doors.Length; d++)
            {
                var dd = Floor.Doors[d];
                if (S.DoorPaid[d] >= 0 && dd.RoomB == r && S.RoomOpen[dd.RoomA])
                    return d;
            }
            return -1;
        }

        /// <summary>game.gd:7585-7589</summary>
        public int PerkIndex(string pk)
        {
            for (int i = 0; i < Floor.Perks.Length; i++)
                if (S.Perks[i] == pk)
                    return i;
            return -1;
        }

        /// <summary>game.gd:7592-7594</summary>
        public Vector2 BotPos(int pid)
        {
            var p = Host.Body(pid);
            return p != null ? new Vector2(p.Pos.X, p.Pos.Z) : Vector2.Zero;
        }

        /// <summary>game.gd:7597-7599</summary>
        public int RoomOfPos(Vector2 v) => Floor.RoomAt(v.X, v.Y);

        /// <summary>game.gd:7602-7618</summary>
        public Vector2 DoorSide(int d, int r)
        {
            var dd = Floor.Doors[d];
            Vector2 c = Floor.DoorCenter(dd);
            Vector2 a = Floor.RoomCenter(dd.RoomA);
            Vector2 off = dd.Axis == "z" ? new Vector2(0f, (float)GdMath.Sign((double)a.Y - c.Y)) : new Vector2((float)GdMath.Sign((double)a.X - c.X), 0f);
            return c + off * 0.9f;
        }

        /// <summary>game.gd:7657-7663 _clear_line: nothing in the way of a straight walk on the grid (card 51's range;
        /// pure, so it lives here; the bots' path goes through <see cref="DlSeams.ClearLine"/>).</summary>
        public bool ClearLine(Vector2 from, Vector2 to)
        {
            int n = Math.Max(1, (int)Math.Ceiling(from.DistanceTo(to) / 0.5));
            Vector2 step = (to - from) / n;
            Vector2 p = from;
            for (int k = 0; k < n; k++)
                p = Grid.Slide(p.X, p.Y, step.X, step.Y, 0.4);
            return p.DistanceTo(to) < 0.25;
        }

        /// <summary>game.gd:7690-7704 the next step toward `to` on the walk grid (a cached flow field per target).</summary>
        public Vector2 BotGo(Vector2 from, Vector2 to)
        {
            if (from.DistanceTo(to) < 2.0 && Seams.ClearLine(from, to))
                return (to - from).LimitLength(1.0);
            int gc = Floor.CellAt(to.X, to.Y);
            if (!BotGoals.TryGetValue(gc, out var e) || S.Now - e.T > 1.0)
            {
                e = (Grid.Bfs(new[] { Crowd.WalkCell(to) }), S.Now);
                BotGoals[gc] = e;
                if (BotGoals.Count > 40)
                    BotGoals.Clear();
            }
            Vector2 dir = Grid.Downhill(e.Field, from.X, from.Y);
            if (dir == Vector2.Zero)
                return (to - from).LimitLength(1.0);
            return dir;
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:7558-7561 _bot_spot(bid): where to stand to press a button (engine: buttons.spot_for).</summary>
        public virtual Vector2 BotSpot(string bid) => throw new NotImplementedException();
        /// <summary>game.gd:7657 _clear_line(from, to) (the rule is <see cref="DeadlineRules.ClearLine"/>).</summary>
        public virtual bool ClearLine(Vector2 from, Vector2 to) => R.ClearLine(from, to);
    }
}
