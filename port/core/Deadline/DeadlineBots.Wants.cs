using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-30: the bots' wants and moves, game.gd:7202-7341, 7382-7416. Golden: deadline_bots/helpers
    /// (tools/port_export/deadline_bots.gd, card P4-DL-21); gate: DeadlineBotTests.Helpers (with card 31).
    /// bot_input / _bot_input_raw (card 29, 6948-7198) live in DeadlineBots.Input.cs.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:6948-6964 + 6971-7198 (card 29): this tick's input for bot pid (engine-gated).</summary>
        public DlBody BotInput(int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:7202-7217</summary>
        public static double GunScore(DlWeapon w)
        {
            if (!DeadlineTables.Weapons.TryGetValue(w.W, out var spec))
                return 0.0;
            double sc = spec.Dmg / Math.Max(0.05, spec.Cd) * (double)(spec.Pellets ?? 1) * (1.0 + 0.5 * (double)((spec.Pierce ?? 1) - 1));
            switch (spec.Kind)
            {
                case "cone":
                    sc *= 3.0;
                    break;
                case "burst":
                    sc *= 3.0;
                    break;
                case "laser":
                case "trophy":
                case "speaker":
                    sc = 1.0;
                    break;
                case "club":
                case "shred":
                    sc *= 0.5;
                    break;
            }
            return sc * (w.Up ? 2.0 : 1.0);
        }

        /// <summary>game.gd:7220-7228</summary>
        public bool BotWants(DlPlayer s, string item)
        {
            double newSc = GunScore(new DlWeapon { W = item });
            if (s.Slots.Count < NSlots(s))
                return newSc > 50.0;
            double worst = 1e9;
            foreach (var w in s.Slots)
                worst = Math.Min(worst, Dry(w) ? 0.0 : GunScore(w));
            return newSc > Math.Max(worst, 50.0);
        }

        /// <summary>game.gd:7231-7232</summary>
        public static bool Dry(DlWeapon w) => MagOf(w) > 0 && w.Ammo == 0 && w.Res == 0;

        /// <summary>game.gd:7235-7241</summary>
        public static bool Owns(DlPlayer s, string wname)
        {
            foreach (var w in s.Slots)
                if (w.W == wname)
                    return true;
            return false;
        }

        /// <summary>game.gd:7244-7265</summary>
        public void BotFreeHand(DlPlayer s, string bid)
        {
            var slots = s.Slots;
            if (slots.Count < NSlots(s))
                return;
            bool taking = bid.StartsWith("box.", StringComparison.Ordinal) && (BoxAt(Slice1(bid))?.State ?? "") == "offer";
            if (bid.StartsWith("wall.", StringComparison.Ordinal))
                taking = !Owns(s, Floor.WallBuys[Slice1(bid)].Name);
            if (bid == "copier" && S.Copier.State == "ready")
                taking = true;
            if (!taking)
                return;
            int worst = s.Cur;
            double ws = 1e9;
            for (int k = 0; k < slots.Count; k++)
            {
                var w = slots[k];
                double score = w.W == "P9 PISTOL" ? 0.0 : (Dry(w) ? 1.0 : 10.0 + (w.Up ? 5.0 : 0.0));
                if (score < ws)
                {
                    ws = score;
                    worst = k;
                }
            }
            s.Cur = worst;
        }

        /// <summary>int(bid.get_slice(".", 1)) (GDScript int() of a non-number is 0).</summary>
        static int Slice1(string bid)
        {
            var parts = bid.Split('.');
            return parts.Length > 1 && int.TryParse(parts[1], out int v) ? v : 0;
        }

        /// <summary>game.gd:7268-7286</summary>
        public bool BotRides(int pid)
        {
            if ((Host.Lab == "deadline_shift" && Seams.LabStays(pid)) || Host.Lab == "deadline_squad")
                return false;
            bool people = false;
            foreach (var kv in S.Pl)
            {
                int q = kv.Key;
                if (IsBot(q) || Host.Body(q) == null)
                    continue;
                var st = kv.Value.St;
                if (st == DlSt.Out)
                    continue;
                people = true;
                var qp = Host.Body(q)!;
                if (st == DlSt.Bench || st == DlSt.Hire || !InCab(qp.Pos))
                    return false;
            }
            if (!people)
                return pid != S.WorkaholicBot;
            return true;
        }

        /// <summary>game.gd:7292-7321 (_train_dir per bot).</summary>
        public Vector2 BotTrain(int pid, Vector2 pos)
        {
            if (Floor.RoomAt(pos.X, pos.Y) != (int)Room.Farm)
                return Vector2.Zero;
            var best = Vector2.Zero;
            double bd = 1e9;
            for (int i = 0; i < 6; i++)
            {
                var b = Floor.Blocks[i];
                var ic = new Vector2((float)((b[0] + b[1]) * 0.5), (float)((b[2] + b[3]) * 0.5));
                double dd = ic.DistanceTo(pos);
                if (dd < bd)
                {
                    bd = dd;
                    best = ic;
                }
            }
            if (bd > 6.0)
                return Vector2.Zero;
            Vector2 v = pos - best;
            double sgn = TrainDir.TryGetValue(pid, out double sd) ? sd : (pid % 2 == 0 ? 1.0 : -1.0);
            Vector2 tan = new Vector2(-v.Y, v.X).Normalized() * (float)sgn;
            Vector2 want = tan + v.Normalized() * (float)GdMath.Clamp((3.3 - v.LengthGd()) * 0.8, -0.6, 0.6);
            int ahead = 0;
            foreach (var d in Crowd.Z.Values())
            {
                Vector2 rel = new Vector2((float)d.X, (float)d.Z) - pos;
                if (rel.LengthGd() < 2.6 && rel.Normalized().Dot(want.Normalized()) > 0.6)
                    ahead += 1;
            }
            Vector2 wn = want.Normalized();
            Vector2 np = Grid.Slide(pos.X, pos.Y, wn.X * 1.2, wn.Y * 1.2, 0.4);
            if (ahead >= 2 || np.DistanceTo(pos) < 0.6)
            {
                TrainDir[pid] = -sgn;
                want = new Vector2(-tan.X, -tan.Y) + v.Normalized() * 0.3f;
            }
            return want.Normalized();
        }

        /// <summary>game.gd:7324-7341</summary>
        public Vector2 BotFlee(Vector2 pos, Vector2 threat)
        {
            Vector2 best = (pos - threat).Normalized();
            double bs = -1e9;
            for (int k = 0; k < 8; k++)
            {
                float ang = (float)(k * GdMath.TAU / 8.0);
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 np = Grid.Slide(pos.X, pos.Y, dir.X * 1.6, dir.Y * 1.6, 0.4);
                double moved = np.DistanceTo(pos);
                if (moved < 0.8 || Floor.RoomAt(np.X, np.Y) == (int)Room.Cab)
                    continue;
                double score = np.DistanceTo(threat) * 2.0 + moved;
                foreach (var d in Crowd.Z.Values())
                {
                    double dd = new Vector2((float)d.X, (float)d.Z).DistanceTo(np);
                    if (dd < 2.5)
                        score -= (2.5 - dd) * 3.0;
                }
                if (score > bs)
                {
                    bs = score;
                    best = dir;
                }
            }
            return best;
        }

        /// <summary>game.gd:7387-7391</summary>
        public static Vector2 ZSpot(DlZed d)
        {
            if ((d.St == CrowdSim.SOut || d.St == CrowdSim.STear || d.St == CrowdSim.SSwipe) && d.E.Kind == "window")
            {
                var g = Floor.WindowGeo(d.E.Win);
                return g[0] - g[1] * 1.5f;
            }
            return new Vector2((float)d.X, (float)d.Z);
        }

        /// <summary>game.gd:7394-7405</summary>
        public int NearestZ(Vector2 pos, double rng, bool insideOnly = false)
        {
            int best = 0;
            double bd = rng;
            foreach (var kv in Crowd.Z)
            {
                var d = kv.Value;
                if (insideOnly && d.St == CrowdSim.SOut)
                    continue;
                double dist = new Vector2((float)d.X, (float)d.Z).DistanceTo(pos);
                if (dist < bd)
                {
                    bd = dist;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>game.gd:7408-7416</summary>
        public int BotWindow(Vector2 pos)
        {
            int r = Floor.RoomAt(pos.X, pos.Y);
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                if (S.Boards[w] >= Floor.BoardsPerWindow || Floor.Windows[w].Room != r)
                    continue;
                var g = Floor.WindowGeo(w);
                if (NearestZ(g[0], 6.0) == 0)
                    return w;
            }
            return -1;
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd _lab_stays(pid): the deadline_shift lab's staying bots (labs only).</summary>
        public virtual bool LabStays(int pid) => false;
    }
}
