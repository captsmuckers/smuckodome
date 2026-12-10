using System;
using System.Collections.Generic;
using System.Numerics;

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
        public void Hurt(int pid, int n, Vector2 from, double knock = 0.35, double push = 4.0) => throw new NotImplementedException();

        /// <summary>game.gd:3784-3829</summary>
        public void GoDown(int pid) => throw new NotImplementedException();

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
        public void Revive(int pid, int by) => throw new NotImplementedException();

        /// <summary>game.gd:3915-3920</summary>
        public void Bench(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:3923-3930 park the body on the balcony (two randf_range draws).</summary>
        public void ToBalcony(DlBody p) => throw new NotImplementedException();
    }
}
