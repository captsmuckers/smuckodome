using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A bot's input for one tick, game.gd bot_input's {"m", "a", "b"}: the camera-relative move (x, z), the aim
    /// and the buttons (the same bits a person's input carries).</summary>
    public sealed class DlBotInput
    {
        public Vector2 M;
        public Vector3 A;
        public int B;
    }

    /// <summary>
    /// Card P4-DL-29: the bots' input, game.gd:6948-7198 (bot_input, _bot_vary, _bot_input_raw) and _team_center
    /// 7344-7352 (pure; card 51's range). The world-button half (_bot_press: reach, sight, buttons.press), the pie pile
    /// (_bot_heckle), buttons.aim_at and the bot brain's skill are <see cref="DlSeams"/> (engine). Golden:
    /// deadline_botinput/sessions (tools/port_export/deadline_botinput.gd); gate: DeadlineBotInputTests.Sessions.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:7617 _bwhy: what the bot being driven is walking for (labs: wedge reports).</summary>
        public string BWhy = "";
        /// <summary>BotBrain.mem(self, pid): per-bot memory for this mode ("fire_last", "fire_from"; the engine's
        /// _bot_press keeps "press_&lt;bid&gt;" here too).</summary>
        public readonly Dictionary<int, Dictionary<string, double>> BotMem = new Dictionary<int, Dictionary<string, double>>();

        Dictionary<string, double> Mem(int pid)
        {
            if (!BotMem.TryGetValue(pid, out var m))
            {
                m = new Dictionary<string, double>();
                BotMem[pid] = m;
            }
            return m;
        }

        static double Get(Dictionary<string, double> m, string key, double dflt) => m.TryGetValue(key, out double v) ? v : dflt;

        /// <summary>game.gd:6948-6964 this tick's input for bot pid (null = no body / no player state).</summary>
        public DlBotInput? BotInput(int pid, double t)
        {
            var o = BotInputRaw(pid, t);
            if (o == null || !BotVary())
                return o;
            double sk = Seams.BotSkill(pid);
            var bm = Mem(pid);
            bool firing = (o.B & 4) != 0;
            if (firing)
            {
                if (S.Now - Get(bm, "fire_last", -9.0) > 1.5)
                    bm["fire_from"] = S.Now + BotRules.Reaction(Seams.BotSkill(pid));
                bm["fire_last"] = S.Now;
                if (S.Now < Get(bm, "fire_from", 0.0))
                    o.B = o.B & ~4;
                Vector3 a = o.A;
                if (a.LengthGd() > 0.1)
                    o.A = a.Rotated(GdVec.Up, Math.Sin(S.Now * 0.9 + (double)(pid % 97)) * (1.0 - sk) * 0.45);
            }
            return o;
        }

        static Vector3 Toward(double x, double z, Vector2 pos) => new Vector3((float)(x - pos.X), 0f, (float)(z - pos.Y)).Normalized();

        /// <summary>game.gd:6971-7198</summary>
        public DlBotInput? BotInputRaw(int pid, double t)
        {
            var p = Host.Body(pid);
            if (p == null || !S.Pl.Has(pid))
                return null;
            var s = S.Pl[pid];
            var pos = new Vector2(p.Pos.X, p.Pos.Z);
            var o = new DlBotInput { M = Vector2.Zero, A = p.AimFlat, B = 0 };
            bool tick = (long)(t * 10.0) % 2 == 0;
            BWhy = "";
            Seams.AimAt(pid, "");
            switch (s.St)
            {
                case DlSt.Down:
                {
                    int z = NearestZ(pos, 14.0);
                    if (z > 0)
                    {
                        var d = Crowd.Z[z];
                        o.A = Toward(d.X, d.Z, pos);
                        o.B = tick ? 4 : 0;
                    }
                    return o;
                }
                case DlSt.Bench:
                case DlSt.Hire:
                    return Seams.BotHeckle(p, t);
                case DlSt.Out:
                    return o;
            }
            if (InCab(p.Pos) && !(S.Stage == "elevator" && BotRides(pid)))
            {
                BWhy = "leave cab";
                o.M = BotGo(pos, new Vector2(0f, 15.0f));
                return o;
            }
            if (S.Stage == "elevator" && BotRides(pid))
            {
                var cab = new Vector2(0f, 19.2f);
                if (!InCab(p.Pos) || cab.DistanceTo(pos) > 1.2)
                {
                    BWhy = "cab";
                    o.M = BotGo(pos, cab);
                    o.B = 16;
                    int zc = NearestZ(pos, 7.0, true);
                    if (zc > 0)
                    {
                        var dz = Crowd.Z[zc];
                        o.A = Toward(dz.X, dz.Z, pos);
                        o.B |= (long)(t * 10.0) % 5 != 0 ? 4 : 0;
                    }
                }
                else
                {
                    int zc2 = NearestZ(pos, 10.0, true);
                    if (zc2 > 0)
                    {
                        var dz2 = Crowd.Z[zc2];
                        o.A = Toward(dz2.X, dz2.Z, pos);
                        o.B = tick ? 4 : 0;
                    }
                }
                return o;
            }
            // 1. revive a downed friend nobody's chewing on
            foreach (var kv in S.Pl)
            {
                int q = kv.Key;
                if (q == pid || kv.Value.St != DlSt.Down)
                    continue;
                var qp = Host.Body(q);
                if (qp == null)
                    continue;
                var qpos = new Vector2(qp.Pos.X, qp.Pos.Z);
                if (qpos.DistanceTo(pos) < 12.0 && NearestZ(qpos, 3.0) == 0)
                {
                    if (qpos.DistanceTo(pos) < DeadlineTables.ReviveR * 0.8)
                        o.B = 8;
                    else
                    {
                        BWhy = "revive";
                        o.M = BotGo(pos, qpos);
                    }
                    return o;
                }
            }
            // (the FIRE ALARM when the Cubicle Farm is swarming)
            if (S.Power && S.Traps[0].State == "ready" && s.Money >= DeadlineTables.TrapPrice + 500)
            {
                int nfarm = 0;
                foreach (var d0 in Crowd.Z.Values())
                    if (Floor.RoomAt(d0.X, d0.Z) == (int)Room.Farm)
                        nfarm += 1;
                Vector2 tp = Seams.BotSpot("trap.0");
                if (nfarm >= 8 && tp.DistanceTo(pos) < 10.0)
                {
                    if (tp.DistanceTo(pos) < 1.2)
                    {
                        if (tick)
                            Seams.BotPress(pid, s, "trap.0");
                    }
                    else
                    {
                        BWhy = "trap";
                        o.M = BotGo(pos, tp);
                    }
                    return o;
                }
            }
            // (guns: swap off a dry one, reload in a quiet moment)
            var cw = CurWeapon(s);
            if (Dry(cw) && s.Slots.Count > 1 && s.Rl <= 0.0)
            {
                for (int k = 0; k < s.Slots.Count; k++)
                {
                    if (!Dry(s.Slots[k]) && k != s.Cur)
                    {
                        o.B = tick ? 64 : 0;
                        break;
                    }
                }
            }
            else
            {
                int best = s.Cur;
                if (s.Rl <= 0.0)
                {
                    for (int k = 0; k < s.Slots.Count; k++)
                        if (!Dry(s.Slots[k]) && GunScore(s.Slots[k]) > GunScore(s.Slots[best]) * 1.4)
                            best = k;
                }
                if (best != s.Cur)
                    o.B = tick ? 64 : 0;
                else if (CanReload(cw) && cw.Ammo < MagOf(cw) / 2 && NearestZ(pos, 7.0, true) == 0 && s.Rl <= 0.0)
                    o.B = tick ? 128 : 0;
            }
            // my COPY in the tray / my present on offer: take it before it's gone (that beats fighting)
            string mine = "";
            if (S.Copier.State == "ready" && S.Copier.Owner == pid)
                mine = "copier";
            else
            {
                foreach (int i in BoxSpots())
                {
                    var bo = BoxAt(i)!;
                    if (bo.State == "offer" && bo.Owner == pid && BotWants(s, bo.Item))
                        mine = GdFormat.F("box.%d", i);
                }
            }
            if (mine != "")
            {
                Vector2 sp = Seams.BotSpot(mine);
                if (sp.DistanceTo(pos) < 1.1)
                {
                    if (tick)
                        Seams.BotPress(pid, s, mine);
                }
                else
                {
                    BWhy = "take";
                    o.M = BotGo(pos, sp);
                    o.B = o.B | 16;
                }
                return o;
            }
            // 2. fight (the CEO, or a Manager dragging a friend, first)
            int zid = NearestZ(pos, 18.0, true);
            // (not in game.gd) the shift's last few: hunt them anywhere on the floor, and wait inside the window of one
            // still walking up outside; the bots used to hang out while a straggler 18 m+ away kept the shift going
            // (playtest 2026-12-17: round 3 ran past 10 min). People's rules are unchanged.
            if (zid == 0 && LastFew())
            {
                zid = NearestZ(pos, 1e9, true);
                int za = zid == 0 ? NearestZ(pos, 1e9) : 0;
                if (za > 0)
                {
                    var dz = Crowd.Z[za];
                    var spot = ZSpot(dz);
                    if (spot.DistanceTo(pos) > 1.5)
                    {
                        BWhy = "hunt";
                        o.M = BotGo(pos, spot);
                    }
                    o.A = Toward(dz.X, dz.Z, pos);
                    return o;
                }
            }
            if (Dry(cw))
            {
                var g0 = BotSpendGoal(pid, s);
                if (g0 != null)
                    zid = NearestZ(pos, 1.8, true);
            }
            foreach (var d1 in Crowd.Z.Values())
            {
                if ((d1.K == (int)ZKind.Ceo || d1.St == CrowdSim.SGrab) && new Vector2((float)d1.X, (float)d1.Z).DistanceTo(pos) < 16.0)
                {
                    zid = d1.Id;
                    break;
                }
            }
            bool dryAll = true;
            foreach (var w in s.Slots)
                if (!Dry(w))
                    dryAll = false;
            if (zid > 0 && dryAll)
            {
                var dm = Crowd.Z[zid];
                var zm = new Vector2((float)dm.X, (float)dm.Z);
                o.A = new Vector3(zm.X - pos.X, 0f, zm.Y - pos.Y).Normalized();
                if (zm.DistanceTo(pos) > 1.2)
                {
                    BWhy = "melee";
                    o.M = BotGo(pos, ZSpot(dm));
                }
                o.B = o.B | (tick ? 4 : 0);
                return o;
            }
            if (zid > 0)
            {
                var d = Crowd.Z[zid];
                var zp = new Vector2((float)d.X, (float)d.Z);
                o.A = new Vector3(zp.X - pos.X, 0f, zp.Y - pos.Y).Normalized();
                o.B = o.B | ((long)(t * 10.0) % 5 != 0 ? 4 : 0);
                if (tick && s.Nades > 0 && s.NadeCd <= S.Now && BotNadeOk(pos, zp))
                    o.B = o.B | DeadlineTables.NadeBit;
                bool urgent = CurWeapon(s).W == "P9 PISTOL" && zp.DistanceTo(pos) > 3.5;
                if ((zp.DistanceTo(pos) > 8.0 || urgent) && Floor.RoomAt(zp.X, zp.Y) >= 0)
                {
                    var g2 = BotSpendGoal(pid, s);
                    if (g2 != null && g2.Value.Bid != "slap" && !g2.Value.Bid.StartsWith("door", StringComparison.Ordinal)
                        && (!urgent || zp.DistanceTo(pos) > 8.0 || g2.Value.Bid.StartsWith("wall.", StringComparison.Ordinal)))
                    {
                        Vector2 gp2 = g2.Value.Spot;
                        if (gp2.DistanceTo(pos) < 1.1)
                        {
                            if (tick)
                                Seams.BotPress(pid, s, g2.Value.Bid);
                        }
                        else
                        {
                            BWhy = "goal " + g2.Value.Bid;
                            o.M = BotGo(pos, gp2);
                        }
                        return o;
                    }
                }
                double dist = zp.DistanceTo(pos);
                int threats = 0;
                foreach (var d2 in Crowd.Z.Values())
                    if (new Vector2((float)d2.X, (float)d2.Z).DistanceTo(pos) < 4.5 && d2.St != CrowdSim.SOut && d2.St != CrowdSim.STear)
                        threats += 1;
                Vector2 tr = dist < 3.5 || threats >= 3 ? BotTrain(pid, pos) : Vector2.Zero;
                if (tr != Vector2.Zero)
                {
                    BWhy = "train";
                    o.M = tr;
                }
                else if (dist < 3.5 || threats >= 3)
                {
                    BWhy = "flee";
                    o.M = BotFlee(pos, zp);
                    o.B |= 16;
                }
                else if (dist > 9.0)
                {
                    BWhy = "approach";
                    o.M = BotGo(pos, ZSpot(d)) * 0.6f;
                }
                else
                {
                    BWhy = "strafe";
                    Vector2 c = TeamCenter(pid);
                    if (c.DistanceTo(pos) > 4.0)
                        o.M = BotGo(pos, c) * 0.5f;
                    else
                    {
                        Vector2 rel = zp - pos;
                        Vector2 side = new Vector2(-rel.Y, rel.X).Normalized() * ((long)(t / 3.0 + pid) % 2 == 0 ? 1.0f : -1.0f);
                        for (int k = 0; k < 2; k++)
                        {
                            Vector2 np = Grid.Slide(pos.X, pos.Y, side.X * 0.8, side.Y * 0.8, 0.45);
                            if (np.DistanceTo(pos) > 0.5)
                            {
                                o.M = side * 0.3f;
                                break;
                            }
                            side = -side;
                        }
                    }
                }
                return o;
            }
            // power-ups: grab one that's close
            foreach (var dr in S.Drops)
            {
                if (dr.Pos.DistanceTo(pos) < 12.0 && NearestZ(dr.Pos, 3.0, true) == 0)
                {
                    BWhy = "drop";
                    o.M = BotGo(pos, dr.Pos);
                    return o;
                }
            }
            // 4. spend
            var goal = BotSpendGoal(pid, s);
            if (goal != null)
            {
                Vector2 gp = goal.Value.Spot;
                if (gp.DistanceTo(pos) < 1.1)
                {
                    if (goal.Value.Bid == "slap")
                        o.B = tick ? 4 : 0;
                    else if (tick)
                        Seams.BotPress(pid, s, goal.Value.Bid);
                }
                else
                {
                    BWhy = "goal " + goal.Value.Bid;
                    o.M = BotGo(pos, gp);
                }
                return o;
            }
            // 3. fix a broken window in this room when it's quiet
            int win = BotWindow(pos);
            if (win >= 0)
            {
                Vector2 spot = Seams.BotSpot(GdFormat.F("win.%d", win));
                if (spot.DistanceTo(pos) < 1.2)
                {
                    Seams.AimAt(pid, BKey(GdFormat.F("win.%d", win)));
                    o.B = 8;
                }
                else
                {
                    BWhy = "window";
                    o.M = BotGo(pos, spot);
                }
                return o;
            }
            // 6. hang out: with the others, drifting
            float ang = (float)(t * 0.15 + pid * 1.7);
            Vector2 hc = TeamCenter(pid) + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 2.2f;
            if (hc.DistanceTo(pos) > 1.8)
            {
                BWhy = "hang";
                o.M = BotGo(pos, hc) * 0.6f;
            }
            return o;
        }

        /// <summary>Most of a shift's crowd a bot hunts down anywhere (not in game.gd).</summary>
        public const int HuntLeft = 3;

        /// <summary>Not in game.gd: the shift is down to its last <see cref="HuntLeft"/> (none left to spawn, some already
        /// dealt with, no CEO still to come), so the bots go and find them instead of waiting where they are.</summary>
        public bool LastFew()
        {
            int alive = Crowd.Alive();
            return S.Queue == 0 && alive > 0 && alive <= HuntLeft && S.SpawnedRound > alive && !(BossRound(S.RoundNo) && S.CeoId == 0);
        }

        /// <summary>game.gd:7344-7352 the middle of the standing squad on the floor (none: the bot's own spot).</summary>
        public Vector2 TeamCenter(int pid)
        {
            var sum = Vector2.Zero;
            int n = 0;
            foreach (var kv in S.Pl)
            {
                var qp = Host.Body(kv.Key);
                if (qp != null && kv.Value.St == DlSt.Up && OnFloor(qp.Pos))
                {
                    sum += new Vector2(qp.Pos.X, qp.Pos.Z);
                    n += 1;
                }
            }
            return n > 0 ? sum / n : BotPos(pid);
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:7526-7537 _bot_press(pid, s, bid): press a world button the way a person would (engine:
        /// world buttons' reach, sight and press; its rate memory is <see cref="DeadlineRules.BotMem"/>).</summary>
        public virtual void BotPress(int pid, DlPlayer s, string bid) => throw new NotImplementedException();
        /// <summary>game.gd:7355-7380 _bot_heckle(p, t): a benched bot throws the balcony's pies (engine: entities).</summary>
        public virtual DlBotInput BotHeckle(DlBody p, double t) => throw new NotImplementedException();
        /// <summary>buttons.aim_at(pid, key): which world button the bot is aiming at ("" = none; engine).</summary>
        public virtual void AimAt(int pid, string key) => throw new NotImplementedException();
        /// <summary>BotBrain.skill(pid) (0.35..1.0).</summary>
        public virtual double BotSkill(int pid) => BotRules.Skill(pid, R.Host.Body(pid)?.PName ?? "", null, R.Rand);
    }
}
