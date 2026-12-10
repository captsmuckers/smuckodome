using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-17: hurting, going down, reviving and benching, game.gd:3749-3930 (_down_tick 3832-3887 too, but its
    /// golden comes with the weapons area, card P4-DL-21). Golden: deadline_downs/sessions
    /// (tools/port_export/deadline_downs.gd, card P4-DL-11); gate: DeadlineDownsTests.Sessions.
    /// The labs' down_log (deadline_squad) and _hurt_kind are kept as fields.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:3781 _hurt_kind (labs).</summary>
        public string HurtKind = "";
        /// <summary>game.gd:3782 down_log (labs): [round, name, room, what did it, coworkers within 4 m].</summary>
        public readonly List<object[]> DownLog = new List<object[]>();

        /// <summary>game.gd:3749-3778 (body impulse, knock, the "oof", _c_hurt, interrupts revives, goes down at 0).</summary>
        public void Hurt(int pid, int n, Vector2 from, double knock = 0.35, double push = 4.0)
        {
            var p = Host.Body(pid);
            if (!S.Pl.TryGetValue(pid, out var s) || p == null || s.St != DlSt.Up)
                return;
            if (Host.Lab == "deadline_scale" || (Host.Lab == "deadline_shift" && n < 9))
                return;
            if (s.HitT < 0.5 && n < 9)
                return;
            s.Hp = s.Hp - n;
            s.HitT = 0.0;
            Vector2 away = new Vector2(p.Pos.X, p.Pos.Z) - from;
            away = away.LengthGd() > 0.01 ? away.Normalized() : new Vector2(1, 0);
            Host.Impulse(pid, 0, new Vector3(away.X, 0.3f, away.Y) * (float)push * (float)p.Mass);
            Host.Knock(pid, knock);
            Host.Sound("oof", p.Pos, 0.8, 1.0);
            var from3 = new Vector3(from.X, 1.0f, from.Y);
            if (pid == 1 && !Host.Dedicated)
                Host.Hurt(1, from3);
            else if (Host.IsPeer(pid))
                Host.Hurt(pid, from3);
            foreach (var kv in S.Pl)
            {
                if (kv.Value.RevBy == pid)
                {
                    kv.Value.Rev = 0.0;
                    kv.Value.RevBy = 0;
                }
            }
            if (s.Hp <= 0)
                GoDown(pid);
        }

        /// <summary>game.gd:3784-3829</summary>
        public void GoDown(int pid)
        {
            var s = S.Pl[pid];
            S.LastDown = pid;
            var p = Host.Body(pid);
            if (p != null && Host.Lab == "deadline_squad")
            {
                var pp = new Vector2(p.Pos.X, p.Pos.Z);
                int near = 0;
                foreach (var d0 in Crowd.Z.Values())
                {
                    if (new Vector2((float)d0.X, (float)d0.Z).DistanceTo(pp) < 4.0)
                        near += 1;
                }
                int rm = Floor.RoomAt(pp.X, pp.Y);
                DownLog.Add(new object[] { S.RoundNo, s.Name, rm >= 0 ? Floor.Rooms[rm].Name : "?", HurtKind, near });
            }
            s.St = DlSt.Down;
            s.Bleed = DeadlineTables.BleedT;
            s.Hb = 0.6;
            if (p != null)
                Host.Sound("dl_down", p.Pos + GdVec.Up * 0.5f, 1.2, 1.0);
            s.Rev = 0.0;
            s.RevBy = 0;
            s.Downs = s.Downs + 1;
            s.DownT = 0.0;
            S.StatDowns += 1;
            s.Money = (long)(s.Money * 0.9);
            if (p != null && s.Perks.Contains("SHOCKWAVE SCHNAPPS"))
            {
                Crowd.Blast(new Vector2(p.Pos.X, p.Pos.Z), 5.0, 30.0, 9.0, pid, "boom", 1.6);
                Host.Boom(0, p.Pos, "stink");
            }
            bool solo = ShiftN() == 1;
            bool keepEnergy = solo && s.Perks.Contains("LAZARUS PILLS") && s.SelfRev > 0;
            s.Perks = keepEnergy ? new List<string> { "LAZARUS PILLS" } : new List<string>();
            if (s.Slots.Count > DeadlineTables.Slots)
                s.Slots = s.Slots.GetRange(0, DeadlineTables.Slots);
            s.Cur = (int)Gd.GdMath.ClampI(s.Cur, 0, s.Slots.Count - 1);
            s.Rl = 0.0;
            s.UpCur = s.Cur;
            s.Loaner = Weapon("P9 PISTOL");
            s.Loaner.Ammo = MagOf(s.Loaner);
            s.Loaner.Res = DeadlineTables.DownRes;
            s.Ads = false;
            if (p != null)
            {
                Host.Knock(pid, 1.5);
                if (p.Grabbing)
                {
                    Host.Release(pid);
                    p.Grabbing = false;   // p._release() clears grab_target
                }
            }
            Host.Announce(GdFormat.F("%s OUT COLD", s.Name), false);
        }

        /// <summary>game.gd:3832-3887 one tick of being down (crawl, the loaner, bleeding out). Gate: card P4-DL-21's area.</summary>
        public void DownTick(DlBody p, DlPlayer s, Vector2 move, int b, int pressed, double dt)
        {
            // p.knocked = maxf(p.knocked, 0.25): IDeadlineHost has no setter; the body view carries it this tick.
            p.Knocked = Math.Max(p.Knocked, 0.25);
            s.DownT = s.DownT + dt;
            var hv = new Vector3(p.Vel.X, 0f, p.Vel.Z);
            if (p.Grabbers == 0)
                Host.Force(p.Pid, (new Vector3(move.X, 0f, move.Y) * 1.1f - hv) * 5.0f * (float)p.Mass);
            ReloadTick(p, s, pressed, dt);
            var w = Held(s);
            var fbuf = s.Buf;
            bool trig = (b & 4) != 0 || Feel.WeaponFeel.BufWant(fbuf, "fire", S.Now);
            if (trig && s.Cd <= 0.0 && s.Rl <= 0.0)
            {
                Feel.WeaponFeel.BufTake(fbuf, "fire");
                if (w.Ammo == 0)
                {
                    if (CanReload(w))
                        StartReload(p, s, w);
                    s.Cd = 0.3;
                    if ((pressed & 4) != 0)
                        Refuse(p, s, 4);
                }
                else
                {
                    var pistol = DeadlineTables.Weapons["P9 PISTOL"];
                    w.Ammo = w.Ammo - 1;
                    s.Cd = pistol.Cd;
                    S.StatShots += 1;
                    s.Fired = s.Fired + 1;
                    if (Host.Lab != "")
                        ShotsBy[p.Pid] = ShotsBy.Get(p.Pid, 0) + 1;
                    s.DownShots = s.DownShots + 1;
                    EchoSkip = Predicts(p.Pid) ? p.Pid : 0;
                    FiredNote = EchoSkip != 0;
                    GunSound(p, "P9 PISTOL", w.Up);
                    SRoll = new[] { p.Pid, s.Fired, 0 };
                    Seams.ShootLine(p, pistol.Dmg * DeadlineTables.DownDmg, 1.0, 1, 0, 26.0, Spread(p, s, "line"));
                    SRoll = null;
                    EchoSkip = 0;
                }
            }
            else if ((pressed & 4) != 0 && s.Rl > 0.0)
                Refuse(p, s, 2);
            if (s.RevBy != 0 && S.Now - s.RevHeld > 0.25)
            {
                s.Rev = 0.0;
                s.RevBy = 0;
            }
            if (ShiftN() == 1 && s.Perks.Contains("LAZARUS PILLS") && s.SelfRev > 0 && s.DownT > 3.0)
            {
                s.SelfRev = s.SelfRev - 1;
                Revive(p.Pid, 0);
                if (s.SelfRev <= 0)
                    s.Perks.Remove("LAZARUS PILLS");
                return;
            }
            s.Bleed = s.Bleed - dt;
            s.Hb = s.Hb - dt;
            if (s.Hb <= 0.0)
            {
                s.Hb = Gd.GdMath.Lerp(0.45, 1.1, Gd.GdMath.Clamp(s.Bleed / DeadlineTables.BleedT, 0.0, 1.0));
                Host.SndTo(p.Pid, "dl_heartbeat", 0.9);
            }
            if (s.Bleed <= 0.0)
                Bench(p.Pid);
        }

        /// <summary>game.gd:3890-3908 (pays the reviver 50).</summary>
        public void Revive(int pid, int by)
        {
            var s = S.Pl[pid];
            s.St = DlSt.Up;
            s.Loaner = null;
            s.Rl = 0.0;
            s.Cur = (int)Gd.GdMath.ClampI(s.UpCur ?? s.Cur, 0, s.Slots.Count - 1);
            s.Hp = 1;
            s.HitT = 0.0;
            s.Rev = 0.0;
            s.RevBy = 0;
            var p = Host.Body(pid);
            if (p != null)
            {
                p.Knocked = 0.0;
                Host.Impulse(pid, 0, GdVec.Up * 2.0f * (float)p.Mass);
                Host.Fx("poof", p.Pos, 0.6);
                Host.Sound("dl_revive", p.Pos + GdVec.Up * 0.5f, 1.0, 1.0);
            }
            if (by > 0 && S.Pl.Has(by))
            {
                S.Pl[by].Revives = S.Pl[by].Revives + 1;
                Earn(by, 50);
            }
        }

        /// <summary>game.gd:3915-3920</summary>
        public void Bench(int pid)
        {
            var s = S.Pl[pid];
            s.St = DlSt.Bench;
            var p = Host.Body(pid);
            if (p != null)
                ToBalcony(p);
        }

        /// <summary>game.gd:3923-3930 park the body on the balcony (two randf_range draws).</summary>
        public void ToBalcony(DlBody p)
        {
            p.Knocked = 0.0;
            Host.SetEliminated(p.Pid, true);
            if (p.Grabbing)
            {
                Host.Release(p.Pid);
                p.Grabbing = false;   // p._release() clears grab_target
            }
            var lo = Floor.BalconyLo;
            var hi = Floor.BalconyHi;
            double x = Rand.RandfRange((double)lo.X + 1, (double)hi.X - 1);
            double z = Rand.RandfRange((double)lo.Y + 0.8, (double)hi.Y - 0.8);
            Host.Respawn(p.Pid, new Vector3((float)x, (float)(Floor.BalconyY + 1.0), (float)z));
        }
    }
}
