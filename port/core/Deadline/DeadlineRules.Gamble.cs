using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-24: the Black Budget crate, THE AUGMENTOR, the power-up timers and the Easter egg, game.gd:2495-2729
    /// (_voice_tick 2738-2756 routes voices: engine). _box_step (3155-3170, card 26's range) runs inside the gamble tick,
    /// so this gate covers it too (it lives in DeadlineRules.Buttons.cs with the rest of card 26, as does _nope). Golden: deadline_econ/sessions (tools/port_export/deadline_econ.gd,
    /// card P4-DL-21); gate: DeadlineEconTests.Sessions (with card 25).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2532 TRAY_T: an upgraded gun waits this long in the Augmentor's tray.</summary>
        public const double TrayT = 15.0;

        /// <summary>game.gd:2553 the deadline_box lab's _lab.force_jam (every copy jams). Labs only.</summary>
        public bool ForceJam;

        /// <summary>game.gd:2495-2531 (spot -1 = the real box).</summary>
        public void UseBox(int pid, int spot = -1)
        {
            var s = S.Pl[pid];
            DlBox? bx = spot < 0 ? S.Box : BoxAt(spot);
            if (bx == null)
                return;
            Vector2 at = BoxPos(bx.Spot);
            switch (bx.State)
            {
                case "idle":
                {
                    bool free = s.FreeSpin > 0;
                    int price = BoxPrice();
                    if (!free && !Spend(pid, price))
                    {
                        Seams.Nope(pid, GdFormat.F("NEED $%d", price));
                        return;
                    }
                    if (free)
                        s.FreeSpin = s.FreeSpin - 1;
                    s.Spins = s.Spins + 1;
                    bx.Uses = bx.Uses + 1;
                    bx.Owner = pid;
                    bx.T = 0.0;
                    bx.Paid = free ? 0 : price;
                    if (bx.Uses > bx.Limit && S.SurplusT <= 0.0 && ReferenceEquals(bx, S.Box))
                        bx.Item = "REDACTED";
                    else
                    {
                        var held = new List<string>();
                        foreach (var w in s.Slots)
                            held.Add(w.W);
                        bx.Item = Roll(held);
                    }
                    bx.State = "spin";
                    Host.Sting("box", new Vector3(at.X, 1f, at.Y), 0.0);
                    break;
                }
                case "offer":
                    if (pid != bx.Owner && bx.T < 8.0)
                    {
                        Seams.Nope(pid, "NOT YOURS");
                        return;
                    }
                    Seams.GiveWeapon(s, bx.Item);
                    if (pid != bx.Owner)
                        Host.Announce("FINDERS KEEPERS!", true);
                    bx.State = "idle";
                    bx.T = 0.0;
                    break;
            }
        }

        static Vector3 CopierAt(double dy, double dz) => new Vector3(Floor.Copier.X, (float)dy, (float)(Floor.Copier.Y - dz));

        /// <summary>game.gd:2535-2586 (one randf for the jam roll).</summary>
        public void UseCopier(int pid)
        {
            var s = S.Pl[pid];
            var copier = S.Copier;
            if (!S.Power)
            {
                Seams.Nope(pid, "NO POWER");
                return;
            }
            switch (copier.State)
            {
                case "idle":
                {
                    var w = CurWeapon(s);
                    if (w.Up)
                    {
                        Seams.Nope(pid, "UPGRADED");
                        return;
                    }
                    if (!Spend(pid, DeadlineTables.CopierPrice))
                    {
                        Seams.Nope(pid, GdFormat.F("NEED $%d", DeadlineTables.CopierPrice));
                        return;
                    }
                    copier.Owner = pid;
                    copier.W = w.Duplicate();
                    copier.T = 0.0;
                    copier.Slaps = 0;
                    copier.State = Rand.Randf() < 0.1 || (Host.Lab == "deadline_box" && ForceJam) ? "jam" : "copy";
                    copier.JamAt = Rand.RandfRange(1.5, 4.0);
                    if (copier.State == "jam")
                    {
                        copier.State = "copy";
                        copier.WillJam = true;
                    }
                    else
                        copier.WillJam = false;
                    if (s.Slots.Count > 1)
                    {
                        s.Slots.RemoveAt(s.Cur);
                        s.Cur = 0;
                    }
                    else
                        s.Slots[s.Cur] = Weapon("P9 PISTOL");
                    s.Rl = 0.0;
                    s.Copies = s.Copies + 1;
                    Host.Sting("copier", CopierAt(1, 1), 2.0);
                    break;
                }
                case "jam":
                    UnjamHit();
                    break;
                case "ready":
                    if (pid != copier.Owner)
                    {
                        Seams.Nope(pid, "NOT YOURS");
                        return;
                    }
                    Seams.GiveWeapon(s, copier.W!.W, true);
                    copier.State = "idle";
                    copier.Owner = 0;
                    copier.T = 0.0;
                    Host.Sound("jingle", CopierAt(1, 1), 0.8, 1.2);
                    break;
            }
        }

        /// <summary>game.gd:2589-2596 a slap on a jammed copier.</summary>
        public void UnjamHit()
        {
            var copier = S.Copier;
            if (copier.State != "jam")
                return;
            copier.Slaps = copier.Slaps + 1;
            Host.Sound("slap", CopierAt(1.2, 1), 1.0, 1.0);
            if (copier.Slaps >= 3)
                CopierDone();
        }

        /// <summary>game.gd:2599-2603</summary>
        public void CopierDone()
        {
            S.Copier.State = "ready";
            S.Copier.T = 0.0;
            Host.Boom(0, CopierAt(1.4, 1.2), "paper");
            Host.Sting("copier_done", CopierAt(1.4, 1.0), 0.0);
        }

        /// <summary>game.gd:2606-2667 timers, boxes, the copier, drops; then traps, the egg (and the engine's voice tick).</summary>
        public void GambleTick(double dt)
        {
            S.DoubleT = Math.Max(0.0, S.DoubleT - dt);
            S.PinkT = Math.Max(0.0, S.PinkT - dt);
            S.SurplusT = Math.Max(0.0, S.SurplusT - dt);
            foreach (int i in S.Sale.Keys())
            {
                var sb = S.Sale[i];
                BoxStep(sb, dt);
                if (sb.State == "idle" && S.SurplusT <= 0.0)
                    S.Sale.Remove(i);
            }
            var box = S.Box;
            BoxStep(box, dt);
            if (box.State == "moving" && box.T >= 5.0)
            {
                var spots = new List<int>();
                for (int i = 0; i < Floor.BoxSpots.Length; i++)
                    if (i != box.Spot)
                        spots.Add(i);
                box.Spot = spots[(int)(Rand.Randi() % (uint)spots.Count)];
                box.Uses = 0;
                box.Limit = Rand.RandiRange(6, 10);
                box.State = "idle";
                box.T = 0.0;
            }
            var copier = S.Copier;
            copier.T = copier.T + dt;
            if (copier.State == "copy")
            {
                if ((copier.WillJam ?? false) && copier.T >= (copier.JamAt ?? 0.0))
                {
                    copier.State = "jam";
                    copier.Slaps = 0;
                    Host.Sound("clunk", CopierAt(1.2, 1), 1.4, 0.7);
                }
                else if (copier.T >= 5.0)
                    CopierDone();
            }
            else if (copier.State == "ready")
            {
                if (copier.T >= TrayT || !S.Pl.Has(copier.Owner))
                {
                    copier.State = "idle";
                    copier.Owner = 0;
                    Host.Boom(0, CopierAt(1.4, 1.2), "paper");
                }
            }
            else if (copier.State == "jam")
            {
                foreach (var q in Host.Players())
                    if (q.SlapAnim > 0.24 && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(Floor.Copier) < 2.2)
                        UnjamHit();
            }
            for (int i = S.Drops.Count - 1; i >= 0; i--)
            {
                var dr = S.Drops[i];
                dr.T = dr.T - dt;
                int taken = 0;
                foreach (var kv in S.Pl)
                {
                    var q = Host.Body(kv.Key);
                    if (q != null && kv.Value.St == DlSt.Up && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(dr.Pos) < 1.4)
                    {
                        taken = kv.Key;
                        break;
                    }
                }
                if (taken > 0)
                {
                    Host.Sound("dl_powerup", new Vector3(dr.Pos.X, 1.0f, dr.Pos.Y), 1.2, 1.0);
                    if (dr.K >= DeadlineTables.Drops.Length)
                    {
                        S.Egg.Cards = S.Egg.Cards + 1;
                        Host.Announce(GdFormat.F("KEYCARD %d/3", S.Egg.Cards), false);
                    }
                    else
                        DropEffect(dr.K, taken);
                    S.Drops.RemoveAt(i);
                }
                else if (dr.T <= 0.0)
                    S.Drops.RemoveAt(i);
            }
            TrapTick(dt);
            EggTick(dt);
            Seams.VoiceTick(dt);
        }

        /// <summary>game.gd:2670-2701</summary>
        public void EggTick(double dt)
        {
            var egg = S.Egg;
            var radios = DeadlineTables.Radios;
            for (int i = 0; i < radios.Length; i++)
            {
                if (egg.Radios[i])
                    continue;
                foreach (var q in Host.Players())
                {
                    if (q.SlapAnim > 0.24 && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(radios[i]) < 1.3)
                    {
                        egg.Radios[i] = true;
                        Host.Sound("click", new Vector3(radios[i].X, 1f, radios[i].Y), 1.0, 1.0);
                        if (Array.IndexOf(egg.Radios, false) < 0)
                        {
                            SetDance(10.0);
                            egg.Dance = 10.0;
                            Host.Announce("*elevator music* Every infected on the floor stops to dance.", true);
                        }
                    }
                }
            }
            if (egg.Dance > 0.0)
            {
                egg.Dance = egg.Dance - dt;
                if ((long)(egg.Dance * 2.0) != (long)((egg.Dance + dt) * 2.0))
                    Host.Sound("jingle", new Vector3(0f, 2f, 0f), 0.5, 0.8 + Rand.Randf() * 0.4);
                if (egg.Dance <= 0.0)
                    egg.Radios = new[] { false, false, false };
            }
            if (egg.Safe && !egg.Done)
            {
                bool inside = false;
                foreach (var kv in S.Pl)
                {
                    var q = Host.Body(kv.Key);
                    if (q != null && kv.Value.St == DlSt.Up && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(DeadlineTables.Upload) < 2.2)
                        inside = true;
                }
                if (inside)
                {
                    egg.Upload = egg.Upload + dt;
                    if ((long)egg.Upload % 15 == 0 && (long)(egg.Upload - dt) % 15 != 0 && egg.Upload < DeadlineTables.UploadT)
                        Host.Announce(GdFormat.F("UPLOAD %d%%", (long)(egg.Upload / DeadlineTables.UploadT * 100.0)), false);
                }
                if (egg.Upload >= DeadlineTables.UploadT)
                    Promotion();
            }
        }

        /// <summary>crowd.dance_t = t (the radios): the sim's field when the crowd is the real <see cref="CrowdSim"/>.</summary>
        void SetDance(double t)
        {
            if (Crowd is CrowdSim cs)
                cs.DanceT = t;
        }

        /// <summary>game.gd:2704-2712</summary>
        public void OpenSafe(int pid)
        {
            if (S.Egg.Safe)
                return;
            if (S.Egg.Cards < 3)
            {
                Seams.Nope(pid, GdFormat.F("%d/3", S.Egg.Cards));
                return;
            }
            S.Egg.Safe = true;
            Host.Announce("UPLOAD IT: IT CLOSET", true);
        }

        /// <summary>game.gd:2715-2729 THE PROMOTION.</summary>
        public void Promotion()
        {
            S.Egg.Done = true;
            foreach (int pid in S.Pl.Keys())
            {
                var st = S.Pl[pid].St;
                if (st == DlSt.Out || Host.Body(pid) == null)
                    continue;
                if (st == DlSt.Bench || st == DlSt.Hire)
                    Seams.BackToWork(pid);
                var s2 = S.Pl[pid];
                s2.Perks = DeadlineTables.PerkInfos.Keys();
                s2.Max = 5;
                s2.Hp = 5;
                Seams.GiveWeapon(s2, "P9 PISTOL", true);
                Seams.Note(pid, "THE PROMOTION", "fame");
            }
            Host.Announce("THE PROMOTION!", true);
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3736 _give_weapon(s, wname, up) (card P4-DL-27).</summary>
        public virtual void GiveWeapon(DlPlayer s, string wname, bool up = false) => R.GiveWeapon(s, wname, up);
        /// <summary>game.gd:2738 _voice_tick(dt): PA / radio routing (engine).</summary>
        public virtual void VoiceTick(double dt) { }
    }
}
