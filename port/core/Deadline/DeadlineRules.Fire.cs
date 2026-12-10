using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-23: firing and throwables, game.gd:1579-1679, 1727-1733. Gate: DeadlineWeaponTests.Sessions
    /// (`deadline_weapons`, with card 22). Grenades in flight (_nade_tick, _nade_done, _boom, _knock_players 1736-1831) are
    /// DeadlineRules.Nades.cs, gated by their own ray-scripted area (`deadline_nades`, DeadlineNadesTests).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:1579-1614</summary>
        public void Fire(DlBody p, DlPlayer s, DlWeapon w, int pressed)
        {
            var spec = DeadlineTables.Weapons.Get(w.W, DeadlineTables.Weapons["P9 PISTOL"]);
            if (w.Ammo == 0)
            {
                if ((pressed & 4) != 0)
                    FxSkipSound(p.Pid, "dl_dryfire", Seams.Muzzle(p), 0.55, 1.0);
                Refuse(p, s, 4);
                if (CanReload(w))
                    StartReload(p, s, w);
                else
                    s.Cd = 0.4;
                return;
            }
            string kind = spec.Kind;
            if ((kind == "nade" || kind == "fax" || kind == "trophy") && (pressed & 4) == 0)
                return;
            if (kind == "shred" && s.HeatLock > S.Now)
                return;
            s.Cd = spec.Cd * (s.Perks.Contains("TRIGGER TONIC") ? 0.77 : 1.0);
            if (w.Ammo > 0)
                w.Ammo = w.Ammo - 1;
            S.StatShots += 1;
            s.Fired = s.Fired + 1;
            if (Host.Lab != "")
                ShotsBy[p.Pid] = ShotsBy.Get(p.Pid, 0) + 1;
            bool up = w.Up;
            double dmg = spec.Dmg * (up ? 2.0 : 1.0);
            EchoSkip = Array.IndexOf(DeadlineTables.LocalKinds, kind) >= 0 && Predicts(p.Pid) ? p.Pid : 0;
            FiredNote = EchoSkip != 0;
            s.Bloom = Math.Min(WeaponFeel.DlSpreadK.BloomMax, s.Bloom + WeaponFeel.DlBloomAdd(w.W));
            s.Bt = S.Now;
            GunSound(p, w.W, up);
            SRoll = new[] { p.Pid, s.Fired, 0 };
            FireKind(p, s, w, spec, kind, up, dmg);
            SRoll = null;
            EchoSkip = 0;
        }

        /// <summary>game.gd:1617-1673</summary>
        public void FireKind(DlBody p, DlPlayer s, DlWeapon w, WeaponSpec spec, string kind, bool up, double dmg)
        {
            switch (kind)
            {
                case "cone":
                    Seams.Cone(p, 6.0, 30.0, dmg, spec.Push, !up ? 0.3 : 1.0, "gun", 3);
                    break;
                case "nade":
                    ThrowNade(p, w.W == "BEEPER DECOY" ? "cake" : "toner", up);
                    break;
                case "club":
                    Seams.Club(p, dmg, spec.Push);
                    break;
                case "speaker":
                    Seams.Cone(p, 7.0, 40.0, dmg, spec.Push, 0.6, "gun", 1);
                    s.SpeakT = S.Now;
                    break;
                case "laser":
                    Seams.Laser(p);
                    break;
                case "shred":
                    Seams.Shred(p, s, dmg, spec.Push);
                    break;
                case "coffee":
                {
                    Vector3 end = Seams.ShootLine(p, dmg, spec.Push, 1, 2, 26.0, Spread(p, s, kind));
                    double r = 2.0 * (up ? 1.6 : 1.0);
                    Seams.ShotBlast(p, end, r, dmg * 0.4, 5.0, "gun", 0.5);
                    if (!ShotVoid)
                        Host.Boom(0, end, "coffee");
                    break;
                }
                case "fax":
                    Seams.ThrowFax(p, dmg, up);
                    break;
                case "pellets":
                {
                    double sp = Spread(p, s, "pellets");
                    int n = (spec.Pellets ?? 6) * (up ? 2 : 1);
                    for (int k = 0; k < n; k++)
                        Seams.ShootLine(p, spec.Dmg * (up ? 1.5 : 1.0), spec.Push, 1, 0, 11.0, sp);
                    break;
                }
                case "trophy":
                    Seams.ShootLine(p, 1.0, 0.5, 1, 0);
                    Host.Announce("DUD.", false);
                    if (s.Slots.Count > 1)
                    {
                        s.Slots.RemoveAt(s.Cur);
                        s.Cur = 0;
                    }
                    else
                        s.Slots[s.Cur] = Weapon("P9 PISTOL");
                    break;
                case "burst":
                {
                    double hip2 = Spread(p, s, "line");
                    int n3 = 1 + Math.Min(2, w.Ammo);
                    w.Ammo = w.Ammo - (n3 - 1);
                    for (int k = 0; k < n3; k++)
                        Seams.ShootLine(p, dmg, spec.Push, up ? 2 : 1, 0, spec.Rng ?? 26.0, hip2 + 0.012 * k);
                    break;
                }
                case "rocket":
                {
                    Vector3 end2 = Seams.ShootLine(p, dmg * 0.35, spec.Push, 1, 3, 30.0, Spread(p, s, kind));
                    double r2 = 3.6 * (up ? 1.4 : 1.0);
                    Seams.ShotBlast(p, end2, r2, dmg, spec.Push, "boom", 0.9);
                    if (!ShotVoid)
                        Host.Boom(0, end2, "rocket");
                    break;
                }
                default:
                {
                    double hip = Spread(p, s, kind);
                    double reach = spec.Rng ?? 26.0;
                    if (w.W == "KR-45 SMG" && up)
                    {
                        Seams.ShootLine(p, dmg * 0.5, spec.Push, 1, 0, reach, 0.05 + hip);
                        Seams.ShootLine(p, dmg * 0.5, spec.Push, 1, 0, reach, 0.05 + hip);
                    }
                    else
                    {
                        int pierce = spec.Pierce ?? 1;
                        // (WEAPONS rows have no "vis" key: 0)
                        Seams.ShootLine(p, dmg, spec.Push, up && pierce > 1 ? 99 : pierce, 0, reach, hip);
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:1676-1680</summary>
        public void GunSound(DlBody p, string wname, bool up)
        {
            if (DeadlineTables.GunSfxTable.TryGetValue(wname, out var g))
                FxSkipSound(EchoSkip, g.Event, Seams.Muzzle(p), g.Size * (up ? 1.25 : 1.0), g.Pitch * (up ? 0.85 : 1.0));
        }

        /// <summary>game.gd:1727-1733 (appends a <see cref="DlNade"/> to <see cref="Nades"/>).</summary>
        public void ThrowNade(DlBody p, string kind, bool up)
        {
            Vector3 o = p.Pos + GdVec.Up * 0.8f + p.AimFlat * 0.5f;
            double pitch = GdMath.Clamp(p.Aim.Y + 0.35, 0.1, 0.9);
            Vector3 v = p.AimFlat * 10.0f * (float)Math.Cos(pitch) + GdVec.Up * (float)(3.0 + 7.0 * Math.Sin(pitch));
            S.ShotN += 1;
            Nades.Add(new DlNade { Id = S.ShotN, Pos = o, Vel = v, T = 0.0, Kind = kind, By = p.Pid, Up = up, Rest = false });
            Host.Nade(S.ShotN, o, v, kind);
        }
    }
}
